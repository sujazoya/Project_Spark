# SPARK: Beyond the Circuit — Google Play Data safety

14 December 2026, IST · `com.sarabix.spark` · **Saved as draft**

Reviewed all five sections in Play Console. The Store Listing preview showed the answers below. **Save as draft** completed, and the declaration remained under **App content → Need attention → Data safety → Edit**. Play Console's release overview showed zero releases and no latest app bundles. This is a source-based draft for the intended production configuration. [Data safety draft](https://play.google.com/console/u/0/developers/8286608157037869651/app/4973696870032942093/app-content/data-privacy-security?source=dashboard) · [Release inventory](https://play.google.com/console/u/0/developers/8286608157037869651/app/4973696870032942093/releases/overview)

## Saved answers

| Section or field | Saved selection | Evidence |
| --- | --- | --- |
| Overview | Reviewed and continued | Confirmed the SPARK app and production package. Draft covers production only. |
| Does the app collect or share required data types? | Yes | Production calls UMP on launch. The Play Games SDK has a native startup provider and documents automatic diagnostics. |
| Is all collected data encrypted in transit? | Yes, based on identified production flows | UMP 4.0.0 posts to Google's HTTPS consent endpoint. Play Games documents HTTPS. The Android voice path in the saved scene uses the on-device recognizer. Final artifact transport still requires review. |
| Account creation and external login | App does not allow users to create an account. External accounts cannot log into SPARK. | Firebase identity requires the approved staging development package, project, and live mode. Current Identity and Play Games service modes are Mock. The Google Play Games platform may initialize independently of these SPARK account controls. |
| Data deletion requests | Yes. Public deletion request URL entered. | The Android privacy menu opens the verified email request page. The developer advertises a manual process for data it holds. Accounts, cloud saves and automated deletion are outside the current production scope. [Account deletion](https://project-spark-legal.web.app/account-deletion) |
| Independent security review and UPI | No badges selected | No evidence was supplied for either badge. |
| Data types and handling | Three categories below | The preview showed all three under collection and Diagnostics under sharing. |

| Data type | Collected | Shared | Handling and purpose |
| --- | --- | --- | --- |
| Approximate location | Yes | Unchecked | Required, no ephemeral exemption claimed. Fraud prevention, security and compliance. Google's consent service uses regional context to decide which privacy message applies. The audited request has no GPS coordinates. [Google regional consent behavior](https://support.google.com/admob/answer/10114020?hl=en) |
| Other info | Yes | Unchecked | Required, no ephemeral exemption claimed. Fraud prevention, security and compliance. `SparkPrivacyConsent` stores a local adult flag and supplies `TagForUnderAgeOfConsent` on refresh. UMP serializes that flag, device context and stored consent fields. Changing the age option does not stop the refresh. |
| Diagnostics | Yes | Yes | Required, no ephemeral exemption claimed. Analytics for collection and sharing. The Google Play Games 22.1.0 AAR contains `PlayGamesInitProvider` and the project manifest includes the game ID. Google describes automatic SDK diagnostics for its own stability and product improvement. This selection does not rely on Firebase Crashlytics uploads. [Play Games SDK disclosures](https://developer.android.com/games/pgs/data-collection) |

UMP location and age information were treated in the draft as collection for the configured consent service. Confirm Google's processing role and retention before submission. The draft takes no exemption based on a claim that Google discards this data immediately. [Google Play collection and sharing rules](https://support.google.com/googleplay/android-developer/answer/10787469)

## Production and staging

| Area | Current configuration and evidence |
| --- | --- |
| Guest profile, checkpoints and progression | Local under `SparkGlobalServicesSettings`. No production cloud synchronization, official achievement unlocks or score submissions were enabled. Play Games resources and the Android startup provider are present. Live platform profile or identifier exchange still requires device verification. |
| Firebase Auth, Cloud Save, Firebase App Check and account deletion | `SparkIdentitySettings` has staging approval off. Exact staging package, Firebase app and service-mode guards govern the native account path. Staging has separate evaluation and ownership controls. Public production account creation and automated deletion are disabled. |
| Firebase Analytics, Crashlytics and Android SDK startup | `SparkPrivacy.androidlib/AndroidManifest.xml` disables Firebase Analytics, its ad ID collection and Crashlytics collection. Telemetry opt-in code is staging-only. Native Firebase libraries and transitive Firebase Installations remain in the Gradle template. Verify whether any installation ID, app interaction or diagnostic transport starts despite the product switches. `UnityConnectSettings.asset` disables Unity cloud diagnostic reporting and Analytics. Verify engine startup reporting on the final artifact. [Firebase Android SDK disclosures](https://firebase.google.com/docs/android/play-data-disclosure) |
| AdMob, notifications and billing | UMP refresh runs in production. Production ad requests fail the package and development guards. The manifest delays Google Mobile Ads measurement. Separate development labs use sample ads, and their FCM and Play Billing operations are guarded. Push registration and paid purchases are unavailable in the production source. Final merged permission and provider checks must cover `AD_ID`, `POST_NOTIFICATIONS`, Billing and network access. [Google Mobile Ads SDK disclosures](https://developers.google.com/admob/unity/privacy/play-data-disclosure) |
| Microphone, speech and support | `SparkAndroidVoiceManifest` adds `RECORD_AUDIO` for user-initiated listening. MainMenu uses Android on-device recognition and disables the online explainer. The desktop recognizer uses loopback. No production audio or transcript upload was identified. Support and deletion open external website or email routes. Email contact, message and attachments are handled separately from in-game collection. |

No data type was added for precise location, microphone recordings, payment history, FCM tokens, cloud checkpoints or account profiles based only on a permission, dependency or staging feature. Device or other IDs, account IDs, app interactions and other SDK startup data remain open where this review could not verify the final production behavior.

## Public policies and developer review

- All four official pages returned HTTPS 200. The terms and deletion page agree that public SPARK account creation is unavailable. The policy describes local progress, opt-in microphone use, disabled online AI, and the 72-hour support and deletion request retention rule after closure. The deletion page provides a working `mailto:` link and distinguishes the developer's data from independently managed Google records. [Privacy policy](https://project-spark-legal.web.app/privacy-policy) · [Account deletion](https://project-spark-legal.web.app/account-deletion) · [Terms](https://project-spark-legal.web.app/terms-of-service) · [Support](https://project-spark-legal.web.app/support)
- The privacy policy discusses consent mainly alongside future advertising and does not explicitly describe the current startup UMP refresh, age-band transfer, regional consent lookup or automatic Play Games SDK diagnostics. Review these disclosures and approve any policy edits separately. Confirm that support staff can honor the advertised deletion and retention process for data the developer holds.
- Before submitting, inspect the final signed, production-equivalent artifact's merged manifest and cold-start traffic on a clean install, with Play Games profiles present and absent. Confirm UMP device and region data, Firebase installation identifiers, any automatic Google or Unity telemetry, whether the platform offers sign-in or profile creation, and whether speech remains on-device. Validate that the deletion route is accessible from the built app. Where verified flows differ, update the draft and the privacy policy.
- In **Play Console → App content → Data safety → Edit**, review **Data collection and security**, **Data types**, **Data usage and handling**, and **Preview** against that evidence. Only the developer should approve moving the reviewed declaration out of draft and sending it for review. No declaration submission, Android build, cloud deployment or website edit took place.

## Approved privacy policy wording prepared locally

The developer approved the following two insertions, applied locally under **Google services and optional features** on 14 December 2026. The consent wording matches the draft’s approximate location and other info categories. The Play Games wording matches the draft’s diagnostics collection and sharing disclosure.

**AdMob and consent.** Insert after “In-game ads are currently disabled.”

> When SPARK starts on Android, it refreshes your advertising privacy choices through Google’s User Messaging Platform. This check runs while ads are disabled. SPARK sends Google an age-group flag based on the age setting stored on your device. Google uses that flag and regional information to determine which privacy rules and choices apply.

**Firebase Authentication and Google Play Games.** Insert before “Google manages your Google Account and Play Games settings.”

> On Android, the Google Play Games SDK automatically collects diagnostics to help Google keep the SDK stable and improve it.

These insertions reflect the current Android startup code and Google's published SDK behavior. Signed-device verification and final declaration reconciliation remain pending. The revised policy is local and awaits deployment authorization. The published policy and Play Console draft retain their previous contents. [Local privacy policy](../../../LegalWebsite/public/privacy-policy.html) · [Live privacy policy](https://project-spark-legal.web.app/privacy-policy) · [Google UMP setup](https://developers.google.com/admob/unity/privacy) · [Google regional consent behavior](https://support.google.com/admob/answer/10114020?hl=en) · [Play Games SDK disclosures](https://developer.android.com/games/pgs/data-collection) · [Android QA checklist](Finalization/Android_QA_Readiness.md)
