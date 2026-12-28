using System;
using System.Collections.Generic;
using System.Linq;
using AAAUI.VFX;
using ProjectSpark.PCBVirtualStudio;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.VoltageGuardian;
using Action = ProjectSpark.SparkV5.Pro.SparkPanelBoardAction;

namespace ProjectSpark.Gameplay
{
    public sealed partial class SparkLevel104Process : ISparkPanelBoardProcedure, ISparkBoardMotionPlanning
    {
        private const int FeedbackJumperIndex = 66;

        bool ISparkBoardMotionPlanning.PlanPickupDetour(string routeId) => routeId == "W001/01";
        bool ISparkBoardMotionPlanning.PlanWithdrawal(string routeId) => routeId == "W001/03";
        bool ISparkBoardMotionPlanning.PlanShortLeadStance(string routeId) => routeId is "W001/01" or "W001/03";

#if UNITY_EDITOR
        internal (int Stage, int Installed, bool Powered, int Repaired, string Evidence) AutoVerificationState =>
            (stage, SolderedCount, !Isolated, repaired.Count(value => value), ((ISparkPanelBoardProcedure)this).Readback);

        internal bool AutoProtectedDrop => stage == 5 && lossObserved && plant.safetyLatched &&
            plant.feedback == TrustedFeedback.Missing && !safeLoad.IsConducting &&
            !RouteReady(FeedbackJumperIndex) && measured.main > 4.75;

        internal bool AutoBoardComplete => stage == 6 && SolderedCount == parts.Length &&
            RoutedCount == FeedbackJumperIndex && ViaCount == vias.Length && RouteReady(FeedbackJumperIndex) &&
            !plant.safetyLatched && resetObserved && calibrated && repaired.All(value => value) && evidence.Count == 6;

        internal IEnumerable<(SparkTerminal from, SparkTerminal to, string id)> AutoSegments()
        {
            for (int route = 0; route < routes.Length; route++)
                for (int part = 0; part < routes[route].segments.Length; part++)
                {
                    var segment = routes[route].segments[part];
                    yield return (segment.from, segment.to, AutomationSegmentId(route, part));
                }
        }
#endif

        SparkLevelLayout ISparkPanelBoardProcedure.Layout => this ? layout : null;
        bool ISparkPanelBoardProcedure.CanStart => AutomationReady && Isolated && stage <= 2;
        bool ISparkPanelBoardProcedure.CanContinue => AutomationReady;
        bool ISparkPanelBoardProcedure.Isolated => this && supply && Isolated;
        int ISparkPanelBoardProcedure.IsolatedObjectiveCount => 2;
        int ISparkPanelBoardProcedure.FinalObjectiveCount => 6;
        string ISparkPanelBoardProcedure.Readback => this
            ? $"Stage {stage}, native 5 V rail {measured.main:F3} V, feedback {plant.feedback}. {notice}"
            : "The Voltage Guardian layout was unloaded.";

        private bool AutomationReady => this && isActiveAndEnabled && Active && layout.LevelDefinition.LevelNumber == 97 &&
            wire && supply && placed != null && !unapproved;

        void ISparkPanelBoardProcedure.Isolate()
        {
            if (this && Active && supply && !Isolated) TogglePower();
        }

        IEnumerable<Action> ISparkPanelBoardProcedure.Assembly()
        {
            for (int i = 0; i < parts.Length; i++)
            {
                int index = i;
                string reference = design.parts[index].reference;
                yield return Action.Panel("Fit, flux and solder " + reference, () =>
                {
                    if (!Isolated || stage != 0) return false;
                    selectedPart = selectedFootprint = index;
                    for (int turns = 0; rotation != 0 && turns < 3; turns++) RotatePart();
                    if (!placed[index] && !TryFitPart(reference, reference, out notice)) return false;
                    var target = parts[index].target;
                    return TryApplyRepair(target, SparkVirtualTool.Flux, out notice) &&
                        TryApplyRepair(target, SparkVirtualTool.Solder, out notice);
                }, () => soldered[index] && parts[index].joints.All(joint => joint.IsClosed), reconcile: true);
            }
            yield return Action.Await("Verify the native solder gate", () => stage >= 1 && SolderedCount == parts.Length);
            for (int i = 0; i < routes.Length; i++)
            {
                int index = i;
                foreach (int via in routes[index].vias)
                {
                    yield return Action.Panel("Plate " + design.vias[via].id, () =>
                    {
                        if (!Isolated || stage != 1) return false;
                        selectedRoute = index;
                        PlateVia();
                        return vias[via].barrel.IsClosed;
                    }, () => vias[via].barrel.IsClosed, reconcile: true);
                }

                for (int j = 0; j < routes[index].segments.Length; j++)
                {
                    var segment = routes[index].segments[j];
                    yield return Action.Copper(AutomationSegmentId(index, j), () =>
                        manager.CircuitSystem.HasConnectionBetween(segment.from, segment.to));
                }
            }
        }

        private string AutomationSegmentId(int route, int segment) =>
            design.routes[route].id + (routes[route].segments.Length > 1 ? $"/{segment + 1:D2}" : "");

        private bool AutomationSegment(string id, out int route, out Segment segment)
        {
            route = -1;
            segment = null;
            if (string.IsNullOrEmpty(id) || id.Length < 4) return false;
            string name = id.Substring(0, 4);
            route = Array.FindIndex(design.routes, candidate => candidate.id == name);
            if (route < 0) return false;
            int segmentIndex = 0;
            if (id.Length > 4 && (id.Length != 7 || id[4] != '/' ||
                !int.TryParse(id.AsSpan(5, 2), out segmentIndex) || --segmentIndex < 0))
                return false;
            if (segmentIndex >= routes[route].segments.Length || AutomationSegmentId(route, segmentIndex) != id)
                return false;
            segment = routes[route].segments[segmentIndex];
            return true;
        }

        private bool AutomationRouteState(int index) =>
            Isolated ? stage is 1 or 2 : stage == 5 && lossObserved && plant.safetyLatched && index == FeedbackJumperIndex;

        bool ISparkBoardCopperRoute.TryPreparePhysicalRoute(string id, out SparkTerminal from, out SparkTerminal to, out string reason)
        {
            from = to = null;
            reason = "The active board, native bank and exact pending copper segment must match the review.";
            if (!AutomationReady || SignalWireBuilder.AnyWireDrawing ||
                !AutomationSegment(id, out int index, out var exact) || !AutomationRouteState(index)) return false;
            selectedRoute = index;
            ReadGraph();
            SelectPendingLayer();
            if (Pending() != exact || selectedLayer != exact.layer ||
                !exact.from.transform.IsChildOf(layout.transform) || !exact.to.transform.IsChildOf(layout.transform)) return false;
            from = exact.from;
            to = exact.to;
            reason = null;
            return true;
        }

        bool ISparkBoardCopperRoute.OwnsPhysicalRoute(string id, SparkTerminal from, SparkTerminal to,
            SignalWireBuilder builder, bool connected)
        {
            if (!AutomationReady || builder != wire || !AutomationSegment(id, out int index, out var exact) ||
                !AutomationRouteState(index) || from != exact.from || to != exact.to ||
                routes[index].vias.Any(via => !vias[via].barrel.IsClosed)) return false;
            return connected ? manager.CircuitSystem.HasConnectionBetween(from, to) :
                selectedRoute == index && selectedLayer == exact.layer && Pending() == exact;
        }

        IEnumerable<Action> ISparkPanelBoardProcedure.Commission(LevelGamePlayManager evaluator)
        {
            bool Official(int count) => stage == count && evaluator.SatisfiedTargetCount == count &&
                evaluator.HasCurrentElectricalEvaluation;
            bool StartLoads() { TestBoard(); return running; }
            Action Isolate() => Action.Panel("Isolate 12 V before native rework", () =>
            {
                if (Isolated) return false;
                TogglePower();
                return Isolated;
            }, () => Isolated && !measured.valid);

            foreach (var step in StartupAutomation()) yield return step;
            yield return Action.Await("Verify the independent startup objective", () => Official(3));
            yield return Action.Panel("Qualify the three real load windows", StartLoads, () => !running && Official(4));

            for (int i = 0; i < repaired.Length; i++)
            {
                int index = i;
                yield return Action.Panel("Inject native fault " + (index + 1), () => InjectFault(index), () =>
                    index == 0 ? feedbackTop.Resistance > 67000f :
                    index == 1 ? !vias[4].barrel.IsClosed : plant.temperature >= plant.configuration.ambient + 12);
                if (index != 2) yield return Isolate();
                yield return Action.Panel("Read the authorized native diagnostic instrument",
                    () => { Diagnose(); return diagnosed; }, () => diagnosed);
                if (index == 2) yield return Isolate();
                yield return Action.Panel("Apply the authorized board repair",
                    () => { Repair(); return pendingRepair == index; }, () => fault < 0 && pendingRepair == index);
                foreach (var step in StartupAutomation()) yield return step;
                yield return Action.Panel("Requalify all three loads", StartLoads, () => !running && repaired[index]);
            }
            yield return Action.Await("Confirm the three independent repair qualifications", () => Official(5));
            yield return Action.Panel("Arm and open W067", () =>
            {
                ArmW067();
                if (!armed || selectedRoute != FeedbackJumperIndex) return false;
                UndoCopper();
                return true;
            }, () => lossObserved && !RouteReady(FeedbackJumperIndex) && plant.safetyLatched &&
                plant.feedback == TrustedFeedback.Missing && !safeLoad.IsConducting && measured.main > 4.75);
            var jumper = routes[FeedbackJumperIndex].segments[0];
            yield return Action.Copper(AutomationSegmentId(FeedbackJumperIndex, 0), () =>
                manager.CircuitSystem.HasConnectionBetween(jumper.from, jumper.to));
            yield return Action.Await("Verify fresh trusted W067 feedback with loads inhibited", () =>
                plant.StableRails && plant.safetyLatched && plant.feedback == TrustedFeedback.High && !safeLoad.IsConducting);
            yield return Action.Panel("Measure live rails and reset the native safety latch", () =>
            {
                CheckRails();
                if (!calibrated) return false;
                ResetSafety();
                return resetObserved;
            }, () => resetObserved && !plant.safetyLatched);
            // Closing the native protected load changes the live rail sample. Wait for
            // stable post-reset readings, then take fresh independent measurements.
            float stableSince=-1f;
            yield return Action.Await("Wait for stable post-reset protected rails", () =>
            {
                if(!resetObserved||plant.safetyLatched||plant.feedback!=TrustedFeedback.High||
                    !plant.StableRails||!safeLoad.IsConducting||!RailCheck()||Isolated||fault>=0)
                {stableSince=-1f;return false;}
                if(stableSince<0)stableSince=UnityEngine.Time.realtimeSinceStartup;
                return UnityEngine.Time.realtimeSinceStartup-stableSince>=.3f;
            });
            yield return Action.Panel("Requalify all three loads after resetting safety", () =>
                { CheckRails(); return StartLoads(); },
                () => !running && stage == 6 && evaluator.IsCompleted && evaluator.SatisfiedTargetCount == 6);
        }

        private IEnumerable<Action> StartupAutomation()
        {
            yield return Action.Panel("Apply the native 12 V input", () =>
            {
                if (!Isolated) return false;
                TogglePower();
                return !Isolated;
            }, () => !Isolated);
            yield return Action.Panel("Enable the 5 V rail and wait for stability",
                () => { EnableMain(); return plant.enableMain; }, () => CanEnableSecondary);
            yield return Action.Panel("Enable the 3.3 V rail and wait for stability",
                () => { EnableSecondary(); return plant.enableSecondary; }, () => CanEnableCore);
            yield return Action.Panel("Enable 1.8 V and verify the live rails",
                () => { EnableCore(); return plant.enableCore; }, () => plant.StableRails && RailCheck());
            yield return Action.Panel("Measure 5 V, 3.3 V and 1.8 V at native nodes",
                () => { CheckRails(); return calibrated; }, () => calibrated && RailCheck());
        }
    }
}
