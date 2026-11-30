using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ProjectSpark.Gameplay;
using ProjectSpark.AI;
using ProjectSpark.AI.Tutorial;

namespace ProjectSpark.SparkV5.Pro
{
    [DisallowMultipleComponent]
    public sealed class SparkSuperAbilityDirector : MonoBehaviour
    {
        public static readonly string[] Commands = { "inspect mission", "preview wiring", "scan", "barrier", "swarm", "ascension", "reach", "retract", "takeoff", "fly", "land", "hover", "blueprint", "echo", "library", "zoom", "isolate", "reset view", "clear hologram", "auto on", "auto off", "assisted", "report", "status", "cancel", "inspect combo", "plan", "investigate", "history", "repeat", "electrical", "queue scan", "queue swarm", "queue investigate", "queue run", "queue status", "queue clear" };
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
        public bool TitanCanCancel => effect != null || pending != null || ownsArm || jobs.Count > 0 || queueRunner != null;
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
            int passed=0,pendingCount=0,unknown=0; string next="None";
            foreach(var objective in context.Definition.Targets){
                if(objective==null)continue;
                bool? state=context.Status(objective);
                if(state==true)passed++;
                else if(state==false){pendingCount++;if(next=="None")next=SparkAILevelContext.TargetName(objective);}
                else unknown++;
            }
            return "Level "+context.Definition.LevelNumber+" | evaluator passed "+passed+", pending "+pendingCount+", unverified "+unknown+" | next pending: "+next+". Evaluator status only; not a new measurement.";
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
        public bool OmegaVisualActive => effect != null;
        public string OmegaBlocker(string command) {
            if (command == "cancel" || command == "auto off" || command=="queue clear") return "";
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
            if (command == "reach" && (!arms || !arms.IsBound || arms.IsActive || (flight && flight.IsMoving))) return "Native arm unavailable or busy.";
            if (command == "retract" && (!arms || !ownsArm)) return "No ability-owned arm.";
            if ((command == "takeoff" || command == "fly" || command == "hover" || command == "land") && (!flight || (arms && arms.IsActive))) return "Flight unavailable or arms active.";
            if ((command == "library" || command == "zoom" || command == "isolate" || command == "reset view" || command == "clear hologram") && !executive.Hologram) return "Hologram unavailable.";
            return "";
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
            if(!q.StartsWith("ability ",StringComparison.Ordinal) && q!="abilities") return false;
            answer=Ensure(source).Execute(q=="abilities" ? "status" : q.Substring(8)); return true;
        }
        public void Submit(string command) { if(executive) executive.Ask("spark ability "+command); }
        public void SetAutomatic(bool value) { if(value && (jobs.Count>0 || queueRunner!=null))return; automatic=value; if(value)assisted=false;else StopPending(); }
        public string Execute(string command) {
            if(command=="cancel") { CancelOwned(); return status="Ability queue and visuals cancelled; owned arm retract requested if permitted. Native flight uses its own hover/land controls."; }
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
                    if(!t || !arms || !arms.IsBound || arms.IsActive || (flight && flight.IsMoving)) return status="Reach denied: select a level target and ensure native arms are bound and idle.";
                    if(!arms.TryReachTransform(t)) return status=arms.LastError;
                    ownsArm=true; return status="Native original-hand reach requested; contact not yet verified.";
                case "retract": if(!arms || !ownsArm) return status="No ability-owned arm to retract."; arms.RetractAll(); ownsArm=false; return status="Retraction requested.";
                case "takeoff": case "fly": case "land": case "hover":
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
        public void ResetContext() { CancelOwned(); history.Clear(); cognitiveHistory.Clear(); CognitiveLatest="Context reset"; lastInspection=""; lastInspectionTarget=null; missionEvidence="No mission evidence captured."; electricalEvidence="No electrical snapshot captured."; report="No inspection completed."; }
        public void CancelOwned() {
            StopQueue(); StopPending(); investigating=false;Trace("Cancellation requested");
            if(effect!=null) { StopCoroutine(effect); effect=null; } ClearVisual();stage="CANCELLED";activeMode="";activeTarget=null;progress=0;
            if(ownsArm && arms && !NativeBusy) arms.RetractAll(true); ownsArm=false;
        }
        void OnDisable(){ResetContext();}
        void OnDestroy(){if(ownedMaterial) Destroy(ownedMaterial);if(shellMaterial) Destroy(shellMaterial);if(sensorMaterial)Destroy(sensorMaterial);}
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
            }
            investigating=false;Trace(completed?"Completed "+mode:"Stopped by context guard");
            ClearVisual();effect=null;stage=completed?"COMPLETED":"STOPPED";progress=completed?1:0;activeMode="";activeTarget=null;status=completed?mode+" finished.":mode+" stopped by context guard.";
        }
    }
}
