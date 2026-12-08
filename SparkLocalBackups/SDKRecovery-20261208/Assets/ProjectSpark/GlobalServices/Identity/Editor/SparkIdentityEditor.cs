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
        private const string Symbol = "SPARK_IDENTITY_FIREBASE_PGS";
        private SparkIdentitySettings settings;
        private static string ReportRoot => Path.GetFullPath(Path.Combine(Application.dataPath,"../Reports/SparkGlobalServices/Identity"));
        [MenuItem("Project Spark/Global Services/Identity Control Center")]
        public static void Open() => GetWindow<SparkIdentityEditor>("Spark Identity");
        private void OnEnable() { settings = AssetDatabase.LoadAssetAtPath<SparkIdentitySettings>(PathToSettings); }
        private void OnInspectorUpdate() { if (EditorApplication.isPlaying) Repaint(); }
        private static bool HasType(string fullName) { foreach(var asm in AppDomain.CurrentDomain.GetAssemblies()) if (asm.GetType(fullName,false) != null) return true; return false; }
        private static bool SdkPresent() => HasType("Firebase.Auth.FirebaseAuth") && HasType("Firebase.Auth.PlayGamesAuthProvider") && HasType("GooglePlayGames.PlayGamesPlatform");
        private static string Package => PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
        private static bool HasSymbol() => Array.IndexOf(PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android).Split(';'), Symbol)>=0;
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
                    EditorGUILayout.LabelField("SDK types detected",SdkPresent().ToString()); EditorGUILayout.LabelField("Adapter define enabled",HasSymbol().ToString());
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
            if(!settings || !core || !SdkPresent() || !ConfigMatches(settings) || EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android || !SparkIdentityRules.CanUseCloud(true,true,true,settings.expectedPackage,Package,settings.expectedFirebaseProject)) { EditorUtility.DisplayDialog("Blocked","Requires V1 settings, Android active, permanent matching package, one matching Firebase config, and imported SDK types.","OK"); return; }
            if(core.environment!=SparkEnvironment.Staging || core.ModeFor(ServiceId.Identity)!=ServiceMode.Live || core.ModeFor(ServiceId.PlayGames)!=ServiceMode.Live) { EditorUtility.DisplayDialog("Blocked","In the V1 settings asset Inspector, explicitly set environment Staging and Identity + PlayGames to Live. Keep all other services Disabled. This tool does not alter V1 configuration.","OK");return; }
            if(!EditorUtility.DisplayDialog("Approve staging only","Confirm Play Games OAuth setup, staging Firebase project, test accounts and privacy review. This only enables the adapter source and staging settings, not a build. SDKs may initialize independently.","Approve","Cancel"))return;
            Undo.RecordObject(settings,"Approve staging identity"); settings.enableStagingAndroid=true; EditorUtility.SetDirty(settings); AssetDatabase.SaveAssets();
            if(!HasSymbol()) { var prior=PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android); PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android,string.IsNullOrEmpty(prior)?Symbol:prior+";"+Symbol); }
        }
        private void Disable()
        {
            if(settings){Undo.RecordObject(settings,"Disable staging identity");settings.enableStagingAndroid=false;EditorUtility.SetDirty(settings);AssetDatabase.SaveAssets();}
            var symbols=new System.Collections.Generic.List<string>(PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android).Split(';')); symbols.RemoveAll(x=>x==Symbol); PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android,string.Join(";",symbols));
        }
        private static void Audit(SparkIdentitySettings cfg)
        {
            Directory.CreateDirectory(ReportRoot); var s=new StringBuilder();
            s.AppendLine("Unity="+Application.unityVersion); s.AppendLine("AndroidPackage="+Package); s.AppendLine("ExpectedPackageMatches="+(cfg!=null && cfg.expectedPackage==Package));
            s.AppendLine("FirebaseConfigMatches="+ConfigMatches(cfg)); s.AppendLine("FirebaseAuthType="+HasType("Firebase.Auth.FirebaseAuth")); s.AppendLine("PlayGamesType="+HasType("GooglePlayGames.PlayGamesPlatform")); s.AppendLine("Define="+HasSymbol()); s.AppendLine("StagingEnabled="+(cfg!=null && cfg.enableStagingAndroid));
            s.AppendLine("Presence only; no OAuth, live network, signature or device verification. No secrets or account IDs exported.");
            File.WriteAllText(Path.Combine(ReportRoot,"IdentityAudit.txt"),s.ToString()); Debug.Log("Spark identity audit written.");
        }
        private static void Tests()
        {
            int total=0,passed=0;var s=new StringBuilder();
            void Check(string name,bool result){total++;if(result)passed++;s.AppendLine((result?"PASS ":"FAIL ")+name);}
            const string p="com.projectspark.game";
            Check("Disabled blocks cloud",!SparkIdentityRules.CanUseCloud(false,true,true,p,p,"stage"));
            Check("Editor blocks cloud",!SparkIdentityRules.CanUseCloud(true,false,true,p,p,"stage"));
            Check("Non-staging blocks cloud",!SparkIdentityRules.CanUseCloud(true,true,false,p,p,"stage"));
            Check("Package mismatch blocks cloud",!SparkIdentityRules.CanUseCloud(true,true,true,p,"com.example.other","stage"));
            Check("Template package blocked",!SparkIdentityRules.CanUseCloud(true,true,true,"com.UnityTechnologies.template","com.UnityTechnologies.template","stage"));
            Check("Missing Firebase project blocked",!SparkIdentityRules.CanUseCloud(true,true,true,p,p,""));
            Check("Matching staging rules allowed",SparkIdentityRules.CanUseCloud(true,true,true,p,p,"stage"));
            Check("Active cloud account blocks sign-in",!SparkIdentityRules.CanSignIn("uid"));
            Check("Empty cloud account allows explicit sign-in",SparkIdentityRules.CanSignIn(""));
            Check("Only anonymous cloud account links",SparkIdentityRules.CanLink("uid",true)&&!SparkIdentityRules.CanLink("uid",false)&&!SparkIdentityRules.CanLink("",true));
            Check("Link requires same UID",SparkIdentityRules.SameAccount("a","a")&&!SparkIdentityRules.SameAccount("a","b")&&!SparkIdentityRules.SameAccount("",""));
            Check("Local ID format validated",SparkIdentityRules.ValidGuest("local-"+Guid.NewGuid().ToString("N"))&&!SparkIdentityRules.ValidGuest("local-bad")&&!SparkIdentityRules.ValidGuest("cloud-123"));
            s.AppendLine($"{passed}/{total} passed. Policy tests only; no live auth.");Directory.CreateDirectory(ReportRoot);File.WriteAllText(Path.Combine(ReportRoot,"IdentityTests.txt"),s.ToString());if(passed!=total)Debug.LogError(s.ToString());else Debug.Log(s.ToString());
        }
    }
}
