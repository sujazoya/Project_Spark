using System;
using System.Collections;
using System.Text;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.Electrical;
using ProjectSpark.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectSpark.SparkV5.Pro
{
    /// <summary>
    /// Assisted, one-operation-at-a-time bridge to genuine native device controls.
    /// Does not auto-solve levels, bypass exams, create wiring or write solver/evaluator state.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SparkEngineeringDeviceOperator : MonoBehaviour
    {
        [SerializeField, Range(0.2f, 8f)] private float stateConfirmationTimeout = 3f;
        [SerializeField] private bool requirePowerOffForNonPowerActions = true;
        private SparkProExecutive executive;
        private SparkEngineeringControlHub hub;
        private SparkNativeWireDirector director;
        private SparkNativeWireCinematic performer;
        private SparkNativeWireAutoEngineer legacyAuto;
        private SparkEngineeringDevicePort proposed;
        private bool proposedOn;
        private LevelGamePlayManager proposedLevel;
        private Transform proposedRoot;
        private Coroutine operation;
        private LevelGamePlayManager operationLevel;
        private Transform operationRoot;
        private string lastStatus = "Ready. Inspect devices; Assisted mode requires explicit approval.";
        public event Action StatusChanged;
        public string LastStatus => lastStatus;
        public bool IsBusy => operation != null;
        internal bool HasPendingProposal => proposed;
        internal int OperationRevision { get; private set; }
        internal int VerifiedOperationRevision { get; private set; }
        public string Proposal => proposed ? proposed.DeviceId + " -> " + (proposedOn ? "ON/CLOSED" : "OFF/OPEN") : "None";

        private void Awake()
        {
            executive = GetComponent<SparkProExecutive>();
            hub = GetComponent<SparkEngineeringControlHub>();
            director = GetComponent<SparkNativeWireDirector>();
            performer = GetComponent<SparkNativeWireCinematic>();
            legacyAuto = GetComponent<SparkNativeWireAutoEngineer>();
        }
        private void OnEnable() { SceneManager.activeSceneChanged += SceneChanged; }
        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= SceneChanged;
            Invalidate("Device operator disabled; any dispatched native action must be checked manually.");
        }
        private void SceneChanged(Scene a, Scene b)
        { Invalidate("Scene changed; proposal cancelled. No further device action will be dispatched."); }
        private void Invalidate(string why)
        {
            if (operation != null)
            {
                StopCoroutine(operation);
                if (performer && performer.IsPerforming) performer.CancelPerformance();
            }
            operation = null;
            operationLevel = null;
            operationRoot = null;
            proposed = null;
            proposedLevel = null;
            proposedRoot = null;
            Publish(why);
        }
        private string Publish(string message)
        {
            lastStatus = message;
            Debug.Log("[Spark Device Operator v16] " + message, this);
            if (hub && hub.IsTracingUiCommand) hub.NotifyObservers(StatusChanged, "Device.StatusChanged");
            else StatusChanged?.Invoke();
            return message;
        }
        private bool Context(out LevelGamePlayManager manager, out SparkAILevelContext context, out string error)
        {
            manager = executive ? executive.ActiveLevelManager : null;
            context = manager ? SparkAILevelContext.Capture(manager) : default;
            error = null;
            if (!executive || !hub || !manager || !context.Definition || !context.Layout ||
                !context.Layout.gameObject.activeInHierarchy || !context.Layout.SceneBindings || !manager.CircuitSystem)
                error = "Active authored level, control hub, bindings or electrical system is missing.";
            else if (executive.ExamMode)
                error = "Independent exam mode forbids Spark device operations.";
            else if (manager.IsFailed)
                error = "Official evaluator reports level failure.";
            else if (hub.Mode != SparkEngineeringControlHub.OperatingMode.Assisted)
                error = "Use Assisted mode and explicitly approve one device action. Manual mode is player-only; Auto mode follows reviewed plans.";
            else if (hub.IsExecuting || (director && director.IsBusy) || (legacyAuto && legacyAuto.IsExecuting))
                error = "Native wiring is busy; do not change device state during a cable operation.";
            return error == null;
        }
        private SparkEngineeringDevicePort FindPort(SparkAILevelContext context, string id, out string problem)
        {
            problem = null;
            SparkEngineeringDevicePort match = null;
            int n = 0;
            var ports = context.Layout.GetComponentsInChildren<SparkEngineeringDevicePort>(true);
            for (int i = 0; i < ports.Length; i++)
            {
                var port = ports[i];
                if (!port || !string.Equals(port.DeviceId, id, StringComparison.OrdinalIgnoreCase)) continue;
                if (!port.gameObject.activeInHierarchy) continue;
                n++; match = port;
            }
            if (n != 1)
            { problem = n == 0 ? "No active device port with ID '" + id + "' in this level." : "Ambiguous duplicate device ID '" + id + "'."; return null; }
            return match;
        }
        private bool AllVirtualPowerOff(SparkAILevelContext context)
        {
            var supplies = context.Layout.GetComponentsInChildren<SparkPowerSupply>(true);
            for (int i = 0; i < supplies.Length; i++)
                if (supplies[i] && supplies[i].IsOutputActive) return false;
            return true;
        }
        internal bool WiringReadyForPowerOn(LevelGamePlayManager manager, SparkAILevelContext context, out string reason)
        {
            var selected = hub.GetNexusConstructionPlan(out reason);
            if (!selected) return false;
            if (selected.Wires.Count == 0)
            { reason = "Approved plan contains no reviewed electrical connections; cannot authorize power ON."; return false; }
            for (int i = 0; i < selected.Wires.Count; i++)
            {
                var wire = selected.Wires[i];
                if (!context.Layout.SceneBindings.TryResolveLivePair(context.Layout, wire.fromId, wire.toId,
                    out var from, out var to, out var issue))
                { reason = $"Reviewed connection {i + 1} has an invalid live endpoint. Power ON refused. {issue}"; return false; }
                if (!manager.CircuitSystem.HasConnectionBetween(from, to))
                { reason = $"Reviewed connection {i + 1} is missing. Power ON refused."; return false; }
            }
            return true;
        }
        private bool Preflight(SparkEngineeringDevicePort port, bool desired,
            LevelGamePlayManager manager, SparkAILevelContext context, out string why)
        {
            why = null;
            if (!port || !port.gameObject.activeInHierarchy || !port.transform.IsChildOf(context.Layout.transform))
            { why = "Device is inactive or not part of the active level."; return false; }
            if (!port.TryRead(out _, out why)) return false;
            if (!port.CanOperate(desired, this, out why)) return false;
            if (port.Kind == SparkEngineeringDevicePort.DeviceType.VirtualPowerSupply && desired)
            {
                if (!CanEnergize(port.Supply, manager, context, out why)) return false;
            }
            if (requirePowerOffForNonPowerActions &&
                port.Kind != SparkEngineeringDevicePort.DeviceType.VirtualPowerSupply &&
                !AllVirtualPowerOff(context))
            { why = "Virtual power must be off before operating this device."; return false; }
            return true;
        }
        private bool CanEnergize(SparkPowerSupply supply, LevelGamePlayManager manager,
            SparkAILevelContext context, out string error)
        {
            if (!WiringReadyForPowerOn(manager, context, out error)) return false;
            if (!manager.HasCurrentElectricalEvaluation)
            { error = "Await a fresh electrical evaluation before energizing."; return false; }
            var graph = manager.ElectricalSolver.CurrentGraph;
            if (graph == null || !graph.TryGetNode(supply.PositiveTerminal, out int positive) ||
                !graph.TryGetNode(supply.NegativeTerminal, out int negative) || positive == negative ||
                manager.SourceShorted || manager.TargetShorted || manager.Overloaded)
            { error = "The authoritative solver does not verify separate, safe supply terminals."; return false; }
            return true;
        }

        internal bool TrySetReplacementSupply(SparkNativeWiringPlan plan, SparkPowerSupply supply, bool desired,
            out string error)
        {
            error = "No reviewed resistor procedure owns this virtual supply.";
            if (!isActiveAndEnabled || operation != null || !hub ||
                !hub.OwnsReplacementDevice(plan, supply, desired)) return false;
            var manager = executive.ActiveLevelManager;
            if (desired && !CanEnergize(supply, manager, SparkAILevelContext.Capture(manager), out error)) return false;
            return SetSupplyOutput(supply, desired, out error);
        }

        internal bool TrySetConstructionSupply(SparkNativeWiringPlan plan, SparkPowerSupply supply, bool desired, out string error)
        {
            error = "The active reviewed construction does not own this virtual power transition.";
            if (!isActiveAndEnabled || operation != null || !hub || !hub.OwnsConstructionSupply(plan, supply, desired)) return false;
            var manager = executive.ActiveLevelManager;
            if (desired)
            {
                var context = SparkAILevelContext.Capture(manager);
                if (!CanEnergize(supply, manager, context, out error) ||
                    !DirectLedProtection(supply, manager, context, out error)) return false;
            }
            if (supply.IsOutputActive != desired) return SetSupplyOutput(supply, desired, out error);
            error = null;
            return true;
        }

        private static bool DirectLedProtection(SparkPowerSupply supply, LevelGamePlayManager manager, SparkAILevelContext context, out string error)
        {
            error = null;
            var graph = manager.ElectricalSolver.CurrentGraph;
            if (!graph.TryGetNode(supply.PositiveTerminal, out int positive) || !graph.TryGetNode(supply.NegativeTerminal, out int negative))
            { error = "The existing solver could not resolve the native supply nodes."; return false; }
            foreach (var led in context.Layout.GetComponentsInChildren<SparkLED>(false))
            {
                if (!graph.TryGetNode(led.AnodeTerminal, out int anode) || !graph.TryGetNode(led.CathodeTerminal, out int cathode)) continue;
                if (anode == positive && cathode == negative && supply.OutputVoltage > led.ForwardVoltage &&
                    supply.CurrentLimit > led.MaximumForwardCurrent)
                {
                    error = $"The solver topology places {led.ObjectId} directly across {supply.ObjectId}. " +
                        $"The configured current limit {supply.CurrentLimit:G4} A exceeds its {led.MaximumForwardCurrent:G4} A rating.";
                    return false;
                }
                if (anode == negative && cathode == positive && supply.OutputVoltage > led.ReverseVoltageLimit)
                {
                    error = $"The solver topology places {led.ObjectId} in reverse across {supply.ObjectId}, above its {led.ReverseVoltageLimit:G4} V rating.";
                    return false;
                }
            }
            return true;
        }

        internal bool TrySetKelvinSupply(SparkNativeWiringPlan plan, SparkPowerSupply supply, bool desired,
            out string error)
        {
            error = "The active reviewed Kelvin procedure does not own this virtual power transition.";
            if (!isActiveAndEnabled || operation != null || !hub ||
                !hub.OwnsKelvinPowerDispatch(plan, supply, desired)) return false;
            return supply.IsOutputActive == desired || SetSupplyOutput(supply, desired, out error);
        }

        internal bool IsolateInterruptedReplacement(SparkPowerSupply supply, Transform layout)
        {
            return supply && layout && supply.transform.IsChildOf(layout) && SetSupplyOutput(supply, false, out _);
        }

        private bool SetSupplyOutput(SparkPowerSupply supply, bool desired, out string error)
        {
            var result = supply.SetOutput(desired, new SparkInteractionContext(this, supply, SparkInteractionType.Toggle,
                SparkToolType.Select, supply.transform.position, Vector3.up, default, supply.gameObject));
            error = result.Message;
            return result.Succeeded && supply.IsOutputActive == desired;
        }

        internal bool TrySetReplacementSwitch(SparkNativeWiringPlan plan, SparkSwitch control, bool desired,
            out string error)
        {
            error = "No reviewed resistor procedure owns this isolated switch.";
            if (!isActiveAndEnabled || operation != null || !hub ||
                !hub.OwnsReplacementDevice(plan, control, desired) ||
                !AllVirtualPowerOff(SparkAILevelContext.Capture(executive.ActiveLevelManager))) return false;
            if (control.IsClosed == desired) { error = null; return true; }
            var result = control.Toggle(new SparkInteractionContext(this, control, SparkInteractionType.Toggle,
                SparkToolType.Select, control.transform.position, Vector3.up, default, control.gameObject));
            error = result.Message;
            return result.Succeeded && control.IsClosed == desired;
        }

        public string Inspect()
        {
            if (!executive || !executive.ActiveLevelManager)
                return Publish("No active level to inspect.");
            var context = SparkAILevelContext.Capture(executive.ActiveLevelManager);
            if (!context.Layout) return Publish("No active authored layout.");
            var ports = context.Layout.GetComponentsInChildren<SparkEngineeringDevicePort>(true);
            var sb = new StringBuilder("PHYSICAL DEVICE PORTS (read-only; no device operation)\n");
            if (ports.Length == 0) sb.AppendLine("No device ports bound. In Unity select a device and add/bind a v16 port.");
            for (int i = 0; i < ports.Length; i++)
            {
                var p = ports[i];
                if (!p) continue;
                bool read = p.TryRead(out bool isOn, out string evidence);
                sb.Append(p.DeviceId).Append(" [").Append(p.Kind).Append("] ")
                  .Append(read ? (isOn ? "ON/CLOSED " : "OFF/OPEN ") : "UNVERIFIED ")
                  .Append(evidence).Append(" | native on=").Append(p.HasNativeAction(true))
                  .Append(" off=").Append(p.HasNativeAction(false))
                  .Append(" | physical control=").Append(p.PhysicalControl ? p.PhysicalControl.name : "unbound").AppendLine();
            }
            return Publish(sb.ToString());
        }
        public string Propose(string id, bool turnOn)
        {
            if (operation != null) return Publish("Another native device action is still awaiting verification.");
            proposed = null;
            proposedLevel = null;
            proposedRoot = null;
            if (!Context(out var manager, out var context, out string why)) return Publish(why);
            var port = FindPort(context, id, out why);
            if (!port) return Publish(why);
            if (!Preflight(port, turnOn, manager, context, out why)) return Publish("Proposal rejected: " + why);
            proposed = port;
            proposedOn = turnOn;
            proposedLevel = manager;
            proposedRoot = context.Layout.transform;
            return Publish("REVIEW ONLY: " + Proposal + ". No operation executed. Say 'spark approve device action' after verifying the actual hardware and schematic.");
        }
        public string Approve()
        {
            if (operation != null) return Publish("Device action is already running.");
            if (!proposed || !proposedRoot || !proposedLevel) return Publish("No pending approved device proposal.");
            if (!Context(out var manager, out var context, out string why)) return Publish(why);
            if (manager != proposedLevel || context.Layout.transform != proposedRoot)
            { Invalidate("Level changed; device proposal cancelled."); return lastStatus; }
            var port = FindPort(context, proposed.DeviceId, out why);
            if (port != proposed || !Preflight(port, proposedOn, manager, context, out why))
            { Invalidate("Device authorization expired: " + why); return lastStatus; }
            operationLevel = manager;
            operationRoot = context.Layout.transform;
            bool desired = proposedOn;
            OperationRevision++;
            operation = StartCoroutine(Execute(port, desired));
            return Publish("Executing ONE approved native device action. Awaiting actual device-state confirmation.");
        }
        private IEnumerator Execute(SparkEngineeringDevicePort port, bool desired)
        {
            // Deliberately start next frame so operation handle exists before any failure/completion.
            yield return null;
            if (!Context(out var manager, out var context, out string problem) ||
                manager != operationLevel || context.Layout.transform != operationRoot ||
                !Preflight(port, desired, manager, context, out problem))
            { Finish("CANCELLED before dispatch: " + problem); yield break; }
            if (!port.TryRead(out bool current, out problem))
            { Finish("Unable to verify existing device state: " + problem); yield break; }
            if (current == desired)
            { Finish("Already in requested state; no native command was dispatched. " + problem); yield break; }
            var solver = manager.ElectricalSolver;
            if (!solver) { Finish("The authoritative electrical solver is unavailable."); yield break; }
            int previousSolve = solver.CompletedSolveRevision;
            bool dispatched = false;
            string dispatch = null;
            bool StillAuthorized()
            {
                return Context(out var currentManager, out var currentLevel, out dispatch) &&
                    currentManager == operationLevel && currentLevel.Layout.transform == operationRoot &&
                    Preflight(port, desired, currentManager, currentLevel, out dispatch);
            }
            void Dispatch() => dispatched = StillAuthorized() && port.TryInvokeNative(desired, this, out dispatch);
            var control = port.PhysicalControl;
            if (control)
            {
                if (!performer || !director)
                { Finish("The device's physical approach is unavailable."); yield break; }
                yield return performer.OperateDevice(port.PhysicalLever, director.Workbench, operationRoot, StillAuthorized, Dispatch);
            }
            else Dispatch();
            if (!dispatched)
            { Finish("Native operation was rejected before confirmation. " + (dispatch ?? (control ? performer.LastError : null))); yield break; }
            float deadline = Time.realtimeSinceStartup + stateConfirmationTimeout;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (port && port.Supply && desired && manager && manager.LayoutLoader &&
                    manager.LayoutLoader.ActiveLayout && manager.LayoutLoader.ActiveLayout.transform == operationRoot &&
                    manager.HasCurrentElectricalEvaluation && manager.LastEvaluatedSolveRevision > previousSolve &&
                    (manager.SourceShorted || manager.TargetShorted || manager.Overloaded))
                {
                    bool stopped = port.TryInvokeNative(false, this, out _) && !port.Supply.IsOutputActive;
                    Finish(stopped ? "Safety stopped the virtual supply after an electrical fault." :
                        "Electrical fault detected. Turn off the virtual supply with the player control.");
                    yield break;
                }
                if (!Context(out manager, out context, out problem) ||
                    manager != operationLevel || context.Layout.transform != operationRoot || !port)
                {
                    Finish("UNCERTAIN: Context changed after native action was dispatched. Inspect real device state manually.");
                    yield break;
                }
                bool freshSolve = solver && !solver.IsDirty && !solver.IsSolving &&
                    solver.LatestSolveResult != null && solver.CompletedSolveRevision > previousSolve;
                bool needsEvaluator = port.Supply && desired;
                if (port.TryRead(out current, out problem) && current == desired && freshSolve &&
                    (!needsEvaluator || manager.HasCurrentElectricalEvaluation))
                {
                    VerifiedOperationRevision = OperationRevision;
                    Finish("VERIFIED: Real device state changed to " + (desired ? "ON/CLOSED" : "OFF/OPEN") +
                        " (" + problem + "). Fresh native solver result confirmed." +
                        (control ? "" : " No physical control point is authored for this device."));
                    yield break;
                }
                yield return new WaitForSecondsRealtime(0.08f);
            }
            if (port && port.Supply && desired && port.Supply.IsOutputActive)
                port.TryInvokeNative(false, this, out _);
            Finish("UNVERIFIED after native action. Inspect the device and solver state.");
        }
        private void Finish(string outcome)
        {
            operation = null;
            operationLevel = null;
            operationRoot = null;
            proposed = null;
            proposedLevel = null;
            proposedRoot = null;
            Publish(outcome);
            if (executive) executive.PublishWirePerformanceNarration(outcome);
        }

        internal bool TryDispatchRegistrationControl(SparkNativeWiringPlan plan, SparkLevel48Registration machine,
            SparkLevel48Registration.ConstructionControl control, out string error)
        {
            error = "The native registration control has no active reviewed device lease.";
            if (!isActiveAndEnabled || operation != null || !hub || !hub.OwnsRegistrationDispatch(plan, machine, control))
                return false;
            var manager = executive.ActiveLevelManager;
            if (control == SparkLevel48Registration.ConstructionControl.Energize)
            {
                var solver = manager.ElectricalSolver;
                var graph = solver ? solver.CurrentGraph : null;
                if (!manager.HasCurrentElectricalEvaluation || graph == null || manager.SourceShorted ||
                    manager.TargetShorted || manager.Overloaded ||
                    !graph.TryGetNode(machine.source.PositiveTerminal, out int positive) ||
                    !graph.TryGetNode(machine.source.NegativeTerminal, out int negative) || positive == negative)
                { error = "The current solver/evaluator has not verified safe registration supply terminals."; return false; }
            }
            if (!machine.TryApplyConstructionControl(control, out error)) return false;
            Publish("Dispatched native registration control " + control + ". Awaiting native readback.");
            return true;
        }
        public string Cancel()
        {
            Invalidate("Proposal cancelled. If a native callback was already dispatched, verify the physical device state; no rollback is assumed.");
            return lastStatus;
        }
        public static bool TryHandleFrom(SparkProExecutive caller, string normalized, out string result)
        {
            result = null;
            if (!caller || string.IsNullOrWhiteSpace(normalized)) return false;
            string q = normalized.Trim().ToLowerInvariant();
            bool recognized = q == "spark inspect devices" || q == "spark device status" ||
                              q == "spark approve device action" || q == "spark cancel device action" ||
                              q.StartsWith("spark propose device ", StringComparison.Ordinal);
            if (!recognized) return false;
            var operatorComponent = caller.GetComponent<SparkEngineeringDeviceOperator>();
            if (!operatorComponent)
            { result = "Device Operator v16 is not bound. Run AAA Laboratory > 33 - Bind Device Operator v16."; return true; }
            if (q == "spark inspect devices") result = operatorComponent.Inspect();
            else if (q == "spark device status") result = "Device action=" + operatorComponent.Proposal +
                ", busy=" + operatorComponent.IsBusy + ". " + operatorComponent.LastStatus;
            else if (q == "spark approve device action") result = operatorComponent.Approve();
            else if (q == "spark cancel device action") result = operatorComponent.Cancel();
            else
            {
                string spec = normalized.Trim().Substring("spark propose device ".Length).Trim();
                bool turnOn;
                if (spec.EndsWith(" on", StringComparison.OrdinalIgnoreCase)) { turnOn = true; spec = spec.Substring(0, spec.Length - 3).Trim(); }
                else if (spec.EndsWith(" off", StringComparison.OrdinalIgnoreCase)) { turnOn = false; spec = spec.Substring(0, spec.Length - 4).Trim(); }
                else { result = "Use: spark propose device <exact device ID> on|off"; return true; }
                result = operatorComponent.Propose(spec, turnOn);
            }
            return true;
        }
    }
}
