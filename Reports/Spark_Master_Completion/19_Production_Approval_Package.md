# Production approval package

This package supports human review of the current Unity Editor candidate. Device and player certification remain open. Production approval is pending.

## Frame pacing

The matched workload used the saved MainMenu, the authored Level 21 layout, settled grounded idle, 1280×720 Game View, High quality, Direct3D 12, and vSync 1 on the Radeon 760M. Each measurement followed 150 warm-up frames and recorded 720 frames with video capture and the Profiler disabled. The solver and circuit topology stayed stable during both runs.

| Wall-clock metric | Before | After |
| --- | ---: | ---: |
| Median | 16.57 ms | 16.75 ms |
| p95 | 53.01 ms | 27.62 ms |
| p99 | 59.52 ms | 39.28 ms |
| Worst frame | 82.94 ms | 63.15 ms |
| Frames above 33.33 ms | 69 | 15 |
| Mean frame rate | 48.33 FPS | 53.55 FPS |

The separate CPU profiles found recurring shelf interaction work in SparkInteractionController.Update, including repeated scene lookup, and periodic global discovery in SparkVFXAutonomous.LateUpdate. The retained peak-frame paths show 37.96 ms of exclusive shelf interaction before the repair. It fell below the retained peak paths on the retest. The largest retained player-loop VFX discovery sample fell from 63.91 ms to 6.11 ms. The tutorial still performs a bounded fallback search for legacy slots. UGUI CanvasUpdate.PreRender and D3D12 presentation waits remained among the recorded spikes. Raw profiler totals include Editor and Profiler overhead.

[Before capture](../Spark_Final_Character/Final_Certification/Native_frame-pacing_20261205_212644_686/Verification.txt) · [After capture](../Spark_Final_Character/Final_Certification/Native_frame-pacing_20261205_213106_707/Verification.txt) · [Before CPU paths](../Spark_Final_Character/Final_Certification/Native_frame-pacing_20261205_212644_686/Player-CPU-Peaks.tsv) · [After CPU paths](../Spark_Final_Character/Final_Certification/Native_frame-pacing_20261205_213106_707/Player-CPU-Peaks.tsv) · [Editor attribution](../Spark_Final_Character/Final_Certification/Native_frame-pacing_20261205_213106_707/Editor-CPU-Peaks.tsv)

The saved MainMenu fingerprint changed between sessions. A separate run on the current scene revision recorded 720 unrecorded frames, 12.7 s. Median 16.07 ms; p95 26.69 ms; p99 35.09 ms; max 52.73 ms; mean 56.68 FPS. Frames over 33 ms 9. Topology preserved. [Current scene pacing](../Spark_Final_Character/Final_Certification/Native_frame-pacing_20261206_005117_354/Verification.txt)

The frame-time changes removed repeated selection and tutorial scene searches, reused the native pointer ray buffer, and spread optional VFX discovery across frames. The retest preserved the native solver and render quality.

## Gameplay and input

The current Level 21 player replay verified settled full-character idle, uninterrupted cyan thrust, native takeoff and landing, 6/6 wires, 3/3 official objectives, and original-hand recovery through each cancellation point. Player confirmation selected Automatic for reviewed construction and Assisted for one wire, with Manual restored after both. The review used in-memory authorization and left production approvals untouched. [Game View footage](../Spark_Final_Character/Final_Certification/Native_player-recovery_20261206_004924_759/Player-hover-and-recovery.mp4) · [Replay trace](../Spark_Final_Character/Final_Certification/Native_player-recovery_20261206_004924_759/Verification.txt)

Desktop pointer and simulated touchscreen reached the production controls. Desktop keyboard text and Enter returned authored evaluator evidence. Hold Talk reached microphone startup and stopped on release. Physical capture is unverified. The local Vosk service decoded the installed reference audio. Speaking a gameplay instruction through the physical microphone remains unverified. [Keyboard, mouse and voice controls replay](Evidence/Player_Controls_Pre_Action_Cards.txt) · [Local Vosk reference result](Evidence/Final_Vosk_Reference.json)

The command audit covers 491 player-facing routes and 25 developer-only routes. The registry records 325 player-facing command routes with scoped normal-control execution evidence and 491 Game View card selections. It records 465 retain-mode routes, 20 command-scoped routes and six explicit mode choices. Current ordinary-controls evidence remains scoped to the commands and families tested through their actual controls. [Command-mode audit](Evidence/Player_Command_Mode_Audit.csv)

A restarted narration could reuse an empty WAV left by an interrupted Piper process. The provider now publishes completed audio atomically. The replay checked the affected cache keys. [Piper cache replay](Evidence/Piper_Cache_GameView.json)

Smart Play Mode currently accounts for **468 commands across 81/81 passing batches**. The registry labels **516/516** as current scoped behavior, including 48 outside the refreshed Smart set. [Smart batch outcomes](Evidence/Smart_Behavior_Compact.txt) · [Command registry](Ability_Registry.csv)

Unity 6.3 Editor recompiled the gameplay and Editor assemblies after the Piper change. The Smart runner then completed the remaining revision-dependent batches under the current scene fingerprint.

## Approval handoff

1. For the character, exit Play Mode and select **Spark Final Pilot.prefab** in FinalCharacter/Generated. Open **Project Spark → Final Character → 12 Record production review (manual evidence)**. Record each attestation only when its supporting check has passed. Use **Not yet** for open evidence.

2. For Level 1, select **Level_001_NativeWiring_Reviewed.asset**, run **Project Spark → SUPER AI → Universal Auto Draw → Review Selected Plan**, then use **Spark V5 Pro → AAA Laboratory → 21 - Review and Approve Selected Practice Wiring Plan**. Enter the reviewer and authored source. Bind the accepted revision through **Universal Auto Draw → Approve Selected Reviewed Revision**.

3. For Levels 21 and 25, open **Project Spark → SUPER AI → Auto Draw Factory → Open Dashboard**. Use **Scan / validate selected**, compare the source, layout and engineering revisions with the traces, generate a draft when required, obtain evidence for its exact engineering revision, then inspect **Review exact draft**. Enter **Reviewer** and choose **Approve reviewed revision** only after the exact candidate is accepted.

| Candidate | Evidence and review state |
| --- | --- |
| Level 1 | Replay passed. Human review pending. Candidate `9FCC75FD618ADBE71477FC568CCB673883AE473B527A5E3E2DEBBE7A7407DF39`. [Candidate trace](Evidence/Level_001_Production_Candidate.txt) |
| Level 21 | Earlier replay passed. Current engineering replay and human review pending. Candidate `84106E731CB294B78E1E31329FBDE9E06003BE6193FAE817665ACD85F2EF8474`. [Candidate trace](Evidence/Level_021_Production_Candidate.txt) |
| Level 25 | Earlier replay passed. Current engineering replay and human review pending. Candidate `C45B6A5C33F8BAA8EFAFBD7E5D0285DAA77584281844512802747AFBAE532B12`. [Candidate trace](Evidence/Level_025_Production_Candidate.txt) |

Physical Android and Windows player checks, hardware speech recognition of a gameplay phrase, and remaining per-command ordinary input coverage are open. No player build was generated.

## Expanded player-experience verification

**491/491 cards opened** through ordinary Game View controls. **491** were opened using simulated touch. **325/491 routes** have their own ordinary execution evidence. The current registry records **516/516** scoped behavior checks and **81/81** passing Smart batches. The interrupted Smart replay resumed in bounded groups and the TELEKINETIC formation check passed independently. Individual input records and exact open items are in the playability report. Device certification and the existing approval decisions remain pending. [Playability report](18_Real_Player_Playability.md) · [Card replay](Evidence/Player_Action_Cards_PlayMode.tsv) · [Graphics incident](Evidence/Editor_Graphics_Incident.md)

Latest matched Level 21 Editor retest at 1280×720 recorded **25.00 ms p95**, **31.70 ms p99** and **7/720 frames above 33.33 ms**. The separate profile still recorded Canvas and D3D12 presentation costs. Windows recorded an AMD watchdog dump during the earlier interruption. The triggering application, driver, or hardware condition remains undetermined. [Matched profiling trace](../Spark_Final_Character/Final_Certification/Native_frame-pacing_20261206_011831_867/Verification.txt) · [Graphics incident](Evidence/Editor_Graphics_Incident.md)

## Current authored revision check

Unity resolved each candidate through the campaign's authored layout and recomputed the exact review revisions. All three authored source revisions match the earlier candidate traces. The saved plan revisions differ from the current authored revisions. Levels 21 and 25 also have changed engineering dependency hashes, so their earlier native results apply to the earlier engineering inputs.

| Level | Saved revision | Current authored source revision | Review action |
| --- | --- | --- | --- |
| 1 | `3F776F386D2B6A965B048BD32867D2BA7E76AB1A7F46FE67E616779796A71DCF` | `9FCC75FD618ADBE71477FC568CCB673883AE473B527A5E3E2DEBBE7A7407DF39` | Review and bind the current revision in Universal Auto Draw. |
| 21 | `08659EF9BB19A4974CB0198E2ABEF83C5561A30EEF170B042A14E8A77A6472D0` | `84106E731CB294B78E1E31329FBDE9E06003BE6193FAE817665ACD85F2EF8474` | Generate the current unapproved draft and replay its exact engineering revision before recording the human decision in Review exact draft. |
| 25 | `54A314FFED06CC7A3886B9EF75A90E77CC69B0CC5A538B2CAAE95AF298AB6EA7` | `C45B6A5C33F8BAA8EFAFBD7E5D0285DAA77584281844512802747AFBAE532B12` | Generate the current unapproved draft and replay its exact engineering revision before recording the human decision in Review exact draft. |

| Level | Earlier replay engineering revision | Current engineering revision |
| --- | --- | --- |
| 21 | `55177E78982F3CB56F1781196980E734A4C79C7000C6D89F95CB6197550F96A1` | `B68D28143377565D0CFBC42BF5636825C730DFFAC3039E8C87783F6BE7AABC86` |
| 25 | `84E87F8ABF32B9196E05E3721FBC9B3280B65F2D4841347E73C543CCD1FA56F3` | `002E22C6243231E3452C25CC3E4E2BC6FB1DBA282E51F067CA9344BB8915DBDC` |

The read-only check records the full action order and dependency list. It resolved the standalone engineering device port only on Level 20 across the authored campaign layout references. [Unity authored revision and device-port trace](Evidence/Construction_Review_Current_Authored.txt)

## Persistent player execution

**325/491 routes have direct ordinary execution evidence** across the earlier and new Game View replays. The resumable runner registered 323 authored scenarios and recorded 13 expected Level 21 authorization or prerequisite blocks. All 491 cards retain their accessibility evidence. **491/491** have simulated-touch selection evidence. **242** Smart-family outcomes were verified through simulated-touch submission. [Touch replay](Evidence/Player_Action_Cards_Touch_Completion.tsv) · [Native desktop input](Evidence/Player_Keyboard_Desktop_Verified.txt) The Supervisor inspection ran a validated inspection preview in command-scoped Automatic mode and restored Manual without changing the saved preference or acquiring physical tools. Individual unresolved routes and current dependency revisions are listed in the ledger. [Player verification](18_Real_Player_Playability.md) · [Route ledger](Evidence/Player_Execution_Checkpoint.json) · [Editor graphics incident](Evidence/Editor_Graphics_Incident.md)

The latest run added **30** successful direct routes. Of the 491 routes, **325** have successful direct evidence, **10** have an expected block as their only direct outcome, and **156** still require a verified fixture. Real Android and Windows player builds and device testing remain separate evidence stages. [Final native input batch](Evidence/Player_Execution_Batch_20261206_122526.txt) · [Production review candidates](16_Production_Review_Candidates.md)
