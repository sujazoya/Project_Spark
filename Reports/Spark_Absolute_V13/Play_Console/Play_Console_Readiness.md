# SPARK Google Play Console readiness

December 13, 2026 · IST

## Play Console and Play Games

Verified the signed-in Google account and the existing **SPARK: BEYOND THE CIRCUIT** app in Play Console. The app has its initial Play Games setup screen. The eligible Cloud selector listed **Project Spark** `project-spark-e2eec`, **SPARK STAGING** `project-spark-v13-staging`, **SPARK Global Services** `spark-global-services` and **PROJECT SPARK** `project-spark-517117`. The existing Play Games selector exposed no reusable game project. The browser was left with **Create new Play Games services project** and **Project Spark** `project-spark-e2eec` selected. Google identifies this setup path for games with existing Firebase infrastructure. The **Use** button accepts the Play Games Services, Google Cloud and Google APIs terms. Computer-use rules require confirmation at that action, and the developer asked to review legal declarations. [Play Console configuration](https://play.google.com/console/u/0/developers/8286608157037869651/app/4973696870032942093/games/configuration) · [Google setup documentation](https://developer.android.com/games/pgs/console/setup)

| Identity | Verified | Remaining |
| --- | --- | --- |
| Production Firebase | `project-spark-e2eec` contains the Android app `com.sarabix.spark`. Firebase lists one SHA-1 and one SHA-256 entry. | Match the exact Play App Signing certificate in Play Console and the upload or debug certificate to their respective Android OAuth clients. A readable authenticated certificate export or the signing page is needed to establish the match. |
| Staging Firebase | `project-spark-v13-staging` contains `com.sarabix.spark.staging`. Firebase CLI returned no SHA certificates for this registration. | Register and verify the separate staging signing certificate. Keep staging sign-in and provider settings scoped to the staging identity. |
| Desktop Sheets OAuth | Accepted migration baseline is `spark-global-services` with the existing Master Handler session. | Use separately authorized Play Games credentials for Play Games and its Publishing API. Google lists a separate Android Publisher scope for resource administration. |
| Unity | Play Games v2 Android library `22.1.0` and the existing native Firebase Play Games adapter are available in source. The Unity Play Games resource asset has empty app and web client IDs. | Get actual resource XML and link Android and approved web credentials after setup. The runtime and Master Handler still have zero verified Console resource IDs. |

Google Play delivered builds use the Play App Signing certificate. A locally signed test artifact can require a separate OAuth credential. Only the specified account `nuridagames@gmail.com` is in scope as a tester. Tester enrollment and track access remain pending Play Games setup. [Android credentials and testers](https://developer.android.com/games/pgs/console/setup) · [Unity resource setup](https://developer.android.com/games/pgs/unity/unity-start) · [Publishing API](https://developer.android.com/games/pgs/publishing/publishing)

## Achievements and leaderboards

- **139 definitions reviewed.** The V103 observer provides evaluator-backed local eligibility for 130 level completions and eight distinct-level milestones. The original catalog contains a 139th entry, Motherboard Master, which the actual progression projection explicitly excludes until independent Level 120 certification is available. The 138-entry import uses standard achievements and **1,010 points**. Milestone unlock conditions still depend on the distinct completed-level count. The 139-entry review archive totals **1,045 points** and marks Motherboard Master as held. Both totals fit Google's 2,000-point budget.
- Both archives were checked for exact Google filenames, headerless CSVs, valid point amounts, unique titles and descriptions, unique 512 × 512 icons, entry limits and archive integrity. The evaluator remains the eligibility source. The points and reveal choices are draft presentation decisions. [138-entry import ZIP](Achievements_Play_Console_Draft.zip) · [139-entry review ZIP](Achievements_All_139_Review_Only.zip) · [Achievement mapping](Achievement_Draft_Mapping.csv) · [Google bulk-import requirements](https://developer.android.com/games/pgs/integrate-achievements) · [Achievement point rules](https://developer.android.com/games/pgs/achievements)
- **Seven leaderboard definitions reviewed.** The source supplies seven stable board keys and marks all as requiring server verification. The proposals give each an order, format and required evidence. Versioned scoring and account-bound score issuance are still required. In particular, times across different levels and measurement errors against different targets cannot be pooled without an approved scoring rule. [Leaderboard mapping](Leaderboard_Draft_Mapping.csv) · [Google leaderboard formats](https://developer.android.com/games/pgs/leaderboards)
- **Console resources and ID integration remain pending.** The initial setup screen gates creation. Zero achievements and zero leaderboards were created or published. After the terms step, compare the draft/import names against the Console inventory before importing. Use **Save as draft** and capture the resource XML before populating Unity or the Master Handler mappings. The existing Android submission adapter requires a signed, authenticated, evaluator-backed receipt. Physical submission evidence requires both a linked tester and legitimate progress.

## Store listing and declarations

The English (UK) short and full descriptions, app icon, feature graphic and three Unity gameplay screenshots were saved and read back in the default listing draft. Publishing overview showed the default listing with all required information under **Changes not yet submitted for review**. The promotion recommendation asks for four screenshots, with at least three at 1080 pixels in the supported orientation. Keep the three existing captures as the verified draft set and use equivalent physical Android captures for release review. [Play Console listing](https://play.google.com/console/u/0/developers/8286608157037869651/app/4973696870032942093/store-listings/default/edit) · [Store copy and settings](Store/Listing_Copy.md) · [Asset requirements](https://support.google.com/googleplay/android-developer/answer/9866151)

| Draft item | Review evidence |
| --- | --- |
| Contact, category and tags | Play Console saved **Game → Simulation**, **Educational** and **Simulation** tags, `nuridagames@gmail.com` and the exact HTTPS legal website. |
| Privacy policy | Play Console saved the verified HTTPS privacy policy URL for review. |
| Target audience and content rating | The developer previously specified 13+. Select the exact Play Console brackets during review. The questionnaire should reflect electrical simulation, the robot companion, content and features in the release candidate. Review the separate trader-status banner. |
| Advertising | Real ad delivery is currently locked. The isolated staging lab uses official demo units for all five formats. Review the declaration against the exact release build, native SDK configuration and whether ads are enabled for users. |
| App access | Verify fresh-install guest access to the workshop and playable campaign. Provide dedicated tester access if the release activates features requiring sign-in. |
| Internal testing | Created and selected **SPARK Internal QA** with the sole authorized account `nuridagames@gmail.com`. Play Console confirmed **Select testers** complete, one of three track tasks. The track reported **No releases**. The QA list is reusable across the developer account and was applied only to SPARK's internal track. Play Games tester access is a separate configuration step. |

**Data Safety review.** Test the release artifact and inspect its merged permissions and data flows. Source evidence and the published privacy policy identify the following areas.

| Feature | Data and review item |
| --- | --- |
| Local progress and cloud saves | Local progress can exist on device. Optional cloud functions can process a Firebase account ID and progress or checkpoint content. Confirm which cloud operations are reachable in the release. |
| Authentication and Play Games | Account or player identifiers, authentication and security metadata, and linked achievement and score activity if enabled. Confirm the provider and shared data under the release configuration. |
| Microphone and Spark AI | Confirm the OS permission path, on-device and platform speech processing, text fallback, and any enabled remote inference. Review audio and transcript handling against the actual Android providers. |
| Ads and UMP | Test privacy forms, ad identifiers, consent, withdrawal and restrictions using official demo IDs. Determine collection and sharing from the final SDK configuration and Google guidance. |
| Analytics and Crashlytics | Android defaults are off. The staging path exposes explicit test choices. Verify defaults, relaunch, withdrawal and actual delivery before declaring any enabled collection. |
| Notifications and purchases | Verify FCM registration tokens, permission and opt-out if enabled. Review Google Play Billing purchase records and app access if commerce is enabled. |
| Account deletion | The public request route is reachable. Native account deletion is staging-gated and the local ownership tests passed. Verify removal of Auth and associated cloud data using a disposable account before enabling public account creation. The established correspondence retention is 72 hours after the request closes. |

This is review material. The trader, content rating, advertising, audience and Data Safety declarations remain pending developer review. [Data Safety requirements](https://support.google.com/googleplay/android-developer/answer/10787469) · [Account deletion requirements](https://support.google.com/googleplay/android-developer/answer/13327111)

## Official links checked

All six routes returned HTTP 200 over HTTPS. The live app-ads seller line exactly matched the approved local file. [Website](https://project-spark-legal.web.app/) · [Privacy Policy](https://project-spark-legal.web.app/privacy-policy) · [Terms](https://project-spark-legal.web.app/terms-of-service) · [Account Deletion](https://project-spark-legal.web.app/account-deletion) · [Support](https://project-spark-legal.web.app/support) · [app-ads.txt](https://project-spark-legal.web.app/app-ads.txt)

## Staging Android checklist

1. After build authorization, verify the signed staging package, SHA-1/SHA-256, Firebase registration, PGS project, tester access and App Check. Test initial launch, sign-in, rejection, retry and restoration with the authorized tester.
2. Earn a real evaluator-backed achievement from a fresh test profile. Verify the draft Google resource, server-authorized receipt, repeat suppression and offline retry. Submit a legitimate leaderboard result only when its scoring rubric and issuer are approved.
3. Check secure cloud save, recovery, revision conflicts and cross-account denial. Run account deletion for a disposable tester, then verify ownership, associated data cleanup, Auth removal and the public support route.
4. Verify Analytics and Crashlytics default off, opt-in, test delivery, withdrawal and restart. Verify FCM permissions, enrollment, foreground and background delivery, and duplicate handling. Verify all five AdMob demo formats with UMP and safe placement.
5. Verify the staged signed configuration, expiry, offline behavior and Master Handler workbook polling. Confirm production and staging application identities are isolated. Review the real Android permission and Data Safety checklist before requesting any release.

The previous Unity and emulator evidence remains the source for Global Services readiness. This pass verified Console draft actions, cloud identity, public links and local assets. No Android build, public game or Play Games publishing, real ads, billing change or staging revision 2 change occurred. [Global Services evidence](../Global_Services_Remaining_Implementation.md)
