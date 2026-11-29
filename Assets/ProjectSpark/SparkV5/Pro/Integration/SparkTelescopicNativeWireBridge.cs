using System;
using System.Collections;
using UnityEngine;

namespace ProjectSpark.SparkV5.Pro
{
    public enum SparkHandContactState
    {
        Idle, Moving, Settling, SlowFrame, Blocked, IKStalled, CableTensionExceeded,
        TargetMoved, ContactReached, TimedOut, ContextChanged
    }

    /// <summary>
    /// Optional adapter between the original telescopic hand and the existing
    /// cinematic native-wire route. Never connects wires or edits the circuit.
    /// A known compatible cinematic executor must call its explicit methods.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SparkTelescopicNativeWireBridge : MonoBehaviour
    {
        [SerializeField] private SparkTelescopicArms arms;
        [SerializeField] private bool enableCinematicExtension = true;
        [SerializeField, Range(0.5f, 12f)] private float maximumContactWait = 5f;
        [SerializeField, Range(0.001f, 0.03f)] private float maximumNativeGripMismatch = 0.012f;

        private bool ownsRightArm;
        public bool LastContactSucceeded { get; private set; }
        public string LastError { get; private set; } = "No cinematic contact requested";
        public SparkHandContactState ContactState { get; private set; }
        public bool IsContactActive => ownsRightArm && arms && arms.IsRightContactActive;
        public bool CinematicExtensionEnabled => enableCinematicExtension;
        public bool IsConfigured => arms && arms.IsBound;
        public float ContactWaitSeconds => maximumContactWait;
        internal float OriginalHandReach => IsConfigured && enableCinematicExtension ? arms.MaximumReach : 0f;
        internal float OriginalNaturalLength => IsConfigured ? arms.RightNaturalLength : 0f;
        public bool IsRightArmResting => !arms || arms.IsRightArmResting;
        public string ReachDiagnostic => arms ? arms.LastError : "Original arms are unbound";
        internal bool NativeGripSettled => arms && arms.NativeGripSettled;
        internal float GripTransitionSeconds => arms ? arms.NativeGripTransitionSeconds : .22f;
        internal float GripAimError => arms ? arms.NativeGripAimError : float.PositiveInfinity;
        internal bool SetGrip(float closure, float diameter, Vector3 aim = default) =>
            IsContactActive && arms.SetNativeGrip(closure, diameter, aim);

        private void Awake()
        {
            if (!arms) arms = GetComponent<SparkTelescopicArms>();
        }

        public bool CanDrawTo(Transform target)
        {
            return enabled && enableCinematicExtension && arms &&
                   arms.CanDrawToCinematicContact(target);
        }

        internal bool CanDrawTo(Transform target, Vector3 offset) =>
            IsContactActive && arms.CanDrawToCinematicContact(target, offset);

        public bool CanExtendTo(Transform target)
        {
            return enabled && enableCinematicExtension && arms &&
                   arms.CanExtendToCinematicContact(target);
        }

        public bool CanReachWithOriginalHand(Transform target) =>
            isActiveAndEnabled && enableCinematicExtension && arms &&
            arms.CanExtendToCinematicContact(target, requireExtension: false);

        internal bool CanReachFrom(Vector3 shoulder, Transform target) =>
            isActiveAndEnabled && enableCinematicExtension && arms && arms.CanReachCinematicFrom(shoulder, target);

        internal bool SetCarryTarget(Vector3 target)
        {
            if (!IsContactActive) return false;
            arms.FollowCinematicGrip(target);
            return true;
        }

        /// <summary>Contact is verified against ORIGINAL fingertip grip, not wrist.</summary>
        public IEnumerator ReachTerminal(Transform terminal, Func<bool> stillValid, bool prepareGrip = false)
            => ReachContact(terminal, stillValid, prepareGrip, Vector3.zero);

        internal IEnumerator ReachContact(Transform terminal, Func<bool> stillValid, bool prepareGrip, Vector3 offset)
        {
            LastContactSucceeded = false;
            LastError = "Reach was not started";
            if (!enabled || !enableCinematicExtension || !arms || !terminal || stillValid == null)
            { LastError = "Telescopic bridge is not configured"; yield break; }
            if (!stillValid()) { LastError = "Native wiring context changed"; yield break; }
            if (!(offset == Vector3.zero ? arms.TryReachCinematicContact(terminal, requireExtension: false) :
                arms.TryReachCinematicGrip(terminal, offset)))
            { ContactState = SparkHandContactState.Blocked; LastError = arms.LastError; yield break; }
            ownsRightArm = true;
            if (prepareGrip && !SetGrip(0f, 0f))
            { LastError = "Original thumb and index pivots are unavailable."; ReleaseArm(); yield break; }
            yield return WaitForContact(terminal, stillValid, null, null);
        }

        /// <summary>
        /// Sample the real grip AFTER the current character pose. Returns false
        /// when no telescopic contact is active; caller uses its normal grip then.
        /// </summary>
        public bool TryGetActiveGrip(out Vector3 worldGrip)
        {
            worldGrip = Vector3.zero;
            if (!IsContactActive) return false;
            if (!arms.TryGetGripPosition(SparkTelescopicArms.ManipulatorSide.Right, out worldGrip))
            { LastError = "Actual original hand grip transform is unavailable"; return false; }
            return true;
        }

        public bool VerifyGripNear(Vector3 expected, out float gap)
        {
            gap = float.PositiveInfinity;
            if (!TryGetActiveGrip(out Vector3 actual)) return false;
            gap = Vector3.Distance(actual, expected);
            return gap <= maximumNativeGripMismatch;
        }

        /// <summary>
        /// Move an already-gripping original hand to the destination while the
        /// cinematic executor continuously updates the native cable shape.
        /// </summary>
        public IEnumerator DrawHeldWireTo(Transform destination, Func<bool> stillValid) =>
            DrawHeldWireTo(destination, stillValid, Vector3.zero, 0f);

        internal IEnumerator DrawHeldWireTo(Transform destination, Func<bool> stillValid, Vector3 offset,
            float travelSpeed, Func<string> cableFailure = null)
        {
            LastContactSucceeded = false;
            if (!IsContactActive || !destination || stillValid == null || !stillValid())
            { LastError = "No active original-hand wire grip or invalid destination"; yield break; }
            bool Retarget() => arms.MoveCinematicGripToContact(destination, offset, travelSpeed);
            if (!Retarget())
            { ContactState = SparkHandContactState.Blocked; LastError = arms.LastError; yield break; }
            yield return WaitForContact(destination, stillValid, Retarget, cableFailure);
        }

        private IEnumerator WaitForContact(Transform terminal, Func<bool> stillValid,
            Func<bool> retarget, Func<string> cableFailure)
        {
            Vector3 originalTerminal = terminal.position;
            arms.TrySampleRightContact(out var target, out var wrist, out var grip);
            float initialGap = Vector3.Distance(target, grip);
            float bestGap = initialGap;
            double startPose = arms.PoseTime;
            double lastProgress = startPose;
            float started = Time.realtimeSinceStartup;
            float poseBudget = Mathf.Clamp(initialGap / Mathf.Max(.1f, arms.RightContactSpeed) + 1.15f,
                1.15f, maximumContactWait + 1.15f);
            float wallBudget = maximumContactWait * 3f;
            float peakFrame = 0f;
            bool retried = false;
            ContactState = SparkHandContactState.Moving;
            while (true)
            {
                string cableError = cableFailure?.Invoke();
                if (!string.IsNullOrEmpty(cableError))
                {
                    ContactState = cableError.Contains("stretch", StringComparison.OrdinalIgnoreCase) ||
                        cableError.Contains("tension", StringComparison.OrdinalIgnoreCase)
                        ? SparkHandContactState.CableTensionExceeded : SparkHandContactState.Blocked;
                    break;
                }
                if (!stillValid() || !terminal || !terminal.gameObject.activeInHierarchy)
                { ContactState = SparkHandContactState.ContextChanged; break; }
                if ((terminal.position - originalTerminal).sqrMagnitude > .015f * .015f)
                { ContactState = SparkHandContactState.TargetMoved; break; }
                if (!arms || !arms.isActiveAndEnabled || !IsContactActive ||
                    !arms.TrySampleRightContact(out target, out wrist, out grip))
                { ContactState = SparkHandContactState.Blocked; break; }

                float gap = Vector3.Distance(target, grip);
                peakFrame = Mathf.Max(peakFrame, Time.unscaledDeltaTime);
                if (arms.IsAtTarget())
                {
                    LastContactSucceeded = true;
                    ContactState = SparkHandContactState.ContactReached;
                    LastError = $"Original fingertip contact verified at {terminal.name}, gap {gap:F4} m.";
                    yield break;
                }
                double elapsedPose = arms.PoseTime - startPose;
                if (gap < bestGap - .001f)
                {
                    bestGap = gap;
                    lastProgress = arms.PoseTime;
                }
                if (elapsedPose >= poseBudget || Time.realtimeSinceStartup - started >= wallBudget)
                { ContactState = SparkHandContactState.TimedOut; break; }
                if (arms.PoseTime - lastProgress >= .85f)
                {
                    // The same held connector may be retargeted once. This
                    // rechecks clearance through the original arm controller.
                    if (retried || retarget == null)
                    { ContactState = SparkHandContactState.IKStalled; break; }
                    if (!retarget())
                    { ContactState = SparkHandContactState.Blocked; break; }
                    retried = true;
                    lastProgress = arms.PoseTime;
                }
                ContactState = Time.unscaledDeltaTime > SparkTelescopicArms.MaximumPoseStepSeconds
                    ? SparkHandContactState.SlowFrame : gap <= arms.ContactTolerance * 3f
                        ? SparkHandContactState.Settling : SparkHandContactState.Moving;
                yield return null;
            }
            LastError = $"{ContactState} at {(terminal ? terminal.name : "missing terminal")}. " +
                $"Fingertip {grip:F4}, wrist {wrist:F4}, target {target:F4}, gap {Vector3.Distance(target, grip):F4} m " +
                $"(started {initialGap:F4}, best {bestGap:F4}), pose {(arms ? arms.PoseTime - startPose : 0):F2}/{poseBudget:F2}s, " +
                $"wall {Time.realtimeSinceStartup - started:F2}/{wallBudget:F2}s, peak frame {peakFrame * 1000f:F0} ms. " +
                (arms ? arms.LastError : "Original arm unavailable.");
            ReleaseArm();
        }

        public void ReleaseArm()
        {
            if (ownsRightArm && arms) arms.RetractRight();
            ownsRightArm = false;
            LastContactSucceeded = false;
        }

        private void OnDisable() { ReleaseArm(); }
        private void OnDestroy() { ReleaseArm(); }

        [ContextMenu("v18.5 / Show original hand bridge status")]
        private void DebugStatus()
        {
            Debug.Log("[Spark Telescopic Bridge v18.5] configured=" + IsConfigured +
                " enabled=" + enableCinematicExtension + " active=" + IsContactActive +
                " success=" + LastContactSucceeded + " detail=" + LastError, this);
        }
    }
}
