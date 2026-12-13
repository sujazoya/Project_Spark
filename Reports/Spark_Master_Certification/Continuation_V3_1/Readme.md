# Project Spark V3.1 targeted certification

## Practical development status

| Task | Status | Evidence |
| --- | --- | --- |
| Level 120 pose display | COMPLETED | Unity reproduced the stale elbow pose before the fix. After the fix, the plot redrew when the elbow moved at a fixed tool tip and skipped identical poses. |
| Level 120 panel overlap | PARTIAL | Unity Edit Mode verified exclusive ownership for the board, Auto Draw and Mission, plus restoration when the player leaves the workspace. Fresh gameplay screenshots and Game View pointer checks stopped at the existing RAM gate. |
| CPU and memory | PARTIAL | Level 120 skips hidden console text and plot refreshes while keeping board markers current. Four comparable benchmark runs completed before the UI edit. Their timing results cannot quantify this edit. |
| Spark AI | DEFERRED | Retained 81 passing Smart batches and evidence for 468 distinct IDs. WARP playback stopped before assertions at 4.763 GiB. The other remaining routes have no fresh passing fixture. |
| Campaign approval audit | COMPLETED | The existing 130-level ledger is current for native evaluator observations. The live audit found 128 additional levels without current saved approval. Level 20 retained its read-only result. |
| Additional authorized campaign replays | BLOCKED | The audit found no additional eligible saved plan. |
| Level 21 and 120 profiler captures | BLOCKED | Separate fresh sessions stayed below 5 GiB after Play Mode startup. Their last samples were 4.518 GiB and 4.755 GiB. |
| Individual patch ablations | DEFERRED | The first ablation stopped before Play Mode. The four valid controls stayed within the 15% threshold in aggregate. The current V2 optimization sources are retained. |
| Sentinel and AEGIS | PARTIAL | The candidate Sentinel source integrity check matches. AEGIS strict release fingerprints remain on the reviewed version. The unattended queue is paused. |
| Release readiness | PARTIAL | The current limits are gameplay pointer and visual evidence for the new UI, approval-bound campaign runs and the Level 120 electrical warning follow-up. |

[Failing pose regression](Level120/Before-EditMode.txt) · [Passing pose and ownership checks](Level120/After-EditMode.txt)

The benchmark series uses the saved MainMenu, Unity 6000.3.19f1, Direct3D11, the existing R6.1.4 workload, and one disposable sandbox. Four control trials follow clean, candidate, candidate, clean order. Each subsequent trial removes one optimization patch from the full candidate. Each trial has its own raw samples, launch memory receipt, source hashes, session journal and completion marker. The profiler sessions use separate Editor processes.

The evidence exporter accepts only completed, comparable performance captures. A trial's difference from the candidate median is an observed ablation result. Compare it with the spread of repeated controls before drawing a causal conclusion.

## Repeated control results

Both clean and both candidate sessions completed all five workloads, with 59 measurements per workload per session. The figures below use the median of the two per-session statistics for each condition.

| Workload and metric | Clean | Candidate | Change |
| --- | ---: | ---: | ---: |
| Level 21 native probes, p95 GC bytes per frame | 140,521 | 141,173 | +0.46% |
| Level 120 idle, p95 main-thread processing | 37.54 ms | 39.75 ms | +5.87% |
| Level 120 idle, p95 frame time | 37.44 ms | 39.65 ms | +5.91% |
| Level 120 native probes, median frame time | 20.68 ms | 20.44 ms | −1.15% |

The repeated comparison stayed within 15% on all four metrics. The second candidate run alone approached 15% on Level 120 idle frame time relative to the clean median, so the Level 120 idle results still warrant review. The initial tutorial ablation stopped before Play Mode because the checker did not reach its 4 GiB preflight gate. The detailed CSV includes completed ablations as they become available.

## Native and UI coverage

The verification queue runs the original Spark Live commands and existing native fixtures. Temporary review assets remain inside the isolated Play Mode test and carry no production approval. The campaign audit separates current saved approval, isolated commissioning, official objective replay and V2 evaluator observations. Level 20 stays protected from construction replay.

The live approval audit examined all 130 catalog entries. It found no current saved plan among the 128 additional levels. It retained Level 1’s isolated V2 completion evidence and Level 20’s read-only status. The first WARP replay stopped before assertions when available RAM stayed below 5 GiB after entering Play Mode. The 468 V2 command IDs still have their scoped evidence. New per-command passes require a completed fixture with a named assertion.

The Level 120 change defaults to the board console. Opening Auto Draw or Mission hides the inactive drawers. Closing the active drawer restores the board console. The unified diagnostic overlay gives up its board space while the Level 120 workspace is active. Unity compiled and passed the Edit Mode test using the actual Level 120 prefab and production panel components. Game View raycast and viewport evidence remains open.

The first fresh before-capture attempt was blocked by the existing 5 GiB Play Mode gate. The second attempt still fell below the gate after releasing unused assets. The V2 desktop still remains the original overlap evidence. [Original desktop overlap](Level120_Desktop_Before_V2.png)

## Evidence files

- [Repeated threshold comparisons](Repeated_Threshold_Comparisons.csv)
- [Command verification ledger](Command_Verification_516.csv)
- [Campaign objective replay ledger](Campaign_Objective_Replay_130.csv)
- [Warning classification](Warning_Classification.csv)
- [Save isolation](Save_Isolation.csv)
- [Source SHA-256 manifest](SHA256_Change_Manifest.json)
- [Source diff](Source/Changes.diff)

The V2 clean benchmark log contains 66 warnings across 41 distinct records. The main groups are 48 resistor continuity-return messages, 14 Level 21 and Level 120 lesson messages, three shelf messages and one unresolved target evaluation. The electrical entries remain open until a powered, completed-board replay establishes their impact. The source warning counters and logging remain enabled.

The candidate Sentinel source manifest matches 171 of 171 local source hashes. AEGIS’s previous strict manifest differs on seven protected files and the Sentinel payload, so its release fingerprints remain at the reviewed revision pending ablation, level-specific profiler and gameplay results. [AEGIS fingerprint review](AEGIS_Fingerprint_Review.csv)

For the diagnostic and gameplay retry sessions, the supervisor allows idle import workers to exit, and the isolated Editor can release unreferenced assets before starting a checker. These are startup settings and keep the existing RAM gates in effect. [Unity 6.3 Editor command-line reference](https://docs.unity.com/en-us/engine/6000.3/manual/unity-editor/command-line-arguments/editor)
