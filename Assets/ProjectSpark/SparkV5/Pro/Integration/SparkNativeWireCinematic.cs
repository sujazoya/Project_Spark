using System;
using System.Collections;
using System.Collections.Generic;
using ProjectSpark.AdaptiveBody;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.Shelf;
using UnityEngine;
using UnityEngine.AI;

namespace ProjectSpark.SparkV5.Pro
{
    /// <summary>
    /// Visual and locomotion executor for the *existing* native-wire director.
    /// No fake cable and no direct circuit graph mutation. The player's wire port
    /// is the sole owner of the physical cable and the electrical link.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(850)] // Sample the original hand after character animation and the 825 arm solve.
    public sealed class SparkNativeWireCinematic : MonoBehaviour
    {
        [Header("Authoritative existing services")]
        [SerializeField] private SparkProCharacter character;
        [SerializeField] private SparkProExecutive executive;
        [SerializeField] private NavMeshAgent navigation;
        [SerializeField] private SparkV5FlightController flight;
        [SerializeField] private bool autoFlyWhenWalkingCannotReach = true;
        // SPARK_FAST_AUTODRAW_V6_POLICY_BEGIN
        [SerializeField] private bool preferFlightForOriginalHand;
        // SPARK_FAST_AUTODRAW_V6_POLICY_END
        [SerializeField] private bool allowReviewedPointerFallback;

        [Header("Navigation: no teleport or unverified floor sliding")]
        [SerializeField] private bool enableExistingAgentWhenNavMeshValid = true;
        [SerializeField, Range(0.1f, 1.0f)] private float maximumAgentStartOffset = 0.25f;
        [SerializeField, Range(0.15f, 1.5f)] private float desiredWorkbenchReach = 0.52f;
        [SerializeField, Range(2f, 40f)] private float walkTimeoutSeconds = 20f;
        [SerializeField, Range(0.2f, 3f)] private float walkingSpeed = 1.0f;

        [Header("Physical hand performance")]
        [SerializeField, Range(0.15f, 2.0f)] private float reachSeconds = 0.65f;
        [SerializeField, Range(0.05f, 1f)] private float gripPauseSeconds = 0.2f;
        [SerializeField, Range(0.05f, 1f)] private float releasePauseSeconds = 0.28f;
        [SerializeField, Range(1f, 25f)] private float ikBlendSpeed = 14f;
        [SerializeField, Range(0.01f, 0.2f)] private float handTipOffset = 0.045f;
        [SerializeField] private bool useLeftHandForSupport = true;

        [Header("Teaching narrative")]
        [SerializeField] private bool announceEachWire = true;

        [Header("Physical cable")]
        [Tooltip("Zero selects a lead with the confirmed span plus the handling allowance.")]
        [SerializeField, Min(0)] private float cableRestLength;
        [SerializeField, Range(.25f, 2f)] private float handlingAllowance = .9f;
        [SerializeField, Range(8, 48)] private int cableSegments = 24;
        [SerializeField, Range(2, 16)] private int cableIterations = 7;
        [SerializeField, Range(0f, 2f)] private float cableGravity = 1f;
        [SerializeField, Range(.01f, .4f)] private float cableDamping = .09f;
        [SerializeField, Range(0f, 1f)] private float cableBendStiffness = .12f;
        [SerializeField, Range(.004f, .06f)] private float cableCollisionRadius = .02f;
        [SerializeField, Range(0f, .1f)] private float maximumCableExtension = .025f;
        [SerializeField] private LayerMask cableCollisionLayers = ~0;
        [SerializeField, Range(.015f, .1f)] private float insertionDistance = .035f;
        [SerializeField, Range(.05f, .6f)] private float insertionSeconds = .22f;
        [SerializeField, Range(.0005f, .015f)] private float settlingTolerance = .003f;

        public enum CableStage { Idle, Prepare, SourceAttached, Grip, Carrying, Aligning, Inserting, Attached, Settling, Complete, Cancelled, Retracting,
            PreGrip, GripClosure, GripVerified, Lift, PreInsert, Release, Extracting, Storing }
        private CableStage stage;
        public event Action StageChanged;
        public CableStage Stage
        {
            get => stage;
            private set
            {
                if (stage == value) return;
                stage = value;
                StageChanged?.Invoke();
            }
        }
        public bool IsPhysicalCable => physicalPort && !physicalPort.UsesPlayerPointer;
        private readonly SparkCableSimulation cable = new SparkCableSimulation();
        private SparkAINativeSignalWirePort extractionPort;
        private readonly Collider[] socketOverlaps = new Collider[16];
        private readonly Vector3[] stanceCorners = new Vector3[64];
        private readonly Vector3[] groundRouteCorners = new Vector3[64];
        private NavMeshPath stancePath, carryPath;
        private static readonly float[] ApproachStandoffs = { .38f, .55f, .85f, 1.2f, 1.6f, 2.1f };
        private SparkAINativeSignalWirePort physicalPort;
        private Transform attachedSource;
        private bool usingPlayerPointer;
        private Vector3 pointerStart, pointerEnd;
        private float pointerStarted;
        private float insertionProgress;

        private struct HandRig
        {
            public Transform Shoulder, Elbow, Wrist, Thumb, Index, Middle;
            public Transform LeftShoulder, LeftElbow, LeftWrist;
            public bool IsReady => Shoulder && Elbow && Wrist && Thumb && Index && Middle;
            public Vector3 GripPoint => Vector3.Lerp(Thumb.position, (Index.position + Middle.position) * .5f, .65f);
        }

        private HandRig[] handRigs;
        private SparkAAANarrationDirector narration;
        private SparkWorkbenchNavigation surfaceNavigation;
        private Transform shoulderR => handRigs[0].Shoulder;
        private Transform elbowR => handRigs[0].Elbow;
        private Transform wristR => handRigs[0].Wrist;
        private SparkAINativeWirePort livePort;
        private bool usingCable, trackingHands, stageActive, reaching;
        private SparkTelescopicNativeWireBridge telescopicBridge;
        private SparkTelescopicArms pressingArm;
        private SparkTelescopicArms boardTravelArm;
        private float WireWalkingSpeed => boardTravelArm ? Mathf.Min(3f, walkingSpeed * 1.25f) : walkingSpeed;
        private Vector3 gripTarget;
        private const float CarryReach = .40f;
        private const float WalkingCarrySideClearance = .10f;
        private bool trackingCarryPose;
        private Vector3 appliedCableGrip;
        private Vector3 previewRootPosition;
        private float ikWeight;
        private bool activatedAgent;
        private float previousAgentSpeed;
        private float previousStoppingDistance;
        private static readonly float[] LaunchStandoffs = { .8f, 1.2f, 1.6f };
        private string failure;
        private bool succeeded;

        private string workstationGroundAudit = string.Empty;
        public string WorkstationGroundAudit => workstationGroundAudit;

        private void RecordWorkstationGround(string message)
        {
            if (!workstationWithdrawalArm) return;
            if (workstationGroundAudit.Length < 6000)
                workstationGroundAudit += (workstationGroundAudit.Length == 0 ? "" : " | ") + message;
            Debug.Log("[Spark V30.4.3] " + message, this);
        }

        private string GroundRouteEvidence(Vector3 destination)
        {
            if (!HasNavMesh) return $"root={transform.position:F3}; goal={destination:F3}; NavMesh unavailable";
            return $"root={transform.position:F3}; agent={navigation.nextPosition:F3}; goal={destination:F3}; " +
                $"remaining={navigation.remainingDistance:F3}; speed={navigation.speed:F3}; velocity={navigation.velocity.magnitude:F3}; " +
                $"baseOffset={navigation.baseOffset:F3}; stopped={navigation.isStopped}; hasPath={navigation.hasPath}; " +
                $"pending={navigation.pathPending}; path={navigation.pathStatus}; updatePosition={navigation.updatePosition}";
        }

        public string LastError => failure;
        public bool Succeeded => succeeded;
        public bool IsPerforming => stageActive;
        public float SuggestedWireTimeoutSeconds =>
            walkTimeoutSeconds * 2f + reachSeconds * 2f + gripPauseSeconds + releasePauseSeconds + 4f +
            (flight ? flight.WireFlightTimeBudgetSeconds : 0f);
        public bool HasRig => handRigs != null && handRigs.Length > 0 && handRigs[0].IsReady;
        public bool HasNavMesh => navigation && navigation.isActiveAndEnabled && navigation.isOnNavMesh;
        public bool TryMeasureHeldCable(out Vector3 end, out float restLength, out float routeLength, out float extension)
        {
            end = default;
            restLength = routeLength = extension = 0f;
            var points = cable.Points;
            if (!usingCable || points == null || points.Length < 2) return false;
            end = points[points.Length - 1];
            restLength = cable.Length;
            extension = cable.Extension;
            for (int i = 1; i < points.Length; i++)
                routeLength += Vector3.Distance(points[i - 1], points[i]);
            return true;
        }

        public bool TryGetHeldCableGrip(out Vector3 position)
        {
            if (usingCable && HasRig)
            {
                position = appliedCableGrip;
                return true;
            }
            position = default;
            return false;
        }

        public bool TryMeasureNativeMotion(out NativeMotionSample sample)
        {
            sample = default;
            var arm = GetComponent<SparkTelescopicArms>();
            if (!arm || !arm.IsBound) return false;
            arm.SampleNativeGrip(out sample.Aperture, out sample.EndDiameter, out sample.WristAxisError,
                out sample.ExtensionRatio, out sample.IkCorrection, out sample.RestOffset);
            sample.HandPositionError = arm.RightGripError;
            sample.FrameMilliseconds = Time.unscaledDeltaTime * 1000f;
            if (!usingCable || !attachedSource || cable.Points == null) return true;
            sample.CableContacts = cable.Contacts;
            sample.KnotMotion = cable.LastKnotMotion;
            sample.CableStretch = cable.Extension;
            sample.PreviewGap = Vector3.Distance(cable.Points[cable.Points.Length - 1], appliedCableGrip);
            SparkAINativeSignalWirePort.TryValidateCableGeometry(cable.Points, attachedSource.position, cable.Length,
                maximumCableExtension, out sample.PathLength, out sample.PeakSegmentRatio, out _);
            return true;
        }

        public struct NativeMotionSample
        {
            public float Aperture, EndDiameter, WristAxisError, ExtensionRatio, IkCorrection, RestOffset;
            public float HandPositionError, FrameMilliseconds, KnotMotion, CableStretch, PreviewGap, PathLength, PeakSegmentRatio;
            public int CableContacts;
        }

        private void Awake()
        {
            if (!character) character = GetComponent<SparkProCharacter>();
            if (!executive) executive = GetComponent<SparkProExecutive>();
            if (!navigation) navigation = GetComponent<NavMeshAgent>();
            if (!flight) flight = GetComponent<SparkV5FlightController>();
            narration = GetComponent<SparkAAANarrationDirector>();
            adaptiveBody = GetComponent<SparkAdaptiveBodyOrchestrator>();
            nativeArms = GetComponent<SparkTelescopicArms>();
        }

        private void OnDisable() { CancelPerformance(); }

        public void CancelPerformance()
        {
            if (extractionPort) extractionPort.EndWithdrawal();
            extractionPort = null;
            if (pressingArm && !pressingArm.IsRightArmResting) pressingArm.RetractRight();
            pressingArm = null;
            if (telescopicBridge) telescopicBridge.ReleaseArm();
            CompleteAdaptiveMotion();
            if (flight && stageActive) flight.StopMotionAndHover();
            usingCable = false;
            trackingCarryPose = false;
            usingPlayerPointer = false;
            physicalPort = null;
            attachedSource = null;
            if (stageActive && !succeeded) Stage = CableStage.Cancelled;
            livePort = null;
            trackingHands = false;
            surfaceNavigation = null;
            ikWeight = 0f;
            stageActive = false;
            if (character) { character.StopNavigation(); character.ClearGesture(); }
            RestoreAgent();
            EndBoardTravel();
            EndWorkstationWithdrawal();
        }

        private SparkAdaptiveBodyOrchestrator adaptiveBody;
        private SparkTelescopicArms nativeArms;
        private string adaptiveAction;

        private bool BeginAdaptiveMotion(string action, Transform target, Func<bool> authorized)
        {
            if (!adaptiveBody || !adaptiveBody.SupervisesMotion) return true;
            if (!adaptiveBody.ObserveAuthorizedNativeMotion(action, target, authorized))
                return Fail(adaptiveBody.LastReason);
            adaptiveAction = action;
            return true;
        }

        private void CompleteAdaptiveMotion()
        {
            if (adaptiveBody && adaptiveAction != null)
                adaptiveBody.ObserveNativeMotionFinished(adaptiveAction, succeeded);
            adaptiveAction = null;
        }

        private bool BindRig()
        {
            if (!character) return Fail("SparkProCharacter is missing; cannot animate real hands.");
            if (HasRig) return true;
            handRigs = new HandRig[character.RigCount];
            for (int i = 0; i < handRigs.Length; i++)
            {
                var index = character.GetAnchor("FingerTip0_R", i);
                var middle = character.GetAnchor("FingerTip1_R", i);
                handRigs[i] = new HandRig
                {
                    Shoulder = character.GetAnchor("Shoulder_R", i),
                    Elbow = character.GetAnchor("Elbow_R", i),
                    Wrist = character.GetAnchor("Wrist_R", i),
                    Thumb = character.GetAnchor("Thumb_R", i),
                    Index = index ? index : character.GetAnchor("Finger0_R", i),
                    Middle = middle ? middle : character.GetAnchor("Finger1_R", i),
                    LeftShoulder = character.GetAnchor("Shoulder_L", i),
                    LeftElbow = character.GetAnchor("Elbow_L", i),
                    LeftWrist = character.GetAnchor("Wrist_L", i)
                };
            }
            if (!HasRig) return Fail("Spark's real arm or grip pivots are missing.");
            return true;
        }

        private bool Fail(string why)
        {
            failure = why;
            Debug.LogWarning("[Spark Wire Performance] " + why, this);
            return false;
        }

        private void Narrate(string message)
        {
            if (announceEachWire && executive && !narration) executive.PublishWirePerformanceNarration(message);
            Debug.Log("[Spark Wire Performance] " + message, this);
        }

        private bool PrepareNavigation(SparkWorkbenchNavigation workbench, Transform layout)
        {
            if (flight && flight.ManualFlightIsBusy)
                return Fail("Wait for Spark's manual flight to finish before wiring.");
            if (flight && flight.IsFlying) return true; // Airborne: flight safely owns root movement.
            if (!navigation)
            {
                if (autoFlyWhenWalkingCannotReach && flight && flight.AllowAutoWiringFlight) return true;
                return Fail("Spark has no NavMeshAgent. Bind its existing navigation component.");
            }
            if (character && character.NavigationAgent != navigation)
                return Fail("SparkProCharacter's navigation reference does not match the on-character NavMeshAgent. Run the v12.2 binder.");
            if (!navigation.enabled && !enableExistingAgentWhenNavMeshValid)
                return Fail("Navigation is disabled on Spark's character prefab.");
            if (workbench && (!navigation.enabled || workbench.NeedsRefresh(navigation, layout)))
                workbench.TryPrepare(character, layout, out _, out _, out _, Mathf.Min(maximumAgentStartOffset, .06f));
            if (!navigation.enabled)
            {
                var filter = new NavMeshQueryFilter { agentTypeID = navigation.agentTypeID, areaMask = navigation.areaMask };
                if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit,
                        maximumAgentStartOffset, filter) ||
                    Vector3.Distance(hit.position, transform.position) > maximumAgentStartOffset)
                {
                    if (autoFlyWhenWalkingCannotReach && flight && flight.AllowAutoWiringFlight)
                        return true; // Controlled flight does not require a floor NavMesh.
                    return Fail("No baked NavMesh under Spark. Bake a walkable AI path on the laboratory workbench; the robot will NOT slide or teleport.");
                }
                navigation.enabled = true;
                activatedAgent = true;
            }
            if (!navigation.isOnNavMesh)
            {
                if (autoFlyWhenWalkingCannotReach && flight && flight.AllowAutoWiringFlight) return true;
                return Fail("Spark's NavMeshAgent is not standing on a baked walkable surface.");
            }
            ConfigureWalkingAgent();
            return true;
        }

        private void ConfigureWalkingAgent()
        {
            if (previousAgentSpeed > 0f) return;
            previousAgentSpeed = navigation.speed;
            previousStoppingDistance = navigation.stoppingDistance;
            navigation.speed = WireWalkingSpeed;
            navigation.stoppingDistance = .02f;
        }

        private void RestoreAgent()
        {
            if (!navigation) return;
            if (navigation.isActiveAndEnabled && navigation.isOnNavMesh)
            {
                navigation.isStopped = true;
                navigation.ResetPath();
            }
            if (previousAgentSpeed > 0)
            {
                navigation.speed = previousAgentSpeed;
                navigation.stoppingDistance = previousStoppingDistance;
                previousAgentSpeed = 0f;
            }
            if (activatedAgent && (!flight || !flight.IsFlying)) navigation.enabled = false;
            activatedAgent = false;
        }

        private float ArmLength()
        {
            return Vector3.Distance(shoulderR.position, elbowR.position) +
                   Vector3.Distance(elbowR.position, wristR.position);
        }

        private bool CanPhysicallyReach(Vector3 target, Vector3 destination, float arrivalAllowance = 0f)
        {
            Quaternion facing = GroundFacing(target, destination);
            Vector3 localShoulder = Quaternion.Inverse(transform.rotation) * (shoulderR.position - transform.position);
            Vector3 displacedShoulder = destination + facing * localShoulder;
            float reach = ArmLength() - handTipOffset - .025f - arrivalAllowance;
            return reach > 0.1f && Vector3.Distance(displacedShoulder, target) <= reach;
        }

        // Route decision remains evidence-based: a full NavMesh path and real arm reach
        // are mandatory. No teleportation, remote cable attachment or graph fabrication.
        private bool SelectWalkingDestination(Vector3 target, Vector3 groundStart,
            NavMeshQueryFilter filter, out Vector3 spot, out string diagnosis)
        {
            spot = groundStart;
            diagnosis = null;
            float fullArm = ArmLength();
            float reach = fullArm - handTipOffset - 0.025f;
            if (reach <= 0.1f)
            {
                diagnosis = "Right arm is too short or its joints are incorrectly positioned: measured arm=" +
                    fullArm.ToString("F3") + "m, usable=" + reach.ToString("F3") + "m.";
                return false;
            }

            // The target's HEIGHT is a hard constraint. Baking more triangles will not
            // help if the right shoulder cannot physically reach a terminal at this Y.
            float shoulderOffset = (Quaternion.Inverse(transform.rotation) * (shoulderR.position - transform.position)).y;
            float shoulderHeightGap = Mathf.Abs(target.y - groundStart.y - shoulderOffset);
            float planarReach = Mathf.Sqrt(Mathf.Max(0f, reach * reach -
                shoulderHeightGap * shoulderHeightGap));
            if (shoulderHeightGap >= reach || planarReach < 0.035f)
            {
                diagnosis = "Terminal vertical height is beyond Spark's actual right-arm reach " +
                    "(height gap=" + shoulderHeightGap.ToString("F3") + "m, arm=" +
                    reach.ToString("F3") + "m). Adjust avatar height/scale or give Spark " +
                    "a reachable workstation stance; do not bypass the reach check.";
                return false;
            }

            // Previous version sampled only two fixed rings at ~0.42/0.52m, which
            // could exclude every possible location for a small Spark character.
            // Search near-to-far rings relative to the *real measured* planar reach.
            float[] fractions = { 0.18f, 0.28f, 0.38f, 0.48f, 0.58f,
                                  0.68f, 0.78f, 0.88f, 0.96f };
            const int directions = 32;
            const float maxSnapDistance = 0.24f;
            int sampled = 0, withinReach = 0, completePaths = 0;
            float shortestGap = float.MaxValue;
            float bestCost = float.MaxValue;
            NavMeshPath path = new NavMeshPath();

            for (int r = 0; r < fractions.Length; r++)
            {
                float radius = Mathf.Max(0.025f, (planarReach + .15f) * fractions[r]);
                for (int i = 0; i < directions; i++)
                {
                    float angle = (i + (r % 2 == 0 ? 0f : 0.5f)) *
                        Mathf.PI * 2f / directions;
                    Vector3 radial = new Vector3(Mathf.Cos(angle), 0f,
                        Mathf.Sin(angle)) * radius;
                    Vector3 requested = new Vector3(target.x + radial.x,
                        groundStart.y, target.z + radial.z);
                    if (!NavMesh.SamplePosition(requested, out NavMeshHit hit,
                        maxSnapDistance, filter)) continue;
                    // Don't count a distant snapped point as the requested work stance.
                    if (Vector3.Distance(hit.position, requested) > maxSnapDistance)
                        continue;
                    sampled++;
                    float required = Mathf.Abs(target.y - hit.position.y - shoulderOffset);
                    shortestGap = Mathf.Min(shortestGap, required);
                    if (!CanPhysicallyReach(target, hit.position, .055f)) continue;
                    withinReach++;
                    if (!NavMesh.CalculatePath(groundStart, hit.position, filter, path) ||
                        path.status != NavMeshPathStatus.PathComplete) continue;
                    completePaths++;
                    float length = 0f;
                    for (int p = 1; p < path.corners.Length; p++)
                        length += Vector3.Distance(path.corners[p - 1], path.corners[p]);
                    float cost = length + Vector3.Distance(hit.position, requested) * 3f;
                    if (workstationWithdrawalArm && length > WireWalkingSpeed * (walkTimeoutSeconds - 2f)) continue;
                    if (cost >= bestCost || !GroundRouteIsClear(path)) continue;
                    bestCost = cost;
                    spot = hit.position;
                }
            }

            if (!float.IsPositiveInfinity(bestCost)) return true;
            if (sampled == 0)
                diagnosis = "No NavMesh surface near the source terminal within Spark's " +
                    "physical working radius (" + planarReach.ToString("F3") +
                    "m). The NavMesh may exist under Spark but not near this terminal.";
            else if (withinReach == 0)
                diagnosis = "NavMesh samples exist (" + sampled + ") but all are outside " +
                    "Spark's measured arm reach. Closest shoulder-to-terminal gap=" +
                    shortestGap.ToString("F3") + "m, usable arm=" + reach.ToString("F3") +
                    "m. Move or scale the character's working stance or check terminal height.";
            else
                diagnosis = "Found " + withinReach + " physically reachable NavMesh stance(s), " +
                    "but none has a COMPLETE path from Spark's current position. Check obstacles, " +
                    "disconnected NavMesh islands and agent-type bake settings.";
            return false;
        }

        // Rotate the body on its current NavMesh location, without moving or teleporting.
        private void FaceWorkingTerminal(Transform terminal)
        {
            if (terminal) transform.rotation = GroundFacing(terminal.position, transform.position);
        }

        private Quaternion GroundFacing(Vector3 target, Vector3 position)
        {
            Vector3 forward = Vector3.ProjectOnPlane(target - position, Vector3.up);
            // Turn the working shoulder toward the terminal while staying upright.
            return forward.sqrMagnitude > .0025f
                ? Quaternion.LookRotation(forward, Vector3.up) * Quaternion.AngleAxis(-40f, Vector3.up)
                : transform.rotation;
        }

        private float StandingShoulderY(SparkWorkbenchNavigation workbench)
        {
            float groundY = HasNavMesh ? navigation.nextPosition.y : transform.position.y;
            if (workbench && workbench.TryGetTabletop(out var table)) groundY = table.bounds.max.y;
            return groundY + (Quaternion.Inverse(transform.rotation) * (shoulderR.position - transform.position)).y;
        }

        private bool SocketIsClear(Transform terminal, Transform layout)
        {
            int count = Physics.OverlapSphereNonAlloc(terminal.position, .015f, socketOverlaps,
                cableCollisionLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var obstacle = socketOverlaps[i];
                if (obstacle.transform.IsChildOf(layout) || obstacle.transform.IsChildOf(transform) ||
                    surfaceNavigation && surfaceNavigation.TryGetTabletop(out var table) && obstacle == table)
                    continue;
                // A board under its socket may overlap the contact point. Only
                // external geometry that encloses the socket from above blocks use.
                if (obstacle.bounds.max.y < terminal.position.y + .12f) continue;
                if (obstacle is MeshCollider mesh && !mesh.convex) continue;
                if ((obstacle.ClosestPoint(terminal.position) - terminal.position).sqrMagnitude < .000001f)
                    return Fail(obstacle.name + " physically blocks " + terminal.name + ".");
            }
            return true;
        }

        private IEnumerator ApproachWireTerminal(Transform terminal, SparkWorkbenchNavigation workbench,
            Transform layout, bool pointer, Func<bool> stillValid, bool allowOriginalHand = false, bool allowPreferredFlight = true)
        {
            if (!stillValid() || !terminal || !SocketIsClear(terminal, layout)) yield break;
            // SPARK_FAST_AUTODRAW_V6_APPROACH_BEGIN
            // An original-hand operation uses flight first when its current pose is not reachable.
            // Existing FlyNear applies the real full-body collision, IK, table and reach checks.
            if (allowPreferredFlight && preferFlightForOriginalHand && !boardTravelArm && allowOriginalHand && !pointer &&
                autoFlyWhenWalkingCannotReach && flight && flight.AllowAutoWiringFlight &&
                !flight.ManualFlightIsBusy && telescopicBridge &&
                !telescopicBridge.CanReachWithOriginalHand(terminal))
            {
                yield return FlyNear(terminal, stillValid,
                    "Using a collision-checked flight-first approach for my original hand.", originalHand: true);
                if (!TryRecoverFromRejectedPreferredFlight(stillValid)) yield break;
            }
            // SPARK_FAST_AUTODRAW_V6_APPROACH_END
            float upperReach = StandingShoulderY(workbench) + ArmLength() - handTipOffset - .025f;
            if (terminal.position.y > upperReach)
            {
                if (!autoFlyWhenWalkingCannotReach)
                { Fail("The socket is above standing reach and automatic flight is disabled."); yield break; }
                narration?.Announce(SparkAAANarrationDirector.Milestone.Flight);
                yield return WalkNear(terminal, workbench, layout, stillValid, allowOriginalHand);
                yield break;
            }

            if (flight && flight.IsFlying)
            {
                if (!workbench || !workbench.TryEnsureSurface(character, layout, out var landingFilter, out _))
                { Fail("Spark cannot find a safe tabletop landing for the low socket."); yield break; }
                Narrate("I'm landing before approaching " + terminal.name + " on foot.");
                for (int attempt = 0; attempt < 2 && stillValid() && flight.IsFlying; attempt++)
                {
                    Vector3 hovering = transform.position;
                    Vector3 previous = new Vector3(float.PositiveInfinity, 0f, 0f);
                    for (int candidate = 0; candidate < 18 && stillValid() && flight.IsFlying; candidate++)
                    {
                        float angle = (candidate - 2) * Mathf.PI / 4f;
                        float distance = candidate < 10 ? .85f : 1.6f;
                        Vector3 center = candidate == 0 ? flight.LastGroundPosition : candidate == 1 ? hovering
                            : hovering + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                        if (!workbench.TryGetLanding(center, landingFilter, out var landing) ||
                            (landing - previous).sqrMagnitude < .0036f) continue;
                        previous = landing;
                        yield return flight.LandForWalking(landing, terminal.position, stillValid);
                    }
                    if (attempt != 0 || !stillValid() || !flight.IsFlying) break;
                    yield return flight.RiseToSafeHover(stillValid);
                    if ((transform.position - hovering).sqrMagnitude < .0025f) break;
                }
                if (!flight.LastOperationSucceeded || !HasNavMesh)
                {
                    if (!pointer && autoFlyWhenWalkingCannotReach && flight.AllowAutoWiringFlight &&
                        stillValid() && flight.IsFlying)
                    {
                        yield return FlyNear(terminal, stillValid,
                            "The landing corridor is blocked. I'm checking a collision-safe approach by air.",
                            originalHand: allowOriginalHand);
                    }
                    else Fail("Spark could not land on a walkable surface for " + terminal.name + ". " + flight.LastError);
                    yield break;
                }
                ConfigureWalkingAgent();
            }

            if (!HasNavMesh)
            { Fail("There is no usable ground NavMesh for " + terminal.name + "."); yield break; }
            Vector3 start = navigation.nextPosition;
            Vector3 target = terminal.position;
            Vector3 horizontal = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
            bool CanUseOriginalHand() => allowOriginalHand && telescopicBridge &&
                telescopicBridge.CanReachWithOriginalHand(terminal);
            bool ready = CanUseOriginalHand() ||
                (pointer ? horizontal.sqrMagnitude <= .85f * .85f : CanPhysicallyReach(target, transform.position));
            if (allowOriginalHand) ready &= BoardRestFits(transform.position, GroundFacing(target, transform.position));
            if (!ready)
            {
                var filter = new NavMeshQueryFilter { agentTypeID = navigation.agentTypeID, areaMask = navigation.areaMask };
                bool route = pointer
                    ? TryFindPointerStance(target, start, filter, out var destination)
                    : SelectWalkingDestination(target, start, filter, out destination, out _);
                if (allowOriginalHand && (!route || !BoardRestFits(destination, GroundFacing(target, destination))))
                    route = TryFindHandStance(terminal, out destination);
                if (!route)
                {
                    if (!pointer && autoFlyWhenWalkingCannotReach && flight && flight.AllowAutoWiringFlight)
                        yield return WalkNear(terminal, workbench, layout, stillValid, allowOriginalHand);
                    else Fail("There is no safe walking approach to " + terminal.name + ".");
                    yield break;
                }
                Narrate("I'm walking to " + terminal.name + ".");
                if (!allowOriginalHand) yield return FollowGroundRoute(destination, stillValid);
                else if (boardTravelArm)
                    yield return FollowBoardPickupApproach(terminal, destination, stillValid);
                else
                {
                    string obstruction = null;
                    yield return FollowGroundRoute(destination, stillValid, reason => obstruction = reason);
                    if (failure != null || !stillValid()) yield break;
                    if (obstruction != null && (!CanUseOriginalHand() ||
                        (workstationWithdrawalArm && !BoardRestFits(transform.position, GroundFacing(target, transform.position)))))
                    {
                        Vector3 blockedStance = destination;
                        if (!TryFindHandStance(terminal, out destination,
                            stance => (stance - blockedStance).sqrMagnitude > .09f))
                        { Fail("Walking pickup was blocked by " + obstruction + ". No clear original-hand stance remains."); yield break; }
                        yield return FollowGroundRoute(destination, stillValid);
                    }
                }
            }
            if (failure != null || !stillValid()) yield break;
            FaceWorkingTerminal(terminal);
            if (!pointer && !CanUseOriginalHand() && !CanPhysicallyReach(terminal.position, transform.position))
                yield return WalkNear(terminal, workbench, layout, stillValid, allowOriginalHand);
        }

        private IEnumerator FollowBoardPickupApproach(Transform terminal, Vector3 destination, Func<bool> stillValid,
            Action<string> onBlocked = null)
        {
            // Live steering can encounter a board contact even after the planned NavMesh route clears.
            const int MaxApproaches = 4;
            var rejected = new List<Vector3>(MaxApproaches);
            var rejectedWaypoints = new List<Vector3>(MaxApproaches);
            string obstruction = null;
            Vector3 contact = terminal.position;
            for (int attempt = 0; attempt < MaxApproaches; attempt++)
            {
                obstruction = null;
                yield return FollowGroundRoute(destination, stillValid, reason => obstruction = reason);
                if (failure != null || !stillValid() || !terminal || obstruction == null) yield break;
                if ((terminal.position - contact).sqrMagnitude > .015f * .015f)
                {
                    Fail("The board contact moved during its walking approach.");
                    yield break;
                }

                FaceWorkingTerminal(terminal);
                if (telescopicBridge.CanReachWithOriginalHand(terminal)) yield break;
                rejected.Add(destination);
                if (attempt + 1 == MaxApproaches) break;
                Physics.SyncTransforms();
                if (planBoardPickup && TryFindBoardPickupDetour(terminal, rejected, rejectedWaypoints, out var waypoint, out var approach))
                {
                    Debug.Log($"[Spark board motion] {terminal.name} uses a checked pickup detour via {waypoint:F3} to {approach:F3}.", this);
                    obstruction = null;
                    yield return FollowGroundRoute(waypoint, stillValid, reason => obstruction = reason);
                    if (failure != null || !stillValid()) yield break;
                    if (obstruction == null)
                    {
                        destination = approach;
                        continue;
                    }
                    rejectedWaypoints.Add(waypoint);
                    Debug.Log($"[Spark board motion] Live body sweep stopped {terminal.name} detour at {transform.position:F3}: {obstruction}.", this);
                    FaceWorkingTerminal(terminal);
                    if (telescopicBridge.CanReachWithOriginalHand(terminal)) yield break;
                    Physics.SyncTransforms();
                }
                if (!TryFindHandStance(terminal, out destination,
                    candidate => !rejected.Exists(previous => (candidate - previous).sqrMagnitude < .09f),
                    lateralPadding: WalkingCarrySideClearance))
                    break;
            }
            string problem = "Board pickup was blocked by " + obstruction + ". No alternative clear original-hand stance was found.";
            if (onBlocked != null) onBlocked(problem);
            else Fail(problem);
        }

        private bool TryFindBoardPickupDetour(Transform terminal, List<Vector3> rejected, List<Vector3> rejectedWaypoints,
            out Vector3 waypoint, out Vector3 approach)
        {
            waypoint = approach = default;
            Vector3 start = navigation.nextPosition;
            var filter = new NavMeshQueryFilter { agentTypeID = navigation.agentTypeID, areaMask = navigation.areaMask };
            var path = new NavMeshPath();
            float bestCost = float.PositiveInfinity;
            // A different stance reached by the same corner can reproduce the collision.
            // Select an intermediate walking stance and sweep both legs independently.
            int samples = planWideBoardPickup ? 40 : 24;
            for (int i = 0; i < samples; i++)
            {
                float angle = (i % 8) * Mathf.PI / 4f;
                float radius = .35f + (i / 8) * .30f;
                Vector3 candidate = start + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                if (!NavMesh.SamplePosition(candidate, out var sample, .12f, filter) ||
                    rejectedWaypoints.Exists(previous => (sample.position - previous).sqrMagnitude < .09f) ||
                    Mathf.Abs(sample.position.y - start.y) > .12f ||
                    (sample.position - start).sqrMagnitude < .045f ||
                    !NavMesh.CalculatePath(start, sample.position, filter, path) ||
                    path.status != NavMeshPathStatus.PathComplete || !GroundRouteIsClear(path, .065f)) continue;
                if (!TryFindHandStance(terminal, out var delivery,
                    stance => !rejected.Exists(previous => (stance - previous).sqrMagnitude < .09f),
                    routeStart: sample.position, lateralPadding: .065f)) continue;
                float cost = Vector3.Distance(start, sample.position) + Vector3.Distance(sample.position, delivery);
                if (cost >= bestCost) continue;
                bestCost = cost;
                waypoint = sample.position;
                approach = delivery;
            }
            return !float.IsPositiveInfinity(bestCost);
        }

        private bool TryFindPointerStance(Vector3 target, Vector3 start, NavMeshQueryFilter filter,
            out Vector3 destination, Func<Vector3, bool> acceptStance = null, float lateralPadding = 0f)
        {
            destination = default;
            target.y = start.y;
            float best = float.PositiveInfinity;
            var path = stancePath ??= new NavMeshPath();
            foreach (float radius in ApproachStandoffs)
                for (int i = 0; i < 16; i++)
                {
                    float angle = i * Mathf.PI / 8f;
                    Vector3 point = target + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                    if (!NavMesh.SamplePosition(point, out var sample, .18f, filter) ||
                        Mathf.Abs(sample.position.y - start.y) > .12f ||
                        !NavMesh.CalculatePath(start, sample.position, filter, path) ||
                        path.status != NavMeshPathStatus.PathComplete) continue;
                    int count = path.GetCornersNonAlloc(stanceCorners);
                    if (count == stanceCorners.Length) continue;
                    float travel = 0f;
                    for (int c = 1; c < count; c++) travel += Vector3.Distance(stanceCorners[c - 1], stanceCorners[c]);
                    float score = workstationWithdrawalArm
                        ? travel + Vector3.Distance(sample.position, target) * .15f
                        : Vector3.Distance(sample.position, target) + travel * .35f;
                    if (score >= best || travel > WireWalkingSpeed * (walkTimeoutSeconds - 2f) ||
                        (acceptStance != null && !acceptStance(sample.position)) ||
                        (surfaceNavigation && flight && !flight.IsGroundRouteClear(stanceCorners, count, lateralPadding))) continue;
                    best = score;
                    destination = sample.position;
                }
            return !float.IsPositiveInfinity(best);
        }

        private IEnumerator WalkNear(Transform terminal, SparkWorkbenchNavigation workbench,
            Transform layout, Func<bool> stillValid, bool allowOriginalHand = false)
        {
            if (!stillValid() || !terminal) { Fail("Target or level changed before walking."); yield break; }
            bool CanUseOriginalHand() => allowOriginalHand && telescopicBridge &&
                telescopicBridge.CanReachWithOriginalHand(terminal);
            Vector3 point = terminal.position;
            Vector3 destination = default;
            string routeError = null;
            bool canWalk = false;
            if (flight && flight.IsFlying)
            {
                bool standingReach = TryPlanGroundApproach(workbench, layout, point, out var landing, out destination);
                bool closeByAir = Vector3.Distance(shoulderR.position, point) <= ArmLength() - handTipOffset - .025f;
                bool groundTransfer = !standingReach && !closeByAir &&
                    TryPlanGroundTransfer(workbench, layout, point, out landing, out destination);
                if (standingReach || groundTransfer)
                {
                    Narrate("There is a safe walking route to " + terminal.name + ". I'm landing before using it.");
                    yield return flight.LandForWalking(landing, point, stillValid);
                    if (!stillValid()) { Fail("The wiring context changed while landing."); yield break; }
                    canWalk = flight.LastOperationSucceeded && HasNavMesh;
                    if (canWalk) ConfigureWalkingAgent();
                    if (canWalk && groundTransfer)
                    {
                        yield return FollowGroundRoute(destination, stillValid);
                        if (failure == null)
                            yield return FlyNear(terminal, stillValid, "I'm at the nearest safe walking position. Taking flight to reach the socket.", originalHand: allowOriginalHand);
                        yield break;
                    }
                }
                if (!canWalk)
                {
                    if (CanUseOriginalHand() || Vector3.Distance(shoulderR.position, point) <= ArmLength() - handTipOffset - .025f)
                        yield break;
                    yield return FlyNear(terminal, stillValid, "There is no safe walking route within reach. Continuing by flight.", originalHand: allowOriginalHand);
                    yield break;
                }
            }
            if (CanUseOriginalHand() || CanPhysicallyReach(point, transform.position))
            {
                FaceWorkingTerminal(terminal);
                Narrate("I'm already within reach of " + terminal.name + ". Moving my hand into position.");
                yield break;
            }
            // Ground walking remains the first choice while Spark is grounded.
            if (!canWalk && HasNavMesh)
            {
                var filter = new NavMeshQueryFilter { agentTypeID = navigation.agentTypeID, areaMask = navigation.areaMask };
                canWalk = SelectWalkingDestination(point, navigation.nextPosition, filter, out destination, out routeError);
            }
            if (!canWalk)
            {
                if (autoFlyWhenWalkingCannotReach && flight && flight.AllowAutoWiringFlight)
                {
                    var filter = navigation
                        ? new NavMeshQueryFilter { agentTypeID = navigation.agentTypeID, areaMask = navigation.areaMask }
                        : default;
                    if (HasNavMesh && TryFindLaunchPosition(point, navigation.nextPosition, filter, out var launch))
                    {
                        Narrate("I'm walking as close as I safely can before the short flight to " + terminal.name + ".");
                        yield return FollowGroundRoute(launch, stillValid);
                        if (failure != null) yield break;
                    }
                    yield return FlyNear(terminal, stillValid, "The terminal is beyond my standing reach. Taking flight for the connection.", originalHand: allowOriginalHand);
                    yield break;
                }
                Fail("Cannot physically approach " + terminal.name + ": " +
                    (HasNavMesh ? routeError : "No usable ground NavMesh."));
                yield break;
            }
            Narrate("I'm walking to " + terminal.name + " so I can connect the real cable by hand.");
            yield return FollowGroundRoute(destination, stillValid);
            if (failure != null) yield break;
            FaceWorkingTerminal(terminal);
            if (!CanUseOriginalHand() && !CanPhysicallyReach(terminal.position, transform.position))
            {
                if (autoFlyWhenWalkingCannotReach && flight && flight.AllowAutoWiringFlight)
                    yield return FlyNear(terminal, stillValid, "Taking flight to finish the physical approach.", originalHand: allowOriginalHand);
                else Fail("Spark arrived outside real arm reach.");
            }
        }

        private bool TryFindLaunchPosition(Vector3 terminal, Vector3 start,
            NavMeshQueryFilter filter, out Vector3 position)
        {
            position = default;
            Vector3 projected = new Vector3(terminal.x, start.y, terminal.z);
            float currentGap = Vector3.Distance(start, projected);
            if (currentGap < 1.5f) return false;

            var path = new NavMeshPath();
            float best = float.PositiveInfinity;
            foreach (float radius in LaunchStandoffs)
            {
                for (int i = 0; i < 12; i++)
                {
                    float angle = i * Mathf.PI / 6f;
                    Vector3 requested = projected + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                    if (!NavMesh.SamplePosition(requested, out var hit, .22f, filter) ||
                        Mathf.Abs(hit.position.y - start.y) > .12f ||
                        Vector3.Distance(hit.position, projected) >= currentGap - .75f ||
                        !NavMesh.CalculatePath(start, hit.position, filter, path) || path.status != NavMeshPathStatus.PathComplete)
                        continue;
                    var corners = path.corners;
                    float travel = 0f;
                    for (int c = 1; c < corners.Length; c++)
                        travel += Vector3.Distance(corners[c - 1], corners[c]);
                    if (travel > WireWalkingSpeed * (walkTimeoutSeconds - 2f)) continue;
                    float score = Vector3.Distance(hit.position, projected) + travel * .2f;
                    if (score >= best || !GroundRouteIsClear(path)) continue;
                    best = score;
                    position = hit.position;
                }
            }
            return !float.IsPositiveInfinity(best);
        }

        private IEnumerator FollowGroundRoute(Vector3 destination, Func<bool> stillValid,
            Action<string> onGroundObstruction = null, Collider carriedPart = null)
        {
            // Only Level 21's reviewed workstation uses the additional route recovery.
            // Do not alter the NavMesh agent, transform or arrival tolerances of other levels.
            bool workstationRoute = workstationWithdrawalArm && HasNavMesh;
            Vector3 rootOffset = workstationRoute ? transform.position - navigation.nextPosition : Vector3.zero;
            if (workstationRoute) RecordWorkstationGround("Ground route start: " + GroundRouteEvidence(destination));
            if (!character.WalkTo(destination, .015f))
            {
                const string reason = "Spark could not follow the validated walking path.";
                if (workstationRoute && HasNavMesh && stillValid() && !character.WarningActive)
                {
                    character.StopNavigation();
                    RecordWorkstationGround(reason + " " + GroundRouteEvidence(destination));
                    if (onGroundObstruction != null) { onGroundObstruction(reason); yield break; }
                }
                Fail(reason);
                yield break;
            }
            float started = Time.realtimeSinceStartup;
            float nextClearanceCheck = started;
            while (Time.realtimeSinceStartup - started < walkTimeoutSeconds)
            {
                if (!stillValid() || character.WarningActive)
                {
                    Fail("Scene, target or safety state changed while Spark was walking.");
                    character.StopNavigation();
                    yield break;
                }
                if (!string.IsNullOrEmpty(failure))
                {
                    character.StopNavigation();
                    yield break;
                }
                if (!navigation.isOnNavMesh) { Fail("Spark left the navigation mesh."); yield break; }
                float arrivalTolerance = navigation.stoppingDistance + .025f;
                bool arrived = Vector3.Distance(transform.position, destination) <= arrivalTolerance;
                if (workstationRoute)
                {
                    // A calibrated vertical root offset is not extra travel distance.
                    // Require both the live agent and the actual root to reach their goals.
                    // Horizontal separation between agent and body must not be hidden.
                    arrived = Vector3.Distance(navigation.nextPosition, destination) <= arrivalTolerance &&
                        Vector3.Distance(transform.position, destination + Vector3.up * rootOffset.y) <= arrivalTolerance &&
                        Vector3.ProjectOnPlane(transform.position - navigation.nextPosition, Vector3.up).magnitude <= arrivalTolerance;
                }
                if (!navigation.pathPending && arrived)
                {
                    if (workstationRoute) RecordWorkstationGround("Ground route arrived: " + GroundRouteEvidence(destination));
                    character.StopNavigation();
                    yield break;
                }
                // SparkProCharacter can clear its route when navigation stops. If the
                // actual arrival checks disagree, return a blocked stance rather than
                // waiting on a stopped agent or treating an empty path as success.
                if (workstationRoute && !navigation.pathPending && Time.realtimeSinceStartup - started > .25f &&
                    (navigation.isStopped || !navigation.hasPath || navigation.pathStatus != NavMeshPathStatus.PathComplete))
                {
                    string reason = "Agent stopped before verified arrival: " + GroundRouteEvidence(destination);
                    RecordWorkstationGround(reason);
                    character.StopNavigation();
                    if (onGroundObstruction != null) onGroundObstruction(reason);
                    else Fail(reason);
                    yield break;
                }
                if (surfaceNavigation && flight && !navigation.pathPending && Time.realtimeSinceStartup >= nextClearanceCheck)
                {
                    nextClearanceCheck = Time.realtimeSinceStartup + .08f;
                    Vector3 next = Vector3.MoveTowards(transform.position, navigation.steeringTarget, .24f);
                    if (!flight.IsNextGroundStepClear(next, out string obstruction, carriedPart))
                    {
                        character.StopNavigation();
                        if (onGroundObstruction != null) onGroundObstruction(obstruction);
                        else Fail("Walking route blocked by " + obstruction + ".");
                        yield break;
                    }
                }
                yield return null;
            }
            if (workstationRoute)
            {
                string reason = "Ground route timed out: " + GroundRouteEvidence(destination);
                RecordWorkstationGround(reason);
                character.StopNavigation();
                // Permit only the caller's existing collision-checked alternate-stance
                // recovery. Authorization, warnings and cable custody remain mandatory.
                if (onGroundObstruction != null && stillValid() && !character.WarningActive && HasNavMesh)
                    onGroundObstruction(reason);
                else Fail(reason);
                yield break;
            }
            character.StopNavigation();
            Fail("The walking route timed out before Spark reached its work position.");
        }

        private bool GroundRouteIsClear(NavMeshPath path, float lateralPadding = 0f)
        {
            if (!surfaceNavigation || !flight) return true;
            int count = path.GetCornersNonAlloc(groundRouteCorners);
            return count < groundRouteCorners.Length && flight.IsGroundRouteClear(groundRouteCorners, count,
                lateralPadding, checkCornerTurns: planWideBoardPickup);
        }

        private bool TryPlanGroundApproach(SparkWorkbenchNavigation workbench, Transform layout,
            Vector3 terminal, out Vector3 landing, out Vector3 destination)
        {
            landing = destination = default;
            if (!workbench || !workbench.TryEnsureSurface(character, layout, out var filter, out _))
                return false;
            if (!workbench.TryGetTabletop(out var table)) return false;
            float shoulderOffset = (Quaternion.Inverse(transform.rotation) * (shoulderR.position - transform.position)).y;
            if (Mathf.Abs(terminal.y - table.bounds.max.y - shoulderOffset) >
                ArmLength() - handTipOffset + .10f) return false;
            if (workbench.TryGetLanding(transform.position, filter, out landing) &&
                SelectWalkingDestination(terminal, landing, filter, out destination, out _)) return true;
            if (workbench.TryGetLanding(flight.LastGroundPosition, filter, out landing) &&
                SelectWalkingDestination(terminal, landing, filter, out destination, out _)) return true;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4f;
                Vector3 nearby = transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 1.4f;
                if (workbench.TryGetLanding(nearby, filter, out landing) &&
                    SelectWalkingDestination(terminal, landing, filter, out destination, out _)) return true;
            }
            return false;
        }

        private bool TryPlanGroundTransfer(SparkWorkbenchNavigation workbench, Transform layout, Vector3 terminal,
            out Vector3 landing, out Vector3 launch)
        {
            landing = launch = default;
            if (!autoFlyWhenWalkingCannotReach || !flight.AllowAutoWiringFlight || !workbench ||
                !workbench.TryEnsureSurface(character, layout, out var filter, out _))
                return false;
            return workbench.TryGetLanding(transform.position, filter, out landing) &&
                TryFindLaunchPosition(terminal, landing, filter, out launch);
        }

        private IEnumerator FlyNear(Transform terminal, Func<bool> stillValid, string announcement, bool originalHand = false,
            Transform secondContact = null)
        {
            if (!flight || !flight.AllowAutoWiringFlight)
            { Fail("Autonomous flight is unavailable or disabled."); yield break; }
            if (!string.IsNullOrEmpty(announcement)) Narrate(announcement);
            Func<Vector3, bool> canReach = originalHand && telescopicBridge && telescopicBridge.IsConfigured
                ? shoulder => telescopicBridge.CanReachFrom(shoulder, terminal) &&
                    (!secondContact || telescopicBridge.CanReachFrom(shoulder, secondContact))
                : null;
            var recoveryArm = WithdrawalRecoveryArm;
            Func<Vector3, Quaternion, string> recoveryBlocker = originalHand && recoveryArm && recoveryArm.PlanBoardWithdrawal
                ? (position, rotation) => BoardRestFits(position, rotation) ? null : recoveryArm.LastError
                : null;
            // A folded or telescoped arm can temporarily move the live elbow and
            // wrist. Use calibrated limb length while the original rig owns the hand.
            float limbLength = canReach != null ? telescopicBridge.OriginalNaturalLength : ArmLength();
            float naturalReach = limbLength - handTipOffset - .025f;
            // Search within a practical body standoff. The native hand still checks actual extension and clearance.
            float alternateReach = canReach != null ? Mathf.Min(1.75f, telescopicBridge.OriginalHandReach) : 0f;
            yield return flight.FlyToArmReach(terminal, shoulderR, naturalReach, stillValid, canReach, alternateReach, recoveryBlocker);
            if (failure != null) yield break;
            string initialFailure = flight.LastError;
            if (!flight.LastOperationSucceeded && flight.NoSafeContactRoute && flight.IsFlying &&
                trackingCarryPose && physicalPort && stillValid() && terminal)
            {
                Vector3 from = transform.position;
                Vector3 target = terminal.position;
                bool SafeHover() => stillValid() && failure == null && terminal &&
                    (terminal.position - target).sqrMagnitude <= .015f * .015f;
                yield return flight.RiseToSafeHover(SafeHover);
                if (failure != null) yield break;
                if (SafeHover() && (transform.position - from).sqrMagnitude > .01f)
                {
                    Debug.Log($"[Spark takeoff] Retrying carry to {terminal.name} after a swept hover escape " +
                        $"from {from:F3} to {transform.position:F3}. Original block: {initialFailure}", this);
                    yield return flight.FlyToArmReach(terminal, shoulderR, naturalReach, SafeHover, canReach, alternateReach, recoveryBlocker);
                    if (failure != null) yield break;
                }
            }
            if (!flight.LastOperationSucceeded && flight.NoSafeContactRoute && !flight.IsFlying &&
                physicalPort == null && HasNavMesh && stillValid() && terminal)
            {
                Vector3 contact = terminal.position;
                var rejected = new List<Vector3>(2);
                for (int attempt = 0; attempt < 2 && !flight.LastOperationSucceeded; attempt++)
                {
                    if (!stillValid() || !terminal || (terminal.position - contact).sqrMagnitude > .015f * .015f ||
                        !HasNavMesh || flight.IsFlying) break;
                    if (!TryFindAlternateDeparture(terminal, naturalReach, alternateReach, canReach, rejected, out var stance))
                        break;
                    rejected.Add(stance);
                    Narrate("The original takeoff is blocked. I'm walking to a verified alternate departure.");
                    string groundBlock = null;
                    yield return FollowGroundRoute(stance, stillValid, reason => groundBlock = reason);
                    if (failure != null || !stillValid()) yield break;
                    if (groundBlock != null)
                    {
                        Debug.Log($"[Spark takeoff] Live walk to {stance:F3} blocked by {groundBlock}.", this);
                        continue;
                    }
                    if (!terminal || (terminal.position - contact).sqrMagnitude > .015f * .015f)
                    { Fail("The terminal moved during the alternate takeoff approach."); yield break; }
                    yield return flight.FlyToArmReach(terminal, shoulderR, naturalReach, stillValid, canReach, alternateReach, recoveryBlocker);
                    if (!flight.LastOperationSucceeded && !flight.NoSafeContactRoute) break;
                }
            }
            if (!flight.LastOperationSucceeded)
            { if (failure == null) Fail("Flight approach failed: " + (flight.LastError ?? initialFailure)); yield break; }
            if (canReach != null ? !canReach(shoulderR.position) :
                Vector3.Distance(shoulderR.position, terminal.position) > naturalReach)
                Fail("Flight ended, but the real wrist/arm cannot physically reach " + terminal.name + ".");
            else Narrate("I'm hovering within arm reach of " + terminal.name + ".");
        }

        private bool TryRecoverFromRejectedPreferredFlight(Func<bool> stillValid)
        {
            if (failure == null || !flight || !flight.NoSafeContactRoute || flight.IsMoving || flight.IsFlying ||
                !HasNavMesh || !telescopicBridge || !telescopicBridge.IsRightArmResting || !stillValid()) return false;
            Narrate("Flight was rejected before contact. Checking a grounded stance with the same collision limits. " + failure);
            failure = null;
            return true;
        }

        private bool TryFindAlternateDeparture(Transform terminal, float reach, float alternateReach,
            Func<Vector3, bool> canReach, List<Vector3> rejected, out Vector3 stance)
        {
            stance = default;
            Vector3 start = navigation.nextPosition;
            Vector3 target = terminal.position;
            var filter = new NavMeshQueryFilter { agentTypeID = navigation.agentTypeID, areaMask = navigation.areaMask };
            var path = new NavMeshPath();
            var positions = new List<Vector3>(32);
            float best = float.PositiveInfinity;
            int groundRejected = 0, flightRejected = 0;
            string lastBlock = null;
            Physics.SyncTransforms();
            foreach (var center in new[] { start, new Vector3(target.x, start.y, target.z) })
            foreach (float radius in new[] { .85f, 1.65f })
            for (int direction = 0; direction < 8; direction++)
            {
                float angle = direction * Mathf.PI / 4f;
                Vector3 point = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                if (!NavMesh.SamplePosition(point, out var hit, .22f, filter) ||
                    Mathf.Abs(hit.position.y - start.y) > .12f || (hit.position - start).sqrMagnitude < .36f ||
                    positions.Exists(p => (p - hit.position).sqrMagnitude < .09f) ||
                    rejected.Exists(p => (p - hit.position).sqrMagnitude < .16f)) continue;
                positions.Add(hit.position);
                if (!NavMesh.CalculatePath(start, hit.position, filter, path) || path.status != NavMeshPathStatus.PathComplete ||
                    !GroundRouteIsClear(path, .04f))
                { groundRejected++; continue; }
                var corners = path.corners;
                if (corners.Length < 2) { groundRejected++; continue; }
                float walk = 0f;
                for (int i = 1; i < corners.Length; i++) walk += Vector3.Distance(corners[i - 1], corners[i]);
                if (walk > WireWalkingSpeed * (walkTimeoutSeconds - 2f) || walk >= best) continue;
                var facing = GroundFacing(corners[^1], corners[^2]);
                if (!flight.TryPreviewContactDeparture(hit.position, facing, terminal, shoulderR, reach,
                    alternateReach, canReach, out float air, out lastBlock))
                { flightRejected++; continue; }
                float cost = walk + air;
                if (cost >= best) continue;
                best = cost;
                stance = hit.position;
            }
            bool found = !float.IsPositiveInfinity(best);
            Debug.Log($"[Spark takeoff] {terminal.name} {target:F3}; root {transform.position:F3}, rotation " +
                $"{transform.rotation.eulerAngles:F1}; shoulder {shoulderR.position:F3}, elbow {elbowR.position:F3}, " +
                $"wrist {wristR.position:F3}; reach {reach:F3}/{alternateReach:F3}; sampled {positions.Count}, " +
                $"ground rejected {groundRejected}, flight rejected {flightRejected}; last preflight {lastBlock ?? "none"}. " +
                (found ? $"Selected {stance:F3}, combined cost {best:F2}." : "No valid alternate departure."), this);
            return found;
        }

        private IEnumerator Reach(Transform terminal, Func<bool> stillValid, Vector3 offset = default)
        {
            if (!stillValid() || !terminal) { Fail("Safety or scene changed during reach."); yield break; }
            Vector3 position = terminal.position + offset;
            gripTarget = position;
            trackingHands = true;
            reaching = true;
            if (character)
            {
                character.SetState(SparkState.Teaching);
                character.PlayGesture(SparkGesture.Grasp, reachSeconds + 1f);
            }
            float started = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - started < reachSeconds)
            {
                if (!stillValid() || !terminal || Vector3.Distance(terminal.position + offset, position) > .015f)
                { Fail("The wiring context or terminal moved while positioning the hand."); yield break; }
                yield return null;
            }
            reaching = false;
            float handError = Vector3.Distance(handRigs[0].GripPoint, position);
            if (handError > .028f || Vector3.Distance(shoulderR.position, position) > ArmLength() - handTipOffset)
                Fail($"Hand could not reach {terminal.name}. Connector gap {handError:F3} world units. " +
                    $"Shoulder {shoulderR.position:F3}, elbow {elbowR.position:F3}, wrist {wristR.position:F3}, " +
                    $"grip {handRigs[0].GripPoint:F3}, target {position:F3}.");
        }

        private IEnumerator PerformNativeCable(SparkTerminal a, SparkTerminal b, SparkAINativeSignalWirePort port,
            Transform layout, Func<bool> stillValid, Func<bool> canHover)
        {
            float armReach = ArmLength() - handTipOffset - .025f;
            float lowerReach = StandingShoulderY(surfaceNavigation) - armReach + .035f;
            bool belowFixedReach = a.transform.position.y < lowerReach || b.transform.position.y < lowerReach;
            float span = Vector3.Distance(a.transform.position, b.transform.position);
            float rest = cableRestLength > 0f ? cableRestLength : span + handlingAllowance;
            if (span > rest)
            { Fail($"Socket span {span:F3} m exceeds the selected lead's {rest:F3} m rest length."); yield break; }
            Stage = CableStage.Prepare;
            character.FocusOn(a.transform);
            bool preferredFlightRejected = false;
            // SPARK_FAST_AUTODRAW_V6_CABLE_BEGIN
            // Prefer one bounded flight approach to repeated floor stance searches.
            // Native cable creation, lead limits and approvals are NOT changed here.
            // Short PCB leads use the board's authored stance and withdrawal checks before carrying.
            if (!workstationWithdrawalArm && preferFlightForOriginalHand && !port.HasBoardRoute && autoFlyWhenWalkingCannotReach && flight &&
                flight.AllowAutoWiringFlight && !flight.ManualFlightIsBusy &&
                telescopicBridge && telescopicBridge.IsRightArmResting &&
                (!telescopicBridge.CanReachWithOriginalHand(a.transform) ||
                 !telescopicBridge.CanDrawTo(b.transform) ||
                 !BoardRestFits(transform.position, transform.rotation)))
            {
                yield return FlyNear(a.transform, stillValid,
                    "Planning a direct, collision-checked hover position for native wiring.", originalHand: true);
                if (!stillValid()) yield break;
                if (failure != null)
                {
                    preferredFlightRejected = TryRecoverFromRejectedPreferredFlight(stillValid);
                    if (!preferredFlightRejected) yield break;
                }
                if (!preferredFlightRejected && telescopicBridge.CanReachWithOriginalHand(a.transform))
                {
                    if (BoardRestFits(transform.position, transform.rotation) &&
                        telescopicBridge.CanDrawTo(b.transform))
                    {
                        yield return PerformTelescopicNativeCable(a, b, port, layout, stillValid, canHover);
                        yield break;
                    }
                    if (flight.IsFlying)
                    {
                        // Carry flight remains subject to the real live lead and arm limits.
                        yield return PerformTelescopicNativeCable(a, b, port, layout, stillValid, canHover, flightCarry: true);
                        yield break;
                    }
                }
            }
            // SPARK_FAST_AUTODRAW_V6_CABLE_END
            bool needsRecoveryStance = !BoardRestFits(transform.position, transform.rotation);
            if (needsRecoveryStance)
                Debug.Log($"[Spark board motion] Checking a stance with room to recover for {b.name}. {nativeArms.LastError}", this);
            if (planShortBoardLead || planBoardPickup || needsRecoveryStance || workstationWithdrawalArm)
            {
                const float MinimumStanceSeparation = .30f;
                var rejected = new List<Vector3>();
                int attempts = planBoardPickup || workstationWithdrawalArm ? 3 : 1;
                for (int attempt = 0; attempt < attempts; attempt++)
                {
                    Physics.SyncTransforms();
                    if (!TryFindShortLeadStance(a.transform, b.transform, rest, out var shortLeadStance,
                        candidate => !rejected.Exists(previous => (candidate - previous).sqrMagnitude <
                            MinimumStanceSeparation * MinimumStanceSeparation))) break;
                    string obstruction = null;
                    yield return FollowGroundRoute(shortLeadStance, stillValid, reason => obstruction = reason);
                    if (failure != null || !stillValid()) yield break;
                    FaceWorkingTerminal(a.transform);
                    if ((!workstationWithdrawalArm || (!flight || !flight.IsFlying)) &&
                        BoardRestFits(transform.position, transform.rotation) &&
                        telescopicBridge.CanReachWithOriginalHand(a.transform) && telescopicBridge.CanDrawTo(b.transform))
                    {
                        Debug.Log($"[Spark board motion] Two-contact stance {transform.position:F3} for {a.name} and {b.name}. " +
                            $"Socket span {span:F3} m, lead rest {rest:F3} m, extension limit {rest * (1f + maximumCableExtension):F3} m.", this);
                        yield return PerformTelescopicNativeCable(a, b, port, layout, stillValid, canHover);
                        yield break;
                    }
                    rejected.Add(shortLeadStance);
                    if (workstationWithdrawalArm)
                        RecordWorkstationGround($"Two-contact candidate {attempt + 1} rejected at {shortLeadStance:F3}: " +
                            (obstruction ?? "live reach or resting pose did not pass"));
                    if (obstruction != null)
                        Debug.Log($"[Spark board motion] Stance attempt {attempt + 1} at {shortLeadStance:F3} was blocked by " +
                            $"{obstruction} along the live ground route at {transform.position:F3}.", this);
                }
            }
            // For low sockets, a validated nearby stance can be useful for the
            // telescopic hand even when the fixed-length IK cannot reach them.
            if (planBoardPickup && TryFindHandStance(a.transform, out var extendedPickup,
                candidate => Vector3.Distance(candidate, a.transform.position) >= .65f))
            {
                string pickupBlock = null;
                yield return FollowBoardPickupApproach(a.transform, extendedPickup, stillValid, reason => pickupBlock = reason);
                if (pickupBlock != null && failure == null && stillValid())
                {
                    if (!port.HasBoardRoute || !preferFlightForOriginalHand || !autoFlyWhenWalkingCannotReach || !flight ||
                        !flight.AllowAutoWiringFlight || flight.ManualFlightIsBusy || !telescopicBridge.IsRightArmResting || port.IsWiring)
                    { Fail(pickupBlock); yield break; }
                    // One fallback can reach both contacts with no body travel after the original hand grips a short lead.
                    yield return FlyNear(a.transform, stillValid, "Ground pickup was blocked. Checking a stationary hover for both board contacts.",
                        originalHand: true, secondContact: b.transform);
                    if (!stillValid()) yield break;
                    if (failure != null || !flight.IsFlying || !BoardRestFits(transform.position, transform.rotation) ||
                        !telescopicBridge.CanReachWithOriginalHand(a.transform) || !telescopicBridge.CanDrawTo(b.transform))
                    { Fail(pickupBlock + " Stationary hover: " + (failure ?? "both contacts are not reachable from the verified pose.")); yield break; }
                    yield return PerformTelescopicNativeCable(a, b, port, layout, stillValid, canHover);
                    yield break;
                }
                if (failure == null && stillValid()) FaceWorkingTerminal(a.transform);
            }
            else
                yield return ApproachWireTerminal(a.transform, surfaceNavigation, layout, belowFixedReach, stillValid,
                    allowOriginalHand: true, allowPreferredFlight: !workstationWithdrawalArm && !preferredFlightRejected);
            if (failure != null || !stillValid()) yield break;

            if (telescopicBridge && BoardRestFits(transform.position, transform.rotation) &&
                telescopicBridge.CanReachWithOriginalHand(a.transform) &&
                telescopicBridge.CanDrawTo(b.transform))
            {
                yield return PerformTelescopicNativeCable(a, b, port, layout, stillValid, canHover);
                yield break;
            }
            if (flight && flight.IsFlying && telescopicBridge &&
                Vector3.Distance(shoulderR.position, a.transform.position) > armReach &&
                telescopicBridge.CanReachWithOriginalHand(a.transform))
            {
                yield return PerformTelescopicNativeCable(a, b, port, layout, stillValid, canHover, flightCarry: true);
                yield break;
            }

            if (belowFixedReach && HasNavMesh && telescopicBridge && telescopicBridge.IsRightArmResting)
            {
                Vector3 localShoulder = Quaternion.Inverse(transform.rotation) * (shoulderR.position - transform.position);
                bool BothContactsReachable(Vector3 stance)
                {
                    Vector3 predictedShoulder = stance + GroundFacing(a.transform.position, stance) * localShoulder;
                    return BoardRestFits(stance, GroundFacing(a.transform.position, stance)) &&
                           telescopicBridge.CanReachFrom(predictedShoulder, a.transform) &&
                           telescopicBridge.CanReachFrom(predictedShoulder, b.transform);
                }
                var filter = new NavMeshQueryFilter { agentTypeID = navigation.agentTypeID, areaMask = navigation.areaMask };
                if (TryFindPointerStance(a.transform.position, navigation.nextPosition, filter, out var alternate, BothContactsReachable))
                {
                    Narrate("I'm moving to a position where my original hand can reach both sockets.");
                    yield return FollowGroundRoute(alternate, stillValid, _ => { });
                    if (failure != null || !stillValid()) yield break;
                    FaceWorkingTerminal(a.transform);
                    if (telescopicBridge.CanReachWithOriginalHand(a.transform) && telescopicBridge.CanDrawTo(b.transform))
                    {
                        yield return PerformTelescopicNativeCable(a, b, port, layout, stillValid, canHover);
                        yield break;
                    }
                }
            }
            if (HasNavMesh && telescopicBridge && telescopicBridge.IsRightArmResting)
            {
                if (!telescopicBridge.CanReachWithOriginalHand(a.transform) &&
                    TryFindHandStance(a.transform, out var sourceStance))
                {
                    yield return FollowGroundRoute(sourceStance, stillValid, _ => { });
                    if (failure != null || !stillValid()) yield break;
                    FaceWorkingTerminal(a.transform);
                }
                bool WithinCarryBudget(Vector3 candidate) => cableRestLength <= 0f ||
                    TryMeasureCarryRoute(a.transform.position, candidate, out float required) && required <= rest;
                if (telescopicBridge.CanReachWithOriginalHand(a.transform) &&
                    TryFindHandStance(b.transform, out var destinationStance, WithinCarryBudget, carrying: true))
                {
                    yield return PerformTelescopicNativeCable(a, b, port, layout, stillValid, canHover, destinationStance);
                    yield break;
                }
                if (TryFindCarryStances(a.transform, b.transform, out var pickup, out var delivery))
                {
                    yield return FollowGroundRoute(pickup, stillValid, _ => { });
                    if (failure != null || !stillValid()) yield break;
                    FaceWorkingTerminal(a.transform);
                    if (telescopicBridge.CanReachWithOriginalHand(a.transform) &&
                        TryMeasureCarryRoute(a.transform.position, delivery, out _))
                    {
                        yield return PerformTelescopicNativeCable(a, b, port, layout, stillValid, canHover, delivery);
                        yield break;
                    }
                }
                if (telescopicBridge.CanReachWithOriginalHand(a.transform) &&
                    TryFindHandStance(b.transform, out var liveCheckedStance, WithinCarryBudget))
                {
                    yield return PerformTelescopicNativeCable(a, b, port, layout, stillValid, canHover, liveCheckedStance);
                    yield break;
                }
            }
            if (belowFixedReach && autoFlyWhenWalkingCannotReach && flight && flight.AllowAutoWiringFlight &&
                telescopicBridge && telescopicBridge.IsRightArmResting)
            {
                yield return FlyNear(a.transform, stillValid, "The ground approach cannot reach both sockets safely. Checking a hovering stance.", originalHand: true);
                if (failure != null || !stillValid()) yield break;
                if (telescopicBridge.CanReachWithOriginalHand(a.transform))
                {
                    bool needsTransfer = !telescopicBridge.CanDrawTo(b.transform);
                    yield return PerformTelescopicNativeCable(a, b, port, layout, stillValid, canHover,
                        flightCarry: needsTransfer);
                    yield break;
                }
            }
            // Level 21 is a reviewed grounded physical-hand procedure. Do not
            // substitute a pointer or fixed-range fallback for its original-hand proof.
            if (workstationWithdrawalArm)
            { Fail("Level 21: no verified telescopic pickup/delivery stance with a clear resting pose. " + workstationWithdrawalArm.LastError); yield break; }
            bool pointer = belowFixedReach && allowReviewedPointerFallback && !port.HasBoardRoute;
            if (belowFixedReach && !pointer)
            {
                string diagnostic = telescopicBridge ? telescopicBridge.ReachDiagnostic : "Original-hand bridge unavailable";
                Fail("Low sockets are outside safe original-hand reach. " + diagnostic + ".");
                yield break;
            }

            if (pointer)
            {
                character.PointAt(a.transform, false, 1f);
                narration?.Announce(SparkAAANarrationDirector.Milestone.Pointer);
                Narrate("I'll use the player Wire Tool from this walking position. A low socket is below my arm's working height.");
            }
            else
            {
                Narrate("I'm positioning my hand at " + a.name + " to pick up the connector.");
                character.PlayGesture(SparkGesture.Offer, .2f);
                yield return new WaitForSecondsRealtime(.18f);
                yield return Reach(a.transform, stillValid);
                if (failure != null || !stillValid()) yield break;
            }
            if (!port.Begin(a, b, pointer, out var error) || !port.AttachSource(a, out error))
            { Fail("The player Wire Tool refused the source: " + error); yield break; }
            Stage = CableStage.SourceAttached;
            physicalPort = port;
            attachedSource = a.transform;

            if (pointer)
            {
                pointerStart = a.transform.position;
                pointerEnd = b.transform.position;
                pointerStarted = Time.realtimeSinceStartup;
                usingPlayerPointer = true;
            }
            else
            {
                Stage = CableStage.Grip;
                int segments = Application.isMobilePlatform ? Mathf.Min(16, cableSegments) : cableSegments;
                int iterations = Application.isMobilePlatform ? Mathf.Min(4, cableIterations) : cableIterations;
                cable.Reset(a.transform.position, handRigs[0].GripPoint, segments, rest, iterations);
                usingCable = true;
                yield return new WaitForSecondsRealtime(gripPauseSeconds);
                if (failure != null || !stillValid()) yield break;
                Narrate("The source end is attached. I'm carrying the loose connector to " + b.name + ".");
                narration?.Announce(SparkAAANarrationDirector.Milestone.Carry, b.name);
            }

            Stage = CableStage.Carrying;
            character.FocusOn(b.transform);
            yield return ApproachWireTerminal(b.transform, surfaceNavigation, layout, pointer, stillValid);
            if (failure != null || !stillValid()) yield break;
            Stage = CableStage.Aligning;
            if (pointer)
            {
                character.PointAt(b.transform, false, 1f);
                while (Time.realtimeSinceStartup - pointerStarted < .85f)
                {
                    if (failure != null || !stillValid()) yield break;
                    yield return null;
                }
                usingPlayerPointer = false;
                if (!port.MovePlayerPointer(b.transform.position))
                { Fail("The player Wire Tool could not project the last drag point."); yield break; }
            }
            else
            {
                Narrate("I'm aligning the connector with " + b.name + ".");
                narration?.Announce(SparkAAANarrationDirector.Milestone.Align, b.name);
                Vector3 offset = b.transform.up * insertionDistance;
                // A steep socket may only be reachable from its closest approach.
                if (Vector3.Distance(shoulderR.position, b.transform.position + offset) > armReach)
                    offset = (shoulderR.position - b.transform.position).normalized * insertionDistance;
                if (Vector3.Distance(shoulderR.position, b.transform.position + offset) > armReach)
                {
                    Vector3? navPosition = HasNavMesh ? navigation.nextPosition : null;
                    var arms = GetComponent<SparkTelescopicArms>();
                    bool clear = SocketIsClear(b.transform, layout);
                    if (!clear) yield break;
                    Fail($"No verified insertion stance for {b.name} {b.transform.position:F3}. " +
                        $"Root {transform.position:F3}, navigation {navPosition}, " +
                        $"shoulder {shoulderR.position:F3}, elbow {elbowR.position:F3}, wrist {wristR.position:F3}, " +
                        $"fingertip grip {handRigs[0].GripPoint:F3}, cable {rest:F3} m. " +
                        $"Motion owner: {(flight && flight.IsFlying ? "flight" : "ground")}. " +
                        $"Original arm contact {telescopicBridge && telescopicBridge.IsContactActive}, " +
                        $"maximum reach {(arms ? arms.MaximumReach : 0f):F3} m. Socket is clear.");
                    yield break;
                }
                yield return Reach(b.transform, stillValid, offset);
                if (failure != null || !stillValid()) yield break;
                Stage = CableStage.Inserting;
                reaching = true;
                float started = Time.realtimeSinceStartup;
                do
                {
                    if (failure != null || !stillValid()) yield break;
                    insertionProgress = Mathf.Clamp01((Time.realtimeSinceStartup - started) / insertionSeconds);
                    gripTarget = b.transform.position + offset * (1f - Mathf.SmoothStep(0f, 1f, insertionProgress));
                    yield return null;
                } while (insertionProgress < 1f);
                if (Vector3.Distance(handRigs[0].GripPoint, b.transform.position) > .03f)
                { Fail("The connector did not reach the socket during insertion."); yield break; }
                Stage = CableStage.Settling;
                float settleUntil = Time.realtimeSinceStartup + .4f;
                while (!cable.Settled(settlingTolerance) && Time.realtimeSinceStartup < settleUntil)
                {
                    if (failure != null || !stillValid()) yield break;
                    yield return null;
                }
                // Preserve the existing settled interior and hand-to-terminal continuity.
                cable.Points[cable.Points.Length - 1] = b.transform.position;
                if (!port.ShowCableShape(cable, maximumCableExtension))
                { Fail(port.LastError); yield break; }
                usingCable = false;
            }

            if (failure != null || !stillValid() || !SocketIsClear(b.transform, layout)) yield break;
            if (!port.AttachDestination(b, out error))
            { Fail("The player Wire Tool refused the destination: " + error); yield break; }
            Stage = CableStage.Attached;
            if (!pointer) character.PlayGesture(SparkGesture.Offer, releasePauseSeconds);
            Narrate("The native Wire Tool confirmed the connection at " + b.name + ".");
            yield return new WaitForSecondsRealtime(releasePauseSeconds);
            trackingHands = false;
            if (!pointer)
            {
                var original = GetComponent<SparkTelescopicArms>();
                if (!original || !canHover() || !original.RetractAfterFixedReach(b.transform))
                { Fail("Native cable attached; original-arm handoff was unavailable."); yield break; }
                Stage = CableStage.Retracting;
                float deadline = Time.realtimeSinceStartup + original.ReachTimeoutSeconds;
                while (!original.IsRightArmResting && Time.realtimeSinceStartup < deadline && canHover()) yield return null;
                if (!original.IsRightArmResting || !canHover())
                { Fail("Native cable attached; fixed-range hand retraction incomplete. " + original.LastError); yield break; }
            }
            if (flight && flight.IsFlying) yield return flight.RiseToSafeHover(canHover);
            Stage = CableStage.Complete;
            succeeded = true;
        }

        private bool TryFindHandStance(Transform socket, out Vector3 destination, Func<Vector3, bool> accept = null,
            bool carrying = false, Vector3? routeStart = null, float lateralPadding = 0f)
        {
            destination = default;
            if (!HasNavMesh || !telescopicBridge || !socket) return false;
            var filter = new NavMeshQueryFilter { agentTypeID = navigation.agentTypeID, areaMask = navigation.areaMask };
            Vector3 localShoulder = Quaternion.Inverse(transform.rotation) * (shoulderR.position - transform.position);
            return TryFindPointerStance(socket.position, routeStart ?? navigation.nextPosition, filter, out destination,
                stance => (accept == null || accept(stance)) &&
                    BoardRestFits(stance, GroundFacing(socket.position, stance)) &&
                    telescopicBridge.CanReachFrom(stance + GroundFacing(socket.position, stance) * localShoulder, socket),
                Mathf.Max(lateralPadding, carrying ? WalkingCarrySideClearance : 0f));
        }

        private bool TryFindCarryStances(Transform source, Transform target, out Vector3 pickup, out Vector3 delivery)
        {
            pickup = delivery = default;
            var excluded = new Vector3[4];
            excluded[0] = navigation.nextPosition;
            for (int attempt = 1; attempt < excluded.Length; attempt++)
            {
                bool NewPickup(Vector3 candidate)
                {
                    for (int i = 0; i < attempt; i++)
                        if ((candidate - excluded[i]).sqrMagnitude < .25f) return false;
                    return true;
                }
                if (!TryFindHandStance(source, out var candidate, NewPickup)) return false;
                if (TryFindHandStance(target, out delivery, carrying: true, routeStart: candidate))
                {
                    pickup = candidate;
                    return true;
                }
                excluded[attempt] = candidate;
            }
            return false;
        }

        /// <summary>
        /// Optional straight-through native-wire drawing with the existing
        /// telescopic hand. The native signal port remains the only electrical
        /// connection authority. No pointer emulation or duplicated hands.
        /// </summary>
        private IEnumerator PerformTelescopicNativeCable(
            SparkTerminal a, SparkTerminal b, SparkAINativeSignalWirePort port,
            Transform layout, Func<bool> stillValid, Func<bool> canRelease, Vector3? carryStance = null,
            bool flightCarry = false)
        {
            if (!telescopicBridge || !telescopicBridge.IsConfigured)
            { Fail("Original-hand telescopic bridge is not bound"); yield break; }
            if (workstationWithdrawalArm && flight && flight.IsFlying)
            { Fail("Level 21: original-hand pickup requires a grounded working stance."); yield break; }
            if (!BoardRestFits(transform.position, transform.rotation))
            { Fail("The working stance has no clear original-arm recovery pose. " + nativeArms.LastError); yield break; }
            var contact = b.GetComponent<SparkNativeConnectorContact>();
            SparkNativeConnectorProfile profile = null;
            Vector3 insertionAxis = default;
            if (contact && !contact.TryResolve(out profile, out insertionAxis))
            { Fail("The destination contact frame is inactive or misaligned with the native terminal."); yield break; }
            bool ContactFrameUnchanged() => !profile ||
                contact && contact.TryResolve(out var current, out var axis) && current == profile &&
                Vector3.Angle(insertionAxis, axis) <= profile.AxisToleranceDegrees * .25f;
            bool AlignmentAuthorized() => stillValid() && ContactFrameUnchanged();
            float span = Vector3.Distance(a.transform.position, b.transform.position);
            float rest = cableRestLength > 0f ? cableRestLength : span + handlingAllowance;
            if (span > rest)
            { Fail("Native cable rest length is shorter than terminal span"); yield break; }
            if (carryStance.HasValue)
            {
                if (!TryMeasureCarryRoute(a.transform.position, carryStance.Value, out float carrySpan))
                { Fail("The planned cable carry no longer has a clear walking route."); yield break; }
                if (cableRestLength > 0f && carrySpan > cableRestLength)
                {
                    Fail($"The selected lead is {cableRestLength:F2} units; the walking carry needs at least {carrySpan:F2}.");
                    yield break;
                }
                if (cableRestLength <= 0f) rest = Mathf.Max(rest, carrySpan);
            }
            if (adaptiveBody && adaptiveAction != null &&
                !adaptiveBody.CheckNativeLead(adaptiveAction, a.transform.position, b.transform.position, rest, maximumCableExtension))
            { Fail("The selected native lead cannot span its reviewed contacts."); yield break; }
            Stage = CableStage.PreGrip;
            character.FocusOn(a.transform);
            Narrate("Extending my original hand to the source connector.");
            yield return telescopicBridge.ReachTerminal(a.transform, stillValid, prepareGrip: true);
            if (!telescopicBridge.LastContactSucceeded || !stillValid())
            { Fail("Original hand missed source: " + telescopicBridge.LastError); yield break; }
            if (!telescopicBridge.VerifyGripNear(a.transform.position, out float sourceGap))
            { Fail($"Source pose changed before gripping {a.name}: final grip gap {sourceGap:F4}."); yield break; }
            if (!SocketIsClear(a.transform, layout)) yield break;
            if (!port.Begin(a, b, false, out string error) || !port.AttachSource(a, out error))
            { Fail("Native Wire Tool refused source: " + error); yield break; }
            physicalPort = port;
            attachedSource = a.transform;
            if (port.HasBoardRoute && nativeArms)
                nativeArms.SetRightLeadEnvelope(attachedSource, rest * (1f + maximumCableExtension));
            previewRootPosition = transform.position;
            Stage = CableStage.SourceAttached;
            if (!telescopicBridge.TryGetActiveGrip(out Vector3 sourceGrip))
            { Fail("Original fingertips unavailable after source attachment"); yield break; }
            int segments = Application.isMobilePlatform ? Mathf.Min(16, cableSegments) : cableSegments;
            int iterations = Application.isMobilePlatform ? Mathf.Min(4, cableIterations) : cableIterations;
            cable.Reset(a.transform.position, sourceGrip, segments, rest, iterations);
            usingCable = true;
            float cableDiameter = port.ActiveCableEndDiameter;
            Stage = CableStage.GripClosure;
            if (!telescopicBridge.SetGrip(1f, cableDiameter))
            { Fail("The original hand lost control during grip closure."); yield break; }
            float closeBy = Time.realtimeSinceStartup + telescopicBridge.GripTransitionSeconds + .7f;
            while (stillValid() && failure == null && telescopicBridge.IsContactActive &&
                !telescopicBridge.NativeGripSettled && Time.realtimeSinceStartup < closeBy)
                yield return null;
            if (failure != null || !stillValid()) yield break;
            if (!telescopicBridge.NativeGripSettled || !telescopicBridge.VerifyGripNear(a.transform.position, out _))
            { Fail("The original grip did not stabilize at the cable end."); yield break; }
            Stage = CableStage.GripVerified;
            yield return null;
            Stage = CableStage.Lift;
            Vector3 lift = Vector3.up * Mathf.Max(.025f, cableDiameter);
            if (!carryStance.HasValue && !flightCarry && telescopicBridge.CanDrawTo(a.transform, lift))
            {
                yield return telescopicBridge.DrawHeldWireTo(a.transform, () => stillValid() && failure == null,
                    lift, lift.magnitude / telescopicBridge.GripTransitionSeconds, () => failure);
                if (!telescopicBridge.LastContactSucceeded || failure != null || !stillValid())
                { if (failure == null) Fail("The original hand could not lift the cable end: " + telescopicBridge.LastError); yield break; }
            }
            if (carryStance.HasValue || flightCarry)
            {
                trackingCarryPose = true;
                float carryDeadline = Time.realtimeSinceStartup + telescopicBridge.ContactWaitSeconds;
                while (!telescopicBridge.VerifyGripNear(CarryGripPoint(), out _))
                {
                    if (!stillValid() || failure != null) yield break;
                    if (Time.realtimeSinceStartup >= carryDeadline)
                    { Fail("The original hand could not settle in a safe carry pose."); yield break; }
                    yield return null;
                }
                Stage = CableStage.Carrying;
                Narrate("Drawing the real native wire with my extendable original hand.");
                if (flightCarry)
                {
                    yield return FlyNear(b.transform, () => stillValid() && failure == null,
                        "I'm carrying the loose connector to a collision-checked hovering stance.", originalHand: true);
                    if (failure != null || !stillValid()) yield break;
                }
                else
                {
                    Vector3 workingStance = carryStance.Value;
                    for (int attempt = 0; ; attempt++)
                    {
                        string obstruction = null;
                        yield return FollowGroundRoute(workingStance, stillValid, reason => obstruction = reason);
                        if (failure != null || !stillValid()) yield break;
                        if (obstruction == null) break;
                        Vector3 rejectedStance = workingStance;
                        if (attempt >= 2 || !TryFindHandStance(b.transform, out workingStance, candidate =>
                            (candidate - rejectedStance).sqrMagnitude >= .09f &&
                            TryMeasureCarryRoute(a.transform.position, candidate, out float required) && required <= rest, carrying: true))
                        {
                            Fail("Walking carry blocked by " + obstruction + ". No alternate safe route fits the lead.");
                            yield break;
                        }
                    }
                }
                // LateUpdate still has to validate the last authorized movement frame.
                yield return null;
                trackingCarryPose = false;
                if (failure != null || !stillValid()) yield break;
                if (!flightCarry) FaceWorkingTerminal(b.transform);
            }
            else
            {
                Stage = CableStage.Carrying;
                yield return null;
            }
            character.FocusOn(b.transform);
            if (workstationWithdrawalArm && flight && flight.IsFlying)
            { Fail("Level 21: destination contact requires a grounded working stance."); yield break; }
            if (!BoardRestFits(transform.position, transform.rotation))
            { Fail("The destination stance has no clear original-arm recovery pose. " + nativeArms.LastError); yield break; }
            if (profile)
            {
                Stage = CableStage.PreInsert;
                telescopicBridge.SetGrip(1f, cableDiameter, insertionAxis);
                yield return telescopicBridge.DrawHeldWireTo(b.transform, AlignmentAuthorized,
                    -insertionAxis * profile.InsertionStroke, 0f, () => failure);
                if (!telescopicBridge.LastContactSucceeded || failure != null || !AlignmentAuthorized())
                { Fail("Could not reach the measured pre-insertion point: " + telescopicBridge.LastError); yield break; }
                Stage = CableStage.Aligning;
                float alignmentBy = Time.realtimeSinceStartup + telescopicBridge.ContactWaitSeconds;
                while (AlignmentAuthorized() && telescopicBridge.IsContactActive &&
                    telescopicBridge.GripAimError > profile.AxisToleranceDegrees && Time.realtimeSinceStartup < alignmentBy)
                    yield return null;
                if (!AlignmentAuthorized() || !telescopicBridge.IsContactActive ||
                    telescopicBridge.GripAimError > profile.AxisToleranceDegrees)
                { Fail("The original wrist could not align to the measured socket axis."); yield break; }
                Stage = CableStage.Inserting;
                yield return telescopicBridge.DrawHeldWireTo(b.transform, AlignmentAuthorized, Vector3.zero,
                    profile.InsertionStroke / insertionSeconds, () => failure);
            }
            else
            {
                Stage = CableStage.PreInsert;
                yield return telescopicBridge.DrawHeldWireTo(b.transform, stillValid,
                    Vector3.zero, 0f, () => failure);
            }
            if (!telescopicBridge.LastContactSucceeded || failure != null || !stillValid())
            { if (failure == null) Fail("Original hand could not draw wire to destination: " + telescopicBridge.LastError); yield break; }
            if (!profile) Stage = CableStage.Aligning;
            if (!telescopicBridge.VerifyGripNear(b.transform.position, out float gap))
            { Fail("Original fingertip placement mismatch: " + gap.ToString("F4") + "m"); yield break; }
            // Allow the current native cable mesh simulation to sample the actual
            // hand at the destination; do not fabricate a circuit connection.
            yield return null;
            if (failure != null || !stillValid() || !SocketIsClear(b.transform, layout)) yield break;
            Stage = CableStage.Inserting;
            yield return null;
            if (failure != null || !stillValid() || !SocketIsClear(b.transform, layout)) yield break;
            if (!telescopicBridge.VerifyGripNear(b.transform.position, out gap))
            { Fail("Native connector moved away from the original hand"); yield break; }
            if (profile && (!AlignmentAuthorized() || gap > profile.ContactTolerance ||
                telescopicBridge.GripAimError > profile.AxisToleranceDegrees))
            { Fail("The original hand is outside the socket's measured position or angular tolerance."); yield break; }
            bool liftBeforeOpening = false;
            Vector3 releaseOffset = Vector3.zero;
            if (!profile && surfaceNavigation && surfaceNavigation.TryGetTabletop(out var tabletop))
            {
                Vector3 up = tabletop.transform.up;
                Vector3 top = tabletop.transform.TransformPoint(tabletop.center + Vector3.up * (tabletop.size.y * .5f));
                liftBeforeOpening = port.HasBoardRoute || Vector3.Dot(b.transform.position - top, up) < .16f;
                if (liftBeforeOpening) releaseOffset = up * .11f;
            }
            if (port.HasBoardRoute && liftBeforeOpening && !telescopicBridge.CanDrawTo(b.transform, releaseOffset))
            {
                Fail("The original hand cannot clear the board after seating this connector. " + telescopicBridge.ReachDiagnostic);
                yield break;
            }
            if (!attachedSource || !cable.Advance(attachedSource.position, b.transform.position, 0f,
                cableGravity, cableDamping, cableBendStiffness, cableCollisionRadius,
                maximumCableExtension, cableCollisionLayers))
            { Fail("The seated native lead would exceed its physical length."); yield break; }
            if (!port.ShowCableShape(cable, maximumCableExtension))
            { Fail(port.LastError); yield break; }
            if (workstationWithdrawalArm && flight && flight.IsFlying)
            { Fail("Level 21: airborne attachment is not authorized by this grounded workstation procedure."); yield break; }
            if (!port.AttachDestination(b, out error))
            { Fail("Native Wire Tool refused destination: " + error); yield break; }
            if (nativeArms && executive.ActiveLevelManager.ActiveLevel.LevelNumber == 1 && b.Owner is SparkLED)
                nativeArms.PlanCurrentRightWithdrawal();
            if (nativeArms) nativeArms.SetRightLeadEnvelope(null, 0f);
            usingCable = false;
            Stage = CableStage.Attached;
            yield return null;
            Stage = CableStage.Release;
            if (!port.IsWiring && liftBeforeOpening)
            {
                // The native tool now owns the installed connector. Lift
                // the detached hand clear before its wider grip opening.
                yield return telescopicBridge.DrawHeldWireTo(b.transform, canRelease, releaseOffset, .55f);
                if (!telescopicBridge.LastContactSucceeded || !canRelease())
                { Fail("Native cable attached; the original hand could not lift clear of the contact. " + telescopicBridge.LastError); yield break; }
            }
            if (!canRelease() || !telescopicBridge.SetGrip(0f, cableDiameter))
            { Fail("The native connector could not be released after registration."); yield break; }
            float releaseStarted = Time.realtimeSinceStartup;
            float releaseDwell = port.HasBoardRoute ? Mathf.Min(releasePauseSeconds, telescopicBridge.GripTransitionSeconds)
                : releasePauseSeconds;
            while (canRelease() && Time.realtimeSinceStartup < releaseStarted + telescopicBridge.ContactWaitSeconds &&
                (!telescopicBridge.NativeGripSettled || Time.realtimeSinceStartup < releaseStarted + releaseDwell))
                yield return null;
            if (!canRelease() || !telescopicBridge.NativeGripSettled)
            { Fail("The original hand did not open after native cable registration."); yield break; }
            if (profile && b && canRelease() && ContactFrameUnchanged())
                yield return telescopicBridge.DrawHeldWireTo(b.transform, () => canRelease() && ContactFrameUnchanged(),
                    -insertionAxis * profile.ReleaseDistance, profile.ReleaseDistance / insertionSeconds);
            Stage = CableStage.Retracting;
            telescopicBridge.ReleaseArm();
            float retractDeadline = Time.realtimeSinceStartup + telescopicBridge.ContactWaitSeconds;
            while (!telescopicBridge.IsRightArmResting && Time.realtimeSinceStartup < retractDeadline)
                yield return null;
            if (!telescopicBridge.IsRightArmResting)
            { Fail("Native cable attached; original-hand retraction incomplete. " + telescopicBridge.ReachDiagnostic); yield break; }
            Stage = CableStage.Complete;
            succeeded = true;
        }

        internal IEnumerator PlaceShelfPart(SparkManualShelfPlacement placement, SparkShelfItem item,
            SparkShelfSlot slot, MeshRenderer pickup, SparkWorkbenchNavigation workbench,
            Transform layout, Func<bool> stillValid)
        {
            if (stageActive) yield break;
            failure = null;
            succeeded = false;
            if (!telescopicBridge) telescopicBridge = GetComponent<SparkTelescopicNativeWireBridge>();
            var arm = GetComponent<SparkTelescopicArms>();
            if (!item || !placement || !slot || !pickup || !pickup.enabled || !pickup.transform.IsChildOf(item.transform) ||
                !item.IsInStorage || !item.CanBeSelected || placement.HasSelection || slot.Occupant ||
                stillValid == null || !stillValid() || !arm || !telescopicBridge || !BindRig() ||
                !telescopicBridge.IsRightArmResting || !PrepareNavigation(workbench, layout))
            { Fail("Native shelf placement has no eligible part, original hand or authorized slot."); yield break; }

            arm.BindRetractionTable(workbench);
            surfaceNavigation = workbench;
            stageActive = true;
            bool holding = false;
            Vector3 pickupPoint = pickup.bounds.center;
            Vector3 pickupOffset = pickupPoint - pickup.transform.position;
            Vector3 partStart = item.transform.position;
            bool Valid() => stillValid() && item && item.isActiveAndEnabled && slot && pickup &&
                layout && !character.WarningActive && (!flight || !flight.IsFlying) && failure == null;
            bool AtStock() => Valid() && item.IsInStorage && item.CurrentSlot.InstalledItem == item &&
                (item.transform.position - partStart).sqrMagnitude < .000001f;
            try
            {
                if (!BeginAdaptiveMotion("Stock:" + slot.SlotId, pickup.transform, AtStock)) yield break;
                if (!HasNavMesh) { Fail("A grounded approach is required for this shelf part."); yield break; }
                Stage = CableStage.Prepare;
                var contact = pickup.transform;
                FaceWorkingTerminal(contact);
                if (!arm.CanReachCinematicFrom(shoulderR.position, contact, pickupOffset))
                {
                    if (!TryFindHandStance(contact, out var stance))
                    { Fail("No grounded pickup stance. " + arm.LastError); yield break; }
                    yield return FollowGroundRoute(stance, AtStock);
                    if (!AtStock()) yield break;
                    FaceWorkingTerminal(contact);
                }
                Stage = CableStage.PreGrip;
                yield return telescopicBridge.ReachContact(contact, AtStock, prepareGrip: true, offset: pickupOffset);
                if (!telescopicBridge.LastContactSucceeded || !AtStock())
                { Fail("Original hand could not reach the stored part. " + telescopicBridge.LastError); yield break; }

                Vector3 size = pickup.localBounds.size;
                Vector3 scale = pickup.transform.lossyScale;
                float x = Mathf.Abs(size.x * scale.x), y = Mathf.Abs(size.y * scale.y), z = Mathf.Abs(size.z * scale.z);
                float diameter = Mathf.Min(Mathf.Max(x, y), Mathf.Min(Mathf.Max(x, z), Mathf.Max(y, z)));
                Stage = CableStage.GripClosure;
                if (!arm.SetPartGrip(1f, diameter))
                { Fail("The original grip is unavailable."); yield break; }
                float closeBy = Time.realtimeSinceStartup + telescopicBridge.GripTransitionSeconds + .7f;
                while (AtStock() && !telescopicBridge.NativeGripSettled && Time.realtimeSinceStartup < closeBy) yield return null;
                arm.SampleNativeGrip(out float aperture, out _, out _, out _, out _, out _);
                if (!AtStock() || !telescopicBridge.NativeGripSettled || diameter <= 0f ||
                    Mathf.Abs(aperture - diameter) > arm.ContactTolerance ||
                    !telescopicBridge.VerifyGripNear(pickupPoint, out var gap) ||
                    !telescopicBridge.TryGetActiveGrip(out var grip))
                { Fail($"The original fingers did not secure the stock resistor contact (diameter {diameter:F4}, aperture {aperture:F4})."); yield break; }

                Quaternion wristGrab = wristR.rotation;
                Quaternion relativeRotation = Quaternion.Inverse(wristGrab) * item.transform.rotation;
                Vector3 relativeRoot = Quaternion.Inverse(wristGrab) * (partStart - grip);
                Quaternion seatWrist = slot.Anchor.rotation * Quaternion.Inverse(relativeRotation);
                Vector3 seatOffset = -(seatWrist * relativeRoot);
                Vector3 lift = Vector3.up * .22f;
                Vector3 pickupClear = pickupPoint + lift;
                Vector3 previousGrip = grip;
                float previousClearance = float.NegativeInfinity;
                if (!workbench || !workbench.TryGetTabletop(out var table) ||
                    item.InteractionCollider is not BoxCollider body || body.transform != item.transform)
                { Fail("The stored part needs a native table and evaluated body collider."); yield break; }
                Vector3 top = table.transform.TransformPoint(table.center + Vector3.up * (table.size.y * .5f));
                Vector3 up = table.transform.up;
                Vector3 centerInPart = Quaternion.Inverse(item.transform.rotation) * (body.bounds.center - partStart);
                Vector3 localHalf = Vector3.Scale(body.size * .5f, new Vector3(
                    Mathf.Abs(body.transform.lossyScale.x), Mathf.Abs(body.transform.lossyScale.y), Mathf.Abs(body.transform.lossyScale.z)));
                Quaternion localBox = Quaternion.Inverse(item.transform.rotation) * body.transform.rotation;
                float Clearance(Pose pose)
                {
                    Quaternion oriented = pose.rotation * localBox;
                    Vector3 axis = Quaternion.Inverse(oriented) * up;
                    return Vector3.Dot(pose.position + pose.rotation * centerInPart - top, up) -
                        Vector3.Dot(localHalf, new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z)));
                }
                float surface = Mathf.Min(Clearance(new Pose(partStart, item.transform.rotation)),
                    Clearance(new Pose(slot.Anchor.position, slot.Anchor.rotation)));
                const float maximumGripTravel = .18f;
                Vector3 KeepCarryAboveTable(Vector3 grip)
                {
                    var pose = new Pose(grip + wristGrab * relativeRoot, wristGrab * relativeRotation);
                    float liftRequired = arm.ContactTolerance - Clearance(pose);
                    return grip + up * Mathf.Max(0f, liftRequired);
                }
                bool AdvanceStockGrip(Vector3 target)
                {
                    // Leave room for native posture correction between held-part samples.
                    return telescopicBridge.TryGetActiveGrip(out var current) &&
                        telescopicBridge.SetCarryTarget(Vector3.MoveTowards(current, target, maximumGripTravel * .75f));
                }
                var obstacles = new Collider[28];
                var mountingPose = new Pose(slot.Anchor.position, slot.Anchor.rotation);
                bool CheckPartPose(Pose pose, Pose previous)
                {
                    Vector3 center = pose.position + pose.rotation * centerInPart;
                    int count = Physics.OverlapBoxNonAlloc(center, localHalf, obstacles, pose.rotation * localBox,
                        cableCollisionLayers, QueryTriggerInteraction.Ignore);
                    if (count == obstacles.Length) return Fail("Too many nearby colliders to verify the held resistor.");
                    for (int i = 0; i < count; i++)
                    {
                        var obstacle = obstacles[i];
                        if (!obstacle || obstacle == table || obstacle.transform.IsChildOf(item.transform) ||
                            obstacle.transform.IsChildOf(transform)) continue;
                        Vector3 otherPosition = obstacle.transform.position;
                        Quaternion otherRotation = obstacle.transform.rotation;
                        if (!Physics.ComputePenetration(body, pose.position, pose.rotation, obstacle,
                            otherPosition, otherRotation, out _, out float depth)) continue;
                        if (Physics.ComputePenetration(body, previous.position, previous.rotation, obstacle,
                            otherPosition, otherRotation, out _, out float previousDepth) && depth <= previousDepth) continue;
                        // Compare against the real placement geometry during
                        // the final insertion. An authored seat can overlap the
                        // component's larger selection box.
                        Vector3 mountingOffset = pose.position - mountingPose.position;
                        float height = Vector3.Dot(mountingOffset, up);
                        if (height >= -arm.ContactTolerance && height <= lift.magnitude + arm.ContactTolerance &&
                            Vector3.ProjectOnPlane(mountingOffset, up).sqrMagnitude <= arm.ContactTolerance * arm.ContactTolerance &&
                            Quaternion.Angle(pose.rotation, mountingPose.rotation) <= 2f &&
                            Physics.ComputePenetration(body, mountingPose.position, mountingPose.rotation,
                                obstacle, otherPosition, otherRotation, out _, out float seatedDepth) &&
                            depth <= seatedDepth + .00001f) continue;
                        return Fail($"The carried part would collide with {obstacle.name} at {pose.position:F3}, depth {depth:F4} m.");
                    }
                    return true;
                }
                Pose? HeldPose()
                {
                    if (!holding || !Valid() || !telescopicBridge.TryGetActiveGrip(out var sample)) return null;
                    var pose = new Pose(sample + wristR.rotation * relativeRoot, wristR.rotation * relativeRotation);
                    float clearance = Clearance(pose);
                    float minimumClearance = Mathf.Min(0f, surface) - .001f;
                    float gripTravel = Vector3.Distance(sample, previousGrip);
                    if (clearance < minimumClearance || gripTravel > maximumGripTravel)
                    {
                        Fail($"Held part clearance {clearance:F4} m (min {minimumClearance:F4} m), grip travel {gripTravel:F4} m (max {maximumGripTravel:F4} m).");
                        return null;
                    }
                    var previous = new Pose(item.transform.position, item.transform.rotation);
                    float translation = Vector3.Distance(pose.position, previous.position);
                    float rotation = Quaternion.Angle(pose.rotation, previous.rotation);
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(translation / .02f, rotation / 5f)));
                    for (int i = 1; i <= steps; i++)
                    {
                        float t = (float)i / steps;
                        var intermediate = new Pose(Vector3.Lerp(previous.position, pose.position, t),
                            Quaternion.Slerp(previous.rotation, pose.rotation, t));
                        if (!CheckPartPose(intermediate, previous)) return null;
                    }
                    previousGrip = sample;
                    previousClearance = clearance;
                    return pose;
                }
                if (!placement.SelectItem(item) || placement.SelectedItem != item)
                { Fail("The native placement tool rejected this stock item."); yield break; }
                holding = true;
                if (!placement.TryPlaceAt(slot, HeldPose))
                { Fail("The native placement tool rejected the workstation reservation."); yield break; }
                Stage = CableStage.GripVerified;
                Debug.Log($"[Spark Shelf] Original fingers acquired {item.ItemId}, gap {gap:F4} m, aperture {aperture:F4} m.", item);
                bool InTransit() => Valid() && item.IsMoving && slot.Occupant == item && telescopicBridge.IsContactActive;
                arm.SetHeldPartBody(body);
                arm.SetHeldPartRotation(wristGrab);
                Stage = CableStage.Lift;
                float liftBy = Time.realtimeSinceStartup + telescopicBridge.ContactWaitSeconds;
                while (InTransit() && !telescopicBridge.VerifyGripNear(pickupClear, out _) &&
                    Time.realtimeSinceStartup < liftBy && AdvanceStockGrip(pickupClear)) yield return null;
                if (!InTransit() || !telescopicBridge.VerifyGripNear(pickupClear, out _))
                { Fail("The original hand could not lift the part from stock. " + arm.LastError); yield break; }

                Stage = CableStage.Carrying;
                Vector3 destination = slot.Anchor.position + seatOffset;
                if (Vector3.ProjectOnPlane(destination - transform.position, up).sqrMagnitude > 1.2f * 1.2f ||
                    !telescopicBridge.CanDrawTo(slot.Anchor, seatOffset + lift))
                {
                    var filter = new NavMeshQueryFilter { agentTypeID = navigation.agentTypeID, areaMask = navigation.areaMask };
                    Vector3 shoulderOffset = Quaternion.Inverse(transform.rotation) * (shoulderR.position - transform.position);
                    bool DeliveryReach(Vector3 feet)
                    {
                        if (Vector3.ProjectOnPlane(destination - feet, up).sqrMagnitude > 1.6f * 1.6f) return false;
                        Vector3 shoulder = feet + GroundFacing(slot.Anchor.position, feet) * shoulderOffset;
                        return arm.CanReachCinematicFrom(shoulder, slot.Anchor, seatOffset + lift) &&
                            arm.CanReachCinematicFrom(shoulder, slot.Anchor, seatOffset);
                    }
                    if (!TryFindPointerStance(slot.Anchor.position, navigation.nextPosition, filter, out var delivery,
                        DeliveryReach, WalkingCarrySideClearance))
                    { Fail("No grounded workstation delivery stance. " + arm.LastError); yield break; }
                    Vector3 shoulder = shoulderR.position;
                    Vector3 tuck = KeepCarryAboveTable(shoulder + Vector3.ClampMagnitude(pickupClear - shoulder, CarryReach) + up * .12f);
                    float tuckBy = Time.realtimeSinceStartup + telescopicBridge.ContactWaitSeconds;
                    while (InTransit() && !telescopicBridge.VerifyGripNear(tuck, out _) &&
                        Time.realtimeSinceStartup < tuckBy && AdvanceStockGrip(tuck)) yield return null;
                    if (!InTransit() || !telescopicBridge.VerifyGripNear(tuck, out _))
                    { if (failure == null) Fail("The original hand could not settle the resistor into its walking pose. " + arm.LastError); yield break; }
                    IEnumerator travel = FollowGroundRoute(delivery, InTransit, reason =>
                        Fail($"The walking carry stopped at {reason}. {arm.LastError}"), body);
                    try
                    {
                        while (travel.MoveNext())
                        {
                            Vector3 currentShoulder = shoulderR.position;
                            Vector3 toward = Vector3.ProjectOnPlane(pickupPoint - currentShoulder, up).normalized;
                            Vector3 carry = KeepCarryAboveTable(currentShoulder + toward * CarryReach + up * .18f);
                            // The original arm's live sweep retains the grip contact
                            // identity while the held part moves with its fingers.
                            if (!AdvanceStockGrip(carry))
                            {
                                Fail("The original hand lost the walking carry corridor. " + arm.LastError);
                                break;
                            }
                            yield return travel.Current;
                        }
                    }
                    finally { (travel as IDisposable)?.Dispose(); }
                    if (!telescopicBridge.IsContactActive)
                    { Fail("The shelf transfer lost its original-hand custody. " + arm.LastError); yield break; }
                }
                if (!InTransit()) yield break;
                FaceWorkingTerminal(slot.Anchor);
                arm.SetHeldPartRotation(seatWrist);
                yield return telescopicBridge.DrawHeldWireTo(slot.Anchor, InTransit, seatOffset + lift, .85f);
                if (!telescopicBridge.LastContactSucceeded || !InTransit())
                { Fail("The original hand could not align the part above the workstation. " + telescopicBridge.LastError); yield break; }
                Stage = CableStage.Inserting;
                bool Seating() => Valid() && (InTransit() || slot.InstalledItem == item);
                yield return telescopicBridge.DrawHeldWireTo(slot.Anchor, Seating, seatOffset, .42f);
                float placementBy = Time.realtimeSinceStartup + 1f;
                while (InTransit() && Time.realtimeSinceStartup < placementBy) yield return null;
                if (!Valid() || slot.InstalledItem != item || item.CurrentSlot != slot)
                {
                    if (failure == null) Fail("The native shelf did not confirm the fitted part. " + telescopicBridge.LastError);
                    yield break;
                }
                holding = false;
                arm.SetHeldPartBody(null);
                Stage = CableStage.Attached;
                Debug.Log($"[Spark Shelf] {item.ItemId} seated at {slot.SlotId}, measured table clearance {previousClearance:F4} m.", item);
                yield return telescopicBridge.DrawHeldWireTo(slot.Anchor, Valid, seatOffset + lift, .55f);
                if (!telescopicBridge.LastContactSucceeded || !Valid() || !arm.SetPartGrip(0f, diameter))
                { Fail("The part was placed, but original-hand release could not be verified."); yield break; }
                float releaseBy = Time.realtimeSinceStartup + telescopicBridge.GripTransitionSeconds + .7f;
                while (Valid() && !telescopicBridge.NativeGripSettled && Time.realtimeSinceStartup < releaseBy) yield return null;
                if (!Valid() || !telescopicBridge.NativeGripSettled) { Fail("The grip did not release."); yield break; }
                Stage = CableStage.Retracting;
                telescopicBridge.ReleaseArm();
                float restBy = Time.realtimeSinceStartup + telescopicBridge.ContactWaitSeconds;
                while (Valid() && !arm.IsRightArmResting && Time.realtimeSinceStartup < restBy) yield return null;
                succeeded = Valid() && arm.IsRightArmResting && slot.InstalledItem == item;
                if (succeeded) Stage = CableStage.Complete;
                else Fail("The installed part remains in the workstation. Original-hand retraction was interrupted. " + arm.LastError);
            }
            finally
            {
                holding = false;
                if (placement && placement.SelectedItem == item) placement.CancelSelection();
                CancelPerformance();
            }
        }

        internal IEnumerator OperateDevice(SwitchLeverController lever, SparkWorkbenchNavigation workbench,
            Transform layout, Func<bool> stillValid, Action dispatch)
        {
            if (stageActive) { Fail("Spark is already performing a physical action."); yield break; }
            failure = null;
            succeeded = false;
            if (!lever || !lever.TryGetPressPoint(out var localPoint) || !stillValid())
            { Fail("The switch has no usable physical press surface."); yield break; }
            var control = lever.LeverTransform;
            var arm = GetComponent<SparkTelescopicArms>();
            if (arm) arm.BindRetractionTable(workbench);
            surfaceNavigation = workbench;
            if (!arm || !BindRig() || !PrepareNavigation(workbench, layout))
            {
                if (!arm) Fail("The original index finger rig is unavailable.");
                CancelPerformance();
                yield break;
            }
            stageActive = true;
            try
            {
                if (!BeginAdaptiveMotion("Lever:" + lever.name, control, stillValid)) yield break;
                bool Valid() => stillValid() && control && control.gameObject.activeInHierarchy && !character.WarningActive;
                Vector3 hover = Vector3.up * .08f;
                Vector3 target = control.TransformPoint(localPoint);
                if (flight && flight.IsFlying)
                {
                    if (!workbench || !workbench.TryEnsureSurface(character, layout, out var landingFilter, out _))
                    { Fail("Spark cannot find a workbench landing before pressing the switch."); yield break; }
                    Vector3 airborne = transform.position;
                    for (int i = -2; i < 8 && flight.IsFlying && Valid(); i++)
                    {
                        float angle = i * Mathf.PI / 4f;
                        Vector3 candidate = i == -2 ? flight.LastGroundPosition : i == -1 ? airborne :
                            airborne + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 1.4f;
                        if (workbench.TryGetLanding(candidate, landingFilter, out var landing))
                            yield return flight.LandForWalking(landing, target, Valid);
                    }
                    if (!Valid()) yield break;
                    if (flight.IsFlying || !HasNavMesh)
                    { Fail("Spark could not land before pressing the switch. " + flight.LastError); yield break; }
                    ConfigureWalkingAgent();
                }
                if (!HasNavMesh)
                { Fail("A grounded walking surface is required for the switch press."); yield break; }

                Vector3 shoulderOffset = Quaternion.Inverse(transform.rotation) * (shoulderR.position - transform.position);
                bool CanPressAt(Vector3 feet)
                {
                    Vector3 shoulder = feet + GroundFacing(target, feet) * shoulderOffset;
                    return arm.CanPressFrom(shoulder, control, localPoint, hover) &&
                        arm.CanPressFrom(shoulder, control, localPoint, Vector3.zero);
                }
                bool CanPressNearby(Vector3 feet) => Vector3.ProjectOnPlane(target - feet, Vector3.up).sqrMagnitude <=
                    1.25f * 1.25f && CanPressAt(feet);
                if (!CanPressNearby(transform.position))
                {
                    var filter = new NavMeshQueryFilter { agentTypeID = navigation.agentTypeID, areaMask = navigation.areaMask };
                    if (TryFindPointerStance(target, navigation.nextPosition, filter, out var stance, CanPressNearby) ||
                        TryFindPointerStance(target, navigation.nextPosition, filter, out stance, CanPressAt))
                    {
                        yield return FollowGroundRoute(stance, Valid);
                        if (failure != null || !Valid()) yield break;
                    }
                    else if (!CanPressAt(transform.position))
                    { Fail("No clear grounded original-hand approach to the switch. " + arm.LastError); yield break; }
                }
                character.StopNavigation();
                // Let the agent finish applying its last ground step before
                // recording the planted position for the press.
                yield return null;
                yield return null;
                if (!Valid() || !HasNavMesh)
                { Fail("Switch authorization or ground contact was lost before the press."); yield break; }
                Vector3 standingPosition = transform.position;
                Quaternion startRotation = transform.rotation;
                Quaternion pressRotation = GroundFacing(target, standingPosition);
                bool Standing() => Valid() && HasNavMesh && !navigation.hasPath && (!flight || !flight.IsFlying) &&
                    (transform.position - standingPosition).sqrMagnitude < .0004f;
                float turnStart = Time.unscaledTime;
                while (Time.unscaledTime - turnStart < .25f && Standing())
                {
                    transform.rotation = Quaternion.Slerp(startRotation, pressRotation,
                        Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - turnStart) / .25f));
                    yield return null;
                }
                if (!Standing())
                {
                    Fail($"Spark could not hold a standing pose (authorized {Valid()}, on navigation surface {HasNavMesh}, " +
                        $"airborne {flight && flight.IsFlying}, foot displacement {Vector3.Distance(transform.position, standingPosition):F3} m).");
                    yield break;
                }
                transform.rotation = pressRotation;
                character.FocusOn(control);
                character.PlayGesture(SparkGesture.Press, 10f);

                bool Reached(Vector3 offset) => arm.RightContactConfirmed &&
                    arm.TryGetGripPosition(SparkTelescopicArms.ManipulatorSide.Right, out var tip) &&
                    Vector3.Distance(tip, control.TransformPoint(localPoint) + offset) <= Mathf.Min(.005f, arm.ContactTolerance);
                if (!arm.MoveIndexToControl(control, localPoint, hover, 1.6f))
                { Fail("Spark cannot reach the switch with its index finger. " + arm.LastError); yield break; }
                pressingArm = arm;
                IEnumerator Approach(Vector3 offset)
                {
                    float deadline = Time.unscaledTime + arm.ReachTimeoutSeconds;
                    while (Standing() && arm.IsActive && !Reached(offset) && Time.unscaledTime < deadline)
                        yield return null;
                    if (!Standing() || !Reached(offset))
                        Fail("Standing switch contact was interrupted. " + arm.LastError);
                }
                yield return Approach(hover);
                if (failure != null || !Standing()) yield break;
                const float pressStrokeSpeed = .48f;
                if (!arm.MoveIndexToControl(control, localPoint, Vector3.zero, pressStrokeSpeed))
                { Fail("The switch face is obstructed. " + arm.LastError); yield break; }
                yield return Approach(Vector3.zero);
                if (failure != null || !Standing()) yield break;
                if (!arm.MoveIndexToControl(control, localPoint, Vector3.zero, 3.25f))
                { Fail("Spark lost access to the switch before pressing it."); yield break; }
                dispatch();
                float releaseAt = Time.unscaledTime + gripPauseSeconds;
                float settleBy = releaseAt + .65f;
                while (Standing() && arm.IsActive && Time.unscaledTime < settleBy &&
                    (Time.unscaledTime < releaseAt || lever.IsLeverMoving || !Reached(Vector3.zero)))
                    yield return null;
                if (!Standing() || !arm.MoveIndexToControl(control, localPoint, hover, pressStrokeSpeed)) yield break;
                yield return Approach(hover);
                arm.RetractRight();
                float restBy = Time.unscaledTime + arm.ReachTimeoutSeconds;
                while (Standing() && !arm.IsRightArmResting && Time.unscaledTime < restBy)
                    yield return null;
                if (Standing() && arm.IsRightArmResting)
                    pressingArm = null;
            }
            finally { CancelPerformance(); }
        }

        internal IEnumerator Extract(SparkTerminal anchor, SparkTerminal plug, SparkAINativeSignalWirePort port,
            SparkWorkbenchNavigation workbench, Transform layout, Func<bool> valid, Func<bool> cancelled)
        {
            if (stageActive) yield break;
            failure = null;
            succeeded = false;
            if (!telescopicBridge || !telescopicBridge.IsConfigured || !telescopicBridge.IsRightArmResting || !valid())
            { Fail("The original hand is unavailable or the bench is not safe for extraction."); yield break; }
            if (!port.TryReserveWithdrawal(anchor, plug, out var reason)) { Fail(reason); yield break; }

            extractionPort = port;
            stageActive = true;
            surfaceNavigation = workbench;
            nativeArms.BindRetractionTable(workbench);
            if (executive.ActiveLevelManager.ActiveLevel.LevelNumber == 21 && workbench && workbench.TryGetTabletop(out _))
            {
                workstationWithdrawalArm = nativeArms;
                priorWorkstationWithdrawal = nativeArms.PlanBoardWithdrawal;
                nativeArms.PlanBoardWithdrawal = true;
            }
            bool detached = false;
            bool BenchSafe() => valid() && port.OwnsWithdrawal && failure == null;
            bool Continue() => BenchSafe() && (detached || !cancelled());
            try
            {
                Stage = CableStage.Prepare;
                yield return null;
                if (!Continue()) yield break;
                if (!telescopicBridge.CanReachWithOriginalHand(plug.transform))
                {
                    if (!PrepareNavigation(workbench, layout)) yield break;
                    yield return ApproachWireTerminal(plug.transform, workbench, layout, false, Continue,
                        allowOriginalHand: true, allowPreferredFlight: false);
                }
                if (!Continue() || !SocketIsClear(plug.transform, layout)) yield break;
                if (!BeginAdaptiveMotion("Extract:" + plug.name, plug.transform, Continue)) yield break;
                character.FocusOn(plug.transform);
                Vector3 outward = Vector3.up;
                float stroke = insertionDistance;
                var contact = plug.GetComponent<SparkNativeConnectorContact>();
                if (contact)
                {
                    if (!contact.TryResolve(out var profile, out var inward))
                    { Fail("The connector frame moved before extraction."); yield break; }
                    outward = -inward;
                    stroke = profile.InsertionStroke;
                }
                float diameter = port.WithdrawalDiameter;
                Stage = CableStage.PreGrip;
                yield return telescopicBridge.ReachTerminal(plug.transform, Continue, prepareGrip: true);
                if (!Continue() || !telescopicBridge.LastContactSucceeded ||
                    !telescopicBridge.VerifyGripNear(plug.transform.position, out _) ||
                    !telescopicBridge.SetGrip(1f, diameter, -outward))
                { if (Continue()) Fail("The original fingers did not acquire the installed connector."); yield break; }
                Stage = CableStage.GripClosure;
                float gripBy = Time.realtimeSinceStartup + telescopicBridge.ContactWaitSeconds;
                while (Continue() && telescopicBridge.IsContactActive && !telescopicBridge.NativeGripSettled &&
                       Time.realtimeSinceStartup < gripBy) yield return null;
                if (!Continue()) yield break;
                if (!telescopicBridge.NativeGripSettled || !telescopicBridge.VerifyGripNear(plug.transform.position, out _) ||
                    !ProjectSpark.FinalCharacter.SparkFinalNativeGate.BeforeWireCommit(this, plug.transform, false, out _) ||
                    !telescopicBridge.CanDrawTo(plug.transform, outward * stroke))
                { Fail("The original grip could not safely start extraction."); yield break; }

                float rest = Mathf.Max(port.WithdrawalLength, Vector3.Distance(anchor.transform.position, plug.transform.position));
                Vector3 towardAnchor = Vector3.ProjectOnPlane(anchor.transform.position - plug.transform.position, outward).normalized;
                Vector3 storage = outward * stroke + towardAnchor * Mathf.Min(.12f, rest * .20f);
                bool WithinSpan(Vector3 offset) => Vector3.Distance(anchor.transform.position, plug.transform.position + offset) <=
                    rest * (1f + maximumCableExtension);
                if (!WithinSpan(outward * stroke) || !WithinSpan(storage) || !telescopicBridge.CanDrawTo(plug.transform, storage))
                { Fail("The connector has no reachable extraction and return pose within this lead's length."); yield break; }

                nativeArms.PlanCurrentRightWithdrawal();
                Stage = CableStage.Extracting;
                if (!Continue()) yield break;
                // Extraction is a deliberate hand motion. Keep the connector
                // cancellable through the physical stroke before changing topology.
                float withdrawalSeconds = Mathf.Max(.60f, insertionSeconds);
                // Once the fingers enter the stroke, finish moving clear of the fixture
                // even if cancellation arrives. Continue still gates the electrical commit.
                yield return telescopicBridge.DrawHeldWireTo(plug.transform, BenchSafe, outward * stroke,
                    stroke / withdrawalSeconds);
                if (!Continue()) yield break;
                if (!telescopicBridge.LastContactSucceeded ||
                    !telescopicBridge.TryGetActiveGrip(out var grip) ||
                    Vector3.Dot(grip - plug.transform.position, outward) < stroke * .8f || !port.CommitWithdrawal())
                { Fail("The native circuit did not confirm extraction after the physical withdrawal stroke."); yield break; }
                detached = true;
                cable.Reset(anchor.transform.position, grip, cableSegments, rest, cableIterations);
                attachedSource = anchor.transform;
                nativeArms.SetRightLeadEnvelope(attachedSource, rest * (1f + maximumCableExtension));
                if (!AdvanceExtractedCable()) yield break;
                Stage = CableStage.Storing;
                yield return telescopicBridge.DrawHeldWireTo(plug.transform, Continue, storage, .25f, () => failure);
                if (!Continue() || !telescopicBridge.LastContactSucceeded)
                { if (Continue()) Fail("The extracted connector could not reach the return pose."); yield break; }
                Stage = CableStage.Release;
                if (!telescopicBridge.SetGrip(0f, diameter))
                { Fail("The hand could not open to release the connector."); yield break; }
                float releaseBy = Time.realtimeSinceStartup + telescopicBridge.ContactWaitSeconds;
                while (Continue() && !telescopicBridge.NativeGripSettled && Time.realtimeSinceStartup < releaseBy)
                    yield return null;
                if (!Continue() || !telescopicBridge.NativeGripSettled) yield break;
                port.EndWithdrawal();
                extractionPort = null;
                attachedSource = null;
                nativeArms.SetRightLeadEnvelope(null, 0f);
                Vector3 clear = storage + Vector3.up * .10f;
                if (telescopicBridge.CanDrawTo(plug.transform, clear))
                {
                    yield return telescopicBridge.DrawHeldWireTo(plug.transform, valid, clear, .35f);
                    if (!telescopicBridge.LastContactSucceeded)
                    { Fail("The released hand could not clear the storage point. " + telescopicBridge.ReachDiagnostic); yield break; }
                }
                succeeded = true;
            }
            finally
            {
                if (nativeArms) nativeArms.SetRightLeadEnvelope(null, 0f);
                if (telescopicBridge) telescopicBridge.ReleaseArm();
                CancelPerformance();
            }
            Stage = CableStage.Retracting;
            float restBy = Time.realtimeSinceStartup + telescopicBridge.ContactWaitSeconds * 2f;
            while (!telescopicBridge.IsRightArmResting && Time.realtimeSinceStartup < restBy) yield return null;
            if (!telescopicBridge.IsRightArmResting)
                Fail("Original-arm retraction after extraction did not settle. " + telescopicBridge.ReachDiagnostic);
            Stage = succeeded && failure == null ? CableStage.Complete : CableStage.Cancelled;
        }

        private bool AdvanceExtractedCable()
        {
            if (!attachedSource || !telescopicBridge.TryGetActiveGrip(out appliedCableGrip) ||
                !cable.Advance(attachedSource.position, appliedCableGrip, Time.unscaledDeltaTime,
                    cableGravity, cableDamping, cableBendStiffness, cableCollisionRadius,
                    maximumCableExtension, cableCollisionLayers) ||
                !extractionPort.ShowWithdrawnCable(cable, attachedSource.position, maximumCableExtension))
                return Fail("The extracted connector's native lead lost its grip or exceeded its physical length.");
            return true;
        }

        public IEnumerator Perform(SparkTerminal a, SparkTerminal b,
            SparkAINativeWirePort port, SparkWorkbenchNavigation workbench, Func<bool> stillValid, Func<bool> canHover)
        {
            failure = null;
            succeeded = false;
            if (!telescopicBridge) telescopicBridge = GetComponent<SparkTelescopicNativeWireBridge>();
            if (stageActive) { Fail("A physical performance is already in progress."); yield break; }
            if (!a || !b || !port || stillValid == null || !stillValid())
            { Fail("Invalid native-wire task or changed game context."); yield break; }
            Transform layout = executive.ActiveLevelManager.LayoutLoader.ActiveLayout.transform;
            surfaceNavigation = workbench;
            if (nativeArms) nativeArms.BindRetractionTable(workbench);
            if (!BindRig()) { CancelPerformance(); yield break; }

            // Scope the extra recovery policy to the failing authored workstation.
            // Level 20, Level 25 and existing board-route policies stay unchanged.
            var level = executive.ActiveLevelManager.ActiveLevel;
            if (level && level.LevelNumber == 21 && port is SparkAINativeSignalWirePort signal && !signal.HasBoardRoute)
            {
                if (!nativeArms || !workbench || !workbench.TryGetTabletop(out _))
                { Fail("Level 21: original arm and live tabletop are required for withdrawal planning."); yield break; }
                workstationWithdrawalArm = nativeArms;
                workstationGroundAudit = string.Empty;
                priorWorkstationWithdrawal = nativeArms.PlanBoardWithdrawal;
                nativeArms.BindRetractionTable(workbench);
                nativeArms.PlanBoardWithdrawal = true;
                Debug.Log("[Spark V30.4.2] Level 21 paired original-arm withdrawal and rest-pose preflight enabled.", this);
            }
            stageActive = true;
            try
            {
                if (telescopicBridge && !telescopicBridge.IsRightArmResting)
                {
                    float restBy = Time.realtimeSinceStartup + telescopicBridge.ContactWaitSeconds;
                    while (!telescopicBridge.IsRightArmResting && stillValid() && Time.realtimeSinceStartup < restBy)
                        yield return null;
                    if (!stillValid()) yield break;
                    if (!telescopicBridge.IsRightArmResting)
                    { Fail("The original arm is still retracting from the previous action. " + telescopicBridge.ReachDiagnostic); yield break; }
                }

                if (!BeginAdaptiveMotion("Wire:" + a.name + ">" + b.name, b.transform, stillValid)) yield break;

                // Both endpoints must be clear before committing the same
                // original hand to a stationary telescopic cable. A reachable
                // pair while airborne still needs the normal landing search.
                bool directTelescopicWire = port is SparkAINativeSignalWirePort &&
                    (!flight || !flight.IsFlying) &&
                    telescopicBridge && telescopicBridge.IsConfigured &&
                    BoardRestFits(transform.position, transform.rotation) &&
                    telescopicBridge.CanReachWithOriginalHand(a.transform) &&
                    telescopicBridge.CanDrawTo(b.transform);
                if (!directTelescopicWire && !PrepareNavigation(workbench, layout)) yield break;
                if (directTelescopicWire && port is SparkAINativeSignalWirePort extendedPort)
                {
                    narration?.BeginWire();
                    yield return PerformTelescopicNativeCable(a, b, extendedPort, layout, stillValid, canHover);
                    yield break;
                }
                if (port is SparkAINativeSignalWirePort nativePort)
                {
                    narration?.BeginWire();
                    yield return PerformNativeCable(a, b, nativePort, layout, stillValid, canHover);
                    yield break;
                }
                bool extendSource = telescopicBridge && telescopicBridge.CanExtendTo(a.transform);
                if (!extendSource)
                {
                    yield return WalkNear(a.transform, workbench, layout, stillValid);
                    if (failure != null) yield break;
                }

                Narrate("First I check the source terminal " + a.name + ", then grip the cable connector.");
                if (extendSource)
                {
                    trackingHands = false;
                    yield return telescopicBridge.ReachTerminal(a.transform, stillValid);
                    if (!telescopicBridge.LastContactSucceeded)
                    { Fail("Original hand could not reach source: " + telescopicBridge.LastError); yield break; }
                }
                else
                {
                    yield return Reach(a.transform, stillValid);
                    if (failure != null || !stillValid()) yield break;
                }

                if (!port.Begin(a, b, out string error))
                { Fail("The player wire tool refused cable pickup: " + error); yield break; }
                if (!port.AttachSource(a, out error))
                { Fail("The player wire tool refused the first plug: " + error); yield break; }
                Narrate("The first cable end is attached to " + a.name + ". I'll carry its loose end to " + b.name + ".");
                usingCable = true;
                livePort = port;
                appliedCableGrip = handRigs[0].GripPoint;
                if (extendSource && telescopicBridge &&
                    telescopicBridge.TryGetActiveGrip(out Vector3 extendedSourceGrip))
                    appliedCableGrip = extendedSourceGrip;
                if (!port.MoveLooseEnd(appliedCableGrip, out error))
                { Fail("The player wire tool refused the hand grip position: " + error); yield break; }
                if (telescopicBridge) telescopicBridge.ReleaseArm();
                yield return new WaitForSecondsRealtime(gripPauseSeconds);

                bool extendDestination = telescopicBridge && telescopicBridge.CanExtendTo(b.transform);
                if (!extendDestination)
                {
                    yield return WalkNear(b.transform, workbench, layout, stillValid);
                    if (failure != null) yield break;
                }
                Narrate("I'm aligning the loose cable end with " + b.name + ". Watch the connection point.");
                if (extendDestination)
                {
                    trackingHands = false;
                    yield return telescopicBridge.ReachTerminal(b.transform, stillValid);
                    if (!telescopicBridge.LastContactSucceeded)
                    { Fail("Original hand could not reach destination: " + telescopicBridge.LastError); yield break; }
                }
                else
                {
                    yield return Reach(b.transform, stillValid);
                    if (failure != null || !stillValid()) yield break;
                }
                Vector3 destinationGrip = handRigs[0].GripPoint;
                if (extendDestination && telescopicBridge &&
                    telescopicBridge.TryGetActiveGrip(out Vector3 extendedDestinationGrip))
                    destinationGrip = extendedDestinationGrip;
                if (!port.MoveLooseEnd(destinationGrip, out error))
                { Fail("The player wire tool refused final positioning: " + error); yield break; }
                usingCable = false;
                livePort = null;
                if (!port.AttachDestination(b, out error))
                { Fail("The player Wire Tool refused the second plug: " + error); yield break; }
                Narrate("Both physical ends are attached. Checking the electrical topology; this alone does not prove current is flowing.");
                yield return new WaitForSecondsRealtime(releasePauseSeconds);
                trackingHands = false;
                surfaceNavigation = null;
                if (flight && flight.IsFlying) yield return flight.RiseToSafeHover(canHover);
                succeeded = true; // SparkNativeWireDirector independently checks CircuitSystem.HasConnectionBetween.
            }
            finally
            {
                if (telescopicBridge) telescopicBridge.ReleaseArm();
                EndWorkstationWithdrawal();
                CompleteAdaptiveMotion();
                reaching = false;
                usingCable = false;
                trackingCarryPose = false;
                usingPlayerPointer = false;
                physicalPort = null;
                attachedSource = null;
                if (!succeeded) Stage = CableStage.Cancelled;
                livePort = null;
                trackingHands = false;
                if (character) { character.StopNavigation(); character.ClearGesture(); }
                RestoreAgent();
                stageActive = false;
            }
        }

        private bool planBoardPickup;
        private bool planWideBoardPickup;
        private bool planShortBoardLead;

        private SparkTelescopicArms workstationWithdrawalArm;
        private bool priorWorkstationWithdrawal;
        private SparkTelescopicArms WithdrawalRecoveryArm => boardTravelArm ? boardTravelArm : workstationWithdrawalArm;

        private void EndWorkstationWithdrawal()
        {
            if (workstationWithdrawalArm)
                workstationWithdrawalArm.PlanBoardWithdrawal = priorWorkstationWithdrawal;
            workstationWithdrawalArm = null;
            priorWorkstationWithdrawal = false;
        }

        private bool BoardRestFits(Vector3 stance, Quaternion facing)
        {
            var arm = WithdrawalRecoveryArm;
            return !arm || !arm.PlanBoardWithdrawal || arm.CanRestRightAt(stance, facing);
        }

        private bool TryFindShortLeadStance(Transform source, Transform destination, float restLength, out Vector3 stance,
            Func<Vector3, bool> accept)
        {
            stance = default;
            if (!HasNavMesh || !telescopicBridge) return false;
            var filter = new NavMeshQueryFilter { agentTypeID = navigation.agentTypeID, areaMask = navigation.areaMask };
            Vector3 localShoulder = Quaternion.Inverse(transform.rotation) * (shoulderR.position - transform.position);
            Vector3 center = (source.position + destination.position) * .5f;
            return TryFindPointerStance(center, navigation.nextPosition, filter, out stance, candidate =>
            {
                if (!accept(candidate)) return false;
                Vector3 shoulder = candidate + GroundFacing(source.position, candidate) * localShoulder;
                return BoardRestFits(candidate, GroundFacing(source.position, candidate)) &&
                    Vector3.Distance(source.position, shoulder) <= restLength + CarryReach &&
                    telescopicBridge.CanReachFrom(shoulder, source) && telescopicBridge.CanReachFrom(shoulder, destination);
            }, lateralPadding: planWideBoardPickup ? WalkingCarrySideClearance : .025f);
        }

        internal IEnumerator RouteBoardCopper(ISparkBoardCopperRoute board, string routeId,
            SparkAINativeSignalWirePort port, SparkWorkbenchNavigation workbench, Func<bool> authorized)
        {
            if (stageActive) yield break;
            failure = null;
            succeeded = false;
            if (board == null || !port || authorized == null || !authorized())
            { Fail("The current context has no authorized physical board action."); yield break; }
            if (!board.TryPreparePhysicalRoute(routeId, out var a, out var b, out string error))
            { Fail(error); yield break; }
            if (!port.ReserveBoardRoute(board, routeId, a, b))
            { Fail("The native board and player Wire Tool refused physical route custody."); yield break; }
            boardTravelArm = GetComponent<SparkTelescopicArms>();
            var motion = board as ISparkBoardMotionPlanning;
            planBoardPickup = motion?.PlanPickupDetour(routeId) == true;
            planWideBoardPickup = motion?.PlanWidePickupTurns(routeId) == true;
            planShortBoardLead = motion?.PlanShortLeadStance(routeId) == true;
            if (boardTravelArm)
            {
                boardTravelArm.FasterBoardTravel = true;
                boardTravelArm.PlanBoardWithdrawal = motion?.PlanWithdrawal(routeId) == true;
            }
            try
            {
                yield return Perform(a, b, port, workbench,
                    () => authorized() && port.BoardRouteStillValid(false),
                    () => authorized() && port.BoardRouteStillValid(true));
            }
            finally
            {
                if (port.IsWiring) port.Abort();
                port.ReleaseBoardRoute();
                EndBoardTravel();
            }
        }

        private void EndBoardTravel()
        {
            if (boardTravelArm)
            {
                boardTravelArm.FasterBoardTravel = false;
                boardTravelArm.PlanBoardWithdrawal = false;
            }
            planBoardPickup = false;
            planWideBoardPickup = false;
            planShortBoardLead = false;
            boardTravelArm = null;
        }

        private Vector3 CarryGripPoint()
        {
            Vector3 shoulder = shoulderR.position;
            return shoulder + Vector3.ClampMagnitude(attachedSource.position - shoulder, CarryReach);
        }

        private bool TryMeasureCarryRoute(Vector3 source, Vector3 stance, out float requiredLength)
        {
            requiredLength = 0f;
            if (!HasNavMesh) return false;
            var filter = new NavMeshQueryFilter { agentTypeID = navigation.agentTypeID, areaMask = navigation.areaMask };
            var path = carryPath ??= new NavMeshPath();
            if (!NavMesh.CalculatePath(navigation.nextPosition, stance, filter, path) ||
                path.status != NavMeshPathStatus.PathComplete)
                return false;
            int count = path.GetCornersNonAlloc(groundRouteCorners);
            if (count == 0 || count == groundRouteCorners.Length ||
                surfaceNavigation && flight && !flight.IsGroundRouteClear(groundRouteCorners, count)) return false;
            Vector3 shoulderOffset = shoulderR.position - transform.position;
            Vector3 vertical = Vector3.Project(shoulderOffset, Vector3.up);
            float turnMargin = (shoulderOffset - vertical).magnitude;
            for (int i = 0; i < count; i++)
                requiredLength = Mathf.Max(requiredLength, Vector3.Distance(source, groundRouteCorners[i] + vertical) + turnMargin - CarryReach);
            // The hand settles toward its carry target while Spark starts and stops.
            requiredLength += .12f;
            return true;
        }

        private void Update()
        {
            if (trackingCarryPose && failure == null &&
                (!attachedSource || !telescopicBridge || !telescopicBridge.SetCarryTarget(CarryGripPoint())))
                Fail(flight && flight.IsFlying ? "The original hand lost its grip during the flight carry." :
                    "The original hand lost its grip during the walking carry.");
        }

        private void LateUpdate()
        {
            if (extractionPort && attachedSource && failure == null) AdvanceExtractedCable();
            else if (extractionPort && Stage == CableStage.Extracting && failure == null &&
                (!telescopicBridge.TryGetActiveGrip(out var grip) || !extractionPort.PreviewWithdrawal(grip, maximumCableExtension)))
                Fail("The captured connector could not follow the original hand within the cable length.");
            if (usingPlayerPointer && physicalPort && failure == null)
            {
                float progress = Mathf.Clamp01((Time.realtimeSinceStartup - pointerStarted) / .85f);
                if (!physicalPort.MovePlayerPointer(Vector3.Lerp(pointerStart, pointerEnd, progress * .94f)))
                    Fail("The player Wire Tool could not project the external drag onto its camera.");
            }
            if (usingCable && physicalPort && telescopicBridge && telescopicBridge.IsContactActive)
            {
                float permittedStep = trackingCarryPose ? WireWalkingSpeed * Time.unscaledDeltaTime + .08f : .08f;
                Vector3 displacement = transform.position - previewRootPosition;
                if ((!flight || !flight.IsMoving) &&
                    displacement.sqrMagnitude > permittedStep * permittedStep)
                {
                    Fail($"Spark's position changed outside the validated cable motion during {Stage} " +
                        $"({displacement.magnitude:F3} m moved, {permittedStep:F3} m permitted).");
                    return;
                }
                previewRootPosition = transform.position;
                // The original telescopic hand alone owns the wrist. Do not
                // run the fixed-length IK on top of the extended skeleton.
                if (!telescopicBridge.TryGetActiveGrip(out Vector3 originalGrip))
                { Fail("Original native-wire grip is unavailable"); return; }
                appliedCableGrip = originalGrip;
                if (!attachedSource || !cable.Advance(attachedSource.position, appliedCableGrip,
                    Time.unscaledDeltaTime, cableGravity, cableDamping, cableBendStiffness,
                    cableCollisionRadius, maximumCableExtension, cableCollisionLayers))
                    Fail($"Extended hand cannot draw cable without overstretching during {Stage}: " +
                        $"span {(attachedSource ? Vector3.Distance(attachedSource.position, appliedCableGrip) : 0f):F3}, " +
                        $"rest length {cable.Length:F3}, limit {cable.Length * (1f + maximumCableExtension):F3}, " +
                        $"extension fraction {cable.Extension:F3}.");
                else if (!physicalPort.ShowCableShape(cable, maximumCableExtension))
                    Fail(physicalPort.LastError);
                return;
            }
            if (!trackingHands || !HasRig) return;
            if (usingCable && !reaching && character)
                character.PlayGesture(SparkGesture.Grasp, .25f);
            ikWeight = Mathf.MoveTowards(ikWeight, 1f, Time.unscaledDeltaTime * ikBlendSpeed);
            bool groundMoving = navigation && navigation.enabled && navigation.isOnNavMesh &&
                navigation.hasPath && navigation.velocity.sqrMagnitude > 0.0005f;
            if (usingCable && !reaching && (groundMoving || (flight && flight.IsMoving)))
            {
                Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
                if (forward.sqrMagnitude < .04f) forward = Vector3.ProjectOnPlane(transform.up, Vector3.up);
                gripTarget = shoulderR.position + forward.normalized * Mathf.Max(.08f, ArmLength() * .55f)
                    + Vector3.up * .055f;
            }
            foreach (var rig in handRigs)
            {
                if (!rig.IsReady) continue;
                Vector3 direction = (gripTarget - rig.Shoulder.position).normalized;
                float gripOffset = Vector3.Distance(rig.Wrist.position, rig.GripPoint);
                SolveArm(rig.Shoulder, rig.Elbow, rig.Wrist, gripTarget - direction * gripOffset, ikWeight);
                Vector3 wristToGrip = rig.GripPoint - rig.Wrist.position;
                if (wristToGrip.sqrMagnitude > .00001f && direction.sqrMagnitude > .01f)
                {
                    Quaternion rotation = Quaternion.FromToRotation(wristToGrip, direction) * rig.Wrist.rotation;
                    rig.Wrist.rotation = Quaternion.Slerp(rig.Wrist.rotation, rotation, ikWeight);
                }
                if (useLeftHandForSupport)
                {
                    Vector3 leftTarget = gripTarget - transform.right * .11f + transform.up * .035f;
                    SolveArm(rig.LeftShoulder, rig.LeftElbow, rig.LeftWrist, leftTarget, ikWeight * .70f);
                }
            }
            if (usingCable && physicalPort && attachedSource && failure == null)
            {
                appliedCableGrip = handRigs[0].GripPoint;
                if (!cable.Advance(attachedSource.position, appliedCableGrip, Time.unscaledDeltaTime,
                    cableGravity, cableDamping, cableBendStiffness, cableCollisionRadius,
                    maximumCableExtension, cableCollisionLayers))
                    Fail("The selected lead cannot reach this carry position without overstretching.");
                else if (!physicalPort.ShowCableShape(cable, maximumCableExtension))
                    Fail(physicalPort.LastError);
            }
            else if (usingCable && livePort)
            {
                appliedCableGrip = handRigs[0].GripPoint;
                if (telescopicBridge && telescopicBridge.TryGetActiveGrip(out Vector3 activeOriginalGrip))
                    appliedCableGrip = activeOriginalGrip;
                if (!livePort.MoveLooseEnd(appliedCableGrip, out string error))
                {
                    usingCable = false;
                    failure = "Real cable movement was rejected: " + error;
                }
            }
        }

        private static void SolveArm(Transform shoulder, Transform elbow, Transform wrist,
            Vector3 target, float weight)
        {
            if (!shoulder || !elbow || !wrist || weight <= 0) return;
            Vector3 root = shoulder.position;
            Vector3 toTarget = target - root;
            float d = toTarget.magnitude;
            float upper = Vector3.Distance(root, elbow.position);
            float lower = Vector3.Distance(elbow.position, wrist.position);
            if (d < 0.001f || upper < 0.001f || lower < 0.001f) return;
            Vector3 direction = toTarget / d;
            float reach = Mathf.Clamp(d, Mathf.Abs(upper - lower) + .002f, upper + lower - .002f);
            float along = (upper * upper - lower * lower + reach * reach) / (2 * reach);
            Vector3 pole = Vector3.ProjectOnPlane(elbow.position - root, direction).normalized;
            if (pole.sqrMagnitude < 0.01f) pole = Vector3.ProjectOnPlane(-shoulder.up, direction).normalized;
            if (pole.sqrMagnitude < 0.01f) return;
            Vector3 elbowGoal = root + direction * along +
                pole * Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
            Quaternion upperGoal = Quaternion.FromToRotation(elbow.position - root, elbowGoal - root) * shoulder.rotation;
            shoulder.rotation = Quaternion.Slerp(shoulder.rotation, upperGoal, weight);
            Vector3 wristGoal = root + direction * reach;
            Quaternion lowerGoal = Quaternion.FromToRotation(wrist.position - elbow.position, wristGoal - elbow.position) * elbow.rotation;
            elbow.rotation = Quaternion.Slerp(elbow.rotation, lowerGoal, weight);
        }
    }
}
