# Project Spark V13 staging Hosting verification

## Cloud state

Firebase CLI 15.39.0 ran from Windows PowerShell 5.1. The read-only inventory found the original production project and default site. After the developer approved creating a separate project, the CLI created **project-spark-v13-staging**, registered **com.sarabix.spark.staging**, and exported the matching local SDK config. Local Unity client settings with the public signing modulus are in `%LOCALAPPDATA%\SARABIX\SparkV13Staging\client-settings.json`.

After separate approval of the two exact workbook drafts, the existing policy and notification signers published revision 1 to staging Hosting. Independent HTTPS reads confirmed both signatures, approved digests, package, and `Cache-Control: no-store, max-age=0`. The notification feed is disabled. Both revisions expire **December 14, 2026 at 10:53 IST**. Prepare and approve a higher revision before that expiry if the preview should continue. [Live policy](https://project-spark-v13-staging.web.app/policy.json) · [Live notices](https://project-spark-v13-staging.web.app/notifications.json) · [Live verification](Hosting_Live_Verification.json)

## Verification

| Area | Result |
| --- | --- |
| Live Unity HTTPS polling | Passed in disposable Unity Play Mode against the actual staging origin. Unity loaded policy revision 1 and the disabled notification feed directly over HTTPS from a cold cache. |
| Signed updates and offline behavior | Passed in the real Unity client with publisher-signed fixtures. Duplicate, stale, same-revision-conflicting and expired inputs were rejected or skipped as expected. Both signed feeds were restored from the offline cache. |
| Hosting change detection | Two emulator tests passed. A second fetch read the new signed revision and the exact reviewed digest. Local checks covered wrong digests, stale publication, an altered prior signature, and refusal of a production package. The emulator did not emit the configured cache headers. Those headers were verified separately on live Hosting. |
| Google Sheets | Verified all 19 tabs in the developer's private workbook. The live V13 reader validated the six policy and notification tabs through the authorized desktop session. The 60-second watch returned the same drafts without a duplicate. The Handler regression covers changed and stable digests and rejecting a response after consent ends. |
| V104 Cloud Save | Prepared staged rules against the actual synthetic save shape and compiled the Android staging branch. Four Firestore emulator tests passed for owner access, transactional revision changes, schema and level checks, and denial of legacy or scheduler writes. No cloud rules were deployed. |
| FCM | The local sender validated the data-only payload, exact reviewed digest and staging package restriction. The published disabled revision blocked delivery preparation. No FCM request was sent. |
| Master Handler 13.0.1 | The 150-test Node suite passed. The refresh guard discards in-flight workbook responses when the Google session ends. The rebuilt installer preserves the app identity and uses the existing workspace. The packaged smoke passed in an isolated workspace, covering the 20 divisions, 130 campaign rows, selected controls, theme and reload. The installer is unsigned. |

[Unity Play Mode](V13_PlayMode_Final.xml) · [Hosting and FCM tests](Hosting_and_FCM_DryRun.log) · [Firestore tests](Emulator_Verification_Final.log) · [Node tests](Node_Regression.txt) · [Workbook receipt](Workbook_Validation.json)

## V13.0.2 workbook compatibility upgrade

The running V13.0.1 package exposed the legacy Spark_Inbox action before the V13 reader. The inbox correctly rejected the spreadsheet because its legacy tab did not contain an exported V8 table. The same authorized session successfully read both V13 drafts, confirmed a scheduled poll with unchanged digests, and previewed the four notification campaigns, including custom update and rating buttons. The live workbook was read without editing its cells or worksheets.

V13.0.2 places V13 workbook validation above the separate V8 inbox and outbox and V11 diagnostics, preserves the selected workbook locally, shows the last successful check and keeps the read-only watcher running across in-app page changes. The secure reload now reloads the document and restores saved preferences. All 155 local tests passed, including same-session compatibility and changed notification label detection. The packaged smoke passed. Installed files matched the tested source and the saved workspace files matched their pre-upgrade backup. [Desktop smoke](Desktop_V13_0_2_Smoke_Passed.json)

The developer reauthorized V13.0.2 with read consent. Live automatic checks at 11:44:52 and 11:45:53 IST on December 13, 2026 both reported unchanged drafts. The policy digest remained `7069ed69769b02c0f699cf611373dea675e080b89ec3476ef603c02ae82a16ca` and the notification digest remained `80e9778e295205d224e9beb482b06a6fe3f4e5e63696b8628577a2c21276ca36`. The live cards displayed campaign schedules, disabled delivery and custom labels for update and rating. The 28 targeted tests passed, including an isolated changed-label read followed by a duplicate read. The live workbook remained read-only and polling remained active.

## Staging revision 2 ready for review

The renewal tool verified the signatures of both live revision 1 feeds. The proposed revision 2 is scoped to `project-spark-v13-staging` and `com.sarabix.spark.staging`. Both feeds have a planned issue time of December 14 at 10:00 AM IST and expire December 15 at 10:00 AM IST. The planned issue time is 53 minutes before the current feeds expire. Ads remain hidden, maintenance remains off and notification delivery stays disabled with an empty campaign list. The exact candidate is unsigned and requires separate approval for signing and staging Hosting deployment. [Revision 2 review](Staging_Revision_2_Renewal_Review.json)

The developer approved only that exact revision for staging Hosting. The active local rule has one occurrence on December 14, 2026 at 10:00 AM IST. It rechecks the approval and live signed baseline before signing, publishes only the two staged feeds and checks the exact HTTPS response. The read-only release preflight passed and returned **Waiting for window**. Firebase CLI authenticated and listed a single Hosting site for the staging project. [Release preflight](Staging_Revision_2_Release_Preflight.json)

The separate daily 8:00 AM IST rule prepares unsigned renewals and warns when a feed expires within three hours. Two live draft checks against the same baseline produced a single draft and one stable digest. Master Handler still showed an authorized 60-second watch and unchanged drafts at 12:00:53 PM IST. Revision 2 publication and its live Unity update test remain due at the approved time.

The release runner rejected an explicit early publish attempt before signing. Four focused Node tests passed. The isolated Unity baseline run loaded both revision 1 feeds through HTTPS and verified the exact digests. The test initially exposed two fixture mismatches, which were corrected to decode Unity's Base64 receipt digests and apply the empty campaign assertion only to revision 2. [Unity baseline results](V13_Unity_BaselineSmoke_20261213-062847.xml)

## Remaining setup

1. Review the scheduled revision 2 HTTPS and Unity receipts after its December 14 release. Subsequent drafts require separate approval.
2. For a physical FCM test, prepare an authorized staging Android Development build, confirm the staging Messaging API and approved tester enrollment, and review an enabled one-device campaign. Test permission denial, signup and opt-out, foreground and background delivery, buttons and physical device behavior.
3. If live Cloud Save is needed, authorize Firestore provisioning and deployment of the staged rules separately. Firebase Functions and paid scheduled delivery have separate approval requirements. [Hosting and quotas](https://firebase.google.com/docs/hosting/usage-quotas-pricing) · [Separate Firebase environments](https://firebase.google.com/docs/hosting/multisites)

The saved MainMenu, Level 20, approved Spark prefab, production Android settings, and production Firebase registration matched their prior hashes. This cloud operation deployed Hosting to staging only. [Protected asset receipt](Protected_Assets.json) · [Cloud scope receipt](Stage_Scope_Receipt.json)
