[CmdletBinding()]
param(
 [Parameter(Mandatory=$true)][string]$ProjectPath,
 [ValidateSet('Audit','Certify','Build','Recover','Pipeline','Investigate','Heal')][string]$Action='Audit',
 [ValidateSet('DevelopmentAPK','ReleaseAPK','ReleaseAAB','GOOGLE_PLAY_BASELINE_INTERNAL')][string]$Mode='DevelopmentAPK',
 [string]$UnityExe,
 [switch]$ConfirmPlayerBuild,[switch]$AutoCacheRetry,[switch]$Clean,[switch]$Strict,
 [string[]]$BackupRoot=@(),[string[]]$InventoryRoot=@(),[switch]$ConfirmAssetRestore,[switch]$UseOpenEditor
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $ProjectPath).Path
$versionFile=Join-Path $root 'ProjectSettings/ProjectVersion.txt'
if (!(Test-Path -LiteralPath $versionFile)) { throw 'Not a Unity project.' }
if (!(Test-Path -LiteralPath (Join-Path $root 'Assets/ProjectSpark/SmartBuild/Editor/SparkSmartBuildAdvanced.cs'))) { throw 'Install V3 first.' }
if ($Action -in @('Build','Pipeline') -and !$ConfirmPlayerBuild) { throw 'Explicit -ConfirmPlayerBuild required; readiness and test gates also apply.' }
if ($Action -eq 'Heal' -and (!$ConfirmAssetRestore -or $BackupRoot.Count -eq 0)) { throw 'Heal requires -ConfirmAssetRestore and -BackupRoot pointing to a trusted Unity backup.' }
if (!$UnityExe) {
 $line=Get-Content -LiteralPath $versionFile | Where-Object { $_ -match '^m_EditorVersion:' } | Select-Object -First 1
 if (!$line) { throw 'Cannot identify editor version.' }
 $version=($line -split ':',2)[1].Trim()
 $UnityExe=Join-Path ${env:ProgramFiles} "Unity/Hub/Editor/$version/Editor/Unity.exe"
}
$UnityExe=(Resolve-Path -LiteralPath $UnityExe).Path
# Conservative guard: Unity also owns its actual project lock; never remove it.
$editorOpen=Test-Path -LiteralPath (Join-Path $root 'Temp/UnityLockfile')
if ($UseOpenEditor -and (!$editorOpen -or $Action -notin @('Audit','Investigate','Certify'))) { throw '-UseOpenEditor requires an open project and Audit, Investigate or Certify.' }
if ($editorOpen -and !$UseOpenEditor) { throw 'Unity project lock exists. Close this project normally or use -UseOpenEditor with Audit or Investigate.' }
$session=[Guid]::NewGuid().ToString('N')
$run=Join-Path $root "Builds/SparkSmartBuild/Certification/Sessions/$session"
New-Item -ItemType Directory -Path $run -Force | Out-Null
$journal=Join-Path $run 'supervisor.txt'
$lockPath=Join-Path $root 'Builds/SparkSmartBuild/supervisor.lock'
$lock=$null
function Invoke-OpenEditorAudit {
 $request=Join-Path $root 'Builds/SparkSmartBuild/editor-audit.request.json'
 if(Test-Path -LiteralPath $request) { throw 'An Editor audit request is already pending.' }
 $pending=Join-Path $run 'editor-audit.request.tmp'
 $reply=Join-Path $run 'EditorAudit.json'
 @{session=$session;mode=$Mode;strict=[bool]$Strict} | ConvertTo-Json -Compress | Set-Content -LiteralPath $pending -Encoding Ascii
 [IO.File]::Move($pending,$request)
 Add-Content -LiteralPath $journal -Value 'START OpenEditorAudit'
 $deadline=[DateTime]::UtcNow.AddMinutes(25)
 while(!(Test-Path -LiteralPath $reply)) {
  if([DateTime]::UtcNow -ge $deadline) { throw 'The open Editor did not return its audit. Check Unity compilation and the Console.' }
  Start-Sleep -Seconds 3
 }
 $data=Get-Content -LiteralPath $reply -Raw | ConvertFrom-Json
 if($data.auditProtocol -ne 3) { throw 'Unexpected audit protocol.' }
 $script:stageReport=$reply
 $script:stageExit=if($data.result -eq 'PREFLIGHT_PASSED'){0}else{2}
 Add-Content -LiteralPath $journal -Value "END OpenEditorAudit EXIT=$script:stageExit"
 Write-Host "REPORT: $reply"
 $data.findings | Where-Object {$_.severity -in @('BLOCK','WARN')} | Group-Object severity,code | ForEach-Object { Write-Host ("{0}: {1}" -f $_.Name,$_.Count) }
}
function Invoke-OpenEditorFixture([string]$Request,[string]$Value,[string]$Evidence,[string]$Completion,[int]$Minutes) {
 $requestPath=Join-Path $root $Request
 $evidencePath=Join-Path $root $Evidence
 if(Test-Path -LiteralPath $requestPath){throw "A fixture request is already pending: $requestPath"}
 $previous=if(Test-Path -LiteralPath $evidencePath){(Get-Item -LiteralPath $evidencePath).LastWriteTimeUtc}else{[DateTime]::MinValue}
 $temporary=Join-Path $run 'fixture.request.tmp'
 [IO.File]::WriteAllText($temporary,$Value)
 [IO.File]::Move($temporary,$requestPath)
 Add-Content -LiteralPath $journal -Value "START $Request"
 $deadline=[DateTime]::UtcNow.AddMinutes($Minutes)
 do {
  if([DateTime]::UtcNow -ge $deadline){throw "Timed out waiting for $Evidence"}
  Start-Sleep -Seconds 3
  $updated=Get-Item -LiteralPath $evidencePath -ErrorAction SilentlyContinue
 } until($updated -and $updated.LastWriteTimeUtc -gt $previous -and
         ((Get-Content -LiteralPath $evidencePath -Tail 6) -match $Completion))
 $copy=Join-Path $run (Split-Path $Evidence -Leaf)
 Copy-Item -LiteralPath $evidencePath -Destination $copy
 $text=Get-Content -LiteralPath $copy
 if($text -match '^FAIL '){throw "Fixture failed: $copy"}
 Add-Content -LiteralPath $journal -Value "END $Request"
 Write-Host "FIXTURE: $copy"
}
function Invoke-OpenEditorCertification {
 $scene=Join-Path $root 'Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity'
 $original=(Get-FileHash -LiteralPath $scene).Hash
 $projectVersion=((Get-Content -LiteralPath $versionFile -TotalCount 1) -split ':',2)[1].Trim()
 $checks='Reports/SmartBuild_V3/Level109_Recovery'
 Invoke-OpenEditorFixture 'Logs/Level109Recovery.request' 'verify' "$checks/EditModeAssertions.txt" '^[0-9]+/[0-9]+ Factory Edit Mode' 5
 $structure=Get-Content -LiteralPath (Join-Path $root "$checks/Campaign_Integrity_Report.json") -Raw | ConvertFrom-Json
 if($structure.registered -ne 130 -or @($structure.levels | Where-Object {$_.issue -or $_.missingScripts -or $_.missingPrefabs -or $_.missingEnabledMeshes}).Count -gt 0){
  throw 'Authored campaign structural verification failed.'
 }
 Copy-Item -LiteralPath (Join-Path $root "$checks/Campaign_Integrity_Report.json") -Destination $run
 Copy-Item -LiteralPath (Join-Path $root "$checks/Electrical_Validation.json") -Destination $run
 Invoke-OpenEditorFixture 'Logs/Level109Acceptance.request' 'saved-main-menu' 'Logs/Level109Acceptance.txt' '^Returned to Edit Mode\.$' 8
 if(!(Select-String -LiteralPath (Join-Path $run 'Level109Acceptance.txt') -SimpleMatch 'COMPLETE. Live LevelGamePlayManager evaluated all six objectives.' -Quiet)){
  throw 'The Level 109 fixture returned without official completion.'
 }
 if((Get-FileHash -LiteralPath $scene).Hash -ne $original){throw 'Saved MainMenu changed during scoped certification.'}
 @{
  scope='Checkpoint-safe existing Editor fixtures'
  unity=$projectVersion
  savedMainMenuSha256=$original
  campaignLayouts=$structure.registered
  editMode='EditModeAssertions.txt'
  playMode='Level109Acceptance.txt'
  releaseTestGateWritten=$false
 } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $run 'Scoped_Certification.json') -Encoding UTF8
}
function Invoke-UnityStage([string]$Name,[string[]]$StageArgs,[switch]$AllowBlocked) {
 $script:stageReport=$null
 $marker=$null
 $log=Join-Path $run "$Name.log"
 $metrics=Join-Path $run "$Name.resources.csv"
 $argsList=@('-batchmode','-projectPath',('"'+$root+'"'),'-buildTarget','Android','-logFile',('"'+$log+'"'))+$StageArgs
 Add-Content -LiteralPath $journal -Value "START $Name $([DateTime]::UtcNow.ToString('o'))"
 if ($Mode -eq 'GOOGLE_PLAY_BASELINE_INTERNAL') {
  $os=Get-CimInstance Win32_OperatingSystem
  if($os.FreePhysicalMemory -lt 8MB -or $os.FreeVirtualMemory -lt 12MB -or ([IO.DriveInfo]::new([IO.Path]::GetPathRoot($root))).AvailableFreeSpace -lt 30GB -or (Get-Process Unity -ErrorAction Ignore)){throw 'Close Unity normally. Require 8 GiB free RAM, 12 GiB commit headroom and 30 GiB free disk.'}
  $argsList+=@('-force-d3d11','-job-worker-count','4')
 }
 $p=Start-Process -FilePath $UnityExe -ArgumentList $argsList -PassThru -WindowStyle Hidden
 'utc,working_set_mib,private_mib,cpu_seconds' | Set-Content -LiteralPath $metrics
 $last=''; $watch=[Diagnostics.Stopwatch]::StartNew()
 while (!$p.HasExited) {
  try {
   $p.Refresh(); $now=[DateTime]::UtcNow.ToString('o'); $ws=[math]::Round($p.WorkingSet64/1MB,1); $priv=[math]::Round($p.PrivateMemorySize64/1MB,1); $cpu=[math]::Round($p.TotalProcessorTime.TotalSeconds,1)
   Add-Content -LiteralPath $metrics -Value (('{0},{1},{2},{3}' -f $now,$ws,$priv,$cpu))
   if (Test-Path -LiteralPath $log) { $tail=Get-Content -LiteralPath $log -Tail 1 -ErrorAction SilentlyContinue; if ($tail -and $tail -ne $last) { Write-Host "[$Name] $tail"; $last=$tail } }
   Write-Progress -Activity "Spark V3 / $Name" -Status "Editor PID $($p.Id) | RAM $ws MiB | $([int]$watch.Elapsed.TotalSeconds)s"
  } catch { Write-Verbose $_ }
  Start-Sleep -Seconds 2
 }
 $p.WaitForExit(); Write-Progress -Activity "Spark V3 / $Name" -Completed
 Add-Content -LiteralPath $journal -Value "END $Name EXIT=$($p.ExitCode) $([DateTime]::UtcNow.ToString('o'))"
 if (Test-Path -LiteralPath $log) {
  $marker=Select-String -LiteralPath $log -Pattern '\[Spark Build\].*\| report ([0-9_]+_[a-f0-9]{8})' | Select-Object -Last 1
  if ($marker) {
   $id=$marker.Matches[0].Groups[1].Value
   $report=Join-Path $root "Builds/SparkSmartBuild/Reports/$id.json"
   if (Test-Path -LiteralPath $report) {
    $script:stageReport=$report
    $data=Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
    Write-Host "REPORT: $report" -ForegroundColor Cyan
    $data.findings | Where-Object {$_.severity -in @('BLOCK','WARN')} | Group-Object severity,code | ForEach-Object { Write-Host ("{0}: {1}" -f $_.Name,$_.Count) -ForegroundColor Yellow }
    $data.findings | Where-Object {$_.severity -eq 'BLOCK'} | ForEach-Object { Write-Host ("BLOCK {0}: {1} | {2}" -f $_.code,$_.message,$_.action) -ForegroundColor Red }
   }
  }
 }
 if ($Name -in @('Audit','PostRecoveryAudit','Build') -and $p.ExitCode -in @(0,2)) {
  if (!$marker -or !$script:stageReport -or !(Select-String -LiteralPath $log -SimpleMatch 'SUPERVISOR_PROTOCOL 3' -Quiet)) {
   throw "$Name did not return a Smart Build V3 report. Inspect $log"
  }
 }
 if ($p.ExitCode -ne 0 -and !($AllowBlocked -and $p.ExitCode -eq 2)) { throw "$Name failed with exit $($p.ExitCode). Inspect $log" }
 $script:stageExit=$p.ExitCode
}
try {
 $lock=[IO.File]::Open($lockPath,[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
 $common=@('-sparkMode',$Mode)
 $common+='-sparkAllAssets'
 if ($Strict) {$common+='-sparkStrict'}
 if ($Clean) {$common+='-sparkClean'}
 if ($AutoCacheRetry) {$common+='-sparkAutoRetry'}
 $advanced='ProjectSpark.SmartBuild.SmartBuildAdvanced'
 $batch='ProjectSpark.SmartBuild.SparkSmartBuildBatch'
 switch ($Action) {
  'Audit' {
   if ($UseOpenEditor) {
    Invoke-OpenEditorAudit
    if($script:stageExit -ne 0) { throw "Audit is blocked. Inspect $script:stageReport" }
   } else { Invoke-UnityStage 'Audit' (@('-executeMethod',"$batch.Audit")+$common) }
  }
  {$_ -in @('Investigate','Heal')} {
   if($UseOpenEditor){ Invoke-OpenEditorAudit }
   else { Invoke-UnityStage 'Audit' (@('-executeMethod',"$batch.Audit")+$common) -AllowBlocked }
   $initialExit=$script:stageExit
   $python=Get-Command py -ErrorAction SilentlyContinue
   $prefix=@('-3')
   if (!$python) { $python=Get-Command python -ErrorAction SilentlyContinue; $prefix=@() }
   if (!$python) { throw 'Recovery requires Python 3.9+ (py or python on PATH).' }
   $helper=Join-Path $PSScriptRoot 'Recover-Assets.py'
   $recoveryArgs=@($helper,'--project',$root,'--report',$script:stageReport)
   if(!$UseOpenEditor) { $recoveryArgs+=@('--log',(Join-Path $run 'Audit.log')) }
   foreach($b in $BackupRoot) { $recoveryArgs+=@('--backup',$b) }
   if ($InventoryRoot.Count -eq 0) { $InventoryRoot=@((Join-Path (Split-Path $root) 'Creation'),(Join-Path $root 'Assets')) }
   foreach($b in $InventoryRoot) { $recoveryArgs+=@('--inventory',$b) }
   if ($Action -eq 'Heal') { $recoveryArgs+='--apply' }
   & $python.Source @prefix @recoveryArgs
   if ($LASTEXITCODE -ne 0) { throw 'Recovery investigation failed. No player build requested.' }
   if ($Action -eq 'Heal') { Invoke-UnityStage 'PostRecoveryAudit' (@('-executeMethod',"$batch.Audit")+$common) }
   elseif ($initialExit -ne 0) { Write-Host 'Investigation completed; project audit remains BLOCKED. Review recovery report.' -ForegroundColor Yellow }
  }
  'Recover' { Invoke-UnityStage 'Recovery' @('-executeMethod',"$batch.Recover") }
  {$_ -in @('Certify','Pipeline')} {
   if($UseOpenEditor){
    Invoke-OpenEditorCertification
    break
   }
   # These are editor-hosted test modes. No player platform value, no -quit.
   Invoke-UnityStage 'SnapshotBefore' @('-executeMethod',"$advanced.BeginTests",'-sparkSession',$session,'-sparkMode',$Mode)
   foreach($platform in @('EditMode','PlayMode')) {
    $xml=Join-Path $run "$platform.xml"
    Invoke-UnityStage $platform @('-runTests','-testPlatform',$platform,'-testResults',('"'+$xml+'"'))
    if (!(Test-Path -LiteralPath $xml)) { throw "$platform produced no result XML." }
   }
   Invoke-UnityStage 'SnapshotAfter' @('-executeMethod',"$advanced.FinishTests",'-sparkSession',$session)
   if ($Mode -eq 'GOOGLE_PLAY_BASELINE_INTERNAL') {
    Invoke-UnityStage 'Audit' (@('-executeMethod',"$batch.Validate")+$common) -AllowBlocked
    if ($script:stageExit -ne 0) { throw 'Baseline build gates remain blocked. Test evidence and preflight report are separate.' }
   } else {
    Invoke-UnityStage 'Audit' (@('-executeMethod',"$batch.Audit")+$common)
   }
   if ($Action -eq 'Pipeline') { Invoke-UnityStage 'Build' (@('-executeMethod',"$batch.Build",'-sparkConfirmPlayerBuild')+$common) }
  }
  'Build' { Invoke-UnityStage 'Build' (@('-executeMethod',"$batch.Build",'-sparkConfirmPlayerBuild')+$common) }
 }
 Add-Content -LiteralPath $journal -Value 'COMPLETED'
 Write-Host "Completed $Action. Session: $run" -ForegroundColor Green
} catch {
 Add-Content -LiteralPath $journal -Value "FAILED: $($_.Exception.Message)"
 throw
} finally { if ($null -ne $lock) { $lock.Dispose() } }
