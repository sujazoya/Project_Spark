using System;
using System.Collections;
using System.Linq;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.Gameplay;
using UnityEngine;

namespace ProjectSpark.SparkV5.Pro
{
    public sealed partial class SparkEngineeringControlHub
    {
        private SparkPowerSupply constructionSupply;
        private bool? constructionPowerDispatch;
        private bool constructionEnergized;

        private bool TryBindConstructionSupply(SparkAILevelContext level, SparkNativeWiringPlan plan,
            out SparkPowerSupply supply, out string reason)
        {
            supply = null;
            reason = "Reviewed commissioning requires one exact, active native supply and its authored terminal pair.";
            if (!deviceOperator || !plan.HasRevisionReview || !level.Layout.SceneBindings.TryGetComponent(plan.CompletionSupplyId, out var device) ||
                device is not SparkPowerSupply source || !source.isActiveAndEnabled || !source.transform.IsChildOf(level.Layout.transform)) return false;
            var binding = level.Definition.PowerSources.Where(candidate => candidate != null &&
                string.Equals(candidate.SourceName, plan.CompletionSupplyId, StringComparison.Ordinal)).ToArray();
            if (binding.Length != 1) return false;
            var bindings = level.Layout.SceneBindings;
            var positiveStatus = bindings.ResolveLiveTerminal(level.Layout, binding[0].PositiveTerminalId, out var positive);
            var negativeStatus = bindings.ResolveLiveTerminal(level.Layout, binding[0].NegativeTerminalId, out var negative);
            if (positiveStatus != SparkLevelSceneBindings.TerminalResolution.Resolved ||
                negativeStatus != SparkLevelSceneBindings.TerminalResolution.Resolved || positive == negative ||
                positive != source.PositiveTerminal || negative != source.NegativeTerminal)
            {
                reason = $"Reviewed supply terminal ownership differs from the live binding. Positive {positiveStatus}, negative {negativeStatus}.";
                return false;
            }
            if (level.Layout.GetComponentsInChildren<SparkPowerSupply>(true).Any(other =>
                other && other.IsOutputActive && (other != source || !plan.IsolateSupplyBeforeWiring)))
            {
                reason = "An active output is outside this plan's reviewed isolation authority.";
                return false;
            }
            supply = source;
            reason = null;
            return true;
        }

        internal bool OwnsConstructionSupply(SparkNativeWiringPlan plan, SparkPowerSupply supply, bool desired) =>
            plan && activePlan == plan && supply && constructionSupply == supply && constructionPowerDispatch == desired &&
            !cancelRequested && ContextMatches(out _, requireIsolation: desired) &&
            (!desired || !HasActivePower(executive.ActiveLevelManager.LayoutLoader.ActiveLayout));

        private bool DispatchConstructionSupply(SparkNativeWiringPlan plan, bool desired, out string error)
        {
            constructionPowerDispatch = desired;
            try { return deviceOperator.TrySetConstructionSupply(plan, constructionSupply, desired, out error); }
            finally { constructionPowerDispatch = null; }
        }

        private IEnumerator CommissionWiring(SparkNativeWiringPlan plan)
        {
            var manager = executive.ActiveLevelManager;
            int topology = activeCircuit.TopologyVersion;
            currentAction = "Verify isolation and completed reviewed wiring";
            double deadline = Time.realtimeSinceStartupAsDouble + 12d;
            while (pauseRequested || !manager.HasCurrentElectricalEvaluation)
            {
                if (cancelRequested) { FinishCancelled(); yield break; }
                if (!ContextMatches(out string issue) || activeCircuit.TopologyVersion != topology || !constructionSupply ||
                    HasActivePower(manager.LayoutLoader.ActiveLayout))
                { FinishFailure("Commissioning context changed while waiting. " + issue); yield break; }
                if (pauseRequested)
                {
                    if (phase != ExecutionPhase.Paused) SetPhase(ExecutionPhase.Paused);
                    deadline = Time.realtimeSinceStartupAsDouble + 12d;
                }
                if (Time.realtimeSinceStartupAsDouble >= deadline)
                { FinishFailure("A current isolated electrical evaluation is unavailable for commissioning."); yield break; }
                yield return null;
            }
            SetPhase(ExecutionPhase.Running);
            int priorSolve = manager.LastEvaluatedSolveRevision;
            currentAction = "Activate reviewed supply: " + plan.CompletionSupplyId;
            if (!DispatchConstructionSupply(plan, true, out string error))
            { FinishFailure("Native output activation refused. " + error); yield break; }
            constructionEnergized = true;
            Note("Native device operator verified output ON for " + plan.CompletionSupplyId + ".");

            deadline = Time.realtimeSinceStartupAsDouble + 12d;
            while (Time.realtimeSinceStartupAsDouble < deadline)
            {
                if (cancelRequested) { FinishCancelled(); yield break; }
                if (!ContextMatches(out error, requireIsolation: false) || !constructionSupply.IsOutputActive ||
                    activeCircuit.TopologyVersion != topology)
                {
                    string failure = manager.IsFailed ? manager.LastFailureReason : error;
                    FinishFailure("Powered evaluation lost its reviewed context. " + failure);
                    yield break;
                }
                if (manager.HasCurrentElectricalEvaluation && manager.LastEvaluatedSolveRevision != priorSolve && manager.IsCompleted)
                {
                    completedSteps++;
                    FinishSuccess($"Reviewed wiring and native power passed all {manager.SatisfiedTargetCount}/{manager.ActiveTargetCount} official objectives.");
                    yield break;
                }
                yield return null;
            }
            FinishFailure($"Native power did not produce official completion. Evaluator {manager.SatisfiedTargetCount}/{manager.ActiveTargetCount}.");
        }

        private void ReleaseConstructionSupply(bool isolate)
        {
            if (isolate && constructionEnergized && constructionSupply && constructionSupply.IsOutputActive &&
                (!deviceOperator || !deviceOperator.IsolateInterruptedReplacement(constructionSupply, activeRoot)))
                throw new System.InvalidOperationException("Spark could not confirm isolation of the interrupted commissioning supply.");
            constructionSupply = null;
            constructionPowerDispatch = null;
            constructionEnergized = false;
        }
    }
}
