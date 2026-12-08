# Google Play Games SDK recovery

## Why the provider stayed missing

Unity's interactive package window repeatedly threw a `NullReferenceException` in `PackageImportTreeView.RecursiveComputeEnabledStateForFolders`. The noninteractive attempts reported completion or exited successfully, but there was no Google Play Games source tree, UPM registration, or loaded `PlayGamesPlatform` type afterward. The combined Identity V2 check also hid the distinction between an available Firebase Auth assembly and a missing Play Games SDK.

The local 3,417,111-byte archive has SHA-256 `1b0ecc5e2fd5437e1c26863f63367f5c983452afc4eeae8a1e5dcaa07b9e7518`, identical to the digest on Google's release asset. Its 109 pathname entries contain a conventional `Assets` distribution, with an embedded package manifest at `Assets/GooglePlayGames/com.google.play.games/package.json` and runtime and Editor assembly definitions. The same release also contains a nested 2.2.0 archive and EDM 1.2.182. Its package manifest identifies version 2.3.0, while `PluginVersion.cs` still reports 2.1.0 and an Editor marker carries 2.2.1. Those mismatched internal strings are present in the verified release payload. The precise trigger for Unity's import-window exception was not reproduced independently. [Google Play Games v2.3.0 release](https://github.com/playgameservices/play-games-plugin-for-unity/releases/tag/v2.3.0)

## Recovery

The controlled extraction validated Windows path segments, expected roots, unique paths, archive metadata GUIDs, existing destination content, and GUID collisions in Assets, Packages, and the package cache. It added 161 files, including original metadata, without replacing existing assets. It excluded the bundled older EDM and the nested installer, whose manifest identifies version 2.2.0 and contains 114 paths. It retained EDM 1.2.190 and left the UPM manifests alone. Unity and EDM normalized importer metadata during refresh. All 89 incoming GUIDs matched the official archive after import. The final manifest records both the archive and installed hashes. `ArchiveContents.csv` records each primary archive entry.

The Identity settings asset contained a leading space in its Firebase project ID. The corrected ID matches both the existing Firebase client configuration and its generated Android resources. Compilation switches and staging permission are independent. Firebase-only staging can use anonymous authentication without enabling the Play Games adapter. Play Games linking requires a separate enabled service and the local Android setup.
