# Real player playability certification

Use this gate for all remaining Project Spark finalization. A player-facing operation needs a discoverable route in the shipped interface. Run that route from the saved production MainMenu using the authored level, real controls, the native operation owner and the official evaluator where applicable. Record developer maintenance separately. Play Mode may inject mouse, keyboard or touch input through Unity's input system. That evidence can verify a normal control path in the Editor. Device and player verification require the corresponding installed player.

| Stage | Evidence required |
| --- | --- |
| Source verified | The actual serialized or runtime-bound player control reaches a supported implementation. Record context, eligibility and limitations. |
| Automated behavior verified | A current revision-bound test checks the expected result or rejection. Registration and response text alone do not qualify. |
| Native gameplay verified | The authored gameplay owner observes the expected state change, measurement, motion or safety rejection. Use the official evaluator for objectives. |
| Normal player controls verified | A player opens the real UI from MainMenu and uses its real pointer, key, touch, or microphone path. Record the device or Editor input simulation separately. |
| Mobile device verified | Repeat applicable touch, keyboard, speech, audio, persistence and recovery checks on a supported Android device. |
| PC player verified | Repeat applicable mouse, keyboard, speech, audio, persistence and recovery checks in the Windows player. |

An operation reaches production readiness only after all applicable stages pass on its current revision. Preserve the current character, original hands, Level 20, MainMenu, saved campaign progress and native approval gates. Certification uses disposable profiles when a test must write progress. Start of an Editor replay, selected cards, and dispatched commands do not grant gameplay credit.

## Adaptive engineering mode

Spark Live and NEXUS use the existing command catalog, workflow, and Engineering Control Hub. Native reviews and confirmations remain authoritative. A player's request for a reviewed physical operation can borrow Assisted or Automatic for that command. A suggestion can return control while retaining its authored proposal. Topology or plan revision changes invalidate that proposal. An executing command keeps the temporary mode while the native tool and original body complete or recover. Explicit mode choices remain available. Choosing Manual during a Spark operation requests cancellation and returns control through the existing owner.

All 516 registered routes were classified by their current engineering mode dependency. The audit lists 465 routes that retain engineering mode, 20 command-scoped routes, six explicit mode choices and 25 developer maintenance routes. A route can retain engineering mode while using its own native action, visualization or teaching owner. The audit tracks that distinction independently of behavior evidence. [Command mode audit](Evidence/Player_Command_Mode_Audit.csv)

## MainMenu Play Mode evidence

The saved MainMenu accepted mouse input into Spark Live and Actions, where players selected Assisted and confirmed Automatic. Editor touchscreen events selected Manual. The Objectives and Diagnose level actions returned the authored Level 3 evaluator state. The unapproved Level 3 build was blocked before mode change or native dispatch. Chapters and Play Selected loaded authored Level 1 through the real campaign controls.

For the positive Level 1 replay, an isolated copy of the current authored review was held in memory. Suggest a wire used Assisted, restored Manual and retained the proposal without registering a connection. Build level waited for consent, started the native owner in Automatic, and returned to the original mode after Cancel. Both Manual and Assisted starting modes passed. Both original hands reached rest, topology and campaign progress matched the opening state, and the saved production review stayed pending. [Scoped mode and Chapters replay](Evidence/Player_Controls_Scoped_Mode_Pass.txt)

The Robot cards drove actual take-off and landing through MainMenu mouse input. Spark returned both original hands to rest and retained Manual and the circuit topology. On December 6 desktop keyboard entry and Enter submitted a question in the saved MainMenu. The new conversation turn returned the live Level 3 evaluator state. Mouse and simulated touch also passed in that run. Hold Talk reached the voice controller and released it safely. Physical capture remains open. The earlier attempt reported no microphone available to Unity. The Vosk service decoded reference audio, and the Piper cache replay regenerated a formerly empty WAV. [Keyboard and voice controls replay](Evidence/Player_Controls_Pre_Action_Cards.txt) · [Vosk reference](Evidence/Final_Vosk_Reference.json) · [Piper cache replay](Evidence/Piper_Cache_GameView.json) Editor touchscreen input verified the Manual button. The Android world pointer and Windows player stages still require their corresponding players.

Complete the remaining command-level input passes, full manual part handling, wiring and extraction, physical meter use, lessons and speech, stale target and live level-switch recovery, and completion followed by persisted resume using a disposable profile. Keep the Android and Windows player stages pending during the Editor phase. A real touch-device run also needs to exercise Android's native bench pointer, which is compiled separately from the Editor pointer. Earlier native and Smart traces can support their own stages when their revision still matches.

## Player routes to verify

| Area | Normal route and result to verify |
| --- | --- |
| Manual component manipulation | Open an eligible level, select a stock part with mouse or touch, move or rotate it, and place or cancel. Observe native ownership and physical placement. |
| Wiring and extraction | Open the Wire Tool, select the actual authored terminals, connect, undo or extract, and cancel. Confirm both endpoint occupancies and other connections. |
| Measurement and diagnosis | Use the native meter and probes. Check polarity, mode, validity and the solver-backed result. Use the Spark Live diagnosis action against the same topology. |
| Teaching and voice | Ask in text or with push-to-talk, open a level lesson or demonstration, and interrupt it. Repeat when microphone and narration are unavailable. |
| Spark motion and hand interaction | Use Actions → Robot or Abilities, follow any target and consent steps, observe actual motion and safe return, then check interruption and recovery. |
| Engineering modes | Use Actions → Workbench. Manual leaves construction with the player. Assisted guides or requests approval for one step. Automatic executes supported reviewed plans with existing authorization. Check state, cancellation and official completion for the applicable mode. |
| Advanced abilities | Use Actions → Abilities. Search, select the real target or enter accessible parameters, run or confirm, and verify the capability-specific result. Check isolated-model and visual-only results in their own context. |
| Progress and resume | Use Chapters, play an unlocked level, complete it with normal controls, then reopen and resume through the shipped UI. Compare saved and loaded progress and access. |

The existing Smart command counts remain engineering evidence. [Command registry](Ability_Registry.csv) · [Player input replay](Evidence/Player_Controls_PlayMode.txt) · [Current checkpoint](Progress_Checkpoint.json)

## Latest Game View card replay

Unity Play Mode opened the saved production MainMenu and interacted with the existing Spark Live interface. The replay uses Unity mouse and touchscreen events. When a card is below the viewport, the fixture positions the ScrollRect before clicking. The touch-drag check exercises scrolling independently of that fixture preparation. A card selection verifies discoverability, identity and the input route to the preview. Full execution requires its own input and outcome record.

| Category | Player routes | Card opened | Card opened by simulated touch | Ordinary execution evidence |
| --- | ---: | ---: | ---: | ---: |
| Construction | 30 | 30 | 30 | 19 |
| OMEGA | 389 | 389 | 389 | 265 |
| Robot | 16 | 16 | 16 | 7 |
| Session | 8 | 8 | 8 | 3 |
| Teaching | 29 | 29 | 29 | 17 |
| Workbench | 19 | 19 | 19 | 14 |
| Total | 491 | 491 | 491 | 325 |

The registry keeps one row per command. Alternate phrases share the route's executor and policy. The shared input group describes category, engineering mode and consent. The prior Level 21 Game View replay verified command-scoped Assisted and Automatic operation, restoration to Manual and safe cancellation through the original native hands. It carries no additional direct execution credit. The Editor touch test exercises UI events. Android bench selection and drag use a platform-specific input path and require a device run.

The smallest measured card body was 34.8 screen pixels high in the Editor captures. The compact card body was increased to 48 layout units. Physical touch size and readability remain device checks.

Keyboard search into simulated touch selection passed. Simulated touch scrolling passed. Desktop typing, Enter, evaluator readback and pointer actions have separate prior evidence. Positive selection of a real workbench object by mouse passed. The typed request “Please build this circuit” reached the existing construction approval gate. Spark tells the player how to continue with Manual or a hint when no approved plan matches. The unapproved Level 3 route left the circuit, native ownership and Manual control intact. An earlier microphone attempt reported no device available to Unity. Built-player and physical speech checks remain open.

[Card evidence](Evidence/Player_Action_Cards_PlayMode.tsv) · [Filtered retry](Evidence/Player_Action_Cards_Retry.tsv) · [Full replay](Evidence/Player_Action_Cards_Full_Replay.txt) · [Final card retry replay](Evidence/Player_Controls_Before_Persistent_Replay.txt) · [Keyboard, mouse and Hold Talk replay](Evidence/Player_Controls_Pre_Action_Cards.txt) · [Graphics incident](Evidence/Editor_Graphics_Incident.md)

## Resumable player execution batches

The current ledger contains all 491 player-facing routes. 323 have a declared Level 21 input recipe. Use **Project Spark → SUPER AI → Verification → Resume Player Execution** for pending recipes or **Retry Unresolved Player Execution** for the remaining bounded retry. Batches preserve the campaign checkpoint and use the saved MainMenu, authored circuit and native evaluator. The test fixture prepares the level and search filter. Mouse events select and submit the player cards. Native approval prompts and disabled controls only receive approval or prerequisite evidence. Existing Smart fixtures retain their own evidence stage. Batches which supply a parameter through fixture preparation log that fact on the route. The native flight scenarios check flight state, original-arm rest and the propulsion renderer. Hologram cases check for the actual rendered projection owner. Teaching projection cases check render-only geometry.

| Current batch status | Routes |
| --- | ---: |
| Expected authorization | 5 |
| Expected prerequisite | 8 |
| Needs authored execution fixture | 168 |
| Verified execution | 310 |

The runner verified 310 routes through Game View, including 242 parameterized Smart-family outcomes submitted through simulated touch. 491/491 cards have simulated-touch selection evidence. Game View replay verified 3 registered natural-language alternatives. The ledger records text origin and submission for each route. Desktop typing evidence uses Windows input through the focused production text field. The Send-button replay uses a simulated Game View pointer. Fixture-populated text receives routing evidence only. Direct Editor key injection remained unavailable in this configuration. There are 325/491 routes with direct ordinary execution evidence across the new and prior replays, and 13 verified expected blocks in the current Level 21 setup. 3 blocked routes also have successful prior execution evidence in a different scenario. Shared Smart evidence, mouse selection, simulated touch, keyboard entry and approval evidence remain independent fields. [Persistent route ledger](Evidence/Player_Execution_Checkpoint.json)

10 routes have an expected block as their only direct outcome. 156 routes still lack a successful direct execution or an expected block. The ledger also lists established independent evidence for routes that lack a reusable fixture. Remaining fixture requirements include 39 consent and route-specific outcome, 37 isolated model or session prerequisites, 32 route-specific prerequisites and evidence, 25 evaluator readback or reviewed preview, 20 render-only or teaching state, 15 native scene, target and owner.

This verification run added 30 direct outcomes across FUSION, guided lessons, WARP, SPECTRUM, GENERATOR, and isolated session cleanup. The WARP fixture checks the actual flight transition after an observed command. It verified target arrival, bookmark and return, cancellation into stable hover, landing, and rest for both original hands. The Supervisor inspection again verified command-scoped Automatic mode and restoration of Manual. Every declared fixture has an outcome. The 156 unresolved routes still need route-specific setups, such as authored targets, native tool and consent prerequisites, or isolated state with a measurable outcome. [Final native input batch](Evidence/Player_Execution_Batch_20261206_122526.txt) · [Scoped mode replay](Evidence/Player_Execution_Batch_20261206_121514.txt)
