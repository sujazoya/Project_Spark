# Flight validation

Flying Robo uses the existing SparkV5FlightController, native obstacle sweeps and NavMesh handoff. The visual rig follows the original character root. The promotion fixture requests takeoff and landing through Spark Live, checks hover displacement, and verifies that the ground mover releases ownership while airborne.

[Native smoke evidence](NativeToolSmoke.txt)

In MainMenu Play Mode, the existing controller rose **0.400 m**, held its hover within the fixture's 0.02 m tolerance, and landed with the agent back on the tabletop NavMesh. Spark Live supplied both commands. The smoke did not separately verify all manual travel directions.

With the promoted prefab in a fresh Play Mode session, the original flight controller reached the Level 91 W017 contact. The native circuit registered that wire while airborne, and the original hand withdrew safely before the isolated test stopped. [Focused Level 91 airborne replay](Level_091_20261129T155752163Z.txt)

The Level 96 promoted-character replay measured the W010 back contact 0.1018 m below the solid worktable. The bounded native flight search evaluated 5,760 poses and found no reachable valid approach. The right arm was at rest at the stop. [Level 96 replay](flying-robo-v5-board96.txt)
