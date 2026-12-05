# Project Spark production hardening

## Final blocker closure

**516/516 commands have current scoped behavior evidence.** The registry records 468 commands across 81 passing Smart batches and 48 independently verified commands. Two Level 1 MATRIX records returned to current status. One targeted geometry batch passed its retry after an earlier attempt missed the timed visibility assertion. [Smart retry](../../../Spark_Master_Completion/Evidence/Smart_Behavior_20261205085707078.txt) · [Current registry](../../../Spark_Master_Completion/Ability_Registry.csv)

Two consecutive Level 1 replays connected all three wires with power isolated, withdrew the original right hand after each connection, then passed the official objective and both MATRIX commands. The LED connections now request the existing collision-aware withdrawal planner. It selected a paired wrist and elbow detour with the original LED and colliders in place. The two replays recorded 314 and 306 tabletop checks, zero penetrations, and minimum tabletop clearances of 0.1259 m and 0.1248 m. [First replay](Level_001_Closure_Replay_1.txt) · [Second replay](Level_001_Closure_Replay_2.txt) · [Planned waypoint trace](Level_001_Planned_Detour.txt)

The current saved MainMenu reloaded with zero missing script slots and kept SHA-256 `99489A84A598CD23C34B152FDD326F56D5B11CA103F98705943BA28FB03DDDB9` throughout closure. Protected Level 20 assets, the original shoulder collars, the accepted FBX, its face, visor and materials, and the saved checkpoint were preserved by the affected replays. [Protected file hashes](Closure_Protected_Hashes.csv)

### Sustained Editor profiling

Each Level 21 sample used the same idle scenario with 150 warm-up frames and 240 recorded frames. The earlier hardening sample used an earlier saved-scene revision. The same-scene pre-fix recorder produced only two global allocation records, so the global comparison uses the prior 240-frame sample. The separate allocation attribution used the same saved scene and a 36-frame capture window. [Same-scene baseline](../Native_hardening-after_20261205_140605_378/Level-21-allocation-sites.tsv) · [Final profiling trace](../Native_hardening-after_20261205_142533_351/Verification.txt)

| Level 21 idle metric | Prior hardening | Final closure |
| --- | ---: | ---: |
| Global managed bytes per frame, mean | 3,512,851 | 3,372,468 |
| Global managed bytes per frame, median | 2,779,122 | 2,655,083 |
| Global managed bytes per frame, p95 | 6,427,094 | 6,124,720 |
| Global managed bytes per frame, maximum | 52,123,540 | 50,334,016 |
| Main thread mean milliseconds per frame | 43.63 | 43.01 |
| Managed collections during capture | 3 | 4 |
| Additional idle solver revisions | 0 | 0 |

With the same saved scene, diagnostics update fell from 130,902 bytes to zero observed, character joint naming from 31,008 to zero, and dashboard polling from 42,736 to zero in the captured Level 21 window. Engineering IMGUI fell from 125,052 to 66,752 and the NEXUS monitor from 34,532 to 19,150. Level 1 teaching-session polling fell from 118,480 bytes to zero observed. These figures describe attributed main-thread samples. They exclude the broader Editor allocation counter. [Level 21 gameplay call sites](../Native_hardening-after_20261205_142533_351/Level-21-allocation-sites.tsv) · [Level 1 gameplay call sites](../Native_hardening-after_20261205_142533_351/Level-1-allocation-sites.tsv)

The highest final captured gameplay-frame allocation was 16,132 bytes. Native panel polling (`SparkUIManager.Update`) and engineering IMGUI still appeared in the largest gameplay samples. Separate Editor profiling captured Console and Scene View repaints and a 15.79 MB sample in `UnitySynchronizationContext.ExecuteTasks`. The exact callback behind that sample remains unresolved. The 50.33 MB global maximum includes all Editor threads and cannot be assigned to that one sample. [Gameplay peaks](../Native_hardening-after_20261205_142533_351/Level-21-allocation-peaks.tsv) · [Editor peaks](../Native_hardening-after_20261205_142533_351/Level-21-editor-allocation-peaks.tsv)

On the clean Level 21 topology the capacitor remained idle. After native wiring and power application the authoritative solver published 63 distinct values, from 0.238 V to 4.768 V before official 3/3. Native extraction and reconnection updated the exact connection and preserved unrelated connections. The native probe measured 5.000 V and played the Editor narration. Current profile, wiring, motion and probe replays contained zero monitor refresh exception stacks. [Native topology and transient regression](../Native_commands21_20261205_142407_185/Verification.txt) · [Probe trace](../Native_probe21review_20261205_141647_657/Verification.txt)

### Character motion, FBX and Factory readiness

Continuous two-hand motion was sampled through a native lift, palm rotation, grip, placement, handover, cancellation and withdrawal. Across 118 motion samples, both moving chains started at the original collar seams. Maximum seam gap and measured link-length error were zero. Visual review used the actual Unity recording. Foreground occlusion limits some close views. [Motion assertions](../Native_cooperative_20261205_141614_549/Verification.txt) · [Unity recording](../Native_cooperative_20261205_141614_549/Cooperative-native.mp4)

Temporary Unity imports verified 2 meshes for the structured-footer Level 128 sample after normalizing unit and axis descriptors and re-exporting, and 489 meshes for the zero-filled-footer Level 75 sample after re-exporting. The 2,257 originals have no serialized campaign dependencies, while manifests and filename-derived Editor tooling still use sources. Retain the sources and their meta files for those tools. After their dependencies are migrated, archive the originals and meta files together outside `Assets` in a reversible operation. [Conversion evidence](../../../Spark_Master_Completion/Evidence/FbxConversionSamples.json)

The earlier Level 21 Factory timeout remains recorded separately from the successful FORGE run. A fresh exact Factory candidate for the current authored layout completed 11/11 native steps and official 3/3. Level 25 retains its 5/5 Factory result. [Bounded Factory timeout](Level_021_Factory_Bounded_Exit.txt) · [Fresh exact Factory pass](Level_021_Factory_Closure.txt) · [Current approval packet](../../../Spark_Master_Completion/16_Production_Review_Candidates.md)

## Earlier hardening baseline

## Saved MainMenu

Unity Play Mode reloaded the saved MainMenu and found zero missing script slots. The baseline contained 43 slots across 41 objects, four on active objects. The repair restored the current native wire toolbar component on its original HUD object. It removed 36 confirmed stale scene components and overrode six obsolete pin components on three scene instances of the legacy battery prefab. The shared battery prefab stayed intact. The two native multimeter probes and active breadboard grid remain authoritative. The slot ledger records each identity, GUID and disposition.

The saved scene changed from SHA-256 `E5F40B46E5A440C4CB853117ECE1F4F6DC931714BC224D76955FE9AD4DE28348` to `499448EA2E3AAE91C822461377CC0E245A1027B3C00F898D2C6DFC01C645F413`. The original scene and meta are backed up in `Backups/Before_Production_Hardening_20261205_130156`. The already-open Editor scene had unsaved edits during reimport. Unity preserved that tab, and the hardening fixture explicitly reloaded the saved file inside Play Mode.

## Performance

The comparable sample is Level 21, with 240 recorded frames after a 150-frame warm-up. Allocation is the global Editor counter. The attribution capture separately samples gameplay main-thread markers with Editor profiling disabled.

| Level 21 idle metric | Before | After |
| --- | ---: | ---: |
| Global managed bytes per frame, mean | 4,530,889 | 3,512,851 |
| Global managed bytes per frame, median | 4,271,441 | 2,779,122 |
| Global managed bytes per frame, p95 | 7,366,445 | 6,427,094 |
| Global managed bytes per frame, maximum | 9,213,965 | 52,123,540 |
| Main thread mean milliseconds per frame | 51.88 | 43.63 |
| Managed collections during sample | 4 | 3 |
| Managed heap delta, bytes | +113,143,808 | +76,165,120 |
| Level 21 transient driver bytes attributed | 24,286,104 | 0 observed |
| Level evaluator bytes attributed | 10,159,332 | 0 observed |
| Camera component lookup bytes attributed | 88,704 | 0 observed |

The Level 21 driver now waits when a clean authoritative solve leaves the capacitor state unchanged with zero current. A dirty result or a newer solver revision wakes it. The camera uses allocation-free component checks. The level evaluator avoids formatting its verbose diagnostic message when the message is disabled. Wire visibility reuses its renderer list. The repaired idle sample recorded zero additional Level 21 solves.

The first Factory replay also exposed repeated NEXUS monitor exceptions when objective row controls were unavailable. The monitor now checks those controls before updating them and reuses history text while the event feed stays unchanged. The refreshed Level 21 and 25 Factory replays recorded zero monitor refresh exceptions. [Monitor regression log](Monitor_Regression.txt)

Level 1 returned one counter record per run, so it cannot support a sustained global comparison. Its separate allocation capture showed the camera lookup drop from 96,768 bytes to zero observed. Remaining measured gameplay sites include the engineering IMGUI display, diagnostics updates, UGUI and character animation. Editor heap, maximum-frame spikes, active tool/voice allocation budgets and on-device performance remain open.

The Smart trace recorded 624 synchronous command dispatches. Median latency was 0.8 ms and p95 was 4.1 ms. The first Level 21 teaching request took 4,845.6 ms and a later request took 38.8 ms. These are dispatch timings. Native motion and spoken playback finish asynchronously. The cause of the first teaching spike remains unverified. [Dispatch timings](Smart_Command_Dispatch_Editor.csv)

## Cooperative campaign coverage

The fixture inspected authored shelf inventory in MainMenu and available campaign layouts, excluding protected Level 20. All 78 reported stock rows have electrical terminals, so the original native shelf path remains in use. No campaign stock received new two-hand bindings. The cooperative native fixture uses its explicit support anchors and a free collision-owned item to verify lifting, rotation, placement, hand-to-hand support and cancellation.

## Character and native gameplay

Fresh Unity replays retained one production Spark, two original calibrated palms and the accepted visor through startup, level changes and a MainMenu reload. Level 21 completed 6/6 native wires and 3/3 official objectives, then verified native extraction, cancellation, safe return and reconnect. The native meter read 5.000 V and the live Editor AudioSource played the measurement narration. The current scene startup and reload preserve the player checkpoint. Sampled the actual continuous extraction and cooperative clips for grip and finger motion. The cooperative close-up crops or partially occludes some arm segments.

- [Reload and character trace](../Native_production_20261205_134427_021/Verification.txt)
- [Level 21 native replay and cancellation](../Native_commands21_20261205_134215_724/Verification.txt)
- [Physical measurement and narration](../Native_probe21review_20261205_131109_438/Verification.txt)
- [Cooperative native replay](../Native_cooperative_20261205_133105_201/Verification.txt)

The visible arm origin now uses the two original rigid shoulder collars on the accepted FBX. The moving links start at the outer seams, and the display solver favors an outward first link. The original native shoulder pivots, hand controllers and contact targets continue to drive gameplay. The updated cooperative replay verified both seams, mid-lift cancellation, carrying, rotation and shared support. [Shoulder close-up](../Native_cooperative_20261205_133105_201/Original-shoulder-collars.png) · [Unity motion recording](../Native_cooperative_20261205_133105_201/Cooperative-native.mp4)

## FBX dependencies and disposition

The 2,257 flagged files have readable binary geometry but import zero Unity meshes. They are FBX 7400 files, with 2,068 structured footers and 189 zero-filled footers. The direct FBX dependency scan found zero serialized GUID references, zero within the 130 authored layout dependency graphs, zero files under Resources or StreamingAssets, and an empty configured Addressables group. Names are referenced in source manifests and tooling. Editor builders use filename-derived references as well as literal filenames.

The structured Level 128 sample had blank property subtypes for both unit-scale and axis metadata. Correcting those descriptors enabled Blender to read two meshes. It still imported zero in Unity until Blender re-exported it. Blender also re-exported a zero-filled-footer Level 75 sample. Fresh Unity imports contained 2 meshes and 489 meshes respectively. The remaining FBX serialization differences have yet to be isolated across the families.

The header scan found the same blank descriptors in 2,137 files, including all 2,068 structured-footer files. The remaining 120 have standard descriptors and zero-filled footers. [Header signatures](../../../Spark_Master_Completion/Evidence/FbxHeaderSignatures.json)

Retain sources and their meta files where manifests or generators still depend on them. A reversible archive is appropriate after each generator and manifest has been migrated or verified independently of the original path. For any required repair, compare object names, pivots, scale, material slots, geometry and subasset references on a representative conversion before replacing assets in place. No source FBX was replaced.

## Approvals

Select `Assets/ProjectSpark/FinalCharacter/Generated/Spark Final Pilot.prefab` and open **Project Spark → Final Character → 12 Record production review (manual evidence)**. Record each requested attestation after viewing the latest evidence.

For Level 1, select the reviewed native wiring asset and use **Project Spark → SUPER AI → Universal Auto Draw → Review Selected Plan**. Use **Spark V5 Pro → AAA Laboratory → 21 - Review and Approve Selected Practice Wiring Plan** to enter the reviewer information. Finish at **SUPER AI → Universal Auto Draw → Approve Selected Reviewed Revision** with **Bind reviewed revision**.

For Levels 21 and 25, use **Project Spark → SUPER AI → Auto Draw Factory → Open Dashboard**. Use **Scan / validate selected**, **Generate selected draft** if needed, and **Review exact draft**. Compare the exact current revision with the native evidence, enter **Reviewer**, and choose **Approve reviewed revision**. See the [revision-bound review packets](../../../Spark_Master_Completion/16_Production_Review_Candidates.md).

The earlier Level 1 review stopped at the LED during right-arm retraction with the output isolated. The two closure replays supersede that result. Production reviews remain pending for the character and Levels 1, 21 and 25.
