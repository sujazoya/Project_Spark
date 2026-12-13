using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using Newtonsoft.Json.Linq;
using ProjectSpark.GlobalServices.Identity;

namespace ProjectSpark.GlobalServices.NativeIdentity.EditorTools
{
    public sealed class SparkNativeIdentityWindow : EditorWindow
    {
        const string Package = "com.sarabix.spark";
        const string ReviewedManagerHash = "7ecd2d8a770f7912aaa88bb179513a99a8f1cc95b15e6f76d4dd1241ef4efe97";
        const string NativeRoot = "Assets/ProjectSpark/GlobalServices/Identity/Runtime/";
        static string ReportRoot => Path.GetFullPath(Path.Combine(Application.dataPath,"../Reports/SparkGlobalServices/NativeIdentityV102"));
        [Serializable] public sealed class Check { public string name; public bool passed; }
        [Serializable] public sealed class Audit {
            public string schema="spark.identity.v102", generatedUtc, unity, package, decision, authority="LOCAL_EVIDENCE_ONLY", production="BLOCKED", androidResolution="NOT_VERIFIED", liveAuth="NOT_VERIFIED";
            public bool buildPerformed, sdkInitialized, definesChanged, nativeSaveChanged;
            public bool identityDefine, playGamesDefine, stagingApproved, stagingEnvironment, identityLive, playGamesLive, matchingFirebaseConfig, compilationFailed;
            public int configCount;
            public string managerSha256, providerSha256;
            public Check[] apiChecks;
        }
        [Serializable] class Config { public ProjectInfo project_info; public Client[] client; }
        [Serializable] class ProjectInfo { public string project_id; }
        [Serializable] class Client { public ClientInfo client_info; }
        [Serializable] class ClientInfo { public AndroidInfo android_client_info; }
        [Serializable] class AndroidInfo { public string package_name; }
        Audit audit; Vector2 scroll; string message="Run an identity audit."; GameObject preview;
        [MenuItem("Project Spark/Global Services/Native Identity V10.2")]
        public static void Open() => GetWindow<SparkNativeIdentityWindow>("Native Identity 10.2");
        void OnGUI()
        {
            var style = new GUIStyle(EditorStyles.boldLabel){fontSize=19}; style.normal.textColor=new Color(.25f,.85f,1f);
            EditorGUILayout.LabelField("SPARK ABSOLUTE // NATIVE IDENTITY",style);
            EditorGUILayout.HelpBox("Existing V2 identity manager only. No automatic SDK initialization, activation, save migration or player builds. New account panel permits only explicitly approved Android development staging.",MessageType.Info);
            using(new EditorGUI.DisabledScope(EditorApplication.isCompiling || EditorApplication.isUpdating)) {
                if(GUILayout.Button("Scan native identity + export")) { audit=Scan(); message=Write("IdentityAudit",JsonUtility.ToJson(audit,true)); }
                if(GUILayout.Button("Run native policy self-tests")) Tests();
            }
            using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying)) {
                if(GUILayout.Button("Run offline manager smoke test")) Smoke();
                if(GUILayout.Button("Create temporary account preview")) Preview();
                if(GUILayout.Button("Close temporary preview") && preview) { Destroy(preview); preview=null; }
            }
            if(GUILayout.Button("Open reports")){Directory.CreateDirectory(ReportRoot);EditorUtility.RevealInFinder(ReportRoot);}
            EditorGUILayout.LabelField(message,EditorStyles.wordWrappedLabel);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            if(audit!=null){
                EditorGUILayout.LabelField("Local decision",audit.decision); EditorGUILayout.LabelField("Firebase config matches",audit.matchingFirebaseConfig.ToString());
                EditorGUILayout.LabelField("Config files",audit.configCount.ToString()); EditorGUILayout.LabelField("Identity define",audit.identityDefine.ToString()); EditorGUILayout.LabelField("Play Games define",audit.playGamesDefine.ToString());
                EditorGUILayout.LabelField("Staging approval",audit.stagingApproved.ToString());
                foreach(var c in audit.apiChecks) EditorGUILayout.LabelField(c.name,c.passed?"PASS":"REVIEW");
            }
            EditorGUILayout.EndScrollView();
        }
        static Type FindType(string name) { foreach(var a in AppDomain.CurrentDomain.GetAssemblies()) try { var t=a.GetType(name,false); if(t!=null)return t; } catch(Exception){} return null; }
        static bool Method(Type t,string name,params Type[] args) { if(t==null)return false; foreach(var a in args)if(a==null)return false; try{return t.GetMethod(name,BindingFlags.Public|BindingFlags.Instance|BindingFlags.Static,null,args,null)!=null;}catch(Exception){return false;} }
        static bool Property(Type t,string name) { try{return t!=null && t.GetProperty(name,BindingFlags.Public|BindingFlags.Instance|BindingFlags.Static)!=null;}catch(Exception){return false;} }
        static string Hash(string path){if(!File.Exists(path))return "";using(var s=File.OpenRead(path))using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(s)).Replace("-","").ToLowerInvariant();}
        static string Write(string prefix,string text){Directory.CreateDirectory(ReportRoot);string path=Path.Combine(ReportRoot,prefix+"_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,8)+".json");File.WriteAllText(path,text);return path;}
        static Audit Scan()
        {
            var a=new Audit{generatedUtc=DateTime.UtcNow.ToString("o"),unity=Application.unityVersion,package=PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android),compilationFailed=EditorUtility.scriptCompilationFailed};
            string[] defines=PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android).Split(';');
            a.playGamesDefine=Array.IndexOf(defines,"SPARK_IDENTITY_FIREBASE_PGS")>=0; a.identityDefine=a.playGamesDefine||Array.IndexOf(defines,"SPARK_IDENTITY_FIREBASE")>=0;
            var cfg=Resources.Load<SparkIdentitySettings>("SparkIdentitySettings");var core=Resources.Load<SparkGlobalServicesSettings>("SparkGlobalServicesSettings");
            a.stagingApproved=cfg && cfg.enableStagingAndroid; a.stagingEnvironment=core && core.environment==SparkEnvironment.Staging; a.identityLive=core && core.ModeFor(ServiceId.Identity)==ServiceMode.Live; a.playGamesLive=core && core.ModeFor(ServiceId.PlayGames)==ServiceMode.Live;
            bool match=false; foreach(var path in AssetDatabase.GetAllAssetPaths()) if(path.StartsWith("Assets/",StringComparison.Ordinal)&&path.EndsWith("/google-services.json",StringComparison.OrdinalIgnoreCase)) {
                a.configCount++; try { var json=JsonUtility.FromJson<Config>(File.ReadAllText(path)); if(!cfg||string.IsNullOrWhiteSpace(cfg.expectedFirebaseProject)||cfg.expectedPackage!=a.package||json?.project_info?.project_id!=cfg.expectedFirebaseProject||json.client==null)continue; foreach(var client in json.client) if(client?.client_info?.android_client_info?.package_name==a.package)match=true; } catch(Exception){}
            }
            a.matchingFirebaseConfig=a.configCount==1&&match;
            a.managerSha256=Hash(NativeRoot+"SparkIdentityManager.cs");a.providerSha256=Hash(NativeRoot+"SparkFirebasePlayGamesProvider.cs");
            var checks=new List<Check>(); void C(string n,bool b){checks.Add(new Check{name=n,passed=b});}
            var app=FindType("Firebase.FirebaseApp");var auth=FindType("Firebase.Auth.FirebaseAuth");var user=FindType("Firebase.Auth.FirebaseUser");var cred=FindType("Firebase.Auth.Credential");var pgs=FindType("GooglePlayGames.PlayGamesPlatform");var status=FindType("GooglePlayGames.BasicApi.SignInStatus");
            C("Reviewed native manager fingerprint",a.managerSha256==ReviewedManagerHash);C("Native provider source",a.providerSha256.Length==64);
            C("Firebase dependency check",Method(app,"CheckAndFixDependenciesAsync"));C("Firebase default app",Property(app,"DefaultInstance"));C("Firebase Auth default instance",Property(auth,"DefaultInstance"));C("Current user",Property(auth,"CurrentUser"));
            C("Anonymous sign-in",Method(auth,"SignInAnonymouslyAsync"));C("Credential sign-in",Method(auth,"SignInWithCredentialAsync",cred)||Method(auth,"SignInAndRetrieveDataWithCredentialAsync",cred));C("Link credential",Method(user,"LinkWithCredentialAsync",cred));C("Firebase sign-out",Method(auth,"SignOut"));C("Firebase user identity",Property(user,"UserId")&&Property(user,"IsAnonymous"));
            C("Play Games instance",Property(pgs,"Instance"));C("Play Games authentication",status!=null&&Method(pgs,"ManuallyAuthenticate",typeof(Action<>).MakeGenericType(status)));C("Play Games auth code",Method(pgs,"RequestServerSideAccess",typeof(bool),typeof(Action<string>)));C("Play Games credential",Method(FindType("Firebase.Auth.PlayGamesAuthProvider"),"GetCredential",typeof(string)));C("Platform signed-in check",Method(pgs,"IsAuthenticated"));
            C("Expected Android package",a.package==Package);C("Android target active",EditorUserBuildSettings.activeBuildTarget==BuildTarget.Android);C("Identity settings present",cfg!=null);C("Global service settings present",core!=null);
            a.apiChecks=checks.ToArray(); bool all=true;foreach(var c in checks)all &= c.passed;
            a.decision=a.compilationFailed||a.package!=Package?"BLOCKED_LOCAL_CHECKS":a.identityDefine||a.stagingApproved||!all||!a.matchingFirebaseConfig?"REVIEW_REQUIRED":"EDITOR_IDENTITY_EVIDENCE_ONLY";return a;
        }
        [Serializable] class TestResult {public string schema="spark.identity.tests.v102";public int total,passed;public Check[] checks;public string authority="POLICY_ONLY";}
        void Tests() => RunPolicyTests(null, out message);

        internal static bool RunPolicyTests(string output, out string report)
        {
            var checks=new List<Check>();void C(string n,bool b){checks.Add(new Check{name=n,passed=b});}
            const string stagingPackage=AbsoluteV13.SparkV13RemoteClient.StagingPackage;
            bool G(bool android=true,bool compiled=true,bool approved=true,bool staging=true,bool live=true,string actual=stagingPackage,string expected=stagingPackage,string project="project-spark-v13-staging")=>SparkNativeIdentityPolicy.StagingAllowed(android,compiled,approved,staging,live,actual,expected,project);
            C("Production package blocked", !G(actual:Package,expected:Package));
            C("Production Firebase project blocked", !G(project:"project-spark-e2eec"));
            bool A(IdentityAction x,bool gate=true,bool busy=false,bool ready=true,bool signed=false,bool anon=false,bool platform=true,bool connected=false,bool confirmed=false)=>SparkNativeIdentityPolicy.Allows(x,gate,busy,ready,signed,anon,platform,connected,confirmed);
            C("Matching staging gate",G());C("Editor or release blocked",!G(android:false));C("No adapter blocked",!G(compiled:false));C("No approval blocked",!G(approved:false));C("Production blocked",!G(staging:false));C("Service disabled blocked",!G(live:false));C("Wrong package blocked",!G(actual:"other"));C("Expected package mismatch",!G(expected:"other"));C("Missing project blocked",!G(project:""));
            C("Initialize only once",A(IdentityAction.Initialize,ready:false)&&!A(IdentityAction.Initialize));C("Busy gate",!A(IdentityAction.CreateGuest,busy:true));C("Closed gate",!A(IdentityAction.CreateGuest,gate:false));C("Guest requires provider",!A(IdentityAction.CreateGuest,ready:false));C("Guest no overwrite",A(IdentityAction.CreateGuest)&&!A(IdentityAction.CreateGuest,signed:true));C("Sign-in cannot switch account",!A(IdentityAction.SignIn,signed:true));C("Sign-in requires platform",!A(IdentityAction.SignIn,platform:false));C("Connect requires platform",!A(IdentityAction.ConnectPlatform,platform:false));C("Connect no duplicate",!A(IdentityAction.ConnectPlatform,connected:true));
            C("Link requires confirmation",!A(IdentityAction.LinkGuest,signed:true,anon:true));C("Link anonymous only",A(IdentityAction.LinkGuest,signed:true,anon:true,confirmed:true)&&!A(IdentityAction.LinkGuest,signed:true,confirmed:true));C("Normal sign-out confirmation",!A(IdentityAction.SignOut,signed:true)&&A(IdentityAction.SignOut,signed:true,confirmed:true));C("Guest sign-out confirmation",!A(IdentityAction.ConfirmGuestSignOut,signed:true,anon:true)&&A(IdentityAction.ConfirmGuestSignOut,signed:true,anon:true,confirmed:true));C("Guest not normal sign-out",!A(IdentityAction.SignOut,signed:true,anon:true,confirmed:true));C("Same account required",SparkNativeIdentityPolicy.SameAccount("a","a")&&!SparkNativeIdentityPolicy.SameAccount("a","b")&&!SparkNativeIdentityPolicy.SameAccount("",""));
            C("Deletion requires explicit confirmation and a linked account",
                A(IdentityAction.DeleteStagingAccount,signed:true,confirmed:true) &&
                !A(IdentityAction.DeleteStagingAccount,signed:true) &&
                !A(IdentityAction.DeleteStagingAccount,signed:true,anon:true,confirmed:true));
            C("Deletion respects environment and ownership gates",
                !A(IdentityAction.DeleteStagingAccount,gate:false,signed:true,confirmed:true) &&
                !A(IdentityAction.DeleteStagingAccount,busy:true,signed:true,confirmed:true) &&
                !A(IdentityAction.DeleteStagingAccount,confirmed:true));
            VerifyPlayGamesMap(C);
            VerifyPlayGamesQueue(C);
            int pass=0;foreach(var c in checks)if(c.passed)pass++;
            string json=JsonUtility.ToJson(new TestResult{total=checks.Count,passed=pass,checks=checks.ToArray()},true);
            if (output == null) report=Write("PolicyTests",json);
            else { File.WriteAllText(output,json); report=output; }
            Debug.Log("Spark native identity policy: "+pass+"/"+checks.Count+"; "+report);
            return pass==checks.Count;
        }

        static void VerifyPlayGamesMap(Action<string,bool> check)
        {
            var type = typeof(SparkIdentityManager).Assembly.GetType("ProjectSpark.GlobalServices.Identity.SparkPlayGamesResourceMap");
            var read = type?.GetMethod("TryRead", BindingFlags.Static | BindingFlags.NonPublic);
            var resource = Resources.Load<TextAsset>("SparkPlayGamesResources");
            bool Read(string json) => read != null && (bool)read.Invoke(null,new object[]{json,null});
            if (!resource || !Read(resource.text))
            {
                check("Official Play Games resource map can load",false);
                return;
            }
            var data = JObject.Parse(resource.text);
            check("All 138 eligible achievements and seven leaderboards", ((JObject)data["achievements"]).Count == 138 &&
                ((JObject)data["leaderboards"]).Count == 7 && data["achievements"]["motherboard_master_120"] == null);
            var level = data["achievements"]["level_001"];
            data["achievements"]["level_002"] = level.DeepClone();
            check("Duplicate Google resource ID blocked", !Read(data.ToString()));
            data = JObject.Parse(resource.text);
            ((JObject)data["achievements"]).Remove("level_001");
            check("Missing campaign achievement blocked", !Read(data.ToString()));
            data = JObject.Parse(resource.text);
            ((JObject)data["leaderboards"]).Remove("campaign_verified");
            check("Missing leaderboard blocked", !Read(data.ToString()));
            data = JObject.Parse(resource.text);
            data["appId"] = "100000000000";
            check("Foreign Play Games app resource map blocked", !Read(data.ToString()));
        }

        static void VerifyPlayGamesQueue(Action<string,bool> check)
        {
            var type = typeof(SparkIdentityManager).Assembly.GetType("ProjectSpark.GlobalServices.Identity.SparkPlayGamesPending");
            var uid = "qa-" + Guid.NewGuid().ToString("N");
            const BindingFlags member = BindingFlags.Instance | BindingFlags.NonPublic;
            object Open() => Activator.CreateInstance(type, member, null, new object[]{uid}, null);
            object Call(object queue,string method,params object[] values) => type.GetMethod(method,member).Invoke(queue,values);
            try
            {
                var queue = Open();
                var pending = Call(queue,"Enqueue","test-receipt","local-fixture");
                check("Queue deduplicates identical local receipts", ReferenceEquals(pending,Call(queue,"Enqueue","test-receipt","local-fixture")));
                Call(queue,"Retry",pending,100L);
                queue = Open();
                check("Queue survives process reload with backoff", Call(queue,"Next",109L) == null && Call(queue,"Next",110L) != null);
                pending = Call(queue,"Next",110L);
                Call(queue,"Confirm",pending,"test-resource","test-player");
                queue = Open();
                check("Confirmed achievement is deduplicated across receipt IDs",
                    Call(queue,"Next",1000L) == null &&
                    (bool)Call(queue,"HasConfirmation","another-receipt","test-resource","test-player"));
                check("Confirmation does not carry between platform accounts",
                    !(bool)Call(queue,"HasConfirmation","another-receipt","test-resource","other-player"));
                string pref = "SparkV13.PlayGames.Pending." + PlayerUniverse.UniverseRules.Hash(uid);
                PlayerPrefs.SetString(pref,"damaged-test-value");
                queue = Open();
                bool recovery = (bool)type.GetProperty("NeedsRecovery",member).GetValue(queue);
                Call(queue,"Recover");
                check("Corrupt queue is held and can recover",recovery && PlayerPrefs.HasKey(pref+".recovery") &&
                    !(bool)type.GetProperty("NeedsRecovery",member).GetValue(Open()));
            }
            catch (Exception) { check("Play Games isolated queue verification",false); }
            finally
            {
                type?.GetMethod("ClearForDeletion",BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null,new object[]{uid});
            }
        }
        [Serializable] class SmokeResult {public string schema="spark.identity.smoke.v102",authority="EDITOR_OFFLINE_ONLY";public bool sameManager,validGuest,cloudGuardRejected,cloudReady,guestUnchanged,buildPerformed,sdkInitialized,nativeSaveChanged;}
        async void Smoke()
        {
            if(!EditorApplication.isPlaying)return;
            if(Hash(NativeRoot+"SparkIdentityManager.cs")!=ReviewedManagerHash){message="Native manager source differs from reviewed export; smoke test refused until source review.";return;}
            var m=SparkIdentityManager.GetOrCreate();if(m.Busy||m.CloudReady){message="Existing session busy or cloud-ready; smoke test refused.";return;}
            string before=m.LocalGuestId;var r=new SmokeResult{sameManager=m==SparkIdentityManager.GetOrCreate(),validGuest=SparkIdentityRules.ValidGuest(before)};
            r.cloudGuardRejected=!await m.InitializeCloudAsync();if(!m||!EditorApplication.isPlaying)return;r.cloudReady=m.CloudReady;r.guestUnchanged=before==m.LocalGuestId;
            message=Write("OfflineSmoke",JsonUtility.ToJson(r,true));Debug.Log("Spark identity offline smoke: "+message);Repaint();
        }
        void Preview()
        {
            if(!EditorApplication.isPlaying || preview)return;
            preview=new GameObject("Spark Identity Preview [TEMPORARY]",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));preview.SetActive(false);
            var canvas=preview.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=31000;
            var scaler=preview.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=.5f;
            var card=new GameObject("Account",typeof(RectTransform),typeof(Image),typeof(VerticalLayoutGroup));card.transform.SetParent(preview.transform,false);var rt=(RectTransform)card.transform;rt.anchorMin=new Vector2(.5f,.5f);rt.anchorMax=rt.anchorMin;rt.sizeDelta=new Vector2(540,620);rt.anchoredPosition=Vector2.zero;card.GetComponent<Image>().color=new Color(.035f,.08f,.12f,.98f);
            var layout=card.GetComponent<VerticalLayoutGroup>();layout.padding=new RectOffset(20,20,15,15);layout.spacing=5;layout.childControlHeight=true;layout.childControlWidth=true;layout.childForceExpandHeight=false;
            var panel=card.AddComponent<SparkNativeIdentityPanel>();var so=new SerializedObject(panel);void Set(string n,UnityEngine.Object obj){so.FindProperty(n).objectReferenceValue=obj;}
            Set("status",Label(card.transform,"SPARK ACCOUNT",120));
            Set("initialize",MakeButton(card.transform,"Initialize staging identity"));Set("connect",MakeButton(card.transform,"Connect Play Games"));Set("createGuest",MakeButton(card.transform,"Create cloud guest"));Set("signIn",MakeButton(card.transform,"Sign in"));Set("linkGuest",MakeButton(card.transform,"Link guest"));Set("signOut",MakeButton(card.transform,"Sign out"));
            Set("achievements",MakeButton(card.transform,"View Play Games achievements"));
            Set("leaderboards",MakeButton(card.transform,"View Play Games leaderboards"));
            Set("requestAccountDeletion",MakeButton(card.transform,"Request account and data deletion"));
            Set("deleteStagingAccount",MakeButton(card.transform,"Delete staging account and cloud data"));
            Set("verifiedLocalProgress",MakeButton(card.transform,"View verified local progress"));
            var confirm=new GameObject("Confirmation",typeof(RectTransform),typeof(VerticalLayoutGroup),typeof(LayoutElement));confirm.transform.SetParent(card.transform,false);confirm.GetComponent<LayoutElement>().preferredHeight=150;var cl=confirm.GetComponent<VerticalLayoutGroup>();cl.childControlHeight=true;cl.childForceExpandHeight=false;cl.childControlWidth=true;
            Set("confirmationPanel",confirm);Set("confirmationText",Label(confirm.transform,"",65));Set("confirm",MakeButton(confirm.transform,"Confirm"));Set("cancel",MakeButton(confirm.transform,"Cancel"));so.ApplyModifiedPropertiesWithoutUndo();
            preview.SetActive(true);message=EventSystem.current?"Temporary Play Mode panel created; no scene saved.":"Preview created; no active EventSystem. Buttons locked in Editor; use Close temporary preview.";
        }
        static TMP_Text Label(Transform parent,string text,float height){var g=new GameObject("Label",typeof(RectTransform),typeof(TextMeshProUGUI),typeof(LayoutElement));g.transform.SetParent(parent,false);g.GetComponent<LayoutElement>().preferredHeight=height;var t=g.GetComponent<TextMeshProUGUI>();t.text=text;t.fontSize=17;t.color=new Color(.65f,.9f,1f);t.alignment=TextAlignmentOptions.MidlineLeft;t.raycastTarget=false;return t;}
        static Button MakeButton(Transform parent,string text){var g=new GameObject(text,typeof(RectTransform),typeof(Image),typeof(Button),typeof(LayoutElement));g.transform.SetParent(parent,false);g.GetComponent<LayoutElement>().preferredHeight=38;var image=g.GetComponent<Image>();image.color=new Color(.14f,.32f,.42f);var b=g.GetComponent<Button>();b.targetGraphic=image;var label=Label(g.transform,text,38);var rt=(RectTransform)label.transform;rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;rt.offsetMin=new Vector2(8,0);rt.offsetMax=new Vector2(-8,0);label.alignment=TextAlignmentOptions.Center;return b;}
    }
}
