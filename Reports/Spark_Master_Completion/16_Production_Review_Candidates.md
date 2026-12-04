# Production review candidates

The current candidates passed the official evaluator after the original Spark rig was restored. Approval used by the verification runs was temporary and in memory. Production approval remains a human decision.

## Reviewer decisions

| Level | Verify against the authored wiring and official objectives | Decision to record |
| --- | --- | --- |
| 1 | Confirm the three terminal pairs, isolated wiring before power, and 1/1 official result for the candidate below. | Accept or reject a new revision-bound native review. The serialized approval is stale and the runtime resolver rejected it. |
| 21 | Confirm the two preinstalled stock items, the six terminal pairs and the switch/power sequence. Compare the regenerated Factory revision with the verified candidate before using the replay as evidence. | Accept or reject the current regenerated Factory plan. Pause/resume was replayed. Active cancellation of this exact Factory candidate still needs its own replay. |
| 25 | Confirm the resistor, both diodes, eight native connections, isolated start, open secondary switch, and safe-cancellation trace. | Accept or reject the exact Factory revision independently of the native workstation result. |

Record the decision, reviewer identity, exact accepted revision and evidence reference in the existing review workflow. If regeneration produces a different revision, replay that revision before approval.

## Unity approval controls

1. **Level 1.** Exit Play Mode and select `Level_001_NativeWiring_Reviewed.asset`. Open **Project Spark → SUPER AI → Universal Auto Draw → Review Selected Plan** and compare the printed routes and supply sequencing with the verified evidence below. Open **Project Spark → Spark V5 Pro → AAA Laboratory → 21 - Review and Approve Selected Practice Wiring Plan**. Choose **Proceed to reviewer entry**, enter **Reviewed by** and the **Authored schematic / source reference**, and select **Approve reviewed practice plan**. With the same asset selected, open **Project Spark → SUPER AI → Universal Auto Draw → Approve Selected Reviewed Revision** and confirm **Bind reviewed revision** for the current Level 1 authored revision.
2. **Levels 21 and 25.** Open **Project Spark → SUPER AI → Auto Draw Factory → Open Dashboard**. Select the level. Select **Scan / validate selected** and compare **Current source revision** to the exact candidate below. For each stale unapproved draft, select **Generate selected draft** and confirm the saved revision now matches the tested candidate. Select **Review exact draft** and inspect the action list and source evidence. Enter **Reviewer**, then use **Approve reviewed revision** for that level. Confirm the displayed reviewed revision matches the candidate.

| Candidate | Exact verified revision | Production status |
| --- | --- | --- |
| Level 1 native commissioning | `9FCC75FD618ADBE71477FC568CCB673883AE473B527A5E3E2DEBBE7A7407DF39` | Saved `Level_001_NativeWiring_Reviewed` revision `3F776F386D2B6A965B048BD32867D2BA7E76AB1A7F46FE67E616779796A71DCF` failed the current resolver. The current candidate requires explicit review. |
| Level 21 Factory `Level_021_AutoDraw` from `Level_021_Recipe` | Factory `8BED1FF8A13AAE04C2167B94F13DE10E41FBFF13741ADC109F451CB34A1DBC52`, layout `AFF6FDAE43E7BAC4473805D11772BA4214651E28F0F549E58F36B78BCC1E7AD7` | The saved draft is unapproved. Regenerate against the current revision and submit for human review. |
| Level 25 Factory `Level_025_AutoDraw` from `Level_025_Recipe` | Factory `021286CB7237BC6D7BFDA69867040C215900565F054EA97507B704853D6B7C9C`, layout `A1B106A3B71C5F847253646227FFC5C882A6057308500AC7B74FB7C311FB2219` | The current isolated Factory candidate passed 15/15 native steps and 5/5 official objectives. The saved draft remains unapproved. |

## Level 1 commissioning

The authored definition's supply `PowerSupply_01` started isolated. Native wire operations connected `Battery_positive → Register_Input`, `Register_Output → LED_Anode`, and `Battery_negative → LED_Cathode`. The native supply then enabled output, all three wire registrations were observed while isolated, and the current official evaluator returned **1/1**. The saved plan bytes and checkpoint matched. An active cancellation sequence was outside this Level 1 replay. [Native trace](Evidence/Level_001_Production_Candidate.txt)

## Level 21 Factory

Recipe GUID `9e319292f29fb16479e8e08b45eb3970` resolves to the authored Chapter 3 layout. The run verified `Register_Slot_L_TOP` against `R_CHARGE_Input/Output` and `Capacitor_Slot_01` against `C_STORE_Input/Output`. Both components were installed at startup. The authored order isolated `PowerSupply_01`, checked stock, then connected the series supply/switch/resistor/capacitor path and both LCD terminals. The full six-pair sequence and dependency digest are in the trace. Closing `Power_Switch` and applying supply power completed the **11/11** mapped native actions and **3/3** official objectives at equal solver and evaluator revision 78. A separate pause/resume replay passed the same graph at revision 79. The saved plan, recipe and checkpoint matched. Level 21 has pause/resume evidence from the NEXUS replay and no active cancellation replay for this exact Factory candidate. [Factory trace](Evidence/Level_021_Production_Candidate.txt) · [Native pause/resume](Evidence/Nexus_Continue_PlayMode.txt)

## Level 25 workstation

The current Factory fixture verified the 330 Ω resistor in `Slot_01` and both 1N4007 diodes in `Slot_02` and `Slot_03`. It isolated output, registered eight original-hand connections, verified both switch positions, and reached **15/15 native actions** and **5/5 official objectives** at evaluator and solver revision 17. The separate ABSOLUTE cancellation replay stopped in PreGrip before a wire commit and observed isolated power, unchanged topology and original-hand rest. [Exact Factory replay](Evidence/Level_025_Production_Candidate.txt) · [Current cancellation](../Grand_Omega_V30_4/v304-absolute-cancel25_20261203215219807.txt)
