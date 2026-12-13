#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using ProjectSpark.Gameplay;
using ProjectSpark.GlobalServices.NativeProgression;
using ProjectSpark.GlobalServices.NativeProgressionV103;
using ProjectSpark.GlobalServices.HealthV108;
namespace ProjectSpark.GlobalServices.HealthV1081
{
    [Serializable] public sealed class Evidence1081
    {
        public string schema="spark.health.native.v1081", authority="EDITOR_READ_ONLY_OBSERVATION", production="BLOCKED", remoteDelivery="BLOCKED", generatedUtc;
        public bool mapValidated, managerBound, nexusBound, serviceBound, foundationActive;
        public int levelStarts, levelResets, levelFailures, verifiedCompletions, rejectedCompletions, nexusOutcomes, serviceChanges, observerFaults;
        public FrameSummary frames; public NativeSnapshot native; public Snapshot foundation;
    }
    [DisallowMultipleComponent] public sealed class SparkHealthV1081Observer : MonoBehaviour
    {
        public static SparkHealthV1081Observer Active {get;private set;}
        readonly NativeRing ring=new NativeRing(); readonly FrameWindow frames=new FrameWindow();
        SparkNativeCampaignMap map; LevelGamePlayManager manager; SparkLevelDefinition attempt; int attemptNumber; float attemptStart; bool terminal=true, paused, focused=true, skipFrame=true, ownsFoundation;
        SparkGlobalServicesManager services; object workflow; MonoBehaviour panel; EventInfo changed; PropertyInfo request,stage; Guid nexusRequest; bool nexusTracked,nexusTerminal; float nexusStart;
        Type panelType; bool panelTypeSearched; float started,nextScan; int starts,resets,failures,verified,rejected,outcomes,serviceChanges,faults; bool mapValidated;
        public static bool StartLocal(SparkNativeCampaignMap approvedMap)
        {
            if(!Application.isEditor||!Application.isPlaying||Active)return false;
            var go=new GameObject("[Spark V10.8.1 local observer]");go.hideFlags=HideFlags.DontSave;DontDestroyOnLoad(go);
            var a=go.AddComponent<SparkHealthV1081Observer>();a.map=approvedMap;a.ownsFoundation=SparkHealthV108Monitor.Active==null&&SparkHealthV108Monitor.StartLocal();return true;
        }
        public static void StopLocal(){if(Active){var a=Active;a.Shutdown();Destroy(a.gameObject);}}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatic()=>Active=null;
        void Awake(){if(!Application.isPlaying||Active){enabled=false;return;}Active=this;started=Time.realtimeSinceStartup;focused=Application.isFocused;}
        int Seconds=>Math.Max(0,(int)(Time.realtimeSinceStartup-started));
        static int Duration(float start)=>Mathf.Clamp(Mathf.RoundToInt((Time.realtimeSinceStartup-start)*1000),0,3600000);
        void Emit(Kind kind,int level=0,int duration=0,int service=0,int state=0){ring.Add(new NativeRecord{kind=kind,seconds=Seconds,level=level,durationMs=duration,service=service,state=state});}
        void Guard(Action work){try{work();}catch{faults++;}}
        void Update()
        {
            if(Active!=this)return;
            if(paused||!focused||skipFrame){frames.Exclude();skipFrame=false;}else frames.Add(Time.unscaledDeltaTime*1000);
            if(Time.realtimeSinceStartup<nextScan)return;nextScan=Time.realtimeSinceStartup+1;
            Guard(Scan);
        }
        void OnApplicationPause(bool value){paused=value;skipFrame=true;}
        void OnApplicationFocus(bool value){focused=value;skipFrame=true;}
        void Scan()
        {
            // Only one active scene manager / workflow panel is accepted; ambiguous instances detach.
            var candidates=UnityEngine.Object.FindObjectsByType<LevelGamePlayManager>(FindObjectsSortMode.None);
            LevelGamePlayManager candidate=null;int n=0;foreach(var m in candidates)if(m.isActiveAndEnabled){candidate=m;n++;}
            if(n!=1||manager!=candidate){DetachManager();if(n==1&&SparkProgressionV103Observer.ValidateMap(candidate,map)){manager=candidate;mapValidated=true;manager.LevelStarted+=OnStart;manager.LevelReset+=OnReset;manager.LevelFailed+=OnFailed;manager.SparkV103EvaluatorCompleted+=OnVerified;}}
            var s=SparkGlobalServicesManager.Instance;if(services!=s){DetachServices();if(s){services=s;services.StateChanged+=OnService;}}
            ScanNexus();
        }
        int MapLevel(SparkLevelDefinition level)
        {
            if(!manager||!map||!level||manager.ActiveLevel!=level)return 0;
            foreach(var r in map.entries)if(r!=null&&r.nativeIndex==manager.ActiveLevelIndex&&r.stableId==level.LevelId)return r.catalogLevel;return 0;
        }
        void Begin(SparkLevelDefinition l,bool reset)
        {
            attempt=null;terminal=true;int number=MapLevel(l);if(number==0)return;
            attempt=l;attemptNumber=number;attemptStart=Time.realtimeSinceStartup;terminal=false;
            if(reset)resets++;else starts++;Emit(reset?Kind.LevelReset:Kind.LevelStart,number);
        }
        void OnStart(SparkLevelDefinition l)=>Guard(()=>Begin(l,false));
        void OnReset(SparkLevelDefinition l)=>Guard(()=>Begin(l,true));
        void OnFailed(SparkLevelDefinition l,string ignored)=>Guard(()=>{if(!terminal&&attempt==l&&MapLevel(l)==attemptNumber){terminal=true;failures++;Emit(Kind.LevelFailed,attemptNumber,Duration(attemptStart));}});
        void OnVerified(SparkLevelDefinition l)=>Guard(()=>{
            var m=manager;int number=MapLevel(l);bool observed=!terminal&&attempt==l&&number==attemptNumber&&number>0;terminal=true;
            if(!observed||!SparkProgressionV103Observer.ValidateMap(m,map)){rejected++;return;}
            var solver=m.ElectricalSolver;var progress=m.LevelProgression;
            bool ready=solver&&solver.isActiveAndEnabled&&!solver.IsDirty&&!solver.IsSolving&&solver.LatestSolveResult!=null;
            bool proof=m.TargetResults!=null;var ids=new HashSet<string>(StringComparer.Ordinal);
            if(proof)foreach(var t in m.TargetResults)if(!t.satisfied||string.IsNullOrWhiteSpace(t.targetId)||!ids.Add(t.targetId))proof=false;
            proof=proof&&ids.Count==m.ActiveTargetCount&&m.ActiveTargetCount>0&&m.SatisfiedTargetCount==m.ActiveTargetCount;
            bool complete=m.IsCompleted&&progress&&progress.LevelManager==m&&progress.IsCompleted(m.ActiveLevelIndex);
            bool fault=m.SourceShorted||m.TargetShorted||m.WrongConnection||m.Overloaded;
            if(!ProgressionV103Rules.MayRecord(true,observed,true,true,m.HasCurrentElectricalEvaluation,ready,complete,fault,proof)||!m.CircuitSystem||solver.CompletedSolveRevision<0){rejected++;return;}
            verified++;Emit(Kind.EvaluatorVerified,number,Duration(attemptStart));
        });
        void OnService(ServiceId id,ServiceState state)=>Guard(()=>{serviceChanges++;Emit(Kind.ServiceState,service:(int)id,state:(int)state);});
        void DetachManager(){if(!ReferenceEquals(manager,null)){manager.LevelStarted-=OnStart;manager.LevelReset-=OnReset;manager.LevelFailed-=OnFailed;manager.SparkV103EvaluatorCompleted-=OnVerified;}manager=null;mapValidated=false;terminal=true;attempt=null;}
        void DetachServices(){if(!ReferenceEquals(services,null))services.StateChanged-=OnService;services=null;}
        void ScanNexus()
        {
            // The Workflow property/type is internal; exact reviewed name, read-only reflection, Editor only.
            if(!panelTypeSearched){panelTypeSearched=true;foreach(var a in AppDomain.CurrentDomain.GetAssemblies()){panelType=a.GetType("ProjectSpark.SparkV5.Pro.SparkNexusPanel",false);if(panelType!=null)break;}}
            if(panelType==null)return;MonoBehaviour found=null;int n=0;foreach(var obj in UnityEngine.Object.FindObjectsByType(panelType,FindObjectsSortMode.None))if(obj is MonoBehaviour b&&b.isActiveAndEnabled){found=b;n++;}
            object w=null;if(n==1)w=found.GetType().GetProperty("Workflow",BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(found);
            if(ReferenceEquals(w,workflow)&&panel==found)return;DetachNexus();if(w==null||w.GetType().FullName!="ProjectSpark.SparkV5.Pro.SparkNexusWorkflow")return;
            var t=w.GetType();var ev=t.GetEvent("Changed");var r=t.GetProperty("RequestId");var st=t.GetProperty("Stage");if(ev==null||ev.EventHandlerType!=typeof(Action)||r==null||r.PropertyType!=typeof(Guid)||st==null||!st.PropertyType.IsEnum)return;
            workflow=w;panel=found;changed=ev;request=r;stage=st;try{changed.AddEventHandler(workflow,(Action)OnNexus);}catch{DetachNexus();throw;}
        }
        void OnNexus()=>Guard(()=>{
            if(workflow==null||!panel||!panel.isActiveAndEnabled)return;
            var id=(Guid)request.GetValue(workflow);string s=stage.GetValue(workflow).ToString();
            if(s=="Resolving"&&id!=Guid.Empty){nexusRequest=id;nexusTracked=true;nexusTerminal=false;nexusStart=Time.realtimeSinceStartup;return;}
            if(!nexusTracked||nexusTerminal||id!=nexusRequest)return;
            Kind k;switch(s){case "Succeeded":k=Kind.NexusSucceeded;break;case "Failed":k=Kind.NexusFailed;break;case "Cancelled":k=Kind.NexusCancelled;break;case "TimedOut":k=Kind.NexusTimedOut;break;case "Answered":k=Kind.NexusAnswered;break;case "Unknown":k=Kind.NexusUnknown;break;default:return;}
            nexusTerminal=true;outcomes++;Emit(k,duration:Duration(nexusStart));
        });
        void DetachNexus(){if(workflow!=null&&changed!=null)try{changed.RemoveEventHandler(workflow,(Action)OnNexus);}catch{faults++;}workflow=null;panel=null;changed=null;request=null;stage=null;nexusTracked=false;nexusTerminal=true;nexusRequest=Guid.Empty;}
        public Evidence1081 Capture()=>new Evidence1081{generatedUtc=DateTime.UtcNow.ToString("o"),mapValidated=mapValidated,managerBound=manager!=null,nexusBound=workflow!=null,serviceBound=services!=null,foundationActive=SparkHealthV108Monitor.Active!=null,levelStarts=starts,levelResets=resets,levelFailures=failures,verifiedCompletions=verified,rejectedCompletions=rejected,nexusOutcomes=outcomes,serviceChanges=serviceChanges,observerFaults=faults,frames=frames.Capture(),native=ring.Capture(),foundation=SparkHealthV108Monitor.Active?SparkHealthV108Monitor.Active.Capture():null};
        void Shutdown(){if(Active!=this)return;DetachManager();DetachNexus();DetachServices();Active=null;if(ownsFoundation)SparkHealthV108Monitor.StopLocal();}
        void OnDisable()=>Shutdown();void OnDestroy()=>Shutdown();
    }
}
#endif
