using System.Collections;
using AAAUI.VFX;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.Gameplay;
using UnityEngine;
using BoardAction = ProjectSpark.Gameplay.SparkLevel100Process.ConstructionAction;

namespace ProjectSpark.SparkV5.Pro
{
    public sealed partial class SparkEngineeringControlHub
    {
        private SparkLevel100Process constructionBoard;
        private SparkAINativeSignalWirePort boardWirePort;
        private bool boardCommissioningActive;

        private string StartIsolatedBoard(SparkNativeWiringPlan plan, LevelGamePlayManager manager, SparkAILevelContext level)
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
            var board = level.Layout.GetComponentInChildren<SparkLevel100Process>();
            var port = GetComponent<SparkAINativeSignalWirePort>();
            bool commission = !plan || plan.NativeBoardProcedure == SparkNativeWiringPlan.BoardProcedure.DigitalNexusCommissioning;
            if (!board || board.layout != level.Layout || !board.CanRunIsolatedConstruction ||
                !performer || performer.IsPerforming || !port || !port.IsConfigured || port.HasBoardRoute ||
                SignalWireBuilder.AnyWireDrawing)
                return Message("The reviewed board needs its live isolated bench, original hand and idle player Wire Tool.");

            ClearPending();
            cancelRequested = pauseRequested = false;
            completedSteps = 0;
            totalSteps = 2 * SparkLevel100Process.PartCount + SparkLevel100Process.ViaCount +
                SparkLevel100Process.RouteCount + 1 + (commission ? 4 : 0);
            activePlan = plan;
            activeRoot = level.Layout.transform;
            activeCircuit = manager.CircuitSystem;
            constructionBoard = board;
            boardWirePort = port;
            currentAction = "Reading the live Digital Nexus board";
            WiringOperationRevision++;
            SetPhase(ExecutionPhase.Running);
            activeRoutine = StartCoroutine(GuardV12Routine(RunIsolatedBoard(board, manager, port, commission)));
            return Message("AUTO started the native Digital Nexus procedure. Fit, solder and vias use native panel controls. The native authorized player tool routes copper and W093." +
                (commission ? " The plan includes powered native commissioning and fault trials." : " The bench will remain isolated."));
        }

        private bool BoardContextValid() => !cancelRequested && mode == OperatingMode.Auto &&
            constructionBoard && constructionBoard.CanRunIsolatedConstruction && ContextMatches(out _, requireIsolation: false);

        private IEnumerator BeforeBoardAction(string action)
        {
            while (pauseRequested && BoardContextValid())
            {
                if (phase != ExecutionPhase.Paused) SetPhase(ExecutionPhase.Paused);
                yield return null;
            }
            if (!BoardContextValid())
            {
                FinishFailure("The active reviewed board or its bench isolation changed.");
                yield break;
            }
            currentAction = action;
            SetPhase(ExecutionPhase.Running);
        }

        private IEnumerator RunIsolatedBoard(SparkLevel100Process board, LevelGamePlayManager manager,
            SparkAINativeSignalWirePort port, bool commission)
        {
            // Let StartIsolatedBoard publish ownership even if this board was
            // previously assembled and all actions can be reconciled quickly.
            yield return null;
            foreach (var part in board.parts)
            {
                yield return BeforeBoardAction("Fit and solder " + part.label);
                if (!IsExecuting) yield break;
                if (!part.contact.IsClosed)
                {
                    if (!board.TryExecuteConstructionAction(BoardAction.FitPart, part.label, null,
                            out _, out _, out string reason) ||
                        !board.TryExecuteConstructionAction(BoardAction.SolderPart, part.label, null,
                            out _, out _, out reason))
                    { FinishFailure(part.label + " native panel rejected assembly. " + reason); yield break; }
                    Note("Native panel fit and solder confirmed " + part.label + ".", false);
                }
                else Note("Reconciled existing native solder contact " + part.label + ".", false);
                completedSteps += 2;
                yield return null;
            }

            float stageDeadline = Time.realtimeSinceStartup + 8f;
            while (BoardContextValid() && board.Stage < 1 && Time.realtimeSinceStartup < stageDeadline) yield return null;
            if (!BoardContextValid() || board.Stage < 1)
            { FinishFailure("The official board assembly gate did not authorize copper."); yield break; }

            for (int i = 0; i <= board.routes.Length; i++)
            {
                var route = i == board.routes.Length ? board.jumper : board.routes[i];
                if (route.barrel)
                {
                    yield return BeforeBoardAction("Plate " + route.viaId);
                    if (!IsExecuting) yield break;
                    if (!route.barrel.IsConducting)
                    {
                        if (!board.TryExecuteConstructionAction(BoardAction.PlateVia, route.viaId, route.id,
                            out _, out _, out string reason))
                        { FinishFailure(route.viaId + " native panel rejected plating. " + reason); yield break; }
                        Note("Native panel plated " + route.viaId + " for " + route.id + ".", false);
                    }
                    else Note("Reconciled conducting native via " + route.viaId + ".", false);
                    completedSteps++;
                }

                yield return BeforeBoardAction("Route " + route.id);
                if (!IsExecuting) yield break;
                if (!activeCircuit.HasConnectionBetween(route.from, route.to))
                {
                    if(preferNativeExactAutoWire)
                    {
                        if(!CommitExactBoardRoute(board,route.id,port,BoardContextValid,out string reason))
                        {FinishFailure(route.id+" native exact route stopped. "+reason);yield break;}
                    }
                    else
                    {
                        yield return performer.RouteBoardCopper(board, route.id, port, director.Workbench, BoardContextValid);
                        if (!performer.Succeeded || !BoardContextValid() ||
                            !activeCircuit.HasConnectionBetween(route.from, route.to) || port.HasBoardRoute)
                        { FinishFailure(route.id + " native original-hand operation stopped. " + performer.LastError); yield break; }
                    }
                    Note("Native authorized copper registered "+route.id+".",false);
                }
                else Note("Reconciled existing native wire " + route.id + ".", false);
                completedSteps++;
            }

            float evaluationDeadline = Time.realtimeSinceStartup + 8f;
            while (BoardContextValid() && (!board.IsIsolatedConstructionVerified ||
                !manager.HasCurrentElectricalEvaluation || manager.SatisfiedTargetCount < 2) &&
                Time.realtimeSinceStartup < evaluationDeadline) yield return null;
            if (!BoardContextValid() || !board.IsIsolatedConstructionVerified || !manager.HasCurrentElectricalEvaluation ||
                manager.SatisfiedTargetCount != 2 || completedSteps != totalSteps - (commission ? 4 : 0))
            { FinishFailure("The live board and current official evaluator did not confirm isolated assembly."); yield break; }
            if (commission)
            {
                yield return RunDigitalNexusCommissioning(board, manager, port);
                yield break;
            }
            FinishSuccess("Reviewed Digital Nexus isolated assembly verified at official 2/6. Powered commissioning remains a separate procedure.");
        }

        private void ReleaseBoardConstruction(bool interrupted)
        {
            if (boardWirePort && boardWirePort.HasBoardRoute)
            {
                if (interrupted && performer && performer.IsPerforming) performer.CancelPerformance();
                if (boardWirePort.IsWiring) boardWirePort.Abort();
                boardWirePort.ReleaseBoardRoute();
            }
            if (interrupted && boardCommissioningActive && constructionBoard && constructionBoard.Powered)
                constructionBoard.TogglePower();
            boardCommissioningActive = false;
            constructionBoard = null;
            boardWirePort = null;
        }
    }
}
