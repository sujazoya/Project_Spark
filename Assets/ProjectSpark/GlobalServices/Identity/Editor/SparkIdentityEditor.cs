using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
namespace ProjectSpark.GlobalServices.Identity.EditorTools
{
    public sealed class SparkIdentityEditor : EditorWindow
    {
        private const string Root = "Assets/ProjectSpark/GlobalServices";
        private const string PathToSettings = Root + "/Resources/SparkIdentitySettings.asset";
        private const string CorePath = Root + "/Resources/SparkGlobalServicesSettings.asset";
        internal const string FirebaseSymbol = "SPARK_IDENTITY_FIREBASE";
        internal const string PlayGamesSymbol = "SPARK_IDENTITY_PLAY_GAMES";
        private const string LegacySymbol = "SPARK_IDENTITY_FIREBASE_PGS";
        private SparkIdentitySettings settings;
        private static string ReportRoot => Path.GetFullPath(Path.Combine(Application.dataPath,"../Reports/SparkGlobalServices/Identity"));
        [MenuItem("Project Spark/Global Services/Identity Control Center")]
        public static void Open() => GetWindow<SparkIdentityEditor>("Spark Identity");
        private void OnEnable() { settings = AssetDatabase.LoadAssetAtPath<SparkIdentitySettings>(PathToSettings); }
        private void OnInspectorUpdate() { if (EditorApplication.isPlaying) Repaint(); }
        internal static Type FindType(string fullName)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = assembly.GetType(fullName, false);
                if (type != null) return type;
            }
            return null;
        }
        internal static bool FirebasePresent => FindType("Firebase.Auth.FirebaseAuth") != null;
        internal static bool PlayGamesPresent => FindType("GooglePlayGames.PlayGamesPlatform") != null;
        internal static bool PlayGamesBridgePresent => FindType("Firebase.Auth.PlayGamesAuthProvider")?.GetMethod("GetCredential", new[] { typeof(string) }) != null;
        internal static bool PlayGamesConfigured
        {
            get
            {
                var type = FindType("GooglePlayGames.PlayGamesSettings");
                if (type == null) return false;
                var asset = Resources.Load("PlayGamesSettings", type);
                if (!asset) return false;
                var serialized = new SerializedObject(asset);
                return !string.IsNullOrWhiteSpace(serialized.FindProperty("mAppId")?.stringValue) &&
                    !string.IsNullOrWhiteSpace(serialized.FindProperty("mWebClientId")?.stringValue);
            }
        }
        private static string Package => PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
        internal static bool HasSymbol(string symbol) => Array.IndexOf(PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android).Split(';'), symbol) >= 0;
        private static bool FirebaseAdapter => HasSymbol(FirebaseSymbol) || HasSymbol(LegacySymbol);
        private static bool PlayGamesAdapter => HasSymbol(PlayGamesSymbol) || HasSymbol(LegacySymbol);
        private static bool ConfigMatches(SparkIdentitySettings cfg)
        {
            if (cfg == null || string.IsNullOrWhiteSpace(cfg.expectedFirebaseProject)) return false;
            int count=0; bool match=false;
            foreach (var asset in AssetDatabase.GetAllAssetPaths()) if (asset.StartsWith("Assets/",StringComparison.Ordinal) && asset.EndsWith("/google-services.json",StringComparison.OrdinalIgnoreCase)) {
                count++;
                try { var json = JsonUtility.FromJson<GoogleConfig>(File.ReadAllText(asset)); if (json?.project_info?.project_id != cfg.expectedFirebaseProject || json.client == null) continue; foreach (var c in json.client) if (c?.client_info?.android_client_info?.package_name == Package) match=true; } catch { }
            }
            return count==1 && match;
        }
        [Serializable] private class GoogleConfig { public ProjectInfo project_info; public Client[] client; }
        [Serializable] private class ProjectInfo { public string project_id; }
        [Serializable] private class Client { public ClientInfo client_info; }
        [Serializable] private class ClientInfo { public AndroidInfo android_client_info; }
        [Serializable] private class AndroidInfo { public string package_name; }
        private static SparkIdentitySettings CreateSettings()
        {
            var existing=AssetDatabase.LoadAssetAtPath<SparkIdentitySettings>(PathToSettings); if(existing) return existing;
            if(!AssetDatabase.IsValidFolder(Root+"/Resources")) AssetDatabase.CreateFolder(Root,"Resources");
            var asset=CreateInstance<SparkIdentitySettings>(); AssetDatabase.CreateAsset(asset,PathToSettings); AssetDatabase.SaveAssets(); return asset;
        }
        private void OnGUI()
        {
            var title = new GUIStyle(EditorStyles.boldLabel) { fontSize=20, normal={textColor=new Color(.32f,.85f,1f)} };
            EditorGUILayout.LabelField("SPARK // IDENTITY V2",title);
            EditorGUILayout.HelpBox("Staging only. No player builds, production enablement or native progression migration. The V1 Editor sandbox remains separate.",MessageType.Info);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode)) {
                if(GUILayout.Button("Create / locate identity settings")) settings=CreateSettings();
                if(settings) {
                    var so=new SerializedObject(settings); so.Update(); EditorGUILayout.PropertyField(so.FindProperty("expectedPackage")); EditorGUILayout.PropertyField(so.FindProperty("expectedFirebaseProject")); so.ApplyModifiedProperties();
                    EditorGUILayout.LabelField("Staging permission",settings.enableStagingAndroid ? "Enabled" : "Disabled");
                    EditorGUILayout.LabelField("Firebase Authentication SDK", FirebasePresent ? "Detected" : "Missing");
                    EditorGUILayout.LabelField("Play Games SDK", PlayGamesPresent ? "Detected" : "Missing");
                    EditorGUILayout.LabelField("Firebase credential bridge", PlayGamesBridgePresent ? "Detected" : "Missing");
                    EditorGUILayout.LabelField("Play Games Android setup", PlayGamesConfigured ? "Local configuration present" : "Configuration required");
                    EditorGUILayout.LabelField("Firebase config matches", ConfigMatches(settings).ToString());
                    EditorGUILayout.LabelField("Android adapter defines", $"Firebase: {FirebaseAdapter}  Play Games: {PlayGamesAdapter}");
                    if(GUILayout.Button("Run read-only identity audit")) Audit(settings);
                    if(GUILayout.Button("Run policy self-tests")) Tests();
                    if(GUILayout.Button("Approve staging identity configuration")) Approve();
                    if(GUILayout.Button("Disable staging identity")) Disable();
                }
                if(GUILayout.Button("Open reports folder")){Directory.CreateDirectory(ReportRoot);EditorUtility.RevealInFinder(ReportRoot);}
            }
            using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying)) {
                if(GUILayout.Button("Start isolated offline guest")) SparkIdentityManager.GetOrCreate();
                var m=SparkIdentityManager.Instance;
                if(m) {EditorGUILayout.LabelField("Local guest valid",SparkIdentityRules.ValidGuest(m.LocalGuestId).ToString());EditorGUILayout.LabelField("Cloud ready",m.CloudReady.ToString());EditorGUILayout.LabelField("Status",m.Status,EditorStyles.wordWrappedLabel);if(GUILayout.Button("Test cloud guard (must reject in Editor)")) _ = m.InitializeCloudAsync();}
            }
        }
        private void Approve()
        {
            var core=AssetDatabase.LoadAssetAtPath<SparkGlobalServicesSettings>(CorePath);
            if(!settings || !core || !FirebasePresent || !FirebaseAdapter || !ConfigMatches(settings) || EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android || !SparkIdentityRules.CanUseCloud(true,true,true,settings.expectedPackage,Package,settings.expectedFirebaseProject)) { EditorUtility.DisplayDialog("Blocked","Requires Android, V1 settings, a matching Firebase config, and the Firebase Authentication adapter.","OK"); return; }
            if(core.environment!=SparkEnvironment.Staging || core.ModeFor(ServiceId.Identity)!=ServiceMode.Live) { EditorUtility.DisplayDialog("Blocked","In the V1 settings asset Inspector, explicitly set environment Staging and Identity to Live.","OK");return; }
            bool playGames = core.ModeFor(ServiceId.PlayGames) == ServiceMode.Live;
            if (playGames && (!PlayGamesPresent || !PlayGamesBridgePresent || !PlayGamesAdapter || !PlayGamesConfigured))
            { EditorUtility.DisplayDialog("Blocked", "Play Games staging requires its SDK, Firebase credential bridge, Android adapter and local Android setup.", "OK"); return; }
            var review = "Confirm the designated staging Firebase project, test accounts and privacy review.";
            if (playGames) review += "\nConfirm Android setup, the Play Games server OAuth credential and its Firebase provider configuration.";
            if(!EditorUtility.DisplayDialog("Approve staging only",review,"Approve","Cancel"))return;
            Undo.RecordObject(settings,"Approve staging identity"); settings.enableStagingAndroid=true; EditorUtility.SetDirty(settings); AssetDatabase.SaveAssetIfDirty(settings);
        }
        private void Disable()
        {
            if(settings){Undo.RecordObject(settings,"Disable staging identity");settings.enableStagingAndroid=false;EditorUtility.SetDirty(settings);AssetDatabase.SaveAssetIfDirty(settings);}
        }
        internal static void Audit(SparkIdentitySettings cfg)
        {
            Directory.CreateDirectory(ReportRoot); var s=new StringBuilder();
            s.AppendLine("Unity="+Application.unityVersion); s.AppendLine("AndroidPackage="+Package); s.AppendLine("ExpectedPackageMatches="+(cfg!=null && cfg.expectedPackage==Package));
            s.AppendLine("FirebaseConfigMatches="+ConfigMatches(cfg)); s.AppendLine("FirebaseAuthType="+FirebasePresent); s.AppendLine("PlayGamesType="+PlayGamesPresent); s.AppendLine("PlayGamesCredentialType="+PlayGamesBridgePresent); s.AppendLine("FirebaseAdapter="+FirebaseAdapter); s.AppendLine("PlayGamesAdapter="+PlayGamesAdapter); s.AppendLine("StagingEnabled="+(cfg!=null && cfg.enableStagingAndroid));
            s.AppendLine("PlayGamesLocalSetup="+PlayGamesConfigured);
            s.AppendLine("Presence only; no OAuth, live network, signature or device verification. No secrets or account IDs exported.");
            File.WriteAllText(Path.Combine(ReportRoot,"IdentityAudit.txt"),s.ToString()); Debug.Log("Spark identity audit written.");
        }
        internal static void Tests()
        {
            int total=0,passed=0;var s=new StringBuilder();
            void Check(string name,bool result){total++;if(result)passed++;s.AppendLine((result?"PASS ":"FAIL ")+name);}
            const string p="com.sarabix.spark.staging", project="project-spark-v13-staging";
            Check("Disabled blocks cloud",!SparkIdentityRules.CanUseCloud(false,true,true,p,p,project));
            Check("Editor or release blocks cloud",!SparkIdentityRules.CanUseCloud(true,false,true,p,p,project));
            Check("Non-staging blocks cloud",!SparkIdentityRules.CanUseCloud(true,true,false,p,p,project));
            Check("Package mismatch blocks cloud",!SparkIdentityRules.CanUseCloud(true,true,true,p,"com.example.other",project));
            Check("Template package blocked",!SparkIdentityRules.CanUseCloud(true,true,true,"com.UnityTechnologies.template","com.UnityTechnologies.template",project));
            Check("Missing Firebase project blocked",!SparkIdentityRules.CanUseCloud(true,true,true,p,p,""));
            Check("Wrong Firebase project blocked",!SparkIdentityRules.CanUseCloud(true,true,true,p,p,"stage"));
            Check("Only approved staging rules allowed",SparkIdentityRules.CanUseCloud(true,true,true,p,p,project));
            Check("Active cloud account blocks sign-in",!SparkIdentityRules.CanSignIn("uid"));
            Check("Empty cloud account allows explicit sign-in",SparkIdentityRules.CanSignIn(""));
            Check("Only anonymous cloud account links",SparkIdentityRules.CanLink("uid",true)&&!SparkIdentityRules.CanLink("uid",false)&&!SparkIdentityRules.CanLink("",true));
            Check("Link requires same UID",SparkIdentityRules.SameAccount("a","a")&&!SparkIdentityRules.SameAccount("a","b")&&!SparkIdentityRules.SameAccount("",""));
            Check("Local ID format validated",SparkIdentityRules.ValidGuest("local-"+Guid.NewGuid().ToString("N"))&&!SparkIdentityRules.ValidGuest("local-bad")&&!SparkIdentityRules.ValidGuest("cloud-123"));
            s.AppendLine($"{passed}/{total} passed. Policy tests only; no live auth.");Directory.CreateDirectory(ReportRoot);File.WriteAllText(Path.Combine(ReportRoot,"IdentityTests.txt"),s.ToString());if(passed!=total)Debug.LogError(s.ToString());else Debug.Log(s.ToString());
        }
    }
}
