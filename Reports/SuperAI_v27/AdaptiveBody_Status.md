# Adaptive Body status

MainMenu uses the existing `Spark AI` prefab, GUID `261849a58e01d92468ff75380a167c9f`. The campaign prefab and the separate `SparkV5Pro` prefab serialize the existing Adaptive Body package. The live fixture checks the campaign instance. Both render paths retain the original wrists, finger pivots, and procedural character rig.

| Installed system | Status |
| --- | --- |
| Original character and arms | `SparkProCharacter` poses the procedural rig. A single `SparkTelescopicArms` owner drives each original arm while it extends, holds, or retracts. The original lower-detail representations are populated by that owner. |
| Locomotion and body clearance | The existing NavMeshAgent walks the ground route. `SparkV5FlightController` supplies the body clearance sweeps and the existing flight capability. The character poses its legs procedurally. Dedicated foot planting and dynamic balance are unimplemented. |
| Torso, head, and face | The original character poses its body, head, and face. The installed spine component supplies an additive stationary lean when the native arms are at rest. Animator integration on an authored humanoid is an optional binding path. The campaign character uses procedural animation. |
| Wrist and grip | The native arm drives the wrist, thumb, and index through reach, grip, alignment, and release. The campaign's optional additive finger driver is disabled. The native cable adapter uses the right wrist and fingers. |
| Native tools | `SparkNativeWireCinematic` coordinates the original hand for authorized wire, shelf, and lever operations. The Engineering Control Hub retains the operating mode and approvals. |
| Predictive motion | Native reach, stance and carry checks run before relevant moves. Withdrawal uses the native retraction owner and tabletop tests. The installed Adaptive Body preview solver approximates a wrist and elbow path for diagnostics. |
| Setup and diagnostics | The existing Adaptive Body menu has original wrist and owner checks, native collision and reach readouts, a Scene view rig overlay, and a focused Play Mode fixture. Setup fills missing references and avoids rewriting complete prefabs. |

See [Unity test results](Unity_Test_Results.md) and [remaining blockers](Remaining_Blockers.md) for runtime verification and coverage.
