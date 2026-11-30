
param(
    [string]$ApkPath = 'Reports/Grand_Omega_V19/Build/ProjectSpark-Grand-Omega-V19-Android-Development.apk',
    [string]$ReportPath = 'Reports/Grand_Omega_V19/Evidence/Android_APK_Inspection.txt'
)
$ErrorActionPreference = 'Stop'
$apk = (Resolve-Path -LiteralPath $ApkPath).Path
$sdk = 'C:/Program Files/Unity/Hub/Editor/6000.3.19f1/Editor/Data/PlaybackEngines/AndroidPlayer'
$build = Join-Path $sdk 'SDK/build-tools/36.0.0'
$result = New-Object System.Collections.Generic.List[string]
$result.Add("APK bytes: $((Get-Item -LiteralPath $apk).Length)")
$result.Add("SHA-256: $((Get-FileHash -LiteralPath $apk).Hash)")
$badging = & (Join-Path $build 'aapt.exe') dump badging $apk
if ($LASTEXITCODE) { throw "aapt badging failed ($LASTEXITCODE)" }
foreach ($line in $badging) {
    if ($line -match '^(package:|sdkVersion:|targetSdkVersion:|launchable-activity:|native-code:|uses-permission:.*RECORD_AUDIO)') {
        $result.Add($line)
    }
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($apk)
try {
    $libs = @($archive.Entries | Where-Object FullName -Match '^lib/[^/]+/.+\.so$')
    $arch = @($libs | ForEach-Object { $_.FullName.Split('/')[1] } | Sort-Object -Unique)
    if ($arch.Count -ne 1 -or $arch[0] -ne 'arm64-v8a') { throw "Unexpected APK ABI set: $($arch -join ', ')" }
    if (!($libs | Where-Object FullName -eq 'lib/arm64-v8a/libil2cpp.so')) { throw 'Missing ARM64 IL2CPP library.' }
    $result.Add('PASS only arm64-v8a and the IL2CPP library are present.')
    $piper = @($archive.Entries | Where-Object FullName -Match 'Piper/.+\.exe$')
    if ($piper.Count) { $result.Add("Existing inert Piper desktop payloads in StreamingAssets: $($piper.Count). Android voice is platform-native.") }
} finally { $archive.Dispose() }
$signature = & (Join-Path $sdk 'OpenJDK/bin/java.exe') -Xmx256m -jar (Join-Path $build 'lib/apksigner.jar') verify --verbose $apk
if ($LASTEXITCODE) { throw "APK signature verification failed ($LASTEXITCODE)" }
foreach($line in $signature){ $result.Add($line) }
$devices = & (Join-Path $sdk 'SDK/platform-tools/adb.exe') devices -l
foreach($line in $devices){ $result.Add($line) }
$result | Set-Content -LiteralPath $ReportPath -Encoding UTF8
$result

