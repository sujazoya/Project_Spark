namespace ProjectSpark.GlobalServices.SDKCommander {
 internal static class SparkSdkCommanderCatalog {
 // display, package, DLL name prefix, expected type, guide, artifact
 internal static readonly string[][] Rows = {
 new string[] {"Firebase Core","com.google.firebase.app","Firebase.App","Firebase.FirebaseApp","https://firebase.google.com/docs/unity/setup","Preserve existing"},
 new string[] {"Firebase Auth","com.google.firebase.auth","Firebase.Auth","Firebase.Auth.FirebaseAuth","https://firebase.google.com/docs/unity/setup","Preserve existing"},
 new string[] {"Play Games","com.google.play.games","GooglePlayGames","GooglePlayGames.PlayGamesPlatform","https://github.com/playgameservices/play-games-plugin-for-unity","Preserve existing"},
 new string[] {"Firestore","com.google.firebase.firestore","Firebase.Firestore","Firebase.Firestore.FirebaseFirestore","https://firebase.google.com/docs/unity/setup","FirebaseFirestore.unitypackage"},
 new string[] {"App Check","com.google.firebase.app-check","Firebase.AppCheck","Firebase.AppCheck.FirebaseAppCheck","https://firebase.google.com/docs/unity/setup","FirebaseAppCheck.unitypackage"},
 new string[] {"Play Integrity V2","com.google.play.integrity","Google.Play.Integrity","Google.Play.Integrity.StandardIntegrityManagerV2","https://developer.android.com/google/play/integrity/setup","Official Integrity plugin V2 or later"},
 new string[] {"Unity IAP 5","com.unity.purchasing","Unity.Purchasing","UnityEngine.Purchasing.StoreController","https://docs.unity.com/iap","Approved exact 5.x UPM version"},
 new string[] {"Mobile Ads","com.google.ads.mobile","GoogleMobileAds","GoogleMobileAds.Api.MobileAds","https://developers.google.com/admob/unity/quick-start","Official Google Mobile Ads plugin"},
 new string[] {"UMP","com.google.ads.mobile","GoogleMobileAds","GoogleMobileAds.Ump.Api.ConsentInformation","https://developers.google.com/admob/unity/privacy","Included in compatible Mobile Ads SDK"},
 new string[] {"Analytics","com.google.firebase.analytics","Firebase.Analytics","Firebase.Analytics.FirebaseAnalytics","https://firebase.google.com/docs/unity/setup","FirebaseAnalytics.unitypackage"},
 new string[] {"Crashlytics","com.google.firebase.crashlytics","Firebase.Crashlytics","Firebase.Crashlytics.Crashlytics","https://firebase.google.com/docs/unity/setup","FirebaseCrashlytics.unitypackage"},
 new string[] {"Remote Config","com.google.firebase.remote-config","Firebase.RemoteConfig","Firebase.RemoteConfig.FirebaseRemoteConfig","https://firebase.google.com/docs/unity/setup","FirebaseRemoteConfig.unitypackage"}
 };
 internal static readonly string[] Defines={"SPARK_IDENTITY_FIREBASE_PGS","SPARK_GUARDIAN_SDK","SPARK_COMMERCE_IAP5","SPARK_ADMOB_TEST","SPARK_LIVE_REMOTE_CONFIG"};
 }
}