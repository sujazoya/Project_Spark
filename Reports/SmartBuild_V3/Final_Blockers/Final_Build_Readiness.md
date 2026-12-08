# Smart Build V3 blocker verification
Work used Unity 6000.3.19f1 and kept the open MainMenu changes. No player build or production approval was made.

## Before and after

| Audit | Blocks | Warnings | Result |
| --- | ---: | ---: | --- |
| Original ReleaseAAB | 8 | 3015 | PREFLIGHT_BLOCKED |
| DevelopmentAPK | 2 | 11 | [PREFLIGHT_BLOCKED](After_DevelopmentAPK.json) |
| ReleaseAAB | 3 | 11 | [PREFLIGHT_BLOCKED](After_ReleaseAAB.json) |

[Original audit](Before_Audit.json) · [Original Unity log](Before_Audit.log) · [Backups](Backup_Manifest.json).

## Repairs and proof

- **Workshop.** Rebound Env’s missing RoomTry2a instance to the original project’s coauthored RoomTry2 asset. Unity matched both override target local IDs and resolved the nested mesh. The prefab transform, workshop layout and material overrides were preserved. [Provenance](Workshop_Model_Recovery.json) · [Unity readback](assets.txt).
- **Battery and bulb.** The original pin and source component IDs now use SparkTerminal and SparkBattery. The root retains the 9 V source rating and separate 1.5 V fixture rating. The historical ideal source uses the native numerical resistance floor. The bulb keeps its renderer, point light, audio and authored intensity. Its optional electrical input consumes authoritative solver state. The six formerly missing bindings resolve in the source prefabs. [Unity readback](assets.txt).
- **MainMenu.** Restored the original multimeter model and Oxanium font/material from Git with their exact GUIDs and local file IDs. Resolved the SCAN component through a dedicated MonoScript for its original class, and tested a serialized scene candidate with all three tab bindings. Rebound the live SCAN tab through one Undo group. The saved scene still matches its input SHA-256, so Unity’s unsaved edits are available for the user’s next save. The tab also resolves its existing hierarchy references at runtime if optional serialized links are empty. [Original asset hashes](Exact_Git_Restorations.json) · [Staged scene patch](MainMenu_PCB_Tab_Repair.json).

## Unity tests

- **Level 1.** Native construction passed **3/3 wires and 1/1 official objective**, with three safe retractions. [Level 1 native trace](master-blueprint1.txt).
- **Level 109.** Passed **6/6 objectives** in the saved production context, including 124 placements, 164 routes, 54 vias, 328 endpoints and the correct W165 identities. Restored authored art and native evaluations were verified. [Play Mode trace](Level109Acceptance.txt).
- **Campaign and Edit Mode.** The 130 layout structure checks and 8 existing Factory assertions passed under the checkpoint-safe supervisor. These scoped fixtures leave the official fingerprint-bound Unity Test Framework certification gate in place. [Campaign evidence](Campaign_Integrity_Report.json) · [Evidence scope](Scoped_Certification.json).
- **MainMenu interaction.** Mouse and simulated touch passed Spark Live, objectives, diagnostics, AI mode switching, cancellation, original-hand recovery and Chapters → Level 1. Unattended keyboard input still did not reach the focused text field. [Completed controls replay](MainMenu_Controls_Replay.txt).
- **Authoring markers.** Restored 3,127 existing marker bindings across 2,997 prefabs. Unity verified all 17 original class identities, then loaded and checked all affected prefabs. Fourteen markers now live in class-named script files. Prefab fields, local object IDs, metadata and the 130 registered layout prefabs were preserved. [MonoScript verification](Authoring_Marker_Scripts.txt) · [Prefab verification](Authoring_Marker_Prefabs.txt) · [Rollback manifest](Authoring_Marker_Manifest.json).

## Remaining items

- **VFX source.** The missing TV model GUID b6072214267a2764cbdc0ea13703123a has no exact model in the checked Git history and reflogs, local sources, backups, 142 indexed ZIPs and two inspected RARs. The two VFX Graph assets and their prefab wiring were preserved. A matching model with a verifiable source identity and compatible object IDs is still needed. [Archive search](Archive_Search.json).
- **Warnings.** The baseline 3,015 rows were inventoried. They include 3,002 missing-script rows and 11 broken-reference rows marked UNCLASSIFIED, plus compiler observation and free-space warnings. 2,997 missing-script rows are in level authoring assets. A scope label does not establish that an asset is unused. The inventory records 3,013 distinct code, asset and message combinations. The authoring markers are grouped by the original serialized class identity. [Warning details](Warning_Inventory.csv) · [Deduplicated groups](Warning_Groups.csv) · [Original marker identities](Warning_Null_Script_Identity.txt).
- **Entities 1.4.7.** The installed package’s internal Unity.Properties.Internals.asmref names GUID 807be9350277eff4182cd3600de41d3a, which the package resolves to no installed asmdef. The full original log showed three occurrences and zero C# compiler errors. Project source had no direct Unity.Entities code references in the scan. The package remains installed. [Package source excerpt](Entities_Assembly_Reference.txt) · [Full original Unity log](Before_Audit.log).
- **Signing and release gates.** Configure the Android custom keystore locally in Unity’s Publishing Settings. Human approvals and official source-bound Edit Mode and Play Mode XML remain required for production. The open dirty scene must be resolved before a release validation snapshot can be taken.

### DevelopmentAPK exact blockers

- **DIRTY_SCENE** — There are unsaved open scenes.
- **MISSING_PREFAB_GUID** — Assets/My_Assets/_Project_Spark/VFX Graph/VFX/sci-fi-TEXTURE/sci-fi-TEXTURE.prefab: GUID b6072214267a2764cbdc0ea13703123a

### ReleaseAAB exact blockers

- **DIRTY_SCENE** — There are unsaved open scenes.
- **SIGNING** — Release mode requires a custom keystore.
- **MISSING_PREFAB_GUID** — Assets/My_Assets/_Project_Spark/VFX Graph/VFX/sci-fi-TEXTURE/sci-fi-TEXTURE.prefab: GUID b6072214267a2764cbdc0ea13703123a
