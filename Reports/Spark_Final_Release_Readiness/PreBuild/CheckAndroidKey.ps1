$project = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))
$unityJava = Join-Path ${env:ProgramFiles} 'Unity/Hub/Editor/6000.3.19f1/Editor/Data/PlaybackEngines/AndroidPlayer/OpenJDK/bin/java.exe'
$settings = Join-Path $project 'ProjectSettings/ProjectSettings.asset'
$aliasEntry = Select-String -LiteralPath $settings -Pattern '^  AndroidKeyaliasName:\s+(\S+)\s*$'
$storeEntry = Select-String -LiteralPath $settings -Pattern "^  AndroidKeystoreName: '\{inproject\}: ([^']+)'$"
if (!$aliasEntry -or !$storeEntry) { throw 'Unity is missing the configured project-relative keystore or alias.' }
& $unityJava (Join-Path $PSScriptRoot 'CheckAndroidKey.java') (Join-Path $project $storeEntry.Matches[0].Groups[1].Value) ($aliasEntry.Matches[0].Groups[1].Value) (Join-Path $PSScriptRoot 'Android_Signing_Authentication.txt')
