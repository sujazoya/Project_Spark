# Runtime Omega V10 integration | Debug project only

Unity 6000.3.19f1, Windows Editor, Android active target. Partial verification. No device performance inference or release certification.

## Installed paths and ownership

- V1 campaign artwork deduplication and monitor changes retained. V2 shelf previews and authoritative purchase/spawn paths retained.
- V3 queue now reuses each job's linked-list node across yields. It also owns V10 panel admission. V8 pressure budgets and V6 owner-scene cancellation remain in effect. Only optional view construction waits. Individual synchronous binds cannot be preempted.
- V4 electrical workspace, V5 AI annotation buffers, V6 tutorial ghost ownership, V7 probe and V9 hologram/schematic pools remain installed. No replacement manager or AI authority.
- V10 shares in-flight GameObject requests for four UI Baker V2 templates. Live and Campaign use separate owner keys and share one bind slot per frame. Existing panel ownership, visibility checks, review queue and memory pressure handlers remain responsible for release. UI scopes follow their owner scenes so persistent panels can survive a scene change. Unity resource reads already underway finish even after dismissal.
- Wire list refresh retains only displayed wire and undo IDs. It updates labels and selection in place, preserving button targets and removing obsolete rows. Empty and history labels are reused. No change to connection, undo, solver or inventory semantics. Text formatting still allocates. No general-purpose delay of AddComponent or Destroy.
- Control Center under Tools / Project Spark / Runtime Omega V10 shows scheduler counters and launches checks from clean OmegaLifecycleTest. Bootstrap regression uses the current Editor profile. Isolated checks use temporary test objects.

## Restore

Close Unity. Compare current file hashes against installed.csv first. Preserve later edits separately. Copy only modified files from Original back to their matching project-relative paths. Remove only the added V10 scripts and their matching metadata, then the empty V10 folders and their folder metadata. Keep Reports. Reopen Unity and recompile. Do not reset the working tree. original.csv and status.txt record the pre-change state.

## Changed source

- Assets/ProjectSpark/RuntimeOmegaV3/Runtime/OmegaFrameScheduler.cs
- Assets/ProjectSpark/UIBakerOmega/V2/OmegaLiveLoader.cs
- Assets/My_Assets/_Project_Spark/Scripts/ProjectSpark/Levels/UI/SparkCampaignPanel.cs
- Assets/My_Assets/_Project_Spark/Scripts/ProjectSpark/VFX/Signal-Wires/SparkWireListUI.cs
- Assets/ProjectSpark/RuntimeOmegaV10/Editor/OmegaCenter.cs
- Assets/ProjectSpark/RuntimeOmegaV10/Editor/OmegaIntegrationChecks.cs
- Assets/ProjectSpark/RuntimeOmegaV10/Editor/OmegaNativeCheck.cs

## Verification

Unity script compilation succeeded. See before.txt and after.txt for Edit and Play Mode output. Both runs use the same scene, eight synthetic wire records and 100 refreshes. Reuse checks the first child. CPU timing excludes deferred destruction, layout and rendering. Thread allocation counter returned zero in the baseline and is not reliable here. V7 is a separate eight-second synthetic stress probe, not gameplay. One pair of runs cannot establish long-term stability.

| Metric | Before | After |
|---|---:|---:|
| totalMs | 610.081 | 4.587 |
| reused | 0 | 100 |
| samples | 1253 | 1136 |
| mean_ms | 6.384 | 7.042 |
| p50_ms | 6.137 | 6.863 |
| p95_ms | 7.991 | 8.580 |
| p99_ms | 11.570 | 13.335 |
| max_ms | 37.041 | 35.766 |
| errors | 0 | 0 |
| warnings | 0 | 0 |
| allocated_delta_bytes | -9904609 | -423744 |
| managed_delta_bytes | -15568896 | -107917312 |
| reserved_delta_bytes | 0 | 0 |
| scene_objects_before | 13 | 13 |
| scene_objects_after | 13 | 13 |

The measured wire refresh cost fell 99.25%. The separate stress test mean, p95 and p99 worsened. No claim of a general frame-rate improvement. Both stress runs ended with 13 objects and zero reserved-memory growth. Negative memory deltas include garbage collection. V3 coalesced two requests and the stress scenario reached the 256-job limit. The queue ended empty. See after.txt for V4/V8 Edit checks, V3/V5/V6/V9 Play self-tests, V2 preview cancellation and V7 stress. These are synthetic checks.

## Bootstrap UI regression

See ui.txt, unity-evidence.txt and the original screenshots and canvas lists under Reports/SparkUIBakerOmegaV2/runV10_639330525294701165*. Bootstrap entered MainMenu. Slot 0 reached GAMEPLAY_READY. Live ran three open/close cycles, eviction and reopening. One Nexus and one monitor were counted. Campaign cancellation, release and retry passed. The run invoked Master and workshop monitor controls and captured their state. Shop, inventory, voltage, learning, whiteboard and wire panels opened. Shop and inventory reopened. No missing script owners were reported at snapshots. The ProjectSpark.LevelProgress preference was unchanged. Snapshot counts are not visual approval. Live readiness took 160 and 389 ms and Campaign readiness 438 and 342 ms including asynchronous waits. These timings warrant profiling on target hardware.

bindings.csv cross-checks 130 distinct numbered definitions against MainMenu references and matching source prefab GUIDs and generated resource keys. This does not establish runtime loadability for all 130.

## Native coverage and residual risk

2026-12-16T21:20:40.3233055Z Native regression
levels=131 activeIndex=0 L21 permitted=True
Level 1 native connect and remove PASS 1
Level 1 native connect and remove PASS 2
Level 1 native connect and remove PASS 3
Level 21 active state=Playing
Returned index=0 progressionPreferenceUnchanged=True

The native run confirmed LEVEL_01 to level_21 and back through LevelGamePlayManager. These are layout transitions in MainMenu. Bootstrap to MainMenu was the scene transition. MainMenu has 131 serialized level slots. Slot 130 (zero-based) repeats the Level 113 definition in slot 112. GetLevelIndex returns the first occurrence. IsCampaignLevel excludes the duplicate when Campaign is present. The extra slot was left unchanged to preserve serialized references and save indices. Consumers using raw LevelCount should be checked before release.

No player unlocks were forced. The wire exercise uses direct game APIs, not pointer input. No end-to-end AI demonstration, full objective validation, continuous physical drag, paid inventory transaction, exhaustive save comparison, mobile run or long memory soak was certified. The UI run uses the existing Editor profile. The isolated scene and profile are different boundaries. The production cinematic replay runner requires a separate QA profile and was not invoked. No graphics, signing, master-project or build changes were requested by the test runner.
