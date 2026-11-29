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
        public static readonly string[] Commands = { "inspect mission", "preview wiring", "scan", "barrier", "swarm", "ascension", "reach", "retract", "takeoff", "fly", "land", "hover", "blueprint", "echo", "library", "zoom", "isolate", "reset view", "clear hologram", "auto on", "auto off", "status", "cancel" };
        [SerializeField] bool automatic;
        [SerializeField, Range(1,10)] float effectSeconds = 3;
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
        GameObject visual;
        Material ownedMaterial;
        bool ownsArm;
        float nextAuto;
        string status = "Idle";
        readonly List<Vector3> history = new List<Vector3>(16);
        public string Status => status;
        public bool Automatic => automatic;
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
            if(command=="status") return "Ability Core | "+status+" | Auto scan "+(automatic?"ON":"OFF")+" | Commands: "+string.Join(", ",Commands)+", show <model ID>";
            if(command=="auto off") { automatic=false; return status="Automatic scan disabled."; }
            if(!Allowed || !isActiveAndEnabled) return status="Denied: active safety warning, exam, inactive AI or native operation.";
            if(command=="auto on") { automatic=true; return status="Automatic selection scan enabled (visual only)."; }
            var t=Selected();
            switch(command) {
                case "scan": case "barrier": case "swarm": case "ascension": case "blueprint": case "echo":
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
            if(!automatic || !Allowed || executive.IsProcessing || executive.PlaybackActive || effect!=null || Time.unscaledTime<nextAuto) return;
            var t=Selected(); if(!t)return; nextAuto=Time.unscaledTime+4; StartVisual(t,"scan");
        }
        public void ResetContext() { CancelOwned(); history.Clear(); }
        public void CancelOwned() {
            if(effect!=null) { StopCoroutine(effect); effect=null; } ClearVisual();
            if(ownsArm && arms && !NativeBusy) arms.RetractAll(true); ownsArm=false;
        }
        void OnDisable(){CancelOwned();history.Clear();}
        void OnDestroy(){if(ownedMaterial) Destroy(ownedMaterial);}
        void ClearVisual(){if(visual){Destroy(visual);visual=null;}}
        Material LineMaterial(){ if(effectMaterial)return effectMaterial; if(ownedMaterial)return ownedMaterial; var shader=Shader.Find("Universal Render Pipeline/Unlit"); if(!shader)shader=Shader.Find("Sprites/Default"); if(!shader)return null; ownedMaterial=new Material(shader); if(ownedMaterial.HasProperty("_BaseColor"))ownedMaterial.SetColor("_BaseColor",new Color(.1f,.8f,1)); return ownedMaterial; }
        string StartVisual(Transform target,string mode) {
            if(!LineMaterial())return status="No line shader available; assign a URP material.";
            if(effect!=null){StopCoroutine(effect);effect=null;} ClearVisual();
            if(history.Count==16)history.RemoveAt(0); if(mode!="echo")history.Add(target.position);
            effect=StartCoroutine(Animate(target,mode)); return status=mode+" visual active (not an electrical measurement or physical shield).";
        }
        LineRenderer Line(int count,float width){var go=new GameObject("Ability line");go.transform.SetParent(visual.transform,false);var l=go.AddComponent<LineRenderer>();l.sharedMaterial=LineMaterial();l.useWorldSpace=true;l.positionCount=count;l.widthMultiplier=width;l.numCapVertices=2;l.startColor=l.endColor=new Color(.12f,.85f,1,1);return l;}
        IEnumerator Animate(Transform target,string mode){
            yield return null;
            visual=new GameObject("Spark Ability Visual - "+mode);visual.transform.SetParent(transform,false);
            int rings=mode=="ascension"?5:mode=="swarm"?3:mode=="barrier"?3:1;
            var lines=new LineRenderer[rings]; for(int i=0;i<rings;i++)lines[i]=Line(mode=="blueprint"?16:mode=="echo"?history.Count:49,.012f);
            var r=target ? target.GetComponentInChildren<Renderer>() : null; int[] path={0,1,3,2,0,4,5,1,5,7,3,7,6,2,6,4};
            float elapsed=0;
            while(elapsed<effectSeconds && target && target.gameObject.activeInHierarchy && Allowed && Selected()==target){
                Bounds b=r?r.bounds:new Bounds(target.position,Vector3.one*.3f); Vector3 center=b.center;float radius=Mathf.Clamp(b.extents.magnitude,.15f,5f);
                for(int i=0;i<rings;i++){
                    var l=lines[i];
                    if(mode=="echo"){for(int j=0;j<history.Count;j++)l.SetPosition(j,history[j]);continue;}
                    if(mode=="blueprint") {Vector3 e=b.extents; for(int j=0;j<16;j++){int k=path[j];l.SetPosition(j,center+new Vector3((k&1)==0?-e.x:e.x,(k&2)==0?-e.y:e.y,(k&4)==0?-e.z:e.z));}continue;}
                    float phase=elapsed*1.8f+i*2.094f;float size=radius*(1.1f+.12f*Mathf.Sin(phase));
                    for(int j=0;j<49;j++){float a=j*Mathf.PI*2/48;Vector3 p=new Vector3(Mathf.Cos(a)*size,0,Mathf.Sin(a)*size);if(mode=="scan")p.y=Mathf.Lerp(-radius,radius,Mathf.Repeat(elapsed*.8f,1));else p=Quaternion.Euler(i*60,phase*35, i*35)*p; if(mode=="swarm")p=p*.25f+new Vector3(Mathf.Cos(phase)*radius, radius*.4f,Mathf.Sin(phase)*radius);l.SetPosition(j,center+p);}
                }
                elapsed+=Time.unscaledDeltaTime;yield return null;
            }
            ClearVisual();effect=null;status="Visual finished or stopped by context guard.";
        }
    }
}
