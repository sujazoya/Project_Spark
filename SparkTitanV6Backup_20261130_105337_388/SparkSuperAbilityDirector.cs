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
        public static readonly string[] Commands = { "inspect mission", "preview wiring", "scan", "barrier", "swarm", "ascension", "reach", "retract", "takeoff", "fly", "land", "hover", "blueprint", "echo", "library", "zoom", "isolate", "reset view", "clear hologram", "auto on", "auto off", "assisted", "report", "status", "cancel", "inspect combo", "plan", "investigate", "history", "repeat" };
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
        Material shellMaterial;
        public string TitanStage => stage;
        public float TitanProgress => progress;
        public string TitanActive => activeMode;
        public string TitanTarget => activeTarget ? activeTarget.name : "None";
        public bool TitanCanCancel => effect != null || pending != null || ownsArm;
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
            var t=Selected();return MissionEvidence()+"\n"+(t?"Target: "+t.name+" | proposed: "+Plan(t)+" | geometry only; no circuit changes.":"Select a component to plan an inspection.");
        }
        public string TitanRecommendation => !Allowed ? "Safety / native operation lock." : Selected() ? "Plan inspection (geometry only)." : "Select an active level component.";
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
            if (command == "history" || command == "status" || command == "report" || command == "cancel" || command == "auto off") return "";
            if (!executive || !isActiveAndEnabled) return "Ability director unavailable.";
            if (command == "assisted") return "";
            if (!Allowed) return "Safety / exam / native operation lock.";
            if ((VisualCommand(command) || command=="investigate" || command=="repeat") && effect != null) return "Visual operation active; finish or cancel first.";
            bool needsTarget = command == "investigate" || command == "repeat" || command == "inspect combo" || command == "scan" || command == "swarm" || command == "barrier" || command == "blueprint" || command == "echo" || command == "reach" || command == "fly";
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
            var layout=SparkAILevelContext.Capture(executive.ActiveLevelManager).Layout;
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
        public void SetAutomatic(bool value) { automatic=value; }
        public string Execute(string command) {
            if(command=="cancel") { CancelOwned(); return status="Ability visuals cancelled; owned arm retract requested. Native flight uses its own hover/land controls."; }
            if(command=="report" && executive && executive.ExamMode)return "Inspection evidence restricted during examination.";
            if(command=="report") return report+"\n"+missionEvidence;
            if(command=="history") return executive && executive.ExamMode ? "History restricted during examination." : CognitiveTimeline;
            if(command=="plan") return PlanText();
            if(command=="assisted") { automatic=false; assisted=true; StopPending(); return status="Assisted mode: select an object, then choose an ability manually."; }
            if(command=="status") return "Ability Core | "+status+" | Mode "+OmegaMode+" | Commands: "+string.Join(", ",Commands)+", show <model ID>";
            if(command=="auto off") { automatic=false; assisted=false; StopPending(); return status="Manual mode enabled."; }
            if(!Allowed || !isActiveAndEnabled) return status="Denied: active safety warning, exam, inactive AI or native operation.";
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
            var current=Selected();if((effect!=null && activeTarget==current) || (pending!=null && pendingTarget==current))return;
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
        public void ResetContext() { CancelOwned(); history.Clear(); cognitiveHistory.Clear(); CognitiveLatest="Context reset"; lastInspection=""; lastInspectionTarget=null; missionEvidence="No mission evidence captured."; report="No inspection completed."; }
        public void CancelOwned() {
            StopPending(); investigating=false;Trace("Cancellation requested");
            if(effect!=null) { StopCoroutine(effect); effect=null; } ClearVisual();stage="CANCELLED";activeMode="";activeTarget=null;progress=0;
            if(ownsArm && arms && !NativeBusy) arms.RetractAll(true); ownsArm=false;
        }
        void OnDisable(){ResetContext();}
        void OnDestroy(){if(ownedMaterial) Destroy(ownedMaterial);if(shellMaterial) Destroy(shellMaterial);}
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
        Material Shell(){if(shellMaterial)return shellMaterial;var shader=Shader.Find("Universal Render Pipeline/Unlit");if(!shader)return LineMaterial();shellMaterial=new Material(shader);if(shellMaterial.HasProperty("_BaseColor"))shellMaterial.SetColor("_BaseColor",new Color(.045f,.10f,.14f));return shellMaterial;}
        GameObject Drone(int index){
            var root=new GameObject("Titan inspection drone "+index);root.layer=2;root.transform.SetParent(visual.transform,false);
            Part(root.transform,PrimitiveType.Sphere,Vector3.zero,Vector3.one*.25f,Shell());
            Part(root.transform,PrimitiveType.Sphere,new Vector3(0,0,.105f),new Vector3(.13f,.075f,.065f),LineMaterial());
            Part(root.transform,PrimitiveType.Cube,new Vector3(-.14f,0,0),new Vector3(.09f,.05f,.15f),Shell());
            Part(root.transform,PrimitiveType.Cube,new Vector3(.14f,0,0),new Vector3(.09f,.05f,.15f),Shell());
            var ring=Line(33,.012f);ring.transform.SetParent(root.transform,false);ring.useWorldSpace=false;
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
            var renderers=target.GetComponentsInChildren<Renderer>(false);
            var drones=new GameObject[(mode=="swarm" || combo)?Mathf.Clamp(swarmCount,1,Application.isMobilePlatform?3:6):0];
            var beams=new LineRenderer[drones.Length];for(int i=0;i<drones.Length;i++){drones[i]=Drone(i);beams[i]=Line(2,.025f);drones[i].SetActive(!combo);beams[i].enabled=!combo;}
            var inspected=new HashSet<Renderer>();
            int[] path={0,1,3,2,0,4,5,1,5,7,3,7,6,2,6,4};
            float elapsed=0;bool completed=false;
            float duration=Mathf.Max(effectSeconds,mode=="swarm"?8:5)*(combo?2:1);
            while(elapsed<duration && target && target.gameObject.activeInHierarchy && Allowed && (self || Selected()==target)){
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
                for(int i=0;i<drones.Length;i++){
                    if(combo && scanning)continue;
                    if(!drones[i].activeSelf){drones[i].SetActive(true);beams[i].enabled=true;drones[i].transform.position=center+Vector3.up*.5f;}
                    float angle=elapsed*.85f+i*Mathf.PI*2/drones.Length;
                    int index=renderers.Length==0?0:((int)(elapsed*2)*drones.Length+i)%renderers.Length;
                    Renderer item=renderers.Length>0?renderers[index]:null;
                    Vector3 point=item?item.bounds.center:center;
                    Vector3 desired=point+new Vector3(Mathf.Cos(angle),.65f,Mathf.Sin(angle))*Mathf.Max(radius*.65f,.35f);
                    var drone=drones[i].transform;drone.position=elapsed==0?desired:Vector3.MoveTowards(drone.position,desired,4*Time.unscaledDeltaTime);
                    if((point-drone.position).sqrMagnitude>.0001f)drone.rotation=Quaternion.LookRotation(point-drone.position);
                    beams[i].SetPosition(0,drone.position);beams[i].SetPosition(1,point);
                    if(item && item.enabled && Vector3.Distance(drone.position,desired)<.15f)inspected.Add(item);
                }
                elapsed+=Time.unscaledDeltaTime;yield return null;
            }
            completed=elapsed>=duration && target && Allowed && (self || Selected()==target);
            if(completed && (mode=="scan" || mode=="swarm" || mode=="blueprint" || combo))report=mode+" completed for "+target.name+"; scene renderers: "+renderers.Length+"; swarm inspected renderers: "+inspected.Count+". Geometry observation only; no electrical measurements inferred.";
            if(completed && (mode=="scan" || mode=="swarm" || mode=="blueprint" || combo)){
                lastInspection=mode;lastInspectionTarget=target;
                if(investigating)missionEvidence=MissionEvidence();
            }
            investigating=false;Trace(completed?"Completed "+mode:"Stopped by context guard");
            ClearVisual();effect=null;stage=completed?"COMPLETED":"STOPPED";progress=completed?1:0;activeMode="";activeTarget=null;status=completed?mode+" finished.":mode+" stopped by context guard.";
        }
    }
}
