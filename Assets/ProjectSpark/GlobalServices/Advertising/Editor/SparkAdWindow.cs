using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using TMPro;
namespace ProjectSpark.GlobalServices.Advertising
{
    public sealed class SparkAdWindow:EditorWindow
    {
        const string Root="Assets/ProjectSpark/GlobalServices/Advertising/Generated";
        const string ScenePath=Root+"/SparkAdPreview.unity";
        const string SettingsPath=Root+"/SparkAdSettings.asset";
        static string Reports=>Path.GetFullPath(Path.Combine(Application.dataPath,"../Reports/SparkGlobalServices/AdvertisingV6"));
        TMP_FontAsset font;
        [MenuItem("Project Spark/Global Services/Advertising V6")]
        static void Open()=>GetWindow<SparkAdWindow>("Spark Advertising V6");
        void OnGUI(){EditorGUILayout.LabelField("SPARK // AD NETWORK",EditorStyles.boldLabel);EditorGUILayout.HelpBox("Development only. Production ads and real rewards blocked. Preview sends no network requests.",MessageType.Info);
            font=(TMP_FontAsset)EditorGUILayout.ObjectField("Optional TMP font",font,typeof(TMP_FontAsset),false);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode)){
                if(GUILayout.Button("Create / locate disabled settings"))CreateSettings();
                if(GUILayout.Button("Generate isolated preview scene"))Generate();
                if(GUILayout.Button("Open preview scene")&&AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)!=null&&EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(ScenePath);
            }
            if(GUILayout.Button("Run local ad and consent policy tests"))RunTests();
            if(GUILayout.Button("Export environment audit"))Audit();
            using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying)){if(GUILayout.Button("Export Play Mode preview evidence"))Evidence();}
            if(GUILayout.Button("Open reports folder")){Directory.CreateDirectory(Reports);EditorUtility.RevealInFinder(Reports);}}
        static void EnsureFolder(){if(!AssetDatabase.IsValidFolder(Root)){AssetDatabase.CreateFolder("Assets/ProjectSpark/GlobalServices/Advertising","Generated");}}
        static void CreateSettings(){EnsureFolder();var s=AssetDatabase.LoadAssetAtPath<SparkAdSettings>(SettingsPath);if(s==null){s=CreateInstance<SparkAdSettings>();AssetDatabase.CreateAsset(s,SettingsPath);AssetDatabase.SaveAssets();}Selection.activeObject=s;}
        void Generate(){EnsureFolder();if(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)!=null){Debug.Log("Preview already exists; use Open preview scene. No overwrite.");return;}if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);var go=new GameObject("SparkAdPreview");go.AddComponent<SparkAdPreview>().font=font;
            var e=new GameObject("Preview EventSystem",typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            e.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            e.AddComponent<StandaloneInputModule>();
#endif
            EditorSceneManager.SaveScene(scene,ScenePath);Debug.Log("Advertising preview generated; build settings unchanged.");}
        static void Write(string file,string value){Directory.CreateDirectory(Reports);File.WriteAllText(Path.Combine(Reports,file),value);Debug.Log("Advertising report: "+file);}
        static bool TypePresent(string name){foreach(var a in AppDomain.CurrentDomain.GetAssemblies())if(a.GetType(name,false)!=null)return true;return false;}
        static void Audit(){var s=AssetDatabase.LoadAssetAtPath<SparkAdSettings>(SettingsPath);Write("AdvertisingEnvironment.txt",$"Unity={Application.unityVersion}\nPackage={PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android)}\nMobileAds={TypePresent("GoogleMobileAds.Api.MobileAds")}\nUMP={TypePresent("GoogleMobileAds.Ump.Api.ConsentInformation")}\nSettings={s!=null}\nDeviceTestEnabled={s!=null&&s.allowDeviceTestAds}\nPreview={AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)!=null}\nRealAds=BLOCKED\nRealRewards=BLOCKED\nNativeBindings=NOT_IMPLEMENTED\nSSVLive=NOT_VERIFIED\n");}
        static void Evidence(){var p=UnityEngine.Object.FindFirstObjectByType<SparkAdPreview>();Write("AdvertisingPlayModeEvidence.txt",p==null?"Preview=NOT_FOUND\n":$"Built={p.Built}\nAttempts={p.SimulatedAttempts}\nLastDecision={p.LastDecision}\nRealAds=BLOCKED\nRealRewards=BLOCKED\n");}
        static SparkAdInput Good()=>new SparkAdInput{enabled=true,consent=true,audienceApproved=true,online=true,entitlementKnown=true,optIn=true,bannerSpaceReserved=true,context=SparkAdContext.LevelComplete,format=SparkAdFormat.Interstitial};
        static void RunTests(){int pass=0,fail=0;var b=new StringBuilder();void T(string n,Func<bool> check){bool ok=false;try{ok=check();}catch(Exception ex){b.AppendLine(ex.GetType().Name);}if(ok)pass++;else fail++;b.AppendLine((ok?"PASS ":"FAIL ")+n);}
            bool Reject(Action<SparkAdInput> edit,SparkAdDecision expected){var x=Good();edit(x);return new SparkAdSession().Evaluate(x,0)==expected;}
            T("valid natural break",()=>new SparkAdSession().Evaluate(Good(),0)==SparkAdDecision.Eligible);
            T("disabled",()=>Reject(x=>x.enabled=false,SparkAdDecision.Disabled));T("audience",()=>Reject(x=>x.audienceApproved=false,SparkAdDecision.Audience));T("consent",()=>Reject(x=>x.consent=false,SparkAdDecision.Consent));T("offline",()=>Reject(x=>x.online=false,SparkAdDecision.Offline));T("busy",()=>Reject(x=>x.busy=true,SparkAdDecision.Busy));
            foreach(var c in new[]{SparkAdContext.Unknown,SparkAdContext.Construction,SparkAdContext.Measurement,SparkAdContext.Teaching,SparkAdContext.RobotMotion,SparkAdContext.Warning})T("protect "+c,()=>Reject(x=>x.context=c,SparkAdDecision.UnsafeContext));
            T("unknown entitlement",()=>Reject(x=>x.entitlementKnown=false,SparkAdDecision.EntitlementUnknown));T("ad free",()=>Reject(x=>x.adFree=true,SparkAdDecision.AdFree));T("reward requires opt in",()=>Reject(x=>{x.format=SparkAdFormat.Rewarded;x.optIn=false;},SparkAdDecision.OptIn));T("app open blocked",()=>Reject(x=>x.format=SparkAdFormat.AppOpen,SparkAdDecision.Unsupported));T("interstitial not menu",()=>Reject(x=>x.context=SparkAdContext.Menu,SparkAdDecision.UnsafeContext));T("banner needs space",()=>Reject(x=>{x.format=SparkAdFormat.Banner;x.context=SparkAdContext.Menu;x.bannerSpaceReserved=false;},SparkAdDecision.UnsafeContext));T("banner only menu",()=>Reject(x=>x.format=SparkAdFormat.Banner,SparkAdDecision.UnsafeContext));
            T("reservation busy",()=>{var s=new SparkAdSession();return s.TryReserve(Good(),0)&&s.Evaluate(Good(),200)==SparkAdDecision.Busy;});T("cooldown boundary",()=>{var s=new SparkAdSession();s.TryReserve(Good(),0);s.Finish();return s.Evaluate(Good(),179)==SparkAdDecision.Cooldown&&s.Evaluate(Good(),180)==SparkAdDecision.Eligible;});T("interstitial cap",()=>{var s=new SparkAdSession();for(int i=0;i<3;i++){if(!s.TryReserve(Good(),i*180))return false;s.Finish();}return s.Evaluate(Good(),900)==SparkAdDecision.Cap;});T("reward cap",()=>{var s=new SparkAdSession();var x=Good();x.format=SparkAdFormat.Rewarded;for(int i=0;i<5;i++){if(!s.TryReserve(x,i*30))return false;s.Finish();}return s.Evaluate(x,900)==SparkAdDecision.Cap;});T("invalid time and production gates",()=>new SparkAdSession().Evaluate(Good(),double.NaN)==SparkAdDecision.Invalid&&!SparkAdSession.RealAdsAllowed&&!SparkAdSession.RealRewardsAllowed);
            T("rewarded interstitial requires completion",()=>Reject(x=>{x.format=SparkAdFormat.RewardedInterstitial;x.context=SparkAdContext.Menu;},SparkAdDecision.UnsafeContext));
            T("rewarded interstitial requires opt in",()=>Reject(x=>{x.format=SparkAdFormat.RewardedInterstitial;x.optIn=false;},SparkAdDecision.OptIn));
            T("rewarded formats share cooldown",()=>{
                var session=new SparkAdSession();
                var request=Good();request.format=SparkAdFormat.RewardedInterstitial;
                if(!session.TryReserve(request,0))return false;
                session.Finish();request.format=SparkAdFormat.Rewarded;
                return session.Evaluate(request,29)==SparkAdDecision.Cooldown && session.Evaluate(request,30)==SparkAdDecision.Eligible;
            });
            T("age and UMP decision required for samples",()=>{
                var ready=SparkPrivacyConsent.Phase.Ready;
                return SparkPrivacyConsent.AllowsSampleRequests(true,ready,true) &&
                    !SparkPrivacyConsent.AllowsSampleRequests(false,ready,true) &&
                    !SparkPrivacyConsent.AllowsSampleRequests(true,ready,false);
            });
            T("in-flight, restricted, and failed consent cannot request samples",()=>{
                foreach(SparkPrivacyConsent.Phase phase in Enum.GetValues(typeof(SparkPrivacyConsent.Phase)))
                    if(phase!=SparkPrivacyConsent.Phase.Ready && SparkPrivacyConsent.AllowsSampleRequests(true,phase,true))return false;
                return true;
            });
            b.AppendLine($"TOTAL {pass} passed, {fail} failed");Write("AdvertisingTests.txt",b.ToString());}
    }
}
