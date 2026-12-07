using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ProjectSpark.AdaptiveBody;
using ProjectSpark.FinalCharacter;
using Side = ProjectSpark.SparkV5.Pro.SparkTelescopicArms.ManipulatorSide;

namespace ProjectSpark.SparkV5.Pro
{
    // V14: original-hand pose inspection, never a replacement rig or a physics grab.
    public sealed partial class SparkSuperAbilityDirector
    {
        Coroutine motionRoutine;
        bool motionRight, motionLeft, motionRecovery;
        string motionLast = "No completed motion inspection.";
        readonly Queue<string> motionLog = new Queue<string>(12);
        SparkAdaptiveBodyOrchestrator motionBody;
        bool motionBodyResolved;
        // Read-only presentation hint; no ownership or approval logic changes.
        internal bool HasInspectionMotion => motionRoutine != null || motionRecovery;
        SparkFinalRig motionFinalRig;
        bool MotionRested => arms && arms.AreOriginalArmsResting && (!motionFinalRig || motionFinalRig.InspectionPresentationResting);
        bool MotionBusy { get { if(motionRecovery && (!arms || MotionRested || NativeBusy))motionRecovery=false; return motionRoutine != null || motionRecovery; } }
        bool MotionBodySafe { get { if(!motionBodyResolved){motionBody=GetComponent<SparkAdaptiveBodyOrchestrator>();motionBodyResolved=true;} return !motionBody || !motionBody.SupervisesMotion || (!motionBody.EmergencyLatched && !motionBody.WaitingForRecovery); } }
        static bool MotionCommand(string c) => c.StartsWith("motion ", StringComparison.Ordinal);
        static bool MotionRead(string c) => c == "motion status" || c == "motion history";
        bool MotionSafe => Allowed && MotionBodySafe && isActiveAndEnabled && arms && arms.IsBound &&
            arms.HasNativeCollisionConfiguration && (!flight || (!flight.IsFlying && !flight.IsMoving));

        string MotionBlocker(string c)
        {
            if (c == "motion cancel") return "";
            if (!executive || executive.ExamMode || !isActiveAndEnabled) return "Motion restricted or unavailable.";
            if (MotionRead(c)) return "";
            if (MotionBusy) return "Motion sequence or original-hand retraction active.";
            if (!Allowed || !MotionBodySafe || effect != null || pending != null || queueRunner != null || jobs.Count > 0 || ownsArm)
                return "Finish the current OMEGA/native operation first.";
            if (c == "motion assembly preview" || c == "motion assembly start")
                return hub && (!arms || arms.AreOriginalArmsResting) && (!flight || (!flight.IsFlying && !flight.IsMoving)) ? "" : "Reviewed construction hub or resting body unavailable.";
            if (!MotionSafe || !arms.AreOriginalArmsResting) return "Requires bound, collision-configured, resting original hands and a grounded idle body.";
            if (!Selected())
            {
                var controller = executive.ActiveSelectionController;
                var raw = controller ? controller.SelectedObject : null;
                var manager = executive.ActiveLevelManager;
                var loader = manager ? manager.LayoutLoader : null;
                var layout = loader ? loader.ActiveLayout : null;
                if (!controller) return "Selection controller unavailable for the active workbench.";
                if (!layout) return "No active level layout. Load a campaign level first.";
                if (!raw) return "No selected object. Select a component on the active circuit board, then retry.";
                if (!raw.gameObject.activeInHierarchy) return "The selected object is inactive. Select a live component.";
                return "Selected '" + raw.name + "' is not inside active layout '" + layout.name + "'. Select a component on that workbench.";
            }
            if (c == "motion plan" || c == "motion right" || c == "motion left" || c == "motion auto" || c == "motion dual") return "";
            return "Unknown motion command.";
        }

        string MotionExecute(string c)
        {
            string blocked = MotionBlocker(c);
            if (blocked.Length != 0) return blocked;
            if (c == "motion cancel") { MotionAbort("Cancelled by player"); return motionLast; }
            if (c == "motion status") return motionLast + " | " + (MotionBusy ? "ACTIVE/RECOVERY" : "IDLE") + " | " + (arms ? arms.Status : "No original rig");
            if (c == "motion history") return motionLog.Count == 0 ? "No motion events in this context." : string.Join("\n", motionLog.ToArray());
            // Delegate to the existing reviewed construction path; never choose its mode or bypass approval.
            if (c == "motion assembly preview") return hub.ExplainConstruction();
            if (c == "motion assembly start") return hub.DrawCurrentLevel();
            Transform t = Selected();
            if (GetComponent<SparkNativeWireDirector>() is { } director)
                arms.BindRetractionTable(director.Workbench);
            bool right = arms.TryGetInspectionPoint(t, Side.Right, out _);
            bool left = arms.TryGetInspectionPoint(t, Side.Left, out _);
            string plan = "Original-hand reach screening (not a collision-route guarantee): " + t.name +
                " | Right " + (right ? "candidate" : "unavailable") + " | Left " + (left ? "candidate" : "unavailable");
            if (c == "motion plan") return plan;
            Side[] sides;
            if (c == "motion right" && right) sides = new[]{Side.Right};
            else if (c == "motion left" && left) sides = new[]{Side.Left};
            else if (c == "motion dual" && right && left) sides = new[]{Side.Right, Side.Left};
            else if (c == "motion auto" && (right || left)) sides = right && left ? new[]{Side.Right, Side.Left} : new[]{right ? Side.Right : Side.Left};
            else return "No eligible requested hand(s). " + plan;
            StopPending(); motionRecovery = false; motionRight = motionLeft = false;
            activeMode = c; activeTarget = t; stage = "MOTION PLAN"; progress = 0;
            motionLast = "Motion started: " + c + " | " + t.name;
            motionRoutine = StartCoroutine(MotionSequence(t, t.position, sides, c == "motion auto"));
            return motionLast + ". Stand-off inspection and retraction are pending.";
        }

        bool MotionContext(Transform t, Vector3 origin)
        {
            return MotionSafe && t && Selected() == t && (t.position-origin).sqrMagnitude <= .000025f;
        }
        void MotionRecord(string line)
        {
            motionLast = line;
            if (motionLog.Count >= 12) motionLog.Dequeue();
            motionLog.Enqueue(line);
        }
        void MotionRetract(Side side)
        {
            if (side == Side.Right && motionRight) arms.RetractRight();
            if (side == Side.Left && motionLeft) arms.RetractLeft();
        }
        IEnumerator MotionSequence(Transform t, Vector3 origin, Side[] sides, bool firstSuccess)
        {
            // Yield once so the owning coroutine handle is assigned before any completion.
            yield return null;
            motionFinalRig=GetComponent<SparkFinalRig>();
            bool refined=motionFinalRig && motionFinalRig.inspectionContinuityV51;
            int verified = 0; string detail = "";
            for (int i=0; i<sides.Length; i++)
            {
                Side side = sides[i];
                if (!MotionContext(t,origin) || !MotionRested)
                { MotionFinish(false, "Context, safety or resting pose changed."); yield break; }
                float pitch=0f;
                if(refined && (!motionFinalRig || !motionFinalRig.CanRefineInspection(side==Side.Left,out pitch)))
                { MotionFinish(false,"V5.1 inspection requires a calibrated, clear, resting visual chain."); yield break; }
                stage = "REACH " + side; progress = (float)i/sides.Length;
                if (!arms.TryReachInspection(t, side, out var poseTarget,refined,pitch))
                { detail += side + " request rejected; "; if (firstSuccess) continue; MotionFinish(false, detail); yield break; }
                if(refined)motionFinalRig.BeginInspectionEvidence(side==Side.Left);
                if (side == Side.Right) motionRight = true; else motionLeft = true;
                float phaseTimeout=refined?Mathf.Clamp(arms.MaximumReach/.45f+6f,10f,30f):Mathf.Clamp(arms.ReachTimeoutSeconds,2f,30f);
                float deadline = Time.realtimeSinceStartup + phaseTimeout;
                float tolerance = Mathf.Clamp(arms.ContactTolerance,.0001f,.02f);
                float stableSince = -1, gap = float.PositiveInfinity;
                bool confirmed = false;
                bool stalled = false;
                while (MotionContext(t,origin) && Time.realtimeSinceStartup < deadline)
                {
                    if (!arms.OwnsPose(side) || !arms.IsActive) break;
                    if(refined && motionFinalRig && motionFinalRig.InspectionStalledV6(side==Side.Left))
                    {stalled=true;detail+=side+" predictive presentation stalled; safe withdrawal requested; ";break;}
                    if (arms.TryGetGripPosition(side,out var point)) gap=Vector3.Distance(point,poseTarget);
                    else gap=float.PositiveInfinity;
                    bool pose = side == Side.Right ? arms.RightContactConfirmed : arms.LeftContactConfirmed;
                    if (pose && gap<=tolerance && (!refined || motionFinalRig && motionFinalRig.InspectionPoseReady(side==Side.Left,tolerance)))
                    {
                        if (stableSince<0) stableSince=Time.realtimeSinceStartup;
                        stage="VERIFY " + side; progress=(i+.55f)/sides.Length;
                        if(Time.realtimeSinceStartup-stableSince>=.25f){confirmed=true;break;}
                    }
                    else stableSince=-1;
                    yield return null;
                }
                if (!MotionContext(t,origin)) { MotionFinish(false,"Context or safety changed during reach."); yield break; }
                stage="RETRACT " + side; progress=(i+.8f)/sides.Length;
                MotionRetract(side);
                deadline=Time.realtimeSinceStartup+phaseTimeout;
                while (MotionContext(t,origin) && !MotionRested && Time.realtimeSinceStartup<deadline) yield return null;
                if (!MotionContext(t,origin) || !MotionRested ||
                    refined && (!motionFinalRig || !motionFinalRig.InspectionRestVerified(side==Side.Left)))
                { MotionFinish(false,"Original-hand rest not verified; recovery required."); yield break; }
                motionRight=motionLeft=false;
                detail+=side+(confirmed?" verified pose and rest":" not verified; rest verified")+" (gap "+(float.IsInfinity(gap)?"unavailable":(gap*1000).ToString("F2")+" mm")+"); ";
                if (confirmed && !stalled) verified++;
                if(stalled){MotionFinish(false,detail+"V6 stall is not a verified inspection.");yield break;}
                if (firstSuccess && confirmed) break;
                if (!confirmed && !firstSuccess) { MotionFinish(false,detail); yield break; }
            }
            if (verified > 0) detail += "Inspection pose verified at a collider-cleared stand-off. ";
            MotionFinish(firstSuccess?verified>0:verified==sides.Length,detail+"No object was gripped, carried or moved.");
        }
        void MotionReleaseOwned()
        {
            // A newly active native owner takes priority. Never retract its hand on our behalf.
            if (arms && !NativeBusy && (motionRight || motionLeft))
            {
                if (motionRight) arms.RetractRight();
                if (motionLeft) arms.RetractLeft();
                motionRecovery=!MotionRested;
                if(motionRecovery && isActiveAndEnabled)StartCoroutine(MotionWatchRecovery());
            }
            else if (motionRight || motionLeft) motionRecovery=false;
            motionRight=motionLeft=false;
        }
        IEnumerator MotionWatchRecovery()
        {
            float visualDeadline=-1f;
            while(motionRecovery && arms && !MotionRested && !NativeBusy)
            {
                if(arms.AreOriginalArmsResting && motionFinalRig)
                {
                    if(visualDeadline<0f) visualDeadline=Time.realtimeSinceStartup+8f;
                    if(Time.realtimeSinceStartup>=visualDeadline)
                    {
                        motionFinalRig.AbandonInspectionPresentation();
                        motionLast+=" Visual recovery timed out; V5 rest fallback requested. Review rejected frames.";
                        status=motionLast;
                        break;
                    }
                }
                yield return null;
            }
            motionRecovery=false;
        }
        void MotionFinish(bool success,string detail)
        {
            MotionReleaseOwned(); motionRoutine=null;
            stage=success?"COMPLETED":"MOTION BLOCKED";progress=success?1f:0f;
            activeTarget=null;activeMode="";
            MotionRecord((success?"VERIFIED POSE: ":"NOT VERIFIED: ")+detail);
            status=motionLast;
        }
        void MotionAbort(string why)
        {
            if (motionRoutine==null && !motionRight && !motionLeft) return;
            if (motionRoutine!=null) StopCoroutine(motionRoutine);
            motionRoutine=null;
            MotionReleaseOwned();
            stage="CANCELLED";progress=0;activeMode="";activeTarget=null;
            MotionRecord(why+". Retraction requested only for owned hand; rest not yet certified.");status=motionLast;
        }
        void MotionReset()
        {
            MotionAbort("Context reset");motionLog.Clear();motionLast="No completed motion inspection in this context.";
        }
        // Guard direct Spark Live command routes during the owned sequence, without replacing native handlers.
        internal static bool MotionGuardAsk(SparkProExecutive source,string q,out string response)
        {
            response=null;
            var d=source?source.GetComponent<SparkSuperAbilityDirector>():null;
            if(!d || !d.MotionBusy) return false;
            if(q is "stop" or "spark stop" or "emergency stop" or "spark emergency stop" or "return to idle" or "spark return to idle")
            { d.MotionAbort("Native stop requested");return false; }
            if(q is "spark ability cancel" or "ability cancel" or "spark ability motion cancel" or "ability motion cancel")
            { d.MotionAbort("Cancelled by player");response=d.MotionBusy?"Motion cancelled; original-hand recovery still active.":d.motionLast;return true; }
            if(q is "spark ability motion status" or "ability motion status" or "spark ability motion history" or "ability motion history" or
                "spark ability fusion status" or "ability fusion status" or "spark ability fusion history" or "ability fusion history" or
                "spark ability status" or "ability status")return false;
            response="QUANTUM MOTION owns the original hand. Finish or cancel the sequence before another Spark command.";
            return true;
        }
    }
}
