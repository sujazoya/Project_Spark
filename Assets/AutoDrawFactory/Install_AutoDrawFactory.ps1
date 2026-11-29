param([string]$ProjectRoot = 'D:\Project_Spark_Master_Project\Project_Spark')
$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot 'Assets\ProjectSpark\AutoDrawFactory'
$destination = Join-Path $ProjectRoot 'Assets\ProjectSpark\AutoDrawFactory'
if (!(Test-Path (Join-Path $ProjectRoot 'Assets'))) { throw "Unity project Assets folder missing: $ProjectRoot" }
if (!(Test-Path $source)) { throw "Package directory missing: $source" }
Write-Host 'Installing Project Spark Auto Draw Factory v22.1...' -ForegroundColor Cyan
if (Test-Path $destination) {
    $timestamp = Get-Date -Format 'yyyyMMdd_HHmmss'
    $backup = Join-Path $ProjectRoot ("AutoDrawFactory_Backup_" + $timestamp)
    Copy-Item -LiteralPath $destination -Destination $backup -Recurse -Force
    Write-Host "Existing Factory source backed up at: $backup"
}
New-Item -ItemType Directory -Path $destination -Force | Out-Null
Copy-Item -Path (Join-Path $source '*') -Destination $destination -Recurse -Force
Write-Host "Installed Factory files to $destination" -ForegroundColor Green
Write-Host 'Open Unity, run Project Spark > SUPER AI > Auto Draw Factory > Open Dashboard.'
Write-Host 'See INSTALL.md for the optional SparkProExecutive command-router integration.'
Write-Host 'No scene/Level 20/prefab/legacy plan/user checkpoint was deliberately modified.'
