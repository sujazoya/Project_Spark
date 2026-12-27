using System;
using System.Collections.Generic;
using System.Linq;
using ProjectSpark.Gameplay;
using ProjectSpark.SparkV5.Pro;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory
{
    // Kept on its original MonoScript GUID. Engineering Control owns authorization and tool execution.
    public sealed class SparkAutoDrawRuntime : MonoBehaviour
    {
        public bool IsExecuting => TryGetComponent<SparkEngineeringControlHub>(out var hub) && hub.IsExecuting;

        public string Status => GetComponent<SparkEngineeringControlHub>()?.ConstructionStatus() ??
            "Engineering Control is unavailable.";

        public string StartApproved() => GetComponent<SparkEngineeringControlHub>()?.DrawCurrentLevel() ??
            "Engineering Control is unavailable.";

        public string Pause() => GetComponent<SparkEngineeringControlHub>()?.Pause() ??
            "Engineering Control is unavailable.";

        public string Resume() => GetComponent<SparkEngineeringControlHub>()?.Resume() ??
            "Engineering Control is unavailable.";

        public void Cancel() => GetComponent<SparkEngineeringControlHub>()?.CancelAutomation();

#if UNITY_EDITOR
        internal static SparkAutoDrawPlan verificationPlan;

        public static string[] DescribeBoard(SparkLevelLayout layout, SparkNativeWiringPlan.BoardProcedure procedure)
        {
            var actions = new List<string>();
            if (!layout) return actions.ToArray();
            void Add(SparkAutoDrawActionKind kind, string target, string readback) =>
                actions.Add($"{(int)kind}|{target}|{readback}");

            void Assembly(IEnumerable<string> parts, IEnumerable<(string id, string via)> routes, string jumper)
            {
                foreach (string part in parts)
                {
                    Add(SparkAutoDrawActionKind.FitBoardPart, part, "Native board footprint is seated.");
                    Add(SparkAutoDrawActionKind.SolderBoardPart, part, "Native board contact is closed.");
                }
                foreach (var (route, via) in routes)
                {
                    if (!string.IsNullOrEmpty(via))
                        Add(SparkAutoDrawActionKind.PlateVia, via, "Native via conducts for " + route + ".");
                    Add(route == jumper ? SparkAutoDrawActionKind.InstallJumper : SparkAutoDrawActionKind.RouteCopper,
                        route, "Original hand registers the exact board-owned pair through the Wire Tool.");
                }
            }

            Add(SparkAutoDrawActionKind.IsolatePower, "board bench", "The authored board owns and verifies bench isolation.");
            switch (procedure)
            {
                case SparkNativeWiringPlan.BoardProcedure.BoardFoundryCommissioning:
                case SparkNativeWiringPlan.BoardProcedure.PulseArchitectCommissioning:
                case SparkNativeWiringPlan.BoardProcedure.SensorMatrixCommissioning:
                case SparkNativeWiringPlan.BoardProcedure.VoltageGuardianCommissioning:
                {
                    Type owner = procedure switch
                    {
                        SparkNativeWiringPlan.BoardProcedure.BoardFoundryCommissioning => typeof(SparkLevel94Process),
                        SparkNativeWiringPlan.BoardProcedure.PulseArchitectCommissioning => typeof(SparkLevel95Process),
                        SparkNativeWiringPlan.BoardProcedure.SensorMatrixCommissioning => typeof(SparkLevel103Process),
                        _ => typeof(SparkLevel104Process)
                    };
                    var boards = layout.GetComponentsInChildren(owner, true).OfType<ISparkPanelBoardProcedure>().ToArray();
                    if (boards.Length != 1) return Array.Empty<string>();
                    var board = boards[0];
                    string jumper = procedure switch
                    {
                        SparkNativeWiringPlan.BoardProcedure.BoardFoundryCommissioning => "W035",
                        SparkNativeWiringPlan.BoardProcedure.PulseArchitectCommissioning => "W049",
                        SparkNativeWiringPlan.BoardProcedure.SensorMatrixCommissioning => "W059",
                        _ => "W067/01"
                    };
                    foreach (var action in board.Assembly().Concat(board.Commission(null)))
                    {
                        if (action.Route != null)
                        {
                            Add(action.Route == jumper ? SparkAutoDrawActionKind.InstallJumper
                                : SparkAutoDrawActionKind.RouteCopper, action.Route,
                                "Original hand registers the exact board-owned segment through the Wire Tool.");
                        }
                        else
                        {
                            Add(action.Perform == null ? SparkAutoDrawActionKind.Inspect : SparkAutoDrawActionKind.OperateDevice,
                                action.Label, "Native board or official evaluator confirms the expected readback.");
                        }
                    }
                    break;
                }
                case SparkNativeWiringPlan.BoardProcedure.TransientShieldCommissioning:
                {
                    var owner = layout.GetComponentsInChildren<SparkLevel98Process>(true);
                    if (owner.Length != 1 || owner[0].parts == null || owner[0].routes == null || owner[0].jumper == null)
                        return Array.Empty<string>();
                    var board = owner[0];
                    Assembly(board.parts.Select(part => part.label), board.routes.Append(board.jumper)
                        .Select(route => (route.id, route.barrel ? route.viaId : null)), board.jumper.id);
                    Commission(board);
                    break;
                }
                case SparkNativeWiringPlan.BoardProcedure.SiliconBrainCommissioning:
                {
                    var owner = layout.GetComponentsInChildren<SparkLevel99Process>(true);
                    if (owner.Length != 1 || owner[0].parts == null || owner[0].routes == null || owner[0].jumper == null)
                        return Array.Empty<string>();
                    var board = owner[0];
                    Assembly(board.parts.Select(part => part.label), board.routes.Append(board.jumper)
                        .Select(route => (route.id, route.barrel ? route.viaId : null)), board.jumper.id);
                    Commission(board);
                    break;
                }
                case SparkNativeWiringPlan.BoardProcedure.DigitalNexusCommissioning:
                case SparkNativeWiringPlan.BoardProcedure.DigitalNexusIsolated:
                {
                    var owner = layout.GetComponentsInChildren<SparkLevel100Process>(true);
                    if (owner.Length != 1 || owner[0].parts == null || owner[0].routes == null || owner[0].jumper == null)
                        return Array.Empty<string>();
                    var board = owner[0];
                    Assembly(board.parts.Select(part => part.label), board.routes.Append(board.jumper)
                        .Select(route => (route.id, route.barrel ? route.viaId : null)), board.jumper.id);
                    if (procedure == SparkNativeWiringPlan.BoardProcedure.DigitalNexusCommissioning)
                    {
                        Add(SparkAutoDrawActionKind.ActivatePower, "SparkLevel100Process.TogglePower", "Native regulator verifies 3.3 V.");
                        Add(SparkAutoDrawActionKind.OperateMachine, "SparkLevel100Process.ProgramConstructionImage", "Verify SWD readback.");
                        Add(SparkAutoDrawActionKind.OperateMachine, "SparkLevel100Process.StartBoot", "Verify native clock and reset.");
                        Add(SparkAutoDrawActionKind.Inspect, "SparkLevel100Process.RunDiagnostics", "Commission I²C, SPI and UART.");
                        Add(SparkAutoDrawActionKind.DiagnoseFault, "SparkLevel100Process.BeginFaultTrial", "Measure, locate and repair each native fault.");
                        Add(SparkAutoDrawActionKind.OperateMachine, "SparkLevel100Process.OpenW093 / RestoreW093 / ResetSafety", "Verify powered protected output recovery.");
                    }
                    break;
                }
                default:
                    return Array.Empty<string>();
            }
            return actions.ToArray();

            void Commission(ISparkPanelBoardProcedure board)
            {
                foreach (var action in board.Commission(null))
                    Add(SparkAutoDrawActionKind.OperateDevice, action.Label, "Native board and evaluator verify this panel action.");
            }
        }
#endif

        internal static SparkNativeWiringPlan Resolve(SparkLevelDefinition definition, SparkLevelLayout layout,
            out string reason)
        {
            reason = null;
            if (!definition || definition.LevelNumber == 20 || !layout) return null;
            SparkAutoDrawPlan match = null;
            int unreviewedCount = 0;
            SparkAutoDrawPlan unreviewed = null;
            SparkAutoDrawPlan[] plans;
#if UNITY_EDITOR
            // Explicit authoring replay and edit-mode tooling retain the original synchronous fixture semantics.
            if (verificationPlan || !Application.isPlaying)
            {
                plans = Resources.LoadAll<SparkAutoDrawPlan>("SparkAutoDrawFactory");
                if (verificationPlan) plans = plans.Append(verificationPlan).ToArray();
            }
            else
#endif
            if (!SparkFactoryPlanIndex.TryGet(definition.LevelNumber, layout.name, out plans, out reason))
                return null;
            foreach (var plan in plans)
            {
                if (!plan || plan.LevelNumber != definition.LevelNumber || plan.LayoutName != layout.name)
                    continue;
                if (!plan.HasRecordedReview)
                {
                    unreviewedCount++;
                    unreviewed = plan;
                    continue;
                }
                if (match)
                {
                    reason = "More than one Factory review matches this layout.";
                    return null;
                }
                match = plan;
            }
            if (!match)
            {
                if (unreviewedCount > 1)
                    reason = "Multiple unreviewed Factory plans match this layout. Inspect ambiguity in the Factory dashboard. Manual play remains available.";
                else if (unreviewed)
                {
                    if (unreviewed.Steps == null || unreviewed.Steps.Count == 0)
                        reason = "No authored construction actions exist for this layout. Auto Draw unavailable; continue manually.";
                    else if (unreviewed.State != SparkAutoDrawPlanState.Draft)
                        reason = "Factory construction is " + unreviewed.State + ". Inspect native action diagnostics in the Factory dashboard; continue manually.";
                    else
                        reason = "An authored draft exists but lacks native replay review. Auto Draw requires approval of the exact revision; continue manually.";
                }
                return null;
            }
            return match.TryGetExecution(definition, layout, out var execution, out reason) ? execution : null;
        }
    }
}
