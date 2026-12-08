param([Parameter(Mandatory=$true)][string]$ProjectPath)
$ErrorActionPreference='Stop'
$project=(Resolve-Path -LiteralPath $ProjectPath).Path
if (!(Test-Path -LiteralPath (Join-Path $project 'ProjectSettings\ProjectVersion.txt'))) { throw 'Not a Unity project' }
if (Get-Process Unity -ErrorAction SilentlyContinue) { throw 'Save and close Unity before installing.' }
foreach ($row in (Import-Csv -LiteralPath (Join-Path $PSScriptRoot 'Documentation\SourceCompatibility.csv'))) {
  $path = Join-Path $project $row.RelativePath
  if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Required source missing: $path" }
  if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $row.SHA256) { throw "Source differs from exported snapshot: $path. Re-export before installing." }
}
$relative='Assets\ProjectSpark\GlobalServices\NativeProgression' 
$source=Join-Path $PSScriptRoot $relative
$dest=Join-Path $project $relative
$files=@(Get-ChildItem -LiteralPath $source -Recurse -File)
if ($files.Count -eq 0) { throw 'Source missing' }
$pending=@()
foreach ($f in $files) {
  $r=$f.FullName.Substring($source.Length+1); $target=Join-Path $dest $r
  if(Test-Path -LiteralPath $target) {
    if (!(Test-Path -LiteralPath $target -PathType Leaf) -or (Get-FileHash -LiteralPath $target).Hash -ne (Get-FileHash -LiteralPath $f.FullName).Hash) { throw "Conflict: $target (no files changed)" }
  } else { $pending += $f }
}
if (Get-Process Unity -ErrorAction SilentlyContinue) { throw 'Unity reopened; cancelled.' }
$written=New-Object 'System.Collections.Generic.List[string]'
try {
  foreach ($f in $pending) {
    $target=Join-Path $dest ($f.FullName.Substring($source.Length+1))
    New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
    [IO.File]::Copy($f.FullName,$target,$false); $written.Add($target)
    if ((Get-FileHash -LiteralPath $target).Hash -ne (Get-FileHash -LiteralPath $f.FullName).Hash) {throw 'File verification failed'}
  }
} catch { foreach($t in $written){Remove-Item -LiteralPath $t -ErrorAction SilentlyContinue}; throw }
Write-Host "Installed $($written.Count) new files; no existing files overwritten." -ForegroundColor Green
Write-Host 'Open Unity > Project Spark > Global Services > Native Progression V3.1. Run audit and tests. No player builds.'
