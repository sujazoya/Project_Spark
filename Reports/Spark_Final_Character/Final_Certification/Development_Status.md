# Spark Final Character laboratory

The saved scene is `Assets/Spark_Final_Animation_Test.unity`. It uses the existing pilot prefab and its original FBX body, materials, two hands and native driver bindings. Visual assets present before this work match the recorded SHA-256 hashes. The workbench materials are scene-specific assets.

## Unity controls

- Open **Project Spark → Final Character → 14 Set up isolated animation laboratory** to create or update the scene bindings.
- Open **Project Spark → Final Character → 05 Animation Studio** in Play Mode for independent arm, wrist, finger curl, spread and thumb opposition controls. The Game view also provides the four observation cameras, contact fixtures and showcase.
- Run **Project Spark → Final Character → 15 Certify isolated animation laboratory** for the current Editor checks and Unity renders. See [latest run](Latest.txt) and the [checkpoint](Progress_Checkpoint.json).
- Use **18 Verify left reach and concurrent original hands** for the focused hand regression and **19 Verify visor and speech** for current face captures. **16 Replay authored Level 21 with final pilot** and **17 Replay native stock with final pilot** bind the final visuals to the existing gameplay executive in Play Mode.

## Runtime evidence

The Editor trace records original wrist tracking, fixed-size link checks, both hands’ finger articulation, isolated contact and placement, near-maximum right reach, obstructed-target recovery, warning state, playback-driven mouth animation, and showcase pause, resume and cancellation. The unpowered native switch fixture uses the authored Level 21 switch and lever controller in the isolated scene. Its result appears separately in the trace.

The two block transfer tests verify opposing fingertip contact and prop motion in the laboratory. The separate native replays below cover gameplay. Live microphone capture and Android frame timing remain device checks.

The scene setup and Editor certification commands operate on the isolated laboratory. Production migration requires the existing human release review.

## Advanced hand and visor work

The visor now renders rounded cyan eyes, arched brows and a filled smile as a diode matrix on the original curved display. Gaze and blink use the character's native state. The mouth uses the existing AudioSource and viseme geometry. Electrical faults, measured outcomes and native operations continue to get their own cues.

The focused visor replay passed **8/8 checks**. Front and three-quarter screenshots show both brows within the bezel. Listening, thinking, teaching, native playback, warning priority and interruption were exercised in Unity. The relocated switch still toggled after native index contact at **1.2 mm**. [Visor and switch replay](Visor_20261204_143510_153/Verification.txt) · [Front](Visor_20261204_143510_153/01-idle-front.png) · [Three-quarter](Visor_20261204_143510_153/02-idle-three-quarter.png)

The isolated left arm reached **8.555 m with 64 fixed-size links** and returned to its original wrist driver. Both original hands held and placed separate collider-backed props concurrently. Cancelling with both props held left the props at their interruption positions and released both hand controllers. Moving the switch station outside the right transfer corridor resolved the previously recorded collision. [Focused hand evidence](Advanced_20261204_143134_866/Verification.txt)

The first Level 21 replay reached all official objectives and found seven obstructed visual samples. The fixed-size chain solver now tries adjacent link counts under the original clearance and bend limits. The retest reached **6/6 native original-hand wires and 3/3 official objectives**, with **zero blocked visual samples out of 450** and a **0.5 mm** worst visible grip gap. The visor showed the live working, grip, connection, withdrawal and objective cues. The saved MainMenu and campaign checkpoint passed preservation checks. [Native replay](Native_wire21_20261204_143534_975/Verification.txt)

The Level 12 replay verified the final original hand gripping, lifting, carrying and seating the authored **220 Ω** resistor. The shelf committed once and both live terminals resolved to the fitted part. The retest recorded **208 visual samples**, zero blocked poses and a **1.9 mm** worst visible grip gap. A separate cancellation during custody returned the original part to storage, cleared the destination and restored original-arm rest. [Stock replay](Native_stock12_20261204_143910_214/Verification.txt) · [Cancellation replay](Native_cancel12_20261204_144028_804/Verification.txt)

The live meter replay verified the visor's concerned amber expression when the authored multimeter reported open probes. The native measurement system then read the authored source directly at **5.000 V**, driving the cyan measuring cue. Circuit topology and the campaign checkpoint passed preservation checks. The physical probe replay below has its own acceptance criteria. [Meter replay](Native_meter21_20261204_184733_285/Verification.txt) · [Open probes](Native_meter21_20261204_184733_285/Meter-open.png) · [Valid reading](Native_meter21_20261204_184733_285/Meter-reading.png)

Exact source files, scene digests, latest screenshots and individual results are recorded in the [checkpoint](Progress_Checkpoint.json).

## Physical probe closure

The isolated **Project Spark → Final Character → 21 Replay physical probes on Level 21** command uses the original black and red MainMenu probes and the existing arm, player-movement, meter and circuit components. Each probe keeps its original rigidbody and cable. The original fingers acquire the probe, the player movement component checks its carried path, and the native probe callback checks the intended terminal and the conductive end of the probe.

The first Unity replay reached simultaneous physical pickup and lift. It stopped before an accepted measurement and failed to finish the red probe's storage recovery. The authored supply terminals are about **5.9 m from black probe storage** and **5.3 m from red probe storage**. The stored MainMenu bytes and the campaign checkpoint passed the replay preservation checks. [First physical replay](Native_probe21_20261204_190252_525/Verification.txt) · [Unity grip capture](Native_probe21_20261204_190252_525/Probe-02.png)

A staged approach reproduced a sweep obstruction during red probe transport and a second obstruction during black probe return. The replay preserved the original circuit connection IDs and campaign checkpoint. The original-hand wiring regression after the shared arm changes passed **6/6 native wires**, **3/3 official objectives**, zero blocked visual samples across **455 samples**, and six collision-free withdrawals. [Staged probe replay](Native_probe21_20261204_190608_221/Verification.txt) · [Native wiring regression](Native_wire21_20261204_190721_333/Verification.txt)

**22 Cancel physical probe custody on Level 21** passed. Spark cancelled while both original hands held their probes, physically returned each probe within **9 mm** of its authored storage position, left the meter contacts open, and retracted both arms. The replay preserved the exact circuit connection IDs and campaign checkpoint. All ten protected visual asset hashes still matched. [Dual-custody cancellation](Native_probe21cancel_20261204_190938_364/Verification.txt)

Moving the two held probes through the shared corridor one at a time cleared the earlier transport obstruction. The sequential replay reached the final approach to `Battery_positive`, where the authored `Wire/Contacts` collider blocked the straight insertion and the initial reverse stroke. Circuit connection IDs stayed unchanged and the original arms retracted. The probe approach now evaluates several directions against the same collider sweep. [Sequential approach replay](Native_probe21_20261204_191218_629/Verification.txt)

The angle search reached both terminal approach poses with the `Contacts` collider active. The meter stayed open and recovery reported a `red-head` collider obstruction during retraction. The approach now uses a dedicated **0.9 mm** end position tolerance for the contact stroke and records each tip gap and the actual meter contact separately. [Angled approach replay](Native_probe21_20261204_191440_553/Verification.txt)

With the tighter stroke, Unity's native probe callback accepted the red probe on `Battery_positive`. The black probe stopped **100 mm** short of its above-terminal waypoint even after its native hand reached the goal. Under the replay's frame load, probe carriage consumed one fixed step per rendered frame. Carriage now accounts for elapsed physics time with a bounded step, and each movement remains collision swept. The left-hand visual aperture now samples its own native grip, as the right hand already did. [Precision approach replay](Native_probe21_20261204_191812_658/Verification.txt) · [Native contact log](Native_probe21_20261204_191812_658/NativeContact.txt)

The timing and grip retest passed. The two original hands moved the actual probes to `Battery_positive` and `Battery_negative`, respectively. Unity reported a **0.0 mm** tip gap at the logged precision for both probes, and the native meter held a stable positive **5.000 V**. Both probes returned within **9 mm** of authored storage with open contacts, both arms retracted, and the exact circuit connection IDs and campaign checkpoint matched their baseline. Dual-custody cancellation also passed again. [Full physical replay](Native_probe21_20261204_192111_736/Verification.txt) · [Unity measurement pose](Native_probe21_20261204_192111_736/Probe-04.png) · [Cancellation retest](Native_probe21cancel_20261204_192232_112/Verification.txt)

**23 Interrupt active physical measurement on Level 21** passed after both native contacts stabilized at **5.000 V**. The visor showed **Measuring**, and Spark Live accepted the spoken narration request for the actual result. Audible playback of this reading still needs verification. Cancelling during contact returned both probes to storage, left the meter open, retracted both original arms and preserved circuit IDs and campaign state. [Active measurement interruption](Native_probe21interrupt_20261204_192500_082/Verification.txt) · [In-game visor capture](Native_probe21interrupt_20261204_192500_082/Meter-native-reading.png)

Native wire undo currently removes the real connection and hides the native `SignalPath` in the same operation. The animated removal gate needs the existing cable to stay visible and in custody through extraction. Cooperative same-object handling, animation footage, and the remaining character compatibility checks are open. Production migration awaits human visual approval.

## Unpacked MainMenu cleanup

The saved MainMenu already contained the user's unpacked Spark. The cleanup removed **96 disabled, unreferenced mesh-only leaves** from `Spark AI/SparkV5Pro/Spark_FlyingRobo_Visual/Body_Visuals`. The scene audit found zero references to those objects or their components outside the removed records and their parent child list. The active visuals, both native hands, original driver rigs, flight, voice, tutorial and interface objects stayed in place.

The project also retired **18 unused assets** from two old human character test kits and the unused Flying Robo staged prefab. Their metadata and bytes were backed up outside `Assets`. The live Flying Robo visual prefab remains a dependency of the production Spark prefab and the final pilot. The verified final pilot and the production release gate were preserved. [Retired asset manifest](Backups/Legacy_Cleanup_20261204_193345/SHA256.txt) · [Removed scene leaves](Backups/Unpacked_MainMenu_20261204_193604/Removed_Visuals.txt)

Unity compiled and played the saved post-cleanup MainMenu directly. The smoke check found one active gameplay Spark, all six original shoulder, elbow and wrist joints, both native hand bindings, and the live visor. `Body_Visuals` now has 11 children. The Play Mode test preserved the post-cleanup scene file and returned to Edit Mode. [Unity smoke check](Native_unpacked_20261204_194107_659/Verification.txt) · [Actual MainMenu render](Native_unpacked_20261204_194107_659/Unpacked-Spark.png)

The MainMenu hierarchy changed when the character was unpacked, so Level 21 was replayed against the cleaned scene. It passed **6/6 native wires**, **3/3 official objectives**, six safe original-arm withdrawals and **447 visual samples with zero blocked poses**. [Post-cleanup wiring regression](Native_wire21_20261204_194215_023/Verification.txt)

To roll back the scene cleanup, close MainMenu in Unity and restore the backed-up `MainMenu.unity` to the same project path. To restore retired assets, copy the backed-up `Assets` tree and its matching `.meta` files to their original locations. The MainMenu backup contains the user's unpacked hierarchy just before cleanup. [Scene rollback copy](Backups/Unpacked_MainMenu_20261204_193604/Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity)

## Production migration preview

The future review targets the saved `ProjectSpark_Gameplay/Spark AI/SparkV5Pro` instance in MainMenu, which is now unpacked. Updating the `Spark AI.prefab` alone will no longer update that scene instance. The prefab remains an input for the Adaptive Body installer and Smart Master Verification. The canonical `SparkV5Pro.prefab` and the isolated `Spark Final Pilot.prefab` are separate assets. The laboratory's native replays bind the final visuals after the scene's existing executive initializes.

The replacement must preserve the active executive, native arm pivots and hand drivers, flight controller, voice source and facial events, tutorial and interface references, and the original Wire Tool and electrical evaluator. The Flying Robo visual prefab remains shared by the saved starter prefab and isolated pilot. A production change needs separate verification of the actual unpacked instance, its prefab-based Editor workflows and the scene fallback behavior.

For visual review, open `Assets/Spark_Final_Animation_Test.unity` and use **Project Spark → Final Character → 05 Animation Studio** for the four views and the existing demonstration. Use **24 Verify unpacked MainMenu character** for the current gameplay-model smoke check. The production approval control is **12 Record production review (manual evidence)**. Its checklist still requires animated wire extraction, cooperative same-object handling, continuous footage and the remaining audio evidence before approval.
