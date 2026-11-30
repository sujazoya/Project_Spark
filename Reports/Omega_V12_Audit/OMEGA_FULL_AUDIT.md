# Titan OMEGA V2–V12 integration audit

30 November 2026 · Unity 6000.3.19f1 · URP · Windows Editor

The installed MainMenu ran with one Spark Pro Executive, one OMEGA director attached to the same original robot, and one NEXUS panel bound to that Executive. NEXUS accepted 200 unique IDs, including 96 OMEGA cards. The 96 phrases match the director's advertised command list one for one. All 15 release generations contribute source to the current installation. Individual capabilities have different runtime evidence in the command and version matrices.

## Runtime ownership

| Boundary | Source and finding |
| --- | --- |
| Player command | `Assets/ProjectSpark/SparkV5/Pro/Integration/SparkProExecutive.cs:263–318` handles Live text and applies the exam and command dispatch rules. OMEGA receives the `ability` prefix in the existing Executive. |
| NEXUS adapter | `Assets/ProjectSpark/SparkV5/Pro/Integration/Nexus/SparkNexusCatalog.cs:41–63` rejects duplicate IDs, phrases, and registered aliases. `SparkNexusWorkflow.cs:50–182` applies per-command checks and confirmation and calls the same Executive. An `Answered` reply confirms dispatch. OMEGA stage and native controller evidence are used for asynchronous completion. |
| OMEGA core | `Assets/ProjectSpark/SparkV5/Pro/Integration/SparkSuperAbilityDirector.cs:831–966` binds the original arms and flight, the Engineering Control Hub, device operations, native wire ownership, and the existing lab/demonstration owners. Source scan found one director declaration. The actual serialized attachment is in `Assets/ProjectSpark/SparkV5/Pro/Generated/Spark AI.prefab:3663`. NEXUS discovery reuses it. |
| Physics and construction | `Assets/ProjectSpark/SparkV5/Pro/Integration/SparkV5FlightController.cs:958–1045` and `SparkTelescopicArms.cs:172–212` own flight and original-arm state. The native wire director, Auto Draw, and Engineering Control Hub retain construction ownership. OMEGA previews and isolated lab operations never call circuit-write operations. |
| Observation and teaching | `Assets/ProjectSpark/SparkV5/Pro/Integration/Nexus/SparkNexusContext.cs:33–85, 180–214` reads the active manager, layout, selection, component state, terminals, and instrument readings. `SparkSuperAbilityDirector.cs:119–157, 347–449` keeps solver revisions and history explicit. Live still routes teaching and Cortex through its existing Executive. |
| Electrical authority | `Assets/My_Assets/_Project_Spark/Scripts/ProjectSpark/Circuit/SparkCircuitSystem.cs`, `Assets/My_Assets/_Project_Spark/Scripts/ProjectSpark/Electrical/SparkElectricalSolver.cs`, and `Assets/My_Assets/_Project_Spark/Scripts/ProjectSpark/Gameplay/SparkLevelEvaluator.cs:195–203` own topology, solving, and official objective results. |

## Campaign compatibility

Unity Edit Mode resolved and validated one definition, one authored layout, and one binding owner for every Level 1–130. Each layout contained electronic objects and terminals. Each definition supplied at least one target. Levels 30–127 contained zero serialized `SparkSelectable` components in the authored prefab. This is relevant because the director resolves its target from `ActiveSelectionController.SelectedObject` and requires that transform under the active layout. Native NEXUS target enumeration can still show separately bound objects and terminals. Level 40 and Level 91 reproduced the difference in Play Mode. [Per-level evidence](Evidence/Authored_Level_Compatibility.csv)

| Runtime level | Observed context |
| --- | --- |
| 2 | Bound. 12 native targets, solve revision 1, 0/1 objectives before interaction. Original selector and named resistor worked. |
| 40 | Bound. 15 native targets, solve unavailable, 6 objectives waiting for official evaluation. Zero active selectables in the fixture. |
| 91 | Bound. 396 native targets, solve revision 2, 0/6 objectives. Zero active selectables in the fixture. Mission advisor reported its player port unconfigured and NavMesh off mesh at this instant. |

Level 20 was inspected read-only with matching v32 SHA-256 baselines for its layout, definition and named draft plan. Its successful historical wiring replay was retained as the reference. The current game checkpoint matched after the audit. No authored levels or plan assets were edited. [Functional evidence](OMEGA_FUNCTIONAL_TEST_REPORT.md)

## Reports

- [Command registry](OMEGA_COMMAND_REGISTRY.csv) and [version coverage](OMEGA_VERSION_COVERAGE.csv)
- [Functional tests](OMEGA_FUNCTIONAL_TEST_REPORT.md) and [numerical tests](OMEGA_NUMERICAL_TEST_REPORT.md)
- [UI audit](OMEGA_UI_AUDIT.md) and [Android and voice audit](OMEGA_ANDROID_COMPATIBILITY.md)
- [Missing capabilities](OMEGA_MISSING_FEATURES.md), [repair changelog](OMEGA_REPAIR_CHANGELOG.md), and [acceptance](OMEGA_FINAL_CERTIFICATION.md)

