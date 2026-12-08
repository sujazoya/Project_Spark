[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$ReportPath,[string]$ApkSigner,[string]$JarSigner)
$ErrorActionPreference='Stop'
$r=Get-Content -LiteralPath $ReportPath -Raw | ConvertFrom-Json
if ($r.result -ne 'SUCCEEDED' -or !$r.output -or !$r.sha256 -or !$r.testSession) { throw 'Not a successful V2 gated artifact report.' }
$artifact=(Resolve-Path -LiteralPath $r.output).Path
if ((Get-FileHash -LiteralPath $artifact -Algorithm SHA256).Hash -ne $r.sha256) { throw 'Artifact SHA256 mismatch.' }
$ext=[IO.Path]::GetExtension($artifact).ToLowerInvariant()
if ($ext -eq '.apk') {
 if (!$ApkSigner) { throw 'Supply Android SDK build-tools apksigner.bat via -ApkSigner.' }
 & $ApkSigner verify --verbose --print-certs $artifact
 if ($LASTEXITCODE -ne 0) { throw 'APK signature verification failed.' }
} elseif ($ext -eq '.aab') {
 if (!$JarSigner) { throw 'Supply JDK bin jarsigner.exe via -JarSigner.' }
 & $JarSigner -verify -verbose -certs $artifact
 if ($LASTEXITCODE -ne 0) { throw 'AAB JAR signature check failed.' }
 # jarsigner can return success for unsigned JARs; independently require a signature block and SF file.
 Add-Type -AssemblyName System.IO.Compression.FileSystem
 $zip=[IO.Compression.ZipFile]::OpenRead($artifact)
 try {
  $sf=@($zip.Entries | Where-Object { $_.FullName -match '^META-INF/[^/]+\.SF$' })
  $block=@($zip.Entries | Where-Object { $_.FullName -match '^META-INF/[^/]+\.(RSA|DSA|EC)$' })
  if (!$sf.Count -or !$block.Count) { throw 'No JAR signature entries found.' }
 } finally { $zip.Dispose() }
} else { throw 'Unsupported output extension.' }
Write-Host 'Artifact hash and signature tooling checks completed. Certificate identity, trust, device behavior and store policy still require independent verification.' -ForegroundColor Green
