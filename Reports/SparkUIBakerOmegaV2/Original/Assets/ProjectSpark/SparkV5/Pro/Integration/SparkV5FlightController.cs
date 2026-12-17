using System;
using System.Collections;
using System.Collections.Generic;
using ProjectSpark.FinalCharacter;
using ProjectSpark.Gameplay;
using ProjectSpark.AI.Tutorial;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace ProjectSpark.SparkV5.Pro
{
    /// <summary>
    /// Visual 3D locomotion ONLY. Never creates electrical connections or alters
    /// circuit/mission state. Cinematic performer owns wire grip and verification.
    /// Stops on an obstructed route; no teleport or reach spoofing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class SparkV5FlightController : MonoBehaviour
    {
        [Header("Flight capability")]
        [SerializeField] private bool allowAutoWiringFlight = true;
        [SerializeField, Range(0.2f, 5f)] private float flightSpeed = 1.75f;
        [SerializeField, Range(0.1f, 1.5f)] private float takeoffRise = 0.40f;
        [SerializeField, Range(0.1f, 1.5f)] private float cruiseClearance = 0.55f;
        [SerializeField, Range(0.03f, 0.3f)] private float bodySweepRadius = 0.085f;
        [SerializeField, Range(0.05f, 1f)] private float bodySweepCenterHeight = 0.24f;
        [SerializeField, Range(5f, 60f)] private float motionTimeoutSeconds = 23f;
        [Header("Tabletop limits and manual fallback")]
        [SerializeField, Range(0f, 1f)] private float tabletopEdgeMargin = .35f;
        [SerializeField, Range(1f, 16f)] private float maximumXDistance = 8.8f;
        [SerializeField, Range(1f, 12f)] private float maximumZDistance = 5.6f;
        [SerializeField, Range(0.5f, 5f)] private float maximumHeightAboveHome = 2.5f;
        [SerializeField, Range(0f, 1.5f)] private float maximumBelowHome = 0.65f;
        [SerializeField] private LayerMask collisionLayers = ~0;
        [Header("Visual thruster exhaust (presentation only)")]
        [SerializeField] private bool createSubtleThrusterParticles = true;
        [SerializeField] private SparkProCharacter character;
        [SerializeField] private SparkProExecutive executive;
        [SerializeField] private NavMeshAgent groundAgent;

        private Vector3 home;
        private Quaternion homeRotation;
        private bool airborne, moving, agentWasEnabled, bodyWasKinematic, bodyUsedGravity;
        private Rigidbody body;
        private Coroutine manualAction;
        private ParticleSystem leftThruster, rightThruster;
        private Mesh plasmaMesh;
        private Material plasmaMaterial;
        private Light plasmaLight;
        internal MeshRenderer VisualPlume { get; private set; }
        private float visualThrust;
        private float appliedVisualThrust = -1f;
        internal const float GroundedVisualThrust = .38f;
        internal float VisualThrust => visualThrust;
        private string lastError;
        private bool lastSucceeded;
        private bool driveBlocked;
        private Transform trackedSelected;
        private bool manualSelectionActive;
        private const float ObservationMinimumTravel = .08f;
        private const int ObservationCandidateCount = 18;

        public bool IsFlying => airborne;
        public bool IsMoving => moving;
        public bool AllowAutoWiringFlight => allowAutoWiringFlight;
        public bool LastOperationSucceeded => lastSucceeded;
        public string LastError => lastError;
        internal Vector3 LastGroundPosition => home;
        public float WireFlightTimeBudgetSeconds => motionTimeoutSeconds * 2f + 8f;
        public string FlightStatus => "Flight " + (airborne ? (moving ? "moving" : "hovering") : "landed") +
            "; autonomous wire flight=" + allowAutoWiringFlight +
            "; last=" + (manualSelectionActive
                ? (moving ? "selected-object flight in progress" : "planning selected-object observation route")
                : string.IsNullOrEmpty(lastError) ? (lastSucceeded ? "completed" : "ready") : lastError);

        private void Awake()
        {
            if (!character) character = GetComponent<SparkProCharacter>();
            if (!executive) executive = GetComponent<SparkProExecutive>();
            if (!groundAgent) groundAgent = GetComponent<NavMeshAgent>();
            body = GetComponent<Rigidbody>();
        }
        private void OnEnable() { SceneManager.activeSceneChanged += SceneChanged; }
        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= SceneChanged;
            StopMotionAndHover();
            DisableThrusters();
        }
        private void OnDestroy()
        {
            if (plasmaMesh) Destroy(plasmaMesh);
            if (plasmaMaterial) Destroy(plasmaMaterial);
        }
        private void SceneChanged(Scene previous, Scene next)
        {
            StopMotionAndHover();
            fastHoverCache.Clear();
            // Object is often destroyed/reloaded here; never warp it onto a NavMesh.
            if (airborne) lastError = "Scene changed during flight; motion stopped safely.";
        }

        private bool Fail(string detail)
        {
            lastError = detail;
            lastSucceeded = false;
            moving = false;
            Debug.LogWarning("[Spark Flight] " + detail, this);
            return false;
        }
        private bool IsSafeToFly()
        {
            return isActiveAndEnabled && character && !character.WarningActive &&
                executive && !executive.ExamMode;
        }
        private bool BeginFlight()
        {
            if (!IsSafeToFly()) return Fail("Flight denied: character, warning state or independent exam guard.");
            if (airborne) return true;
            home = transform.position;
            homeRotation = transform.rotation;
            if (groundAgent)
            {
                agentWasEnabled = groundAgent.enabled;
                character.StopNavigation();
                if (groundAgent.enabled) groundAgent.enabled = false; // No NavMesh warp in the air.
            }
            if (body)
            {
                bodyWasKinematic = body.isKinematic;
                bodyUsedGravity = body.useGravity;
                body.isKinematic = true;
                body.useGravity = false;
            }
            airborne = true;
            if (!TryGetComponent<SparkFinalRig>(out _)) EnsureThrusters();
            return true;
        }
        public void StopMotionAndHover()
        {
            if (manualSelectionActive)
            {
                manualSelectionActive = false;
                lastSucceeded = false;
                lastError = "Selected-object flight cancelled; arrival not verified.";
            }
            if (manualAction != null)
            {
                StopCoroutine(manualAction);
                manualAction = null;
            }
            moving = false;
            // Remain hovering if airborne. Restoring NavMesh at altitude would snap/teleport.
        }
        private void RestoreGrounding()
        {
            if (groundAgent && agentWasEnabled) groundAgent.enabled = true;
            if (body)
            {
                body.isKinematic = bodyWasKinematic;
                body.useGravity = bodyUsedGravity;
            }
            airborne = false;
            moving = false;
            if (!TryGetComponent<SparkFinalRig>(out var rig) || !rig.isActiveAndEnabled) DisableThrusters();
        }
        private readonly struct FlightPose
        {
            public readonly Vector3 Position;
            public readonly Quaternion Rotation;

            public FlightPose(Vector3 position, Quaternion rotation)
            {
                Position = position;
                Rotation = rotation;
            }

            public static FlightPose Lerp(FlightPose from, FlightPose to, float t) =>
                new FlightPose(Vector3.Lerp(from.Position, to.Position, t), Quaternion.Slerp(from.Rotation, to.Rotation, t));
        }

        private struct Workspace
        {
            public BoxCollider Table;
            public Matrix4x4 LocalToWorld;
            public Matrix4x4 WorldToLocal;
            public Bounds ColliderBounds;
            public Bounds Limits;
            public Vector3 Up;
            public Vector3 Scale;

            public bool Contains(Vector3 position) => Limits.Contains(WorldToLocal.MultiplyPoint3x4(position));

            public float Height(Vector3 position) => WorldToLocal.MultiplyPoint3x4(position).y * Scale.y;

            public bool IsCurrent => ReferenceEquals(Table, null) || (Table && Table.enabled && Table.gameObject.activeInHierarchy &&
                Table.transform.localToWorldMatrix == LocalToWorld &&
                Table.center == ColliderBounds.center && Table.size == ColliderBounds.size);

            public string Describe() => Table
                ? $"Table {Table.name}, center {LocalToWorld.MultiplyPoint3x4(ColliderBounds.center):F3}, " +
                    $"size {Vector3.Scale(ColliderBounds.size, Scale):F3} world units. " +
                    $"Bounds in tabletop local space {Limits.min:F3} to {Limits.max:F3}."
                : $"Manual flight fallback bounds in world space {Limits.min:F3} to {Limits.max:F3}.";
        }

        private enum Rejection { Outside, Reach, Occupied, Corridor, Clear }

        private struct Candidate
        {
            public Vector3 Position;
            public Rejection Result;
        }

        private struct BodyProbe
        {
            public Vector3 Offset;
            public float Radius;
        }

        private const float RotationSpeed = 155f;
        private const int CruiseWaypoints = 5;
        private const int ContactFlightReplans = 2;
        private static readonly float[] ReachRings = { .16f, .30f, .45f, .60f, .76f };
        private static readonly float[] ShoulderHeights = { .025f, .085f, .145f, .205f, .265f, .315f };
        private static readonly Vector2[] ApproachAngles =
        {
            new Vector2(0f, 0f), new Vector2(65f, 0f), new Vector2(82f, 0f), new Vector2(90f, 0f),
            new Vector2(100f, 0f), new Vector2(75f, -42f), new Vector2(82f, -65f),
            new Vector2(90f, -42f), new Vector2(90f, -65f), new Vector2(90f, -82f),
            new Vector2(100f, -45f), new Vector2(100f, -70f)
        };
        private readonly BodyProbe[] bodyProbes = new BodyProbe[3];
        private readonly Collider[] overlaps = new Collider[32];
        private readonly RaycastHit[] sweeps = new RaycastHit[32];
        private readonly FlightPose[] trialRoute = new FlightPose[CruiseWaypoints];
        private readonly FlightPose[] selectedRoute = new FlightPose[CruiseWaypoints];
        private readonly FlightPose[] diagnosticRoute = new FlightPose[CruiseWaypoints];
        private FlightPose approachDeparture;
        private Collider approachedContact;
        private readonly List<Candidate> candidates = new List<Candidate>(5760);
        // SPARK_FAST_AUTODRAW_V6_CACHE_BEGIN
        private struct FastCachedHover
        {
            public Vector3 Contact;
            public Vector3 ShoulderLocal;
            public float Reach;
            public FlightPose Pose;
        }
        // Cache only verified destinations; never cached executable routes.
        private readonly Dictionary<int, FastCachedHover> fastHoverCache =
            new Dictionary<int, FastCachedHover>(32);
        // SPARK_FAST_AUTODRAW_V6_CACHE_END
        private Workspace workspace;
        private FlightPose approach;
        private Vector3 diagnosticTarget, diagnosticStart;
        private int diagnosticWaypointCount;
        private bool selectedApproach;
        private string lastApproachReport;
        private string lastLiveCorridorBlock;
        internal bool NoSafeContactRoute { get; private set; }

        // A bounded, read-only preflight from a proposed grounded pose. Execution
        // replans at the live stance and sweeps again on every moving frame.
        internal bool TryPreviewContactDeparture(Vector3 position, Quaternion rotation, Transform terminal,
            Transform shoulder, float reach, float alternateReach, Func<Vector3, bool> canReach,
            out float cost, out string detail)
        {
            cost = float.PositiveInfinity;
            detail = "Invalid terminal, rig or tabletop.";
            if (!terminal || !shoulder || !workspace.IsCurrent || !IsSafeToFly()) return false;

            var origin = new FlightPose(position, rotation);
            if (!workspace.Contains(position))
            { detail = "Departure outside the tabletop flight volume."; return false; }
            if (!CanOccupy(origin, out detail)) return false;
            Vector3 offset = Quaternion.Inverse(transform.rotation) * (shoulder.position - transform.position);
            Vector3 radial = Vector3.ProjectOnPlane(position - terminal.position, workspace.Up);
            radial = radial.sqrMagnitude > .001f ? radial.normalized :
                workspace.LocalToWorld.MultiplyVector(Vector3.forward).normalized;
            float outer = Mathf.Max(reach, alternateReach);
            string blocker = null;
            int rejected = 0;
            for (int side = 0; side < 8; side++)
            {
                Vector3 fromSocket = Quaternion.AngleAxis(side * 45f, workspace.Up) * radial;
                for (int posture = 0; posture < 4; posture++)
                {
                    var angles = ApproachAngles[posture];
                    var facing = Quaternion.LookRotation(-fromSocket, workspace.Up) *
                        Quaternion.AngleAxis(angles.x, Vector3.right);
                    for (int sample = 0; sample < 4; sample++)
                    {
                        float radius = sample < 2 ? reach * (sample == 0 ? .3f : .6f) : outer * (sample == 2 ? .45f : .76f);
                        float height = sample % 2 == 0 ? .085f : .145f;
                        Vector3 hand = terminal.position + fromSocket * radius + workspace.Up * height;
                        if ((hand - terminal.position).sqrMagnitude > outer * outer ||
                            (canReach != null && !canReach(hand))) continue;
                        var goal = new FlightPose(hand - facing * offset, facing);
                        if (!workspace.Contains(goal.Position)) continue;
                        if (!TryApproachRoute(origin, goal, out int count, out string obstruction))
                        {
                            blocker = obstruction ?? blocker;
                            rejected++;
                            continue;
                        }
                        float travel = 0f;
                        var previous = origin.Position;
                        for (int i = 0; i < count; i++)
                        {
                            travel += Vector3.Distance(previous, trialRoute[i].Position);
                            previous = trialRoute[i].Position;
                        }
                        cost = Mathf.Min(cost, travel + radius * .35f);
                    }
                }
            }
            detail = float.IsPositiveInfinity(cost) ? $"No sampled flight corridor. {rejected} blocked. Last obstacle: {blocker ?? "none"}."
                : $"Swept path cost {cost:F2}. {rejected} blocked alternatives.";
            return !float.IsPositiveInfinity(cost);
        }

        public string LastApproachReport => lastApproachReport ?? "No flight approach has been evaluated.";
        public int SuccessfulApproaches { get; private set; }
        internal bool ManualFlightIsBusy => manualAction != null;
        private FlightPose CurrentPose => new FlightPose(transform.position, transform.rotation);

        private bool RefreshWorkspace(bool requireTable)
        {
            var director = GetComponent<SparkNativeWireDirector>();
            var bench = director ? director.Workbench : null;
            if (bench && bench.TryGetTabletop(out var table))
            {
                var frame = table.transform;
                var matrix = frame.localToWorldMatrix;
                Vector3 scale = new Vector3(matrix.MultiplyVector(Vector3.right).magnitude,
                    matrix.MultiplyVector(Vector3.up).magnitude, matrix.MultiplyVector(Vector3.forward).magnitude);
                if (scale.x < .001f || scale.y < .001f || scale.z < .001f)
                    return Fail("The active tabletop has a degenerate transform.");

                Vector3 minimum = table.center - table.size * .5f;
                Vector3 maximum = table.center + table.size * .5f;
                minimum.y = maximum.y - .04f / scale.y;
                maximum.y += maximumHeightAboveHome / scale.y;
                minimum.x -= tabletopEdgeMargin / scale.x;
                maximum.x += tabletopEdgeMargin / scale.x;
                minimum.z -= tabletopEdgeMargin / scale.z;
                maximum.z += tabletopEdgeMargin / scale.z;
                var limits = new Bounds();
                limits.SetMinMax(minimum, maximum);
                workspace = new Workspace
                {
                    Table = table, LocalToWorld = matrix, WorldToLocal = frame.worldToLocalMatrix,
                    ColliderBounds = new Bounds(table.center, table.size), Limits = limits,
                    Up = matrix.MultiplyVector(Vector3.up).normalized, Scale = scale
                };
                return true;
            }

            if (requireTable) return Fail("Autonomous flight requires the active laboratory tabletop collider.");
            Vector3 min = home - new Vector3(maximumXDistance, maximumBelowHome, maximumZDistance);
            Vector3 max = home + new Vector3(maximumXDistance, maximumHeightAboveHome, maximumZDistance);
            var manualLimits = new Bounds();
            manualLimits.SetMinMax(min, max);
            workspace = new Workspace
            {
                LocalToWorld = Matrix4x4.identity, WorldToLocal = Matrix4x4.identity,
                Limits = manualLimits, Up = Vector3.up, Scale = Vector3.one
            };
            return true;
        }

        private void CaptureBody()
        {
            // The probe positions use the same rig that supplies the animated arm. Sweep
            // legs, chest and head while travelling or changing body pitch.
            var chest = character.GetAnchor("Body");
            var head = character.GetAnchor("Head");
            var leftAnkle = character.GetAnchor("Ankle_L");
            var rightAnkle = character.GetAnchor("Ankle_R");
            float scale = chest && head ? Mathf.Max(.1f, Vector3.Distance(chest.position, head.position) / .41f) : 1f;
            Vector3 up = transform.up;
            Vector3 legs = leftAnkle && rightAnkle
                ? (leftAnkle.position + rightAnkle.position) * .5f + up * (.09f * scale)
                : transform.position + up * bodySweepCenterHeight;
            Vector3 torso = chest ? chest.position + up * (.07f * scale) : transform.position + up * .65f;
            Vector3 crown = head ? head.position + up * (.18f * scale) : transform.position + up * 1.25f;
            Quaternion inverse = Quaternion.Inverse(transform.rotation);
            bodyProbes[0] = new BodyProbe { Offset = inverse * (legs - transform.position), Radius = Mathf.Max(bodySweepRadius, .13f * scale) };
            bodyProbes[1] = new BodyProbe { Offset = inverse * (torso - transform.position), Radius = Mathf.Max(bodySweepRadius, .25f * scale) };
            bodyProbes[2] = new BodyProbe { Offset = inverse * (crown - transform.position), Radius = Mathf.Max(bodySweepRadius, .27f * scale) };
        }

        private bool IsOwn(Collider collider) =>
            collider && (collider.transform == transform || collider.transform.IsChildOf(transform));

        private static string Obstruction(Collider collider) =>
            collider.name + " on layer " + LayerMask.LayerToName(collider.gameObject.layer) + $" ({collider.gameObject.layer})";

        private bool CanOccupy(FlightPose pose, out string obstruction, Collider carriedPart = null,
            FlightPose? separationFrom = null)
        {
            obstruction = null;
            for (int i = 0; i < bodyProbes.Length; i++)
            {
                var probe = bodyProbes[i];
                Vector3 center = pose.Position + pose.Rotation * probe.Offset;
                int count = Physics.OverlapSphereNonAlloc(center, probe.Radius, overlaps, collisionLayers,
                    QueryTriggerInteraction.Ignore);
                for (int c = 0; c < count; c++)
                {
                    var collider = overlaps[c];
                    if (!collider || collider == carriedPart || IsOwn(collider)) continue;
                    if (separationFrom.HasValue && collider == approachedContact)
                    {
                        var previous = separationFrom.Value;
                        Vector3 from = previous.Position + previous.Rotation * probe.Offset;
                        if (SeparatesFromContact(collider, from, center, probe.Radius)) continue;
                    }
                    obstruction = Obstruction(collider);
                    return false;
                }
                if (count == overlaps.Length)
                {
                    obstruction = "too many colliders to verify body clearance";
                    return false;
                }
            }
            return true;
        }

        private static bool SeparatesFromContact(Collider contact, Vector3 from, Vector3 to, float probeRadius)
        {
            if (!(contact is BoxCollider or SphereCollider or CapsuleCollider or MeshCollider { convex: true })) return false;
            Vector3 outward = from - contact.ClosestPoint(from);
            float distance = outward.sqrMagnitude;
            // Only permit the clearance sphere to move outward from an
            // existing overlap. The body probe center stays outside the pin.
            return distance > .00000001f && distance < probeRadius * probeRadius &&
                Vector3.Dot(to - from, outward) > 0f &&
                (to - contact.ClosestPoint(to)).sqrMagnitude > distance;
        }

        private bool CanTravel(FlightPose from, FlightPose to, out string obstruction, Collider carriedPart = null,
            bool separatingFromContact = false)
        {
            if (!workspace.Contains(to.Position))
            {
                obstruction = "destination outside the tabletop flight volume";
                return false;
            }

            int samples = Mathf.Max(1, Mathf.CeilToInt(Quaternion.Angle(from.Rotation, to.Rotation) / 12f));
            FlightPose previous = from;
            for (int s = 1; s <= samples; s++)
            {
                FlightPose next = FlightPose.Lerp(from, to, (float)s / samples);
                if (!CanOccupy(next, out obstruction, carriedPart, separatingFromContact ? previous : null)) return false;
                for (int i = 0; i < bodyProbes.Length; i++)
                {
                    var probe = bodyProbes[i];
                    Vector3 start = previous.Position + previous.Rotation * probe.Offset;
                    Vector3 end = next.Position + next.Rotation * probe.Offset;
                    Vector3 delta = end - start;
                    float length = delta.magnitude;
                    if (length < .0001f) continue;
                    int count = Physics.SphereCastNonAlloc(start, probe.Radius, delta / length, sweeps,
                        length, collisionLayers, QueryTriggerInteraction.Ignore);
                    for (int h = 0; h < count; h++)
                    {
                        var collider = sweeps[h].collider;
                        if (!collider || collider == carriedPart || IsOwn(collider)) continue;
                        if (separatingFromContact && collider == approachedContact &&
                            SeparatesFromContact(collider, start, end, probe.Radius)) continue;
                        obstruction = Obstruction(collider);
                        return false;
                    }
                    if (count == sweeps.Length)
                    {
                        obstruction = "too many colliders to verify the flight corridor";
                        return false;
                    }
                }
                previous = next;
            }
            obstruction = null;
            return true;
        }

        private bool TryCruiseRoute(FlightPose from, FlightPose target, FlightPose[] route,
            out string obstruction, float extraClearance = 0f)
        {
            float upper = workspace.Limits.max.y * workspace.Scale.y;
            float startHeight = workspace.Height(from.Position);
            float targetHeight = workspace.Height(target.Position);
            float high = Mathf.Min(upper - .025f, Mathf.Max(startHeight, targetHeight) + cruiseClearance + extraClearance);
            Vector3 highStart = from.Position + workspace.Up * (high - startHeight);
            Vector3 highGoal = target.Position + workspace.Up * (high - targetHeight);
            Vector3 heading = Vector3.ProjectOnPlane(highGoal - highStart, workspace.Up);
            if (heading.sqrMagnitude < .001f)
                heading = Vector3.ProjectOnPlane(target.Rotation * Vector3.forward, workspace.Up);
            Quaternion cruiseRotation = heading.sqrMagnitude < .001f
                ? Quaternion.LookRotation(workspace.LocalToWorld.MultiplyVector(Vector3.forward), workspace.Up)
                : Quaternion.LookRotation(heading, workspace.Up);
            route[0] = new FlightPose(highStart, from.Rotation);
            route[1] = new FlightPose(highStart, cruiseRotation);
            route[2] = new FlightPose(highGoal, cruiseRotation);
            route[3] = new FlightPose(highGoal, target.Rotation);
            route[4] = target;
            for (int i = 0; i < route.Length; i++)
            {
                if (!CanTravel(from, route[i], out obstruction)) return false;
                from = route[i];
            }
            obstruction = null;
            return true;
        }

        private bool TryApproachRoute(FlightPose from, FlightPose target, out int waypointCount, out string obstruction)
        {
            if (TryCruiseRoute(from, target, trialRoute, out obstruction) ||
                TryCruiseRoute(from, target, trialRoute, out obstruction, .45f))
            {
                waypointCount = CruiseWaypoints;
                return true;
            }
            waypointCount = 1;
            trialRoute[0] = target;
            return CanTravel(from, target, out obstruction);
        }

        internal bool IsGroundRouteClear(Vector3[] corners, int count, float lateralPadding = 0f, bool checkCornerTurns = false)
        {
            if (count == 0 || !RefreshWorkspace(true)) return false;
            CaptureBody();
            Vector3 initialHeading = count > 1 ? corners[1] - corners[0] : transform.forward;
            initialHeading = Vector3.ProjectOnPlane(initialHeading, workspace.Up);
            if (initialHeading.sqrMagnitude < .001f)
                initialHeading = workspace.LocalToWorld.MultiplyVector(Vector3.forward);
            var previous = new FlightPose(corners[0], Quaternion.LookRotation(initialHeading, workspace.Up));
            if (!CanOccupy(previous, out _)) return false;
            for (int i = 1; i < count; i++)
            {
                Vector3 heading = Vector3.ProjectOnPlane(corners[i] - previous.Position, workspace.Up);
                Quaternion rotation = heading.sqrMagnitude > .001f
                    ? Quaternion.LookRotation(heading, workspace.Up) : previous.Rotation;
                if (checkCornerTurns)
                {
                    var turned = new FlightPose(previous.Position, rotation);
                    if (!CanTravel(previous, turned, out _)) return false;
                    previous = turned;
                }
                var next = new FlightPose(corners[i], rotation);
                if (!CanTravel(previous, next, out _)) return false;
                // Check both sides of a carry route for the difference between
                // ideal NavMesh corners and live steering and foot motion.
                if (lateralPadding > 0f && heading.sqrMagnitude > .001f)
                {
                    Vector3 side = Vector3.Cross(workspace.Up, heading.normalized) * lateralPadding;
                    if (!CanTravel(new FlightPose(previous.Position + side, previous.Rotation),
                            new FlightPose(next.Position + side, next.Rotation), out _) ||
                        !CanTravel(new FlightPose(previous.Position - side, previous.Rotation),
                            new FlightPose(next.Position - side, next.Rotation), out _))
                        return false;
                }
                previous = next;
            }
            return true;
        }

        internal bool IsNextGroundStepClear(Vector3 position, out string obstruction, Collider carriedPart = null)
        {
            if (!workspace.IsCurrent)
            {
                obstruction = "the tabletop or its collider changed";
                return false;
            }
            CaptureBody();
            return CanTravel(CurrentPose, new FlightPose(position, transform.rotation), out obstruction, carriedPart);
        }

        private IEnumerator Follow(FlightPose[] route, int count, Func<bool> valid, Transform target = null,
            float? approachStarted = null, bool separatingFromContact = false, bool easeMotion = false)
        {
            const float easeFraction = .16f;
            float started = approachStarted ?? Time.realtimeSinceStartup;
            lastLiveCorridorBlock = null;
            Vector3 targetPosition = target ? target.position : default;
            moving = true;
            for (int i = 0; i < count; i++)
            {
                var destination = route[i];
                var origin = CurrentPose;
                float duration = Mathf.Max(Vector3.Distance(origin.Position, destination.Position) / flightSpeed,
                    Quaternion.Angle(origin.Rotation, destination.Rotation) / RotationSpeed);
                if (duration <= 0f) continue;
                if (easeMotion) duration /= 1f - easeFraction;
                float progress = 0f;
                while (progress < 1f)
                {
                    if (!IsSafeToFly() || (valid != null && !valid()))
                    { Fail("Flight interrupted by scene, exam, or safety state."); yield break; }
                    if (!workspace.IsCurrent || (target && Vector3.Distance(target.position, targetPosition) > .015f))
                    { Fail("The worktable or terminal moved during flight. Confirm a new approach."); yield break; }
                    if (Time.realtimeSinceStartup - started > motionTimeoutSeconds)
                    { Fail("Flight route timed out."); yield break; }

                    // Sweep each larger update at low frame rates instead of losing most of the
                    // available travel time to a 50 ms cap. The individual body sweep still applies.
                    float dt = Mathf.Min(.15f, Time.unscaledDeltaTime);
                    // Use the same pose interpolation that CanTravel samples for the planned corridor.
                    progress = Mathf.Min(1f, progress + dt / duration);
                    var next = FlightPose.Lerp(origin, destination, easeMotion ? EaseRouteProgress(progress) : progress);
                    if (!CanTravel(CurrentPose, next, out string obstruction, separatingFromContact: separatingFromContact))
                    {
                        lastLiveCorridorBlock = target ? obstruction : null;
                        Fail("Physical flight corridor blocked by " + obstruction + ".");
                        yield break;
                    }
                    transform.SetPositionAndRotation(next.Position, next.Rotation);
                    yield return null;
                }
            }
            moving = false;

            static float EaseRouteProgress(float t)
            {
                // Integrate a linear speed ramp at either end while retaining the original cruise speed.
                if (t < easeFraction) return t * t / (2f * easeFraction * (1f - easeFraction));
                if (t > 1f - easeFraction)
                {
                    float remaining = 1f - t;
                    return 1f - remaining * remaining / (2f * easeFraction * (1f - easeFraction));
                }
                return (t - easeFraction * .5f) / (1f - easeFraction);
            }
        }

        public IEnumerator FlyToArmReach(Transform terminal, Transform shoulder, float usableArmReach, Func<bool> valid,
            Func<Vector3, bool> canReachWithOriginalHand = null, float alternateReach = 0f,
            Func<Vector3, Quaternion, string> recoveryBlocker = null, bool easeMotion = false)
        {
            lastSucceeded = false;
            lastError = null;
            NoSafeContactRoute = false;
            if (!terminal || !shoulder)
            { Fail("Flight needs the live terminal and original shoulder."); yield break; }
            if (usableArmReach < .12f)
            { Fail($"Calibrated flight reach is insufficient ({usableArmReach:F3} m)."); yield break; }
            if (valid == null || !valid())
            { Fail("Native action authorization ended before flight."); yield break; }
            if (!IsSafeToFly())
            { Fail("Flight approach denied by character or exam safety state."); yield break; }
            if (!RefreshWorkspace(true)) yield break;

            float started = Time.realtimeSinceStartup;
            Vector3 originalContact = terminal.position;
            var failedPoses = new List<FlightPose>(ContactFlightReplans);
            string recovery = "";
            for (int attempt = 0; attempt <= ContactFlightReplans; attempt++)
            {
                if (!IsSafeToFly() || !valid() || !terminal || !shoulder || !workspace.IsCurrent ||
                    Vector3.Distance(originalContact, terminal.position) > .015f ||
                    Time.realtimeSinceStartup - started >= motionTimeoutSeconds)
                {
                    Fail("Flight approach could not continue within the authorized contact and time limits." + recovery);
                    yield break;
                }

                CaptureBody();
                Physics.SyncTransforms();
                float selectedReach = usableArmReach;
                bool near = TrySelectArmApproach(terminal, shoulder, usableArmReach, failedPoses,
                    canReachWithOriginalHand, recoveryBlocker, out int waypointCount);
                if (!near && canReachWithOriginalHand != null && alternateReach > usableArmReach + .10f)
                {
                    selectedReach = alternateReach;
                    near = TrySelectArmApproach(terminal, shoulder, alternateReach, failedPoses,
                        canReachWithOriginalHand, recoveryBlocker, out waypointCount);
                    if (near) recovery += " Used the original hand's larger collision-checked working radius.";
                }
                if (!near)
                {
                    NoSafeContactRoute = true;
                    Fail("No safe flight approach to " + terminal.name + ". " + lastApproachReport + recovery);
                    yield break;
                }
                diagnosticWaypointCount = waypointCount;
                Array.Copy(selectedRoute, diagnosticRoute, waypointCount);
                approachDeparture = CurrentPose;
                approachedContact = terminal.GetComponent<Collider>();
                if (!BeginFlight()) yield break;
                lastError = null;
                lastApproachReport += recovery;
                Debug.Log("[Spark Flight] " + lastApproachReport, this);
                yield return Follow(selectedRoute, waypointCount, valid, terminal, started, easeMotion: easeMotion);
                if (string.IsNullOrEmpty(lastError))
                {
                    if (!valid() || !terminal || !shoulder || Vector3.Distance(shoulder.position, terminal.position) > selectedReach ||
                        (canReachWithOriginalHand != null && !canReachWithOriginalHand(shoulder.position)))
                    {
                        Fail("Actual shoulder-to-terminal distance exceeds the measured reach at the final flight pose.");
                        yield break;
                    }
                    string restBlock = recoveryBlocker?.Invoke(transform.position, transform.rotation);
                    if (restBlock != null)
                    {
                        Fail("The actual hover pose leaves no clear original-arm recovery. " + restBlock);
                        yield break;
                    }
                    lastSucceeded = true;
                    SuccessfulApproaches++;
                    // SPARK_FAST_AUTODRAW_V6_SAVE_BEGIN
                    // The operation has passed actual reach and recovery checks.
                    if (fastHoverCache.Count > 128) fastHoverCache.Clear();
                    fastHoverCache[terminal.GetInstanceID()] = new FastCachedHover
                    {
                        Contact = terminal.position,
                        ShoulderLocal = Quaternion.Inverse(transform.rotation) *
                            (shoulder.position - transform.position),
                        Reach = selectedReach,
                        Pose = approach
                    };
                    // SPARK_FAST_AUTODRAW_V6_SAVE_END
                    yield break;
                }

                if (string.IsNullOrEmpty(lastLiveCorridorBlock) || attempt == ContactFlightReplans || !airborne)
                    yield break;
                recovery += $" Live sweep stopped at {transform.position:F3} on {lastLiveCorridorBlock}. " +
                    $"Replanning from the last safe pose ({attempt + 1}/{ContactFlightReplans}).";
                failedPoses.Add(approach);
            }
        }

        private bool TrySelectArmApproach(Transform terminal, Transform shoulder, float usableArmReach,
            List<FlightPose> failedPoses, Func<Vector3, bool> canReach,
            Func<Vector3, Quaternion, string> recoveryBlocker, out int selectedWaypoints)
        {
            candidates.Clear();
            selectedApproach = false;
            // SPARK_FAST_AUTODRAW_V6_RECHECK_BEGIN
            if (fastHoverCache.TryGetValue(terminal.GetInstanceID(), out var saved))
            {
                Vector3 currentShoulderLocal = Quaternion.Inverse(transform.rotation) *
                    (shoulder.position - transform.position);
                Vector3 predictedShoulder = saved.Pose.Position + saved.Pose.Rotation * currentShoulderLocal;
                if ((saved.Contact - terminal.position).sqrMagnitude < .0001f &&
                    Mathf.Abs(saved.Reach - usableArmReach) < .045f &&
                    (saved.ShoulderLocal - currentShoulderLocal).sqrMagnitude < .0036f &&
                    workspace.Contains(saved.Pose.Position) &&
                    Vector3.Distance(predictedShoulder, terminal.position) <= usableArmReach - .018f &&
                    (canReach == null || canReach(predictedShoulder)) &&
                    CanOccupy(saved.Pose, out _) &&
                    (recoveryBlocker == null ||
                     recoveryBlocker(saved.Pose.Position, saved.Pose.Rotation) == null) &&
                    TryApproachRoute(CurrentPose, saved.Pose, out int cachedRouteCount, out _))
                {
                    approach = saved.Pose;
                    selectedWaypoints = cachedRouteCount;
                    Array.Copy(trialRoute, selectedRoute, cachedRouteCount);
                    selectedApproach = true;
                    lastApproachReport = "Revalidated previously successful hover destination with LIVE sweeps.";
                    return true;
                }
                fastHoverCache.Remove(terminal.GetInstanceID());
            }
            // SPARK_FAST_AUTODRAW_V6_RECHECK_END
            diagnosticTarget = terminal.position;
            diagnosticStart = transform.position;
            Vector3 shoulderOffset = Quaternion.Inverse(transform.rotation) * (shoulder.position - transform.position);
            Vector3 outward = Vector3.ProjectOnPlane(diagnosticStart - diagnosticTarget, workspace.Up);
            if (outward.sqrMagnitude < .01f) outward = workspace.LocalToWorld.MultiplyVector(Vector3.forward);
            outward.Normalize();
            float bestScore = float.PositiveInfinity;
            selectedWaypoints = 0;
            var counts = new int[5];
            var blockers = new Dictionary<string, int>(StringComparer.Ordinal);
            Vector3 firstCandidate = default;
            float minimumCandidateY = float.PositiveInfinity, maximumCandidateY = float.NegativeInfinity;
            foreach (var angles in ApproachAngles)
            foreach (float ring in ReachRings)
            foreach (float height in ShoulderHeights)
            for (int direction = 0; direction < 16; direction++)
            {
                float radius = usableArmReach * ring;
                Vector3 radial = Quaternion.AngleAxis(direction * 22.5f, workspace.Up) * outward;
                // Banking around Spark's long axis lowers the working shoulder and
                // raises the center of his torso without extending the arm.
                var facing = Quaternion.LookRotation(-radial, workspace.Up) *
                    Quaternion.AngleAxis(angles.x, Vector3.right) * Quaternion.AngleAxis(angles.y, Vector3.up);
                Vector3 shoulderPosition = diagnosticTarget + radial * radius + workspace.Up * height;
                var pose = new FlightPose(shoulderPosition - facing * shoulderOffset, facing);
                if (candidates.Count == 0) firstCandidate = pose.Position;
                minimumCandidateY = Mathf.Min(minimumCandidateY, pose.Position.y);
                maximumCandidateY = Mathf.Max(maximumCandidateY, pose.Position.y);
                Rejection result;
                string obstacle = null;
                if (radius * radius + height * height > (usableArmReach - .018f) * (usableArmReach - .018f))
                    result = Rejection.Reach;
                else if (NearFailedApproach(pose, failedPoses))
                    continue;
                else if (!workspace.Contains(pose.Position))
                    result = Rejection.Outside;
                else if (canReach != null && !canReach(shoulderPosition))
                    result = Rejection.Reach;
                else if (!CanOccupy(pose, out obstacle))
                    result = Rejection.Occupied;
                else if (recoveryBlocker != null && (obstacle = recoveryBlocker(pose.Position, pose.Rotation)) != null)
                    result = Rejection.Occupied;
                else if (!TryApproachRoute(CurrentPose, pose, out int routeCount, out obstacle))
                    result = Rejection.Corridor;
                else
                {
                    result = Rejection.Clear;
                    float score = Vector3.Distance(diagnosticStart, pose.Position) + angles.x * .002f +
                        Mathf.Abs(angles.y) * .0015f +
                        radius * .35f + height * .35f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        approach = pose;
                        selectedWaypoints = routeCount;
                        Array.Copy(trialRoute, selectedRoute, routeCount);
                        selectedApproach = true;
                    }
                }
                if (obstacle != null)
                    blockers[obstacle] = blockers.TryGetValue(obstacle, out int blocked) ? blocked + 1 : 1;
                counts[(int)result]++;
                candidates.Add(new Candidate { Position = pose.Position, Result = result });
            }

            string blocker = "none";
            int blockerCount = 0;
            foreach (var pair in blockers)
                if (pair.Value > blockerCount) { blocker = pair.Key; blockerCount = pair.Value; }
            lastApproachReport = workspace.Describe() +
                $" Spark {diagnosticStart:F3}, terminal {terminal.name} {diagnosticTarget:F3}, shoulder offset {shoulderOffset:F3}, " +
                $"sample {firstCandidate:F3}, candidate world y {minimumCandidateY:F3} to {maximumCandidateY:F3}, arm reach {usableArmReach:F3}. " +
                $"Tested {candidates.Count}, outside volume {counts[(int)Rejection.Outside]}, out of reach {counts[(int)Rejection.Reach]}, " +
                $"occupied {counts[(int)Rejection.Occupied]}, blocked route {counts[(int)Rejection.Corridor]}, clear routes {counts[(int)Rejection.Clear]}. " +
                $"Main blocker {blocker} ({blockerCount}). " +
                (selectedApproach ? $"Selected {approach.Position:F3}, rotation {approach.Rotation.eulerAngles:F1}." : "No approach selected.");
            return selectedApproach;
        }

        private static bool NearFailedApproach(FlightPose pose, List<FlightPose> failedPoses)
        {
            foreach (var failed in failedPoses)
                if ((pose.Position - failed.Position).sqrMagnitude < .12f * .12f &&
                    Quaternion.Angle(pose.Rotation, failed.Rotation) < 12f)
                    return true;
            return false;
        }

        internal IEnumerator RiseToSafeHover(Func<bool> valid)
        {
            if (!airborne || !IsSafeToFly() || valid == null || !valid()) yield break;
            CaptureBody();
            if (diagnosticWaypointCount == CruiseWaypoints && Vector3.Distance(transform.position, approach.Position) < .12f)
            {
                selectedRoute[0] = diagnosticRoute[3];
                selectedRoute[1] = diagnosticRoute[2];
                if (CanTravel(CurrentPose, selectedRoute[0], out _) &&
                    CanTravel(selectedRoute[0], selectedRoute[1], out _))
                {
                    yield return Follow(selectedRoute, 2, valid);
                    yield break;
                }
            }
            Vector3 heading = Vector3.ProjectOnPlane(transform.forward, workspace.Up);
            if (heading.sqrMagnitude < .001f)
                heading = workspace.LocalToWorld.MultiplyVector(Vector3.forward);
            float height = workspace.Height(transform.position);
            float cap = workspace.Limits.max.y * workspace.Scale.y - .025f;
            Vector3 raised = transform.position + workspace.Up * Mathf.Max(0f, Mathf.Min(.65f, cap - height));
            selectedRoute[0] = new FlightPose(raised, transform.rotation);
            selectedRoute[1] = new FlightPose(raised, Quaternion.LookRotation(heading, workspace.Up));
            if (CanTravel(CurrentPose, selectedRoute[0], out _) &&
                CanTravel(selectedRoute[0], selectedRoute[1], out _))
            {
                yield return Follow(selectedRoute, 2, valid);
                yield break;
            }

            // A banked pickup may have no straight-up escape. Recheck a short
            // outward move along the recent arrival before considering other
            // nearby headings. Follow sweeps the live movement again.
            FlightPose start = CurrentPose;
            bool atApproach = diagnosticWaypointCount > 0 && Vector3.Distance(start.Position, approach.Position) < .18f;
            Vector3 previous = diagnosticWaypointCount > 1
                ? diagnosticRoute[diagnosticWaypointCount - 2].Position : approachDeparture.Position;
            Vector3 reverse = atApproach ? previous - start.Position : -heading;
            Vector3 planarReverse = Vector3.ProjectOnPlane(reverse, workspace.Up);
            if (planarReverse.sqrMagnitude < .001f) planarReverse = -heading;
            for (int option = 0; option < 10; option++)
            {
                Vector3 offset;
                if (option == 0) offset = Vector3.ClampMagnitude(reverse, .60f);
                else if (option == 1) offset = workspace.Up * .12f;
                else
                {
                    float angle = (option - 2) * 45f;
                    Vector3 outward = Quaternion.AngleAxis(angle, workspace.Up) * planarReverse.normalized;
                    offset = outward * .45f + workspace.Up * .15f;
                }
                if (offset.sqrMagnitude < .0025f) continue;
                var exit = new FlightPose(start.Position + offset, start.Rotation);
                if (!CanTravel(start, FlightPose.Lerp(start, exit, .02f), out _, separatingFromContact: atApproach) ||
                    !CanTravel(start, exit, out _, separatingFromContact: atApproach)) continue;
                selectedRoute[0] = exit;
                lastError = null;
                yield return Follow(selectedRoute, 1, valid, separatingFromContact: atApproach);
                yield break;
            }
        }

        internal IEnumerator LandForWalking(Vector3 position, Vector3 terminal, Func<bool> valid)
        {
            lastSucceeded = false;
            lastError = null;
            if (!airborne || !groundAgent || !IsSafeToFly() || !valid() || !RefreshWorkspace(true))
                yield break;

            CaptureBody();
            Vector3 forward = Vector3.ProjectOnPlane(terminal - position, workspace.Up);
            if (forward.sqrMagnitude < .001f) forward = workspace.LocalToWorld.MultiplyVector(Vector3.forward);
            var landing = new FlightPose(position, Quaternion.LookRotation(forward, workspace.Up));
            selectedRoute[0] = landing;
            int waypointCount = 1;
            if (!CanTravel(CurrentPose, landing, out string obstruction))
            {
                waypointCount = CruiseWaypoints;
                if (!TryCruiseRoute(CurrentPose, landing, selectedRoute, out obstruction) &&
                    !TryCruiseRoute(CurrentPose, landing, selectedRoute, out obstruction, .45f))
                {
                    lastError = "Landing route blocked by " + obstruction + ".";
                    yield break;
                }
            }
            yield return Follow(selectedRoute, waypointCount, valid);
            if (!string.IsNullOrEmpty(lastError) || !valid()) yield break;

            var filter = new NavMeshQueryFilter { agentTypeID = groundAgent.agentTypeID, areaMask = groundAgent.areaMask };
            if (!NavMesh.SamplePosition(transform.position, out var hit, .065f, filter) ||
                Vector3.Distance(hit.position, position) > .065f)
            {
                Fail("The planned walking surface is no longer available at the landing point.");
                yield break;
            }
            groundAgent.enabled = true;
            if (!groundAgent.isOnNavMesh)
            {
                groundAgent.enabled = false;
                Fail("Spark could not resume walking at the planned landing point.");
                yield break;
            }
            RestoreGrounding();
            lastSucceeded = true;
        }

        private void OnDrawGizmosSelected()
        {
            if (!Application.isPlaying || candidates.Count == 0) return;
            Matrix4x4 previous = Gizmos.matrix;
            Gizmos.matrix = workspace.LocalToWorld;
            Gizmos.color = new Color(.2f, .65f, 1f, .8f);
            Gizmos.DrawWireCube(workspace.Limits.center, workspace.Limits.size);
            Gizmos.matrix = previous;
            Gizmos.DrawWireSphere(diagnosticTarget, .045f);
            foreach (var candidate in candidates)
            {
                Gizmos.color = candidate.Result switch
                {
                    Rejection.Clear => new Color(.25f, 1f, .4f, .65f),
                    Rejection.Outside => new Color(.9f, .25f, .3f, .45f),
                    Rejection.Reach => new Color(.6f, .45f, 1f, .45f),
                    _ => new Color(1f, .65f, .15f, .6f)
                };
                Gizmos.DrawSphere(candidate.Position, .014f);
            }
            if (!selectedApproach) return;
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(approach.Position, .055f);
            Gizmos.DrawLine(approach.Position, diagnosticTarget);
            Vector3 from = diagnosticStart;
            for (int i = 0; i < diagnosticWaypointCount; i++)
            {
                var waypoint = diagnosticRoute[i];
                Gizmos.DrawLine(from, waypoint.Position);
                from = waypoint.Position;
            }
        }

        public bool RequestTakeoff(out string response)
        {
            if (!isActiveAndEnabled || (manualAction != null) ||
                (GetComponent<SparkNativeWireCinematic>() is SparkNativeWireCinematic c && c.IsPerforming))
            { response = "Flight controller busy with a wire or another action."; return false; }
            if (airborne) { response = FlightStatus; return true; }
            if (!BeginFlight()) { response = lastError; return false; }
            manualAction = StartCoroutine(ManualTakeoff());
            response = "Spark is taking off and will hover above the workstation. No circuit changes.";
            return true;
        }
        private IEnumerator ManualTakeoff()
        {
            yield return null; // StartCoroutine handle assigned before possible immediate failure.
            lastError = null;
            lastSucceeded = false;
            if (!RefreshWorkspace(false)) { manualAction = null; yield break; }
            CaptureBody();
            Vector3 target = transform.position + workspace.Up * takeoffRise;
            selectedRoute[0] = new FlightPose(target, transform.rotation);
            yield return Follow(selectedRoute, 1, IsSafeToFly, easeMotion: true);
            lastSucceeded = string.IsNullOrEmpty(lastError);
            manualAction = null;
        }
        public bool RequestFlyToSelected(out string response)
        {
            if (manualAction != null || moving)
            { response = "Flight is busy. Wait for the current operation or request hover."; return false; }
            if (!IsSafeToFly() || !executive.ActiveSelectionController ||
                !executive.ActiveSelectionController.SelectedObject)
            { response = "Select an active level terminal or component and ensure flight is safe."; return false; }
            var manager = executive.ActiveLevelManager;
            var level = manager ? SparkAILevelContext.Capture(manager) : default;
            Transform target = executive.ActiveSelectionController.SelectedObject.transform;
            if (!level.Layout || !target || !target.gameObject.activeInHierarchy ||
                !target.IsChildOf(level.Layout.transform))
            { response = "Selected target is not within the active practice level."; return false; }

            // Observation flight does not need a precise hand-contact pose. Do not borrow
            // a native wiring, device or original-arm operation for this visual request.
            var performer = GetComponent<SparkNativeWireCinematic>();
            var wire = GetComponent<SparkNativeWireDirector>();
            var hub = GetComponent<SparkEngineeringControlHub>();
            var device = GetComponent<SparkEngineeringDeviceOperator>();
            var arms = GetComponent<SparkTelescopicArms>();
            bool OwnershipClear() => (!performer || !performer.IsPerforming) &&
                (!wire || !wire.IsBusy) && (!hub || !hub.IsExecuting) &&
                (!device || !device.IsBusy) && (!arms || arms.AreOriginalArmsResting) &&
                character.State != SparkState.Walking;
            if (!OwnershipClear())
            { response = "Spark's native tools, hands or navigation are busy. Finish or cancel that operation first."; return false; }

            Vector3 targetOrigin = target.position;
            Func<bool> stillValid = () => IsSafeToFly() && OwnershipClear() && manager &&
                executive.ActiveLevelManager == manager && target && target.gameObject.activeInHierarchy &&
                Vector3.Distance(target.position, targetOrigin) <= .015f &&
                executive.ActiveSelectionController && executive.ActiveSelectionController.SelectedObject &&
                executive.ActiveSelectionController.SelectedObject.transform == target &&
                SparkAILevelContext.Capture(manager).Layout == level.Layout;
            trackedSelected = target;
            lastSucceeded = false;
            lastError = null;
            manualSelectionActive = true;
            manualAction = StartCoroutine(ManualFlyToSelected(target, stillValid));
            response = "Planning a safe upright flight near the selected active-level object. " +
                "Arrival is pending. Use 'spark flight status' for the result. No circuit edits.";
            return true;
        }

        // Only the ordinary fly-to-selected command uses this route. The original
        // FlyToArmReach contact solver, cache, precise reach and recovery are unchanged.
        private IEnumerator ManualFlyToSelected(Transform target, Func<bool> valid)
        {
            try
            {
                yield return null; // The coroutine handle is assigned before possible failure.
                if (!valid()) { Fail("Selected-object flight cancelled: context or ownership changed."); yield break; }
                if (!RefreshWorkspace(true)) yield break;
                Physics.SyncTransforms();
                CaptureBody();
                var origin = CurrentPose;
                var returnPose = airborne ? new FlightPose(home, homeRotation) : origin;
                float started = Time.realtimeSinceStartup;
                // A component's pivot is not necessarily at its physical center.
                Bounds bounds = new Bounds(target.position, Vector3.zero);
                bool hasBounds = false;
                foreach (var collider in target.GetComponentsInChildren<Collider>())
                {
                    if (!collider || !collider.enabled || collider.isTrigger || IsOwn(collider)) continue;
                    if (!hasBounds) { bounds = collider.bounds; hasBounds = true; }
                    else bounds.Encapsulate(collider.bounds);
                }
                Vector3 up = workspace.Up;
                Vector3 outward = Vector3.ProjectOnPlane(origin.Position - bounds.center, up);
                if (outward.sqrMagnitude < .001f) outward = Vector3.ProjectOnPlane(-transform.forward, up);
                if (outward.sqrMagnitude < .001f)
                    outward = Vector3.ProjectOnPlane(workspace.LocalToWorld.MultiplyVector(Vector3.forward), up);
                if (outward.sqrMagnitude < .001f) { Fail("No valid tabletop heading for observation flight."); yield break; }
                outward.Normalize();
                float top = Mathf.Abs(up.x) * bounds.extents.x + Mathf.Abs(up.y) * bounds.extents.y +
                    Mathf.Abs(up.z) * bounds.extents.z;
                float radius = .45f;
                foreach (var probe in bodyProbes) radius = Mathf.Max(radius, probe.Radius * 1.8f);
                bool found = false;
                string blocker = "no distinct destination within the tabletop flight volume";
                int waypointCount = 0;
                FlightPose goal = default;
                for (int i = 0; i < ObservationCandidateCount; i++)
                {
                    // Budget planning across rendered frames; never disable a collider.
                    if (i > 0 && i % 3 == 0) { yield return null; Physics.SyncTransforms(); }
                    if (!valid() || !workspace.IsCurrent ||
                        Vector3.Distance(origin.Position, transform.position) > .015f ||
                        Quaternion.Angle(origin.Rotation, transform.rotation) > 2f ||
                        Time.realtimeSinceStartup - started >= motionTimeoutSeconds)
                    { Fail("Observation planning interrupted: selection, pose, workspace, ownership or time limit changed."); yield break; }
                    int side = i % 9;
                    Vector3 radial = Quaternion.AngleAxis(side * 45f, up) * outward;
                    Quaternion facing = Quaternion.LookRotation(-radial, up);
                    // Keep the lowest conservative body probe above the selected object.
                    float lowest = float.PositiveInfinity;
                    foreach (var probe in bodyProbes)
                        lowest = Mathf.Min(lowest, Vector3.Dot(facing * probe.Offset, up) - probe.Radius);
                    float lift = top + Mathf.Max(takeoffRise, .10f - lowest) + (i / 9) * .32f;
                    var candidate = new FlightPose(bounds.center + (side == 8 ? Vector3.zero : radial * radius) + up * lift, facing);
                    if (!workspace.Contains(candidate.Position) ||
                        Vector3.Distance(origin.Position, candidate.Position) < ObservationMinimumTravel) continue;
                    if (!CanOccupy(candidate, out string why)) { blocker = why; continue; }
                    // Verify the home corridor FIRST: TryApproachRoute reuses trialRoute.
                    // Never claim arrival at a destination that lacks a checked return path.
                    if (!CanTravel(candidate, returnPose, out why) &&
                        !TryApproachRoute(candidate, returnPose, out _, out why))
                    { blocker = "return corridor: " + why; continue; }
                    if (CanTravel(origin, candidate, out why))
                    {
                        selectedRoute[0] = candidate;
                        waypointCount = 1;
                    }
                    else if (TryApproachRoute(origin, candidate, out waypointCount, out why))
                        Array.Copy(trialRoute, selectedRoute, waypointCount);
                    else { blocker = "outbound corridor: " + why; continue; }
                    goal = candidate;
                    found = true;
                    break;
                }
                if (!found) { Fail("No safe upright observation route to " + target.name + ": " + blocker + "."); yield break; }
                if (!valid() || !workspace.IsCurrent || !BeginFlight())
                { if (string.IsNullOrEmpty(lastError)) Fail("Observation flight authorization ended before launch."); yield break; }
                // Preserve existing landing/recovery diagnostics without populating the
                // native contact cache or marking a hand-contact approach successful.
                approach = goal;
                approachDeparture = origin;
                approachedContact = null;
                selectedApproach = true;
                diagnosticStart = origin.Position;
                diagnosticTarget = bounds.center;
                diagnosticWaypointCount = waypointCount;
                Array.Copy(selectedRoute, diagnosticRoute, waypointCount);
                lastApproachReport = "Selected-object observation route: " + waypointCount + " swept waypoint(s), destination " + goal.Position.ToString("F3") + ".";
                lastError = null;
                Debug.Log("[Spark Flight] " + lastApproachReport, this);
                yield return Follow(selectedRoute, waypointCount, valid, target, started, easeMotion: true);
                if (!string.IsNullOrEmpty(lastError)) yield break;
                if (!valid() || !workspace.IsCurrent || !airborne ||
                    Vector3.Distance(transform.position, goal.Position) > .025f ||
                    Quaternion.Angle(transform.rotation, goal.Rotation) > 2f ||
                    Vector3.Distance(origin.Position, transform.position) < ObservationMinimumTravel - .005f)
                { Fail("Selected-object flight arrival was not verified."); yield break; }
                lastSucceeded = true;
                Debug.Log("[Spark Flight] Selected-object arrival verified: " + target.name + " at " + transform.position.ToString("F3") + ".", this);
            }
            finally
            {
                moving = false;
                manualSelectionActive = false;
                manualAction = null;
            }
        }

        public bool RequestLanding(out string response)
        {
            if (!airborne) { response = "Spark is already on the ground."; return true; }
            var performer = GetComponent<SparkNativeWireCinematic>();
            if (performer && performer.IsPerforming) { response = "Cannot land while an actual cable is being attached."; return false; }
            if (manualAction != null) { response = "Flight is busy. Say 'spark hover' first."; return false; }
            manualAction = StartCoroutine(ManualLand());
            response = "Spark is returning to his previous safe ground position.";
            return true;
        }
        private IEnumerator ManualLand()
        {
            yield return null;
            lastError = null;
            lastSucceeded = false;
            if (!RefreshWorkspace(false)) { manualAction = null; yield break; }
            CaptureBody();
            var landing = new FlightPose(home, homeRotation);
            float started = Time.realtimeSinceStartup;
            bool routeReady = TryApproachRoute(CurrentPose, landing, out int count, out string obstacle);
            if (!routeReady)
            {
                yield return RiseToSafeHover(IsSafeToFly);
                routeReady = TryApproachRoute(CurrentPose, landing, out count, out obstacle);
            }
            if (!routeReady)
            {
                Fail("Landing corridor is blocked by " + obstacle + ". Spark remains hovering.");
                manualAction = null;
                yield break;
            }
            Array.Copy(trialRoute, selectedRoute, count);
            yield return Follow(selectedRoute, count, IsSafeToFly, approachStarted: started, easeMotion: true);
            if (string.IsNullOrEmpty(lastError) && groundAgent && agentWasEnabled)
            {
                var filter = new NavMeshQueryFilter { agentTypeID = groundAgent.agentTypeID, areaMask = groundAgent.areaMask };
                if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, .14f, filter) ||
                    Vector3.Distance(hit.position, transform.position) > .14f)
                    Fail("Landing site is no longer on a valid NavMesh; Spark remains hovering.");
            }
            if (string.IsNullOrEmpty(lastError))
            {
                RestoreGrounding();
                lastSucceeded = true;
            }
            manualAction = null;
        }
        private void EnsureThrusters()
        {
            if (!createSubtleThrusterParticles) return;
            if (!leftThruster) leftThruster = CreateThruster("Spark_Thruster_L", "Ankle_L");
            if (!rightThruster) rightThruster = CreateThruster("Spark_Thruster_R", "Ankle_R");
            if (leftThruster && !leftThruster.isPlaying) leftThruster.Play();
            if (rightThruster && !rightThruster.isPlaying) rightThruster.Play();
        }

        internal void UpdateVisualThrust(float idleThrottle, float dt, float shellHeight, Vector3? outlet)
        {
            if (!createSubtleThrusterParticles || !isActiveAndEnabled) return;
            float demand = GroundedVisualThrust;
            if (airborne)
            {
                float clearance = Vector3.Distance(transform.position, home) / Mathf.Max(.12f, takeoffRise * .65f);
                demand = Mathf.SmoothStep(GroundedVisualThrust, moving ? .91f : idleThrottle, clearance);
            }
            visualThrust = Mathf.Lerp(Mathf.Max(visualThrust, GroundedVisualThrust), demand, 1f - Mathf.Exp(-12f * dt));
            if (outlet.HasValue && EnsurePlasma())
            {
                // The spill light owns the plume's parent. Place it before the
                // world-space nozzle attachment so it cannot move the exhaust twice.
                plasmaLight.transform.position = outlet.Value + Vector3.down * shellHeight * .09f;
                VisualPlume.enabled = true;
                VisualPlume.transform.SetPositionAndRotation(outlet.Value, Quaternion.Euler(90f, 0f, 0f));
                VisualPlume.transform.localScale = shellHeight * new Vector3(.39f, .39f, Mathf.Lerp(.21f, .54f, visualThrust));
                plasmaMaterial.SetFloat(PlasmaIntensity, visualThrust);
                plasmaLight.enabled = true;
                plasmaLight.range = shellHeight * .48f;
                plasmaLight.intensity = visualThrust * .37f;
                return;
            }
            if (VisualPlume) VisualPlume.enabled = false;
            if (plasmaLight) plasmaLight.enabled = false;
            EnsureThrusters();
            if (leftThruster) Place(leftThruster, "Ankle_L");
            if (rightThruster) Place(rightThruster, "Ankle_R");
            if (Mathf.Abs(visualThrust - appliedVisualThrust) < .02f) return;
            Tune(leftThruster);
            Tune(rightThruster);
            appliedVisualThrust = visualThrust;

            void Place(ParticleSystem exhaust, string bone)
            {
                var anchor = character ? character.GetAnchor(bone) : null;
                exhaust.transform.SetPositionAndRotation(anchor ? anchor.position : transform.position,
                    Quaternion.LookRotation(-transform.up, transform.forward));
            }
            void Tune(ParticleSystem exhaust)
            {
                if (!exhaust) return;
                var main = exhaust.main;
                main.startSpeed = Mathf.Lerp(.38f, .96f, visualThrust);
                main.startSize = Mathf.Lerp(.026f, .046f, visualThrust);
                var emission = exhaust.emission;
                emission.rateOverTime = Mathf.Lerp(10f, 44f, visualThrust);
            }
        }

        private static readonly int PlasmaIntensity = Shader.PropertyToID("_Intensity");
        private bool plasmaShaderMissing;

        private bool EnsurePlasma()
        {
            if (VisualPlume) return true;
            if (plasmaShaderMissing) return false;
            var shader = Resources.Load<Shader>("SparkFlightPlasma");
            if (!shader || !shader.isSupported) { plasmaShaderMissing = true; return false; }

            var plume = new GameObject("Spark existing nozzle plasma");
            // The nozzle's world pose is supplied by the production model each frame.
            plume.transform.SetParent(transform, false);
            var parentScale = transform.lossyScale;
            var mount = plume.transform;
            mount.localScale = new Vector3(1f / parentScale.x, 1f / parentScale.y, 1f / parentScale.z);
            var surface = new GameObject("Cyan exhaust");
            surface.layer = gameObject.layer;
            surface.transform.SetParent(mount, false);
            plasmaMaterial = new Material(shader) { name = "Spark airborne plasma" };
            plasmaMesh = new Mesh { name = "Spark soft exhaust volume" };
            const int planes = 3;
            var positions = new Vector3[planes * 4];
            var uv = new Vector2[positions.Length];
            var indices = new int[planes * 6];
            for (int i = 0; i < planes; i++)
            {
                var edge = Quaternion.AngleAxis(i * 180f / planes, Vector3.forward) * Vector3.right * .5f;
                int vertex = i * 4, index = i * 6;
                positions[vertex] = -edge;
                positions[vertex + 1] = edge;
                positions[vertex + 2] = edge + Vector3.forward;
                positions[vertex + 3] = -edge + Vector3.forward;
                uv[vertex] = Vector2.zero;
                uv[vertex + 1] = Vector2.right;
                uv[vertex + 2] = Vector2.one;
                uv[vertex + 3] = Vector2.up;
                indices[index] = vertex;
                indices[index + 1] = vertex + 2;
                indices[index + 2] = vertex + 1;
                indices[index + 3] = vertex;
                indices[index + 4] = vertex + 3;
                indices[index + 5] = vertex + 2;
            }
            plasmaMesh.vertices = positions;
            plasmaMesh.uv = uv;
            plasmaMesh.triangles = indices;
            surface.AddComponent<MeshFilter>().sharedMesh = plasmaMesh;
            VisualPlume = surface.AddComponent<MeshRenderer>();
            VisualPlume.sharedMaterial = plasmaMaterial;
            VisualPlume.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            VisualPlume.receiveShadows = false;
            plasmaLight = plume.AddComponent<Light>();
            plasmaLight.type = LightType.Point;
            plasmaLight.shadows = LightShadows.None;
            plasmaLight.color = new Color(.10f, .72f, 1f);
            plasmaLight.enabled = false;
            return true;
        }
        private ParticleSystem CreateThruster(string name, string bone)
        {
            Transform anchor = character ? character.GetAnchor(bone) : null;
            var obj = new GameObject(name);
            // Production keeps the original joint hierarchy for pose evaluation with LOD0 inactive.
            obj.transform.SetParent(transform, false);
            obj.transform.SetPositionAndRotation(anchor ? anchor.position : transform.position,
                Quaternion.LookRotation(-transform.up, transform.forward));
            var particles = obj.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.startLifetime = .30f;
            main.startSpeed = .32f;
            main.startSize = .045f;
            main.maxParticles = 30;
            main.startColor = new Color(.12f, .72f, 1f, .75f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            var effects = Resources.Load<ProjectSpark.UniversalVFX.SparkVFXDatabase>("SparkVFXDatabase");
            if (effects && effects.particleMaterial && obj.TryGetComponent<ParticleSystemRenderer>(out var renderer))
            {
                renderer.sharedMaterial = effects.particleMaterial;
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.lengthScale = 1.4f;
                renderer.velocityScale = .35f;
            }
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, .12f));
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(new Color(.7f, .95f, 1f), 0f),
                new GradientColorKey(new Color(.12f, .52f, 1f), 1f) },
                new[] { new GradientAlphaKey(.74f, 0f), new GradientAlphaKey(.52f, .3f), new GradientAlphaKey(0f, 1f) });
            var color = particles.colorOverLifetime;
            color.enabled = true;
            color.color = fade;
            var emission = particles.emission;
            emission.rateOverTime = 15f;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = .025f;
            return particles;
        }
        private void DisableThrusters()
        {
            visualThrust = 0f;
            appliedVisualThrust = -1f;
            if (VisualPlume) VisualPlume.enabled = false;
            if (plasmaLight) plasmaLight.enabled = false;
            if (leftThruster) leftThruster.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (rightThruster) rightThruster.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        public static bool TryHandleFrom(SparkProExecutive source, string command, out string answer)
        {
            answer = null;
            if (!source || string.IsNullOrWhiteSpace(command)) return false;
            string q = command.Trim().TrimEnd('?', '.', '!').ToLowerInvariant();
            if (q != "spark take off" && q != "take off" && q != "spark fly" &&
                q != "spark land" && q != "land spark" && q != "spark hover" &&
                q != "spark flight status" && q != "flight status" &&
                q != "spark fly to selected" && q != "fly to selected") return false;
            var flight = source.GetComponent<SparkV5FlightController>();
            if (!flight) { answer = "Spark's flight controller is not installed. Run AAA Laboratory > 25 - Bind Flight v13."; return true; }
            if (source.ExamMode) { answer = "Independent examination mode blocks AI flight actions."; return true; }
            if (q == "spark flight status" || q == "flight status") answer = flight.FlightStatus;
            else if (q == "spark land" || q == "land spark") flight.RequestLanding(out answer);
            else if (q == "spark fly to selected" || q == "fly to selected")
                flight.RequestFlyToSelected(out answer);
            else if (q == "spark hover")
            {
                if (source.GetComponent<SparkNativeWireCinematic>() is SparkNativeWireCinematic performer && performer.IsPerforming)
                    answer = "Cannot interrupt active native wiring with a manual hover command; use the native cancel command.";
                else { flight.StopMotionAndHover(); answer = flight.FlightStatus; }
            }
            else flight.RequestTakeoff(out answer);
            return true;
        }
    }
}
