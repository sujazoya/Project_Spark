using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

namespace ProjectSpark.GlobalServices.Integrator
{
    public sealed class SparkIntegratorWindow : EditorWindow
    {
        [Serializable] public sealed class Row { public string name, state, detail; }
        [Serializable] public sealed class Evidence { public string generatedUtc, unity, androidIdentifier, authority="LOCAL_AUDIT_ONLY", production="BLOCKED", device="NOT_VERIFIED"; public bool buildPerformed; public List<Row> modules=new List<Row>(), sdks=new List<Row>(), checks=new List<Row>(); }
        Evidence report; Vector2 scroll; int tab; string message="Run an inspection to obtain current evidence.";
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        static string Folder => Path.Combine(Root,"Reports/SparkGlobalServices/IntegratorV10");
        static readonly string[] Defines={"SPARK_IDENTITY_FIREBASE_PGS","SPARK_GUARDIAN_SDK","SPARK_COMMERCE_IAP5","SPARK_ADMOB_TEST","SPARK_LIVE_REMOTE_CONFIG"};
        [MenuItem("Project Spark/Global Services/Absolute Master Integrator V10")]
        public static void Open(){var w=GetWindow<SparkIntegratorWindow>();w.titleContent=new GUIContent("Spark Absolute V10");w.minSize=new Vector2(680,460);w.Show();}
        static Row R(string name,string state,string detail)=>new Row{name=name,state=state,detail=detail};
        static string Read(string relative){var p=Path.Combine(Root,relative); if(!File.Exists(p))return null;if(new FileInfo(p).Length>2097152)throw new IOException("File exceeds audit limit");return File.ReadAllText(p);}
        static string Hash(string path){using(var sha=SHA256.Create())using(var stream=File.OpenRead(path)){return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();}}
        static string Summary(string text){if(text==null)return "TEST REPORT MISSING";var m=Regex.Matches(text,@"^TOTAL\s+([0-9]+)\s+passed,?\s+([0-9]+)\s+failed\s*$",RegexOptions.Multiline|RegexOptions.IgnoreCase);if(m.Count!=1||!int.TryParse(m[0].Groups[1].Value,out int p)||!int.TryParse(m[0].Groups[2].Value,out int f))return "TEST TOTAL UNPARSED";return $"REPORTED {p} passed / {f} failed";}
        static bool Loaded(string full){foreach(var a in AppDomain.CurrentDomain.GetAssemblies()){try{if(a.GetType(full,false)!=null)return true;}catch{}}return false;}
        static Evidence Scan(){var e=new Evidence{generatedUtc=DateTime.UtcNow.ToString("o"),unity=Application.unityVersion,androidIdentifier=PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android)};
            foreach(var m in SparkIntegratorCatalog.Modules){try{string file=Path.Combine(Root,m[2]);string state=!File.Exists(file)?"SOURCE MISSING":Hash(file)==m[3]?"BASELINE MATCH":"PRESENT / CHANGED";e.modules.Add(R(m[0]+" / "+m[1],state,Summary(Read(m[4]))+" | "+(File.Exists(Path.Combine(Root,m[5]))?"environment found":"environment missing")));}catch(Exception ex){e.modules.Add(R(m[0]+" / "+m[1],"UNREADABLE",ex.GetType().Name));}}
            var packages=new Dictionary<string,string>(StringComparer.Ordinal);foreach(var p in UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages())packages[p.name]=p.version;
            foreach(var s in SparkIntegratorCatalog.Sdks){bool type=Loaded(s[1]);string version="";bool registered=s[2].Length>0&&packages.TryGetValue(s[2],out version);e.sdks.Add(R(s[0],type?"EDITOR TYPE FOUND":registered?"PACKAGE REGISTERED":"NOT FOUND IN EDITOR",(registered?s[2]+" @ "+version+" | ":"")+s[1]+" | Runtime not verified"));}
            e.checks.Add(R("Android identifier",e.androidIdentifier=="com.sarabix.spark"?"MATCH":"REVIEW",e.androidIdentifier));
            e.checks.Add(R("Active build target",EditorUserBuildSettings.activeBuildTarget.ToString(),"Inspection only; no platform switch"));
            e.checks.Add(R("Android minimum API",PlayerSettings.Android.minSdkVersion.ToString(),"Review against intended minimum 25"));
            e.checks.Add(R("Android target API",PlayerSettings.Android.targetSdkVersion.ToString(),"Review against release requirements"));
            e.checks.Add(R("Android scripting backend",PlayerSettings.GetScriptingBackend(BuildTargetGroup.Android).ToString(),"Expected IL2CPP"));
            var defines=PlayerSettings.GetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.Android).Split(';');
            foreach(var d in Defines)e.checks.Add(R(d,Array.IndexOf(defines,d)>=0?"ENABLED / REVIEW":"NOT ENABLED","Never changed automatically"));
            e.checks.Add(R("Production permissions","BLOCKED","This tool does not grant or enforce runtime permissions"));return e;}
        void Run(){try{report=Scan();message="Read-only scan completed. No services initialized.";}catch(Exception ex){message="Inspection stopped: "+ex.GetType().Name;report=null;}}
        void Export(){if(report==null)return;try{Directory.CreateDirectory(Folder);string file=Path.Combine(Folder,"IntegrationAudit_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,8)+".json");File.WriteAllText(file,JsonUtility.ToJson(report,true));message="Exported "+Path.GetFileName(file);}catch(Exception ex){message="Export failed: "+ex.GetType().Name;}}
        void OnGUI(){var head=new GUIStyle(EditorStyles.boldLabel){fontSize=22};GUILayout.Label("SPARK ABSOLUTE // MASTER INTEGRATOR",head);EditorGUILayout.LabelField("SARABIX INTERACTIVE  /  V10.0  /  LOCAL INTEGRATION LAB",EditorStyles.miniLabel);EditorGUILayout.HelpBox("Read-only evidence. No SDK initialization, remote authority, defines, scene changes or game builds.",MessageType.Info);using(new EditorGUILayout.HorizontalScope()){using(new EditorGUI.DisabledScope(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)){if(GUILayout.Button("Run full inspection",GUILayout.Height(32)))Run();}using(new EditorGUI.DisabledScope(report==null)){if(GUILayout.Button("Export JSON evidence",GUILayout.Height(32)))Export();}if(GUILayout.Button("Open reports",GUILayout.Height(32))){Directory.CreateDirectory(Folder);EditorUtility.RevealInFinder(Folder);}}
            EditorGUILayout.LabelField(message,EditorStyles.wordWrappedLabel);tab=GUILayout.Toolbar(tab,new[]{"Modules","SDK readiness","Android / defines","Install guide"});scroll=EditorGUILayout.BeginScrollView(scroll);
            if(tab==3){EditorGUILayout.HelpBox("Install SDKs one at a time using official documentation and a project backup. Match the existing Firebase SDK version; review every import. Do not enable SPARK defines before compatibility checks.",MessageType.Warning);foreach(var s in SparkIntegratorCatalog.Sdks){using(new EditorGUILayout.HorizontalScope()){EditorGUILayout.LabelField(s[0]);if(GUILayout.Button("Official guide",GUILayout.Width(125)))Application.OpenURL(s[3]);}}EditorGUILayout.LabelField("Unity IAP: Window > Package Management > Package Manager (or Window > Package Manager). Choose a compatible 5.x release and install explicitly. Then rerun inspection.",EditorStyles.wordWrappedLabel);}
            else if(report==null)EditorGUILayout.HelpBox("No scan yet.",MessageType.None);else{var list=tab==0?report.modules:tab==1?report.sdks:report.checks;foreach(var r in list){using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox)){EditorGUILayout.LabelField(r.name,EditorStyles.boldLabel);EditorGUILayout.LabelField(r.state,EditorStyles.miniBoldLabel);EditorGUILayout.LabelField(r.detail,EditorStyles.wordWrappedMiniLabel);}}}EditorGUILayout.EndScrollView();}
    }
}
