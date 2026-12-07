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
    // PRIME owns planning data only. No native movement, power, wiring or inventory writes.
    public sealed partial class SparkSuperAbilityDirector
    {
        const int PrimeLimit=8, PrimeHistoryLimit=24;
        const string PrimeKey="ProjectSpark.TitanV28.Experience";
        enum PrimeStep { Selected, Survey, Dna, Design, Verify, Twin, Variants, Blueprint }
        sealed class PrimePlan
        {
            public readonly List<PrimeStep> Steps=new List<PrimeStep>(PrimeLimit);
            public string Goal="custom", Request="divider";
        }
        [Serializable] sealed class PrimeEntry { public string profile, outcome; public int completed,total; }
        [Serializable] sealed class PrimeMemory { public List<PrimeEntry> entries=new List<PrimeEntry>(); }
        PrimePlan primePlan=new PrimePlan();
        PrimeMemory primeMemory;
        Coroutine primeRoutine;
        bool primeStarted,primePaused,primeAuto;
        int primeIndex,primeRank,primeEpoch;
        string primeLast="No PRIME plan executed.",primeStorage="History not loaded.";
        readonly List<string> primeEvidence=new List<string>();
        LevelGamePlayManager primeManager;
        Transform primeLayout,primeTarget;
        SparkLevelDefinition primeLevel;
        int primeTopology;
        bool primeNative,primeSelected,primePinSelection;
        SparkCreatorDesign.Design primeDesign;
        SparkTranscendenceModels.Model primeModel;
        MatrixWorld[] primeWorlds;
        GeneratorBranch[] primeBlueprint;
        bool PrimeBusy=>primeStarted;
        public string PrimeRibbon=>PrimeBusy?$"PRIME / {primeIndex}/{primePlan.Steps.Count} {(primePaused?"PAUSED":primeAuto?"AUTO":"STEP")}":"PRIME / IDLE";
        static bool PrimeCommand(string c)=>c!=null&&(c=="prime"||c.StartsWith("prime ",StringComparison.Ordinal));
        static bool PrimeKnown(string c)=>c is "prime" or "prime plan" or "prime goal" or "prime add" or "prime remove" or "prime start" or "prime next" or "prime run" or "prime pause" or "prime resume" or "prime recommend" or "prime status" or "prime report" or "prime history" or "prime export" or "prime reconstruct" or "prime cancel" or "prime clear" or "prime forget" or "prime self test" || c.StartsWith("prime goal ",StringComparison.Ordinal)||c.StartsWith("prime add ",StringComparison.Ordinal);
        // Native PRIME coordination is separate from the historical numerical planner.
        // The only mutating stage delegates to reviewed GENERATOR/FORGE. The final
        // gate independently checks live bindings and circuit connections, not text.
        ForgeReview primeNativeReview, primeNativeRun;
        float primeNativeReviewedAt;
        int primeNativeOperation;
        string primeNativeLast="No native PRIME workflow in this context.";
        static bool PrimeNativeCommand(string c)=>c!=null&&c.StartsWith("prime native ",StringComparison.Ordinal);
        bool PrimeNativeOwns=>primeNativeRun!=null&&ReferenceEquals(primeNativeRun,generatorNativeRun)&&GeneratorNativeOwns&&primeNativeOperation==generatorNativeOperation;
        string PrimeNativeBlocker(string c)
        {
            if(c is not ("prime native plan" or "prime native approve" or "prime native status" or "prime native cancel"))return "Unknown native PRIME command.";
            if(!executive||!isActiveAndEnabled)return "Native PRIME unavailable.";
            if(c=="prime native cancel")return "";
            if(executive.ExamMode)return "Native PRIME restricted during independent assessment.";
            if(c=="prime native status")return "";
            if(PrimeBusy||AbsoluteBusy)return "Finish the existing planning operation first.";
            return GeneratorNativeBlocker(c=="prime native plan"?"generator native plan":"generator native approve");
        }
        string PrimeNativeStatus()=>PrimeNativeStatus(out _);
        string PrimeNativeStatus(out bool verified)
        {
            verified=false;
            if(primeNativeRun==null)return primeNativeLast;
            if(!PrimeNativeOwns||!ForgeContext(primeNativeRun))return "Native PRIME ownership/context changed; no current completion claimed.";
            var review=primeNativeRun;var m=review.Manager;
            if(!review.Plan||!review.Plan.IsApproved||!review.Plan.HasRevisionReview||!string.Equals(review.Plan.ReviewedRevision,review.Revision,StringComparison.Ordinal))return "PRIME blueprint revision unavailable or changed; no current completion claimed.";
            if(hub.IsExecuting)return "PRIME stage 2/3: native construction in progress. "+hub.ConstructionStatus();
            if(hub.Phase!=SparkEngineeringControlHub.ExecutionPhase.Completed||hub.TotalSteps<=0||hub.CompletedSteps!=hub.TotalSteps||!ForgeNativeSettled())return "PRIME blocked: native completion or physical rest not verified. "+ForgeVerification();
            if(!m.HasCurrentElectricalEvaluation&&review.Plan.LevelNumber==21)
                hub.RefreshCompletedWorkstationReadback(review.Plan,m);
            if(!PrimeNativeOwns||!ForgeContext(review)||hub.Phase!=SparkEngineeringControlHub.ExecutionPhase.Completed||
                !ForgeNativeSettled())return "PRIME context changed during electrical readback; no completion claimed.";
            if(!m.HasCurrentElectricalEvaluation||!m.SceneBindings||!m.CircuitSystem)return "PRIME stage 3/3: awaiting current electrical evidence.";
            int topology=m.CircuitSystem.TopologyVersion, solve=m.LastEvaluatedSolveRevision, matched=0;
            foreach(var pair in review.Plan.Wires){
                if(!m.SceneBindings.TryGetTerminal(pair.fromId,out var a)||!m.SceneBindings.TryGetTerminal(pair.toId,out var b)||!a||!b||!m.CircuitSystem.HasConnectionBetween(a,b))return "PRIME verification blocked: missing reviewed connection "+pair.fromId+" -> "+pair.toId;
                matched++;
            }
            if(!PrimeNativeOwns||!ForgeContext(review)||!m.HasCurrentElectricalEvaluation||m.CircuitSystem.TopologyVersion!=topology||m.LastEvaluatedSolveRevision!=solve)return "PRIME evidence changed during verification; request status again.";
            if(matched==0||!m.IsCompleted||m.SatisfiedTargetCount!=review.Level.TargetCount)return "PRIME verification blocked: official mission incomplete.";
            verified=true;
            return "PRIME VERIFIED 3/3: reviewed blueprint, native construction, live electrical connection audit "+matched+"/"+review.Plan.Wires.Count+"; topology "+topology+", solve "+solve+". "+ForgeVerification();
        }
        string PrimeNativeExecute(string c)
        {
            string block=PrimeNativeBlocker(c);if(block.Length!=0)return block;
            if(c=="prime native status")return PrimeNativeStatus();
            if(c=="prime native cancel"){
                primeNativeReview=null;
                if(PrimeNativeOwns&&hub.IsExecuting){primeNativeLast=GeneratorNativeExecute("generator native cancel");return primeNativeLast;}
                return primeNativeRun==null?"Native PRIME preview cancelled; no operation dispatched.":PrimeNativeStatus();
            }
            if(c=="prime native plan"){
                primeNativeReview=null;
                if(!ForgeCapture(out var review,out var why))return why;
                if(!GeneratorNativeSupported(review))return "Native PRIME requires a revision-reviewed Level 21 or 25 workstation and FORGE Auto mode.";
                primeNativeReview=review;primeNativeReviewedAt=Time.unscaledTime;primeNativeRun=null;
                primeNativeLast="PREVIEW ONLY: PRIME 3 stages: reviewed blueprint, native GENERATOR/FORGE construction, read-only live connection and official evaluator audit. Approve within 30 s. "+ForgeRequirements(review)+" Review revision "+review.Revision+".";
                return primeNativeLast;
            }
            var r=primeNativeReview;primeNativeReview=null;
            if(r==null||Time.unscaledTime-primeNativeReviewedAt>GeneratorNativeReviewSeconds)return "Preview the reviewed native PRIME workflow first (missing or expired review).";
            if(!ForgeStillReviewed(r,out var stale))return stale;
            // Transfer this exact reviewed object synchronously; no new permission is inferred.
            generatorNativeReview=r;generatorNativeReviewedAt=primeNativeReviewedAt;
            string response=GeneratorNativeExecute("generator native approve");generatorNativeReview=null;
            if(!ReferenceEquals(generatorNativeRun,r)||!GeneratorNativeOwns||!hub.IsExecuting)return "Native PRIME dispatch not verified: "+response;
            primeNativeRun=r;primeNativeOperation=generatorNativeOperation;
            primeNativeLast="PRIME stage 2/3 dispatched; request status for current independent verification.";
            return primeNativeLast+" "+response;
        }
        static bool PrimeStepParse(string s,out PrimeStep step){switch(s){case "selected":step=PrimeStep.Selected;return true;case "survey":step=PrimeStep.Survey;return true;case "dna":step=PrimeStep.Dna;return true;case "design":step=PrimeStep.Design;return true;case "verify":step=PrimeStep.Verify;return true;case "twin":step=PrimeStep.Twin;return true;case "variants":step=PrimeStep.Variants;return true;case "blueprint":step=PrimeStep.Blueprint;return true;default:step=default;return false;}}
        static bool PrimeNativeStep(PrimeStep s)=>s==PrimeStep.Selected||s==PrimeStep.Survey||s==PrimeStep.Dna||s==PrimeStep.Twin;
        static bool PrimeValidate(IList<PrimeStep> steps,bool complete,out string why)
        {
            why="";if(steps.Count>PrimeLimit||complete&&steps.Count==0){why="Plan must contain 1–8 steps.";return false;}
            bool designed=false,model=false;foreach(var s in steps){switch(s){case PrimeStep.Design:designed=true;model=false;break;case PrimeStep.Verify:if(!designed){why="Verify requires a preceding design step.";return false;}model=true;break;case PrimeStep.Twin:model=true;break;case PrimeStep.Variants:case PrimeStep.Blueprint:if(!model){why=s+" requires a verified design or native twin first.";return false;}break;}}return true;
        }
        static bool PrimeGoal(string raw,bool selected,out PrimePlan p,out string why)
        {
            p=new PrimePlan();why="";raw=(raw??"").Trim();if(raw.Length>160){why="Goal too long.";return false;}
            if(raw is "diagnose" or "inspect" or "diagnose circuit" or "diagnose selected" or "inspect selected" or "inspect circuit"){
                bool target=raw.EndsWith(" selected",StringComparison.Ordinal)||(raw is "diagnose" or "inspect")&&selected;
                p.Goal=target?"selected":"survey";p.Steps.Add(target?PrimeStep.Selected:PrimeStep.Survey);if(!target)p.Steps.Add(PrimeStep.Dna);return true;}
            if(raw is "experiment" or "digital twin" or "compare circuit") {p.Goal="experiment";p.Steps.AddRange(new[]{PrimeStep.Twin,PrimeStep.Variants,PrimeStep.Blueprint});return true;}
            if(raw is "demonstrate" or "demo") {p.Goal="design";p.Request="divider";p.Steps.AddRange(new[]{PrimeStep.Design,PrimeStep.Verify,PrimeStep.Variants,PrimeStep.Blueprint});return true;}
            if(raw.StartsWith("design ",StringComparison.Ordinal)){
                string r=raw.Substring(7);if(!CreatorDesignCommand(r)){why="Supported designs: divider, led, lowpass, highpass with CREATOR parameters.";return false;}
                p.Goal="design";p.Request=r;p.Steps.AddRange(new[]{PrimeStep.Design,PrimeStep.Verify,PrimeStep.Blueprint});return true;}
            why="Unsupported goal. Try diagnose, diagnose circuit, experiment, demonstrate or design lowpass 1000. Physical construction requires FORGE approval; navigation requires WARP.";return false;
        }
        bool PrimeIdle=>FusionIdle&&!FieldBusy&&!ForgeWatching&&!WarpActive&&!SentinelRunning&&!FusionBusy&&!OverlordActive;
        string PrimeBlocker(string c)
        {
            if(PrimeNativeCommand(c))return PrimeNativeBlocker(c);
            if(AbsoluteBusy)return "ABSOLUTE owns PRIME execution; use absolute status or cancel.";
            if(c=="prime cancel")return "";
            if(!PrimeKnown(c))return "Unknown PRIME command.";
            if(!executive||!isActiveAndEnabled||executive.ExamMode)return "PRIME unavailable during assessment or inactive AI.";
            if(c is "prime" or "prime plan" or "prime status" or "prime history" or "prime report" or "prime self test" or "prime forget")return "";
            if(PrimeBusy)return c is "prime next" or "prime pause" or "prime resume"?"":"Finish or cancel the PRIME plan first.";
            if(c is "prime pause" or "prime resume" or "prime next")return "No active plan; start first.";
            if(!PrimeIdle)return "Resolve native warnings and finish active operations before changing PRIME plans.";
            if(c is "prime start" or "prime run" or "prime next"){if(!PrimeValidate(primePlan.Steps,true,out string why))return why;}
            if((c is "prime export" or "prime reconstruct") && (primeModel==null||primeIndex!=primePlan.Steps.Count))return "Complete a verified model plan first.";
            return "";
        }
        void PrimeClearEvidence(){primeIndex=0;primeRank=0;primeDesign=null;primeModel=null;primeWorlds=null;primeBlueprint=null;primeEvidence.Clear();}
        bool PrimeContext(out string why)
        {
            why="Safety, native ownership or competing ability changed.";if(!PrimeIdle)return false;
            var current=executive.ActiveLevelManager;if(current!=primeManager){why="Level manager changed.";return false;}
            var loader=current?current.LayoutLoader:null;Transform root=loader&&loader.ActiveLayout?loader.ActiveLayout.transform:null;
            if(root!=primeLayout||(current&&current.ActiveLevel!=primeLevel)){why="Level/layout changed.";return false;}
            if(primeNative&&(!ObservationContext(out var m,out var l)||m!=primeManager||l!=primeLayout||m.CircuitSystem.TopologyVersion!=primeTopology)){
                why="Native topology changed; replan.";return false;
            }
            if((primeSelected&&!primeTarget)||(primePinSelection&&Selected()!=primeTarget)||(primeTarget&&!primeTarget.gameObject.activeInHierarchy)){why="Selected target changed; replan.";return false;}
            why="";return true;
        }
        bool PrimeBegin(bool automatic,out string why)
        {
            if(!PrimeValidate(primePlan.Steps,true,out why))return false;
            if(!PrimeIdle){why="Native safety or ownership lock.";return false;}
            primeNative=primePlan.Steps.Exists(PrimeNativeStep);primeSelected=primePlan.Steps.Contains(PrimeStep.Selected);primePinSelection=primeSelected||primePlan.Steps.Contains(PrimeStep.Twin);
            primeManager=executive.ActiveLevelManager;var loader=primeManager?primeManager.LayoutLoader:null;primeLayout=loader&&loader.ActiveLayout?loader.ActiveLayout.transform:null;primeLevel=primeManager?primeManager.ActiveLevel:null;
            primeTopology=primeNative&&primeManager&&primeManager.CircuitSystem?primeManager.CircuitSystem.TopologyVersion:-1;primeTarget=primePinSelection?Selected():null;
            PrimeClearEvidence();
            if(!PrimeContext(out why)){primeLast=why;return false;}
            StopPending();primeEpoch++;primeStarted=true;primePaused=false;primeAuto=automatic;primeOutcome="running";primeLast="Plan started.";return true;
        }
        bool PrimePerform(PrimeStep step,out string evidence)
        {
            evidence="";
            switch(step){
                case PrimeStep.Selected:case PrimeStep.Survey:{
                    var r=PhoenixCapture(primeManager,primeLayout,step==PrimeStep.Selected?primeTarget:null,false);
                    if(r==null||r.Checked==0||r.Numerical==0){evidence="No supported numerical electrical component evidence.";return false;}
                    evidence=PhoenixReport(r,true);return true;}
                case PrimeStep.Dna:{
                    var r=SpectrumCapture(primeManager,primeLayout,null,true,SpectrumGraphLimit);
                    if(!SpectrumValid(r,true)||r.Samples.Count==0||!r.Samples.Exists(x=>x.Pair)){evidence="No current spectrum graph evidence.";return false;}
                    evidence=SpectrumDNA(r);return true;}
                case PrimeStep.Design:{
                    if(!SparkCreatorDesign.Search(primePlan.Request,out var d,out evidence)||d.Options.Count==0)return false;
                    primeDesign=d;primeModel=null;primeWorlds=null;primeBlueprint=null;primeRank=0;evidence="CREATOR: "+d.Feasible+" feasible nominal designs. Ranked candidates: "+d.Options.Count;return true;}
                case PrimeStep.Verify:{
                    if(primeDesign==null){evidence="Design not available.";return false;}
                    var errors=new StringBuilder();for(int i=0;i<primeDesign.Options.Count;i++){
                        if(SparkCreatorDesign.Verify(primeDesign.Options[i],out var model,out var reason)){primeModel=model;primeRank=i+1;primeWorlds=null;primeBlueprint=null;evidence="Verified candidate rank "+primeRank+" (earlier rejected: "+i+"). "+SparkCreatorDesign.Describe(primeDesign.Options[i])+"\n"+model.Summary;return true;}errors.Append("Rank ").Append(i+1).Append(": ").AppendLine(reason);}
                    evidence="No candidate verified. "+errors;return false;}
                case PrimeStep.Twin:{
                    if(!MatrixCapture(out var w,out evidence))return false;primeModel=w.Model;primeWorlds=null;primeBlueprint=null;primeRank=0;evidence="Supported native network captured as an isolated historical model. "+w.Model.Summary;return true;}
                case PrimeStep.Variants:{
                    if(primeModel==null||!MatrixFirstResistor(primeModel.Command,out int index,out double r)){evidence="No verified resistor model.";return false;}
                    var worlds=new MatrixWorld[3];var b=new StringBuilder("Independent experimental alternatives (not live changes):");double[] factors={.5,1,2};
                    for(int i=0;i<3;i++){if(!MatrixResistance(primeModel.Command,index,r*factors[i],out string cmd)){evidence="Variation exceeds model limits.";return false;}if(!MatrixMake(cmd,"PRIME alternative "+(i+1),out worlds[i],out evidence))return false;if(!MatrixComparable(primeModel,worlds[i].Model)){evidence="Incompatible model axis.";return false;}b.Append("\nWorld ").Append(i+1).Append(": ").Append(worlds[i].Model.Summary);}
                    primeWorlds=worlds;evidence=b.ToString();return true;}
                case PrimeStep.Blueprint:{
                    if(primeModel==null||!GeneratorParseBranches(primeModel.Command,out var parts)){evidence="No compatible verified blueprint.";return false;}
                    primeBlueprint=parts;evidence="Validated "+parts.Length+" experimental branches. Explicit reconstruct/export required; no physical assembly approved.";return true;}
                default:evidence="Unknown typed operation.";return false;
            }
        }
        void PrimeLoad(){if(primeMemory!=null)return;primeMemory=new PrimeMemory();try{string raw=PlayerPrefs.GetString(PrimeKey,"");if(raw.Length>12000)throw new InvalidOperationException();if(raw.Length>0){var m=JsonUtility.FromJson<PrimeMemory>(raw);if(m==null||m.entries==null||m.entries.Count>PrimeHistoryLimit)throw new InvalidOperationException();foreach(var e in m.entries)if(e==null||e.profile==null||e.profile.Length>24||e.outcome==null||e.outcome.Length>24||e.completed<0||e.total<e.completed||e.total>PrimeLimit)throw new InvalidOperationException();primeMemory=m;}primeStorage="Local history loaded.";}catch(Exception){primeStorage="Stored history invalid/unavailable; using session history.";}}
#if UNITY_EDITOR
        internal bool KeepPrimeExperienceInSession { get; set; }
#endif
        void PrimeRemember(string result)
        {
            PrimeLoad();
            if (primeMemory.entries.Count >= PrimeHistoryLimit) primeMemory.entries.RemoveAt(0);
            primeMemory.entries.Add(new PrimeEntry{profile=primePlan.Goal,outcome=result,completed=primeIndex,total=primePlan.Steps.Count});
#if UNITY_EDITOR
            if (KeepPrimeExperienceInSession) { primeStorage = "Isolated session history."; return; }
#endif
            try { PlayerPrefs.SetString(PrimeKey,JsonUtility.ToJson(primeMemory)); PlayerPrefs.Save(); primeStorage="Local summary saved."; }
            catch (Exception) { primeStorage="Storage unavailable; session history only."; }
        }
        void PrimeFinish(string result,string text){primeOutcome=result;primeEpoch++;primeStarted=false;primePaused=false;primeRoutine=null;primeLast=text;PrimeRemember(result);Trace("PRIME "+result+": "+primeIndex+"/"+primePlan.Steps.Count);}
        bool PrimeAdvance(){if(!PrimeContext(out string why)){PrimeFinish("blocked",why);return false;}
            var step=primePlan.Steps[primeIndex];
            bool readsNative=PrimeNativeStep(step);
            int solve=readsNative?PhoenixRevision(primeManager):-1;
            if(readsNative&&solve<0){primeLast="Waiting for a fresh native electrical solve.";return true;}
            string evidence;bool ok;try{ok=PrimePerform(step,out evidence);}catch(Exception e){ok=false;evidence="Step exception: "+e.GetType().Name+": "+e.Message;}
            if(!ok){PrimeFinish("failed",step+": "+evidence);return false;}
            if(!PrimeContext(out why)){PrimeFinish("blocked",why);return false;}
            if(readsNative&&PhoenixRevision(primeManager)!=solve){primeLast="Native evidence changed during capture; awaiting a fresh solve.";return true;}
            primeEvidence.Add(step+(readsNative?" (native solve "+solve+")":"")+": "+evidence);primeIndex++;primeLast="Verified task evidence "+primeIndex+"/"+primePlan.Steps.Count;
            if(primeIndex==primePlan.Steps.Count){PrimeFinish("completed","All typed plan steps completed. No native physical action or mission completion certified.");return false;}return true;}
        IEnumerator PrimeRun(int epoch){yield return null;float deadline=Time.unscaledTime+(primeAuto?120f:300f),next=Time.unscaledTime+.35f;while(PrimeBusy&&primeEpoch==epoch){if(Time.unscaledTime>=deadline){PrimeFinish("timeout","Plan timed out.");yield break;}if(!PrimeContext(out string why)){PrimeFinish("blocked",why);yield break;}if(primeAuto&&!primePaused&&Time.unscaledTime>=next){if(!PrimeAdvance())yield break;next=Time.unscaledTime+.35f;}yield return null;}}
        void PrimeStop(string why){primeNativeReview=null;if(!PrimeBusy)return;if(primeRoutine!=null)StopCoroutine(primeRoutine);PrimeFinish("cancelled",why);}
        void PrimeReset(){primeNativeReview=null;primeNativeRun=null;primeNativeLast="No native PRIME workflow in this context.";PrimeStop("Context reset; unfinished plan stopped.");primePlan=new PrimePlan();PrimeClearEvidence();primeManager=null;primeLayout=null;primeLevel=null;primeTarget=null;primeLast="Context reset; local summary history retained.";}
        string PrimeReport(bool details){var b=new StringBuilder("PRIME "+primePlan.Goal.ToUpperInvariant()+" | "+primeIndex+"/"+primePlan.Steps.Count+" | "+primeLast);for(int i=0;i<primePlan.Steps.Count;i++)b.Append("\n").Append(i+1).Append(i<primeIndex?" [DONE] ":" [PENDING] ").Append(primePlan.Steps[i]);if(details){foreach(var e in primeEvidence)b.Append("\n").Append(e);b.Append("\nDesign rank: ").Append(primeRank).Append(" | Worlds: ").Append(primeWorlds==null?0:primeWorlds.Length).Append(" | Blueprint branches: ").Append(primeBlueprint==null?0:primeBlueprint.Length);}return b.ToString();}
        string PrimeHistory(){PrimeLoad();var b=new StringBuilder(primeStorage+" Historical outcomes only; not current permission or proof.");foreach(var e in primeMemory.entries)b.Append("\n").Append(e.profile).Append(" | ").Append(e.outcome).Append(" ").Append(e.completed).Append('/').Append(e.total);return b.ToString();}
        string PrimeExecute(string c){if(PrimeNativeCommand(c))return PrimeNativeExecute(c);string block=PrimeBlocker(c);if(block.Length>0)return block;
            if(c is "prime" or "prime plan")return PrimeReport(false)+"\nGoal <diagnose|experiment|demonstrate|design lowpass 1000>; add <selected|survey|dna|design|verify|twin|variants|blueprint>; remove; start/next or run; pause/resume; report/history; export/reconstruct; cancel/clear.";
            if(c=="prime status")return PrimeReport(false);if(c=="prime report")return PrimeReport(true);if(c=="prime history")return PrimeHistory();if(c=="prime self test")return PrimeSelfTest();
            if(c=="prime cancel"){PrimeStop("Cancelled; no native activity requested.");return primeLast;}
            if(c=="prime forget"){PrimeLoad();primeMemory.entries.Clear();try{PlayerPrefs.DeleteKey(PrimeKey);PlayerPrefs.Save();return "PRIME local history cleared.";}catch(Exception){return "Session history cleared; local deletion unverified.";}}
            if(c=="prime clear"){PrimeReset();return primeLast;}
            if(c.StartsWith("prime goal ",StringComparison.Ordinal)){if(!PrimeGoal(c.Substring(11),Selected(),out var p,out var why))return why;primePlan=p;PrimeClearEvidence();primeLast="Goal mapped; review then start/run.";return PrimeReport(false);}
            if(c=="prime goal")return "Use prime goal diagnose, prime goal experiment, or prime goal design lowpass 1000.";
            if(c.StartsWith("prime add ",StringComparison.Ordinal)){if(!PrimeStepParse(c.Substring(10).Trim(),out var step))return "Unknown typed step; use prime plan.";var trial=new List<PrimeStep>(primePlan.Steps){step};if(!PrimeValidate(trial,false,out string why))return why;primePlan.Steps.Add(step);primePlan.Goal="custom";PrimeClearEvidence();primeLast="Plan edited.";return PrimeReport(false);}
            if(c=="prime add")return "Use prime add selected/survey/dna/design/verify/twin/variants/blueprint.";
            if(c=="prime remove"){if(primePlan.Steps.Count==0)return "No steps.";primePlan.Steps.RemoveAt(primePlan.Steps.Count-1);primePlan.Goal="custom";PrimeClearEvidence();return PrimeReport(false);}
            if(c is "prime start" or "prime run" or "prime next"){
                if(PrimeBusy){if(c!="prime next"||primeAuto||primePaused)return "Manual next requires an unpaused manual plan.";PrimeAdvance();return PrimeReport(false);}
                if(c=="prime next")return "Start the plan first.";if(!PrimeBegin(c=="prime run",out string why))return why;primeRoutine=StartCoroutine(PrimeRun(primeEpoch));return PrimeReport(false);}
            if(c=="prime pause"||c=="prime resume"){if(!PrimeBusy)return "No active plan.";primePaused=c=="prime pause";return PrimeRibbon;}
            if(c is "prime export" or "prime reconstruct"){
                if(primeModel==null||primeIndex!=primePlan.Steps.Count)return "Complete a verified model plan first.";if(!PrimeContext(out string why))return why;
                if(c=="prime export"){if(!SparkTranscendenceModels.TrySolve(primeModel.Command,out var model,out why))return why;transLast=model;return "Verified model copied to TRANS; ARCHITECT / Use last TRANS. No live changes.";}
                if(primeBlueprint==null)return "Blueprint step required.";if(!GeneratorImport(primeModel.Command,"PRIME verified blueprint",out why))return why;return "Blueprint transferred. Use generator manifest or generator auto explicitly.";}
            if(c=="prime recommend"){
                bool live=ObservationContext(out var manager,out _)&&PhoenixRevision(manager)>=0;string profile=live?(Selected()?"selected":"survey"):"design";PrimeLoad();int total=0,success=0;foreach(var entry in primeMemory.entries)if(entry.profile==profile){total++;if(entry.outcome=="completed")success++;}
                string goal=profile=="selected"?"diagnose selected":profile=="survey"?"diagnose circuit":"demonstrate";
                return "Suggested goal: "+goal+". Historical completed plans for this profile: "+success+"/"+total+". "+(total>0&&success<total?"Review prior failures before using automatic mode. ":"")+"History is advisory only. Use FORGE plan or WARP preview for separately authorized native actions.";}
            return "Unknown PRIME command. Use prime plan.";
        }
        static string PrimeSelfTest(){int n=0,ok=0;void T(bool b){n++;if(b)ok++;}T(PrimeGoal("diagnose",true,out var a,out _)&&a.Steps[0]==PrimeStep.Selected);T(PrimeGoal("diagnose",false,out a,out _)&&a.Steps.Count==2);T(PrimeGoal("diagnose circuit",true,out a,out _)&&a.Steps[0]==PrimeStep.Survey);T(PrimeGoal("design lowpass 1000",false,out a,out _)&&PrimeValidate(a.Steps,true,out _));T(PrimeGoal("experiment",false,out a,out _)&&PrimeValidate(a.Steps,true,out _));T(!PrimeGoal("delete checkpoints",false,out _,out _));T(!PrimeValidate(new[]{PrimeStep.Verify},true,out _));T(!PrimeValidate(new[]{PrimeStep.Blueprint},true,out _));T(!PrimeValidate(new[]{PrimeStep.Design,PrimeStep.Variants},true,out _));T(PrimeValidate(new[]{PrimeStep.Twin,PrimeStep.Variants},true,out _));T(!PrimeValidate(new PrimeStep[9],true,out _));T(!PrimeValidate(new PrimeStep[0],true,out _));return $"PRIME planner self-test {ok}/{n} {(ok==n?"PASS":"FAIL")} (routing/dependencies only).";}
        internal static bool PrimeAsk(SparkProExecutive source,string q,out string response){response=null;if(!source||string.IsNullOrEmpty(q))return false;if(q.StartsWith("spark ",StringComparison.Ordinal))q=q.Substring(6);
            if(q=="ability prime"||q.StartsWith("ability prime ",StringComparison.Ordinal)){response=Ensure(source).PrimeExecute(q.Substring(8));return true;}
            var d=source.GetComponent<SparkSuperAbilityDirector>();if(!d||!d.PrimeBusy)return false;
            if(q is "stop" or "emergency stop" or "return to idle"){d.PrimeStop("Interrupted by native stop.");return false;}
            if(q=="ability cancel"){d.PrimeStop("PRIME cancelled.");response=d.primeLast;return true;}if(q=="ability status"){response=d.PrimeReport(false);return true;}
            if(q.StartsWith("ability ",StringComparison.Ordinal)){response="Finish or cancel the PRIME plan first.";return true;}return false;}
    }
}
