# Scene replacement and rollback

MainMenu's Executive resolves to `Assets/ProjectSpark/SparkV5/Pro/Generated/Spark AI.prefab`. One Click Full Replacement stages the presentation using that exact source. The original prefab GUID and scene bindings are preserved. Promotion changes the campaign prefab only after the isolated native-tool smoke passes and captured inputs still match.

The production state is recorded in the smoke log and, on promotion, `ProductionReceipt.json`. The staged prefab is under `Assets/ProjectSpark/FlyingRoboReplacement/Generated/`. The base `SparkV5Pro` remains the original model source.

Promotion succeeded. The campaign prefab now loads Flying Robo wherever the MainMenu instance is used. Source search located no separate gameplay scene referencing the campaign variant directly. The production receipt retains the exact backup and content hashes.

In Unity, use **Project Spark → SUPER AI → Flying Robo → RESTORE ORIGINAL SPARK** to restore the prior prefab bytes. The command checks the backup and promoted asset hashes before replacing anything. MainMenu's scene bytes are retained.

The restore command ran in Unity Edit Mode. Unity reimported the byte-identical original prefab, verified one original Executive, and resolved the authored MainMenu binding. [Edit Mode rollback evidence](EditMode_Verification.txt)

The upgraded visual was then staged and promoted again through the native-tool gate. The production receipt matched the campaign prefab, MainMenu, the generated visual model and both original backup files. The Level 20 layout, definition and draft plan matched their pre-migration SHA-256 values. [Final promotion evidence](NativeToolSmoke.txt)

The authored Bootstrap scene reached MainMenu in a fresh Play Mode session. Level 2 → 91 → 2 loaded through the existing campaign manager with the same Flying Robo and original Executive. [Bootstrap and level transition evidence](LevelTransitions.txt)
