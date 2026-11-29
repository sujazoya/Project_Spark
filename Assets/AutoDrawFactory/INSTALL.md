# Project Spark — Auto Draw Factory v22 (Unity source package)

**Scope:** Working Unity Editor authoring pipeline and reviewed native wiring executor framework. This archive **does not** contain fabricated per-level recipes. Non-wiring board operations need a real `ISparkAutoDrawNativeActionAdapter` wired to the actual project board controllers; the source APIs for those controllers were not supplied.

## Install

1. Close Unity, back up or commit your current project changes.
2. Extract the archive and copy its `Assets/ProjectSpark/AutoDrawFactory` directory into the SAME relative location in `D:\Project_Spark_Master_Project\Project_Spark`. You can instead run `Install_AutoDrawFactory.ps1` in PowerShell after reviewing it. The installer backs up existing Factory files only and **does not touch** Level 20, existing legacy plans, prefabs, scenes, or user saves.
3. Open Unity 6.3.19 LTS and wait for scripts to compile. Open **Project Spark → SUPER AI → Auto Draw Factory → Open Dashboard**.
4. Use **Scan**, **Generate All Drafts**, or **Create/Open Recipe**. The builder automatically creates a recipe asset for each discovered level except protected Level 20; missing source evidence is flagged.
5. For authored source CSV use **Import Authored Recipe CSV**. The source file name must contain a level number, e.g. `Level_003_Recipe.csv`. Required columns `id,action,evidence`; native wire uses `fromId,toId`; optional `targetId,dependsOn`. E.g.:

```csv
id,action,fromId,toId,targetId,evidence,dependsOn
wire1,NativeWire,BAT_POS,SWITCH_INPUT,,Assets/ProjectSpark/Levels/Level03/Wiring.csv#wire1,
wire2,NativeWire,SWITCH_OUTPUT,LED_ANODE,,Assets/ProjectSpark/Levels/Level03/Wiring.csv#wire2,wire1
```

Do not use an example's IDs for actual levels unless the authored layout declares those exact IDs. After editing recipe assets or prefab bindings run **Generate Draft**. Under Auto Sync, source modifications invalidate corresponding reviewed plans.
6. Inspect the exact steps, validate source evidence and native bindings. Press **EXPLICIT REVIEW / APPROVE EXACT DRAFT** only after checking the real schematic and required safety/physical behavior. A valid structure does not prove a correct circuit or a successful Play Mode run.
7. To activate the **optional** Factory runtime router, modify the **existing** `SparkProExecutive.Ask` implementation. Insert this check **BEFORE** its legacy command/intent routing (but keep existing exam, v14 mode, and source authorization rules):

```csharp
if (ProjectSpark.AutoDrawFactory.SparkAutoDrawRuntime.TryHandleFrom(this, question, out string factoryAnswer))
    return factoryAnswer;
```

**IMPORTANT:** The example assumes `Ask` returns `string` and its input variable is `question`. Inspect actual method signature and adapt it; if it handles output by another mechanism, route accordingly. The user's latest `SparkProExecutive` source was not provided, so this step cannot be safely patched or compiled here. Do not insert it if a v21+ router already handles `draw current level`: instead delegate from its existing handler to `SparkAutoDrawRuntime.StartApproved()` to avoid duplicate command ownership.
8. Runtime requires the existing `SparkProExecutive`, `SparkEngineeringControlHub`, and `SparkNativeWireDirector` on the same GameObject. It looks up approved Factory plans in `Resources/SparkAutoDrawFactory` and uses the **real** `SparkNativeWireDirector.TryStartApprovedStep` and `SparkCircuitSystem.HasConnectionBetween`. It refuses missing context, independent examinations, Manual/Assisted ownership, live supply during wiring, invalid terminal IDs, stale or ambiguous plans, and overlapping execution.
9. For PCB actions, implement `ISparkAutoDrawNativeActionAdapter` on the Spark GameObject; each adapter must claim a supported action kind, invoke the real existing board/panel controller, expose a busy flag, verify committed state from native board records, and cancel uncommitted work. No adapter is fabricated for unavailable APIs. The Factory will report those steps as blocked until adapter implementation is provided.
10. Test **Project Spark → SUPER AI → Auto Draw Factory → Run Editor Safety Self-Test**. Next verify compilation, scene loading, real wiring, cancellation, Play Mode objective evaluation, and retained user checkpoints. The full 130-level verification has **not** been run in this environment.

## Automatic new-level creation

Create a normal Project Spark level layout/definition using your existing level editor and provide its **authored** wiring/BOM/board recipe. Auto Sync discovers new `Level_###_Layout` assets, creates a review-required Factory recipe/draft, and prepares validation tasks. It cannot determine electrical correctness from component proximity. This is intentional; no fictional connections or fake completion.

## Constraints

- **Level 20 is skipped** by automated draft generation and runtime handoff. Its existing gameplay and original plan are untouched.
- Existing `SparkNativeWiringPlan` assets are never edited.
- Previously reviewed Factory plans are invalidated, not silently overwritten, when their source revision changes.
- `StartApproved()` only accepts an **exact reviewed** Factory plan and approved Engineering Auto mode.
- No Android APK, standalone player, or production release is created.
- C# source is provided; the user must test compilation and integration in their actual D: Unity project.

### Zero-click synchronization from authored CSV

For a truly automated authoring workflow, save the level's explicit engineering recipe as:

`Assets/ProjectSpark/AutoDrawFactory/AuthoringCSV/Level_003_AutoDraw.csv`

Use the same columns as the example above. Enable **Auto Sync on Level Changes** (enabled by default). Adding or changing the CSV causes the Editor to re-ingest the explicit actions, validate their stable binding IDs, update the draft and invalidate any stale Factory approval. It **does not** invent unknown terminal pairs or silently approve new work. It never auto-ingests Level 20.


## v22.1: Recover existing authored native plans

Run **Project Spark > SUPER AI > Auto Draw Factory > Import Existing Native Wiring Plans** or click **IMPORT NATIVE PLANS** in the dashboard. Existing `SparkNativeWiringPlan` assets are read-only and remain untouched. The Factory imports unique level/layout-matching explicit wire pairs as **unapproved drafts**, with asset paths and dependency hashes as evidence. Level 20 is skipped. Ambiguous or absent plans remain `NeedsEvidence`, rather than guessing.

For Level 123 specifically, no action data can be recovered merely from `Level_123_Layout`; supply the authoritative board BOM/routing/operations, preferably through the CSV schema. The current importer cannot infer the entire 130-level campaign from the level number.
