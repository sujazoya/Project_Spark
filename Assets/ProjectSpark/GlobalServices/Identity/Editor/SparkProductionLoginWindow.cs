using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using ProjectSpark.GlobalServices.Identity;

namespace ProjectSpark.GlobalServices.Identity.EditorTools
{
    public sealed class SparkProductionLoginWindow : EditorWindow
    {
        const string Root = "Assets/ProjectSpark/GlobalServices/Resources/";
        static readonly string[] RequiredDefines = { "SPARK_IDENTITY_FIREBASE", "SPARK_IDENTITY_PLAY_GAMES", SparkProductionLogin.Define };
        string summary = "Run preflight first.";
        bool consoleConfirmed;
        Vector2 scroll;
        [MenuItem("Project Spark/Global Services/Production Login OMEGA")]
        public static void Open() => GetWindow<SparkProductionLoginWindow>("Production Login");
        static SparkIdentitySettings Config => AssetDatabase.LoadAssetAtPath<SparkIdentitySettings>(Root + "SparkIdentitySettings.asset");
        static SparkGlobalServicesSettings Core => AssetDatabase.LoadAssetAtPath<SparkGlobalServicesSettings>(Root + "SparkGlobalServicesSettings.asset");
        static HashSet<string> Defines() => new HashSet<string>(
            PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android).Split(';').Where(x => !string.IsNullOrWhiteSpace(x)), StringComparer.Ordinal);
        static Type FindType(string name)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = assembly.GetType(name, false);
                if (t != null) return t;
            }
            return null;
        }
        static bool UniqueResource(string file)
        {
            var suffix = "/Resources/" + file;
            var paths = AssetDatabase.GetAllAssetPaths().Where(p => p.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)).ToArray();
            return paths.Length == 1 && paths[0] == Root + file;
        }
        static bool FirebaseMatches()
        {
            try
            {
                var paths = AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/", StringComparison.Ordinal) &&
                    p.EndsWith("/google-services.json", StringComparison.OrdinalIgnoreCase)).ToArray();
                if (paths.Length != 1) return false;
                var json = JObject.Parse(File.ReadAllText(paths[0]), new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                if (!(json["client"] is JArray clients)) return false;
                var matching = clients.Where(c => (string)c["client_info"]?["android_client_info"]?["package_name"] == SparkProductionLogin.Package).ToArray();
                return matching.Length == 1 && SparkProductionLogin.MatchesRegistration((string)json["project_info"]?["project_id"],
                    (string)matching[0]["client_info"]?["mobilesdk_app_id"]);
            }
            catch { return false; }
        }
        static bool PlayGamesMatches(out string clientId)
        {
            clientId = "";
            try
            {
                var type = FindType("GooglePlayGames.PlayGamesSettings");
                if (type == null) return false;
                var settings = Resources.Load("PlayGamesSettings", type);
                if (!settings) return false;
                var so = new SerializedObject(settings);
                clientId = so.FindProperty("mWebClientId")?.stringValue ?? "";
                if (so.FindProperty("mAppId")?.stringValue != "477003972291" || !SparkProductionLogin.ValidWebClient(clientId)) return false;
                var map = Resources.Load<TextAsset>("SparkPlayGamesResources");
                var mapType = typeof(SparkIdentityManager).Assembly.GetType("ProjectSpark.GlobalServices.Identity.SparkPlayGamesResourceMap");
                var read = mapType?.GetMethod("TryRead", BindingFlags.Static | BindingFlags.NonPublic);
                return map && read != null && (bool)read.Invoke(null, new object[] { map.text, null });
            }
            catch { return false; }
        }
        static bool AdaptersPresent()
            => FindType("Firebase.Auth.FirebaseAuth") != null &&
               FindType("GooglePlayGames.PlayGamesPlatform") != null &&
               FindType("Firebase.Auth.PlayGamesAuthProvider")?.GetMethod("GetCredential", new[] { typeof(string) }) != null;
        static bool AdaptersConfigured()
        {
            var set = Defines();
            return set.Contains(SparkProductionLogin.Define) &&
                (set.Contains("SPARK_IDENTITY_FIREBASE_PGS") || (set.Contains(RequiredDefines[0]) && set.Contains(RequiredDefines[1])));
        }
        static bool ProfileReady(SparkGlobalServicesSettings core)
            => core && core.environment == SparkEnvironment.Production &&
               core.ModeFor(ServiceId.Identity) == ServiceMode.Live &&
               core.ModeFor(ServiceId.PlayGames) == ServiceMode.Live &&
               !SparkProductionLogin.HasOtherLiveServices(core);
        bool Audit(bool requireProfile, out string web)
        {
            var config = Config;
            var core = Core;
            var rows = new List<string>();
            bool ok = true;
            void Check(string label, bool pass) { rows.Add((pass ? "PASS  " : "BLOCK  ") + label); ok &= pass; }
            Check("Android target", EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android);
            Check("Production package", PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android) == SparkProductionLogin.Package);
            Check("Non-development build selected", !EditorUserBuildSettings.development);
            Check("Unique existing Identity and Global Services settings", config && core &&
                UniqueResource("SparkIdentitySettings.asset") && UniqueResource("SparkGlobalServicesSettings.asset"));
            Check("Staging disabled", config && !config.enableStagingAndroid);
            Check("Exact production Firebase project and Android app", FirebaseMatches());
            Check("Firebase Auth and Play Games SDK types", AdaptersPresent());
            Check("Play Games project, server OAuth client and 145 resource mappings", PlayGamesMatches(out web));
            if (requireProfile)
            {
                Check("Production login-only service profile", ProfileReady(core));
                Check("Android adapter defines", AdaptersConfigured());
            }
            summary = string.Join("\n", rows);
            return ok;
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField("SPARK // PRODUCTION LOGIN", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Login only. No writes to cloud saves, score submissions, billing, advertising or staging authority. Real sign-in is Android release only.", MessageType.Info);
            var config = Config;
            EditorGUILayout.LabelField("Approval", config && config.enableProductionLogin ? "Approved locally" : "OFF");
            EditorGUILayout.LabelField("Build target", EditorUserBuildSettings.activeBuildTarget.ToString());
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
            {
                if (GUILayout.Button("Open Identity settings") && config) Selection.activeObject = config;
                if (GUILayout.Button("Open Global Services settings") && Core) Selection.activeObject = Core;
                if (GUILayout.Button("Run read-only preflight")) Audit(true, out _);
                if (GUILayout.Button("Run policy self-tests")) summary = SparkProductionLoginSelfTests.Run();
                consoleConfirmed = EditorGUILayout.ToggleLeft("I verified production Android OAuth signer, server OAuth and Firebase provider in the consoles.", consoleConfirmed);
                using (new EditorGUI.DisabledScope(!consoleConfirmed))
                    if (GUILayout.Button("Approve production login")) Approve();
                if (GUILayout.Button("Disable production login")) Disable();
            }
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.HelpBox(summary, MessageType.None);
            EditorGUILayout.EndScrollView();
        }
        void Approve()
        {
            if (!consoleConfirmed || !Audit(true, out string web)) return;
            if (!SparkProductionLoginSelfTests.Passes(out string testResult))
            { summary += "\n" + testResult; return; }
            if (!EditorUtility.DisplayDialog("Approve login only?",
                "Confirm this is the reviewed production Firebase registration and Play Games credential. No cloud saves, score uploads or account deletion backend are authorized.",
                "Approve", "Cancel")) return;
            var cfg = Config;
            Undo.RecordObject(cfg, "Approve SPARK production login");
            cfg.productionWebClientId = web;
            cfg.enableProductionLogin = true;
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssetIfDirty(cfg);
            summary += "\nApproved locally. Android device authentication remains unverified.";
        }
        void Disable()
        {
            var cfg = Config;
            if (!cfg) return;
            Undo.RecordObject(cfg, "Disable SPARK production login");
            cfg.enableProductionLogin = false;
            cfg.productionWebClientId = "";
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssetIfDirty(cfg);
            summary = "Production login disabled. Existing local progress and staging settings untouched.";
        }
    }

    public static class SparkProductionLoginSelfTests
    {
        public static string Run() { Passes(out var result); Debug.Log(result); return result; }
        public static bool Passes(out string result)
        {
            int passed = 0, total = 0;
            var lines = new List<string>();
            void C(string label, bool pass) { total++; if (pass) passed++; lines.Add((pass ? "PASS " : "FAIL ") + label); }
            bool G(bool approved = true, bool android = true, bool debug = false, bool adapter = true,
                string package = SparkProductionLogin.Package, bool production = true, bool identity = true,
                bool play = true, bool other = false)
                => SparkProductionLogin.Allows(approved, android, debug, adapter, package, production, identity, play, other);
            C("Exact production release approved", G());
            C("Disabled approval blocks", !G(approved:false));
            C("Editor or desktop blocks", !G(android:false));
            C("Development player blocks", !G(debug:true));
            C("Missing adapter blocks", !G(adapter:false));
            C("Staging package blocked by production gate", !G(package:"com.sarabix.spark.staging"));
            C("Unknown package blocked", !G(package:"com.example.game"));
            C("Development or staging environment blocked", !G(production:false));
            C("Identity disabled blocks", !G(identity:false));
            C("Play Games disabled blocks", !G(play:false));
            C("Other live services block", !G(other:true));
            C("Exact Firebase registration", SparkProductionLogin.MatchesRegistration(SparkProductionLogin.FirebaseProject, SparkProductionLogin.FirebaseAppId));
            C("Foreign Firebase project blocked", !SparkProductionLogin.MatchesRegistration("example", SparkProductionLogin.FirebaseAppId));
            C("Foreign Firebase app blocked", !SparkProductionLogin.MatchesRegistration(SparkProductionLogin.FirebaseProject, "other"));
            C("Missing OAuth pin blocked", !SparkProductionLogin.ValidWebClient(""));
            C("Foreign OAuth project blocked", !SparkProductionLogin.ValidWebClient("123-other.apps.googleusercontent.com"));
            C("Staging authorization still rejects production", !SparkIdentityRules.CanUseCloud(true,true,true,SparkProductionLogin.Package,SparkProductionLogin.Package,SparkProductionLogin.FirebaseProject));
            C("Staging exact target still passes", SparkIdentityRules.CanUseCloud(true,true,true,"com.sarabix.spark.staging","com.sarabix.spark.staging","project-spark-v13-staging"));
            result = "Production login policy: " + passed + "/" + total + "\n" + string.Join("\n",lines);
            return total == passed;
        }
    }
}
