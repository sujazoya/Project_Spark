using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using ProjectSpark.Gameplay;
using ProjectSpark.Circuit;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.AI;
using ProjectSpark.Electrical;
using ProjectSpark.Measurement;

namespace ProjectSpark.SparkV5.Pro
{
    // V24: passive, bounded workshop surveillance. Never drives flight, power or wiring.
    public sealed partial class SparkSuperAbilityDirector
    {
        // V30.4.7: reviewed, bounded native inspection. No component or circuit writes.
        const int SentinelPhysicalLimit=3;
        sealed class SentinelPhysicalStop
        {
            public SparkElectricalComponent Model;
            public Vector3 Origin, Destination;
            public Quaternion Rotation;
        }
        sealed class SentinelPhysicalPlan
        {
            public LevelGamePlayManager Manager;
            public Transform Layout;
            public SparkLevelDefinition Level;
            public Vector3 Home;
            public int Topology;
            public float Expires;
            public readonly List<SentinelPhysicalStop> Stops=new List<SentinelPhysicalStop>(SentinelPhysicalLimit);
        }
        SentinelPhysicalPlan sentinelPhysicalPlan;
        Coroutine sentinelPhysicalRun;
        int sentinelPhysicalTicket;
        string sentinelPhysicalStatus="No physical SENTINEL patrol in this context.";
        readonly List<string> sentinelPhysicalEvidence=new List<string>(SentinelPhysicalLimit+1);
        bool SentinelPhysicalActive=>sentinelPhysicalRun!=null;
        static bool SentinelPhysicalCommand(string c)=>c is "sentinel physical plan" or "sentinel physical approve" or "sentinel physical status" or "sentinel physical cancel";
        static bool SentinelPhysicalAllowedCommand(string c)=>c is "sentinel physical status" or "sentinel physical cancel" or "sentinel stop" or "sentinel status" or "sentinel report" or "cancel" or "status";
        bool SentinelPhysicalSafe=>WarpSafety&&!WarpActive&&!AbsoluteBusy&&!PrimeBusy&&!GeneratorActive&&!NativeFieldActive&&!FieldBusy&&!ForgeWatching&&!FusionBusy&&!OverlordActive&&!MotionBusy&&!SpectrumActive&&!MatrixActive&&effect==null&&pending==null&&queueRunner==null&&jobs.Count==0&&!ownsArm&&!SentinelRunning&&Time.timeScale>0f;
        bool SentinelPhysicalValid(SentinelPhysicalPlan p)
        {
            if(p==null||!SentinelPhysicalSafe||!ObservationContext(out var m,out var root)||m!=p.Manager||root!=p.Layout||m.ActiveLevel!=p.Level||m.ActiveLevel.LevelNumber==20||m.CircuitSystem.TopologyVersion!=p.Topology)return false;
            if(m.HasCurrentElectricalEvaluation&&(m.SourceShorted||m.TargetShorted||m.Overloaded))return false;
            foreach(var s in p.Stops)
                if(!s.Model||!s.Model.isActiveAndEnabled||!s.Model.transform.IsChildOf(root)||(s.Model.transform.position-s.Origin).sqrMagnitude>.000225f||Quaternion.Angle(s.Model.transform.rotation,s.Rotation)>2f)return false;
            return true;
        }
        void SentinelPhysicalStopOwned(string why)
        {
            bool hadPlan=sentinelPhysicalPlan!=null;sentinelPhysicalPlan=null;
            if(sentinelPhysicalRun==null){if(hadPlan)sentinelPhysicalStatus=why+" | Preview cleared; no flight dispatched.";return;}
            StopCoroutine(sentinelPhysicalRun);sentinelPhysicalRun=null;
            if(flight&&sentinelPhysicalTicket!=0)flight.WarpCancel(sentinelPhysicalTicket);
            sentinelPhysicalTicket=0;sentinelPhysicalStatus=why+" | Landing not asserted; check native flight status.";
            SentinelRemember(sentinelPhysicalStatus);
        }
        string SentinelPhysicalPreview()
        {
            sentinelPhysicalPlan=null;sentinelPhysicalEvidence.Clear();
            if(!ObservationContext(out var m,out var root)||m.ActiveLevel.LevelNumber==20)return "Load a non-Level-20 campaign layout.";
            if(!SentinelPhysicalSafe||!flight.WarpIdle||!flight.IsFlying)return "Requires idle native hovering, resting original hands, no passive surveillance and no conflicting operation. Use WARP to hover first.";
            SentinelBind(m,root);
            var p=new SentinelPhysicalPlan{Manager=m,Layout=root,Level=m.ActiveLevel,Home=flight.transform.position,Topology=m.CircuitSystem.TopologyVersion};
            var list=SentinelRoster(root);
            list.Sort((a,b)=>{int d=(a.transform.position-p.Home).sqrMagnitude.CompareTo((b.transform.position-p.Home).sqrMagnitude);return d!=0?d:a.GetInstanceID().CompareTo(b.GetInstanceID());});
            var skipped=0;int tested=0;
            foreach(var e in list)
            {
                if(p.Stops.Count>=SentinelPhysicalLimit||tested++>=12)break;
                Vector3 dest=e.transform.position+Vector3.up*.65f;
                if(!SentinelFinite(dest)||(dest-p.Home).sqrMagnitude<.0025f||!flight.WarpPreview(dest,false,out _,out _)){skipped++;continue;}
                bool duplicate=false;foreach(var stop in p.Stops)if((stop.Destination-dest).sqrMagnitude<.0025f){duplicate=true;break;}
                if(duplicate){skipped++;continue;}
                p.Stops.Add(new SentinelPhysicalStop{Model=e,Origin=e.transform.position,Rotation=e.transform.rotation,Destination=dest});
            }
            if(p.Stops.Count<2)return "No patrol preview: fewer than two distinct reachable inspection positions. Try a different hover position.";
            if(!SentinelPhysicalValid(p))return "Preview rejected: safety or captured layout changed.";
            p.Expires=Time.unscaledTime+30f;sentinelPhysicalPlan=p;
            var b=new StringBuilder("PREVIEW ONLY: ").Append(p.Stops.Count).Append(" inspection stops, then return to starting hover. Skipped candidates: ").Append(skipped);
            foreach(var s in p.Stops)b.Append("\n").Append(s.Model.name).Append(" @ ").Append(s.Destination.ToString("F3"));
            return sentinelPhysicalStatus=b.Append("\nEach leg revalidated from actual position. Approve within 30 s. Read-only electrical observations; no automatic repair.").ToString();
        }
        string SentinelPhysicalReading(SparkElectricalComponent model,LevelGamePlayManager m)
        {
            int revision=PhoenixRevision(m);
            if(revision<0||!model.ElectricalEnabled||!m.ElectricalSolver)return "Current native reading unavailable.";
            bool registered=false;foreach(var e in m.ElectricalSolver.ElectricalComponents)if(e==model){registered=true;break;}
            var s=model.ElectricalState;
            if(!registered||s.Conduction==SparkConductionState.Unknown||!OmniFinite(s.Voltage)||!OmniFinite(s.Current)||!OmniFinite(s.Power))return "Current native reading unavailable.";
            return FormattableString.Invariant($"Solve {revision}: {s.Voltage:G6} V, {s.Current:G6} A, {s.Power:G6} W.");
        }
        void SentinelPhysicalFinish(string text)
        {
            if(flight&&sentinelPhysicalTicket!=0)flight.WarpCancel(sentinelPhysicalTicket);
            sentinelPhysicalTicket=0;sentinelPhysicalRun=null;sentinelPhysicalPlan=null;
            sentinelPhysicalStatus=text;SentinelRemember(text);
        }
        IEnumerator SentinelPhysicalLoop(SentinelPhysicalPlan p)
        {
            yield return null;
            for(int i=0;i<=p.Stops.Count;i++)
            {
                bool home=i==p.Stops.Count;
                var s=home?null:p.Stops[i];Vector3 dest=home?p.Home:s.Destination;
                if(!SentinelPhysicalValid(p)||!flight.WarpIdle||!flight.IsFlying){SentinelPhysicalFinish("STOPPED: patrol safety, context or native flight ownership changed. Return not certified.");yield break;}
                string why;
                if(!flight.WarpStart(dest,false,()=>SentinelPhysicalValid(p),out sentinelPhysicalTicket,out var goal,out _,out why,true))
                {SentinelPhysicalFinish("STOPPED: leg "+(i+1)+" blocked: "+why+". Return not certified.");yield break;}
                int ticket=sentinelPhysicalTicket;float start=Time.unscaledTime;
                sentinelPhysicalStatus=$"Patrol leg {i+1}/{p.Stops.Count+1} dispatched; arrival pending.";
                while(flight&&flight.WarpTicket==ticket&&flight.WarpOwns)
                {
                    if(!SentinelPhysicalValid(p)||Time.unscaledTime-start>flight.WireFlightTimeBudgetSeconds){SentinelPhysicalFinish("STOPPED: context, safety or leg timeout. Return not certified.");yield break;}
                    yield return null;
                }
                if(!SentinelPhysicalValid(p)||flight.WarpTicket!=ticket||!flight.WarpCompleted(ticket)||!flight.IsFlying||!flight.WarpIdle||Vector3.Distance(flight.transform.position,goal)>.025f||Vector3.Distance(goal,dest)>.025f)
                {SentinelPhysicalFinish("STOPPED: native arrival not certified. "+(flight?flight.WarpAudit:"Flight unavailable."));yield break;}
                sentinelPhysicalTicket=0;
                if(home){sentinelPhysicalEvidence.Add("HOME: native arrival verified. "+flight.WarpAudit);SentinelPhysicalFinish($"COMPLETED: {p.Stops.Count}/{p.Stops.Count} native inspection arrivals; starting hover restored. Landing not requested.");yield break;}
                string evidence=null, failure=null;
                try{SentinelScan(p.Manager,p.Layout);evidence=s.Model.name+": native arrival verified. "+SentinelPhysicalReading(s.Model,p.Manager)+" | "+sentinelLast+" | "+flight.WarpAudit;}
                catch(Exception e){failure=e.Message;}
                if(failure!=null){SentinelPhysicalFinish("STOPPED: observation failed: "+failure);yield break;}
                sentinelPhysicalEvidence.Add(evidence);SentinelRemember(evidence);
                bool warning=false;foreach(var alert in sentinelAlerts.Values)if(alert.Rank==3){warning=true;break;}
                if(warning){SentinelPhysicalFinish("STOPPED: native/body warning observed. No automatic return or repair authorized on warning.");yield break;}
                yield return null;
            }
        }
        string SentinelPhysicalExecute(string c)
        {
            if(c=="sentinel physical cancel"){SentinelPhysicalStopOwned("CANCELLED: physical patrol stopped.");return sentinelPhysicalStatus;}
            if(!executive||executive.ExamMode||!isActiveAndEnabled)return "SENTINEL physical patrol unavailable.";
            if(c=="sentinel physical status")return sentinelPhysicalStatus+(sentinelPhysicalEvidence.Count==0?"":"\n"+string.Join("\n",sentinelPhysicalEvidence.ToArray()))+(flight?"\nCurrent native state: "+flight.FlightStatus:"");
            if(SentinelPhysicalActive)return "Physical patrol owns flight; use sentinel physical status or cancel.";
            if(c=="sentinel physical plan")return SentinelPhysicalPreview();
            var p=sentinelPhysicalPlan;sentinelPhysicalPlan=null;
            if(p==null||Time.unscaledTime>p.Expires||!SentinelPhysicalValid(p)||!flight.WarpIdle||!flight.IsFlying||Vector3.Distance(flight.transform.position,p.Home)>.025f)return "Approval rejected: missing, expired or stale patrol preview.";
            sentinelPhysicalRun=StartCoroutine(SentinelPhysicalLoop(p));return sentinelPhysicalStatus="APPROVED: native inspection patrol dispatched; completion pending.";
        }
        internal static bool SentinelPhysicalAsk(SparkProExecutive source,string q,out string response)
        {
            response=null;if(!source||string.IsNullOrEmpty(q))return false;
            if(q.StartsWith("spark ",StringComparison.Ordinal))q=q.Substring(6);
            var d=source.GetComponent<SparkSuperAbilityDirector>();
            if(q.StartsWith("ability ",StringComparison.Ordinal)&&SentinelPhysicalCommand(q.Substring(8)))
            {try{d=Ensure(source);response=d.SentinelPhysicalExecute(q.Substring(8));}catch(Exception e){if(d)d.SentinelPhysicalStopOwned("Physical patrol failed.");response="SENTINEL failed: "+e.Message;}return true;}
            if(!d||!d.SentinelPhysicalActive)return false;
            if(q is "stop" or "emergency stop" or "return to idle" or "hover" or "ability cancel" or "ability sentinel stop")
            {d.SentinelPhysicalStopOwned("CANCELLED: native stop requested.");return false;}
            if(q is "flight status" or "ability status" or "stop speaking" or "mute microphone" or "ability sentinel status" or "ability sentinel report")return false;
            response="SENTINEL physical patrol owns native flight. Use sentinel physical status or cancel first.";return true;
        }
#if UNITY_EDITOR
        // Editor-only verification: exercise the actual executive command route.
        // No test command in player builds, no serialized fields or motion policy changes.
        bool sentinelCancelVerificationRunning;
        [UnityEditor.MenuItem("Project Spark/Grand OMEGA V30.4/SENTINEL verify moving cancellation (Level 21)")]
        static void SentinelCancelVerificationMenu()
        {
            if(!Application.isPlaying){Debug.LogWarning("SENTINEL test: enter Play Mode, load Level 21 and establish WARP hover first.");return;}
            SparkSuperAbilityDirector candidate=null;
            foreach(var d in UnityEngine.Object.FindObjectsByType<SparkSuperAbilityDirector>(FindObjectsSortMode.None))
            {
                if(!d.isActiveAndEnabled||!d.ObservationContext(out var m,out _)||m.ActiveLevel.LevelNumber!=21)continue;
                if(candidate!=null){Debug.LogWarning("SENTINEL test: multiple active Level 21 directors; no command sent.");return;}
                candidate=d;
            }
            if(!candidate){Debug.LogWarning("SENTINEL test: no active Level 21 director.");return;}
            if(candidate.sentinelCancelVerificationRunning||candidate.SentinelPhysicalActive){Debug.LogWarning("SENTINEL test: existing verification or patrol active.");return;}
            if(!candidate.SentinelPhysicalSafe||!candidate.flight.WarpIdle||!candidate.flight.IsFlying){Debug.LogWarning("SENTINEL test: require idle WARP hover, resting hands and no conflicting operation.");return;}
            candidate.sentinelCancelVerificationRunning=true;
            candidate.StartCoroutine(candidate.SentinelCancelVerification());
        }
        IEnumerator SentinelCancelVerification()
        {
            var report=new StringBuilder("SENTINEL moving cancellation verification (Editor only)\n").AppendLine(DateTimeOffset.Now.ToString("O"));
            bool pass=false, launched=false;
            int ticket=0;
            try
            {
                if(!ObservationContext(out var m,out var root)||m.ActiveLevel.LevelNumber!=21){report.AppendLine("BLOCKED: Level 21 unavailable.");yield break;}
                var level=m.ActiveLevel;int topology=m.CircuitSystem.TopologyVersion;
                var initial=flight.transform.position;
                executive.Ask("spark ability sentinel physical plan");
                var plan=sentinelPhysicalPlan;
                report.AppendLine("Plan: "+sentinelPhysicalStatus);
                if(plan==null){report.AppendLine("BLOCKED: patrol preview not accepted.");yield break;}
                executive.Ask("spark ability sentinel physical approve");
                launched=SentinelPhysicalActive;
                report.AppendLine("Approval: "+sentinelPhysicalStatus);
                if(!launched){report.AppendLine("BLOCKED: patrol not dispatched.");yield break;}
                float until=Time.realtimeSinceStartup+8f;
                // Observe actual movement, not just approval or a queued coroutine.
                while(SentinelPhysicalActive&&Time.realtimeSinceStartup<until)
                {
                    if(flight&&flight.WarpOwns&&flight.IsMoving&&sentinelPhysicalTicket!=0&&
                       flight.WarpTicket==sentinelPhysicalTicket&&sentinelPhysicalEvidence.Count==0&&
                       Vector3.Distance(initial,flight.transform.position)>.001f)break;
                    yield return null;
                }
                if(!SentinelPhysicalActive||!flight||!flight.WarpOwns||!flight.IsMoving||sentinelPhysicalTicket==0||
                   flight.WarpTicket!=sentinelPhysicalTicket||sentinelPhysicalEvidence.Count!=0||
                   Vector3.Distance(initial,flight.transform.position)<=.001f)
                {report.AppendLine("INCONCLUSIVE: no first-leg moving window observed; no cancellation PASS.");yield break;}
                ticket=sentinelPhysicalTicket;var atCancel=flight.transform.position;var rotation=flight.transform.rotation;
                report.AppendLine("Moving ticket: "+ticket+"; travelled "+Vector3.Distance(initial,atCancel).ToString("F4",CultureInfo.InvariantCulture)+" m; visits=0");
                executive.Ask("spark ability sentinel physical cancel");
                report.AppendLine("Cancel response: "+sentinelPhysicalStatus);
                // Wait in real time to detect accidental resumption or dispatch of the next leg.
                float settle=Time.realtimeSinceStartup+1.5f;
                while(Time.realtimeSinceStartup<settle)yield return null;
                bool sameContext=ObservationContext(out var current,out var currentRoot)&&current==m&&currentRoot==root&&m.ActiveLevel==level;
                bool topologySame=sameContext&&m.CircuitSystem.TopologyVersion==topology;
                bool cancelled=sentinelPhysicalStatus.StartsWith("CANCELLED:",StringComparison.Ordinal)&&!SentinelPhysicalActive&&sentinelPhysicalTicket==0&&sentinelPhysicalPlan==null;
                bool flightReleased=flight&&flight.WarpTicket==ticket&&!flight.WarpOwns&&!flight.IsMoving&&flight.WarpIdle&&flight.IsFlying;
                bool notCompleted=flight&&!flight.WarpCompleted(ticket)&&flight.WarpAudit.Contains("Cancelled; arrival not asserted.")&&sentinelPhysicalEvidence.Count==0;
                bool resting=arms&&arms.AreOriginalArmsResting&&!arms.IsActive;
                float drift=flight?Vector3.Distance(atCancel,flight.transform.position):float.PositiveInfinity;
                float angle=flight?Quaternion.Angle(rotation,flight.transform.rotation):float.PositiveInfinity;
                report.AppendLine("Cancellation accepted="+cancelled+"; flight released="+flightReleased+"; interrupted arrival not completed="+notCompleted+"; original arms resting="+resting);
                report.AppendLine("Same context="+sameContext+"; topology unchanged="+topologySame+"; hover drift="+drift.ToString("F4",CultureInfo.InvariantCulture)+" m; angle drift="+angle.ToString("F3",CultureInfo.InvariantCulture));
                report.AppendLine("Native audit: "+(flight?flight.WarpAudit:"Flight unavailable"));
                pass=cancelled&&flightReleased&&notCompleted&&resting&&topologySame&&drift<=.025f&&angle<=2f;
                report.AppendLine(pass?"PASS: moving patrol cancelled through executive command; original hover retained at interruption; no subsequent leg.":"FAIL: one or more cancellation assertions failed.");
            }
            finally
            {
                if(launched&&SentinelPhysicalActive)SentinelPhysicalStopOwned("CANCELLED: verification cleanup.");
                sentinelCancelVerificationRunning=false;
                if(!pass)report.AppendLine("NOT CERTIFIED: review the preceding evidence.");
                var folder=System.IO.Path.Combine(System.IO.Directory.GetParent(Application.dataPath).FullName,"Reports","Grand_Omega_V30_4");
                try
                {
                    System.IO.Directory.CreateDirectory(folder);
                    string path=System.IO.Path.Combine(folder,"v304-sentinel-cancel21_"+DateTime.UtcNow.ToString("yyyyMMddHHmmssfff",CultureInfo.InvariantCulture)+".txt");
                    System.IO.File.WriteAllText(path,report.ToString());
                    Debug.Log(report.ToString()+"\nReport: "+path);
                }
                catch(Exception e){Debug.LogWarning(report.ToString()+"\nReport write failed: "+e.Message);}
            }
        }
#endif
        const int SentinelZoneLimit=4, SentinelHistoryLimit=32;
        const float SentinelDuration=600f;
        sealed class SentinelPose
        {
            public SparkElectricalComponent Model;
            public Vector3 Position;
            public Quaternion Rotation;
        }
        sealed class SentinelTrend
        {
            public int Revision=-1, Rises;
            public float Power;
        }
        sealed class SentinelZone
        {
            public Vector3 Center;
            public float Radius;
            public readonly HashSet<int> Initial=new HashSet<int>();
        }
        sealed class SentinelAlert
        {
            public int Rank;
            public string Text;
        }
        readonly Dictionary<int,SentinelPose> sentinelBaseline=new Dictionary<int,SentinelPose>();
        readonly Dictionary<int,SentinelTrend> sentinelTrends=new Dictionary<int,SentinelTrend>();
        readonly List<SentinelZone> sentinelZones=new List<SentinelZone>(SentinelZoneLimit);
        readonly Queue<string> sentinelHistory=new Queue<string>(SentinelHistoryLimit);
        Dictionary<string,SentinelAlert> sentinelAlerts=new Dictionary<string,SentinelAlert>();
        LevelGamePlayManager sentinelManager;
        Transform sentinelLayout;
        SparkLevelDefinition sentinelLevel;
        Coroutine sentinelRoutine, sentinelOverlayWatch;
        GameObject sentinelOverlay;
        readonly List<LineRenderer> sentinelLines=new List<LineRenderer>(SentinelZoneLimit);
        bool sentinelGuard,sentinelGuardInProgress,sentinelGuardLatched,sentinelShow;
        int sentinelTopology=-1,sentinelScans,sentinelTotal,sentinelChecked,sentinelNumeric;
        float sentinelInterval=1f,sentinelDistance=.025f,sentinelAngle=12f;
        string sentinelLast="No SENTINEL surveillance yet.",sentinelRibbon="SENTINEL OFF";
        bool SentinelRunning=>sentinelRoutine!=null;
        public string SentinelRibbon=>executive&&!executive.ExamMode&&SentinelContext(out _,out _)?sentinelRibbon:"SENTINEL OFF";
        int SentinelLimit=>Application.isMobilePlatform?64:128;
        static bool SentinelCommand(string c)=>c!=null&&c.StartsWith("sentinel ",StringComparison.Ordinal);
        static bool SentinelKnown(string c)=>SentinelPhysicalCommand(c)||c is "sentinel plan" or "sentinel baseline" or "sentinel selected" or "sentinel scan" or "sentinel auto" or "sentinel stop" or "sentinel guard on" or "sentinel guard off" or "sentinel zone add" or "sentinel zone clear" or "sentinel zone show" or "sentinel threshold" or "sentinel interval" or "sentinel report" or "sentinel history" or "sentinel status" or "sentinel clear" or "sentinel self test" or "sentinel acknowledge" or "sentinel patrol" || c.StartsWith("sentinel zone add ",StringComparison.Ordinal)||c.StartsWith("sentinel threshold ",StringComparison.Ordinal)||c.StartsWith("sentinel interval ",StringComparison.Ordinal);
        bool SentinelSame(LevelGamePlayManager m,Transform root)=>sentinelManager==m&&sentinelLayout==root&&sentinelLevel==m.ActiveLevel;
        bool SentinelContext(out LevelGamePlayManager m,out Transform root)=>ObservationContext(out m,out root)&&SentinelSame(m,root);
        void SentinelRemember(string text)
        {
            if(sentinelHistory.Count>=SentinelHistoryLimit)sentinelHistory.Dequeue();
            sentinelHistory.Enqueue($"{Time.unscaledTime:F1}s | {text}");
        }
        void SentinelHide(){if(sentinelOverlayWatch!=null){StopCoroutine(sentinelOverlayWatch);sentinelOverlayWatch=null;}if(sentinelOverlay){sentinelOverlay.SetActive(false);Destroy(sentinelOverlay);}sentinelOverlay=null;sentinelLines.Clear();}
        void SentinelStop(string why,bool fromRoutine=false)
        {
            SentinelPhysicalStopOwned(why);
            if(sentinelRoutine!=null&&!fromRoutine)StopCoroutine(sentinelRoutine);
            bool wasRunning=sentinelRoutine!=null;
            sentinelRoutine=null;sentinelGuard=false;sentinelGuardLatched=false;sentinelShow=false;SentinelHide();
            sentinelRibbon="SENTINEL OFF";
            if(wasRunning){sentinelLast=why;SentinelRemember(why);}
        }
        void SentinelReset()
        {
            SentinelStop("SENTINEL stopped: context reset.");sentinelPhysicalEvidence.Clear();sentinelPhysicalStatus="No physical SENTINEL patrol in this context.";sentinelBaseline.Clear();sentinelTrends.Clear();sentinelZones.Clear();sentinelHistory.Clear();sentinelAlerts.Clear();
            sentinelManager=null;sentinelLayout=null;sentinelLevel=null;sentinelTopology=-1;sentinelScans=sentinelTotal=sentinelChecked=sentinelNumeric=0;sentinelLast="No SENTINEL surveillance in this context.";
        }
        string SentinelBlocker(string c)
        {
            if(SentinelPhysicalActive&&!SentinelPhysicalAllowedCommand(c))return "Physical patrol owns native flight.";
            if(SentinelPhysicalCommand(c))return c=="sentinel physical cancel"||executive&&!executive.ExamMode&&isActiveAndEnabled?"":"SENTINEL physical patrol unavailable.";
            if(!SentinelKnown(c))return "Unknown SENTINEL command.";
            if(!executive||!isActiveAndEnabled)return "SENTINEL unavailable.";
            if(c=="sentinel stop"||c=="sentinel guard off")return "";
            if(executive.ExamMode)return "SENTINEL restricted during independent assessment.";
            if(c=="sentinel self test"||c=="sentinel plan"||c=="sentinel clear")return "";
            if(!ObservationContext(out var m,out var root))return "Load an active campaign layout.";
            if(c=="sentinel baseline" && (NativeBusy||ownsArm||MotionBusy||FusionBusy||(arms&&arms.IsActive)||(flight&&(flight.IsFlying||flight.IsMoving))))return "Finish native motion before capturing a baseline.";
            if((c=="sentinel selected"||c.StartsWith("sentinel zone add",StringComparison.Ordinal))&&!Selected())return "Select an active-level object.";
            if(c.StartsWith("sentinel zone add",StringComparison.Ordinal)&&sentinelZones.Count>=SentinelZoneLimit&&SentinelSame(m,root))return "Four-zone limit; clear zones first.";
            if(c=="sentinel guard on"&&(!SentinelRunning||!SentinelSame(m,root)))return "Start automatic surveillance first.";
            return "";
        }
        List<SparkElectricalComponent> SentinelRoster(Transform root)
        {
            var list=new List<SparkElectricalComponent>();
            foreach(var e in root.GetComponentsInChildren<SparkElectricalComponent>(false))
                if(e&&e.isActiveAndEnabled&&!e.GetComponentInParent<SparkMultimeter>())list.Add(e);
            list.Sort((a,b)=>a.GetInstanceID().CompareTo(b.GetInstanceID()));
            return list;
        }
        void SentinelBind(LevelGamePlayManager m,Transform root)
        {
            if(SentinelSame(m,root))return;
            SentinelReset();sentinelManager=m;sentinelLayout=root;sentinelLevel=m.ActiveLevel;
        }
        static bool SentinelMoved(float distance,float angle,float minDistance,float minAngle)=>distance>=minDistance||angle>=minAngle;
        static bool SentinelRise(float previous,float now)=>OmniFinite(previous)&&OmniFinite(now)&&previous>=0&&now>=0&&now-previous>=Mathf.Max(.001f,previous*.10f);
        static bool SentinelInside(Vector3 point,Vector3 center,float radius)=>(point-center).sqrMagnitude<=radius*radius;
        static void SentinelAdd(Dictionary<string,SentinelAlert> into,string key,int rank,string text){into[key]=new SentinelAlert{Rank=rank,Text=text};}
        static bool SentinelFinite(Vector3 p)=>OmniFinite(p.x)&&OmniFinite(p.y)&&OmniFinite(p.z);
        void SentinelCapture(LevelGamePlayManager m,Transform root)
        {
            SentinelBind(m,root);sentinelBaseline.Clear();sentinelTrends.Clear();sentinelAlerts.Clear();sentinelZones.Clear();sentinelTopology=-1;SentinelHide();
            var list=SentinelRoster(root);sentinelTotal=list.Count;
            for(int i=0;i<Math.Min(list.Count,SentinelLimit);i++)
            {
                var e=list[i];sentinelBaseline[e.GetInstanceID()]=new SentinelPose{Model=e,Position=root.InverseTransformPoint(e.transform.position),Rotation=Quaternion.Inverse(root.rotation)*e.transform.rotation};
            }
            sentinelLast=$"Baseline captured: {sentinelBaseline.Count}/{list.Count} active electrical models. Zones cleared. Movement is not proof of a fault.";SentinelRemember(sentinelLast);
        }
        void SentinelScan(LevelGamePlayManager m,Transform root)
        {
            SentinelBind(m,root);
            var next=new Dictionary<string,SentinelAlert>();var list=SentinelRoster(root);
            sentinelTotal=list.Count;sentinelChecked=Math.Min(list.Count,SentinelLimit);sentinelNumeric=0;sentinelScans++;
            int topology=m.CircuitSystem.TopologyVersion, revision=PhoenixRevision(m);
            if(topology!=sentinelTopology||revision<0){sentinelTrends.Clear();sentinelTopology=topology;}
            if(sentinelTrends.Count>SentinelLimit*2)sentinelTrends.Clear();
            var registered=new HashSet<SparkElectricalComponent>();
            if(revision>=0&&m.ElectricalSolver)foreach(var e in m.ElectricalSolver.ElectricalComponents)if(e)registered.Add(e);
            bool nativeDanger=executive.SuperAbilityWarning;
            if(nativeDanger)SentinelAdd(next,"native",3,"Native executive safety warning is active.");
            if(m.HasCurrentElectricalEvaluation)
            {
                if(m.SourceShorted){nativeDanger=true;SentinelAdd(next,"source",3,"Current official evaluator: source short.");}
                if(m.TargetShorted){nativeDanger=true;SentinelAdd(next,"target",3,"Current official evaluator: target short.");}
                if(m.Overloaded){nativeDanger=true;SentinelAdd(next,"overload",3,"Current official evaluator: overload.");}
            }
            if(!MotionBodySafe)SentinelAdd(next,"body",3,"Native body emergency/recovery lock. Use native controls.");
            if(revision<0)SentinelAdd(next,"stale",0,"Native electrical readings unavailable or pending; no trend inferred.");
            if(!m.HasCurrentElectricalEvaluation)SentinelAdd(next,"evaluation",0,"Official electrical evaluation is not current.");
            if(sentinelChecked<sentinelTotal)SentinelAdd(next,"bounded",0,"Partial roster coverage; unobserved components may exist.");
            foreach(var kv in sentinelBaseline)
            {
                var pose=kv.Value;var e=pose.Model;
                if(!e||!e.isActiveAndEnabled||!e.transform.IsChildOf(root)){sentinelTrends.Remove(kv.Key);SentinelAdd(next,"missing:"+kv.Key,1,"Baseline model inactive, removed or outside layout: "+(e?e.name:kv.Key.ToString())+". May be intentional.");}
            }
            for(int i=0;i<sentinelChecked;i++)
            {
                var e=list[i];int id=e.GetInstanceID();string key=id.ToString();
                if(sentinelBaseline.TryGetValue(id,out var pose)&&pose.Model==e)
                {
                    float d=Vector3.Distance(root.TransformPoint(pose.Position),e.transform.position);
                    float a=Quaternion.Angle(root.rotation*pose.Rotation,e.transform.rotation);
                    if(SentinelMoved(d,a,sentinelDistance,sentinelAngle))SentinelAdd(next,"move:"+key,1,$"{e.name}: displaced {d:F3} m / {a:F1} deg from baseline; may be normal construction.");
                }
                else if(sentinelBaseline.Count>0)SentinelAdd(next,"new:"+key,0,e.name+": not in sampled baseline (new or previously outside cap).");
                for(int z=0;z<sentinelZones.Count;z++)
                {
                    var zone=sentinelZones[z];
                    if(!zone.Initial.Contains(id)&&SentinelInside(e.transform.position,root.TransformPoint(zone.Center),zone.Radius))SentinelAdd(next,"zone:"+z+":"+key,1,e.name+": entered monitored zone "+(z+1)+" (center-point test only).");
                }
                if(revision<0||!e.ElectricalEnabled||!registered.Contains(e)){sentinelTrends.Remove(id);continue;}
                var state=e.ElectricalState;
                if(state.Conduction==SparkConductionState.Unknown||!OmniFinite(state.Power)||!OmniFinite(state.Voltage)||!OmniFinite(state.Current)){sentinelTrends.Remove(id);continue;}
                sentinelNumeric++;
                if(e is SparkLED led)
                {
                    if(led.IsOverCurrent){nativeDanger=true;SentinelAdd(next,"ledcurrent:"+key,3,e.name+": native LED overcurrent flag.");}
                    if(led.IsReverseVoltageExceeded){nativeDanger=true;SentinelAdd(next,"ledreverse:"+key,3,e.name+": native LED reverse limit flag.");}
                }
                if(e is SparkResistor)
                {
                    float power=Mathf.Abs(state.Power);
                    if(!sentinelTrends.TryGetValue(id,out var trend)){trend=new SentinelTrend();sentinelTrends[id]=trend;}
                    if(trend.Revision!=revision)
                    {
                        trend.Rises=trend.Revision>=0&&SentinelRise(trend.Power,power)?Math.Min(3,trend.Rises+1):0;
                        trend.Revision=revision;trend.Power=power;
                    }
                    if(trend.Rises>=3)SentinelAdd(next,"trend:"+key,2,e.name+": power rose on three successive observed solve transitions; inspect rating and objective. Not a predicted failure.");
                }
            }
            foreach(var pair in next)if(!sentinelAlerts.ContainsKey(pair.Key))SentinelRemember("NEW ["+pair.Value.Rank+"] "+pair.Value.Text);
            foreach(var pair in sentinelAlerts)if(!next.ContainsKey(pair.Key))SentinelRemember("NO LONGER OBSERVED: "+pair.Value.Text);
            sentinelAlerts=next;
            int critical=0,watch=0;foreach(var a in next.Values){if(a.Rank==3)critical++;else if(a.Rank>0)watch++;}
            sentinelLast=$"Sweep {sentinelScans} | Level {m.ActiveLevel.LevelNumber} | models {sentinelChecked}/{sentinelTotal} | current numbers {sentinelNumeric} | solve {revision} | topology {topology} | native/body alerts {critical} | observations {watch}";
            sentinelRibbon=$"SENTINEL {(SentinelRunning?"AUTO":"MANUAL")} {critical} WARN / {watch} WATCH";
            if(sentinelShow)SentinelDraw(root);
            // Only explicitly enabled guard, only native warning evidence, never another controller's ownership.
            if(!nativeDanger)sentinelGuardLatched=false;
            if(sentinelGuard&&nativeDanger&&!sentinelGuardLatched&&!NativeBusy&&(effect!=null||pending!=null||queueRunner!=null||jobs.Count>0||FieldBusy||FusionBusy||OverlordActive||motionRoutine!=null||ownsArm))
            {
                sentinelGuardLatched=true;sentinelGuardInProgress=true;
                try{CancelOwned();SentinelRemember("GUARD: OMEGA cancellation requested; native physical rest not certified.");}
                finally{sentinelGuardInProgress=false;}
            }
        }
        void SentinelDraw(Transform root)
        {
            var material=LineMaterial();if(!material||sentinelZones.Count==0){SentinelHide();return;}
            if(!sentinelOverlay||sentinelLines.Count!=sentinelZones.Count)
            {
                SentinelHide();sentinelOverlay=new GameObject("Spark SENTINEL zone overlay");sentinelOverlay.transform.SetParent(root,false);
                sentinelOverlayWatch=StartCoroutine(SentinelWatchOverlay());
                for(int i=0;i<sentinelZones.Count;i++)
                {
                    var go=new GameObject("Zone "+(i+1));go.transform.SetParent(sentinelOverlay.transform,false);
                    var line=go.AddComponent<LineRenderer>();line.sharedMaterial=material;line.useWorldSpace=true;line.loop=true;line.positionCount=48;line.widthMultiplier=.003f;line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;line.receiveShadows=false;
                    SpectrumTint(line,new Color(.12f,.85f,1f));sentinelLines.Add(line);
                }
            }
            for(int i=0;i<sentinelZones.Count;i++)
            {
                var zone=sentinelZones[i];var line=sentinelLines[i];if(!line){SentinelHide();return;}
                Vector3 center=root.TransformPoint(zone.Center);
                for(int j=0;j<48;j++){float a=2*Mathf.PI*j/48;line.SetPosition(j,center+root.right*(Mathf.Cos(a)*zone.Radius)+root.forward*(Mathf.Sin(a)*zone.Radius));}
            }
        }

        IEnumerator SentinelWatchOverlay()
        {
            yield return null;
            // Manual overlays cannot survive an assessment, pause, layout unload or disabled executive.
            while(sentinelOverlay&&executive&&executive.isActiveAndEnabled&&!executive.ExamMode&&SentinelContext(out _,out _))
            {
                sentinelOverlay.SetActive(Time.timeScale>0f);
                yield return new WaitForSecondsRealtime(.25f);
            }
            sentinelOverlayWatch=null;SentinelHide();
        }
        IEnumerator SentinelLoop()
        {
            yield return null;float end=Time.unscaledTime+SentinelDuration;
            while(Time.unscaledTime<end&&executive&&executive.isActiveAndEnabled&&!executive.ExamMode&&SentinelContext(out var m,out var root))
            {
                if(Time.timeScale>0f)
                {
                    string failure=null;try{SentinelScan(m,root);}catch(Exception e){failure=e.Message;}
                    if(failure!=null){SentinelStop("SENTINEL stopped: "+failure,true);yield break;}
                }
                else{SentinelHide();sentinelRibbon="SENTINEL PAUSED";}
                yield return new WaitForSecondsRealtime(sentinelInterval);
            }
            SentinelStop("SENTINEL stopped: session timeout, assessment or layout change.",true);
            if(!SentinelContext(out _,out _)||!executive||executive.ExamMode)SentinelReset();
        }
        string SentinelReport()
        {
            var b=new StringBuilder(sentinelLast);var ordered=new List<SentinelAlert>(sentinelAlerts.Values);
            ordered.Sort((a,c)=>{int rank=c.Rank.CompareTo(a.Rank);return rank!=0?rank:string.CompareOrdinal(a.Text,c.Text);});
            for(int i=0;i<Math.Min(24,ordered.Count);i++){var a=ordered[i];b.Append("\n[").Append(a.Rank==3?"NATIVE/BODY WARNING":a.Rank==2?"TREND":a.Rank==1?"OBSERVATION":"INFO").Append("] ").Append(a.Text);}
            if(ordered.Count>24)b.Append("\n").Append(ordered.Count-24).Append(" more observations omitted.");
            return b.Append("\nHistorical sample, not a safety certification. No live wiring, power or component changes.").ToString();
        }
        static bool SentinelNumber(string s,float min,float max,out float v)=>float.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out v)&&OmniFinite(v)&&v>=min&&v<=max;
        string SentinelExecute(string c)
        {
            string block=SentinelBlocker(c);if(block.Length>0)return block;
            if(SentinelPhysicalCommand(c))return SentinelPhysicalExecute(c);
            if(c=="sentinel stop"){SentinelStop("SENTINEL stopped by player.");return "SENTINEL stopped; guard disabled, overlay removed.";}
            if(c=="sentinel guard off"){sentinelGuard=false;sentinelGuardLatched=false;return "SENTINEL advisory-only mode.";}
            if(c=="sentinel clear"){SentinelReset();return "SENTINEL session memory cleared.";}
            if(c=="sentinel self test")return SentinelSelfTest();
            if(c=="sentinel plan")return "Manual: baseline, selected, scan, report. Auto: patrol every 1–5 s for up to 10 min; optional guard requests OMEGA cancellation on native warnings only. Add up to four observation zones. Passive monitoring does not fly. Separate reviewed native patrol: sentinel physical plan / approve / status / cancel. No power change or autonomous repair.";
            if(!ObservationContext(out var m,out var root))return "No active layout.";
            SentinelBind(m,root);
            if(c=="sentinel baseline"){SentinelCapture(m,root);return sentinelLast;}
            if(c=="sentinel selected")
            {
                var e=Selected()?.GetComponentInParent<SparkElectricalComponent>();
                if(!e||!e.transform.IsChildOf(root)||e.GetComponentInParent<SparkMultimeter>())return "Selected target has no supported native model.";
                if(PhoenixRevision(m)<0||!e.ElectricalEnabled)return "Current native reading unavailable.";
                bool registered=false;foreach(var model in m.ElectricalSolver.ElectricalComponents)if(model==e){registered=true;break;}
                if(!registered)return "Selected model not registered in native solver.";
                var s=e.ElectricalState;if(s.Conduction==SparkConductionState.Unknown||!OmniFinite(s.Power)||!OmniFinite(s.Voltage)||!OmniFinite(s.Current))return "Native reading unknown or nonfinite.";
                return FormattableString.Invariant($"SENTINEL selected {e.name}: {s.Voltage:G6} V, {s.Current:G6} A, {s.Power:G6} W; solve {PhoenixRevision(m)}. Read-only.");
            }
            if(c=="sentinel scan"){SentinelScan(m,root);return SentinelReport();}
            if(c=="sentinel auto"||c=="sentinel patrol")
            {
                if(SentinelRunning)return "SENTINEL already monitoring.";
                if(sentinelBaseline.Count==0)
                {
                    if(NativeBusy||ownsArm||MotionBusy||FusionBusy||(arms&&arms.IsActive)||(flight&&(flight.IsFlying||flight.IsMoving)))return "Capture baseline when native motion is idle.";
                    SentinelCapture(m,root);
                }
                sentinelRoutine=StartCoroutine(SentinelLoop());sentinelRibbon="SENTINEL AUTO STARTING";return "SENTINEL automatic sensor patrol started. No physical flight. Use status/report; guard remains off until explicitly enabled.";
            }
            if(c=="sentinel guard on"){sentinelGuard=true;return "SENTINEL guard enabled: cancel OMEGA-owned operations on native warnings when no native owner is busy. No automatic power or physical intervention.";}
            if(c.StartsWith("sentinel zone add",StringComparison.Ordinal))
            {
                float radius=.25f;var args=c.Split(' ', StringSplitOptions.RemoveEmptyEntries);if(args.Length!=3&&(args.Length!=4||!SentinelNumber(args[3],.05f,2f,out radius)))return "Usage: sentinel zone add [radius in metres, 0.05–2].";
                var target=Selected();if(!target||!SentinelFinite(target.position))return "Select a valid target.";
                var z=new SentinelZone{Center=root.InverseTransformPoint(target.position),Radius=radius};
                // Track all initial active models within zone to avoid false entry at creation.
                var list=SentinelRoster(root);foreach(var e in list)if(SentinelInside(e.transform.position,target.position,radius))z.Initial.Add(e.GetInstanceID());
                sentinelZones.Add(z);sentinelShow=true;SentinelDraw(root);return $"Observation zone {sentinelZones.Count}: {radius:F2} m radius, {z.Initial.Count} initial centers. Visual ring, not a collider or barrier.";
            }
            if(c=="sentinel zone clear"){sentinelZones.Clear();sentinelShow=false;SentinelHide();return "SENTINEL observation zones removed.";}
            if(c=="sentinel zone show"){if(sentinelZones.Count==0)return "Add an observation zone first.";sentinelShow=!sentinelShow;if(sentinelShow)SentinelDraw(root);else SentinelHide();return sentinelShow?"Zone rings requested; requires compatible line shader.":"Zone rings hidden.";}
            if(c=="sentinel threshold")return $"Usage: sentinel threshold [metres 0.005–1] [degrees 1–180]. Current {sentinelDistance:F3} m / {sentinelAngle:F1} deg.";
            if(c.StartsWith("sentinel threshold ",StringComparison.Ordinal)){var a=c.Split(' ', StringSplitOptions.RemoveEmptyEntries);if(a.Length!=4||!SentinelNumber(a[2],.005f,1f,out float d)||!SentinelNumber(a[3],1,180,out float ang))return "Invalid thresholds; use sentinel threshold 0.025 12.";sentinelDistance=d;sentinelAngle=ang;return "Displacement thresholds updated.";}
            if(c=="sentinel interval")return $"Usage: sentinel interval [1–5 seconds]. Current {sentinelInterval:F1} s.";
            if(c.StartsWith("sentinel interval ",StringComparison.Ordinal)){var a=c.Split(' ', StringSplitOptions.RemoveEmptyEntries);if(a.Length!=3||!SentinelNumber(a[2],1,5,out float delay))return "Invalid interval; use 1–5 seconds.";sentinelInterval=delay;return "Surveillance interval updated.";}
            if(c=="sentinel report")return SentinelReport();
            if(c=="sentinel history")return sentinelHistory.Count==0?"No session transitions.":string.Join("\n",sentinelHistory.ToArray());
            if(c=="sentinel acknowledge"){sentinelHistory.Clear();return "Transition history acknowledged; active observations remain.";}
            return sentinelLast+" | "+(SentinelRunning?"AUTO ACTIVE":"NOT RECORDING")+" | Guard "+(sentinelGuard?"ON":"OFF")+" | zones "+sentinelZones.Count+" | baseline "+sentinelBaseline.Count;
        }
        internal static bool SentinelAsk(SparkProExecutive source,string q,out string response)
        {
            response=null;if(!source||string.IsNullOrEmpty(q))return false;
            if(q.StartsWith("spark ",StringComparison.Ordinal))q=q.Substring(6);
            var d=source.GetComponent<SparkSuperAbilityDirector>();
            if(q is "stop" or "emergency stop" or "return to idle" or "ability cancel"){if(d)d.SentinelStop("SENTINEL stopped by native/OMEGA stop request.");return false;}
            if(!q.StartsWith("ability sentinel ",StringComparison.Ordinal))return false;
            try{d=Ensure(source);response=d.SentinelExecute(q.Substring(8));}catch(Exception e){if(d)d.SentinelStop("SENTINEL failed: "+e.Message);response="SENTINEL could not complete; check integration: "+e.Message;}
            return true;
        }
        static string SentinelSelfTest()
        {
            int pass=0,total=0;void Check(bool ok){total++;if(ok)pass++;}
            Check(!SentinelMoved(.01f,5,.025f,12));Check(SentinelMoved(.025f,0,.025f,12));Check(SentinelMoved(0,12,.025f,12));
            Check(SentinelRise(.01f,.012f));Check(!SentinelRise(.01f,.0105f));Check(!SentinelRise(1,.95f));Check(!SentinelRise(float.NaN,1));
            Check(SentinelInside(Vector3.zero,Vector3.zero,.25f));Check(SentinelInside(new Vector3(.25f,0,0),Vector3.zero,.25f));Check(!SentinelInside(new Vector3(.26f,0,0),Vector3.zero,.25f));
            Check(SentinelNumber("0.25",.05f,2,out _));Check(!SentinelNumber("NaN",.05f,2,out _));
            return $"SENTINEL model self-test {pass}/{total} {(pass==total?"PASS":"FAIL")}. Runtime monitoring, ownership and visual tests are separate.";
        }
    }
}
