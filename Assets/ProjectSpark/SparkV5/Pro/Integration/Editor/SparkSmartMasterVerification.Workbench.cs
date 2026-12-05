#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.Gameplay;
using ProjectSpark.UI.VisualTeaching;
using UnityEngine;
using Mode = ProjectSpark.SparkV5.Pro.SparkEngineeringControlHub.OperatingMode;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static partial class SparkSmartMasterVerification
    {
        private const string WorkbenchFixture = "Editor/SparkSmartMasterVerification.Workbench.cs";

        private static IEnumerable<Batch> WorkbenchBatches()
        {
            yield return new Batch("teaching-controls", "Native authored teaching hologram", Mode.Manual, "visual",
                "teach.models library zoom isolate reset_view clear_hologram", VerifyTeachingControls, WorkbenchFixture,
                "Assets/ProjectSpark/SparkV5/Pro/Runtime/SparkProHologram.cs");
            yield return new Batch("workbench-meter", "Spark Live authoritative selected measurement", Mode.Manual, "read-only",
                "work.voltage work.current work.resistance work.watts", VerifyWorkbenchMeter, WorkbenchFixture,
                "SparkCortex.cs", "SparkProDiagnostics.cs");
            yield return new Batch("workbench-evaluator", "Spark Live authored objective and evaluator grounding", Mode.Assisted, "read-only",
                "work.objectives work.diagnose work.progress work.connections", VerifyWorkbenchEvaluator, WorkbenchFixture,
                "SparkCortex.cs", Gameplay + "AI/Tutorial System/Runtime/SparkAILocalBrain.cs");
            yield return new Batch("workbench-lab", "Laboratory next-objective guidance and plan handling", Mode.Assisted, "preview",
                "lab.help lab.status lab.preview lab.guide", VerifyWorkbenchLab, WorkbenchFixture,
                "SparkLabAutonomyAgent.cs", "SparkLabTeachingDirector.cs", "SparkLabBeaconVisual.cs");
            yield return new Batch("level-drawing", "Loaded-level whiteboard and workbench visualization", Mode.Manual, "visual",
                "teach.whiteboard teach.wiring teach.objectives teach.draw teach.workbench", VerifyLevelDrawing, WorkbenchFixture,
                Gameplay + "AI/Tutorial System/Runtime/SparkAIUnifiedAssistant.cs",
                Gameplay + "AI/Visual-Teaching-System/Runtime/Level Draw System/SparkDrawCurrentLevel.cs");
            yield return new Batch("workbench-beacon", "Native point and clear visual ownership", Mode.Manual, "visual",
                "work.selected work.clear", VerifyWorkbenchBeacon, WorkbenchFixture, "SparkLabTeachingDirector.cs", "SparkLabBeaconVisual.cs");
            yield return new Batch("native-readbacks", "Native device, flight and original arm status", Mode.Assisted, "read-only",
                "device.status flight.status arm.status wire.native.status",
                VerifyNativeReadbacks, WorkbenchFixture, "SparkEngineeringDeviceOperator.cs", "SparkTelescopicArms.cs",
                "SparkV5FlightController.cs", "SparkNativeWireDirector.cs");
            yield return new Batch("device-inventory", "Native device port inventory", Mode.Assisted, "read-only",
                "device.list device.on device.approve", VerifyDeviceInventory, WorkbenchFixture, "SparkEngineeringDeviceOperator.cs");
            yield return new Batch("recorder-admission", "Native wiring recorder empty lifecycle and PHOENIX ownership readback", Mode.Manual, "isolated",
                "wire.record wire.record.status phoenix_guardian wire.record.stop wire.record.reload preview_wiring",
                VerifyRecorderAdmission, WorkbenchFixture, "SparkNativeWireAutoEngineer.cs", "SparkSuperAbilityDirector.Phoenix.cs");
            yield return new Batch("motion-construction-gate", "Motion commands delegate preview and admission to the existing construction hub", Mode.Manual, "preview",
                "motion_assembly_preview motion_assembly_start", VerifyMotionConstructionGate, WorkbenchFixture,
                "SparkSuperAbilityDirector.Motion.cs", "SparkTelescopicArms.cs");
        }

        private static Task VerifyRecorderAdmission(Session session)
        {
            var recorder = session.Executive.GetComponent<SparkNativeWireAutoEngineer>();
            if (!recorder || recorder.IsRecording || recorder.IsExecuting)
                throw new InvalidOperationException("An idle native recorder is required.");
            var director = session.Director;
            var binding = session.Manager.LayoutLoader.ActiveLayout;
            int level = session.Manager.ActiveLevel.LevelNumber;
            try
            {
                session.Probe("wire.record", "records against the current authored circuit and binding", reply =>
                    (recorder.IsRecording && Field<int>(recorder, "recordedLevel") == level &&
                        Field<SparkLevelSceneBindings>(recorder, "observedBindings") == binding.SceneBindings &&
                        Field<Transform>(recorder, "observedLayoutRoot") == binding.transform, reply));
                session.Probe("wire.record.status", "reports the live recorder and empty connection buffer", reply =>
                    (recorder.IsRecording && Field<IList>(recorder, "recorded").Count == 0 && Has(reply, "recording=True") &&
                        Has(reply, "recorded=0"), reply));
                session.Probe("omega.phoenix_guardian", "observes the native recorder's active ownership without changing it", reply =>
                    (recorder.IsRecording && Field<bool>(director, "NativeBusy") &&
                        Has(reply, "native operation busy") && Has(reply, session.Executive.SuperAbilityWarning ? "warning ACTIVE" : "warning not reported"), reply));
                session.Probe("wire.record.stop", "stops and unsubscribes an empty recording without creating a draft", reply =>
                    (!recorder.IsRecording && !Field<bool>(director, "NativeBusy") && Field<IList>(recorder, "recorded").Count == 0 &&
                        Has(reply, "no new resolvable connections"), reply));
                string idle = session.Send("omega.phoenix_guardian");
                if (!Has(idle, "native operation not reported busy"))
                    throw new InvalidOperationException("PHOENIX did not observe released native ownership. " + idle);
                var before = Field<SparkNativeWiringPlan[]>(recorder, "loadedPlans");
                session.Probe("wire.record.reload", "refreshes the actual native plan resource inventory", reply =>
                {
                    var loaded = Field<SparkNativeWiringPlan[]>(recorder, "loadedPlans");
                    return (loaded != null && !ReferenceEquals(before, loaded) &&
                        loaded.ToHashSet().SetEquals(Resources.LoadAll<SparkNativeWiringPlan>("SparkNativeWirePlans")) && !recorder.IsExecuting, reply);
                });
                session.Probe("omega.preview_wiring", "delegates the active level's reviewed-plan preview to the real native recorder", reply =>
                    (reply == recorder.LastStatus && !recorder.IsRecording && !recorder.IsExecuting, reply));
            }
            finally
            {
                if (recorder.IsRecording)
                    SparkNativeWireAutoEngineer.TryHandleFrom(session.Executive, "cancel auto wiring", out _);
            }
            return Task.CompletedTask;
        }

        private static async Task VerifyMotionConstructionGate(Session session)
        {
            RequireOriginalArms(session);
            await RequireCurrentEvaluation(session);
            var hub = session.Executive.GetComponent<SparkEngineeringControlHub>();
            int revision = hub.WiringOperationRevision;
            int level = session.Manager.ActiveLevel.LevelNumber;
            session.Probe("omega.motion_assembly_preview", "previews the real authored level and official results without entering construction", reply =>
                (Has(reply, $"Level {level}") && Has(reply, "Evaluator:") && !hub.IsExecuting && hub.WiringOperationRevision == revision, reply));
            session.Probe("omega.motion_assembly_start", "Manual mode blocks dispatch in the existing construction hub", reply =>
                (hub.Mode == Mode.Manual && !hub.IsExecuting && hub.WiringOperationRevision == revision && Has(reply, "in Manual mode"), reply));
        }

        private static Task VerifyTeachingControls(Session session)
        {
            var hologram = session.Executive.Hologram;
            if (!hologram) throw new InvalidOperationException("No bound native teaching hologram.");
            try
            {
                var listed = hologram.DescribeLibrary();
                var ids = listed.Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries);
                session.Probe("teach.models", "returns actual authored models whose generated projection can be opened", reply =>
                {
                    string opened = session.Send("teach.model", "resistor");
                    return (ids.Contains("resistor") && reply == listed && hologram.CurrentId == "resistor" &&
                        Field<Transform>(hologram, "displayed"), $"{reply} | opened {hologram.CurrentId} | {opened}");
                });
                var model = Field<Transform>(hologram, "displayed");
                var origin = model.localScale;
                var parts = Field<IList>(hologram, "parts");
                session.Probe("omega.library", "the ability surface reads the same model collection without replacing or clearing the active model", reply =>
                    (reply == listed && Field<Transform>(hologram, "displayed") == model && parts.Count > 0, reply));
                session.Probe("omega.zoom", "actual model scale increases by the native 1.25× zoom step", reply =>
                    (Vector3.Distance(model.localScale, origin * 1.25f) < .0001f && Field<Transform>(hologram, "displayed") == model, reply));
                session.Probe("omega.isolate", "shows one selected authored part and hides other projection renderers", reply =>
                    (Field<bool>(hologram, "isolated") && parts.Cast<Renderer>().Count(renderer => renderer.enabled) == 1, reply));
                session.Probe("omega.reset_view", "restores native scale and the complete model after isolation", reply =>
                    (Vector3.Distance(model.localScale, origin) < .0001f && !Field<bool>(hologram, "isolated") &&
                        parts.Cast<Renderer>().All(renderer => renderer.enabled), reply));
                session.Probe("omega.clear_hologram", "removes the live projection and resets the active model ID", reply =>
                    (!Field<Transform>(hologram, "displayed") && string.IsNullOrEmpty(hologram.CurrentId) && !model.gameObject.activeSelf, reply));
            }
            finally { session.Send("teach.model.close"); }
            return Task.CompletedTask;
        }

        private static async Task VerifyWorkbenchMeter(Session session)
        {
            var resistor = SelectFixtureResistor(session);
            var solver = session.Manager.ElectricalSolver;
            var cortex = session.Executive.Cortex;
            foreach (var (id, units) in new[] { ("voltage", "V"), ("current", "mA"), ("resistance", "Ω"), ("watts", "W") })
            {
                await RequireCurrentEvaluation(session);
                var solved = solver.LatestSolveResult;
                int revision = solver.CompletedSolveRevision;
                if (!solved.Context.Graph.TryGetComponentTerminals(resistor, out var terminals) || terminals.Length != 2 ||
                    !solved.TryGetVoltage(terminals[0], terminals[1], out float voltage) ||
                    !solver.TryCalculateComponentCurrent(resistor, out float current))
                    throw new InvalidOperationException("Selected resistor did not expose native terminal and current evidence.");
                float value = id == "voltage" ? voltage : id == "current" ? current * 1000f :
                    id == "resistance" ? resistor.Resistance : Mathf.Abs(voltage * current);
                session.Probe("work." + id, "matches the independent native measurement, units and solve revision", reply =>
                    (cortex.Trace.Any(item => item.Tool == SparkCortexTool.Measurement && item.Success && item.Solve == revision &&
                        item.Topology == session.Manager.CircuitSystem.TopologyVersion && Has(reply, item.Data)) &&
                        (Has(reply, value.ToString("G4") + " " + units) || id == "voltage" && Has(reply, Mathf.Abs(value).ToString("G4") + " V")), reply));
            }
        }

        private static async Task VerifyWorkbenchEvaluator(Session session)
        {
            await RequireCurrentEvaluation(session);
            var manager = session.Manager;
            var objectiveContext = SparkAILevelContext.Capture(manager);
            var pending = objectiveContext.Definition.Targets.FirstOrDefault(item => item != null && objectiveContext.Status(item) == false);
            if (pending == null) throw new InvalidOperationException("The current official fixture has no pending objective.");
            string objective = SparkAILevelContext.TargetName(pending);
            session.Probe("work.objectives", "pending goal matches the actual first unsatisfied authored objective", reply =>
                (objectiveContext.Status(pending) == false && Has(reply, objective), reply));
            session.Probe("work.diagnose", "diagnosis names the outstanding evaluator objective and leaves its outcome unchanged", reply =>
                (objectiveContext.Status(pending) == false && Has(reply, objective), reply));
            session.Probe("work.progress", "live progress is derived from the actual evaluator counts", reply =>
                (Has(reply, manager.SatisfiedTargetCount + "/" + manager.ActiveTargetCount) && Has(reply, manager.RuntimeState.ToString()), reply));
            var world = Field<object>(session.Executive, "world");
            session.Probe("work.connections", "live snapshot connection rows match the authoritative topology and endpoint names", reply =>
            {
                var snapshot = Field<object>(world, "CurrentSnapshot");
                var connections = Field<IEnumerable>(snapshot, "Connections").Cast<object>()
                    .Where(item => Field<bool>(item, "Valid")).ToArray();
                return (connections.Length > 0 && Has(reply, connections.Length + " valid connections") &&
                    connections.Take(12).All(item => Has(reply, Field<string>(item, "SourceTerminalName") + " to " +
                        Field<string>(item, "TargetTerminalName"))), reply);
            });
        }

        private static async Task VerifyWorkbenchLab(Session session)
        {
            await RequireCurrentEvaluation(session);
            var agent = session.Executive.GetComponent<SparkLabAutonomyAgent>();
            var hub = session.Executive.GetComponent<SparkEngineeringControlHub>();
            if (!agent) throw new InvalidOperationException("Laboratory autonomy agent is unavailable.");
            session.Probe("lab.help", "existing lab admission path directs approved native operations through the hub", reply =>
                (!hub.IsExecuting && Has(reply, "preview level solution") && Has(reply, "exam and certification bypasses are disabled"), reply));
            session.Probe("lab.status", "status reflects the real agent state on the loaded level", reply =>
                (!hub.IsExecuting && reply == agent.LastStatus, reply));
            session.Probe("lab.preview", "returns the current authored construction context without dispatching the native executor", reply =>
                (Has(reply, session.Manager.ActiveLevel.LevelNumber.ToString()) && !hub.IsExecuting && hub.PendingStep == "None", reply));
            var context = SparkAILevelContext.Capture(session.Manager);
            var pending = context.NextTarget();
            var beaconOwner = session.Executive.GetComponent<SparkLabTeachingDirector>();
            int completed = session.Manager.SatisfiedTargetCount;
            if (pending == null || !pending.HasRequiredConnectionPair || !beaconOwner ||
                !context.Layout.SceneBindings.TryGetTerminal(pending.RequiredPositiveTerminalId, out var positive) ||
                !context.Layout.SceneBindings.TryGetTerminal(pending.RequiredNegativeTerminalId, out var negative))
                throw new InvalidOperationException("No unsatisfied authored objective with two resolvable inspection terminals.");
            try
            {
                session.Probe("lab.guide", "3D guidance marks both real objective terminal transforms while evaluator results stay unchanged", reply =>
                {
                    var beacon = Field<SparkLabBeaconVisual>(beaconOwner, "visual");
                    return (beacon && beacon.IsShowing && Field<Transform>(beacon, "primary") == positive.transform &&
                        Field<Transform>(beacon, "secondary") == negative.transform &&
                        session.Manager.SatisfiedTargetCount == completed && !hub.IsExecuting, reply);
                });
            }
            finally { beaconOwner.CancelInspection(); }
        }

        private static async Task VerifyLevelDrawing(Session session)
        {
            var drawing = UnityEngine.Object.FindFirstObjectByType<SparkDrawCurrentLevel>(FindObjectsInactive.Include);
            if (!drawing) throw new InvalidOperationException("No configured loaded-level drawing component.");
            var layout = session.Manager.LayoutLoader.ActiveLayout;
            foreach (var (route, wiring, objectives, world) in new[] {
                ("whiteboard", false, false, false), ("wiring", true, false, false), ("objectives", false, true, false),
                ("draw", false, false, false), ("workbench", false, false, true)
            })
            {
                await RequireCurrentEvaluation(session);
                string suffix = route == "draw" ? session.Manager.ActiveLevel.LevelNumber.ToString() : "";
                session.Probe("teach." + route, "opens the actual authored layout in the requested visual view and mode", reply =>
                {
                    var manager = Field<SparkVisualTeachingManager>(drawing, "teachingManager");
                    return (manager && manager.LevelDrawing == drawing && Field<bool>(drawing, "hasDrawn") &&
                        Field<SparkLevelLayout>(drawing, "lastDisplayedLayout") == layout &&
                        Field<object>(drawing, "currentView").ToString() == (world ? "WorldOnly" : "WhiteboardOnly") &&
                        (world || manager.PanelOpen && Field<bool>(drawing, "wiring") == wiring &&
                            Field<bool>(drawing, "objectivesOnly") == objectives), reply);
                }, suffix);
            }
            var teaching = Field<SparkVisualTeachingManager>(drawing, "teachingManager");
            if (teaching) teaching.ClearLevelPresentation();
        }

        private static Task VerifyWorkbenchBeacon(Session session)
        {
            SelectFixtureResistor(session);
            var target = session.Executive.ActiveSelectionController.SelectedObject.transform;
            var owner = session.Executive.GetComponent<SparkLabTeachingDirector>();
            if (!owner) throw new InvalidOperationException("The active workbench has no laboratory beacon.");
            try
            {
                session.Probe("work.selected", "opens the real native marker on the currently selected authored target", reply =>
                {
                    var beacon = Field<SparkLabBeaconVisual>(owner, "visual");
                    return (beacon && beacon.IsShowing && Field<Transform>(beacon, "primary") == target, reply);
                });
                session.Probe("work.clear", "native marker closes while selection is retained", reply =>
                    (!owner.ShowingInspection && session.Executive.ActiveSelectionController.SelectedObject.transform == target, reply));
            }
            finally { owner.CancelInspection(); }
            return Task.CompletedTask;
        }

        private static Task VerifyNativeReadbacks(Session session)
        {
            var devices = session.Executive.GetComponent<SparkEngineeringDeviceOperator>();
            session.Probe("device.status", "reads actual native proposal and operation state", reply =>
                (devices && Has(reply, "Device action=" + devices.Proposal) && Has(reply, "busy=" + devices.IsBusy), reply));
            var flight = session.Executive.GetComponent<SparkV5FlightController>();
            session.Probe("flight.status", "native readback matches the flight controller's actual grounded state and report", reply =>
                (flight && !flight.IsFlying && !flight.IsMoving && reply == flight.FlightStatus, reply));
            var arms = session.Executive.GetComponent<SparkTelescopicArms>();
            session.Probe("arm.status", "native readback discloses actual rig binding and both arm modes", reply =>
                (arms && Has(reply, arms.Status) && Has(reply, "rig=" + arms.IsBound), reply));
            var wire = session.Executive.GetComponent<SparkNativeWireDirector>();
            session.Probe("wire.native.status", "runtime wire status reflects the authoritative native director", reply =>
                (wire && !wire.IsBusy && Has(reply, wire.LastStatus), reply));
            return Task.CompletedTask;
        }

        private static Task VerifyDeviceInventory(Session session)
        {
            var devices = session.Executive.GetComponent<SparkEngineeringDeviceOperator>();
            var ports = session.Manager.LayoutLoader.ActiveLayout.GetComponentsInChildren<SparkEngineeringDevicePort>(true);
            int revision = devices ? devices.OperationRevision : -1;
            session.Probe("device.list", "matches the authored device-port inventory, including an empty layout without native dispatch", reply =>
            {
                bool correct = ports.Length == 0 ? Has(reply, "No device ports bound") :
                    ports.All(port => Has(reply, port.DeviceId + " [" + port.Kind + "]"));
                return (devices && correct && !devices.IsBusy && devices.OperationRevision == revision, reply);
            });
            if (ports.Length != 0)
                throw new InvalidOperationException("The Level 21 negative fixture requires an authored layout without v16 ports.");
            session.Probe("device.on", "rejects an unbound Level 21 switch without arming or dispatching a port action", reply =>
                (devices && !devices.IsBusy && devices.OperationRevision == revision && !Has(reply, "REVIEW ONLY"), reply), "Power_Switch");
            session.Probe("device.approve", "a missing native proposal cannot acquire device authority", reply =>
                (devices && !devices.IsBusy && devices.OperationRevision == revision && Has(reply, "No pending approved device proposal"), reply));
            return Task.CompletedTask;
        }
    }
}
#endif
