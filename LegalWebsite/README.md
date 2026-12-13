# SPARK legal website review

Review package for **SPARK: Beyond the Circuit** by **SARABIX Interactive**, Android package `com.sarabix.spark`. The developer confirmed `nuridagames@gmail.com` as the public contact and age 13+ as the declared audience. The contact and audience were supplied by the developer. Mailbox delivery and the saved Play Console audience were outside this verification.

## Local review

Run this from `LegalWebsite` to preview through a local Firebase Hosting emulator under a demo project.

```powershell
firebase.cmd emulators:start --only hosting --project demo-spark-legal
```

Open [Legal and support](http://127.0.0.1:8741/), [Privacy policy](http://127.0.0.1:8741/privacy-policy), [Terms of service](http://127.0.0.1:8741/terms-of-service), [Account deletion](http://127.0.0.1:8741/account-deletion) or [Support](http://127.0.0.1:8741/support).

The emulator serves the branded landing page, the four clean routes, the stylesheet, the logo and `/app-ads.txt`. Internal page links, anchors and the two email actions were checked. Chrome rendered the landing page at desktop and simulated 400-pixel widths, and the mobile navigation opened the account-deletion page. The deletion action was then moved above the contents list and its new location and destination were verified in the served HTML. Chrome did not return a final screenshot of that change. The final local review confirmed that review badges and development labels are gone and that all six content routes return HTTP 200. Requests for `/policy.json`, `/notifications.json`, `/firebase.json` and an unknown route returned HTTP 404. Hosting security headers are declared in `firebase.json`. The local emulator did not return those configured headers, so verify the actual HTTPS responses after approved deployment.

## Evidence and release review

| Area | Implementation evidence and outstanding checks |
| --- | --- |
| Product identity | `ProjectSettings/ProjectSettings.asset` confirms the public product name, SARABIX Interactive and Android package. The developer confirmed the public email and age 13+ during review. Confirm that the inbox is monitored for support and privacy requests before launch. |
| Local progress and Spark AI | `SparkProAcademy.cs` stores learning profiles locally under `Application.persistentDataPath`. The saved `MainMenu.unity` configures `SparkProVoiceInput` with a loopback speech endpoint, rejects insecure LAN use and disables the online explainer. `SparkAndroidVoice.cs` uses Android on-device recognition when available. The microphone flow checks permission. Recheck the final platform configuration, mic permission and text alternative on an approved release candidate. |
| Auth and Play Games | `SparkIdentityManager.cs` requires an explicit staging gate for cloud identity. `SparkFirebasePlayGamesProvider.cs` includes anonymous sign-in, Play Games credentials and linking. `SparkIdentitySettings.asset` has `enableStagingAndroid: 0`. The checked production configuration does not demonstrate a live player account or a deletion workflow. |
| Cloud Save | `SparkCloudVaultV104.cs` requires explicit staging, project and authenticated-user gates and uses a synthetic save collection. `SparkVaultSettings.asset` disables its synthetic staging gate in the exported default. Local progression remains separate. Confirm the deployed schema, account ownership, backup retention and deletion for every collection before enabling public Cloud Save. |
| Analytics and Crashlytics | Firebase dependency XML includes both SDKs. The app service registry does not establish whether the native SDKs collect automatically. Verify the merged release manifest, consent settings, actual traffic and the Analytics retention setting. [Firebase Android data disclosure](https://firebase.google.com/docs/android/play-data-disclosure) |
| AdMob, consent and purchases | `SparkAdSettings.asset`, `SparkAdMobTestHarness.cs`, `SparkV11DeviceLab.cs` and `SparkCommerceV106Probe.cs` expose gated ad, UMP and purchase testing. The inspected settings and defines do not enable production ads or real grants. Confirm SDK initialization and consent behavior before describing any later release as ad-enabled. [Google Mobile Ads disclosures](https://developers.google.com/admob/android/privacy/play-data-disclosure) |
| Push and remote notices | `SparkV13RemoteClient.cs` gates production Android out of the V13 staging client and exposes explicit push opt-in and opt-out. The V11 push path is development-gated. Firebase account linking does not demonstrate production push collection or delivery. |
| Retention and deletion | The developer confirmed a 72-hour retention period after support and deletion requests are closed. The privacy draft also cites Firebase timelines for Auth, Crashlytics and Hosting. The web page opens a deletion request email. If the release allows account creation, verify the monitored mailbox, production cloud and backup retention, and the method for removing each account-linked record. Provide a discoverable in-app initiation path backed by a tested deletion process. [Firebase privacy and security](https://firebase.google.com/support/privacy) · [Google Play account deletion requirements](https://support.google.com/googleplay/android-developer/answer/13327111) |
| Audience and policy review | Use the developer-confirmed 13+ audience. Compare with the final Play Console age groups and local age-of-consent obligations. Verify the privacy and deletion links in the app and Play Console and match the Data safety answers to the actual release. [Google Play User Data policy](https://support.google.com/googleplay/android-developer/answer/10144311) · [Play target audience guidance](https://support.google.com/googleplay/android-developer/answer/9867159) |

## Proposed Hosting deployment

The approved release went live on **December 13, 2026 (IST)**. Firebase CLI reported a release to `hosting[project-spark-legal]` with eight public files. Independent HTTPS requests returned HTTP 200 for the five pages, the seller file and both visual assets. Response hashes matched the local release files. The published privacy policy and terms carry the publication date. The Hosting security headers and the absence of the signed-feed routes were verified. Chrome rendered the public site at a simulated 368-pixel phone width and followed the account-deletion and support links. Both email actions resolve to the developer-confirmed mailbox. [Public verification receipt](Public_Verification.json)

Firebase CLI confirmed `project-spark-legal` is a dedicated Hosting site in `project-spark-e2eec`. The `spark-legal` target maps to that exact site for the production project. The demo mapping is for local preview. [Firebase Hosting multisite targets](https://firebase.google.com/docs/hosting/multisites)

For an approved policy update, record the new effective date in the developer’s time zone. Run from `LegalWebsite`:

```powershell
firebase.cmd deploy --only hosting:spark-legal --project project-spark-e2eec --non-interactive
```

Verify the approved content at [the official domain](https://project-spark-legal.web.app/), the four legal and support routes, and `/app-ads.txt` over public HTTPS. Verify response security headers, media types, email links and that the signed feed paths return 404. The deploy directory contains public HTML, CSS, the project’s logo and the seller file.

## Seller record

The signed-in AdMob account’s **Set up app-ads.txt** dialog displayed the exact seller record below. The same account listed SPARK: Beyond the Circuit with App ID `ca-app-pub-6886582379508972~5988287176`.

```text
google.com, pub-6886582379508972, DIRECT, f08c47fec0942fa0
```

AdMob marked the app as requiring review, and its row did not show a connected store listing. AdMob verification requires the same developer website domain in the store listing and a successful crawler read. [AdMob app-ads.txt setup](https://support.google.com/admob/answer/9363762)
