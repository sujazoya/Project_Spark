using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
namespace ProjectSpark.GlobalServices.EditorTools
{
    public sealed class SparkGlobalServicesEditor : EditorWindow
    {
        private const string Root="Assets/ProjectSpark/GlobalServices";
        private const string SettingsPath=Root+"/Resources/SparkGlobalServicesSettings.asset";
        private Vector2 scroll;
        private SparkGlobalServicesSettings settings;
        private GUIStyle header;
        [MenuItem("Project Spark/Global Services/Control Center")]
        public static void Open()=>GetWindow<SparkGlobalServicesEditor>("Spark Global Services");
        private void OnEnable(){settings=AssetDatabase.LoadAssetAtPath<SparkGlobalServicesSettings>(SettingsPath);EditorApplication.playModeStateChanged+=OnPlay;}
        private void OnDisable(){EditorApplication.playModeStateChanged-=OnPlay;}
        private void OnPlay(PlayModeStateChange state){Repaint();}
        private void OnInspectorUpdate(){if(EditorApplication.isPlaying)Repaint();}
        private void OnGUI()
        {
            header=header??new GUIStyle(EditorStyles.boldLabel){fontSize=18,normal={textColor=new Color(.25f,.8f,1f)}};
            EditorGUILayout.LabelField("PROJECT SPARK // GLOBAL SERVICES",header);
            EditorGUILayout.HelpBox("V1 • isolated development foundation. No live SDK calls, no player data changes, no remote configuration or player builds.",MessageType.Info);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if(GUILayout.Button("Create / locate settings"))settings=CreateSettings();
                if(GUILayout.Button("Run read-only SDK & integration inventory"))SparkServiceAudit.Run();
                if(GUILayout.Button("Run foundation self-tests"))SparkServiceSelfTests.Run();
                if(GUILayout.Button("Open reports folder")){Directory.CreateDirectory(SparkServiceAudit.ReportRoot);EditorUtility.RevealInFinder(SparkServiceAudit.ReportRoot);}
            }
            if(settings==null){EditorGUILayout.HelpBox("Create settings first. All services are disabled by default.",MessageType.Warning);return;}
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                var obj=new SerializedObject(settings);obj.Update();EditorGUILayout.PropertyField(obj.FindProperty("environment"));EditorGUILayout.PropertyField(obj.FindProperty("autoStartInEditor"));obj.ApplyModifiedProperties();
                if(GUILayout.Button("Enable safe mock suite")){Undo.RecordObject(settings,"Enable safe Spark mocks");foreach(var entry in settings.services){foreach(var def in SparkServiceCatalog.All)if(entry.id==def.Id)entry.mode=def.MockAllowed?ServiceMode.Mock:ServiceMode.Disabled;}settings.environment=SparkEnvironment.Development;EditorUtility.SetDirty(settings);AssetDatabase.SaveAssets();}
                if(GUILayout.Button("Disable all services")){Undo.RecordObject(settings,"Disable Spark services");foreach(var entry in settings.services)entry.mode=ServiceMode.Disabled;settings.autoStartInEditor=false;EditorUtility.SetDirty(settings);AssetDatabase.SaveAssets();}
            }
            var manager=SparkGlobalServicesManager.Instance;
            using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
            {
                if(GUILayout.Button("Start development sandbox"))try{SparkGlobalServicesManager.Create().StartDevelopment(settings);}catch(Exception ex){Debug.LogError(ex.Message);}
                if(GUILayout.Button("Stop sandbox"))manager?.StopAll();
                if(manager!=null&&manager.Sandbox!=null){EditorGUILayout.LabelField("Mock level",manager.Sandbox.Level.ToString());if(GUILayout.Button("Advance mock level"))manager.Sandbox.SetLevel(manager.Sandbox.Level+1);if(GUILayout.Button("Unlock mock achievement"))Debug.Log("Mock unlock newly granted: "+manager.Sandbox.Unlock("first_spark"));}
            }
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var def in SparkServiceCatalog.All){EditorGUILayout.BeginVertical(EditorStyles.helpBox);EditorGUILayout.LabelField(def.Id.ToString(),EditorStyles.boldLabel);EditorGUILayout.LabelField(def.Provider,EditorStyles.wordWrappedLabel);EditorGUILayout.LabelField("Mode",settings.ModeFor(def.Id).ToString());EditorGUILayout.LabelField("State",manager==null?"Not running":manager.State(def.Id).ToString());if(manager!=null)EditorGUILayout.LabelField(manager.Reason(def.Id),EditorStyles.wordWrappedLabel);EditorGUILayout.EndVertical();}
            EditorGUILayout.EndScrollView();
        }
        private static SparkGlobalServicesSettings CreateSettings()
        {
            var existing=AssetDatabase.LoadAssetAtPath<SparkGlobalServicesSettings>(SettingsPath);if(existing!=null)return existing;
            if(!AssetDatabase.IsValidFolder(Root+"/Resources"))AssetDatabase.CreateFolder(Root,"Resources");
            var asset=CreateInstance<SparkGlobalServicesSettings>();var entries=new List<SparkGlobalServicesSettings.Entry>();foreach(var def in SparkServiceCatalog.All)entries.Add(new SparkGlobalServicesSettings.Entry{id=def.Id,mode=ServiceMode.Disabled});asset.services=entries.ToArray();AssetDatabase.CreateAsset(asset,SettingsPath);AssetDatabase.SaveAssets();return asset;
        }
    }
    public static class SparkServiceAudit
    {
        public static string ReportRoot=>Path.GetFullPath(Path.Combine(Application.dataPath,"../Reports/SparkGlobalServices"));
        private static readonly string[] Tokens={"firebase","googleplaygames","google.play","googlemobileads","google.mobile.ads","externaldependencymanager","jarresolver","unity.purchasing","unity.addressables","unity.services","playintegrity","play.integrity","play.appupdate","play.review","billing","crashlytics","androidresolver","masterhandler","gamehandler","databaseManager","googlesheethandler"};
        private static bool Match(string s){foreach(var t in Tokens)if(s.IndexOf(t,StringComparison.OrdinalIgnoreCase)>=0)return true;return false;}
        private static string Csv(string s)=>"\""+(s??"").Replace("\"","\"\"")+"\"";
        [MenuItem("Project Spark/Global Services/Run SDK Audit")]
        public static void Run()
        {
            Directory.CreateDirectory(ReportRoot);var rows=new StringBuilder("Kind,Name,Observation\n");var all=new StringBuilder();
            foreach(var package in UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages())if(Match(package.name)){rows.AppendLine("Package,"+Csv(package.name)+","+Csv(package.version));all.AppendLine(package.name);}
            foreach(var path in AssetDatabase.GetAllAssetPaths())if(path.StartsWith("Assets/",StringComparison.Ordinal)&&Match(path)&&!AssetDatabase.IsValidFolder(path)){rows.AppendLine("Asset,"+Csv(path)+",\"Filename match only\"");all.AppendLine(path);}
            foreach(var asm in AppDomain.CurrentDomain.GetAssemblies()){var name=asm.GetName().Name;if(Match(name)){rows.AppendLine("Assembly,"+Csv(name)+","+Csv(asm.GetName().Version?.ToString()));all.AppendLine(name);}}
            foreach(var path in AssetDatabase.GetAllAssetPaths())if(path.EndsWith("google-services.json",StringComparison.OrdinalIgnoreCase)||path.EndsWith("AndroidManifest.xml",StringComparison.OrdinalIgnoreCase)||path.EndsWith("mainTemplate.gradle",StringComparison.OrdinalIgnoreCase)){rows.AppendLine("ConfigPresence,"+Csv(path)+",\"Contents not read\"");}
            File.WriteAllText(Path.Combine(ReportRoot,"SdkInventory.csv"),rows.ToString());
            var summary=new StringBuilder();summary.AppendLine("Unity="+Application.unityVersion);summary.AppendLine("AndroidPackage="+PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android));summary.AppendLine("AndroidMinSdk="+PlayerSettings.Android.minSdkVersion);summary.AppendLine("AndroidTargetSdk="+PlayerSettings.Android.targetSdkVersion);summary.AppendLine("CustomKeystoreConfigured="+PlayerSettings.Android.useCustomKeystore);summary.AppendLine("ScriptingBackend="+PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android));summary.AppendLine("ActiveBuildTarget="+EditorUserBuildSettings.activeBuildTarget);summary.AppendLine("Inventory is heuristic evidence only; no SDK initialization, credentials, manifest contents, package resolution or builds.");File.WriteAllText(Path.Combine(ReportRoot,"ProjectEnvironment.txt"),summary.ToString());
            var scripts=new StringBuilder("ScriptPath,Class,Category\n");string[] native={"level","objective","evaluat","save","progress","profile","achievement","leaderboard","purchase","billing","advert","analytics","diagnostic","monitor","sparkai","nexus","omega","masterhandler","gamehandler","consent"};
            foreach(var guid in AssetDatabase.FindAssets("t:MonoScript",new[]{"Assets"})) {var path=AssetDatabase.GUIDToAssetPath(guid);if(path.StartsWith(RootPrefix,StringComparison.Ordinal))continue;foreach(var term in native)if(path.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0){var script=AssetDatabase.LoadAssetAtPath<MonoScript>(path);scripts.AppendLine(Csv(path)+","+Csv(script!=null?script.GetClass()?.FullName:"")+","+Csv(term));break;}}
            File.WriteAllText(Path.Combine(ReportRoot,"NativeIntegrationCandidates.csv"),scripts.ToString());Debug.Log("Spark Global Services inventory written to Reports/SparkGlobalServices");
        }
        private const string RootPrefix="Assets/ProjectSpark/GlobalServices/";
    }
}
