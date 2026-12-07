using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using ProjectSpark.Gameplay;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.AI;
using ProjectSpark.Circuit;
using ProjectSpark.Electrical;

namespace ProjectSpark.SparkV5.Pro
{
    // ABSOLUTE schedules only typed PRIME scientific goals. Native action approvals remain independent.
    public sealed partial class SparkSuperAbilityDirector
    {
        // One reviewed native workflow, separate from the numerical priority queue.
        ForgeReview absoluteNativeReview, absoluteNativeRun;
        int absoluteNativeOperation;
        bool absoluteNativeVerified, absoluteNativeMonitoring;
        string absoluteNativeLast="No native ABSOLUTE workflow in this context.";
        static bool AbsoluteNativeCommand(string c)=>c is "absolute native plan" or "absolute native approve" or "absolute native status" or "absolute native cancel";
        bool AbsoluteNativeOwns=>absoluteNativeRun!=null&&ReferenceEquals(absoluteNativeRun,primeNativeRun)&&PrimeNativeOwns&&absoluteNativeOperation==primeNativeOperation;
        void AbsoluteNativeClearReview(){if(absoluteNativeReview!=null&&ReferenceEquals(absoluteNativeReview,primeNativeReview))primeNativeReview=null;absoluteNativeReview=null;}
        void AbsoluteNativeCancelOwned(string why){
            AbsoluteNativeClearReview();
            if(AbsoluteNativeOwns&&hub.IsExecuting)ForgeCancelOwned(why);
            absoluteNativeRun=null;absoluteNativeVerified=false;absoluteNativeMonitoring=false;absoluteNativeLast=why+" Physical rest not asserted.";
        }
        string AbsoluteNativeStatus(){
            if(absoluteNativeRun==null)return absoluteNativeLast;
            if(!AbsoluteNativeOwns||!ForgeContext(absoluteNativeRun))return "ABSOLUTE native context or ownership changed; no current completion claimed.";
            if(absoluteNativeMonitoring)return "ABSOLUTE native workflow running; "+hub.ConstructionStatus();
            if(!absoluteNativeVerified)return absoluteNativeLast;
            // Historical automatic audit is not a promise of current circuit state.
            return "ABSOLUTE automatic audit recorded. Current check: "+PrimeNativeStatus();
        }
        string AbsoluteNativeBlocker(string c){
            if(c=="absolute native cancel")return "";
            if(!executive||!executive.isActiveAndEnabled||!isActiveAndEnabled||executive.ExamMode)return "Native ABSOLUTE restricted during assessment or inactive AI.";
            if(c=="absolute native status")return "";
            if(AbsoluteBusy||absoluteJobs.Count!=0)return "Finish or clear the existing ABSOLUTE operation or queue first.";
            if(c=="absolute native approve"&&(absoluteNativeReview==null||!ReferenceEquals(absoluteNativeReview,primeNativeReview)))return "Preview the reviewed native ABSOLUTE workflow first (missing or expired review).";
            return PrimeNativeBlocker(c=="absolute native plan"?"prime native plan":"prime native approve");
        }
        string AbsoluteNativeExecute(string c){
            string block=AbsoluteNativeBlocker(c);if(block.Length!=0)return block;
            if(c=="absolute native status")return AbsoluteNativeStatus();
            if(c=="absolute native cancel"){
                if(absoluteNativeMonitoring){AbsoluteStop("ABSOLUTE native cancellation requested.",false);return absoluteNativeLast;}
                AbsoluteNativeClearReview();return absoluteNativeRun==null?"Native ABSOLUTE preview cancelled; no operation dispatched.":AbsoluteNativeStatus();
            }
            if(c=="absolute native plan"){
                AbsoluteNativeClearReview();absoluteNativeRun=null;absoluteNativeVerified=false;
                string response=PrimeNativeExecute("prime native plan");absoluteNativeReview=primeNativeReview;
                absoluteNativeLast=absoluteNativeReview==null?response:"ABSOLUTE "+response+" Automatic completion audit; no extra physical permissions.";
                return absoluteNativeLast;
            }
            var review=absoluteNativeReview;absoluteNativeReview=null;
            string dispatched=PrimeNativeExecute("prime native approve");
            if(!ReferenceEquals(primeNativeRun,review)||!PrimeNativeOwns||!hub.IsExecuting)return dispatched.Replace("native PRIME workflow first","native ABSOLUTE workflow first");
            absoluteNativeRun=review;absoluteNativeOperation=primeNativeOperation;absoluteNativeVerified=false;
            absoluteDone=0;absoluteTotal=1;absolutePaused=false;
            absoluteNativeLast=absoluteLast="ABSOLUTE native dispatch accepted; automatic independent audit pending.";
            absoluteNativeMonitoring=true;absoluteRoutine=StartCoroutine(AbsoluteNativeMonitor());return absoluteNativeLast+" "+dispatched;
        }
        IEnumerator AbsoluteNativeMonitor(){
            yield return null;float deadline=Time.unscaledTime+440f;float settleDeadline=-1f;
            while(true){
                if(!AbsoluteNativeOwns||!ForgeContext(absoluteNativeRun)||!executive||executive.ExamMode||!isActiveAndEnabled||hub.Mode!=SparkEngineeringControlHub.OperatingMode.Auto||Time.unscaledTime>=deadline){
                    AbsoluteNativeCancelOwned("ABSOLUTE native stopped: context, ownership, mode or deadline changed.");break;
                }
                if(hub.IsExecuting){yield return new WaitForSecondsRealtime(.25f);continue;}
                if(settleDeadline<0f)settleDeadline=Time.unscaledTime+20f;
                if(hub.Phase!=SparkEngineeringControlHub.ExecutionPhase.Completed){absoluteNativeLast="ABSOLUTE native blocked: "+hub.ConstructionStatus();break;}
                string evidence;bool verified;
                try{evidence=PrimeNativeStatus(out verified);}
                catch(Exception ex){absoluteNativeLast="ABSOLUTE audit failed: "+ex.Message;break;}
                if(verified){absoluteNativeVerified=true;absoluteDone=1;absoluteNativeLast="ABSOLUTE AUTOMATIC AUDIT VERIFIED | "+evidence;break;}
                if(Time.unscaledTime>=settleDeadline){absoluteNativeLast="ABSOLUTE native audit timed out: "+evidence;break;}
                yield return new WaitForSecondsRealtime(.25f);
            }
            absoluteNativeMonitoring=false;absoluteRoutine=null;absoluteLast=absoluteNativeLast;AbsoluteRemember(absoluteNativeLast);
        }
        // Editor fixture reads the independently recorded result; it never triggers a status audit.
        internal bool AbsoluteNativeAutomaticVerified=>absoluteNativeVerified&&AbsoluteNativeOwns&&ForgeContext(absoluteNativeRun);
        internal string AbsoluteNativeAutomaticEvidence=>absoluteNativeLast;
        const int AbsoluteLimit=6, AbsoluteHistoryLimit=16, AbsolutePage=12;
        enum AbsoluteProfile { Manual, Assisted, Automatic }
        sealed class AbsoluteJob { public PrimePlan Plan; public string Goal; public int Priority; }
        readonly List<AbsoluteJob> absoluteJobs=new List<AbsoluteJob>(AbsoluteLimit);
        readonly Queue<string> absoluteHistory=new Queue<string>(AbsoluteHistoryLimit);
        AbsoluteProfile absoluteProfile=AbsoluteProfile.Assisted;
        Coroutine absoluteRoutine;
        bool absolutePaused;
        int absoluteChild=-1,absoluteDone,absoluteTotal;
        string absoluteLast="No ABSOLUTE session executed.",primeOutcome="none";
        LevelGamePlayManager absoluteManager;
        SparkLevelDefinition absoluteLevel;
        Transform absoluteLayout,absoluteTarget;
        int absoluteTopology,absoluteTargetId,absoluteLayoutId,absoluteManagerId;
        bool AbsoluteBusy=>absoluteRoutine!=null;
        public string AbsoluteRibbon=>AbsoluteBusy?$"ABSOLUTE {absoluteDone}/{absoluteTotal} {(absolutePaused?"PAUSED":"ACTIVE")}":$"ABSOLUTE {absoluteProfile} | Q {absoluteJobs.Count}";
        static bool AbsoluteCommand(string c)=>c!=null&&(c=="absolute"||c.StartsWith("absolute ",StringComparison.Ordinal));
        static bool AbsoluteRead(string c)=>c is "absolute" or "absolute plan" or "absolute status" or "absolute history" or "absolute recover" or "absolute self test" or "absolute recommend" || c=="absolute catalog"||c.StartsWith("absolute catalog ",StringComparison.Ordinal)||c=="absolute check"||c.StartsWith("absolute check ",StringComparison.Ordinal);
        static bool AbsolutePriority(string raw,out int p,out string goal){raw=raw.TrimStart();p=0;goal="";int i=raw.IndexOf(' ');if(i<1||!int.TryParse(raw.Substring(0,i),out p)||p<1||p>3)return false;goal=raw.Substring(i+1).Trim();return goal.Length>0&&goal.Length<=160;}
        static int AbsoluteBest(IList<AbsoluteJob> jobs){int best=-1;for(int i=0;i<jobs.Count;i++)if(best<0||jobs[i].Priority>jobs[best].Priority)best=i;return best;}
        void AbsoluteRemember(string s){if(absoluteHistory.Count>=AbsoluteHistoryLimit)absoluteHistory.Dequeue();absoluteHistory.Enqueue(s);}
        void AbsolutePin(){absoluteManager=executive.ActiveLevelManager;var l=absoluteManager?absoluteManager.LayoutLoader:null;absoluteLayout=l&&l.ActiveLayout?l.ActiveLayout.transform:null;absoluteLevel=absoluteManager?absoluteManager.ActiveLevel:null;absoluteTarget=Selected();absoluteTargetId=absoluteTarget?absoluteTarget.GetInstanceID():0;absoluteLayoutId=absoluteLayout?absoluteLayout.GetInstanceID():0;absoluteManagerId=absoluteManager?absoluteManager.GetInstanceID():0;absoluteTopology=absoluteManager&&absoluteManager.CircuitSystem?absoluteManager.CircuitSystem.TopologyVersion:-1;}
        bool AbsoluteContext(out string why){why="Safety or native ownership changed.";if(!Allowed||!isActiveAndEnabled||!MotionBodySafe)return false;var m=executive.ActiveLevelManager;var l=m?m.LayoutLoader:null;Transform root=l&&l.ActiveLayout?l.ActiveLayout.transform:null;int t=m&&m.CircuitSystem?m.CircuitSystem.TopologyVersion:-1;var target=Selected();if(m!=absoluteManager||(m?m.GetInstanceID():0)!=absoluteManagerId||(m&&m.ActiveLevel!=absoluteLevel)||root!=absoluteLayout||(root?root.GetInstanceID():0)!=absoluteLayoutId||target!=absoluteTarget||(target?target.GetInstanceID():0)!=absoluteTargetId||t!=absoluteTopology){why="Level, layout, selection or topology changed; rebuild queue.";return false;}why="";return true;}
        string AbsoluteBlocker(string c){if(AbsoluteNativeCommand(c))return AbsoluteNativeBlocker(c);if(absoluteNativeMonitoring&&c is ("absolute pause" or "absolute resume"))return "Native workflow pause is not supported; use absolute native cancel.";if(c is "absolute cancel" or "absolute stop all")return "";if(!executive||!executive.isActiveAndEnabled||!isActiveAndEnabled||executive.ExamMode)return "ABSOLUTE restricted during assessment or inactive AI.";if(AbsoluteRead(c))return "";if(AbsoluteBusy)return c is "absolute pause" or "absolute resume"?"":"ABSOLUTE queue running; pause or cancel first.";if(c is "absolute clear" or "absolute forget")return "";if(c is "absolute pause" or "absolute resume")return "No active ABSOLUTE queue.";if(!Allowed||!PrimeIdle||PrimeBusy)return "Resolve native warnings and finish competing operations first.";if(c is "absolute next" or "absolute run"){if(absoluteJobs.Count==0)return "Queue empty; add a supported goal.";if(c=="absolute run"&&absoluteProfile!=AbsoluteProfile.Automatic)return "Select absolute automatic first.";if(!AbsoluteContext(out string why))return why;}return "";}
        string AbsoluteStatus(){return AbsoluteRibbon+" | "+absoluteLast+"\nNative busy: "+NativeBusy+" | Warning: "+(executive&&executive.SuperAbilityWarning)+" | Original arms resting: "+(arms&&arms.AreOriginalArmsResting)+"\n"+PrimeRibbon+" | "+ForgeRibbon+" | "+WarpRibbon+" | "+GeneratorRibbon+" | "+SentinelRibbon+"\nFusion: "+FusionBusy+" | Motion: "+MotionBusy+" | Field: "+FieldBusy+" | Overlord: "+OverlordActive+" | Spectrum: "+SpectrumActive+" | Matrix: "+MatrixActive+" | OMEGA queue: "+jobs.Count;}
        string AbsolutePlan(){var b=new StringBuilder(AbsoluteStatus());for(int p=3;p>=1;p--)foreach(var j in absoluteJobs)if(j.Priority==p)b.Append("\nP").Append(p).Append(" | ").Append(j.Goal).Append(" | ").Append(j.Plan.Steps.Count).Append(" steps");return b.ToString();}
        string AbsoluteCatalog(string arg){string filter=arg.Trim();int page=1;int split=filter.LastIndexOf(' ');if(int.TryParse(filter,out int whole)){page=whole;filter="";}else if(split>=0&&int.TryParse(filter.Substring(split+1),out int suffix)){page=suffix;filter=filter.Substring(0,split).Trim();}if(page<1||page>100||filter.Length>64)return "Use absolute catalog [prefix] [page 1–100].";int n=0;var b=new StringBuilder();foreach(string c in Commands){if(filter.Length>0&&!c.StartsWith(filter,StringComparison.Ordinal))continue;if(n>=(page-1)*AbsolutePage&&n<page*AbsolutePage)b.Append("\nspark ability ").Append(c);n++;}return $"Registered OMEGA command entries: {Commands.Length}. Matches: {n}. Page {page}/{Math.Max(1,(n+AbsolutePage-1)/AbsolutePage)}. Registration is not functional certification."+b;}
        string AbsoluteCheck(string c){c=c.Trim();if(Array.IndexOf(Commands,c)<0||AbsoluteCommand(c))return "Use absolute check <exact registered non-ABSOLUTE command>.";string b=OmegaBlocker(c);return c+": "+(b.Length==0?"No current blocker returned; parameters and actual execution still require verification.":b);}
        void AbsoluteStop(string why,bool clear){if(absoluteNativeMonitoring||absoluteNativeReview!=null)AbsoluteNativeCancelOwned(why);if(absoluteRoutine!=null){StopCoroutine(absoluteRoutine);absoluteRoutine=null;}if(absoluteChild>=0&&PrimeBusy&&primeEpoch==absoluteChild)PrimeStop(why);absoluteChild=-1;absolutePaused=false;if(clear)absoluteJobs.Clear();absoluteLast=why;AbsoluteRemember(why);}
        void AbsoluteReset(){if(AbsoluteBusy||absoluteJobs.Count>0||absoluteNativeReview!=null||absoluteNativeRun!=null)AbsoluteStop("Context reset; pending goals discarded.",true);absoluteManager=null;absoluteLevel=null;absoluteLayout=null;absoluteTarget=null;absoluteProfile=AbsoluteProfile.Assisted;absoluteNativeRun=null;absoluteNativeVerified=false;absoluteNativeMonitoring=false;absoluteNativeLast="No native ABSOLUTE workflow in this context.";}
        IEnumerator AbsoluteRun(bool all){yield return null;float deadline=Time.unscaledTime+600f;while(absoluteJobs.Count>0){
            if(Time.unscaledTime>=deadline){AbsoluteEnd("Queue timed out.",true);yield break;}
            if(!AbsoluteContext(out string why)){AbsoluteEnd(why,true);yield break;}
            if(absolutePaused){yield return null;continue;}
            if(!PrimeIdle||PrimeBusy){AbsoluteEnd("Competing operation; queue stopped.",false);yield break;}
            int ix=AbsoluteBest(absoluteJobs);var job=absoluteJobs[ix];primePlan=job.Plan;
            bool started;try{started=PrimeBegin(true,out why);}catch(Exception ex){started=false;why="PRIME start failed: "+ex.Message;}
            if(!started){AbsoluteEnd("Goal blocked: "+job.Goal+" | "+why,false);yield break;}
            absoluteJobs.RemoveAt(ix);
            absoluteChild=primeEpoch;primeOutcome="running";primeRoutine=StartCoroutine(PrimeRun(primeEpoch));
            while(PrimeBusy&&primeEpoch==absoluteChild){if(Time.unscaledTime>=deadline){AbsoluteEnd("Queue timed out.",true);yield break;}if(!AbsoluteContext(out why)){AbsoluteEnd(why,true);yield break;}yield return null;}
            if(!AbsoluteContext(out why)){AbsoluteEnd(why,true);yield break;}
            bool ok=primeEpoch==absoluteChild+1&&primeOutcome=="completed"&&primeIndex==job.Plan.Steps.Count;absoluteChild=-1;
            if(!ok){AbsoluteEnd("Goal did not complete: "+job.Goal+" | "+primeOutcome,false);yield break;}
            absoluteDone++;AbsoluteRemember("Completed P"+job.Priority+" "+job.Goal+" | "+primeIndex+" verified PRIME stages.");
            if(!all)break;yield return null;
        }AbsoluteEnd($"Completed {absoluteDone}/{absoluteTotal} scheduled goals. Remaining queue: {absoluteJobs.Count}. No physical execution certified.",false);}
        void AbsoluteEnd(string why,bool clear){if(absoluteChild>=0&&PrimeBusy&&primeEpoch==absoluteChild)PrimeStop(why);absoluteChild=-1;absolutePaused=false;absoluteRoutine=null;if(clear)absoluteJobs.Clear();absoluteLast=why;AbsoluteRemember(why);}
        string AbsoluteExecute(string c){if(AbsoluteNativeCommand(c))return AbsoluteNativeExecute(c);string block=AbsoluteBlocker(c);if(block.Length>0)return block;
            if(c is "absolute" or "absolute plan")return AbsolutePlan()+"\nUse add <priority 1–3> <PRIME goal>; manual/assisted/automatic; next/run; pause/resume; catalog/check; cancel/stop all.";
            if(c=="absolute status"||c=="absolute recover")return AbsoluteStatus()+"\nRecovery is observed, not forced. Use native recovery controls if arms or flight remain obstructed.";
            if(c=="absolute history")return absoluteHistory.Count==0?"No session history.":string.Join("\n",absoluteHistory.ToArray());
            if(c=="absolute self test")return AbsoluteSelfTest();
            if(c=="absolute recommend")return PrimeExecute("prime recommend")+"\nPriority 3 = high, 2 = normal, 1 = low. Physical operations require separate native approval.";
            if(c=="absolute catalog"||c.StartsWith("absolute catalog ",StringComparison.Ordinal))return AbsoluteCatalog(c.Length>16?c.Substring(17):"");
            if(c=="absolute check")return "Use absolute check <exact command>, e.g. absolute check warp preview.";
            if(c.StartsWith("absolute check ",StringComparison.Ordinal))return AbsoluteCheck(c.Substring(15));
            if(c=="absolute cancel"){AbsoluteStop("ABSOLUTE cancelled; pending goals cleared. Unrelated native ownership unchanged.",true);return absoluteLast;}
            if(c=="absolute stop all"){automatic=false;assisted=false;CancelOwned();return "OMEGA cancellation requested; automatic inspection disabled. Native physical rest and unrelated operations are not certified. "+AbsoluteStatus();}
            if(c=="absolute clear"){absoluteJobs.Clear();absoluteLast="Queue cleared.";return absoluteLast;}
            if(c=="absolute forget"){absoluteHistory.Clear();return "ABSOLUTE session history cleared; PRIME persistent history unchanged.";}
            if(c is "absolute manual" or "absolute assisted" or "absolute automatic"){absoluteProfile=c=="absolute manual"?AbsoluteProfile.Manual:c=="absolute assisted"?AbsoluteProfile.Assisted:AbsoluteProfile.Automatic;return "ABSOLUTE scheduling profile: "+absoluteProfile+". Native modes unchanged.";}
            if(c=="absolute add")return "Use absolute add 3 diagnose circuit, absolute add 2 design lowpass 1000, or absolute add 1 demonstrate.";
            if(c.StartsWith("absolute add ",StringComparison.Ordinal)){if(absoluteJobs.Count>=AbsoluteLimit)return "Queue full (6 goals).";if(!AbsolutePriority(c.Substring(13),out int p,out string goal))return "Use priority 1–3 and a supported PRIME goal.";if(!PrimeGoal(goal,Selected(),out var plan,out string why)||!PrimeValidate(plan.Steps,true,out why))return why;if(absoluteJobs.Count==0)AbsolutePin();else if(!AbsoluteContext(out why))return why;foreach(var j in absoluteJobs)if(j.Goal==goal)return "Duplicate queued goal.";absoluteJobs.Add(new AbsoluteJob{Goal=goal,Plan=plan,Priority=p});return AbsolutePlan();}
            if(c=="absolute remove"){if(absoluteJobs.Count==0)return "Queue empty.";absoluteJobs.RemoveAt(absoluteJobs.Count-1);return AbsolutePlan();}
            if(c is "absolute next" or "absolute run"){AbsoluteNativeClearReview();absoluteDone=0;absoluteTotal=c=="absolute run"?absoluteJobs.Count:1;absolutePaused=false;StopPending();absoluteLast="Queue started; scientific goals only.";absoluteRoutine=StartCoroutine(AbsoluteRun(c=="absolute run"));return AbsolutePlan();}
            if(c is "absolute pause" or "absolute resume"){absolutePaused=c=="absolute pause";if(PrimeBusy&&primeEpoch==absoluteChild)primePaused=absolutePaused;return AbsoluteRibbon;}
            return "Unknown ABSOLUTE command. Use absolute plan.";
        }
        static string AbsoluteSelfTest(){int n=0,ok=0;void T(bool b){n++;if(b)ok++;}T(AbsolutePriority("3 diagnose circuit",out int p,out string g)&&p==3&&g=="diagnose circuit");T(AbsolutePriority("1 demonstrate",out _,out _));T(!AbsolutePriority("0 demo",out _,out _));T(!AbsolutePriority("4 demo",out _,out _));T(!AbsolutePriority("x demo",out _,out _));T(!AbsolutePriority("2 ",out _,out _));T(AbsoluteBest(new List<AbsoluteJob>())==-1);var list=new List<AbsoluteJob>{new AbsoluteJob{Priority=1},new AbsoluteJob{Priority=3},new AbsoluteJob{Priority=3},new AbsoluteJob{Priority=2}};T(AbsoluteBest(list)==1);list.RemoveAt(1);T(AbsoluteBest(list)==1);T(AbsoluteCommand("absolute run"));T(!AbsoluteCommand("absolutefoo"));T(AbsoluteRead("absolute catalog prime 2")&&!AbsoluteRead("absolute run"));return $"ABSOLUTE scheduling self-test {ok}/{n} {(ok==n?"PASS":"FAIL")} (routing only).";}
        internal static bool AbsoluteAsk(SparkProExecutive source,string q,out string response){response=null;if(!source||string.IsNullOrEmpty(q))return false;if(q.StartsWith("spark ",StringComparison.Ordinal))q=q.Substring(6);if(q=="ability absolute"||q.StartsWith("ability absolute ",StringComparison.Ordinal)){response=Ensure(source).AbsoluteExecute(q.Substring(8));return true;}var d=source.GetComponent<SparkSuperAbilityDirector>();if(!d||!d.AbsoluteBusy)return false;if(q is "stop" or "emergency stop" or "return to idle"){d.AbsoluteStop("Interrupted by native stop.",true);return false;}if(q=="ability cancel"){d.CancelOwned();response="OMEGA cancellation requested; physical rest not certified.";return true;}if(q=="ability status"){response=d.AbsoluteStatus();return true;}if(q.StartsWith("ability ",StringComparison.Ordinal)){response="ABSOLUTE owns the scientific queue; finish or cancel first.";return true;}return false;}
    }
}
