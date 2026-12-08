param([string]$Python='python',[string]$FFmpeg='ffmpeg')
$ErrorActionPreference='Stop'
& $Python --version
if($LASTEXITCODE -ne 0){throw 'Python unavailable'}
& $Python -c 'import sys; assert sys.version_info >= (3,9), "Python 3.9+ required"'
if($LASTEXITCODE -ne 0){throw 'Python version too old'}
& $FFmpeg -hide_banner -version
if($LASTEXITCODE -ne 0){throw 'FFmpeg unavailable'}
& $FFmpeg -hide_banner -encoders 2>&1 | Select-String 'libx264'
Write-Host 'Check that libx264 is listed. Production requires a trusted FFmpeg build.'
