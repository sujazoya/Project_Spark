using System;
using System.Collections.Generic;
using ProjectSpark.AdaptiveBody;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.Circuit;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.Shelf;
using ProjectSpark.Scanner;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectSpark.SparkV5.Pro
{
    /// <summary>
    /// v18.5: Original Spark hand, precision grip and collision-checked cinematic contact.
    /// Draws multi-stage mechanical sleeves only (never duplicate hands), preserves
    /// authored imported mesh scales and retains the existing native-wire APIs.
    /// No wire, circuit, inventory or level mutation; native tools stay authoritative.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(825)]
    public sealed class SparkTelescopicArms : MonoBehaviour
    {
        public enum ManipulatorSide { Right, Left }
        private enum ArmMode { Idle, Extending, Holding, Retracting }

        [Header("Real Spark V5 rig")]
        [SerializeField] private SparkProCharacter character;
        [SerializeField] private SparkProExecutive executive;
        [SerializeField] private bool allowLeftArm = true;

        [Header("Reach configuration (meters / Unity units)")]
        [SerializeField, Min(0.4f)] private float maximumReach = 6f;
        [SerializeField, Min(0.1f)] private float extensionSpeed = 3.25f;
        [SerializeField, Min(0.1f)] private float retractionSpeed = 3.75f;
        [SerializeField, Range(0f, 0.2f)] private float connectorGripOffset = 0.045f;
        [SerializeField, Range(0f, 0.2f)] private float elbowBend = 0.06f;
        [SerializeField, Range(0.3f, 0.7f)] private float elbowFraction = 0.52f;
        [SerializeField, Range(0.01f, 0.25f)] private float arrivalTolerance = 0.07f;
        [Header("Precise original-hand terminal contact")]
        [SerializeField, Range(0.002f, 0.020f)] private float precisionContactTolerance = 0.007f;

        [Header("Physical approach safeguards")]
        [SerializeField] private bool checkArmCollision = true;
        [SerializeField] private LayerMask obstructionLayers = ~0;
        [SerializeField, Range(0.005f, 0.08f)] private float armCollisionRadius = 0.022f;
        [SerializeField, Range(0.05f, 0.4f)] private float shoulderClearance = 0.12f;
        [SerializeField, Range(0.05f, 0.4f)] private float tipClearance = 0.16f;

        [Header("Original rig geometry only — never create a second hand")]
        [SerializeField] private bool synchronizeAllRigCopies = true;
        // Legacy serialized field: kept for prefab compatibility only.
        // Imported meshes are NEVER scaled because their local axes do not necessarily
        // coincide with the shoulder-elbow and elbow-wrist segments.
        [SerializeField, HideInInspector] private bool stretchOriginalArmMeshes;
        [Header("AAA articulated telescopic mechanism — structural sleeves, NOT hands")]
        // Legacy v18.2 fields remain serialized for compatibility but no single-span rods are drawn.
        [SerializeField, HideInInspector] private bool showJointBridges;
        [SerializeField, HideInInspector] private float bridgeRadius = 0.016f;
        [SerializeField, HideInInspector] private float bridgeActivationRatio = 1.12f;
        [SerializeField, HideInInspector] private bool showTelescopicSleeves;
        [SerializeField, Min(0)] private int fullMobileVisualQualityLevel = 2;
        [SerializeField] private bool showMechanicalStages = true;
        [SerializeField, Range(3, 7)] private int stagesPerLimb = 5;
        [SerializeField, Range(0.008f, 0.045f)] private float baseSleeveRadius = 0.026f;
        [SerializeField, Range(0.004f, 0.03f)] private float tipSleeveRadius = 0.014f;
        [SerializeField, Range(0.008f, 0.035f)] private float collarLength = 0.018f;
        [SerializeField, Range(0f, 0.45f)] private float stageOverlap = 0.30f;
        [SerializeField, Range(1f, 2.5f)] private float mechanicalThicknessMultiplier = 1.65f;
        [SerializeField, Range(0.04f, 0.30f)] private float proximalHousingLength = 0.14f;
        [SerializeField, Range(1.02f, 1.5f)] private float extensionVisualThreshold = 1.09f;

        [Header("Real original thumb + fingertip contact")]
        [SerializeField] private bool useExistingFingerTips = true;
        [SerializeField] private Vector3 fallbackGripOffsetLocal = new Vector3(0f, 0f, 0.045f);
        [SerializeField] private bool alignWristTowardContact;
        [SerializeField, Range(1f, 25f)] private float handAlignmentSpeed = 8f;
        [SerializeField] private bool allowEditorDebugPanel;
        [SerializeField] private string debugTerminalId = "SwitchOutput";
        [Header("Native cable grip")]
        [SerializeField, Range(.08f, .60f)] private float gripTransitionSeconds = .22f;
        [SerializeField, Range(60f, 360f)] private float gripWristSpeed = 200f;
        private static readonly ProfilerMarker PoseMarker = new ProfilerMarker("Spark.NativeHand.Pose");

        private sealed class Arm
        {
            public Transform shoulder, elbow, wrist;
            public Transform explicitGrip, thumbTip, indexTip;
            public float gripError;
            public Vector3 elbowHomeLocal, wristHomeLocal;
            public Quaternion shoulderHomeRotation, elbowHomeRotation, wristHomeRotation;
            public float naturalLength;
            public float upperRestWorld, lowerRestWorld;
            public ArmMode mode;
            public Vector3 goal;
            public Vector3 lastGripWorld;
            public bool hasGripSample;
            public Transform trackedTarget;
            public Transform leadSource;
            public float maximumLeadSpan;
            public Vector3 trackedLocalPoint, trackedWorldOffset;
            public bool useIndexTip;
            public float indexTravelSpeed;
            public readonly Transform[] gripJoints = new Transform[9];
            public readonly Quaternion[] gripHome = new Quaternion[9];
            public float closure, desiredClosure, cableDiameter;
            public bool nativeGrip, hasWristSample;
            public Quaternion lastWrist;
            public Vector3 elbowPole, gripAim;
            public Quaternion? heldPartRotation;
            public bool spreadForPart;
            public float gripAperture, wristError, ikCorrection;
            public LimbMesh[] upperMeshes, lowerMeshes;
            public Transform allowedTerminalContact;
            public Collider heldPartBody;
            public Transform releaseContact;
            public Collider[] colliders;
            public Vector3 retreatWaypoint;
            public bool hasRetreatWaypoint;
            public Vector3 retreatContinuation;
            public Vector3 retreatContinuationElbow;
            public bool hasRetreatContinuation;
            public Vector3 retreatElbowWaypoint;
            public bool hasRetreatElbowWaypoint;
            public bool pairedRetreat;
            public bool checkedRetractionPlan;
            public bool usePlannedWithdrawal;
            public bool planWithdrawalForReach;
            public bool smoothInspection;
            public float inspectionPitch, inspectionVelocity;
            public int retreatDetours;
            public bool ready;
        }

        private sealed class LimbMesh
        {
            public Transform transform;
            public Vector3 homeScale;
        }

        private readonly Arm[] arms = { new Arm(), new Arm() };
        private readonly List<Arm> additionalRightRigs = new List<Arm>(5);
        private readonly List<Arm> additionalLeftRigs = new List<Arm>(5);
        private readonly RaycastHit[] collisionHits = new RaycastHit[48];
        private readonly Collider[] restOverlaps = new Collider[48];
        // Four anatomical links: R upper/lower and L upper/lower.
        // Procedural structural parts only: never hand or finger clones.
        private sealed class MechanicalPart
        {
            public Transform transform;
            public Renderer renderer;
        }
        private readonly MechanicalPart[][] stages = new MechanicalPart[4][];
        private readonly MechanicalPart[][] collars = new MechanicalPart[4][];
        private readonly MechanicalPart[] proximalHousings = new MechanicalPart[4];
        private readonly MechanicalPart[] distalCouplers = new MechanicalPart[4];
        private Mesh sharedSleeveMesh;
        private Material materialGraphite, materialTitanium, materialAccent;
        private bool animateJointEmission;
        private float jointEmission;
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private bool mechanismsReady;
        private bool rigReady;
        private SparkAdaptiveBodyController adaptiveBody;
        private int lastAppliedFrame = -1;
        private BoxCollider retractionTable;
        internal int CompletedRightRetractions { get; private set; }
        internal int TableRetractionSamples { get; private set; }
        internal int TableRetractionPenetrations { get; private set; }
        internal float MinimumRetractionClearance { get; private set; } = float.PositiveInfinity;
        internal const float MaximumPoseStepSeconds = .08f;
        internal bool FasterBoardTravel { private get; set; }
        internal bool PlanBoardWithdrawal { get; set; }
        internal double PoseTime { get; private set; }
        internal bool IsRightContactActive => arms[0].mode is ArmMode.Extending or ArmMode.Holding;
        internal bool HasNativeCollisionConfiguration => checkArmCollision && obstructionLayers.value != 0 && armCollisionRadius > 0f;
        internal void SetRightLeadEnvelope(Transform source, float maximumSpan)
        {
            arms[0].leadSource = source;
            arms[0].maximumLeadSpan = maximumSpan;
        }
        internal bool IsSmoothInspection(ManipulatorSide side) => OwnsPose(side) && arms[(int)side].smoothInspection;
        internal bool IsInspectionWithdrawing(ManipulatorSide side) => IsSmoothInspection(side) && arms[(int)side].mode == ArmMode.Retracting;
        // No changes to contact/wiring travel. Only explicit stand-off QA/user inspection opts in.
        private static float InspectionTravelStep(Arm a, float requestedSpeed, float dt, float remaining)
        {
            float speedLimit=Mathf.Min(requestedSpeed,1.35f);
            float desired=Mathf.Min(speedLimit,Mathf.Max(.12f,Mathf.Sqrt(2f*2.4f*Mathf.Max(0f,remaining))));
            a.inspectionVelocity=Mathf.MoveTowards(a.inspectionVelocity,desired,2.4f*dt);
            return Mathf.Min(a.inspectionVelocity*dt,a.inspectionPitch*.24f);
        }
        internal bool OwnsPose(ManipulatorSide side) => isActiveAndEnabled && arms[(int)side].mode != ArmMode.Idle;
        internal bool IsCinematicGripActive(ManipulatorSide side) => isActiveAndEnabled &&
            arms[(int)side].mode is ArmMode.Extending or ArmMode.Holding;
        internal float RightContactSpeed => arms[0].indexTravelSpeed > 0f
            ? Mathf.Min(extensionSpeed, arms[0].indexTravelSpeed) : extensionSpeed;
        public string LastError { get; private set; } = "Not initialized";
        public float MaximumReach => maximumReach;
        internal float RightNaturalLength => rigReady ? arms[0].naturalLength : 0f;
        public float ReachTimeoutSeconds => Mathf.Max(1.0f, maximumReach / Mathf.Max(0.1f, extensionSpeed) + 0.7f);
        public bool SetMaximumReach(float meters)
        {
            if (float.IsNaN(meters) || float.IsInfinity(meters) || meters < 0.4f || meters > 1000f)
            { LastError = "Reach must be a finite number between 0.4 and 1000 meters"; return false; }
            maximumReach = meters;
            LastError = "Configured maximum reach: " + meters.ToString("F2") + "m";
            return true;
        }
        public bool IsExtending => arms[0].mode == ArmMode.Extending || arms[1].mode == ArmMode.Extending;
        public bool IsActive => arms[0].mode == ArmMode.Extending || arms[0].mode == ArmMode.Holding ||
                                arms[1].mode == ArmMode.Extending || arms[1].mode == ArmMode.Holding;
        public bool IsBound => rigReady;
        public bool IsRightArmResting => arms[0].mode == ArmMode.Idle;
        internal bool AreOriginalArmsResting => IsRightArmResting && arms[1].mode == ArmMode.Idle;
        internal float NativeGripTransitionSeconds => gripTransitionSeconds;
        internal bool NativeGripSettled => Mathf.Abs(arms[0].closure - arms[0].desiredClosure) < .005f;
        internal float NativeGripAimError => arms[0].wristError;
        public string Status => string.Format("AAA original-hand arms: rig={0}; right={1}; left={2}; maximumReach={3:F2}m; rigCopies(R/L)={4}/{5}; rightGripGap={6:F3}m; leftGripGap={7:F3}m; {8}",
            rigReady, arms[0].mode, arms[1].mode, maximumReach,
            additionalRightRigs.Count + 1, additionalLeftRigs.Count + 1,
            arms[0].gripError, arms[1].gripError, LastError);
        public float RightGripError => arms[0].gripError;
        public float LeftGripError => arms[1].gripError;
        internal float VisualGripClosure(ManipulatorSide side) => arms[side == ManipulatorSide.Left ? 1 : 0].closure;
        public float ContactTolerance => precisionContactTolerance;
        public bool RightContactConfirmed => arms[0].mode == ArmMode.Holding && arms[0].gripError <= precisionContactTolerance;
        public bool LeftContactConfirmed => arms[1].mode == ArmMode.Holding && arms[1].gripError <= precisionContactTolerance;
        public int ActiveStageCount
        {
            get
            {
                int total = 0;
                for (int link = 0; link < 4; link++)
                {
                    var entries = stages[link];
                    if (entries == null) continue;
                    for (int i = 0; i < entries.Length; i++)
                        if (entries[i] != null && entries[i].transform && entries[i].transform.gameObject.activeSelf) total++;
                }
                return total;
            }
        }
        public bool TryGetGripPosition(ManipulatorSide side, out Vector3 position)
        {
            position = Vector3.zero;
            if (!rigReady || !arms[(int)side].ready) return false;
            position = GripWorld(arms[(int)side]);
            return IsFinite(position);
        }

        internal bool TrySampleRightContact(out Vector3 target, out Vector3 wrist, out Vector3 grip)
        {
            var arm = arms[0];
            target = arm.goal;
            wrist = arm.wrist ? arm.wrist.position : default;
            return TryGetGripPosition(ManipulatorSide.Right, out grip);
        }

        private void Awake()
        {
            if (!character) character = GetComponent<SparkProCharacter>();
            if (!executive) executive = GetComponent<SparkProExecutive>();
            adaptiveBody = GetComponent<SparkAdaptiveBodyController>();
        }
        private void Start()
        {
            RemoveOldV18ProxyObjects();
            if (BindRig()) CreateMechanicalStages();
        }
        private void OnEnable() { SceneManager.activeSceneChanged += OnSceneChanged; }
        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= OnSceneChanged;
            RetractAll(true);
            HideMechanicalStages();
        }
        private void OnDestroy()
        {
            for (int link = 0; link < 4; link++)
            {
                DestroyParts(stages[link]);
                DestroyParts(collars[link]);
                DestroyPart(proximalHousings[link]);
                DestroyPart(distalCouplers[link]);
            }
            if (sharedSleeveMesh) Destroy(sharedSleeveMesh);
            if (materialGraphite) Destroy(materialGraphite);
            if (materialTitanium) Destroy(materialTitanium);
            if (materialAccent) Destroy(materialAccent);
        }
        private void OnSceneChanged(Scene previous, Scene next) { RetractAll(true); HideMechanicalStages(); }

        public bool BindRig()
        {
            if (rigReady) return true;
            if (!character) { LastError = "SparkProCharacter is missing"; return false; }
            if (!Setup(arms[0], "R") || !Setup(arms[1], "L"))
            {
                LastError = "Spark shoulder/elbow/wrist pivots are not bound";
                return false;
            }
            if (synchronizeAllRigCopies) DiscoverOtherOriginalRigs();
            rigReady = true;
            LastError = "Ready — original hands only, no generated proxy objects";
            return true;
        }
        private bool Setup(Arm a, string side)
        {
            return SetupActualRig(a,
                character.GetAnchor("Shoulder_" + side),
                character.GetAnchor("Elbow_" + side),
                character.GetAnchor("Wrist_" + side));
        }

        private static bool SetupActualRig(Arm a, Transform shoulder, Transform elbow, Transform wrist)
        {
            if (!shoulder || !elbow || !wrist || elbow.parent != shoulder || wrist.parent != elbow)
                return false;
            a.shoulder = shoulder;
            a.elbow = elbow;
            a.wrist = wrist;
            a.colliders = shoulder.GetComponentsInChildren<Collider>(true);
            a.elbowHomeLocal = elbow.localPosition;
            a.wristHomeLocal = wrist.localPosition;
            a.shoulderHomeRotation = shoulder.localRotation;
            a.elbowHomeRotation = elbow.localRotation;
            a.wristHomeRotation = wrist.localRotation;
            a.upperRestWorld = Vector3.Distance(shoulder.position, elbow.position);
            a.lowerRestWorld = Vector3.Distance(elbow.position, wrist.position);
            a.naturalLength = a.upperRestWorld + a.lowerRestWorld;
            a.upperMeshes = CaptureOriginalMeshes(shoulder, elbow);
            a.lowerMeshes = CaptureOriginalMeshes(elbow, wrist);
            string side = shoulder.name.EndsWith("_R", StringComparison.Ordinal) ? "R" : "L";
            a.explicitGrip = FindDescendant(wrist, "SparkGrip_" + side) ??
                             FindDescendant(wrist, "CableGrip_" + side);
            a.thumbTip = FindDescendant(wrist, "ThumbTip_" + side) ??
                         FindDescendant(wrist, "Thumb_" + side);
            a.indexTip = FindDescendant(wrist, "FingerTip0_" + side) ??
                         FindDescendant(wrist, "Finger0_" + side);
            for (int finger = 0; finger < 4; finger++)
            {
                a.gripJoints[finger * 2] = FindDescendant(wrist, "Finger" + finger + "_" + side);
                a.gripJoints[finger * 2 + 1] = FindDescendant(wrist, "FingerTip" + finger + "_" + side);
            }
            a.gripJoints[8] = FindDescendant(wrist, "Thumb_" + side);
            for (int joint = 0; joint < a.gripJoints.Length; joint++)
                if (a.gripJoints[joint]) a.gripHome[joint] = a.gripJoints[joint].localRotation;
            a.mode = ArmMode.Idle;
            a.gripError = 0f;
            a.ready = a.naturalLength > 0.04f;
            return a.ready;
        }

        private static Transform FindDescendant(Transform root, string exactName)
        {
            if (!root) return null;
            Transform[] nodes = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < nodes.Length; i++)
                if (nodes[i] && nodes[i].name == exactName) return nodes[i];
            return null;
        }

        // A dedicated original-rig grip anchor wins. Otherwise use the actual
        // thumb/finger contact midpoint; never use a surrogate hand GameObject.
        private Vector3 GripWorld(Arm a)
        {
            if (a.useIndexTip && a.indexTip) return a.indexTip.position;
            if (a.explicitGrip) return a.explicitGrip.position;
            if (useExistingFingerTips && a.thumbTip && a.indexTip)
                return Vector3.Lerp(a.thumbTip.position, a.indexTip.position, 0.55f);
            return a.wrist.TransformPoint(fallbackGripOffsetLocal);
        }

        internal bool SetNativeGrip(float closure, float diameter, Vector3 aim, ManipulatorSide side = ManipulatorSide.Right)
        {
            Arm arm = arms[(int)side];
            if (!rigReady || !arm.ready || arm.mode == ArmMode.Idle || arm.mode == ArmMode.Retracting) return false;
            arm.nativeGrip = true;
            arm.desiredClosure = Mathf.Clamp01(closure);
            arm.cableDiameter = Mathf.Max(0f, diameter);
            arm.gripAim = aim;
            return arm.thumbTip && arm.indexTip && arm.gripJoints[0] && arm.gripJoints[8];
        }

        internal void SetHeldPartRotation(Quaternion rotation)
        {
            if (IsRightContactActive) arms[0].heldPartRotation = rotation;
        }

        internal void SetHeldPartBody(Collider body, ManipulatorSide side = ManipulatorSide.Right)
        {
            if (IsCinematicGripActive(side)) arms[(int)side].heldPartBody = body;
        }

        internal bool SetPartGrip(float closure, float width)
        {
            if (!SetNativeGrip(closure, width, Vector3.zero)) return false;
            arms[0].spreadForPart = true;
            return true;
        }

        internal void SampleNativeGrip(out float aperture, out float diameter, out float angle,
            out float extension, out float correction, out float retractionError, ManipulatorSide side = ManipulatorSide.Right)
        {
            Arm arm = arms[(int)side];
            aperture = arm.gripAperture;
            diameter = arm.cableDiameter;
            angle = arm.wristError;
            correction = arm.ikCorrection;
            extension = arm.ready ? (Vector3.Distance(arm.shoulder.position, arm.elbow.position) +
                Vector3.Distance(arm.elbow.position, arm.wrist.position)) / Mathf.Max(.001f, arm.naturalLength) : 0f;
            retractionError = arm.ready
                ? Mathf.Max(Vector3.Distance(arm.elbow.localPosition, arm.elbowHomeLocal),
                    Vector3.Distance(arm.wrist.localPosition, arm.wristHomeLocal)) : 0f;
        }

        private static void PoseGrip(Arm arm, float closure)
        {
            for (int joint = 0; joint < arm.gripJoints.Length; joint++)
            {
                Transform bone = arm.gripJoints[joint];
                if (!bone) continue;
                // Native arm artwork uses local X for finger flexion. The
                // ulnar fingers close progressively behind index and thumb.
                float curl = joint == 8 ? 34f : (42f + (joint / 2) * 4f) * (joint % 2 == 0 ? 1f : .8f);
                bone.localRotation = arm.gripHome[joint] * Quaternion.AngleAxis(-curl * closure, Vector3.right);
            }
            Transform thumb = arm.gripJoints[8];
            if (!thumb || !arm.thumbTip || !arm.indexTip || arm.cableDiameter <= 0f) return;
            Vector3 opposition = arm.indexTip.position - arm.thumbTip.position;
            float aperture = opposition.magnitude;
            Vector3 current = arm.thumbTip.position - thumb.position;
            if (aperture <= arm.cableDiameter || current.sqrMagnitude <= .000001f) return;
            Vector3 goal = current + opposition * ((aperture - arm.cableDiameter) * closure / aperture);
            if (goal.sqrMagnitude <= .000001f) return;
            Quaternion oppositionRotation = Quaternion.FromToRotation(current, goal) * thumb.rotation;
            thumb.rotation = Quaternion.RotateTowards(thumb.rotation, oppositionRotation, 18f * closure);
        }

        private void ApplyNativeGrip(Arm arm, float dt)
        {
            arm.closure = Mathf.MoveTowards(arm.closure, arm.desiredClosure, dt / gripTransitionSeconds);
            PoseGrip(arm, arm.closure);
            if (!arm.thumbTip || !arm.indexTip) return;
            float aperture = Vector3.Distance(arm.thumbTip.position, arm.indexTip.position);
            if (arm.spreadForPart)
            {
                float partAperture = arm.cableDiameter + .022f * (1f - arm.closure);
                var thumbJoint = arm.gripJoints[8];
                var indexJoint = arm.gripJoints[0];
                if (thumbJoint && indexJoint && aperture > .0001f)
                {
                    Quaternion thumbStart = thumbJoint.rotation;
                    Quaternion indexStart = indexJoint.rotation;
                    for (int pass = 0; pass < 4; pass++)
                    {
                        Vector3 axis = arm.indexTip.position - arm.thumbTip.position;
                        float difference = partAperture - axis.magnitude;
                        if (difference < .0005f) break;
                        Vector3 outward = axis.normalized;
                        SpreadFinger(thumbJoint, arm.thumbTip, thumbStart, -outward * (.65f * difference));
                        difference = partAperture - Vector3.Distance(arm.thumbTip.position, arm.indexTip.position);
                        if (difference > .0005f)
                            SpreadFinger(indexJoint, arm.indexTip, indexStart, outward * difference);
                    }
                }
                arm.gripAperture = Vector3.Distance(arm.thumbTip.position, arm.indexTip.position);
                return;
            }
            if (aperture < arm.cableDiameter && arm.closure > 0f)
            {
                // Limit opposing distal pivots against the visible lead
                // diameter. The articulated mesh still needs close-up QA.
                float low = 0f, high = arm.closure;
                for (int i = 0; i < 6; i++)
                {
                    float pose = (low + high) * .5f;
                    PoseGrip(arm, pose);
                    if (Vector3.Distance(arm.thumbTip.position, arm.indexTip.position) >= arm.cableDiameter) low = pose;
                    else high = pose;
                }
                PoseGrip(arm, low);
                aperture = Vector3.Distance(arm.thumbTip.position, arm.indexTip.position);
            }
            arm.gripAperture = aperture;
        }

        private static void SpreadFinger(Transform pivot, Transform tip, Quaternion start, Vector3 adjustment)
        {
            if (!pivot || !tip || pivot == tip || adjustment.sqrMagnitude < .00000001f) return;
            Vector3 span = tip.position - pivot.position;
            if (span.sqrMagnitude < .00000001f) return;
            Quaternion target = Quaternion.FromToRotation(span, span + adjustment) * pivot.rotation;
            pivot.rotation = Quaternion.RotateTowards(start, target, 40f);
        }

        private static LimbMesh[] CaptureOriginalMeshes(Transform joint, Transform nextJoint)
        {
            var result = new List<LimbMesh>(4);
            for (int i = 0; i < joint.childCount; i++)
            {
                Transform part = joint.GetChild(i);
                if (part == nextJoint) continue;
                // Only existing mesh objects directly under the limb joint. Never touch fingers or hands.
                if (!part.GetComponent<Renderer>() && !part.GetComponent<MeshFilter>()) continue;
                result.Add(new LimbMesh { transform = part, homeScale = part.localScale });
            }
            return result.ToArray();
        }

        private static Transform DirectChildNamed(Transform parent, string required)
        {
            if (!parent) return null;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name == required) return child;
            }
            return null;
        }

        // Spark's prefab includes multiple LOD/model rig copies. Every existing hand must follow
        // the same target, otherwise the untouched LOD hands appear as extra disconnected hands.
        private void DiscoverOtherOriginalRigs()
        {
            additionalRightRigs.Clear();
            additionalLeftRigs.Clear();
            Transform[] all = character.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform shoulder = all[i];
                bool right = shoulder.name == "Shoulder_R";
                if (!right && shoulder.name != "Shoulder_L") continue;
                Arm primary = arms[right ? 0 : 1];
                if (shoulder == primary.shoulder) continue;
                string suffix = right ? "R" : "L";
                Transform elbow = DirectChildNamed(shoulder, "Elbow_" + suffix);
                Transform wrist = DirectChildNamed(elbow, "Wrist_" + suffix);
                Arm other = new Arm();
                if (SetupActualRig(other, shoulder, elbow, wrist))
                {
                    if (right) additionalRightRigs.Add(other);
                    else additionalLeftRigs.Add(other);
                }
            }
        }

        private bool SafetyAllowsReach()
        {
            if (adaptiveBody && adaptiveBody.Mode == SparkAdaptiveBodyController.BodyMode.EmergencyStop)
            { LastError = "Spark's original arms are held by the emergency stop"; return false; }
            if (executive && executive.ExamMode) { LastError = "Independent exam mode forbids AI-assisted extending"; return false; }
            if (character && character.WarningActive) { LastError = "Spark's character safety warning is active"; return false; }
            return true;
        }

        private static bool WithinLeadEnvelope(Arm arm, Vector3 grip) => !arm.leadSource ||
            (grip - arm.leadSource.position).sqrMagnitude <= arm.maximumLeadSpan * arm.maximumLeadSpan;
        public bool CanReachFrom(Vector3 shoulderWorld, Vector3 targetWorld)
        {
            return CanReachFromInternal(shoulderWorld, targetWorld, null);
        }

        internal bool CanReachCinematicFrom(Vector3 shoulderWorld, Transform contact) =>
            CanReachCinematicFrom(shoulderWorld, contact, Vector3.zero);

        internal bool CanReachCinematicFrom(Vector3 shoulderWorld, Transform contact, Vector3 offset) =>
            contact && contact.gameObject.activeInHierarchy && BindRig() &&
            CanReachFromInternal(shoulderWorld, contact.position + offset, contact);

        internal bool CanPressFrom(Vector3 shoulderWorld, Transform control, Vector3 localPoint, Vector3 offset) =>
            control && control.gameObject.activeInHierarchy && BindRig() && arms[0].indexTip &&
            CanReachFromInternal(shoulderWorld, control.TransformPoint(localPoint) + offset, control);

        internal bool MoveIndexToControl(Transform control, Vector3 localPoint, Vector3 offset, float travelSpeed)
        {
            Arm arm = arms[0];
            if (!BindRig() || arm.mode == ArmMode.Retracting ||
                (arm.mode != ArmMode.Idle && !arm.useIndexTip) ||
                !CanPressFrom(arm.shoulder.position, control, localPoint, offset))
                return false;
            arm.useIndexTip = true;
            arm.indexTravelSpeed = travelSpeed;
            arm.trackedTarget = arm.allowedTerminalContact = control;
            arm.trackedLocalPoint = localPoint;
            arm.trackedWorldOffset = offset;
            arm.goal = control.TransformPoint(localPoint) + offset;
            arm.mode = ArmMode.Extending;
            return true;
        }

        private bool CanReachFromInternal(Vector3 shoulderWorld, Vector3 targetWorld, Transform contact,
            Collider heldBody = null)
        {
            if (!IsFinite(shoulderWorld) || !IsFinite(targetWorld)) { LastError = "Non-finite target position"; return false; }
            Vector3 delta = targetWorld - shoulderWorld;
            float distance = delta.magnitude;
            if (distance > maximumReach + 0.001f) { LastError = "Target exceeds configured telescopic reach"; return false; }
            if (distance < 0.025f) { LastError = "Target intersects shoulder origin"; return false; }
            if (!SafetyAllowsReach()) return false;
            if (!checkArmCollision) { LastError = "Reach available (collision check disabled by user)"; return true; }
            float travel = distance - shoulderClearance - tipClearance;
            if (travel <= 0f) { LastError = "Reach available (near contact)"; return true; }
            Vector3 unit = delta / distance;
            Vector3 origin = shoulderWorld + unit * shoulderClearance;
            int hits = Physics.SphereCastNonAlloc(origin, armCollisionRadius, unit, collisionHits,
                travel, obstructionLayers, QueryTriggerInteraction.Ignore);
            if (hits == collisionHits.Length) { LastError = "Too many obstacles to verify arm clearance"; return false; }
            for (int i = 0; i < hits; i++)
            {
                Collider c = collisionHits[i].collider;
                if (!c || c == heldBody || c.transform.IsChildOf(transform)) continue;
                // Some resistor sockets have a separate, oversized scanner
                // selection box over a disabled mesh. Keep it pickable without
                // treating the invisible envelope as solid arm geometry.
                if (c is BoxCollider && c.TryGetComponent<SparkTerminal>(out _) &&
                    c.TryGetComponent<Scanner3DHoverTarget>(out _) &&
                    c.TryGetComponent<MeshRenderer>(out var pickMesh) && !pickMesh.enabled)
                    continue;
                // Only permit the actual requested terminal's own collider near the last few
                // centimeters. Never ignore a collider obstructing the middle of the arm.
                bool belongsToContact = contact &&
                    (c.transform == contact || c.transform.IsChildOf(contact) || contact.IsChildOf(c.transform));
                float fromGoal = Vector3.Distance(collisionHits[i].point, targetWorld);
                if (belongsToContact && fromGoal <= tipClearance + armCollisionRadius + 0.035f)
                    continue;
                LastError = "Extended arm blocked by " + c.name + " on layer " + LayerMask.LayerToName(c.gameObject.layer);
                return false;
            }
            LastError = "Reach available";
            return true;
        }
        private static bool IsFinite(Vector3 v)
        {
            return !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z) &&
                   !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z);
        }
        public bool CanReachPoint(Vector3 target, ManipulatorSide side = ManipulatorSide.Right)
        {
            if (!BindRig()) return false;
            Arm a = arms[(int)side];
            if (side == ManipulatorSide.Left && !allowLeftArm) return false;
            return CanReachFrom(a.shoulder.position, target);
        }

        public bool TryReach(Vector3 worldTarget, ManipulatorSide side = ManipulatorSide.Right)
        {
            if (!CanReachPoint(worldTarget, side)) return false;
            Arm a = arms[(int)side];
            a.smoothInspection=false; a.inspectionVelocity=0f;
            a.trackedTarget = null;
            a.allowedTerminalContact = null;
            a.goal = worldTarget;
            a.mode = ArmMode.Extending;
            lastAppliedFrame = -1;
            return true;
        }
        public bool TryReachTransform(Transform target, ManipulatorSide side = ManipulatorSide.Right)
        {
            if (!target) { LastError = "No target assigned"; return false; }
            if (GetComponent<SparkNativeWireDirector>() is { Workbench: { } table } && table)
                BindRetractionTable(table);
            return TryReachInspection(target, side, out _);
        }

        internal bool TryGetInspectionPoint(Transform target, ManipulatorSide side, out Vector3 point)
        {
            point = default;
            if (!target || !HasNativeCollisionConfiguration || !BindRig()) return false;
            var arm = arms[(int)side];
            if (arm.mode != ArmMode.Idle || (side == ManipulatorSide.Left && !allowLeftArm)) return false;
            Vector3 up = retractionTable ? retractionTable.transform.up : Vector3.up;
            float top = Vector3.Dot(target.position, up);
            foreach (var part in target.GetComponentsInChildren<Collider>())
            {
                if (!part.enabled || part.isTrigger || (obstructionLayers.value & (1 << part.gameObject.layer)) == 0) continue;
                Bounds bounds = part.bounds;
                float extent = Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z)));
                top = Mathf.Max(top, Vector3.Dot(bounds.center, up) + extent);
            }
            Vector3 toShoulder = Vector3.ProjectOnPlane(arm.shoulder.position - target.position, up).normalized;
            float handMargin = Mathf.Max(.08f, Vector3.Distance(GripWorld(arm), arm.wrist.position)) + 2f * armCollisionRadius;
            Vector3 clear = target.position + up * (top - Vector3.Dot(target.position, up) + handMargin);
            for (int i = 0; i < 6; i++)
            {
                Vector3 candidate = clear + up * (.09f * (i / 2)) + toShoulder * (i % 2 == 0 ? 0f : .08f);
                if (!CanReachFromInternal(arm.shoulder.position, candidate, null)) continue;
                int count = Physics.OverlapSphereNonAlloc(candidate, handMargin, restOverlaps, obstructionLayers, QueryTriggerInteraction.Ignore);
                if (count == restOverlaps.Length) continue;
                bool blocked = false;
                for (int j = 0; j < count; j++)
                    if (restOverlaps[j] && !restOverlaps[j].transform.IsChildOf(transform)) { blocked = true; break; }
                if (blocked) continue;
                point = candidate;
                return true;
            }
            LastError = "No clear original-hand inspection approach above the selected component.";
            return false;
        }

        internal bool TryReachInspection(Transform target, ManipulatorSide side, out Vector3 point,
            bool smoothInspection=false, float visualPitch=0f)
        {
            point=default;
            if(smoothInspection && (float.IsNaN(visualPitch) || float.IsInfinity(visualPitch) || visualPitch<=.0001f))
            { LastError="Inspection visual pitch unavailable."; return false; }
            if (!TryGetInspectionPoint(target, side, out point) || !TryReach(point, side)) return false;
            var arm=arms[(int)side];
            arm.planWithdrawalForReach = true;
            arm.smoothInspection=smoothInspection;
            arm.inspectionPitch=visualPitch;
            arm.inspectionVelocity=0f;
            return true;
        }
        /// <summary>
        /// v18.5: A safe contact probe for the native cinematic executor.
        /// This does not make a wire or edit any circuit state.
        /// A terminal's own contact collider is allowed only near its tip.
        /// </summary>
        public bool CanExtendToCinematicContact(Transform contact,
            ManipulatorSide side = ManipulatorSide.Right, bool requireExtension = true)
        {
            if (!contact || !contact.gameObject.activeInHierarchy)
            { LastError = "Cinematic contact missing or inactive"; return false; }
            if (side == ManipulatorSide.Left && !allowLeftArm)
            { LastError = "Left arm disabled"; return false; }
            if (!BindRig()) return false;
            Arm a = arms[(int)side];
            if (!a.ready || a.mode != ArmMode.Idle)
            { LastError = "Original arm already owned by another action"; return false; }
            float separation = Vector3.Distance(a.shoulder.position, contact.position);
            if (requireExtension && separation <= a.naturalLength + 0.06f)
            { LastError = "Normal arm reach is sufficient; keep walk-first wiring"; return false; }
            return CanReachFromInternal(a.shoulder.position, contact.position, contact);
        }

        /// <summary>
        /// Authorizes extension of the EXISTING wrist and fingertips toward a
        /// native contact. The caller must check IsAtTarget before native attach.
        /// </summary>
        public bool TryReachCinematicContact(Transform contact,
            ManipulatorSide side = ManipulatorSide.Right, bool requireExtension = true)
        {
            if (!CanExtendToCinematicContact(contact, side, requireExtension)) return false;
            Arm a = arms[(int)side];
            a.trackedTarget = contact;
            a.allowedTerminalContact = contact;
            a.goal = contact.position;
            a.gripError = Vector3.Distance(GripWorld(a), a.goal);
            a.mode = ArmMode.Extending;
            lastAppliedFrame = -1;
            LastError = "Reaching with the original hand toward " + contact.name;
            return true;
        }

        internal bool TryReachCinematicGrip(Transform contact, Vector3 offset, ManipulatorSide side = ManipulatorSide.Right)
        {
            if (!contact || !contact.gameObject.activeInHierarchy || side == ManipulatorSide.Left && !allowLeftArm || !BindRig()) return false;
            var arm = arms[(int)side];
            if (!arm.ready || arm.mode != ArmMode.Idle) return false;
            Vector3 point = contact.position + offset;
            if (!CanReachFromInternal(arm.shoulder.position, point, contact)) return false;
            arm.trackedTarget = arm.allowedTerminalContact = contact;
            arm.trackedWorldOffset = offset;
            arm.goal = point;
            arm.gripError = Vector3.Distance(GripWorld(arm), point);
            arm.mode = ArmMode.Extending;
            lastAppliedFrame = -1;
            return true;
        }

        public bool TryReachTerminal(string id, ManipulatorSide side = ManipulatorSide.Right)
        {
            if (!executive || !executive.ActiveLevelManager)
            { LastError = "No active level manager"; return false; }
            var context = SparkAILevelContext.Capture(executive.ActiveLevelManager);
            if (!context.Layout || !context.Layout.SceneBindings)
            { LastError = "Active level has no authored SceneBindings"; return false; }
            if (!context.Layout.SceneBindings.TryGetTerminal(id, out SparkTerminal terminal) || !terminal ||
                !terminal.gameObject.activeInHierarchy)
            { LastError = "Terminal ID not found in active level: " + id; return false; }
            if (GetComponent<SparkNativeWireDirector>() is { Workbench: { } table } && table)
                BindRetractionTable(table);
            if (!TryReachCinematicContact(terminal.transform, side, requireExtension: false)) return false;
            Arm arm = arms[(int)side];
            // Use the original index approach used by panel controls. A pinch
            // centre at a low terminal can put the rest of the hand below it.
            arm.useIndexTip = arm.indexTip;
            arm.planWithdrawalForReach = true;
            return true;
        }
        public bool IsAtTarget(ManipulatorSide side = ManipulatorSide.Right)
        {
            if (!rigReady) return false;
            Arm a = arms[(int)side];
            if (a.mode != ArmMode.Holding && a.mode != ArmMode.Extending) return false;
            float error = Vector3.Distance(GripWorld(a), a.goal);
            a.gripError = error;
            return error <= precisionContactTolerance;
        }
        // Called by the existing cinematic executor before it updates the NATIVE loose cable end.
        /// <summary>
        /// Move the SAME extended hand toward the second native-wire socket.
        /// A contact target is checked against the maximum reach and arm-collision rules.
        /// No object is spawned and no electrical connectivity is modified here.
        /// </summary>
        public bool MoveCinematicGripToContact(Transform contact) => MoveCinematicGripToContact(contact, Vector3.zero, 0f);

        internal bool MoveCinematicGripToContact(Transform contact, Vector3 offset, float travelSpeed, ManipulatorSide side = ManipulatorSide.Right)
        {
            if (!contact || !contact.gameObject.activeInHierarchy)
            { LastError = "Destination contact missing or inactive"; return false; }
            Arm a = arms[(int)side];
            if (!rigReady || !a.ready || (a.mode != ArmMode.Extending && a.mode != ArmMode.Holding))
            { LastError = "The selected original hand has no active grip pose"; return false; }
            if (!WithinLeadEnvelope(a, contact.position + offset))
            {
                LastError = $"Grip target needs {Vector3.Distance(a.leadSource.position, contact.position + offset):F3} m; " +
                    $"the selected lead allows {a.maximumLeadSpan:F3} m including extension.";
                return false;
            }
            if (!CanReachFromInternal(a.shoulder.position, contact.position + offset, contact, a.heldPartBody)) return false;
            a.trackedTarget = contact;
            a.allowedTerminalContact = contact;
            a.trackedWorldOffset = offset;
            a.indexTravelSpeed = travelSpeed;
            a.goal = contact.position + offset;
            a.mode = ArmMode.Extending;
            lastAppliedFrame = -1;
            LastError = "Drawing native wire toward " + contact.name;
            return true;
        }

        public bool CanDrawToCinematicContact(Transform contact) => CanDrawToCinematicContact(contact, Vector3.zero);

        internal bool CanDrawToCinematicContact(Transform contact, Vector3 offset)
        {
            if (!contact || !contact.gameObject.activeInHierarchy || !BindRig()) return false;
            return CanReachFromInternal(arms[0].shoulder.position, contact.position + offset, contact);
        }

        public void FollowCinematicGrip(Vector3 gripWorld)
        {
            if (!rigReady || !IsActive) return;
            Arm a = arms[0];
            if (a.mode == ArmMode.Extending || a.mode == ArmMode.Holding)
            {
                a.trackedTarget = null;
                a.goal = gripWorld;
                a.mode = ArmMode.Extending;
                lastAppliedFrame = -1;
            }
        }
        public void ApplyPoseNow()
        {
            if (!rigReady || lastAppliedFrame == Time.frameCount) return;
            using var profile = PoseMarker.Auto();
            lastAppliedFrame = Time.frameCount;
            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, MaximumPoseStepSeconds);
            PoseTime += dt;
            Apply(arms[0], dt, "R");
            Apply(arms[1], dt, "L");
            if (synchronizeAllRigCopies)
            {
                for (int i = 0; i < additionalRightRigs.Count; i++)
                    ApplySiblingRig(additionalRightRigs[i], arms[0], dt, "R");
                for (int i = 0; i < additionalLeftRigs.Count; i++)
                    ApplySiblingRig(additionalLeftRigs[i], arms[1], dt, "L");
            }
            RefreshMechanicalStages(dt);
        }

        private void ApplySiblingRig(Arm sibling, Arm source, float dt, string side)
        {
            if (source.mode == ArmMode.Idle)
            {
                if (sibling.mode != ArmMode.Idle) Retract(sibling, true);
                return;
            }
            sibling.goal = source.goal;
            sibling.trackedTarget = source.trackedTarget;
            sibling.trackedLocalPoint = source.trackedLocalPoint;
            sibling.trackedWorldOffset = source.trackedWorldOffset;
            sibling.useIndexTip = source.useIndexTip;
            sibling.indexTravelSpeed = source.indexTravelSpeed;
            sibling.nativeGrip = source.nativeGrip;
            sibling.desiredClosure = source.desiredClosure;
            sibling.cableDiameter = source.cableDiameter;
            sibling.gripAim = source.gripAim;
            sibling.heldPartRotation = source.heldPartRotation;
            sibling.spreadForPart = source.spreadForPart;
            sibling.heldPartBody = source.heldPartBody;
            sibling.allowedTerminalContact = source.allowedTerminalContact;
            // Use each LOD's actual original wrist/mesh, never spawn a replacement hand.
            if (source.mode == ArmMode.Retracting)
            {
                if (sibling.mode != ArmMode.Retracting)
                {
                    sibling.planWithdrawalForReach = source.usePlannedWithdrawal;
                    sibling.allowedTerminalContact = source.releaseContact;
                    Retract(sibling, false);
                }
            }
            else if (sibling.mode == ArmMode.Idle || sibling.mode == ArmMode.Retracting)
                sibling.mode = ArmMode.Extending;
            // LOD motion is presentation. Do not let its independent probe overwrite
            // the authoritative original hand's recovery result.
            string primaryStatus = LastError;
            Apply(sibling, dt, side);
            LastError = primaryStatus;
        }
        // The native wire system remains authoritative. This controller only
        // drives original wrist and mechanical sleeves after character animation.
        private void LateUpdate() { ApplyPoseNow(); }

        private void Apply(Arm a, float dt, string side)
        {
            if (!a.ready || !a.shoulder || !a.elbow || !a.wrist || a.mode == ArmMode.Idle) return;
            if (a.mode == ArmMode.Retracting)
            {
                ApplyRetraction(a, dt);
                return;
            }
            if (a.trackedTarget)
            {
                a.goal = a.trackedTarget.TransformPoint(a.trackedLocalPoint) + a.trackedWorldOffset;
                if (!CanReachFromInternal(a.shoulder.position, a.goal, a.allowedTerminalContact, a.heldPartBody))
                { Retract(a, false); return; }
            }
            if (!SafetyAllowsReach() || (checkArmCollision &&
                !CanReachFromInternal(a.shoulder.position, a.goal, a.allowedTerminalContact, a.heldPartBody)))
            { Retract(a, false); return; }
            if (a.nativeGrip) ApplyNativeGrip(a, dt);
            // The original hand/finger contact drives the end effector; the wrist
            // is translated by the difference between grip and target. This fixes
            // the v18.2 false success where the wrist was close but fingers were not.
            float speed = a.indexTravelSpeed > 0f ? Mathf.Min(extensionSpeed, a.indexTravelSpeed) : extensionSpeed;
            // Keep the original maximum distance per pose sample. Explicit
            // contact strokes and the existing retraction use their own pace.
            float travelTime = FasterBoardTravel && side == "R" && a.indexTravelSpeed <= 0f
                ? Mathf.Min(MaximumPoseStepSeconds, dt * 1.25f)
                : dt;
            float step = Mathf.Max(0f, speed * travelTime);
            Vector3 previousGrip = a.hasGripSample ? a.lastGripWorld : GripWorld(a);
            Vector3 target = a.nativeGrip && a.trackedTarget ? ContactTargetAroundShoulder(a, previousGrip) : a.goal;
            Quaternion inspectionWristStart=a.wrist.rotation;
            if(a.smoothInspection)
                step=InspectionTravelStep(a,speed,Mathf.Min(dt,.05f),Vector3.Distance(previousGrip,target));
            Vector3 nextGrip = Vector3.MoveTowards(previousGrip, target, step);
            if (!WithinLeadEnvelope(a, nextGrip))
            {
                LastError = $"The original grip needs {Vector3.Distance(a.leadSource.position, nextGrip):F3} m; " +
                    $"the selected lead allows {a.maximumLeadSpan:F3} m including extension.";
                Retract(a, false);
                return;
            }
            Vector3 desiredWrist = a.wrist.position + (nextGrip - GripWorld(a));
            Vector3 displacement = desiredWrist - a.shoulder.position;
            float distance = displacement.magnitude;
            if (distance < 0.04f || !IsFinite(a.goal) || !IsFinite(desiredWrist))
            {
                LastError = distance < .04f ? "Wrist motion entered the original shoulder joint clearance." :
                    "The original hand pose became non-finite.";
                Retract(a, false);
                return;
            }
            Vector3 dir = displacement / distance;
            float bend = Mathf.Min(elbowBend, distance * 0.08f);
            Vector3 pole = Vector3.ProjectOnPlane(-transform.up, dir).normalized;
            if (pole.sqrMagnitude < 0.01f)
                pole = Vector3.ProjectOnPlane(transform.right, dir).normalized;
            if (a.nativeGrip)
            {
                Vector3 oldPole = Vector3.ProjectOnPlane(a.elbowPole, dir).normalized;
                if (oldPole.sqrMagnitude > .01f)
                {
                    if (Vector3.Dot(pole, oldPole) < 0f) pole = -pole;
                    pole = Vector3.Slerp(oldPole, pole, 1f - Mathf.Exp(-8f * dt)).normalized;
                }
                a.elbowPole = pole;
            }
            Vector3 elbowGoal = a.shoulder.position +
                dir * (distance * elbowFraction) + pole * bend;
            Vector3 previousUpper = a.elbow.position - a.shoulder.position;
            Vector3 aimedUpper = elbowGoal - a.shoulder.position;
            if (previousUpper.sqrMagnitude > 0.00001f && aimedUpper.sqrMagnitude > 0.00001f)
                a.shoulder.rotation = Quaternion.FromToRotation(previousUpper, aimedUpper) * a.shoulder.rotation;
            a.elbow.position = Vector3.MoveTowards(a.elbow.position, elbowGoal, step);
            Vector3 previousLower = a.wrist.position - a.elbow.position;
            Vector3 aimedLower = desiredWrist - a.elbow.position;
            if (previousLower.sqrMagnitude > 0.00001f && aimedLower.sqrMagnitude > 0.00001f)
                a.elbow.rotation = Quaternion.FromToRotation(previousLower, aimedLower) * a.elbow.rotation;
            // v18.4: Shoulder and elbow rotation have changed the grip's world offset.
            // Recalculate the wrist goal *after* those joint moves. A pre-rotation
            // goal was responsible for residual gaps such as the observed 0.031m.
            Vector3 postRotationGripOffset = GripWorld(a) - a.wrist.position;
            Vector3 correctedWristGoal = nextGrip - postRotationGripOffset;
            if (!IsFinite(correctedWristGoal)) { Retract(a, false); return; }
            // Joint rotations also move the wrist through its parent chain.
            // Clamp the fingertip trajectory once, then compensate that motion.
            a.wrist.position = correctedWristGoal;
            if (a.nativeGrip)
            {
                Quaternion basis = a.hasWristSample ? a.lastWrist : a.wrist.rotation;
                Vector3 palm = a.wrist.InverseTransformDirection(GripWorld(a) - a.wrist.position);
                Vector3 aim = a.gripAim.sqrMagnitude > .001f ? a.gripAim : nextGrip - a.shoulder.position;
                if (palm.sqrMagnitude > .000001f && aim.sqrMagnitude > .000001f)
                {
                    Quaternion desired = a.heldPartRotation ?? Quaternion.FromToRotation(basis * palm, aim) * basis;
                    a.wrist.rotation = Quaternion.RotateTowards(basis, desired, gripWristSpeed * dt);
                    a.wristError = Vector3.Angle(a.wrist.rotation * palm, aim);
                    a.lastWrist = a.wrist.rotation;
                    a.hasWristSample = true;
                }
            }
            if (!a.heldPartRotation.HasValue && (alignWristTowardContact || a.useIndexTip) && a.trackedTarget)
            {
                Vector3 handDirection = GripWorld(a) - a.wrist.position;
                Vector3 targetDirection = a.useIndexTip ? -transform.up : a.goal - a.wrist.position;
                if (handDirection.sqrMagnitude > 0.00001f && targetDirection.sqrMagnitude > 0.00001f)
                {
                    Quaternion desired = Quaternion.FromToRotation(handDirection, targetDirection) * a.wrist.rotation;
                    a.wrist.rotation = Quaternion.Slerp(a.wrist.rotation, desired,
                        Mathf.Clamp01(handAlignmentSpeed * dt));
                }
            }
            if(a.smoothInspection)
                a.wrist.rotation=Quaternion.RotateTowards(inspectionWristStart,a.wrist.rotation,150f*Mathf.Min(dt,.05f));
            Vector3 correction = nextGrip - GripWorld(a);
            a.ikCorrection = correction.magnitude;
            a.wrist.position += correction;
            if (a.nativeGrip)
            {
                // Wrist rotation changes the finger offset after the trajectory
                // check. Keep that correction outside the physical shoulder.
                Vector3 clearanceOffset = a.wrist.position - a.shoulder.position;
                const float correctedClearance = .05f;
                if (clearanceOffset.sqrMagnitude < correctedClearance * correctedClearance)
                {
                    Vector3 safeWrist = a.shoulder.position +
                        (clearanceOffset.sqrMagnitude > .000001f ? clearanceOffset.normalized : dir) * correctedClearance;
                    Vector3 safeGrip = GripWorld(a) + safeWrist - a.wrist.position;
                    if (!WithinLeadEnvelope(a, safeGrip))
                    {
                        // Retain the previously verified fingertip sample when this
                        // correction would take the attached lead beyond its reach.
                        a.wrist.position += previousGrip - GripWorld(a);
                        LastError = "No wrist correction fits both the shoulder clearance and the attached lead.";
                        Retract(a, false);
                        return;
                    }
                    if (!CanReachFromInternal(a.shoulder.position, safeGrip, a.allowedTerminalContact, a.heldPartBody))
                    { Retract(a, false); return; }
                    a.wrist.position = safeWrist;
                }
            }
            Vector3 measuredGrip = GripWorld(a);
            a.lastGripWorld = measuredGrip;
            a.hasGripSample = true;
            a.gripError = Vector3.Distance(measuredGrip, a.goal);
            // Only claim fingertip contact within the authored precision tolerance.
            a.mode = a.gripError <= precisionContactTolerance
                ? ArmMode.Holding : ArmMode.Extending;
            UpdateOriginalLimbMeshes(a);
        }

        private Vector3 ContactTargetAroundShoulder(Arm arm, Vector3 grip)
        {
            Vector3 target = arm.goal;
            Vector3 shoulder = arm.shoulder.position;
            Vector3 offset = GripWorld(arm) - arm.wrist.position;
            Vector3 from = grip - offset;
            Vector3 to = arm.goal - offset;
            const float clearance = .065f;
            if (DistanceToSegmentSquared(shoulder, from, to) >= clearance * clearance) return target;

            Vector3 direction = (to - from).normalized;
            if (direction.sqrMagnitude < .5f || (to - shoulder).sqrMagnitude < clearance * clearance)
                return target;
            Vector3 startRadius = from - shoulder;
            if (startRadius.sqrMagnitude < clearance * clearance && startRadius.sqrMagnitude > .000001f)
            {
                // A changing finger offset can put the current commanded wrist
                // inside the preferred margin. Retreat radially before the turn.
                Vector3 retreat = shoulder + startRadius.normalized * .14f + offset;
                if (WithinLeadEnvelope(arm, retreat) &&
                    CanReachFromInternal(shoulder, retreat, arm.allowedTerminalContact, arm.heldPartBody)) return retreat;
            }
            Vector3 side = Vector3.ProjectOnPlane(transform.up, direction).normalized;
            if (side.sqrMagnitude < .5f) side = Vector3.ProjectOnPlane(transform.right, direction).normalized;
            float best = float.PositiveInfinity;
            for (int i = 0; i < 8; i++)
            {
                Vector3 radial = Quaternion.AngleAxis(i * 45f, direction) * side;
                Vector3 wrist = shoulder + radial * .16f;
                if (DistanceToSegmentSquared(shoulder, from, wrist) < clearance * clearance ||
                    DistanceToSegmentSquared(shoulder, wrist, to) < clearance * clearance) continue;
                Vector3 hand = wrist + offset;
                float route = Vector3.Distance(from, wrist) + Vector3.Distance(wrist, to);
                if (route >= best || !WithinLeadEnvelope(arm, hand) ||
                    !CanReachFromInternal(shoulder, hand, arm.allowedTerminalContact, arm.heldPartBody)) continue;
                best = route;
                target = hand;
            }
            // A tight proposed detour may be unsuitable. The ordinary native
            // target and per-pose shoulder clearance still apply in that case.
            return target;
        }

        private static float DistanceToSegmentSquared(Vector3 point, Vector3 from, Vector3 to)
        {
            Vector3 direction = to - from;
            float length = direction.sqrMagnitude;
            float t = length > .000001f ? Mathf.Clamp01(Vector3.Dot(point - from, direction) / length) : 0f;
            return (point - (from + direction * t)).sqrMagnitude;
        }

        internal void BindRetractionTable(SparkWorkbenchNavigation workbench)
        {
            if (workbench && workbench.TryGetTabletop(out var table)) retractionTable = table;
        }

        internal void ResetRetractionAudit()
        {
            CompletedRightRetractions = TableRetractionSamples = TableRetractionPenetrations = 0;
            MinimumRetractionClearance = float.PositiveInfinity;
        }

        internal void PlanCurrentRightWithdrawal()
        {
            var arm = arms[(int)ManipulatorSide.Right];
            if (arm.mode is ArmMode.Extending or ArmMode.Holding)
                arm.planWithdrawalForReach = true;
        }

        internal bool RetractAfterFixedReach(Transform contact)
        {
            if (!BindRig() || !IsRightArmResting || !contact) return false;
            var arm = arms[0];
            arm.mode = ArmMode.Holding;
            arm.allowedTerminalContact = contact;
            RetractRight();
            return arm.mode == ArmMode.Retracting;
        }

        private void ApplyRetraction(Arm arm, float dt)
        {
            // World-space joint translations are independent of parent rotation.
            // Rotating a still-extended local link can swing its wrist metres.
            var parent = arm.shoulder.parent;
            Matrix4x4 elbowHome = ElbowRestMatrix(arm);
            Vector3 elbowGoal = elbowHome.GetColumn(3);
            Vector3 wristGoal = elbowHome.MultiplyPoint3x4(arm.wristHomeLocal);
            Vector3 elbowStart = arm.elbow.position;
            Vector3 wristStart = arm.wrist.position;
            Vector3 shoulder = arm.shoulder.position;
            Quaternion shoulderStart = arm.shoulder.rotation;
            Quaternion elbowRotationStart = arm.elbow.rotation;
            Quaternion wristRotationStart = arm.wrist.rotation;
            Quaternion shoulderGoal = parent.rotation * arm.shoulderHomeRotation;
            Quaternion elbowRotationGoal = shoulderGoal * arm.elbowHomeRotation;
            Quaternion wristRotationGoal = elbowRotationGoal * arm.wristHomeRotation;
            float step = retractionSpeed * dt;
            float angularStep = 240f * dt;
            if(arm.smoothInspection)
            {
                float remaining=arm.hasRetreatWaypoint?Vector3.Distance(wristStart,arm.retreatWaypoint):
                    Mathf.Max(Vector3.Distance(wristStart,wristGoal),Vector3.Distance(elbowStart,elbowGoal));
                step=InspectionTravelStep(arm,retractionSpeed,Mathf.Min(dt,.05f),remaining);
                angularStep=150f*Mathf.Min(dt,.05f);
            }
            Quaternion wristRotation = Quaternion.RotateTowards(wristRotationStart, wristRotationGoal, angularStep);
            Vector3 thumbStart = arm.thumbTip ? arm.thumbTip.position : wristStart;
            Vector3 indexStart = arm.indexTip ? arm.indexTip.position : wristStart;
            Quaternion wristDelta = wristRotation * Quaternion.Inverse(wristRotationStart);
            Vector3 obstructionNormal = Vector3.zero;
            Vector3 up = retractionTable ? retractionTable.transform.up : Vector3.up;
            bool audit = arm == arms[0] && retractionTable;
            if (audit) RecordRetractionClearance(arm, arm.shoulder.position, elbowStart, wristStart, thumbStart, indexStart);

            bool TryStep(Vector3 elbow, Vector3 wrist, Quaternion rotation)
            {
                Quaternion delta = rotation == wristRotation ? wristDelta :
                    rotation * Quaternion.Inverse(wristRotationStart);
                Vector3 thumb = wrist + delta * (thumbStart - wristStart);
                Vector3 index = wrist + delta * (indexStart - wristStart);
                // Joint axes sweep inside the convex hull of the old and new
                // segment endpoints. The tip margin also bounds the rotation arc.
                float tipMargin = Mathf.Max((thumbStart - wristStart).magnitude, (indexStart - wristStart).magnitude) *
                    (1f - Mathf.Cos(Quaternion.Angle(wristRotationStart, rotation) * Mathf.Deg2Rad * .5f));
                if (TableClearance(shoulder, elbow, wrist, thumb, index) < tipMargin)
                { LastError = $"Retraction candidate crosses tabletop clearance at wrist {wrist:F3}."; return false; }
                if (!Probe(elbowStart, elbow, out obstructionNormal) ||
                    !Probe(wristStart, wrist, out obstructionNormal) ||
                    !Probe(thumbStart, thumb, out obstructionNormal) ||
                    !Probe(indexStart, index, out obstructionNormal)) return false;
                arm.shoulder.rotation = Quaternion.RotateTowards(shoulderStart, shoulderGoal, angularStep);
                arm.elbow.SetPositionAndRotation(elbow, Quaternion.RotateTowards(elbowRotationStart, elbowRotationGoal, angularStep));
                arm.wrist.SetPositionAndRotation(wrist, rotation);
                if (HasArmTableOverlap(arm))
                {
                    arm.shoulder.rotation = shoulderStart;
                    arm.elbow.SetPositionAndRotation(elbowStart, elbowRotationStart);
                    arm.wrist.SetPositionAndRotation(wristStart, wristRotationStart);
                    LastError = "An original arm collider overlaps the live tabletop.";
                    return false;
                }
                return true;
            }

            if (arm.usePlannedWithdrawal && !arm.checkedRetractionPlan)
            {
                arm.checkedRetractionPlan = true;
                if (Sweep(elbowStart, wristStart, elbowGoal, wristGoal, true)) arm.pairedRetreat = true;
                else if (TryPlanWithdrawal(up, out var first, out var firstElbow, out var second, out var secondElbow))
                    SetPairedDetour(first, firstElbow, second, secondElbow);
            }

            var nextElbow = arm.hasRetreatElbowWaypoint
                ? Vector3.MoveTowards(elbowStart, arm.retreatElbowWaypoint, step)
                : arm.hasRetreatWaypoint ? elbowStart : Vector3.MoveTowards(elbowStart, elbowGoal, step);
            var nextWrist = Vector3.MoveTowards(wristStart, arm.hasRetreatWaypoint ? arm.retreatWaypoint : wristGoal, step);
            if (arm.pairedRetreat)
            {
                Vector3 elbowEnd = arm.hasRetreatWaypoint ? arm.retreatElbowWaypoint : elbowGoal;
                Vector3 wristEnd = arm.hasRetreatWaypoint ? arm.retreatWaypoint : wristGoal;
                float rotationFraction = 1f;
                float angle = Quaternion.Angle(wristRotationStart, wristRotationGoal);
                if (!arm.hasRetreatWaypoint && angle > angularStep) rotationFraction = angularStep / angle;
                float progress = PairStep(elbowEnd, wristEnd, out nextElbow, out nextWrist, rotationFraction);
                if (!arm.hasRetreatWaypoint)
                {
                    wristRotation = Quaternion.Slerp(wristRotationStart, wristRotationGoal, progress);
                    wristDelta = wristRotation * Quaternion.Inverse(wristRotationStart);
                }
            }
            bool advanced = TryStep(nextElbow, nextWrist, arm.hasRetreatWaypoint ? wristRotationStart : wristRotation);
            if (!advanced && !arm.hasRetreatWaypoint && (nextWrist - wristStart).sqrMagnitude > .000001f &&
                Quaternion.Angle(wristRotation, wristRotationStart) > .1f)
            {
                // Withdraw the fingers without turning into the side of a
                // pin. The rest rotation can follow outside the fixture.
                advanced = TryStep(nextElbow, nextWrist, wristRotationStart);
            }
            if (!advanced && !arm.hasRetreatWaypoint && obstructionNormal.sqrMagnitude > .5f)
            {
                // Preserve motion towards rest along the obstacle face while
                // the hand clears its edge. All four probes still sweep.
                Vector3 tangent = Vector3.ProjectOnPlane(nextWrist - wristStart, obstructionNormal);
                if (tangent.sqrMagnitude > .000001f)
                    advanced = TryStep(elbowStart, wristStart + tangent, wristRotationStart);
            }
            if (!advanced)
            {
                arm.hasRetreatWaypoint = false;
                arm.hasRetreatContinuation = false;
                arm.hasRetreatElbowWaypoint = false;
                arm.pairedRetreat = false;
                Vector3 side = Vector3.ProjectOnPlane(wristGoal - wristStart, up).normalized;
                if (side.sqrMagnitude < .5f) side = Vector3.ProjectOnPlane(transform.right, up).normalized;
                Vector3 away = obstructionNormal.normalized;
                if (arm.retreatDetours >= 4)
                {
                    LastError += $" The bounded detour search reached its limit at wrist {wristStart:F3}.";
                    return;
                }
                if (arm.usePlannedWithdrawal &&
                    TryPlanWithdrawal(up, out var first, out var firstElbow, out var second, out var secondElbow))
                {
                    PairStep(firstElbow, first, out var elbow, out var wrist);
                    if (TryStep(elbow, wrist, wristRotationStart))
                        SetPairedDetour(first, firstElbow, second, secondElbow);
                }
                if (!arm.hasRetreatWaypoint && arm.usePlannedWithdrawal && Vector3.Dot(obstructionNormal, up) > .5f)
                {
                    // If the fingertips are touching the top face, clear them before
                    // folding the elbow. Lifting only the elbow leaves the same tip blocked.
                    Vector3 wristExit = wristStart + up * .12f;
                    if (ClearWithdrawal(wristExit) &&
                        TryStep(elbowStart, Vector3.MoveTowards(wristStart, wristExit, step), wristRotationStart))
                    {
                        arm.retreatWaypoint = wristExit;
                        arm.hasRetreatWaypoint = true;
                        arm.retreatDetours++;
                        if (arm == arms[0])
                            Debug.Log($"[Spark board motion] Clearing the top face via the original wrist at {wristExit:F3}.", this);
                    }
                    else
                    {
                        Vector3 raised = elbowStart + up * .16f;
                        if (Probe(elbowStart, raised, out _) &&
                            TryStep(Vector3.MoveTowards(elbowStart, raised, step), wristStart, wristRotationStart))
                        {
                            arm.retreatElbowWaypoint = raised;
                            arm.hasRetreatElbowWaypoint = true;
                            arm.retreatWaypoint = wristStart;
                            arm.hasRetreatWaypoint = true;
                            arm.retreatDetours++;
                            if (arm == arms[0])
                                Debug.Log($"[Spark board motion] Raising the original elbow to {raised:F3} before folding.", this);
                        }
                    }
                }
                // Prefer lifting above the fixture. A horizontal retreat can
                // leave a housing between the hand and its resting pose.
                // An overhanging pin may instead require a shallow descent
                // while clearing its edge. The tabletop sweep still applies.
                int candidateCount = Vector3.Dot(away, up) < -.5f ? 27 : 19;
                for (int candidate = 0; !arm.hasRetreatWaypoint && candidate < candidateCount; candidate++)
                {
                    Vector3 direction = candidate switch
                    {
                        0 => up,
                        1 => (away + up).normalized,
                        2 => away,
                        _ => (Quaternion.AngleAxis(((candidate - 3) % 8) * 45f, up) * side +
                            (candidate >= 19 ? -.12f : candidate >= 11 ? .6f : 0f) * up).normalized
                    };
                    if (direction.sqrMagnitude < .5f) continue;
                    Vector3 end = wristStart + direction * .22f;
                    if (!ClearWithdrawal(end))
                    {
                        // A shallow exit can fit between a pin and the table
                        // when a normal clearance step cannot.
                        end = wristStart + direction * .085f;
                        if (!ClearWithdrawal(end)) continue;
                    }
                    if (!TryStep(elbowStart, Vector3.MoveTowards(wristStart, end, step), wristRotationStart)) continue;
                    arm.retreatWaypoint = end;
                    arm.hasRetreatWaypoint = true;
                    arm.retreatDetours++;
                    break;
                }
                if (!arm.hasRetreatWaypoint)
                    return;
            }
            if (arm.hasRetreatElbowWaypoint && (arm.elbow.position - arm.retreatElbowWaypoint).sqrMagnitude < .000004f)
                arm.hasRetreatElbowWaypoint = false;
            if (arm.hasRetreatWaypoint && !arm.hasRetreatElbowWaypoint &&
                (!arm.pairedRetreat || (arm.elbow.position - arm.retreatElbowWaypoint).sqrMagnitude < .000004f) &&
                (arm.wrist.position - arm.retreatWaypoint).sqrMagnitude < .000004f)
            {
                arm.hasRetreatWaypoint = arm.hasRetreatContinuation;
                arm.retreatWaypoint = arm.retreatContinuation;
                arm.retreatElbowWaypoint = arm.retreatContinuationElbow;
                arm.hasRetreatContinuation = false;
            }
            if (audit) RecordRetractionClearance(arm, arm.shoulder.position, arm.elbow.position,
                arm.wrist.position, arm.thumbTip ? arm.thumbTip.position : arm.wrist.position,
                arm.indexTip ? arm.indexTip.position : arm.wrist.position);
            if ((arm.elbow.position - elbowGoal).sqrMagnitude < .000001f &&
                (arm.wrist.position - wristGoal).sqrMagnitude < .000001f &&
                Quaternion.Angle(arm.shoulder.rotation, shoulderGoal) < .1f &&
                Quaternion.Angle(arm.elbow.rotation, elbowRotationGoal) < .1f &&
                Quaternion.Angle(arm.wrist.rotation, wristRotationGoal) < .1f)
            {
                arm.shoulder.localRotation = arm.shoulderHomeRotation;
                arm.elbow.SetLocalPositionAndRotation(arm.elbowHomeLocal, arm.elbowHomeRotation);
                arm.wrist.SetLocalPositionAndRotation(arm.wristHomeLocal, arm.wristHomeRotation);
                arm.mode = ArmMode.Idle;
                arm.smoothInspection=false; arm.inspectionVelocity=0f;
                arm.gripError = 0f;
                arm.releaseContact = null;
                if (audit) CompletedRightRetractions++;
                RestoreOriginalLimbMeshes(arm);
            }
            else UpdateOriginalLimbMeshes(arm);

            void SetPairedDetour(Vector3 first, Vector3 firstElbow, Vector3 second, Vector3 secondElbow)
            {
                arm.retreatWaypoint = first;
                arm.retreatElbowWaypoint = firstElbow;
                arm.retreatContinuation = second;
                arm.retreatContinuationElbow = secondElbow;
                arm.pairedRetreat = arm.hasRetreatContinuation = arm.hasRetreatWaypoint = true;
                arm.retreatDetours++;
                Debug.Log($"[Spark board motion] Planned original-arm withdrawal via wrist {first:F3}, {second:F3}; elbow {firstElbow:F3}, {secondElbow:F3}.", this);
            }

            float PairStep(Vector3 elbowEnd, Vector3 wristEnd, out Vector3 elbow, out Vector3 wrist, float maxFraction = 1f)
            {
                float distance = Mathf.Max(Vector3.Distance(elbowStart, elbowEnd), Vector3.Distance(wristStart, wristEnd));
                float fraction = Mathf.Min(maxFraction, distance > step ? step / distance : 1f);
                elbow = Vector3.Lerp(elbowStart, elbowEnd, fraction);
                wrist = Vector3.Lerp(wristStart, wristEnd, fraction);
                return fraction;
            }

            bool TryPlanWithdrawal(Vector3 up, out Vector3 first, out Vector3 firstElbow,
                out Vector3 second, out Vector3 secondElbow)
            {
                first = firstElbow = second = secondElbow = default;
                Vector3 travel = Vector3.ProjectOnPlane(wristGoal - wristStart, up);
                Vector3 side = Vector3.Cross(up, travel.sqrMagnitude > .001f ? travel.normalized : transform.forward).normalized;
                float best = float.PositiveInfinity;
                for (int i = 0; i < 50; i++)
                {
                    float rise = .14f + (i % 25 / 5) * .15f;
                    float offset = (i % 5) switch { 1 => .15f, 2 => -.15f, 3 => .30f, 4 => -.30f, _ => 0f };
                    Vector3 lift = wristStart + up * rise + side * offset;
                    float bridgeHeight = Mathf.Max(Vector3.Dot(wristStart, up), Vector3.Dot(wristGoal, up)) + rise;
                    Vector3 overHome = wristGoal + up * (bridgeHeight - Vector3.Dot(wristGoal, up)) + side * offset;
                    float elbowLift = i < 25 ? 0f : rise * .65f;
                    Vector3 liftedElbow = elbowStart + up * elbowLift;
                    Vector3 elbowBridge = i < 25 ? liftedElbow : elbowGoal + up * elbowLift;
                    float cost = Vector3.Distance(wristStart, lift) + Vector3.Distance(lift, overHome) +
                        Vector3.Distance(overHome, wristGoal) + elbowLift;
                    if (cost >= best || !Sweep(elbowStart, wristStart, liftedElbow, lift, false) ||
                        !Sweep(liftedElbow, lift, elbowBridge, overHome, false) ||
                        !Sweep(elbowBridge, overHome, elbowGoal, wristGoal, true)) continue;
                    first = lift;
                    firstElbow = liftedElbow;
                    second = overHome;
                    secondElbow = elbowBridge;
                    best = cost;
                }
                return !float.IsPositiveInfinity(best);
            }

            bool Sweep(Vector3 fromElbow, Vector3 fromWrist, Vector3 toElbow, Vector3 toWrist, bool returnHome)
            {
                Vector3 thumbOffset = thumbStart - wristStart, indexOffset = indexStart - wristStart;
                Vector3 priorElbow = fromElbow, priorWrist = fromWrist;
                Vector3 priorThumb = fromWrist + thumbOffset, priorIndex = fromWrist + indexOffset;
                int samples = returnHome ? 8 : 1;
                for (int i = 1; i <= samples; i++)
                {
                    float progress = (float)i / samples;
                    Vector3 elbow = Vector3.Lerp(fromElbow, toElbow, progress);
                    Vector3 wrist = Vector3.Lerp(fromWrist, toWrist, progress);
                    Quaternion delta = returnHome ? Quaternion.Slerp(Quaternion.identity,
                        wristRotationGoal * Quaternion.Inverse(wristRotationStart), progress) : Quaternion.identity;
                    Vector3 thumb = wrist + delta * thumbOffset, index = wrist + delta * indexOffset;
                    if (Vector3.Distance(shoulder, elbow) + Vector3.Distance(elbow, wrist) >
                        Mathf.Max(maximumReach, Vector3.Distance(shoulder, elbowStart) + Vector3.Distance(elbowStart, wristStart)) ||
                        TableClearance(shoulder, elbow, wrist, thumb, index) < 0f ||
                        !Probe(priorElbow, elbow, out _) ||
                        !Probe(priorWrist, wrist, out _) ||
                        !Probe(priorThumb, thumb, out _) ||
                        !Probe(priorIndex, index, out _)) return false;
                    priorElbow = elbow;
                    priorWrist = wrist;
                    priorThumb = thumb;
                    priorIndex = index;
                }
                return true;
            }

            bool ClearWithdrawal(Vector3 end)
            {
                Vector3 translation = end - wristStart;
                Vector3 thumb = thumbStart + translation;
                Vector3 index = indexStart + translation;
                return TableClearance(shoulder, elbowStart, end, thumb, index) >= 0f &&
                    Probe(wristStart, end, out _) &&
                    Probe(thumbStart, thumb, out _) &&
                    Probe(indexStart, index, out _);
            }

            bool Probe(Vector3 start, Vector3 end, out Vector3 normal) =>
                RetreatPointClear(start, end, arm.releaseContact, arm.usePlannedWithdrawal, out normal);
        }

        private static Matrix4x4 ElbowRestMatrix(Arm arm) =>
            arm.shoulder.parent.localToWorldMatrix * Matrix4x4.TRS(
                arm.shoulder.localPosition, arm.shoulderHomeRotation, arm.shoulder.localScale) * Matrix4x4.TRS(
                arm.elbowHomeLocal, arm.elbowHomeRotation, arm.elbow.localScale);

        internal bool CanRestRightAt(Vector3 stance, Quaternion facing)
        {
            if (!BindRig()) return false;
            if (!HasNativeCollisionConfiguration)
            { LastError = "Native collision is required to check the original arm's resting pose."; return false; }
            Arm arm = arms[0];
            Matrix4x4 elbow = ElbowRestMatrix(arm);
            Matrix4x4 wrist = elbow * Matrix4x4.TRS(arm.wristHomeLocal, arm.wristHomeRotation, arm.wrist.localScale);
            Quaternion delta = facing * Quaternion.Inverse(transform.rotation);
            Vector3 Predict(Vector3 point) => stance + delta * (point - transform.position);
            Vector3 wristPoint = Predict(wrist.GetColumn(3));
            Vector3 elbowPoint = Predict(elbow.GetColumn(3));
            Vector3 thumb = arm.thumbTip ? Predict(wrist.MultiplyPoint3x4(arm.wrist.InverseTransformPoint(arm.thumbTip.position))) : wristPoint;
            Vector3 index = arm.indexTip ? Predict(wrist.MultiplyPoint3x4(arm.wrist.InverseTransformPoint(arm.indexTip.position))) : wristPoint;
            float clearance = TableClearance(Predict(arm.shoulder.position), elbowPoint, wristPoint, thumb, index);
            if (clearance < 0f)
            {
                LastError = $"The original resting arm would cross the tabletop by {-clearance:F4} m at stance {stance:F3}.";
                return false;
            }
            return Clear(elbowPoint) && Clear(wristPoint) && Clear(thumb) && Clear(index);

            bool Clear(Vector3 point)
            {
                int count = Physics.OverlapSphereNonAlloc(point, armCollisionRadius, restOverlaps, obstructionLayers,
                    QueryTriggerInteraction.Ignore);
                if (count == restOverlaps.Length)
                { LastError = "Too many colliders to verify the original arm's resting pose."; return false; }
                for (int i = 0; i < count; i++)
                {
                    var collider = restOverlaps[i];
                    if (!collider || collider.transform.IsChildOf(transform)) continue;
                    LastError = $"{collider.name} blocks the original arm's resting pose at {point:F3} for stance {stance:F3}.";
                    return false;
                }
                return true;
            }
        }

        private bool RetreatPointClear(Vector3 start, Vector3 end, Transform releaseContact, bool plannedWithdrawal, out Vector3 normal)
        {
            normal = Vector3.zero;
            Vector3 movement = end - start;
            float distance = movement.magnitude;
            if (distance < .00001f || !checkArmCollision) return true;
            int hits = Physics.SphereCastNonAlloc(start, armCollisionRadius, movement / distance, collisionHits,
                distance, obstructionLayers, QueryTriggerInteraction.Ignore);
            if (hits == collisionHits.Length)
            { LastError = "Too many colliders to verify retraction clearance."; return false; }
            for (int i = 0; i < hits; i++)
            {
                var collider = collisionHits[i].collider;
                if (!collider || collider.transform.IsChildOf(transform)) continue;
                if (releaseContact && (collider.transform == releaseContact || collider.transform.IsChildOf(releaseContact)) &&
                    (end - releaseContact.position).sqrMagnitude > (start - releaseContact.position).sqrMagnitude) continue;
                if (collider is BoxCollider && collider.TryGetComponent<SparkTerminal>(out _) &&
                    collider.TryGetComponent<Scanner3DHoverTarget>(out _) &&
                    collider.TryGetComponent<MeshRenderer>(out var mesh) && !mesh.enabled) continue;
                bool terminalCollider = collider.TryGetComponent<SparkTerminal>(out _);
                bool hasClosestSurface = collider is BoxCollider or SphereCollider or CapsuleCollider ||
                    collider is MeshCollider { convex: true };
                float clearanceFromSurface = -1f;
                // The clearance sphere can already touch a pin or its housing.
                // The closest convex surface gives a separating normal for
                // the entire outward translation.
                if (hasClosestSurface)
                {
                    Vector3 fromSurface = start - collider.ClosestPoint(start);
                    float startDistance = fromSurface.sqrMagnitude;
                    clearanceFromSurface = Mathf.Sqrt(startDistance);
                    // An outward or tangent sweep stays on the same side of
                    // the convex support plane and cannot deepen contact.
                    if (startDistance >= .00000001f && Vector3.Dot(movement, fromSurface) >= 0f)
                        continue;
                    if (terminalCollider && startDistance < .00000001f &&
                        (end - collider.ClosestPoint(end)).sqrMagnitude > .00000001f)
                        continue;
                    if (startDistance >= .00000001f && startDistance <= armCollisionRadius * armCollisionRadius)
                        normal = fromSurface.normalized;
                    else if (startDistance < .00000001f && collider is BoxCollider housing &&
                        (housing.TryGetComponent<SparkElectronicObject>(out _) ||
                         housing.TryGetComponent<SparkLevel100Footprint>(out _)) &&
                        TryGetHousingExitNormal(housing, start, out var exitNormal))
                    {
                        // The nearest housing face bounds an existing shallow
                        // overlap while the hand lifts past the edge.
                        if (Vector3.Dot(movement, exitNormal) >= 0f) continue;
                        normal = exitNormal;
                    }
                    else if (startDistance < .00000001f && (plannedWithdrawal || releaseContact) &&
                        collider is BoxCollider slot && slot.GetComponentInParent<SparkShelfSlot>() &&
                        TryGetHousingExitNormal(slot, start, out var slotExit))
                    {
                        // Cancellation can begin with a fingertip already inside the shallow
                        // picking volume. A positive step along its nearest face normal
                        // reduces penetration of that supporting plane at every point.
                        Vector3 local = slot.transform.InverseTransformPoint(start) - slot.center;
                        Vector3 localEnd = slot.transform.InverseTransformPoint(end) - slot.center;
                        float distanceToTop = (slot.size.y * .5f - local.y) * Mathf.Abs(slot.transform.lossyScale.y);
                        if (Vector3.Dot(movement, slotExit) > .000001f ||
                            distanceToTop >= 0f && distanceToTop <= armCollisionRadius && localEnd.y > local.y + .000001f)
                            continue;
                        normal = slotExit;
                    }
                    else if (startDistance < .00000001f && collider is SphereCollider sphere)
                    {
                        Vector3 radius = start - sphere.transform.TransformPoint(sphere.center);
                        float distanceFromCenter = radius.magnitude;
                        float worldRadius = Mathf.Max(sphere.bounds.extents.x,
                            Mathf.Max(sphere.bounds.extents.y, sphere.bounds.extents.z));
                        if (distanceFromCenter > .0001f && worldRadius - distanceFromCenter <= armCollisionRadius)
                        {
                            if (Vector3.Dot(movement, radius) > 0f) continue;
                            normal = radius / distanceFromCenter;
                        }
                    }
                }
                if (collider is MeshCollider board && !board.convex && board.TryGetComponent<BreadboardGrid>(out _) &&
                    LiftsAwayFromBoard(board, start, end)) continue;
                if (normal == Vector3.zero) normal = collisionHits[i].normal;
                LastError = $"{collider.name} on layer {LayerMask.LayerToName(collider.gameObject.layer)} blocks retraction " +
                    $"from {start:F3} towards {end:F3}. Probe radius {armCollisionRadius:F4} m, " +
                    $"start clearance {clearanceFromSurface:F6} m, surface normal {normal:F3}. " +
                    $"Collider {collider.GetType().Name}, planned {plannedWithdrawal}, bounds {collider.bounds}.";
                return false;
            }
            return true;
        }

        private bool TryGetHousingExitNormal(BoxCollider housing, Vector3 point, out Vector3 normal)
        {
            normal = Vector3.zero;
            Vector3 local = housing.transform.InverseTransformPoint(point) - housing.center;
            Vector3 remaining = housing.size * .5f - new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z));
            if (remaining.x < 0f || remaining.y < 0f || remaining.z < 0f) return false;
            var localToWorldNormals = housing.transform.worldToLocalMatrix.transpose;
            float nearest = float.PositiveInfinity;
            for (int axis = 0; axis < 3; axis++)
            {
                Vector3 direction = Vector3.zero;
                direction[axis] = Mathf.Sign(local[axis]);
                Vector3 world = localToWorldNormals.MultiplyVector(direction);
                float scale = world.magnitude;
                if (scale <= .00001f || remaining[axis] / scale >= nearest) continue;
                nearest = remaining[axis] / scale;
                normal = world / scale;
            }
            return nearest <= armCollisionRadius;
        }

        private bool LiftsAwayFromBoard(MeshCollider board, Vector3 start, Vector3 end)
        {
            Vector3 up = retractionTable ? retractionTable.transform.up : Vector3.up;
            float castHeight = board.bounds.size.magnitude + armCollisionRadius;
            bool TrySurface(Vector3 point, out RaycastHit top, out float clearance)
            {
                bool found = board.Raycast(new Ray(point + up * castHeight, -up), out top, 2f * castHeight);
                clearance = found ? Vector3.Dot(point - top.point, up) : float.PositiveInfinity;
                return found;
            }

            // A probe may already touch the mesh face when the fingertip is
            // above a native socket. Allow an outward lift from that face.
            // The center stays above the surface and both swept checkpoints
            // must increase clearance. Sideways entry remains a blocker.
            if (!TrySurface(start, out var surface, out float from) ||
                from < 0f || from > armCollisionRadius ||
                Vector3.Dot(surface.normal, up) < .65f ||
                Vector3.Dot(end - start, surface.normal) <= 0f) return false;
            Vector3 movement = end - start;
            if (board.Raycast(new Ray(start, movement.normalized), out _, movement.magnitude)) return false;
            TrySurface(Vector3.Lerp(start, end, .5f), out _, out float middle);
            TrySurface(end, out _, out float to);
            return middle > from && to >= middle;
        }

        private float TableClearance(Vector3 shoulder, Vector3 elbow, Vector3 wrist, Vector3 thumb, Vector3 index)
        {
            if (!retractionTable) return float.PositiveInfinity;
            var table = retractionTable.transform;
            float top = retractionTable.center.y + retractionTable.size.y * .5f;
            float y = Mathf.Min(table.InverseTransformPoint(shoulder).y, table.InverseTransformPoint(elbow).y);
            y = Mathf.Min(y, table.InverseTransformPoint(wrist).y);
            y = Mathf.Min(y, table.InverseTransformPoint(thumb).y, table.InverseTransformPoint(index).y);
            return (y - top) * table.TransformVector(Vector3.up).magnitude -
                Mathf.Max(armCollisionRadius, baseSleeveRadius * mechanicalThicknessMultiplier);
        }

        private bool HasArmTableOverlap(Arm arm)
        {
            if (!retractionTable) return false;
            foreach (var part in arm.colliders)
                if (part && part.enabled && part.gameObject.activeInHierarchy && !part.isTrigger &&
                    Physics.ComputePenetration(part, part.transform.position, part.transform.rotation,
                        retractionTable, retractionTable.transform.position, retractionTable.transform.rotation, out _, out _))
                    return true;
            return false;
        }

        private void RecordRetractionClearance(Arm arm, Vector3 shoulder, Vector3 elbow, Vector3 wrist, Vector3 thumb, Vector3 index)
        {
            float clearance = TableClearance(shoulder, elbow, wrist, thumb, index);
            MinimumRetractionClearance = Mathf.Min(MinimumRetractionClearance, clearance);
            TableRetractionSamples++;
            if (clearance < 0f || HasArmTableOverlap(arm)) TableRetractionPenetrations++;
        }

        private void Retract(Arm a, bool instant)
        {
            if (!a.ready) return;
            if (!instant && (a.mode == ArmMode.Idle || a.mode == ArmMode.Retracting)) return;
            a.releaseContact = a.allowedTerminalContact;
            a.inspectionVelocity=0f;
            a.hasRetreatWaypoint = false;
            a.hasRetreatContinuation = false;
            a.hasRetreatElbowWaypoint = false;
            a.pairedRetreat = false;
            a.checkedRetractionPlan = false;
            a.usePlannedWithdrawal = a.planWithdrawalForReach || (a == arms[0] && PlanBoardWithdrawal);
            a.planWithdrawalForReach = false;
            a.retreatDetours = 0;
            a.hasGripSample = false;
            a.trackedTarget = null;
            a.leadSource = null;
            a.maximumLeadSpan = 0f;
            a.trackedLocalPoint = a.trackedWorldOffset = Vector3.zero;
            a.useIndexTip = false;
            a.indexTravelSpeed = 0f;
            a.nativeGrip = a.hasWristSample = false;
            a.heldPartRotation = null;
            a.spreadForPart = false;
            a.heldPartBody = null;
            a.closure = a.desiredClosure = a.cableDiameter = 0f;
            a.elbowPole = a.gripAim = Vector3.zero;
            a.allowedTerminalContact = null;
            if (instant)
            {
                a.elbow.localPosition = a.elbowHomeLocal;
                a.wrist.localPosition = a.wristHomeLocal;
                a.shoulder.localRotation = a.shoulderHomeRotation;
                a.elbow.localRotation = a.elbowHomeRotation;
                a.wrist.localRotation = a.wristHomeRotation;
                a.mode = ArmMode.Idle;
                a.smoothInspection=false; a.inspectionVelocity=0f;
                a.gripError = 0f;
                RestoreOriginalLimbMeshes(a);
            }
            else a.mode = ArmMode.Retracting;
        }
        public void RetractAll(bool instant = false)
        {
            Retract(arms[0], instant);
            Retract(arms[1], instant);
            for (int i = 0; i < additionalRightRigs.Count; i++) Retract(additionalRightRigs[i], instant);
            for (int i = 0; i < additionalLeftRigs.Count; i++) Retract(additionalLeftRigs[i], instant);
        }
        public void RetractRight(bool instant = false)
        {
            Retract(arms[0], instant);
            for (int i = 0; i < additionalRightRigs.Count; i++) Retract(additionalRightRigs[i], instant);
        }
        public void RetractLeft(bool instant = false)
        {
            Retract(arms[1], instant);
            for (int i = 0; i < additionalLeftRigs.Count; i++) Retract(additionalLeftRigs[i], instant);
        }

        // NEVER scale authored imported model geometry (v18.1 produced spear-like meshes).
        // The original wrist, hand and fingers are the only hand geometry. The optional
        // telescopic linkage meshes are purely structural sleeves, not a duplicate hand.
        private static void UpdateOriginalLimbMeshes(Arm a)
        {
            RestoreOriginalLimbMeshes(a);
        }

        private void CreateMechanicalStages()
        {
            if (!Application.isPlaying || mechanismsReady || !showMechanicalStages || !rigReady)
                return;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) shader = Shader.Find("Standard");
            if (!shader)
            {
                Debug.LogWarning("[Spark v18.4] No supported sleeve shader; original-hand reach remains available.", this);
                return;
            }
            materialGraphite = CreateStageMaterial(shader, "Graphite", new Color(0.055f, 0.075f, 0.105f), 0.74f);
            materialTitanium = CreateStageMaterial(shader, "Titanium", new Color(0.31f, 0.37f, 0.43f), 0.85f);
            materialAccent = CreateStageMaterial(shader, "Cyan Joint Rings", new Color(0.025f, 0.49f, 0.57f), 0.62f);
            bool reducedMobile = Application.isMobilePlatform && QualitySettings.GetQualityLevel() < fullMobileVisualQualityLevel;
            if (materialAccent.HasProperty(EmissionColor))
            {
                materialAccent.EnableKeyword("_EMISSION");
                materialAccent.SetColor(EmissionColor, new Color(0f, .13f, .17f));
                animateJointEmission = !reducedMobile;
            }
            sharedSleeveMesh = CreateUnitTube(reducedMobile ? 6 : Application.isMobilePlatform ? 8 : 12);
            int count = Application.isMobilePlatform ? Mathf.Min(stagesPerLimb, reducedMobile ? 2 : 3) : stagesPerLimb;
            for (int link = 0; link < 4; link++)
            {
                stages[link] = new MechanicalPart[count];
                collars[link] = new MechanicalPart[count - 1];
                proximalHousings[link] = CreatePart(
                    "Spark AAA Telescopic " + LinkName(link) + " Proximal Housing", materialTitanium);
                distalCouplers[link] = CreatePart(
                    "Spark AAA Telescopic " + LinkName(link) + " Distal Coupler", materialAccent);
                for (int i = 0; i < count; i++)
                {
                    stages[link][i] = CreatePart(
                        "Spark AAA Telescopic " + LinkName(link) + " Stage " + (i + 1),
                        (i & 1) == 0 ? materialGraphite : materialTitanium);
                    if (i < count - 1)
                        collars[link][i] = CreatePart(
                            "Spark AAA Telescopic " + LinkName(link) + " Sliding Collar " + (i + 1),
                            materialAccent);
                }
            }
            mechanismsReady = true;
        }

        private Material CreateStageMaterial(Shader shader, string suffix, Color color, float metallic)
        {
            var result = new Material(shader) { name = "Spark v18.3 " + suffix + " (runtime)" };
            if (result.HasProperty("_BaseColor")) result.SetColor("_BaseColor", color);
            if (result.HasProperty("_Color")) result.SetColor("_Color", color);
            if (result.HasProperty("_Metallic")) result.SetFloat("_Metallic", metallic);
            if (result.HasProperty("_Smoothness")) result.SetFloat("_Smoothness", 0.72f);
            return result;
        }

        private static string LinkName(int link)
        {
            return (link < 2 ? "Right" : "Left") + (link % 2 == 0 ? " Upper" : " Lower");
        }

        // Shared lightweight tubular mesh; no mesh collider, Rigidbody or generated hand.
        // Axis = local Y, total unscaled length=1, radius=0.5.
        private static Mesh CreateUnitTube(int sides)
        {
            int ring = sides + 1;
            int centers = ring * 4;
            var vertices = new Vector3[centers + 2];
            var normals = new Vector3[centers + 2];
            var uv = new Vector2[centers + 2];
            var tris = new int[sides * 12];
            for (int i = 0; i <= sides; i++)
            {
                float u = (float)i / sides;
                float angle = u * Mathf.PI * 2f;
                float x = Mathf.Cos(angle), z = Mathf.Sin(angle);
                vertices[i] = new Vector3(x * 0.5f, -0.5f, z * 0.5f);
                vertices[ring + i] = new Vector3(x * 0.5f, 0.5f, z * 0.5f);
                vertices[2 * ring + i] = vertices[i];
                vertices[3 * ring + i] = vertices[ring + i];
                Vector3 radial = new Vector3(x, 0f, z);
                normals[i] = radial;
                normals[ring + i] = radial;
                normals[2 * ring + i] = Vector3.down;
                normals[3 * ring + i] = Vector3.up;
                uv[i] = new Vector2(u, 0f);
                uv[ring + i] = new Vector2(u, 1f);
                uv[2 * ring + i] = uv[3 * ring + i] = new Vector2(x * 0.5f + 0.5f, z * 0.5f + 0.5f);
            }
            vertices[centers] = Vector3.down * 0.5f;
            vertices[centers + 1] = Vector3.up * 0.5f;
            normals[centers] = Vector3.down;
            normals[centers + 1] = Vector3.up;
            uv[centers] = uv[centers + 1] = Vector2.one * 0.5f;
            int k = 0;
            for (int i = 0; i < sides; i++)
            {
                // Side outward-facing triangles.
                tris[k++] = i; tris[k++] = ring + i; tris[k++] = ring + i + 1;
                tris[k++] = i; tris[k++] = ring + i + 1; tris[k++] = i + 1;
                // Bottom and top caps, using separate flat normals.
                tris[k++] = centers; tris[k++] = 2 * ring + i; tris[k++] = 2 * ring + i + 1;
                tris[k++] = centers + 1; tris[k++] = 3 * ring + i + 1; tris[k++] = 3 * ring + i;
            }
            var mesh = new Mesh { name = "Spark AAA Telescopic Tube (Shared)" };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private MechanicalPart CreatePart(string name, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            // No physical collider: collision authority remains on the actual gameplay geometry.
            go.layer = gameObject.layer;
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = sharedSleeveMesh;
            var display = go.AddComponent<MeshRenderer>();
            display.sharedMaterial = material;
            display.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            display.receiveShadows = false;
            go.SetActive(false);
            return new MechanicalPart { transform = go.transform, renderer = display };
        }

        private void HideMechanicalStages()
        {
            for (int link = 0; link < 4; link++)
            {
                ToggleParts(stages[link], false);
                ToggleParts(collars[link], false);
                TogglePart(proximalHousings[link], false);
                TogglePart(distalCouplers[link], false);
            }
        }

        private static void TogglePart(MechanicalPart part, bool active)
        {
            if (part != null && part.transform && part.transform.gameObject.activeSelf != active)
                part.transform.gameObject.SetActive(active);
        }
        private static void DestroyPart(MechanicalPart part)
        {
            if (part != null && part.transform)
                UnityEngine.Object.Destroy(part.transform.gameObject);
        }
        private static void ToggleParts(MechanicalPart[] parts, bool active)
        {
            if (parts == null) return;
            for (int i = 0; i < parts.Length; i++)
                TogglePart(parts[i], active);
        }

        private static void DestroyParts(MechanicalPart[] parts)
        {
            if (parts == null) return;
            for (int i = 0; i < parts.Length; i++)
                if (parts[i] != null && parts[i].transform)
                    UnityEngine.Object.Destroy(parts[i].transform.gameObject);
        }

        private void RefreshMechanicalStages(float dt)
        {
            if (!showMechanicalStages || !Application.isPlaying || !rigReady)
            {
                HideMechanicalStages();
                return;
            }
            if (!mechanismsReady) CreateMechanicalStages();
            if (!mechanismsReady) return;
            if (animateJointEmission)
            {
                float target = arms[0].mode is ArmMode.Extending or ArmMode.Holding ||
                    arms[1].mode is ArmMode.Extending or ArmMode.Holding ? 1f : 0f;
                float emission = Mathf.MoveTowards(jointEmission, target, dt * 4f);
                if (emission != jointEmission)
                {
                    jointEmission = emission;
                    materialAccent.SetColor(EmissionColor, Color.Lerp(new Color(0f, .13f, .17f),
                        new Color(.02f, .48f, .60f), emission));
                }
            }
            for (int side = 0; side < 2; side++)
            {
                Arm a = arms[side];
                int first = side * 2;
                if (!a.ready || !a.shoulder || !a.elbow || !a.wrist || a.mode == ArmMode.Idle)
                {
                    UpdateLink(first, false, Vector3.zero, Vector3.zero, 0f);
                    UpdateLink(first + 1, false, Vector3.zero, Vector3.zero, 0f);
                    continue;
                }
                float upperLength = Vector3.Distance(a.shoulder.position, a.elbow.position);
                float lowerLength = Vector3.Distance(a.elbow.position, a.wrist.position);
                UpdateLink(first, upperLength > extensionVisualThreshold * a.upperRestWorld,
                    a.shoulder.position, a.elbow.position, a.upperRestWorld);
                UpdateLink(first + 1, lowerLength > extensionVisualThreshold * a.lowerRestWorld,
                    a.elbow.position, a.wrist.position, a.lowerRestWorld);
            }
        }


        // v18.4: Overlapping telescopic shells, proximal housing and terminal-side
        // coupler. No duplicated hands or scaled imported limb meshes.
        private void UpdateLink(int link, bool enabled, Vector3 start, Vector3 end, float restLength)
        {
            MechanicalPart[] shaft = stages[link];
            MechanicalPart[] bands = collars[link];
            if (!enabled || !IsFinite(start) || !IsFinite(end) || shaft == null)
            {
                ToggleParts(shaft, false);
                ToggleParts(bands, false);
                TogglePart(proximalHousings[link], false);
                TogglePart(distalCouplers[link], false);
                return;
            }
            Vector3 axis = end - start;
            float length = axis.magnitude;
            if (length < 0.025f)
            {
                ToggleParts(shaft, false);
                ToggleParts(bands, false);
                TogglePart(proximalHousings[link], false);
                TogglePart(distalCouplers[link], false);
                return;
            }
            int count = shaft.Length;
            Vector3 direction = axis / length;
            float reachRatio = Mathf.Max(1f, length / Mathf.Max(0.04f, restLength));
            float thickness = mechanicalThicknessMultiplier *
                Mathf.Clamp(1f + 0.11f * Mathf.Sqrt(reachRatio - 1f), 1f, 1.35f);
            // v18.3 arranged cylinders end-to-end: a thin segmented rod. An
            // overlap fraction of 0.30 produces genuinely nesting shell spans.
            float overlap = Mathf.Clamp(stageOverlap, 0.24f, 0.45f);
            float span = 1f / (count - (count - 1) * overlap);
            float stride = span * (1f - overlap);
            for (int i = 0; i < count; i++)
            {
                float t0 = i * stride;
                float t1 = Mathf.Min(1f, t0 + span);
                float radius = Mathf.Lerp(baseSleeveRadius, tipSleeveRadius,
                    (float)i / Mathf.Max(1, count - 1)) * thickness;
                SetTube(shaft[i], start + axis * ((t0 + t1) * 0.5f), direction,
                    Mathf.Max(0.001f, t1 - t0) * length, radius);
                if (i < count - 1)
                {
                    float collarAt = (i + 1f) * stride;
                    SetTube(bands[i], start + axis * collarAt, direction,
                        Mathf.Min(collarLength, length * stride * 0.35f), radius * 1.15f);
                }
            }
            float housingLength = Mathf.Min(proximalHousingLength, length * 0.22f);
            SetTube(proximalHousings[link], start + direction * housingLength * 0.5f,
                direction, housingLength, baseSleeveRadius * thickness * 1.30f);
            float couplerLength = Mathf.Min(collarLength * 1.6f, length * 0.08f);
            SetTube(distalCouplers[link], end - direction * couplerLength * 0.5f,
                direction, couplerLength, tipSleeveRadius * thickness * 1.14f);
        }


        private static void SetTube(MechanicalPart part, Vector3 midpoint, Vector3 direction, float length, float radius)
        {
            if (part == null || !part.transform || length <= 0.0001f) return;
            Transform t = part.transform;
            t.position = midpoint;
            t.rotation = Quaternion.FromToRotation(Vector3.up, direction);
            // Explicit world-to-parent scale conversion for non-uniform character root scale.
            Vector3 parentScale = t.parent ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3((radius * 2f) / Mathf.Max(0.001f, Mathf.Abs(parentScale.x)),
                length / Mathf.Max(0.001f, Mathf.Abs(parentScale.y)),
                (radius * 2f) / Mathf.Max(0.001f, Mathf.Abs(parentScale.z)));
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
        }

        private static void RestoreOriginalLimbMeshes(Arm a)
        {
            RestoreArray(a.upperMeshes);
            RestoreArray(a.lowerMeshes);
        }
        private static void RestoreArray(LimbMesh[] meshes)
        {
            if (meshes == null) return;
            for (int i = 0; i < meshes.Length; i++)
                if (meshes[i].transform) meshes[i].transform.localScale = meshes[i].homeScale;
        }

        private void RemoveOldV18ProxyObjects()
        {
            // Cleanup if old v18 runtime barrels survived a hot script reload.
            Transform[] descendants = GetComponentsInChildren<Transform>(true);
            for (int i = descendants.Length - 1; i >= 0; i--)
            {
                Transform item = descendants[i];
                if (item == transform ||
                    !(item.name.StartsWith("Spark Telescopic ", StringComparison.Ordinal) ||
                      item.name.StartsWith("Spark v18.2 Joint Bridge ", StringComparison.Ordinal))) continue;
                // Old developer-generated primitives only. Never remove rig pivots/hands.
                if (!item.GetComponent<MeshFilter>()) continue;
                if (Application.isPlaying) Destroy(item.gameObject);
            }
        }
        [ContextMenu("TEST v18.4 / Extend right arm to Level 20 terminal")]
        private void TestExtension() { Debug.Log("[Spark v18] " + (TryReachTerminal(debugTerminalId) ? "Extending to " + debugTerminalId : LastError), this); }
        [ContextMenu("TEST v18.4 / Retract both arms")]
        private void TestRetract() { RetractAll(); }
        private void OnGUI()
        {
            if (!allowEditorDebugPanel || !Application.isEditor || !Application.isPlaying) return;
            GUILayout.BeginArea(new Rect(15, Screen.height - 140, 300, 125), "SPARK AAA ORIGINAL HANDS v18.4", GUI.skin.window);
            GUILayout.Label(Status);
            debugTerminalId = GUILayout.TextField(debugTerminalId);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Reach terminal")) TryReachTerminal(debugTerminalId);
            if (GUILayout.Button("Retract")) RetractAll();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }
    }
}
