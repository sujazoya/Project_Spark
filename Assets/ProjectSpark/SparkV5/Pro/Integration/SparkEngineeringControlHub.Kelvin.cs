using System;
using System.Collections;
using AAAUI.VFX;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectSpark.SparkV5.Pro
{
    public sealed partial class SparkEngineeringControlHub
    {
        private SparkLevel37KelvinTest kelvinFixture;
        private bool? kelvinPowerDispatch;

        internal bool OwnsKelvinPowerDispatch(SparkNativeWiringPlan plan, SparkPowerSupply supply, bool desired)
        {
            if (!KelvinContext() || phase != ExecutionPhase.Running || plan != activePlan || !plan.KelvinProcedure ||
                kelvinPowerDispatch != desired || supply != kelvinFixture.source || SignalWireBuilder.AnyWireDrawing)
                return false;
            return !desired || HasKelvinTopology(HasKelvinGate(0) ? 7 : 5);
        }

        private string StartKelvin(SparkNativeWiringPlan plan, LevelGamePlayManager manager, SparkAILevelContext level)
        {
            var fixtures = level.Layout.GetComponentsInChildren<SparkLevel37KelvinTest>(false);
            if (!plan.HasRevisionReview || !deviceOperator || fixtures.Length != 1 || fixtures[0].layout != level.Layout ||
                !fixtures[0].source || !fixtures[0].source.transform.IsChildOf(level.Layout.transform))
                return Message("The reviewed Kelvin procedure needs its exact initialized fixture and virtual supply.");
            for (int i = 0; i < plan.Wires.Count; i++)
                if (!ValidPair(level, plan.Wires[i], out _, out _, out string error))
                    return Message("Kelvin wire " + (i + 1) + ": " + error);
            if (manager.IsCompleted) return Message("The official Kelvin evaluator already reports completion.");

            kelvinFixture = fixtures[0];
            activeRoot = level.Layout.transform;
            activeCircuit = manager.CircuitSystem;
            activePlan = plan;
            completedSteps = 0;
            totalSteps = 20;
            cancelRequested = pauseRequested = false;
            currentAction = "Preparing the reviewed Kelvin procedure";
            WiringOperationRevision++;
            SetPhase(ExecutionPhase.Running);
            activeRoutine = StartCoroutine(GuardV12Routine(ExecuteKelvin(plan, manager)));
            return Message("AUTO started: reviewed Kelvin FORCE and SENSE wiring, native measurements, diagnostics and repair.");
        }

        private bool KelvinContext() => IsExecuting && !cancelRequested && mode == OperatingMode.Auto &&
            kelvinFixture && kelvinFixture.isActiveAndEnabled && kelvinFixture.layout &&
            kelvinFixture.layout.transform == activeRoot && ContextMatches(out _, requireIsolation: false);

        private bool HasKelvinGate(int index) => kelvinFixture.layout.SceneBindings.TryGetComponent(
            SparkLevel37KelvinTest.Gates[index], out var part) && part == kelvinFixture.source;

        private bool HasKelvinTopology(int count)
        {
            var level = SparkAILevelContext.Capture(executive.ActiveLevelManager);
            for (int i = 0; i < count; i++)
            {
                if (!ValidPair(level, activePlan.Wires[i], out var from, out var to, out _) ||
                    !activeCircuit.HasConnectionBetween(from, to)) return false;
            }
            return true;
        }

        private IEnumerator BeforeKelvinAction(string label)
        {
            while (pauseRequested && KelvinContext())
            {
                if (phase != ExecutionPhase.Paused) SetPhase(ExecutionPhase.Paused);
                yield return null;
            }
            if (!KelvinContext()) { FinishFailure("Kelvin fixture, authorization or active layout changed."); yield break; }
            currentAction = label;
            SetPhase(ExecutionPhase.Running);
        }

        private IEnumerator KelvinPower(bool desired, string label, Func<bool> verified)
        {
            yield return BeforeKelvinAction(label);
            if (!IsExecuting) yield break;
            kelvinPowerDispatch = desired;
            bool applied;
            try { applied = deviceOperator && deviceOperator.TrySetKelvinSupply(activePlan, kelvinFixture.source, desired, out _); }
            finally { kelvinPowerDispatch = null; }
            if (!applied || kelvinFixture.source.IsOutputActive != desired)
            { FinishFailure(label + " was rejected by the native Kelvin supply."); yield break; }
            yield return AwaitKelvin(label, verified);
        }

        private IEnumerator KelvinPanel(Button control, string label, Func<bool> verified)
        {
            yield return BeforeKelvinAction(label);
            if (!IsExecuting) yield break;
            if (!verified())
            {
                float deadline = Time.realtimeSinceStartup + 10f;
                while (KelvinContext() && control && !control.IsInteractable() && Time.realtimeSinceStartup < deadline)
                    yield return null;
                if (!KelvinContext() || SignalWireBuilder.AnyWireDrawing || !control || !control.IsInteractable())
                { FinishFailure(label + " did not become available on the native Kelvin panel."); yield break; }
                control.onClick.Invoke();
            }
            yield return AwaitKelvin(label, verified);
        }

        private IEnumerator AwaitKelvin(string label, Func<bool> verified)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (KelvinContext() && !verified() && Time.realtimeSinceStartup < deadline) yield return null;
            if (!KelvinContext() || !verified()) { FinishFailure(label + " did not yield native readback."); yield break; }
            completedSteps++;
            Note(label + " verified by the native Kelvin fixture.", false);
        }

        private IEnumerator ExecuteKelvin(SparkNativeWiringPlan plan, LevelGamePlayManager manager)
        {
            yield return null;
            var fixture = kelvinFixture;
            if (HasKelvinGate(1) && (!fixture.source.IsOutputActive || !HasKelvinTopology(7)))
            {
                FinishFailure("The existing Kelvin measurements require their exact powered topology before resuming.");
                yield break;
            }
            if (!HasKelvinGate(1))
            {
                // FORCE earns the first objective before the isolated SENSE links are attached.
                yield return KelvinPower(false, "Isolate for FORCE wiring", () => !fixture.source.IsOutputActive);
                if (!IsExecuting) yield break;
                for (int i = 0; i < 5; i++)
                {
                    yield return ExecuteReviewedWire(plan, i);
                    if (!IsExecuting) yield break;
                }
                if (!HasKelvinGate(0))
                {
                    yield return KelvinPower(true, "Energize the FORCE loop", () => fixture.readLoop && fixture.readLoop.IsInteractable());
                    if (!IsExecuting) yield break;
                    yield return KelvinPanel(fixture.readLoop, "Measure the FORCE loop", () => HasKelvinGate(0));
                    if (!IsExecuting) yield break;
                }
                else completedSteps += 2;
                yield return KelvinPower(false, "Isolate for SENSE wiring", () =>
                    !fixture.source.IsOutputActive && HasKelvinGate(0) && !HasKelvinGate(1));
                if (!IsExecuting) yield break;
                for (int i = 5; i < 7; i++)
                {
                    yield return ExecuteReviewedWire(plan, i);
                    if (!IsExecuting) yield break;
                }
                yield return KelvinPower(true, "Restore power for Kelvin measurement", () =>
                    fixture.readKelvin && fixture.readKelvin.IsInteractable());
                if (!IsExecuting) yield break;
                yield return KelvinPanel(fixture.readKelvin, "Capture the Kelvin baseline", () => HasKelvinGate(1));
                if (!IsExecuting) yield break;
            }
            else completedSteps = 13;

            yield return KelvinPanel(fixture.loadCase, "Load the lead fault", () => HasKelvinGate(2) ||
                fixture.diagnoseLead && fixture.diagnoseLead.IsInteractable());
            if (!IsExecuting) yield break;
            yield return KelvinPanel(fixture.diagnoseLead, "Diagnose lead resistance", () => HasKelvinGate(2));
            if (!IsExecuting) yield break;
            yield return KelvinPanel(fixture.loadCase, "Load the connector fault", () => HasKelvinGate(3) ||
                fixture.diagnoseConnector && fixture.diagnoseConnector.IsInteractable());
            if (!IsExecuting) yield break;
            yield return KelvinPanel(fixture.diagnoseConnector, "Diagnose connector resistance", () => HasKelvinGate(3));
            if (!IsExecuting) yield break;
            yield return KelvinPanel(fixture.fitConnector, "Fit the connector through the native panel", () => HasKelvinGate(4));
            if (!IsExecuting) yield break;
            yield return KelvinPanel(fixture.replaceLead, "Restore the lead through the native panel", () => HasKelvinGate(5));
            if (!IsExecuting) yield break;
            yield return AwaitKelvin("Official evaluation", () => manager.IsCompleted && manager.HasCurrentElectricalEvaluation &&
                manager.SatisfiedTargetCount == SparkLevel37KelvinTest.Gates.Length && HasKelvinTopology(7));
            if (!IsExecuting) yield break;
            FinishSuccess("Reviewed Kelvin procedure passed all six official objectives.");
        }

        private void ReleaseKelvin(bool isolate)
        {
            if (isolate && kelvinFixture && kelvinFixture.source && kelvinFixture.source.IsOutputActive &&
                (!deviceOperator || !deviceOperator.IsolateInterruptedReplacement(kelvinFixture.source, activeRoot)))
                throw new System.InvalidOperationException("Spark could not confirm isolation of the interrupted Kelvin supply.");
            kelvinFixture = null;
            kelvinPowerDispatch = null;
        }
    }
}
