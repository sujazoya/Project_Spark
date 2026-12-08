using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
namespace ProjectSpark.GlobalServices.Guardian
{
    public sealed class SparkGuardianWindow : EditorWindow
    {
        private SparkGuardianSettings settings;
        private SparkGuardian guardian;
        private Vector2 scroll;
        private static string Reports => Path.Combine(Path.GetDirectoryName(Application.dataPath),"Reports/SparkGlobalServices/GuardianV4");
        [MenuItem("Project Spark/Global Services/Guardian V4")]
        private static void Open() => GetWindow<SparkGuardianWindow>("Spark Guardian V4");
        private static bool Has(string type) { foreach(var a in AppDomain.CurrentDomain.GetAssemblies()) if(a.GetType(type,false)!=null) return true; return false; }
        private static void Write(string name,IEnumerable<string> lines) { Directory.CreateDirectory(Reports); File.WriteAllLines(Path.Combine(Reports,name),lines); Debug.Log("[Guardian] Exported "+name); }
        private void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            var title=new GUIStyle(EditorStyles.boldLabel){fontSize=18}; title.normal.textColor=new Color(.4f,.87f,1f);
            GUILayout.Label("SPARK // GUARDIAN V4",title);
            EditorGUILayout.HelpBox("Diagnostic foundation only. Offline learning remains available. No score, purchase, native upload or restoration authorization. No automatic SDK or cloud activation.",MessageType.Info);
            settings=(SparkGuardianSettings)EditorGUILayout.ObjectField("Settings",settings,typeof(SparkGuardianSettings),false);
            if(GUILayout.Button("Create / locate disabled settings")) CreateSettings();
            if(settings!=null) { var so=new SerializedObject(settings); so.Update(); EditorGUILayout.PropertyField(so.FindProperty("expectedFirebaseProject")); EditorGUILayout.PropertyField(so.FindProperty("backendOrigin")); EditorGUILayout.PropertyField(so.FindProperty("cloudProjectNumber")); EditorGUILayout.LabelField("Staging diagnostic",settings.enableStagingDiagnostic?"Enabled in asset":"Disabled"); so.ApplyModifiedProperties(); }
            EditorGUILayout.LabelField("Firebase Auth",Has("Firebase.Auth.FirebaseAuth").ToString());
            EditorGUILayout.LabelField("Firebase App Check",Has("Firebase.AppCheck.FirebaseAppCheck").ToString());
            EditorGUILayout.LabelField("Play Integrity V2",Has("Google.Play.Integrity.StandardIntegrityManagerV2").ToString());
            EditorGUILayout.LabelField("Competitive / commerce","BLOCKED");
            if(GUILayout.Button("Run 14 local policy tests")) RunTests();
            if(GUILayout.Button("Export read-only SDK / environment audit")) Audit();
            if(GUILayout.Button("Export native completion source inventory")) NativeAudit();
            guardian=(SparkGuardian)EditorGUILayout.ObjectField("Optional scene Guardian",guardian,typeof(SparkGuardian),true);
            if(guardian!=null) EditorGUILayout.LabelField("Runtime",guardian.Status);
            using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying||guardian==null)) if(GUILayout.Button("Test Editor staging rejection")) { guardian.RunDiagnostic(); Write("GuardianEditorEvidence.txt",new[]{"Status="+guardian.Status,"Competitive="+guardian.CompetitiveAllowed}); }
            if(GUILayout.Button("Open reports folder")){Directory.CreateDirectory(Reports);EditorUtility.RevealInFinder(Reports);}
            EditorGUILayout.EndScrollView();
        }
        private void CreateSettings()
        {
            const string root="Assets/ProjectSpark/GlobalServices/Guardian";
            const string path=root+"/SparkGuardianSettings.asset";
            settings=AssetDatabase.LoadAssetAtPath<SparkGuardianSettings>(path);
            if(settings!=null)return;
            if(File.Exists(path)||Directory.Exists(path)) { Debug.LogError("Guardian settings path occupied");return; }
            settings=CreateInstance<SparkGuardianSettings>(); AssetDatabase.CreateAsset(settings,path);AssetDatabase.SaveAssets();
        }
        private void Audit()
        {
            Write("GuardianEnvironment.txt",new[]{"Unity="+Application.unityVersion,"Package="+PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android),"FirebaseAuth="+Has("Firebase.Auth.FirebaseAuth"),"FirebaseAppCheck="+Has("Firebase.AppCheck.FirebaseAppCheck"),"PlayIntegrityV2="+Has("Google.Play.Integrity.StandardIntegrityManagerV2"),"AdapterDefine="+Array.Exists(PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android).Split(';'),x=>x=="SPARK_GUARDIAN_SDK"),"StagingAssetEnabled="+(settings!=null&&settings.enableStagingDiagnostic),"Competitive=BLOCKED","NativeUpload=BLOCKED","Commerce=BLOCKED","LiveAttestation=NOT_VERIFIED"});
        }
        private static void NativeAudit()
        {
            var result=new List<string>{"AssetPath,ContainsPublicCompletion,ContainsCompletionEvent,ContainsEvaluator"};
            foreach(var guid in AssetDatabase.FindAssets("LevelGamePlayManager t:MonoScript")) {
                var path=AssetDatabase.GUIDToAssetPath(guid); if(!path.StartsWith("Assets/",StringComparison.Ordinal)||!path.EndsWith("/LevelGamePlayManager.cs",StringComparison.Ordinal))continue;
                var src=File.ReadAllText(path);result.Add("\""+path.Replace("\"","\"\"")+"\","+src.Contains("public bool CompleteCurrentLevel()")+","+src.Contains("LevelCompleted")+","+src.Contains("SparkLevelEvaluator"));
            }
            Write("GuardianNativeInventory.csv",result);
        }
        private static void RunTests()
        {
            var rows=new List<string>();int pass=0,fail=0;
            void Check(string name,bool ok){rows.Add((ok?"PASS ":"FAIL ")+name);if(ok)pass++;else fail++;}
            const string url="https://guardian.example.com";const string pkg=SparkGuardianPolicy.Package;string digest=new string('A',43);
            bool Gate(bool enabled=true,bool android=true,bool staging=true,string package=pkg,string project="staging",string uid="uid",string endpoint=url,long number=1)=>SparkGuardianPolicy.CanDiagnose(enabled,android,staging,package,project,uid,endpoint,number);
            Check("valid staging diagnostic policy",Gate()); Check("disabled rejected",!Gate(enabled:false)); Check("Editor rejected",!Gate(android:false)); Check("production rejected",!Gate(staging:false)); Check("wrong package rejected",!Gate(package:"other")); Check("empty project rejected",!Gate(project:"")); Check("empty account rejected",!Gate(uid:"")); Check("HTTP rejected",!Gate(endpoint:"http://guardian.example.com")); Check("redirect/userinfo origin rejected",!Gate(endpoint:"https://user@guardian.example.com/path")); Check("missing project number rejected",!Gate(number:0)); Check("valid challenge",SparkGuardianPolicy.ValidChallenge(digest,digest,2000,1000)); Check("expired or malformed challenge rejected",!SparkGuardianPolicy.ValidChallenge(digest,digest,1000,1000)&&!SparkGuardianPolicy.ValidChallenge("bad",digest,2000,1000)); Check("sensitive gates closed",!SparkGuardianPolicy.CompetitiveAllowed&&!SparkGuardianPolicy.NativeUploadAllowed&&!SparkGuardianPolicy.CommerceAllowed); Check("offline learning preserved",SparkGuardianPolicy.OfflineLearningAllowed);
            rows.Add("TOTAL "+pass+" passed, "+fail+" failed"); Write("GuardianTests.txt",rows);
        }
    }
}
