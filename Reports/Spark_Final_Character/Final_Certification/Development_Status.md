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

The former native wire undo removed the circuit link and hid its `SignalPath` together. The new extraction uses the existing original-hand performer and the same player cable. The seated mesh follows the captured connector through the withdrawal stroke. Until the circuit commits disconnection, cancellation restores the original native cable shape. After commit, the same mesh remains in the hand for transport, release and safe withdrawal.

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

## Production consolidation verification

The remaining authoritative compatibility layer is `SparkProCharacter` and the original arm, flight, speech and command components on the unpacked gameplay owner. The final visual rig is separate from those drivers so its visibility can change without introducing a second gameplay character or replacing native tool ownership. The production gate remains locked until the actual functional and visual review is complete.

**26 Maintain active character** audits the open scene for multiple Spark owners, original joint bindings, missing scripts and the final rig's hand, face and fixed-size link configuration. Only an already-validated final rig can re-suppress mapped legacy renderers. The command reports ambiguous ownership and missing bindings for review and uses Unity Undo for the safe repair.

Two maintenance runs on the saved MainMenu produced identical results and preserved the scene digest. The audit reported zero final-rig owners on the current production instance and kept its working compatibility bindings in place. The automatic suppression branch still needs a migrated-scene replay. [Maintenance audit](Character_Maintenance.txt)

The first Level 21 extraction replay exposed a tool-ownership assumption. The active player tool already had external input enabled. The adapter now captures and restores that value. A second replay preserved the installed path and topology when cancelled before grip and at extraction start. It confirmed disconnection and same-cable transport, then timed out during original-arm retraction. The existing workstation withdrawal planner and a clearance lift now run after release. [Input-ownership replay](Native_extract21_20261205_000315_195/Verification.txt) · [Initial withdrawal replay](Native_extract21_20261205_000543_227/Verification.txt)

The retest passed native extraction on Level 21. Cancellation before grip and after **at least 2 mm** of physical connector motion retained the exact installed path and connection IDs. Successful extraction kept the same cable visible during transport, freed one connection position at each terminal, preserved every unrelated connection, and returned the original arms to rest. The preceding installation run passed **6/6 wires**, **3/3 official objectives**, and **441 visual samples with zero blocked poses**. [Extraction and regression replay](Native_extract21_20261205_000923_899/Verification.txt)

Unity Recorder captured a continuous **93-frame** extraction clip. Decoded frames show approach, grip, withdrawal and release. The first camera angle lets the near terminal obscure part of the connector during the stroke, so it remains evidence of the operation rather than a final cinematic. [Unity extraction footage](Native_extract21_20261205_000923_899/Native-connector-extraction.mp4) · [Decoded frames](Native_extract21_20261205_000923_899/Inspection)

The first reconnection attempt used the direct confirmation phrase and was blocked by the Engineering Control Hub. The verification now requests the authored missing pair in Assisted mode and explicitly approves that one operation under the existing isolated review. The application gate was preserved. [Initial reconnection replay](Native_extract21_20261205_001303_406/Verification.txt)

The Assisted replay reconnected the original authored terminals through the player tool and verified a fresh native circuit ID. Cancelling after the loose end moved during transport still returned and released the connector, retracted the arm and preserved all unrelated circuit links. The combined installation, extraction and recovery replay recorded **686 visual samples with zero blocked poses**. The campaign checkpoint and saved MainMenu passed preservation checks. [Full extraction, reconnection and recovery](Native_extract21_20261205_001549_396/Verification.txt)

| Requirement | Current evidence |
| --- | --- |
| One scene character and original hand drivers | Verified on the saved, unpacked MainMenu. The final FBX overlay was tested in isolated gameplay. |
| Arm geometry and finger motion | Both maximum-reach tests and fixed-size link checks passed earlier in the isolated lab. Full motion-quality review is open. |
| Native installation and extraction | Level 21 installation, disconnection, pre-commit cancellation, identical cable transport and original-arm recovery passed in Play Mode. |
| Stock and meter | Earlier Level 12 stock placement and cancellation, Level 21 dual-probe polarity and stable 5.000 V, release and active interruption remain recorded. Invalid-contact scenarios are open. |
| Shared object handling | Parallel independent transfers passed earlier. Same-object support, handoff and release are open. |
| Face and speech | Live states, visemes and measurement narration request have verified evidence. Audible playback of the physical measurement is open. |
| Continuous video | An actual extraction clip is attached. The full cinematic, including shared handling and separate full-body and face tracks, is open. |
| Release and hardware | Production approval is pending. On-device audio, Android performance and physical microphone capture remain hardware checks. |

## Palm and visor correction

The imported `Hand.L` and `Hand.R` hierarchies already contain the palm shells, lights, thumb and finger branches. The earlier rig builder aligned one direction from the wrist toward the fingers and left twist about that direction unconstrained. The new calibration builds complete frames from each original wrist, index tip and thumb tip. The visible wrist applies that measured mapping while the imported child transforms continue to inherit it. The native tool still owns its original wrist and contact positions. Idle curl and preview finger timing are independent per digit.

The face remains on the original curved visor mesh and original body materials. The eye centers moved lower and farther apart, the eyebrows now have their own neutral height, and speech and expression variants share a lower, stable mouth center. The artwork comparison uses the previously supplied Spark reference because the current pasted brief did not include image files.

The gameplay model was the serialized `Spark_FlyingRobo_Visual` branch on the unpacked MainMenu executive. Its replacement bridge bound the old visual in `Awake`. The scene audit found the bridge and its read-only readiness component as the consumers of the retired visual. The scoped migration reuses the existing final visual and maps it to the same executive, original wrists, fingers, native arm controllers and speech source. It saves a rollback copy before changing MainMenu.

MainMenu now serializes one final FBX visual, both original hand assemblies and one digital face on the original gameplay owner. The legacy Flying Robo visual branch and its two presentation components were removed from that scene. The four original native driver roots were retained. `Bootstrap.Start` loads the saved MainMenu by build index. The separate laboratory and its shared character assets remain available for Editor verification. [MainMenu rollback copy](../Backups/20261204_191113_433/Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity)

Unity loaded the actual saved MainMenu and verified one final rig, both calibrated palms and no legacy visual branch at startup, across **1 → 12 → 21 → 100 → 21 → 1**, and after a MainMenu scene reload. The campaign checkpoint and scene digest matched. This run used the serialized final rig on the gameplay owner. [Production replay](Native_production_20261205_004140_413/Verification.txt) · [MainMenu startup](Native_production_20261205_004140_413/Production-startup.png) · [Level 100 render](Native_production_20261205_004140_413/Production-level-100.png)

## Right-hand finger flexion

The mirrored right-hand FBX rotated the four fingers away from the palm. In the first isolated test, all 12 right hinges failed the inward flexion check and every right fingertip moved outward. Initialization now samples the actual child transform in the imported rest pose and redirects any hinge that moves away from the palm. The original joints, wrist and native tool control are retained. Right-hand spread uses the reflected orientation. [Reproduced in Unity](Palms_20261205_005846_201/Verification.txt)

After the correction, all **12/12 hinges on each hand** bent toward the palm. The four right fingertips each moved inward during independent curls. The right pinch preset gives each index and thumb joint its own angle, closing the measured gap from **162 mm to 23 mm**. Release returned to the open pose within the measured tolerance and all twelve wrist sweep poses passed. [Finger direction and wrist sweep](Palms_20261205_011519_666/Verification.txt) · [Right-hand footage](Palms_20261205_011519_666/Right-palm.mp4) · [Pinch close-up](Palms_20261205_011519_666/Right-fingers-pinch.png)

The saved MainMenu replay with the corrected curl passed **6/6 native wires and 3/3 official objectives** on Level 21. Native cancellation, physical connector extraction and same-terminal reconnection passed. The final rig recorded **701 native-owner samples with zero blocked poses** and a largest visual grip gap of **1.5 mm**. The campaign checkpoint and saved scene matched their starting digests. [Native Level 21 regression](Native_extract21_20261205_010315_096/Verification.txt)

The isolated contact regression with the updated preset transferred two separate props simultaneously and safely released both arms on cancellation. The full-body review exposed a second pair of smaller hands on the retired Flying Robo branch of the laboratory pilot. The existing final-visual guard now suppresses that branch. Unity measured **zero visible renderers** from it and the full-body capture shows the two original working hands. [Dual-contact regression](Advanced_20261205_010746_567/Verification.txt) · [Before visibility repair](Palms_20261205_011312_673/Full-character.png) · [After visibility repair](Palms_20261205_011519_666/Full-character.png)

## Visor expression refinement

The supplied side-by-side reference showed shorter eyes, thin brows and a bright visor reflection competing with the expression. The revised display uses taller rounded eyes, heavier brow arches with separate gaze motion, a lower rounded smile and a brighter LED grid with a soft falloff. The smoked tint is feathered on the existing curved display. The imported shell and glass materials remain intact.

The Unity laboratory verified the revised neutral face, native blink, listening, thinking, teaching, speech visemes, the warning override, and return to idle on interruption. Front, opposite three-quarter and full-character captures were reviewed. [Previous face](Palms_20261205_011519_666/Visor-front.png) · [Revised face](Visor_20261205_012716_999/01-idle-front.png) · [Three-quarter view](Visor_20261205_012716_999/02-idle-three-quarter.png) · [Verification](Visor_20261205_012716_999/Verification.txt)

## Curved visor mesh and material fit

The existing face mesh was reprojected onto the original shell at 825 points. Its local width increased from 0.3224 to 0.3923 and its height from 0.2068 to 0.2342. Its vertical center moved from 0.0335 to 0.0146. The mesh kept its GUID and the prefab and MainMenu both reference that asset. The glass tint now feathers in an oval toward the bezel. In the matched front renders, the cyan glyph footprint expanded from 232 to 281 pixels wide and its vertical midpoint moved down about 21 pixels. [Before refit](Visor_20261205_012716_999/01-idle-front.png) · [After refit](Visor_20261205_013610_066/01-idle-front.png) · [Three-quarter view](Visor_20261205_013610_066/02-idle-three-quarter.png) · [Live mesh and expression checks](Visor_20261205_013610_066/Verification.txt) · [Mesh backup](Backups/FaceSurface_20261205_013219_278/FaceSurface.asset)

The saved MainMenu rendered the revised visor at startup, after loading representative levels and after reloading MainMenu. The campaign checkpoint and scene digest passed preservation checks. [Gameplay startup capture](Native_production_20261205_013647_440/Production-startup.png) · [Level 21 capture](Native_production_20261205_013647_440/Production-level-21.png) · [Gameplay verification](Native_production_20261205_013647_440/Verification.txt)

## Final animation and production review

Migration now requires the accepted shared visor mesh. Its mesh asset reference, vertex count and shader are checked in the production scene replay. The review pass made no changes to the FBX, shared visor asset, face shader or face material. Face initialization now restores its display buffer if the Editor reloads assemblies during Play Mode.

On the actual Level 21 workbench, the red probe stopped 24 mm short of its terminal while the black probe stayed connected. The native meter held the open reading. The same red probe then completed the contact stroke and the meter reported a stable positive **5.000 V**. Both probes returned to authored storage, both native arms retracted and circuit IDs and campaign state were preserved. The replay waits for the character to look at the meter or terminal before starting the corresponding arm movement. [Physical probe verification](Native_probe21review_20261205_015736_856/Verification.txt) · [Open contact capture](Native_probe21review_20261205_015736_856/Meter-physical-miss.png) · [Actual touch and meter operation](Native_probe21review_20261205_015736_856/Physical-probes.mp4)

The real Spark Live narration of the 5.000 V reading produced 5.68 seconds of non-silent PCM on Spark's native, unmuted `AudioSource`. The locally transcribed clip reads “the meter reads five point zero zero zero v with the probes touching the supply and return terminals.” Physical loudspeaker output, microphone capture and Android timing remain hardware checks. [Played narration](Native_probe21review_20261205_015736_856/Measured-narration.wav) · [Transcription](Native_probe21review_20261205_015736_856/Narration_Transcript.txt)

The separate Smart Master registry supplies earlier scoped behavior evidence for 474 of 516 commands. Forty-two remain at source or availability scope. The current animation review does not confer command-by-command behavior verification or authorize release. [Smart Master checkpoint](../../Spark_Master_Completion/Progress_Checkpoint.json)

The shared-module test uses both original articulated hands, one collider-backed rigidbody and the existing `SparkSmartMove` custody API. Each hand retains its measured contact frame as the module translates and rotates. The pickup support and fingertip clearance repairs resolved two reproduced failures. The finished replay verified opposing contacts, sequential release, warning cancellation during two-hand custody, zero measured cancellation drift and return to idle. This is an isolated lab capability on a training module. A general gameplay handoff for arbitrary held inventory remains outside the verified scope. [Shared-module verification](Animation_20261205_021822_443/Verification.txt) · [Continuous laboratory footage](Animation_20261205_021822_443/Animation-and-shared-handling.mp4)

| Scope | Final review evidence |
| --- | --- |
| Saved production character | The current MainMenu replay checked the accepted mesh, material shader, both original hands and no Flying Robo regeneration at startup, across 1 → 12 → 21 → 100 → 21 → 1 and after a full scene reload. MainMenu and the campaign checkpoint were preserved. [Gameplay replay](Native_production_20261205_022234_925/Verification.txt) |
| Native placement | Level 12 passed actual 220 Ω stock pickup, motion and a single shelf commit. Both live terminal bindings resolved to the installed original part. The recording used the existing isolated native performer after a previous filmed TELEKINETIC attempt lost its review. Earlier explicit Spark Live TELEKINETIC evidence remains scoped to its own run. [Native placement replay](Native_film-stock_20261205_021905_282/Verification.txt) · [Earlier Spark Live stock replay](Native_stock12_20261204_143910_214/Verification.txt) |
| Native wiring and recovery | Level 21 passed 6/6 native wires, 3/3 official objectives, cancellation before committing a disconnection, same-connector extraction, reconnection and safe recovery. 713 visual samples, zero blocked poses, maximum recorded grip error 0.6 mm. [Native wiring and extraction](Native_film-wire_20261205_022059_061/Verification.txt) |
| Fixed-size arms and manual control | Reused the verified maximum left reach of 8.555 m and right reach of 8.552 m with 64 fixed-size links, wrist sweeps, individual curled fingers and retraction evidence. The live shared module and cinematic exercised both original hands again. [Right reach and manual controls](20261204_120547_039/Verification.txt) · [Left reach](Advanced_20261205_010746_567/Verification.txt) · [Wrist and finger motion](Palms_20261205_011519_666/Verification.txt) |
| Release status | The installed character is verified for the exercises above. Human production review, broader command gaps, general gameplay shared-object authorization and physical-device validation remain open. The independent campaign plan approvals remain separate. |

For the existing character review, exit Play Mode, select `Assets/ProjectSpark/FinalCharacter/Generated/Spark Final Pilot.prefab`, then open **Project Spark → Final Character → 12 Record production review (manual evidence)**. Review each prompt against current evidence and choose **Not yet** where evidence is missing. The current run creates no approval artifact and no player builds.

The delivered 67.5-second cinematic edits real Unity captures into one sequence. It combines the animation lab's greeting, teaching, hands, shared module and cancellation with gameplay pickup, placement, wiring, connector extraction and probe recovery. The measurement voice track comes from the same live Level 21 run. The exported file was decoded at 960×540 and 24 fps, visually sampled across all demonstration sections, and its delivered narration was decoded again. The raw takes above retain the continuous motions and the technical checks. [Final cinematic](Spark_Final_Character_Cinematic.mp4)

## Unified character and Super AI verification · 5 December 2026

The saved MainMenu passed the native preflight on the original executive. Saving the scene again reordered the serialized records. Comparing records by Unity file ID found zero added, removed or changed records between the repaired copy and the current saved version. The current SHA-256 is `e5f40b46e5a440c4cb853117ece1f4f6dc931714bc224d76955fe9ad4de28348`. All four authored driver hierarchies, six arm pivots, head mapping and finger bindings were restored. The two visible hands and final visor use those native drivers. The approved FBX, visor mesh, material and shader matched their retained hashes. [Pre-repair scene backup](Backups/OriginalDrivers_20261205_025857_432606/Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity) · [Play Mode preflight](../../Spark_Master_Completion/Evidence/Smart_Behavior_20261205062549435.txt)

Unity 6000.3.19f1 compiled the restored runtime and editor assemblies after two source files were recovered from an on-disk read failure. The subsequent project reimport reported 2,257 FBX import errors. Every affected file matched the Git index byte for byte, and the reported paths excluded the final character and the Level 12, 21 and 100 layout folders. Level 20's four protected files and the shared character prefab and GUID metadata matched their retained SHA-256 baselines. The live fixtures checked player progress and scene bytes.

| Scope | Unity evidence |
| --- | --- |
| Production character | MainMenu startup, Levels 1, 12, 21 and 100, return to Level 1 and MainMenu reload each found one gameplay owner, two calibrated original hands and the accepted 825-point visor. [Startup and scene-switch replay](Native_production_20261205_025923_925/Verification.txt) |
| Level 12 stock | Spark Live's TELEKINETIC authorization exercised the actual 220 Ω resistor, one native shelf commit, both correct terminal bindings and safe original-hand rest. [Native placement](Native_stock12_20261205_104657_261/Verification.txt) |
| Level 21 wiring | Six native wires and three official objectives passed. Extraction verified the exact installed connector, unrelated connection IDs, reconnection and cancellation recovery. [Native wiring and extraction](Native_extract21_20261205_031002_764/Verification.txt) |
| Level 21 measurement | With the black probe connected, a red probe that stopped about 24 mm short left the meter open. Both native contacts then produced a stable 5.000 V. Both probes returned within 9 mm of storage, the original hands retracted and Spark Live's AudioSource played 5.68 seconds of narration. [Probe and voice replay](Native_probe21review_20261205_115652_713/Verification.txt) |
| Cooperative handling | In the isolated lab, both hands physically held the same module, transported and rotated it, then released sequentially. Cancellation left no measured module drift. [Shared-module replay](Animation_20261205_021822_443/Verification.txt) |
| Smart Master | 77 passing batches and 431 current Smart command outcomes. Including independent current native command evidence, 436/516 have current scoped behavior evidence. 75 have earlier scoped evidence only and 5 are source or help only. [Registry](../../Spark_Master_Completion/Ability_Registry.csv) · [Smart checkpoint](../../Spark_Master_Completion/Progress_Checkpoint.json) |

The consolidated Unity video was decoded at 960×540 and 24 fps. The reviewed sequence shows the visor, wrist and finger motion, stock placement, native wiring, probe handling and the cooperative module. The same FBX and materials were present in the new production captures. The revised evidence camera reduced foreground overlap, although an extended arm can still obscure parts of the visor in close-up. [67.5-second Unity cinematic](Spark_Final_Character_Cinematic.mp4)

The installation remains subject to manual production review. Exit Play Mode, select `Assets/ProjectSpark/FinalCharacter/Generated/Spark Final Pilot.prefab` and open **Project Spark → Final Character → 12 Record production review (manual evidence)**. Review and approve the exact campaign revisions for Levels 1, 21 and 25 through their existing controls. General gameplay handoff for arbitrary inventory, Android device input and performance, microphone and loudspeaker hardware, and an enabled cloud provider are outside the verified cases. [Exact campaign review steps](../../Spark_Master_Completion/16_Production_Review_Candidates.md)

## Final Smart closure and stability · 5 December 2026

The current Unity compile and production replay passed startup, Levels 1 → 12 → 21 → 100 → 21 → 1 and MainMenu reload. One Spark, both calibrated original hands, the 825-vertex visor and the native AudioSource resolved. The repaired production scene and accepted FBX, visor material, visor mesh and shader hashes matched the prior checkpoint. Level 20 and the shared native character prefab matched their retained hashes. [Production replay](Native_production_20261205_124243_384/Verification.txt)

The cooperative runtime extension uses the existing left and right native hand controllers and one SparkSmartMove movement owner. The Level 21 scene fixture held one kinematic carrier using two authored fixture grips, lifted and carried it, rotated it 14°, and placed it within 3 mm. Spark passed support from both hands to the right hand, which stabilized the carrier while the free left hand independently reached and retracted. Mid-lift cancellation returned the same carrier to its pickup pose. Both arms retracted, the object owner released custody, circuit IDs and official objective count stayed at their opening values, and the saved checkpoint matched. The verified retest uses a runtime-injected fixture in the real gameplay scene. Campaign inventory and shelf targets need their own authored two-hand grips, support, and gameplay integration. [Cooperative Play Mode trace](Native_cooperative_20261205_124213_231/Verification.txt) · [Continuous Unity capture](Native_cooperative_20261205_124213_231/Cooperative-native.mp4)

The continuous capture preserves original palms and fingers. Tight camera framing still causes occasional foreground arm overlap. All character visuals and native driver pivots were preserved. [Consolidated cinematic](Spark_Final_Character_Cinematic.mp4)

The reloaded MainMenu has 43 missing script slots, four on active objects. Native measurement and wiring passed while those legacy slots were present. The Editor's 96-frame capture is a global post-reload memory sample. Android performance, physical microphone and speaker checks remain open. [Exact missing script locations](Native_production_20261205_124243_384/MissingScripts.tsv) · [Super AI and FBX stability results](../../Spark_Master_Completion/17_Final_Ability_Certification.md)

For manual character approval, exit Play Mode, select `Assets/ProjectSpark/FinalCharacter/Generated/Spark Final Pilot.prefab`, and open **Project Spark → Final Character → 12 Record production review (manual evidence)**. Review each prompt against retained evidence and choose **Not yet** when evidence remains open. Levels 1, 21, and 25 have separate revision-bound controls. [Exact campaign review instructions](../../Spark_Master_Completion/16_Production_Review_Candidates.md)

## Production idle hover

Grounded idle hover ranged 0.0261–0.0539 m, with head variation 0.00°, visor lean 0.00°, thrust 0.35, 14 peak exhaust particles, seam gap 0.0000 m, and a stationary gameplay root. Timed teaching gesture animated, then returned to the relaxed original hand pose while the teaching state remained active. Circuit topology was preserved. [Verification](Native_idle-hover_20261205_162854_923/Verification.txt) · [Unity still](Native_idle-hover_20261205_162854_923/Idle-hover.png) · [Unity recording](Native_idle-hover_20261205_162854_923/Idle-hover.mp4)

## Natural floating idle and hand stability

61.1s of continuous hover, 1234 motion samples across 1944 Unity frames. Stationary gameplay root. Shell 1.101 m; lift 0.0385–0.1002 m; planar drift ≤0.0039 m; roll 0.00° to 0.00°; shoulder seam ≤0.00000 m; fixed link error ≤0.000000 m; wrist step ≤0.0005 m; link turn ≤0.23°; no link count changes; 14 peak exhaust particles. [Endurance evidence](Native_idle-hover_20261205_193528_680/Verification.txt) | [Fixed-camera idle](Native_idle-hover_20261205_193528_680/Idle-hover.mp4) | [Flight and native work](Native_film-wire_20261205_193659_856/Hover-to-native-work.mp4)

The hover borrows one shared visual pose for the shell, shoulders and original-hand drivers. The cleared idle arm bend is reused while it remains collision-free. Native wire and probe custody resume the original pose authority. The curve was sampled at 30, 60 and 120 Hz. Physical device testing remains separate. The Level 21 evaluator passed 3/3 before the later extraction cancellation. During that cancellation the capacitor slot blocked the original-arm recovery and the installed wire stayed connected.

## Stable airborne hover and nozzle propulsion

The production MainMenu was taken airborne with its native flight controller. The model uses a 4.5-second cycle with a 1.6% body-height vertical amplitude. The shell and original hands share a single stationary pose. A continuous cyan plume follows the original nozzle and shuts off on landing.

30 FPS continuous airborne hover. 962 rendered updates, 962 pose samples, 28.2 average wall-clock FPS; root drift 0.000000 m, root turn 0.000°, shell XZ 0.000000 m, orientation 0.000°, lift -0.0176 to 0.0176 m, wrist drift 0.000000 m, palm 0.000°, fingers 0.000°, shoulder gap 0.000000 m, fixed link error 0.000000 m, link changes 0, thrust 0.648 to 0.752, largest step 0.0092, blocked arm samples 0, unlocked pose samples 0.

60 FPS continuous airborne hover. 1922 rendered updates, 1922 pose samples, 31.2 average wall-clock FPS; root drift 0.000000 m, root turn 0.000°, shell XZ 0.000000 m, orientation 0.000°, lift -0.0176 to 0.0176 m, wrist drift 0.000000 m, palm 0.000°, fingers 0.000°, shoulder gap 0.000000 m, fixed link error 0.000000 m, link changes 0, thrust 0.648 to 0.752, largest step 0.0055, blocked arm samples 0, unlocked pose samples 0.

[30 FPS footage](Native_idle-hover_20261205_201620_185/Idle-hover-30fps.mp4) · [60 FPS footage](Native_idle-hover_20261205_201620_185/Idle-hover-60fps.mp4) · [Takeoff, landing and wiring](Native_film-wire_20261205_201834_489/Hover-to-native-work.mp4)

Level 21 passed all six native wires and all three official objectives. Continuing Level 21 extraction cancellation hit the capacitor slot during original-arm retraction. The installed connection stayed in place.

## Continuous thrust and grounded idle

The original nozzle runs from grounded startup and through takeoff, airborne hover, landing and rest. The flight controller changes only presentation intensity. Grounded idle uses the same settled pose for the shell and both original hands as quiet airborne idle.

Production grounded idle startup. 71 frames, shell 0.000000 m, wrist 0.000001 m, heading 0.000°, camera 0.000000 m and 0.000°, visor on screen 0.000 px.

Production grounded idle after landing. 73 frames, shell 0.000000 m, wrist 0.000002 m, heading 0.000°, camera 0.000000 m and 0.000°, visor on screen 0.000 px.

Continuous thrust stayed visible throughout grounded idle, takeoff, hover and landing across 355 frames. Intensity 0.380–0.910. Circuit topology preserved.

[Production Game View](Native_continuous-thrust_20261205_202702_895/Continuous-thrust-gameplay.mp4) · [Play Mode evidence](Native_continuous-thrust_20261205_202702_895/Verification.txt)

Level 21 native wiring and evaluator: 6/6 wires and 3/3 objectives. [Flight and physical work](Native_film-wire_20261205_202750_151/Hover-to-native-work.mp4) · [Replay evidence](Native_film-wire_20261205_202750_151/Verification.txt)

## Full-character idle and Level 21 extraction

Uncapped Editor frame pacing measured separately from recording. Median 16.6 ms, p95 43.0 ms, peak 67.1 ms, actual mean 48.2 FPS.

Full-character grounded idle. 55 transforms, 386 frames; root 0.000000 m, shell drift 0.000000 m; largest part drift 0.000000 m (ActualTip_3), rotation 0.000° ().

Full-character airborne idle. 55 transforms, 190 frames; root 0.000000 m, shell drift 0.000000 m; largest part drift 0.000000 m (Arm.L), rotation 0.000° ().

Continuous thrust stayed visible throughout grounded idle, takeoff, hover and landing across 376 frames. Intensity 0.380–0.910. Circuit topology preserved.

Completed player build restored Manual after the automatically selected Automatic mode.

cancellation at PreGrip preserved the same installed wire and the circuit.

cancellation at Extracting preserved the same installed wire and the circuit.

native disconnection, terminal occupancy and every unrelated circuit connection after same-cable transport.

The mouse-driven Suggest a wire action selected Assisted for the proposal and restored Manual.

cancellation during native transport finished safe return with only the extracted connection removed.

Full-character grounded idle. 55 transforms, 70 frames; root 0.000000 m, shell drift 0.000000 m; largest part drift 0.000000 m (ActualTip_3), rotation 0.000° ().

[Unity Play Mode trace](Native_player-recovery_20261205_211845_063/Verification.txt) · [Player-hover-and-recovery](Native_player-recovery_20261205_211845_063/Player-hover-and-recovery.mp4)
