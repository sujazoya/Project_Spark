# Circuit Gate OMEGA V2–V4 | master integration

Unity 6000.3.19f1, Windows Editor, Android active target, Direct3D 11. The 15 installed package assets matched the supplied manifest before editing. Existing guarded installer receipt is under Reports/SparkCircuitGateOmega/InstallBackups/20261218_122111_379097. No reinstall, second Editor, clone, player build, signing change or build-scene change.

## Implementation

- Bootstrap retains native async loading and dependency checks. Its coordinator receives Unity load progress, starts the native request only after cover and a frame boundary, and waits for actual hub registration. The same owner handles reset, return, resume and selection. The hub checks player progression before entry.
- One persistent baked prefab root was added to Bootstrap. The existing build list has two enabled scenes. MainMenu contains the playable layouts. The gate uses overlay order 32767 above Bootstrap's 32000. Only the package's plate and route map import metadata changed in art. The baker saves only its generated material. Duplicate gates deactivate and destroy themselves.
- SparkGateRoute is a ticket adapter, with no separate loader. Campaign, victory, next/previous buttons and restart requests keep the native synchronous StartLevel/RestartLevel results and check the selected definition, active layout, bindings, systems and state. Direct programmatic StartLevel/RestartLevel contracts remain synchronous. Gameplay code that needs animation should call RequestNavigation or RequestRestart. The UI routes reject overlap. If the overlay is unavailable the existing owner can run directly.
- Native layout validation, V2 stock preflight, slot reservations, incident connection removal, rejection behavior, solver and evaluator remain unchanged. An invalid target preserves a usable source. Otherwise Bootstrap offers its error and retry page. Unknown state stays covered for owner recovery. Single-scene Unity loads cannot safely be cancelled after dispatch.
- Gameplay, shelf interaction, pointer sampling, camera, navigation events and UI manager respect transition input ownership. Bootstrap Settings exposes gate sound (off by default, subject to master audio) and reduced motion. No global quality change.
- The editor automation runs only on explicit one-shot request files. The test changes the Editor save identity temporarily and validates an isolated directory and PlayerPrefs canary before playing. Progress unlocks affect only the QA identity. The test records the original profile digest comparison and restores the original company/product.

## Evidence

See bake.txt, geometry.txt, play.txt and unity-evidence.txt. The history retains unsuccessful attempts. The initial two runs returned to the hub but the temporary test had only checked the level manager for access. MainMenu has enforceProgressionAccess disabled on that manager. The hub correctly rejected the separately locked Level 6. The final fixture seeds unlocks through SparkLevelProgression instead. Production access settings were left unchanged.

## Final verification

| Check | Result |
|---|---|
| Unity script compilation | Passed in the open master Editor. No error CS, shader error or exception lines in its session log. Existing unrelated compiler warnings remain. |
| Ownership, stale tickets, timeout/recovery and cancellation | 4/4 Edit Mode tests passed |
| Prefab references and inactive raycast shield | Validator passed. Shader supported in Editor. Exactly one root reference in Bootstrap. |
| 1920×1080 | Play Mode completed. No independent visual approval of animation or typography. |
| 2400×1080 and asymmetric insets | Baked label bounds and font references passed offline calculation only. Wide rendering and physical safe areas untested. |
| Preview routes | Success, failure, early cancel and in-flight cooperative cancel passed |
| Enter and duplicate request | Single ticket and a single history record. 4.423 s |
| Hub at timeScale zero, resume and restart | Passed. 1.183 s entry and 1.186 s restart |
| Invalid target | Rejected before native mutation, recovered verified active source in 0.911 s |
| Victory Continue | Native power and three SignalWireBuilder connections produced verified Level 1 completion. Continue entered Level 2 in 1.242 s. |
| Campaign to 3, then 3→4 and 4→5 | Passed in 1.190, 1.179 and 1.179 s |
| 5→6 with persistent resistor | Native shelf moved a resistor to a Level 5 workstation. Real wire connection verified. V2 logged one incident connection detached after storage preflight. Same item occupied storage and was stationary after reveal. 1.168 s |
| Return, resume, previous and next | Passed. 1.208, 1.190, 1.195 and 1.188 s |
| Reopen MainMenu | Reset succeeded in 2.765 s with replacement manager, same persistent overlay and bound hub |
| Input | Gate blocking on request and released after reveal, active gameplay controller, InputSystemUIInputModule, native wiring and shelf manipulation verified through APIs. Physical mouse, controller and touch gestures not exercised. |
| Save integrity | All runs restored the original identity and matched the original save digest. ProjectSettings.asset SHA256 matched D677077FBA0D3FC9B79D2DB642236FB78D45ED12F519671D925DF2D0A355FFF5. |

The final run ended with zero harness failures. Elapsed times include close, native work, confirmation and reveal. They are not GPU frame times. No physical Android device was listed by Unity ADB. No Unity Remote run, forced post-commit native corruption, overlay-loss recovery, deliberate victory rejection, no-prefab run, hardware audio, prolonged memory soak or GPU benchmark. Existing Level 6 AI lesson warnings were outside the transition scope. On device, check wide/notched aspect, SFX and reduced motion, held touches across reveal and cancellation during long loads. Test recovery with a disposable save and an intentionally unavailable storage slot before release.

## Files and restoration

files.csv enumerates changed paths and SHA-256 hashes including generated assets and metadata. Original/ contains pre-edit copies of existing targets with relative paths. before.json, test-files-before.json and status-before.txt record initial state. Round2/ and Round3/ preserve subsequent test revisions. The project was already dirty, and Git HEAD advanced to eac4bea during the session without an assistant commit. Use the manifest to distinguish this work from concurrent changes.

Close Unity before rollback. Compare current hashes with files.csv and merge later edits separately. Restore modified files from Original and remove only listed new assets and metadata after matching hashes. Restore Bootstrap together with the package changes. Do not reset unrelated changes. This restores the installed pre-integration package, not a pre-OMEGA project. The report and QA profile data are retained for review.
