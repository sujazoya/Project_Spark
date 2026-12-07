# Level 109 recovery certification

The Level 109 authoring scene reopened with 161 restored model references and zero missing prefab instances or scripts. Unity verified all 130 authored campaign layout registrations. 130 passed the serialized layout, definition, script, prefab and enabled-mesh checks. Level 109 has six authored objectives, 124 placements, 164 route tasks, 54 plated spans, and 328 bound route endpoints.

- Gameplay and neighboring replays are recorded in the [gameplay verification](Level109_Gameplay_Verification.md).
- The installed system was Smart Build V2.0 Ultimate. Its updated audit result is **PREFLIGHT_BLOCKED with 13 findings classified as blocking**. The initial baseline contained 3010 blocking findings.
- Existing readiness and approval gates remain active. No player build ran.
- Rollback is available for each modified source and scene file. Match its path and original SHA-256 in the backup manifest. Restore the original scene and generator source together if reverting the authoring repair. Remove the corresponding new recovery and extracted script files only as part of that rollback.

[Backup manifest](Backup_Manifest.json) · [Changed files](Modified_Files.csv) · [Outstanding findings](Unresolved_Assets.csv)

The GUID inventory checked **51,931** source metadata files and found no duplicates before the final test-support import. [GUID health](Guid_Health.json)

## Final audit findings

| Severity | Code | Count |
| --- | --- | ---: |
| BLOCK | BROKEN_SERIALIZED_OBJECT | 5 |
| BLOCK | DIRTY_SCENE | 1 |
| BLOCK | MISSING_SCRIPT | 2 |
| BLOCK | WINDOWS_PIPER | 5 |
| INFO | AUDIT_SCOPE | 1 |
| INFO | OPTIMIZATION | 1 |
| INFO | RAM | 1 |
| PASS | COMPILER | 1 |
| PASS | DISK | 1 |
| PASS | SCENES | 1 |
| PASS | TOOL_JDK | 1 |
| PASS | TOOL_NDK | 1 |
| PASS | TOOL_SDK | 1 |
| WARN | BROKEN_SERIALIZED_OBJECT | 9 |
| WARN | MISSING_PREFAB_GUID | 2 |
| WARN | MISSING_SCRIPT | 3002 |
| WARN | STARTUP | 1 |
| WARN | TOOL_Gradle | 1 |

The two legacy battery and bulb source prefabs are genuine dependencies of early layouts and protected Level 20. Current materialized campaign layouts pass their missing-script checks. Build preflight still blocks on the unresolved legacy script slots in those source prefabs. The current project has no verified equivalent script binding to restore there. Android preflight also flags the Windows Piper payload under StreamingAssets. [Full Smart Build audit](SmartBuild_Final_Audit.json)

**Certification status.** The Level 109 repair and native gameplay replay passed. Project-wide build certification remains open while the final audit reports blocking findings.

## Editor test side effect

The built-in Unity Edit Mode runner saved MainMenu during test setup. Its saved SHA-256 differs from the earlier player-verification checkpoint. The diff against Git includes RectTransform layout fields and serialized rig settings. The current file was backed up and the prior exact bytes were unavailable in the checked backups and Git revisions. The recovery test entry point now checks for dirty scenes before calling the built-in runner.

## Exact remaining build blockers

- MainMenu has saved broken references to a TextMesh Pro material and two cable collider meshes. The MonitorScreen canvas points to the same unavailable TMP material on four text objects.
- The absent material is GUID `7f99e36bff374fb4d8ad269e79654f9e`. Monitor labels affected are Result Value, COMPONENT INSPECTION, Result Title, and Result Status. The two direct MainMenu labels are WHITE and Text (TMP).
- The absent MainMenu cable collider mesh is GUID `3f8b0667747d2c14e97a8bddfa937a3e`, local ID `6209164307731938744`. The serialized owners are cable negro and cable rojo.
- The audit retained five blocking missing-reference findings covering 13 references after applying runtime overrides. The raw report preserves the owning prefab and scene rows. The separate missing-script findings in the legacy battery and bulb source prefabs represent six script slots.
- Build preflight still records one dirty open scene and the five Windows Piper executables and libraries packaged under Android StreamingAssets.

Two other missing prefab GUIDs were found outside the verified runtime dependency roots. They remain in the full audit as warnings. The old `Env.prefab` has a missing `RoomTry2a` instance and is referenced by `BenchSave.unity`. The available `RoomTry2.fbx` lacks an exact source match. The second warning is the missing model in `sci-fi-TEXTURE.prefab`.

[Final audit](SmartBuild_Final_Audit.json) · [Recovery backups](Backup_Manifest.json) · [Editor verification log](Unity_Editor_Verification.log)
