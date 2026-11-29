# Native board tool adapters

| Action | Authority | Verified authored input |
| --- | --- | --- |
| Level 100 fit and solder | `SparkLevel100Process.TryExecuteConstructionAction` delegates to the same service panel path as `SparkLevel100Controls`. Native contact readback validates the joint. | Selected authored footprint and label on the active isolated board. |
| Level 100 via plating | The same panel action requires a matching via ID and authored split route. Native barrel conductance verifies the operation. | The route's exact via label and route ID. |
| Level 99 and 100 copper and protected jumper | `ISparkBoardCopperRoute` feeds the exact board-owned route to `SparkAINativeSignalWirePort`. `SparkNativeWireCinematic` moves the original hand through the player Wire Tool. | Live route endpoints, layer and waypoint binding, required via and exact board authorization. |
| Level 100 powered commissioning | The existing native board controller owns supply, firmware, boot, diagnostics, fault repair and protected recovery. | Spark's reviewed test command exercised regulator readback, curated image verification, live I²C/SPI/UART, three fault repairs, W093 interruption and restoration, explicit reset and fresh protected output. |
| Official objectives | `LevelGamePlayManager` evaluates the current native circuit and board targets. | The integration reads the current evaluator and board state. |

Level 100's panel actions represent the authored game interactions for its installed footprint models. The inventory and solder toolbar entries lack separately bound grippable parts and solder or via contact targets. Original-hand pickup, orientation, insertion and tool contact need corresponding authored interactables and their native acceptance hooks before they can be verified.

## Native fixture evidence before v21.4

| Level | Native workflow evidence | Next adapter scope |
| --- | --- | --- |
| 94 | Player tool traced both segments of six split vias. Rail and load-current commissioning preceded three independently measured repairs and W035 protected recovery. [Fixture](Evidence/v211-native-board94-acceptance.txt) | Bind both segments per split route, measurable feedback and supervised load qualification. |
| 95 | Native netlist inspection, 35 soldered parts, resume, three isolated fault repairs and W049 interruption passed. [Fixture](Evidence/v211-native-board95-acceptance.txt) | Bind stock, route, feedback capture and W049 controls to exact native readback. |
| 96 | The actual Level 96 layout passed 71 player-tool segments, 12 vias, 2.5 V reference, zero/span calibration, four-channel acquisition and W059 recovery. [Fixture](Evidence/v211-native-board96-acceptance.txt) | Use the Sensor Matrix controller bound to Level 96, including reference trust and post-repair acquisition. |
| 98 | The 12 V and 5 V feeds stayed active during W075 protected load isolation. Fresh calibration and a separate reset preceded the final load-step capture. [Fixture](Evidence/v211-native-board98-acceptance.txt) | Authorize rail and load captures per native device, including isolation of each diagnosed target and independent calibration evidence. |
| 106 | W141 loss isolated the protected rail while standby survived. Fresh POST and U14 pulses preceded U15 reset. [Fixture](Evidence/v211-native-board106-acceptance.txt) | Bind the native POST and supervisor gates to the reviewed board procedure. |
| 107 | The native receiver scope and firmware status were observed, and current bank readback plus fresh POST were required after W149. [Fixture](Evidence/v211-native-board107-acceptance.txt) | Bind both memory banks, receiver scope, POST and the protected reset gates. |
| 108 | Cold POST, warm DDR4 and stressed PCIe qualified before and after W157 loss. [Fixture](Evidence/v211-native-board108-acceptance.txt) | Sequence the three existing operating profiles and their independent measurements. |
| 110 | Native load steps measured transient response, current sharing, ripple and efficiency, with fresh evidence after W173 loss and before a separate safety reset. [Fixture](Evidence/v211-native-board110-acceptance.txt) | Bind measurable load-step validity and protected rail interlock to the exact native target. |

Each row retains its original fixture scope. The current autonomous results follow below.

## v21.4 integrated board results

- Level 94 uses its original panel and Wire Tool to inspect 34 nets, fit and solder 27 parts, plate six vias, and register the separate front and back bonds. Its native rail and load qualification runs after isolated copper. Spark diagnosed and repaired the three known faults, then physically restored W035 under the inhibited output before measuring, resetting and qualifying again. The replay recorded 42 original-hand connections and 6/6. [Unity replay](Evidence/v214-board94-auto.txt) · [Unapproved draft](Drafts/Level_094_Board_Foundry_Commissioning_v214.json)
- Level 95 uses its controller for net inspection, component fit and solder, via plating, clock capture, pulse-width measurements and fault repairs. Each front and back segment leases the exact live terminal pair through the player Wire Tool. A deferred visual handoff preserves the temporary native cable through commit, then displays the board's authored trace. The bench remains isolated until the assembly and 59 attachments verify. The only powered route is the authorized W049 restoration while the output is inhibited. Auto Draw passed official 6/6 with all 60 original-hand attachments. [Unity replay](Evidence/v214-board95-auto.txt) · [Unapproved draft](Drafts/Level_095_Pulse_Architect_Commissioning_v214.json)
- Level 99 combines native panel construction and commissioning with all 83 original-hand copper attachments in one command. It passed official 6/6. The verified revision predates later shared motion edits, so the production review requires reconciliation. [Unity replay](Evidence/v214-board99-auto.txt) · [Review record](Level99_FullRoboticAssembly.md)
- Level 96 exercises its authored Sensor Matrix fit, flux and solder targets and uses exact terminal pairs for both sides of a via. Native calibration, independent acquisition and W059 protections are implemented. Test evidence covers the early isolated sequence and ten native attachments, with W010 back limited by a physical withdrawal obstruction. [Unity replay](Evidence/v214-board96-auto.txt)
- Level 98's native panel and route adapter executed through W028. Its latest replay stopped at the authored `Contacts` obstacle during W029 pickup. Powered calibration and recovery remain unverified through the autonomous command. [Unity replay](../SuperAI_v23/Level_098_Board_PlayMode.txt)
