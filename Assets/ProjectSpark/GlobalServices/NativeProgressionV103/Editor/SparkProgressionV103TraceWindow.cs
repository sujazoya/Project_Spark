using System;
using System.Collections.Generic;
using System.IO;
using ProjectSpark.Gameplay;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.GlobalServices.NativeProgressionV103
{
    public sealed class SparkProgressionV103TraceWindow : EditorWindow
    {
        [Serializable] sealed class Row { public string utc, kind, scene, objectName, levelId, state, stack; public int managerId, progressionId, progressionOwnerId, index, completed, completionCount, solveRevision; public bool currentEvaluation, active; }
        [Serializable] sealed class Report { public string schema="spark.progression.trace.v1031", authority="EDITOR_DIAGNOSTIC_ONLY", production="BLOCKED", cloud="BLOCKED", competitive="BLOCKED"; public bool buildPerformed, nativeSaveChangedByTrace; public int dropped; public Row[] rows; }
        sealed class Watch { public LevelGamePlayManager m; public SparkLevelProgression p; public Action<SparkLevelDefinition> start, reset, complete, evaluator; public Action<int> progressComplete; public Action changed, progressReset; public string last; }
        readonly Dictionary<int,Watch> watches=new Dictionary<int,Watch>();
        readonly List<Row> rows=new List<Row>();
        bool armed; int dropped; double nextScan; Vector2 scroll; string status="Enter Play Mode and arm before starting the level.";
        [MenuItem("Project Spark/Global Services/Completion Trace V10.3.1")]
        static void Open()=>GetWindow<SparkProgressionV103TraceWindow>("SPARK Completion Trace");
        void OnDisable(){Stop();}
        void OnGUI(){
            EditorGUILayout.LabelField("SPARK V10.3.1 / COMPLETION TRACE",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Read-only trace of every discovered scene gameplay manager. Keep the V10.3 observer attached. Arm before starting a fresh level. No credits or save changes.",MessageType.Info);
            using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying || armed)) if(GUILayout.Button("Arm fresh trace")){rows.Clear();dropped=0;armed=true;nextScan=0;EditorApplication.update+=Tick;Scan();status="Armed. Start or restart Level 1 now.";}
            using(new EditorGUI.DisabledScope(!armed)) if(GUILayout.Button("Stop trace"))Stop();
            if(GUILayout.Button("Export trace JSON"))Export();
            EditorGUILayout.LabelField("Watched managers: "+watches.Count+" | Events: "+rows.Count+" | Dropped: "+dropped);
            EditorGUILayout.HelpBox(status,MessageType.None);
            scroll=EditorGUILayout.BeginScrollView(scroll); for(int i=Math.Max(0,rows.Count-80);i<rows.Count;i++){var r=rows[i];EditorGUILayout.LabelField(r.kind+" | manager "+r.managerId+" | "+r.levelId+" | completed "+r.completed,EditorStyles.wordWrappedLabel);} EditorGUILayout.EndScrollView();
        }
        void Tick(){if(!EditorApplication.isPlaying){Stop();return;} if(EditorApplication.timeSinceStartup<nextScan)return;nextScan=EditorApplication.timeSinceStartup+0.25;try{Scan();}catch(Exception e){status="Scan error: "+e.GetType().Name;} Repaint();}
        void Scan(){
            var live=new HashSet<int>();
            foreach(var m in UnityEngine.Object.FindObjectsByType<LevelGamePlayManager>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
                if(!m || !m.gameObject.scene.IsValid() || !m.gameObject.scene.isLoaded)continue;
                int id=m.GetInstanceID();live.Add(id);Watch w;
                if(watches.TryGetValue(id,out w)&&w.p!=m.LevelProgression){Unsubscribe(w);watches.Remove(id);w=null;}
                if(w==null){w=Subscribe(m);watches.Add(id,w);Capture(w,"MANAGER_BOUND",null,-1,false);}
                var p=w.p; int idx=m.ActiveLevelIndex; string key=idx+":"+m.RuntimeState+":"+Count(p)+":"+(p?p.GetCompletionCount(idx):0)+":"+m.isActiveAndEnabled;
                if(key!=w.last){w.last=key;Capture(w,"STATE_CHANGED",null,-1,false);}
            }
            var stale=new List<int>();foreach(var kv in watches)if(!live.Contains(kv.Key))stale.Add(kv.Key);
            foreach(int id in stale){var w=watches[id];Capture(w,"MANAGER_UNLOADED",null,-1,false);Unsubscribe(w);watches.Remove(id);}
        }
        Watch Subscribe(LevelGamePlayManager m){
            var w=new Watch{m=m,p=m.LevelProgression};
            w.start=l=>Capture(w,"MANAGER_START",l,-1,true);w.reset=l=>Capture(w,"MANAGER_RESET",l,-1,true);w.complete=l=>Capture(w,"MANAGER_COMPLETE",l,-1,true);w.evaluator=l=>Capture(w,"EVALUATOR_COMPLETE",l,-1,true);
            w.progressComplete=i=>Capture(w,"PROGRESSION_FIRST_COMPLETE",null,i,true);w.changed=()=>Capture(w,"PROGRESSION_CHANGED",null,-1,true);w.progressReset=()=>Capture(w,"PROGRESSION_RESET",null,-1,true);
            m.LevelStarted+=w.start;m.LevelReset+=w.reset;m.LevelCompleted+=w.complete;m.SparkV103EvaluatorCompleted+=w.evaluator;
            if(w.p){w.p.LevelCompleted+=w.progressComplete;w.p.ProgressChanged+=w.changed;w.p.ProgressReset+=w.progressReset;}
            return w;
        }
        void Unsubscribe(Watch w){if(!ReferenceEquals(w.m,null)){w.m.LevelStarted-=w.start;w.m.LevelReset-=w.reset;w.m.LevelCompleted-=w.complete;w.m.SparkV103EvaluatorCompleted-=w.evaluator;}if(!ReferenceEquals(w.p,null)){w.p.LevelCompleted-=w.progressComplete;w.p.ProgressChanged-=w.changed;w.p.ProgressReset-=w.progressReset;}}
        static int Count(SparkLevelProgression p){int n=0;if(p)for(int i=0;i<p.LevelCount;i++)if(p.IsCompleted(i))n++;return n;}
        void Capture(Watch w,string kind,SparkLevelDefinition level,int index,bool stack){
            try{
                if(rows.Count>=2000){dropped++;return;}var m=w.m;var p=w.p;int i=index>=0?index:m?m.ActiveLevelIndex:-1;var l=level?level:m?m.ActiveLevel:null;
                rows.Add(new Row{utc=DateTime.UtcNow.ToString("O"),kind=kind,managerId=m?m.GetInstanceID():0,progressionId=p?p.GetInstanceID():0,progressionOwnerId=p&&p.LevelManager?p.LevelManager.GetInstanceID():0,scene=m?m.gameObject.scene.name:"",objectName=m?m.gameObject.name:"",levelId=l?l.LevelId:"",state=m?m.RuntimeState.ToString():"unloaded",index=i,completed=Count(p),completionCount=p&&i>=0&&i<p.LevelCount?p.GetCompletionCount(i):0,solveRevision=m?m.LastEvaluatedSolveRevision:-1,currentEvaluation=m&&m.HasCurrentElectricalEvaluation,active=m&&m.isActiveAndEnabled,stack=stack?new System.Diagnostics.StackTrace(1,false).ToString():""});
            }catch(Exception e){status="Capture error: "+e.GetType().Name;}
        }
        void Stop(){EditorApplication.update-=Tick;foreach(var w in watches.Values)Unsubscribe(w);watches.Clear();armed=false;status="Trace stopped. Export retained events.";}
        void Export(){try{var dir=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Reports","SparkGlobalServices","NativeProgressionV103");Directory.CreateDirectory(dir);var path=Path.Combine(dir,"CompletionTrace_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,8)+".json");File.WriteAllText(path,JsonUtility.ToJson(new Report{rows=rows.ToArray(),dropped=dropped},true));status=path;Debug.Log("[V10.3.1] "+path);}catch(Exception e){status=e.Message;}}
    }
}
