[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Sandbox,
    [string[]]$Only,
    [switch]$RetryFailed
)

$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$reports = Join-Path $project 'Reports/Spark_Master_Certification'
$destination = Join-Path $reports 'Continuation_V3_1/Verification'
$supervisor = Join-Path $PSScriptRoot 'Invoke-SparkCertification.ps1'
$product = Split-Path -Leaf $Sandbox
$backup = Join-Path $project 'SparkLocalBackups/SentinelCertification-V3_1-20261212'
$queue = @('hotspot21','hotspot120','axis-forge-ui-before','axis-forge-ui','campaign-authorized',
    'warp-replay','device-replay','field12','field-cancel12','matrix','workstation21','forge21',
    'workstation25','generator21','prime21','absolute21','factory21','undo-replay')
if ($Only) {
    if (@($Only | Where-Object { $_ -notin $queue }).Count) { throw 'Unknown pending certification job.' }
    $queue = @($queue | Where-Object { $_ -in $Only })
}

foreach ($job in $queue) {
    $jobFolder = Join-Path $destination $job
    $receipt = Join-Path $jobFolder 'Latest.json'
    if (Test-Path -LiteralPath $receipt) {
        $prior = Get-Content -Raw -LiteralPath $receipt | ConvertFrom-Json
        if ($prior.Result -eq 'PASS' -or !$RetryFailed) { continue }
    }
    if (@(Get-Process Unity -ErrorAction SilentlyContinue).Count) { throw 'A Unity Editor has not exited normally.' }
    [IO.Directory]::CreateDirectory($jobFolder) | Out-Null
    $label = 'v3-1-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff')
    $graphical = $job -in @('hotspot21','hotspot120','axis-forge-ui-before','axis-forge-ui','device-replay')
    $launch = @{ Job = $job; Sandbox = $Sandbox; EvidenceLabel = $label; BatchNative = !$graphical }
    if ($job -eq 'axis-forge-ui-before') {
        & $supervisor -Job $job -Sandbox $Sandbox -PrepareOnly | Out-Null
        $beforeUi = 'SparkEngineeringControlPanel.cs','SparkEngineeringMissionAdvisorPanel.cs',
            'SparkLevel120Controls.cs','SparkUnifiedEngineeringCoordinator.cs'
        foreach ($relative in Get-Content -LiteralPath (Join-Path $backup 'Targets.txt')) {
            $name = Split-Path -Leaf $relative
            if ($name -in $beforeUi) {
                Copy-Item -LiteralPath (Join-Path $backup "Before/$name") -Destination (Join-Path $Sandbox $relative) -Force
            }
        }
        $launch.UsePrepared = $true
    }
    $editor = & $supervisor @launch
    "Started $job in Unity process $($editor.Id)"
    Wait-Process -Id $editor.Id -Timeout 1800 -ErrorAction Stop
    $export = Join-Path $reports "$product/$job-$label"
    if (!(Test-Path -LiteralPath (Join-Path $export 'SparkSentinelSession.json'))) {
        throw "No checkpoint was exported for $job. Inspect the isolated Editor log before recovering."
    }
    $session = Get-Content -Raw -LiteralPath (Join-Path $export 'SparkSentinelSession.json') | ConvertFrom-Json
    Copy-Item -LiteralPath $export -Destination (Join-Path $jobFolder $label) -Recurse
    $preflightBlocked = $session.phase -eq 'BLOCKED' -and !$session.startedUtc -and !$session.originalBefore
    if (!$preflightBlocked -and (!$session.originalDataUnchanged -or $session.mainMenuBefore -ne $session.mainMenuAfter)) {
        throw "The $job integrity receipt needs review."
    }
    $checker = Join-Path $export 'Checker'
    $checks = Join-Path $checker 'Native/Verification.csv'
    $result = 'BLOCKED'
    $detail = $session.note
    if ($session.phase -eq 'FINISHED') {
        if (Test-Path -LiteralPath $checks) {
            $assertions = @(Import-Csv -LiteralPath $checks)
            $results = @($assertions | Select-Object -ExpandProperty Result)
        } else {
            $checks = Join-Path $checker 'Verification.csv'
            $assertions = if (Test-Path -LiteralPath $checks) {
                @(Import-Csv -LiteralPath $checks | Where-Object { $_.Check -match 'HS-00[23]' -and $_.Status -ne 'NOT_RUN' })
            } else { @() }
            $results = @($assertions | Select-Object -ExpandProperty Status)
        }
        if ($results -and @($results | Where-Object { $_ -ne 'PASS' }).Count -eq 0) { $result = 'PASS' }
        elseif ('FAIL' -in $results) { $result = 'FAIL' }
        if (!$detail) { $detail = ($assertions | Select-Object -ExpandProperty Detail) -join ' | ' }
    }
    $item = [ordered]@{ Job = $job; Evidence = $label; Result = $result; Reason = $detail }
    $next = $receipt + '.next'
    $item | ConvertTo-Json | Set-Content -LiteralPath $next
    Move-Item -LiteralPath $next -Destination $receipt -Force
    "$job $result"
    python (Join-Path $PSScriptRoot 'SparkCertificationV31Evidence.py')
    if ($LASTEXITCODE) { throw "Evidence export failed after $job. The checkpoint is saved." }
}
