# Physical robot validation

The v21.2 retraction fixture records the original arm pose against the serialized workbench collider. Its signed clearance envelope covers shoulder, elbow, wrist, thumb and index with the configured sleeve or arm radius. It separately invokes the native collider overlap check at candidate poses and observes native wire ownership, grip release and the rest-pose handoff. The test retains motion evidence for each native cable. [Retraction investigation](Level48_SafeRetraction.md)

The authored game still reports graph registration and official evaluation through the existing Circuit System and Level Gameplay Manager. Engineering Control now requires successful physical completion before counting a dispatched wire. This preserves the native registered link as physical failure evidence if retraction cannot finish.

The previously verified Level 1, Level 20, Level 48 and Levels 12–15 scope is recorded in the Play Mode log. [Play Mode history](PlayMode_Test_Results.md)

Level 48 passed all 13 original-hand retractions in the full replay. The latest clearance audit sampled 1100 poses, recorded zero penetrations and measured 0.3597 m minimum signed clearance. The last native cable was registered, the grip bridge released ownership, and the arm was at rest before the official evaluation was accepted. [Unity evidence](Evidence/v212-level48-safe.txt)

On Level 100, the original hand now lifts from the seated copper pad before opening. The four-route Play Mode replay verified original-hand preview, native cable registration and completed retraction for W001 through W004. [Copper replay](Evidence/v212-board100-physical-batch.txt)

The expanded level replay verified that same handoff and retraction for all 92 copper routes and W093. It used the player Wire Tool and confirmed a single native registration with matching board and graph state for each action. [Full copper motion replay](Evidence/v212-board100-physical-copper.txt)

Follow-up regressions exposed fixtures nearer the tabletop and a native action arriving while an earlier arm withdrawal was still active. The shared performer now waits for the prior arm to reach rest. It clears a low socket before widening the detached grip. Withdrawal uses the real breadboard surface and can separate from an existing shallow housing contact. The native circuit and tool state remain independently verified.

The Level 12 stock placement pilot uses the original thumb and index pivots to grip the measured resistor body. The real resistor follows the sampled grip pose while the native shelf holds its source and destination reservations. The carry checks the worktable plane and fixture colliders. The shelf commits when the stock reaches the native seat with matching position and orientation. The isolated replay confirmed the original part and both live terminal aliases. [Stock placement replay](Evidence/v212-stock12.txt)

Cancelling an in-progress Level 12 transfer restored the part to its recorded stock pose and cleared the workstation reservation. The original arm retracted and the abandoned workstation exposed no terminal alias. [Live cancellation replay](Evidence/v212-stock-cancel12.txt)

The four combined replays sampled 0.0000 m gap and 0.0890 m thumb-to-index aperture at pickup. The carried part's measured table clearance at seating ranged from 0.0291 to 0.0357 m. [Unity stock motion excerpt](Evidence/v212-stock-motion.txt)
