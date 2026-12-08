# Project Spark global services SDK recovery

## Unity Editor verification

| Check | Result |
| --- | --- |
| Google Play Games SDK | Official 2.3.0 release installed with original source paths and GUIDs. Runtime and Editor assemblies loaded. |
| Google Play Games v2 APIs | `ManuallyAuthenticate` and `RequestServerSideAccess` detected. The Android Setup window opened. |
| Firebase Auth | Existing Auth and App binaries match the local 14.2.0 distribution. The Android config matches Spark's package and generated runtime resources. |
| Unity 6000.3.19f1 | Editor compilation succeeded with Android selected and both adapter symbols active. Zero C# errors in the recorded SDK session. The vendor SDK emits deprecation warnings. |
| Spark Identity V2 | Firebase and Play Games compile and are reported independently. Staging permission stayed disabled. The Play Games app ID and web client ID await local staging setup. |
| Android dependencies | EDM Force Resolve updated the active templates. A dependency-only Android Gradle run resolved 88 unique Maven artifacts. The subsequent scan found zero duplicate classes across those artifacts and the Play Games support AAR. |
| Existing tests | V1 foundation **11/11**, V1.5 Android platform **15/15**, V2 identity policy **12/12**. |
| Play Mode | Offline guest creation and lookup passed. The Editor cloud guard rejected initialization and released the operation lock. The isolated guest preference was restored. |
| Existing project | MainMenu's saved SHA-256 and open Edit Mode state matched before and after the Play Mode fixture. No gameplay or native save mechanism was edited for this recovery. |

The SDK Installer exposes verification and adapter compilation separately from the Identity Control Center's staging approval. Verification records are in [UnityCompilationReport.txt](UnityCompilationReport.txt) and [IdentityVerification.txt](IdentityVerification.txt). Archive inventory, final digests, backups, and rollback instructions are in [ArchiveContents.csv](ArchiveContents.csv), [ModifiedFiles.csv](ModifiedFiles.csv), and [BackupManifest.json](BackupManifest.json).

## Remaining certification

Live sign-in and anonymous account linking require the approved staging credentials, signing identity, and a signed Android device test. Follow [RemainingManualSteps.md](RemainingManualSteps.md) in a separately authorized phase. No APK, AAB, production activation, or save migration was performed.
