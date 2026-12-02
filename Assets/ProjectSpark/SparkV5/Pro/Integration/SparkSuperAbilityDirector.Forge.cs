using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using ProjectSpark.Gameplay;
using ProjectSpark.AI;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.Circuit;
using ProjectSpark.Electrical;

namespace ProjectSpark.SparkV5.Pro
{
    // FORGE never drives a transform, creates a wire, selects a stock item or switches power.
    // The native reviewed construction hub remains the sole physical executor.
    public sealed partial class SparkSuperAbilityDirector
    {
        const int ForgeHistoryLimit=16;
        const float ForgeTimeout=900f;
        const float ForgeSettleTimeout=15f;
        sealed class ForgeReview
        {
            public LevelGamePlayManager Manager;
            public SparkLevelDefinition Level;
            public Transform Layout;
            public SparkNativeWiringPlan Plan;
            public string Revision, Pending;
            public bool Suggested, Automatic;
            public int Topology, ModeAck, Operation;
            public SparkEngineeringControlHub.OperatingMode Mode;
        }
        ForgeReview forgeReview,forgeRun;
        Coroutine forgeWatch;
        int forgeOperation;
        readonly Queue<string> forgeHistory=new Queue<string>(ForgeHistoryLimit);
        string forgeLast="No FORGE operation in this context.";
        bool ForgeWatching=>forgeWatch!=null;
        bool ForgeOwns=>forgeRun!=null&&hub&&hub.WiringOperationRevision==forgeOperation;
        public string ForgeRibbon=>executive&&!executive.ExamMode&&ForgeWatching&&ForgeOwns
            ? $"FORGE {hub.Phase} {hub.CompletedSteps}/{hub.TotalSteps}" : "FORGE IDLE";
        static bool ForgeCommand(string c)=>c!=null&&c.StartsWith("forge ",StringComparison.Ordinal);
        static bool ForgeKnown(string c)=>c is "forge plan" or "forge inventory" or "forge tools" or "forge inspect" or "forge manual" or "forge assisted" or "forge auto mode" or "forge suggest" or "forge approve" or "forge auto" or "forge pause" or "forge resume" or "forge cancel" or "forge status" or "forge history" or "forge verify" or "forge clear" or "forge recover" or "forge repair preview" or "forge self test";
        static bool ForgeRead(string c)=>c is "forge status" or "forge history" or "forge verify" or "forge recover" or "forge tools" or "forge self test";
        void ForgeRecord(string s){forgeLast=s;if(forgeHistory.Count>=ForgeHistoryLimit)forgeHistory.Dequeue();forgeHistory.Enqueue($"{Time.unscaledTime:F1}s | {s}");}
        bool ForgeContext(ForgeReview r)=>r!=null&&ObservationContext(out var m,out var root)&&r.Manager==m&&r.Level==m.ActiveLevel&&r.Layout==root&&root.gameObject.activeInHierarchy;
        static bool ForgeMatch(int savedTopology,int currentTopology,int savedAck,int currentAck,int savedOperation,int currentOperation,string savedRevision,string currentRevision)=>savedTopology==currentTopology&&savedAck==currentAck&&savedOperation==currentOperation&&string.Equals(savedRevision,currentRevision,StringComparison.Ordinal);
        string ForgePreflight()
        {
            if(!Allowed||!MotionBodySafe||MotionBusy||FusionBusy||OverlordActive||FieldBusy||WarpActive||PrimeBusy||AbsoluteBusy||effect!=null||pending!=null||queueRunner!=null||jobs.Count>0||ownsArm)return "Native safety or another operation owns Spark.";
            if(!hub||!hub.isActiveAndEnabled||!arms||!arms.IsBound||!arms.HasNativeCollisionConfiguration||!arms.AreOriginalArmsResting|| (flight&&(flight.IsFlying||flight.IsMoving)))return "Requires idle native construction hub, grounded body and collision-configured original hands at rest.";
            if(!ObservationContext(out var m,out var root)||!root.gameObject.activeInHierarchy||m.IsFailed)return "Requires an active non-failed authored level.";
            return "";
        }
        string ForgeBlocker(string c)
        {
            if(!ForgeKnown(c))return "Unknown FORGE command.";
            if(!executive||!isActiveAndEnabled)return "FORGE unavailable.";
            if(c=="forge cancel")return ForgeWatching&&ForgeOwns?"":"No FORGE-owned operation to cancel.";
            if(executive.ExamMode)return "FORGE restricted during independent assessment.";
            if(ForgeRead(c))return "";
            if(c is "forge pause" or "forge resume")return ForgeWatching&&ForgeOwns&&hub.IsExecuting?"":"No active FORGE-owned native operation.";
            if(ForgeWatching)return "Finish or cancel the current FORGE operation.";
            if(c=="forge clear")return "";
            return ForgePreflight();
        }
        bool ForgeCapture(out ForgeReview r,out string why)
        {
            r=null;why=ForgePreflight();if(why.Length!=0)return false;
            if(!ObservationContext(out var m,out var root)){why="Active layout unavailable.";return false;}
            var p=hub.GetNexusConstructionPlan(out why);
            if(!p||!p.IsApproved||!p.HasRevisionReview){why="No revision-reviewed native plan: "+why;return false;}
            r=new ForgeReview{Manager=m,Level=m.ActiveLevel,Layout=root,Plan=p,Revision=p.ReviewedRevision,Pending=hub.PendingStep,Topology=m.CircuitSystem.TopologyVersion,ModeAck=hub.ModeAcknowledgement,Operation=hub.WiringOperationRevision,Mode=hub.Mode};why="";return true;
        }
        bool ForgeStillReviewed(ForgeReview r,out string why)
        {
            if(r==null){why="Preview the reviewed native plan first.";return false;}
            if(!ForgeCapture(out var now,out why))return false;
            if(!ForgeContext(r)||r.Plan!=now.Plan||r.Mode!=now.Mode||!ForgeMatch(r.Topology,now.Topology,r.ModeAck,now.ModeAck,r.Operation,now.Operation,r.Revision,now.Revision)||!string.Equals(r.Pending,now.Pending,StringComparison.Ordinal))
            {why="Review invalidated by layout, topology, plan, mode, operation or pending step change. Preview again.";return false;}
            return true;
        }
        string ForgeRequirements(ForgeReview r)
        {
            var p=r.Plan;var b=new StringBuilder();b.Append($"Level {p.LevelNumber} | reviewed wires {p.Wires.Count} | reviewer {p.Reviewer} | reference {p.SchematicReference}.");
            if(p.Replacement!=null){var s=p.Replacement;b.Append($" Reviewed stock: {s.resistanceOhms} ohm resistor to {s.slotId}; supply {s.supplyId}; switch {s.switchId}.");}
            if(p.WorkstationProcedure&&(p.LevelNumber==21||p.LevelNumber==25))foreach(var s in SparkWorkstationConstruction.Parts(p.LevelNumber))b.Append($" Stock requirement: {s.Kind} → {s.SlotId} ({s.InputId}, {s.OutputId}).");
            if(p.NativeBoardProcedure!=SparkNativeWiringPlan.BoardProcedure.None)b.Append(" Board procedure: "+p.NativeBoardProcedure+".");
            if(p.KelvinProcedure)b.Append(" Reviewed Kelvin procedure.");
            if(p.RegistrationControls.Count>0)b.Append(" Reviewed panel controls: "+p.RegistrationControls.Count+".");
            b.Append(" Requirements only; actual shelf availability, terminal checks, tool ownership and power isolation are validated by the native executor.");return b.ToString();
        }
        string ForgeVerification()
        {
            if(!ForgeOwns)return forgeLast+" | No current owned native revision to verify.";
            if(!ForgeContext(forgeRun))return "Historical operation; active context changed. No current completion claimed.";
            bool count=hub.TotalSteps>0&&hub.CompletedSteps==hub.TotalSteps;
            bool rest=ForgeNativeSettled();
            bool completed=hub.Phase==SparkEngineeringControlHub.ExecutionPhase.Completed&&!hub.IsExecuting&&count&&rest;
            if(completed&&executive&&!executive.ExamMode&&forgeRun.Automatic&&forgeRun.Plan&&
                forgeRun.Plan.LevelNumber==21&&!forgeRun.Manager.HasCurrentElectricalEvaluation)
                hub.RefreshCompletedWorkstationReadback(forgeRun.Plan,forgeRun.Manager);
            if(!ForgeOwns||!ForgeContext(forgeRun)||hub.Phase!=SparkEngineeringControlHub.ExecutionPhase.Completed&&completed)
                return "Native context changed during evidence readback; no completion claimed.";
            bool current=forgeRun.Manager.HasCurrentElectricalEvaluation;
            string verdict=completed?"Native reviewed actions completed; original arms at rest.":"Completion not certified: native phase/count/rest/ownership not all satisfied.";
            string objective=current?$"{forgeRun.Manager.SatisfiedTargetCount}/{forgeRun.Level.TargetCount} objectives satisfied.":"awaiting current evaluation.";
            return verdict+" "+hub.ConstructionStatus()+" | Official evaluator: "+objective+
                (completed&&forgeRun.Automatic&&current&&forgeRun.Manager.IsCompleted&&forgeRun.Manager.SatisfiedTargetCount==forgeRun.Level.TargetCount?" | Official mission complete.":" | No additional mission completion claimed.");
        }
        bool ForgeNativeSettled()=>arms&&arms.IsBound&&arms.AreOriginalArmsResting&&!arms.IsActive&&!NativeBusy&&(!flight||(!flight.IsFlying&&!flight.IsMoving));
        void ForgeStopWatch(){if(forgeWatch!=null){StopCoroutine(forgeWatch);forgeWatch=null;}}
        void ForgeCancelOwned(string why)
        {
            ForgeStopWatch();forgeReview=null;
            if(ForgeOwns&&hub.IsExecuting){string native=hub.CancelAutomation();ForgeRecord(why+" | "+native+" | physical rest not yet certified.");}
        }
        void ForgeReset(){ForgeCancelOwned("Context reset; native cancellation requested.");forgeRun=null;forgeReview=null;forgeHistory.Clear();forgeLast="No FORGE operation in this context.";}
        IEnumerator ForgeMonitor()
        {
            yield return null;float start=Time.unscaledTime;
            while(ForgeOwns&&hub.IsExecuting)
            {
                if(!ForgeContext(forgeRun)||!executive||executive.ExamMode||!isActiveAndEnabled||Time.unscaledTime-start>ForgeTimeout)
                {string native=hub.CancelAutomation();forgeWatch=null;ForgeRecord("FORGE interrupted by invalid context or timeout. "+native);yield break;}
                yield return new WaitForSecondsRealtime(.25f);
            }
            // Native hub completion and physical withdrawal/evaluator publication can occur on different frames.
            // Never drive the hands, force an evaluation, or cancel a replacement owner during this observation.
            float settleStart=Time.unscaledTime;
            while(ForgeOwns&&ForgeContext(forgeRun)&&!hub.IsExecuting&&executive&&!executive.ExamMode&&
                (!ForgeNativeSettled()||(hub.Phase==SparkEngineeringControlHub.ExecutionPhase.Completed&&!forgeRun.Manager.HasCurrentElectricalEvaluation))&&
                Time.unscaledTime-settleStart<ForgeSettleTimeout)
                yield return new WaitForSecondsRealtime(.25f);
            forgeWatch=null;ForgeRecord(ForgeOwns?ForgeVerification():"Native operation revision changed; FORGE detached without cancelling the new owner.");
        }
        string ForgeLaunch(bool auto)
        {
            var review=forgeReview;
            if(!ForgeStillReviewed(review,out var why)){forgeReview=null;return why;}
            if(auto&&review.Mode!=SparkEngineeringControlHub.OperatingMode.Auto)return "Select FORGE Auto mode and preview again.";
            if(!auto&&(!review.Suggested||review.Mode!=SparkEngineeringControlHub.OperatingMode.Assisted||review.Pending=="None"||string.IsNullOrEmpty(review.Pending)))return "Request a FORGE Assisted suggestion first.";
            int before=hub.WiringOperationRevision;
            forgeReview=null;forgeRun=null;string response=auto?hub.DrawCurrentLevel():hub.ApproveSuggested();
            if(hub.WiringOperationRevision==before||!hub.IsExecuting){ForgeRecord("Native execution not observed as active: "+response);return forgeLast;}
            review.Automatic=auto;forgeRun=review;forgeOperation=hub.WiringOperationRevision;ForgeRecord("Native reviewed operation dispatched; completion pending. "+response);forgeWatch=StartCoroutine(ForgeMonitor());return forgeLast;
        }
        string ForgeExecute(string c)
        {
            string blocked=ForgeBlocker(c);if(blocked.Length!=0)return blocked;
            switch(c)
            {
                case "forge status":return forgeLast+" | "+(ForgeOwns?ForgeVerification():(hub?hub.Status():"Hub unavailable."));
                case "forge history":return forgeHistory.Count==0?"No FORGE history.":string.Join("\n",forgeHistory.ToArray());
                case "forge verify":return ForgeVerification();
                case "forge recover":return (ForgeNativeSettled()?"Original arms report rest.":"Original arm rest not verified; keep collision protection enabled and use the native recovery controls.")+" "+(hub?hub.ConstructionStatus():"Hub unavailable.");
                case "forge tools":return "Native reviewed Wire Tool, shelf performer, registration and board procedures only; no arbitrary tool grabbing, independent powered left grip or simultaneous carrying introduced.";
                case "forge self test":return ForgeSelfTest();
                case "forge cancel":ForgeCancelOwned("Player requested FORGE cancellation.");return forgeLast;
                case "forge pause":return hub.Pause();
                case "forge resume":return hub.Resume();
                case "forge clear":forgeReview=null;forgeRun=null;forgeHistory.Clear();forgeLast="FORGE history cleared; native state unchanged.";return forgeLast;
                case "forge manual":case "forge assisted":case "forge auto mode":
                    forgeReview=null;return hub.SelectMode(c=="forge manual"?SparkEngineeringControlHub.OperatingMode.Manual:c=="forge assisted"?SparkEngineeringControlHub.OperatingMode.Assisted:SparkEngineeringControlHub.OperatingMode.Auto);
                case "forge approve":return ForgeLaunch(false);
                case "forge auto":return ForgeLaunch(true);
            }
            if(!ForgeCapture(out var r,out var reason)){forgeReview=null;return reason;}
            if(c=="forge suggest")
            {
                if(r.Mode!=SparkEngineeringControlHub.OperatingMode.Assisted)return "Select FORGE Assisted mode first.";
                if(r.Pending!="None"&&(forgeReview==null||!forgeReview.Suggested||forgeReview.Pending!=r.Pending))return "A native suggestion already exists. Resolve it through the native hub first.";
                string suggestion=hub.DrawCurrentLevel();forgeReview=null;
                if(ForgeCapture(out var suggested,out _)&&suggested.Pending!="None"&&!string.IsNullOrEmpty(suggested.Pending)){suggested.Suggested=true;forgeReview=suggested;return suggestion+" | Use forge approve after checking the reviewed step.";}
                return suggestion;
            }
            if(c=="forge plan"){forgeReview=r;return ForgeRequirements(r)+" "+hub.ExplainConstruction()+" | In Auto mode, explicitly run forge auto after review. In Assisted mode, use forge suggest.";}
            if(c=="forge inventory")return ForgeRequirements(r);
            if(c=="forge repair preview")return "Reviewed replacement/assembly requirements only; no fault repair inferred. "+ForgeRequirements(r);
            if(c=="forge inspect")return hub.ExplainConstruction();
            return "Unknown FORGE command.";
        }
        static string ForgeSelfTest()
        {
            int pass=0,total=0;void T(bool b){total++;if(b)pass++;}
            T(ForgeKnown("forge approve"));T(!ForgeKnown("forge grip anything"));T(ForgeCommand("forge auto"));T(!ForgeCommand("field auto"));
            T(ForgeMatch(1,1,2,2,3,3,"r","r"));T(!ForgeMatch(1,2,2,2,3,3,"r","r"));T(!ForgeMatch(1,1,2,3,3,3,"r","r"));T(!ForgeMatch(1,1,2,2,3,4,"r","r"));T(!ForgeMatch(1,1,2,2,3,3,"r","s"));T(ForgeHistoryLimit==16);
            return $"FORGE self-test {pass}/{total} {(pass==total?"PASS":"FAIL")} (routing and review identity only; no physical execution).";
        }
        internal static bool ForgeAsk(SparkProExecutive source,string q,out string response)
        {
            response=null;if(!source||string.IsNullOrEmpty(q))return false;
            if(q.StartsWith("spark ",StringComparison.Ordinal))q=q.Substring(6);
            if(!q.StartsWith("ability forge ",StringComparison.Ordinal))return false;
            response=Ensure(source).ForgeExecute(q.Substring(8));return true;
        }
    }
}
