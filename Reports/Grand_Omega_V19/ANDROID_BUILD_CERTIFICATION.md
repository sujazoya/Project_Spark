# Android ARM64 build certification

**Packaging stopped at the user's direction.** The attempted APK was blocked by the existing reviewed-plan safety gate. The staged Unity 6000.3.19f1 project imported the Android assets and entered the ARM64 IL2CPP build with saved Bootstrap and MainMenu. Preprocess stopped at `Level_001_NativeWiring_Reviewed` with “Authored layout or definition changed after review.” Unity reported 2 build error entries for the same failed gate and emitted no APK.

The active Editor first presented an unsaved MainMenu prompt. The subsequent attempt used a separate saved-project snapshot and left the open scene available. SHA-256 matched across the live and staged Level 1 definition, prefab and production plan. The saved Level 1 prefab already includes a newly authored `SparkResistorBurn` component and revised serialized fields. The old review remains associated with revision `3F776F386D2B6A965B048BD32867D2BA7E76AB1A7F46FE67E616779796A71DCF`. The staged native validation calculated `9FCC75FD618ADBE71477FC568CCB673883AE473B527A5E3E2DEBBE7A7407DF39` for the current Level 1. Level 20's stored revision still validates. The native build validator and approvals were left intact.

ADB listed no connected device. Touch, recognized on-device speech, graphics output, and device performance remain unverified. Android's existing on-device recognition and permissions remain separate from the Windows Vosk installation.

[Unity build result](Evidence/Android_Batch_Build.txt) · [Full batch log](Evidence/Android_Batch_Unity.log) · [Authored change](Evidence/Level_001_Authored_Revision.diff) · [Stored revision check](Evidence/Native_Stored_Review_Status.csv) · [Device query](Evidence/ADB_Devices.txt)

