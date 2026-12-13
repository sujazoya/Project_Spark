[CmdletBinding()]
param([Parameter(Mandatory)][string]$Sandbox)

$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$report = Join-Path $project 'Reports/Spark_Master_Certification/Continuation_V3_1/Benchmarks'
$supervisor = Join-Path $PSScriptRoot 'Invoke-SparkCertification.ps1'
$manifest = Get-Content -Raw -LiteralPath (Join-Path $project 'Reports/Spark_Master_Certification/ChangeManifest.json') | ConvertFrom-Json
$patches = @($manifest | Where-Object { $_.path.EndsWith('.cs') -and $_.backup -match 'SentinelCertification-20261212.*(TutorialResistorStateBridge|BurnedResistorRecyclePrompt|VFXAutoDevices|VFXAutonomous)\.cs$' })
if ($patches.Count -ne 4) { throw 'The reviewed optimization manifest must identify the four original patches.' }
$runs = [ordered]@{
    '01-clean' = 'All'
    '02-candidate' = ''
    '03-candidate' = ''
    '04-clean' = 'All'
    '05-without-tutorial' = 'SparkTutorialResistorStateBridge.cs'
    '06-without-recycle' = 'SparkBurnedResistorRecyclePrompt.cs'
    '07-without-vfx-discovery' = 'SparkVFXAutoDevices.cs'
    '08-without-vfx-update' = 'SparkVFXAutonomous.cs'
}
$Sandbox = [IO.Path]::GetFullPath($Sandbox)
$scenePath = 'Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity'
$frozenInputs = [ordered]@{ SceneSHA256 = (Get-FileHash -LiteralPath (Join-Path $project $scenePath)).Hash }
foreach ($patch in $patches) {
    $beforeHash = (Get-FileHash -LiteralPath (Join-Path $project $patch.backup)).Hash
    $afterHash = (Get-FileHash -LiteralPath (Join-Path $project $patch.path)).Hash
    if ($beforeHash -ne $patch.before -or $afterHash -ne $patch.after) {
        throw "Optimization inputs changed since the reviewed matched pair: $($patch.path)."
    }
    $frozenInputs[$patch.path] = @{ Before = $beforeHash; After = $afterHash }
}
[IO.Directory]::CreateDirectory($report) | Out-Null
$inputReceipt = Join-Path $report 'Inputs.json'
$inputJson = $frozenInputs | ConvertTo-Json -Depth 3
if ((Test-Path -LiteralPath $inputReceipt) -and (Get-Content -Raw -LiteralPath $inputReceipt).Trim() -ne $inputJson.Trim()) {
    throw 'Benchmark inputs changed since this series started.'
}
Set-Content -LiteralPath $inputReceipt -Value $inputJson

foreach ($run in $runs.GetEnumerator()) {
    $destination = Join-Path $report $run.Key
    if (Test-Path -LiteralPath (Join-Path $destination 'Completed.json')) { continue }
    if (@(Get-Process Unity -ErrorAction SilentlyContinue).Count) { throw 'Another Unity instance is still open.' }
    if ((Get-FileHash -LiteralPath (Join-Path $project $scenePath)).Hash -ne $frozenInputs.SceneSHA256) {
        throw 'MainMenu changed during the matched series.'
    }
    [IO.Directory]::CreateDirectory($destination) | Out-Null
    $journalPath = Join-Path $Sandbox 'SparkSentinelSession.json'
    $label = "v3-1-$($run.Key)"
    $previous = if (Test-Path -LiteralPath $journalPath) {
        Get-Content -Raw -LiteralPath $journalPath | ConvertFrom-Json
    }
    $recover = $previous.phase -eq 'FINISHED' -and $previous.checkerResult -eq 'SUITE_FINISHED' -and
        $previous.evidenceLabel -eq $label -and (Test-Path -LiteralPath (Join-Path $destination 'PatchVariant.csv'))
    if ($recover) {
        "Recovered completed benchmark $($run.Key) from the isolated journal"
    } else {
        & $supervisor -Job baseline -Sandbox $Sandbox -PrepareOnly | Out-Null
        $patchReceipt = foreach ($patch in $patches) {
            $path = Join-Path $Sandbox $patch.path
            if ((Get-FileHash -LiteralPath $path).Hash -ne $patch.after) { throw "Candidate patch changed: $($patch.path)." }
            $useOriginal = $run.Value -eq 'All' -or (Split-Path -Leaf $path) -eq $run.Value
            if ($useOriginal) { Copy-Item -LiteralPath (Join-Path $project $patch.backup) -Destination $path -Force }
            $expected = if ($useOriginal) { $patch.before } else { $patch.after }
            $actual = (Get-FileHash -LiteralPath $path).Hash
            if ($actual -ne $expected) { throw "Prepared patch hash mismatch: $($patch.path)." }
            [pscustomobject]@{ Path = $patch.path; Candidate = !$useOriginal; SHA256 = $actual }
        }
        $patchReceipt | Export-Csv -LiteralPath (Join-Path $destination 'PatchVariant.csv')
        $memory = Get-CimInstance Win32_PerfFormattedData_PerfOS_Memory
        [pscustomobject]@{
            AvailableRAMBytes = $memory.AvailableBytes
            CommitHeadroomBytes = [int64]$memory.CommitLimit - [int64]$memory.CommittedBytes
        } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $destination 'LaunchMemory.json')
        $editor = & $supervisor -Job baseline -Sandbox $Sandbox -UsePrepared -EvidenceLabel $label
        "Started $($run.Key) in Unity process $($editor.Id)"
        Wait-Process -Id $editor.Id -Timeout 1200 -ErrorAction Stop
    }
    $session = Get-Content -Raw -LiteralPath $journalPath | ConvertFrom-Json
    Copy-Item -LiteralPath $journalPath -Destination $destination -Force
    if (!$session.reportPath) {
        Copy-Item -LiteralPath $journalPath -Destination (Join-Path $destination ("Blocked-" + (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + ".json"))
        throw "Benchmark $($run.Key) did not start: $($session.note)"
    }
    $runReport = [IO.Path]::GetFullPath([string]$session.reportPath)
    $sandboxReports = (Join-Path $Sandbox 'Reports') + [IO.Path]::DirectorySeparatorChar
    if (!$runReport.StartsWith($sandboxReports, [StringComparison]::OrdinalIgnoreCase)) { throw 'Invalid checker evidence path.' }
    foreach ($file in Get-ChildItem -LiteralPath $runReport -Recurse -File) {
        if ($file.Extension -notin '.csv','.txt','.png','.json','.md') { continue }
        $relative = $file.FullName.Substring($runReport.Length).TrimStart('\','/')
        $target = Join-Path $destination "Checker/$relative"
        [IO.Directory]::CreateDirectory((Split-Path -Parent $target)) | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $target -Force
    }
    if ($session.phase -ne 'FINISHED' -or $session.checkerResult -ne 'SUITE_FINISHED' -or
        !$session.originalDataUnchanged -or !$session.playerPrefsIsolated -or !$session.persistentPathIsolated -or
        $session.mainMenuBefore -ne $session.mainMenuAfter) { throw "Incomplete benchmark $($run.Key)." }
    $session | Select-Object phase,checkerResult,originalDataUnchanged,mainMenuAfter |
        ConvertTo-Json | Set-Content -LiteralPath (Join-Path $destination 'Completed.json')
}
