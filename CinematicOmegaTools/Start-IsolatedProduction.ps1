[CmdletBinding()]
param(
    [string]$Sandbox,
    [switch]$PrepareOnly,
    [string]$Request
)

$ErrorActionPreference = 'Stop'
# The source Editor may have inherited the module path of a different PowerShell host.
$env:PSModulePath = (Join-Path $PSHOME 'Modules') + ';' + $env:PSModulePath
trap {
    if ($Request -and $root -and (Split-Path $Request -Parent) -eq $root -and (Test-Path -LiteralPath "$Request/request.json")) {
        [IO.File]::WriteAllText("$Request/done.txt","Blocked - "+$_.Exception.Message)
    }
    throw
}
$source = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$parent = Join-Path (Split-Path -Parent $source) 'SparkCertificationSandbox'
$company = 'Project Spark Cinematic QA'
$unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.19f1/Editor/Unity.exe'

$root = Join-Path (Split-Path -Parent $source) 'Cinematic_OMEGA_Output'
function Write-OmegaStage([string]$stage) {
    if ($Request) { [IO.File]::WriteAllText("$Request/stage.txt",$stage) }
}
if ($Request) {
    $Request = [IO.Path]::GetFullPath($Request)
    if ((Split-Path $Request -Parent) -ne $root -or (Split-Path $Request -Leaf) -cnotmatch '^Auto_[0-9_]+[a-f0-9]{8}$' -or
        ((Get-Item -LiteralPath $Request).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Invalid production request folder.' }
    $job = Get-Content -LiteralPath "$Request/request.json" -Raw -Encoding UTF8 | ConvertFrom-Json
    $ticket = [IO.File]::Open("$root/command.lock",'OpenOrCreate','ReadWrite','None')
    Write-OmegaStage 'Checking isolated workspace and media tools'
    if (!$Sandbox -and (Test-Path $parent)) {
        foreach ($candidate in (Get-ChildItem -LiteralPath $parent -Directory -Filter 'OMEGA-*' | Sort-Object LastWriteTime -Descending)) {
            $marker = Join-Path $candidate.FullName 'OmegaIsolatedProject.json'
            if ($candidate.Name -cmatch '^OMEGA-[a-f0-9]{32}$' -and (Test-Path -LiteralPath $marker) -and
                (Get-Content $marker -Raw | ConvertFrom-Json).Source -eq $source) { $Sandbox=$candidate.FullName; break }
        }
    }
    if ($job.action -eq 'Start') {
        $encoder=$job.settings.ffmpegExe
        if ($encoder -eq 'ffmpeg' -and !(Get-Command ffmpeg -CommandType Application -ErrorAction SilentlyContinue)) {
            $cached = Join-Path $env:TEMP 'SparkOmegaMediaTool\imageio_ffmpeg\binaries\ffmpeg-win-x86_64-v7.1.exe'
            if ((Test-Path -LiteralPath $cached) -and (Get-FileHash -LiteralPath $cached).Hash -eq '2CE797A0F88D7F067180338FB227F7B1928EA727BD9A4D7A1D022F7C52AF71A3') { $encoder=$cached }
        }
        $encoder=(Get-Command $encoder -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
        $python=(Get-Command $job.settings.pythonExe -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
        if (!(Test-Path -LiteralPath "$PSScriptRoot/produce.py")) { throw 'Missing produce.py.' }
    }
}
if (!(Test-Path -LiteralPath $unity)) { throw 'Unity 6000.3.19f1 is required.' }
if ([IO.DriveInfo]::new([IO.Path]::GetPathRoot($source)).AvailableFreeSpace -lt 15GB) { throw 'Keep 15 GiB free for workspace and media.' }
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
    @{ Source = $source; Project = $Sandbox; Save = $save } | ConvertTo-Json | Set-Content -LiteralPath $profile -Encoding UTF8
}
$metadata = Get-Content -LiteralPath $profile -Raw | ConvertFrom-Json
if ($metadata.Source -ne $source -or $metadata.Project -ne $Sandbox -or $metadata.Save -ne $save) {
    throw 'The clone does not match its isolated project and save metadata.'
}
Write-OmegaStage 'Synchronizing current assets, scripts and settings'
# Never mirror-delete files or follow a destination junction. Reject stale inputs.
foreach ($folder in @('Assets','Packages','ProjectSettings','CinematicOmegaTools')) {
    $dst = Join-Path $Sandbox $folder
    if (Test-Path -LiteralPath $dst) {
        if (((Get-Item -LiteralPath $dst).Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            (Get-ChildItem -LiteralPath $dst -Force -Recurse -Attributes ReparsePoint | Select-Object -First 1)) { throw "Unsafe link in $dst" }
    }
    robocopy (Join-Path $source $folder) $dst /E /XJ /MT:8 /R:1 /W:1 /NFL /NDL /NP /NJH /NJS | Out-Null
    if ($LASTEXITCODE -ge 4 -or ($folder -in 'Assets','Packages' -and ($LASTEXITCODE -band 2))) {
        throw "Unexpected extra files, mismatch or copy failure in $folder (Robocopy $LASTEXITCODE). Inspect the isolated copy before retrying."
    }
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
$identity = Get-Content -LiteralPath "$Sandbox/Assets/ProjectSpark/GlobalServices/Resources/SparkIdentitySettings.asset" -Raw
$services = Get-Content -LiteralPath "$Sandbox/Assets/ProjectSpark/GlobalServices/Resources/SparkGlobalServicesSettings.asset" -Raw
if ($identity -cnotmatch '(?m)^  enableStagingAndroid: 0\r?$' -or $services -match '(?m)^    mode: 2\r?$') {
    throw 'Live Global Services are configured in the clone. Production must use the offline profile.'
}
# Use the same offline voice bundle as the Windows Editor in the original project.
$piperFolder = 'PlatformAssets/Windows/Piper'
$piper = Join-Path $source $piperFolder
$isolatedPiper = Join-Path $Sandbox $piperFolder
if ((Test-Path -LiteralPath "$piper/piper.exe") -and
    (Test-Path -LiteralPath "$piper/voices/en_US-ryan-medium.onnx") -and
    (Test-Path -LiteralPath "$piper/espeak-ng-data" -PathType Container)) {
    foreach ($component in @('PlatformAssets', 'PlatformAssets/Windows', $piperFolder)) {
        $path = Join-Path $Sandbox $component
        if ((Test-Path -LiteralPath $path) -and ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'The isolated Piper path must be a real directory.'
        }
    }
    if ([IO.DriveInfo]::new([IO.Path]::GetPathRoot($Sandbox)).AvailableFreeSpace -lt 5GB) {
        throw 'Preparing the isolated voice bundle requires 5 GiB free.'
    }
    robocopy $piper $isolatedPiper /E /XJ /R:1 /W:1 /NFL /NDL /NP /NJH /NJS | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Copy failed for the optional offline voice bundle (Robocopy $LASTEXITCODE)." }
}
Write-Output $Sandbox
if ($PrepareOnly) { if ($Request) { [IO.File]::WriteAllText("$Request/done.txt","Prepared offline clone at $Sandbox") }; return }
if ($Request) {
    $deadline = [datetime]::UtcNow.AddSeconds(90)
    do {
        if (Test-Path "$Request/stop") { [IO.File]::WriteAllText("$Request/done.txt",'Stopped before launch'); return }
        $memory = Get-CimInstance Win32_PerfFormattedData_PerfOS_Memory
        if ($memory.AvailableBytes -ge 8GB -and ([int64]$memory.CommitLimit-[int64]$memory.CommittedBytes) -ge 12GB) { break }
        Write-OmegaStage 'Waiting for 8 GiB free RAM and 12 GiB commit headroom. Save and close the source Editor if necessary.'
        Start-Sleep -Seconds 4
    } while ([datetime]::UtcNow -lt $deadline)
}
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
if (!$Request) { [Diagnostics.Process]::Start($launch) | Select-Object Id,ProcessName; return }
$launch.EnvironmentVariables['SPARK_OMEGA_JOB']=$Request
$launch.Arguments = $launch.Arguments.Replace("$Sandbox/Unity.log","$Request/Unity.log") + ' -executeMethod ProjectSpark.CinematicOmega.Editor.OmegaWindow.RunIsolated'
Write-OmegaStage 'Opening isolated Unity and compiling synchronized sources'
$editor=[Diagnostics.Process]::Start($launch)
$editor.WaitForExit()
if ($editor.ExitCode -ne 0 -or !(Test-Path "$Request/captured.txt")) {
    if (Test-Path "$Request/error.txt") { throw (Get-Content "$Request/error.txt" -Raw -Encoding UTF8) }
    throw "Isolated Editor stopped before capture completed. See $Request/Unity.log"
}
$summary=Get-Content "$Request/captured.txt" -Raw -Encoding UTF8
$take=Join-Path $Request 'take'
$open=$Request
if ($job.action -eq 'Start' -and (Test-Path "$take/plan.json") -and !(Test-Path "$Request/stop") -and (Test-Path "$Request/media.ready")) {
    Write-OmegaStage 'Encoding and decoding output for verification'
    & $python "$PSScriptRoot/produce.py" --run $take --ffmpeg $encoder *> "$Request/encode.log"
    if ($LASTEXITCODE -ne 0) { throw "Export incomplete. Inspect $Request/encode.log and Marketing_Export." }
    $report=Get-Content "$take/Marketing_Export/report.json" -Raw | ConvertFrom-Json
    $open=$report.latest_export
    $summary += " | Media: "+$report.status
}
[IO.File]::WriteAllText("$Request/done.txt",$summary)
if ($job.action -eq 'Start' -and !(Test-Path "$Request/stop")) { Invoke-Item -LiteralPath $open }
