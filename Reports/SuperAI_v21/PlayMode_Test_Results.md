# Super AI v21 Unity verification

Unity 6000.3.19f1 was exercised in the active D: project in Editor and Play Mode. The native suite was run through existing MainMenu ownership and solver paths. Raw logs include failures and are kept alongside succeeding runs. The fixture restores Edit Mode when it completes.

| Verification | Evidence |
| --- | --- |
| Campaign structural audit | All 130 layouts indexed. 70 authored native-wire recipes validated structurally, including two preserved production approvals and 68 unapproved drafts. [Unity export](Evidence/ConstructionEvidence.json) |
| Level 1 | Saved production plan, 3/3 native wires and 1/1 official objective. [Native run](Evidence/v21-level1.txt) |
| Level 20 | 10/10 authored wires and 5/5 official objectives. Standing OFF and ON, original arm retraction, restored tool ownership, exam and power checks, pause/resume and level change. The relocated-socket walking carry also passed after the shoulder clearance change. [Native run](Evidence/v21-level20.txt) |
| Level 48 | Baseline and final v21 both registered 13/13. The final replay confirmed wire 7 on the ground and reached 6/6 official objectives through native machine controls in the fixture. A temporary in-memory review authorized the test. The production plan still requires review. [Recovered baseline](Evidence/RecoveredBaselineLevel48.txt) and [v21 motion log](Evidence/v21-level48.txt) |
| Levels 12 and 13 | Each typed draft has nine actions and six audited wire pairs. The native shelf installed 220 Ω and 330 Ω respectively. All six pairs resolved with the installed resistor and the live binding was revoked on removal. Auto rejected both unapproved drafts. [Play Mode log](Evidence/Level12And13WorkstationPass.txt) and [draft evidence](Evidence/DraftDependencyValidation.txt) |
| Levels 14 and 15 | Spark Live showed the read-only previews. The native shelf installed 330 Ω in both layouts and revoked the terminal aliases on withdrawal. The player Wire Tool confirmed all six and seven links respectively with power isolated. Auto rejected both unapproved drafts. Powered objectives and autonomous hand placement remain unverified. [Play Mode log](Evidence/v21-draft-dependencies.txt) |
| Level 100 | Native board contract scoped to isolated copper assembly. The first expanded test confirmed the generic robot port correctly rejected the same-board-owner pair. The board-specific native-tool replay passed 70 fitted and soldered parts, one official assembly objective, via V01 and copper route W001. This verified native controls and one route, with no autonomous robot board claim. [Boundary log](Evidence/Board100GenericPortBoundary.txt) and [board fixture](Evidence/v21-board100.txt) |

## Earlier failures retained for comparison

- [Level 20 legacy revision mismatch](Evidence/Level20RevisionMismatch.txt).
- [First Level 20 relocated-socket fixture](Evidence/Level20BeforeWristClearance.txt), after the authored plan itself had reached 10/10 and 5/5.
- [Interrupted Level 48 attempt](Evidence/Level48InterruptedByReload.txt), superseded by a complete replay after Unity finished reloading.
- [Level 14 fixture removal while wired](Evidence/Level14RemovalAfterWiring.txt) and [level transition with the installed item still wired](Evidence/Level14ConnectedItemTransition.txt). The final fixture disconnects its own wires through the player Wire Tool and returns the resistor before changing level.
- [Canonical revision investigation](Evidence/ReviewedRevisionInvestigation.txt).

No APK, standalone player, installer or distribution package was created. No test certifies all 130 gameplay sequences, device frame rates or full-touch registration.

## v21.1 independent outcomes

| Level | Structural validation | Isolated native-tool result | Autonomous replay | Official evaluation | Production approval |
| --- | --- | --- | --- | --- | --- |
| 1 | Saved plan and layout revision match | 3/3 native links | Saved-plan wiring replay passed | 1/1 after the fixture used native power | Reviewed |
| 20 | Saved plan and layout revision match | 10/10 native links | Saved-plan wiring replay passed, including pause and resume | 5/5 with standing switch checks and original-arm retraction | Reviewed |
| 12 | 220 Ω workstation and six exact pairs | Native shelf placement and native power sequence | 6/6 original-hand wires under a temporary review after fixture placement | 4/4 | Unapproved |
| 13 | 330 Ω workstation and six exact pairs | Native shelf placement and native power sequence | 6/6 original-hand wires under a temporary review after fixture placement | 4/4 | Unapproved |
| 14 | 330 Ω workstation and six exact pairs | Native shelf, player wiring, and native power sequence | 6/6 original-hand wires under a temporary review after fixture placement | 4/4 | Unapproved |
| 15 | 330 Ω workstation and seven exact pairs | Native shelf, player wiring, and native power sequence | 7/7 original-hand wires under a temporary review after fixture placement | 5/5 | Unapproved |
| 48 | Exact 13 wires and 13 registration controls | 13/13 physical links and all native machine control readbacks | The Spark Live command passed without fixture-operated machine controls, under a temporary in-memory review | 6/6 with a fresh evaluation after the native web stopped | Pending explicit review |
| 100 | Exact BOM and authored copper route IDs | 70/70 fit and solder, 20/20 vias, 92/92 routes and W093 through the native board and player Wire Tool fixture | Robot board manipulation unverified | 2/6 in the scoped isolated replay | Unapproved |

The refreshed campaign audit structurally validated 72 recipes and all 130 layout identities. The Level 20 run loaded one level per chapter and verified current level authority and applicable missing-plan rejection.

[Level 1 regression](Evidence/v211-level1.txt) · [Level 20 regression](Evidence/v211-level20.txt) · [Level 48 autonomous replay](Evidence/v211-level48-auto.txt) · [Level 100 isolated assembly](Evidence/v211-board100-native.txt)

The Level 12–15 fixture placed the exact resistors through the native shelf and switched on power only after it verified that all isolated links were registered. Physical resistor pickup and transfer, and autonomous power sequencing for these four levels, remain open. [Level 12](Evidence/v211-powered12.txt) · [Level 13](Evidence/v211-powered13.txt) · [Level 14](Evidence/v211-powered14.txt) · [Level 15](Evidence/v211-powered15.txt)

All ten scoped motherboard levels reached 6/6 in their native acceptance fixtures. The Level 100 typed isolated assembly run has its independent 2/6 result. Both board checks remain separate from robot-driven construction verification. [Board fixture matrix](Native_Board_Integration.md#v211-native-acceptance)

## v21.2 safe retraction

Level 48 passed the full Spark Live command under a temporary in-memory review. The circuit confirmed 13/13 native wires, all 13 machine operations received native readback, and the official evaluator reached 6/6 after native stop. The original arm completed 13 retractions and the grip bridge released ownership. The latest swept clearance audit recorded zero penetrations in 1100 samples and 0.3597 m minimum signed clearance. Production Auto Draw rejected the unapproved plan before the scoped replay. [Complete replay](Evidence/v212-level48-safe.txt)

Level 1 passed its saved review again with 3/3 native wires and 1/1 official objective. The fixture used native supply power for the final objective. [Level 1 replay](Evidence/v212-level1.txt)

Level 20 passed its saved review with 10/10 native wires and 5/5 official objectives. The run checked standing native switch motion, virtual supply operation, cancellation, pause and resume, level-change recovery, a controlled walking carry with zero flight, and active level authority in all 13 chapters. The early failing attempts are retained separately. [Level 20 replay](Evidence/v212-level20.txt) · [Level-change clearance diagnosis](Evidence/v212-level20-reload-clearance.txt)

Levels 12–15 passed 25 original-hand wires and four physical switch presses. They reached 4/4, 4/4, 4/4 and 5/5 respectively after the Device Operator confirmed native virtual power. The test created runtime port bindings and separately authorized Assisted device actions. It used registered stock and the native shelf API to operate placement. [Four replacement-level replays](Levels12_15_AutonomousReplay.md)

The isolated Level 100 fixture repeated all 253 native assembly actions, including 70 fit operations, 70 solder contacts, 20 vias, 92 copper routes and W093. The official evaluator reached 2/6 for this fixture. [Isolated board replay](Evidence/v212-board100-native.txt)

The combined Levels 12–15 replays verified original-hand stock pickup and placement before wiring. The real installed resistor owned both live terminal aliases. All 25 native cables, four physical switch operations and four virtual supply activations were verified. The official results were 4/4, 4/4, 4/4 and 5/5. The fixture sequenced the phases and supplied temporary authorization. [Combined Play Mode evidence](Levels12_15_AutonomousReplay.md)

The independent Auto replays repeated those outcomes with one `hey Spark draw current level` command per level. The fixture observed the installed part, power isolation, native graph links and official evaluator. Its only construction authorization was the temporary reviewed plan. [Single-command evidence](Levels12_15_AutonomousReplay.md)

The Level 100 physical copper pilot passed W001 through W004 after the original hand gained a clearance lift above the pad. The replay verified the original-hand previews, native attachment events, board and circuit readback, and completed retractions. The fixture operated native fitting, soldering and each via. [Board copper evidence](Board_Robotic_Construction.md#original-hand-copper-pilot)

Level 29 reached 6/6 through its native automatic-backup observer. The fixture installed the missing published F0 feed and ten native player-tool connections, then operated the main switch during the charge, isolation, backup and recharge sequence. [Backup replay](Evidence/v212-level29-backup.txt)

The full Level 100 isolated copper replay passed all 92 original-hand routes and W093. The board confirmed each player Wire Tool registration and the isolated evaluator reached 2/6. Native fitting, soldering and via plating were fixture actions. [Full copper and jumper replay](Evidence/v212-board100-physical-copper.txt)

Level 37 reached 6/6 through the native Kelvin controller. The fixture withheld both SENSE wires until it recorded the powered FORCE reading and isolated the supply. The FORCE result survived isolation and new native wiring. The official evaluator accepted both diagnoses, the connector repair and the restored lead. [Kelvin replay](Evidence/v212-level37-kelvin.txt)

The later Level 20 stress run repeated the saved-plan 10/10 wiring and 5/5 official result. It cancelled the active preview when the level changed. After a rapid reload, the hand's direct retraction approached the new switch housing and blocked the follow-up walking action. [Level 20 reload evidence](Evidence/v212-level20-reload-support-plane.txt)

The Level 99 pilot passed W001 through the same original-hand performer and board-owned authorization as Level 100. The native fixture first fitted and soldered 62 parts and plated V01. Full autonomous construction and production review remain pending. [Level 99 copper pilot](Evidence/v212-board99-physical.txt)

The full Level 99 isolated replay followed all 82 authored copper routes and the protected jumper W083 through the original hand. It reached 2/6 with fixture-operated fitting, soldering and 18 via operations. [Full Level 99 replay](Evidence/v212-board99-physical-copper.txt)

