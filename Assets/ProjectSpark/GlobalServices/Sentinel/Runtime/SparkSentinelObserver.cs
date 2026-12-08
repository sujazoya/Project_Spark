using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using ProjectSpark.Gameplay;
using ProjectSpark.GlobalServices.NativeProgression;
namespace ProjectSpark.GlobalServices.Sentinel
{
    // Explicit opt-in. Observes only; never calls completion, evaluation, solver or progress mutation APIs.
    [DisallowMultipleComponent]
    public sealed class SparkSentinelObserver : MonoBehaviour
    {
        [SerializeField] LevelGamePlayManager manager;
        [SerializeField] SparkNativeCampaignMap mapping;
        [SerializeField] bool retainLocalDiagnostics;
        LevelGamePlayManager subscribed;
        SparkLevelDefinition sessionLevel;
        string sessionId;
        double startedAt;
        bool startObserved, terminal;
        int evaluations;
        readonly List<SparkSentinelEvidence> records=new List<SparkSentinelEvidence>();
        public string Status{get;private set;}="Not initialized";
        public int Count=>records.Count;
        public SparkSentinelEvidence Latest=>records.Count>0?records[records.Count-1]:null;
        public string ExportJson()=>JsonUtility.ToJson(new Archive{records=records.ToArray()},true);
        [Serializable] sealed class Archive { public SparkSentinelEvidence[] records; }
        static string ArchivePath=>Path.Combine(Application.persistentDataPath,"SparkGuardianSentinel","local-diagnostics.json");
        void OnEnable()
        {
            if(!manager){Status="Manager not assigned";return;}
            subscribed=manager;
            subscribed.LevelStarted+=Started;
            subscribed.LevelReset+=ResetObserved;
            subscribed.LevelCompleted+=Completed;
            subscribed.LevelFailed+=Failed;
            subscribed.LevelEvaluationChanged+=Evaluated;
            if(manager.IsPlaying && manager.ActiveLevel) Begin(manager.ActiveLevel,false);
            Status="Observing native events / local only";
        }
        void OnDisable(){Detach();sessionId=null;sessionLevel=null;Status="Observer disabled";}
        void OnDestroy(){Detach();}
        void Detach()
        {
            if(ReferenceEquals(subscribed,null))return;
            subscribed.LevelStarted-=Started;subscribed.LevelReset-=ResetObserved;subscribed.LevelCompleted-=Completed;subscribed.LevelFailed-=Failed;subscribed.LevelEvaluationChanged-=Evaluated;subscribed=null;
        }
        void Begin(SparkLevelDefinition level,bool observed)
        {
            sessionLevel=level;sessionId=Guid.NewGuid().ToString("N");startedAt=Time.realtimeSinceStartupAsDouble;startObserved=observed;terminal=false;evaluations=0;
        }
        void Started(SparkLevelDefinition level)=>Safely(()=>Begin(level,true));
        void ResetObserved(SparkLevelDefinition level)=>Safely(()=>Begin(level,true));
        void Evaluated(SparkLevelDefinition level)
        {
            if(!terminal && sessionId!=null && sessionLevel==level && evaluations<int.MaxValue) evaluations++;
        }
        void Completed(SparkLevelDefinition level)=>Safely(()=>Capture(level,"COMPLETED"));
        void Failed(SparkLevelDefinition level,string ignored)=>Safely(()=>Capture(level,"FAILED"));
        void Safely(Action operation)
        {
            try{operation();}catch(Exception ex){Status="Diagnostic error: "+ex.GetType().Name;}
        }
        void Capture(SparkLevelDefinition level,string outcome)
        {
            if(!level||!subscribed)return;
            if(sessionId==null || sessionLevel!=level) Begin(level,false);
            if(terminal)return;
            terminal=true;
            var m=subscribed;
            var e=new SparkSentinelEvidence{sessionId=sessionId,levelId=level.LevelId,outcome=outcome,startObserved=startObserved,
                elapsedSeconds=Math.Max(0,Time.realtimeSinceStartupAsDouble-startedAt),evaluationEvents=evaluations,
                activeMatches=m.ActiveLevel==level,nativeSlot=m.ActiveLevelIndex,nativeCompleted=m.IsCompleted,
                currentEvaluation=m.HasCurrentElectricalEvaluation,evaluatorRevision=m.LastEvaluatedSolveRevision,
                targetCount=m.ActiveTargetCount,satisfiedCount=m.SatisfiedTargetCount,voltage=m.TargetVoltage,current=m.TargetCurrent,power=m.TargetPower,
                electricalFault=m.SourceShorted||m.TargetShorted||m.WrongConnection||m.Overloaded};
            if(m.CircuitSystem)e.topology=m.CircuitSystem.TopologyVersion;
            var solver=m.ElectricalSolver;
            if(solver){e.solveRevision=solver.CompletedSolveRevision;e.solverReady=solver.isActiveAndEnabled&&!solver.IsDirty&&!solver.IsSolving&&solver.LatestSolveResult!=null;
                if(solver.LatestSolveResult!=null)e.nodeCount=solver.LatestSolveResult.NodeCount;}
            var ids=new HashSet<string>(StringComparer.Ordinal);
            bool all=true;
            if(m.TargetResults!=null) foreach(var t in m.TargetResults){e.diagnosticTargetCount++;if(!t.satisfied||string.IsNullOrWhiteSpace(t.targetId)||!ids.Add(t.targetId))all=false;}
            e.targetEvidence=all&&e.diagnosticTargetCount>0;
            if(mapping){e.campaignId=mapping.campaignId;e.mappingFingerprint=mapping.approvedFingerprint;
                try{
                    var actual=NativeProjectionRules.Capture(m,out string campaign);
                    e.mappingValid=!string.IsNullOrEmpty(mapping.approvedFingerprint)&&mapping.approvedFingerprint==NativeProjectionRules.Fingerprint(mapping.campaignId,mapping.entries)&&NativeProjectionRules.Validate(mapping.campaignId,mapping.entries,campaign,actual,out _);
                    if(e.mappingValid)foreach(var row in mapping.entries)if(row.nativeIndex==e.nativeSlot&&row.stableId==e.levelId){e.catalogLevel=row.catalogLevel;break;}
                    e.mappingValid=e.mappingValid&&e.catalogLevel>0;
                }catch(Exception){e.mappingValid=false;}
            }
            if(Encoding.UTF8.GetByteCount(JsonUtility.ToJson(e))>SparkSentinelPolicy.MaxRecordBytes || !SparkSentinelPolicy.AddBounded(records,e)){Status="Invalid or duplicate diagnostic discarded";return;}
            Status=e.classification;
            if(retainLocalDiagnostics) Persist();
        }
        void Persist()
        {
            string path=ArchivePath;Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp=path+".tmp"; File.WriteAllText(temp,ExportJson(),new UTF8Encoding(false));
            // Previous archive remains intact if atomic replacement fails.
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }
    }
}
