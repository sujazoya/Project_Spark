# Flight and Auto Draw

The installed flight-first policy uses the original Flight Controller and the native wire cinematic. v32 applies the existing policy during the Hub state change and reuses the journal sampling wait. A rejected preferred approach can fall back to the existing collision-checked ground planner before contact if the original hand is at rest and Spark is grounded on the NavMesh. Verified connections remain under the native circuit and Wire Tool.

The preceding Flying Robo Level 91 smoke confirmed airborne W017 attachment and safe original-hand withdrawal. The targeted run stopped at 17/182 native wires. [Retained Level 91 Play Mode evidence](../FlyingRobo_v5/AirborneNativeSmoke.txt)

The latest retained Level 96 evidence locates W010 back 0.1018 m below the solid worktable. Level 97 has a D1 withdrawal collision. Level 98 reached W050 after 49 registrations and stopped on the Contacts approach. [Level 96 evidence](../FlyingRobo_v5/flying-robo-v5-board96.txt) · [Level 97 evidence](../SuperAI_v31/Evidence/v31-board97.txt) · [Level 98 evidence](../FlyingRobo_v5/flying-robo-v5-board98.txt)

The initial v32 Level 98 run exposed a fresh W001 regression in the installed flight-first policy. Spark reached both planned hover positions, but the original hand lost its grip during the transfer. The native cinematic now gives the board’s short-lead stance and withdrawal sequence priority for PCB routes. [Regression replay](Evidence/Level_098_Board_FirstAttempt.txt)

The corrected v32 replay restored **49** grounded native registrations through W049, including W029 and W034. It recorded **49** withdrawals, **970** tabletop samples and zero penetrations. The live sweep still detected `Contacts` during the W050 detour. Spark stopped with its original arm at rest. The isolated board checkpoint digest matched. [Corrected ground-based replay](Evidence/Level_098_Board_Grounded.txt)

For the next attempt, the original flight controller found a stationary pose for both W050 contacts after rejecting the initial departure. The native Wire Tool registered W050 from that hover. The board continued through W075 and recorded 75 withdrawals, 1,572 tabletop samples and zero penetrations. The replay stopped at the native calibration evaluator check in stage 3. [Unity flight and W050 registration trace](Evidence/Level_098_W050_Unity_Trace.txt) · [Replay through W075](Evidence/Level_098_Board_ThroughCopper.txt)
