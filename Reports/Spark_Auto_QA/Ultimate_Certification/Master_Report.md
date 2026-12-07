# Spark Auto QA Studio evidence

The current run opened the production MainMenu, loaded the authored Level 21 layout, and ran the production Send control with mouse input and prepared text. Component and terminal setup used the authoritative selection controller. Capture used one Recorder at a time. The QA window keeps a per-run checkpoint, exact authored dependency fingerprint and an unresolved-stage retry.

| Stage | Result | Evidence |
| --- | --- | --- |
| Grounded idle | Review | Motion and visual evidence collected for review. / No speech playback sampled. |
| Speech and return to idle | Passed | Recorded speech opened the mouth and the character returned to idle eligibility. / Actual playback observed. |
| Reject missing flight target | Passed | Spark Live asked for an active target and left the flight controller idle. / Actual playback observed. |
| Recovery readback | Passed | A new player Send input returned the real grounded flight status. / Actual playback observed. |
| Grounded takeoff | Passed | Native takeoff settled. / Actual playback observed. |
| Airborne idle | Passed | 297 samples; thrust 297; 47 monitored parts. Vertical range 35.2 mm; horizontal drift 0.00 mm; body turn 0.00°; relative part drift 0.00 mm / 0.00°. / No speech playback sampled. |
| Landing | Passed | Native landing settled and both original hands returned to rest. / Actual playback observed. |
| Selected-object flight | Passed | Native observation flight arrived and the authored target remained selected. Selected-object observation route: 1 swept waypoint(s), destination (-0.082, 1.268, -1.386). / Actual playback observed. |
| Landing after observation | Passed | Native landing settled and both original hands returned to rest. / Actual playback observed. |
| Left native hand | Blocked | Execution requires player confirmation. Game View Back cancelled the request before dispatch and preserved player control. / No speech playback sampled. |
| Right native hand | Blocked | Execution requires player confirmation. Game View Back cancelled the request before dispatch and preserved player control. / No speech playback sampled. |
| Dual native hand | Blocked | Execution requires player confirmation. Game View Back cancelled the request before dispatch and preserved player control. / No speech playback sampled. |

The idle presentation keeps the original rigid arms on their authored shoulder sockets while the native hands are parked. Grounded Joker performances remain available. Stationary airborne hover uses a 4.5-second vertical cycle and suspended ambient gestures. Native pose ownership, contact targets and collision checks remain authoritative.

The continuing-link metric tracks visible link pool IDs from the wrist, with independent axial twist, tangent swing and deployment counts. The first corrected measurement found swings over 110° as speech returned to the small resting chain. The regression comparison records the same stages after the socket-pose change. Solver clearance metrics and visual footage support different checks.

## Evidence

- [Game View recording](20261207_012741_050_a508ce/gameview.mp4) and [stage report](20261207_012741_050_a508ce/report.json).
- [Cinematic recording](20261207_012951_489_e21178/cinematic.mp4).
- [Recording integrity](Recording_Integrity.json), [joint continuity](Joint_Continuity.csv), [collision sampling](Collision_Analysis.csv), and [recorded frame pacing](Performance_Analysis.csv).
- [Player input trace](Command_Recovery.csv), [checkpoint](Progress_Checkpoint.json), [regression comparison](Regression_Comparison.csv), and [source manifest](Source_Change_Manifest.json).
- [Isolated cooperative manipulation and cancellation](Isolated_Hand_Regression.txt) — passed ([video](Cooperative_Hands.mp4)).
- [Whole-rig hover, pause and gesture regression](Idle_Hover_Regression.txt). The 30 and 60 FPS recording rates use Recorder’s capture clock. The capture-free run measures actual Editor frame pacing.
- [30 FPS hover clip](Idle-hover-30fps.mp4).
- [60 FPS hover clip](Idle-hover-60fps.mp4).
- [Focused landing follow-up](Landing_Continuity_Verification.txt) — 4/4 stages passed. [Video](20261207_014545_665_8ca96d/gameview.mp4).
- [Capture-free Level 21 frame pacing](Unrecorded_Frame_Pacing.txt) — 720 unrecorded frames, 12.4 s. Median 15.32 ms; p95 25.41 ms; p99 33.52 ms; max 57.89 ms; mean 58.29 FPS. Frames over 33 ms 9. Topology preserved.
- The final D3D12 test saved 720 warm frames and Player CPU samples before Unity exited in the graphics worker. Windows records an access violation in AMD amdxc64.dll. The trigger within the graphics stack remains unresolved. [Interrupted profiling](D3D12_Interrupted_Frame_Pacing.txt) and [Windows/Unity diagnostics](D3D12_Crash_Evidence.txt).
- [Saved MainMenu revision check](MainMenu_Revision_Evidence.txt). The full replay and profiling preceded a later scene save. The focused player replay was repeated on the later saved scene.
- [D3D11 recovery run](D3D11_Frame_Pacing.txt) — 720 unrecorded frames, 13.8 s. Median 17.72 ms; p95 27.74 ms; p99 33.52 ms; max 63.68 ms; mean 52.00 FPS. Frames over 33 ms 9. Topology preserved. The recovery used a launch flag for the Editor session.
- Actual Unity recording stills are in [Screenshots](Screenshots).

## Earlier checkpoint and release gates

Visual acceptance requires review of the recordings. The three hand commands still require a human to select **Confirm** in their Spark Live review dialogs. This replay checks **Back** against the native request ID and verifies unchanged topology and player mode. The separate cooperative fixture uses an isolated native object and does not authorize a player command.

The authored Level 21 draft has blank reviewed source and engineering revisions. To review it, open **Project Spark → SUPER AI → Auto Draw Factory → Open Dashboard**, select Level 21 and choose **Review exact draft**. Inspect the exact actions and their evidence. Enter the human reviewer in **Reviewer** and use **Approve reviewed revision** only after the current revision is verified. Run the production wiring check through Spark Live after approval.

Neighboring levels, the full facial and gesture library, all collision pairs throughout maximum extension, live microphone capture, and player-device testing still require evidence. The Play Mode capture used prepared text with actual mouse and simulated touch events. No production approval was created.

<!-- GUIDED-NATIVE-CERTIFICATION -->
## Guided native animation and personality certification

Unity Editor uses the existing Spark Live and NEXUS confirmation. The guided runner waits on the exact request ID and resumes after the player acts in Game View. Each confirmed action opens a separate cinematic clip. The inspection commands verify original-hand stand-off and retraction. The sequential dual-hand command does not establish simultaneous contact or object manipulation.

### Joker personality showcase

- [Extended Unity recording](20261207_015509_766_7d278a/cinematic.mp4), [visual review stills](20261207_015509_766_7d278a/Joker-Review.png) and [stage results](20261207_015509_766_7d278a/report.json).
- Full-stream video decoding verified 6710 frames over 229.1 seconds.
- Speech and return to idle · **Passed** · Recorded speech opened the mouth and the character returned to idle eligibility.
- Grounded Joker library after speech · **Passed** · 16/16 actual runtime performances completed. Review visual timing and contact in the recording.
- Grounded takeoff · **Passed** · Native takeoff settled.
- Airborne Joker library · **Passed** · 16/16 actual runtime performances completed. Review visual timing and contact in the recording.
- Landing · **Passed** · Native landing settled, both original hands rested, and continuing links stayed within the rotation limit.
- Airborne showcase horizontal envelope measured 0.000 mm across 1399 sampled body positions. Visual timing and individual contact still require video review.

### Level 21 guided gameplay

- [Current guided checkpoint](20261207_022254_579_2bc399/Progress_Checkpoint.json) and [native decision](20261207_022254_579_2bc399/03-player-decision.json).
- Left native hand · **Player confirmed** · Resistor_1 kΩ
- Right native hand · **Player confirmed** · Resistor_1 kΩ
- Dual native hand · **Player confirmed** · Resistor_1 kΩ
- Left native hand result · **Passed** · VERIFIED POSE: Left verified pose and rest (gap 0.00 mm); Inspection pose verified at a collider-cleared stand-off. No object was gripped, carried or moved. | Actual playback observed. | Joint-change proxy max L/R 129.3/65.4 deg; samples >45 deg L/R 21/2. Continuing link IDs are tracked from the wrist. Inspect swing, twist and deployment separately.
- Right native hand result · **Passed** · VERIFIED POSE: Right verified pose and rest (gap 0.00 mm); Inspection pose verified at a collider-cleared stand-off. No object was gripped, carried or moved. | No speech playback sampled. | Joint-change proxy max L/R 119.1/141.6 deg; samples >45 deg L/R 1/22. Continuing link IDs are tracked from the wrist. Inspect swing, twist and deployment separately.
- Dual native hand result · **Passed** · VERIFIED POSE: Right verified pose and rest (gap 0.00 mm); Left verified pose and rest (gap 0.00 mm); Inspection pose verified at a collider-cleared stand-off. No object was gripped, carried or moved. | Actual playback observed. | Joint-change proxy max L/R 97.6/119.7 deg; samples >45 deg L/R 22/23. Continuing link IDs are tracked from the wrist. Inspect swing, twist and deployment separately.
- Reviewed Level 21 wiring result · **Blocked** · Failed: No unique approved, unchanged practice plan matches this level/layout.
Build manually or choose Get a hint for this level. | No speech playback sampled. | Joint-change proxy max L/R 0.0/0.0 deg; samples >45 deg L/R 0/0. Continuing link IDs are tracked from the wrist. Inspect swing, twist and deployment separately.
- [Native motion recording](20261207_022254_579_2bc399/01-native-motion.mp4).
- [Native motion recording](20261207_022254_579_2bc399/02-native-motion.mp4).
- [Native motion recording](20261207_022254_579_2bc399/03-native-motion.mp4).
- [Fixed-link measurement](20261207_022254_579_2bc399/01-native-geometry.csv) · largest observed shoulder-to-palm span 2.847 m. Configured reach 6.000 m.
- [Fixed-link measurement](20261207_022254_579_2bc399/02-native-geometry.csv) · largest observed shoulder-to-palm span 2.799 m. Configured reach 6.000 m.
- [Fixed-link measurement](20261207_022254_579_2bc399/03-native-geometry.csv) · largest observed shoulder-to-palm span 2.886 m. Configured reach 6.000 m.

### Remaining gates

Maximum-range physical reach and simultaneous cooperative grasp, lift, rotation and placement require their own gameplay evidence. A completed stand-off cycle cannot establish either. Level 21 native wiring requires a revision-bound reviewed plan and the separate in-game confirmation. The current Factory draft has blank review revisions.

The matched D3D11 replay completed at 27.74 ms p95. D3D12 measured 24.39 ms p95 in the 720-frame cohort saved before an AMD driver access violation. The graphics crash remains open. D3D11 is a temporary Editor launch flag. [Graphics evidence](D3D12_Crash_Evidence.txt).

<!-- QA-SESSION-RECOVERY -->
## Interrupted session recovery

Unity reopened the saved MainMenu and loaded the authored Level 21. Recovery matched the layout dependency revision and resolved the resistor using its saved hierarchy key. The runner independently verified the authored 1,000 Ω value, selected the component through the native controller, and presented a new Spark Live confirmation. Saved MainMenu bytes matched before and after recovery.

The player confirmed the first recovered request. The original left hand executed and produced a cinematic clip and native geometry telemetry. The QA runner recorded a timeout because narration was still active when the native hand finished. That evidence remains attached. The runner now separates observed native completion from narration. The first restart confirmed the stage could be recovered. The player reported that the latest confirmation did not accept input. The new replay restores the normal player input settings and releases its virtual devices immediately after dispatch.

The current replay verified the Confirm target through the Unity event-system raycast with zero simulated pointers attached. The player separately confirmed all three hand stages. The native controller verified the left, right and sequential dual-hand poses, reported 0.00 mm stand-off error, and returned the original hands to rest. The approved Level 21 wiring plan is still missing, so the production workflow rejected wiring before dispatch.

- Left native hand · **Passed** · peak sampled continuing-link change 129.3°, measured reach 2.847 m. [Video](20261207_022254_579_2bc399/01-native-motion.mp4) · [review stills](20261207_022254_579_2bc399/01-motion-review.png).
- Right native hand · **Passed** · peak sampled continuing-link change 141.6°, measured reach 2.799 m. [Video](20261207_022254_579_2bc399/02-native-motion.mp4) · [review stills](20261207_022254_579_2bc399/02-motion-review.png).
- Dual native hand · **Passed** · peak sampled continuing-link change 119.7°, measured reach 2.886 m. [Video](20261207_022254_579_2bc399/03-native-motion.mp4) · [review stills](20261207_022254_579_2bc399/03-motion-review.png).

All three recordings decoded end to end. Visual animation acceptance remains open. Continuing links showed visible snaps during extension and withdrawal, and the Level 21 capacitor analyzer occluded parts of the left-hand recording. These stand-off operations do not establish component grasp, simultaneous contact or maximum reach.

- [Saved confirmation screenshot](20261207_022254_579_2bc399/01-player-confirmation.png) and [current checkpoint](20261207_022254_579_2bc399/Progress_Checkpoint.json).
- [First recovered hand recording](20261207_021359_058_c6c719/01-native-motion.mp4), [geometry](20261207_021359_058_c6c719/01-native-geometry.csv) and [first recovery evidence](Recovery_Verification.txt).
- [Interrupted checkpoint](20261207_015925_110_48f968/Progress_Checkpoint.json) and [stage restart evidence](Restart_Stage_Verification.txt) and [input handoff evidence](Input_Handoff_Verification.txt) and [finished Play Mode trace](Guided_Native_PlayMode_Verification.txt).

Open **Project Spark → QA Studio → Animation and Gameplay Audit**. **Resume Previous Session** queues unresolved stages in order. **Restart Failed Stage** queues the selected failed or unfinished stage. **Recover Interrupted Audit** locates the last interrupted attempt. Recovery uses persisted data, binds new runtime objects, keeps existing outcomes and never carries a confirmation across sessions. Unity Play Mode closure and a single-stage restart were exercised. An Editor shutdown and abrupt process termination were not forced.

<!-- MECHANICAL-CONTINUITY-V5 -->
## Mechanical Hand Continuity V5

The installed patch compiled. See the separate Unity solver probe, native regressions and matched player replay evidence. [V5 verification report](MechanicalContinuityV5/Verification_Report.md)

<!-- ADAPTIVE-MECHANICAL-MOTION-V6 -->
## Archived Adaptive Mechanical Motion V6 verification

Both experimental switches were off during that verification. The experiment and its switches have since been removed. [V6 verification](MechanicalMotionV6/Verification_Report.md)

<!-- PRODUCTION-V5-RESTORE -->
## Production V5 restoration

The V5.1 collar feed and V6 predictive experiment were retired. Production V5 is active. The earlier V6 evaluation remains available as historical evidence. [Restoration and verification](MechanicalContinuityV5/Restore_20261207_104115/Restore_Report.md)
<!-- /PRODUCTION-V5-RESTORE -->

<!-- DESIGN-B-V2-VERIFICATION -->
## Design B V2 on the saved MainMenu

The restored V5 native rig now drives the visual sleeves. Saved-scene reload, distance quality, cooperative hand motion, Level 12 stock placement, the isolated Level 21 FORGE replay, and the recovered personality audit passed. The Editor replay used a transient review for Level 21. Production review remains pending. [Design B verification and recordings](../../Spark_Final_Character/DesignB_Final/Verification_Report.md)

<!-- DESIGN-B-FINAL-POLISH -->
## Design B final polish

The saved-scene candidate recorded 5.516 m confirmed reach, 698 owned arm frames and 0 visual fallbacks. See the signed deformation, isolated sleeve timing, real Game View facial evidence, native verification and remaining reviews. The registry records 516/516 current scoped commands. Smart passed 81/81 batches covering 468 commands. Independent replays verified 48 additional routes. [Design B final polish evidence](../../Spark_Final_Character/DesignB_Final/Verification_Report.md)
