#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using ProjectSpark.Gameplay;
using UnityEngine;
using Mode = ProjectSpark.SparkV5.Pro.SparkEngineeringControlHub.OperatingMode;
using Side = ProjectSpark.SparkV5.Pro.SparkTelescopicArms.ManipulatorSide;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static partial class SparkSmartMasterVerification
    {
        private const string BodyFixture = "Editor/SparkSmartMasterVerification.RecoveredBody.cs";
        private const string ArmRuntime = "SparkTelescopicArms.cs";
        private const string MotionRuntime = "SparkSuperAbilityDirector.Motion.cs";
        private const string FlightRuntime = "SparkV5FlightController.cs";
        private const string WarpRuntime = "SparkSuperAbilityDirector.Warp.cs";

        private static IEnumerable<Batch> RecoveredBodyBatches()
        {
            yield return new Batch("original-rig-preflight", "Four authored LOD and original-hand rig preflight", Mode.Manual, "native",
                "", VerifyOriginalRig, BodyFixture, ArmRuntime, "Assets/ProjectSpark/SparkV5/Pro/Runtime/SparkProCharacter.cs");
            yield return new Batch("flight-native-routes", "Native flight lifecycle through direct and OMEGA commands", Mode.Manual, "native",
                "flight.up flight.selected flight.hover flight.down takeoff fly hover land", VerifyFlightRoutes, BodyFixture, ArmRuntime, FlightRuntime);
            yield return new Batch("warp-native-routes", "WARP ticket travel, hover and bookmark recovery", Mode.Auto, "native",
                "warp_plan warp_portal warp_selected warp_bookmark warp_auto warp_hover warp_return warp_history",
                VerifyWarpRoutes, BodyFixture, ArmRuntime, FlightRuntime, WarpRuntime);
            yield return new Batch("original-arm-terminal", "Direct native original-hand terminal reach and safe withdrawal", Mode.Manual, "native",
                "arm.range arm.right arm.retract arm.left", VerifyDirectArms,
                BodyFixture, ArmRuntime, "SparkTelescopicArmCommands.cs");
            yield return new Batch("motion-pose-plan", "Original-hand physical pose ownership and guarded cancellation", Mode.Assisted, "native",
                "motion_plan motion_status motion_cancel motion_history", VerifyMotionPlanAndCancel, BodyFixture, ArmRuntime, MotionRuntime);
            yield return new Batch("motion-single-hand", "Original-hand manual and automatic pose cycles", Mode.Auto, "native",
                "motion_right motion_left motion_auto motion_dual", VerifyMotionCycles, BodyFixture, ArmRuntime, MotionRuntime);
        }

        private static SparkTelescopicArms RequireOriginalArms(Session session)
        {
            var original = session.Executive.GetComponent<SparkTelescopicArms>();
            if (!original || !original.BindRig() || !original.HasNativeCollisionConfiguration || !original.AreOriginalArmsResting)
                throw new InvalidOperationException("Original, collision-configured hands are required at rest.");
            return original;
        }

        private static Task VerifyOriginalRig(Session session)
        {
            var character = session.Executive.GetComponent<SparkProCharacter>();
            var arms = RequireOriginalArms(session);
            var roots = character.OriginalModelRoots.Where(root => root).ToArray();
            if (roots.Length != 4 || roots.Distinct().Count() != 4 || character.RigCount != 4)
                throw new InvalidOperationException("Four distinct authored Spark character LODs are required.");
            for (int index = 0; index < roots.Length; index++)
            {
                foreach (string side in new[] { "L", "R" })
                {
                    var shoulder = character.GetAnchor("Shoulder_" + side, index);
                    var elbow = character.GetAnchor("Elbow_" + side, index);
                    var wrist = character.GetAnchor("Wrist_" + side, index);
                    if (!shoulder || !elbow || !wrist || !shoulder.IsChildOf(roots[index]) || elbow.parent != shoulder || wrist.parent != elbow)
                        throw new InvalidOperationException("Original joint chain invalid in " + roots[index].name + " / " + side);
                }
            }
            if (!arms.TryGetGripPosition(Side.Left, out var left) || !arms.TryGetGripPosition(Side.Right, out var right) ||
                Vector3.Distance(left, right) < .025f)
                throw new InvalidOperationException("Both separate original grip points must be available.");
            session.Log("PASS Four authored LOD rigs, both six-joint pairs, distinct original grips, native collision configuration and grounded arm rest.");
            return Task.CompletedTask;
        }

        private static async Task VerifyDirectArms(Session session)
        {
            var arms = RequireOriginalArms(session);
            var layout = session.Manager.LayoutLoader.ActiveLayout;
            var bindings = layout.SceneBindings;
            float baseline = arms.MaximumReach;
            string Terminal(Side side)
            {
                foreach (var terminal in layout.GetComponentsInChildren<SparkTerminal>()
                    .OrderBy(item => Vector3.Distance(item.transform.position, arms.transform.position)))
                    if (bindings.TryGetTerminalId(terminal, out var id) && arms.CanReachPoint(terminal.transform.position, side))
                        return id;
                throw new InvalidOperationException("No collision-screened authored terminal for original " + side + " hand.");
            }
            try
            {
                float expectedRange = baseline + .05f;
                session.Probe("arm.range", "changes the real bounded original-arm reach setting", reply =>
                    (Mathf.Abs(arms.MaximumReach - expectedRange) < .0001f && arms.AreOriginalArmsResting, reply),
                    expectedRange.ToString("R", CultureInfo.InvariantCulture));
                var right = Terminal(Side.Right);
                session.Probe("arm.right", "right original arm starts the authored-terminal reach without moving the left hand", reply =>
                    (arms.OwnsPose(Side.Right) && !arms.OwnsPose(Side.Left) && Has(reply, right), reply), right);
                if (!await Until(() => arms.RightContactConfirmed, 16))
                    throw new InvalidOperationException("Right original hand did not confirm native terminal contact. " + arms.LastError);
                session.Probe("arm.retract", "retraction is requested on the same original arm", reply =>
                    (!arms.IsExtending && !arms.RightContactConfirmed, reply));
                if (!await Until(() => arms.AreOriginalArmsResting, 18))
                    throw new InvalidOperationException("Original right hand did not verify safe rest. " + arms.LastError);
                var left = Terminal(Side.Left);
                session.Probe("arm.left", "left original arm starts native reach while the right hand stays at rest", reply =>
                    (arms.OwnsPose(Side.Left) && arms.IsRightArmResting && Has(reply, left), reply), left);
                if (!await Until(() => arms.LeftContactConfirmed, 16))
                    throw new InvalidOperationException("Left original hand did not confirm native terminal contact. " + arms.LastError);
                session.Send("arm.retract");
                if (!await Until(() => arms.AreOriginalArmsResting, 18))
                    throw new InvalidOperationException("Original left hand did not verify safe rest. " + arms.LastError);
            }
            finally
            {
                if (!arms.AreOriginalArmsResting) session.Send("arm.retract");
                await Until(() => arms.AreOriginalArmsResting, 18);
                arms.SetMaximumReach(baseline);
            }
        }

        private static void SelectReachableTarget(Session session, SparkTelescopicArms arms)
        {
            var layout = session.Manager.LayoutLoader.ActiveLayout;
            var selection = session.Executive.ActiveSelectionController;
            var candidate = layout.GetComponentsInChildren<SparkTerminal>()
                .OrderBy(item => Vector3.Distance(item.transform.position, arms.transform.position)).FirstOrDefault(item =>
                    arms.CanReachPoint(item.transform.position, Side.Right) && arms.CanReachPoint(item.transform.position, Side.Left) &&
                    selection.SelectLayoutTarget(layout, item) && selection.SelectedObject.transform == item.transform);
            if (!candidate) throw new InvalidOperationException("No authored terminal is reachable by both original hands.");
        }

        private static async Task VerifyMotionPlanAndCancel(Session session)
        {
            var arms = RequireOriginalArms(session);
            var director = session.Director;
            SelectReachableTarget(session, arms);
            try
            {
                session.Probe("omega.motion_plan", "screening identifies the real selected terminal for both idle original arms", reply =>
                    (arms.AreOriginalArmsResting && Has(reply, session.Executive.ActiveSelectionController.SelectedObject.name) &&
                        Has(reply, "Right candidate") && Has(reply, "Left candidate"), reply));
                session.Send("omega.motion_right");
                if (!await Until(() => arms.IsActive && arms.OwnsPose(Side.Right), 12))
                    throw new InvalidOperationException("The motion owner never acquired the original right hand.");
                session.Probe("omega.motion_status", "tracks the actual active original-hand motion owner", reply =>
                    (Field<bool>(director, "MotionBusy") && Has(reply, "ACTIVE/RECOVERY") && Has(reply, arms.Status), reply));
                session.Probe("omega.motion_cancel", "cancels the owning motion coroutine without releasing another native owner's operation", reply =>
                    (Field<Coroutine>(director, "motionRoutine") == null &&
                        (Has(reply, "Cancelled by player") || Has(reply, "Motion cancelled")) &&
                        Has(Field<string>(director, "motionLast"), "Cancelled by player"), reply));
                if (!await Until(() => arms.AreOriginalArmsResting && !Field<bool>(director, "MotionBusy"), 18))
                    throw new InvalidOperationException("Physical recovery did not verify original-hand rest.");
                session.Probe("omega.motion_history", "retains the actual cancelled operation after verified safe recovery", reply =>
                    (arms.AreOriginalArmsResting && Has(reply, "Cancelled by player"), reply));
            }
            finally { if (Field<bool>(director, "MotionBusy")) session.Send("omega.motion_cancel"); }
        }

        private static async Task VerifyMotionCycles(Session session)
        {
            var arms = RequireOriginalArms(session);
            var director = session.Director;
            foreach (string route in new[] { "right", "left", "auto", "dual" })
            {
                SelectReachableTarget(session, arms);
                try
                {
                    session.Probe("omega.motion_" + route, "ability starts the real original-hand pose cycle", reply =>
                        (Field<Coroutine>(director, "motionRoutine") != null && Field<string>(director, "activeMode") == "motion " + route, reply));
                    if (!await Until(() => !Field<bool>(director, "MotionBusy"), 35) || !arms.AreOriginalArmsResting ||
                        !Has(Field<string>(director, "motionLast"), "VERIFIED POSE:") ||
                        route == "dual" && (!Has(Field<string>(director, "motionLast"), "Right verified pose") ||
                            !Has(Field<string>(director, "motionLast"), "Left verified pose")))
                        throw new InvalidOperationException("Original-hand cycle " + route + " did not verify contact and rest. " +
                            Field<string>(director, "motionLast"));
                }
                finally { if (Field<bool>(director, "MotionBusy")) session.Send("omega.motion_cancel"); }
            }
        }

        private static async Task VerifyFlightRoutes(Session session)
        {
            RequireOriginalArms(session);
            SelectFixtureResistor(session);
            var flight = session.Executive.GetComponent<SparkV5FlightController>();
            try
            {
                foreach (var (up, go, hover, down) in new[] { ("flight.up", "flight.selected", "flight.hover", "flight.down"),
                    ("omega.takeoff", "omega.fly", "omega.hover", "omega.land") })
                {
                    float height = flight.transform.position.y;
                    session.Probe(up, "native body enters a real takeoff transition", reply => (flight.IsFlying, reply));
                    if (!await Until(() => flight.IsFlying && !flight.IsMoving && flight.transform.position.y > height + .05f, 24))
                        throw new InvalidOperationException("Native takeoff did not reach stable hover: " + flight.FlightStatus);
                    session.Probe(go, "targeted native route acquires actual movement ownership", reply =>
                        (flight.IsFlying && Field<Coroutine>(flight, "manualAction") != null &&
                            Field<Transform>(flight, "trackedSelected") == session.Executive.ActiveSelectionController.SelectedObject.transform, reply));
                    session.Probe(hover, "stops the active native movement and retains hover", reply =>
                        (flight.IsFlying && !flight.IsMoving && Field<Coroutine>(flight, "manualAction") == null, reply));
                    session.Probe(down, "requests safe descent on the actual native controller", reply =>
                        (Field<Coroutine>(flight, "manualAction") != null, reply));
                    if (!await Until(() => !flight.IsFlying && !flight.IsMoving, 30))
                        throw new InvalidOperationException("Native landing did not verify stable ground: " + flight.FlightStatus);
                }
            }
            finally
            {
                if (flight && flight.IsFlying)
                {
                    session.Send("flight.hover");
                    session.Send("flight.down");
                }
                if (flight) await Until(() => !flight.IsFlying && !flight.IsMoving, 30);
            }
        }

        private static async Task VerifyWarpRoutes(Session session)
        {
            RequireOriginalArms(session);
            SelectFixtureResistor(session);
            var director = session.Director;
            var flight = session.Executive.GetComponent<SparkV5FlightController>();
            Vector3 bookmark = default;
            void Travel(string id)
            {
                int ticket = flight.WarpTicket;
                session.Probe("omega.warp_" + id, "observation context revalidates and owns one new native WARP ticket", reply =>
                    (flight.WarpOwns && flight.WarpTicket == ticket + 1, reply));
            }
            async Task Arrive()
            {
                int ticket = flight.WarpTicket;
                if (!await Until(() => !flight.WarpOwns, 40) || !flight.WarpCompleted(ticket))
                    throw new InvalidOperationException("Native WARP arrival was not independently verified: " + flight.WarpAudit);
            }
            try
            {
                int ticket = flight.WarpTicket;
                session.Probe("omega.warp_plan", "selected authored destination yields actual collision-checked geometry without flight", reply =>
                    (Field<object>(director, "warpPlan") != null && flight.WarpTicket == ticket && !flight.IsFlying && Has(reply, "PREVIEW ONLY"), reply));
                session.Probe("omega.warp_portal", "produces actual non-colliding native route portal line rings", reply =>
                {
                    var visual = Field<GameObject>(director, "warpVisual");
                    return (visual && flight.WarpTicket == ticket &&
                        visual.GetComponentsInChildren<LineRenderer>().Count(line => line.loop && line.positionCount == 48) == 4 &&
                        visual.GetComponentsInChildren<Collider>().Length == 0, reply);
                });
                Travel("selected");
                await Arrive();
                bookmark = flight.transform.position;
                session.Probe("omega.warp_bookmark", "pins the actual stable hover location for future recovery", reply =>
                    (flight.IsFlying && !flight.IsMoving &&
                        Vector3.Distance(Field<Vector3>(Field<object>(director, "warpBookmark"), "Destination"), bookmark) < .01f, reply));
                session.Send("omega.warp_height", " 1");
                Travel("auto");
                await Arrive();
                session.Send("omega.warp_height", " 1.3");
                session.Send("omega.warp_selected");
                int cancelled = flight.WarpTicket;
                if (!flight.WarpOwns) throw new InvalidOperationException("No separately owned native flight to exercise hover recovery.");
                session.Probe("omega.warp_hover", "cancels only the owned ticket and retains actual stable hover", reply =>
                    (!flight.WarpOwns && !flight.WarpCompleted(cancelled) && flight.IsFlying && !flight.IsMoving, reply));
                Travel("return");
                await Arrive();
                session.Probe("omega.warp_history", "native workflow retained independently verified arrival and cancellation milestones", reply =>
                    (Vector3.Distance(flight.transform.position, bookmark) < .12f && Has(reply, "arrival verified") && Has(reply, "cancelled"), reply));
            }
            finally
            {
                if (flight && flight.WarpOwns) session.Send("omega.warp_cancel");
                if (flight && flight.IsFlying) session.Send("omega.warp_land");
                if (flight) await Until(() => !flight.IsFlying && !flight.IsMoving, 30);
                session.Send("omega.warp_height", " .65");
                session.Send("omega.warp_clear");
            }
        }
    }
}
#endif
