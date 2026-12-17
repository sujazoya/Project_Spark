# ProjectSpark input migration

Unity 6000.3.19f1 · Android target · 15 December 2026

## Reproduction

In the original Play Mode session the Unity Console displayed six collapsed groups with 1,484 occurrences each. A separate run reproduced all six after Bootstrap loaded MainMenu. See [the complete exception stacks](input-baseline.txt). The line numbers below refer to the pre-migration source.

| MainMenu GameObject | Update method owner | Read that failed |
|---|---|---|
| Main Camera | SparkInteractionController, line 137 | SparkBenchPointer.KeyDown, line 230 |
| Transition | ScannerStateTransitionTest, line 16 | Alpha1 |
| AI_TutorialSystem | SparkAIUnifiedAssistant, line 326 | F7 |
| AI_TutorialSystem | SparkAICircuitDiagnosis, line 137 | F5 |
| AI_TutorialSystem | SparkAIAdaptiveTroubleshooter, line 77 | F6 |
| AI_TutorialSystem | SparkTutorialCircuitAwareness, line 144 | F4 |

The six callers are attached directly in MainMenu. The desktop branch ran in the Windows Editor even with Android selected. Bootstrap alone passed 1,136 frames before repair. The [owner inventory](Owners.txt) lists direct scene and prefab references, including recovery copies, both _SYSTEMS prefabs, the generated pilot and Spark AI prefabs. Enabled describes the serialized component flag. Ancestor activation, prefab overrides and dynamically created instances can change actual behavior.

## Implementation

See [the file manifest](ChangedFiles.txt). Active Input Handling remains Input System Package only. Action IDs, existing gameplay references, level data, solver and progression code were retained.

* SparkBenchPointer now maps the project's serialized KeyCode values to Input System controls. GetKeyDown, GetKey and GetKeyUp use frame edges and held state. Mouse buttons, position and wheel use Pointer and Mouse controls. Missing devices return neutral values. The adapter covers observed shortcut values and common modifiers, not every hypothetical KeyCode reassignment.
* Android retains the existing single-finger ownership, UI rejection, release, cancellation and two-finger camera paths. Shelf, smart movement, connector placement, multimeter probes, holographic measurement and snapping use the shared pointer. The holographic section shortcut checks for both keyboard and mouse.
* The UI manager handles Back after Bootstrap binds it. Campaign falls back to local Back only when unregistered. The monitor consumes dismissal before the hub. Gamepad east supplies Back without simulating keyboard input. Android Back uses the Input System Escape mapping. The existing on-screen buttons remain usable without typing.
* The F8 dashboard shortcut is restricted to debug builds. It takes priority over the disabled conversation component if both are enabled. Scanner tests, demos and diagnostics have development guards. The scanner transition test additionally requires explicit opt-in because its 1–4 keys overlap tool selection. Removed inactive shortcut loops from both tool panels. The gameplay controller and tool controller retain their action subscriptions.
* Bootstrap retires its temporary input before MainMenu activates. MainMenu, Workshop and Global Services previews serialize the Input System module. The wire UI and editor creation paths use the new module. The Integrity sample's module keeps its component file ID and obtains default actions on enable. No production scene or prefab was edited for the migration.

## Runtime evidence and coverage

A [120-second Editor run](input-after.txt) recorded 3,327 frames, zero logged errors, assertions or exceptions and one active InputSystemUIInputModule at the end. The probe invoked the welcome button callback to reach MainMenu. All four implicated AI components were active. The [temporary Editor probe](Probe/SparkInputProbe.cs) is archived outside Assets. This run preceded final changes to campaign Back, gamepad Back, SmartMove, holographic snapping, the sample scene and the Android wheel accessor.

| Area | Evidence and limits |
|---|---|
| Bootstrap, MainMenu, Player Hub and Spark AI | Reproduced and retested the scene transition and monitored runtime logs. AI answers and the full menu flow were not exercised. |
| Select, Move, Rotate, Wire, Measure, Scan | Inspected action references and tool ownership. Existing buttons call Select, Move, Rotate, Wire and Scan. Rotation uses the controller's existing lookup fallback. The three-mode drawer has a null Measure button slot. Its measurement toggle belongs to the holographic viewer. Native tool selection via that drawer remains unverified. The virtual meter has separate red and black probe buttons. |
| Camera and monitors | Inspected orbit, pan, zoom, touch-pair, view controls, holographic input and F8 routing. Existing numeric camera and tool shortcuts can overlap. End-to-end gesture and focus checks remain open. |
| Power and meter | MainMenu contains TogglePower and probe events. The isolated electrical test checks solver voltage at the source terminals, independently of the meter display. |
| Services, shop, inventory, settings, campaign, NEXUS and OMEGA | Included in project-wide source and assembly scans. Individual navigation, purchases, commands, account flows and data persistence were not exercised. |
| Player data | No reset, migration or save edit was requested or performed. The live hub showed the existing local profile with 0 of 130 complete. The isolated circuit test bypasses campaign progression. No before-and-after save checksum was captured. |
| Android | Script compilation and simulated device checks cannot establish physical Android gesture, soft keyboard or system Back behavior. No APK or AAB was produced. No key was created and signing was left alone. |

## Dependency audit

The final Assets and Packages source scan found no direct legacy input calls. [Plugin inspection](PluginReferences.txt) found no direct UnityEngine.Input member references in 36 managed DLLs. Six native or non-managed binaries were outside the managed scan. [Compiled references](CompiledReferences.txt) lists the Editor and Android scans. Assembly-CSharp has zero legacy input member references in both.

Unity packages retain compatibility code in Cinemachine, TextMeshPro, Visual Scripting examples and Flow, and uGUI. No serialized deprecated Cinemachine touch mapper, Visual Scripting ScriptMachine or StateMachine, or standalone input module was found by GUID in scanned assets. Cinemachine's default legacy axis is conditional. TMP has an IME fallback when no input system is available. uGUI retains BaseInput for legacy modules. Package internals were left intact. Reflection and dynamically loaded third-party code are outside this static check.

## Final certification

Smart Build ran the internal Google Play baseline certification in [session 8d436a8c1af84737b3809a3a4bd91bfa](../../Builds/SparkSmartBuild/Certification/Sessions/8d436a8c1af84737b3809a3a4bd91bfa). The first attempt identified a missing Android ScrollY definition. Moving the null-safe wheel read outside the platform branch resolved both compilation errors. The fresh session compiled 98 Android release script assemblies and produced zero C# compiler errors. Warnings remain, including unused serialized shortcut flags on the three-mode panel.

* [Edit Mode](../../Builds/SparkSmartBuild/Certification/Sessions/8d436a8c1af84737b3809a3a4bd91bfa/EditMode.xml) passed 21 of 21 tests.
* [Play Mode](../../Builds/SparkSmartBuild/Certification/Sessions/8d436a8c1af84737b3809a3a4bd91bfa/PlayMode.xml) passed 6 of 6 tests. Five used virtual devices in the Editor for missing-device behavior, F8, digit 1, Escape, mouse press and release, right click, touchscreen press and release without mouse or keyboard, and gamepad Back. These tests exercise the input adapter. The Editor uses its desktop pointer branch.
* [Level 1 log](../../Builds/SparkSmartBuild/Certification/Sessions/8d436a8c1af84737b3809a3a4bd91bfa/PlayMode.log) recorded 1/1 official targets, three wires and 5.000 V on each of three samples. The test created connections through SparkCircuitSystem from Battery_positive to Register_Input, Register_Output to LED_Anode, and LED_Cathode to Battery_negative. It used the real layout, power supply, solver and SparkLevelEvaluator. It did not simulate dragging cables or award progression.
* The pre-test and post-test fingerprints matched. Smart Build refreshed [baseline-tests.json](../../Builds/SparkSmartBuild/Certification/baseline-tests.json). The project snapshot already contained unrelated texture optimizer edits and MainMenu hover-hint serialization changes. Those were left intact.
* [Final preflight](../../Builds/SparkSmartBuild/Reports/20261215_075129_719_dfa572b4.json) returned PREFLIGHT_BLOCKED, exit 2. The single INTERNAL_GATE requires an approved external upload key directly under Signing_Private. The COMPILER warning says compilation watch was not observed. Both findings match the earlier report 20261214_174047_266_5e825ff5. Test certification succeeded independently. The full certification command returned failure because the signing gate is still open. The Editor was closed normally for batch certification and left closed.
