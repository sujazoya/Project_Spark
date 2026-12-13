# Project Spark final release blocker repair

## TV model

**Completed.** The approved Mission Planning Display now occupies the missing TV slot in `sci-fi-TEXTURE.prefab`. The original model GUID `b6072214267a2764cbdc0ea13703123a` was absent from the project, Git recovery search and asset archives. The replacement uses the existing separate housing and UV-mapped screen meshes, black and titanium housing materials, and the existing URP screen material. The housing is fitted to 3.80 m wide and the screen to 3.50 by 1.77 m, with its surface behind the effect origins. The exact original proportions were unavailable, so the fit uses the authored pivot and the existing VFX placement. [Repaired prefab](<../../Assets/My_Assets/_Project_Spark/VFX Graph/VFX/sci-fi-TEXTURE/sci-fi-TEXTURE.prefab>) · [Prior archive search](../SmartBuild_V3/Final_Blockers/Archive_Search.json)

Unity 6000.3.19f1 imported and instantiated the exact installed serialization in a disposable project. All three mesh sections resolved with UVs, all materials had supported shaders, and both enabled VFX components referenced their original graphs. The prefab GUID, TV child Transform file ID, and all ten authored objects and components outside the replaced subtree were preserved. The Unity scene render shows the installed display, including its existing screen artwork. Continuous VFX playback in gameplay was outside this targeted check. [Unity render](Evidence/TV_Installed_Unity_Preview.png) · [Final import assertions](Evidence/TV_Unity_Final_Import.txt) · [Fit measurements](Evidence/TV_Unity_Verification.txt)

The original prefab and metadata are backed up under `SparkLocalBackups/TVRepair-20261212`. SHA-256 checks cover the installed prefab, MainMenu, the Level 20 layout, the Spark AI prefab and ProjectSettings. [Before and after hashes](Evidence/Final_Blocker_After.csv)

## Android signing

**Located.** The configured Unity path `{inproject}: Assets/Game_Details/Key/spark_key.keystore` resolves to the existing project keystore. Two existing copies have the same SHA-256 as the configured file. The earlier missing-file finding came from treating the project-relative path token as part of the filename. Custom signing and an alias are configured. Authenticated signing requires local credentials and an authorized release step.

## Lightweight gameplay and input check

The saved MainMenu references the native gameplay controller, the Input System UI module and both action assets. The UI action asset includes touchscreen position and press. Android workbench touches use `SparkBenchPointer`. Existing evidence covers native Level 1 wiring, safe arm retraction and the official objective result. The practical release pass passed seven Unity Edit Mode assertions for Spark Live pointer ownership. Physical Android touch, audio and suspend/resume remain for the authorized device smoke test. [Native gameplay](../Spark_Master_Certification/Continuation_V2.md) · [Pointer regression](Evidence/Practical_SparkLive_Pointer_After.txt)

## Smart Build release preflight

**Blocked on six findings, down from seven.** The fresh Unity 6000.3.19f1 Release AAB preflight cleared the missing TV model GUID. SDK, NDK, JDK and Gradle passed the installed-tool checks. Signing configuration passed the presence checks. The audit emitted 16 warnings and no C# compiler errors. [Before repair](../../Builds/SparkSmartBuild/Reports/20261212_175526_566_7956a8b2.json) · [After repair](../../Builds/SparkSmartBuild/Reports/20261212_181905_055_c902aed8.json)

| Remaining release gate | Finding |
| --- | --- |
| Saved MainMenu references | Three blocking findings report serialized-object counts of 2, 1 and 1. The saved scene was protected during the TV fit. |
| Ability approval | Missing or stale for the current source fingerprint. |
| Finalization approval | Missing or stale for the current source fingerprint. |
| Unity test evidence | The preflight could not find current `Builds/SparkSmartBuild/Certification/tests.json`. Both Edit Mode and Play Mode evidence are required. |

Resolve the saved MainMenu references, generate fresh Unity test evidence and review the resulting revision through **Project Spark → Smart Build → Build Command Center**. Authenticated signing and the Android device smoke test follow separate authorization. This pass ran asset verification and preflight only.

The next preflight cleared all three MainMenu reference findings and verified both TV effects in Play Mode. [Current pre-build verification](PreBuild/Final_PreBuild_Verification.md)
