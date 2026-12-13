using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ProjectSpark.Gameplay;
using ProjectSpark.GlobalServices.Identity;
using ProjectSpark.GlobalServices.NativeProgression;
using UnityEngine;

namespace ProjectSpark.GlobalServices.NativeProgressionV103
{
    [DisallowMultipleComponent] public sealed class SparkProgressionV103Observer : MonoBehaviour
    {
        [SerializeField] LevelGamePlayManager manager;
        [SerializeField] SparkNativeCampaignMap map;
        [SerializeField] bool enableLocalLedger;
        static SparkProgressionV103Observer active;
        SparkIdentityManager identity;
        LevelGamePlayManager bound;
        SparkLevelProgression progress;
        EventInfo hook;
        Action<SparkLevelDefinition> handler;
        SparkLevelDefinition attemptLevel;
        string owner="", attempt="";
        bool terminal;
        public int accepted, rejected, duplicate, nativeCompletionEvents;
        public string Status { get; private set; }="Not observing";
        public bool Bound => bound && hook != null && active==this;
        public bool HookAvailable => manager && manager.GetType().GetEvent("SparkV103EvaluatorCompleted") != null;
        public bool MapReady => ValidateMap(manager,map);
        public int NativeCompletedCount { get { int n=0; if(!MapReady || !manager.LevelProgression) return 0; foreach(var row in map.entries) if(manager.LevelProgression.IsCompleted(row.nativeIndex)) n++; return n; } }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatic()=>active=null;
        public static bool ValidateMap(LevelGamePlayManager m,SparkNativeCampaignMap mapping)
        {
            try { return m && mapping && mapping.approvedFingerprint==ProgressionV103Rules.MapHash && NativeProjectionRules.Fingerprint(mapping.campaignId,mapping.entries)==mapping.approvedFingerprint && NativeProjectionRules.Validate(mapping.campaignId,mapping.entries,m.Campaign?m.Campaign.CampaignId:"",NativeProjectionRules.Capture(m,out _),out _); }
            catch { return false; }
        }
        public void Configure(LevelGamePlayManager m,SparkNativeCampaignMap mapping) { Detach(); manager=m; map=mapping; enableLocalLedger=true; if(isActiveAndEnabled) Attach(); }
        void OnEnable() { if(Application.isPlaying && enableLocalLedger) Attach(); }
        void Start() { if(Application.isPlaying && enableLocalLedger && !Bound) Attach(); }
        void OnDisable()=>Detach();
        void OnDestroy()=>Detach();
        string CurrentOwner()=>identity && SparkIdentityManager.Instance==identity ? ProgressionV103Rules.GuestOwner(identity.LocalGuestId,identity.CloudReady,identity.Busy,identity.CloudUid) : "";
        ProgressionV103Store Store(string scope)=>new ProgressionV103Store(Path.Combine(Application.persistentDataPath,"SparkNativeProgressionV103",Application.isEditor?"Editor":"Player"),scope,ProgressionV103Rules.MapHash);
        public LedgerV103 ReadLocalLedger() { var scope=CurrentOwner(); return string.IsNullOrEmpty(scope)||!MapReady ? null : Store(scope).Load(); }
        void Attach()
        {
            if(Bound) return;
            if(active && active!=this) {Status="Another observer active";return;}
            if(!Application.isPlaying || !enableLocalLedger || !MapReady || !manager.LevelProgression || manager.LevelProgression.LevelManager!=manager) {Status="Explicit manager + approved reviewed map required";return;}
            var ev=manager.GetType().GetEvent("SparkV103EvaluatorCompleted");
            if(ev==null || ev.EventHandlerType!=typeof(Action<SparkLevelDefinition>)) {Status="Reviewed evaluator hook missing";return;}
            identity=SparkIdentityManager.Instance;
            if(!identity) {Status="Existing identity manager required (initialize offline first)";return;}
            bound=manager; progress=manager.LevelProgression; hook=ev; handler=EvaluatorCompleted;
            try { hook.AddEventHandler(bound,handler); bound.LevelStarted+=Begin; bound.LevelReset+=Begin; bound.LevelFailed+=Failed; bound.LevelCompleted+=NativeCompleted; progress.ProgressReset+=Invalidate; identity.Changed+=IdentityChanged; active=this; Status="Observing future starts only / local guest evidence"; }
            catch(Exception ex) { Detach(); Status="Attach blocked: "+ex.GetType().Name; }
        }
        void Detach()
        {
            if(!ReferenceEquals(bound,null)) { try { if(hook!=null && handler!=null) hook.RemoveEventHandler(bound,handler); } catch(Exception ex) { Debug.LogWarning("V10.3 hook detach: "+ex.GetType().Name); } bound.LevelStarted-=Begin; bound.LevelReset-=Begin; bound.LevelFailed-=Failed; bound.LevelCompleted-=NativeCompleted; }
            if(!ReferenceEquals(progress,null)) progress.ProgressReset-=Invalidate;
            if(!ReferenceEquals(identity,null)) identity.Changed-=IdentityChanged;
            if(active==this) active=null; bound=null; progress=null; identity=null; hook=null; handler=null; Invalidate(); Status="Not observing";
        }
        void Begin(SparkLevelDefinition level) { Invalidate(); owner=CurrentOwner(); if(string.IsNullOrEmpty(owner)||!level) {Status="Identity unavailable or cloud session blocked";return;} attemptLevel=level; attempt=Guid.NewGuid().ToString("N"); terminal=false; Status="Observed new attempt"; }
        void Invalidate() { attemptLevel=null; attempt=""; owner=""; terminal=true; }
        void IdentityChanged() { if(!terminal && !string.IsNullOrEmpty(attempt) && CurrentOwner()!=owner) { Invalidate(); Status="Identity changed: start a new attempt"; } }
        void Failed(SparkLevelDefinition l,string reason)=>Invalidate();
        void NativeCompleted(SparkLevelDefinition l) { if(nativeCompletionEvents<int.MaxValue) nativeCompletionEvents++; }
        void EvaluatorCompleted(SparkLevelDefinition level)
        {
            try { Capture(level); } catch(Exception ex) { rejected++; Status="Evidence blocked: "+ex.GetType().Name; }
            finally { Invalidate(); }
        }
        void Capture(SparkLevelDefinition level)
        {
            var m=bound;
            if(!m || !level || !progress || !MapReady || m.LevelProgression!=progress || progress.LevelCount!=m.LevelCount) {rejected++;Status="Mapping / native progression mismatch";return;}
            NativeLevelBinding row=null; foreach(var r in map.entries) if(r.nativeIndex==m.ActiveLevelIndex && r.stableId==level.LevelId) {row=r;break;}
            var solver=m.ElectricalSolver; bool ready=solver && solver.isActiveAndEnabled && !solver.IsDirty && !solver.IsSolving && solver.LatestSolveResult!=null;
            var ids=new HashSet<string>(StringComparer.Ordinal); bool proof=m.TargetResults!=null;
            if(proof) foreach(var t in m.TargetResults) if(!t.satisfied || string.IsNullOrWhiteSpace(t.targetId) || !ids.Add(t.targetId)) proof=false;
            proof=proof && ids.Count==m.ActiveTargetCount && m.ActiveTargetCount>0 && m.SatisfiedTargetCount==m.ActiveTargetCount;
            bool fault=m.SourceShorted||m.TargetShorted||m.WrongConnection||m.Overloaded;
            bool same=!string.IsNullOrEmpty(owner)&&owner==CurrentOwner()&&attemptLevel==level&&m.ActiveLevel==level;
            bool complete=row!=null && m.IsCompleted && progress.IsCompleted(row.nativeIndex);
            if(!ProgressionV103Rules.MayRecord(Bound,!terminal&&!string.IsNullOrEmpty(attempt),same,row!=null,m.HasCurrentElectricalEvaluation,ready,complete,fault,proof) || !m.CircuitSystem) {rejected++;Status="Evaluator evidence insufficient / session changed";return;}
            var e=new CompletionV103{catalogLevel=row.catalogLevel,nativeIndex=row.nativeIndex,stableId=row.stableId,attemptId=attempt,topology=m.CircuitSystem.TopologyVersion,solveRevision=solver.CompletedSolveRevision,evaluatorRevision=m.LastEvaluatedSolveRevision,targetCount=m.ActiveTargetCount,satisfiedCount=m.SatisfiedTargetCount};
            if(!ProgressionV103Rules.EvidenceValid(e)) {rejected++;Status="Invalid electrical evidence";return;}
            var store=Store(owner);
            try
            {
                if(store.Append(e)) {accepted++;Status="Local objective completion recorded";} else {duplicate++;Status="Duplicate or incompatible record not added";}
            }
            catch(Exception ex)
            {
                rejected++; Status="Evidence blocked: "+ex.GetType().Name+" / "+store.LastStage+" / path length "+store.LastPathLength;
                Debug.LogWarning("[V10.3.3] "+Status);
            }
        }
    }
}
