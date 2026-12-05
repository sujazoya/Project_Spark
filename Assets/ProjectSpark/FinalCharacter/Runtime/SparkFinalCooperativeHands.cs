using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ProjectSpark.AdaptiveBody;
using ProjectSpark.Gameplay;
using ProjectSpark.SparkV5.Pro;
using UnityEngine;
using Side = ProjectSpark.SparkV5.Pro.SparkTelescopicArms.ManipulatorSide;

namespace ProjectSpark.FinalCharacter
{
    /// <summary>Coordinates both existing native arms while one gameplay object retains its movement owner.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(SparkFinalRig))]
    public sealed class SparkFinalCooperativeHands : MonoBehaviour
    {
        public bool IsRunning { get; private set; }
        public bool BothHolding { get; private set; }
        public bool RightStabilizing { get; private set; }
        public string Status { get; private set; } = "Idle";
        private bool cancelled;
        private readonly Collider[] overlaps = new Collider[24];
        private readonly RaycastHit[] hits = new RaycastHit[24];

        public void Cancel()
        {
            if (IsRunning) cancelled = true;
        }

        public async Task Transfer(SparkSmartMove item, BoxCollider leftGrip, BoxCollider rightGrip, Collider support,
            Pose destination, Func<CancellationToken, Task> whileRightSupports = null)
        {
            var rig = GetComponent<SparkFinalRig>();
            var executive = GetComponent<SparkProExecutive>();
            var hub = GetComponent<SparkEngineeringControlHub>();
            var adaptive = GetComponent<SparkAdaptiveBodyOrchestrator>();
            var wire = GetComponent<SparkNativeWireDirector>();
            var device = GetComponent<SparkEngineeringDeviceOperator>();
            var flight = GetComponent<SparkV5FlightController>();
            var arms = rig.nativeArms;
            var manager = executive ? executive.ActiveLevelManager : null;
            var layout = manager && manager.LayoutLoader ? manager.LayoutLoader.ActiveLayout : null;
            if (IsRunning || !layout || !manager.ActiveLevel || manager.ActiveLevel.LevelNumber == 20 || !Safe() ||
                !arms || !arms.HasNativeCollisionConfiguration || !arms.AreOriginalArmsResting ||
                !item || !item.isActiveAndEnabled || item.gameObject.scene != layout.gameObject.scene ||
                !item.TryGetComponent(out Rigidbody body) || !item.TryGetComponent(out BoxCollider bodyShape) ||
                !leftGrip || !leftGrip.enabled || !rightGrip || !rightGrip.enabled || leftGrip == rightGrip ||
                leftGrip.attachedRigidbody != body || rightGrip.attachedRigidbody != body ||
                !support || !support.enabled || support.isTrigger || support.attachedRigidbody == body || support.gameObject.scene != item.gameObject.scene ||
                !float.IsFinite(destination.position.sqrMagnitude) || !float.IsFinite(Quaternion.Dot(destination.rotation, destination.rotation)) ||
                Mathf.Abs(Quaternion.Dot(destination.rotation, destination.rotation) - 1f) > .01f ||
                Vector3.Distance(body.position, destination.position) > arms.MaximumReach ||
                item.GetComponentInChildren<SparkTerminal>(true))
                throw new InvalidOperationException("Cooperative handling requires idle original hands and one free gameplay object with two authored grips and a placement support.");
            if (!item.TryAcquireHandMotion(this)) throw new InvalidOperationException("The object's native movement owner could not take custody.");
            IsRunning = true;
            cancelled = false;
            if (wire) arms.BindRetractionTable(wire.Workbench);
            var left = Grip(leftGrip, Side.Left);
            var right = Grip(rightGrip, Side.Right);
            var start = new Pose(body.position, body.rotation);
            var history = new List<Pose> { start };
            bool leftOwned = false, rightOwned = false, committed = false;
            var previousFocus = rig.character.FocusTarget;
            var focus = item.transform;
            try
            {
                rig.character.FocusOn(focus);
                Status = "Aligning the original hands";
                leftOwned = Approach(left);
                if (!leftOwned) throw Stopped("Left grip approach refused");
                rightOwned = Approach(right);
                if (!rightOwned) throw Stopped("Right grip approach refused");
                await Until(() => At(left, start) && At(right, start));
                Close(left, start.rotation);
                Close(right, start.rotation);
                await Task.Delay(180);
                Check();
                if (!At(left, start) || !At(right, start)) throw Stopped("Both original grip points were not seated");
                BothHolding = true;
                Status = "Lifting, carrying and rotating one object";
                float carryY = Mathf.Max(start.position.y, destination.position.y) + .095f;
                await Travel(new Pose(new Vector3(start.position.x, carryY, start.position.z), start.rotation));
                await Travel(new Pose(new Vector3(destination.position.x, carryY, destination.position.z), destination.rotation));
                await Travel(destination);
                Vector3 bottom = bodyShape.bounds.center - Vector3.up * bodyShape.bounds.extents.y;
                if (!support.Raycast(new Ray(bottom + Vector3.up * .015f, Vector3.down), out var hit, .027f) ||
                    Vector3.Distance(bottom, hit.point) > .012f)
                    throw Stopped("Dedicated native support was not within 12 mm at the placement pose");
                committed = true;
                Status = "Right hand supports the placed object while the left withdraws";
                arms.SetHeldPartBody(null, Side.Left);
                arms.RetractLeft();
                BothHolding = false;
                await Until(() => !arms.OwnsPose(Side.Left) && At(right, destination));
                leftOwned = false;
                RightStabilizing = true;
                if (whileRightSupports != null)
                {
                    using var stopSupportWork = new CancellationTokenSource();
                    var work = whileRightSupports(stopSupportWork.Token);
                    if (work != null)
                    {
                        try
                        {
                            await Until(() => work.IsCompleted || !At(right, destination));
                            if (!At(right, destination)) throw Stopped("Receiving hand lost the support grip during the other operation");
                            await work;
                        }
                        finally { if (!work.IsCompleted) stopSupportWork.Cancel(); }
                    }
                }
                Check();
                if (!At(right, destination)) throw Stopped("Receiving hand lost the placement grip");
                Status = "Placement and hand-to-hand release verified";
            }
            catch
            {
                Status = committed ? "Interrupted at the supported placement" : "Recovering through cleared poses";
                if (!committed && BothHolding && Safe())
                {
                    try
                    {
                        for (int i = history.Count - 1; i >= 0; i--) await Step(history[i], true);
                        Status = "Interrupted and returned to pickup";
                    }
                    catch { Status = "Recovery blocked. The object remains at its last accepted kinematic pose."; }
                }
                throw;
            }
            finally
            {
                BothHolding = RightStabilizing = false;
                if (leftOwned) { arms.SetHeldPartBody(null, Side.Left); arms.RetractLeft(); }
                if (rightOwned) { arms.SetHeldPartBody(null, Side.Right); arms.RetractRight(); }
                if (item) item.ReleaseHandMotion(this);
                if (rig.character && rig.character.FocusTarget == focus) rig.character.FocusOn(previousFocus);
                try { await Until(() => arms.AreOriginalArmsResting, recovery: true, requireContext: false); }
                finally { IsRunning = false; }
            }

            bool Safe() => Application.isPlaying && this && isActiveAndEnabled && executive && !executive.ExamMode &&
                rig.character && !rig.character.WarningActive && manager && manager.LayoutLoader.ActiveLayout == layout &&
                (!adaptive || !adaptive.EmergencyLatched && !adaptive.WaitingForRecovery) &&
                (!hub || !hub.IsExecuting) && (!wire || !wire.IsBusy) && (!device || !device.IsBusy) &&
                (!flight || !flight.IsFlying && !flight.IsMoving);
            void Check(bool recovery = false)
            {
                if (!Safe() || !item || !support) throw Stopped("Native context, tool ownership or safety changed");
                if (cancelled && !recovery) throw new OperationCanceledException("Cooperative transfer cancelled.");
            }

            (Side Side, Vector3 Offset, float Width, Vector3 Aim) Grip(BoxCollider shape, Side side) =>
                (side, Quaternion.Inverse(body.rotation) * (shape.transform.TransformPoint(shape.center) - body.position),
                    Mathf.Clamp(Mathf.Min(shape.bounds.size.x, shape.bounds.size.y, shape.bounds.size.z), .008f, .065f),
                    Quaternion.Inverse(body.rotation) * (shape.transform.position - body.position).normalized);
            Vector3 Point((Side Side, Vector3 Offset, float Width, Vector3 Aim) hand, Pose pose) => pose.position + pose.rotation * hand.Offset;
            bool Approach((Side Side, Vector3 Offset, float Width, Vector3 Aim) hand) =>
                arms.TryReachCinematicGrip(focus, Point(hand, start) - focus.position, hand.Side);
            bool At((Side Side, Vector3 Offset, float Width, Vector3 Aim) hand, Pose pose) =>
                (hand.Side == Side.Left ? arms.LeftContactConfirmed : arms.RightContactConfirmed) &&
                arms.TryGetGripPosition(hand.Side, out var measured) && Vector3.Distance(measured, Point(hand, pose)) <= .012f;
            void Close((Side Side, Vector3 Offset, float Width, Vector3 Aim) hand, Quaternion orientation)
            {
                arms.SetHeldPartBody(bodyShape, hand.Side);
                if (!arms.SetNativeGrip(.85f, hand.Width, orientation * -hand.Aim, hand.Side))
                    throw Stopped("The original pinch controller refused closure");
            }

            async Task Travel(Pose goal)
            {
                var from = new Pose(body.position, body.rotation);
                int segments = Mathf.CeilToInt(Mathf.Max(Vector3.Distance(from.position, goal.position) / .015f,
                    Quaternion.Angle(from.rotation, goal.rotation) / 3f));
                for (int i = 1; i <= segments; i++)
                {
                    float t = (float)i / segments;
                    await Step(new Pose(Vector3.Lerp(from.position, goal.position, t), Quaternion.Slerp(from.rotation, goal.rotation, t)));
                }
            }

            async Task Step(Pose step, bool recovery = false)
            {
                Check(recovery);
                if (!Move(left) || !Move(right)) throw Stopped("A collision-screened native grip path was refused");
                await Until(() => At(left, step) && At(right, step), recovery);
                if (!ClearCooperativeSweep(body, bodyShape, step, out var obstruction) ||
                    !item.MoveWithHand(this, step.position, step.rotation, null, out obstruction))
                    throw Stopped(obstruction ? "The carried shape is blocked by " + obstruction.name : "The swept shape was not admitted");
                await Until(() => Vector3.Distance(body.position, step.position) <= .001f &&
                    Quaternion.Angle(body.rotation, step.rotation) <= .2f, recovery);
                if (!recovery) history.Add(new Pose(body.position, body.rotation));

                bool Move((Side Side, Vector3 Offset, float Width, Vector3 Aim) hand) =>
                    arms.SetNativeGrip(.85f, hand.Width, step.rotation * -hand.Aim, hand.Side) &&
                    arms.MoveCinematicGripToContact(transform, Point(hand, step) - transform.position, .3f, hand.Side);
            }

            async Task Until(Func<bool> reached, bool recovery = false, bool requireContext = true)
            {
                float deadline = Time.realtimeSinceStartup + (requireContext ? 12f : 20f);
                while (!reached())
                {
                    if (requireContext) Check(recovery);
                    if (!Application.isPlaying || Time.realtimeSinceStartup > deadline) throw Stopped("Native pose did not settle");
                    await Task.Yield();
                }
            }
            InvalidOperationException Stopped(string reason) => new InvalidOperationException(reason + ". " + arms.LastError);
        }

        private bool ClearCooperativeSweep(Rigidbody body, BoxCollider shape, Pose pose, out Collider obstruction)
        {
            obstruction = null;
            var scale = shape.transform.lossyScale;
            var offset = Vector3.Scale(shape.center, scale);
            var extent = Vector3.Scale(shape.size * .5f, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            float angle = Quaternion.Angle(body.rotation, pose.rotation);
            // A short turn stays within this conservative envelope of the starting box.
            extent += Vector3.one * (2f * Mathf.Sin(angle * Mathf.Deg2Rad * .5f) * (offset.magnitude + extent.magnitude));
            var orientation = body.rotation;
            Vector3 start = body.position + orientation * offset;
            var delta = pose.position - body.position;
            int count = Physics.OverlapBoxNonAlloc(start, extent, overlaps, orientation, ~0, QueryTriggerInteraction.Ignore);
            if (count == overlaps.Length) return false;
            for (int i = 0; i < count; i++)
                if (Blocks(overlaps[i])) { obstruction = overlaps[i]; return false; }
            float distance = delta.magnitude;
            if (distance <= .0001f) return true;
            count = Physics.BoxCastNonAlloc(start, extent, delta / distance, hits, orientation, distance, ~0, QueryTriggerInteraction.Ignore);
            if (count == hits.Length) return false;
            for (int i = 0; i < count; i++)
                if (Blocks(hits[i].collider)) { obstruction = hits[i].collider; return false; }
            return true;

            bool Blocks(Collider candidate) => candidate && candidate.attachedRigidbody != body && !candidate.transform.IsChildOf(body.transform);
        }
    }
}
