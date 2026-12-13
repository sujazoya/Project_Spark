using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ProjectSpark.Electrical;
using ProjectSpark.Circuit;
using ProjectSpark.Measurement;
using UnityEngine;
using ProjectSpark.Gameplay;
using ProjectSpark.AI;
using ProjectSpark.AI.Tutorial;

namespace ProjectSpark.SparkV5.Pro
{
    [DisallowMultipleComponent]
    public sealed partial class SparkSuperAbilityDirector : MonoBehaviour
    {
        public static readonly string[] Commands = { "inspect mission", "preview wiring", "scan", "barrier", "swarm", "ascension", "reach", "retract", "takeoff", "fly", "land", "hover", "blueprint", "echo", "library", "zoom", "isolate", "reset view", "clear hologram", "auto on", "auto off", "assisted", "report", "status", "cancel", "inspect combo", "plan", "investigate", "history", "repeat", "electrical", "queue scan", "queue swarm", "queue investigate", "queue run", "queue status", "queue clear", "patrol", "deconstruct", "telekinesis preview", "manifest tool", "guardian", "memory", "memory save", "memory clear", "observe capture", "observe compare", "observe timeline", "observe watch", "observe clear", "mission audit", "predict resistor", "genesis series", "genesis parallel", "genesis divider", "genesis bridge", "genesis design", "genesis sweep", "genesis graph", "genesis audit", "genesis history", "genesis clear", "genesis self test", "genesis holo", "genesis demo", "genesis multiverse", "genesis save", "genesis load", "genesis forget", "infinity rc", "infinity rcdecay", "infinity rl", "infinity rldecay", "infinity diode", "infinity led", "infinity bjt", "infinity network", "infinity research", "infinity library", "infinity save", "infinity load", "infinity clear", "infinity self test", "trans ac", "trans step", "trans dc", "trans design", "trans fault open 1", "trans fault short 1", "trans research", "trans report", "trans mission", "trans save", "trans load", "trans forget", "trans self test", "motion plan", "motion right", "motion left", "motion auto", "motion dual", "motion status", "motion history", "motion cancel", "motion assembly preview", "motion assembly start", "overlord plan", "overlord add", "overlord remove", "overlord clear", "overlord run", "overlord auto", "overlord recall", "overlord status", "overlord report", "phoenix selected", "phoenix auto", "phoenix graph", "phoenix report", "phoenix plan", "phoenix verify", "phoenix history", "phoenix clear", "phoenix repair preview", "phoenix self test", "phoenix guardian", "creator divider", "creator led", "creator lowpass", "creator highpass", "creator auto", "creator compare", "creator pick 1", "creator pick 2", "creator pick 3", "creator verify", "creator transfer", "creator inventory", "creator report", "creator save", "creator load", "creator forget", "creator clear", "creator self test", "fusion phantom", "fusion apollo", "fusion atlas", "fusion prometheus", "fusion phoenix", "fusion aegis", "fusion auto survey", "fusion auto diagnose", "fusion auto reach", "fusion auto design", "fusion auto recover", "fusion auto safety", "fusion plan", "fusion status", "fusion history", "fusion cancel", "fusion self test", "field native plan", "field native approve", "field native status", "field native cancel", "field plan", "field open", "field add", "field next", "field lift", "field lower", "field left", "field right", "field forward", "field back", "field rotate", "field hold", "field release", "field auto", "field halt", "field status", "field close", "field self test", "chronos plan", "chronos freeze", "chronos resume", "chronos capture", "chronos record", "chronos stop record", "chronos rewind", "chronos forward", "chronos first", "chronos last", "chronos replay", "chronos reverse", "chronos pause", "chronos compare", "chronos trail", "chronos status", "chronos clear", "chronos self test", "chronos lab demo", "chronos lab capture", "chronos lab half", "chronos lab double", "chronos lab off", "chronos lab resistor double", "chronos lab undo", "chronos lab redo", "chronos lab baseline", "chronos lab compare", "chronos lab status", "chronos lab clear", "chronos lab self test", "spectrum plan", "spectrum xray", "spectrum layers", "spectrum voltage", "spectrum current", "spectrum power", "spectrum thermal", "spectrum thermal setup", "spectrum dna", "spectrum auto", "spectrum survey", "spectrum capture", "spectrum report", "spectrum compare", "spectrum status", "spectrum clear", "spectrum cancel", "spectrum self test", "matrix plan", "matrix capture", "matrix import", "matrix demo", "matrix fork", "matrix pick 1", "matrix pick 2", "matrix pick 3", "matrix source", "matrix resistor", "matrix solve", "matrix auto", "matrix compare", "matrix report", "matrix transfer", "matrix holo", "matrix cancel", "matrix clear", "matrix self test", "sentinel plan", "sentinel baseline", "sentinel selected", "sentinel scan", "sentinel auto", "sentinel stop", "sentinel guard on", "sentinel guard off", "sentinel zone add", "sentinel zone clear", "sentinel zone show", "sentinel threshold", "sentinel interval", "sentinel report", "sentinel history", "sentinel status", "sentinel clear", "sentinel self test", "sentinel acknowledge", "sentinel patrol", "sentinel physical plan", "sentinel physical approve", "sentinel physical status", "sentinel physical cancel", "forge plan", "forge inventory", "forge tools", "forge inspect", "forge manual", "forge assisted", "forge auto mode", "forge suggest", "forge approve", "forge auto", "forge pause", "forge resume", "forge cancel", "forge status", "forge history", "forge verify", "forge clear", "forge recover", "forge repair preview", "forge self test", "warp plan", "warp preview", "warp selected", "warp auto", "warp execute", "warp bookmark", "warp return", "warp land", "warp hover", "warp status", "warp history", "warp clear", "warp cancel", "warp self test", "warp portal", "warp height", "generator plan", "generator native plan", "generator native approve", "generator native status", "generator native cancel", "generator capture", "generator import", "generator matrix", "generator demo", "generator manifest", "generator auto", "generator next", "generator back", "generator assemble", "generator disassemble", "generator pause", "generator resume", "generator status", "generator report", "generator cancel", "generator clear", "generator self test", "prime plan", "prime native plan", "prime native approve", "prime native status", "prime native cancel", "prime goal", "prime goal diagnose", "prime goal experiment", "prime goal demonstrate", "prime goal design lowpass 1000", "prime add", "prime remove", "prime start", "prime next", "prime run", "prime pause", "prime resume", "prime recommend", "prime status", "prime report", "prime history", "prime export", "prime reconstruct", "prime cancel", "prime clear", "prime forget", "prime self test", "absolute plan", "absolute catalog", "absolute check", "absolute manual", "absolute assisted", "absolute automatic", "absolute recommend", "absolute add", "absolute remove", "absolute next", "absolute run", "absolute pause", "absolute resume", "absolute status", "absolute history", "absolute recover", "absolute cancel", "absolute stop all", "absolute clear", "absolute forget", "absolute native plan", "absolute native approve", "absolute native status", "absolute native cancel", "absolute self test", "context status", "context objectives", "context selection", "context operations", "context readiness", "context self test", "intent help", "intent self test", "selection self test", "workflow inspect", "workflow construct", "workflow next", "workflow status", "workflow clear", "workflow self test", "recovery status", "recovery inspect", "recovery construct", "recovery self test", "supervisor status", "supervisor inspect", "supervisor construct", "supervisor next", "supervisor run inspect", "supervisor run construct", "supervisor history", "supervisor self test" };
        [SerializeField] bool automatic;
        [SerializeField, Range(1,30)] float effectSeconds = 8;
        [SerializeField] Material effectMaterial;
        SparkProExecutive executive;
        SparkTelescopicArms arms;
        SparkV5FlightController flight;
        SparkProCharacter character;
        SparkEngineeringControlHub hub;
        SparkEngineeringDeviceOperator device;
        SparkNativeWireCinematic cinematic;
        SparkNativeWireDirector wire;
        SparkNativeWireAutoEngineer autoWire;
        SparkLabAutonomyAgent agent;
        SparkLabDemonstrationDirector demo;
        Coroutine effect;
        string activeMode="", stage="IDLE";
        float progress;
        Transform activeTarget;
        Material shellMaterial, sensorMaterial;
        public string TitanStage => stage;
        public float TitanProgress => progress;
        public string TitanActive => activeMode;
        public string TitanTarget => activeTarget ? activeTarget.name : queueTarget ? queueTarget.name : "None";
        public bool TitanCanCancel => SentinelPhysicalActive || NativeFieldActive || AbsoluteBusy || absoluteJobs.Count>0 || PrimeBusy || WarpActive || ForgeWatching || SentinelRunning || sentinelOverlay || FieldBusy || FusionBusy || MotionBusy || effect != null || pending != null || ownsArm || jobs.Count > 0 || queueRunner != null;
        static bool VisualCommand(string c) => c=="scan" || c=="swarm" || c=="ascension" || c=="barrier" || c=="blueprint" || c=="echo" || c=="inspect combo";
        readonly Queue<string> cognitiveHistory = new Queue<string>(16);
        string lastInspection="";
        Transform lastInspectionTarget;
        string missionEvidence="No mission evidence captured.";
        bool investigating;
        public string CognitiveTimeline => cognitiveHistory.Count==0 ? "No events" : string.Join(" > ", cognitiveHistory.ToArray());
        public string CognitiveLatest { get; private set; } = "Standby";
        void Trace(string message) {
            CognitiveLatest=message;
            if(cognitiveHistory.Count>=16)cognitiveHistory.Dequeue();
            cognitiveHistory.Enqueue(Time.unscaledTime.ToString("0.0")+"s "+message);
        }
        // SINGULARITY: bounded, read-only inspection jobs pinned to one layout and topology.
        const int QueueCapacity = 3;
        readonly Queue<string> jobs = new Queue<string>(QueueCapacity);
        Coroutine queueRunner;
        Transform queueTarget, queueLayout;
        LevelGamePlayManager queueManager;
        int queueTopology, queueTotal, queueDone;
        string electricalEvidence = "No electrical snapshot captured.";
        public string SingularityQueue => queueRunner != null ? "QUEUE " + (queueDone+1) + "/" + queueTotal : "QUEUE " + jobs.Count + "/" + QueueCapacity;
        public float SingularityProgress => queueRunner != null && queueTotal > 0 ? Mathf.Clamp01((queueDone + (effect != null || stage=="COMPLETED" ? progress : 0f)) / queueTotal) : jobs.Count>0 ? 0f : progress;
        bool QueueContextValid() {
            if(!Allowed || (arms && arms.IsActive) || (flight && flight.IsMoving) || !queueTarget || !queueLayout || !queueManager || executive.ActiveLevelManager != queueManager || Selected()!=queueTarget) return false;
            var loader=queueManager.LayoutLoader;
            return loader && loader.ActiveLayout && loader.ActiveLayout.transform==queueLayout &&
                queueTarget.IsChildOf(queueLayout) && queueManager.CircuitSystem && queueManager.CircuitSystem.TopologyVersion==queueTopology;
        }
        void ClearJobs() {
            jobs.Clear(); queueTarget=null; queueLayout=null; queueManager=null; queueTotal=0; queueDone=0;
        }
        void StopQueue() {
            if(queueRunner!=null){StopCoroutine(queueRunner);queueRunner=null;}
            ClearJobs();
        }
        string QueueBlocker(string command) {
            if(!Allowed || !isActiveAndEnabled)return "Safety / exam / native operation lock.";
            if((arms && arms.IsActive) || (flight && flight.IsMoving))return "Native arm or flight motion active.";
            if(automatic)return "Use Manual or Assisted mode for explicit queued jobs.";
            if(queueRunner!=null || effect!=null)return "Inspection running; finish or cancel first.";
            if(command=="queue run")return jobs.Count==0?"Queue is empty.":!QueueContextValid()?"Queue context changed; clear and rebuild.":"";
            if(jobs.Count>=QueueCapacity)return "Queue full (3 distinct jobs).";
            var t=Selected(); if(!t)return "Select an active level object.";
            if(jobs.Count>0 && !QueueContextValid())return "Queue context changed; clear and rebuild.";
            if(command=="queue scan" && jobs.Contains("scan") || command=="queue swarm" && jobs.Contains("swarm"))return "That inspection is already queued.";
            if(command=="queue investigate" && jobs.Count>0 && jobs.Contains(Plan(t)))return "That smart inspection is already queued.";
            var m=executive.ActiveLevelManager;
            return m && m.CircuitSystem && m.LayoutLoader && m.LayoutLoader.ActiveLayout ? "" : "Active circuit / layout unavailable.";
        }
        string AddJob(string command) {
            string reason=QueueBlocker(command);if(reason.Length>0)return status=reason;
            var t=Selected(); string job=command=="queue investigate"?Plan(t):command.Substring(6);
            if(jobs.Contains(job))return status="That inspection is already queued.";
            if(jobs.Count==0){queueTarget=t;queueManager=executive.ActiveLevelManager;queueLayout=queueManager.LayoutLoader.ActiveLayout.transform;queueTopology=queueManager.CircuitSystem.TopologyVersion;}
            StopPending();jobs.Enqueue(job);stage="QUEUED";progress=0;Trace("Queued "+job+" for "+t.name);
            return status=SingularityQueue+" | "+string.Join(" > ",jobs.ToArray())+". Run queue to execute.";
        }
        IEnumerator RunJobs() {
            yield return null;
            bool ok=true;
            while(jobs.Count>0){
                if(!QueueContextValid()){ok=false;break;}
                string job=jobs.Dequeue();investigating=true;missionEvidence=MissionEvidence();
                StartVisual(queueTarget,job);
                if(effect==null){ok=false;break;}
                while(effect!=null)yield return null;
                if(stage!="COMPLETED" || !QueueContextValid()){ok=false;break;}
                queueDone++;
            }
            int finished=queueDone;int total=queueTotal;
            queueRunner=null;ClearJobs();
            if(!ok){stage="STOPPED";progress=0;}
            Trace(ok?"Queue completed "+finished+"/"+total:"Queue stopped "+finished+"/"+total+": context / execution guard");status=CognitiveLatest;
        }
        string ElectricalEvidence(Transform target) {
            if(!Allowed || !target || !target.gameObject.activeInHierarchy || !executive.ActiveLevelManager)return "Electrical evidence unavailable or restricted.";
            var m=executive.ActiveLevelManager;var loader=m.LayoutLoader;
            if(!loader || !loader.ActiveLayout || !target.IsChildOf(loader.ActiveLayout.transform))return "Target outside active layout.";
            var snapshot=new NexusSnapshot(0,0,m,loader.ActiveLayout.transform,Array.Empty<NexusTarget>(),target);
            if(!snapshot.Level)return "No authored level loaded.";
            return "Snapshot | Level "+snapshot.Level.LevelNumber+" | "+target.name+" | topology "+snapshot.Topology+
                " | "+(snapshot.SolveRevision<0?"No current solve revision":"Solve revision "+snapshot.SolveRevision)+"\n"+
                snapshot.Telemetry+"\nEvaluator: "+snapshot.Objectives+(string.IsNullOrEmpty(snapshot.Fault)?"":" | Warning: "+snapshot.Fault)+
                "\nRead-only native telemetry; not a new measurement. Values can change after this snapshot.";
        }
        string NamedElectrical(string name) {
            if(!Allowed || !executive.ActiveLevelManager)return "Electrical evidence unavailable or restricted.";
            var loader=executive.ActiveLevelManager.LayoutLoader;
            if(!loader || !loader.ActiveLayout)return "Load a campaign level.";
            Transform match=null;
            foreach(var item in loader.ActiveLayout.GetComponentsInChildren<SparkSelectable>(false)){
                if(!item || !string.Equals(item.name,name,StringComparison.OrdinalIgnoreCase))continue;
                if(match && match!=item.transform)return "Ambiguous exact object name; select the intended component.";
                match=item.transform;
            }
            return match?ElectricalEvidence(match):"No exact selectable object name found. Select a component or use its exact scene name.";
        }
        string MissionEvidence() {
            if(!Allowed || !executive.ActiveLevelManager)return "Mission evidence unavailable or restricted.";
            var context=SparkAILevelContext.Capture(executive.ActiveLevelManager);
            if(!context.Definition || !context.Layout)return "No authored mission loaded.";
            if (!context.Manager.HasCurrentElectricalEvaluation)
                return "Level " + context.Definition.LevelNumber + " | " + context.Definition.TargetCount +
                    " authored objectives await a current official evaluation.";
            int passed = context.Manager.SatisfiedTargetCount;
            int diagnosticPasses = 0;
            int unknown = 0;
            string next = null;
            foreach(var objective in context.Definition.Targets){
                if(objective==null)continue;
                bool? state=context.Status(objective);
                if(state==true)diagnosticPasses++;
                else if(state==false)next ??= SparkAILevelContext.TargetName(objective);
                else unknown++;
            }
            // Diagnostic component checks can succeed before the evaluator reaches its target pass.
            if (!context.Manager.HasValidPowerSource || diagnosticPasses != passed)
            {
                next = context.Manager.LastEvaluationMessage;
                unknown = 0;
            }
            int pendingCount = Mathf.Max(0, context.Manager.ActiveTargetCount - passed - unknown);
            return $"Level {context.Definition.LevelNumber} | evaluator passed {passed}, pending {pendingCount}, " +
                $"unverified {unknown} | next pending: {(string.IsNullOrWhiteSpace(next) ? "None" : next.TrimEnd('.'))}. " +
                "Official evaluator status.";
        }
        string Plan(Transform target) {
            if(!target)return "Select an active level object.";
            int count=0;
            foreach(var r in target.GetComponentsInChildren<Renderer>(false))if(r && r.enabled && !(r is LineRenderer) && !(r is ParticleSystemRenderer))count++;
            return count>4 ? "inspect combo" : "scan";
        }
        string PlanText() {
            if(!Allowed)return "Planning restricted by safety / exam / native operation.";
            var t=Selected();return MissionEvidence()+"\n"+(t?"Target: "+t.name+" | proposed: "+Plan(t)+" | geometry inspection + available native telemetry; no circuit changes.":"Select a component to plan an inspection.");
        }
        public string TitanRecommendation => !Allowed ? "Safety / native operation lock." : jobs.Count>0 && queueRunner==null ? "Queue ready; review and run." : Selected() ? "Inspect geometry + read native telemetry." : "Select an active level component.";
        GameObject visual;
        Material ownedMaterial;
        [SerializeField, Range(1,6)] int swarmCount=3;
        [SerializeField] bool assisted;
        string report="No inspection completed.";
        Transform pendingTarget;
        Coroutine pending;
        bool ownsArm;
        float nextAuto;
        string status = "Idle";
        readonly List<Vector3> history = new List<Vector3>(16);
        public string Status => status;
        public bool Automatic => automatic;
        public string OmegaMode => automatic ? "AUTO AI" : assisted ? "ASSISTED" : "MANUAL";
        public bool OmegaVisualActive => FieldBusy || FusionBusy || effect != null || motionRoutine != null;
        public bool OmniscienceWatching => effect != null && activeMode == "observe watch";
        public string OmniscienceSelection { get { var t = Selected(); return t ? t.name : "None"; } }
        public int OmniscienceCount => executive && !executive.ExamMode && ObservationContext(out var m,out var layout) && ObservationScope(m,layout) ? observations.Count : 0;
        public string OmegaBlocker(string command, bool canScopeEngineeringAuto = false) {
            if(IntelligenceSupervisorCommand(command))return SupervisorCommandBlocker(command,canScopeEngineeringAuto);
            if(IntelligenceIntentCommand(command))return IntelligenceContextBlocker();
            if(IntelligenceContextCommand(command))return IntelligenceContextBlocker();
            if(SentinelPhysicalActive&&!SentinelPhysicalAllowedCommand(command))return "SENTINEL physical patrol owns native flight; cancel or wait.";
            if(NativeFieldCommand(command))return NativeFieldBlocker(command);
            if(NativeFieldActive)return command is "cancel" or "status" ? "" : "Native TELEKINETIC stock operation owns Spark.";
            if(AbsoluteCommand(command))return AbsoluteBlocker(command);
            if(AbsoluteBusy && command!="cancel" && command!="status")return "ABSOLUTE queue active; finish or cancel first.";
            if(PrimeCommand(command))return PrimeBlocker(command);
            if(PrimeBusy && command!="cancel" && command!="status")return "PRIME plan active; finish or cancel first.";
            if(GeneratorCommand(command))return GeneratorBlocker(command);
            if(GeneratorActive && command!="cancel" && command!="status")return "GENERATOR projection active; cancel before another ability.";
            if(WarpCommand(command))return WarpBlocker(command);
            if(WarpActive && command!="cancel" && command!="status")return "WARP owns native flight; cancel or wait.";
            if(ForgeCommand(command))return ForgeBlocker(command);
            if(SentinelCommand(command))return SentinelBlocker(command);
            if(ChronosCommand(command))return ChronosBlocker(command);
            if(FieldCommand(command))return FieldBlocker(command);
            if(FieldBusy && command!="cancel" && command!="status")return "TELEKINETIC field active; close it first.";
            if(SpectrumCommand(command))return SpectrumBlocker(command);
            if(SpectrumActive && command!="cancel" && command!="status")return "SPECTRUM scan active; finish or cancel first.";
            if(MatrixCommand(command))return MatrixBlocker(command);
            if(MatrixActive && command!="cancel" && command!="status")return "MATRIX projection active; finish or cancel first.";
            if(FusionCommand(command))return FusionBlocker(command);
            if(FusionBusy && command!="cancel" && command!="status")return "OMNIPOTENCE protocol active; finish or cancel first.";
            if(CreatorCommand(command))return CreatorBlocker(command);
            if(PhoenixCommand(command))return PhoenixBlocker(command);
            if(OverlordCommand(command))return OverlordBlocker(command);
            if(OverlordActive && command!="cancel" && command!="status" && command!="auto off")return "OVERLORD fleet active; recall or cancel first.";
            if(MotionCommand(command))return MotionBlocker(command);
            if(MotionBusy && command!="cancel" && command!="status")return "QUANTUM MOTION owns the original hand; finish or cancel first.";
            if (command == "cancel" || command == "auto off" || command=="queue clear") return "";
            if(TransCommand(command))return TransBlocker(command);
            if(InfinityCommand(command))return InfinityBlocker(command);
            if(GenesisCommand(command))return GenesisBlocker(command);
            if(GenesisPresentationActive && command!="status" && command!="report" && command!="history" && command!="queue status" && command!="electrical" && command!="plan")return "GENESIS presentation active; finish or cancel first.";
            if(OmniCommandName(command))return OmniBlocker(command);
            if(OmniscienceWatching && command!="hover" && command!="land" && command!="status" && command!="report" && command!="history" && command!="queue status" && command!="electrical" && command!="plan")return "Observation active; finish or cancel first.";
            if(QuantumVisual(command) || QuantumControl(command))return QuantumBlocker(command);
            if(QuantumActive && command!="status" && command!="report" && command!="history" && command!="queue status" && command!="electrical" && command!="plan")return "Quantum operation active; finish or cancel first.";
            if(command=="history" || command=="report" || command=="queue status")return executive && executive.ExamMode?"Restricted during examination.":"";
            if(command=="status")return "";
            if (!executive || !isActiveAndEnabled) return "Ability director unavailable.";
            if (command == "assisted") return "";
            if (!Allowed) return "Safety / exam / native operation lock.";
            if(command.StartsWith("queue ",StringComparison.Ordinal))return QueueBlocker(command);
            if(command=="auto on" && (jobs.Count>0 || queueRunner!=null))return "Clear or complete the queue first.";
            if(queueRunner!=null && command!="electrical" && command!="plan")return "Queued inspection running; finish or cancel first.";
            if ((VisualCommand(command) || command=="investigate" || command=="repeat") && effect != null) return "Visual operation active; finish or cancel first.";
            bool needsTarget = command == "electrical" || command == "investigate" || command == "repeat" || command == "inspect combo" || command == "scan" || command == "swarm" || command == "barrier" || command == "blueprint" || command == "echo" || command == "reach" || command == "fly";
            if (needsTarget && !Selected()) return "Select an active level object.";
            if(command=="repeat" && (lastInspectionTarget!=Selected() || string.IsNullOrEmpty(lastInspection)))return "No completed inspection for this selected target.";
            if (command == "echo" && history.Count < 2) return "Need two recorded positions.";
            if (effect!=null && (command=="reach" || command=="takeoff" || command=="fly"))return "Inspection active; finish or cancel first.";
            if (command == "reach" && (!arms || !arms.IsBound || arms.IsActive || (flight && flight.IsMoving))) return "Native arm unavailable or busy.";
            if (command == "retract" && (!arms || !ownsArm)) return "No ability-owned arm.";
            if ((command == "takeoff" || command == "fly" || command == "hover" || command == "land") && (!flight || (arms && arms.IsActive))) return "Flight unavailable or arms active.";
            if ((command == "library" || command == "zoom" || command == "isolate" || command == "reset view" || command == "clear hologram") && !executive.Hologram) return "Hologram unavailable.";
            return "";
        }
        // QUANTUM: isolated geometry powers and read-only multi-target survey.
        const string QuantumMemoryKey = "ProjectSpark.TitanV7.Observation";
        string quantumLast = "No completed Quantum operation.";
        bool quantumHasResult;
        static bool QuantumVisual(string c) => c=="patrol" || c=="deconstruct" || c=="telekinesis preview" || c=="manifest tool";
        static bool QuantumControl(string c) => c=="guardian" || c=="memory" || c=="memory save" || c=="memory clear";
        bool QuantumActive => effect!=null && QuantumVisual(activeMode);
        string QuantumBlocker(string c) {
            if(c=="memory clear")return "";
            if(!executive || !isActiveAndEnabled || executive.ExamMode)return "Unavailable during examination or inactive AI.";
            if(c=="guardian" || c=="memory")return "";
            if(c=="memory save")return QuantumActive || !quantumHasResult ? "Complete a Quantum observation first." : "";
            if(!Allowed || (arms && arms.IsActive) || (flight && flight.IsMoving))return "Safety / native motion lock.";
            if(effect!=null || queueRunner!=null || jobs.Count>0)return "Finish or cancel current operation / queue first.";
            var m=executive.ActiveLevelManager;
            if(!m || !m.CircuitSystem || !m.LayoutLoader || !m.LayoutLoader.ActiveLayout)return "Load an active circuit layout.";
            if(c!="patrol" && !Selected())return "Select an active level object.";
            return "";
        }
        string QuantumCommand(string c) {
            string blocker=QuantumBlocker(c);if(blocker.Length>0)return status=blocker;
            if(c=="guardian")return "Guardian snapshot | warning: "+(executive.SuperAbilityWarning?"ACTIVE":"not reported")+" | native operation: "+(NativeBusy?"busy":"not reported busy")+" | own visual: "+(effect!=null?activeMode:"idle")+". Read-only status; not a physical shield.";
            if(c=="memory clear") { PlayerPrefs.DeleteKey(QuantumMemoryKey);PlayerPrefs.Save();return status="Saved Quantum observation cleared."; }
            if(c=="memory")return "Current session: "+quantumLast+"\nSaved historical observation: "+PlayerPrefs.GetString(QuantumMemoryKey,"None")+". Not current electrical evidence.";
            if(c=="memory save") { PlayerPrefs.SetString(QuantumMemoryKey,quantumLast);PlayerPrefs.Save();return status="Latest completed Quantum observation saved locally."; }
            if(!LineMaterial())return status="No effect shader available; assign a URP material.";
            var m=executive.ActiveLevelManager;var layout=m.LayoutLoader.ActiveLayout.transform;var target=Selected();
            var targets=new List<Transform>();
            var sources=new List<MeshFilter>();
            if(c=="patrol"){
                int limit=Application.isMobilePlatform?3:6;
                foreach(var item in layout.GetComponentsInChildren<SparkSelectable>(false)){
                    if(!item || targets.Contains(item.transform))continue;
                    var r=item.GetComponentInChildren<MeshRenderer>(false);
                    if(!r || !r.enabled)continue;
                    targets.Add(item.transform);if(targets.Count>=limit)break;
                }
                if(targets.Count==0)return status="No active selectable mesh targets for survey.";
            }else if(c!="manifest tool"){
                int limit=Application.isMobilePlatform?6:12;
                foreach(var mf in target.GetComponentsInChildren<MeshFilter>(false)){
                    if(!mf || !mf.sharedMesh)continue;
                    var r=mf.GetComponent<MeshRenderer>();if(!r || !r.enabled)continue;
                    sources.Add(mf);if(sources.Count>=limit)break;
                }
                if(sources.Count==0)return status="No static mesh available for isolated projection.";
            }
            StopPending();ClearVisual();activeMode=c;activeTarget=target;stage="QUANTUM PREPARE";progress=0;
            Trace("Quantum start: "+c);
            effect=StartCoroutine(QuantumRun(c,m,layout,m.CircuitSystem.TopologyVersion,target,targets,sources));
            return status=c+" started; geometry only. No live component movement or circuit edits.";
        }
        bool QuantumContext(LevelGamePlayManager m,Transform layout,int topology,Transform selection){
            return Allowed && m && executive.ActiveLevelManager==m && layout && m.LayoutLoader && m.LayoutLoader.ActiveLayout &&
                m.LayoutLoader.ActiveLayout.transform==layout && m.CircuitSystem && m.CircuitSystem.TopologyVersion==topology &&
                Selected()==selection && !(arms && arms.IsActive) && !(flight && flight.IsMoving);
        }
        IEnumerator QuantumRun(string mode,LevelGamePlayManager m,Transform layout,int topology,Transform selection,List<Transform> targets,List<MeshFilter> sources){
            yield return null;
            if(!QuantumContext(m,layout,topology,selection) || (mode!="patrol" && !selection)){
                effect=null;activeMode="";activeTarget=null;progress=0;stage="STOPPED";status="Quantum context changed before launch.";Trace(status);yield break;
            }
            visual=new GameObject("Spark QUANTUM - "+mode);visual.transform.SetParent(transform,false);
            int visited=0;bool completed=false;float elapsed=0;
            if(mode=="patrol"){
                var drone=Drone(0).transform;drone.position=transform.position+Vector3.up*.2f;
                var beam=Line(2,.025f);beam.sharedMaterial=Sensor();beam.enabled=false;
                float leg=4f;float total=targets.Count*leg+3f;
                var visitedTargets=new bool[targets.Count];
                while(elapsed<total && QuantumContext(m,layout,topology,selection)){
                    int i=Mathf.Min(targets.Count-1,(int)(elapsed/leg));bool recall=elapsed>=targets.Count*leg;
                    var t=targets[i];if(!recall && (!t || !t.gameObject.activeInHierarchy || !t.IsChildOf(layout)))break;
                    Vector3 point=recall?transform.position+Vector3.up*.2f:t.position;
                    Vector3 desired=recall?point:point+Vector3.up*.65f+Vector3.right*.35f;
                    drone.position=Vector3.MoveTowards(drone.position,desired,4f*Time.unscaledDeltaTime);
                    Vector3 facing=point-drone.position;if(facing.sqrMagnitude>.001f)drone.rotation=Quaternion.LookRotation(facing);
                    beam.enabled=!recall;if(!recall){beam.SetPosition(0,drone.position);beam.SetPosition(1,point);
                        if(Vector3.Distance(drone.position,desired)<.15f && !visitedTargets[i]){visitedTargets[i]=true;visited++;}}
                    stage=recall?"PATROL RECALL":"PATROL "+(i+1)+"/"+targets.Count;
                    progress=Mathf.Clamp01(elapsed/total);elapsed+=Time.unscaledDeltaTime;yield return null;
                }
                completed=elapsed>=total && QuantumContext(m,layout,topology,selection);
                if(completed){quantumLast="Drone survey visited "+visited+"/"+targets.Count+" selectable geometry targets; recall reached: "+(Vector3.Distance(drone.position,transform.position+Vector3.up*.2f)<.15f?"yes":"no")+"; layout "+layout.name+". No physical patrol or electrical measurements.";}
            }else if(mode=="manifest tool"){
                var beam=Line(2,.035f);beam.sharedMaterial=Sensor();var ring=Line(33,.025f);ring.sharedMaterial=Sensor();
                float total=Mathf.Clamp(effectSeconds,4,12);
                while(elapsed<total && selection && QuantumContext(m,layout,topology,selection)){
                    Vector3 p=selection.position;beam.SetPosition(0,transform.position);beam.SetPosition(1,p);
                    float radius=.3f+.08f*Mathf.Sin(elapsed*5);
                    for(int i=0;i<33;i++){float a=i*Mathf.PI*2/32;ring.SetPosition(i,p+new Vector3(Mathf.Cos(a)*radius,.08f,Mathf.Sin(a)*radius));}
                    stage="TOOL / POINTER";progress=Mathf.Clamp01(elapsed/total);elapsed+=Time.unscaledDeltaTime;yield return null;
                }
                completed=elapsed>=total && selection && QuantumContext(m,layout,topology,selection);
                if(completed)quantumLast="Projected optical pointer on "+selection.name+". Visual instrument only.";
            }else{
                var proxies=new List<Transform>();var positions=new List<Vector3>();var rotations=new List<Quaternion>();var offsets=new List<Vector3>();
                // Reuse meshes only: no cloning gameplay behaviours, colliders, materials or terminals.
                foreach(var mf in sources){if(!mf || !mf.sharedMesh)continue;
                    var go=new GameObject("Quantum mesh projection",typeof(MeshFilter),typeof(MeshRenderer));go.layer=2;
                    // Root-level world scale is preserved while parenting to the effect root.
                    go.transform.position=mf.transform.position;go.transform.rotation=mf.transform.rotation;go.transform.localScale=mf.transform.lossyScale;
                    go.transform.SetParent(visual.transform,true);go.GetComponent<MeshFilter>().sharedMesh=mf.sharedMesh;
                    var renderer=go.GetComponent<MeshRenderer>();var mats=new Material[Mathf.Max(1,mf.sharedMesh.subMeshCount)];for(int j=0;j<mats.Length;j++)mats[j]=Sensor();renderer.sharedMaterials=mats;
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
                    proxies.Add(go.transform);positions.Add(go.transform.position);rotations.Add(go.transform.rotation);
                    Vector3 dir=go.transform.position-selection.position;
                    if(dir.sqrMagnitude<.001f){float angle=proxies.Count*2.39996f;dir=new Vector3(Mathf.Cos(angle),.3f,Mathf.Sin(angle));}
                    offsets.Add(dir.normalized*.45f);
                }
                var beam=Line(2,.025f);beam.sharedMaterial=Sensor();float total=Mathf.Clamp(effectSeconds,4,12);
                while(elapsed<total && proxies.Count>0 && selection && QuantumContext(m,layout,topology,selection)){
                    float p=Mathf.Clamp01(elapsed/total),amount=Mathf.Sin(p*Mathf.PI);Vector3 lift=Vector3.up*(.07f+amount*.7f);
                    for(int i=0;i<proxies.Count;i++){
                        proxies[i].position=positions[i]+lift+(mode=="deconstruct"?offsets[i]*amount:Vector3.zero);
                        proxies[i].rotation=mode=="telekinesis preview"?Quaternion.AngleAxis(amount*50f,Vector3.up)*rotations[i]:rotations[i];
                        if(mode=="telekinesis preview")proxies[i].position=selection.position+lift+Quaternion.AngleAxis(amount*50f,Vector3.up)*(positions[i]-selection.position);
                    }
                    beam.SetPosition(0,transform.position);beam.SetPosition(1,selection.position+lift);
                    stage=mode=="deconstruct"?"PROJECTION / EXPLODE":"PROJECTION / LIFT";progress=p;elapsed+=Time.unscaledDeltaTime;yield return null;
                }
                completed=elapsed>=total && selection && QuantumContext(m,layout,topology,selection);
                if(completed)quantumLast=mode+": "+proxies.Count+" static mesh projections of "+selection.name+"; original geometry and circuit unchanged.";
            }
            if(completed){quantumHasResult=true;report=quantumLast;missionEvidence=MissionEvidence();electricalEvidence="No electrical snapshot captured by this Quantum operation.";}
            Trace(completed?"Quantum completed: "+mode:"Quantum stopped by context guard");
            ClearVisual();effect=null;activeMode="";activeTarget=null;progress=completed?1:0;stage=completed?"COMPLETED":"STOPPED";status=completed?quantumLast:"Quantum operation stopped; context changed.";
        }
        // OMNISCIENCE: bounded session observations, not a circuit simulator or replay engine.
        const int ObservationCapacity = 12;
        sealed class Observation {
            public Transform Target;
            public SparkElectricalComponent Electrical;
            public string Name, Telemetry, Objectives, Fault;
            public int Topology, Solve;
            public float Time, Voltage, Current, Power;
            public bool HasNumbers;
        }
        readonly List<Observation> observations = new List<Observation>(ObservationCapacity);
        Transform observationLayout;
        LevelGamePlayManager observationManager;
        static bool OmniCommandName(string c) => c=="observe capture" || c=="observe compare" || c=="observe timeline" || c=="observe watch" || c=="observe clear" || c=="mission audit" || c=="predict resistor" || c.StartsWith("what if ",StringComparison.Ordinal);
        bool ObservationContext(out LevelGamePlayManager m,out Transform layout) {
            m=executive?executive.ActiveLevelManager:null;layout=null;
            if(!m || !m.ActiveLevel || !m.CircuitSystem || !m.LayoutLoader || !m.LayoutLoader.ActiveLayout)return false;
            layout=m.LayoutLoader.ActiveLayout.transform;return layout;
        }
        bool ObservationScope(LevelGamePlayManager m,Transform layout) => observationManager==m && observationLayout==layout;
        string OmniBlocker(string c) {
            if(!executive || !isActiveAndEnabled || executive.ExamMode)return "Observation unavailable during examination or inactive AI.";
            if(c=="observe clear")return OmniscienceWatching?"Finish or cancel observation first.":"";
            if(!Allowed)return "Safety / native operation lock.";
            if(!ObservationContext(out var m,out var layout))return "Load an active campaign circuit.";
            if(c=="observe timeline")return ObservationScope(m,layout) && observations.Count>0?"":"No observations for this layout.";
            if(c=="observe compare") {
                var selected=Selected();int count=0;
                if(selected && ObservationScope(m,layout))foreach(var o in observations)if(o.Target==selected)count++;
                return count>=2?"":"Capture two observations of this selected target first.";
            }
            if(c=="mission audit")return "";
            if(!Selected())return "Select an active level object.";
            if(c=="predict resistor" || c.StartsWith("what if ",StringComparison.Ordinal))return Selected().GetComponentInParent<SparkResistor>()?"":"Select a resistor for the ideal-resistor calculation.";
            if(c=="observe watch" && (effect!=null || queueRunner!=null || jobs.Count>0 || (arms && arms.IsActive) || (flight && flight.IsMoving)))return "Finish or cancel active inspection, queue or motion first.";
            return "";
        }
        static bool OmniFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        Observation CaptureObservation(LevelGamePlayManager m,Transform layout,Transform target) {
            if(!Allowed || !m || !layout || !target || !target.gameObject.activeInHierarchy || !target.IsChildOf(layout))return null;
            var snap=new NexusSnapshot(0,0,m,layout,Array.Empty<NexusTarget>(),target);
            if(!snap.Level)return null;
            var o=new Observation { Target=target,Name=target.name,Time=UnityEngine.Time.unscaledTime,Topology=snap.Topology,Solve=snap.SolveRevision,Telemetry=snap.Telemetry,Objectives=snap.Objectives,Fault=snap.Fault };
            // Use structured native fields only for component readings, not meter/terminal text.
            var e=target.GetComponentInParent<SparkElectricalComponent>();var solver=m.ElectricalSolver;
            if(e && e.ElectricalEnabled && !target.GetComponent<SparkTerminal>() && !target.GetComponentInParent<SparkMultimeter>() && snap.SolveRevision>=0 && solver && !solver.IsDirty && !solver.IsSolving && solver.LatestSolveResult!=null && solver.CompletedSolveRevision==snap.SolveRevision && solver.ElectricalComponents.Contains(e)) {
                var state=e.ElectricalState;
                if(state.Conduction!=SparkConductionState.Unknown && OmniFinite(state.Voltage) && OmniFinite(state.Current) && OmniFinite(state.Power)) {
                    o.HasNumbers=true;o.Electrical=e;o.Voltage=state.Voltage;o.Current=state.Current;o.Power=state.Power;
                }
            }
            if(!ObservationScope(m,layout)){observations.Clear();observationManager=m;observationLayout=layout;}
            if(observations.Count>=ObservationCapacity)observations.RemoveAt(0);
            observations.Add(o);return o;
        }
        static string ObservationText(Observation o) => o.Time.ToString("0.0",CultureInfo.InvariantCulture)+"s | "+o.Name+" | topology "+o.Topology+" | "+(o.Solve<0?"solve unavailable":"solve "+o.Solve)+" | "+o.Telemetry+" | "+o.Objectives+(string.IsNullOrEmpty(o.Fault)?"":" | Warning: "+o.Fault);
        string CompareObservations(Transform t) {
            Observation a=null,b=null;
            for(int i=observations.Count-1;i>=0;i--){var o=observations[i];if(o.Target!=t)continue;if(b==null)b=o;else{a=o;break;}}
            if(a==null || b==null)return "Capture two observations of the selected target first.";
            string result="Historical comparison (not a new measurement):\nBefore: "+ObservationText(a)+"\nAfter: "+ObservationText(b);
            if(a.Topology!=b.Topology)result+="\nTopology changed; differences are descriptive, not causal proof.";
            if(a.Solve==b.Solve && a.Solve>=0)result+="\nSame solve revision; these are not independent solves.";
            if(a.HasNumbers && b.HasNumbers && a.Electrical && a.Electrical==b.Electrical)result+=$"\nDelta of signed native fields: V {(double)b.Voltage-a.Voltage:G5} V | I {(double)b.Current-a.Current:G5} A | P {(double)b.Power-a.Power:G5} W.";
            else result+="\nComparable numerical component values unavailable; no delta inferred.";
            return result;
        }
        string ResistorPreview(string c,Transform target) {
            var resistor=target.GetComponentInParent<SparkResistor>();double r=resistor.ResistanceOhms;
            if(double.IsNaN(r) || double.IsInfinity(r) || r<=0)return "Invalid rated resistance; calculation unavailable.";
            double v=5;
            if(c.StartsWith("what if ",StringComparison.Ordinal) && (!double.TryParse(c.Substring(8),NumberStyles.Float,CultureInfo.InvariantCulture,out v) || double.IsNaN(v) || double.IsInfinity(v) || Math.Abs(v)>1000))return "Enter a hypothetical voltage between -1000 and 1000 V, e.g. spark ability what if 3.3";
            double i=v/r,p=v*i;
            return FormattableString.Invariant($"Ideal resistor preview | {target.name} | rated R={r:G5} ohms | hypothetical fixed voltage across resistor={v:G5} V | I=V/R={i:G5} A | P=V*I={p:G5} W.")+" Isolated analytical calculation, not a native solve, full circuit prediction, power-rating check or live modification.";
        }
        string OmniExecute(string c) {
            string reason=OmniBlocker(c);if(reason.Length>0)return reason;
            if(c=="observe clear"){observations.Clear();observationManager=null;observationLayout=null;Trace("Observation history cleared");return "Session observations cleared.";}
            if(!ObservationContext(out var m,out var layout))return "Active context unavailable.";
            var target=Selected();
            if(c=="observe timeline")return "Historical observations (latest last):\n"+string.Join("\n",observations.Select(ObservationText));
            if(c=="observe compare")return CompareObservations(target);
            if(c=="mission audit"){
                var snap=new NexusSnapshot(0,0,m,layout,Array.Empty<NexusTarget>(),target);
                return MissionEvidence()+"\nTopology "+snap.Topology+" | "+(snap.SolveRevision<0?"Native solve unavailable / dirty / busy.":"Current native solve revision "+snap.SolveRevision)+" | "+snap.Objectives+(string.IsNullOrEmpty(snap.Fault)?" | No evaluator warning reported.":" | Evaluator warning: "+snap.Fault)+"\n"+(target?snap.Telemetry:"Select a component for telemetry.")+"\nEvidence review only; no root cause inferred.";
            }
            if(c=="predict resistor" || c.StartsWith("what if ",StringComparison.Ordinal))return ResistorPreview(c,target);
            if(c=="observe capture"){
                var o=CaptureObservation(m,layout,target);if(o==null)return "Observation unavailable.";
                Trace("Captured observation for "+target.name);return "Captured historical snapshot "+observations.Count+"/"+ObservationCapacity+" | "+ObservationText(o);
            }
            StopPending();activeMode=c;activeTarget=target;stage="OBSERVE";progress=0;Trace("Observation started for "+target.name);
            effect=StartCoroutine(WatchObservations(m,layout,target,m.CircuitSystem.TopologyVersion));
            return status="Observation started: up to 10 one-second snapshots; use observe timeline for results.";
        }
        IEnumerator WatchObservations(LevelGamePlayManager m,Transform layout,Transform t,int topology){
            yield return null;int count=0;float started=Time.unscaledTime,next=started;
            while(count<10 && Time.unscaledTime-started<15f){
                if(!QuantumContext(m,layout,topology,t) || !t || !t.gameObject.activeInHierarchy)break;
                if(Time.unscaledTime>=next){if(CaptureObservation(m,layout,t)==null)break;count++;next=Time.unscaledTime+1f;progress=count/10f;stage="OBSERVE "+count+"/10";}
                yield return null;
            }
            bool ok=count==10;effect=null;activeMode="";activeTarget=null;stage=ok?"COMPLETED":"STOPPED";progress=ok?1f:0f;
            status="Observation "+(ok?"completed":"stopped")+": "+count+"/10 snapshots. Historical evidence only; use observe timeline or compare.";Trace(status);
        }
        // TRANSCENDENCE: explicit research actions share the existing authorization boundary.
        const string TransSaveKey="ProjectSpark.TitanV12.LastModel";
        SparkTranscendenceModels.Model transLast;
        static bool TransCommand(string c)=>c=="trans"||c.StartsWith("trans ",StringComparison.Ordinal);
        internal string TransLastCommand=>GenesisCanRead&&transLast!=null?transLast.Command:"";
        internal bool TransPreview(string c,out SparkTranscendenceModels.Model model,out string error){model=null;error=GenesisLabLock;if(error.Length>0)return false;return SparkTranscendenceModels.TrySolve(c,out model,out error);}
        string TransBlocker(string c){
            if(!GenesisCanRead)return GenesisLabLock;
            if(c=="trans"||c=="trans help"||c=="trans self test"||c=="trans mission")return "";
            if(effect!=null||queueRunner!=null||jobs.Count>0||(arms&&arms.IsActive)||(flight&&flight.IsMoving))return "Finish or cancel the active operation, queue or motion first.";
            if(c=="trans report"||c=="trans save"||c=="trans research"||c.StartsWith("trans fault ",StringComparison.Ordinal))return transLast==null?"Solve a TRANSCENDENCE model first.":"";
            if(c=="trans load"||c=="trans forget")return PlayerPrefs.HasKey(TransSaveKey)?"":"No saved TRANSCENDENCE model.";
            return "";
        }
        string TransExecute(string c){
            string why=TransBlocker(c);if(why.Length>0)return why;
            if(c=="trans"||c=="trans help")return "TRANSCENDENCE: trans ac V fmin fmax output R,a,b,ohm C,a,b,uF L,a,b,mH; trans step V duration_ms output RLC branches; trans dc V output R,a,b,ohm D,a,b,Vf,Rd; design [Hz]; fault open/short [branch index]; research; report; mission; save; load; forget; self test. Default example for ac/step/dc. Isolated models only.";
            if(c=="trans self test")return SparkTranscendenceModels.SelfTest();
            if(c=="trans mission")return MissionEvidence()+"\nSuggested isolated research (not a diagnosis): AC low-pass design for frequency behavior, RLC step for stored energy, or diode DC for forward conduction. Choose according to the lesson.";
            if(c=="trans report")return transLast.Summary+"\n"+transLast.Detail;
            if(c=="trans research")return SparkTranscendenceModels.Research(transLast);
            if(c.StartsWith("trans fault ",StringComparison.Ordinal))return SparkTranscendenceModels.Fault(transLast,c);
            if(c=="trans save"||c=="trans load"||c=="trans forget"){
                try{if(c=="trans forget"){PlayerPrefs.DeleteKey(TransSaveKey);PlayerPrefs.Save();return "Saved TRANSCENDENCE model forgotten.";}if(c=="trans save"){PlayerPrefs.SetString(TransSaveKey,transLast.Command);PlayerPrefs.Save();return "Saved one isolated model (replaces previous TRANSCENDENCE slot).";}if(!SparkTranscendenceModels.TrySolve(PlayerPrefs.GetString(TransSaveKey,""),out var loaded,out var error))return error;transLast=loaded;return "Restored and recalculated.\n"+loaded.Summary;}catch(Exception e){return "Storage unavailable: "+e.GetType().Name;}
            }
            SparkTranscendenceModels.Model model;string failure;
            bool ok=c=="trans design"||c.StartsWith("trans design ",StringComparison.Ordinal)?SparkTranscendenceModels.Design(c,out model,out failure):SparkTranscendenceModels.TrySolve(c,out model,out failure);
            if(!ok)return failure;transLast=model;Trace("TRANSCENDENCE solved "+model.Kind+" (isolated)");return model.Summary+"\n"+model.Detail;
        }

        // INFINITY research laboratory (isolated calculations, never live solver writes).
        const string InfinityLibraryKey="ProjectSpark.TitanV11.ResearchLibrary";
        SparkInfinityModels.View infinityLast;
        string infinityLibraryRaw;
        List<string> infinityLibraryCache=new List<string>();
        static bool InfinityCommand(string c)=>c=="infinity"||c.StartsWith("infinity ",StringComparison.Ordinal);
        internal string InfinityLastCommand=>GenesisCanRead&&infinityLast!=null?infinityLast.Command:"";
        internal bool InfinityPreview(string c,out SparkInfinityModels.View view,out string error){view=null;error=GenesisLabLock;if(error.Length>0)return false;return SparkInfinityModels.TrySolve(c,out view,out error);}
        string InfinityBlocker(string c){
            if(!GenesisCanRead)return GenesisLabLock;
            if(c=="infinity"||c=="infinity help"||c=="infinity library"||c=="infinity self test")return "";
            if(effect!=null||queueRunner!=null||jobs.Count>0||(arms&&arms.IsActive)||(flight&&flight.IsMoving))return "Finish or cancel current operation, queue or motion first.";
            if(c=="infinity save"||c=="infinity research")return infinityLast==null?"Solve a research model first.":c=="infinity research"&&infinityLast.Kind=="network"?"Research sweep requires a device or transient model.":"";
            if(c=="infinity load"||c.StartsWith("infinity load ",StringComparison.Ordinal)||c=="infinity clear")return InfinityLibrary().Count==0?"No saved research models.":"";
            return "";
        }
        List<string> InfinityLibrary(){
            string raw=PlayerPrefs.GetString(InfinityLibraryKey,"");
            if(raw==infinityLibraryRaw)return new List<string>(infinityLibraryCache);
            var result=new List<string>();if(raw.Length<=6000)foreach(string c in raw.Split('\n')){if(result.Count==8)break;if(SparkInfinityModels.TrySolve(c,out var model,out _))result.Add(model.Command);}
            infinityLibraryRaw=raw;infinityLibraryCache=result;return new List<string>(result);
        }
        string InfinityExecute(string c){
            string why=InfinityBlocker(c);if(why.Length>0)return why;
            if(c=="infinity"||c=="infinity help")return "INFINITY isolated research: rc/rcdecay V R C_uF duration_ms; rl/rldecay V R L_mH duration_ms; diode/led V R Vf rd; bjt Vcc Rc Rb beta Vdrive; network V a,b,R ...; research; save; library; load [1-8]; clear; self test. Defaults available. Not live measurements.";
            if(c=="infinity self test")return SparkInfinityModels.SelfTest();
            if(c=="infinity research")return SparkInfinityModels.Research(infinityLast);
            if(c=="infinity save"||c=="infinity library"||c=="infinity clear"||c=="infinity load"||c.StartsWith("infinity load ",StringComparison.Ordinal)){
                try{
                    var records=InfinityLibrary();
                    if(c=="infinity library")return records.Count==0?"Research library empty.":"Research library (newest first):\n"+string.Join("\n",records.Select((x,i)=>(i+1)+". "+x));
                    if(c=="infinity clear"){PlayerPrefs.DeleteKey(InfinityLibraryKey);PlayerPrefs.Save();return "Saved INFINITY research models cleared; session model retained.";}
                    if(c=="infinity save"){
                        records.Remove(infinityLast.Command);if(records.Count>=8)return "Library full (8/8). Review it and explicitly clear before adding a new model; no saved model overwritten.";
                        records.Insert(0,infinityLast.Command);PlayerPrefs.SetString(InfinityLibraryKey,string.Join("\n",records));PlayerPrefs.Save();return "Saved isolated research model. Library "+records.Count+"/8.";
                    }
                    int slot=1;if(c!="infinity load"&&(!int.TryParse(c.Substring(14).Trim(),out slot)||slot<1||slot>records.Count))return "Invalid library slot. Use infinity library.";
                    if(records.Count==0||!SparkInfinityModels.TrySolve(records[slot-1],out var loaded,out _))return "Saved model missing or invalid.";
                    infinityLast=loaded;return "Restored and recalculated.\n"+loaded.Summary+"\n"+loaded.Detail;
                }catch(Exception e){return "Research storage unavailable: "+e.GetType().Name;}
            }
            if(!SparkInfinityModels.TrySolve(c,out var view,out var error))return error;
            infinityLast=view;Trace("INFINITY solved "+view.Kind+" (isolated)");return view.Summary+"\n"+view.Detail;
        }

        // GENESIS: isolated numerical experiments. No scene, circuit, solver or gameplay mutation.
        // V10: numerical lab views use the same validated isolated V9 solver.
        const string GenesisSaveKey = "ProjectSpark.TitanV10.Experiment";
        internal sealed class GenesisView {
            public string Kind, Summary, Detail, Command;
            public double[] Parameters, X, V, I, P;
            public double Output, Current, Power;
        }
        bool GenesisPresentationActive => effect != null && activeMode.StartsWith("genesis ", StringComparison.Ordinal);
        bool GenesisPresentationCommand(string c) => c=="genesis holo" || c=="genesis demo" || c=="genesis multiverse";
        bool GenesisCanRead => !PrimeBusy && !GeneratorActive && !MatrixActive && !SpectrumActive && !FieldBusy && Allowed && isActiveAndEnabled && !MotionBusy && !OverlordActive && !FusionBusy;
        internal string GenesisLabLock => GenesisCanRead ? "" : "Unavailable: exam, safety or native operation lock.";
        internal string GenesisPresentationLock => GenesisBlocker("genesis holo");
        internal string GenesisModelCommand => GenesisCanRead && genesisLast!=null ? genesisLast.Command : "";
        static bool GenesisParseModel(string command, out GenesisNetwork model, out string error) {
            model=null;error="Invalid experiment. Use a supported topology and finite numbers.";
            if(string.IsNullOrWhiteSpace(command)||command.Length>200)return false;
            var parts=command.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            if(parts.Length<2 || parts[0]!="genesis")return false;
            string k=parts[1];int n=k=="bridge"?5:k=="series"||k=="parallel"||k=="divider"?3:0;
            if(n==0 || parts.Length!=n+2)return false;
            var p=new double[n];for(int j=0;j<n;j++)if(!double.TryParse(parts[j+2],NumberStyles.Float,CultureInfo.InvariantCulture,out p[j])||!GenesisNetwork.Finite(p[j]))return false;
            if(Math.Abs(p[0])>1000){error="Voltage must be within +/-1000 V.";return false;}
            for(int j=1;j<n;j++)if(p[j]<.01||p[j]>1e9){error="Resistance must be 0.01 to 1e9 ohms.";return false;}
            model=GenesisNetwork.Create(k,p);error="";return true;
        }
        internal bool GenesisPreview(string command,out GenesisView view,out string error) {
            view=null;error=GenesisLabLock;if(error.Length>0)return false;
            if(!GenesisParseModel(command,out var model,out error))return false;
            return GenesisBuildView(model,out view,out error);
        }
        static bool GenesisBuildView(GenesisNetwork model,out GenesisView view,out string error) {
            view=null;error="Numerical validation failed.";
            if(!model.Solve(out var result))return false;
            var v=new GenesisView{Kind=model.Kind,Command=model.Command,Parameters=model.Parameters,Output=result.Output,Current=result.SourceCurrent,Power=result.Power,Detail=result.Detail,
                X=new double[6],V=new double[6],I=new double[6],P=new double[6]};
            for(int j=0;j<6;j++){double x=model.Voltage*j/5.0;if(!model.WithVoltage(x).Solve(out var sample))return false;v.X[j]=x;v.V[j]=sample.Output;v.I[j]=sample.SourceCurrent;v.P[j]=sample.Power;}
            v.Summary=FormattableString.Invariant($"{model.Kind.ToUpperInvariant()} | Vout {result.Output:G5} V | I {result.SourceCurrent:G5} A | P {result.Power:G5} W");
            view=v;error="";return true;
        }
        internal bool GenesisHistorical(out GenesisView view,out string error) {
            view=null;error=GenesisLabLock;if(error.Length>0)return false;
            error="Capture numerical observations of the selected component first.";
            if(!ObservationContext(out var m,out var layout)||!ObservationScope(m,layout))return false;
            var t=Selected();var e=t?t.GetComponentInParent<SparkElectricalComponent>():null;
            if(!e)return false;
            var samples=observations.Where(o=>o.Target==t && o.HasNumbers && o.Electrical==e).ToArray();if(samples.Length==0)return false;
            view=new GenesisView{Kind="history",Summary="Historical native samples / "+t.name,Detail="Points only; not a waveform or new solve. "+(samples.Any(o=>o.Topology!=samples[0].Topology)?"Topology changed; descriptive comparison only.":"Same topology across samples; solve revisions may repeat."),
                X=samples.Select(o=>(double)o.Time).ToArray(),V=samples.Select(o=>(double)o.Voltage).ToArray(),I=samples.Select(o=>(double)o.Current).ToArray(),P=samples.Select(o=>(double)o.Power).ToArray()};error="";return true;
        }
        string GenesisStore(GenesisNetwork model,string prefix) {
            if(!model.Solve(out var solved))return "Experiment rejected: numerical validation failed.";
            genesisLast=model;
            if(effect==null && queueRunner==null && jobs.Count==0 && pending==null){stage="SOLVED";progress=1;activeMode="";activeTarget=null;}
            string summary=FormattableString.Invariant($"{Time.unscaledTime:0.0}s | {model.Kind} | source {model.Voltage:G5} V | output {solved.Output:G5} V | source I {solved.SourceCurrent:G5} A | total P {solved.Power:G5} W");
            if(genesisJournal.Count>=6)genesisJournal.Dequeue();genesisJournal.Enqueue(summary);Trace("GENESIS solved "+model.Kind+" (isolated)");
            return prefix+"GENESIS isolated ideal DC network (not live telemetry)\n"+summary+"\n"+solved.Detail+"\nKCL and power conservation checks passed. Ideal source and resistors only; no load, tolerance, thermal or component rating analysis.";
        }
        string GenesisPersistent(string c){
            try{
                if(c=="genesis save"){PlayerPrefs.SetString(GenesisSaveKey,genesisLast.Command);PlayerPrefs.Save();return "Saved one isolated experiment locally. Replaces previous saved model.";}
                if(c=="genesis forget"){PlayerPrefs.DeleteKey(GenesisSaveKey);PlayerPrefs.Save();return "Saved GENESIS model cleared; session experiments unchanged.";}
                string raw=PlayerPrefs.GetString(GenesisSaveKey,"");
                if(!GenesisParseModel(raw,out var m,out var error))return "Saved model invalid: "+error;
                return GenesisStore(m,"Restored local model and solved again.\n");
            }catch(Exception ex){return "Local experiment storage failed: "+ex.GetType().Name;}
        }
        string GenesisPresent(string c){
            if(!LineMaterial())return "Assign a compatible URP effect material before presenting.";
            var model=genesisLast; if(!GenesisBuildView(model,out _,out var error))return error;
            StopPending();activeMode=c;activeTarget=null;progress=0;stage="GENESIS PREPARE";Trace("Started "+c+" (isolated)");
            effect=StartCoroutine(GenesisPresentation(model,c));return status="GENESIS holographic presentation started. Isolated model only; cancel to dismiss.";
        }
        bool GenesisPresentationSafe(LevelGamePlayManager manager,Transform layout,bool hadLayout){
            if(!Allowed || !isActiveAndEnabled || (arms && arms.IsActive) || (flight && flight.IsMoving) || executive.ActiveLevelManager!=manager)return false;
            if(hadLayout && (!manager || !layout))return false;
            return !manager || (manager.LayoutLoader ? (manager.LayoutLoader.ActiveLayout ? manager.LayoutLoader.ActiveLayout.transform : null) : null)==layout;
        }
        IEnumerator GenesisPresentation(GenesisNetwork model,string mode){
            yield return null;
            var manager=executive.ActiveLevelManager;var loader=manager?manager.LayoutLoader:null;Transform layout=loader&&loader.ActiveLayout?loader.ActiveLayout.transform:null;bool hadLayout=layout;
            // Snapshot world anchor; no robot or component transform is written.
            Vector3 anchor=transform.position+Vector3.up*1.25f;
            Quaternion orientation=Quaternion.identity;
            var camera=Camera.main;if(camera){Vector3 facing=anchor-camera.transform.position;facing.y=0;if(facing.sqrMagnitude>.001f)orientation=Quaternion.LookRotation(facing);}
            int phases=mode=="genesis demo"?3:1;bool ok=true,finishedNormally=false;
            try {
            for(int phase=0;phase<phases;phase++){
                if(!GenesisPresentationSafe(manager,layout,hadLayout)){ok=false;break;}
                ClearVisual();visual=new GameObject("GENESIS V10 isolated hologram");visual.layer=2;visual.transform.SetPositionAndRotation(anchor,orientation);
                // Keep the world anchor stationary; the director explicitly owns and destroys this root.
                var root=visual.transform;
                var pulses=new List<GenesisPulse>();
                int panels=mode=="genesis multiverse"?3:1;
                for(int panel=0;panel<panels;panel++){
                    double fraction=mode=="genesis demo"?(phase+1)/3.0:panels==3?(panel+1)/3.0:1.0;
                    var sample=model.WithVoltage(model.Voltage*fraction);
                    if(!sample.Solve(out var solved)){ok=false;break;}
                    var card=new GameObject("Isolated network "+(panel+1));card.layer=2;card.transform.SetParent(root,false);card.transform.localPosition=new Vector3((panel-(panels-1)*.5f)*2.45f,0,0);card.transform.localScale=Vector3.one*(panels==3 ? .68f : 1f);
                    GenesisWorldCard(card.transform,sample,solved,pulses);
                }
                if(!ok)break;
                float elapsed=0,duration=phases==3?5f:Mathf.Clamp(effectSeconds*1.5f,8f,24f);
                stage=phases==3?"DEMO "+(phase+1)+"/3":panels==3?"MULTIVERSE":"HOLO LAB";
                while(elapsed<duration && GenesisPresentationSafe(manager,layout,hadLayout)){
                    progress=Mathf.Clamp01((phase+elapsed/duration)/phases);
                    foreach(var pulse in pulses){if(!pulse.Object)continue;float t=Mathf.Repeat(elapsed*.7f+pulse.Offset,1);pulse.Object.localPosition=Vector3.Lerp(pulse.A,pulse.B,t);}
                    elapsed+=Time.unscaledDeltaTime;yield return null;
                }
                if(elapsed<duration || !GenesisPresentationSafe(manager,layout,hadLayout)){ok=false;break;}
            }
            finishedNormally=ok;
            } finally {
                ClearVisual();effect=null;activeMode="";activeTarget=null;stage=finishedNormally?"COMPLETED":"STOPPED";progress=finishedNormally?1:0;
                status=finishedNormally?"GENESIS presentation completed; live circuit unchanged.":"GENESIS presentation stopped, cancelled or interrupted.";Trace(status);
            }
        }
        sealed class GenesisPulse { public Transform Object;public Vector3 A,B;public float Offset; }
        void GenesisWorldLine(Transform root,float width,params Vector3[] points){
            var l=Line(points.Length,width);l.gameObject.layer=2;l.transform.SetParent(root,false);l.useWorldSpace=false;l.sharedMaterial=Sensor();l.SetPositions(points);
        }
        void GenesisWorldText(Transform root,Vector3 pos,string value,float size){
            if(!TMPro.TMP_Settings.defaultFontAsset)return;
            var go=new GameObject("GENESIS annotation",typeof(RectTransform));go.layer=2;go.transform.SetParent(root,false);go.transform.localPosition=pos;
            var text=go.AddComponent<TMPro.TextMeshPro>();text.text=value;text.fontSize=size;text.color=new Color(.67f,.95f,1f);text.alignment=TMPro.TextAlignmentOptions.Center;text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;text.richText=false;text.rectTransform.sizeDelta=new Vector2(4.0f,.5f);
        }
        void GenesisWorldCard(Transform root,GenesisNetwork model,GenesisNetwork.Result result,List<GenesisPulse> pulses){
            var p=model.Parameters;bool bridge=model.Kind=="bridge",parallel=model.Kind=="parallel";
            Vector3 P(float x,float y)=>new Vector3(x,y,0);
            GenesisWorldLine(root,.015f,P(-1.55f,-1.08f),P(-1.55f,1.08f),P(1.55f,1.08f),P(1.55f,-1.08f),P(-1.55f,-1.08f));
            GenesisWorldText(root,P(0,.94f),"GENESIS / "+model.Kind.ToUpperInvariant()+" / IDEAL",1.7f);
            float[] xs=bridge||parallel?new[]{-.15f,.95f}:new[]{.55f};
            GenesisWorldLine(root,.024f,P(-1.13f,.66f),P(xs[xs.Length-1],.66f));GenesisWorldLine(root,.024f,P(-1.13f,-.66f),P(xs[xs.Length-1],-.66f));
            GenesisWorldLine(root,.024f,P(-1.13f,.66f),P(-1.13f,.1f));GenesisWorldLine(root,.024f,P(-1.13f,-.1f),P(-1.13f,-.66f));
            GenesisWorldLine(root,.035f,P(-1.3f,.1f),P(-.96f,.1f));GenesisWorldLine(root,.035f,P(-1.23f,-.1f),P(-1.03f,-.1f));
            GenesisWorldText(root,P(-.8f,.31f),FormattableString.Invariant($"{model.Voltage:G4} V"),1.35f);
            int index=0;
            foreach(float x in xs){
                int count=parallel?1:2;
                for(int j=0;j<count;j++){
                    float top=.66f-j*1.32f/count,bottom=.66f-(j+1)*1.32f/count,mid=(top+bottom)*.5f;
                    GenesisWorldLine(root,.024f,P(x,top),P(x,mid+.16f));GenesisWorldLine(root,.024f,P(x,mid-.16f),P(x,bottom));
                    var body=Part(root,PrimitiveType.Cylinder,P(x,mid),new Vector3(.17f,.16f,.17f),Shell());
                    for(int k=0;k<3;k++)Part(body.transform,PrimitiveType.Cylinder,new Vector3(0,-.45f+k*.45f,0),new Vector3(1.06f,.035f,1.06f),Sensor());
                    GenesisWorldText(root,P(x+.34f,mid),FormattableString.Invariant($"R{index+1}\n{p[index+1]:G4} ohm"),1.2f);index++;
                    if(model.Voltage!=0){var dot=Part(root,PrimitiveType.Sphere,P(x,top),Vector3.one*.065f,Sensor());pulses.Add(new GenesisPulse{Object=dot.transform,A=P(x,model.Voltage>0?top:bottom),B=P(x,model.Voltage>0?bottom:top),Offset=j*.35f});}
                }
                if(!parallel)Part(root,PrimitiveType.Sphere,P(x,0),Vector3.one*.085f,Sensor());
            }
            if(bridge)GenesisWorldText(root,P(.4f,.04f),"A - B",1.05f);
            GenesisWorldText(root,P(0,-.89f),FormattableString.Invariant($"Vout {result.Output:G4} V | I {result.SourceCurrent:G4} A | P {result.Power:G4} W"),1.45f);
        }

        readonly Queue<string> genesisJournal = new Queue<string>(6);
        GenesisNetwork genesisLast;
        public int GenesisCount => executive && !executive.ExamMode ? genesisJournal.Count : 0;
        static bool GenesisCommand(string c) => c == "genesis" || c.StartsWith("genesis ", StringComparison.Ordinal);
        string GenesisBlocker(string c) {
            if (!Allowed || !isActiveAndEnabled) return "Experiment unavailable: safety, examination or native operation lock.";
            if(GenesisPresentationCommand(c)){
                if(genesisLast==null)return "Solve an isolated experiment first.";
                if(effect!=null || queueRunner!=null || jobs.Count>0 || (arms && arms.IsActive) || (flight && flight.IsMoving))return "Finish or cancel current operation, queue or motion first.";
                return "";
            }
            if(GenesisPresentationActive && c!="genesis history" && c!="genesis graph" && c!="genesis sweep" && c!="genesis self test")return "GENESIS presentation active; finish or cancel first.";
            if(c=="genesis save")return genesisLast==null?"Solve an isolated experiment first.":"";
            if(c=="genesis load" || c=="genesis forget")return PlayerPrefs.HasKey(GenesisSaveKey)?"":"No saved experiment.";
            if (c=="genesis history" || c=="genesis clear") return genesisJournal.Count>0 || genesisLast!=null ? "" : "No experiments recorded.";
            if (c=="genesis sweep") return genesisLast!=null ? "" : "Run an isolated network experiment first.";
            if (c=="genesis audit" || c=="genesis graph") {
                if (!ObservationContext(out var m,out var layout) || !Selected()) return "Select an active level object.";
                if(c=="genesis graph" && (!ObservationScope(m,layout) || !observations.Any(o=>o.Target==Selected() && o.HasNumbers && o.Electrical && o.Electrical==Selected().GetComponentInParent<SparkElectricalComponent>()))) return "Capture a numerical observation of this target first.";
                if(c=="genesis audit" && !Selected().GetComponentInParent<SparkResistor>())return "Select a resistor for the consistency check.";
            }
            return "";
        }
        string GenesisExecute(string c) {
            var reason=GenesisBlocker(c); if(reason.Length>0)return reason;
            if(GenesisPresentationCommand(c))return GenesisPresent(c);
            if(c=="genesis save" || c=="genesis load" || c=="genesis forget")return GenesisPersistent(c);
            if(c=="genesis" || c=="genesis help") return "GENESIS isolated ideal DC resistor lab. Commands: genesis series [V R1 R2], genesis parallel [V R1 R2], genesis divider [V R1 R2], genesis bridge [V R1 R2 R3 R4], genesis design [Vin Vout], genesis sweep, genesis graph, genesis audit, genesis history, genesis clear, genesis self test, genesis holo, genesis demo, genesis multiverse, genesis save, genesis load, genesis forget. Custom numbers are space separated with a decimal point. No live circuit changes.";
            if(c=="genesis clear"){genesisJournal.Clear();genesisLast=null;return "GENESIS experiment memory cleared.";}
            if(c=="genesis history")return "Session experiment summaries (oldest first):\n"+string.Join("\n",genesisJournal.ToArray());
            if(c=="genesis graph")return GenesisGraph();
            if(c=="genesis audit")return GenesisAudit();
            if(c=="genesis self test")return GenesisNetwork.SelfTest();
            if(c=="genesis sweep"){
                var text=new System.Text.StringBuilder("Isolated voltage sweep (same resistor network; no live solver):\nVsource | Vout | Isource | Ptotal\n");
                for(int k=0;k<=5;k++){
                    double v=genesisLast.Voltage*k/5.0;
                    var sample=genesisLast.WithVoltage(v);
                    if(!sample.Solve(out var result))return "Sweep stopped: numerical validation failed.";
                    text.AppendLine(FormattableString.Invariant($"{v:G5} V | {result.Output:G5} V | {result.SourceCurrent:G5} A | {result.Power:G5} W"));
                }
                return text.ToString();
            }
            string[] parts=c.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            if(parts.Length<2)return "Use genesis help.";
            string kind=parts[1];double[] values;
            switch(kind){
                case "series":case "parallel":case "divider":values=new[]{5.0,330.0,470.0};break;
                case "bridge":values=new[]{5.0,330.0,470.0,330.0,470.0};break;
                case "design":values=new[]{5.0,3.3};break;
                default:return "Unknown GENESIS experiment. Use genesis help.";
            }
            if(parts.Length!=2){
                if(parts.Length!=2+values.Length)return "Wrong number of parameters. Use genesis help.";
                for(int n=0;n<values.Length;n++)if(!double.TryParse(parts[n+2],NumberStyles.Float,CultureInfo.InvariantCulture,out values[n]) || !GenesisNetwork.Finite(values[n]))return "Invalid numerical parameter.";
            }
            if(Math.Abs(values[0])>1000)return "Source voltage must be within +/-1000 V.";
            string prefix="";
            if(kind=="design"){
                if(values[0]<=0 || values[1]<=0 || values[1]>=values[0])return "Design requires 0 < Vout < Vin <= 1000 V.";
                // Search a fixed preferred-value set; prefer total resistance near 10k among equally accurate results.
                double[] e12={100,120,150,180,220,270,330,390,470,560,680,820,1000,1200,1500,1800,2200,2700,3300,3900,4700,5600,6800,8200,10000,12000,15000,18000,22000,27000,33000,39000,47000,56000,68000,82000,100000};
                double vin=values[0],want=values[1],best=double.PositiveInfinity,balance=double.PositiveInfinity,top=0,bottom=0;
                foreach(double a in e12)foreach(double b in e12){double err=Math.Abs(vin*b/(a+b)-want),tie=Math.Abs(a+b-10000);if(err<best-1e-10 || (Math.Abs(err-best)<=1e-10 && tie<balance)){best=err;balance=tie;top=a;bottom=b;}}
                values=new[]{vin,top,bottom};kind="divider";prefix=FormattableString.Invariant($"Preferred-value design | requested {want:G5} V | no load, ideal components | Rtop={top:G5} ohm Rbottom={bottom:G5} ohm | absolute error {best:G5} V\n");
            }
            for(int n=1;n<values.Length;n++)if(values[n]<0.01 || values[n]>1e9)return "Resistances must be between 0.01 and 1e9 ohms.";
            return GenesisStore(GenesisNetwork.Create(kind,values),prefix);
        }
        string GenesisGraph(){
            if(!ObservationContext(out var m,out var layout) || !ObservationScope(m,layout))return "No observations for this layout.";
            var t=Selected();var e=t?t.GetComponentInParent<SparkElectricalComponent>():null;var samples=observations.Where(o=>o.Target==t && o.HasNumbers && e && o.Electrical==e).ToArray();
            if(samples.Length==0)return "No numeric snapshots.";
            var text=new System.Text.StringBuilder("Historical signed values for "+t.name+" (sampled, not a waveform or new measurement).\n");
            text.AppendLine(GenesisBars("Voltage V",samples.Select(o=>(double)o.Voltage).ToArray()));
            text.AppendLine(GenesisBars("Current A",samples.Select(o=>(double)o.Current).ToArray()));
            text.AppendLine(GenesisBars("Power W",samples.Select(o=>(double)o.Power).ToArray()));
            foreach(var o in samples)text.AppendLine(FormattableString.Invariant($"{o.Time:0.0}s | {o.Voltage:G5} V | {o.Current:G5} A | {o.Power:G5} W | topology {o.Topology} / solve {o.Solve}"));
            if(samples.Any(o=>o.Topology!=samples[0].Topology))text.AppendLine("Topology changed during this history; comparison is descriptive.");
            return text.ToString();
        }
        static string GenesisBars(string title,double[] x){
            const string levels="▁▂▃▄▅▆▇█";double lo=x.Min(),hi=x.Max();var b=new System.Text.StringBuilder();
            foreach(double v in x)b.Append(levels[hi==lo?3:Math.Max(0,Math.Min(7,(int)Math.Round(7*(v-lo)/(hi-lo))))]);
            return FormattableString.Invariant($"{title}: {b} | min {lo:G5}, max {hi:G5}");
        }
        string GenesisAudit(){
            var t=Selected();if(!ObservationContext(out var m,out var layout))return "No active circuit.";
            var r=t.GetComponentInParent<SparkResistor>();var o=CaptureObservation(m,layout,t);
            if(o==null || !o.HasNumbers || o.Electrical!=r)return "Fresh comparable native resistor values unavailable; no diagnosis inferred.";
            double resistance=r.ResistanceOhms;
            if(!GenesisNetwork.Finite(resistance) || resistance<=0)return "Invalid resistance.";
            double expected=Math.Abs((double)o.Voltage)/resistance,actual=Math.Abs((double)o.Current),delta=Math.Abs(actual-expected);
            bool consistent=delta<=Math.Max(1e-6,0.02*Math.Max(actual,expected));
            return FormattableString.Invariant($"Resistor consistency check | {t.name} | topology {o.Topology}, solve {o.Solve}\nRated R={resistance:G5} ohm | |V|={Math.Abs(o.Voltage):G5} V | native |I|={actual:G5} A | ideal |V|/R={expected:G5} A | absolute deviation={delta:G5} A\n")+(consistent?"Within illustrative tolerance (2% or 1 uA). This does not prove the circuit is healthy.":"Discrepancy exceeds illustrative tolerance. Check component model, solver freshness, connectivity and rating; no root cause proven.");
        }
        sealed class GenesisNetwork {
            readonly string kind;readonly int count;readonly int[] a,b;readonly double[] resistance;
            public readonly double Voltage;
            public string Kind=>kind;
            public double[] Parameters { get {var p=new double[resistance.Length+1];p[0]=Voltage;Array.Copy(resistance,0,p,1,resistance.Length);return p;} }
            public string Command=>"genesis "+kind+" "+string.Join(" ",Parameters.Select(x=>x.ToString("R",CultureInfo.InvariantCulture)));
            public sealed class Result{public double Output,SourceCurrent,Power;public string Detail;}
            GenesisNetwork(string kind,int count,int[] a,int[] b,double[] r,double voltage){this.kind=kind;this.count=count;this.a=a;this.b=b;resistance=r;Voltage=voltage;}
            public GenesisNetwork WithVoltage(double v)=>new GenesisNetwork(kind,count,a,b,resistance,v);
            public static bool Finite(double x)=>!double.IsNaN(x)&&!double.IsInfinity(x);
            public static GenesisNetwork Create(string k,double[] p){
                if(k=="parallel")return new GenesisNetwork(k,2,new[]{1,1},new[]{0,0},new[]{p[1],p[2]},p[0]);
                if(k=="bridge")return new GenesisNetwork(k,4,new[]{1,2,1,3},new[]{2,0,3,0},new[]{p[1],p[2],p[3],p[4]},p[0]);
                return new GenesisNetwork(k,3,new[]{1,2},new[]{2,0},new[]{p[1],p[2]},p[0]);
            }
            public bool Solve(out Result result){
                result=null;int n=count-2;double[,] matrix=new double[n,n+1];double[] v=new double[count];v[1]=Voltage;
                for(int e=0;e<a.Length;e++){
                    double g=1.0/resistance[e];int x=a[e],y=b[e];
                    if(x>=2){matrix[x-2,x-2]+=g;if(y>=2)matrix[x-2,y-2]-=g;else matrix[x-2,n]+=g*v[y];}
                    if(y>=2){matrix[y-2,y-2]+=g;if(x>=2)matrix[y-2,x-2]-=g;else matrix[y-2,n]+=g*v[x];}
                }
                for(int k=0;k<n;k++){
                    int p=k;for(int i=k+1;i<n;i++)if(Math.Abs(matrix[i,k])>Math.Abs(matrix[p,k]))p=i;
                    if(!Finite(matrix[p,k]) || Math.Abs(matrix[p,k])<1e-15)return false;
                    for(int j=k;j<=n;j++){double temp=matrix[k,j];matrix[k,j]=matrix[p,j];matrix[p,j]=temp;}
                    double pivot=matrix[k,k];for(int j=k;j<=n;j++)matrix[k,j]/=pivot;
                    for(int i=0;i<n;i++)if(i!=k){double factor=matrix[i,k];for(int j=k;j<=n;j++)matrix[i,j]-=factor*matrix[k,j];}
                }
                for(int i=0;i<n;i++){v[i+2]=matrix[i,n];if(!Finite(v[i+2]))return false;}
                double[] net=new double[count];double power=0,scale=0;var text=new System.Text.StringBuilder();
                for(int e=0;e<a.Length;e++){
                    double dv=v[a[e]]-v[b[e]],current=dv/resistance[e],p=dv*current;
                    if(!Finite(current)||!Finite(p))return false;
                    net[a[e]]+=current;net[b[e]]-=current;power+=p;scale+=Math.Abs(current);
                    text.AppendLine(FormattableString.Invariant($"R{e+1}: {resistance[e]:G5} ohm | V={dv:G5} V | I={current:G5} A | P={p:G5} W"));
                }
                for(int i=2;i<count;i++)if(Math.Abs(net[i])>1e-12+scale*1e-9)return false;
                if(!Finite(power)||Math.Abs(Voltage*net[1]-power)>1e-10+Math.Abs(power)*1e-9)return false;
                double output=kind=="bridge"?v[2]-v[3]:kind=="parallel"?v[1]:v[2];
                if(count>=3)text.AppendLine(FormattableString.Invariant($"Node A={v[2]:G5} V relative to ground"));
                if(count==4)text.AppendLine(FormattableString.Invariant($"Node B={v[3]:G5} V; output=A-B (unloaded bridge)"));
                result=new Result{Output=output,SourceCurrent=net[1],Power=power,Detail=text.ToString()};return true;
            }
            public static string SelfTest(){
                bool a=Create("series",new[]{5.0,330.0,470.0}).Solve(out var s)&&Math.Abs(s.Output-2.9375)<1e-10&&Math.Abs(s.SourceCurrent-0.00625)<1e-10;
                bool b=Create("parallel",new[]{5.0,100.0,100.0}).Solve(out var p)&&Math.Abs(p.SourceCurrent-0.1)<1e-10&&Math.Abs(p.Power-0.5)<1e-10;
                bool c=Create("bridge",new[]{5.0,330.0,470.0,330.0,470.0}).Solve(out var w)&&Math.Abs(w.Output)<1e-10;
                bool d=Create("bridge",new[]{5.0,330.0,470.0,470.0,330.0}).Solve(out var u)&&Math.Abs(u.Output-0.875)<1e-10;
                bool e=Create("divider",new[]{0.0,330.0,470.0}).Solve(out var z)&&z.Power==0&&z.Output==0;
                bool f=Create("divider",new[]{-5.0,330.0,470.0}).Solve(out var neg)&&Math.Abs(neg.Output+2.9375)<1e-10&&neg.Power>0;
                int passed=(a?1:0)+(b?1:0)+(c?1:0)+(d?1:0)+(e?1:0)+(f?1:0);
                return "GENESIS numerical self-test "+passed+"/6 | series "+a+" | parallel "+b+" | balanced bridge "+c+" | unbalanced bridge "+d+" | zero source "+e+" | negative source "+f+". No native circuit modified.";
            }
        }
        // V30.5.1: on-demand, read-only intelligence. Never dispatches physical actions.
        static bool IntelligenceContextCommand(string c) => c is "context status" or "context objectives" or "context selection" or "context operations" or "context readiness" or "context self test";
        internal static bool IntelligenceContextAsk(SparkProExecutive source, string q, out string answer) {
            answer=null;
            if(!source || string.IsNullOrEmpty(q))return false;
            const string prefix="spark ability ";
            if(!q.StartsWith(prefix,StringComparison.Ordinal))return false;
            string c=q.Substring(prefix.Length);
            if(!IntelligenceContextCommand(c))return false;
            if(source.ExamMode){answer="Independent examination is active. Context intelligence is restricted.";return true;}
            var director=source.GetComponent<SparkSuperAbilityDirector>();
            answer=director?director.IntelligenceContextExecute(c):"Context intelligence unavailable: existing ability director not bound.";
            return true;
        }
        string IntelligenceContextBlocker() {
            if(!executive || !executive.isActiveAndEnabled || !isActiveAndEnabled)return "Context intelligence unavailable: inactive AI.";
            if(executive.ExamMode)return "Independent examination is active. Context intelligence is restricted.";
            return "";
        }
        static string IntelligenceEvidenceState(bool matching, bool solverCurrent, bool evaluatorCurrent) {
            if(!matching)return "NO MATCHING LAYOUT";
            if(!solverCurrent)return "SOLVE UNAVAILABLE OR STALE";
            if(!evaluatorCurrent)return "EVALUATION UNAVAILABLE OR STALE";
            return "CURRENT";
        }
        string IntelligenceOperations() {
            var b=new System.Text.StringBuilder("Native operation observations (read-only; not an authorization).\n");
            b.Append("Engineering: ").Append(hub ? (hub.isActiveAndEnabled ? $"{hub.Mode} / {hub.Phase}; executing={hub.IsExecuting}; steps={hub.CompletedSteps}/{hub.TotalSteps}; operation={hub.WiringOperationRevision}" : "disabled") : "unavailable");
            b.Append("\nNative busy: ").Append(NativeBusy).Append(" | Safety warning: ").Append(executive.SuperAbilityWarning);
            b.Append("\nArms: ").Append(arms&&arms.isActiveAndEnabled&&arms.IsBound?$"resting={arms.AreOriginalArmsResting}; active={arms.IsActive}":"unavailable or unbound");
            b.Append("\nFlight: ").Append(flight&&flight.isActiveAndEnabled?flight.FlightStatus:"unavailable");
            b.Append("\nActive ability indicators: ");
            int n=0;
            void Add(string name,bool busy){if(!busy)return;if(n++>0)b.Append(", ");b.Append(name);}
            Add("ABSOLUTE",AbsoluteBusy);Add("PRIME",PrimeBusy);Add("FORGE",ForgeWatching);Add("GENERATOR projection",GeneratorActive);
            Add("TELEKINETIC native",NativeFieldActive);Add("TELEKINETIC isolated",FieldBusy);Add("WARP",WarpActive);
            Add("SENTINEL physical",SentinelPhysicalActive);Add("SENTINEL monitor",SentinelRunning);Add("QUANTUM MOTION",MotionBusy);
            Add("FUSION",FusionBusy);Add("OVERLORD",OverlordActive);Add("visual operation",effect!=null);Add("inspection queue",queueRunner!=null);
            if(n==0)b.Append("none of the listed indicators active");
            return b.ToString();
        }
        string IntelligenceContextExecute(string c) {
            string blocked=IntelligenceContextBlocker();if(blocked.Length!=0)return blocked;
            if(c=="context operations")return IntelligenceOperations();
            if(executive.SuperAbilityWarning)return "A current level safety warning is active. Follow official safety instructions first. Context observations do not authorize actions.";
            if(c=="context self test") {
                int passed=0;
                for(int i=0;i<8;i++) {
                    bool matchings=(i&4)!=0, solve=(i&2)!=0, eval=(i&1)!=0;
                    string expected=i<4?"NO MATCHING LAYOUT":i<6?"SOLVE UNAVAILABLE OR STALE":i==6?"EVALUATION UNAVAILABLE OR STALE":"CURRENT";
                    if(IntelligenceEvidenceState(matchings,solve,eval)==expected)passed++;
                }
                return $"CONTEXT policy self-test {passed}/8. Pure evidence-state truth table only; live binding and integration require separate tests.";
            }
            var m=executive.ActiveLevelManager;
            var ctx=SparkAILevelContext.Capture(m);
            bool matching=ctx.HasEvaluation&&ctx.Layout&&ctx.Layout.gameObject.activeInHierarchy;
            if(!matching)return "CONTEXT: NO MATCHING LAYOUT. Load a campaign level with its matching official gameplay bindings. No live objective or electrical values claimed.";
            var solver=m.ElectricalSolver;
            bool solved=solver&&!solver.IsDirty&&!solver.IsSolving&&solver.LatestSolveResult!=null;
            bool current=solved&&m.HasCurrentElectricalEvaluation;
            int topology=m.CircuitSystem?m.CircuitSystem.TopologyVersion:-1;
            string state=IntelligenceEvidenceState(matching,solved,current);
            string header=$"CONTEXT | {SparkAILevelContext.Title(ctx.Definition)} | {m.RuntimeState}\nEvidence: {state}; topology={topology}; current solve={(solved?solver.CompletedSolveRevision.ToString():"unavailable")}; last evaluated={m.LastEvaluatedSolveRevision}.";
            if(c=="context readiness")return header+"\n"+m.DescribeElectricalEvaluationReadiness()+"\n"+IntelligenceOperations()+"\nReadiness is observation only; existing native review and approval gates remain required.";
            if(c=="context objectives") {
                var b=new System.Text.StringBuilder(header);
                b.Append("\nAuthored objectives: ").Append(ctx.Definition.TargetCount);
                if(current)b.Append(" | Official current result: ").Append(m.SatisfiedTargetCount).Append('/').Append(m.ActiveTargetCount);
                else b.Append(" | Current results unavailable; cached completion is not asserted.");
                int count=0;
                if(ctx.Definition.Targets!=null)foreach(var target in ctx.Definition.Targets){
                    if(target==null)continue;
                    if(count>=12){b.Append("\nAdditional authored objectives omitted from this bounded reply.");break;}
                    bool? result=current?ctx.Status(target):null;
                    b.Append("\n").Append(++count).Append(". ").Append(SparkAILevelContext.TargetName(target)).Append(" — ").Append(result==true?"passed":result==false?"pending":"unverified");
                }
                return b.ToString();
            }
            var selected=Selected();
            if(c=="context selection") {
                if(!selected)return header+"\nNo active-layout selection. Select a component or terminal.";
                var component=executive.ActiveSelectionController.SelectedObject;
                string detail="Current official electrical evaluation unavailable; solved values withheld.";
                if(current){var snapshot=new NexusSnapshot(0,0,m,ctx.Layout.transform,Array.Empty<NexusTarget>(),component);detail=snapshot.Telemetry;}
                return header+"\nSelected: "+selected.name+"\n"+detail;
            }
            return header+"\n"+(current?$"Official objectives: {m.SatisfiedTargetCount}/{m.ActiveTargetCount}":"Official objectives awaiting current evaluation")+"\nSelected: "+(selected?selected.name:"None in active layout")+"\n"+IntelligenceOperations();
        }

        // V30.5.2: bounded natural phrase recognition. Recommendations never approve or dispatch.
        static string IntelligenceIntentNormalize(string phrase) {
            if(string.IsNullOrWhiteSpace(phrase))return "";
            string s=phrase.Trim().ToLowerInvariant().Replace('\u2019','\'').Replace('\u2018','\'');
            s=System.Text.RegularExpressions.Regex.Replace(s,@"\s+"," ");
            return s.TrimEnd('?','!','.').Trim();
        }
        static string IntelligenceIntentRoute(string phrase) => IntelligenceIntentNormalize(phrase) switch {
            "plan a circuit diagnosis and inspection" => "workflow inspect",
            "plan diagnosis and construction" => "workflow construct",
            "supervise my circuit" or "show supervisor status" => "supervisor status",
            "plan a supervised inspection" => "supervisor inspect",
            "plan supervised construction" => "supervisor construct",
            "why is my workflow blocked" or "how can i recover this workflow" => "recovery status",
            "what is happening right now" or "what's happening right now" or "what level am i on" or "what is my current level" => "context status",
            "what do i need to do next" or "what objectives are left" or "show my remaining objectives" or "what is left to complete" => "context objectives",
            "inspect this resistor" or "inspect this capacitor" or "tell me about the selected component" or "what is selected" or "what's selected" => "context selection",
            "what are you doing" or "are you busy" or "are your hands resting" or "are you moving" => "context operations",
            "is the electrical evidence current" or "is the solver ready" or "is my circuit ready for evaluation" => "context readiness",
            "what's wrong with my circuit" or "what is wrong with my circuit" or "why is the capacitor not charging" or "diagnose my circuit" => "diagnose",
            "help me complete this level" or "help me finish this circuit" or "complete this circuit" or "diagnose and complete this circuit" => "construct",
            "fly to this component" or "move to this component" or "fly over this component" => "navigate",
            "inspect all components" or "patrol my circuit" or "check the whole workbench" => "patrol",
            "install this resistor" or "pick up a resistor" or "carry the resistor" => "stock",
            "start a reversible electrical experiment" or "start a voltage experiment" or "show me a reversible voltage experiment" => "experiment",
            "stop what you're doing" or "stop what you are doing" or "stop everything now" => "stop",
            _ => ""
        };
        static bool IntelligenceIntentCommand(string c) => IntelligenceSupervisorCommand(c) || IntelligenceRecoveryCommand(c) || IntelligenceWorkflowCommand(c) || c is "intent help" or "intent self test" or "selection self test";
        internal static bool IntelligenceIntentStopAlias(string q) => IntelligenceIntentRoute(q)=="stop";
        internal static bool IntelligenceIntentAsk(SparkProExecutive source,string q,out string response) {
            response=null;if(!source||string.IsNullOrWhiteSpace(q))return false;
            const string canonical="spark ability ";const string prefix="spark intent ";
            string normalized=IntelligenceIntentNormalize(q);string route;bool preview=false;
            if(normalized.StartsWith(canonical,StringComparison.Ordinal)) {
                route=normalized.Substring(canonical.Length);if(!IntelligenceIntentCommand(route))return false;
            } else if(normalized=="spark intent")route="intent help";
            else if(normalized.StartsWith(prefix,StringComparison.Ordinal)) {preview=true;route=IntelligenceIntentRoute(normalized.Substring(prefix.Length));}
            else {route=IntelligenceIntentRoute(normalized);if(route.Length==0||route=="stop")return false;}
            if(source.ExamMode){response="Independent examination is active. Intent guidance is restricted.";return true;}
            var d=source.GetComponent<SparkSuperAbilityDirector>();
            response=d?d.IntelligenceIntentExecute(route,preview):"Intent intelligence unavailable: existing director not bound.";
            return true;
        }
        string IntelligenceIntentExecute(string route,bool preview=false) {
            string blocker=IntelligenceContextBlocker();if(blocker.Length!=0)return blocker;
            if(route=="intent self test")return IntelligenceIntentSelfTest();
            if(route=="selection self test")return IntelligenceSelectionSelfTest();
            if(IntelligenceSupervisorCommand(route))return preview?"INTENT: suggested command: spark ability "+route+" | No action dispatched.":IntelligenceSupervisorExecute(route);
            if(IntelligenceRecoveryCommand(route))return preview?"INTENT: suggested command: spark ability "+route+" | No action dispatched.":IntelligenceRecoveryExecute(route);
            if(IntelligenceWorkflowCommand(route))return preview?"INTENT: suggested command: spark ability "+route+" | No action dispatched.":IntelligenceWorkflowExecute(route);
            if(route=="intent help")return "INTENT: ask what level am I on, what objectives are left, inspect this resistor, what's wrong with my circuit, help me complete this level, or patrol my circuit. Prefix spark intent to classify without executing. Recognized physical requests automatically prepare a supported preview when safe, never approve or move. Prefix spark intent for recommendation only. Explicit native commands still require their own approval. To stop active work use emergency stop.";
            if(executive.SuperAbilityWarning)return "A current level safety warning is active. Follow official safety instructions first. No new workflow authorized.";
            if(route.Length==0)return "INTENT UNRECOGNIZED. No action dispatched. Ask a single supported request, or use spark ability intent help.";
            if(route=="stop")return "INTENT: STOP. Preview only; no operation cancelled. Send emergency stop to the existing native stop route.";
            if(IntelligenceContextCommand(route))return preview?"INTENT: READ-ONLY | suggested command: spark ability "+route+" | no action dispatched.":"INTENT: READ-ONLY / "+route+"\n"+IntelligenceContextExecute(route);
            if(!preview)return IntelligenceSelectAbility(route);
            string context=IntelligenceContextExecute("context status");
            if(context.StartsWith("CONTEXT: NO MATCHING LAYOUT",StringComparison.Ordinal))return "INTENT: "+route+" | Load a matching campaign layout first. No operation dispatched.\n"+context;
            string next=route switch {
                "diagnose"=>"spark ability phoenix graph",
                "construct"=>"spark ability absolute native plan",
                "navigate"=>"spark ability warp preview",
                "patrol"=>"spark ability sentinel physical plan",
                "stock"=>"spark ability field native plan",
                "experiment"=>"spark ability chronos lab demo",
                _=>""
            };
            string limits=route switch {
                "construct"=>"Native workflow currently requires a matching reviewed Level 21 or 25 blueprint and existing native approval gates.",
                "stock"=>"Native stock workflow is limited to the reviewed Level 12 resistor transfer; other requests are not automatically supported.",
                "navigate"=>"Select an active-layout object first. Existing route approval and collision checks apply.",
                "patrol"=>"Requires idle native hovering, resting original hands and existing patrol review/approval.",
                "experiment"=>"Isolated numerical experiment only; live player wiring is not rewound.",
                _=>"Review current electrical evidence; no diagnosis is asserted from intent alone."
            };
            if(preview)return "INTENT: "+route.ToUpperInvariant()+" | suggested command: "+next+"\n"+limits+"\nPreview only; no action dispatched.";
            return "INTENT: "+route.ToUpperInvariant()+" | suggested command: "+next+"\n"+limits+"\nRecommendation only; no mode change, review or approval dispatched.\n"+context;
        }
        // V30.5.3: automatic selection is restricted to this finite preview/readback allowlist.
        // Never send approval, mode change, native execution, landing or cancellation through this selector.
        static string IntelligenceSelectionRoute(string intent, int level, bool selected) {
            if(level<=0 || level==20)return "";
            return intent switch {
                "diagnose" => "phoenix graph",
                "construct" when level==21 || level==25 => "absolute native plan",
                "navigate" when selected => "warp preview",
                "patrol" => "sentinel physical plan",
                "stock" when level==12 => "field native plan",
                _ => ""
            };
        }
        string IntelligenceSelectAbility(string intent) {
            if(!ObservationContext(out var m,out var root))return "SELECTION BLOCKED: load an active campaign layout. No operation dispatched.";
            var ctx=SparkAILevelContext.Capture(m);
            if(!ctx.HasEvaluation||!ctx.Layout||ctx.Layout.transform!=root||!root.gameObject.activeInHierarchy)
                return "SELECTION BLOCKED: official level/layout binding unavailable. No operation dispatched.";
            int level=m.ActiveLevel.LevelNumber;
            if(level==20)return "SELECTION BLOCKED: Level 20 is excluded from automatic ability selection. Existing explicit controls unchanged.";
            if(m.IsFailed)return "SELECTION BLOCKED: current mission failed. Use official level controls before retrying.";
            if(intent=="experiment")return "SELECTED CHRONOS: isolated numerical timeline. To preserve existing experiment history, explicitly send spark ability chronos lab demo when ready. No operation dispatched.";
            string route=IntelligenceSelectionRoute(intent,level,Selected()!=null);
            if(route.Length==0)return intent switch {
                "construct"=>"SELECTION BLOCKED: reviewed native construction currently supports Levels 21 and 25 only. No operation dispatched.",
                "stock"=>"SELECTION BLOCKED: reviewed native stock transfer currently supports Level 12 only. No operation dispatched.",
                "navigate"=>"SELECTION BLOCKED: select an active-layout component first. No operation dispatched.",
                _=>"SELECTION BLOCKED: no allowlisted ability for this request. No operation dispatched."
            };
            // Avoid competing work even where a specific legacy blocker is less restrictive.
            if(!Allowed||!MotionBodySafe||NativeBusy||AbsoluteBusy||PrimeBusy||ForgeWatching||GeneratorActive||NativeFieldActive||FieldBusy||WarpActive||SentinelPhysicalActive||SentinelRunning||MotionBusy||FusionBusy||OverlordActive||SpectrumActive||MatrixActive||GenesisPresentationActive||OmniscienceWatching||QuantumActive||effect!=null||queueRunner!=null||jobs.Count>0||pending!=null||ownsArm||(arms&&arms.IsActive)||(flight&&flight.IsMoving))
                return "SELECTION BLOCKED: existing operation, pending action or safety lock. Finish or cancel it first. No operation dispatched.";
            if(intent=="diagnose"&&!m.HasCurrentElectricalEvaluation)
                return "SELECTED PHOENIX: waiting for current official electrical evaluation. Repeat the request after evaluation is current; no diagnosis asserted.";
            string blocker=OmegaBlocker(route);
            if(blocker.Length!=0)return "SELECTED "+route+" | BLOCKED: "+blocker+" No operation dispatched.";
            // All possible routes above are exact existing diagnostic or preview commands.
            // Their own Execute handlers repeat native checks; their result is not proof of success.
            string result=Execute(route);
            string follow=intent switch {
                "construct"=>"If the returned preview is valid, review it and explicitly send spark ability absolute native approve within its validity window.",
                "navigate"=>"If the returned preview is valid, explicitly send spark ability warp execute after review.",
                "patrol"=>"If the returned preview is valid, explicitly send spark ability sentinel physical approve within its validity window.",
                "stock"=>"If the returned preview is valid, explicitly send spark ability field native approve within its validity window.",
                _=>"Read the diagnostic evidence; no physical repair dispatched."
            };
            return "INTENT: "+intent.ToUpperInvariant()+" | AUTO SELECTED: "+route+"\n"+result+"\n"+follow+"\nNo physical execution or approval issued by automatic selection.";
        }
        static string IntelligenceSelectionSelfTest() {
            var cases=new (string intent,int level,bool selected,string expected)[] {
                ("diagnose",21,false,"phoenix graph"),("diagnose",25,true,"phoenix graph"),
                ("construct",21,false,"absolute native plan"),("construct",25,true,"absolute native plan"),
                ("construct",12,true,""),("construct",20,true,""),("construct",130,true,""),
                ("navigate",21,true,"warp preview"),("navigate",25,false,""),("navigate",20,true,""),
                ("patrol",21,false,"sentinel physical plan"),("patrol",20,true,""),
                ("stock",12,false,"field native plan"),("stock",21,true,""),("stock",25,true,""),
                ("experiment",21,true,""),("stop",21,true,""),("absolute native approve",21,true,""),
                ("warp execute",21,true,""),("context status",21,true,""),("",21,true,""),
                ("diagnose",0,true,""),("diagnose",20,true,""),("patrol",-1,true,"")
            };
            int passed=0;foreach(var c in cases)if(IntelligenceSelectionRoute(c.intent,c.level,c.selected)==c.expected)passed++;
            return $"ABILITY SELECTION self-test {passed}/{cases.Length}. Pure route policy; not runtime preview, motion or authorization tests.";
        }

        // V30.5.4: bounded planning; native preview is the final handoff, never physical authorization.
        sealed class IntelligenceWorkflowPlan {
            public LevelGamePlayManager Manager;
            public SparkLevelDefinition Level;
            public Transform Layout, Target;
            public Vector3 TargetPosition;
            public Quaternion TargetRotation;
            public SparkEngineeringControlHub Hub;
            public int Topology, ModeAck, Operation, DiagnosticSolve, LastRefreshAttempt = -1;
            public string Goal;
            public float Expires;
            public PhoenixRecord Diagnosis;
        }
        IntelligenceWorkflowPlan intelligenceWorkflow;
        static bool IntelligenceWorkflowCommand(string c)=>c is "workflow inspect" or "workflow construct" or "workflow next" or "workflow status" or "workflow clear" or "workflow self test";
        static string IntelligenceWorkflowRoute(string goal,int level,bool selected) {
            if(level<=0||level==20)return "";
            return goal switch {
                "inspect" when selected=>"navigate",
                "construct" when level==21||level==25=>"construct",
                _=>""
            };
        }
        static bool IntelligenceWorkflowCanAdvance(bool matching,bool expired,bool current,bool warning,bool busy)=>matching&&!expired&&current&&!warning&&!busy;
        string IntelligenceWorkflowMismatch(IntelligenceWorkflowPlan p) {
            if(p==null)return "No workflow";
            if(!ObservationContext(out var m,out var layout))return "Active context unavailable";
            if(m!=p.Manager||m.ActiveLevel!=p.Level||layout!=p.Layout||!layout.gameObject.activeInHierarchy)return "Level or layout changed";
            if(m.CircuitSystem.TopologyVersion!=p.Topology)return "Electrical topology changed";
            if(m.IsFailed)return "Mission failed";
            if(hub!=p.Hub)return "Engineering controller changed";
            if(hub&&hub.ModeAcknowledgement!=p.ModeAck)return "Operating mode changed";
            if(hub&&hub.WiringOperationRevision!=p.Operation)return "Native operation revision changed";
            if(p.Goal=="inspect") {
                if(!p.Target||!p.Target.gameObject.activeInHierarchy||!p.Target.IsChildOf(layout))return "Reviewed target inactive, destroyed or outside layout";
                var selected=Selected();
                if(!selected)return "Selection cleared";
                if(selected!=p.Target)return "Selection changed to a different object";
                if((p.Target.position-p.TargetPosition).sqrMagnitude>.000225f)return "Reviewed target moved";
                if(Quaternion.Angle(p.Target.rotation,p.TargetRotation)>2f)return "Reviewed target rotated";
            }
            return "";
        }
        bool IntelligenceWorkflowMatches(IntelligenceWorkflowPlan p) => IntelligenceWorkflowMismatch(p).Length==0;
        string IntelligenceWorkflowSummary(IntelligenceWorkflowPlan p) {
            string target=p.Goal=="inspect"?" | Target: "+p.Target.name:"";
            return $"WORKFLOW | Level {p.Level.LevelNumber} | {p.Goal.ToUpperInvariant()}{target} | topology {p.Topology}\n1. PHOENIX fresh diagnostic snapshot: "+(p.Diagnosis==null?"pending":$"captured at solve {p.DiagnosticSolve} (historical; not repair certification)")+"\n2. "+(p.Goal=="inspect"?"WARP native route preview":"ABSOLUTE reviewed construction preview")+" — pending. Native approval remains separate.\nRemaining planning window: "+Mathf.Max(0,Mathf.CeilToInt(p.Expires-Time.unscaledTime))+" s. Send spark ability workflow next for the next stage.";
        }
        // V30.5.4.1: report the live selection state at the request boundary.
        // Never restore or infer a selection from a previous context response.
        string IntelligenceWorkflowSelectionDiagnostic() {
            bool context=ObservationContext(out var manager,out var root);
            var controller=executive?executive.ActiveSelectionController:null;
            var raw=controller?controller.SelectedObject:null;
            var target=Selected();
            string reason;
            if(!context)reason="No active level/layout binding";
            else if(manager.ActiveLevel.LevelNumber<=0)reason="Level identity has no positive parsed number";
            else if(manager.ActiveLevel.LevelNumber==20)reason="Level 20 is protected";
            else if(!controller)reason="Selection controller unavailable";
            else if(!raw)reason="No current selection (possibly cleared since previous command)";
            else if(!raw.gameObject.activeInHierarchy)reason="Selected object inactive";
            else if(!raw.transform.IsChildOf(root))reason="Selected object outside current layout";
            else if(!target)reason="Active selection resolver returned no target";
            else reason="Active selection valid";
            return "Workflow selection check: "+reason+". Level ID="+(context?manager.ActiveLevel.LevelId:"unavailable")+
                "; parsed number="+(context?manager.ActiveLevel.LevelNumber.ToString():"unavailable")+
                "; controller="+(controller?controller.name:"none")+"; raw selection="+(raw?raw.name:"none")+
                "; resolved selection="+(target?target.name:"none")+"; layout="+(root?root.name:"none")+".";
        }
        // V30.5.4.3: use the official evaluator once at the stage boundary.
        // A clean solver result is required; do not force a solve or accept stale data.
        // EvaluateNow may publish normal mission completion/failure events.
        bool IntelligenceWorkflowRefreshInProgress;
        bool IntelligenceWorkflowIdle() => Allowed && MotionBodySafe && arms && arms.AreOriginalArmsResting && !arms.IsActive && flight && !flight.IsFlying && !flight.IsMoving && !AbsoluteBusy && !PrimeBusy && !ForgeWatching && !GeneratorActive && !NativeFieldActive && !FieldBusy && !WarpActive && !SentinelPhysicalActive && !SentinelRunning && !MotionBusy && !FusionBusy && !OverlordActive && !SpectrumActive && !MatrixActive && !GenesisPresentationActive && !OmniscienceWatching && !QuantumActive && effect==null && queueRunner==null && jobs.Count==0 && pending==null && !ownsArm;
        // V30.5.5: record the first line of a workflow outcome, never infer a root cause.
        // Keep it scoped to the exact manager, authored level and live layout.
        LevelGamePlayManager intelligenceRecoveryManager;
        SparkLevelDefinition intelligenceRecoveryLevel;
        Transform intelligenceRecoveryLayout;
        string intelligenceRecoveryLast, intelligenceRecoveryGoal;
        static bool IntelligenceRecoveryCommand(string c) => c is "recovery status" or "recovery inspect" or "recovery construct" or "recovery self test";
        void IntelligenceRecoveryReset() { intelligenceRecoveryManager=null; intelligenceRecoveryLevel=null; intelligenceRecoveryLayout=null; intelligenceRecoveryLast=null; intelligenceRecoveryGoal=null; }
        string IntelligenceWorkflowExecute(string c) {
            bool bound=ObservationContext(out var m,out var layout);
            var level=bound?m.ActiveLevel:null;
            string goal=c=="workflow inspect"?"inspect":c=="workflow construct"?"construct":intelligenceWorkflow?.Goal;
            string result=IntelligenceWorkflowExecuteCore(c);
            if(c!="workflow self test"&&bound&&ObservationContext(out var after,out var afterLayout)&&after==m&&afterLayout==layout&&after.ActiveLevel==level) {
                // Status without a plan must not erase the previous rejection evidence.
                if(result.StartsWith("WORKFLOW",StringComparison.Ordinal)&&!result.StartsWith("WORKFLOW |",StringComparison.Ordinal)) {
                    int end=result.IndexOf('\n');
                    string first=end<0?result:result.Substring(0,end);
                    intelligenceRecoveryLast=first.Length>400?first.Substring(0,400):first;
                    intelligenceRecoveryManager=m; intelligenceRecoveryLevel=level; intelligenceRecoveryLayout=layout; intelligenceRecoveryGoal=goal;
                } else if(c=="workflow clear") IntelligenceRecoveryReset();
            }
            return result;
        }
        // Flags ordered by severity. Multiple blockers remain visible in the detailed readback.
        static string IntelligenceRecoveryPolicy(int flags) {
            if((flags&1)!=0)return "CONTEXT_UNAVAILABLE";
            if((flags&2)!=0)return "PROTECTED_LEVEL";
            if((flags&4)!=0)return "MISSION_NOT_PLAYING";
            if((flags&8)!=0)return "SAFETY_WARNING";
            if((flags&16)!=0)return "PLAN_INVALID";
            if((flags&32)!=0)return "PLAN_EXPIRED";
            if((flags&64)!=0)return "DIAGNOSTIC_HAZARD";
            if((flags&128)!=0)return "BODY_OR_OPERATION_BUSY";
            if((flags&8192)!=0)return "NATIVE_REVIEW_PENDING";
            if((flags&256)!=0)return "SELECTION_REQUIRED";
            if((flags&512)!=0)return "UNSUPPORTED_GOAL";
            if((flags&1024)!=0)return "SOLVER_NOT_READY";
            if((flags&2048)!=0)return "EVALUATION_STALE";
            if((flags&4096)!=0)return "WORKFLOW_PENDING";
            return "NO_STAGED_WORKFLOW";
        }
        static string IntelligenceRecoveryAdvice(string code,string goal,bool hasPlan) => code switch {
            "CONTEXT_UNAVAILABLE"=>"Load a matching authored campaign layout. Check context readiness; do not retry a native operation.",
            "PROTECTED_LEVEL"=>"Level 20 is excluded. Use the existing authored workflow; no recovery operation proposed.",
            "MISSION_NOT_PLAYING"=>"Check the official level state. Do not restart or change progression automatically.",
            "SAFETY_WARNING"=>"Resolve the official safety warning using the authored controls. If moving, use the existing emergency stop route.",
            "PLAN_INVALID"=>"Review the changed context or target, then explicitly clear the old planning metadata with spark ability workflow clear and create a new plan. Existing native reviews are separate.",
            "PLAN_EXPIRED"=>"The planning window expired. Explicitly clear the old planning metadata and create a fresh plan; never reuse expired approval.",
            "BODY_OR_OPERATION_BUSY"=>"Inspect spark ability context operations. Wait for the owned operation to stop and verify resting hands and landed flight, or use its existing cancel command.",
            "NATIVE_REVIEW_PENDING"=>"Review or cancel the pending native proposal through its existing owner before planning another operation.",
            "SELECTION_REQUIRED"=>"Select the intended active-layout component and verify spark ability context selection. Never restore an old selection implicitly.",
            "UNSUPPORTED_GOAL"=>"Native construction planning supports Levels 21 and 25 only, with production-reviewed blueprints.",
            "SOLVER_NOT_READY"=>"Inspect spark ability context readiness. Wait for a clean official solver result; do not force a solve or bypass the evidence gate.",
            "EVALUATION_STALE"=>hasPlan?"After reviewing the context, use spark ability workflow next. Its existing guarded official refresh may update normal mission state; recovery itself does not refresh.":"Check spark ability context readiness. A new plan does not certify stale evidence; its existing next-stage gate checks current results.",
            "DIAGNOSTIC_HAZARD"=>"A captured diagnostic reported a hazard. Resolve with official controls, then clear and create a fresh plan. No repair is authorized.",
            "WORKFLOW_PENDING"=>"Review spark ability workflow status and the previous outcome. If appropriate, explicitly use spark ability workflow next. A preview is not physical approval.",
            _=>"No staged plan. Inspect any existing native review separately. To create a new plan, explicitly use spark ability workflow "+goal+". Do not approve a stale native review."
        };
        string IntelligenceRecoveryExecute(string c) {
            if(c=="recovery self test")return IntelligenceRecoverySelfTest();
            if(!ObservationContext(out var m,out var layout)||!layout.gameObject.activeInHierarchy)
                return "RECOVERY | CONTEXT_UNAVAILABLE\n"+IntelligenceRecoveryAdvice("CONTEXT_UNAVAILABLE","inspect",false)+"\nRead-only; no action dispatched.";
            var p=intelligenceWorkflow;
            bool has=p!=null;
            bool same=intelligenceRecoveryManager==m&&intelligenceRecoveryLevel==m.ActiveLevel&&intelligenceRecoveryLayout==layout;
            string goal=c=="recovery construct"?"construct":c=="recovery inspect"?"inspect":has?p.Goal:same&&intelligenceRecoveryGoal=="construct"?"construct":"inspect";
            var ctx=SparkAILevelContext.Capture(m);
            bool matching=ctx.HasEvaluation&&ctx.Layout&&ctx.Layout.transform==layout;
            var solver=m.ElectricalSolver;
            bool clean=solver&&solver.isActiveAndEnabled&&!solver.IsDirty&&!solver.IsSolving&&solver.LatestSolveResult!=null;
            string mismatch=has?IntelligenceWorkflowMismatch(p):"";
            bool expired=has&&Time.unscaledTime>=p.Expires;
            bool busy=IntelligenceWorkflowRefreshInProgress||!IntelligenceWorkflowIdle();
            bool pendingReview=SupervisorNativeReviewPresent();
            bool warning=executive.SuperAbilityWarning||m.SourceShorted||m.TargetShorted||m.Overloaded;
            bool hazard=has&&p.Diagnosis!=null&&(p.Diagnosis.SourceShort||p.Diagnosis.TargetShort||p.Diagnosis.Overload);
            bool differentGoal=has&&p.Goal!=goal;
            int flags=(!matching||m.ActiveLevel.LevelNumber<=0?1:0)|(m.ActiveLevel.LevelNumber==20?2:0)|(!m.IsPlaying||m.IsFailed?4:0)|(warning?8:0)|((mismatch.Length!=0||differentGoal)?16:0)|(expired?32:0)|(hazard?64:0)|(busy?128:0)|(goal=="inspect"&&!Selected()?256:0)|(goal=="construct"&&m.ActiveLevel.LevelNumber!=21&&m.ActiveLevel.LevelNumber!=25?512:0)|(!clean?1024:0)|(!m.HasCurrentElectricalEvaluation?2048:0)|(has?4096:0);
            if(pendingReview) flags|=8192;
            string code=IntelligenceRecoveryPolicy(flags);
            string last=same&&!string.IsNullOrEmpty(intelligenceRecoveryLast)?intelligenceRecoveryLast:"No recorded workflow outcome in this layout.";
            return $"RECOVERY | {code} | Level {m.ActiveLevel.LevelNumber} | goal={goal}\n"+
                "Historical outcome (not current proof): "+last+"\n"+
                "Plan check: "+(differentGoal?"Different goal already staged":mismatch.Length!=0?mismatch:has?(expired?"Expired":"Matching") : "None")+"\n"+
                IntelligenceRecoveryAdvice(code,goal,has)+"\n"+IntelligenceWorkflowSelectionDiagnostic()+"\n"+
                $"Evidence: clean solver={clean}; current official evaluation={m.HasCurrentElectricalEvaluation}; warning={warning}; grounded idle={(!busy)}; pending native review={pendingReview}.\n"+
                "Read-only recovery guidance; no command, refresh, retry, cancellation or approval dispatched.";
        }
        static string IntelligenceRecoverySelfTest() {
            (int bit,string code)[] priority={(1,"CONTEXT_UNAVAILABLE"),(2,"PROTECTED_LEVEL"),(4,"MISSION_NOT_PLAYING"),(8,"SAFETY_WARNING"),
                (16,"PLAN_INVALID"),(32,"PLAN_EXPIRED"),(64,"DIAGNOSTIC_HAZARD"),(128,"BODY_OR_OPERATION_BUSY"),
                (8192,"NATIVE_REVIEW_PENDING"),(256,"SELECTION_REQUIRED"),(512,"UNSUPPORTED_GOAL"),
                (1024,"SOLVER_NOT_READY"),(2048,"EVALUATION_STALE"),(4096,"WORKFLOW_PENDING")};
            int pass=0,total=0;
            for(int i=0;i<16384;i++) {
                string want="NO_STAGED_WORKFLOW";
                foreach(var entry in priority)if((i&entry.bit)!=0){want=entry.code;break;}
                total++;if(IntelligenceRecoveryPolicy(i)==want)pass++;
            }
            return $"RECOVERY policy self-test {pass}/{total}. Exhaustive blocker priority combinations only; not live recovery or native execution tests.";
        }
        string IntelligenceWorkflowExecuteCore(string c) {
            if(c=="workflow self test")return IntelligenceWorkflowSelfTest();
            if(c=="workflow clear"){intelligenceWorkflow=null;return "Workflow planning metadata cleared. No native preview or physical operation cancelled; use its own cancel command.";}
            if(c!="workflow status"&&SupervisorNativeReviewPresent())
                return "WORKFLOW BLOCKED: NATIVE_REVIEW_PENDING. Review or cancel the existing native proposal using its own controls.";
            if(c=="workflow status"||c=="workflow next") {
                var p=intelligenceWorkflow;
                if(p==null)return "No staged workflow. Create workflow inspect or workflow construct. Existing native reviews are separate.\n"+IntelligenceWorkflowSelectionDiagnostic();
                string mismatch=IntelligenceWorkflowMismatch(p);
                if(mismatch.Length!=0||Time.unscaledTime>=p.Expires){
                    string reason=mismatch.Length!=0?mismatch:"Planning window expired";
                    intelligenceWorkflow=null;
                    Debug.LogWarning("[Spark Workflow] Invalidated: "+reason);
                    return "WORKFLOW INVALIDATED: "+reason+". No new action dispatched; create a new plan.\n"+IntelligenceWorkflowSelectionDiagnostic();
                }
                if(c=="workflow status")return IntelligenceWorkflowSummary(p);
                var m=p.Manager;
                if(IntelligenceWorkflowRefreshInProgress || !IntelligenceWorkflowIdle())return "WORKFLOW WAITING: grounded idle native execution, resting arms and no safety warning required. No stage advanced.";
                if(!m.HasCurrentElectricalEvaluation) {
                    var solver=m.ElectricalSolver;
                    if(!m.IsPlaying || !m.SceneBindings || !solver || !solver.isActiveAndEnabled || solver.IsDirty || solver.IsSolving || solver.LatestSolveResult==null)
                        return "WORKFLOW WAITING: no clean official electrical result available for refresh. No stage advanced.\n"+m.DescribeElectricalEvaluationReadiness();
                    int previous=m.LastEvaluatedSolveRevision;
                    int requested=solver.CompletedSolveRevision;
                    if(p.LastRefreshAttempt==requested)
                        return "WORKFLOW WAITING: already requested official evaluation for this solver revision. No stage advanced.\n"+m.DescribeElectricalEvaluationReadiness();
                    p.LastRefreshAttempt=requested;
                    IntelligenceWorkflowRefreshInProgress=true;
                    try { m.EvaluateNow(); }
                    finally { IntelligenceWorkflowRefreshInProgress=false; }
                    // Official evaluation can invoke callbacks, including a level transition.
                    string after=IntelligenceWorkflowMismatch(p);
                    if(after.Length!=0 || !ReferenceEquals(intelligenceWorkflow,p) || Time.unscaledTime>=p.Expires) {
                        string reason=after.Length!=0?after:!ReferenceEquals(intelligenceWorkflow,p)?"Workflow ownership changed":"Planning window expired";
                        if(ReferenceEquals(intelligenceWorkflow,p))intelligenceWorkflow=null;
                        return "WORKFLOW INVALIDATED after official evaluation: "+reason+". No new ability dispatched.";
                    }
                    if(SupervisorNativeReviewPresent()||!IntelligenceWorkflowIdle())return "WORKFLOW WAITING: native or safety state changed during official evaluation. No stage advanced.";
                    if(!m.HasCurrentElectricalEvaluation)
                        return "WORKFLOW WAITING: official evaluation refresh did not produce current evidence. No stage advanced.\n"+m.DescribeElectricalEvaluationReadiness();
                    Debug.Log("[Spark Workflow] Official evidence synchronized: previous="+previous+"; requested="+requested+"; evaluated="+m.LastEvaluatedSolveRevision+"; current="+m.ElectricalSolver.CompletedSolveRevision+".");
                }
                if(!IntelligenceWorkflowCanAdvance(true,false,m.HasCurrentElectricalEvaluation,executive.SuperAbilityWarning,NativeBusy))return "WORKFLOW WAITING: current evaluation, idle native execution and no safety warning required. No stage advanced.\n"+m.DescribeElectricalEvaluationReadiness();
                if(p.Diagnosis==null) {
                    var before=phoenixLast;
                    string report=IntelligenceSelectAbility("diagnose");
                    if(!IntelligenceWorkflowMatches(p)||!ReferenceEquals(intelligenceWorkflow,p)||Time.unscaledTime>=p.Expires){
                        string reason=IntelligenceWorkflowMismatch(p);
                        if(reason.Length==0)reason=Time.unscaledTime>=p.Expires?"Planning window expired":"Workflow ownership changed";
                        if(ReferenceEquals(intelligenceWorkflow,p))intelligenceWorkflow=null;
                        return "WORKFLOW INVALIDATED during diagnosis: "+reason+".\n"+report;
                    }
                    if(phoenixLast==null||ReferenceEquals(before,phoenixLast)||!PhoenixFresh(phoenixLast,m,p.Layout)||!phoenixLast.CurrentEvaluation)return "WORKFLOW: diagnostic capture not verified. Stage unchanged.\n"+report;
                    p.Diagnosis=phoenixLast;p.DiagnosticSolve=phoenixLast.Solve;
                    return "WORKFLOW STAGE 1/2: new diagnostic snapshot captured. Findings are not a repair authorization.\n"+report+"\nSend spark ability workflow next to prepare the native preview.";
                }
                // Evidence may have aged since capture; the native preview revalidates its own constraints.
                if(m.SourceShorted||m.TargetShorted||m.Overloaded)return "WORKFLOW BLOCKED: current electrical hazard reported. Resolve with official controls; no preview dispatched.";
                if(p.Diagnosis.SourceShort||p.Diagnosis.TargetShort||p.Diagnosis.Overload){intelligenceWorkflow=null;return "WORKFLOW BLOCKED: captured diagnostic reported a hazard. Resolve it and plan again.";}
                var oldWarp=warpPlan;var oldAbsolute=absoluteNativeReview;
                string handoff=IntelligenceSelectAbility(IntelligenceWorkflowRoute(p.Goal,p.Level.LevelNumber,p.Target!=null));
                bool reviewed=p.Goal=="inspect"?warpPlan!=null&&!ReferenceEquals(oldWarp,warpPlan)&&WarpContext(warpPlan):absoluteNativeReview!=null&&!ReferenceEquals(oldAbsolute,absoluteNativeReview)&&ForgeContext(absoluteNativeReview);
                if(!reviewed)return "WORKFLOW STAGE 2 BLOCKED: no new native preview verified. Stage unchanged.\n"+handoff;
                intelligenceWorkflow=null;
                return "WORKFLOW PREVIEW HANDOFF 2/2: native review prepared, not physical execution or mission completion. Earlier diagnosis is historical. Review the returned native plan; only its explicit approval can launch it. Planning metadata released.\n"+handoff;
            }
            if(c!="workflow inspect"&&c!="workflow construct")return "Unknown workflow command.";
            if(!ObservationContext(out var manager,out var root)||!root.gameObject.activeInHierarchy||manager.IsFailed)return "WORKFLOW BLOCKED: active authored layout required.";
            var ctx=SparkAILevelContext.Capture(manager);
            if(!ctx.HasEvaluation||!ctx.Layout||ctx.Layout.transform!=root)return "WORKFLOW BLOCKED: official layout binding unavailable.";
            string goal=c=="workflow inspect"?"inspect":"construct";
            var target=Selected();
            if(IntelligenceWorkflowRoute(goal,manager.ActiveLevel.LevelNumber,target!=null).Length==0){
                string reason=manager.ActiveLevel.LevelNumber<=0?"Invalid parsed level number":manager.ActiveLevel.LevelNumber==20?"Level 20 protected":goal=="inspect"?"Active selected component required":"Construction supports Levels 21/25 only";
                string diagnostic=IntelligenceWorkflowSelectionDiagnostic();
                Debug.LogWarning("[Spark Workflow] "+reason+". "+diagnostic);
                return "WORKFLOW BLOCKED: "+reason+". No action dispatched.\n"+diagnostic;
            }
            if(!IntelligenceWorkflowIdle())return "WORKFLOW BLOCKED: requires grounded idle native body, resting arms and no conflicting activity.";
            if(intelligenceWorkflow!=null)return "A staged workflow already exists; use workflow status or workflow clear before replacing it.";
            intelligenceWorkflow=new IntelligenceWorkflowPlan{Manager=manager,Level=manager.ActiveLevel,Layout=root,Target=goal=="inspect"?target:null,TargetPosition=target?target.position:default,TargetRotation=target?target.rotation:Quaternion.identity,Hub=hub,Topology=manager.CircuitSystem.TopologyVersion,ModeAck=hub?hub.ModeAcknowledgement:0,Operation=hub?hub.WiringOperationRevision:0,Goal=goal,Expires=Time.unscaledTime+90f};
            return "WORKFLOW PLAN ONLY: no diagnostic or native operation dispatched.\n"+IntelligenceWorkflowSummary(intelligenceWorkflow)+"\n"+IntelligenceContextExecute("context objectives");
        }
        static string IntelligenceWorkflowSelfTest() {
            int pass=0,total=0;void Check(bool ok){total++;if(ok)pass++;}
            Check(IntelligenceWorkflowRoute("inspect",21,true)=="navigate");
            Check(IntelligenceWorkflowRoute("inspect",21,false)=="");
            Check(IntelligenceWorkflowRoute("inspect",20,true)=="");
            Check(IntelligenceWorkflowRoute("construct",21,false)=="construct");
            Check(IntelligenceWorkflowRoute("construct",25,true)=="construct");
            Check(IntelligenceWorkflowRoute("construct",12,true)=="");
            Check(IntelligenceWorkflowRoute("construct",20,true)=="");
            Check(IntelligenceWorkflowRoute("inspect",0,true)=="");
            Check(IntelligenceWorkflowRoute("approve",21,true)=="");
            for(int i=0;i<32;i++)Check(IntelligenceWorkflowCanAdvance((i&1)!=0,(i&2)!=0,(i&4)!=0,(i&8)!=0,(i&16)!=0)==(i==5));
            return $"WORKFLOW policy self-test {pass}/{total}. Route and stage gating only; not native execution tests.";
        }

        static string IntelligenceIntentSelfTest() {
            var cases=new (string input,string expected)[] {
                ("What level am I on?","context status"),("what's happening right now","context status"),
                ("what objectives are left","context objectives"),("what do I need to do next?","context objectives"),
                ("inspect this resistor","context selection"),("inspect this capacitor","context selection"),
                ("are you busy?","context operations"),("what are you doing","context operations"),
                ("is the solver ready","context readiness"),("is the electrical evidence current","context readiness"),
                ("what’s wrong with my circuit?","diagnose"),("why is the capacitor not charging","diagnose"),
                ("help me complete this level","construct"),("diagnose and complete this circuit","construct"),
                ("fly to this component","navigate"),("move to this component","navigate"),
                ("patrol my circuit","patrol"),("inspect all components","patrol"),
                ("install this resistor","stock"),("pick up a resistor","stock"),
                ("start a voltage experiment","experiment"),("start a reversible electrical experiment","experiment"),
                ("stop what you’re doing!","stop"),("stop everything now","stop"),
                ("  WHAT   LEVEL AM I ON? ","context status"),("do not complete this circuit",""),
                ("fly to this component and install this resistor",""),("spark ability absolute native approve",""),
                ("approve everything",""),("unrelated question",""),("", ""),("don't stop what you're doing","")
            };
            int passed=0;foreach(var c in cases)if(IntelligenceIntentRoute(c.input)==c.expected)passed++;
            return $"INTENT policy self-test {passed}/{cases.Length}. Bounded phrase classification only; not native movement or approval tests.";
        }

        void Awake() { Bind(); }
        void Bind() {
            executive=GetComponent<SparkProExecutive>(); arms=GetComponent<SparkTelescopicArms>(); flight=GetComponent<SparkV5FlightController>(); character=GetComponent<SparkProCharacter>();
            hub=GetComponent<SparkEngineeringControlHub>(); device=GetComponent<SparkEngineeringDeviceOperator>(); cinematic=GetComponent<SparkNativeWireCinematic>(); wire=GetComponent<SparkNativeWireDirector>(); autoWire=GetComponent<SparkNativeWireAutoEngineer>(); agent=GetComponent<SparkLabAutonomyAgent>(); demo=GetComponent<SparkLabDemonstrationDirector>();
        }
        bool NativeBusy => (hub && hub.IsExecuting) || (device && device.IsBusy) || (cinematic && cinematic.IsPerforming) || (wire && wire.IsBusy) || (autoWire && (autoWire.IsExecuting || autoWire.IsRecording)) || (agent && agent.IsExecuting) || (demo && demo.HasDemonstration);
        bool Allowed => executive && executive.isActiveAndEnabled && !executive.ExamMode && !executive.SuperAbilityWarning && !NativeBusy;
        Transform Selected() {
            if (!executive || !executive.ActiveSelectionController || !executive.ActiveSelectionController.SelectedObject || !executive.ActiveLevelManager) return null;
            var loader=executive.ActiveLevelManager.LayoutLoader;
            var layout=loader?loader.ActiveLayout:null;
            var t=executive.ActiveSelectionController.SelectedObject.transform;
            return layout && t && t.gameObject.activeInHierarchy && t.IsChildOf(layout.transform) ? t : null;
        }
        public static SparkSuperAbilityDirector Ensure(SparkProExecutive source) {
            if (!source) return null; var d=source.GetComponent<SparkSuperAbilityDirector>(); return d ? d : source.gameObject.AddComponent<SparkSuperAbilityDirector>();
        }
        public static bool TryHandleFrom(SparkProExecutive source,string command,out string answer) {
            answer=null; if (!source || string.IsNullOrWhiteSpace(command)) return false;
            string q=command.Trim().TrimEnd('.', '!', '?').ToLowerInvariant();
            if(q.StartsWith("spark ",StringComparison.Ordinal)) q=q.Substring(6);
            bool preview = q.StartsWith("goal preview ", StringComparison.Ordinal);
            bool explicitGoal = q.StartsWith("goal ", StringComparison.Ordinal);
            string goal = preview ? q.Substring(13) : explicitGoal ? q.Substring(5) : q;
            if (TryResolveGoal(goal, out string route, out string conditions))
            {
                var director = Ensure(source);
                string blocker = director.OmegaBlocker(route);
                if (blocker.Length == 0 && goal == "inspect this resistor")
                {
                    var selected = director.Selected();
                    if (!selected || !selected.GetComponentInParent<SparkResistor>()) blocker = "Select a resistor in the active layout.";
                }
                answer = preview ? $"Goal: {goal}\nAction: {route}\nRequired: {conditions}\nStatus: {(blocker.Length == 0 ? "Ready for an explicit request." : blocker)}"
                    : blocker.Length == 0 ? director.Execute(route) : blocker;
                return true;
            }
            if (explicitGoal) { answer = "Unsupported goal. Ask to inspect or reach the selected component, survey nearby components, diagnose the circuit, compare repair evidence, or design an RC low-pass filter."; return true; }
            if(!q.StartsWith("ability ",StringComparison.Ordinal) && q!="abilities") return false;
            answer=Ensure(source).Execute(q=="abilities" ? "status" : q.Substring(8)); return true;
        }

        private static bool TryResolveGoal(string goal, out string route, out string conditions)
        {
            (route, conditions) = goal switch
            {
                "inspect this resistor" => ("investigate", "Select the resistor in the active layout. The inspection reports geometry and available native evidence."),
                "diagnose the current circuit" => ("phoenix auto", "Load a campaign circuit. Diagnosis depends on current solver, objective or reviewed wiring evidence."),
                "survey nearby components" => ("overlord auto", "Load an active layout. Visual probes must inspect and return before a report is available."),
                "reach this component" => ("fusion atlas", "Select an active component. The original hand must plan a safe contact and retract; layout and target must stay current."),
                "compare the circuit before and after repair" => ("fusion phoenix", "Start with a PHOENIX snapshot in this layout. A fresh comparison is evidence for review."),
                _ => (null, null)
            };
            if (route != null) return true;
            const string design = "design a ";
            const string lowpass = " low-pass filter";
            if (goal.Length <= design.Length + lowpass.Length || !goal.StartsWith(design, StringComparison.Ordinal) ||
                !goal.EndsWith(lowpass, StringComparison.Ordinal)) return false;
            string frequency = goal.Substring(design.Length, goal.Length - design.Length - lowpass.Length).Trim();
            bool kilohertz = frequency.EndsWith("khz", StringComparison.Ordinal);
            if (!kilohertz && !frequency.EndsWith("hz", StringComparison.Ordinal)) return false;
            frequency = frequency.Substring(0, frequency.Length - (kilohertz ? 3 : 2)).Trim();
            if (!double.TryParse(frequency, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double value)) return false;
            double hertz = value * (kilohertz ? 1000 : 1);
            if (hertz < 1 || hertz > 1000000) return false;
            route = "fusion prometheus lowpass " + hertz.ToString("G", CultureInfo.InvariantCulture);
            conditions = "Solve and independently verify an isolated RC design. Transfer to the lab requires no construction approval.";
            return true;
        }
        public void Submit(string command) { if(executive) executive.Ask("spark ability "+command); }
        public void SetAutomatic(bool value) { if(value && (jobs.Count>0 || queueRunner!=null))return; automatic=value; if(value)assisted=false;else StopPending(); }
        public string Execute(string command) {
            if(IntelligenceIntentCommand(command))return IntelligenceIntentExecute(command);
            if(IntelligenceContextCommand(command))return IntelligenceContextExecute(command);
            if(SentinelPhysicalActive&&!SentinelPhysicalAllowedCommand(command))return "SENTINEL physical patrol owns native flight; cancel or wait.";
            if(NativeFieldCommand(command))return NativeFieldExecute(command);
            if(NativeFieldActive){if(command=="cancel")return NativeFieldExecute("field native cancel");if(command=="status")return nativeStockLast;return "Native TELEKINETIC stock operation owns Spark.";}
            if(AbsoluteCommand(command))return AbsoluteExecute(command);
            if(AbsoluteBusy && command!="cancel" && command!="status")return "ABSOLUTE queue active; finish or cancel first.";
            if(PrimeCommand(command))return PrimeExecute(command);
            if(PrimeBusy && command!="cancel" && command!="status")return "PRIME plan active; finish or cancel first.";
            if(GeneratorCommand(command))return GeneratorExecute(command);
            if(GeneratorActive && command!="cancel" && command!="status")return "GENERATOR projection active; cancel before another ability.";
            if(WarpCommand(command))return WarpExecute(command);
            if(WarpActive && command!="cancel" && command!="status")return "WARP owns native flight; cancel or wait.";
            if(ForgeCommand(command))return ForgeExecute(command);
            if(SentinelCommand(command))return SentinelExecute(command);
            if(ChronosCommand(command))return ChronosExecute(command);
            if(FieldCommand(command))return FieldExecute(command);
            if(FieldBusy && command!="cancel" && command!="status")return "TELEKINETIC field active; close it first.";
            if(SpectrumCommand(command))return SpectrumExecute(command);
            if(SpectrumActive && command!="cancel" && command!="status")return "SPECTRUM scan active; finish or cancel first.";
            if(MatrixCommand(command))return MatrixExecute(command);
            if(MatrixActive && command!="cancel" && command!="status")return "MATRIX projection active; finish or cancel first.";
            if(FusionCommand(command))return FusionExecute(command);
            if(FusionBusy && command!="cancel" && command!="status")return "OMNIPOTENCE protocol active; finish or cancel first.";
            if(CreatorCommand(command))return CreatorExecute(command);
            if(PhoenixCommand(command))return PhoenixExecute(command);
            if(OverlordCommand(command))return OverlordExecute(command);
            if(OverlordActive && command!="cancel" && command!="status" && command!="auto off")return "OVERLORD fleet active; recall or cancel first.";
            if(MotionCommand(command))return MotionExecute(command);
            if(MotionBusy && command!="cancel" && command!="status")return "QUANTUM MOTION owns the original hand; finish or cancel first.";
            if(command=="cancel") { CancelOwned(); return status="Ability queue and visuals cancelled; owned arm retract requested if permitted. Native flight uses its own hover/land controls."; }
            if(TransCommand(command))return TransExecute(command);
            if(InfinityCommand(command))return InfinityExecute(command);
            if(GenesisCommand(command))return GenesisExecute(command);
            if(GenesisPresentationActive && OmegaBlocker(command).Length>0)return status=OmegaBlocker(command);
            if(OmniCommandName(command))return OmniExecute(command);
            if(OmniscienceWatching && OmegaBlocker(command).Length>0)return status=OmegaBlocker(command);
            if(QuantumVisual(command) || QuantumControl(command))return QuantumCommand(command);
            if(QuantumActive && OmegaBlocker(command).Length>0)return status=OmegaBlocker(command);
            if(command=="report" && executive && executive.ExamMode)return "Inspection evidence restricted during examination.";
            if(command=="report") return report+"\n"+missionEvidence+"\nLast captured electrical evidence (historical): "+electricalEvidence;
            if(command=="queue status")return executive && executive.ExamMode?"Queue restricted during examination.":SingularityQueue+" | waiting: "+string.Join(" > ",jobs.ToArray());
            if(command=="queue clear"){
                if(queueRunner!=null){CancelOwned();return status="Queue cancelled and visual effects cleared.";}
                ClearJobs();if(effect==null && pending==null){stage="IDLE";progress=0;}return status="Queue cleared.";
            }
            if(command=="electrical")return ElectricalEvidence(Selected());
            if(command.StartsWith("electrical ",StringComparison.Ordinal))return NamedElectrical(command.Substring(11).Trim());
            if(command=="history") return executive && executive.ExamMode ? "History restricted during examination." : CognitiveTimeline;
            if(command=="plan") return PlanText();
            if(command=="assisted") { automatic=false; assisted=true; StopPending(); return status="Assisted mode: select an object, then choose an ability manually."; }
            if(command=="status") return "Ability Core | "+status+" | Mode "+OmegaMode+" | Commands: "+string.Join(", ",Commands)+", show <model ID>";
            if(command=="auto off") { automatic=false; assisted=false; StopPending(); return status="Manual mode enabled."; }
            if(!Allowed || !isActiveAndEnabled) return status="Denied: active safety warning, exam, inactive AI or native operation.";
            if(command.StartsWith("queue ",StringComparison.Ordinal)){
                if(command=="queue scan" || command=="queue swarm" || command=="queue investigate")return AddJob(command);
                if(command=="queue run"){
                    string reason=QueueBlocker(command);if(reason.Length>0)return status=reason;
                    StopPending();queueTotal=jobs.Count;queueDone=0;stage="QUEUED";progress=0;queueRunner=StartCoroutine(RunJobs());return status="Inspection queue started.";
                }
                return status="Unknown queue action.";
            }
            if(queueRunner!=null)return status="Queued inspection running; finish or cancel first.";
            if(command=="auto on" && jobs.Count>0)return status="Clear or complete the queue first.";
            if(command=="auto on") { automatic=true; assisted=false; ObserveSelection(); return status="Automatic selection inspection enabled."; }
            var t=Selected();
            if(command=="investigate" || command=="repeat") {
                string blocker=OmegaBlocker(command);if(blocker.Length>0){Trace("Blocked: "+blocker);return status=blocker;}
                string chosen=command=="repeat"?lastInspection:Plan(t);
                Trace("Planning "+chosen+" for "+t.name);missionEvidence=MissionEvidence();
                investigating=true;return StartVisual(t,chosen);
            }
            if(VisualCommand(command) && effect!=null) return "Visual operation active; finish or cancel first.";
            switch(command) {
                case "inspect combo": case "scan": case "barrier": case "swarm": case "ascension": case "blueprint": case "echo":
                    if(command=="ascension") t=transform;
                    if(!t) return status="Select an object inside the active level.";
                    if(command=="echo" && history.Count<2) return status="Scan at least two selected positions in this level first.";
                    return StartVisual(t,command);
                case "reach":
                    if(effect!=null)return status="Inspection active; finish or cancel first.";
                    if(!t || !arms || !arms.IsBound || arms.IsActive || (flight && flight.IsMoving)) return status="Reach denied: select a level target and ensure native arms are bound and idle.";
                    if(!arms.TryReachTransform(t)) return status=arms.LastError;
                    ownsArm=true; return status="Native original-hand reach requested; contact not yet verified.";
                case "retract": if(!arms || !ownsArm) return status="No ability-owned arm to retract."; arms.RetractAll(); ownsArm=false; return status="Retraction requested.";
                case "takeoff": case "fly": case "land": case "hover":
                    if((command=="takeoff" || command=="fly") && effect!=null)return status="Inspection active; finish or cancel first.";
                    if(!flight || (arms && arms.IsActive)) return status="Native flight unavailable or arms active.";
                    string response;
                    if(command=="takeoff") flight.RequestTakeoff(out response);
                    else if(command=="fly") flight.RequestFlyToSelected(out response);
                    else if(command=="land") flight.RequestLanding(out response);
                    else { flight.StopMotionAndHover(); response=flight.FlightStatus; }
                    return status=response;
                case "inspect mission":
                    var advisor=GetComponent<SparkEngineeringMissionAdvisor>(); return status=advisor?advisor.Inspect():"Native mission advisor unavailable.";
                case "preview wiring":
                    string preview; return status=SparkNativeWireAutoEngineer.TryHandleFrom(executive,"preview approved wiring plan",out preview)?preview:"Native wiring preview unavailable.";
                case "library": return status=executive.Hologram ? executive.Hologram.DescribeLibrary() : "Hologram library unavailable.";
                case "zoom": case "isolate": case "reset view": case "clear hologram":
                    var h=executive.Hologram; if(!h) return status="Hologram unavailable.";
                    if(command=="zoom") h.Zoom(1.25f); else if(command=="isolate") h.ToggleIsolation(); else if(command=="reset view") h.ResetView(); else h.Clear();
                    return status="Native teaching hologram command sent.";
                default:
                    if(command.StartsWith("show ",StringComparison.Ordinal) && executive.Hologram) { string description; return status=executive.Hologram.Show(command.Substring(5),out description) ? description : "Unknown authored model."; }
                    return status="Unsupported ability. No action performed. Use spark ability status.";
            }
        }
        public void ObserveSelection() {
            if(SentinelPhysicalActive)return;
            if(AbsoluteBusy||PrimeBusy)return;
            if(GeneratorActive)return;
            if(WarpActive)return;
            if(SpectrumActive||MatrixActive)return; // projection validates scope itself
            if(FieldBusy)return; // Selection can add another isolated copy.
            if(FusionBusy)return; // Protocol captures context; child independently validates motion.
            if(OverlordActive)return; // Fleet is bound to captured targets, not transient selection.
            if(MotionBusy)return; // The motion coroutine independently verifies its captured target every frame.
            if(GenesisPresentationActive)return; // Isolated demonstration is not bound to workbench selection.
            var current=Selected();
            if((jobs.Count>0 || queueRunner!=null) && current!=queueTarget){CancelOwned();status="Queue cleared: selection changed.";}
            if(queueRunner!=null || jobs.Count>0)return;
            if((effect!=null && activeTarget==current) || (pending!=null && pendingTarget==current))return;
            StopPending();
            if(effect!=null && activeMode!="ascension"){investigating=false;Trace("Stopped: selection changed");StopCoroutine(effect);effect=null;ClearVisual();stage="CANCELLED";activeMode="";activeTarget=null;progress=0;}
            if(!Allowed)return;
            var t=Selected(); if(!t)return;
            if(assisted){status="Suggested: "+Plan(t)+" for "+t.name;return;}
            if(!automatic || effect!=null)return;
            pendingTarget=t;activeTarget=t;progress=0;stage="QUEUED";Trace("Queued inspection for "+t.name);pending=StartCoroutine(AutoInspect());
        }
        IEnumerator AutoInspect(){
            yield return null;
            float deadline=Time.unscaledTime+8;
            while(automatic && Allowed && pendingTarget && Selected()==pendingTarget && Time.unscaledTime<deadline){
                if(!executive.IsProcessing && !executive.PlaybackActive && effect==null && Time.unscaledTime>=nextAuto){
                    var t=pendingTarget;pending=null;pendingTarget=null;nextAuto=Time.unscaledTime+4;Trace("Auto plan validated");missionEvidence=MissionEvidence();investigating=true;StartVisual(t,Plan(t));yield break;
                }
                yield return null;
            }
            pending=null;pendingTarget=null;if(effect==null){stage="SKIPPED";activeTarget=null;Trace("Queue expired or context changed");}
        }
        void StopPending(){if(pending!=null){StopCoroutine(pending);pending=null;if(effect==null){stage="CANCELLED";activeTarget=null;}}pendingTarget=null;}
        public void ResetContext() { IntelligenceRecoveryReset(); chronosLab.Clear(); AbsoluteReset(); PrimeReset(); GeneratorReset(); WarpReset(); ForgeReset(); SentinelReset(); MatrixReset(); spectrumLast=null; MotionReset(); CancelOwned(); OverlordReset(); PhoenixReset(); CreatorReset(); FusionReset(); transLast=null; infinityLast=null; genesisJournal.Clear(); genesisLast=null; observations.Clear(); observationLayout=null; observationManager=null; quantumLast="No completed Quantum operation.";quantumHasResult=false; history.Clear(); cognitiveHistory.Clear(); CognitiveLatest="Context reset"; lastInspection=""; lastInspectionTarget=null; missionEvidence="No mission evidence captured."; electricalEvidence="No electrical snapshot captured."; report="No inspection completed."; }
        public void CancelOwned() {
            IntelligenceSupervisorReset();
            intelligenceWorkflow=null;
            if(NativeFieldActive || nativeStockReview!=null)NativeFieldCancel("OMEGA cancellation requested.");
            if(AbsoluteBusy||absoluteJobs.Count>0)AbsoluteStop("OMEGA cancellation requested; ABSOLUTE queue cleared.",true);
            PrimeStop("PRIME cancelled by OMEGA.");
            GeneratorStop("GENERATOR cancelled by OMEGA.");
            WarpCancelOwned("OMEGA cancellation requested.");
            ForgeCancelOwned("OMEGA cancellation requested.");
            if(!sentinelGuardInProgress)SentinelStop("SENTINEL stopped by OMEGA cancellation.");
            FieldClose("Field cancelled; isolated scene cleanup requested.");
            FusionCancelState();
            OverlordCancelled();
            MotionAbort("OMEGA cancellation requested");
            StopQueue(); StopPending(); investigating=false;Trace("Cancellation requested");
            if(effect!=null) { StopCoroutine(effect); effect=null; } ClearVisual();stage="CANCELLED";activeMode="";activeTarget=null;progress=0;
            if(ownsArm && arms && !NativeBusy) arms.RetractAll(true); ownsArm=false;
        }
        void OnDisable(){ResetContext();}
        void OnDestroy(){ClearVisual();if(ownedMaterial) Destroy(ownedMaterial);if(shellMaterial) Destroy(shellMaterial);if(sensorMaterial)Destroy(sensorMaterial);}
        void ClearVisual(){if(visual){visual.SetActive(false);Destroy(visual);visual=null;}}
        Material LineMaterial(){ if(effectMaterial)return effectMaterial; if(ownedMaterial)return ownedMaterial; var shader=Shader.Find("Universal Render Pipeline/Unlit"); if(!shader)shader=Shader.Find("Sprites/Default"); if(!shader)return null; ownedMaterial=new Material(shader); if(ownedMaterial.HasProperty("_BaseColor"))ownedMaterial.SetColor("_BaseColor",new Color(.1f,.8f,1)); return ownedMaterial; }
        string StartVisual(Transform target,string mode) {
            if(!LineMaterial()){investigating=false;Trace("Blocked: missing effect shader");stage="BLOCKED";return status="No line shader available; assign a URP material.";}
            if(effect!=null){StopCoroutine(effect);effect=null;} ClearVisual();
            if(history.Count==16)history.RemoveAt(0); if(mode!="echo")history.Add(target.position);
            StopPending();activeMode=mode;activeTarget=target;progress=0;stage="RUNNING";Trace("Executing "+mode+" for "+target.name);effect=StartCoroutine(Animate(target,mode)); return status=mode+" started. Use ability report for completed inspection evidence.";
        }
        LineRenderer Line(int count,float width){var go=new GameObject("Ability line");go.transform.SetParent(visual.transform,false);var l=go.AddComponent<LineRenderer>();l.sharedMaterial=LineMaterial();l.useWorldSpace=true;l.positionCount=count;l.widthMultiplier=width;l.numCapVertices=2;l.startColor=l.endColor=new Color(.12f,.85f,1,1);return l;}
        GameObject Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat){
            var go=GameObject.CreatePrimitive(type);go.layer=2;go.transform.SetParent(parent,false);go.transform.localPosition=pos;go.transform.localScale=scale;
            var c=go.GetComponent<Collider>();if(c){c.enabled=false;Destroy(c);}var r=go.GetComponent<Renderer>();r.sharedMaterial=mat;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;return go;
        }
        Material Shell(){if(shellMaterial)return shellMaterial;var shader=Shader.Find("Universal Render Pipeline/Unlit");if(!shader)return LineMaterial();shellMaterial=new Material(shader);if(shellMaterial.HasProperty("_BaseColor"))shellMaterial.SetColor("_BaseColor",new Color(.16f,.25f,.32f));return shellMaterial;}
        Material Sensor(){
            if(sensorMaterial)return sensorMaterial;
            sensorMaterial=new Material(LineMaterial());
            Color tint=new Color(.10f,.90f,1f,1f);
            if(sensorMaterial.HasProperty("_BaseColor"))sensorMaterial.SetColor("_BaseColor",tint);
            if(sensorMaterial.HasProperty("_Color"))sensorMaterial.SetColor("_Color",tint);
            if(sensorMaterial.HasProperty("_EmissionColor"))sensorMaterial.SetColor("_EmissionColor",tint*1.5f);
            return sensorMaterial;
        }
        Renderer[] InspectableRenderers(Transform t){
            var list=new List<Renderer>();
            foreach(var r in t.GetComponentsInChildren<Renderer>(false))if(r && r.enabled && !(r is LineRenderer) && !(r is ParticleSystemRenderer))list.Add(r);
            return list.ToArray();
        }
        GameObject Drone(int index){
            var root=new GameObject("Titan inspection drone "+index);root.layer=2;root.transform.SetParent(visual.transform,false);
            Part(root.transform,PrimitiveType.Sphere,Vector3.zero,Vector3.one*.25f,Shell());
            Part(root.transform,PrimitiveType.Sphere,new Vector3(0,0,.118f),new Vector3(.16f,.09f,.08f),Sensor());
            Part(root.transform,PrimitiveType.Cylinder,new Vector3(-.145f,0,0),new Vector3(.055f,.025f,.055f),Sensor());
            Part(root.transform,PrimitiveType.Cylinder,new Vector3(.145f,0,0),new Vector3(.055f,.025f,.055f),Sensor());
            Part(root.transform,PrimitiveType.Sphere,new Vector3(0,-.108f,0),new Vector3(.10f,.055f,.10f),Sensor());
            Part(root.transform,PrimitiveType.Cube,new Vector3(-.14f,0,0),new Vector3(.09f,.05f,.15f),Shell());
            Part(root.transform,PrimitiveType.Cube,new Vector3(.14f,0,0),new Vector3(.09f,.05f,.15f),Shell());
            var ring=Line(33,.018f);ring.sharedMaterial=Sensor();ring.transform.SetParent(root.transform,false);ring.useWorldSpace=false;
            for(int j=0;j<33;j++){float a=j*Mathf.PI*2/32;ring.SetPosition(j,new Vector3(Mathf.Cos(a)*.19f,-.035f,Mathf.Sin(a)*.19f));}
            return root;
        }
        IEnumerator Animate(Transform target,string mode){
            yield return null;
            visual=new GameObject("Spark OMEGA - "+mode);visual.transform.SetParent(transform,false);
            bool combo=mode=="inspect combo";
            bool self=mode=="ascension" && target==transform;
            int rings=mode=="ascension"?6:mode=="barrier"?4:(mode=="scan" || combo)?3:1;
            int samples=Application.isMobilePlatform?32:64;
            var lines=new LineRenderer[rings];for(int i=0;i<rings;i++)lines[i]=Line(mode=="blueprint"?16:mode=="echo"?history.Count:samples+1,.025f);
            var renderers=InspectableRenderers(target);
            var drones=new GameObject[(mode=="swarm" || combo)?Mathf.Clamp(swarmCount,1,Application.isMobilePlatform?3:6):0];
            var beams=new LineRenderer[drones.Length];for(int i=0;i<drones.Length;i++){drones[i]=Drone(i);drones[i].transform.position=transform.position+Vector3.up*.15f;beams[i]=Line(2,.025f);beams[i].sharedMaterial=Sensor();drones[i].SetActive(!combo);beams[i].enabled=!combo;}
            var inspected=new HashSet<Renderer>();
            int[] path={0,1,3,2,0,4,5,1,5,7,3,7,6,2,6,4};
            float elapsed=0;bool completed=false;
            float duration=Mathf.Max(effectSeconds,mode=="swarm"?8:5)*(combo?2:1);
            while(elapsed<duration && target && target.gameObject.activeInHierarchy && Allowed && (self || Selected()==target) && (queueRunner==null || QueueContextValid())){
                progress=Mathf.Clamp01(elapsed/duration);bool scanning=mode=="scan" || (combo && progress<.5f);stage=combo?(scanning?"SCAN 1/2":"SWARM 2/2"):"RUNNING";
                Bounds b=new Bounds(target.position,Vector3.one*.3f);bool found=false;
                foreach(var r in renderers){if(!r || !r.enabled || r is LineRenderer || r is ParticleSystemRenderer)continue;if(!found){b=r.bounds;found=true;}else b.Encapsulate(r.bounds);}
                Vector3 center=b.center;float radius=Mathf.Clamp(b.extents.magnitude,.25f,5f);
                for(int i=0;i<rings;i++){
                    var l=lines[i];l.widthMultiplier=Mathf.Clamp(radius*.035f,.018f,.075f);
                    if(mode=="echo"){for(int j=0;j<history.Count;j++)l.SetPosition(j,history[j]);continue;}
                    if(mode=="blueprint"){Vector3 e=b.extents;for(int j=0;j<16;j++){int k=path[j];l.SetPosition(j,center+new Vector3((k&1)==0?-e.x:e.x,(k&2)==0?-e.y:e.y,(k&4)==0?-e.z:e.z));}continue;}
                    float phase=elapsed*1.8f+i*2.094f;float size=radius*(1.15f+.13f*Mathf.Sin(phase));
                    for(int j=0;j<=samples;j++){float a=j*Mathf.PI*2/samples;Vector3 p=new Vector3(Mathf.Cos(a)*size,0,Mathf.Sin(a)*size);if(scanning)p.y=Mathf.Lerp(-radius,radius,Mathf.Repeat(elapsed*.55f+i*.33f,1));else p=Quaternion.Euler(i*43,phase*35,i*28)*p;l.SetPosition(j,center+p);}
                }
                bool recalling=drones.Length>0 && !scanning && progress>.86f;
                if(recalling)stage=combo?"RECALL 2/2":"RECALL";
                for(int i=0;i<drones.Length;i++){
                    if(combo && scanning)continue;
                    if(recalling && !drones[i].activeSelf)continue;
                    if(!drones[i].activeSelf){drones[i].SetActive(true);beams[i].enabled=true;drones[i].transform.position=transform.position+Vector3.up*.15f;}
                    float angle=elapsed*.85f+i*Mathf.PI*2/drones.Length;
                    int index=renderers.Length==0?0:((int)(elapsed*2)*drones.Length+i)%renderers.Length;
                    Renderer item=renderers.Length>0?renderers[index]:null;
                    Vector3 point=item?item.bounds.center:center;
                    Vector3 desired=point+new Vector3(Mathf.Cos(angle),.65f,Mathf.Sin(angle))*Mathf.Max(radius*.65f,.35f);
                    var drone=drones[i].transform;
                    if(recalling){
                        beams[i].enabled=false;
                        Vector3 dock=transform.position+Vector3.up*.15f;
                        drone.position=Vector3.MoveTowards(drone.position,dock,Mathf.Max(4f,Vector3.Distance(drone.position,dock)/Mathf.Max(.05f,duration-elapsed))*Time.unscaledDeltaTime);
                        if(Vector3.Distance(drone.position,dock)<.08f)drones[i].SetActive(false);
                        continue;
                    }
                    drone.position=Vector3.MoveTowards(drone.position,desired,4*Time.unscaledDeltaTime);
                    if((point-drone.position).sqrMagnitude>.0001f)drone.rotation=Quaternion.LookRotation(point-drone.position);
                    beams[i].SetPosition(0,drone.position);beams[i].SetPosition(1,point);
                    if(item && item.enabled && item.gameObject.activeInHierarchy && Vector3.Distance(drone.position,desired)<.15f)inspected.Add(item);
                }
                elapsed+=Time.unscaledDeltaTime;yield return null;
            }
            completed=elapsed>=duration && target && Allowed && (self || Selected()==target) && (queueRunner==null || QueueContextValid());
            if(completed && (mode=="scan" || mode=="swarm" || mode=="blueprint" || combo))report=mode+" completed for "+target.name+"; eligible renderers: "+renderers.Length+"; swarm inspected renderers: "+inspected.Count+". Geometry observation only; no electrical measurements inferred.";
            if(completed && (mode=="scan" || mode=="swarm" || mode=="blueprint" || combo)){
                lastInspection=mode;lastInspectionTarget=target;
                missionEvidence=MissionEvidence();electricalEvidence=ElectricalEvidence(target);
                if(ObservationContext(out var observedManager,out var observedLayout) && CaptureObservation(observedManager,observedLayout,target)!=null) Trace("Recorded native snapshot for "+target.name);
            }
            investigating=false;Trace(completed?"Completed "+mode:"Stopped by context guard");
            ClearVisual();effect=null;stage=completed?"COMPLETED":"STOPPED";progress=completed?1:0;activeMode="";activeTarget=null;status=completed?mode+" finished.":mode+" stopped by context guard.";
        }
    }
    // INFINITY: bounded, pure numerical teaching models. No Unity scene access.
    internal static class SparkInfinityModels
    {
        internal sealed class View
        {
            public string Kind, Command, Summary, Detail, Axis, VoltageLabel, CurrentLabel, PowerLabel;
            public double[] X, V, I, P, Parameters;
            public bool Connect = true;
        }
        static bool Finite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);
        static bool Range(double x,double min,double max)=>Finite(x)&&x>=min&&x<=max;
        static string F(double x)=>x.ToString("G6",CultureInfo.InvariantCulture);
        static string Exact(double x)=>x.ToString("R",CultureInfo.InvariantCulture);
        internal static bool TrySolve(string command,out View view,out string error)
        {
            view=null;error="Invalid INFINITY model. Use finite decimal numbers and supported parameter counts.";
            if(string.IsNullOrWhiteSpace(command)||command.Length>600)return false;
            var tokens=command.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            if(tokens.Length<2||tokens[0]!="infinity")return false;
            string kind=tokens[1];
            if(kind=="network")return Network(tokens,out view,out error);
            bool rc=kind=="rc"||kind=="rcdecay",rl=kind=="rl"||kind=="rldecay";
            bool decay=kind=="rcdecay"||kind=="rldecay";
            bool diode=kind=="diode"||kind=="led",bjt=kind=="bjt";
            if(!rc&&!rl&&!diode&&!bjt)return false;
            double[] p=rc?new[]{5d,1000,100,500}:rl?new[]{5d,100,100,5}:diode?new[]{5d,330,kind=="led"?2d:.7,1}:new[]{5d,1000,10000,100,5};
            if(tokens.Length!=2){if(tokens.Length!=p.Length+2)return false;for(int n=0;n<p.Length;n++)if(!double.TryParse(tokens[n+2],NumberStyles.Float,CultureInfo.InvariantCulture,out p[n])||!Finite(p[n]))return false;}
            if(!Range(p[0],0,100)||!Range(p[1],.1,1e8)){error="Source 0–100 V; series/load resistance 0.1–1e8 ohm.";return false;}
            if((rc||rl)&&(!Range(p[2],.001,1e7)||!Range(p[3],.001,1e7))){error="C (uF) or L (mH), and duration (ms): 0.001–1e7.";return false;}
            if(diode&&(!Range(p[2],0,20)||!Range(p[3],.01,1e6))){error="Forward drop 0–20 V; dynamic resistance 0.01–1e6 ohm.";return false;}
            if(bjt&&(!Range(p[2],.1,1e8)||!Range(p[3],1,1000)||!Range(p[4],0,20))){error="Base R 0.1–1e8 ohm, beta 1–1000, drive 0–20 V.";return false;}
            const int count=121;
            var v=new View{Kind=kind,Command="infinity "+kind+" "+string.Join(" ",p.Select(Exact)),Parameters=p,X=new double[count],V=new double[count],I=new double[count],P=new double[count],Axis=rc||rl?"Time (s)":bjt?"Base drive (V)":"Source (V)",VoltageLabel=rc?"Capacitor V":rl?"Inductor V":bjt?"Collector-emitter V":"Diode V",CurrentLabel=rc?"Capacitor current (signed)":rl?"Inductor current":bjt?"Collector current":"Diode current",PowerLabel="Series/load resistor power"};
            double tau=rc?p[1]*p[2]*1e-6:rl?p[2]*1e-3/p[1]:0;
            for(int k=0;k<count;k++){
                double f=(double)k/(count-1), x=rc||rl?p[3]*1e-3*f:bjt?p[4]*f:p[0]*f;
                v.X[k]=x;
                if(rc){double e=Math.Exp(-x/tau);v.V[k]=p[0]*(decay?e:1-e);v.I[k]=(decay?-1:1)*p[0]/p[1]*e;}
                else if(rl){double e=Math.Exp(-x/tau);v.V[k]=(decay?-1:1)*p[0]*e;v.I[k]=p[0]/p[1]*(decay?e:1-e);}
                else if(diode){v.I[k]=Math.Max(0,(x-p[2])/(p[1]+p[3]));v.V[k]=x-v.I[k]*p[1];}
                else{double ib=Math.Max(0,(x-.7)/p[2]);v.I[k]=Math.Min(ib*p[3],Math.Max(0,(p[0]-.2)/p[1]));v.V[k]=p[0]-v.I[k]*p[1];}
                v.P[k]=v.I[k]*v.I[k]*p[1];
                if(!Finite(v.V[k])||!Finite(v.I[k])||!Finite(v.P[k])){error="Numerical result out of range.";return false;}
            }
            int last=count-1;
            v.Summary=kind.ToUpperInvariant()+" / isolated teaching model\nEnd: "+F(v.V[last])+" V | "+F(v.I[last])+" A | resistor "+F(v.P[last])+" W";
            v.Detail=(rc||rl?"Ideal first-order "+(decay?"source-disconnected decay with initial stored energy":"step from zero initial energy")+". Time constant "+F(tau)+" s. ":diode?"Piecewise-linear forward model, no reverse breakdown, capacitance, temperature or light output. ":"Simplified NPN low-side switch: fixed Vbe 0.7 V, Vce saturation floor 0.2 V; no transistor dynamics or breakdown. ")+"Samples are analytical predictions, not measured waveforms. "+v.VoltageLabel+" / "+v.CurrentLabel+" / "+v.PowerLabel+".";
            if((rc||rl)&&tau>0&&v.X[last]/tau>20)v.Detail+=" Time range exceeds 20 time constants; zoom by reducing duration.";
            view=v;error="";return true;
        }
        static bool Network(string[] tokens,out View view,out string error){
            view=null;error="Network syntax: infinity network V a,b,R ... (nodes 0=ground, 1=ideal source; 2–7 unknown; max 16 resistors).";
            if(tokens.Length==2)tokens=new[]{"infinity","network","5","1,2,330","2,0,470"};
            if(tokens.Length<4||tokens.Length>19||!double.TryParse(tokens[2],NumberStyles.Float,CultureInfo.InvariantCulture,out var source)||!Range(source,0,100))return false;
            var edges=new List<(int A,int B,double R)>();var nodes=new SortedSet<int>{0,1};
            for(int k=3;k<tokens.Length;k++){
                var e=tokens[k].Split(',');if(e.Length!=3||!int.TryParse(e[0],NumberStyles.None,CultureInfo.InvariantCulture,out int a)||!int.TryParse(e[1],NumberStyles.None,CultureInfo.InvariantCulture,out int b)||a<0||a>7||b<0||b>7||a==b||!double.TryParse(e[2],NumberStyles.Float,CultureInfo.InvariantCulture,out double r)||!Range(r,1,1e6))return false;
                edges.Add((a,b,r));nodes.Add(a);nodes.Add(b);
            }
            // Require every node to reach at least one fixed-potential node; reject floating subnets.
            var reachable=new HashSet<int>{0,1};for(int pass=0;pass<8;pass++)foreach(var e in edges){if(reachable.Contains(e.A))reachable.Add(e.B);if(reachable.Contains(e.B))reachable.Add(e.A);}
            if(nodes.Any(n=>!reachable.Contains(n))){error="Floating subnet: connect every node to ground or source.";return false;}
            int[] unknown=nodes.Where(n=>n>1).ToArray();int size=unknown.Length;var mat=new double[size,size+1];
            foreach(var e in edges){int a=Array.IndexOf(unknown,e.A),b=Array.IndexOf(unknown,e.B);double g=1/e.R;
                if(a>=0){mat[a,a]+=g;if(b>=0)mat[a,b]-=g;else if(e.B==1)mat[a,size]+=g*source;}
                if(b>=0){mat[b,b]+=g;if(a>=0)mat[b,a]-=g;else if(e.A==1)mat[b,size]+=g*source;}}
            for(int j=0;j<size;j++){int pivot=j;for(int k=j+1;k<size;k++)if(Math.Abs(mat[k,j])>Math.Abs(mat[pivot,j]))pivot=k;
                if(Math.Abs(mat[pivot,j])<1e-14){error="Singular resistor network.";return false;}
                for(int k=j;k<=size;k++){double t=mat[j,k];mat[j,k]=mat[pivot,k];mat[pivot,k]=t;}double scale=mat[j,j];for(int k=j;k<=size;k++)mat[j,k]/=scale;
                for(int i=0;i<size;i++)if(i!=j){double factor=mat[i,j];for(int k=j;k<=size;k++)mat[i,k]-=factor*mat[j,k];}}
            var volts=new double[8];volts[1]=source;for(int i=0;i<size;i++)volts[unknown[i]]=mat[i,size];var net=new double[8];double power=0;
            var details=new System.Text.StringBuilder("Isolated ideal DC. Branches (A to B):\n");foreach(var e in edges){double dv=volts[e.A]-volts[e.B],i=dv/e.R;net[e.A]+=i;net[e.B]-=i;power+=dv*i;details.AppendLine(e.A+"→"+e.B+": "+F(i)+" A");}
            double tolerance=1e-9+Math.Abs(net[1])*1e-7;
            if(volts.Any(x=>!Finite(x))||unknown.Any(n=>Math.Abs(net[n])>tolerance)||!Finite(power)||Math.Abs(power-source*net[1])>1e-9+Math.Abs(power)*1e-7){error="Network conservation check failed.";return false;}
            view=new View{Kind="network",Command="infinity network "+Exact(source)+" "+string.Join(" ",edges.Select(e=>e.A+","+e.B+","+Exact(e.R))),Summary="FREEFORM DC / "+edges.Count+" resistors\nSource "+F(net[1])+" A | total "+F(power)+" W",Detail="Node voltages: "+string.Join(" | ",nodes.Select(n=>n+": "+F(volts[n])+" V"))+"\n"+details.ToString()+"KCL and power balance passed. Node graph is voltage only.",Axis="Node ID",VoltageLabel="Node voltage",CurrentLabel="Not plotted for network",PowerLabel="Not plotted for network",Parameters=new[]{source},X=nodes.Select(n=>(double)n).ToArray(),V=nodes.Select(n=>volts[n]).ToArray(),Connect=false};error="";return true;
        }
        internal static string Research(View model){
            if(model==null||model.Kind=="network")return "Solve a transient or device model first. Freeform networks are not swept by this planner.";
            var text=new System.Text.StringBuilder("INFINITY research / halve, retain, double "+(model.Kind.StartsWith("rc")?"C":model.Kind.StartsWith("rl")?"L":"load resistance")+". Isolated predictions.\n");
            int index=model.Kind.StartsWith("rc")||model.Kind.StartsWith("rl")?2:1;
            foreach(double factor in new[]{.5,1,2}){var p=(double[])model.Parameters.Clone();p[index]*=factor;string cmd="infinity "+model.Kind+" "+string.Join(" ",p.Select(Exact));if(!TrySolve(cmd,out var v,out var error)){text.AppendLine("Skipped "+F(factor)+"x: "+error);continue;}int end=v.X.Length-1;text.AppendLine(F(factor)+"x: end "+F(v.V[end])+" V, "+F(v.I[end])+" A, resistor "+F(v.P[end])+" W");}
            return text.ToString();
        }
        internal static string SelfTest(){
            int passed=0,total=0;void Check(string c,Func<View,bool> test){total++;if(TrySolve(c,out var v,out _)&&test(v))passed++;}bool Near(double x,double y)=>Math.Abs(x-y)<1e-8*Math.Max(1,Math.Abs(y));
            Check("infinity rc 5 1000 100 100",v=>Near(v.V[120],5*(1-Math.Exp(-1))));
            Check("infinity rcdecay 5 1000 100 100",v=>Near(v.V[120],5*Math.Exp(-1))&&v.I[0]<0);
            Check("infinity rl 5 100 100 1",v=>Near(v.I[120],.05*(1-Math.Exp(-1))));
            Check("infinity rldecay 5 100 100 1",v=>Near(v.I[120],.05*Math.Exp(-1))&&v.V[0]<0);
            Check("infinity diode 5 330 .7 1",v=>Near(v.I[120],4.3/331));
            Check("infinity led 1 330 2 1",v=>Near(v.I[120],0));
            Check("infinity bjt 5 1000 10000 100 5",v=>Near(v.V[120],.2));
            Check("infinity network 5 1,2,330 2,0,470",v=>Near(v.V[2],2.9375));
            total++;if(!TrySolve("infinity network 5 2,3,100",out _,out _))passed++;
            total++;if(!TrySolve("infinity rc 5 0 100 100",out _,out _))passed++;
            return "INFINITY numerical self-test: "+passed+"/"+total+(passed==total?" PASS":" FAIL");
        }
    }
    // TRANSCENDENCE: bounded isolated models. R ohms, C microfarads, L millihenries.
    internal static class SparkTranscendenceModels {
        internal sealed class Model {
            public string Kind, Command, Summary, Detail, Axis, First, Second;
            public double[] X, A, B;
            public int Output;
        }
        sealed class Edge {
            public int A,B; public char Kind; public double Value, Rd;
            public Edge Copy()=>new Edge{A=A,B=B,Kind=Kind,Value=Value,Rd=Rd};
        }
        sealed class Net {
            public string Kind; public double Source,Start,End; public int Output; public List<Edge> Edges=new List<Edge>();
            public Net Copy()=>new Net{Kind=Kind,Source=Source,Start=Start,End=End,Output=Output,Edges=Edges.Select(e=>e.Copy()).ToList()};
        }
        sealed class Result {
            public System.Numerics.Complex[] V,I;
            public System.Numerics.Complex SourceCurrent;
        }
        static bool Fin(double x)=>!double.IsNaN(x)&&!double.IsInfinity(x);
        static bool Fin(System.Numerics.Complex z)=>Fin(z.Real)&&Fin(z.Imaginary);
        static bool Number(string s,double lo,double hi,out double v)=>double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out v)&&Fin(v)&&v>=lo&&v<=hi;
        static string F(double x)=>x.ToString("G6",CultureInfo.InvariantCulture);
        static string E(double x)=>x.ToString("R",CultureInfo.InvariantCulture);
        static string Format(Net n)=>"trans "+n.Kind+" "+E(n.Source)+" "+(n.Kind=="ac"?E(n.Start)+" "+E(n.End)+" ":n.Kind=="step"?E(n.End)+" ":"")+n.Output+" "+string.Join(" ",n.Edges.Select(e=>char.ToLowerInvariant(e.Kind)+","+e.A+","+e.B+","+E(e.Value)+(e.Kind=='D'?","+E(e.Rd):"")));
        static bool Parse(string command,out Net n,out string error){
            n=null;error="Use trans ac V fmin fmax output R,a,b,ohms C,a,b,uF L,a,b,mH; trans step V duration_ms output branches; trans dc V output R,a,b,ohms D,a,b,Vf,Rd. Nodes 0=ground, 1=source, 2–7 internal.";
            if(string.IsNullOrWhiteSpace(command)||command.Length>850)return false;
            var t=command.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
            if(t.Length<2||t[0]!="trans")return false;
            if(t.Length==2){string defaults=t[1]=="ac"?"trans ac 1 10 100000 2 r,1,2,1000 c,2,0,1":t[1]=="step"?"trans step 5 10 2 r,1,2,1000 c,2,0,1":t[1]=="dc"?"trans dc 5 2 r,1,2,330 d,2,0,0.7,1":"";if(defaults.Length==0)return false;t=defaults.Split(' ');}
            string k=t[1];int first=k=="ac"?6:k=="step"?5:k=="dc"?4:-1;
            if(first<0||t.Length<=first||t.Length-first>16)return false;
            var m=new Net{Kind=k};
            if(!Number(t[2],-100,100,out m.Source)||!int.TryParse(t[first-1],out m.Output)||m.Output<0||m.Output>7)return false;
            if(k=="ac"&&(!Number(t[3],.01,1e7,out m.Start)||!Number(t[4],.01,1e7,out m.End)||m.End<=m.Start||m.Source<=0))return false;
            if(k=="step"&&!Number(t[3],.001,1e6,out m.End))return false;
            var nodes=new HashSet<int>{0,1};int diodes=0;
            for(int j=first;j<t.Length;j++){
                var p=t[j].Split(',');if(p.Length<4||p[0].Length!=1)return false;
                char type=char.ToUpperInvariant(p[0][0]);var e=new Edge{Kind=type};
                if(!int.TryParse(p[1],out e.A)||!int.TryParse(p[2],out e.B)||e.A<0||e.A>7||e.B<0||e.B>7||e.A==e.B)return false;
                if(type=='D') {if(k!="dc"||p.Length!=5||++diodes>4||!Number(p[3],0,10,out e.Value)||!Number(p[4],.01,1e7,out e.Rd))return false;}
                else {if(p.Length!=4||(type!='R'&&type!='C'&&type!='L')||(k=="dc"&&type!='R')||!Number(p[3],type=='R'?.01:.0001,type=='R'?1e8:1e6,out e.Value))return false;}
                nodes.Add(e.A);nodes.Add(e.B);m.Edges.Add(e);
            }
            if(!nodes.Contains(m.Output))return false;n=m;error="";return true;
        }
        // Complex nodal solve, scaled partial pivoting. Fixed source at node 1.
        static bool Solve(Net n,double f,double dt,double[] previousV,double[] previousI,int mask,out Result result){
            result=null;var edges=n.Edges;var nodes=edges.SelectMany(e=>new[]{e.A,e.B}).Distinct().Where(x=>x>1).OrderBy(x=>x).ToArray();
            var ids=new int[8];for(int i=0;i<8;i++)ids[i]=-1;for(int i=0;i<nodes.Length;i++)ids[nodes[i]]=i;
            int size=nodes.Length;var a=new System.Numerics.Complex[size,size];var b=new System.Numerics.Complex[size];
            var g=new System.Numerics.Complex[edges.Count];var offset=new System.Numerics.Complex[edges.Count];var on=new bool[edges.Count];int diode=0;
            for(int j=0;j<edges.Count;j++){
                var e=edges[j];switch(e.Kind){
                    case 'R':g[j]=1/e.Value;break;
                    case 'C':g[j]=dt>0?new System.Numerics.Complex(e.Value*1e-6/dt,0):new System.Numerics.Complex(0,2*Math.PI*f*e.Value*1e-6);if(dt>0)offset[j]=-g[j]*previousV[j];break;
                    case 'L':g[j]=dt>0?new System.Numerics.Complex(dt/(e.Value*1e-3),0):new System.Numerics.Complex(0,-1/(2*Math.PI*f*e.Value*1e-3));if(dt>0)offset[j]=previousI[j];break;
                    case 'D':on[j]=(mask&(1<<diode++))!=0;if(on[j]){g[j]=1/e.Rd;offset[j]=-e.Value/e.Rd;}break;
                }
                int ia=ids[e.A],ib=ids[e.B];
                if(ia>=0){a[ia,ia]+=g[j];if(ib>=0)a[ia,ib]-=g[j];else if(e.B==1)b[ia]+=g[j]*n.Source;b[ia]-=offset[j];}
                if(ib>=0){a[ib,ib]+=g[j];if(ia>=0)a[ib,ia]-=g[j];else if(e.A==1)b[ib]+=g[j]*n.Source;b[ib]+=offset[j];}
            }
            var scales=new double[size];for(int i=0;i<size;i++){for(int j=0;j<size;j++)scales[i]=Math.Max(scales[i],a[i,j].Magnitude);if(scales[i]==0||!Fin(scales[i]))return false;}
            for(int i=0;i<size;i++){
                int p=i;double best=0;for(int j=i;j<size;j++){double ratio=a[j,i].Magnitude/scales[j];if(ratio>best){p=j;best=ratio;}}if(best<1e-12)return false;
                if(p!=i){for(int j=0;j<size;j++){var tmp=a[i,j];a[i,j]=a[p,j];a[p,j]=tmp;}var t=b[i];b[i]=b[p];b[p]=t;double s=scales[i];scales[i]=scales[p];scales[p]=s;}
                for(int j=i+1;j<size;j++){var r=a[j,i]/a[i,i];for(int k=i;k<size;k++)a[j,k]-=r*a[i,k];b[j]-=r*b[i];}
            }
            var v=new System.Numerics.Complex[8];v[1]=n.Source;
            for(int i=size-1;i>=0;i--){var q=b[i];for(int j=i+1;j<size;j++)q-=a[i,j]*v[nodes[j]];v[nodes[i]]=q/a[i,i];if(!Fin(v[nodes[i]])||v[nodes[i]].Magnitude>1e9)return false;}
            var currents=new System.Numerics.Complex[edges.Count];var net=new System.Numerics.Complex[8];var power=System.Numerics.Complex.Zero;double scale=0,pScale=0;
            for(int j=0;j<edges.Count;j++){
                var e=edges[j];var drop=v[e.A]-v[e.B];var i=g[j]*drop+offset[j];if(!Fin(i)||i.Magnitude>1e9)return false;
                if(e.Kind=='D'&&(on[j]?drop.Real<e.Value-1e-8:drop.Real>e.Value+1e-8))return false;
                currents[j]=i;net[e.A]+=i;net[e.B]-=i;scale+=i.Magnitude;var w=drop*System.Numerics.Complex.Conjugate(i);power+=w;pScale+=w.Magnitude;
            }
            foreach(int node in nodes)if(net[node].Magnitude>1e-9+1e-7*scale)return false;
            if((power-n.Source*System.Numerics.Complex.Conjugate(net[1])).Magnitude>1e-9+1e-7*pScale)return false;
            result=new Result{V=v,I=currents,SourceCurrent=net[1]};return true;
        }
        static bool At(Net n,double f,double dt,double[] pv,double[] pi,out Result r){int count=n.Edges.Count(e=>e.Kind=='D');for(int m=0;m<(1<<count);m++)if(Solve(n,f,dt,pv,pi,m,out r))return true;r=null;return false;}
        internal static bool TrySolve(string command,out Model model,out string error){model=null;if(!Parse(command,out var n,out error))return false;return Evaluate(n,out model,out error);}
        static bool Evaluate(Net n,out Model model,out string error){
            model=null;error="Model rejected: singular/floating network, inconsistent diode state, or numerical validation failed.";
            int count=n.Kind=="ac"?49:n.Kind=="step"?121:1;
            var m=new Model{Kind=n.Kind,Command=Format(n),Output=n.Output,X=new double[count],A=new double[count],B=new double[count],Axis=n.Kind=="ac"?"log10 frequency (Hz)":n.Kind=="step"?"Time (ms)":"Operating point",First=n.Kind=="ac"?"Output gain (dB; floor -240)":"Output voltage (V)",Second=n.Kind=="ac"?"Output phase (deg; wrapped)":"Source current (A)"};
            var pv=new double[n.Edges.Count];var pi=new double[n.Edges.Count];Result last=null;
            for(int j=0;j<count;j++){
                double x=n.Kind=="ac"?Math.Log10(n.Start)+(Math.Log10(n.End)-Math.Log10(n.Start))*j/(count-1):n.Kind=="step"?n.End*j/count:0;
                // Backward Euler first sample is at dt, not at t=0; initial energy is zero.
                if(n.Kind=="step")x=n.End*(j+1)/count;
                double f=n.Kind=="ac"?Math.Pow(10,x):0,dt=n.Kind=="step"?n.End*.001/count:0;
                if(!At(n,f,dt,pv,pi,out last))return false;
                var z=last.V[n.Output];m.X[j]=x;
                if(n.Kind=="ac"){var h=z/n.Source;m.A[j]=20*Math.Log10(Math.Max(1e-12,h.Magnitude));m.B[j]=h.Magnitude<1e-12?0:h.Phase*180/Math.PI;}
                else{m.A[j]=z.Real;m.B[j]=last.SourceCurrent.Real;}
                if(n.Kind=="step")for(int i=0;i<n.Edges.Count;i++){var e=n.Edges[i];pv[i]=(last.V[e.A]-last.V[e.B]).Real;pi[i]=last.I[i].Real;}
            }
            int end=count-1; m.Summary="TRANSCENDENCE / "+n.Kind.ToUpperInvariant()+" / node "+n.Output+"\n"+m.First+": "+F(m.A[end])+" | "+m.Second+": "+F(m.B[end]);
            m.Detail="ISOLATED MODEL / KCL and complex or instantaneous power residual checks passed.\n"+(n.Kind=="ac"?"RMS phasor source; 49 log-spaced points. Phase at negligible gain shown as 0 (undefined). No nonlinear AC devices.\n":n.Kind=="step"?"121 backward-Euler steps from zero stored energy; dt="+F(n.End/count)+" ms. Approximate: compare shorter duration or analytical INFINITY.\n":"Piecewise-linear diode DC; zero reverse leakage/breakdown.\n")+"Final node voltages: "+string.Join(" | ",n.Edges.SelectMany(e=>new[]{e.A,e.B}).Distinct().OrderBy(x=>x).Select(x=>x+": "+F(last.V[x].Real)+(n.Kind=="ac"?" + j"+F(last.V[x].Imaginary):"")+" V"));
            model=m;error="";return true;
        }
        internal static string Fault(Model last,string c){
            if(last==null||!Parse(last.Command,out var n,out _))return "Solve a TRANSCENDENCE model first.";
            var p=c.Split(' ');if(p.Length!=4||!int.TryParse(p[3],out int index)||index<1||index>n.Edges.Count||n.Edges[index-1].Kind!='R')return "Fault syntax: trans fault open 1 or trans fault short 1 (1-based resistor branch).";
            if(p[2]!="open"&&p[2]!="short")return "Use open or short.";
            // Finite approximations preserve the output node, and all other branches.
            n.Edges[index-1].Value=p[2]=="open"?1e8:.01;
            if(!Evaluate(n,out var fault,out var err))return err;
            int j=fault.A.Length-1;return "ISOLATED FAULT / branch "+index+" / "+p[2]+" approximated by "+F(n.Edges[index-1].Value)+" ohm\n"+last.First+": "+F(last.A[j])+" -> "+F(fault.A[j])+"\n"+last.Second+": "+F(last.B[j])+" -> "+F(fault.B[j])+"\nNot a live fault or root-cause diagnosis.";
        }
        internal static bool Design(string c,out Model model,out string error){
            model=null;error="Use trans design [cutoff_Hz] (0.1–100000 Hz), RC low-pass.";var t=c.Split(' ');double target=1000;if(t.Length!=2&&(t.Length!=3||!Number(t[2],.1,100000,out target)))return false;
            double best=double.MaxValue,br=0,bc=0;foreach(double r in new[]{100,150,220,330,470,680,1000,1500,2200,3300,4700,6800,10000,22000,47000,100000})foreach(double cap in new[]{.001,.0022,.0047,.01,.022,.047,.1,.22,.47,1,2.2,4.7,10,22,47,100}){double fc=1/(2*Math.PI*r*cap*1e-6),err=Math.Abs(Math.Log(fc/target));if(err<best){best=err;br=r;bc=cap;}}
            if(!TrySolve("trans ac 1 "+E(Math.Max(.01,target/100))+" "+E(Math.Min(1e7,target*100))+" 2 r,1,2,"+E(br)+" c,2,0,"+E(bc),out model,out error))return false;
            model.Summary="RC LOW-PASS DESIGN / desired "+F(target)+" Hz\nR="+F(br)+" ohm | C="+F(bc)+" uF | actual fc="+F(1/(2*Math.PI*br*bc*1e-6))+" Hz";return true;
        }
        internal static string Research(Model last){
            if(last==null||!Parse(last.Command,out var n,out _))return "Solve a model first.";int idx=n.Edges.FindIndex(e=>e.Kind=='R');if(idx<0)return "Research requires a resistor branch.";
            var s=new System.Text.StringBuilder("ISOLATED RESEARCH / first resistor variation\n");foreach(double factor in new[]{.5,1,2}){var candidate=n.Copy();candidate.Edges[idx].Value*=factor;if(candidate.Edges[idx].Value<.01||candidate.Edges[idx].Value>1e8){s.AppendLine(F(factor)+"x: outside model bounds");continue;}if(!Evaluate(candidate,out var v,out var err)){s.AppendLine(F(factor)+"x: "+err);continue;}int j=v.A.Length-1;s.AppendLine(F(factor)+"x: "+v.First+" "+F(v.A[j])+" | "+v.Second+" "+F(v.B[j]));}return s.ToString();
        }
        internal static string SelfTest(){int pass=0,total=0;void Check(string cmd,Func<Model,bool> predicate){total++;if(TrySolve(cmd,out var v,out _)&&predicate(v))pass++;}bool Near(double a,double b,double tolerance=1e-6)=>Math.Abs(a-b)<tolerance;
            Check("trans ac 1 10 100000 2 r,1,2,1000 c,2,0,1",v=>Near(v.A[0],20*Math.Log10(1/Math.Sqrt(1+Math.Pow(2*Math.PI*.01,2)))));
            Check("trans ac 1 100 200 2 r,1,2,100 l,2,0,100",v=>Near(v.B[0],90-Math.Atan(2*Math.PI*100*.1/100)*180/Math.PI));
            Check("trans ac 1 10 1000 2 r,1,2,100 r,2,0,100",v=>Near(v.A[0],-6.020599913));
            Check("trans dc 5 2 r,1,2,330 d,2,0,.7,1",v=>Near(v.B[0],4.3/331));
            Check("trans dc 1 2 r,1,2,330 d,2,0,2,1",v=>Near(v.B[0],0)&&Near(v.A[0],1));
            Check("trans step 5 1 2 r,1,2,1000 c,2,0,1",v=>Near(v.A[120],5*(1-Math.Pow(1+1.0/121,-121))));
            Check("trans step 5 1 2 r,1,2,100 l,2,0,100",v=>Near(v.B[120],.05*(1-Math.Pow(1+1.0/121,-121))));
            Check("trans dc -5 2 r,1,2,100 r,2,0,100",v=>Near(v.A[0],-2.5));
            total++;if(!TrySolve("trans ac 1 10 1000 2 r,2,3,100",out _,out _))pass++;
            total++;if(!TrySolve("trans step 5 1 2 r,1,2,0",out _,out _))pass++;
            total++;if(Design("trans design 1000",out var d,out _)&&d.X.Length==49)pass++;
            return "TRANSCENDENCE numerical self-test "+pass+"/"+total+(pass==total?" PASS":" FAIL");
        }
    }
}
