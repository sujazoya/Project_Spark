# Production review candidates

The refreshed candidates passed the official evaluator. Level 1 also passed two consecutive native replays after enabling paired LED withdrawal. Approval in the fixtures was temporary and in memory. Production approval remains a human decision.

## Reviewer decisions

| Level | Verify against the authored wiring and official objectives | Decision to record |
| --- | --- | --- |
| 1 | Confirm all three terminal pairs, safe withdrawal after each wire, and 1/1 after power activation. | Review the exact candidate. The saved approval is stale and requires a fresh revision-bound review. |
| 21 | Confirm the two preinstalled stock items, the six terminal pairs and the switch/power sequence. Compare the regenerated Factory revision with the verified candidate before using the replay as evidence. | Accept or reject the current regenerated Factory plan. Pause/resume was replayed. Active cancellation of this exact Factory candidate still needs its own replay. |
| 25 | Confirm the resistor, both diodes, eight native connections, isolated start, open secondary switch, and safe-cancellation trace. | Accept or reject the exact Factory revision independently of the native workstation result. |

Record the decision, reviewer identity, exact accepted revision and evidence reference in the existing review workflow. If regeneration produces a different revision, replay that revision before approval.

## Unity approval controls

1. **Level 1.** Exit Play Mode and select `Level_001_NativeWiring_Reviewed.asset`. Open **Project Spark → SUPER AI → Universal Auto Draw → Review Selected Plan** and compare the printed routes and supply sequencing with the verified evidence below. Open **Project Spark → Spark V5 Pro → AAA Laboratory → 21 - Review and Approve Selected Practice Wiring Plan**. Choose **Proceed to reviewer entry**, enter **Reviewed by** and the **Authored schematic / source reference**, and select **Approve reviewed practice plan**. With the same asset selected, open **Project Spark → SUPER AI → Universal Auto Draw → Approve Selected Reviewed Revision** and confirm **Bind reviewed revision** for the current Level 1 authored revision.
2. **Levels 21 and 25.** Open **Project Spark → SUPER AI → Auto Draw Factory → Open Dashboard**. Select the level. Select **Scan / validate selected** and compare **Current source revision** to the exact candidate below. For each stale unapproved draft, select **Generate selected draft** and confirm the saved revision now matches the tested candidate. Select **Review exact draft** and inspect the action list and source evidence. Enter **Reviewer**, then use **Approve reviewed revision** for that level. Confirm the displayed reviewed revision matches the candidate.

| Candidate | Exact candidate revision | Production status |
| --- | --- | --- |
| Level 1 native commissioning | `9FCC75FD618ADBE71477FC568CCB673883AE473B527A5E3E2DEBBE7A7407DF39` | Both refreshed runs passed 3/3 wires, three right-arm withdrawals, 1/1 objective, and both MATRIX checks. The native plan still requires human review. |
| Level 21 Factory `Level_021_AutoDraw` from `Level_021_Recipe` | Factory `84106E731CB294B78E1E31329FBDE9E06003BE6193FAE817665ACD85F2EF8474`, layout `83CD8A437A2BD8A5517291866AB3E1A9D3EB122A534D32ECEA6E4739A10DE0ED` | The current exact candidate passed 11/11 native actions and 3/3 official objectives in the Factory candidate replay. Regenerate the saved unapproved draft against this revision for human review. |
| Level 25 Factory `Level_025_AutoDraw` from `Level_025_Recipe` | Factory `C45B6A5C33F8BAA8EFAFBD7E5D0285DAA77584281844512802747AFBAE532B12`, layout `58978775A7E4EC58D3A16F708CE2D3927D7B818DC7896718AE82A6AA2786EFEC` | The current isolated Factory candidate passed 15/15 native steps and 5/5 official objectives. The saved draft remains unapproved. |

## Level 1 commissioning

Both refreshed replays started with `PowerSupply_01` isolated, then connected `Battery_positive → Register_Input`, `Register_Output → LED_Anode`, and `Battery_negative → LED_Cathode`. The original right arm passed all three withdrawals before power activation. The official evaluator returned **1/1** on each run. MATRIX capture and the independent KCL and power residual checks passed. [Latest native trace](Evidence/Level_001_Production_Candidate.txt)

## Level 21 Factory

Recipe GUID `9e319292f29fb16479e8e08b45eb3970` resolves to the authored Chapter 3 layout. The run verified `Register_Slot_L_TOP` against `R_CHARGE_Input/Output` and `Capacitor_Slot_01` against `C_STORE_Input/Output`. Both components were installed at startup. The authored order isolated `PowerSupply_01`, checked stock, then connected the series supply/switch/resistor/capacitor path and both LCD terminals. The full six-pair sequence and dependency digest are in the trace. Closing `Power_Switch` and applying supply power completed **11/11** mapped native actions and **3/3** official objectives at solver and evaluator revision 75. The separate December 6 canonical Live replay verified pause, resume and cancellation using the current authored layout review. The earlier NEXUS pause/resume trace refers to a previous Factory revision. The saved plan, recipe and checkpoint matched. Active cancellation was verified in the separate FORGE and native extraction exercises. Active cancellation of this exact Factory candidate remains outside the replay coverage. [Factory trace](Evidence/Level_021_Production_Candidate.txt) · [Current canonical Live replay](../Spark_Final_Character/Final_Certification/Native_commands21_20261206_003855_954/Verification.txt) · [Earlier NEXUS pause/resume](Evidence/Nexus_Continue_PlayMode.txt)

## Level 25 workstation

The current Factory fixture verified the 330 Ω resistor in `Slot_01` and both 1N4007 diodes in `Slot_02` and `Slot_03`. It isolated output, registered eight original-hand connections, verified both switch positions, and reached **15/15 native actions** and **5/5 official objectives** at evaluator and solver revision 17. The separate ABSOLUTE cancellation replay stopped in PreGrip before a wire commit and observed isolated power, unchanged topology and original-hand rest. [Exact Factory replay](Evidence/Level_025_Production_Candidate.txt) · [Current cancellation](../Grand_Omega_V30_4/v304-absolute-cancel25_20261205070558954.txt)
