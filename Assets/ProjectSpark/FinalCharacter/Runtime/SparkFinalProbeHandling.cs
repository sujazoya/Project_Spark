using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ProjectSpark.Gameplay;
using ProjectSpark.Measurement;
using ProjectSpark.SparkV5.Pro;
using UnityEngine;
using Side = ProjectSpark.SparkV5.Pro.SparkTelescopicArms.ManipulatorSide;

namespace ProjectSpark.FinalCharacter
{
    [DisallowMultipleComponent]
    internal sealed class SparkFinalProbeHandling : MonoBehaviour
    {
        private const float TravelSpeed = .65f;
        private const float Clearance = .12f;
        private SparkTelescopicArms arms;
        private SparkProCharacter character;
        private bool running;
        private bool cancelled;

        internal void RequestCancel() => cancelled = true;

        internal async Task Measure(SparkMultimeterProbe black, SparkMultimeterProbe red, SparkTerminal negative,
            SparkTerminal positive, Func<SparkMultimeterReading, bool> accepts, Action<string> phase,
            Action custodyAcquired, Action<SparkMultimeterReading> measurementSettled,
            Action<SparkMultimeterReading> rejectionObserved = null)
        {
            arms = GetComponent<SparkTelescopicArms>();
            character = GetComponent<SparkProCharacter>();
            var wire = GetComponent<SparkNativeWireCinematic>();
            var executive = GetComponent<SparkProExecutive>();
            if (running || !executive || executive.ExamMode || !arms || !arms.AreOriginalArmsResting || (wire && wire.IsPerforming) ||
                !black || !red || !negative || !positive || negative == positive ||
                black.OtherProbe != red || red.OtherProbe != black || !black.Meter || black.Meter != red.Meter ||
                black.ProbeColor != SparkMultimeterProbeColor.Black || red.ProbeColor != SparkMultimeterProbeColor.Red)
                throw new InvalidOperationException("Physical probe preflight requires idle original arms, reciprocal probes and two native terminals.");

            var left = new HeldProbe(black, Side.Left, negative);
            var right = new HeldProbe(red, Side.Right, positive);
            Transform previousFocus = character ? character.FocusTarget : null;
            Transform probeFocus = black.Meter.transform;
            running = true;
            cancelled = false;
            try
            {
                phase($"Preflight: black {left.Rest:F3} to {negative.transform.position:F3}; red {right.Rest:F3} to {positive.transform.position:F3}; Spark {transform.position:F3}.");
                await LookAhead(probeFocus);
                await Both(PickUp(left), PickUp(right));
                phase("Both original hands hold the authored probes.");
                custodyAcquired();
                CheckCancel();
                // Move one probe through the shared corridor at a time. The other hand retains its
                // physical grip, then both stay on their respective contacts for the live reading.
                probeFocus = positive.transform;
                await LookAhead(probeFocus);
                var redStroke = await Approach(right, rejectionObserved != null);
                probeFocus = negative.transform;
                await LookAhead(probeFocus);
                await Approach(left);
                if (rejectionObserved != null)
                {
                    await Until(() => black.ConnectedTerminal == negative && !red.ConnectedTerminal &&
                        black.Meter.CurrentReading.State == SparkMultimeterDisplayState.Open &&
                        !black.Meter.CurrentReading.Valid && right.TipGap() > .012f, "rejected short probe stroke");
                    // A stationary short stroke must remain open across several native contact updates.
                    await Task.Delay(220);
                    if (red.ConnectedTerminal || black.ConnectedTerminal != negative || black.Meter.CurrentReading.Valid)
                        throw Failure(right, "short probe stroke did not remain open");
                    phase($"Native probe rejected the short stroke: {right.ContactDiagnostic()}.");
                    rejectionObserved(black.Meter.CurrentReading);
                    probeFocus = positive.transform;
                    await LookAhead(probeFocus);
                    await FinishContact(right, redStroke.Contact, redStroke.Rotation);
                }
                phase($"Contact samples: {right.ContactDiagnostic()}; {left.ContactDiagnostic()}; meter {black.Meter.CurrentReading.State}.");
                await Until(() => black.ConnectedTerminal == negative && red.ConnectedTerminal == positive &&
                    accepts(black.Meter.CurrentReading), "stable native dual-probe reading");
                var reading = black.Meter.CurrentReading;
                probeFocus = black.Meter.transform;
                if (character) character.FocusOn(probeFocus);
                phase("Native reading: " + reading.Text);
                bool narrationQueued = executive.PublishScheduledWireNarration(
                    "The meter reads " + reading.Text + " with the probes touching the supply and return terminals.", true);
                phase("Verified reading published to Spark Live. Voice request accepted: " + narrationQueued + ".");
                measurementSettled(reading);
                await Task.Delay(250);
                if (black.ConnectedTerminal != negative || red.ConnectedTerminal != positive || !accepts(black.Meter.CurrentReading))
                    throw new InvalidOperationException("The native reading dropped during the hold.");
                CheckCancel();
            }
            catch (Exception error)
            {
                phase("Probe operation stopped: " + error.Message);
                throw;
            }
            finally
            {
                try
                {
                    try { await ReturnReported(left); }
                    finally { await ReturnReported(right); }
                    phase("Both probes returned to storage with their native contacts open.");
                }
                finally
                {
                    try
                    {
                        await Until(() => arms.AreOriginalArmsResting, "original arm retraction", true);
                        phase("Original arms retracted after probe handling.");
                    }
                    finally
                    {
                        if (character && character.FocusTarget == probeFocus) character.FocusOn(previousFocus);
                        running = false;
                    }
                }
            }

            async Task ReturnReported(HeldProbe probe)
            {
                try { await Return(probe); }
                catch (Exception error)
                {
                    phase("Probe return stopped: " + error.Message);
                    throw;
                }
            }

            async Task LookAhead(Transform target)
            {
                if (character) character.FocusOn(target);
                await Task.Delay(120);
                CheckCancel();
            }
        }

        private static async Task Both(Task left, Task right)
        {
            var pair = Task.WhenAll(left, right);
            try { await pair; }
            catch when (pair.Exception != null) { throw pair.Exception; }
        }

        private async Task PickUp(HeldProbe probe)
        {
            var target = probe.Probe.transform;
            Vector3 grip = target.TransformPoint(probe.GripLocal);
            if (!arms.TryReachCinematicGrip(target, grip - target.position + Vector3.up * .05f, probe.Hand))
                throw Failure(probe, "storage approach refused");
            probe.Reached = true;
            await Until(() => AtGrip(probe, grip + Vector3.up * .05f), probe.Label + " storage approach");
            if (!arms.SetNativeGrip(.07f, probe.Diameter, target.forward, probe.Hand) ||
                !arms.MoveCinematicGripToContact(target, grip - target.position, .20f, probe.Hand))
                throw Failure(probe, "pickup alignment refused");
            await Until(() => AtGrip(probe, grip), probe.Label + " storage grip");
            if (!probe.Motion.TryAcquireHandMotion(this)) throw Failure(probe, "player movement owner refused custody");
            if (!probe.Probe.BeginHandContact(this, probe.TipLocal))
            {
                probe.Motion.ReleaseHandMotion(this);
                throw Failure(probe, "native probe refused contact ownership");
            }
            probe.Held = true;
            arms.SetHeldPartBody(probe.Shaft, probe.Hand);
            if (!arms.SetNativeGrip(.92f, probe.Diameter, target.forward, probe.Hand)) throw Failure(probe, "finger closure refused");
            await Task.Delay(220);
            await Carry(probe, "pickup lift", probe.Probe.Meter.transform, probe.Rest + Vector3.up * Clearance, probe.RestRotation, null);
        }

        private async Task<(Vector3 Contact, Quaternion Rotation)> Approach(HeldProbe probe, bool stopShort = false)
        {
            var terminal = probe.Terminal.transform;
            var (approach, destination, rotation) = SelectContactStroke(probe);
            // Lift high enough for the lead and shaft to travel over the work surface before the contact stroke.
            float transitHeight = Mathf.Max(approach.y, probe.Body.position.y) + .30f;
            var overhead = new Vector3(probe.Body.position.x, transitHeight, probe.Body.position.z);
            await Carry(probe, "raise for transport", probe.Probe.Meter.transform, overhead, rotation, null);
            await Carry(probe, "transport above target", terminal,
                new Vector3(approach.x, transitHeight, approach.z), rotation, null);
            await Carry(probe, "terminal approach", terminal, approach, rotation, null);
            probe.Probe.AimHandContact(this, probe.Terminal);
            if (stopShort)
            {
                Vector3 shortPosition = destination + (approach - destination).normalized * .026f;
                await Carry(probe, "short contact stroke", terminal, shortPosition, rotation, null, .12f, tolerance: .0015f);
            }
            else await FinishContact(probe, destination, rotation);
            return (destination, rotation);
        }

        private Task FinishContact(HeldProbe probe, Vector3 destination, Quaternion rotation) =>
            Carry(probe, "contact stroke", probe.Terminal.transform, destination, rotation, probe.Terminal, .10f, tolerance: .0009f);

        private (Vector3 Approach, Vector3 Contact, Quaternion Rotation) SelectContactStroke(HeldProbe probe)
        {
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3[] directions = { Vector3.up, Vector3.up + forward, Vector3.up - forward,
                Vector3.up + right, Vector3.up - right, forward, -forward, right, -right };
            var shape = probe.TerminalShape;
            Collider obstruction = null;
            foreach (var direction in directions)
            {
                Vector3 outward = direction.normalized;
                if (outward.sqrMagnitude < .5f) continue;
                var rotation = Quaternion.LookRotation(outward, Vector3.up == outward ? forward : Vector3.up);
                Vector3 surface = shape.ClosestPoint(shape.bounds.center + outward * Mathf.Max(.2f, shape.bounds.extents.magnitude * 2f));
                Vector3 contact = surface - rotation * Vector3.Scale(probe.TipLocal, probe.Scale) - outward * .002f;
                Vector3 approach = contact + outward * Clearance;
                if (probe.Motion.CanSweepHand(this, approach, contact, rotation, probe.Terminal.transform, out obstruction))
                    return (approach, contact, rotation);
            }
            throw Failure(probe, $"no clear physical contact stroke on {probe.Terminal.name}; last obstruction " +
                (obstruction ? Hierarchy(obstruction.transform) : "unresolved"));
        }

        private async Task Return(HeldProbe probe)
        {
            if (!probe.Reached) return;
            try
            {
                if (!probe.Held) return;
                var meter = probe.Probe.Meter.transform;
                var connected = probe.Probe.ConnectedTerminal;
                // Reverse the validated approach waypoints instead of cutting diagonally across the workstation.
                for (int i = probe.Route.Count - 1; i >= 0; i--)
                {
                    var point = probe.Route[i];
                    await Carry(probe, "retrace " + point.Stage, point.Reference, point.Position, point.Rotation,
                        connected, recovering: true);
                    connected = probe.Probe.ConnectedTerminal;
                }
                await Until(() => !probe.Probe.ConnectedTerminal, probe.Label + " native contact withdrawal", true);
                probe.Probe.AimHandContact(this, null);
                if (Vector3.Distance(probe.Body.position, probe.Rest) > .009f ||
                    Quaternion.Angle(probe.Body.rotation, probe.RestRotation) > 2f)
                    await Carry(probe, "lower to storage", meter, probe.Rest, probe.RestRotation, null, .15f, true);
                arms.SetNativeGrip(.04f, probe.Diameter, probe.Probe.transform.forward, probe.Hand);
                await Task.Delay(180);
            }
            finally
            {
                if (probe.Held)
                {
                    probe.Probe.EndHandContact(this);
                    probe.Motion.ReleaseHandMotion(this);
                    arms.SetHeldPartBody(null, probe.Hand);
                }
                if (probe.Hand == Side.Left) arms.RetractLeft();
                else arms.RetractRight();
            }
        }

        private async Task Carry(HeldProbe probe, string stage, Transform reference, Vector3 rootGoal, Quaternion rotation,
            SparkTerminal contact, float speed = TravelSpeed, bool recovering = false, float tolerance = .009f)
        {
            var gripGoal = rootGoal + rotation * Vector3.Scale(probe.GripLocal, probe.Scale);
            if (!recovering)
                probe.Route.Add((stage, reference, probe.Body.position, probe.Body.rotation));
            if (!arms.MoveCinematicGripToContact(reference, gripGoal - reference.position, speed, probe.Hand))
                throw Failure(probe, stage + " approach refused");
            var expiry = Time.realtimeSinceStartup + Mathf.Clamp(Vector3.Distance(probe.Body.position, rootGoal) / speed * 3f + 8f, 9f, 44f);
            float lastStep = -1f;
            do
            {
                if (!recovering) CheckCancel();
                if (!Application.isPlaying || Time.realtimeSinceStartup > expiry || !arms.IsCinematicGripActive(probe.Hand))
                {
                    arms.TryGetGripPosition(probe.Hand, out var currentGrip);
                    throw Failure(probe, $"{stage} stopped at {probe.Body.position:F3}, goal {rootGoal:F3}, " +
                        $"grip gap {Vector3.Distance(currentGrip, gripGoal):F3} m, rotation error {Quaternion.Angle(probe.Body.rotation, rotation):F1}°. " +
                        probe.ContactDiagnostic());
                }
                float step = Time.fixedTime;
                if (lastStep != step && arms.TryGetGripPosition(probe.Hand, out Vector3 grip))
                {
                    // A slow render frame can cover several physics updates. Catch up only over a
                    // bounded interval, with the same shape sweep across the entire translation.
                    float elapsed = lastStep < 0f ? Time.fixedDeltaTime : Mathf.Clamp(step - lastStep, Time.fixedDeltaTime, .05f);
                    lastStep = step;
                    var orientation = Quaternion.RotateTowards(probe.Body.rotation, rotation, 105f * elapsed);
                    var desired = grip - orientation * Vector3.Scale(probe.GripLocal, probe.Scale);
                    var next = Vector3.MoveTowards(probe.Body.position, desired, Mathf.Max(speed, .22f) * elapsed);
                    if (!probe.Motion.MoveWithHand(this, next, orientation, contact ? contact.transform : null, out var obstruction))
                        throw Failure(probe, $"{stage} rejected by probe shape sweep at {probe.Body.position:F3}; " +
                            $"obstruction {(obstruction ? Hierarchy(obstruction.transform) : "unresolved")}");
                }
                await Task.Yield();
            } while (!AtGrip(probe, gripGoal) || Vector3.Distance(probe.Body.position, rootGoal) > tolerance ||
                Quaternion.Angle(probe.Body.rotation, rotation) > (contact && !recovering ? .4f : 2f));
        }

        private static string Hierarchy(Transform item)
        {
            var path = item.name;
            for (var parent = item.parent; parent; parent = parent.parent) path = parent.name + "/" + path;
            return path;
        }

        private bool AtGrip(HeldProbe probe, Vector3 position) => arms.TryGetGripPosition(probe.Hand, out var grip) &&
            (probe.Hand == Side.Left ? arms.LeftContactConfirmed : arms.RightContactConfirmed) &&
            Vector3.Distance(grip, position) <= .009f;

        private async Task Until(Func<bool> check, string label, bool recovering = false)
        {
            float expiry = Time.realtimeSinceStartup + 18f;
            while (!check())
            {
                if (!recovering) CheckCancel();
                if (!Application.isPlaying || Time.realtimeSinceStartup > expiry)
                    throw new TimeoutException(label + ". " + arms.LastError);
                await Task.Yield();
            }
        }

        private void CheckCancel()
        {
            if (cancelled) throw new OperationCanceledException("Physical probe handling cancelled.");
        }

        private InvalidOperationException Failure(HeldProbe probe, string reason) =>
            new InvalidOperationException($"{probe.Label} {reason}. Probes remain governed by their native motion and contact. {arms.LastError}");

        private sealed class HeldProbe
        {
            internal readonly SparkMultimeterProbe Probe;
            internal readonly Side Hand;
            internal readonly SparkTerminal Terminal;
            internal readonly Collider TerminalShape;
            internal readonly SparkSmartMove Motion;
            internal readonly Rigidbody Body;
            internal readonly Collider Shaft;
            internal readonly Vector3 Rest, Scale, GripLocal, TipLocal;
            internal readonly Quaternion RestRotation;
            internal readonly float Diameter;
            internal readonly List<(string Stage, Transform Reference, Vector3 Position, Quaternion Rotation)> Route = new(6);
            internal bool Reached, Held;
            internal string Label => Probe.ProbeColor.ToString();

            internal float TipGap()
            {
                Vector3 tip = Probe.transform.TransformPoint(TipLocal);
                return Vector3.Distance(TerminalShape.ClosestPoint(tip), tip);
            }

            internal string ContactDiagnostic()
            {
                return $"{Label} tip gap {TipGap():F4} m; " +
                    $"native contact {(Probe.ConnectedTerminal ? Probe.ConnectedTerminal.name : "open")}";
            }

            internal HeldProbe(SparkMultimeterProbe probe, Side hand, SparkTerminal terminal)
            {
                Probe = probe;
                Hand = hand;
                Terminal = terminal;
                foreach (var shape in terminal.GetComponentsInChildren<Collider>())
                {
                    if (!shape.enabled || shape.GetComponentInParent<SparkTerminal>() != terminal ||
                        !(shape is BoxCollider || shape is SphereCollider || shape is CapsuleCollider ||
                            shape is MeshCollider { convex: true })) continue;
                    TerminalShape = shape;
                    break;
                }
                if (!TerminalShape || !probe.TryGetComponent(out Motion) || !probe.TryGetComponent(out Body) ||
                    !probe.TryGetComponent(out BoxCollider shapeBounds))
                    throw new InvalidOperationException(Label + " probe or target has no supported authored physical binding.");
                foreach (var candidate in probe.GetComponentsInChildren<Collider>())
                {
                    if (!candidate.enabled || candidate.isTrigger || candidate.attachedRigidbody != Body) continue;
                    Shaft = candidate;
                    break;
                }
                if (!Shaft) throw new InvalidOperationException(Label + " probe has no authored solid pickup collider.");
                Rest = Body.position;
                RestRotation = Body.rotation;
                Scale = probe.transform.lossyScale;
                // Authored cable attaches at the positive local Z end. The opposite face is the tip.
                GripLocal = shapeBounds.center + Vector3.forward * (shapeBounds.size.z * .14f);
                TipLocal = shapeBounds.center - Vector3.forward * (shapeBounds.size.z * .5f);
                Diameter = Mathf.Abs(shapeBounds.size.x * Scale.x);
            }
        }
    }
}
