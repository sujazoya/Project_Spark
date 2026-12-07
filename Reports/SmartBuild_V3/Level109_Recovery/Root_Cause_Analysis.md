# Level 109 asset recovery

The 161 missing prefab GUIDs in the original audit all came from `Level_109_Layout.unity`. The older authoring scene was outside the enabled scene list and the campaign layout catalog referenced `Level_109_Layout.prefab` instead. The prefab had none of the 161 broken references. Unity loaded the campaign catalog and inspected the authored layout for all 130 registered levels.

No original metadata for the 161 GUIDs was available in the current asset tree, relevant local backups, Git metadata search, or the supplied archives. The Level 109 model manifest and the original updated Level 109 archive match the current OBJ files byte for byte. Unity verified all 161 candidate GUIDs, renderable meshes, imported root GameObject and Transform local IDs before the scene reference transaction. Preview loading then verified the actual instantiated model names and meshes. The scene metadata, local instance IDs, serialized pose overrides and campaign prefab stayed intact.

The old generator scene also contained 125 local-only script references. The existing placement target and marker classes now have their own Unity script files. The scene binds these exact classes, with 124 placement targets and one marker verified in the reopened scene.

The earlier acceptance fixture required Level 109 to be the last campaign entry. The current test resolves the exact authored Level 109 definition by campaign identity and uses native progression on an isolated Play Mode state with saving disabled.

[Inventory](Missing_GUID_Inventory.csv) · [Recovered assets](Recovered_Assets.csv) · [Unity result](Unity_Recovery_Result.txt) · [Campaign integrity](Campaign_Integrity_Report.json)
