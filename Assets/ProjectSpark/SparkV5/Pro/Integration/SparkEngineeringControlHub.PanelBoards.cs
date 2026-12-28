using System.Collections;
using System.Linq;
using AAAUI.VFX;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.Gameplay;
using ProjectSpark.Circuit;
using UnityEngine;

namespace ProjectSpark.SparkV5.Pro
{
    public sealed partial class SparkEngineeringControlHub
    {
        private ISparkPanelBoardProcedure panelBoard;
        private SparkAINativeSignalWirePort panelBoardPort;
        private bool panelBoardCommissioning;

        private string StartPanelBoard(SparkNativeWiringPlan plan, LevelGamePlayManager manager, SparkAILevelContext level)
        {
            if(plan)
            {
                if (!plan.MatchesReviewedLayout(level.Definition, manager.LayoutLoader.ActiveSourcePrefab, out string reason))
                    return Message(reason);
#if UNITY_EDITOR
                if (!plan.ValidateStoredAuthoredRevision(out reason)) return Message(reason);
#endif
            }
            else if(!NoCompetingReview(level,out string conflict))return Message(conflict);
            var boards = level.Layout.GetComponentsInChildren<MonoBehaviour>()
                .OfType<ISparkPanelBoardProcedure>().Where(candidate => candidate.Layout == level.Layout).Take(2).ToArray();
            var port = GetComponent<SparkAINativeSignalWirePort>();
            if (boards.Length != 1 || !boards[0].CanStart || !performer || performer.IsPerforming ||
                !port || !port.IsConfigured || port.HasBoardRoute || SignalWireBuilder.AnyWireDrawing)
                return Message("The reviewed board needs its live isolated bench, original hand and idle player Wire Tool.");
            var board = boards[0];

            ClearPending();
            cancelRequested = pauseRequested = false;
            completedSteps = totalSteps = 0;
            activePlan = plan;
            activeRoot = level.Layout.transform;
            activeCircuit = manager.CircuitSystem;
            panelBoard = board;
            panelBoardPort = port;
            panelBoardCommissioning = false;
            currentAction = "Reading the live board";
            WiringOperationRevision++;
            SetPhase(ExecutionPhase.Running);
            activeRoutine = StartCoroutine(GuardV12Routine(RunPanelBoard(board, manager)));
            return Message("AUTO started the native board controller procedure. Spark will use the native panel and authorized player Wire Tool.");
        }

        private bool PanelBoardContextValid() =>
            panelBoard != null && panelBoard.CanContinue && (panelBoardCommissioning || panelBoard.Isolated) &&
            !cancelRequested && mode == OperatingMode.Auto && ContextMatches(out _, requireIsolation: false);

        private IEnumerator RunPanelBoard(ISparkPanelBoardProcedure board, LevelGamePlayManager manager)
        {
            yield return null;
            foreach (var action in board.Assembly())
            {
                yield return RunPanelBoardAction(action);
                if (!IsExecuting) yield break;
            }

            yield return RunPanelBoardAction(SparkPanelBoardAction.Await("Confirm the official isolated continuity gate",
                () => manager.HasCurrentElectricalEvaluation && manager.SatisfiedTargetCount == board.IsolatedObjectiveCount));
            if (!IsExecuting) yield break;
            if (board.FinalObjectiveCount > board.IsolatedObjectiveCount)
            {
                panelBoardCommissioning = true;
                foreach (var action in board.Commission(manager))
                {
                    yield return RunPanelBoardAction(action);
                    if (!IsExecuting) yield break;
                }
            }

            if (!PanelBoardContextValid() || manager.SatisfiedTargetCount != board.FinalObjectiveCount ||
                (board.FinalObjectiveCount > board.IsolatedObjectiveCount && !manager.IsCompleted))
            { FinishFailure("The live board and official evaluator did not confirm the reviewed procedure."); yield break; }
            FinishSuccess($"Reviewed board procedure verified at official {manager.SatisfiedTargetCount}/{manager.ActiveTargetCount}.");
        }

        private bool NativeGateVerified(System.Func<bool> verified,ref float nextEvaluation)
        {
            if(verified())return true;
            var manager=executive.ActiveLevelManager;
            if(manager&&!manager.IsCompleted&&!manager.IsFailed&&!manager.HasCurrentElectricalEvaluation&&
                Time.realtimeSinceStartup>=nextEvaluation)
            {
                nextEvaluation=Time.realtimeSinceStartup+.25f;
                manager.EvaluateNow();
                return verified();
            }
            return false;
        }

        private IEnumerator RunPanelBoardAction(SparkPanelBoardAction action)
        {
            while (pauseRequested && PanelBoardContextValid())
            {
                if (phase != ExecutionPhase.Paused) SetPhase(ExecutionPhase.Paused);
                yield return null;
            }
            if (!PanelBoardContextValid() || !panelBoardPort || panelBoardPort.HasBoardRoute ||
                SignalWireBuilder.AnyWireDrawing || performer.IsPerforming)
            { FinishFailure("Board, bench or tool ownership changed before " + action.Label + "."); yield break; }

            string label=action.Route!=null&&preferNativeExactAutoWire?"Route exact native pads "+action.Route:action.Label;
            currentAction = label;
            totalSteps++;
            SetPhase(ExecutionPhase.Running);
            if (action.Reconcile && action.Verified())
            {
                completedSteps++;
                yield break;
            }
            if (action.Route != null)
            {
                if(preferNativeExactAutoWire)
                {
                    if(!CommitExactBoardRoute(panelBoard,action.Route,panelBoardPort,PanelBoardContextValid,out string reason)||
                        !PanelBoardContextValid()||!action.Verified())
                    {FinishFailure("Native exact board route "+action.Route+" stopped. "+reason);yield break;}
                }
                else
                {
                    yield return performer.RouteBoardCopper(panelBoard, action.Route, panelBoardPort,
                        director.Workbench, PanelBoardContextValid);
                    if (!performer.Succeeded || !PanelBoardContextValid() || panelBoardPort.HasBoardRoute || !action.Verified())
                    { FinishFailure(action.Label + " stopped. " + performer.LastError); yield break; }
                }
            }
            else
            {
                if (action.Perform != null && !action.Perform())
                { FinishFailure(action.Label + " was rejected. " + panelBoard.Readback); yield break; }
                float deadline = Time.realtimeSinceStartup + 24f;
                float nextEvaluation=0;
                bool observed=false;
                while (PanelBoardContextValid() && Time.realtimeSinceStartup < deadline)
                {
                    if(NativeGateVerified(action.Verified,ref nextEvaluation)){observed=true;break;}
                    yield return null;
                }
                if (!PanelBoardContextValid() || !observed)
                {
                    var evaluator = executive.ActiveLevelManager;
                    string official = evaluator ? $" Official {evaluator.SatisfiedTargetCount}/{evaluator.ActiveTargetCount}, " +
                        $"fresh solve {evaluator.HasCurrentElectricalEvaluation}. {evaluator.LastEvaluationMessage}" : "";
                    FinishFailure(action.Label + " did not verify. " + panelBoard.Readback + official);
                    yield break;
                }
            }
            completedSteps++;
            Note(label + " verified. " + panelBoard.Readback, false);
            yield return null;
        }

        // Preserve the native board route selection, via, layer and exact pad authorization.
        // Only the cosmetic robot walking/grip trajectory is optional in Auto mode.
        private bool CommitExactBoardRoute(ISparkBoardCopperRoute board,string route,SparkAINativeSignalWirePort port,
            System.Func<bool> authorized,out string reason)
        {
            reason=null;
            if(board==null||!port||!port.isActiveAndEnabled||port.IsWiring||port.HasBoardRoute||
                port.OwnsWithdrawal||SignalWireBuilder.AnyWireDrawing||!authorized()||BodyHoldsEngineering(out reason)||
                (adaptiveBody&&adaptiveBody.ArmsInMotion)||(deviceOperator&&deviceOperator.IsBusy))
            {reason=reason??"Native board tool or body ownership unavailable.";return false;}
            if(!board.TryPreparePhysicalRoute(route,out var a,out var b,out reason))return false;
            if(!port.ReserveBoardRoute(board,route,a,b))
            {reason="Native board refused exact route custody.";return false;}
            try
            {
                if(!authorized()||!port.BoardRouteStillValid(false))
                {reason="Native route authorization changed.";return false;}
                if(!port.Begin(a,b,out reason)||!port.AttachSource(a,out reason)||!port.AttachDestination(b,out reason))return false;
                if(!ExactNativeWire(a,b)||!port.BoardRouteStillValid(true))
                {reason="Native pad route registration or board readback did not match.";return false;}
                return true;
            }
            finally
            {
                if(port.IsWiring)port.Abort();
                port.ReleaseBoardRoute();
            }
        }

        private void ReleasePanelBoard(bool interrupted)
        {
            if (panelBoardPort && panelBoardPort.HasBoardRoute)
            {
                if (interrupted && performer && performer.IsPerforming) performer.CancelPerformance();
                if (panelBoardPort.IsWiring) panelBoardPort.Abort();
                panelBoardPort.ReleaseBoardRoute();
            }
            if (interrupted && panelBoardCommissioning) panelBoard?.Isolate();
            panelBoardCommissioning = false;
            panelBoard = null;
            panelBoardPort = null;
        }
    }
}
