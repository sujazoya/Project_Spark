# Board robotic construction

The retained Level 100 native assembly replay verified 70 fit and solder contacts, 20 vias, 92 routes and W093. Its isolated step set reached 2/6. The separate powered Level 100 acceptance fixture and the nine other native board acceptance fixtures reached 6/6. [Native acceptance matrix](Native_Board_Integration.md)

The existing board process owns fit, solder and route preparation by exact authored IDs. It validates the active isolated bench, selected footprint, layer, via and native Wire Tool ownership. Visible part models are already positioned on their footprints and revealed by the existing fit operation. A robot pickup needs an actual inventory target and native capture plus contact semantics.

A full robotic board replay remains pending. Current fixtures establish native action behavior and official evaluation for comparison with the eventual robot execution.

The v21.2 isolated Level 100 replay repeated 70/70 fitted and soldered parts, 20/20 vias, 92/92 copper routes and jumper W093 through the native board and player Wire Tool. The official evaluator reached 2/6 for the isolated scope. This fixture exercised native controls and tool ownership. Physical inventory pickup and tool contact remain separate gates. [v21.2 native assembly log](Evidence/v212-board100-native.txt)

## Original-hand copper pilot

`SparkLevel100Process` authorizes an exact pair only while its authored copper route is selected, the bench is isolated and the required via conducts. `SparkAINativeSignalWirePort` scopes that authority to the active player Wire Tool transaction. Ordinary same-component wiring still rejects the pair. During the gesture, `SparkNativeWireCinematic` drives the native preview from the original hand and verifies both the final cable event and the board's native route record. The tool releases its route reservation after the operation.

The first four-route replay completed W001 through W003. W004 registered in the circuit and board, then stopped during retraction against footprint U4. After the native tool releases the connector, the hand now lifts clear of the pad before it opens. The new four-route replay passed W001 through W004. Each route produced a preview driven by the original hand, exactly one native registration, matching circuit and board readback, release of wire-tool ownership, and completed original-arm retraction. The fixture performed fit, solder and via preparation. [Four-route replay](Evidence/v212-board100-physical-batch.txt) · [Earlier W001 clearance stop](Evidence/v212-board100-physical-footprint.txt) · [Earlier W004 clearance stop](Evidence/v212-board100-physical-batch-first.txt)

## Full isolated copper and jumper replay

Unity ran the physical action for W001 through W092 and the protected jumper W093. The native player Wire Tool, circuit graph and board agreed on all 93 registrations. Each action required a preview driven by the original hand, released tool ownership and completed retraction. W093 was rejected before its authored prerequisites and completed after the isolated assembly. The official evaluator reached 2/6. The fixture fitted and soldered all 70 parts and closed 20 vias through the board owner. [Full copper and jumper replay](Evidence/v212-board100-physical-copper.txt)

The live PCB models start at their authored footprints. The Level 100 prefab's `ExistingShopShelfInventory_UNBOUND` and `SolderDesolder` records supply metadata without an available physical stock or solder tool for the robot. Completing the full board workflow requires pickup and fit custody, native solder and via interaction, authorized powered commissioning and an explicit production review. [Level 100 layout](../../Assets/My_Assets/_Project_Spark/Prefabs/Levels/Level_100_Layout/Level_100_Layout.prefab)

## Level 99 route adapter

Level 99 and Level 100 now supply their exact active copper routes through the same narrow contract. Level 99 retains native ownership of the active layout, bench isolation, route selection, open vias, protected jumper prerequisites and electrical readback. The physical performer uses the same player Wire Tool transaction and original-hand motion on both boards. The first Level 99 replay was interrupted by a Unity recompile during its first motion. The fixture now preserves the current board checkpoint when the Editor returns to Edit Mode. [Interrupted replay](Evidence/v212-board99-physical-interrupted.txt)

The refreshed Level 99 replay passed W001 with original-hand preview, exactly one native attachment event, matching board and circuit readback, and completed retraction. Level 99 rejected W083 before its prerequisites, W001 with an open V01, and swapped W001 endpoints. The fixture fitted and soldered 62 parts and plated V01. [Level 99 replay](Evidence/v212-board99-physical.txt)

The complete isolated copper replay passed all 82 original-hand routes plus W083. The board and circuit verified each exact native registration, and the original arm retracted after each action. The native fixture fitted and soldered 62 parts and plated all 18 vias. The isolated evaluator reached 2/6 and the Editor restored the entry checkpoint after Play Mode. [Full Level 99 replay](Evidence/v212-board99-physical-copper.txt)

After Level 99 adopted the shared contract, a new Level 100 regression passed W001–W004 with the same native ownership and original-hand retraction checks. The earlier full Level 100 replay remains the evidence for all 92 routes and W093. [Level 100 adapter regression](Evidence/v212-board100-physical-batch.txt)
