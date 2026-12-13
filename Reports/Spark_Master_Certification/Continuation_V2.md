# Project Spark certification continuation

## Clean benchmark

The source Editor closed normally. The isolated launch recorded 17.11 GiB available physical RAM and 38.65 GiB commit headroom. Unity 6000.3.19f1 compiled the clone and ran the five R6.1.4 workloads at 1920×1080 with Direct3D11. The clone used the latest saved MainMenu and the four preserved pre-optimization runtime files.

| Workload | Original R6.1.4 p95 (ms) | Previous Sentinel p95 (ms) | Fresh clean p95 (ms) |
| --- | ---: | ---: | ---: |
| MainMenu idle | 29.07 | 51.12 | 35.47 |
| Level 21 idle | 34.18 | 40.98 | 37.91 |
| Level 21 native probes | 48.61 | 36.54 | 37.70 |
| Level 120 idle | 31.18 | 69.37 | 35.37 |
| Level 120 native probes | 31.86 | 47.42 | 35.98 |

The run recorded 59 samples per workload, 545 Level 21 native probe hits, 528 Level 120 native probe hits, and zero runtime errors. Both save canaries passed. The original production save digest and the clone's saved MainMenu digest matched before and after. No thermal fixture or diagnostic profiler ran during this baseline session.

The large Level 120 p95 difference from the previous Sentinel run appeared with the pre-optimization files. Current clean p95 total used memory was 5.60–5.85 GiB. The old Sentinel's capture order remains a plausible contributor to its higher numbers. The historical data cannot isolate that effect from differences in scene state, renderer work, or profiling overhead. [Clean run evidence](Sentinel-152946afcf1c428cbddc52d43201d3dd/baseline/Checker/Completion.txt) · [Statistical comparison](V2PerfComparison.csv)

## Candidate and native verification

The independent optimized run completed five of five workloads with the same saved MainMenu, Direct3D11, resolution, quality, native level identities, and probe target counts. Both save canaries passed and the original save digest matched. This pair isolates the candidate's four runtime edits from the earlier change in benchmark order.

| Workload | Clean p95 (ms) | Optimized p95 (ms) | p95 frame-time change | p95 allocated bytes per frame change |
| --- | ---: | ---: | ---: | ---: |
| MainMenu idle | 35.47 | 37.59 | +6.0% | −2.1% |
| Level 21 idle | 37.91 | 38.63 | +1.9% | +0.1% |
| Level 21 native probes | 37.70 | 37.73 | +0.1% | +29.7% |
| Level 120 idle | 35.37 | 44.60 | +26.1% | −3.9% |
| Level 120 native probes | 35.98 | 40.06 | +11.3% | −9.5% |

The matched pair found mixed allocation changes and flagged Level 120 idle frame time and Level 21 probe allocations above the 15% review threshold. A single pair of runs cannot assign these changes to an individual script. Sentinel's integrated diagnostic attempt recorded 4.998 GiB available at its 5 GiB Play Mode preflight and stopped before fixtures. Its integrity audit passed all 170 source hashes and its final player-data digest matched. [Matched comparison](V2PerfComparison.csv) · [Sentinel preflight](Sentinel-ad5fcaaa036241f3a709d78e9f4c515c/sentinel/Checker/Preflight.csv)

## Native gameplay and save isolation

- **Campaign:** All 130 layouts loaded through the native campaign manager, and all 130 have current official evaluator evidence across the transition run and follow-up. Levels 27–29 needed a longer settle and reported 1/6, 1/6, and 0/6 with checkpoints intact. This pass has a fresh full construction completion for Level 1. The other 129 levels have evaluator observations recorded independently of full objective replay.
- **Level 1:** Three original-hand wires registered with power isolated during installation. The official evaluator finished 1/1. The hand completed three collision-checked withdrawals and recorded zero penetrations across 1,016 tabletop samples. Native voltage read 5.0000 V and the exact wire removal check passed.
- **Level 21:** The native switch changed and restored its state. The measurement system returned 1,000 Ω for the authored resistor. The repeat fixture measured 0.005000 A through the native multimeter shunt. A separate two-wire switch loop verified that closing the native switch causes the official evaluator to report a source short.
- **Save and recycle:** The final targeted run passed native progression save and reload, resistor heating, failure, reset and disposal, and series current with native probe wiring. The original Windows PlayerPrefs and LocalLow digest matched after the run.
- **Spark AI:** The initial run passed 79 of 81 configured behavior batches. Two OMEGA batches exposed a mismatch when a diagnostic target was satisfied but the official evaluator stopped at its inactive-source gate. The mission summary now reads the official count and evaluation message. Both commands reported 0 of 3 objectives and the inactive-supply reason in the dedicated regression. All **81 of 81** batches subsequently passed at their current dependency fingerprints, including the 10 native motion and ownership batches. The replay cache contains passing assertions naming **468 of 516** distinct registered IDs. The other 48 IDs lack a named assertion in this replay. The count is scoped to automated fixtures in the isolated Editor and does not certify every ordinary input path or visual behavior.

[Native fixture results](Sentinel-ad5fcaaa036241f3a709d78e9f4c515c/native/Checker/Native/Verification.csv) · [Final native retry](Sentinel-ad5fcaaa036241f3a709d78e9f4c515c/native-retry/Checker/Native/Verification.csv) · [Campaign evaluator ledger](V2CampaignEvidence.csv) · [Level 27–29 verification](Sentinel-ad5fcaaa036241f3a709d78e9f4c515c/campaign-retry/Checker/Native/Campaign_Evaluator_Retry.csv)

[Short-circuit result](Sentinel-ad5fcaaa036241f3a709d78e9f4c515c/fault-retry/Checker/Native/Verification.csv) · [Current AI replay](Sentinel-ad5fcaaa036241f3a709d78e9f4c515c/ability-replay/Checker/Native/Verification.csv) · [Per-command Smart evidence](V2SmartBatchEvidence.csv)

## Separate diagnostic run

Sentinel now waits for an extra 0.5 GiB of startup headroom for diagnostics. The original 8 GiB launch, 5 GiB checker and 3 GiB running gates remain in effect. After the first diagnostic preflight stopped at 4.998 GiB, the retry completed six thermal assertions and captured three Game View screenshots. It reported 12 passes, no failed assertions and three blocked checks. Level 21 and Level 120 hotspot capture each remained below the 5 GiB start gate. The inactive-bin observation had zero prompts to inspect. Native disposal was tested separately. The diagnostic recorded zero runtime errors, 66 warning messages and successful cleanup. The external profile journal independently verified both save canaries and the unchanged production save digest.

MainMenu yielded 12 retained profiler frames. `CanvasUpdate.PreRender` had the highest mean self time at 1.53 ms and peaked at 9.12 ms. `SparkVFXAutonomous.LateUpdate` averaged 0.78 ms of self time and peaked at 2.62 ms. These captures locate costs in MainMenu only. The current benchmark's Level 120 timing and Level 21 allocation changes still need matched level-specific profiling. The Level 120 still also shows the open Auto Draw panel overlapping the board controls.

[Diagnostic results](Sentinel-ad5fcaaa036241f3a709d78e9f4c515c/hotspots/Checker/Verification.csv) · [MainMenu profiler](Sentinel-ad5fcaaa036241f3a709d78e9f4c515c/hotspots/Checker/Hotspots/MainMenu_Idle/TopCPU.csv) · [Level 120 screenshot](Sentinel-ad5fcaaa036241f3a709d78e9f4c515c/hotspots/Checker/GameView_Level120_Idle.png)

## AEGIS

The installed launcher reports **5.3.2** and passed its built-in self-test. A direct comparison found four changed files among the 169 pinned sources, plus a changed Sentinel payload hash. The strict pins still represent the earlier reviewed version. Promotion is held while the matched performance regressions remain open and the refreshed gameplay evidence is incomplete.

The current sandbox runner matched all 170 protected runtime hashes before and after the diagnostic. Unity compiled and ran the Editor fixtures on 6000.3.19f1. The backups and source digests identify the six changed or added source files. No production approval, provider activation, player build or production save change occurred. [Change manifest](V2ChangeManifest.json)

## Open certification items

- The 129 levels without fresh full objective replays need executable authored recipes and current plan authorization where applicable. Transition, selection, solver and evaluator evidence remain separately recorded. Level 20 was covered by the read-only runtime transition pass and remains protected from authored changes and construction replay.
- The 48 registered IDs without named current Smart batch assertions comprise 36 OMEGA, 10 Construction and 2 Robot IDs. The per-command CSV identifies each one. This run also leaves independent visual comparison for hand operations, full production input, live microphone and device qualification outside its scoped results.
- Matched probe and idle profiling for Levels 21 and 120 still requires machine headroom above the existing 5 GiB level capture gate. The visual overlap recorded at Level 120 remains open. AEGIS exact-baseline pins remain on the previously reviewed payload.
