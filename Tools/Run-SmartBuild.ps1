[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$ProjectPath,
    [ValidateSet('Validate','Build')][string]$Action='Validate',
    [ValidateSet('DevelopmentAPK','ReleaseAPK','ReleaseAAB')][string]$Mode='DevelopmentAPK',
    [string]$UnityExe,
    [switch]$ConfirmPlayerBuild,
    [switch]$Clean,
    [switch]$Strict
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $ProjectPath).Path
$versionFile=Join-Path $root 'ProjectSettings/ProjectVersion.txt'
if (!(Test-Path -LiteralPath $versionFile)) { throw 'Not a Unity project.' }
if (!(Test-Path -LiteralPath (Join-Path $root 'Assets/ProjectSpark/SmartBuild/Editor/SparkSmartBuildBatch.cs'))) { throw 'Install Smart Build first.' }
if ($Action -eq 'Build' -and !$ConfirmPlayerBuild) { throw 'Player build requires -ConfirmPlayerBuild and the two existing readiness approvals.' }
if (!$UnityExe) {
    $line=Get-Content -LiteralPath $versionFile | Where-Object { $_ -match '^m_EditorVersion:' } | Select-Object -First 1
    if (!$line) { throw 'Cannot identify Unity version. Supply -UnityExe.' }
    $version=($line -split ':',2)[1].Trim()
    $UnityExe=Join-Path ${env:ProgramFiles} "Unity/Hub/Editor/$version/Editor/Unity.exe"
}
if (!(Test-Path -LiteralPath $UnityExe)) { throw "Unity.exe not found: $UnityExe. Supply -UnityExe." }
# Unity also enforces its own project lock. Do not run this while that project is open.
$logs=Join-Path $root 'Builds/SparkSmartBuild/BatchLogs'
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$log=Join-Path $logs ((Get-Date -Format 'yyyyMMdd_HHmmss_fff') + '.log')
$method="ProjectSpark.SmartBuild.SparkSmartBuildBatch.$Action"
$unityArgs=@('-batchmode','-projectPath',"`"$root`"",'-buildTarget','Android','-executeMethod',$method,'-sparkMode',$Mode,'-logFile',"`"$log`"")
if ($ConfirmPlayerBuild) { $unityArgs+='-sparkConfirmPlayerBuild' }
if ($Clean) { $unityArgs+='-sparkClean' }
if ($Strict) { $unityArgs+='-sparkStrict' }
Write-Host "Unity batch $Action / $Mode. Log: $log"
$p=Start-Process -FilePath $UnityExe -ArgumentList $unityArgs -Wait -PassThru
Write-Host "Unity exit code: $($p.ExitCode)"
exit $p.ExitCode
