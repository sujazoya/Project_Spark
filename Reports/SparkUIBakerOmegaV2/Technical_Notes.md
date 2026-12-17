# UI Baker Omega V2 engineering notes

Work is scoped to D:/Debug_Project/Project_Spark. Unity 6000.3.19f1. The master workspace and Android signing configuration were outside the change set.

## Integration

The existing Bootstrap player route opens MainMenu. SparkMainMenuPanelBindings binds the executive and routes assistant visibility through SparkUIManager. The native registration stays alive during a deferred open. OmegaLiveLoader tracks the requested state while Resources.LoadAsync resolves the existing versioned prefab. A close cancels presentation. Unity can still finish its in-flight resource request. The owner rechecks scene and controller lifetime before instantiating. Explicit Bind restores the chat, input and microphone callbacks. The review delegate remains on the owner so player review can request the first open. SelectNexus builds the existing NEXUS view only on demand. Its catalog, native adapters, workflow, OMEGA filtering and pagination stay authoritative.

OmegaSettings controls the retention timeout and Master Monitor overscan. The Live owner evicts a hidden view on timeout or low-memory notification when there is no detached Nexus or busy workflow. A busy instance can remain cached until another pressure event or close. Destruction relinquishes scene objects. It cannot guarantee immediate native or GPU asset reclamation. No global GC or asset sweep is forced.

The Master Monitor remains mounted. Its serialized node and component arrays come from an isolated Editor preview. The original controller walks the ordered nodes to bind runtime callbacks and reapply configuration. This still executes layout and styling code and has a procedural fallback. The registry recycles viewport rows with overscan. Each button closes over a reusable binding whose target changes. Camera controls restore the existing left and right Cinemachine callbacks and safe-area calculation. World canvases, camera rigs and hardware remain scene-owned.

Campaign registration retains the lightweight Chapters opener. First display asynchronously requests shell, chapter and card templates, then instantiates the shell with the briefing region and its serialized labels, scroll views and buttons. BindShell restores delegates, runtime fonts, theme, live preview and presentation. Chapter buttons and mission cards use reusable templates. Active chapter slots are reused. Banner lookups target SparkAAAVisuals/PS-L###/Banner asynchronously and release card references as they leave the visible range. No thumbnail assets were generated. The selected mission can keep a banner visible for briefing. The native router regards pending presentation as requested. Closing during load suppresses presentation. The low-memory handler destroys a hidden view and clears row collections. The list still creates slots for a chapter and all chapter buttons. It is not fully virtualized.

Shop delays catalog creation while the backdrop is closed. Inventory rebinds filtered entries into retained slots and keeps one click callback per slot. The Wire Manager retains its root for the existing captured panel reference and suppresses closed-state row rebuilds. Its Show path refreshes from the authoritative registry.

## Editor workflow

Open Tools > Project Spark > UI Baker Omega V2. Start in a clean Bootstrap scene for Play Mode checks. Bake operations use the debug project's current controllers. The five generated runtime prefabs and settings are under Assets/ProjectSpark/UIBakerOmega/V2/Resources. Spark Live continues to use the existing SparkProLivePanel prefab. Its selected bake creates a separate preview only. Rebuilding a structural template requires a matching controller version. Avoid manually reordering Master Monitor binding nodes.

The verification runner starts through Bootstrap, waits for Welcome, enters MainMenu, resumes the lab and operates UI callbacks. It samples process-wide Unity allocator values, component counts, visible state and screenshot evidence. The pressure test invokes the loader's pressure handler explicitly. It does not reproduce a physical device low-memory notification. The stored progression string is compared at entry and exit. The runner is not a fully isolated save sandbox. Avoid running against valuable player data.

## Backup and traceability

Original contains pre-edit files. Hashes.csv indexes the backup. Status.txt and AdditionalStatus.txt capture scoped Git state. ChangedFiles.csv lists original and generated file hashes. References.txt contains original serialized GUID references. Startup.tsv contains Unity-reported transitive scene dependencies. Construction.tsv and Inventory.tsv are lexical operation inventories from the bake. ReviewedInventory.csv adds current hashes and caller counts to the 293 V1 candidates. SourceReferences.csv contains name matches including potential comments and mixed Editor branches. Neither text hits nor serialized counts prove runtime activity.

The restore buttons archive affected source before copying originals. Full restore also moves V2 assets and tools into a timestamped rollback folder. Selected restore archives the dependent Editor tools as well. These operations have not been exercised against the live project. Review intervening user edits and the backup manifest before executing them. No restore was performed.
