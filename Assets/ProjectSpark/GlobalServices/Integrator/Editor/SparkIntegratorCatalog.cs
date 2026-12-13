namespace ProjectSpark.GlobalServices.Integrator {
 internal static class SparkIntegratorCatalog {
 internal static readonly string[][] Modules = {
new string[]{"V1","Foundation","Assets/ProjectSpark/GlobalServices/Runtime/SparkGlobalServicesManager.cs","86fec8bb8e03eac7fd4653252e5536c3439d314e68e383a01bc55559d60a4e34","Reports/SparkGlobalServices/FoundationTests.txt","Reports/SparkGlobalServices/ProjectEnvironment.txt"},
new string[]{"V1.5","Platform","Assets/ProjectSpark/GlobalServices/PlatformPreparation/Editor/SparkAndroidPlatformPreparation.cs","2c6cab8bf9f14d68c4514ea581e0c89a24cf2b2049c2a2fd3119b4dc24ecbb49","Reports/SparkGlobalServices/PlatformPreparation/PlatformTests.txt","Reports/SparkGlobalServices/PlatformPreparation/AndroidReadiness.csv"},
new string[]{"V2","Identity","Assets/ProjectSpark/GlobalServices/Identity/Runtime/SparkIdentityManager.cs","2000c89f9d2575941fa41cd8f5ac9724fff2f6d0b53fba086cb28c5dbad419ca","Reports/SparkGlobalServices/Identity/IdentityTests.txt","Reports/SparkGlobalServices/Identity/IdentityAudit.txt"},
new string[]{"V3","Player Universe","Assets/ProjectSpark/GlobalServices/PlayerUniverse/Runtime/SparkUniverseCore.cs","22af629a882e83ce7ad1d3e458435147ae4af267caeed4e91d5b51a991bbba62","Reports/SparkGlobalServices/PlayerUniverse/UniverseTests.txt","Reports/SparkGlobalServices/PlayerUniverse/UniverseEnvironment.txt"},
new string[]{"V3.1","Native progression","Assets/ProjectSpark/GlobalServices/NativeProgression/Runtime/SparkNativeProgressionBridge.cs","000d11e29c37e4e8bd132bbe5a4ebb99798489be86285e8d0adec09cdb46d2e7","Reports/SparkGlobalServices/NativeProgressionV31/NativeProjectionTests.txt","Reports/SparkGlobalServices/NativeProgressionV31/NativeMappingAudit.txt"},
new string[]{"V3.2","Cloud Vault","Assets/ProjectSpark/GlobalServices/CloudVault/Runtime/SparkCloudVault.cs","2fc0df6daa943a26c11625702755d8cc4ecf05186dc9b6def885c8fc696c24f8","Reports/SparkGlobalServices/CloudVaultV32/VaultTests.txt","Reports/SparkGlobalServices/CloudVaultV32/VaultEnvironment.txt"},
new string[]{"V3.3.1","Command Center","Assets/ProjectSpark/GlobalServices/CommandCenter/Runtime/SparkPlayerCommandCenter.cs","c95711ad6b466a8ad53874fef096ccefcc5d2ed251ac124ce3121de8ecebcde3","Reports/SparkGlobalServices/CommandCenterV331/CommandTests.txt","Reports/SparkGlobalServices/CommandCenterV331/CommandEnvironment.txt"},
new string[]{"V4","Guardian","Assets/ProjectSpark/GlobalServices/Guardian/Runtime/SparkGuardianPolicy.cs","d1ea2aac55d4abee39b390756458337172eddb619db8d8e4634fe0f98303e388","Reports/SparkGlobalServices/GuardianV4/GuardianTests.txt","Reports/SparkGlobalServices/GuardianV4/GuardianEnvironment.txt"},
new string[]{"V4.1","Sentinel","Assets/ProjectSpark/GlobalServices/Sentinel/Runtime/SparkSentinelObserver.cs","099cc2d48c59e90bca5aa355c332eb2313a3512ffcbfc31f5acaf588c0775235","Reports/SparkGlobalServices/SentinelV41/SentinelTests.txt","Reports/SparkGlobalServices/SentinelV41/SentinelEnvironment.txt"},
new string[]{"V5","Commerce","Assets/ProjectSpark/GlobalServices/Commerce/Runtime/SparkCommercePolicy.cs","552cfffee3f07a4177f15f604589b4a9388a9dbf758c1a1a99cec6c0c35129ff","Reports/SparkGlobalServices/CommerceV5/CommerceTests.txt","Reports/SparkGlobalServices/CommerceV5/CommerceEnvironment.txt"},
new string[]{"V6","Advertising","Assets/ProjectSpark/GlobalServices/Advertising/Runtime/SparkAdPolicy.cs","4a5552222d502e1c55126170b73962c9bd8fc48009bb00d02b8a41612fb89830","Reports/SparkGlobalServices/AdvertisingV6/AdvertisingTests.txt","Reports/SparkGlobalServices/AdvertisingV6/AdvertisingEnvironment.txt"},
new string[]{"V7","Health","Assets/ProjectSpark/GlobalServices/Health/Runtime/SparkHealthMonitor.cs","a5a76f63e37ef01dcae58582e107e7325baa3e0934975e9f1a413dd91a9abd4e","Reports/SparkGlobalServices/HealthV7/HealthTests.txt","Reports/SparkGlobalServices/HealthV7/HealthEnvironment.txt"},
new string[]{"V8","Live Control","Assets/ProjectSpark/GlobalServices/LiveControl/Runtime/SparkLivePolicy.cs","8eb1720b7578666fa51418a98f1e17e60da3183e89f19d1d3e3e9ecd056e554c","Reports/SparkGlobalServices/LiveV8/LiveTests.txt","Reports/SparkGlobalServices/LiveV8/LiveEnvironment.txt"}
};
 internal static readonly string[][] Sdks = {
new string[]{"Firebase core","Firebase.FirebaseApp","","https://firebase.google.com/docs/unity/setup"},
new string[]{"Firebase Auth","Firebase.Auth.FirebaseAuth","","https://firebase.google.com/docs/unity/setup"},
new string[]{"Firestore","Firebase.Firestore.FirebaseFirestore","","https://firebase.google.com/docs/unity/setup"},
new string[]{"App Check","Firebase.AppCheck.FirebaseAppCheck","","https://firebase.google.com/docs/unity/setup"},
new string[]{"Play Integrity V2","Google.Play.Integrity.StandardIntegrityManagerV2","","https://developer.android.com/google/play/integrity"},
new string[]{"Google Play Games","GooglePlayGames.PlayGamesPlatform","","https://developer.android.com/games/pgs/unity/unity-start"},
new string[]{"Unity IAP 5","UnityEngine.Purchasing.StoreController","com.unity.purchasing","https://docs.unity.com/iap"},
new string[]{"Google Mobile Ads","GoogleMobileAds.Api.MobileAds","com.google.ads.mobile","https://developers.google.com/admob/unity/quick-start"},
new string[]{"UMP consent","GoogleMobileAds.Ump.Api.ConsentInformation","","https://developers.google.com/admob/unity/privacy"},
new string[]{"Firebase Analytics","Firebase.Analytics.FirebaseAnalytics","","https://firebase.google.com/docs/unity/setup"},
new string[]{"Crashlytics","Firebase.Crashlytics.Crashlytics","","https://firebase.google.com/docs/crashlytics/unity/get-started"},
new string[]{"Remote Config","Firebase.RemoteConfig.FirebaseRemoteConfig","","https://firebase.google.com/docs/unity/setup"}
};
 }
}
