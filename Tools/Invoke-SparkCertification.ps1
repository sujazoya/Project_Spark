[CmdletBinding()]
param(
    [ValidateSet('baseline', 'sentinel', 'native', 'native-retry', 'mission-retry', 'fault-retry', 'ability-replay', 'campaign-retry', 'hotspots',
        'hotspot21', 'hotspot120', 'workstation21', 'workstation25', 'forge21', 'warp-replay', 'axis-forge-ui', 'axis-forge-ui-before',
        'field12', 'field-cancel12', 'matrix', 'generator21', 'prime21', 'absolute21', 'factory21', 'device-replay', 'undo-replay', 'campaign-authorized', 'v132-native')]
    [string]$Job = 'baseline',
    [string]$Sandbox,
    [switch]$WarmCache,
    [switch]$UsePrepared,
    [switch]$PrepareOnly,
    [switch]$BatchNative,
    [ValidatePattern('^[a-z0-9-]+$')]
    [string]$EvidenceLabel,
    [int]$WaitForEditorPid
)

$ErrorActionPreference = 'Stop'
$sparkSource = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$sparkParent = Join-Path (Split-Path -Parent $sparkSource) 'SparkCertificationSandbox'
$sparkReports = Join-Path $sparkSource 'Reports/Spark_Master_Certification'
$sparkUnity = 'C:/Program Files/Unity/Hub/Editor/6000.3.19f1/Editor/Unity.exe'
if ($BatchNative -and $Job -notin @('native', 'native-retry', 'mission-retry', 'fault-retry', 'ability-replay', 'campaign-retry',
    'workstation21', 'workstation25', 'forge21', 'warp-replay', 'field12', 'field-cancel12', 'matrix', 'generator21',
    'prime21', 'absolute21', 'factory21', 'undo-replay', 'campaign-authorized', 'v132-native')) {
    throw 'Batch mode is limited to independent native checks.'
}

if ($WaitForEditorPid) {
    $sparkClosingEditor = Get-Process -Id $WaitForEditorPid -ErrorAction SilentlyContinue
    if ($sparkClosingEditor -and $sparkClosingEditor.ProcessName -ne 'Unity') {
        throw 'The supervisor will only wait for a Unity Editor process.'
    }
    if ($sparkClosingEditor) { $sparkClosingEditor | Wait-Process -Timeout 120 -ErrorAction Stop }
}

function Copy-SparkDirectory([string]$Name) {
    robocopy (Join-Path $sparkSource $Name) (Join-Path $Sandbox $Name) /E /XJ /MT:16 /R:1 /W:1 /NFL /NDL /NP /NJH /NJS
    if ($LASTEXITCODE -ge 8) { throw "Copy failed for $Name (Robocopy $LASTEXITCODE)." }
}

function Write-SparkText([string]$Path, [string]$Value) {
    [IO.File]::WriteAllText($Path, $Value, [Text.UTF8Encoding]::new($false))
}

if (-not $Sandbox) { $Sandbox = Join-Path $sparkParent ('Sentinel-' + [guid]::NewGuid().ToString('N')) }
$Sandbox = [IO.Path]::GetFullPath($Sandbox)
$sparkProduct = Split-Path -Leaf $Sandbox
if ((Split-Path -Parent $Sandbox) -ne $sparkParent -or $sparkProduct -cnotmatch '^Sentinel-[0-9a-f]{32}$') {
    throw 'Sandbox must be a unique Sentinel project under SparkCertificationSandbox.'
}
[IO.Directory]::CreateDirectory($Sandbox) | Out-Null
foreach ($sparkDirectory in @($sparkParent, $Sandbox)) {
    if ((Get-Item -LiteralPath $sparkDirectory).Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw 'The sandbox and its parent must be real directories.'
    }
}
[IO.Directory]::CreateDirectory($sparkReports) | Out-Null
$sparkJournal = Join-Path $Sandbox 'SparkSentinelSession.json'
if (Test-Path -LiteralPath $sparkJournal) {
    $sparkState = Get-Content -Raw -LiteralPath $sparkJournal | ConvertFrom-Json
    if ($sparkState.phase -notin @('FINISHED', 'BLOCKED', 'READY')) {
        throw 'This sandbox has an interrupted or active session. Preserve its journal and prepare a fresh sandbox.'
    }
}

$sparkLock = Join-Path $Sandbox 'Temp/UnityLockfile'
if (Test-Path -LiteralPath $sparkLock) { throw 'Unity owns this sandbox. Exit normally before preparing the next run.' }
if ($WarmCache -and @(Get-Process Unity -ErrorAction SilentlyContinue).Count) {
    throw 'Close Unity normally before copying its import cache.'
}
if (!$UsePrepared) {
    foreach ($sparkDirectory in @('Assets', 'Packages', 'ProjectSettings', 'UserSettings')) {
        Copy-SparkDirectory $sparkDirectory
    }
} elseif (!(Test-Path -LiteralPath $sparkJournal) -or $sparkState.phase -ne 'READY' -or $sparkState.job -ne $Job) {
    throw 'UsePrepared requires the same untouched READY job in a prepared sandbox.'
}
if ($WarmCache) { Copy-SparkDirectory 'Library' }

# Benchmark series trials share the pre-UI and pre-driver runtime inputs,
# even when the integration advances in the source workspace between trials.
if ($UsePrepared -and $Job -eq 'baseline' -and $EvidenceLabel -match '^v3-1-[0-9]{2}-') {
    $frozen = Join-Path $sparkReports 'Continuation_V3_1/Benchmarks/FrozenSources.csv'
    if (Test-Path -LiteralPath $frozen) {
        foreach ($entry in Import-Csv -LiteralPath $frozen) {
            if ($entry.Path -notmatch '^Assets[\\/]' -or $entry.Path -match '(?:^|[\\/])\.\.(?:[\\/]|$)') {
                throw 'Unexpected frozen benchmark source path.'
            }
            $inputFile = Join-Path $sparkSource $entry.Backup
            if ((Get-FileHash -LiteralPath $inputFile).Hash -ne $entry.SHA256) {
                throw "Frozen benchmark source changed: $($entry.Path)."
            }
            Copy-Item -LiteralPath $inputFile -Destination (Join-Path $Sandbox $entry.Path) -Force
        }
    }
}

$sparkPlayerSettings = Join-Path $Sandbox 'ProjectSettings/ProjectSettings.asset'
$sparkSettings = Get-Content -Raw -LiteralPath $sparkPlayerSettings
$sparkSettings = $sparkSettings -creplace '(?m)^  companyName:[^\r\n]*', '  companyName: Project Spark Sentinel QA'
$sparkSettings = $sparkSettings -creplace '(?m)^  productName:[^\r\n]*', "  productName: $sparkProduct"
$sparkSettings = $sparkSettings -creplace '(?m)^  (cloudProjectId|organizationId|projectName):[^\r\n]*', '  $1:'
Write-SparkText $sparkPlayerSettings $sparkSettings

$sparkConnect = Join-Path $Sandbox 'ProjectSettings/UnityConnectSettings.asset'
$sparkSettings = Get-Content -Raw -LiteralPath $sparkConnect
$sparkSettings = $sparkSettings -creplace '(?m)^(\s*)(m_Enabled|m_EngineDiagnosticsEnabled|m_EnableCloudDiagnosticsReporting): 1\s*$', '$1$2: 0'
Write-SparkText $sparkConnect $sparkSettings

$sparkIdentity = Join-Path $Sandbox 'Assets/ProjectSpark/GlobalServices/Resources/SparkIdentitySettings.asset'
$sparkSettings = Get-Content -Raw -LiteralPath $sparkIdentity
if ($sparkSettings -cnotmatch '(?m)^  enableStagingAndroid: 0\r?$') {
    throw 'The copied Identity configuration permits staging. Use a sandbox with live authentication disabled.'
}
Write-SparkText $sparkJournal (@{ job = $Job; evidenceLabel = $EvidenceLabel; phase = 'READY'; buildPerformed = $false } | ConvertTo-Json)
Write-SparkText (Join-Path $sparkReports 'ActiveSandbox.txt') $Sandbox

if ($PrepareOnly) { Write-Output $Sandbox; return }
if (-not (Test-Path -LiteralPath $sparkUnity)) { throw 'Unity 6000.3.19f1 is unavailable.' }
$sparkMemory = Get-CimInstance Win32_PerfFormattedData_PerfOS_Memory
if ($sparkMemory.AvailableBytes -lt 8GB -or
    ([int64]$sparkMemory.CommitLimit - [int64]$sparkMemory.CommittedBytes) -lt 12GB) {
    throw 'Certification launch needs 8 GiB available physical RAM and 12 GiB commit headroom.'
}
$sparkDrive = [IO.DriveInfo]::new([IO.Path]::GetPathRoot($Sandbox))
if ($sparkDrive.AvailableFreeSpace -lt 5GB) { throw 'Certification needs at least 5 GiB of free sandbox disk space.' }
$sparkArgs = "-projectPath `"$Sandbox`" -buildTarget Android -force-d3d11 -logFile `"$Sandbox/Unity.log`" -sparkSentinelSession -sparkSentinelAutoExit"
if ($Job -ne 'baseline') {
    # Release idle import workers during disposable verification sessions.
    $sparkArgs += ' -desiredWorkerCount 1 -standbyWorkerCount 0 -idleWorkerShutdownDelay 10000'
}
if ($BatchNative) {
    Start-Process -FilePath $sparkUnity -ArgumentList "$sparkArgs -batchmode" -WindowStyle Hidden -PassThru |
        Select-Object Id, ProcessName
} else {
    Start-Process -FilePath $sparkUnity -ArgumentList $sparkArgs -PassThru | Select-Object Id, ProcessName
}
