using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using ProjectSpark.Gameplay;
using ProjectSpark.GlobalServices.Identity;
using ProjectSpark.GlobalServices.NativeProgression;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.GlobalServices.NativeProgressionV103
{
    public sealed class SparkProgressionV103TestRunner : EditorWindow
    {
        const string NativePath="Assets/My_Assets/_Project_Spark/Scripts/ProjectSpark/Levels/LevelGamePlayManager.cs";
        const string NativeHash="2ac0ed01bf30e6a14a480409a4848953d60aa866c5343b8b2cf19e9a6b53181c";
        const string ObserverPath="Assets/ProjectSpark/GlobalServices/NativeProgressionV103/Runtime/SparkProgressionV103Observer.cs";
        const string ObserverHash="2f68524d9778032f1ba2e1c0044baeac8d1d04b4997ac054098eedfb8e5465d6";
        const string LedgerPath="Assets/ProjectSpark/GlobalServices/NativeProgressionV103/Runtime/SparkProgressionV103Ledger.cs";
        const string LedgerHash="f6f21b448913b7e14566db4b53576efcc9da8c317a1702f3d8a4929ac64314d8";
        const string WindowPath="Assets/ProjectSpark/GlobalServices/NativeProgressionV103/Editor/SparkProgressionV103Window.cs";
        const string WindowHash="732b94188475b1666ee7f5da8aa81c17406819226b2217c364762a3887c81869";
        LevelGamePlayManager manager, watched;
        SparkNativeCampaignMap map;
        SparkProgressionV103Observer observer;
        GameObject ownedObject;
        bool armed, pendingExport;
        int starts, resets, completions, evaluations, dropped, initialLedger;
        string status="Enter Play Mode, select the live manager and approved map.", session="";
        readonly List<Row> rows=new List<Row>();
        Vector2 scroll;
        [Serializable] sealed class Row { public string utc, kind, levelId, state, observerStatus; public int managerId, observerId, index, nativeEvents, accepted, rejected, duplicate, solveRevision; public bool bound, currentEvaluation; }
        [Serializable] sealed class Evidence { public string schema="spark.progression.evidence.v103", authority="LOCAL_GUEST_DIAGNOSTIC_ONLY", production="BLOCKED", competitive="BLOCKED", cloud="BLOCKED", mappingFingerprint=ProgressionV103Rules.MapHash, status; public bool bound, buildPerformed, nativeSaveChangedByObserver; public int nativeCompleted, accepted, rejected, duplicate, nativeCompletionEvents, ledgerCount; public CompletionV103[] records; public string[] achievementIds; }
        [Serializable] sealed class Report { public string schema="spark.progression.runner.v1032", authority="EDITOR_DIAGNOSTIC_ONLY", production="BLOCKED", cloud="BLOCKED", competitive="BLOCKED", session, decision, evidenceFile, observerStatus, exportError; public string runnerVersion="10.3.4", approvedStorageVersion="10.3.3"; public bool buildPerformed, bound, nativeSaveChangedByRunner, restartRequested; public int starts,resets,managerCompletions,evaluatorCompletions,observerNativeEvents,accepted,rejected,duplicate,initialLedger,ledgerCount,dropped; public Row[] rows; }
        bool restartRequested;
        [MenuItem("Project Spark/Global Services/Completion Test Runner V10.3.4")]
        static void Open()=>GetWindow<SparkProgressionV103TestRunner>("SPARK Completion Runner");
        void OnDisable()=>Stop();
        void OnGUI()
        {
            EditorGUILayout.LabelField("SPARK / V10.3.4 COMPLETION TEST RUNNER (V10.3.3 STORAGE)",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Use a backed-up test profile. Restart discards current attempt layout; actual gameplay completion can update native progress. Do not attach the old observer separately. No forced completion or cloud operations.",MessageType.Info);
            using(new EditorGUI.DisabledScope(armed || !EditorApplication.isPlaying)) {
                manager=(LevelGamePlayManager)EditorGUILayout.ObjectField("Live manager",manager,typeof(LevelGamePlayManager),true);
                map=(SparkNativeCampaignMap)EditorGUILayout.ObjectField("Approved map",map,typeof(SparkNativeCampaignMap),false);
                if(GUILayout.Button("Find unique live manager + approved map")) Run(FindBindings);
                if(GUILayout.Button("Attach + restart current level")) Run(Arm);
            }
            using(new EditorGUI.DisabledScope(!armed || !EditorApplication.isPlaying)) {
                if(GUILayout.Button("Restart same manager for replay")) Run(Restart);
                if(GUILayout.Button("Export both reports now")) Run(Export);
                if(GUILayout.Button("Stop test (keep ledger)")) {Run(Export);Stop();}
            }
            EditorGUILayout.LabelField("Starts / resets: "+starts+" / "+resets+" | Evaluator events: "+evaluations);
            if(observer) EditorGUILayout.LabelField("Observer: "+observer.Status+" | Accepted "+observer.accepted+" | Rejected "+observer.rejected+" | Duplicate "+observer.duplicate,EditorStyles.wordWrappedLabel);
            EditorGUILayout.HelpBox(status,MessageType.None);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            for(int i=Math.Max(0,rows.Count-60);i<rows.Count;i++){var r=rows[i];EditorGUILayout.LabelField(r.kind+" | "+r.levelId+" | manager "+r.managerId+" | "+r.observerStatus,EditorStyles.wordWrappedLabel);}
            EditorGUILayout.EndScrollView();
        }
        void Run(Action a){try{a();}catch(Exception e){status=e.GetType().Name+": "+e.Message;Debug.LogWarning("[V10.3.4] "+status);}}
        static string Hash(string p){if(!File.Exists(p))return "";using(var s=File.OpenRead(p))using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(s)).Replace("-","").ToLowerInvariant();}
        static void RequireHash(string relative,string expected,string label){
            string path=Path.Combine(Directory.GetParent(Application.dataPath).FullName,relative);
            if(Hash(path)!=expected)throw new InvalidOperationException("SOURCE_REVIEW_REQUIRED: "+label+" differs from reviewed fingerprint. No observer attached. Review required.");
        }
        void FindBindings(){
            var managers=new List<LevelGamePlayManager>();
            foreach(var m in UnityEngine.Object.FindObjectsByType<LevelGamePlayManager>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))if(m&&m.isActiveAndEnabled&&m.gameObject.scene.isLoaded&&m.ActiveLevel&&m.LevelProgression&&m.LevelProgression.LevelManager==m)managers.Add(m);
            if(managers.Count!=1)throw new InvalidOperationException("Expected exactly one active manager with a loaded level; select manually. Found "+managers.Count);
            manager=managers[0];var maps=new List<SparkNativeCampaignMap>();
            foreach(var guid in AssetDatabase.FindAssets("t:SparkNativeCampaignMap")){var candidate=AssetDatabase.LoadAssetAtPath<SparkNativeCampaignMap>(AssetDatabase.GUIDToAssetPath(guid));if(SparkProgressionV103Observer.ValidateMap(manager,candidate))maps.Add(candidate);}
            if(maps.Count!=1)throw new InvalidOperationException("Expected exactly one approved map; select manually. Found "+maps.Count);
            map=maps[0];status="Unique live manager and reviewed map selected.";
        }
        void Arm(){
            if(!EditorApplication.isPlaying||!manager||!manager.isActiveAndEnabled||!manager.ActiveLevel||!SparkProgressionV103Observer.ValidateMap(manager,map))throw new InvalidOperationException("Live manager, active level and approved map required.");
            RequireHash(NativePath,NativeHash,"native evaluator hook");
            RequireHash(ObserverPath,ObserverHash,"V10.3.3 observer");
            RequireHash(LedgerPath,LedgerHash,"V10.3.3 ledger");
            RequireHash(WindowPath,WindowHash,"V10.3.3 policy window");
            foreach(var o in UnityEngine.Object.FindObjectsByType<SparkProgressionV103Observer>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(o)throw new InvalidOperationException("Existing V10.3 observer found. Remove via original window or exit/re-enter Play Mode.");
            if(!EditorUtility.DisplayDialog("Backed-up test profile required","Attach the original observer and restart the current level? This reloads the current layout; normal completion may update native progress. No forced completion.","Attach and restart","Cancel"))return;
            rows.Clear();starts=resets=completions=evaluations=dropped=0;pendingExport=false;restartRequested=false;session=Guid.NewGuid().ToString("N");
            try{
                SparkIdentityManager.GetOrCreate();watched=manager;ownedObject=new GameObject("Spark V10.3.4 Temporary Observer");observer=ownedObject.AddComponent<SparkProgressionV103Observer>();observer.Configure(watched,map);
                if(!observer.Bound)throw new InvalidOperationException(observer.Status);
                var ledger=observer.ReadLocalLedger();if(ledger==null)throw new InvalidOperationException("Offline guest ledger unavailable.");initialLedger=ledger.records.Count;
                // Subscribe AFTER Configure: snapshots see original observer callbacks first.
                watched.LevelStarted+=Started;watched.LevelReset+=Reset;watched.LevelCompleted+=Completed;watched.SparkV103EvaluatorCompleted+=Evaluated;
                armed=true;EditorApplication.update+=Tick;Capture("ATTACHED",watched.ActiveLevel);RequestRestart();
            }catch{Stop();throw;}
        }
        void Restart(){if(!armed||!watched||!observer||!observer.Bound)throw new InvalidOperationException("No bound test session.");if(EditorUtility.DisplayDialog("Replay current level","Restart current level on the same manager? Unsaved circuit work will be discarded.","Restart","Cancel"))RequestRestart();}
        void RequestRestart(){restartRequested=true;Capture("RESTART_REQUEST",watched.ActiveLevel);bool ok=watched.RestartLevel();Capture(ok?"RESTART_RETURN_TRUE":"RESTART_RETURN_FALSE",watched.ActiveLevel);status=ok?"Complete actual electrical objectives. Evidence exports automatically after evaluator completion.":"Restart failed. Inspect trace and native Console.";if(!ok||observer.Status!="Observed new attempt"){status+=" Observer: "+observer.Status;pendingExport=true;}}
        void Started(SparkLevelDefinition l){starts++;Capture("LEVEL_STARTED",l);}
        void Reset(SparkLevelDefinition l){resets++;Capture("LEVEL_RESET",l);}
        void Completed(SparkLevelDefinition l){completions++;Capture("MANAGER_COMPLETE",l);pendingExport=true;}
        void Evaluated(SparkLevelDefinition l){evaluations++;Capture("EVALUATOR_COMPLETE",l);pendingExport=true;}
        void Capture(string kind,SparkLevelDefinition l){try{if(rows.Count>=512){dropped++;return;}rows.Add(new Row{utc=DateTime.UtcNow.ToString("O"),kind=kind,levelId=l?l.LevelId:"",state=watched?watched.RuntimeState.ToString():"missing",managerId=watched?watched.GetInstanceID():0,observerId=observer?observer.GetInstanceID():0,index=watched?watched.ActiveLevelIndex:-1,observerStatus=observer?observer.Status:"missing",bound=observer&&observer.Bound,nativeEvents=observer?observer.nativeCompletionEvents:0,accepted=observer?observer.accepted:0,rejected=observer?observer.rejected:0,duplicate=observer?observer.duplicate:0,solveRevision=watched?watched.LastEvaluatedSolveRevision:-1,currentEvaluation=watched&&watched.HasCurrentElectricalEvaluation});}catch(Exception e){status="Trace snapshot failed: "+e.GetType().Name;}}
        void Tick(){if(!EditorApplication.isPlaying){Stop();return;}if(!watched||!observer||!observer.Bound){Capture("BINDING_LOST",null);Run(Export);Stop();return;}if(pendingExport){pendingExport=false;Run(Export);}Repaint();}
        void Export(){
            string dir=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Reports","SparkGlobalServices","NativeProgressionV103");Directory.CreateDirectory(dir);string suffix=DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,8)+".json";
            var r=new Report{session=session,starts=starts,resets=resets,managerCompletions=completions,evaluatorCompletions=evaluations,initialLedger=initialLedger,dropped=dropped,rows=rows.ToArray(),bound=observer&&observer.Bound,restartRequested=restartRequested,observerStatus=observer?observer.Status:"missing",observerNativeEvents=observer?observer.nativeCompletionEvents:0,accepted=observer?observer.accepted:0,rejected=observer?observer.rejected:0,duplicate=observer?observer.duplicate:0};
            r.decision=!r.bound?"BINDING_LOST":evaluations==0?"WAITING_FOR_EVALUATOR":r.accepted>0?"LOCAL_RECORD_OBSERVED":r.duplicate>0?"DUPLICATE_OBSERVED":"EVALUATOR_WITHOUT_ACCEPTED_RECORD";
            try{if(!r.bound)throw new InvalidOperationException("Observer not bound");var l=observer.ReadLocalLedger();if(l==null)throw new InvalidOperationException("Guest ledger unavailable");r.ledgerCount=l.records.Count;var ev=new Evidence{status=observer.Status,bound=true,nativeCompleted=observer.NativeCompletedCount,accepted=r.accepted,rejected=r.rejected,duplicate=r.duplicate,nativeCompletionEvents=r.observerNativeEvents,ledgerCount=r.ledgerCount,records=l.records.ToArray(),achievementIds=ProgressionV103Rules.Achievements(l)};r.evidenceFile="ProgressionEvidence_"+suffix;File.WriteAllText(Path.Combine(dir,r.evidenceFile),JsonUtility.ToJson(ev,true));}catch(Exception e){r.exportError=e.GetType().Name+": "+e.Message;r.decision="EVIDENCE_EXPORT_REVIEW";}
            string path=Path.Combine(dir,"CompletionRunner_"+suffix);File.WriteAllText(path,JsonUtility.ToJson(r,true));status=r.decision+"\n"+path;Debug.Log("[V10.3.4] "+status);
        }
        void Stop(){EditorApplication.update-=Tick;if(!ReferenceEquals(watched,null)){watched.LevelStarted-=Started;watched.LevelReset-=Reset;watched.LevelCompleted-=Completed;watched.SparkV103EvaluatorCompleted-=Evaluated;}armed=false;pendingExport=false;watched=null;if(ownedObject){if(EditorApplication.isPlaying)Destroy(ownedObject);else DestroyImmediate(ownedObject);}ownedObject=null;observer=null;}
    }
}
