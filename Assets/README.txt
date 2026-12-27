SPARK CHARACTER MATERIAL RECOVERY
Unity 6 / URP - Editor-only tool

Problem: Spark character scene renderers have Missing (Material) slots while
Assets/ProjectSpark/FinalCharacter/Source/Spark.fbx has valid assignments.

INSTALL
1. Back up your current scene/prefab or commit your changes.
2. Exit Unity Play Mode.
3. Copy the included Assets folder into your Unity project root:
   D:\Project_Spark_Master_Project\Project_Spark
   Merge folders; no existing project source needs replacement.
4. Wait for Unity to compile.

REPAIR
1. Select Spark_Final_Visual (preferred) under SparkV5Pro in the Hierarchy.
2. Tools > Project Spark > Character Materials > 1. Audit selected character.
3. Read the Console for recoverable and unresolved slots.
4. Tools > Project Spark > Character Materials > 2. Restore missing materials.
5. Confirm, inspect both hands and body, save the scene, and test Play Mode.
6. For a persistent prefab repair, open the writable character prefab in
   Prefab Mode and repeat on its root. Save the prefab. Repeat audit in any
   scene that has its own missing-material overrides.

SAFETY
- Uses the exact imported FBX mesh reference and original slot order.
- Only changes missing slots and includes inactive child renderers.
- Never guesses ambiguous meshes or material layouts.
- Keeps existing valid materials, mesh references, animation and transforms.
- Does not change shaders, URP settings or the FBX importer.
- Undo supported before saving; no automatic scene/prefab save.
- If a renderer is skipped, send its Console warning and its Inspector screenshot.
- If Spark turns pink only during Play Mode, runtime material replacement may
  also need inspection; this is an editor recovery tool, not a runtime patch.

UNINSTALL: Delete SparkMaterialRecovery.cs in the Editor folder. Material
repairs already saved in scenes or prefabs remain intact.

VALIDATION: Source reviewed for guarded matching; not compiled or executed in
your Unity project. No claim of a verified in-project repair is made.
