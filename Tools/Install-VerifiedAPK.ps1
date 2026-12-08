[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$ReportPath,[Parameter(Mandatory=$true)][string]$AdbPath,[string]$Serial,[switch]$ConfirmInstall)
$ErrorActionPreference='Stop'
if (!$ConfirmInstall) { throw 'Explicit -ConfirmInstall is required. Installation changes the connected device.' }
$r=Get-Content -LiteralPath $ReportPath -Raw | ConvertFrom-Json
if ($r.result -ne 'SUCCEEDED' -or !$r.output -or !$r.sha256 -or [IO.Path]::GetExtension($r.output) -ne '.apk') { throw 'A successful APK report with checksum is required.' }
if (!(Test-Path -LiteralPath $r.output) -or !(Test-Path -LiteralPath $AdbPath)) { throw 'APK or adb executable not found.' }
if ((Get-FileHash -LiteralPath $r.output -Algorithm SHA256).Hash -ne $r.sha256) { throw 'Artifact checksum mismatch.' }
$lines=@(& $AdbPath devices)
if ($LASTEXITCODE -ne 0) { throw 'adb devices failed.' }
$devices=@($lines | ForEach-Object { if ($_ -match '^([^\s]+)\s+device\s*$') { $Matches[1] } })
if (!$Serial) { if ($devices.Count -ne 1) { throw 'Connect exactly one authorized device or supply -Serial.' }; $Serial=$devices[0] }
if ($devices -notcontains $Serial) { throw 'Selected device not authorized or not connected.' }
& $AdbPath -s $Serial install -r $r.output
if ($LASTEXITCODE -ne 0) { throw 'APK installation failed. No automatic uninstall or data deletion performed.' }
Write-Host 'APK installed. Run gameplay/device smoke tests before release.' -ForegroundColor Green
