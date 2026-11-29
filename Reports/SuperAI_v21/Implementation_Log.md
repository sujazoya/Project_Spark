# Super AI v21 implementation log

## Recovery and provenance

The current Unity project is D:/Project_Spark_Master_Project/Project_Spark, Unity 6000.3.19f1, Git base 6639d19. Recovery used the committed v19/v20 architecture, action drafts and coverage, the complete AI audit, and the Phase 2 test and release reports. Existing MainMenu, TMP font and solution changes were present at startup. No historical E: path was used.

The v20.2 timing rerun and the raw historical Level 1, Level 20 and wire-10 logs were absent from the recovered D: workspace. The continuation ledger and older reports were retained as historical evidence. A fresh replay of the recovered version registered all 13 Level 48 wires and reached 6/6. It confirmed that the prior wire-7 failure did not recur on that run.

## Changes

- SparkTelescopicArms.cs exposes the right-arm grip, target, wrist, active contact, effective speed and accumulated applied pose time to the bridge.
- SparkTelescopicNativeWireBridge.cs measures contact phases on the motion clock with a bounded wall-clock fallback, detects stalls and changed targets, and retries the same valid destination once if clearance remains available. It records the actual poses and timing on failures.
- SparkNativeWireCinematic.cs passes cable failures to the contact wait and retains cable span and tension details.
- SparkFlightLevel20Verification.cs captures actual wrist, fingertips, target, connector, span, preview ownership and frame duration during Level 48.
- SparkWorkbenchVerification.cs runs the existing native fixtures with separate v21 evidence paths.
- SparkUniversalConstructionEditor.cs adds a read-only v21 export and checks the exact authored Level 12/13 resistor workstation and binding rule before presenting the ordered pairs.
- Reports/SuperAI_v21 contains the audit, the recovery ledger, the requested coverage and native Unity evidence.

Unity compiled the edited runtime and Editor assemblies during the v21 run. Earlier backups were captured in Logs/SuperAI_v21/Before with SHA-256 hashes. The suite uses live authored scene imports and C# Play Mode fixtures. No customer profile or packaging artifacts were changed.

## Review migration after project recovery

The fresh audit reproduced two invalidation failures on the D: checkout. For each reviewed plan, the audit independently resolved the same authored definition and recursive prefab dependencies, reproduced Unity's current digest, and reproduced the exact saved historical digest by varying only the files' LF/CRLF representation. The authored bytes matched the review commit after removing CRLF differences. The investigation is saved in Evidence/ReviewedRevisionInvestigation.txt.

SparkNativeWiringPlan now calculates a canonical digest for Unity YAML and C# sources, preserving all bytes other than CRLF/LF representation. Existing reviewed records still validate against a matching legacy digest. The two proven-equivalent review assets have their revision stamp and its derived integrity digest updated to the canonical representation. Their existing approved flags, reviewers, approval digests, wire order, asset identities and layout identities were retained. The control hub and editor audit use the same validation API. The final read-only audit recognized two reviewed plans and 66 drafts.

## Physical and board follow-through

The authored Level 20 plan on restored review data registered all ten wires and the official evaluator reached 5/5 after native switch and supply operations. A separate relocated-socket fixture initially stopped during destination reach, where the telescopic controller could retract as its wrist crossed its own shoulder clearance. The latest source checks that transition explicitly and looks for a safe bounded offset before retracting. The initial fixture failure is preserved under Evidence/Level20BeforeWristClearance.txt.

The Level 100 process now has a narrow construction-route preparation API that checks the active board, isolated copper phase, exclusive player Wire Tool, unique authored route ID, owned endpoints, and via prerequisite. Via plating delegates to the native board operation and reports its live contact state. Copper is registered separately by the existing native Wire Tool. The native fixture passed 70 authored fits and solder joints, one official assembly objective, V01 and W001. The generic robot port correctly rejected the same-board-owner route in a separate test. The production action graph and board-specific review remain pending.


## Runtime workstation ownership

The Level 12 live test exposed WRONG_ACTIVE_LAYOUT after a real shelf placement. MainMenu uses shelf parenting disabled, so the resistor retains its storage hierarchy while occupying a native workstation. The binding manager now accepts this case only when the active layout's own workstation bridge confirms the exact terminal alias, current native slot occupancy, current installed item, and terminal and owner ancestry under that installed item. An item in motion or moved away immediately loses the strict binding. Bindings from other layouts and unrelated runtime overrides retain their normal checks.

## Parallel LED drafts and preview

SparkUniversalConstructionEditor recovers Levels 14 and 15 from the current authored branch definitions and verifies the actual resistor workstation through the existing slot and binding APIs. The two drafts are stored under Drafts. SparkConstructionEvidenceV20.json now supplies read-only previews for those levels and exact authoring blockers for Levels 16 and 17. The runtime runner still requires an explicit approved asset for execution. The fresh Editor audit validated 70 recipes, covering two reviewed assets and 68 drafts.

The first expanded player fixture registered all six Level 14 wires while isolated. The subsequent withdrawal step was rejected by the native shelf because the part was already wired. The fixture now tests withdrawal before wiring and reinstalls the part for the player wire replay. [Initial fixture evidence](Evidence/Level14RemovalAfterWiring.txt)

## v21.1 reviewed registration controls

- SparkLevel48Registration exposes the native control order, readiness and readback. It still owns machine simulation, wiring checks, fault qualification and objective evidence.
- SparkNativeWiringPlan serializes and fingerprints the ordered controls. The existing Levels 1 and 20 digests retain their wire-only compatibility.
- SparkEngineeringControlHub leases the exact current control to SparkEngineeringDeviceOperator. It checks active level, topology, ownership, exam state, power and the reviewed asset. A failed or cancelled machine action safely isolates the active bench.
- SparkEngineeringDeviceOperator requires a current safe solver evaluation before energizing. Native overlay controls use typed callbacks and native readback. Spark's original hand still performs the physical wiring.
- SparkUniversalConstructionEditor imports the unapproved draft and requires an explicit reviewer and confirmation tied to a passing replay of the exact authored revision. The legacy request shortcut can no longer approve a Level 48 plan.
- SparkTelescopicArms checks preferred shoulder clearance when the moving wrist is already inside that margin and checks clearance again after wrist rotation. The original hand, physical collision checks and contact tolerance remain the motion authority.

One replay stopped on wire 7 without registering it. A later replay reached 6/6, then discovered that stopping a completed machine dirtied the solver after the manager stopped queuing evaluations. The hub now asks the native manager for a final readback after the web is stopped. [Wire 7 failure](Evidence/v211-level48-wire7-clearance.txt) and [post-stop readback failure](Evidence/v211-level48-post-stop-freshness.txt)

## v21.1 native board and authored recipes

SparkLevel100Process now accepts typed fit, solder, via and copper preparation actions by exact native identifiers. SparkWorkbenchVerification and SparkFlightLevel20Verification replay those actions through MainMenu and the player Wire Tool. The full isolated replay verified 70 fit/solder contacts, 20 vias, 92 routes and W093 with the official evaluator at 2/6. The fixture exercised the native board panel operations and established the assembly boundary for robot work. [Native Level 100 run](Evidence/v211-board100-native.txt)

The v21.1 Editor audit rechecked all 130 layouts and recognized 72 structurally valid wire recipes. It now reads the exact published tables for Levels 26 and 27, verifies each fixed terminal and runtime workstation declaration, and includes the source file in the revision digest. These are review drafts. The live powered replay remains pending. [Level 26 draft](Drafts/Level_026_Authored_Wires_v211.json) and [Level 27 draft](Drafts/Level_027_Authored_Wires_v211.json)

Level103Check.cs now accepts the Level 96 fixture request and resolves the active Level 96 controller and native saves. Level110Acceptance.cs uses the serialized campaign definition and fixture-only progression settings. The existing SparkConstructionEvidenceV20.json read-only preview contains the revised Level 48 evidence and new Level 26/27 drafts. Both Unity assemblies compiled. [Board acceptance outcomes](Native_Board_Integration.md)
