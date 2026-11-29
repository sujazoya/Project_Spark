using System;
using System.Collections.Generic;
using AAAUI.VFX;
using ProjectSpark.SparkV5.Pro;
using Action = ProjectSpark.SparkV5.Pro.SparkPanelBoardAction;

namespace ProjectSpark.Gameplay
{
    public sealed partial class SparkLevel95Process : ISparkPanelBoardProcedure
    {
#if UNITY_EDITOR
        internal (int Stage, int Installed, bool Powered, int Repaired, string Evidence) AutoVerificationState =>
            (stage, InstalledCount, supply.IsOutputActive, Array.FindAll(repairs, repaired => repaired).Length,
                ((ISparkPanelBoardProcedure)this).Readback);

        internal bool AutoProtectedDrop => stage == 5 && lost && !RouteConnected(routes[JumperIndex]) && !LogicOutputEnabled && rawHz > 0;

        internal bool AutoBoardComplete => stage == 6 && InstalledCount == parts.Length && PlatedCount == 10 &&
            AllCopper() && RouteConnected(routes[JumperIndex]) && trusted && reset && LogicOutputEnabled &&
            provedDuty == 7 && Array.TrueForAll(repairs, repaired => repaired);
#endif

        SparkLevelLayout ISparkPanelBoardProcedure.Layout => this ? layout : null;
        bool ISparkPanelBoardProcedure.CanStart => AutoBoardActive && !supply.IsOutputActive && stage is 0 or 1;
        bool ISparkPanelBoardProcedure.CanContinue => AutoBoardActive;
        bool ISparkPanelBoardProcedure.Isolated => supply && !supply.IsOutputActive;
        int ISparkPanelBoardProcedure.IsolatedObjectiveCount => 1;
        int ISparkPanelBoardProcedure.FinalObjectiveCount => 6;
        string ISparkPanelBoardProcedure.Readback => this
            ? $"Stage {stage}, raw clock {rawHz:F1} Hz, divided clock {dividedHz:F1} Hz. {notice}"
            : "The Pulse Architect board was unloaded.";

        private bool AutoBoardActive => this && isActiveAndEnabled && Active && wireBuilder && supply && assemblyDevices != null;

        void ISparkPanelBoardProcedure.Isolate()
        {
            if (AutoBoardActive && supply.IsOutputActive) TogglePower();
        }

        IEnumerable<Action> ISparkPanelBoardProcedure.Assembly()
        {
            for (int i = 0; i < CopperCount; i++)
            {
                int index = i;
                yield return Action.Panel($"Inspect native net W{index + 1:D3}",
                    () => InspectAutoNet(index), () => inspected.Contains(index), reconcile: true);
            }
            for (int i = 0; i < parts.Length; i++)
            {
                int index = i;
                yield return Action.Panel("Match, align, fit and solder " + references[index],
                    () => FitAutoPart(index), () => parts[index].activeSelf, reconcile: true);
            }
            yield return Action.Await("Verify the native assembly gate", () => stage == 1 && InstalledCount == parts.Length);
            for (int i = 0; i < routes.Length; i++)
            {
                int index = i;
                var item = routes[index];
                if (item.via)
                    yield return Action.Panel("Plate native via " + item.viaName, () => PlateAutoVia(index),
                        () => item.via.IsClosed && item.via.IsConducting, reconcile: true);
                string front = SegmentId(index, false);
                yield return Action.Copper(front, () => SegmentConnected(index, false));
                if (item.via)
                    yield return Action.Copper(SegmentId(index, true), () => SegmentConnected(index, true));
            }
            yield return Action.Await("Verify all copper segments and W049 before energizing",
                () => stage == 1 && AllCopper() && RouteConnected(routes[JumperIndex]));
        }

        private bool InspectAutoNet(int index)
        {
            if (!AutoBoardActive || stage != 0 || InAssembly || supply.IsOutputActive) return false;
            SelectRoute(index - route);
            InspectNet();
            return inspected.Contains(index);
        }

        private bool FitAutoPart(int index)
        {
            if (!AutoBoardActive || !InAssembly || supply.IsOutputActive) return false;
            for (int i = 0; part != index && i < parts.Length; i++) NextPart();
            if (part != index) return false;
            MatchPart();
            for (int i = 0; orientation != 0 && i < 3; i++) RotatePart();
            FitPart();
            if (!fitted) return false;
            SolderPart();
            return parts[index].activeSelf;
        }

        private bool PlateAutoVia(int index)
        {
            if (!AutoBoardActive || stage != 1 || supply.IsOutputActive) return false;
            SelectRoute(index - route);
            FrontCopper();
            FitVia();
            return route == index && routes[index].via.IsConducting;
        }

        private string SegmentId(int index, bool back) =>
            $"W{index + 1:D3}" + (routes[index].via ? (back ? " back" : " front") : "");

        private bool ResolveAutoSegment(string id, out int index, out bool back)
        {
            index = -1;
            back = false;
            if (string.IsNullOrEmpty(id) || id.Length < 4 || id[0] != 'W' ||
                !int.TryParse(id.AsSpan(1, 3), out int number) || number < 1 || number > routes.Length) return false;
            index = number - 1;
            back = id.EndsWith(" back", StringComparison.Ordinal);
            return (!back || routes[index].via) && SegmentId(index, back) == id;
        }

        private void SegmentPads(int index, bool back, out SparkTerminal a, out SparkTerminal b)
        {
            var item = routes[index];
            a = back ? item.viaBottom : item.from;
            b = item.via && !back ? item.viaTop : item.to;
        }

        private bool SegmentConnected(int index, bool back)
        {
            SegmentPads(index, back, out var a, out var b);
            return manager.CircuitSystem.HasConnectionBetween(a, b);
        }

        private bool AutoRoutingPhase(int index) => AutoBoardActive &&
            (stage == 1 && !supply.IsOutputActive && (index != JumperIndex || AllCopper()) ||
             stage == 5 && supply.IsOutputActive && lost && index == JumperIndex);

        bool ISparkBoardCopperRoute.TryPreparePhysicalRoute(string id, out SparkTerminal from,
            out SparkTerminal to, out string reason)
        {
            from = to = null;
            reason = "The native tool must be idle on the exact reviewed Pulse Architect segment and layer.";
            if (!AutoBoardActive || SignalWireBuilder.AnyWireDrawing || !ResolveAutoSegment(id, out int index, out bool back) ||
                !AutoRoutingPhase(index)) return false;
            SelectRoute(index - route);
            if (back) BackCopper();
            SegmentPads(index, back, out var expectedStart, out var expectedEnd);
            if (route != index || !PendingPads(out from, out to) || from != expectedStart || to != expectedEnd ||
                !from.transform.IsChildOf(layout.transform) || !to.transform.IsChildOf(layout.transform)) return false;
            reason = null;
            return true;
        }

        bool ISparkBoardCopperRoute.OwnsPhysicalRoute(string id, SparkTerminal from, SparkTerminal to,
            SignalWireBuilder builder, bool connected)
        {
            if (!AutoBoardActive || builder != wireBuilder || !ResolveAutoSegment(id, out int index, out bool back) ||
                !AutoRoutingPhase(index)) return false;
            SegmentPads(index, back, out var expectedStart, out var expectedEnd);
            if (!from || !to || from != expectedStart || to != expectedEnd ||
                (routes[index].via && !routes[index].via.IsConducting)) return false;
            return connected ? SegmentConnected(index, back)
                : route == index && PendingPads(out var start, out var end) && start == from && end == to;
        }

        IEnumerable<Action> ISparkPanelBoardProcedure.Commission(LevelGamePlayManager evaluator)
        {
            bool Official(int value) => stage == value && evaluator.SatisfiedTargetCount == value && evaluator.HasCurrentElectricalEvaluation;
            bool PowerOn() { if (supply.IsOutputActive) return false; TogglePower(); return supply.IsOutputActive; }
            bool PowerOff() { if (!supply.IsOutputActive) return false; TogglePower(); return !supply.IsOutputActive; }
            bool Capture() { TestBoard(); return running; }
            yield return Action.Panel("Power and qualify the native monitor rail and W049", PowerOn,
                () => validRail && trusted && Official(2));
            yield return Action.Panel("Capture native raw and divided clocks", Capture, () => !running && Official(3));
            for (int bit = 0; bit < 3; bit++)
            {
                int mask = 1 << bit;
                int duty = 25 * (bit + 1);
                yield return Action.Panel($"Set and settle the native {duty}% reference",
                    () => { SetDuty(duty); return requestedDuty == duty; },
                    () => Math.Abs(actualDuty - duty / 100f) < .025f);
                yield return Action.Panel($"Capture the native {duty}% PWM load", Capture,
                    () => !running && (provedDuty & mask) != 0);
            }
            yield return Action.Await("Verify all three duty ranges", () => Official(4) && provedDuty == 7);
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                yield return Action.Panel($"Set native fault {index + 1}", () => { Inject(index); return fault == index; },
                    () => index == 0 ? rawHz > 0 && dividedHz == 0 && !RouteConnected(routes[27])
                        : index == 1 ? rawHz is > 400 and < 550 : bridge.IsClosed);
                yield return Action.Panel($"Measure native fault {index + 1}", () => { Measure(); return measured; }, () => measured);
                yield return Action.Panel("Isolate the native supply before rework", PowerOff, () => !supply.IsOutputActive);
                yield return Action.Panel($"Repair native fault {index + 1}", () => { Repair(); return repairedPending == index; },
                    () => repairedPending == index && fault < 0);
                yield return Action.Panel("Restore the native monitor rail and feedback", PowerOn, () => validRail && trusted);
                yield return Action.Panel("Capture the independent repair retest", Capture, () => !running && repairs[index]);
            }
            yield return Action.Await("Check all three native repairs", () => Official(5) && trusted);
            yield return Action.Panel("Arm and open W049", () =>
                { ArmJumper(); if (!armed || route != JumperIndex) return false; UndoCopper(); return true; },
                () => lost && !RouteConnected(routes[JumperIndex]) && !LogicOutputEnabled && rawHz > 0);
            yield return Action.Copper(SegmentId(JumperIndex, false), () => SegmentConnected(JumperIndex, false));
            yield return Action.Await("Wait for fresh W049 feedback while the output is inhibited", () => lost && trusted && !LogicOutputEnabled);
            yield return Action.Panel("Measure feedback and reset the native interlock",
                () => { Measure(); if (!measured) return false; ResetSafety(); return reset; },
                () => reset && !lost && trusted);
            yield return Action.Panel("Capture the protected output and all six objectives", Capture,
                () => !running && reset && LogicOutputEnabled && stage == 6 &&
                    evaluator.IsCompleted && evaluator.SatisfiedTargetCount == 6);
        }
    }
}
