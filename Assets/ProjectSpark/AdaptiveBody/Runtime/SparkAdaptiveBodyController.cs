using System;
using ProjectSpark.SparkV5.Pro;
using UnityEngine;

namespace ProjectSpark.AdaptiveBody
{
    /// <summary>
    /// Body coordinator. Existing SparkTelescopicArms retains ownership of
    /// joint posing and actual hand contact. This component NEVER creates a second hand,
    /// changes cable length, or executes circuit connections.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SparkAdaptiveBodyController : MonoBehaviour
    {
        public enum BodyMode { Idle, Listening, Explaining, Precision, ExtendedReach, Recovery, EmergencyStop }
        [SerializeField] private SparkAdaptiveBodyRig rig;
        [SerializeField] private SparkBodyMotionPlanner planner;
        [SerializeField] private MonoBehaviour originalTelescopicArms;
        [SerializeField] private bool autoFindNativeArms = true;
        [SerializeField] private bool enableAdaptiveBody = true;
        [SerializeField] private bool originalRigOnly = true;
        [SerializeField, Range(0.4f, 12f)] private float reachCap = 6f;
        [SerializeField, Range(0.1f, 30f)] private float recoveryTimeout = 7f;
        [SerializeField] private BodyMode mode = BodyMode.Idle;
        private float recoveryDeadline;
        private bool recoveringRightOnly;
        public bool RecoveryTimedOut { get; private set; }
        public BodyMode Mode => mode;
        public SparkAdaptiveBodyRig Rig => rig;
        public SparkBodyMotionPlanner Planner => planner;
        public bool Ready => enabled && enableAdaptiveBody && rig && rig.IsBound && NativeArmsAvailable;
        public string LastStatus { get; private set; } = "Waiting for initial validation";
        internal SparkTelescopicArms NativeArms => originalTelescopicArms as SparkTelescopicArms;
        public bool NativeArmsAvailable => NativeArms && NativeArms.gameObject == gameObject;
        public bool OriginalRigOnly => originalRigOnly;
        internal bool AdaptiveMotionEnabled => enableAdaptiveBody;

        private void Awake() { AutoBind(); }
        private void OnEnable() { if (Application.isPlaying) AutoBind(); }
        public void AutoBind()
        {
            if (!rig) rig = GetComponent<SparkAdaptiveBodyRig>();
            if (!planner) planner = GetComponent<SparkBodyMotionPlanner>();
            if (rig)
            {
                var character = GetComponent<SparkProCharacter>();
                if (character) rig.BindSparkCharacter(character, preserveAssigned: true);
                else rig.BindHumanoidIfAvailable();
            }
            if (planner) planner.SetCollisionOwner(transform);
            if (!NativeArmsAvailable && autoFindNativeArms) originalTelescopicArms = GetComponent<SparkTelescopicArms>();
            LastStatus = Ready ? "Original rig and existing telescopic owner ready" :
                "Missing original rig bindings or existing SparkTelescopicArms; see Validate";
        }
        public bool Validate(out string report)
        {
            AutoBind();
            report = "Spark Adaptive Body v27 | " + LastStatus +
                " | rig: " + (rig ? rig.Describe() : "missing") +
                " | native controller: " + (NativeArmsAvailable ? originalTelescopicArms.GetType().FullName : "missing");
            return Ready;
        }
        public bool SetMode(BodyMode next)
        {
            if (mode == BodyMode.EmergencyStop && next != BodyMode.EmergencyStop) return false;
            if (mode == BodyMode.Recovery && next is not (BodyMode.Recovery or BodyMode.EmergencyStop)) return false;
            if (!Ready && next != BodyMode.EmergencyStop) return false;
            if (next == BodyMode.Recovery) return RequestRecovery(rightOnly: false);
            mode = next;
            if (next == BodyMode.EmergencyStop) SafeRetract();
            return true;
        }

        internal bool RequestRecovery(bool rightOnly)
        {
            if (!NativeArmsAvailable || mode == BodyMode.EmergencyStop) return false;
            if (mode == BodyMode.Recovery && (rightOnly || !recoveringRightOnly)) return true;
            mode = BodyMode.Recovery;
            recoveringRightOnly = rightOnly;
            RecoveryTimedOut = false;
            recoveryDeadline = Time.unscaledTime + recoveryTimeout;
            NativeArms.RetractRight();
            if (!rightOnly) NativeArms.RetractLeft();
            LastStatus = "Requested safe original-arm retraction";
            return true;
        }
        public void SafeRetract()
        {
            if (!NativeArmsAvailable) { LastStatus = "Native original arms are unavailable"; return; }
            NativeArms.RetractRight();
            NativeArms.RetractLeft();
            LastStatus = "Requested safe original-arm retraction";
        }
        public void EmergencyStop()
        {
            mode = BodyMode.EmergencyStop;
            SafeRetract();
        }
        public bool ResetEmergencyStop()
        {
            if (mode != BodyMode.EmergencyStop || !NativeArmsAvailable || !NativeArms.AreOriginalArmsResting)
                return false;
            mode = BodyMode.Idle;
            LastStatus = "Original arms are at rest";
            return true;
        }
        public bool TryPreflightContact(Transform nativeHand, Transform elbow, Transform target,
            out Vector3 safeWaypoint)
        {
            safeWaypoint = Vector3.zero;
            if (!Ready || !nativeHand || !elbow || !target || !planner)
            { LastStatus = "Missing bound original hand/elbow/target"; return false; }
            Vector3 exit;
            bool ok = planner.TryPlanFullCycle(nativeHand.position,target.position,elbow.position,
                target,out safeWaypoint,out exit);
            LastStatus = planner.LastReason;
            return ok;
        }
        public bool CheckAuthoredWireSpan(Vector3 a, Vector3 b, float authoredLimit, float allowance,
            out float span)
        {
            span = 0f;
            if (!planner) { LastStatus = "Motion planner missing"; return false; }
            bool ok = planner.CheckLeadSpan(a,b,authoredLimit,allowance,out span);
            LastStatus = planner.LastReason;
            return ok;
        }
        private void Update()
        {
            // Update only while recovering; native animation executes independently.
            if (mode != BodyMode.Recovery) return;
            if (NativeArmsAvailable && (recoveringRightOnly ? NativeArms.IsRightArmResting : NativeArms.AreOriginalArmsResting))
            { mode = BodyMode.Idle; RecoveryTimedOut = false; LastStatus = "Original-arm recovery verified"; }
            else if (!RecoveryTimedOut && Time.unscaledTime >= recoveryDeadline)
            {
                RecoveryTimedOut = true;
                LastStatus = "Recovery is blocked: " + (NativeArmsAvailable ? NativeArms.LastError : "the original arms are unavailable.");
            }
        }
    }
}
