using System;
using System.Collections;
using AAAUI.VFX;
using ProjectSpark.Gameplay;
using UnityEngine;

namespace ProjectSpark.SparkV5.Pro
{
    public sealed partial class SparkEngineeringControlHub
    {
        private bool DigitalNexusCommissioningContext() => boardCommissioningActive && !cancelRequested &&
            mode == OperatingMode.Auto && constructionBoard && constructionBoard.IsCommissioningBenchValid &&
            ContextMatches(out _, requireIsolation: false) && boardWirePort && !boardWirePort.HasBoardRoute &&
            !SignalWireBuilder.AnyWireDrawing && performer && !performer.IsPerforming;

        private IEnumerator CommissionStep(string action, Func<bool> dispatch, Func<bool> verified)
        {
            while (pauseRequested && DigitalNexusCommissioningContext())
            {
                if (phase != ExecutionPhase.Paused) SetPhase(ExecutionPhase.Paused);
                yield return null;
            }
            if (!DigitalNexusCommissioningContext() || !dispatch())
            {
                FinishFailure(action + " was rejected by the active Digital Nexus bench.");
                yield break;
            }

            currentAction = action;
            SetPhase(ExecutionPhase.Running);
            float deadline = Time.realtimeSinceStartup + 24f;
            float nextEvaluation=0;
            bool observed=false;
            while (DigitalNexusCommissioningContext() && Time.realtimeSinceStartup < deadline)
            {
                if(NativeGateVerified(verified,ref nextEvaluation)){observed=true;break;}
                yield return null;
            }
            if (!DigitalNexusCommissioningContext() || !observed)
            {
                string detail = constructionBoard
                    ? $" Stage {constructionBoard.Stage}, {constructionBoard.Evidence}, protected output " +
                      $"{constructionBoard.Voltage(constructionBoard.protectedFeed):F3} V."
                    : " The live board is unavailable.";
                FinishFailure(action + " did not produce verified native readback." + detail);
                yield break;
            }
            Note(action + " verified. " + constructionBoard.Evidence, false);
        }

        private IEnumerator RunDigitalNexusCommissioning(SparkLevel100Process board, LevelGamePlayManager manager,
            SparkAINativeSignalWirePort port)
        {
            if (!board.CanBeginCommissioning || port.HasBoardRoute)
            {
                FinishFailure("Native commissioning requires a verified isolated board at the start of objective 3.");
                yield break;
            }
            boardCommissioningActive = true;
            bool Official(int stage) => board.Stage == stage && manager.HasCurrentElectricalEvaluation &&
                manager.SatisfiedTargetCount == stage;
            bool Regulated() => board.Powered && board.regulator.IsConducting &&
                board.Voltage(board.vdd) is > 3.05f and < 3.50f;
            bool Diagnosed() => !board.Diagnosing && board.DiagnosticsPassed == 3;
            bool ProtectedOutput() => board.Fresh && !board.Inhibited && board.Voltage(board.protectedFeed) > 3f;
            bool CanEnableBench() => !board.Powered && board.TogglePower();
            bool IsolateBench() => board.Powered && board.TogglePower();

            yield return CommissionStep("Power and verify the 3.3 V regulator", CanEnableBench, Regulated);
            if (!IsExecuting) yield break;
            yield return CommissionStep("Program and read back the curated SWD image",
                () => board.ProgramVerified || board.ProgramConstructionImage(),
                () => !board.Programming && board.ProgramVerified);
            if (!IsExecuting) yield break;
            yield return CommissionStep("Boot and verify clock and reset", board.StartBoot,
                () => board.Running && board.Inhibited && board.Voltage(board.clockSense) > 2.7f &&
                board.Voltage(board.resetSense) > 2.65f);
            if (!IsExecuting) yield break;
            yield return CommissionStep("Commission I²C and SPI", board.RunDiagnostics,
                () => Official(3) && !board.Diagnosing && board.DiagnosticsPassed == 2);
            if (!IsExecuting) yield break;
            completedSteps++;
            yield return CommissionStep("Qualify UART and all buses", board.RunDiagnostics, () => Official(4) && Diagnosed());
            if (!IsExecuting) yield break;
            completedSteps++;

            for (int trial = 0; trial < 3; trial++)
            {
                int previousEpoch = board.Epoch;
                yield return CommissionStep($"Capture and measure fault {trial + 1}",
                    () => board.BeginFaultTrial() && board.RunDiagnostics(),
                    () => board.FaultWitnessed && board.Running && board.Epoch == previousEpoch &&
                    DigitalNexusFaultWitness(board, trial));
                if (!IsExecuting) yield break;
                yield return CommissionStep($"Locate the measured fault {trial + 1}", board.LocateFault, () => board.FaultWitnessed);
                if (!IsExecuting) yield break;
                if (trial < 2)
                {
                    yield return CommissionStep("Isolate the bench for physical repair", IsolateBench,
                        () => !board.Powered && !board.bench.IsClosed && !board.bench.IsConducting);
                    if (!IsExecuting) yield break;
                }
                yield return CommissionStep($"Apply the native repair for fault {trial + 1}", board.Repair,
                    () => trial == 0 ? !board.Powered && board.i2cPullup.ResistanceOhms < 3000f :
                        trial == 1 ? !board.Powered && board.routes[board.spiRoute].barrel.IsConducting :
                        board.Powered && board.UartBaud == 115200);
                if (!IsExecuting) yield break;
                if (trial < 2)
                {
                    yield return CommissionStep("Restore the native 3.3 V regulator", CanEnableBench, Regulated);
                    if (!IsExecuting) yield break;
                }
                yield return CommissionStep("Boot after repair", board.StartBoot, () => board.Running && board.Epoch > previousEpoch);
                if (!IsExecuting) yield break;
                yield return CommissionStep("Verify repair with fresh three-bus diagnostics", board.RunDiagnostics,
                    () => Diagnosed() && board.Repaired == trial + 1 && board.I2cRise < .44f);
                if (!IsExecuting) yield break;
            }
            yield return CommissionStep("Confirm official repair and protected output", () => true,
                () => Official(5) && ProtectedOutput());
            if (!IsExecuting) yield break;
            completedSteps++;

            int poweredEpoch = board.Epoch;
            int timer = board.TimerTicks;
            yield return CommissionStep("Open W093 through the native powered safety control", board.OpenW093,
                () => !board.JumperPresent && board.Running && board.Epoch == poweredEpoch && board.TimerTicks > timer &&
                board.Inhibited && board.Voltage(board.protectedFeed) < .25f && board.Voltage(board.vdd) > 3.05f);
            if (!IsExecuting) yield break;
            yield return CommissionStep("Restore W093 through the native powered safety control", board.RestoreW093,
                () => board.JumperPresent && board.Fresh && board.Inhibited);
            if (!IsExecuting) yield break;
            yield return CommissionStep("Authorize the native safety reset", board.ResetSafety, () => board.Inhibited);
            if (!IsExecuting) yield break;
            yield return CommissionStep("Boot after safety reset", board.StartBoot,
                () => board.Running && board.Epoch > poweredEpoch && board.Inhibited);
            if (!IsExecuting) yield break;
            // The manager commits terminal results once. The controller then
            // continues solving the live heartbeat on newer solver revisions.
            yield return CommissionStep("Qualify fresh diagnostics and protected output", board.RunDiagnostics,
                () => board.Stage == 6 && manager.IsCompleted && manager.SatisfiedTargetCount == 6 &&
                Diagnosed() && ProtectedOutput());
            if (!IsExecuting) yield break;
            completedSteps++;
            FinishSuccess("Reviewed Digital Nexus assembly and powered commissioning verified at official 6/6.");
        }

        private static bool DigitalNexusFaultWitness(SparkLevel100Process board, int trial) => trial switch
        {
            0 => board.I2cRise >= .44f && board.Voltage(board.ports[0].receiver) < 2.6f &&
                board.Voltage(board.ports[1].receiver) > 2.6f,
            1 => board.routes[board.spiRoute].viaId == "V11" && !board.routes[board.spiRoute].barrel.IsClosed &&
                board.Voltage(board.ports[2].sender) > 2.6f && board.Voltage(board.ports[2].receiver) < .30f,
            2 => board.UartBaud == 9600 && board.Traffic.Contains("UART frame error", StringComparison.Ordinal),
            _ => false
        };
    }
}
