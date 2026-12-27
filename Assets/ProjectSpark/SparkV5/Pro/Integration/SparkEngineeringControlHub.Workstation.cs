using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AAAUI.VFX;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.Shelf;
using UnityEngine;
using Plan = ProjectSpark.SparkV5.Pro.SparkNativeWiringPlan;

namespace ProjectSpark.SparkV5.Pro
{
    internal static class SparkWorkstationConstruction
    {
        internal enum StockKind { ChargingResistor, ReservoirCapacitor, LimitingResistor, Rectifier }

        internal sealed class Stock
        {
            internal readonly StockKind Kind;
            internal readonly string SlotId, ComponentId, InputId, OutputId;

            internal Stock(StockKind kind, string slotId, string componentId, string inputId, string outputId)
            {
                Kind = kind;
                SlotId = slotId;
                ComponentId = componentId;
                InputId = inputId;
                OutputId = outputId;
            }

            internal SparkElectricalComponent Match(SparkShelfItem item)
            {
                if (!item) return null;
                return Kind switch
                {
                    StockKind.ChargingResistor => item.TryGetComponent<SparkResistor>(out var charging) &&
                        Mathf.Approximately(charging.ResistanceOhms, 1000f) ? charging : null,
                    StockKind.LimitingResistor => item.TryGetComponent<SparkResistor>(out var limiter) &&
                        Mathf.Approximately(limiter.ResistanceOhms, 330f) ? limiter : null,
                    StockKind.ReservoirCapacitor => item.TryGetComponent<SparkCapacitor>(out var capacitor) &&
                        Mathf.Approximately(capacitor.CapacitanceFarads, .001f) && capacitor.VoltageRating >= 5f ? capacitor : null,
                    StockKind.Rectifier => item.TryGetComponent<SparkDiode>(out var diode) &&
                        diode.DisplayName.Contains("1N4007", StringComparison.OrdinalIgnoreCase) ? diode : null,
                    _ => null
                };
            }

            internal bool OwnsTerminals(SparkElectricalComponent component, SparkTerminal input, SparkTerminal output) =>
                input && output && input != output && input.Owner == component && output.Owner == component &&
                (component switch
                {
                    SparkCapacitor capacitor => capacitor.PositiveTerminal == input && capacitor.NegativeTerminal == output,
                    SparkDiode diode => diode.AnodeTerminal == input && diode.CathodeTerminal == output,
                    SparkResistor resistor => resistor.TerminalA == input && resistor.TerminalB == output,
                    _ => false
                });

            internal MeshRenderer Pickup(SparkShelfItem item)
            {
                if (item.InteractionCollider is not BoxCollider box || box.transform != item.transform) return null;
                var meshes = item.GetComponentsInChildren<MeshRenderer>();
                if (Kind is StockKind.ChargingResistor or StockKind.LimitingResistor)
                    return meshes.FirstOrDefault(mesh => mesh.enabled && mesh.name == "Strip3");
                return meshes.Where(mesh => mesh.enabled && mesh.sharedMaterial && mesh.bounds.extents.sqrMagnitude > .0000001f &&
                    box.bounds.Contains(mesh.bounds.center) && !mesh.GetComponentInParent<SparkTerminal>() &&
                    !mesh.GetComponentInParent<Canvas>() && !mesh.TryGetComponent<TMPro.TMP_Text>(out _))
                    .OrderByDescending(mesh => mesh.bounds.size.sqrMagnitude).FirstOrDefault();
            }
        }

        private static readonly Stock[] ChargingStock =
        {
            new(StockKind.ChargingResistor, "Register_Slot_L_TOP", "R_CHARGE_Component", "R_CHARGE_Input", "R_CHARGE_Output"),
            new(StockKind.ReservoirCapacitor, "Capacitor_Slot_01", "C_STORE_Component", "C_STORE_Input", "C_STORE_Output")
        };

        private static readonly Stock[] OrStock =
        {
            new(StockKind.LimitingResistor, "Slot_01", "R_LIMIT_Component", "R_LIMIT_Input", "R_LIMIT_Output"),
            new(StockKind.Rectifier, "Slot_02", "D_OR_A_Component", "D_OR_A_Anode", "D_OR_A_Cathode"),
            new(StockKind.Rectifier, "Slot_03", "D_OR_B_Component", "D_OR_B_Anode", "D_OR_B_Cathode")
        };

        private static readonly (string from, string to)[] ChargingWires =
        {
            ("Battery_positive", "SwitchInput"), ("SwitchOutput", "R_CHARGE_Input"),
            ("R_CHARGE_Output", "C_STORE_Input"), ("C_STORE_Output", "Battery_negative"),
            ("LCD_Terminal_A", "C_STORE_Input"), ("LCD_Terminal_B", "C_STORE_Output")
        };

        private static readonly (string from, string to)[] OrWires =
        {
            ("Battery_positive", "SwitchInput"), ("Battery_positive", "SwitchB_Input"),
            ("SwitchOutput", "D_OR_A_Anode"), ("SwitchB_Output", "D_OR_B_Anode"),
            ("D_OR_A_Cathode", "R_LIMIT_Input"), ("D_OR_B_Cathode", "R_LIMIT_Input"),
            ("R_LIMIT_Output", "LED_Anode"), ("LED_Cathode", "Battery_negative")
        };

        internal static IReadOnlyList<Stock> Parts(int level) => level == 21 ? ChargingStock : OrStock;

        internal static Plan.WireStep[] Wires(int level) => (level == 21 ? ChargingWires : OrWires)
            .Select(pair => new Plan.WireStep { fromId = pair.from, toId = pair.to }).ToArray();

        internal static bool MatchesWires(int level, IReadOnlyList<Plan.WireStep> steps)
        {
            if (level is not (21 or 25) || steps == null) return false;
            var authored = level == 21 ? ChargingWires : OrWires;
            if (steps.Count != authored.Length) return false;
            for (int i = 0; i < authored.Length; i++)
                if (steps[i] == null || steps[i].fromId != authored[i].from || steps[i].toId != authored[i].to) return false;
            return true;
        }
    }

    public sealed partial class SparkEngineeringControlHub
    {
        // Evidence refresh is restricted to an already completed, reviewed Level 21
        // workstation. Never declare completion from an old event or bypass the solver.
        private int workstationEvidenceOperation = -1;
        private int workstationEvidenceTopology = -1;
        private Transform workstationEvidenceRoot;
        private Plan workstationEvidencePlan;

        private bool Level21ReadbackContext(Plan plan, LevelGamePlayManager manager,
            Transform root, int topology)
        {
            if (!isActiveAndEnabled || cancelRequested || mode != OperatingMode.Auto ||
                !plan || plan.LevelNumber != 21 || !plan.WorkstationProcedure ||
                !manager || !manager.IsCompleted || !root || SignalWireBuilder.AnyWireDrawing ||
                !GetContext(out var live, out var level, out _) || live != manager ||
                level.Layout.transform != root || !manager.CircuitSystem ||
                manager.CircuitSystem.TopologyVersion != topology ||
                !plan.MatchesReviewedLayout(level.Definition, manager.LayoutLoader.ActiveSourcePrefab, out _) ||
                manager.SceneBindings != level.Layout.SceneBindings ||
                manager.SourceShorted || manager.TargetShorted || manager.Overloaded ||
                !SparkWorkstationConstruction.MatchesWires(21, plan.Wires)) return false;
            var bindings = level.Layout.SceneBindings;
            if (!bindings.TryGetComponent("PowerSupply_01", out var power) ||
                power is not SparkPowerSupply supply || !supply.IsOutputActive ||
                !supply.transform.IsChildOf(root)) return false;
            foreach (var pair in plan.Wires)
                if (!bindings.TryGetTerminal(pair.fromId, out var a) ||
                    !bindings.TryGetTerminal(pair.toId, out var b) || !a || !b ||
                    !manager.CircuitSystem.HasConnectionBetween(a, b)) return false;
            return true;
        }

        private bool RefreshLevel21Readback(Plan plan, LevelGamePlayManager manager,
            Transform root, int topology)
        {
            if (!Level21ReadbackContext(plan, manager, root, topology)) return false;
            if (manager.HasCurrentElectricalEvaluation) return true;
            var solver = manager.ElectricalSolver;
            if (!solver || solver.IsSolving || solver.IsDirty || solver.LatestSolveResult == null ||
                solver.CompletedSolveRevision <= manager.LastEvaluatedSolveRevision) return false;
            int previous = manager.LastEvaluatedSolveRevision;
            // Evaluate the already published clean solve via the authoritative evaluator.
            // The manager's normal completion latch prevents duplicate rewards/events.
            manager.EvaluateNow();
            Debug.Log($"[V30.4.9.1] Level 21 completed readback: evaluated {previous} -> {manager.LastEvaluatedSolveRevision}; " +
                $"solver {solver.CompletedSolveRevision}; current {manager.HasCurrentElectricalEvaluation}; " +
                $"objectives {manager.SatisfiedTargetCount}/{manager.ActiveTargetCount}.", this);
            return Level21ReadbackContext(plan, manager, root, topology) && manager.HasCurrentElectricalEvaluation;
        }

        internal bool RefreshCompletedWorkstationReadback(Plan plan, LevelGamePlayManager manager)
        {
            if (phase != ExecutionPhase.Completed || IsExecuting ||
                workstationEvidenceOperation != WiringOperationRevision ||
                workstationEvidencePlan != plan || !workstationEvidenceRoot) return false;
            return RefreshLevel21Readback(plan, manager, workstationEvidenceRoot, workstationEvidenceTopology);
        }

        private string StartWorkstation(Plan plan, LevelGamePlayManager manager, SparkAILevelContext level)
        {
            if (!plan.MatchesReviewedLayout(level.Definition, manager.LayoutLoader.ActiveSourcePrefab, out string reason))
                return Message(reason);
#if UNITY_EDITOR
            if (!plan.ValidateStoredAuthoredRevision(out reason)) return Message(reason);
#endif
            if (!performer || performer.IsPerforming || !deviceOperator || SignalWireBuilder.AnyWireDrawing ||
                director.IsBusy || manager.IsCompleted)
                return Message("The reviewed workstation requires idle original hands, the player Wire Tool and an unfinished level.");

            var layout = level.Layout;
            var bindings = layout.SceneBindings;
            if (!bindings.TryGetComponent("PowerSupply_01", out var power) || power is not SparkPowerSupply supply ||
                !supply.transform.IsChildOf(layout.transform))
                return Message("The live reviewed workstation supply is unavailable.");

            var switchIds = plan.LevelNumber == 25 ? new[] { "Power_Switch_B", "Power_Switch" } : new[] { "Power_Switch" };
            var switches = new List<(SparkSwitch device, SwitchLeverController lever)>(switchIds.Length);
            foreach (string id in switchIds)
            {
                if (!bindings.TryGetComponent(id, out var recorded) || recorded is not SparkSwitch control ||
                    !control.transform.IsChildOf(layout.transform) ||
                    !control.TryGetComponent<SwitchLeverController>(out var lever) || lever.Switch != control ||
                    !lever.TryGetPressPoint(out _))
                    return Message("The live reviewed switch lever is unavailable for " + id + ".");
                switches.Add((control, lever));
            }

            var placement = FindFirstObjectByType<SparkManualShelfPlacement>();
            var shelf = FindFirstObjectByType<SparkObjectShelf>();
            if (!placement || !shelf || placement.HasSelection)
                return Message("The native shelf placement session needs to be idle.");
            var installs = new List<(SparkWorkstationConstruction.Stock spec, SparkShelfSlot slot,
                SparkShelfItem item, MeshRenderer pickup)>();
            var reserved = new HashSet<SparkShelfItem>();
            foreach (var spec in SparkWorkstationConstruction.Parts(plan.LevelNumber))
            {
                var slots = layout.GetComponentsInChildren<SparkShelfSlot>().Where(slot =>
                    slot.Kind == SparkShelfSlotKind.Workstation && slot.SlotId == spec.SlotId).Take(2).ToArray();
                if (slots.Length != 1 || !slots[0].Anchor || !bindings.IsTerminalIdDeclared(spec.InputId) ||
                    !bindings.IsTerminalIdDeclared(spec.OutputId))
                    return Message("The live reviewed workstation does not declare " + spec.SlotId + " and both terminal IDs.");
                var target = slots[0];
                var stock = target.InstalledItem;
                MeshRenderer pickup = null;
                if (target.Occupant && (!stock || !spec.Match(stock)))
                    return Message("The reviewed workstation has a different occupant in " + spec.SlotId + ".");
                if (!stock)
                {
                    foreach (var item in shelf.RegisteredItems)
                    {
                        if (!item || reserved.Contains(item) || !item.IsInStorage || !item.CanBeSelected ||
                            !spec.Match(item) || !placement.AllowsPlacement(item, target)) continue;
                        pickup = spec.Pickup(item);
                        if (pickup) { stock = item; break; }
                    }
                }
                if (!stock || !reserved.Add(stock))
                    return Message("The native shelf has no distinct eligible " + spec.Kind + " with an original-hand grasp surface for " +
                        spec.SlotId + ".");
                installs.Add((spec, target, stock, pickup));
            }

            workstationEvidenceOperation = workstationEvidenceTopology = -1;
            workstationEvidenceRoot = null;
            workstationEvidencePlan = null;
            ClearPending();
            cancelRequested = pauseRequested = false;
            completedSteps = 0;
            totalSteps = installs.Count + switches.Count + plan.Wires.Count + 2;
            activePlan = plan;
            activeRoot = layout.transform;
            activeCircuit = manager.CircuitSystem;
            replacementSupply = supply;
            currentAction = "Preparing the reviewed stock and controlled supply";
            WiringOperationRevision++;
            SetPhase(ExecutionPhase.Running);
            activeRoutine = StartCoroutine(GuardV12Routine(ExecuteWorkstation()));
            return Message("AUTO started the reviewed workstation procedure using native stock and the original hand.");

            IEnumerator ExecuteWorkstation()
            {
                yield return null;
                SetWorkstationSupply(false, out string problem);
                if (problem != null || !ReplacementValid(true))
                { FinishFailure("Could not isolate the reviewed workstation. " + problem); yield break; }
                completedSteps++;

                foreach (var install in installs)
                {
                    yield return AwaitReplacementAction();
                    if (!IsExecuting) yield break;
                    currentAction = "Place " + install.spec.Kind + " in " + install.spec.SlotId;
                    if (install.slot.InstalledItem != install.item)
                    {
                        yield return performer.PlaceShelfPart(placement, install.item, install.slot, install.pickup,
                            director.Workbench, activeRoot, () => ReplacementValid(true));
                        if (!performer.Succeeded || !ReplacementValid(true))
                        { FinishFailure("Original-hand stock transfer stopped at " + install.spec.SlotId + ". " + performer.LastError); yield break; }
                    }
                    bool Installed() => install.slot.InstalledItem == install.item &&
                        bindings.TryGetComponent(install.spec.ComponentId, out var bound) && bound == install.spec.Match(install.item) &&
                        bindings.TryGetTerminal(install.spec.InputId, out var input) &&
                        bindings.TryGetTerminal(install.spec.OutputId, out var output) &&
                        install.spec.OwnsTerminals(bound, input, output);
                    float verifyBy = Time.realtimeSinceStartup + 3f;
                    while (ReplacementValid(true) && !Installed() && Time.realtimeSinceStartup < verifyBy) yield return null;
                    if (!ReplacementValid(true) || !Installed())
                    { FinishFailure("Native placement did not publish the reviewed terminal owners at " + install.spec.SlotId + "."); yield break; }
                    completedSteps++;
                    Note("Original-hand installation verified in " + install.spec.SlotId + ".", false);
                }

                for (int i = 0; i < plan.Wires.Count; i++)
                {
                    yield return ExecuteReviewedWire(plan, i);
                    if (!IsExecuting) yield break;
                }

                for (int i = 0; i < switches.Count; i++)
                {
                    yield return AwaitReplacementAction();
                    if (!IsExecuting) yield break;
                    replacementSwitch = switches[i].device;
                    replacementLever = switches[i].lever;
                    currentAction = "Operate the native lever " + switchIds[i];
                    yield return SetReplacementSwitch(plan, i == switches.Count - 1);
                    if (!IsExecuting) yield break;
                    completedSteps++;
                }

                float deadline = Time.realtimeSinceStartup + 8f;
                while (ReplacementValid(true) && !manager.HasCurrentElectricalEvaluation && Time.realtimeSinceStartup < deadline)
                    yield return null;
                if (!ReplacementValid(true) || !manager.HasCurrentElectricalEvaluation)
                { FinishFailure("Fresh isolated electrical readback did not arrive before power."); yield break; }
                int priorSolve = manager.ElectricalSolver.CompletedSolveRevision;
                int topology = activeCircuit.TopologyVersion;
                currentAction = "Enable native 5 V and verify official objectives";
                SetWorkstationSupply(true, out problem);
                if (!replacementEnergized)
                { FinishFailure("Native workstation power was rejected. " + problem); yield break; }
                deadline = Time.realtimeSinceStartup + 14f;
                float refreshAfter = 0f;
                while (ReplacementValid(false) && supply.IsOutputActive && topology == activeCircuit.TopologyVersion &&
                    Time.realtimeSinceStartup < deadline)
                {
                    if (plan.LevelNumber == 21 && manager.IsCompleted && !manager.HasCurrentElectricalEvaluation &&
                        Time.realtimeSinceStartup >= refreshAfter)
                    {
                        refreshAfter = Time.realtimeSinceStartup + .25f;
                        RefreshLevel21Readback(plan, manager, activeRoot, topology);
                        if (!ReplacementValid(false) || !supply.IsOutputActive || topology != activeCircuit.TopologyVersion)
                            break;
                    }
                    if (manager.HasCurrentElectricalEvaluation && manager.LastEvaluatedSolveRevision > priorSolve)
                    {
                        if (manager.SourceShorted || manager.TargetShorted || manager.Overloaded) break;
                        if (manager.IsCompleted && manager.SatisfiedTargetCount == manager.ActiveTargetCount)
                        {
                            completedSteps++;
                            if (plan.LevelNumber == 21)
                            {
                                workstationEvidenceOperation = WiringOperationRevision;
                                workstationEvidenceTopology = topology;
                                workstationEvidenceRoot = activeRoot;
                                workstationEvidencePlan = plan;
                            }
                            FinishSuccess($"Reviewed workstation verified by the official evaluator at {manager.SatisfiedTargetCount}/{manager.ActiveTargetCount}.");
                            yield break;
                        }
                    }
                    yield return null;
                }
                var finalSolver = manager ? manager.ElectricalSolver : null;
                string readback = manager ? $"level={manager.ActiveLevel?.LevelNumber}; completed={manager.IsCompleted}; " +
                    $"current={manager.HasCurrentElectricalEvaluation}; evaluated={manager.LastEvaluatedSolveRevision}; " +
                    $"objectives={manager.SatisfiedTargetCount}/{manager.ActiveTargetCount}; " +
                    $"shorts={manager.SourceShorted}/{manager.TargetShorted}; overload={manager.Overloaded}" : "manager missing";
                string solveState = finalSolver ? $"solve={finalSolver.CompletedSolveRevision}; dirty={finalSolver.IsDirty}; " +
                    $"solving={finalSolver.IsSolving}; result={finalSolver.LatestSolveResult != null}" : "solver missing";
                FinishFailure("Native workstation power did not produce fresh official completion. " + readback +
                    $"; priorSolve={priorSolve}; {solveState}; topology={topology}/{(activeCircuit ? activeCircuit.TopologyVersion : -1)}; " +
                    $"supplyActive={(supply && supply.IsOutputActive)}; contextValid={ReplacementValid(false)}.");
            }

            void SetWorkstationSupply(bool enabled, out string problem)
            {
                var current = replacementSupply;
                replacementDispatch = current;
                replacementDesired = enabled;
                try
                {
                    bool applied = deviceOperator.TrySetReplacementSupply(plan, current, enabled, out problem);
                    if (applied) problem = null;
                    if (enabled) replacementEnergized = current && current.IsOutputActive;
                }
                finally { replacementDispatch = null; }
            }
        }
    }
}
