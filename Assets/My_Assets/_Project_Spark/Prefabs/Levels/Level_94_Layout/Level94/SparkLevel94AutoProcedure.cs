using System;
using System.Collections.Generic;
using AAAUI.VFX;
using ProjectSpark.SparkV5.Pro;
using Action = ProjectSpark.SparkV5.Pro.SparkPanelBoardAction;

namespace ProjectSpark.Gameplay
{
    public sealed partial class SparkLevel94Process : ISparkPanelBoardProcedure
    {
#if UNITY_EDITOR
        internal (int Stage, int Installed, bool Powered, int Repaired, string Evidence) AutoVerificationState =>
            (stage, InstalledCount, supply.IsOutputActive, Array.FindAll(repairs, repaired => repaired).Length,
                ((ISparkPanelBoardProcedure)this).Readback);

        internal bool AutoProtectedDrop => stage == 5 && lost && !RouteConnected(routes[JumperIndex]) &&
            supply.IsOutputActive && validRail && !trusted && !load && !hasShuntSample;

        internal bool AutoBoardComplete => stage == 6 && InstalledCount == parts.Length && AllCopper() &&
            RouteConnected(routes[JumperIndex]) && trusted && reset && lastShunt > .00008f &&
            Array.TrueForAll(repairs, repaired => repaired);
#endif

        SparkLevelLayout ISparkPanelBoardProcedure.Layout => this ? layout : null;
        bool ISparkPanelBoardProcedure.CanStart => IsAutomationBoardActive && !supply.IsOutputActive && stage <= 3;
        bool ISparkPanelBoardProcedure.CanContinue => IsAutomationBoardActive;
        bool ISparkPanelBoardProcedure.Isolated => supply && !supply.IsOutputActive;
        int ISparkPanelBoardProcedure.IsolatedObjectiveCount => 3;
        int ISparkPanelBoardProcedure.FinalObjectiveCount => 6;
        string ISparkPanelBoardProcedure.Readback => this
            ? $"Stage {stage}, rail {railVoltage:F2} V, feedback {feedbackVoltage:F2} V. {notice}"
            : "The Board Foundry layout was unloaded.";

        private bool IsAutomationBoardActive => this && isActiveAndEnabled && Active && wireBuilder && supply &&
            assemblyDevices != null;

        void ISparkPanelBoardProcedure.Isolate()
        {
            if (IsAutomationBoardActive && supply.IsOutputActive) TogglePower();
        }

        IEnumerable<Action> ISparkPanelBoardProcedure.Assembly()
        {
            for (int i = 0; i < CopperCount; i++)
            {
                int index = i;
                yield return Action.Panel($"Inspect native net W{index + 1:D3}", () =>
                {
                    if (stage != 0 || supply.IsOutputActive) return false;
                    SelectRoute(index - route);
                    InspectNet();
                    return inspected.Contains(index);
                }, () => inspected.Contains(index), reconcile: true);
            }
            for (int i = 0; i < parts.Length; i++)
            {
                int index = i;
                yield return Action.Panel("Match, align, fit and solder " + references[index],
                    () => FitAutomationPart(index), () => parts[index].activeSelf, reconcile: true);
            }
            for (int i = 0; i < routes.Length; i++)
            {
                int index = i;
                var item = routes[index];
                if (item.via)
                    yield return Action.Panel("Plate native via " + item.viaName, () =>
                    {
                        if (stage != 2 || supply.IsOutputActive) return false;
                        SelectRoute(index - route);
                        FrontCopper();
                        FitVia();
                        return route == index && item.via.IsClosed;
                    }, () => item.via.IsConducting, reconcile: true);
                yield return Action.Copper(AutomationSegmentId(index, false), () => AutomationSegmentConnected(index, false));
                if (item.via)
                    yield return Action.Copper(AutomationSegmentId(index, true), () => AutomationSegmentConnected(index, true));
            }
            yield return Action.Await("Verify isolated copper and W035", () =>
                stage == 3 && AllCopper() && RouteConnected(routes[JumperIndex]));
        }

        private bool FitAutomationPart(int index)
        {
            if (stage != 1 || supply.IsOutputActive) return false;
            for (int i = 0; part != index && i < parts.Length; i++) NextPart();
            if (part != index) return false;
            MatchPart();
            for (int i = 0; orientation != 0 && i < 3; i++) RotatePart();
            FitPart();
            if (!fitted) return false;
            SolderPart();
            return parts[index].activeSelf;
        }

        private string AutomationSegmentId(int index, bool back) =>
            $"W{index + 1:D3}" + (routes[index].via ? (back ? " back" : " front") : "");

        private bool ResolveAutomationSegment(string id, out int index, out bool back)
        {
            index = -1;
            back = false;
            if (string.IsNullOrEmpty(id) || id.Length < 4 || id[0] != 'W' ||
                !int.TryParse(id.AsSpan(1, 3), out int number) || number < 1 || number > routes.Length) return false;
            index = number - 1;
            back = id.EndsWith(" back", StringComparison.Ordinal);
            return (!back || routes[index].via) && AutomationSegmentId(index, back) == id;
        }

        private void AutomationSegmentPads(int index, bool back, out SparkTerminal from, out SparkTerminal to)
        {
            var item = routes[index];
            from = back ? item.viaBottom : item.from;
            to = item.via && !back ? item.viaTop : item.to;
        }

        private bool AutomationSegmentConnected(int index, bool back)
        {
            AutomationSegmentPads(index, back, out var from, out var to);
            return manager.CircuitSystem.HasConnectionBetween(from, to);
        }

        private bool AutomationRoutingPhase(int index) => IsAutomationBoardActive &&
            (!supply.IsOutputActive
                ? index == JumperIndex ? stage == 3 && AllCopper() : stage is 2 or 3
                : stage == 5 && lost && index == JumperIndex);

        bool ISparkBoardCopperRoute.TryPreparePhysicalRoute(string id, out SparkTerminal from,
            out SparkTerminal to, out string reason)
        {
            from = to = null;
            reason = "The native tool must be idle on the exact reviewed Board Foundry segment and layer.";
            if (!IsAutomationBoardActive || SignalWireBuilder.AnyWireDrawing ||
                !ResolveAutomationSegment(id, out int index, out bool back) || !AutomationRoutingPhase(index)) return false;
            SelectRoute(index - route);
            if (back) BackCopper();
            AutomationSegmentPads(index, back, out var expectedFrom, out var expectedTo);
            if (route != index || !PendingPads(out from, out to) || from != expectedFrom || to != expectedTo ||
                !from.transform.IsChildOf(layout.transform) || !to.transform.IsChildOf(layout.transform)) return false;
            reason = null;
            return true;
        }

        bool ISparkBoardCopperRoute.OwnsPhysicalRoute(string id, SparkTerminal from, SparkTerminal to,
            SignalWireBuilder builder, bool connected)
        {
            if (!IsAutomationBoardActive || builder != wireBuilder ||
                !ResolveAutomationSegment(id, out int index, out bool back) || !AutomationRoutingPhase(index)) return false;
            AutomationSegmentPads(index, back, out var expectedFrom, out var expectedTo);
            if (!from || !to || from != expectedFrom || to != expectedTo ||
                routes[index].via && !routes[index].via.IsConducting) return false;
            return connected ? AutomationSegmentConnected(index, back)
                : route == index && PendingPads(out var start, out var end) && start == from && end == to;
        }

        IEnumerable<Action> ISparkPanelBoardProcedure.Commission(LevelGamePlayManager evaluator)
        {
            bool Official(int objectiveCount) => stage == objectiveCount && evaluator.SatisfiedTargetCount == objectiveCount &&
                evaluator.HasCurrentElectricalEvaluation;
            bool Capture() { TestBoard(); return running; }
            Action Power(bool enable) => Action.Panel(enable ? "Energize the Board Foundry bench" : "Isolate before rework",
                () =>
                {
                    if (supply.IsOutputActive == enable) return false;
                    TogglePower();
                    return supply.IsOutputActive == enable;
                }, () => enable ? validRail && trusted : !supply.IsOutputActive);
            Action Calibrate() => Action.Panel("Measure fresh native rail and W035 feedback",
                () => { Measure(); return calibrated; }, () => calibrated && trusted);
            yield return Power(true);
            yield return Calibrate();
            yield return Action.Panel("Qualify the live rail and load-current sample", Capture, () => !running && Official(4));
            for (int i = 0; i < repairs.Length; i++)
            {
                int index = i;
                yield return Action.Panel($"Set native fault {index + 1}", () => { Inject(index); return fault == index; },
                    () => index == 0 ? !RouteConnected(routes[29]) : index == 1 ? pullup.Resistance > 45000 : bridge.IsClosed);
                yield return Action.Panel("Diagnose the active fault", () => { Measure(); return measured; }, () => measured);
                yield return Power(false);
                yield return Action.Panel("Repair the native fault", () => { Repair(); return repairedPending == index; },
                    () => repairedPending == index && fault < 0);
                yield return Power(true);
                yield return Calibrate();
                yield return Action.Panel("Capture an independent repair qualification", Capture, () => !running && repairs[index]);
            }
            yield return Action.Await("Verify all three qualified repairs", () => Official(5) && trusted);
            yield return Action.Panel("Arm and open W035", () =>
            {
                ArmJumper();
                if (!armed || route != JumperIndex) return false;
                UndoCopper();
                return true;
            }, () => lost && !RouteConnected(routes[JumperIndex]) && !trusted && !load && !hasShuntSample);
            yield return Action.Copper(AutomationSegmentId(JumperIndex, false), () => AutomationSegmentConnected(JumperIndex, false));
            yield return Action.Await("Wait for solved W035 feedback with the load inhibited", () => lost && trusted && !load);
            yield return Action.Panel("Measure feedback and reset the native interlock", () =>
            {
                Measure();
                if (!measured) return false;
                ResetSafety();
                return reset;
            }, () => reset && !lost && trusted && calibrated);
            yield return Action.Panel("Qualify the protected output and all six objectives", Capture,
                () => !running && reset && trusted && lastShunt > .00008f && stage == 6 &&
                    evaluator.IsCompleted && evaluator.SatisfiedTargetCount == 6);
        }
    }
}
