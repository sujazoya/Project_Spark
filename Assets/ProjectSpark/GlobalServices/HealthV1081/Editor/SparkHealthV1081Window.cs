using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using ProjectSpark.GlobalServices.NativeProgression;
using ProjectSpark.GlobalServices.NativeProgressionV103;
namespace ProjectSpark.GlobalServices.HealthV1081
{
    [InitializeOnLoad] public sealed class SparkHealthV1081Window : EditorWindow
    {
        const string Auto="Spark.Health1081.Auto", MapKey="Spark.Health1081.Map", AutoJournal="Spark.Health1081.Journal";
        static string ProjectRoot=>Directory.GetParent(Application.dataPath).FullName;
        static string Reports=>Path.Combine(ProjectRoot,"Reports","SparkGlobalServices","HealthV1081");
        static string Journal=>Path.Combine(ProjectRoot,"Library","SparkHealthV1081","latest.json");
        static SparkNativeCampaignMap autoMap; static bool autoMapScanned;
        static SparkHealthV1081Window(){EditorApplication.playModeStateChanged+=PlayState;EditorApplication.projectChanged+=()=>{autoMapScanned=false;autoMap=null;};}
        static SparkNativeCampaignMap ApprovedMap()
        {
            string selected=SessionState.GetString(MapKey,"");if(!string.IsNullOrEmpty(selected))return AssetDatabase.LoadAssetAtPath<SparkNativeCampaignMap>(selected);
            if(autoMapScanned)return autoMap;
            SparkNativeCampaignMap only=null;int n=0;foreach(string guid in AssetDatabase.FindAssets("t:SparkNativeCampaignMap")){var m=AssetDatabase.LoadAssetAtPath<SparkNativeCampaignMap>(AssetDatabase.GUIDToAssetPath(guid));if(m&&m.approvedFingerprint==ProgressionV103Rules.MapHash){only=m;n++;}}autoMapScanned=true;autoMap=n==1?only:null;return autoMap;
        }
        static void PlayState(PlayModeStateChange state)
        {
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Auto,false))SparkHealthV1081Observer.StartLocal(ApprovedMap());
            if(state==PlayModeStateChange.ExitingPlayMode){try{if(SessionState.GetBool(AutoJournal,false)&&SparkHealthV1081Observer.Active)Persist(SparkHealthV1081Observer.Active.Capture());}catch(Exception e){Debug.LogWarning("[V10.8.1] Journal failed: "+e.GetType().Name);}finally{SparkHealthV1081Observer.StopLocal();}}
        }
        [MenuItem("Project Spark/Global Services/Health and Telemetry V10.8.1")] static void Open()=>GetWindow<SparkHealthV1081Window>("Spark Health V10.8.1");
        Vector2 scroll; Evidence1081 cached; double next; string status="Ready";
        void OnInspectorUpdate(){if(EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+1;var a=SparkHealthV1081Observer.Active;cached=a?a.Capture():null;Repaint();}
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);var title=new GUIStyle(EditorStyles.boldLabel){fontSize=18,wordWrap=true};title.normal.textColor=new Color(.2f,.85f,.95f);GUILayout.Label("SPARK // NATIVE HEALTH INTELLIGENCE",title);
            EditorGUILayout.HelpBox("EDITOR LOCAL ONLY | No SDK calls | No save changes | No gameplay authority",MessageType.Info);
            var a=SparkHealthV1081Observer.Active;using(new EditorGUI.DisabledScope(a!=null)){
                var map=ApprovedMap();var chosen=(SparkNativeCampaignMap)EditorGUILayout.ObjectField("Approved campaign map",map,typeof(SparkNativeCampaignMap),false);if(chosen!=map)SessionState.SetString(MapKey,chosen?AssetDatabase.GetAssetPath(chosen):"");
                SessionState.SetBool(Auto,EditorGUILayout.ToggleLeft("Auto-start on next Play Mode (session only)",SessionState.GetBool(Auto,false)));
                using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying))if(GUILayout.Button("Start read-only observer")){SparkHealthV1081Observer.StartLocal(ApprovedMap());status="Started; wait for bindings before loading a level.";}
            }
            SessionState.SetBool(AutoJournal,EditorGUILayout.ToggleLeft("Save bounded local journal on Play Mode exit",SessionState.GetBool(AutoJournal,false)));
            if(a){if(GUILayout.Button("Stop observer")){SparkHealthV1081Observer.StopLocal();cached=null;}else if(GUILayout.Button("Export native runtime evidence + journal"))Try(()=>{var e=a.Capture();Save("NativeRuntime",JsonUtility.ToJson(e,true));Persist(e);});}
            var evi=cached;if(evi!=null){GUILayout.Space(8);GUILayout.Label("LIVE OBSERVERS",EditorStyles.boldLabel);EditorGUILayout.LabelField("Approved campaign / manager",evi.mapValidated+" / "+evi.managerBound);EditorGUILayout.LabelField("NEXUS / sandbox services",evi.nexusBound+" / "+evi.serviceBound);EditorGUILayout.LabelField("Level starts / resets / failures",evi.levelStarts+" / "+evi.levelResets+" / "+evi.levelFailures);EditorGUILayout.LabelField("Evaluator verified / rejected",evi.verifiedCompletions+" / "+evi.rejectedCompletions);EditorGUILayout.LabelField("NEXUS outcomes / service changes",evi.nexusOutcomes+" / "+evi.serviceChanges);EditorGUILayout.LabelField("Observer faults",evi.observerFaults.ToString());
                GUILayout.Label("FOREGROUND FRAME WINDOW",EditorStyles.boldLabel);var f=evi.frames;EditorGUILayout.LabelField("Frames / excluded",f.count+" / "+f.excluded);EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(),Mathf.Clamp01(f.fps/60),f.fps.ToString("F1")+" FPS (60 reference)");EditorGUILayout.LabelField("Mean / P50 / P95 / P99 ms",$"{f.meanMs:F2} / {f.p50Ms:F2} / {f.p95Ms:F2} / {f.p99Ms:F2}");EditorGUILayout.LabelField("Max ms / >=50 ms frames",$"{f.maxMs:F2} / {f.stutters}");if(evi.foundation!=null)EditorGUILayout.LabelField("Foundation telemetry accepted",evi.foundation.accepted.ToString());}
            GUILayout.Space(8);GUILayout.Label("CERTIFICATION & LOCAL RECOVERY",EditorStyles.boldLabel);if(GUILayout.Button("Run isolated policy and journal tests"))Try(Tests);if(GUILayout.Button("Check local journal recovery"))Try(()=>{bool ok=LocalJournal.Recover(Journal,out _,out bool backup);status=ok?(backup?"Backup checksum valid":"Primary checksum valid"):"No valid journal";});if(GUILayout.Button("Open reports")){Directory.CreateDirectory(Reports);EditorUtility.RevealInFinder(Reports);}EditorGUILayout.HelpBox(status,MessageType.None);EditorGUILayout.EndScrollView();
        }
        void Try(Action action){try{status="Completed. Check reports.";action();}catch(Exception e){status="Blocked: "+e.GetType().Name;}}
        static void Persist(Evidence1081 e)=>LocalJournal.Save(Journal,JsonUtility.ToJson(e));
        static void Save(string prefix,string json){Directory.CreateDirectory(Reports);File.WriteAllText(Path.Combine(Reports,prefix+"_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,8)+".json"),json);}
        [Serializable] sealed class Check{public string name;public bool passed;}
        [Serializable] sealed class TestReport{public string schema="spark.health.tests.v1081",authority="ISOLATED_SYNTHETIC_ONLY",production="BLOCKED",generatedUtc,status;public int total,passed;public Check[] checks;}
        static void Tests()
        {
            var c=new List<Check>();void Add(string name,Func<bool> test){bool pass=false;try{pass=test();}catch{}c.Add(new Check{name=name,passed=pass});}
            Add("Level range",()=>NativeRing.Valid(new NativeRecord{kind=Kind.LevelStart,level=130})&&!NativeRing.Valid(new NativeRecord{kind=Kind.LevelStart,level=131}));
            Add("Level zero denied",()=>!NativeRing.Valid(new NativeRecord{kind=Kind.EvaluatorVerified}));
            Add("NEXUS cannot encode objective",()=>!NativeRing.Valid(new NativeRecord{kind=Kind.NexusSucceeded,level=1}));
            Add("Negative duration denied",()=>!NativeRing.Valid(new NativeRecord{kind=Kind.NexusFailed,durationMs=-1}));
            Add("Service bounds",()=>NativeRing.Valid(new NativeRecord{kind=Kind.ServiceState,service=23,state=7})&&!NativeRing.Valid(new NativeRecord{kind=Kind.ServiceState,service=24}));
            Add("Unknown kind denied",()=>!NativeRing.Valid(new NativeRecord{kind=(Kind)99}));
            Add("Bounded FIFO",()=>{var r=new NativeRing();for(int i=0;i<520;i++)r.Add(new NativeRecord{kind=Kind.LevelStart,level=1,seconds=i});var s=r.Capture();return s.entries.Length==512&&s.entries[0].sequence==9&&s.overwritten==8;});
            Add("Backward time rejected",()=>{var r=new NativeRing();r.Add(new NativeRecord{kind=Kind.LevelStart,level=1,seconds=2});return !r.Add(new NativeRecord{kind=Kind.LevelStart,level=1,seconds=1})&&r.Capture().rejected==1;});
            Add("Frame percentile",()=>{var f=new FrameWindow();for(int i=1;i<=100;i++)f.Add(i);var s=f.Capture();return s.p95Ms==95&&s.p99Ms==99&&s.stutters==51;});
            Add("Invalid frame excluded",()=>{var f=new FrameWindow();f.Add(float.NaN);f.Add(-1);return f.Capture().excluded==2&&f.Capture().count==0;});
            Add("Frame bound",()=>{var f=new FrameWindow();for(int i=0;i<3000;i++)f.Add(16);return f.Capture().count==2048;});
            Add("Journal roundtrip",()=>LocalJournal.TryDecode(LocalJournal.Encode("{\"test\":1}"),out var p)&&p=="{\"test\":1}");
            Add("Journal tampering denied",()=>!LocalJournal.TryDecode(LocalJournal.Encode("abc").Replace("abc","abd"),out _));
            Add("Journal backup recovery",()=>{string d=Path.Combine(Path.GetTempPath(),"Spark1081_"+Guid.NewGuid().ToString("N"));try{string p=Path.Combine(d,"test.json");LocalJournal.Save(p,"first");LocalJournal.Save(p,"second");File.WriteAllText(p,"corrupt");return LocalJournal.Recover(p,out var value,out bool b)&&b&&value=="first";}finally{if(Directory.Exists(d))Directory.Delete(d,true);}});
            Add("Existing production gate remains closed",()=>!ProjectSpark.GlobalServices.HealthV108.SparkHealthV108Monitor.NativeBindingCertified);
            int passed=0;foreach(var item in c)if(item.passed)passed++;Save("PolicyTests",JsonUtility.ToJson(new TestReport{generatedUtc=DateTime.UtcNow.ToString("o"),status=passed==c.Count?"PASS":"FAIL",total=c.Count,passed=passed,checks=c.ToArray()},true));
        }
    }
}
