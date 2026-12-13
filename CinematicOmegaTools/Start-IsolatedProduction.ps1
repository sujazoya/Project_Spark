[CmdletBinding()]
param(
    [string]$Sandbox,
    [switch]$PrepareOnly
)

$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$parent = Join-Path (Split-Path -Parent $source) 'SparkCertificationSandbox'
$company = 'Project Spark Cinematic QA'
$unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.19f1/Editor/Unity.exe'

if (-not $Sandbox) { $Sandbox = Join-Path $parent ('OMEGA-' + [guid]::NewGuid().ToString('N')) }
$Sandbox = [IO.Path]::GetFullPath($Sandbox).TrimEnd([IO.Path]::DirectorySeparatorChar)
$name = Split-Path -Leaf $Sandbox
if ((Split-Path -Parent $Sandbox) -ne $parent -or $name -cnotmatch '^OMEGA-[0-9a-f]{32}$') {
    throw 'Use a dedicated OMEGA project under SparkCertificationSandbox.'
}
$product = "$name-OMEGA-SANDBOX"
$local = [Environment]::GetFolderPath('LocalApplicationData')
$save = Join-Path (Join-Path (Split-Path -Parent $local) "LocalLow/$company") $product
foreach ($path in @($parent, $Sandbox, $save)) {
    if ((Test-Path -LiteralPath $path) -and ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "The isolated path must be a real directory: $path"
    }
}
if (Test-Path -LiteralPath "$Sandbox/Temp/UnityLockfile") { throw 'This isolated Unity project is already open.' }
$profile = Join-Path $Sandbox 'OmegaIsolatedProject.json'
if (!(Test-Path -LiteralPath $profile)) {
    if ((Test-Path -LiteralPath $Sandbox) -or (Test-Path -LiteralPath $save)) {
        throw 'An unrecognized sandbox or save path already exists. Choose a fresh OMEGA path.'
    }
    New-Item -ItemType Directory -Path $Sandbox | Out-Null
    foreach ($folder in @('Assets', 'Packages', 'ProjectSettings', 'CinematicOmegaTools')) {
        robocopy (Join-Path $source $folder) (Join-Path $Sandbox $folder) /E /XJ /MT:12 /R:1 /W:1 /NFL /NDL /NP /NJH /NJS
        if ($LASTEXITCODE -ge 8) { throw "Copy failed for $folder (Robocopy $LASTEXITCODE)." }
    }
    $settings = "$Sandbox/ProjectSettings/ProjectSettings.asset"
    $value = Get-Content -LiteralPath $settings -Raw
    $value = $value -creplace '(?m)^  companyName:[^\r\n]*', "  companyName: $company"
    $value = $value -creplace '(?m)^  productName:[^\r\n]*', "  productName: $product"
    $value = $value -creplace '(?m)^  (cloudProjectId|organizationId|projectName):[^\r\n]*', '  $1:'
    [IO.File]::WriteAllText($settings, $value, [Text.UTF8Encoding]::new($false))
    $connect = "$Sandbox/ProjectSettings/UnityConnectSettings.asset"
    $value = (Get-Content -LiteralPath $connect -Raw) -creplace '(?m)^(\s*)(m_Enabled|m_EngineDiagnosticsEnabled|m_EnableCloudDiagnosticsReporting): 1\s*$', '$1$2: 0'
    [IO.File]::WriteAllText($connect, $value, [Text.UTF8Encoding]::new($false))
    @{ Source = $source; Project = $Sandbox; Save = $save } | ConvertTo-Json | Set-Content -LiteralPath $profile -Encoding UTF8
}
$metadata = Get-Content -LiteralPath $profile -Raw | ConvertFrom-Json
if ($metadata.Source -ne $source -or $metadata.Project -ne $Sandbox -or $metadata.Save -ne $save) {
    throw 'The clone does not match its isolated project and save metadata.'
}
$identity = Get-Content -LiteralPath "$Sandbox/Assets/ProjectSpark/GlobalServices/Resources/SparkIdentitySettings.asset" -Raw
$services = Get-Content -LiteralPath "$Sandbox/Assets/ProjectSpark/GlobalServices/Resources/SparkGlobalServicesSettings.asset" -Raw
if ($identity -cnotmatch '(?m)^  enableStagingAndroid: 0\r?$' -or $services -match '(?m)^    mode: 2\r?$') {
    throw 'Live Global Services are configured in the clone. Production must use the offline profile.'
}
Write-Output $Sandbox
if ($PrepareOnly) { return }
$memory = Get-CimInstance Win32_PerfFormattedData_PerfOS_Memory
if ($memory.AvailableBytes -lt 8GB -or ([int64]$memory.CommitLimit-[int64]$memory.CommittedBytes) -lt 12GB) {
    throw 'Unity launch requires 8 GiB available RAM and 12 GiB commit headroom.'
}
if ([IO.DriveInfo]::new([IO.Path]::GetPathRoot($Sandbox)).AvailableFreeSpace -lt 5GB) {
    throw 'Unity needs 5 GiB free on the isolated project drive.'
}
$launch = [Diagnostics.ProcessStartInfo]::new()
$launch.FileName = $unity
$launch.UseShellExecute = $false
$launch.EnvironmentVariables['SPARK_OMEGA_ISOLATED'] = 'YES'
$launch.EnvironmentVariables['SPARK_OMEGA_PROJECT'] = $Sandbox
$launch.EnvironmentVariables['SPARK_OMEGA_SAVE_ROOT'] = $save
$output = Join-Path (Split-Path -Parent $source) 'Cinematic_OMEGA_Output'
$launch.EnvironmentVariables['SPARK_OMEGA_OUTPUT_ROOT'] = $output
$launch.Arguments = "-projectPath `"$Sandbox`" -force-d3d11 -desiredWorkerCount 1 -standbyWorkerCount 0 -logFile `"$Sandbox/Unity.log`""
[Diagnostics.Process]::Start($launch) | Select-Object Id, ProcessName
