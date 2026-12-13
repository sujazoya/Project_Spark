# Project Spark V13.2 gate closure

## Staging gate repair and verification

14 December 2026, IST

The existing identity policy now requires the exact staging Android package and Firebase project, explicit approval, a development runtime and the applicable live service mode. The Firebase provider additionally checks the registered Android app ID before acquiring Firebase Auth. The account panel, Guardian and signed remote client use the same staging target policy. The offline review retains its historical pins, records the scoped repair pins and distinguishes the Play Games SDK define from live service adapters. The legacy auditor uses the current pins.

| Check | Result |
| --- | --- |
| Unity 6000.3.19f1 | Recompiled in the open Editor. Targeted managed compilation passed for Editor, Android release, Android staging development and Firebase-only development. |
| Native Identity Edit Mode | **38/38** policy checks passed. Legacy audit returned **EDITOR_IDENTITY_EVIDENCE_ONLY** with no failed API checks. [Policy tests](../../SparkGlobalServices/NativeIdentityV102/PolicyTests_20261213_200545_802_fdbb2ae8.json) · [Legacy audit](../../SparkGlobalServices/NativeIdentityV102/IdentityAudit_20261213_200545_994_bd92ae54.json) |
| Offline review and official resources | **15/15** current source pins and **145/145** exact IDs matched. The authoritative XML contained 147 unique names. All 130 campaign mappings matched by name and ID. Unity and the backend catalog matched their prior hashes. Decision **OFFLINE_REVIEW_ONLY**. [Unity review](../../SparkGlobalServices/NativeIdentityV133OfflineReview/IdentityV133_20261213_200506_079_dd4f9ce8.json) |
| Staging credentials | Firebase Authentication lists Play Games as **Enabled**. The staging Android credential is a Play Games draft and its SHA-1 matches the existing local Android QA certificate. Firebase returned both registered fingerprints for the staging app. Play Console lists the existing Game Server credential as a draft. |
| Production signing | Firebase returned SHA-1 and SHA-256 for all three Play App Signing certificates and retained the earlier pair. Google Cloud lists corresponding Android OAuth clients for all three Play signers. The production Play Games draft still references the earlier SHA-1 `5E96…0445`. The classical Play App Signing client already exists with SHA-1 `6E81…DDA2`. Production draft rebinding remains open. [Google credential setup](https://developer.android.com/games/pgs/console/setup) |
| Protected inputs | Official XML, both catalogs, the staged policy and notification files, the publisher, the revision 2 approval and all **11/11** Level 1 input hashes matched. The current saved MainMenu already differed from the historical hash before this repair. The open scene had unsaved changes and was left open. |
| Verification limits | The offline Play Mode smoke can create a guest identity. The existing scene was unsaved and available memory was below the 8 GiB isolated Editor launch gate, so the smoke was deferred. Native gameplay and local backend results below are earlier evidence. Live token exchange, App Check, cloud progression, deletion, and Google acknowledgement require a signed staging Android session. |

The Windows source backup is at `%TEMP%\Spark-Existing-Staging-Repair-8635f6e6b195440f9b95bf24d8f84855`. The Android package and project settings remain on the production baseline, with live Identity disabled and Identity and Play Games in Mock. The seven scoring policies remain unapproved and Motherboard Master remains locked. Only a separately authorized staging configuration, backend deployment where needed and Android QA build can provide live verification. [Scoring policies](Leaderboard_Policy_Review.md) · [Android QA checklist](../Play_Console/Finalization/Android_QA_Readiness.md)

## Previous gate closure

13 December 2026, IST

## Verification

| Check | Result |
| --- | --- |
| Unity 6000.3.19f1 Native Identity Edit Mode | **38/38 passed** in the running Editor and **38/38 passed** again in the isolated Editor. [Running Editor](Unity_Edit_Mode.json) · [Isolated Editor](Unity_Isolated_Edit_Mode.json) |
| Targeted compilation | **4/4 passed**, including the opt-in Android staging authority branch. [Compiler output](Managed_Compile.txt) |
| Existing and new backend tests | **30/30 passed**, including all 25 previous tests and five new replay and OAuth binding tests. Firestore ran locally with synthetic identities and the Google HTTPS replies were mocked. [Test output](Firestore_Verification.txt) |
| Native Unity Play Mode | **4/4 passed** after the developer closed the original Editor normally. Levels 1 and 21 completed through native gameplay. Levels 109 and 120 passed live evaluator loading. Unity confirmed separate PlayerPrefs and persistent-data paths and exact original-profile fingerprints before and after. [Results](Unity_Play_Mode_Results.csv) · [Trace](Unity_Play_Mode_Trace.txt) · [Session journal](Unity_Play_Mode_Session.json) |
| Resource and scene integrity | Official XML, all 145 IDs in both registries, saved MainMenu, the revision 2 approval and publisher, and both Hosting feeds matched their recorded hashes. All 11 Level 1 replay source fingerprints matched. [Hashes](Verified_Input_Hashes.json) |
| Leaderboard artwork | **7/7 verified** on the live Play Console draft list. The four missing icons were uploaded and saved as drafts. All seven existing leaderboard IDs were retained. |
| Game Server OAuth | **Draft linked and verified** in the Play Console. The existing Web client `477003972291-sck474h765fl0i40kur4kmf0us41ki4i.apps.googleusercontent.com` is now set in the Unity plugin's runtime and Editor configuration. |
| Live Google and Android | **Blocked** by staging Firebase Auth provisioning, signing registration and separate Android QA authorization. |

## Trusted evaluator coverage

| Level | Coverage and limit |
| --- | --- |
| 1, Light the Bulb | **1/1** native objective with three original-hand wires, three safe withdrawals, and native supply activation. The server replay independently accepted the captured three-wire topology and calculated 19,867 µA under its reviewed series model. That proves electrical solvability for the captured circuit. Player action chronology, elapsed play time and independent assistance status remain unverified. [Offline server replay](Native_Level_1_Server_Replay.json) · [Disabled policy draft](Level_1_Replay_Policy_Draft.json) |
| 21, Capacitor Charge | **3/3** native objectives, six wires installed, six withdrawals with zero recorded penetrations, and 62 changing solver results as the capacitor rose from 0.238 V to 4.757 V. The native replay also verified pause, resume and cancellation. A static topology cannot prove this RC response or physical probe procedure independently. Server receipt issuance remains blocked. |
| 109 and other advanced levels | Level 109 loaded and exposed six native objectives with a current evaluator in this run. The earlier acceptance completed 6/6 and progressed to Level 110. Server authority for board assembly, routing, diagnostics and motion remains blocked. [Earlier native evidence](../../SmartBuild_V3/Final_Blockers/Level109Acceptance.txt) |
| 120, Axis Forge | Loaded with six active objectives and none completed. The RAX-28 schematic and mechanical model are unapproved, and all six certification entries are blocked. Native qualification also requires theory, practical, diagnosis and safety evidence. **Motherboard Master stays locked.** |

The staging service exchanges a single-use Game Server code, verifies it with Google for application `477003972291`, and binds the returned player ID to the authenticated Firebase provider identity. It stores the binding and verification time. The OAuth code and access tokens are transient. Replay uses a short-lived server-issued attempt, exact level and evaluator revisions, a reviewed policy and a canonical evidence digest. The Firestore transaction binds the outcome to the account and the Google player, checks the deletion marker, and ensures duplicate requests can produce only one proof and one receipt per attempt. Level 1 is the only resource accepted by the deployed-code path once explicitly configured. [Google verification API](https://developer.android.com/games/services/web/api/rest/v1/applications/verify)

All **seven leaderboard policies are unapproved**. The review includes the formats, directions, proposed bounds, formulas, positive and negative vectors, and prerequisites. No competitive scores were submitted. [Leaderboard policy review](Leaderboard_Policy_Review.md)

## External gates at the time of the previous verification

1. **Staging Authentication.** The approved Game Server link was saved as draft `CgkIw_2b_fANEAIQkgE`. Firebase staging's Authentication page still shows **Get started**. Open **SPARK STAGING → Authentication → Get started → Sign-in method → Play Games** and configure the same Web client. Enter its secret privately in Firebase Auth and put it in the existing staging backend secret store only during separately authorized deployment. Unity now contains the public client ID. [Google setup](https://developer.android.com/games/pgs/console/setup) · [Firebase setup](https://firebase.google.com/docs/auth/unity/play-games)
2. **Production signing.** Verified the public certificates from **Protected with Play → Play Store protection → Manage Play app signing**. The linked Android OAuth SHA-1, `5E96D39DF0FFE65787104B66545FC04057350445`, matches Firebase's existing pair. Neither fingerprint in that pair matches any of the three Play App Signing certificates below. Authorize additive registration for the actual Play signers and keep the current credentials until their role is confirmed. Cloud Android OAuth and Play Games linking use the applicable SHA-1. Firebase should register the corresponding SHA-1 and SHA-256. [Play signing certificate requirements](https://support.google.com/googleplay/android-developer/answer/9842756)
3. **Staging signing.** No SHA-1 or SHA-256 was registered on `com.sarabix.spark.staging` in `project-spark-v13-staging`. Select the separate staging QA keystore and alias, or provide the **public certificate**. Read both fingerprints locally with `keytool -list -v -keystore "<staging-keystore>" -alias "<staging-alias>"` and enter its password only at the terminal prompt. Register each fingerprint on the staging Firebase Android app and link the matching staging package and SHA-1 as a draft Play Games Android credential. [Android credential setup](https://developer.android.com/games/pgs/console/setup)
4. **Staging approval and QA.** The captured native Level 1 circuit has passing offline server evidence. Review the disabled Level 1 replay policy and the seven leaderboard policies separately. Before live QA, configure staging App Check and the dedicated gameplay signing key and public pin, wire the existing **Verify staging circuit** control in the isolated panel, and authorize the staging service deployment and Android build separately. Verify physical sign-in, cancellation, account switching, both OAuth code exchanges, App Check rejection, Level 1 receipt issuance, replay deduplication, expiry, Google unlock acknowledgement and account deletion. [Android QA baseline](../Play_Console/Finalization/Android_QA_Readiness.md)

| Play signing certificate export | SHA-1 | SHA-256 |
| --- | --- | --- |
| Deployment classical | `6E81A7734B929BCFAF2E334429ABC8A1C07EDDA2` | `EDC340F41920BC5833015CDF174725C1F75993DE9F2845907DB76D26CB725A93` |
| Hybrid classical | `7EAC2E2549F10E0CDF7A800101BA1F9675F9FBAE` | `A02074F0006846C187D950218AC8CDE4853F0D7ECA581542CBD487BFE1E3F1F4` |
| Hybrid post-quantum | `2F74118E4F97D182C10642060233294AEB9957AD` | `9020D520760E399C7C10BC341368177CA4E99D22A8AAD227118D1AA03D480D9D` |

The developer closed the original Unity Editor normally. The original MainMenu file retained its exact checksum, and the isolated Editor exited automatically after verification. Official resource IDs and scoring settings were preserved. No Android build, cloud deployment, publication, billing change or staging revision 2 change was performed.
