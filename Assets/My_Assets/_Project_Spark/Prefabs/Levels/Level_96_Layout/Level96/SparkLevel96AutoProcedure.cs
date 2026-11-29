using System;
using System.Collections.Generic;
using System.Linq;
using AAAUI.VFX;
using ProjectSpark.PCBVirtualStudio;
using ProjectSpark.SensorMatrix;
using ProjectSpark.SparkV5.Pro;
using Action = ProjectSpark.SparkV5.Pro.SparkPanelBoardAction;

namespace ProjectSpark.Gameplay
{
    public sealed partial class SparkLevel103Process : ISparkPanelBoardProcedure, ISparkBoardMotionPlanning
    {
        private const int SupervisorJumper = 58;

        bool ISparkBoardMotionPlanning.PlanPickupDetour(string routeId) => false;
        bool ISparkBoardMotionPlanning.PlanWithdrawal(string routeId) => true;

#if UNITY_EDITOR
        internal (int Stage, int Installed, bool Powered, int Repaired, string Evidence) AutoVerificationState =>
            (stage, SolderedCount, supply.IsOutputActive, repairProved.Count(proved => proved),
                ((ISparkPanelBoardProcedure)this).Readback);

        internal bool AutoProtectedDrop => stage == 5 && lossObserved && latched && !trusted &&
            supply.IsOutputActive && !safetyLamp.IsOutputActive && !RouteReady(SupervisorJumper);

        internal bool AutoBoardComplete => stage == 6 && SolderedCount == 44 && routed == 58 && viaCount == 12 &&
            RouteReady(SupervisorJumper) && trusted && !latched && recoveryReset && acquisition.AllCalibrated &&
            repairProved.All(proved => proved) && evidence.Count == 6;
#endif

        SparkLevelLayout ISparkPanelBoardProcedure.Layout => this ? layout : null;
        bool ISparkPanelBoardProcedure.CanStart => AutomationActive && !supply.IsOutputActive && stage is 0 or 1;
        bool ISparkPanelBoardProcedure.CanContinue => AutomationActive && !unauthorizedCopper;
        bool ISparkPanelBoardProcedure.Isolated => supply && !supply.IsOutputActive;
        int ISparkPanelBoardProcedure.IsolatedObjectiveCount => 1;
        int ISparkPanelBoardProcedure.FinalObjectiveCount => 6;
        string ISparkPanelBoardProcedure.Readback => this
            ? $"Stage {stage}, independent reference {measuredReference:F5} V, fresh samples {acquisition.TotalSamples}. {notice}"
            : "The Sensor Matrix board was unloaded.";

        private bool AutomationActive => this && isActiveAndEnabled && Active && layout.LevelDefinition.LevelNumber == 96 &&
            wireBuilder && supply && schematicResolved && placed != null && !unauthorizedCopper;

        void ISparkPanelBoardProcedure.Isolate()
        {
            if (this && Active && supply && supply.IsOutputActive) TogglePower();
        }

        IEnumerable<Action> ISparkPanelBoardProcedure.Assembly()
        {
            for (int i = 0; i < parts.Length; i++)
            {
                int index = i;
                string referenceId = design.parts[index].reference;
                yield return Action.Panel("Fit, flux and solder " + referenceId, () =>
                {
                    if (stage != 0 || supply.IsOutputActive) return false;
                    selectedPart = selectedFootprint = index;
                    while (orientation != 0) RotatePart();
                    if (!placed[index] && !TryFitPart(referenceId, referenceId, out _)) return false;
                    var target = parts[index].target;
                    return TryApplyRepair(target, SparkVirtualTool.Flux, out _) &&
                        TryApplyRepair(target, SparkVirtualTool.Solder, out _);
                }, () => soldered[index] && parts[index].joints.All(joint => joint.IsClosed), reconcile: true);
            }
            yield return Action.Await("Verify every native solder joint", () => stage == 1 && SolderedCount == parts.Length);
            for (int i = 0; i < routes.Length; i++)
            {
                int index = i;
                var route = routes[index];
                string id = design.routes[index].id;
                if (route.via)
                    yield return Action.Panel("Plate via " + design.routes[index].via, () =>
                    {
                        if (stage != 1 || supply.IsOutputActive) return false;
                        selectedRoute = index;
                        PlateVia();
                        return route.via.IsClosed;
                    }, () => route.via.IsConducting, reconcile: true);
                yield return Action.Copper(id + (route.via ? " front" : ""), () => SegmentRegistered(index, false));
                if (route.via)
                    yield return Action.Copper(id + " back", () => SegmentRegistered(index, true));
            }
            yield return Action.Await("Check all 58 isolated copper routes, 12 vias and W059", () =>
                stage == 1 && routed == 58 && viaCount == 12 && RouteReady(SupervisorJumper));
        }

        private bool ResolveAutomationSegment(string id, out int index, out bool back)
        {
            index = -1;
            back = false;
            if (string.IsNullOrEmpty(id) || id.Length < 4) return false;
            string routeId = id.Substring(0, 4);
            index = Array.FindIndex(design.routes, route => route.id == routeId);
            if (index < 0) return false;
            back = id.EndsWith(" back", StringComparison.Ordinal);
            return routes[index].via ? id == routeId + (back ? " back" : " front") : id == routeId;
        }

        private void SegmentPads(int index, bool back, out SparkTerminal from, out SparkTerminal to)
        {
            var item = routes[index];
            from = back ? item.viaBottom : item.from;
            to = item.via && !back ? item.viaTop : item.to;
        }

        private bool SegmentRegistered(int index, bool back)
        {
            SegmentPads(index, back, out var from, out var to);
            return manager.CircuitSystem.HasConnectionBetween(from, to);
        }

        private bool AutomationRouteState(int index) => AutomationActive &&
            (!supply.IsOutputActive && stage == 1 && (index != SupervisorJumper || routed == 58) ||
             supply.IsOutputActive && stage == 5 && lossObserved && latched && index == SupervisorJumper);

        bool ISparkBoardCopperRoute.TryPreparePhysicalRoute(string id, out SparkTerminal from,
            out SparkTerminal to, out string reason)
        {
            from = to = null;
            reason = "Sensor Matrix needs its exact active board and an idle player Wire Tool at the reviewed pad pair.";
            if (!AutomationActive || SignalWireBuilder.AnyWireDrawing ||
                !ResolveAutomationSegment(id, out int index, out bool back) || !AutomationRouteState(index)) return false;
            selectedRoute = index;
            ReadGraph();
            SegmentPads(index, back, out var expectedFrom, out var expectedTo);
            if (!Pending(out from, out to) || from != expectedFrom || to != expectedTo ||
                !from.transform.IsChildOf(layout.transform) || !to.transform.IsChildOf(layout.transform)) return false;
            reason = null;
            return true;
        }

        bool ISparkBoardCopperRoute.OwnsPhysicalRoute(string id, SparkTerminal from, SparkTerminal to,
            SignalWireBuilder builder, bool connected)
        {
            if (builder != wireBuilder || !AutomationActive ||
                !ResolveAutomationSegment(id, out int index, out bool back) || !AutomationRouteState(index)) return false;
            SegmentPads(index, back, out var expectedFrom, out var expectedTo);
            if (!from || !to || from != expectedFrom || to != expectedTo ||
                routes[index].via && !routes[index].via.IsConducting) return false;
            return connected ? SegmentRegistered(index, back)
                : selectedRoute == index && Pending(out var start, out var end) && start == from && end == to;
        }

        IEnumerable<Action> ISparkPanelBoardProcedure.Commission(LevelGamePlayManager evaluator)
        {
            bool Official(int objectiveCount) => stage == objectiveCount &&
                evaluator.SatisfiedTargetCount == objectiveCount && evaluator.HasCurrentElectricalEvaluation;
            Action Power(bool enable) => Action.Panel(enable ? "Energize the 5 V Sensor Matrix bench" : "Isolate before native repair",
                () =>
                {
                    if (supply.IsOutputActive == enable) return false;
                    TogglePower();
                    return supply.IsOutputActive == enable;
                }, () => enable ? trusted && validPower : !supply.IsOutputActive);
            bool StartAcquisition() { TestBoard(); return running; }

            yield return Power(true);
            yield return Action.Await("Verify the native reference and copper objective", () => Official(2));
            foreach (var action in CalibrateAutomationReference()) yield return action;
            yield return Action.Await("Check all calibrated channels with the official evaluator", () => Official(3));
            yield return Action.Panel("Capture a fresh four-channel acquisition sweep", StartAcquisition, () => !running && Official(4));

            for (int i = 0; i < repairProved.Length; i++)
            {
                int index = i;
                yield return Action.Panel($"Set native fault {index + 1}", () => { Inject(index); return fault == index; },
                    () => index == 0 ? !trusted && Math.Abs(measuredReference - 2.37) < .005
                        : index == 1 ? !RouteReady(31)
                        : acquisition.channels[2].status == SensorSampleStatus.Saturated);
                yield return Action.Panel("Read the native diagnostic probe", () => { Diagnose(); return diagnosed; }, () => diagnosed);
                yield return Power(false);
                yield return Action.Panel("Perform authorized PCB rework", () => { Repair(); return pendingRepair == index; },
                    () => pendingRepair == index && fault == -1);
                yield return Power(true);
                foreach (var action in CalibrateAutomationReference()) yield return action;
                yield return Action.Panel("Capture independent post-repair acquisition", StartAcquisition,
                    () => !running && repairProved[index]);
            }

            yield return Action.Await("Verify the three independently qualified repairs", () => Official(5));
            yield return Action.Panel("Arm and open the native W059 service patch", () =>
            {
                ArmW059();
                if (!armed || selectedRoute != SupervisorJumper) return false;
                UndoCopper();
                return true;
            }, () => lossObserved && latched && !trusted && !safetyLamp.IsOutputActive && !RouteReady(SupervisorJumper));
            yield return Action.Copper(design.routes[SupervisorJumper].id, () => SegmentRegistered(SupervisorJumper, false));
            foreach (var action in CalibrateAutomationReference()) yield return action;
            yield return Action.Panel("Reset the native supervisor interlock after recalibration",
                () => { ResetSafety(); return recoveryReset; }, () => !latched && recoveryReset && trusted);
            yield return Action.Panel("Verify recovered acquisition through the official evaluator", StartAcquisition,
                () => !running && evaluator.IsCompleted && evaluator.SatisfiedTargetCount == 6 &&
                    stage == 6 && trusted && acquisition.AllCalibrated);
        }

        private IEnumerable<Action> CalibrateAutomationReference()
        {
            yield return Action.Await("Wait for the independently settled reference", () =>
                trusted && referenceGoodSince >= 0 && acquisition.clock - referenceGoodSince >= .65);
            yield return Action.Panel("Check the native reference",
                () => { CheckReference(); return acquisition.referenceChecked; }, () => acquisition.referenceChecked);
            for (int i = 0; i < 2; i++)
            {
                int standard = i;
                yield return Action.Panel(standard == 0 ? "Apply native zero standards" : "Apply native span standards",
                    () =>
                    {
                        if (standard == 0) ZeroStandard();
                        else SpanStandard();
                        return acquisition.standard == standard;
                    },
                    () => acquisition.clock - acquisition.standardStarted >= .65 &&
                        acquisition.channels.All(channel => acquisition.clock - channel.timestamp <= .1 &&
                            channel.status is not (SensorSampleStatus.Stale or SensorSampleStatus.Saturated or
                                SensorSampleStatus.OpenCircuit or SensorSampleStatus.ReferenceUntrusted)));
                yield return Action.Panel(standard == 0 ? "Record measured zero codes" : "Record measured span codes",
                    () => acquisition.CaptureStandard(out notice), () => standard == 0
                        ? acquisition.channels.All(channel => channel.zeroCaptured) : acquisition.AllCalibrated);
            }
        }
    }
}
