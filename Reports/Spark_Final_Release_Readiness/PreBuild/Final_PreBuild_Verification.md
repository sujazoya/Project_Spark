# Project Spark final pre-build verification

## MainMenu

The three Smart Build findings were four missing sprite references. Unity identified the owners in the saved scene. The original PNGs and Unity import metadata came from Git revision `e23e19d` and are installed under `Assets/ProjectSpark/AAAArchitecture/MainMenuSprites`. Restoring the original GUIDs preserves the scene serialization, sprite tint, fill configuration and sliced border.

| Saved owner | Restored asset |
| --- | --- |
| Legacy gameplay panel, Image | `GameplayPanelFrame.png` |
| Legacy level-select button and active HUD fill bar | `MenuButtonAndStatusFill.png` |
| Active multimeter display background | `MultimeterDisplay.png` |

Unity 6000.3.19f1 passed the focused Edit Mode test. It checked the exact four owners, original GUIDs, Sprite local ID `21300000` and zero unresolved serialized object references across the saved scene. [Before](MainMenu_EditMode_Diagnostic.txt) · [Provenance and SHA-256](MainMenu_Sprite_Recovery.json) · [Test result](MainMenu_EditMode.xml)

## TV and VFX playback

The Play Mode test instantiated the repaired prefab in the disposable project and let both original graphs start through their authored `OnPlay` settings. With an active camera render target, the texture graph reached six live particles and the line graph reached twenty. The capture shows both effects over the installed display. The first batch attempt did not observe particles with its untargeted camera. The retry used a real camera target and passed. [First attempt](TV_PlayMode.xml) · [Passing result](TV_PlayMode_Retry.xml) · [Particle readings](TV_PlayMode_Observations.txt) · [Unity capture](TV_PlayMode.png)

Both focused tests ran under the disposable Unity identity. Their XML is scoped evidence and does not satisfy the production fingerprint-bound Smart Build test receipt. The assessed change is the sprite asset restoration. Existing native Level 1 and Spark Live pointer results cover separate gameplay behavior. [Test sources](TestSources) · [Native gameplay](../../Spark_Master_Certification/Continuation_V2.md) · [Pointer verification](../Evidence/Practical_SparkLive_Pointer_After.txt)

## Android configuration

The existing Smart Build default is **DevelopmentAPK**, with the base Android target, a single development artifact, and Bootstrap followed by MainMenu. Android uses ARM64, IL2CPP, API 25 minimum and API 36 target. Unity's bundled SDK includes Android API 36 and Build Tools 36.0.0. The bundled NDK is 27.2.12479018 and Gradle is 9.1.0. The installed keystore parsed as PKCS12 in Unity's bundled OpenJDK. It lists the configured alias as a key entry. [Local signing metadata](Android_Signing_Metadata.txt)

## Final Smart Build preflight

**DevelopmentAPK preflight is blocked on three findings.** The fresh Android audit reports zero MainMenu reference blockers and zero missing TV model findings. Android build support, the scene order, SDK, NDK, OpenJDK and Gradle cleared the preflight. [Smart Build report](../../../Builds/SparkSmartBuild/Reports/20261212_185539_910_a04bb6a3.json)

| Classification | Finding |
| --- | --- |
| Critical | Current revision-bound `Builds/SparkSmartBuild/Certification/tests.json` is missing. The two scoped tests are attached and the standard Smart Build certification receipt is still required. |
| Developer approval | **Approve abilities** must be reviewed and recorded for the current fingerprint. |
| Developer approval | **Approve finalization** is a second attestation for the same fingerprint. |
| Noncritical in this audit | Ten warnings remain. These cover four unresolved-object and four missing-script findings on assets of unconfirmed runtime reachability, one compiler watcher status, and 17 GiB free on the project drive. The Editor reached preflight without C# compiler errors. |
| Signing | Private-key access and certificate signature verification await the developer at the local masked password prompt. The checker uses the bundled OpenJDK and performs an in-memory signature check. [Local checker](CheckAndroidKey.ps1) |

Use the review packet in **Project Spark → Smart Build → Build Command Center → Readiness Gates** to evaluate the two approval gates. Any artifact and physical device smoke test require separate build authorization. [Developer review packet](Developer_Approval_Evidence.md)

Asset and save fingerprints match for the saved MainMenu, Level 20, the Spark AI prefab, ProjectSettings and all 18 files in the local production save directory. [Protected asset fingerprints](Project_Before_Audit.csv) · [Production save before](Production_Save_Before.json) · [Production save after](Production_Save_After.json)
