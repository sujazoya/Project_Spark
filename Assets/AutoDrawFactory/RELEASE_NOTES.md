# Auto Draw Factory v22 — Delivery and verification status

## Implemented in this source package

- Unity Editor dashboard, level discovery (1–130 and future IDs), search and per-level detail.
- Menu commands for scan, batch draft generation, current selection, structural validation, auto-sync, coverage CSV and safety self-test.
- Non-destructive ScriptableObject authoring recipes and deterministic, revision-hashed generated plans.
- Explicit authored CSV import; dependency-cycle validation and stable terminal-ID checks.
- Topological ordering of action dependencies.
- Exact-revision explicit Editor approval; source drift invalidates old Factory approval without overwriting it.
- Protected Level 20 (no auto generation or Factory runtime takeover); existing SparkNativeWiringPlan assets never edited.
- Runtime reviewed-plan selection with current-level identity, Manual/Assisted/Auto checks, independent exam guard, native Wire Tool delegation and circuit-graph verification.
- Runtime action adapter contract for future native board actions; unsupported operations are blocked, never simulated.
- Runtime pause/resume between actions, cancellation on scene changes and native tool ownership protection.
- Automatic source change tracking is Editor-only, debounced and disabled during Play Mode.
- Power-off requirement before native wire insertion; official evaluator remains authoritative.
- Windows PowerShell installer with backup of existing Factory source.

## Not represented as complete

- The user's entire current D: Unity project is not accessible here, so this source has **not** been compiled or Play Mode tested in that project.
- SparkProExecutive's *latest* method was not uploaded. Exact command registration requires the small manual hook in INSTALL.md or delegation from the existing v21 command router.
- The 130 authored levels do not have 130 known unambiguous electrical recipes in the supplied evidence. The Factory creates blocked, review-required records rather than inventing wiring.
- Actual native board panel/fit/solder/via public APIs are not available in supplied sources; adapter interface is implemented but concrete integrations must use the real APIs.
- Review approval is an authoring approval, **not** automatic evidence of a complete physical or evaluator Play Mode replay.

Use the dashboard after installation and follow the test gates before considering any generated plan production-ready.
- Convention-based automatic authored CSV ingestion (`AuthoringCSV/Level_###_AutoDraw.csv`) with revision-controlled updates; no manual import needed when this source is present.
- Runtime command bridge preserves any level already owned by an approved legacy `SparkNativeWiringPlan` (including existing known-good demonstrations), preventing accidental Factory takeover.


### v22.1 source import fix
- Added **read-only legacy `SparkNativeWiringPlan` discovery** for unique matching levels.
- Imported wire pairs become provenance-tagged, ordered, unapproved Auto Draw drafts.
- Added dashboard and menu command to import existing native wiring plans.
- Remains intentionally conservative: missing board/recipe source evidence is reported, not hallucinated.
- Level 20 is never generated or edited by the importer.
- No actual Unity Editor compile or Play Mode run was performed in this container.
