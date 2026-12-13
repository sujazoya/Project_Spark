# SPARK Play Games finalization

December 13, 2026 · IST

## Release status

| Area | Status | Result |
| --- | --- | --- |
| Play Games resources | PASS | Console application `477003972291`, package `com.sarabix.spark`. Verified 130 level achievements, eight milestones and seven leaderboard drafts. The official XML and both mappings match by title and resource ID. |
| Leaderboard scoring | BLOCKED | Implemented and tested scoring and receipt validation. A trusted evaluator feed, transactional receipt storage and approved scoring rules are still required before live submission. |
| Android identity | PARTIAL | Console lists the production Android credential as Draft. Unity's Google Play Games settings and generated manifest reference the official application ID. The linked game-server credential is absent. The production Android OAuth SHA-1 was not independently matched to the Play App Signing certificate in this pass. |
| Achievement delivery | PARTIAL | Added an account-scoped persistent queue with signed receipts, deduplication, retry and recovery. Google delivery and authenticated progression issuance need staging verification. Motherboard Master remains held. |
| Cloud saves and deletion | PARTIAL | Five Firestore emulator checks and two backend deletion tests passed. The existing Cloud Vault path remains a synthetic staging fixture. Account-linked production saves and migration remain blocked. |
| Master Handler | PASS | Updated and verified the installed catalogs, and added the existing Identity & Cloud screen's per-catalog counts and status. The isolated desktop application smoke passed. Native account state and pending receipt count live in Unity's account panel. |
| Android device QA | NOT TESTED | Android packaging and physical testing require separate approval and configured staging credentials. |

## Draft resources

Inspected an empty leaderboard inventory before creating seven named drafts. Google displayed each saved ID in the Console. Prepared seven distinct 512 × 512 graphics from the approved SPARK brand. A follow-up found that some draft saves completed before their icon upload. Resaved Verified Campaign Progress and Measurement Precision after the image preview loaded. The other draft icon attachments require Console readback, and Circuit Accuracy’s upload picker timed out during verification. I used the Console's Number format with two decimals for accuracy and precision, and Duration for completion time. Time scores are encoded in milliseconds. Shortest time and lowest measurement error rank first. The other boards rank largest first. The Android default tamper protection was retained and score limits were left unset pending policy approval. [Local leaderboard artwork](Leaderboard_Icons) · [Google Play leaderboard formats and protection](https://developer.android.com/games/pgs/leaderboards)

| Leaderboard | Google-issued ID |
| --- | --- |
| Verified Campaign Progress | `CgkIw_2b_fANEAIQiwE` |
| Circuit Accuracy | `CgkIw_2b_fANEAIQjAE` |
| Verified Completion Time | `CgkIw_2b_fANEAIQjQE` |
| Measurement Precision | `CgkIw_2b_fANEAIQjgE` |
| Motherboard Mastery | `CgkIw_2b_fANEAIQjwE` |
| Independent Engineering | `CgkIw_2b_fANEAIQkAE` |
| Weekly Circuit Challenge | `CgkIw_2b_fANEAIQkQE` |

The Android XML is the original download from **Get resources**. The validation tool joined the XML's titles and IDs to the existing stable internal IDs, checked exact inventory counts and rejected missing, swapped, duplicate and foreign resource inputs. The Unity resource map is a typed wrapper around the single validated local catalog. The Master Handler uses its existing Achievements and Leaderboards catalogs. **Motherboard Mastery** is a leaderboard draft whose scoring stays blocked. **Motherboard Master** is the separate certification achievement held out of the 138 eligible achievement IDs. [Official achievement mapping](Official_Achievement_Mapping.csv) · [Official leaderboard mapping](Official_Leaderboard_Mapping.csv) · [Original Console XML](Final_Google_Play_Resources.xml) · [Mapping tests](Resource_Validation.json)

## Runtime implementation

- The existing Firebase identity manager observes automatic platform authentication on an explicitly configured staging startup and retains manual retry. Firebase StateChanged notifications and native callbacks refresh the account view. The server-code flow requires a matching approved web client and rechecks the active Play Games player before handing the code to Firebase. Offline guest access remains available. Android sign-in, cancellation, account switching and reconnect require physical tests. [Google Play Games Unity authentication](https://developer.android.com/games/pgs/unity/unity-start)
- The achievement path requires a current signed staging policy, a valid account- and player-bound receipt, and a mapped eligible target. The queue is bounded and per Firebase UID, with checksum validation, exponential backoff and explicit recovery via fresh signed evidence. It checks the current Play Games player before dispatch. Google’s Unity wrapper acknowledges the fire-and-forget unlock locally, so the adapter uses Google’s native `unlockImmediate` task and records confirmation after task success and a fresh account check. Persistence and the Google result are separate from evaluator completion. [Google Android AchievementsClient](https://developers.google.com/android/reference/com/google/android/gms/games/AchievementsClient)
- The backend helper derives a stable receipt ID from the resource, player and trusted evidence, validates scope, revision and expiry, signs an envelope, and creates an audit row through an injected transaction. The checked-in helper has no callable endpoint, evaluator feed, configured signing key or Firestore transaction implementation. Tests use temporary keys and fixtures. The existing V103 evaluator observer is authoritative for local guest completions, and its ledger cannot authorize an account submission.
- The seven board encoders cover distinct-level counts, fixed-point ratios, milliseconds, reviewed solver targets, independent certification and shared challenge period. Zero measurement targets require a reviewed rule. AI and assisted attempts are explicitly rejected for Independent Engineering. The shipped adapter blocks leaderboard writes pending reviewed scoring authority. [Leaderboard security evidence](Leaderboard_Security_Evidence.json)

## Verification

- Unity 6000.3.19f1 Roslyn passed focused managed compilation for Editor, Android release, staging development and Firebase-only development. Existing reference and SDK deprecation warnings remain. The open Editor's accessibility interface timed out, so the new Edit Mode policy buttons and Play Mode checks did not run in this pass. [Compile transcript](Unity_Managed_Compile.txt)
- **13 Node tests, five Firestore emulator tests and seven standalone managed resource checks passed.** The 13 include eight scoring tests, two signed-receipt tests, two deletion tests and one Master Handler loopback test. The CSV/XML validator accepted the complete Console export and rejected six malformed fixtures. The managed checks exercised the actual Unity registry parser in a .NET host. Isolated Master Handler smoke passed. [Automated test results](Automated_Test_Results.json) · [Firestore transcript](Firestore_Emulator.txt) · [Managed registry checks](Managed_Registry_Verification.txt)
- The build and cloud deployment gates remain closed. The approved staging revision 2 script and review file match their previously recorded hashes. [Approval checklist](Developer_Approval_Checklist.md) · [Android QA checklist](Android_QA_Readiness.md) · [Remaining blockers](Remaining_Blockers.md) · [Rollback](Rollback_Instructions.md)
