# Unity test results

## Compilation and authoring

Unity 6000.3.19f1 compiled and reloaded the runtime and Editor assemblies. The desktop Editor ran reconciliation and the Factory safety self-test against the actual campaign. The self-test checked the 130 registered layouts, the repaired Level 18 recipe, protected Level 20, the resistor, backup and Kelvin JSON, board CSV import and graph revision drift.

An initial attempt to start another batch-mode Editor exited during startup. The existing desktop Editor supplied the compilation, Edit Mode and Play Mode evidence. No Android or Windows player builds were run.

The serialized asset audit found 129 recipe assets and 129 plan assets, with their expected MonoScript GUIDs. The SHA-1 Git object hashes of both Level 20 native plan files matched the entry check. Unity emitted warnings and legacy scanner input exceptions outside the Factory. The scoped tests below exercised those workflows directly.

## Level 37 Factory Play Mode

The v23 test ran the actual **hey Spark draw current level** command. The persistent unapproved draft was denied. A separate in-memory review allowed the Auto replay and preserved Manual and Assisted tool ownership. The fixture checked cancellation, checked pause and resume, registered seven original-hand cables with power isolated and reached all six official objectives. The coverage export associates this result with the exact matching Factory revision. See Level_037_Factory_PlayMode.txt.

## Level 98 native board replay

The baseline repeated the prior W029 ground-route obstruction after 28 installed native routes. The native fixture proved the player checkpoint presence and digest were unchanged. See Level_098_Board_PreReplan.txt. A bounded search with live collision sweeps and padded ground routes still could not resolve a clear pickup stance for W029. The fresh replay stopped before that connection, after 28 grounded registrations. The player checkpoint presence and digest again matched. See Level_098_Board_PlayMode.txt.

## Edit Mode

The latest Test Framework run passed all six Factory tests. It reported 15 passing tests across the project and one Auto Level Generator failure. That test expected SCHEMATIC_REQUIRED and received AUTHORITY_BRIDGE_REQUIRED. Its source was outside the modified Factory and integration files. The raw results are in EditModeResults.xml.


## Auto Sync

The active Unity Editor detected a temporary duplicate v21 JSON source for Level 26. Auto Sync recorded exactly one affected level and preserved the blocked native-action state. The probe was removed after verification. The original source bytes matched throughout. See Auto_Sync.csv.
