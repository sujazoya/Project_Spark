# Project Spark optimization and certification

This report records the starting checkpoint. The completed isolated runs, refresh results and remaining gates are in the [V2 continuation report](Continuation_V2.md).

## Current verification

| Check | Result |
| --- | --- |
| Unity and graphics | The source Editor reported 6000.3.19f1 and Direct3D11. |
| Installed tooling | R6.1.4 and R6.5.3 identify themselves in source and previous runs. The R6.2 collector, R6.3.1 repair receipt, and Absolute V10.12 certification source are present. The active Aegis session passed its previous strict source preflight. Its exact executable revision remains unverified. |
| Updated C# | Runtime and Editor source prechecks passed with Unity's Roslyn compiler and project response files. A full Unity refresh and Play Mode run of the candidate remain pending. |
| Windows save isolation | Unity 6000.3.19f1 verified file and PlayerPrefs canaries under a temporary product identity. The production registry and LocalLow digest matched before and after. This probe used a minimal Unity project. |
| Source integrity | All 170 protected hashes matched the Sentinel manifest, including four explicit candidate revisions. MainMenu's saved bytes matched the frozen baseline copy. |
| Campaign structure | All 130 saved MainMenu bindings resolved the expected definition IDs, layout catalog entries, prefab GUIDs, and local component IDs. This evidence covers saved asset structure. |
| Clean R6.1.4 benchmark | Blocked at launch. The original Editor remained open with unsaved changes and available physical RAM was below the existing 8 GiB launch threshold. The prepared baseline retains the pre-optimization runtime files. |

[Native save probe](NativeSaveProbe.txt) · [Runtime compiler precheck](RuntimeCompilerPrecheck.txt) · [Editor compiler precheck](EditorCompilerPrecheck.txt) · [Campaign audit](CampaignAssetAudit.csv) · [Launch receipt](BaselineLaunch.txt)

## Save handling and recovery

The supervisor copies the project and gives Unity a separate company and product identity. Sentinel requires native save canaries and closed provider and commerce gates before starting a level. The clone uses the native progression API for access to Levels 21 and 120. The original project keeps its own profile. Before-and-after digests cover the known production Editor and player registry roots and LocalLow save tree.

The journal records Play Mode entry, checker output, normal completion, and interrupted stages. Partial evidence stays with the run. The persistence inventory lists source references to PlayerPrefs, JSON files, board checkpoints, progression, inventory, account stores, cloud services and commercial transactions. Runtime reachability of those writers still needs verification in the full sandbox. [Persistence inventory](PersistenceInventory.csv)

## Historical performance investigation

The earlier Sentinel comparison recorded 38 increases above 15% across 70 measurements. These included ten memory, nine managed allocation, seven frame-time, six main-thread timing, three draw-call and three SetPass comparisons. Total used memory was roughly 48–50% higher across the five workloads. Level 120 p95 draw calls were 20.1% higher. The old run executed thermal and hotspot work before the benchmark. The sequence and the rendering differences require a clean replay to establish causation. [Prior regression report](../SparkSentinelR653/20261212_105028_145_ca9fc9e9/Regression.csv)

| Workload | Earlier independent p95, ms | Earlier Sentinel p95, ms |
| --- | ---: | ---: |
| MainMenu idle | 29.07 | 51.12 |
| Level 21 idle | 34.18 | 40.98 |
| Level 21 native selection probes | 48.61 | 36.54 |
| Level 120 idle | 31.18 | 69.37 |
| Level 120 native selection probes | 31.86 | 47.42 |

Sentinel now runs its benchmark before fixtures and diagnostic profiling. The resistor tutorial skips repeated slot scans and formats explanations when the displayed inputs change. Recycle prompts skip inactive-bin and healthy-resistor work and write transforms when their position or rotation changes. VFX reuses a component list and formats status when the binding count changes. Canvas pre-render, HUD and character costs still need investigation in a matched capture. Fresh before-and-after performance evidence is pending.

## Remaining certification and rollback

Full sandbox Play Mode, electrical construction, measurements, resistor recycling, NEXUS and OMEGA, original-hand manipulation, teaching, progression, live save and restore, cancellation, recovery, and visual regression remain unverified in this pass. The older Aegis strict preset retains its original source pins. The candidate has its own Sentinel hash manifest and needs Aegis review before use with that exact-baseline preset.

The clean benchmark is prepared. Resume when the source Editor closes normally and the RAM gate passes. Compare against the candidate at matched graphics, resolution, quality, and native level identities. The supervisor exports completed reports and ZIP evidence to this folder.

Rollback starts with the original files in the change manifest. Check current digests before restoring to preserve later edits. Remove only the newly added supervisor and Editor files when reverting the integration. Existing asset GUIDs and the saved MainMenu were preserved. No APK, AAB, or player build ran. [Change manifest](ChangeManifest.json)
