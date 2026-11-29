using UnityEngine;

namespace ProjectSpark.AdaptiveBody
{
    /// <summary>
    /// Safe non-mutating candidate planner. Requires existing original wrist and elbow transforms.
    /// Never grants native tool permission and never adjusts wire length/physics layers.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SparkBodyFullCycleSolver : MonoBehaviour
    {
        [SerializeField] private SparkAdaptiveBodyRig rig;
        [SerializeField] private SparkBodyMotionPlanner sweeps;
        [SerializeField, Min(0.1f)] private float maximumHandReach = 3.5f;
        [SerializeField, Min(0f)] private float leadSlack = 0.025f;
        [SerializeField] private bool includeLeadLimits = true;
        public SparkBodyCyclePlan LastPlan { get; private set; }

        private void Awake() { Resolve(); }
        public void Resolve()
        {
            if (!rig) rig = GetComponent<SparkAdaptiveBodyRig>();
            if (!sweeps) sweeps = GetComponent<SparkBodyMotionPlanner>();
            if (sweeps) sweeps.SetCollisionOwner(transform);
        }

        internal bool CheckNativeLead(Vector3 from, Vector3 to, float restLength, float extensionFraction)
        {
            Resolve();
            return sweeps && sweeps.CheckLeadSpan(from, to, restLength * (1f + extensionFraction), 0f, out _);
        }

        public SparkBodyCyclePlan Evaluate(bool rightHand, Vector3 targetPoint, Transform targetColliderOwner,
            float authoredLeadLimit, Vector3 leadOtherEnd, string sourceActionId = null)
        {
            Resolve();
            SparkBodyCyclePlan plan = new SparkBodyCyclePlan();
            plan.actionId = sourceActionId ?? string.Empty;
            plan.contact = targetPoint;
            plan.authoredLeadLimit = authoredLeadLimit;
            plan.armReachLimit = maximumHandReach;
            LastPlan = plan;
            if (!rig || !sweeps || !rig.IsBound)
                return Fail(plan, SparkBodyCyclePlan.Result.MissingBinding, "Original rig / motion sweeps are not bound");
            Transform hand = rightHand ? rig.RightHand : rig.LeftHand;
            Transform elbow = rightHand ? rig.RightElbow : rig.LeftElbow;
            Transform shoulder = rightHand ? rig.RightShoulder : rig.LeftShoulder;
            if (!hand || !elbow || !shoulder || !IsFinite(targetPoint))
                return Fail(plan, SparkBodyCyclePlan.Result.InvalidGeometry, "Missing original hand bones or non-finite target");
            plan.handHome = hand.position;
            plan.elbowHome = elbow.position;
            plan.requiredReach = Vector3.Distance(shoulder.position, targetPoint);
            if (plan.requiredReach > maximumHandReach)
                return Fail(plan, SparkBodyCyclePlan.Result.Unreachable, "Target exceeds configured original-arm reach");
            if (includeLeadLimits && authoredLeadLimit > 0f)
            {
                if (!sweeps.CheckLeadSpan(leadOtherEnd, targetPoint, authoredLeadLimit, leadSlack, out plan.requiredLead))
                    return Fail(plan, SparkBodyCyclePlan.Result.LeadTooShort, sweeps.LastReason);
            }
            else if (includeLeadLimits)
                return Fail(plan, SparkBodyCyclePlan.Result.LeadTooShort, "Missing authoritative wire length");
            Vector3 approach, exit;
            if (!sweeps.TryPlanFullCycle(hand.position,targetPoint,elbow.position,targetColliderOwner,out approach,out exit))
                return Fail(plan, SparkBodyCyclePlan.Result.NoClearPath, sweeps.LastReason);
            plan.approach = approach;
            plan.exit = exit;
            plan.result = SparkBodyCyclePlan.Result.Feasible;
            plan.explanation = sweeps.LastReason;
            return plan;
        }
        private static SparkBodyCyclePlan Fail(SparkBodyCyclePlan p, SparkBodyCyclePlan.Result result, string reason)
        { p.result = result; p.explanation = reason; return p; }
        private static bool IsFinite(Vector3 v)
        { return !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) &&
                 !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z); }
    }
}
