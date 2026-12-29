using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using AAAUI.VFX;
using ProjectSpark.AdaptiveBody;
using ProjectSpark.AI;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.Circuit;
using ProjectSpark.Electrical;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.Shelf;
using UnityEngine;
using UnityEngine.SceneManagement;
using RegistrationControl = ProjectSpark.Gameplay.SparkLevel48Registration.ConstructionControl;

namespace ProjectSpark.SparkV5.Pro
{
    /// <summary>
    /// v14 control lease and reviewed-plan executor. Does not create topology or visual wires.
    /// Every physical step is delegated to SparkNativeWireDirector -> the PLAYER's Wire Tool.
    /// Completion remains exclusively under LevelGamePlayManager / the circuit evaluator.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class SparkEngineeringControlHub : MonoBehaviour
    {
        public enum OperatingMode { Manual, Assisted, Auto }
        public enum ExecutionPhase { Idle, Running, Paused, Completed, Failed, Cancelled }

        [Header("Default user ownership")]
        [SerializeField] private OperatingMode startingMode = OperatingMode.Manual;
        [SerializeField] private bool createRuntimePanel = true;
        [Header("Verified native cable sequencing")]
        [SerializeField, Range(20f, 240f)] private float maxSecondsPerCable = 120f;
        [SerializeField] private bool requireVirtualPowerOff = true;
        [Header("Explanations (text always available)")]
        [SerializeField] private bool spokenActionNarration;
        [SerializeField] private SparkAIVoiceController optionalVoiceController;

        private SparkProExecutive executive;
        private SparkNativeWireDirector director;
        private SparkNativeWireCinematic performer;
        private SparkAdaptiveBodyOrchestrator adaptiveBody;
        private SparkNativeWireAutoEngineer existingRecorder;
        private SparkEngineeringDeviceOperator deviceOperator;
        private SparkNativeWiringPlan[] loadedPlans;
        private Coroutine activeRoutine;
        private SparkCircuitSystem activeCircuit;
        private Transform activeRoot;
        private bool nativeRecoveryFaultV12;
        private float nextObserverWarningFinal;
        private SparkNativeWiringPlan activePlan;
        private SparkLevel48Registration registrationMachine;
        private bool registrationControlsRunning;
        private RegistrationControl? registrationDispatch;
        private int registrationTopology;
        private SparkPowerSupply replacementSupply;
        private SparkSwitch replacementSwitch;
        private SwitchLeverController replacementLever;
        private SparkShelfSlot replacementSlot;
        private SparkShelfItem replacementStock;
        private SparkManualShelfPlacement replacementPlacement;
        private MeshRenderer replacementBand;
        private SparkElectronicObject replacementDispatch;
        private bool replacementDesired;
        private bool replacementEnergized;
        private bool cancelRequested;
        private bool pauseRequested;
        private int completedSteps;
        private int totalSteps;
        private string pendingFrom;
        private string pendingTo;
        private string dispatchFrom, dispatchTo;
        private Transform pendingRoot;
        private SparkNativeWiringPlan pendingPlan;
        private string lastMessage = "Ready. Player owns all tools in Manual mode.";
        private string currentAction = "None";
        private OperatingMode mode;
        private OperatingMode? previousCommandMode;
        private int pendingTopology;
        private string pendingRevision;
        private ExecutionPhase phase = ExecutionPhase.Idle;
        private readonly List<string> recentMessages = new List<string>(18);
        private const int MaxRecentMessages = 18;
        private static readonly Regex DirectWire = new Regex(
            @"^(?:spark[ ,]+)?(?:physically\s+)?(?:draw|create|connect|route|make)\s+(?:a\s+)?(?:real\s+|native\s+)?wire\s+from\s+",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public event Action StateChanged;

        // Only the UI command scope enables these markers. Native safety observers
        // retain their original synchronous order and exception semantics.
        private int uiTraceDepth;
        internal bool IsTracingUiCommand => uiTraceDepth > 0;
        internal void BeginUiCommandTrace() => uiTraceDepth++;
        internal void EndUiCommandTrace() => uiTraceDepth = Mathf.Max(0, uiTraceDepth - 1);

        public void TraceUiStage(string stage)
        {
            if (IsTracingUiCommand)
                Debug.Log("[SparkAIRecovery] frame=" + Time.frameCount + " " + stage, this);
        }

        internal void NotifyObservers(Action observers, string signal)
        {
            if(observers==null)return;
            // Status subscribers are advisory. One faulty UI subscriber cannot prevent native cleanup.
            foreach(Delegate entry in observers.GetInvocationList())
            {
                var handler=(Action)entry;
                try{TraceUiStage("OBSERVER_BEGIN "+signal);handler();TraceUiStage("OBSERVER_END "+signal);}
                catch(Exception error)
                {
                    if(Time.unscaledTime>=nextObserverWarningFinal)
                    {
                        nextObserverWarningFinal=Time.unscaledTime+3f;
                        Debug.LogWarning("[Spark AI] Status observer failed: "+signal+" / "+error.Message,this);
                    }
                }
            }
        }

        public OperatingMode Mode => mode;
        public OperatingMode PlayerMode => previousCommandMode ?? mode;
        internal int ModeAcknowledgement { get; private set; }
        internal int WiringOperationRevision { get; private set; }
        public ExecutionPhase Phase => phase;
        public bool IsExecuting => activeRoutine != null;
        public bool IsPaused => pauseRequested;
        public int CompletedSteps => completedSteps;
        public int TotalSteps => totalSteps;
        public string CurrentAction => currentAction;
        public string LastMessage => lastMessage;
        public bool SpokenActionNarration => spokenActionNarration;
        public string PendingStep => pendingBoardLabel??(string.IsNullOrEmpty(pendingFrom) ? "None" : pendingFrom + " -> " + pendingTo);
        public IReadOnlyList<string> RecentMessages => recentMessages;

        internal bool OwnsApprovedDispatch(string from, string to) =>
            IsExecuting && phase == ExecutionPhase.Running && mode != OperatingMode.Manual && !cancelRequested &&
            string.Equals(dispatchFrom, from, StringComparison.Ordinal) &&
            string.Equals(dispatchTo, to, StringComparison.Ordinal) && ContextMatches(out _);

        internal bool OwnsRegistrationDispatch(SparkNativeWiringPlan plan, SparkLevel48Registration machine,
            RegistrationControl control) =>
            IsExecuting && phase == ExecutionPhase.Running && mode == OperatingMode.Auto && !cancelRequested &&
            registrationControlsRunning && plan == activePlan && machine && machine == registrationMachine &&
            registrationDispatch == control && ContextMatches(out _, requireIsolation: false) &&
            (control == RegistrationControl.Isolate || activeCircuit.TopologyVersion == registrationTopology) &&
            !SignalWireBuilder.AnyWireDrawing;

        internal bool OwnsReplacementDevice(SparkNativeWiringPlan plan, SparkElectronicObject target, bool desired) =>
            IsExecuting && phase == ExecutionPhase.Running && mode == OperatingMode.Auto && !cancelRequested &&
            plan == activePlan && (plan.Replacement != null || plan.WorkstationProcedure) && target && target == replacementDispatch &&
            desired == replacementDesired && (target == replacementSupply || target == replacementSwitch) &&
            ContextMatches(out _, requireIsolation: false) && !SignalWireBuilder.AnyWireDrawing;

        private bool DispatchReviewedWire(string from, string to, out string detail)
        {
            dispatchFrom = from;
            dispatchTo = to;
            try { return director.TryStartApprovedStep(from, to, out detail); }
            finally { dispatchFrom = dispatchTo = null; }
        }

        private void Awake()
        {
            executive = GetComponent<SparkProExecutive>();
            director = GetComponent<SparkNativeWireDirector>();
            performer = GetComponent<SparkNativeWireCinematic>();
            adaptiveBody = GetComponent<SparkAdaptiveBodyOrchestrator>();
            existingRecorder = GetComponent<SparkNativeWireAutoEngineer>();
            deviceOperator = GetComponent<SparkEngineeringDeviceOperator>();
            mode = startingMode;
            Reload();
        }

        private void Start()
        {
            if (createRuntimePanel && !GetComponent<SparkEngineeringControlPanel>())
                gameObject.AddComponent<SparkEngineeringControlPanel>();
        }

        private void OnEnable()
        {
            SceneManager.activeSceneChanged += OnSceneChanged;
            if (!director) director = GetComponent<SparkNativeWireDirector>();
            if (director) director.StatusChanged += OnNativeStatus;
            if (performer) performer.StageChanged += OnNativeStage;
        }

        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= OnSceneChanged;
            if (director) director.StatusChanged -= OnNativeStatus;
            if (performer) performer.StageChanged -= OnNativeStage;
            CancelInternal("Control hub disabled; unfinished AI work cancelled.", true);
            ReleaseNativeDraft();
            RestoreCommandMode();
        }

        private bool CommandOwnsMotion => IsExecuting || (director && director.IsBusy) ||
            (performer && performer.IsPerforming) || (deviceOperator && deviceOperator.IsBusy) ||
            (adaptiveBody && adaptiveBody.ArmsInMotion);

        internal bool TryBeginCommandMode(OperatingMode required, out string reason)
        {
            reason = null;
            if(nativeRecoveryFaultV12 && required!=OperatingMode.Manual)
                reason="Incomplete native recovery. Restart game before another AI action.";
            else if (executive && executive.ExamMode)
                reason = "Independent examination is active.";
            else if (previousCommandMode.HasValue || CommandOwnsMotion || SignalWireBuilder.AnyWireDrawing)
                reason = "Finish or stop the current action first.";
            else if (mode != required)
            {
                previousCommandMode = mode;
                mode = required;
            }
            return reason == null;
        }

        internal void ReleaseCommandMode()
        {
            if (!CommandOwnsMotion) RestoreCommandMode();
        }

        private float nextFactoryPrefetch;
        private void LateUpdate()
        {
            if (previousCommandMode.HasValue) ReleaseCommandMode();
            if (Time.unscaledTime < nextFactoryPrefetch) return;
            nextFactoryPrefetch = Time.unscaledTime + .25f;
            var manager = executive ? executive.ActiveLevelManager : null;
            if (!manager || !manager.ActiveLevel || manager.ActiveLevel.LevelNumber == 20 || !manager.LayoutLoader) return;
            var prefab = manager.LayoutLoader.ActiveSourcePrefab;
            if (prefab)
                ProjectSpark.AutoDrawFactory.SparkFactoryPlanIndex.TryGet(manager.ActiveLevel.LevelNumber, prefab.name, out _, out _);
        }

        private void RestoreCommandMode()
        {
            if (!previousCommandMode.HasValue) return;
            mode = previousCommandMode.Value;
            previousCommandMode = null;
            NotifyObservers(StateChanged, "Hub.StateChanged");
        }

        private void OnSceneChanged(Scene previous, Scene next)
        {
            CancelInternal("Scene changed. AI tools released.", true);
            ClearPending();
            ReleaseNativeDraft();
            Reload();
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            if (IsExecuting || director && director.IsBusy)
                CancelInternal("Android suspended Spark. Unfinished native wiring cancelled.", true);
            if (deviceOperator && (deviceOperator.IsBusy || deviceOperator.Proposal != "None"))
                deviceOperator.Cancel();
            if (PendingStep != "None") ClearPending();
        }
#endif

        private void OnNativeStatus(string information)
        {
            if (IsExecuting && !string.IsNullOrWhiteSpace(information))
                Note("Native tool: " + information, false);
        }

        private void OnNativeStage() => NotifyObservers(StateChanged, "Hub.StateChanged");

        private void Note(string message, bool narrate = true)
        {
            lastMessage = message;
            recentMessages.Add(message);
            if (recentMessages.Count > MaxRecentMessages) recentMessages.RemoveAt(0);
            Debug.Log("[Spark Engineering v14] " + message, this);
            NotifyObservers(StateChanged, "Hub.StateChanged");
            if (narrate && spokenActionNarration && optionalVoiceController)
            {
                TraceUiStage("NARRATION_BEGIN");
                try{optionalVoiceController.SpeakText(message);}
                catch(Exception error){Debug.LogWarning("[Spark AI] Optional narration unavailable: "+error.Message,this);}
                TraceUiStage("NARRATION_END");
            }
        }

        private void SetPhase(ExecutionPhase value)
        {
            phase = value;
            NotifyObservers(StateChanged, "Hub.StateChanged");
        }

        private void ClearPending()
        {
            ClearUniversalSuggestion();
            pendingFrom = null;
            pendingTo = null;
            pendingRoot = null;
            pendingPlan = null;
            pendingRevision = null;
            NotifyObservers(StateChanged, "Hub.StateChanged");
        }

        public string SelectMode(OperatingMode next)
        {
            if (executive && executive.ExamMode && next != OperatingMode.Manual)
                return "Independent examination active: AI action modes are not available.";
            if (next != mode || previousCommandMode.HasValue)
            {
                // Changing owner cancels only the AI's unfinished native operation;
                // confirmed connections remain in the actual player wire registry.
                TraceUiStage("MODE_CANCEL_NATIVE_BEGIN");
                CancelInternal("Tool ownership changed; unfinished Spark action cancelled.", true);
                TraceUiStage("MODE_CANCEL_NATIVE_END");
                if (deviceOperator)
                {
                    TraceUiStage("MODE_CANCEL_DEVICE_BEGIN");
                    deviceOperator.Cancel();
                    TraceUiStage("MODE_CANCEL_DEVICE_END");
                }
                ClearPending();
                TraceUiStage("MODE_PENDING_CLEARED");
            }
            previousCommandMode = null;
            mode = next;
            ModeAcknowledgement++;
            if (phase == ExecutionPhase.Cancelled) SetPhase(ExecutionPhase.Idle);
            return Message("Mode: " + next + ". " +
                (next == OperatingMode.Manual ? "Player controls construction; Spark cannot wire on its own." :
                 next == OperatingMode.Assisted ? "Spark proposes one native action and waits for explicit approval." :
                 "Spark may execute reviewed or source-authorized native procedures; power and exam safety remain mandatory."));
        }

        public string Status()
        {
            return "Engineering mode=" + mode + ", phase=" + phase +
                ", tool owner=" + (activeRoutine != null ? "Spark" : "Player") +
                ", progress=" + completedSteps + "/" + totalSteps +
                ", pending=" + PendingStep + ", action=" + currentAction +
                ". " + lastMessage;
        }

        private string Message(string message)
        {
            Note(message, false); // SparkProExecutive already narrates interactive answers.
            return message;
        }

        public void SetSpokenNarration(bool enabled)
        {
            spokenActionNarration = enabled;
            Note(enabled ? "Spoken action narration enabled where a voice controller is bound." :
                           "Spoken action narration disabled; text narration remains available.", false);
        }

        public string Reload()
        {
            loadedPlans = Resources.LoadAll<SparkNativeWiringPlan>("SparkNativeWirePlans");
            return "Wiring plans refreshed: " + (loadedPlans == null ? 0 : loadedPlans.Length) + " assets found.";
        }

        private bool GetContext(out LevelGamePlayManager manager,
            out SparkAILevelContext level, out string error)
        {
            manager = executive ? executive.ActiveLevelManager : null;
            level = manager ? SparkAILevelContext.Capture(manager) : default;
            error = null;
            if (!executive || !manager || !level.Definition || !level.Layout ||
                !level.Layout.gameObject.activeInHierarchy || !level.Layout.SceneBindings || !manager.CircuitSystem ||
                !manager.LayoutLoader || manager.LayoutLoader.ActiveLayout != level.Layout)
                error = "No active authored level/layout, bindings, or circuit system.";
            else if (executive.ExamMode)
                error = "Independent exam mode forbids AI construction.";
            else if (manager.IsFailed)
                error = "The official evaluator reports level failure.";
            else if(nativeRecoveryFaultV12)
                error="Incomplete native recovery. Restart the game before starting another AI action; inspect native bench state.";
            return error == null;
        }

        private static string LayoutKey(string name) =>
            (name ?? string.Empty).Replace("(Clone)", string.Empty).Trim();

        private SparkNativeWiringPlan FindApprovedPlan(SparkAILevelContext level, out string error, bool requireRevision = false)
        {
            error = "No unique approved, unchanged practice plan matches this level/layout.";
            SparkNativeWiringPlan match = null;
            if (loadedPlans == null) Reload();
            for (int i = 0; loadedPlans != null && i < loadedPlans.Length; i++)
            {
                SparkNativeWiringPlan p = loadedPlans[i];
                if (!p || !p.IsApproved || p.LevelNumber != level.Definition.LevelNumber ||
                    !string.Equals(p.LayoutName, LayoutKey(level.Layout.name), StringComparison.Ordinal))
                    continue;
                if (!p.Validate(out string invalid))
                { error = "Approved plan is invalid: " + invalid; return null; }
                if (match) { error = "More than one approved plan matches: remove the ambiguity."; return null; }
                match = p;
            }
            if (match && (requireRevision || match.HasRevisionReview))
            {
                var prefab = executive.ActiveLevelManager.LayoutLoader.ActiveSourcePrefab;
                if (!match.MatchesReviewedLayout(level.Definition, prefab, out error)) return null;
#if UNITY_EDITOR
                if (!match.ValidateStoredAuthoredRevision(out error)) return null;
#endif
            }
            if (!match)
            {
                match = ProjectSpark.AutoDrawFactory.SparkAutoDrawRuntime.Resolve(level.Definition,
                    executive.ActiveLevelManager.LayoutLoader.ActiveSourcePrefab, out string factoryError);
                if (!string.IsNullOrEmpty(factoryError)) error = factoryError;
            }
            if (match) error = null;
            return match;
        }

        internal SparkNativeWiringPlan GetNexusConstructionPlan(out string reason)
        {
            return GetContext(out _, out var level, out reason)
                ? FindApprovedPlan(level, out reason, requireRevision: true)
                : null;
        }

        public string DrawCurrentLevel()
        {
            if (BodyHoldsEngineering(out string hold)) return Message(hold);
            if (!GetContext(out var manager, out var level, out string reason)) return Message(reason);
            if (mode == OperatingMode.Manual)
                return Message($"Level {level.Definition.LevelNumber} is in Manual mode. Select Assisted or Auto to authorize Spark construction.");
            return mode == OperatingMode.Assisted ? SuggestNext(requireRevision: true) : StartAuto(requireRevision: true);
        }

        private string ConstructionBlock(SparkAILevelContext level, string reason) =>
            $"Level {level.Definition.LevelNumber} ({level.Definition.DisplayName}) has {level.Definition.TargetCount} authored objectives. " +
            $"Construction blocked: {reason} Use Preview and the Universal Auto Draw review workflow for authored evidence.";

        public string ExplainConstruction()
        {
            if (!GetContext(out var manager, out var level, out string reason)) return Message(reason);
            var plan = FindActionPlan(level, out reason, requireRevision: true);
            string verdict = manager.HasCurrentElectricalEvaluation
                ? $"Evaluator: {manager.SatisfiedTargetCount}/{level.Definition.TargetCount} satisfied."
                : "Awaiting a current electrical evaluation.";
            if (!plan)
                return Message($"Level {level.Definition.LevelNumber}: {reason} {verdict} " +
                    "Review the authored layout, task requirements, and native tool capabilities before approving construction.");
            if (NativeDraft(plan)) return Message(ExplainNativePlan(plan)+" "+verdict+" "+PreviewDetails(plan,manager,level));
            string machine = plan.RegistrationControls.Count > 0
                ? $" plus {plan.RegistrationControls.Count} reviewed panel operations" : "";
            return Message($"Level {level.Definition.LevelNumber}: {plan.Wires.Count} reviewed wires{machine}. Evidence: " +
                $"{plan.SchematicReference}. {verdict} " + PreviewDetails(plan, manager, level));
        }

        public string ConstructionStatus()
        {
            var manager = executive ? executive.ActiveLevelManager : null;
            var level = manager ? manager.ActiveLevel : null;
            string stage = performer && performer.IsPerforming ? performer.Stage.ToString() : "Idle";
            var layout = manager && manager.LayoutLoader ? manager.LayoutLoader.ActiveLayout : null;
            string power = layout ? (HasActivePower(layout) ? "On" : "Off") : "Unavailable";
            return $"Level {(level ? level.LevelNumber.ToString() : "—")}, {mode}, {phase}, " +
                $"{completedSteps}/{totalSteps} native actions. {currentAction}. Hand: {stage}. " +
                $"Native tool: {(director && director.IsBusy ? "Busy" : "Idle")}. Power: {power}.";
        }

        private bool PowerSafe(SparkAILevelContext level) => !requireVirtualPowerOff || !HasActivePower(level.Layout);

        private static bool HasActivePower(SparkLevelLayout layout)
        {
            SparkPowerSupply[] supplies = layout.GetComponentsInChildren<SparkPowerSupply>(true);
            for (int i = 0; i < supplies.Length; i++)
                if (supplies[i] && supplies[i].IsOutputActive) return true;
            return false;
        }

        private bool ValidPair(SparkAILevelContext level, SparkNativeWiringPlan.WireStep step,
            out SparkTerminal a, out SparkTerminal b, out string error)
        {
            a = b = null;
            if (step == null)
            { error = "The reviewed wire step is missing."; return false; }
            return level.Layout.SceneBindings.TryResolveLivePair(level.Layout, step.fromId, step.toId, out a, out b, out error);
        }

        public string Preview() => Preview(requireCurrentRevision: false);

        private string Preview(bool requireCurrentRevision)
        {
            if (!GetContext(out var manager, out var level, out string reason)) return Message(reason);
            var plan = FindActionPlan(level, out reason, requireCurrentRevision);
            if (!plan)
            {
                if(NoCompetingReview(level,out _))
                {
                    string board=UniversalBoardPreview(manager,level);
                    if(board!=null)return Message(board);
                    if(level.Definition.LevelNumber>=94&&level.Definition.LevelNumber<=100)
                        return Message("Native board controller procedure: Auto mode may execute its native assembly and commissioning actions. No inferred wire plan.");
                    if(level.Definition.LevelNumber>=128&&level.Definition.LevelNumber<=130)
                        return Message(WorkshopPreview(level)??"Native workshop controls unavailable.");
                }
                SparkNativeWiringPlan candidate = null;
                foreach (var draft in loadedPlans)
                {
                    if (!draft || draft.LevelNumber != level.Definition.LevelNumber ||
                        draft.LayoutName != LayoutKey(level.Layout.name) || !draft.ValidateStructure(out _))
                        continue;
                    if (candidate)
                        return Message(ConstructionBlock(level, reason + " Multiple candidate assets require Editor review."));
                    candidate = draft;
                }
                string detail = candidate ? PreviewDetails(candidate, manager, level, reviewed: false) :
                    SparkConstructionEvidence.Preview(level);
                return Message(ConstructionBlock(level, reason) +
                    (string.IsNullOrWhiteSpace(detail) ? "" : "\n" + detail));
            }
            return Message(PreviewDetails(plan, manager, level));
        }

        private string PreviewDetails(SparkNativeWiringPlan plan, LevelGamePlayManager manager, SparkAILevelContext level,
            bool reviewed = true)
        {
            var result = new StringBuilder(NativeDraft(plan) ? "NATIVE SOURCE CONTRACT (not a reviewed plan): " :
                reviewed ? "APPROVED PRACTICE PLAN: " : "REVIEW REQUIRED: ").Append(plan.name);
            if(NativeDraft(plan))result.Append("\n").Append(ExplainNativePlan(plan));
            if (plan.WorkstationProcedure)
                return result.Append("\nOriginal-hand native stock placement, reviewed wire pairs, physical switches and official circuit validation.").ToString();
            if (plan.NativeBoardProcedure == SparkNativeWiringPlan.BoardProcedure.VoltageGuardianCommissioning)
                return result.Append("\nVoltage Guardian native fit, flux and solder, plated vias, exact original-hand copper, sequenced rail startup and protected W067 recovery.").ToString();
            if (plan.NativeBoardProcedure == SparkNativeWiringPlan.BoardProcedure.SensorMatrixCommissioning)
                return result.Append("\nSensor Matrix native fit, flux and solder, 12 split vias and exact original-hand copper, four-channel acquisition and safety recovery.").ToString();
            if (plan.NativeBoardProcedure == SparkNativeWiringPlan.BoardProcedure.BoardFoundryCommissioning)
                return result.Append("\nBoard Foundry native net inspection, 27 fitting and solder steps, six split vias, original-hand W001–W035 and protected load recovery.").ToString();
            if (plan.NativeBoardProcedure == SparkNativeWiringPlan.BoardProcedure.PulseArchitectCommissioning)
                return result.Append("\nPulse Architect net inspection, native fit and solder, split front/back copper and W049, followed by measured clock and PWM qualification.").ToString();
            if (plan.NativeBoardProcedure == SparkNativeWiringPlan.BoardProcedure.TransientShieldCommissioning)
                return result.Append("\nTransient Shield fit, solder, vias, original-hand copper and W075, followed by calibrated native load captures and protected recovery.").ToString();
            if (plan.NativeBoardProcedure == SparkNativeWiringPlan.BoardProcedure.SiliconBrainCommissioning)
                return result.Append("\nSilicon Brain fit, solder, vias, original-hand copper and W083, followed by native SWD, peripheral diagnostics and protected recovery.").ToString();
            if (plan.NativeBoardProcedure != SparkNativeWiringPlan.BoardProcedure.None)
            {
                result.Append("\nDigital Nexus isolated construction: native fit, solder and via panel controls, original-hand copper, W093 and fresh official continuity evaluation.");
                if (plan.NativeBoardProcedure == SparkNativeWiringPlan.BoardProcedure.DigitalNexusCommissioning)
                    result.Append("\nPowered commissioning includes firmware, boot, native bus diagnosis, fault repairs and W093 recovery.");
                return result.ToString();
            }
            for (int i = 0; i < plan.Wires.Count; i++)
            {
                var step = plan.Wires[i];
                if (!ValidPair(level, step, out var a, out var b, out string reason))
                {
                    result.Append('\n').Append(i + 1).Append(". ").Append(step?.fromId)
                        .Append(" -> ").Append(step?.toId).Append(" [blocked: ").Append(reason).Append(']');
                    continue;
                }
                result.Append('\n').Append(i + 1).Append(". ").Append(step.fromId)
                    .Append(" -> ").Append(step.toId)
                    .Append(manager.CircuitSystem.HasConnectionBetween(a, b) ? " [connected]" : " [pending]");
            }
            return result.ToString();
        }

        public string SuggestNext() => SuggestNext(requireRevision: false);

        private string SuggestNext(bool requireRevision)
        {
            if (mode != OperatingMode.Assisted)
                return Message("Switch to Assisted mode to request one native action.");
            if (IsExecuting || (director && director.IsBusy)) return Message("A native wiring action is already in progress.");
            if (!GetContext(out var manager, out var level, out string reason)) return Message(reason);
            var plan = FindActionPlan(level, out reason, requireRevision);
            if (!plan)
            {
                if(NoCompetingReview(level,out _))
                {
                    var board=SuggestUniversalBoard(manager,level);
                    if(board!=null)return board;
                    var workshop=SuggestWorkshop(level);if(workshop!=null)return workshop;
                }
                ClearPending();
                return Message(requireRevision ? ConstructionBlock(level, reason) : reason);
            }
            if (plan.NativeBoardProcedure != SparkNativeWiringPlan.BoardProcedure.None || plan.KelvinProcedure)
                return Message("This mixed procedure uses reviewed Auto execution. Native controls remain with the player in Assisted mode.");
            ClearPending();
            for (int i = 0; i < plan.Wires.Count; i++)
            {
                var step = plan.Wires[i];
                if (!ValidPair(level, step, out var a, out var b, out reason))
                    return Message("Cannot suggest step " + (i + 1) + ": " + reason);
                if (manager.CircuitSystem.HasConnectionBetween(a, b)) continue;
                pendingFrom = step.fromId;
                pendingTo = step.toId;
                pendingRoot = level.Layout.transform;
                pendingPlan = plan;
                pendingTopology = manager.CircuitSystem.TopologyVersion;
                pendingRevision = NativeDraft(plan) ? string.Empty : requireRevision ? plan.ReviewedRevision : null;
                currentAction = "Review: " + PendingStep;
                return Message("SUGGESTION ONLY: " + PendingStep + ". Confirm the authored schematic, then explicitly approve this step. No cable created.");
            }
            return Message("All authorized wiring connections are already present. The official evaluator determines remaining objectives.");
        }

        private string ShowSuggestedSource()
        {
            if (!GetContext(out _, out var level, out string reason)) return Message(reason);
            if (!pendingRoot || pendingRoot != level.Layout.transform || !pendingPlan || (!pendingPlan.IsApproved&&!NativeDraft(pendingPlan)))
                return Message("Suggest a native wire for the active level first.");
            if (!level.Layout.SceneBindings.TryResolveLivePair(level.Layout, pendingFrom, pendingTo, out var source, out _, out reason))
                return Message(reason);
            var character = GetComponent<SparkProCharacter>();
            if (!character || !character.isActiveAndEnabled || IsExecuting)
                return Message("The character is unavailable to point at the suggested source.");
            character.PointAt(source.transform, false, 1f);
            return Message("The reviewed source is " + pendingFrom + ". I'm pointing at its live terminal.");
        }

        public string ApproveSuggested()
        {
            if (BodyHoldsEngineering(out string hold)) return Message(hold);
            if (mode != OperatingMode.Assisted) return Message("This command requires Assisted mode.");
            if (deviceOperator && deviceOperator.IsBusy) return Message("A device action already owns Spark's hands.");
            if (IsExecuting || (director && director.IsBusy)) return Message("A wiring action is already running.");
            if(pendingWorkshop!=null)
            {
                if(!GetContext(out var workshopManager,out var workshopLevel,out string workshopReason))return Message(workshopReason);
                return ApproveWorkshop(workshopManager,workshopLevel);
            }
            if(pendingUniversalBoard!=null)
            {
                if(!GetContext(out var boardManager,out var boardLevel,out string boardReason))return Message(boardReason);
                return ApproveUniversalBoard(boardManager,boardLevel);
            }
            if (string.IsNullOrEmpty(pendingFrom) || !pendingRoot || !pendingPlan)
                return Message("No current suggestion. Use 'spark suggest next wire' first.");
            if (!GetContext(out var manager, out var level, out string reason)) return Message(reason);
            if (level.Layout.transform != pendingRoot || FindActionPlan(level, out reason) != pendingPlan)
            { ClearPending(); return Message("Plan or level changed. Suggest again before approval."); }
            if (pendingRevision != null && (manager.CircuitSystem.TopologyVersion != pendingTopology ||
                FindActionPlan(level, out _, requireRevision: true) != pendingPlan || pendingPlan.ReviewedRevision != pendingRevision))
            { ClearPending(); return Message("The circuit or reviewed plan changed. Ask for a fresh suggestion."); }
            if (!PowerSafe(level)) return Message("Turn the virtual power output OFF before wiring.");
            SparkNativeWiringPlan.WireStep found = null;
            for (int i = 0; i < pendingPlan.Wires.Count; i++)
            {
                var step = pendingPlan.Wires[i];
                if (step.fromId == pendingFrom && step.toId == pendingTo) { found = step; break; }
            }
            if (!ValidPair(level, found, out var a, out var b, out reason)) return Message(reason);
            if (manager.CircuitSystem.HasConnectionBetween(a, b))
            { ClearPending(); return Message("This wire is already connected. Nothing changed."); }
            if (!director) return Message("Native player wire director is missing.");
            if (existingRecorder && (existingRecorder.IsExecuting || existingRecorder.IsRecording))
                return Message("Finish player-wire recording or the existing action before approving a wire.");
            string sourceId = pendingFrom, destinationId = pendingTo;
            SparkNativeWiringPlan confirmedPlan = pendingPlan;
            ClearPending();
            activePlan = confirmedPlan;
            activeRoot = level.Layout.transform;
            activeCircuit = manager.CircuitSystem;
            currentAction = sourceId + " -> " + destinationId;
            completedSteps = 0;
            totalSteps = 1;
            cancelRequested = false;
            pauseRequested = false;
            WiringOperationRevision++;
            SetPhase(ExecutionPhase.Running);
            activeRoutine = StartCoroutine(GuardV12Routine(ExecuteSingle(sourceId, destinationId, a, b)));
            return Message("Approved one native wire: " + currentAction + ". Spark is using the actual player tool.");
        }

       
private IEnumerator ExecuteSingle(
    string from,
    string to,
    SparkTerminal a,
    SparkTerminal b)
{
    yield return null;

    // Validate the native wiring controller first.
    if (!director)
    {
        FinishFailure(
            "Native Wire Director is missing or unavailable.");
        yield break;
    }

    // Execute the approved connection using the real
    // player-native wiring tool.
    if (!DispatchReviewedWire(
        from, to, out string detail))
    {
        FinishFailure(
            "Native tool rejected this approved connection: " +
            detail);
        yield break;
    }

    float until =
        Time.realtimeSinceStartup + maxSecondsPerCable;

    float nextSafetyProbe = 0f;

    while (director &&
           director.IsBusy &&
           !cancelRequested &&
           Time.realtimeSinceStartup < until)
    {
        if (Time.realtimeSinceStartup >= nextSafetyProbe)
        {
            if (!ContextMatches(out string error))
            {
                FinishFailure(
                    "Safety changed while wiring: " + error);
                yield break;
            }

            nextSafetyProbe =
                Time.realtimeSinceStartup + 0.15f;
        }

        yield return null;
    }

    if (cancelRequested)
    {
        FinishCancelled();
        yield break;
    }

    if (director && director.IsBusy)
    {
        FinishFailure(
            "Physical wire action timed out.");
        yield break;
    }

    if (performer && !performer.Succeeded)
    {
        FinishFailure("Native physical action did not finish safely. " + director.LastStatus);
        yield break;
    }

    // Verify the authoritative electrical graph.
    if (!activeCircuit ||
        !a ||
        !b ||
        !activeCircuit.HasConnectionBetween(a, b))
    {
        FinishFailure(
            "Native tool did not confirm a physical circuit connection.");
        yield break;
    }

    completedSteps = 1;

    FinishSuccess(
        "Assisted wire electrically registered. " +
        "Further objectives remain evaluator-controlled.");
}

        public string StartAuto() => StartAuto(requireRevision: false);

        private string StartAuto(bool requireRevision)
        {
            if (BodyHoldsEngineering(out string hold)) return Message(hold);
            if (mode != OperatingMode.Auto) return Message("Select Auto AI mode first.");
            if (deviceOperator && deviceOperator.IsBusy) return Message("A device action already owns Spark's hands.");
            if (IsExecuting || (director && director.IsBusy)) return Message("A wiring operation is already active.");
            if (existingRecorder && (existingRecorder.IsExecuting || existingRecorder.IsRecording))
                return Message("Stop the v11 recorder or existing automation before starting v14.");
            if (!director) return Message("Native player wire director is missing.");
            if (!GetContext(out var manager, out var level, out string reason)) return Message(reason);
            var plan = FindActionPlan(level, out reason, requireRevision);
            var early=EarlyCircuitRecipe(level.Definition.LevelNumber);
            if(early!=null&&(!plan||NativeDraft(plan)))return StartEarlyCircuit(manager,level,early);
            if (!plan)
            {
                if(level.Definition.LevelNumber>=94)
                {
                    var board=StartNativeBoardFallback(manager,level);
                    if(board!=null)return board;
                }
                return Message(requireRevision ? ConstructionBlock(level, reason) : reason);
            }
            if (plan.NativeBoardProcedure is SparkNativeWiringPlan.BoardProcedure.SiliconBrainCommissioning or
                SparkNativeWiringPlan.BoardProcedure.TransientShieldCommissioning or
                SparkNativeWiringPlan.BoardProcedure.PulseArchitectCommissioning or
                SparkNativeWiringPlan.BoardProcedure.BoardFoundryCommissioning or
                SparkNativeWiringPlan.BoardProcedure.SensorMatrixCommissioning or
                SparkNativeWiringPlan.BoardProcedure.VoltageGuardianCommissioning)
                return StartPanelBoard(plan, manager, level);
            if (plan.NativeBoardProcedure != SparkNativeWiringPlan.BoardProcedure.None)
                return StartIsolatedBoard(plan, manager, level);
            if (plan.LevelNumber==20) return StartBridge20(plan,manager,level);
            if (plan.KelvinProcedure) return StartKelvin(plan, manager, level);
            if (plan.WorkstationProcedure) return StartWorkstation(plan, manager, level);
            SparkPowerSupply reviewedSupply = null;
            if (!string.IsNullOrWhiteSpace(plan.CompletionSupplyId) &&
                !TryBindConstructionSupply(level, plan, out reviewedSupply, out reason)) return Message(reason);
            SparkLevel48Registration machine = null;
            if (plan.RegistrationControls.Count > 0)
            {
                machine = level.Layout.GetComponentInChildren<SparkLevel48Registration>(true);
                if (!plan.HasRevisionReview || !deviceOperator || !machine || machine.layout != level.Layout ||
                    !machine.CanBeginConstruction || machine.ConstructionWireCount != plan.Wires.Count)
                    return Message("The reviewed native registration procedure needs its exact initialized Level 48 controller at mission start.");
            }
            else if (!reviewedSupply && plan.Replacement == null && !NativeDraft(plan) && !PowerSafe(level)) return Message("Turn the virtual power output OFF before AI wiring.");
            if (plan.Replacement != null && (!plan.HasRevisionReview || !TryBindReplacement(level, plan.Replacement, out reason)))
                return Message("Reviewed resistor construction is unavailable. " + reason);
            for (int i = 0; i < plan.Wires.Count; i++)
            {
                if (!ValidPair(level, plan.Wires[i], out var from, out var to, out reason))
                {
                    if (plan.Replacement != null && ReplacementPairAwaitsPlacement(level, plan.Wires[i], plan.Replacement))
                        continue;
                    if(NativeDraft(plan)&&HasSourceSlot&&SourcePairPending(level,plan.Wires[i]))continue;
                    return Message("Approved step " + (i + 1) + " invalid: " + reason);
                }
                if (machine && !machine.MatchesConstructionWire(i, from, to))
                    return Message("Reviewed wiring order differs from the active native registration controller.");
            }
            cancelRequested = false;
            pauseRequested = false;
            completedSteps = 0;
            totalSteps = plan.Wires.Count + plan.RegistrationControls.Count + (plan.Replacement != null ? 4 : 0);
            if (reviewedSupply) totalSteps += plan.IsolateSupplyBeforeWiring ? 2 : 1;
            activeRoot = level.Layout.transform;
            activeCircuit = manager.CircuitSystem;
            activePlan = plan;
            nativeSlotPlacementPending=NativeDraft(plan)&&HasSourceSlot;
            if(nativeSlotPlacementPending)totalSteps++;
            constructionSupply = reviewedSupply;
            registrationMachine = machine;
            currentAction = "Preparing native plan: " + plan.name;
            WiringOperationRevision++;
            SetPhase(ExecutionPhase.Running);
            activeRoutine = StartCoroutine(GuardV12Routine(ExecutePlan(plan, requireRevision && plan.LevelNumber != 20)));
            return Message("AUTO started: " + plan.Wires.Count + (NativeDraft(plan)?" source-declared wires":" reviewed wires") + " using the real PLAYER Wire Tool" +
                (machine ? $" and {plan.RegistrationControls.Count} reviewed native machine controls."
                    : plan.Replacement != null ? ", native resistor placement and reviewed power sequencing."
                    : reviewedSupply ? " and reviewed native supply commissioning." : ".") +
                " Pause operates between actions.");
        }

        // V12.1: guard nested native iterators while preserving Unity yield instructions.
        private IEnumerator GuardV12Routine(IEnumerator routine)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(routine);
            try
            {
                while (stack.Count != 0)
                {
                    var current = stack.Peek();
                    bool moved = false;
                    object yielded = null;
                    Exception fault = null;
                    try
                    {
                        moved = current.MoveNext();
                        if (moved) yielded = current.Current;
                    }
                    catch (Exception ex) { fault = ex; }
                    if (fault != null)
                    {
                        Debug.LogException(fault, this);
                        // Unwind iterator finally blocks before native isolation.
                        while (stack.Count != 0) DisposeV12Iterator(stack.Pop());
                        try { FinishFailure("Native drawing interrupted. See Unity log for details."); }
                        catch (Exception recoveryFault)
                        {
                            Debug.LogException(recoveryFault, this);
                            // Do not claim successful isolation when native recovery failed.
                            activeRoutine = null;
                            pauseRequested = false;
                            cancelRequested = true;
                            currentAction = "Recovery failed; check native tool and supply state";
                            lastMessage = "Native cleanup did not confirm release. Stop automation and inspect the native bench; manual progress is not fabricated.";
                            nativeRecoveryFaultV12=true;
                            phase = ExecutionPhase.Failed;
                            NotifyObservers(StateChanged,"Hub.StateChanged");
                        }
                        yield break;
                    }
                    if (!moved)
                    {
                        var disposalFault=DisposeV12Iterator(stack.Pop());
                        if(disposalFault!=null)
                        {
                            while(stack.Count!=0)DisposeV12Iterator(stack.Pop());
                            nativeRecoveryFaultV12=true;
                            FinishFailure("Native iterator cleanup failed. Restart game before further AI actions.");
                            yield break;
                        }
                        continue;
                    }
                    if (yielded is IEnumerator nested && !(yielded is CustomYieldInstruction))
                        stack.Push(nested);
                    else
                        yield return yielded;
                }
            }
            finally
            {
                while (stack.Count != 0) DisposeV12Iterator(stack.Pop());
            }
        }

        private Exception DisposeV12Iterator(IEnumerator iterator)
        {
            try { (iterator as IDisposable)?.Dispose();return null; }
            catch(Exception ex){nativeRecoveryFaultV12=true;Debug.LogException(ex,this);return ex;}
        }

        private IEnumerator ExecutePlan(SparkNativeWiringPlan plan, bool requireOfficialCompletion)
        {
            commissioningCreatedWires.Clear();
            yield return null;
            if(NativeDraft(plan)&&!IsolateSourceDraft(out string sourceIsolation))
            {FinishFailure("Source-contract isolation failed. "+sourceIsolation);yield break;}
            if(nativeSlotPlacementPending)
            {
                yield return PrepareNativeSourceSlot();
                if(!IsExecuting)yield break;
            }
            if (constructionSupply && plan.IsolateSupplyBeforeWiring)
            {
                currentAction = "Isolate reviewed supply: " + plan.CompletionSupplyId;
                if (!DispatchConstructionSupply(plan, false, out string isolationError) || !ContextMatches(out isolationError))
                { FinishFailure("Native supply isolation did not verify. " + isolationError); yield break; }
                completedSteps++;
                Note("Native device operator verified output OFF for " + plan.CompletionSupplyId + ".");
            }
            if (registrationMachine)
            {
                registrationControlsRunning = true;
                yield return RunRegistrationControl(plan, RegistrationControl.Isolate);
                if (phase != ExecutionPhase.Running) yield break;
                registrationControlsRunning = false;
            }
            if (plan.Replacement != null)
            {
                yield return PrepareReplacement(plan);
                if (!IsExecuting) yield break;
            }
            if(NativeDraft(plan)&&plan.LevelNumber==48)
            {
                yield return RunSourceRegistration(plan);
                yield break;
            }
            if(NativeDraft(plan)&&plan.LevelNumber==37)
            {
                yield return RunSourceKelvin(plan);
                yield break;
            }
            for (int i = 0; i < plan.Wires.Count; i++)
            {
                yield return ExecuteReviewedWire(plan, i);
                if (!IsExecuting) yield break;
            }
            if (!ContextMatches(out string finalError))
            { FinishFailure("Final evaluation interrupted: " + finalError); yield break; }
            if (registrationMachine)
            {
                registrationTopology = activeCircuit.TopologyVersion;
                registrationControlsRunning = true;
                for (int i = 1; i < plan.RegistrationControls.Count; i++)
                {
                    while (pauseRequested && !cancelRequested)
                    {
                        if (!ContextMatches(out string pausedError, requireIsolation: false) ||
                            activeCircuit.TopologyVersion != registrationTopology)
                        { FinishFailure("Registration changed while paused. " + pausedError); yield break; }
                        if (phase != ExecutionPhase.Paused) SetPhase(ExecutionPhase.Paused);
                        yield return null;
                    }
                    if (cancelRequested) { FinishCancelled(); yield break; }
                    SetPhase(ExecutionPhase.Running);
                    yield return RunRegistrationControl(plan, plan.RegistrationControls[i]);
                    if (phase != ExecutionPhase.Running) yield break;
                }
                var machineEvaluator = executive.ActiveLevelManager;
                if (!machineEvaluator.HasCurrentElectricalEvaluation || !machineEvaluator.IsCompleted)
                { FinishFailure("Registration ended without fresh official completion."); yield break; }
                FinishSuccess("Reviewed registration wiring and device operations passed all six official objectives.");
                yield break;
            }
            if (plan.Replacement != null)
            {
                yield return CompleteReplacement(plan);
                yield break;
            }
            if (constructionSupply)
            {
                yield return CommissionWiring(plan);
                yield break;
            }
            if(TryBindStarterCommission(plan,out var starterSupply))
            {
                yield return CommissionStarter(plan,starterSupply);
                yield break;
            }
            if(NativeDraft(plan)&&StaticDcMission(plan.LevelNumber))
            {
                if(TryStaticDcProof(plan,false,out var dc,out string reason))
                {
                    yield return CommissionStaticDc(plan,dc);
                    yield break;
                }
                FinishNativeHandoff("All authored wires verified. Static DC commissioning deferred: "+reason);
                yield break;
            }
            if(NativeDraft(plan)&&CircuitCommissionMission(plan.LevelNumber))
            {
                if(TryBindCircuitCommission(plan,out var circuitProcedure,out string issue))
                {
                    yield return RunCircuitCommission(plan,circuitProcedure);
                    yield break;
                }
                FinishNativeHandoff("Native wiring verified. Commissioning deferred: "+issue);
                yield break;
            }
            var evaluator = executive ? executive.ActiveLevelManager : null;
            if(NativeDraft(plan))
            {
                double until=Time.realtimeSinceStartupAsDouble+6d;
                while(evaluator&&!evaluator.HasCurrentElectricalEvaluation&&Time.realtimeSinceStartupAsDouble<until)
                {
                    if(cancelRequested){FinishCancelled();yield break;}
                    if(!ContextMatches(out string issue)){FinishFailure(issue);yield break;}
                    yield return null;
                }
                if(!ContextMatches(out string nativeIssue)){FinishFailure(nativeIssue);yield break;}
                if(evaluator&&evaluator.HasCurrentElectricalEvaluation&&evaluator.IsCompleted)
                    FinishSuccess("Source-declared native wiring and official completion verified.");
                else FinishNativeHandoff("All source-declared wires verified. Complete outstanding power, stock or functional objectives using native controls. No victory claimed.");
                yield break;
            }
            if (requireOfficialCompletion)
            {
                currentAction = "Verify official objectives";
                double deadline = Time.realtimeSinceStartupAsDouble + 6d;
                while (evaluator && !evaluator.HasCurrentElectricalEvaluation && Time.realtimeSinceStartupAsDouble < deadline)
                {
                    if (cancelRequested) { FinishCancelled(); yield break; }
                    if (!ContextMatches(out string issue)) { FinishFailure("Verification interrupted. " + issue); yield break; }
                    yield return null;
                }
                if (!ContextMatches(out string verificationIssue))
                { FinishFailure("Verification interrupted. " + verificationIssue); yield break; }
                if (!evaluator || !evaluator.HasCurrentElectricalEvaluation || !evaluator.IsCompleted)
                {
                    string count = evaluator && evaluator.HasCurrentElectricalEvaluation
                        ? $"Official evaluator {evaluator.SatisfiedTargetCount}/{evaluator.ActiveTargetCount}."
                        : "A fresh official evaluation is unavailable.";
                    FinishNativeHandoff("All reviewed native connections verified. " + count + " Remaining actions require authored review.");
                    yield break;
                }
            }
            string verdict = evaluator && evaluator.HasCurrentElectricalEvaluation
                ? evaluator.IsCompleted ? "Official level evaluator reports completed."
                    : $"Official evaluator reports {evaluator.SatisfiedTargetCount}/{evaluator.ActiveLevel.TargetCount} objectives. Turn on power or complete remaining tasks through the native controls."
                : "Wiring finished. Await a current official evaluation.";
            if(evaluator&&evaluator.HasCurrentElectricalEvaluation&&evaluator.IsCompleted)FinishSuccess("All approved practice wires checked. " + verdict);
            else FinishNativeHandoff("All approved practice wires checked. " + verdict);
        }

        private IEnumerator ExecuteReviewedWire(SparkNativeWiringPlan plan, int i)
        {
            while (pauseRequested && !cancelRequested)
            {
                if (phase != ExecutionPhase.Paused) SetPhase(ExecutionPhase.Paused);
                if (!ContextMatches(out string pausedError))
                { FinishFailure("While paused: " + pausedError); yield break; }
                yield return new WaitForSecondsRealtime(0.2f);
            }
            if (cancelRequested) { FinishCancelled(); yield break; }
            if (!ContextMatches(out string validationError))
            { FinishFailure("Safety interrupted the plan: " + validationError); yield break; }
            var level = SparkAILevelContext.Capture(executive.ActiveLevelManager);
            var step = plan.Wires[i];
            if (!ValidPair(level, step, out var a, out var b, out validationError))
            { FinishFailure("Step " + (i + 1) + ": " + validationError); yield break; }
            currentAction = (i + 1) + "/" + plan.Wires.Count + ": " + step.fromId + " -> " + step.toId;
            SetPhase(ExecutionPhase.Running);
            if(NativeDraft(plan)&&nativeHarnessPairs.Contains(TerminalPair(a,b)))
            {
                completedSteps++;
                Note("Existing authored conductive harness verified; no duplicate wire created.",false);
                yield break;
            }
            if (activeCircuit.HasConnectionBetween(a, b))
            {
                if(UseNativeExactAutoWire(plan)&&!ExactNativeWire(a,b)){FinishFailure("Existing connection is not one exact native wire.");yield break;}
                completedSteps++;
                Note("Already connected; verified " + currentAction + ".", false);
                yield break;
            }
            if(UseNativeExactAutoWire(plan))
            {
                if(!CommitNativeExactAutoWire(a,b,out string nativeToolReason))
                {FinishFailure("Native exact tool rejected step "+(i+1)+": "+nativeToolReason);yield break;}
                if(NativeDraft(plan)&&FaultCommissionMission(plan.LevelNumber))
                {
                    var port=GetComponent<SparkAINativeSignalWirePort>();
                    if(!port||!activeCircuit.TryGetConnection(port.LastAIConnectionId,out var made)||
                        made.Kind!=SparkConnectionKind.Wire||!made.Connects(a,b))
                    {FinishFailure("Native feedback cable ownership could not be proved.");yield break;}
                    commissioningCreatedWires[TerminalPair(a,b)]=made.Id;
                }
                Note("Native Wire Tool API committed exact terminals; no physical hand claim.",false);
            }
            else
            {
                Note("I will approach " + step.fromId + " and carry the native cable to " + step.toId + ".");
                if (!DispatchReviewedWire(step.fromId, step.toId, out string startInfo))
                { FinishFailure("Native director rejected step " + (i + 1) + ": " + startInfo); yield break; }
                float deadline = Time.realtimeSinceStartup + maxSecondsPerCable;
                float nextSafetyProbe = 0f;
                while (director && director.IsBusy && !cancelRequested && Time.realtimeSinceStartup < deadline)
                {
                    if (Time.realtimeSinceStartup >= nextSafetyProbe)
                    {
                        if (!ContextMatches(out string runningError))
                        { FinishFailure("Safety interrupted native wiring: " + runningError); yield break; }
                        nextSafetyProbe = Time.realtimeSinceStartup + 0.15f;
                    }
                    yield return null;
                }
                if (cancelRequested) { FinishCancelled(); yield break; }
                if (director && director.IsBusy) { FinishFailure("Wire " + (i + 1) + " timed out."); yield break; }
                if (performer && !performer.Succeeded)
                { FinishFailure($"Wire {i + 1} did not finish its physical action safely. " + director.LastStatus); yield break; }
                if (!activeCircuit || !a || !b || !activeCircuit.HasConnectionBetween(a, b))
                { FinishFailure("Native cable for step " + (i + 1) + " was not registered by SparkCircuitSystem."); yield break; }
            }
            completedSteps++;
            Note("Native cable confirmed: " + currentAction + ".");
            // FixedUpdate may stop indefinitely while gameplay is paused.
            double fixedBefore = Time.fixedTimeAsDouble;
            double fixedDeadline = Time.realtimeSinceStartupAsDouble + 6d;
            while (Time.fixedTimeAsDouble <= fixedBefore)
            {
                if (cancelRequested) { FinishCancelled(); yield break; }
                if (!ContextMatches(out string fixedError))
                { FinishFailure("Post-wire evaluation interrupted: " + fixedError); yield break; }
                if (Time.realtimeSinceStartupAsDouble >= fixedDeadline)
                { FinishFailure("No native physics step after wiring. Resume gameplay and retry; confirmed connections remain."); yield break; }
                yield return null;
            }
            if (cancelRequested) { FinishCancelled(); yield break; }
            if (!ContextMatches(out string postWireError))
            { FinishFailure("Post-wire evaluation interrupted: " + postWireError); yield break; }
            if (executive.ActiveLevelManager.IsFailed)
            { FinishFailure("Official evaluator reported a failed level. No override attempted."); yield break; }
        }

        private bool TryBindReplacement(SparkAILevelContext level, SparkNativeWiringPlan.ResistorReplacement recipe, out string reason)
        {
            reason = "The reviewed replacement needs an idle original hand, native Device Operator, stock and authored workstation.";
            if (!performer || performer.IsPerforming || !deviceOperator) return false;
            var bindings = level.Layout.SceneBindings;
            if (!bindings.TryGetComponent(recipe.supplyId, out var supply) || supply is not SparkPowerSupply source ||
                !bindings.TryGetComponent(recipe.switchId, out var device) || device is not SparkSwitch control ||
                !source.transform.IsChildOf(level.Layout.transform) || !control.transform.IsChildOf(level.Layout.transform) ||
                !control.TryGetComponent<SwitchLeverController>(out var lever) || lever.Switch != control ||
                !lever.TryGetPressPoint(out _) || !bindings.IsTerminalIdDeclared(recipe.inputId) ||
                !bindings.IsTerminalIdDeclared(recipe.outputId)) return false;
            SparkShelfSlot slot = null;
            foreach (var candidate in level.Layout.GetComponentsInChildren<SparkShelfSlot>())
            {
                if (candidate.Kind != SparkShelfSlotKind.Workstation || candidate.SlotId != recipe.slotId) continue;
                if (slot) return false;
                slot = candidate;
            }
            if (!slot || (slot.Occupant && (!slot.InstalledItem || !MatchesResistor(slot.InstalledItem, recipe)))) return false;
            var shelf = FindFirstObjectByType<SparkObjectShelf>();
            var placement = FindFirstObjectByType<SparkManualShelfPlacement>();
            if (!shelf || !placement || placement.HasSelection) return false;
            SparkShelfItem stock = slot.InstalledItem;
            MeshRenderer band = null;
            if (!stock)
            {
                foreach (var item in shelf.RegisteredItems)
                {
                    if (!item || !item.IsInStorage || item.CurrentSlot != item.PreferredStorageSlot || !item.CanBeSelected ||
                        !MatchesResistor(item, recipe) || !placement.AllowsPlacement(item, slot)) continue;
                    foreach (var mesh in item.GetComponentsInChildren<MeshRenderer>())
                        if (mesh.enabled && mesh.name == recipe.graspBand) { band = mesh; break; }
                    if (band) { stock = item; break; }
                }
                if (!stock) return false;
            }
            replacementSupply = source;
            replacementSwitch = control;
            replacementLever = lever;
            replacementSlot = slot;
            replacementStock = stock;
            replacementPlacement = placement;
            replacementBand = band;
            reason = null;
            return true;
        }

        private static bool MatchesResistor(SparkShelfItem item, SparkNativeWiringPlan.ResistorReplacement recipe) =>
            item.TryGetComponent<SparkResistor>(out var resistor) && Mathf.Approximately(resistor.ResistanceOhms, recipe.resistanceOhms);

        private static bool ReplacementPairAwaitsPlacement(SparkAILevelContext level, SparkNativeWiringPlan.WireStep step,
            SparkNativeWiringPlan.ResistorReplacement recipe)
        {
            var bindings = level.Layout.SceneBindings;
            bool IsPending(string id) => (id == recipe.inputId || id == recipe.outputId) &&
                bindings.ResolveLiveTerminal(level.Layout, id, out _) == SparkLevelSceneBindings.TerminalResolution.RUNTIME_SLOT_UNPOPULATED;
            bool Available(string id) => IsPending(id) ||
                bindings.ResolveLiveTerminal(level.Layout, id, out _) == SparkLevelSceneBindings.TerminalResolution.Resolved;
            return (IsPending(step.fromId) || IsPending(step.toId)) && Available(step.fromId) && Available(step.toId);
        }

        private bool ReplacementValid(bool isolated) =>
            !cancelRequested && !SignalWireBuilder.AnyWireDrawing && ContextMatches(out _, requireIsolation: false) && (!isolated ||
                !HasActivePower(executive.ActiveLevelManager.LayoutLoader.ActiveLayout));

        private IEnumerator AwaitReplacementAction()
        {
            while (pauseRequested && ReplacementValid(true))
            {
                if (phase != ExecutionPhase.Paused) SetPhase(ExecutionPhase.Paused);
                yield return null;
            }
            if (!ReplacementValid(true)) FinishFailure("Replacement context changed during a reviewed action.");
            else SetPhase(ExecutionPhase.Running);
        }

        private IEnumerator SetReplacementSwitch(SparkNativeWiringPlan plan, bool closed)
        {
            if (replacementSwitch.IsClosed == closed) yield break;
            var control = replacementSwitch;
            bool dispatched = false;
            string error = null;
            void Dispatch()
            {
                replacementDispatch = control;
                replacementDesired = closed;
                try { dispatched = deviceOperator.TrySetReplacementSwitch(plan, control, closed, out error); }
                finally { replacementDispatch = null; }
            }
            yield return performer.OperateDevice(replacementLever, director.Workbench, activeRoot,
                () => ReplacementValid(true), Dispatch);
            var arms = performer.GetComponent<SparkTelescopicArms>();
            if (!dispatched || !control || control.IsClosed != closed || !arms || !arms.IsRightArmResting)
                FinishFailure("Original-hand switch operation failed. " + (error ?? performer.LastError));
        }

        private IEnumerator PrepareReplacement(SparkNativeWiringPlan plan)
        {
            var recipe = plan.Replacement;
            currentAction = "Isolate reviewed virtual supply";
            replacementDispatch = replacementSupply;
            replacementDesired = false;
            bool isolated = deviceOperator.TrySetReplacementSupply(plan, replacementSupply, false, out string error);
            replacementDispatch = null;
            if (!isolated || !ReplacementValid(true))
            { FinishFailure("Could not isolate the replacement layout. " + error); yield break; }
            yield return SetReplacementSwitch(plan, false);
            if (!IsExecuting) yield break;
            completedSteps++;
            yield return AwaitReplacementAction();
            if (!IsExecuting) yield break;
            currentAction = $"Place the reviewed {recipe.resistanceOhms} ohm resistor in {recipe.slotId}";
            if (replacementSlot.InstalledItem != replacementStock)
            {
                yield return performer.PlaceShelfPart(replacementPlacement, replacementStock, replacementSlot,
                    replacementBand, director.Workbench, activeRoot, () => ReplacementValid(true));
                if (!performer.Succeeded || !ReplacementValid(true))
                { FinishFailure("Original-hand placement failed. " + performer.LastError); yield break; }
            }
            var layout = executive.ActiveLevelManager.LayoutLoader.ActiveLayout;
            var bindings = layout.SceneBindings;
            float deadline = Time.realtimeSinceStartup + 2f;
            bool Installed()
            {
                return replacementSlot && replacementStock && replacementSlot.InstalledItem == replacementStock &&
                    replacementStock.TryGetComponent<SparkResistor>(out var resistor) &&
                    bindings.ResolveLiveTerminal(layout, recipe.inputId, out var input) == SparkLevelSceneBindings.TerminalResolution.Resolved &&
                    bindings.ResolveLiveTerminal(layout, recipe.outputId, out var output) == SparkLevelSceneBindings.TerminalResolution.Resolved &&
                    input != output && input.Owner == resistor && output.Owner == resistor;
            }
            while (ReplacementValid(true) && !Installed() && Time.realtimeSinceStartup < deadline) yield return null;
            if (!ReplacementValid(true) || !Installed())
            { FinishFailure("Installed resistor did not own both reviewed native terminals."); yield break; }
            completedSteps++;
            Note("Original-hand placement verified with both installed stock terminals.");
        }

        private IEnumerator CompleteReplacement(SparkNativeWiringPlan plan)
        {
            yield return AwaitReplacementAction();
            if (!IsExecuting) yield break;
            currentAction = "Physically close reviewed bench switch";
            yield return SetReplacementSwitch(plan, true);
            if (!IsExecuting) yield break;
            completedSteps++;
            yield return AwaitReplacementAction();
            if (!IsExecuting) yield break;
            var manager = executive.ActiveLevelManager;
            float deadline = Time.realtimeSinceStartup + 6f;
            while (ReplacementValid(true) && !pauseRequested && !manager.HasCurrentElectricalEvaluation &&
                Time.realtimeSinceStartup < deadline) yield return null;
            yield return AwaitReplacementAction();
            if (!IsExecuting) yield break;
            if (!manager.HasCurrentElectricalEvaluation)
            { FinishFailure("Fresh isolated evaluation was unavailable before power."); yield break; }
            currentAction = "Activate reviewed virtual supply";
            int previousSolve = manager.ElectricalSolver.CompletedSolveRevision;
            int topology = activeCircuit.TopologyVersion;
            replacementDispatch = replacementSupply;
            replacementDesired = true;
            replacementEnergized = deviceOperator.TrySetReplacementSupply(plan, replacementSupply, true, out string error);
            replacementDispatch = null;
            if (!replacementEnergized) { FinishFailure("Native power rejected. " + error); yield break; }
            deadline = Time.realtimeSinceStartup + 8f;
            while (ReplacementValid(false) && replacementSupply.IsOutputActive && activeCircuit.TopologyVersion == topology &&
                Time.realtimeSinceStartup < deadline)
            {
                if (manager.HasCurrentElectricalEvaluation && manager.LastEvaluatedSolveRevision > previousSolve)
                {
                    if (manager.SourceShorted || manager.TargetShorted || manager.Overloaded) break;
                    if (manager.IsCompleted && manager.SatisfiedTargetCount == manager.ActiveLevel.TargetCount)
                    {
                        completedSteps++;
                        FinishSuccess($"Reviewed resistor construction verified by the official evaluator at {manager.SatisfiedTargetCount}/{manager.ActiveLevel.TargetCount}.");
                        yield break;
                    }
                }
                yield return null;
            }
            FinishFailure("Native power never produced fresh official completion.");
        }

        private IEnumerator RunRegistrationControl(SparkNativeWiringPlan plan, RegistrationControl control)
        {
            currentAction = "Native registration: " + control;
            Note("Checking " + currentAction + ".", false);
            bool applied = false;
            bool evaluatedAfterStop = false;
            float deadline = Time.realtimeSinceStartup + 55f;
            int objective = control switch
            {
                RegistrationControl.Energize => 1,
                RegistrationControl.Calibrate => 2,
                RegistrationControl.Start30 => 3,
                RegistrationControl.Select60 => 4,
                RegistrationControl.TestGlare => 5,
                RegistrationControl.ResumeWeb or RegistrationControl.StopVerifiedWeb => 6,
                _ => 0
            };
            while (Time.realtimeSinceStartup < deadline)
            {
                if (!ContextMatches(out string error, requireIsolation: false) || !registrationMachine ||
                    SignalWireBuilder.AnyWireDrawing ||
                    control != RegistrationControl.Isolate && activeCircuit.TopologyVersion != registrationTopology)
                { FinishFailure($"Registration interrupted during {control}. " + error); yield break; }
                if (!registrationMachine.TryObserveConstructionControl(control, out bool available,
                    out bool confirmed, out error))
                { FinishFailure($"{control}: " + error); yield break; }
                var manager = executive.ActiveLevelManager;
                if (control == RegistrationControl.StopVerifiedWeb && confirmed && !evaluatedAfterStop)
                {
                    // Completed levels stop queuing evaluations. Stopping the
                    // drive dirties the solver, so explicitly ask the same
                    // native evaluator for its final readback.
                    evaluatedAfterStop = true;
                    manager.EvaluateNow();
                    if (!ContextMatches(out error, requireIsolation: false))
                    { FinishFailure("Registration changed during the final evaluation. " + error); yield break; }
                }
                if (confirmed && (objective == 0 || manager.HasCurrentElectricalEvaluation &&
                    manager.SatisfiedTargetCount >= objective))
                {
                    completedSteps++;
                    Note($"Native registration confirmed {control}" +
                        (objective > 0 ? $" with official evaluator {manager.SatisfiedTargetCount}/6." : "."));
                    yield break;
                }
                if (!applied && available && (control != RegistrationControl.Energize || manager.HasCurrentElectricalEvaluation))
                {
                    registrationDispatch = control;
                    applied = deviceOperator && deviceOperator.TryDispatchRegistrationControl(plan, registrationMachine, control, out error);
                    registrationDispatch = null;
                    if (!applied) { FinishFailure($"{control}: " + error); yield break; }
                }
                yield return new WaitForSecondsRealtime(0.05f);
            }
            var evaluator = executive ? executive.ActiveLevelManager : null;
            bool fresh = evaluator && evaluator.HasCurrentElectricalEvaluation;
            FinishFailure($"Native registration did not verify {control} within 55 seconds. " +
                $"Native command dispatched: {applied}; current evaluator: {fresh}.");
        }

        private bool ContextMatches(out string error, bool requireIsolation = true)
        {
            if (!GetContext(out var manager, out var level, out error)) return false;
            if (!activeRoot || level.Layout.transform != activeRoot ||
                !activeCircuit || manager.CircuitSystem != activeCircuit)
            { error = "Active level, layout or circuit system changed."; return false; }
            if((activeWorkshop!=null||NativeBoardActive||NativeDraft(activePlan))&&BodyHoldsEngineering(out error))return false;
            if(activeWorkshop!=null)
            {
                if(!activeWorkshop.owner||activeWorkshop.layout!=level.Layout||(!activeWorkshop.isolated()&&!workshopCommissioning))
                {error="Native workshop identity or isolation changed.";return false;}
                return true;
            }
            if(NativeBoardActive)
            {
                if(!universalBoard.owner||universalBoard.layout!=level.Layout||(universalBoard.powered()&&!universalBoardCommissioning))
                {error="Native board identity or bench isolation changed.";return false;}
                return true;
            }
            if(NativeDraft(activePlan))
            {
                if(!ValidateNativeDraft(level,activePlan,out error,requireIsolation,nativeSlotPlacementPending))return false;
            }
            else if (!ReferenceEquals(activePlan, null) && (!activePlan || !activePlan.IsApproved))
            { error = "Approved plan was edited or revoked."; return false; }
            if (activePlan && activePlan.HasRevisionReview &&
                !activePlan.MatchesReviewedLayout(level.Definition, manager.LayoutLoader.ActiveSourcePrefab, out error))
                return false;
            if (requireIsolation && (kelvinFixture || constructionSupply || activePlan && activePlan.Replacement != null
                ? HasActivePower(level.Layout) : !PowerSafe(level)))
            { error = "Virtual supply became active while wiring."; return false; }
            return true;
        }

        public string Pause()
        {
            if (mode != OperatingMode.Auto || !IsExecuting) return Message("No Auto AI plan is currently running.");
            pauseRequested = true;
            if(universalBoardCommissioning||circuitCommissioning)return Message("Diagnostic pause requested: AI will isolate the bench and return native controls.");
            return Message("Pause requested. Spark will finish the current native action safely, then pause before the next one.");
        }

        public string Resume()
        {
            if (BodyHoldsEngineering(out string hold)) return Message(hold);
            if (!IsExecuting || !pauseRequested) return Message("No paused Auto AI operation exists.");
            if (constructionBoard != null && (boardCommissioningActive
                ? !DigitalNexusCommissioningContext()
                : !constructionBoard.CanRunIsolatedConstruction))
                return Message("Cannot resume: the reviewed board or bench state changed.");
            if (panelBoard != null && !PanelBoardContextValid())
                return Message("Cannot resume: the reviewed board or bench state changed.");
            if (!ContextMatches(out string error, requireIsolation: !registrationControlsRunning && constructionBoard == null && panelBoard == null && !kelvinFixture))
                return Message("Cannot resume: " + error);
            pauseRequested = false;
            SetPhase(ExecutionPhase.Running);
            return Message("Resumed reviewed plan after rechecking safety and active level.");
        }

        public string CancelAutomation()
        {
            if (director && director.IsExtracting)
            {
                director.Cancel();
                return Message("Stopping extraction at the next safe point and returning the original hand.");
            }
            CancelInternal("Player cancelled. Confirmed player-native connections were not removed.", true);
            try{if(deviceOperator&&(deviceOperator.IsBusy||deviceOperator.Proposal!="None"))deviceOperator.Cancel();}
            catch(Exception error){nativeRecoveryFaultV12=true;Debug.LogException(error,this);phase=ExecutionPhase.Failed;lastMessage="Device cancellation failed; inspect native bench and restart game.";NotifyObservers(StateChanged,"Hub.StateChanged");}
            ClearPending();
            if(phase==ExecutionPhase.Failed)return lastMessage;
            return Message("AI wiring cancelled; native tool released. Previously confirmed connections are retained.");
        }

        private bool BodyHoldsEngineering(out string reason)
        {
            reason = null;
            if (!adaptiveBody || !adaptiveBody.SupervisesMotion) return false;
            if (adaptiveBody.EmergencyLatched)
                reason = "Spark's emergency stop is active. Use ‘return to idle’ after both original arms recover.";
            else if (adaptiveBody.WaitingForRecovery)
                reason = adaptiveBody.LastReason;
            return reason != null;
        }

        private string StopBodyMotion(bool emergency)
        {
            if (IsExecuting || director && director.IsBusy || deviceOperator && deviceOperator.IsBusy)
                CancelAutomation();
            if (performer && performer.IsPerforming) performer.CancelPerformance();
            if (!adaptiveBody) return Message("The original body is unavailable.");
            if (emergency)
            {
                adaptiveBody.EmergencyStop();
                return Message("Engineering motion stopped. The original arms will retract when clear. Say ‘return to idle’ to release the stop after recovery.");
            }
            return Message(adaptiveBody.TryReturnToIdle()
                ? adaptiveBody.LastReason
                : "The original arms must reach their resting pose before the emergency stop can be cleared.");
        }

        private void CancelInternal(string why, bool cancelWire)
        {
            cancelRequested = true;
            Exception fault=null;
            try{if(activeRoutine!=null)StopCoroutine(activeRoutine);}
            catch(Exception error){fault=error;Debug.LogException(error,this);}
            activeRoutine=null;
            try{if(cancelWire && director && director.IsBusy)director.Cancel();}
            catch(Exception error){fault=error;Debug.LogException(error,this);}
            try{ReleaseRegistration(isolate:true);}
            catch(Exception error){fault=error;Debug.LogException(error,this);}
            if(fault!=null || nativeRecoveryFaultV12)
            {
                nativeRecoveryFaultV12=true;
                pauseRequested=false;
                phase=ExecutionPhase.Failed;
                currentAction="Native cleanup reported a fault";
                lastMessage="Cancellation incomplete; inspect native bench and Unity log before retrying.";
                NotifyObservers(StateChanged,"Hub.StateChanged");
                return;
            }
            activeCircuit = null;
            activeRoot = null;
            activePlan = null;
            pauseRequested = false;
            currentAction = "None";
            SetPhase(ExecutionPhase.Cancelled);
            if (!string.IsNullOrEmpty(why)) Note(why, false);
        }

        private void FinishCancelled()
        {
            ReleaseRegistration(isolate: true);
            activeRoutine = null;
            activeCircuit = null;
            activeRoot = null;
            activePlan = null;
            currentAction = "None";
            SetPhase(ExecutionPhase.Cancelled);
            Note("Cancelled. Only confirmed native cables remain.", false);
        }

        private void FinishFailure(string problem)
        {
            Exception fault=null;
            try{if(director && director.IsBusy)director.Cancel();}
            catch(Exception error){fault=error;Debug.LogException(error,this);}
            try{ReleaseRegistration(isolate:true);}
            catch(Exception error){fault=error;Debug.LogException(error,this);}
            activeRoutine=null;pauseRequested=false;
            if(fault!=null || nativeRecoveryFaultV12)
            {
                nativeRecoveryFaultV12=true;
                phase=ExecutionPhase.Failed;cancelRequested=true;
                currentAction="Native cleanup reported a fault";
                lastMessage="STOPPED: "+problem+" Cleanup incomplete; inspect native bench and Unity log.";
                NotifyObservers(StateChanged,"Hub.StateChanged");
                return;
            }
            activeCircuit=null;activeRoot=null;activePlan=null;
            currentAction="None";
            SetPhase(ExecutionPhase.Failed);
            Note("STOPPED: " + problem, false);
        }

        private void FinishSuccess(string result)
        {
            ReleaseRegistration(isolate: false);
            activeRoutine = null;
            activeCircuit = null;
            activeRoot = null;
            activePlan = null;
            currentAction = "None";
            SetPhase(ExecutionPhase.Completed);
            Note(result);
        }

        private void ReleaseRegistration(bool isolate)
        {
            Exception cleanupFault=null;
            void ReleaseStage(Action action)
            {
                if(!isolate){action();return;}
                try{action();}
                catch(Exception error){Debug.LogException(error,this);if(cleanupFault==null)cleanupFault=error;}
            }
            ReleaseStage(()=>ReleaseNativeSourceActions(isolate));
            ReleaseStage(()=>ReleaseCircuitCommission(isolate));
            ReleaseStage(()=>ReleaseUniversalBoard(isolate));
            ReleaseStage(()=>ReleaseConstructionSupply(isolate));
            ReleaseStage(()=>ReleaseBoardConstruction(isolate));
            ReleaseStage(()=>ReleasePanelBoard(isolate));
            ReleaseStage(()=>ReleaseKelvin(isolate));
            ReleaseStage(()=>
            {
                if (isolate && replacementEnergized && replacementSupply && replacementSupply.IsOutputActive &&
                    (!deviceOperator || !deviceOperator.IsolateInterruptedReplacement(replacementSupply, activeRoot)))
                    throw new InvalidOperationException("Spark could not confirm isolation of the interrupted replacement supply.");
                replacementEnergized = replacementDesired = false;
                replacementDispatch = null;
                replacementSupply = null;
                replacementSwitch = null;
                replacementLever = null;
                replacementSlot = null;
                replacementStock = null;
                replacementPlacement = null;
                replacementBand = null;
            });
            ReleaseStage(()=>
            {
                if (isolate && activePlan && (activePlan.Replacement != null || activePlan.WorkstationProcedure) &&
                    performer && performer.IsPerforming) performer.CancelPerformance();
            });
            ReleaseStage(()=>
            {
                if (isolate && registrationMachine && registrationControlsRunning)
                    registrationMachine.IsolateInterruptedConstruction();
                registrationMachine = null;
                registrationDispatch = null;
                registrationControlsRunning = false;
            });
            if(cleanupFault!=null){nativeRecoveryFaultV12=true;throw new InvalidOperationException("Native interruption cleanup reported an exception.",cleanupFault);}
        }

        private bool HasNativeAIWireCommand(string q)
        {
            return DirectWire.IsMatch(q) || q == "confirm wire" || q == "spark connect wire" ||
                q == "auto wire practice level" || q == "spark wire this practice level" ||
                q == "spark start approved plan";
        }

        /// <summary>
        /// Called at the beginning of SparkProExecutive.Ask (inside its existing try/finally).
        /// Recognized action commands never fall through to legacy AI mutation routes.
        /// </summary>
        public static bool TryHandleFrom(SparkProExecutive caller, string question, out string response, bool playerRequest = false)
        {
            response = null;
            if (!caller || string.IsNullOrWhiteSpace(question)) return false;
            string q = question.Trim().TrimEnd('?', '.', '!').ToLowerInvariant();
            if (q.StartsWith("hey spark ")) q = q.Substring(10).Trim();
            if (q.StartsWith("spark,", StringComparison.Ordinal)) q = "spark " + q.Substring(6).TrimStart();
            var hub = caller.GetComponent<SparkEngineeringControlHub>();
            if (!hub) return false; // Existing game behavior remains available until bound.

            switch (q)
            {
                case "draw current level": case "spark draw current level": case "spark draw this level":
                case "wire current level": case "spark wire current level": case "spark auto draw":
                    response = hub.DrawCurrentLevel(); return true;
                case "spark continue drawing":
                    response = hub.IsPaused ? hub.Resume() : hub.DrawCurrentLevel(); return true;
                case "spark pause drawing":
                    response = hub.Pause(); return true;
                case "spark resume drawing":
                    response = hub.Resume(); return true;
                case "spark stop drawing":
                    response = hub.CancelAutomation(); return true;
                case "spark drawing status":
                    response = hub.ConstructionStatus(); return true;
                case "spark explain current construction": case "spark inspect current level":
                case "inspect the board": case "spark inspect the board":
                    response = hub.ExplainConstruction(); return true;
                case "spark preview construction":
                    response = hub.Preview(requireCurrentRevision: true); return true;
                case "spark explain next action":
                    response = hub.Message(hub.ConstructionStatus() + "\nPending reviewed suggestion: " + hub.PendingStep);
                    return true;
                case "spark explain construction failure":
                    response = hub.Message(hub.ConstructionStatus() + "\nLast native tool result: " +
                        (hub.director ? hub.director.LastStatus : "Unavailable"));
                    return true;
                case "spark manual mode": case "manual mode":
                    response = hub.SelectMode(OperatingMode.Manual); return true;
                case "spark assisted mode": case "assisted mode":
                    response = hub.SelectMode(OperatingMode.Assisted); return true;
                case "spark auto mode": case "auto ai mode":
                    response = hub.SelectMode(OperatingMode.Auto); return true;
                case "spark engineering status": case "engineering status":
                case "auto wiring status":
                    response = hub.Status(); return true;
                case "spark preview practice plan": case "preview wiring plan":
                case "preview approved wiring plan":
                    response = hub.Preview(); return true;
                case "spark suggest next wire": case "spark suggest next step":
                case "spark suggest the next wire": case "spark inspect the next connection":
                    response = hub.SuggestNext(requireRevision: playerRequest); return true;
                case "spark show me where the source terminal is":
                    response = hub.ShowSuggestedSource(); return true;
                case "spark explain why this connection failed":
                    response = hub.Message(hub.director ? hub.director.LastStatus : "The native wire director is unavailable.");
                    return true;
                case "spark approve suggested wire": case "spark perform approved step": case "spark connect the approved wire":
                    response = hub.ApproveSuggested(); return true;
                case "spark start approved plan": case "auto wire practice level":
                case "spark wire this practice level":
                    response = hub.StartAuto(requireRevision: playerRequest); return true;
                case "spark pause automation": case "pause auto wiring":
                    response = hub.Pause(); return true;
                case "spark resume automation": case "resume auto wiring":
                    response = hub.Resume(); return true;
                case "spark cancel automation": case "cancel auto wiring":
                    response = hub.CancelAutomation(); return true;
                case "spark stop": case "emergency stop": case "spark emergency stop":
                case "stop" when hub.IsExecuting || hub.director && hub.director.IsBusy ||
                    hub.performer && hub.performer.IsPerforming || hub.deviceOperator && hub.deviceOperator.IsBusy ||
                    hub.adaptiveBody && hub.adaptiveBody.ArmsInMotion:
                    response = hub.StopBodyMotion(emergency: true); return true;
                case "return to idle": case "spark return to idle":
                    response = hub.StopBodyMotion(emergency: false); return true;
                case "cancel wire": case "stop wiring":
                    response = hub.CancelAutomation(); return true;
                case "spark reload engineering plans":
                    response = hub.Message(hub.Reload()); return true;
                case "spark engineering narration on":
                    hub.SetSpokenNarration(true);
                    response = hub.Message("Action speech enabled when a voice controller is assigned; status text always remains visible.");
                    return true;
                case "spark engineering narration off":
                    hub.SetSpokenNarration(false); response = hub.Message("Action speech disabled; visual explanations remain enabled.");
                    return true;
                case "confirm wire": case "spark connect wire": case "connect this wire": case "spark connect this wire":
                    response = hub.Message("Direct AI wiring is controlled by mode. In Assisted mode, use 'spark suggest next wire' then 'spark approve suggested wire'. In Auto mode, execute an approved plan.");
                    return true;
                case "install this component": case "spark install this component":
                    response = hub.Message("Spark installs components through reviewed construction actions with a bound stock item and slot. Use ‘draw current level’ to run the reviewed procedure in Auto mode.");
                    return true;
            }
            if (hub.HasNativeAIWireCommand(q))
            {
                response = hub.Message("Unreviewed direct AI wiring is blocked by the v14 mode controller. Use Assisted approval or an approved Auto practice plan.");
                return true;
            }
            // Original flight, teaching, recording and player-independent commands still work.
            return false;
        }
    }
}
