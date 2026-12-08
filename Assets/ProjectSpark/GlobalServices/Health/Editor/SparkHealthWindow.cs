using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using TMPro;
using ProjectSpark.Gameplay;
namespace ProjectSpark.GlobalServices.Health
{
    public sealed class SparkHealthWindow:EditorWindow
    {
        const string Root="Assets/ProjectSpark/GlobalServices/Health/Generated", ScenePath=Root+"/SparkHealthPreview.unity";
        static string Reports=>Path.GetFullPath(Path.Combine(Application.dataPath,"../Reports/SparkGlobalServices/HealthV7"));
        TMP_FontAsset font; SparkHealthMonitor monitor;GameObject host; LevelGamePlayManager nativeManager; Vector2 scroll;
        [MenuItem("Project Spark/Global Services/Nexus Health V7")]
        static void Open()=>GetWindow<SparkHealthWindow>("Spark Health V7");
        void OnGUI(){scroll=EditorGUILayout.BeginScrollView(scroll);EditorGUILayout.LabelField("SPARK // NEXUS HEALTH",EditorStyles.boldLabel);EditorGUILayout.HelpBox("Local-only opt-in monitoring. No Firebase calls, automatic quality changes or actual ANR/crash certification. Frame samples pause on loss of focus.",MessageType.Info);
            font=(TMP_FontAsset)EditorGUILayout.ObjectField("Optional TMP font",font,typeof(TMP_FontAsset),false);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode)){
                if(GUILayout.Button("Generate isolated preview scene"))Generate();
                if(GUILayout.Button("Open preview scene")&&AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)!=null&&EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(ScenePath);
                host=(GameObject)EditorGUILayout.ObjectField("Explicit scene host",host,typeof(GameObject),true);
                nativeManager=(LevelGamePlayManager)EditorGUILayout.ObjectField("Optional native manager",nativeManager,typeof(LevelGamePlayManager),true);
                if(GUILayout.Button("Attach / bind local monitor to scene host"))Attach();
            }
            monitor=(SparkHealthMonitor)EditorGUILayout.ObjectField("Explicit monitor",monitor,typeof(SparkHealthMonitor),true);
            if(GUILayout.Button("Run 24 local metrics tests"))Tests();
            if(GUILayout.Button("Export environment audit"))Audit();
            if(GUILayout.Button("Export native timing inventory"))Inventory();
            using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying)){if(GUILayout.Button("Export Play Mode evidence"))Evidence();}
            if(GUILayout.Button("Open reports folder")){Directory.CreateDirectory(Reports);EditorUtility.RevealInFinder(Reports);}
            if(monitor!=null&&monitor.HasSample){var s=monitor.Latest;EditorGUILayout.LabelField("Last sample",$"{s.fps:F1} FPS / p95 {s.p95Ms:F1} ms");EditorGUILayout.LabelField("Windows",monitor.Archive.Count.ToString());}
            EditorGUILayout.EndScrollView();}
        void Attach(){if(host==null||EditorUtility.IsPersistent(host)||!host.scene.IsValid()||!host.scene.isLoaded){Debug.LogWarning("Assign an existing scene object, not a prefab asset.");return;}monitor=host.GetComponent<SparkHealthMonitor>();if(monitor==null){monitor=Undo.AddComponent<SparkHealthMonitor>(host);EditorSceneManager.MarkSceneDirty(host.scene);}if(nativeManager!=null){if(EditorUtility.IsPersistent(nativeManager)||nativeManager.gameObject.scene!=host.scene){Debug.LogWarning("Manager must be a scene object in the same scene; binding unchanged.");}else{Undo.RecordObject(monitor,"Bind Health native manager");monitor.nativeManager=nativeManager;PrefabUtility.RecordPrefabInstancePropertyModifications(monitor);EditorSceneManager.MarkSceneDirty(host.scene);}}Selection.activeGameObject=host;}
        void Generate(){if(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)!=null){Debug.Log("Health preview exists; open it instead. No overwrite.");return;}if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;if(!AssetDatabase.IsValidFolder(Root))AssetDatabase.CreateFolder("Assets/ProjectSpark/GlobalServices/Health","Generated");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);var o=new GameObject("Spark Nexus Health");monitor=o.AddComponent<SparkHealthMonitor>();var dashboard=o.AddComponent<SparkHealthDashboard>();dashboard.monitor=monitor;dashboard.font=font;
            var cam=new GameObject("Preview Camera",typeof(Camera));cam.GetComponent<Camera>().clearFlags=CameraClearFlags.SolidColor;cam.GetComponent<Camera>().backgroundColor=new Color(.02f,.055f,.085f);
            var e=new GameObject("Preview EventSystem",typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            e.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            e.AddComponent<StandaloneInputModule>();
#endif
            EditorSceneManager.SaveScene(scene,ScenePath);Debug.Log("Nexus Health preview generated. Build settings unchanged.");}
        static void Write(string file,string text){Directory.CreateDirectory(Reports);File.WriteAllText(Path.Combine(Reports,file),text);Debug.Log("Health report: "+file);}
        static bool TypePresent(string name){foreach(var a in AppDomain.CurrentDomain.GetAssemblies())if(a.GetType(name,false)!=null)return true;return false;}
        void Audit(){Write("HealthEnvironment.txt",$"Unity={Application.unityVersion}\nPackage={PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android)}\nFirebaseAnalytics={TypePresent("Firebase.Analytics.FirebaseAnalytics")}\nFirebaseCrashlytics={TypePresent("Firebase.Crashlytics.Crashlytics")}\nPreview={AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)!=null}\nExplicitMonitor={monitor!=null}\nRemoteTelemetry=BLOCKED_BY_V7\nAutoQuality=BLOCKED\nNativeLevelAssigned={monitor!=null&&monitor.nativeManager!=null}\nNativeTiming=EXPLICIT_HOOKS_ONLY\nANR=NOT_VERIFIED\nCrash=NOT_VERIFIED\n");}
        [Serializable] sealed class EvidenceEnvelope{public int schema=1;public string source="unity-local";public bool dashboardBuilt, paused;public int published;public SparkHealthSample[] windows;}
        void Evidence(){var m=monitor;if(m==null){var list=UnityEngine.Object.FindObjectsByType<SparkHealthMonitor>(FindObjectsSortMode.None);if(list.Length!=1){Debug.LogWarning("Assign one active monitor explicitly; evidence not overwritten.");return;}m=list[0];}if(!m.gameObject.scene.IsValid()||!m.isActiveAndEnabled){Debug.LogWarning("Monitor inactive; evidence not overwritten.");return;}var d=m.GetComponent<SparkHealthDashboard>();var rows=new SparkHealthSample[m.Archive.Count];for(int i=0;i<rows.Length;i++)rows[i]=m.Archive.At(i);var envelope=new EvidenceEnvelope{dashboardBuilt=d!=null&&d.Built,paused=m.Paused,published=m.Published,windows=rows};Write("HealthPlayModeEvidence.json",JsonUtility.ToJson(envelope,true));Write("HealthPlayModeEvidence.txt",$"DashboardBuilt={envelope.dashboardBuilt}\nWindows={rows.Length}\nPublished={m.Published}\nPaused={m.Paused}\nLatestFPS={(m.HasSample?m.Latest.fps:-1):F2}\nLatestP95Ms={(m.HasSample?m.Latest.p95Ms:-1):F2}\nRemoteTelemetry=BLOCKED_BY_V7\nAutoQuality=BLOCKED\nANR=NOT_VERIFIED\n");}
        static void Inventory(){var b=new StringBuilder("RequestedType,AssetPath\n");foreach(string type in new[]{"SparkElectricalSolver","SparkLevelEvaluator","LevelGamePlayManager","SparkLevelSelector","SparkCircuitSystem","SparkAI","SparkMultimeter"})foreach(var guid in AssetDatabase.FindAssets(type+" t:MonoScript")){string path=AssetDatabase.GUIDToAssetPath(guid);b.Append('"').Append(type).Append("\",\"").Append(path.Replace("\"","\"\"")).AppendLine("\"");}Write("HealthNativeInventory.csv",b.ToString());}
        static void Tests(){int pass=0,fail=0;var b=new StringBuilder();void T(string n,Func<bool> check){bool ok=false;try{ok=check();}catch(Exception ex){b.AppendLine(ex.GetType().Name);}if(ok)pass++;else fail++;b.AppendLine((ok?"PASS ":"FAIL ")+n);}
            SparkHealthFrameWindow W(params float[] xs){var w=new SparkHealthFrameWindow(16);foreach(float x in xs)w.Record(x);return w;}
            bool Near(double a,double c)=>Math.Abs(a-c)<.0001;
            T("empty window",()=>W().Summarize().frames==0);
            T("mean FPS",()=>Near(W(10,30).Summarize().fps,50));T("mean time",()=>Near(W(10,30).Summarize().meanMs,20));T("peak",()=>W(10,30,100).Summarize().maxMs==100);
            T("nearest rank p95",()=>{var w=new SparkHealthFrameWindow(32);for(int i=1;i<=20;i++)w.Record(i);return w.Summarize().p95Ms==19;});
            T("slow threshold",()=>W(33,34).Summarize().slowFrames==1);T("stall threshold",()=>W(249,250).Summarize().stalls==1);
            T("zero invalid",()=>!W().Record(0));T("negative invalid",()=>!W().Record(-1));T("NaN invalid",()=>!W().Record(float.NaN));T("infinity invalid",()=>!W().Record(float.PositiveInfinity));T("unreasonable duration invalid",()=>!W().Record(3600001));
            T("bounded percentile / full-window aggregate",()=>{var w=W();for(int i=0;i<32;i++)w.Record(i<16?10:20);var s=w.Summarize();return w.Count==16&&s.frames==32&&s.p95Ms==20&&s.meanMs==15;});
            T("window clear",()=>{var w=W(20);w.Clear();return w.Count==0&&w.Summarize().frames==0;});
            T("archive bounded",()=>{var a=new SparkHealthArchive(2);for(int i=0;i<3;i++)a.Add(new SparkHealthSample{frames=i});return a.Count==2&&a.At(0).frames==1&&a.At(1).frames==2;});
            T("archive clear",()=>{var a=new SparkHealthArchive();a.Add(default);a.Clear();return a.Count==0;});
            T("archive bounds",()=>{try{new SparkHealthArchive().At(0);return false;}catch(ArgumentOutOfRangeException){return true;}});
            T("work average",()=>{var w=new SparkHealthWorkWindow();w.Record(SparkHealthWork.AI,10);w.Record(SparkHealthWork.AI,20);return w.Count(SparkHealthWork.AI)==2&&w.Mean(SparkHealthWork.AI)==15&&w.Mean(SparkHealthWork.Solver)==-1;});
            T("work invalid",()=>!new SparkHealthWorkWindow().Record((SparkHealthWork)99,10));
            T("work reset",()=>{var w=new SparkHealthWorkWindow();w.Record(SparkHealthWork.Solver,1);w.Clear();return w.Count(SparkHealthWork.Solver)==0;});
            T("low memory priority",()=>SparkHealthPolicy.Advice(new SparkHealthSample{lowMemory=1}).StartsWith("LOW MEMORY"));
            T("stall advice",()=>SparkHealthPolicy.Advice(W(250).Summarize()).StartsWith("FRAME STALL"));
            T("budget advice",()=>SparkHealthPolicy.Advice(W(50).Summarize()).StartsWith("FRAME BUDGET"));
            T("remote and automatic quality gates",()=>!SparkHealthPolicy.RemoteTelemetryAllowed&&!SparkHealthPolicy.AutoQualityAllowed);
            b.AppendLine($"TOTAL {pass} passed, {fail} failed");Write("HealthTests.txt",b.ToString());}
    }
}
