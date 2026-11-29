using System.Collections.Generic;
using AAAUI.VFX;
using ProjectSpark.SparkV5.Pro;
using UnityEngine;
using Action = ProjectSpark.SparkV5.Pro.SparkPanelBoardAction;

namespace ProjectSpark.Gameplay
{
    public sealed partial class SparkLevel99Process : ISparkPanelBoardProcedure
    {
        private bool AutoBoardActive => this && isActiveAndEnabled && manager && manager.LayoutLoader &&
            layout && manager.LayoutLoader.ActiveLayout == layout && wire && !unauthorized &&
            bench && bench.IsClosed == powered && bench.IsConducting == powered;

        SparkLevelLayout ISparkPanelBoardProcedure.Layout => this ? layout : null;
        bool ISparkPanelBoardProcedure.CanStart => AutoBoardActive && !powered && stage is >= 0 and <= 2 &&
            !Programming && !Diagnosing && activeFault == -1 && repaired == 0 && !interrupted;
        bool ISparkPanelBoardProcedure.CanContinue => AutoBoardActive;
        bool ISparkPanelBoardProcedure.Isolated => !powered && bench && !bench.IsClosed && !bench.IsConducting;
        int ISparkPanelBoardProcedure.IsolatedObjectiveCount => 2;
        int ISparkPanelBoardProcedure.FinalObjectiveCount => 6;
        string ISparkPanelBoardProcedure.Readback => this
            ? $"Level 99 stage {Stage}, {Evidence}, protected feed {Voltage(protectedFeed):F3} V."
            : "The Silicon Brain board was unloaded.";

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
            yield return Action.Await("Verify Silicon Brain continuity and W083",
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

        IEnumerable<Action> ISparkPanelBoardProcedure.Commission(LevelGamePlayManager evaluator)
        {
            bool Official(int objective) => stage == objective && evaluator.HasCurrentElectricalEvaluation &&
                evaluator.SatisfiedTargetCount == objective;
            bool StartPower() => !powered && TogglePower();
            bool RailReady() => powered && regulator.IsConducting && Voltage(vdd) is > 3.05f and < 3.50f;
            bool Diagnosed() => !Diagnosing && DiagnosticsPassed == 5;
            bool Protected() => Fresh && !Inhibited && Voltage(protectedFeed) > 3f;

            yield return Action.Panel("Energize and verify the native 3.3 V regulator", StartPower, RailReady);
            yield return Action.Panel("Program and read back the curated SWD image", ProgramAutoImage,
                () => !Programming && ProgramVerified);
            yield return Action.Panel("Boot and qualify Y1 and reset", StartBoot,
                () => Official(3) && Running && Voltage(clockSense) > 2.7f && Voltage(resetSense) > 2.65f);
            yield return Action.Panel("Qualify GPIO, timer, SPI, I²C and watchdog", RunDiagnostics,
                () => Official(4) && Diagnosed());

            for (int index = 0; index < FaultNames.Length; index++)
            {
                int trial = index;
                int previousEpoch = Epoch;
                yield return Action.Panel("Measure " + FaultNames[trial],
                    () => BeginFaultTrial() && (trial == 1 ? RunDiagnostics() : StartBoot()),
                    () => FaultWitnessed && Epoch == previousEpoch &&
                        (trial == 1 ? Running && Voltage(spiSense) < .25f &&
                            routes[spiRoute].viaId == "V11" && !routes[spiRoute].barrel.IsClosed : boot == Boot.Halt));
                yield return Action.Panel("Isolate the bench for " + FaultNames[trial],
                    () => powered && TogglePower(), () => !powered && !bench.IsConducting && !regulator.IsConducting);
                yield return Action.Panel("Locate and repair " + FaultNames[trial], () => LocateFault() && Repair(),
                    () => !powered && reworked && (trial != 1 || routes[spiRoute].barrel.IsConducting));
                yield return Action.Panel("Restore native bench power", StartPower, RailReady);
                yield return Action.Panel("Verify a newer boot after repair", StartBoot, () => Running && Epoch > previousEpoch);
                yield return Action.Panel("Verify all five peripheral tests after repair", RunDiagnostics,
                    () => Diagnosed() && Repaired == trial + 1);
            }

            yield return Action.Await("Confirm all three repairs and protected output", () => Official(5) && Protected());
            int poweredEpoch = Epoch;
            int runningTimer = TimerTicks;
            yield return Action.Panel("Open W083 through the native powered safety control", OpenW083,
                () => !HasWire(jumper) && Running && Epoch == poweredEpoch && TimerTicks > runningTimer &&
                    Inhibited && Voltage(protectedFeed) < .25f && Voltage(vdd) > 3.05f);
            yield return Action.Panel("Restore W083 through the native powered safety control", RestoreW083,
                () => JumperPresent && Fresh && Inhibited);
            yield return Action.Panel("Authorize the native safety reset", ResetSafety, () => safetyReset && Inhibited);
            yield return Action.Panel("Boot after safety reset", StartBoot, () => Running && Epoch > poweredEpoch && Inhibited);
            yield return Action.Panel("Verify fresh peripherals and protected output", RunDiagnostics,
                () => stage == 6 && evaluator.IsCompleted && evaluator.SatisfiedTargetCount == 6 && Diagnosed() && Protected());
        }

        private bool ProgramAutoImage()
        {
            if (ProgramVerified) return true;
            for (int i = 0; i < 2 && selectedImage != SparkLevel99Firmware.Image.Diagnostic; i++) CycleImage();
            return selectedImage == SparkLevel99Firmware.Image.Diagnostic && Program();
        }
    }
}
