#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using ProjectSpark.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using Mode = ProjectSpark.SparkV5.Pro.SparkEngineeringControlHub.OperatingMode;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static partial class SparkSmartMasterVerification
    {
        private const string Workspace = "Editor/SparkSmartMasterVerification.Workspace.cs";
        private const string FieldSource = "SparkSuperAbilityDirector.Field.cs";
        private const string ChronosSource = "SparkSuperAbilityDirector.Chronos.cs";

        private static IEnumerable<Batch> WorkspaceBatches()
        {
            yield return new Batch("field-manual", "TELEKINETIC isolated physics", Mode.Manual, "isolated",
                "field_plan field_open field_add field_next field_hold field_left field_right field_forward field_back field_lift field_lower field_rotate field_status field_release field_close",
                VerifyFieldManual, Workspace, FieldSource, ChronosSource);
            yield return new Batch("chronos-workspace", "CHRONOS isolated rigid-body timeline", Mode.Assisted, "isolated",
                "chronos_capture chronos_record chronos_stop_record chronos_freeze chronos_first chronos_forward chronos_last chronos_rewind chronos_compare chronos_trail chronos_replay chronos_pause chronos_reverse chronos_status chronos_resume chronos_clear",
                VerifyChronosWorkspace, Workspace, FieldSource, ChronosSource);
            yield return new Batch("field-auto", "TELEKINETIC isolated formation", Mode.Auto, "isolated",
                "field_auto field_halt", VerifyFieldAuto, Workspace, FieldSource, ChronosSource);
        }

        private sealed class FieldFixture
        {
            private readonly Session session;
            internal readonly SparkSelectable Selected;
            internal readonly Vector3 SourcePosition;
            internal readonly Quaternion SourceRotation;
            private SparkSuperAbilityDirector Director => session.Director;
            internal IList Parts => Field<IList>(Director, "fieldParts");
            internal int Index => Field<int>(Director, "fieldIndex");
            internal Scene Scene => Field<Scene>(Director, "fieldScene");
            internal Rigidbody Body => Field<Rigidbody>(Parts[Index], "Body");
            internal Vector3 Origin => Field<Vector3>(Director, "fieldOrigin");
            internal Vector3 Goal => Field<Vector3>(Parts[Index], "Goal");
            internal float Yaw => Field<float>(Parts[Index], "Yaw");
            internal bool Held => Field<bool>(Parts[Index], "Held");
            internal bool Live => Field<Coroutine>(Director, "fieldRoutine") != null;
            internal bool Automatic => Field<bool>(Director, "fieldAuto");
            internal bool SourceUnchanged => Selected && Selected.transform.position == SourcePosition && Selected.transform.rotation == SourceRotation;

            internal FieldFixture(Session session)
            {
                this.session = session;
                Selected = session.Executive.ActiveSelectionController.SelectedObject;
                if (!Selected) throw new InvalidOperationException("Field fixture requires a live authored selection.");
                SourcePosition = Selected.transform.position;
                SourceRotation = Selected.transform.rotation;
            }

            internal async Task WaitForUnload()
            {
                var unload = Field<AsyncOperation>(Director, "fieldUnload");
                if (unload != null && !await Until(() => unload.isDone, 5))
                    throw new InvalidOperationException("Prior isolated scene did not unload.");
            }

            internal bool HasOnlySelectedProxy => Live && Parts.Count == 1 && Scene.IsValid() &&
                Field<Transform>(Parts[0], "Source") == Selected.transform && Body &&
                Body.gameObject.scene == Scene && Scene != Selected.gameObject.scene && SourceUnchanged;

            internal void Restore()
            {
                if (Live) session.Send("omega.field_close");
                if (Selected) session.Executive.ActiveSelectionController.Select(Selected);
                if (!SourceUnchanged) throw new InvalidOperationException("The original component moved during the isolated fixture.");
            }
        }

        private static async Task VerifyFieldManual(Session session)
        {
            var field = new FieldFixture(session);
            await field.WaitForUnload();
            try
            {
                session.Probe("omega.field_plan", "preview neither creates the physics scene nor moves the source", reply =>
                    (!field.Live && !field.Scene.IsValid() && field.Parts.Count == 0 && field.SourceUnchanged && Has(reply, field.Selected.name), reply));
                session.Probe("omega.field_open", "exact selected source copied into a separate local physics scene", reply =>
                    (field.HasOnlySelectedProxy, reply));
                var layout = session.Manager.LayoutLoader.ActiveLayout;
                var selection = session.Executive.ActiveSelectionController;
                var other = layout.GetComponentsInChildren<SparkElectronicObject>().OrderByDescending(target => target is SparkSwitch)
                    .FirstOrDefault(target => target.transform != field.Selected.transform &&
                        target.GetComponentsInChildren<MeshRenderer>().Count(renderer => renderer.enabled &&
                            renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh) is > 0 and <= 16 &&
                        selection.SelectLayoutTarget(layout, target) && selection.SelectedObject &&
                        selection.SelectedObject.transform != field.Selected.transform);
                if (!other)
                    throw new InvalidOperationException("No distinct mesh-backed source for a second isolated copy.");
                Transform second = selection.SelectedObject.transform;
                Vector3 otherPosition = second.position;
                Quaternion otherRotation = second.rotation;
                session.Probe("omega.field_add", "one independent second copy is owned by the same physics scene", reply =>
                {
                    var copied = field.Parts.Count == 2 ? Field<Transform>(field.Parts[1], "Source") : null;
                    return (copied == second && field.Index == 1 && field.Body.gameObject.scene == field.Scene,
                        $"{reply} | source {(copied ? copied.name : "none")}, expected {second.name}, active index {field.Index}");
                });
                session.Probe("omega.field_next", "cursor cycles to the original proxy without reassigning either source", reply =>
                    (field.Index == 0 && Field<Transform>(field.Parts[0], "Source") == field.Selected.transform && field.Parts.Count == 2, reply));
                session.Probe("omega.field_hold", "local force takes ownership of the current proxy", reply => (field.Held, reply));
                var directions = new (string name, Vector3 delta)[] { ("left", .08f * Vector3.left), ("right", .08f * Vector3.right),
                    ("forward", .08f * Vector3.forward), ("back", .08f * Vector3.back),
                    ("lift", .08f * Vector3.up), ("lower", .08f * Vector3.down) };
                foreach (var command in directions)
                {
                    var next = field.Goal + command.delta;
                    var expected = new Vector3(Mathf.Clamp(next.x, -.32f, .32f), Mathf.Clamp(next.y, .12f, .40f), Mathf.Clamp(next.z, -.23f, .23f));
                    session.Probe("omega.field_" + command.name, "only the current isolated goal changes and remains in bounds", _ =>
                        (Vector3.Distance(expected, field.Goal) < .0001f && field.SourceUnchanged && field.Held, field.Goal.ToString("F3")));
                }
                if (!await Until(() => Vector3.Distance(field.Body.position, field.Origin + field.Goal) < .04f, 6))
                    throw new InvalidOperationException("Original-hand-free proxy physics did not move toward its held goal.");
                float yaw = Mathf.Repeat(field.Yaw + 45, 360);
                session.Probe("omega.field_rotate", "local angular force target advances by 45 degrees", _ =>
                    (Mathf.Abs(Mathf.DeltaAngle(yaw, field.Yaw)) < .01f && field.SourceUnchanged, field.Yaw.ToString("F1")));
                session.Probe("omega.field_status", "reported position belongs to the current simulated body", reply =>
                    (Has(reply, (field.Body.position - field.Origin).ToString("F3")) && Has(reply, "copies 2/3"), reply));
                session.Probe("omega.field_release", "force ownership is released while the local Rigidbody remains present", reply =>
                    (!field.Held && field.Body && field.Body.gameObject.scene == field.Scene, reply));
                session.Probe("omega.field_close", "session, proxy roster and physics-scene ownership are released", reply =>
                    (!field.Live && field.Parts.Count == 0 && !field.Scene.IsValid() && field.SourceUnchanged &&
                        second.position == otherPosition && second.rotation == otherRotation, reply));
            }
            finally { field.Restore(); }
        }

        private static async Task VerifyChronosWorkspace(Session session)
        {
            var field = new FieldFixture(session);
            var director = session.Director;
            IList Frames() => Field<IList>(director, "chronosFrames");
            int Cursor() => Field<int>(director, "chronosCursor");
            int Direction() => Field<int>(director, "chronosDirection");
            bool Frozen() => Field<bool>(director, "chronosFrozen");
            Vector3 Position(int i) => Field<Vector3>(Field<Array>(Frames()[i], "Bodies").GetValue(0), "Position");
            bool At(int i) => Cursor() == i && Vector3.Distance(field.Body.position, Position(i)) < .0005f && Frozen();
            await field.WaitForUnload();
            try
            {
                string opened = session.Send("omega.field_open");
                if (!field.HasOnlySelectedProxy) throw new InvalidOperationException(opened);
                float globalScale = Time.timeScale;
                session.Probe("omega.chronos_capture", "first snapshot holds the current isolated Rigidbody pose", reply =>
                    (Frames().Count == 1 && Cursor() == 0 && Vector3.Distance(Position(0), field.Body.position) < .0005f, reply));
                session.Probe("omega.chronos_record", "10 Hz recording is active and retains the original snapshot", reply =>
                    (Field<bool>(director, "chronosRecording") && Frames().Count == 2, reply));
                Vector3 start = field.Body.position;
                session.Send("omega.field_lift");
                if (!await Until(() => Vector3.Distance(start, field.Body.position) > .035f && Frames().Count >= 4, 7))
                    throw new InvalidOperationException("The isolated force action did not produce recorded motion.");
                int beforeStop = Frames().Count;
                session.Probe("omega.chronos_stop_record", "recording stops and retains the final live pose", reply =>
                    (!Field<bool>(director, "chronosRecording") && Frames().Count == beforeStop + 1 &&
                     Vector3.Distance(Position(Frames().Count - 1), field.Body.position) < .0005f, reply));
                session.Probe("omega.chronos_freeze", "isolated time stops while the game clock remains unchanged", reply =>
                    (Frozen() && At(Frames().Count - 1) && Time.timeScale == globalScale, reply));
                Vector3 frozenPose = field.Body.position;
                Vector3 frozenGoal = field.Goal;
                session.Send("omega.field_lift");
                await Task.Delay(120);
                if (field.Body.position != frozenPose || field.Goal != frozenGoal)
                    throw new InvalidOperationException("Frozen local physics accepted another force operation.");
                int last = Frames().Count - 1;
                foreach (var target in new[] { ("first", 0), ("forward", 1), ("last", last), ("rewind", last - 1) })
                    session.Probe("omega.chronos_" + target.Item1, "restores the captured proxy pose and matching cursor", reply =>
                        (At(target.Item2) && field.SourceUnchanged, reply));
                int cursor = Cursor();
                string delta = Vector3.Distance(Position(0), Position(last)).ToString("F3", CultureInfo.CurrentCulture);
                session.Probe("omega.chronos_compare", "endpoint displacement matches the actual snapshots without moving the cursor", reply =>
                    (At(cursor) && Has(reply, "displacement " + delta + " m"), reply));
                session.Probe("omega.chronos_trail", "trajectory contains one position per stored snapshot", reply =>
                {
                    var line = Field<LineRenderer>(director, "chronosLine");
                    return (line && line.enabled && line.positionCount == Frames().Count && line.GetPosition(last) == Position(last), reply);
                });
                session.Probe("omega.chronos_replay", "forward playback owns the timeline and restores the first pose", reply =>
                    (Direction() == 1 && At(0), reply));
                session.Probe("omega.chronos_pause", "pausing releases playback while leaving the physics frozen", reply =>
                    (Direction() == 0 && At(0), reply));
                session.Probe("omega.chronos_reverse", "reverse playback starts from the captured last pose", reply =>
                    (Direction() == -1 && At(last), reply));
                if (!await Until(() => Direction() == 0 && At(0), 10))
                    throw new InvalidOperationException("Reverse playback did not return to its recorded beginning.");
                session.Probe("omega.chronos_status", "status reads the live frozen timeline cursor and frame count", reply =>
                    (At(0) && Has(reply, $"frames {Frames().Count}/240 | cursor 1"), reply));
                session.Probe("omega.chronos_resume", "branch starts from the restored proxy and discards future frames", reply =>
                    (!Frozen() && Direction() == 0 && Frames().Count == 1 && Cursor() == 0 && Time.timeScale == globalScale, reply));
                session.Probe("omega.chronos_clear", "timeline is empty while the Field remains live", reply =>
                    (Frames().Count == 0 && Cursor() == -1 && field.Live && field.SourceUnchanged, reply));
            }
            finally { field.Restore(); }
        }

        private static async Task VerifyFieldAuto(Session session)
        {
            var field = new FieldFixture(session);
            await field.WaitForUnload();
            try
            {
                session.Probe("omega.field_auto", "automatic formation owns a local proxy workspace", reply =>
                    (field.HasOnlySelectedProxy && field.Automatic, reply));
                float start = field.Body.position.y;
                if (!await Until(() => field.Automatic && field.Held && field.Body.position.y > start + .035f, 8))
                    throw new InvalidOperationException("Automatic formation did not physically lift the local proxy.");
                session.Probe("omega.field_halt", "cancellation releases the proxy under local gravity", reply =>
                    (!field.Automatic && !field.Held && field.Live && field.SourceUnchanged, reply));
                session.Send("omega.field_auto");
                if (!field.Automatic || !await Until(() => !field.Automatic, 52) ||
                    Field<string>(session.Director, "stage") != "FIELD FORMATION COMPLETE" || !field.SourceUnchanged)
                    throw new InvalidOperationException("Automatic formation did not independently finish: " + session.Send("omega.field_status"));
                session.Log("PASS Automatic Field finished lift, transport, lower and settle after a fresh request. " + session.Send("omega.field_status"));
            }
            finally { field.Restore(); }
        }
    }
}
#endif
