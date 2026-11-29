# Levels 12–15 autonomous replay

The retained v21.1 fixtures verified 25 original-hand connections and powered outcomes of 4/4, 4/4, 4/4 and 5/5. Those fixtures placed parts through the native shelf and operated native power after topology checks. The result is a physical wiring baseline. [Play Mode results](PlayMode_Test_Results.md)

The physical action keeps the real part in shelf custody while the original hand holds it, reserves the workstation, and publishes runtime terminal aliases after seating. Existing scene bindings use `Register_Slot_2` and the level's required resistance. The physical replays used registered stock already present in MainMenu.

MainMenu's serialized shelf configurations for Levels 12–15 all reference the existing 220 Ω and 330 Ω resistor instances. The persistent shelf's registered item list references those same instances. The prefab interaction boxes cover the components for player selection. They do not define a two-finger grasp pose. Player placement validates the allowed item and workstation in `SparkManualShelfPlacement`, then requests movement from `SparkObjectShelf`. The shelf retains the reservation and publishes the installed component through the workstation binding bridge. This is the existing path for robotic custody to extend.

The four authored layouts include native switch levers and a player interaction collider for the virtual supply. The replays physically operated each lever. The virtual supply used the Device Operator's typed native action with solver and evaluator readback. The production plans remain unapproved.

The Device Operator now uses the Engineering Control hub's exact-revision review and the scene binding's live-pair resolver for power authorization. MainMenu sets `parentToSlot` off, so an installed stock resistor can remain in its original hierarchy. The live resolver verifies workstation ownership and the native Circuit System confirms each required connection before power.

The Level 12 fixture installed the existing 220 Ω shelf stock in `Register_Slot_2` and confirmed that the Device Operator refused power before wiring. Spark made six original-hand connections, used the original index finger on the authored switch lever, and activated the existing virtual supply through the Device Operator. The official evaluator reached 4/4. The fixture bound the ports at runtime and approved the individual Assisted requests in memory. It used the normal shelf API to move the part. [Level 12 replay](Evidence/v212-power-ready12.txt)

The same Play Mode verification ran on the other replacement levels using 330 Ω stock. Spark physically closed each authored switch while isolated and then activated the virtual supply. The fixture verified the installed stock identity, early-power refusal, fresh native circuit readback and the official evaluation.

| Level | Original-hand links | Official result | Evidence |
| --- | --- | --- | --- |
| 12 | 6/6 | 4/4 | [Play Mode log](Evidence/v212-power-ready12.txt) |
| 13 | 6/6 | 4/4 | [Play Mode log](Evidence/v212-power-ready13.txt) |
| 14 | 6/6 | 4/4 | [Play Mode log](Evidence/v212-power-ready14.txt) |
| 15 | 7/7 | 5/5 | [Play Mode log](Evidence/v212-power-ready15.txt) |

The isolated Level 12 stock replay carried the existing resistor from its storage slot with Spark's original hand. The shelf confirmed exactly one placement, released the storage reservation, and published both terminal aliases for that same component. The pickup used the visible resistor geometry because the electrical terminal objects are inactive while the part is in storage. [Original-hand stock placement](Evidence/v212-stock12.txt)

The stock-based combined replays verified original-hand carrying, native seating and terminal ownership before issuing the wiring command. The first Level 12 attempt exposed the neighboring resistor's selection volume during descent. The seating check compares this contact with the same live geometry at the authored slot pose. Levels 13–15 had several selectable objects of the same value. Stock selection now requires the persistent item in its authored storage slot.

| Combined replay | Resistor from native stock | Original-hand wires | Official result |
| --- | --- | --- | --- |
| [Level 12](Evidence/v212-physical12.txt) | 220 Ω | 6/6 | 4/4 |
| [Level 13](Evidence/v212-physical13.txt) | 330 Ω | 6/6 | 4/4 |
| [Level 14](Evidence/v212-physical14.txt) | 330 Ω | 6/6 | 4/4 |
| [Level 15](Evidence/v212-physical15.txt) | 330 Ω | 7/7 | 5/5 |

The earlier combined fixtures sequenced the actions and used Assisted power authorization. The independent Auto fixtures now make one construction request after inserting a review in memory. The Engineering Control hub isolates the native supply, opens the switch when needed, seats the stock resistor, verifies both terminal owners, and runs the ordered wires. The Device Operator then confirms the original-hand switch press and activates the native virtual supply after a fresh isolated solver result. The game evaluator confirms completion.

| Single-command replay | Official result | Unapproved production draft |
| --- | --- | --- |
| [Level 12](Evidence/v212-auto12.txt) | 4/4 | [220 Ω procedure](Drafts/Level_012_Resistor_Replacement_v212.json) |
| [Level 13](Evidence/v212-auto13.txt) | 4/4 | [330 Ω procedure](Drafts/Level_013_Resistor_Replacement_v212.json) |
| [Level 14](Evidence/v212-auto14.txt) | 4/4 | [330 Ω procedure](Drafts/Level_014_Resistor_Replacement_v212.json) |
| [Level 15](Evidence/v212-auto15.txt) | 5/5 | [330 Ω procedure](Drafts/Level_015_Resistor_Replacement_v212.json) |

The review menu validates the exact authored wiring, workstation, part value, and native control identifiers against the replayed revision. Each fixture first confirmed that the production command rejected the absence of an approved plan.

A separate Level 12 test revoked the action while the real component was in the original hand and the destination was reserved. The shelf restored the original stock pose and released the workstation. The arm returned to rest and the destination aliases stayed unavailable. [Cancellation replay](Evidence/v212-stock-cancel12.txt)
