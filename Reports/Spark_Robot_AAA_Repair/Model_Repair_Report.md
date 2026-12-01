# Spark robot model V5.1 repair

30 November 2026 · Unity 6.3 LTS `6000.3.19f1` · MainMenu · URP

## Model audit and repair

| Upgrade | Verified state |
| --- | --- |
| AAA V4 Reference HD Rebuild | The high-density spherical shell, close-fitting armor, visor, lower sensor, thruster and continuous arm sleeves were present in the active model. The repair reused those assets. |
| AAA V5 Hand Refinement | The current robot already held all 64 generated shoulder, cuff, palm and finger mesh references. Twelve redundant renderers were hidden. |
| AAA V5.1 Readability Hotfix | The installed Editor script matched the package SHA-256 before this repair. Editor-side `MeshUtility.AcquireReadOnlyMeshData` handles imported meshes that are unreadable at runtime. Play Mode counted 30 such V5 meshes and zero enabled mesh renderers with a missing mesh in the audited rig. |

The earlier `Missing/unreadable mesh: L_Shoulder_Hub_Outer` came from conflating runtime mesh readability with Editor mesh access. The Editor tool now accepts an already-refined rig, resolves original mesh data from the named OBJ imports and reuses the same generated slots for repeated applications. A deliberately cleared shoulder reference resolved to the existing asset on a temporary prefab instance. The original V4 source meshes also resolved for restoration. The repair left model importer settings and generated mesh asset GUIDs intact. [Editor validation](Evidence/Editor_Validation.txt) · [Input hashes](Evidence/Baseline_Hashes.csv)

The separate runtime defect was in `Spark AI.prefab`. Four removed inherited LOD roots and empty original joint references left the V5 presentation without its native hand driver. The exact four inherited roots and original serialized joint and binding references were restored. The replacement bridge can also resolve missing references through the existing `SparkProCharacter`. MainMenu Play Mode found one native arm controller, two distinct original wrists, four inherited LOD rigs and native collision enabled. The V4 shell and V5 hands were the active presentation. [Initial Play Mode failure](Evidence/Baseline_PlayMode.txt) · [Original-rig verification](Evidence/Native_Binding_PlayMode.txt)

The sleeve anchors now follow the original pose within the same frame and terminate at the cuffs. Existing finger meshes flex at the knuckles using the original grip closure. The presentation updates preserve the original wrist rotation and follow the native grip point. All visible articulation uses the existing visual pieces. Gameplay pivots, contacts, colliders, IK, tool ownership and circuit interfaces remain with their native components.

## Materials and mesh validation

| Part | Per side | Verified Unity material |
| --- | ---: | --- |
| Compact shoulder hub | 1,010 vertices | `V4_Pearl`, URP Lit |
| Tapered palm core | 221 vertices | `V4_Pearl`, URP Lit |
| Wrist cuff | 722 vertices | `V4_Titanium`, URP Lit |

The retained pearl armor uses metallic `0.10` and smoothness `0.70`. The titanium uses metallic `0.62` and smoothness `0.71`. The existing visor shader receives eye opening and voice shape from the original character. The lower camera lens and cyan details are visible in the captures. The retained thruster material is driven by native flight state. The visual repair did not replace animation assets or introduce a new arm driver. [Play Mode mesh and material trace](Evidence/Final_PlayMode.txt)

## Unity verification

Unity compiled the runtime and Editor scripts successfully. The Play Mode fixture ran in the existing MainMenu, with original arm collision enabled. The extended screenshot uses a clear temporary space inside that Play Mode session. Temporary studio lights and an isolated camera produced the images. The fixture restored renderer layers after each capture and returned the Editor to Edit Mode. [Unity compilation evidence](Evidence/Unity_Compile_Evidence.txt)

Both arms reached `5.940 m` out of the configured `6.000 m`, settled with reported grip errors of `0.0000 m`, and returned to rest. The wrist orientations changed by `163.2°` on the left and `152.7°` on the right, with `0.00°` displayed visual error at extension. The left arm also safely returned after an interrupted extension. A native right-hand pinch reached `0.850` closure with `59.5°` of visible index fingertip flexion. The native `Ah` viseme drove a `0.280` visor voice opening. [Final Play Mode trace](Evidence/Final_PlayMode.txt)

The Level 1 Assisted test used a single wire from the current authored mission, `Battery_positive → Register_Input`. The saved plan failed its authored revision check. The fixture created a one-step review in memory and restored the original plan cache afterward. The original hand held the cable, the native player tool registered the connection, the Hub reported `Completed` for the single step, and both original arms returned to rest. This was a one-wire smoke test. The saved production plan hash matched before and after the fixture. [Final Play Mode trace](Evidence/Final_PlayMode.txt)

The Level 12 shelf test twice picked up the authored `220 Ω` resistor and stopped at the held-part guard during the walking carry transition. The native shelf performer now keeps its walking grip target above the measured tabletop and advances toward each target in steps bounded by the existing grip travel limit. The final test carried and installed the same stock item, recorded one native placement and verified both live terminal bindings on that item. The cancellation test returned the held resistor to storage, cleared the destination and released the original arm. These isolated tests authorized the existing shelf performer and used the native supply API to isolate power. [First attempt](Evidence/Native_Component_PlayMode.txt) · [Reproduction](Evidence/Native_Component_Retry_PlayMode.txt) · [Verified placement](Evidence/Native_Component_Final_PlayMode.txt) · [Verified cancellation](Evidence/Native_Component_Cancel_Final_PlayMode.txt)

ATLAS was run on Level 2 against the authored `Resistor_1K`. Its original right-hand withdrawal hit the resistor in one run and `bread-board` in the last run, both on `SparkInteractable`. Cancellation delegated recovery to OMEGA. The native `0.0220 m` clearance probe still reported an obstruction and the fixture could not verify physical rest. Circuit topology stayed unchanged. The collision protection remains active. [ATLAS reproduction](Evidence/ATLAS_Reproduction_PlayMode.txt) · [Final Play Mode trace](Evidence/Final_PlayMode.txt)

The fixture used the existing campaign progression and reward switches to isolate the test. The authored progression checkpoint matched afterward. All four known Level 20 definition, layout and plan files matched their initial SHA-256 hashes. The MainMenu scene on disk had a separate change before the first fixture ran. The repair saved its model and binding changes in the shared robot prefab and the fixtures did not save the scene. [Protected files](Evidence/Protection.txt) · [Before and after checkpoints and logs](Evidence/)

## Unity captures

| View | Capture |
| --- | --- |
| Front | [Front](Screenshots/Final/Front.png) |
| Rear | [Rear](Screenshots/Final/Rear.png) |
| Left side | [Left](Screenshots/Final/Left.png) |
| Right side | [Right](Screenshots/Final/Right.png) |
| Three-quarter | [Three-quarter](Screenshots/Final/Three_Quarter.png) |
| Shoulder close-up | [Shoulder](Screenshots/Final/Shoulder.png) |
| Hand close-up | [Hand](Screenshots/Final/Hand.png) |
| Near-maximum extension | [Extended arms](Screenshots/Final/Extended.png) |
| Right-hand pinch | [Gripping](Screenshots/Final/Gripping.png) |
| Speaking pose | [Speaking](Screenshots/Final/Speaking.png) |

The [earlier captures](Screenshots/Before/) show the V5 presentation before restoring the original motion bindings. The [baseline trace](Evidence/Baseline_PlayMode.txt) records the native binding failure before that repair.

## Editor operations and changed files

Use `Project Spark > Robot Visual V5` in the Unity Editor to audit the selected robot, apply V5, repair missing mesh references, validate both hands or restore the V4 shoulder and hand meshes. Apply and restore use scene or prefab Undo and copy the persisted source to `SparkUpgradeBackups` when a saved path exists. Recorded validation covered the repair lookup and V4 mesh source resolution on a temporary prefab instance. The interactive Undo and restore commands were not performed on the user's scene.

| Location | Change |
| --- | --- |
| `Assets/ProjectSpark/SparkVisualV5/Editor/SparkHandRefinementV5Editor.cs` | Stable mesh lookup, missing-reference repair, validation, V4 restore, Undo and backup handling. |
| `Assets/ProjectSpark/SparkV5/Pro/Generated/Spark AI.prefab` | Original native LOD, wrist, elbow and body bindings restored. Asset GUID `261849a58e01d92468ff75380a167c9f`. |
| `Assets/ProjectSpark/FlyingRoboReplacement/SparkRobotReplacementBridge.cs` | Native wrist and model-root fallback for missing bindings. |
| `Assets/ProjectSpark/FlyingRoboReplacement/SparkRobotVisualRig.cs` | Wrist-aligned sleeve motion and visible knuckle and fingertip flexion. |
| `Assets/ProjectSpark/SparkV5/Pro/Runtime/SparkProCharacter.cs` | Read-only access to the already-owned original model roots. |
| `Assets/ProjectSpark/SparkV5/Pro/Integration/SparkNativeWireCinematic.cs` | Original-hand stock carry uses the measured tabletop and bounded grip targets. Logs distinguish a clearance failure from excess grip travel. |
| `Assets/ProjectSpark/SparkV5/Pro/Integration/Editor/SparkWorkbenchVerification.cs` | Routes the robot-specific audit and Play Mode fixture through the existing verification runner. |
| `Assets/ProjectSpark/SparkV5/Pro/Integration/Editor/SparkRobotVisualRepairVerification.cs` and `.meta` | Scene, mesh, original arm, native action and screenshot verification. |

## Remaining limits

The ATLAS withdrawal on the selected fixture remains obstructed. Independent left-hand powered grip, live microphone or speaker audio, and a full flight regression were outside the verified results. The existing native grip call used by this fixture targets the right hand. No Windows player, Android APK or Super AI certification was produced.
