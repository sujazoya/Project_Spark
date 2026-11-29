using System;
using UnityEngine;

namespace ProjectSpark.AdaptiveBody
{
    /// <summary>
    /// External integration surface for Spark Live / native Wire Director.
    /// This does not bypass existing authorization or physically execute a connection.
    /// Call TryPrepareAction before the native executor claims the tool; report result afterwards.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SparkAdaptiveBodyOrchestrator : MonoBehaviour
    {
        public enum State { Idle, Planning, ReadyForNativeExecutor, NativeExecuting, Recovering, Blocked }
        [SerializeField] private SparkAdaptiveBodyController body;
        [SerializeField] private SparkBodyFullCycleSolver solver;
        [SerializeField] private bool enablePreflight = true;
        [SerializeField] private bool requireExternalAuthorization = true;
        [SerializeField] private State state;
        [SerializeField] private string lastActionId;
        private string authorizedActionId;
        private SparkBodyCyclePlan staged;
        public State CurrentState => state;
        public string LastReason { get; private set; } = "Idle";
        public SparkBodyCyclePlan StagedPlan => staged;
        public event Action<State,string> StateChanged;
        public int NativeActionsStarted { get; private set; }
        public int NativeActionsVerified { get; private set; }
        private SparkAdaptiveSpine spine;
        private bool recoveryPending;
        internal bool SupervisesMotion => isActiveAndEnabled && body && body.isActiveAndEnabled && body.AdaptiveMotionEnabled;
        internal bool EmergencyLatched => body && body.Mode == SparkAdaptiveBodyController.BodyMode.EmergencyStop;
        internal bool ArmsInMotion => body && body.NativeArmsAvailable && body.NativeArms.IsActive;
        internal bool WaitingForRecovery => recoveryPending ||
            (body && body.Mode == SparkAdaptiveBodyController.BodyMode.Recovery);

        private void Awake() { Resolve(); }
        public void Resolve()
        {
            if (!body) body = GetComponent<SparkAdaptiveBodyController>();
            if (!solver) solver = GetComponent<SparkBodyFullCycleSolver>();
            if (!spine) spine = GetComponent<SparkAdaptiveSpine>();
        }
        private void Change(State next, string reason)
        {
            state = next; LastReason = reason;
            if (StateChanged != null) StateChanged(next,reason);
        }
        /// <summary>External authoritative executive must assert permission after approval, safety and player ownership checks.</summary>
        public bool AuthorizeNativeAction(string actionId, bool executiveAuthorized)
        {
            if (string.IsNullOrEmpty(actionId) || !executiveAuthorized) return false;
            authorizedActionId = actionId;
            return true;
        }
        public bool TryPrepareAction(string actionId, bool rightHand, Transform destination,
            Vector3 oppositeLeadEnd, float authoredLeadMaximum, out SparkBodyCyclePlan result)
        {
            Resolve();
            result = null;
            if (EmergencyLatched || WaitingForRecovery || state == State.NativeExecuting)
                return false;
            if (string.IsNullOrEmpty(actionId) || !destination || !body || !solver)
            { Change(State.Blocked,"Invalid action or missing body/destination"); return false; }
            if (requireExternalAuthorization && authorizedActionId != actionId)
            { Change(State.Blocked,"Native executive authorization is required"); return false; }
            if (!body.Ready)
            { Change(State.Blocked,"Existing original rig/arms not ready"); return false; }
            Change(State.Planning,"Checking full motion cycle");
            if (!enablePreflight)
            { Change(State.Blocked,"Preflight disabled: cannot certify motion"); return false; }
            result = solver.Evaluate(rightHand,destination.position,destination,authoredLeadMaximum,oppositeLeadEnd,actionId);
            if (!result.Valid)
            { Change(State.Blocked,result.explanation); return false; }
            staged = result;
            lastActionId = actionId;
            Change(State.ReadyForNativeExecutor,result.explanation);
            return true;
        }

        internal bool ObserveAuthorizedNativeMotion(string actionId, Transform destination, Func<bool> nativeAuthorization)
        {
            Resolve();
            if (EmergencyLatched || WaitingForRecovery || state == State.NativeExecuting) return false;
            if (string.IsNullOrWhiteSpace(actionId) || !destination || nativeAuthorization == null || !nativeAuthorization())
            { Change(State.Blocked, "The active native action has no authorized, live target."); return false; }
            if (!body || !body.Ready)
            { Change(State.Blocked, "The original rig or native telescopic arm owner is unavailable."); return false; }
            if (body.Mode == SparkAdaptiveBodyController.BodyMode.Recovery) return false;
            lastActionId = actionId;
            staged = null;
            authorizedActionId = null;
            if (!body.SetMode(SparkAdaptiveBodyController.BodyMode.Precision)) return false;
            if (spine) spine.SetTarget(destination);
            NativeActionsStarted++;
            Change(State.NativeExecuting, "The authorized native executor owns original-hand motion");
            return true;
        }

        internal bool CheckNativeLead(string actionId, Vector3 from, Vector3 to, float restLength, float extensionFraction)
        {
            return state == State.NativeExecuting && actionId == lastActionId && solver &&
                solver.CheckNativeLead(from, to, restLength, extensionFraction);
        }

        internal void ObserveNativeMotionFinished(string actionId, bool verified)
        {
            if (state != State.NativeExecuting || lastActionId != actionId) return;
            if (verified) NativeActionsVerified++;
            if (spine) spine.SetTarget(null);
            if (body && body.NativeArmsAvailable && !body.NativeArms.IsRightArmResting)
                BeginRecovery(rightOnly: true);
            else
            {
                if (body) body.SetMode(SparkAdaptiveBodyController.BodyMode.Idle);
                NotifyNativeActionFinished(actionId, verified);
            }
        }

        private void Update()
        {
            if (!recoveryPending || !body) return;
            if (body.Mode == SparkAdaptiveBodyController.BodyMode.Idle)
            {
                recoveryPending = false;
                Change(State.Idle, "Native arm recovery verified");
            }
            else if (body.RecoveryTimedOut && state != State.Blocked)
                Change(State.Blocked, body.LastStatus);
        }
        /// <summary>Call ONLY after the actual native tool controller has successfully claimed the hand/tool.</summary>
        public bool NotifyNativeActionStarted(string actionId)
        {
            if (state != State.ReadyForNativeExecutor || staged == null || !staged.Valid || actionId != lastActionId)
                return false;
            Change(State.NativeExecuting,"Native controller owns the original hand");
            return true;
        }
        public void NotifyNativeActionFinished(string actionId, bool verified)
        {
            if (actionId != lastActionId) return;
            staged = null; authorizedActionId = null;
            Change(verified ? State.Idle : State.Blocked,
                verified ? "Native executor reported verified completion" : "Native execution not verified");
        }
        public void CancelAndRecover()
        {
            BeginRecovery(rightOnly: false);
        }

        private void BeginRecovery(bool rightOnly)
        {
            staged = null; authorizedActionId = null;
            if (spine) spine.SetTarget(null);
            if (!body || !body.RequestRecovery(rightOnly))
            {
                Change(State.Blocked, EmergencyLatched ? "Emergency stop" : "Original arm recovery is unavailable");
                return;
            }
            recoveryPending = true;
            Change(State.Recovering,"Recovery requested from original arm controller");
        }
        public void EmergencyStop()
        {
            staged = null; authorizedActionId = null;
            recoveryPending = false;
            if (spine) spine.SetTarget(null);
            if (body) body.EmergencyStop();
            Change(State.Blocked,"Emergency stop");
        }

        internal bool TryReturnToIdle()
        {
            if (EmergencyLatched)
            {
                if (!body.ResetEmergencyStop()) return false;
                Change(State.Idle, "Emergency stop cleared with both original arms at rest");
                return true;
            }
            CancelAndRecover();
            return recoveryPending;
        }
    }
}
