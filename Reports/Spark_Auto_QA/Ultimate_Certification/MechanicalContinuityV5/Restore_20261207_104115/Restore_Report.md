# Production V5 restoration

Reversed the V5.1 and V6 package changes after verifying the installed payload and BaselineV5 hashes. All five affected package files now match the V5 baseline byte for byte. The two experimental Editor scripts and their metadata were backed up and removed. The saved MainMenu changed by exactly two retired Inspector fields. Both V5 switches remain on. [File hashes and changes](Source_Changes.json).

The independent QA reload cleanup, session recovery and teaching-motion checks were preserved. Source backups include the pre-restoration MainMenu and certification checkpoints. Historical V5 and V6 certification recordings remain at their original paths.

## Verification

- Unity compilation **Passed**.
- Existing V5 solver A/B **Passed**.
- Native two-hand cooperative lift, placement, cancellation and retraction **Passed**.
- Quiet idle, continuous thrust, takeoff and landing **Passed**.
- Level 21 Spark Live speech, grounded and airborne Joker tours **Passed**.
- Level 21 Spark Live observation flight and landing **Passed**.

The V5 trace reproduced all 360 samples with 0 blocked frames and 0 continuing-link swing samples over 45°. [Solver evidence](../V5_Solver_Probe_20261207_104327_582/Summary.txt).
- [Unity compiler excerpt](Unity_Compilation_Excerpt.txt).
- [Assembly timestamps](Compile_Assemblies.txt).
- [Native cooperative replay](cooperative-Verification.txt).
- [Continuous-thrust replay](continuous-thrust-Verification.txt).
- [QA Studio player replay](personality-Verification.txt).
- [Spark Live flight and landing](player-flight-Verification.txt).
- [Cooperative hand recording](../../../../Spark_Final_Character/Final_Certification/Native_cooperative_20261207_104329_740/Cooperative-native.mp4).
- [Quiet flight recording](../../../../Spark_Final_Character/Final_Certification/Native_continuous-thrust_20261207_105002_524/Continuous-thrust-gameplay.mp4).
- [Original shoulder collars in Play Mode](Original-shoulder-collars.png).
- [Spark Live recording](../../20261207_104443_080_c52fb5/cinematic.mp4).
- [Spark Live recording](../../20261207_105059_952_529799/gameview.mp4).

The first stationary-thrust sample overlapped a grounded Joker performance. The quiet fixture now pauses expressive idle in Play Mode for its stationary measurements and restores the setting afterward. The separate Spark Live replay exercises the saved personality configuration. [Initial result](continuous-thrust-Original_Attempt.txt).

The personality replay sent its last landing command and received no answer. The separate flight replay covers landing with fresh player input.

The prior Level 21 player-confirmed inspection recordings remain linked through the historical V5 checkpoint.
Production wiring and new human approval remain separate. The current test run uses the existing robot meshes and gameplay systems.
