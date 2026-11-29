using System;
using System.Collections.Generic;
using AAAUI.VFX;
using ProjectSpark.SparkV5.Pro;
using UnityEngine;
using Action = ProjectSpark.SparkV5.Pro.SparkPanelBoardAction;

namespace ProjectSpark.Gameplay
{
    public sealed partial class SparkLevel98Process : ISparkPanelBoardProcedure, ISparkBoardMotionPlanning
    {
        bool ISparkBoardMotionPlanning.PlanPickupDetour(string routeId) => routeId is "W029" or "W050";
        bool ISparkBoardMotionPlanning.PlanWithdrawal(string routeId) => false;
        bool ISparkBoardMotionPlanning.PlanShortLeadStance(string routeId) => routeId == "W034";
        bool ISparkBoardMotionPlanning.PlanWidePickupTurns(string routeId) => routeId == "W050";

        private bool AutoBoardActive => this && isActiveAndEnabled && manager && manager.LayoutLoader &&
            layout && manager.LayoutLoader.ActiveLayout == layout && wire && !unauthorized &&
            bench && bench.IsClosed == powered && bench.IsConducting == powered;

        SparkLevelLayout ISparkPanelBoardProcedure.Layout => this ? layout : null;
        bool ISparkPanelBoardProcedure.CanStart => AutoBoardActive && !powered && stage is >= 0 and <= 2 &&
            !Busy && activeFault == -1 && repaired == 0 && !interrupted;
        bool ISparkPanelBoardProcedure.CanContinue => AutoBoardActive;
        bool ISparkPanelBoardProcedure.Isolated => !powered && bench && !bench.IsClosed && !bench.IsConducting;
        int ISparkPanelBoardProcedure.IsolatedObjectiveCount => 2;
        int ISparkPanelBoardProcedure.FinalObjectiveCount => 6;
        string ISparkPanelBoardProcedure.Readback => this
            ? $"Level 98 stage {Stage}, {Evidence.Replace("\n", " | ")}, load {LoadVoltage:F3} V and {LoadCurrent:F3} A."
            : "The Transient Shield board was unloaded.";

        void ISparkPanelBoardProcedure.Isolate()
        {
            if (this && manager && manager.LayoutLoader && manager.LayoutLoader.ActiveLayout == layout && powered)
                TogglePower();
        }

        IEnumerable<Action> ISparkPanelBoardProcedure.Assembly()
        {
            for (int index = 0; index < parts.Length; index++)
            {
                int slot = index;
                var part = parts[slot];
                yield return Action.Panel("Fit and solder " + part.label,
                    () => AssembleSlot(slot), () => part.contact.IsClosed, reconcile: true);
            }
            yield return Action.Await("Wait for the native solder gate", () => stage >= 1 && installed == PartCount);
            for (int index = 0; index <= routes.Length; index++)
            {
                int slot = index;
                var route = slot == routes.Length ? jumper : routes[slot];
                if (route.barrel)
                    yield return Action.Panel("Plate " + route.viaId + " for " + route.id, () => PlateRoute(slot),
                        () => route.barrel.IsConducting, reconcile: true);
                yield return Action.Copper(route.id, () => HasWire(route));
            }
            yield return Action.Await("Verify Transient Shield continuity and W075",
                () => stage == 2 && Construction && HasWire(jumper));
        }

        private bool AssembleSlot(int slot)
        {
            if (!AutoBoardActive || powered || stage != 0 || SignalWireBuilder.AnyWireDrawing) return false;
            var part = parts[slot];
            if (!part.model || !part.footprint || !part.contact ||
                !part.model.transform.IsChildOf(layout.transform) || !part.footprint.IsChildOf(layout.transform) ||
                !part.contact.transform.IsChildOf(layout.transform)) return false;
            SelectFootprint(slot);
            SelectPart(slot);
            return FitPart() && seated && footprint == slot && Solder() && part.contact.IsClosed;
        }

        private bool PlateRoute(int slot)
        {
            if (!AutoBoardActive || powered || stage != 1 || SignalWireBuilder.AnyWireDrawing) return false;
            var route = routes[slot];
            if (!route.barrel || !route.barrel.transform.IsChildOf(layout.transform)) return false;
            SelectRoute(slot);
            return PlateVia() && route.barrel.IsConducting;
        }

        bool ISparkBoardCopperRoute.TryPreparePhysicalRoute(string routeId, out SparkTerminal from,
            out SparkTerminal to, out string reason)
        {
            from = to = null;
            reason = "The native Transient Shield copper route is unavailable or its via is open.";
            if (!AutoBoardActive || powered || stage != 1 || SignalWireBuilder.AnyWireDrawing) return false;
            var route = FindAutoRoute(routeId);
            if (!ValidAutoRoute(route) || HasWire(route)) return false;
            SelectRoute(route == jumper ? routes.Length : Array.IndexOf(routes, route));
            from = route.from;
            to = route.to;
            reason = null;
            return true;
        }

        bool ISparkBoardCopperRoute.OwnsPhysicalRoute(string routeId, SparkTerminal from, SparkTerminal to,
            SignalWireBuilder builder, bool routeMayBeConnected)
        {
            if (!AutoBoardActive || powered || wire != builder ||
                (stage != 1 && !(routeMayBeConnected && stage == 2))) return false;
            var route = routeMayBeConnected ? FindAutoRoute(routeId) : Selected;
            return ValidAutoRoute(route) && route.id == routeId && route.from == from && route.to == to &&
                (routeMayBeConnected ? HasWire(route) : MayConnect(route));
        }

        private Route FindAutoRoute(string routeId) =>
            routeId == jumper.id ? jumper : Array.Find(routes, route => route != null && route.id == routeId);

        private bool ValidAutoRoute(Route route) => route != null && route.from && route.to &&
            route.from.isActiveAndEnabled && route.to.isActiveAndEnabled &&
            route.from.transform.IsChildOf(layout.transform) && route.to.transform.IsChildOf(layout.transform) &&
            (route == jumper ? Construction : !route.barrel || route.barrel.IsConducting);

        IEnumerable<Action> ISparkPanelBoardProcedure.Commission(LevelGamePlayManager evaluator)
        {
            int evaluatedStage = -1;
            bool Official(int target)
            {
                if (stage != target) return false;
                // The powered bench advances transient solves while the manager queues its readback.
                // Read the native evaluator at the achieved stage before another sample can supersede it.
                if (evaluatedStage != target && !evaluator.HasCurrentElectricalEvaluation)
                {
                    evaluatedStage = target;
                    evaluator.EvaluateNow();
                }
                return evaluator.HasCurrentElectricalEvaluation && evaluator.SatisfiedTargetCount == target;
            }
            bool StartPower() => !powered && TogglePower();
            bool CanCalibrate() => SuppliesReady && Fresh && SenseValid && (Inhibited || LoadCurrent is >= .40f and <= .61f);
            bool QualifiedLoad() => Fresh && !Inhibited && LoadCurrent > .4f;

            yield return Action.Panel("Apply 12 V and qualify the regulated rails and Kelvin readings", StartPower, CanCalibrate);
            yield return Action.Panel("Calibrate the native probe and scope", Calibrate, () => Calibrated && Official(3));
            yield return Action.Panel("Capture healthy load steps", RunProfiles, () => !Busy && Official(4));

            for (int index = 0; index < FaultNames.Length; index++)
            {
                int trial = index;
                yield return Action.Panel("Set the native fault trial for " + FaultNames[trial], BeginFaultTrial,
                    () => activeFault == trial && Fresh && !Inhibited);
                yield return Action.Panel("Measure the fault on the scope", RunProfiles, () => !Busy && FaultWitnessed);
                yield return Action.Panel("Isolate bench power for rework", () => powered && TogglePower(),
                    () => !powered && !bench.IsConducting && !coreEnable.IsConducting);
                yield return Action.Panel("Locate and repair " + FaultNames[trial], () => LocateFault() && Repair(),
                    () => reworked && Construction && !powered);
                yield return Action.Panel("Restore the native rails and Kelvin readings", StartPower, CanCalibrate);
                yield return Action.Panel("Recalibrate after repair", Calibrate, () => Calibrated);
                yield return Action.Panel("Qualify repair with a fresh load capture", RunProfiles,
                    () => !Busy && Repaired == trial + 1);
            }
            yield return Action.Await("Confirm three repairs and live protected load", () => Official(5) && QualifiedLoad());
            yield return Action.Panel("Open W075 through the native powered safety control", OpenW075,
                () => !HasWire(jumper) && Inhibited && LoadCurrent < .025f &&
                    Voltage(standby) > 11f && Voltage(mainRail) > 4.8f);
            yield return Action.Panel("Restore W075 and wait for fresh edges with the load inhibited", RestoreW075,
                () => JumperPresent && Inhibited && CanCalibrate());
            yield return Action.Panel("Collect fresh calibration while inhibited", Calibrate, () => Calibrated && Inhibited);
            yield return Action.Panel("Authorize the native safety reset", ResetSafety, () => resetAuthorized && QualifiedLoad());
            yield return Action.Panel("Recertify using fresh load captures and protected output", RunProfiles,
                () => !Busy && Official(6) && evaluator.IsCompleted && QualifiedLoad());
        }
    }
}
