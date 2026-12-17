using System;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace ProjectSpark.SparkV5.Pro
{
    internal enum NexusStage
    {
        Idle, Resolving, Validating, AwaitingApproval, Revalidating,
        Submitted, Accepted, Running, Verifying, Succeeded, Failed, Cancelled, TimedOut, Answered, Unknown
    }

    internal sealed class SparkNexusWorkflow
    {
        private readonly SparkProExecutive executive;
        private readonly SparkNexusContext context;
        private readonly SparkEngineeringControlHub hub;
        private readonly SparkEngineeringDeviceOperator devices;
        private readonly SparkNativeWireDirector nativeWire;
        private readonly SparkAINativeSignalWirePort signalWire;
        private NexusCommand command;
        private string phrase;
        private string parameter;
        private NexusSnapshot initial;
        private SparkNativeWiringPlan plan;
        private string reviewedRevision;
        private string consentEvidence;
        private int consentModeRevision;
        private int operationRevision;
        private NexusEvidence? reviewedEvidence;
        private int reviewedOperationRevision;
        private float deadline;
        private ulong reviewedWire;
        private bool stoppingExtraction;

        public Guid RequestId { get; private set; }
        public NexusStage Stage { get; private set; }
        public float StageChangedAt { get; private set; }
        public string Detail { get; private set; } = "";
        public string LastCommandId { get; private set; }
        public bool Busy => Stage != NexusStage.Idle && (int)Stage < (int)NexusStage.Succeeded;
        internal bool NativeExtractionActive => nativeWire && nativeWire.IsExtracting;
        public event Action Changed;

        public SparkNexusWorkflow(SparkProExecutive executive, SparkNexusContext context)
        {
            this.executive = executive; this.context = context;
            hub = executive.GetComponent<SparkEngineeringControlHub>();
            devices = executive.GetComponent<SparkEngineeringDeviceOperator>();
            nativeWire = executive.GetComponent<SparkNativeWireDirector>();
            signalWire = executive.GetComponent<SparkAINativeSignalWirePort>();
        }

        // Recovery is presentation-only: never reset a running native owner or consent.
        internal bool HasTerminalResult => (int)Stage >= (int)NexusStage.Succeeded;
        internal void ClearTerminalResult()
        {
            if (!HasTerminalResult) return;
            command = null; phrase = null; parameter = null; initial = null;
            plan = null; reviewedRevision = null; consentEvidence = null; reviewedEvidence = null;
            LastCommandId = null; RequestId = Guid.Empty; stoppingExtraction = false;
            reviewedWire = 0; deadline = 0f; operationRevision = reviewedOperationRevision = consentModeRevision = 0;
            Set(NexusStage.Idle, "");
        }

        internal void DispatchException(Exception ex)
        {
            Debug.LogException(ex, executive);
            // Do not claim that a native operation has stopped. Its owner remains authoritative.
            Set(NexusStage.Unknown, "Request interrupted by an exception. Check native status, then choose Ask or Cancel. Details are in the Unity Console.");
        }

        private void Set(NexusStage stage, string detail)
        {
            Stage = stage; StageChangedAt = Time.unscaledTime; Detail = detail ?? "";
            if (stage is NexusStage.Failed or NexusStage.TimedOut or NexusStage.Unknown)
                Debug.LogWarning("[Spark Command Recovery] " + stage + ": " + (LastCommandId ?? "Ask") + " | " + Detail, executive);
            try { Changed?.Invoke(); }
            catch (Exception ex) { Debug.LogException(ex, executive); }
        }

        private NexusEvidence? ResolveEvidence(NexusCommand entry) => entry?.Evidence != NexusEvidence.Continue
            ? entry?.Evidence
            : hub && hub.IsExecuting && hub.IsPaused ? NexusEvidence.Resume : NexusEvidence.Plan;

        public string Blocker(NexusCommand entry, NexusSnapshot snapshot)
        {
            if (!Available(entry.Capability)) return "Native handler unavailable in this session.";
            var evidence = ResolveEvidence(entry);
            if (entry.Capability == NexusCapability.Ability)
            {
                var director = SparkSuperAbilityDirector.Ensure(executive);
                return director.OmegaBlocker(entry.Phrase.Substring("spark ability ".Length),
                    entry.ExecutionMode == NexusMode.Auto);
            }
            if (executive.ExamMode && entry.Category != "Session") return "Independent examination is active.";
            if (entry.Mode != NexusMode.Retain && !hub) return "Engineering mode owner unavailable.";
            if (entry.Id.StartsWith("work.") && snapshot?.Level == null) return "Load a campaign level.";
            if (entry.Id is "flight.selected" or "work.selected" && !(executive.ActiveSelectionController && executive.ActiveSelectionController.SelectedObject))
                return "Select an object on the workbench.";
            if (entry.Parameter == NexusParameter.Device && (snapshot == null || !snapshot.Targets.Any(target => target.Component is SparkEngineeringDevicePort)))
                return "This level has no controllable device port. Try Inspect or choose a level with device controls.";
            if (entry.Parameter == NexusParameter.Terminal && (snapshot == null || !snapshot.Targets.Any(target => target.Component is ProjectSpark.Gameplay.SparkTerminal)))
                return "This workbench has no available terminals. Load a wiring level and select a terminal.";
            if (entry.Evidence == NexusEvidence.Wire && (!hub || hub.PendingStep == "None")) return "Which wire should Spark connect? Choose Suggest next wire to review the endpoints.";
            if (entry.Evidence == NexusEvidence.Device && (!devices || devices.Proposal == "None")) return "Propose a device action first.";
            if (entry.Evidence == NexusEvidence.Continue && hub && hub.IsExecuting && !hub.IsPaused)
                return "Native construction is already running.";
            if (evidence is NexusEvidence.Plan or NexusEvidence.Suggestion && snapshot?.Layout == null)
                return "Load a bound layout.";
            if (evidence == NexusEvidence.Resume && (!hub || !hub.IsPaused))
                return "No paused construction.";
            if (entry.Evidence == NexusEvidence.Pause && (!hub || !hub.IsExecuting))
                return "No construction in progress.";
            return "";
        }

        private bool Available(NexusCapability capability) => capability switch
        {
            NexusCapability.Ability => executive && executive.isActiveAndEnabled,
            NexusCapability.Engineering => hub && hub.isActiveAndEnabled,
            NexusCapability.Devices => devices && devices.isActiveAndEnabled,
            NexusCapability.NativeRecorder => executive.TryGetComponent<SparkNativeWireAutoEngineer>(out var recorder) && recorder.isActiveAndEnabled,
            NexusCapability.NativeWire => executive.TryGetComponent<SparkNativeWireDirector>(out var wire) && wire.isActiveAndEnabled,
            NexusCapability.Lab => executive.TryGetComponent<SparkLabAutonomyAgent>(out var agent) && agent.isActiveAndEnabled,
            NexusCapability.Demo => executive.TryGetComponent<SparkLabDemonstrationDirector>(out var demo) && demo.isActiveAndEnabled,
            NexusCapability.Mission => executive.TryGetComponent<SparkEngineeringMissionAdvisor>(out var mission) && mission.isActiveAndEnabled,
            NexusCapability.Flight => executive.TryGetComponent<SparkV5FlightController>(out var flight) && flight.isActiveAndEnabled,
            NexusCapability.Arms => executive.TryGetComponent<SparkTelescopicArms>(out var arms) && arms.isActiveAndEnabled,
            NexusCapability.Teaching => executive.Hologram,
            _ => executive && executive.isActiveAndEnabled
        };

        public void Start(NexusCommand entry, string value)
        {
            if (Busy) return;
            try { StartCore(entry, value); }
            catch (Exception ex) { DispatchException(ex); }
        }

        private void StartCore(NexusCommand entry, string value)
        {
            ClearTerminalResult();
            context.Tick();
            command = entry; parameter = value?.Trim() ?? ""; initial = context.Snapshot;
            reviewedEvidence = ResolveEvidence(entry);
            reviewedOperationRevision = hub ? hub.WiringOperationRevision : 0;
            consentModeRevision = hub ? hub.ModeAcknowledgement : 0;
            plan = null; reviewedRevision = null; consentEvidence = null; RequestId = Guid.NewGuid();
            reviewedWire = entry?.Id == "wire.undo" && signalWire ? signalWire.LastAIConnectionId : 0;
            stoppingExtraction = false;
            LastCommandId = entry?.Id;
            Set(NexusStage.Resolving, entry?.Title ?? "Ask Spark");
            if (!Validate(out string reason)) { Set(NexusStage.Failed, reason); return; }
            Set(NexusStage.Validating, entry?.Title ?? "Checking your request");
            if (entry?.RequiresPlayerConfirmation == true)
            {
                consentEvidence = entry.Evidence == NexusEvidence.Device ? devices.Proposal
                    : entry.Evidence == NexusEvidence.Wire ? hub.PendingStep
                    : plan ? plan.name + " · " + reviewedRevision : null;
                Set(NexusStage.AwaitingApproval, entry.Title + (string.IsNullOrEmpty(consentEvidence) ? "" : "\n" + consentEvidence));
                return;
            }
            Prepare();
        }

        public void Confirm()
        {
            if (Stage != NexusStage.AwaitingApproval) return;
            try { Prepare(); }
            catch (Exception ex) { DispatchException(ex); }
        }

        private bool Validate(out string reason)
        {
            var current = context.Snapshot;
            reason = command == null ? "" : Blocker(command, current);
            if (reason.Length > 0) return false;
            if (current == null || initial == null || current.Epoch != initial.Epoch || current.Layout != initial.Layout)
            { reason = "Level changed. Select a command for the current workbench."; return false; }
            if (command?.Id == "wire.undo" && (current.Topology != initial.Topology ||
                (signalWire && signalWire.LastAIConnectionId != reviewedWire)))
            { reason = "The installed wire or circuit changed. Review the removal again."; return false; }
            if (command?.RequiresPlayerConfirmation == true && hub && hub.ModeAcknowledgement != consentModeRevision)
            { reason = "Player control changed. Review the request again."; return false; }
            if (command?.Evidence == NexusEvidence.Continue && (reviewedEvidence != ResolveEvidence(command) ||
                (reviewedEvidence == NexusEvidence.Resume && hub.WiringOperationRevision != reviewedOperationRevision)))
            { reason = "Native construction changed. Review the current drawing command again."; return false; }

            if (command == null || command.Parameter == NexusParameter.Text)
            {
                if (parameter.Length == 0 || parameter.Length > 900 || parameter.Any(char.IsControl))
                { reason = "Enter a single line of up to 900 characters."; return false; }
            }
            else if (command.Parameter == NexusParameter.Level)
            {
                if (!int.TryParse(parameter, NumberStyles.None, CultureInfo.InvariantCulture, out int number) || number < 1)
                { reason = "Enter a positive level number."; return false; }
                if (command.Id == "teach.draw" && (!current.Level || current.Level.LevelNumber != number))
                { reason = "Load that level before opening its diagram."; return false; }
            }
            else if (command.Parameter == NexusParameter.Metres &&
                (!float.TryParse(parameter, NumberStyles.Float, CultureInfo.InvariantCulture, out float distance) ||
                 float.IsInfinity(distance) || float.IsNaN(distance) || distance <= 0))
            { reason = "Enter a positive distance in metres."; return false; }
            else if (command.Parameter is NexusParameter.Device or NexusParameter.Terminal)
            {
                var match = current.Targets.Where(target => target.NativeId == parameter && target.Component &&
                    target.Component.gameObject.activeInHierarchy && (command.Parameter == NexusParameter.Device
                        ? target.Component is SparkEngineeringDevicePort
                        : target.Component is ProjectSpark.Gameplay.SparkTerminal)).ToArray();
                if (match.Length != 1 || !initial.Targets.Any(target => target.Component == match[0].Component && target.NativeId == parameter))
                { reason = "The exact native target is absent, ambiguous, or replaced."; return false; }
            }

            if (command?.Capability == NexusCapability.Ability &&
                (command.Id is "omega.motion_right" or "omega.motion_left" or "omega.motion_auto" or "omega.motion_dual" or
                    "omega.fusion_atlas" or "omega.fusion_auto_reach") && current.Selected != initial.Selected)
            { reason = "Selection changed. Review and confirm the new target."; return false; }

            if (command?.Capability == NexusCapability.Ability &&
                (command.Id is "omega.genesis_graph" or "omega.genesis_audit" or "omega.observe_capture" or "omega.observe_compare" or "omega.observe_watch" or "omega.predict_resistor" or "omega.patrol" or "omega.deconstruct" or "omega.telekinesis_preview" or "omega.manifest_tool" or "omega.electrical" or "omega.queue_scan" or "omega.queue_swarm" or "omega.queue_investigate" or "omega.queue_run" or "omega.investigate" or "omega.repeat" or "omega.combo" or "omega.reach" or "omega.fly" or "omega.scan" or "omega.swarm" or "omega.barrier" or "omega.blueprint" or "omega.echo") &&
                current.Selected != initial.Selected)
            { reason = "Selected target changed. Review the new target."; return false; }

            if (reviewedEvidence is NexusEvidence.Plan or NexusEvidence.Suggestion)
            {
                var candidate = hub.GetNexusConstructionPlan(out reason);
                if (!candidate)
                {
                    reason = $"{reason}\nBuild manually or choose Get a hint for this level.";
                    return false;
                }
                if (plan && (candidate != plan || candidate.ReviewedRevision != reviewedRevision))
                { reason = "Reviewed plan changed. Reopen the command."; return false; }
                plan = candidate; reviewedRevision = plan.ReviewedRevision;
                if (current.Topology != initial.Topology)
                { reason = "Circuit changed before submission. Review the current connections."; return false; }
            }

            if (command?.Evidence == NexusEvidence.Wire && consentEvidence != null &&
                (hub.PendingStep != consentEvidence || current.Topology != initial.Topology))
            { reason = "The proposed wire or circuit changed. Review the new proposal."; return false; }
            if (command?.Evidence == NexusEvidence.Device && consentEvidence != null &&
                (devices.Proposal != consentEvidence || current.Topology != initial.Topology))
            { reason = "The device proposal or circuit changed. Review the new proposal."; return false; }

            phrase = command?.Format(parameter) ?? parameter;
            return true;
        }

        private void Prepare()
        {
            context.Tick();
            if (!Validate(out string reason)) { Set(NexusStage.Failed, reason); return; }
            bool control = reviewedEvidence is NexusEvidence.Pause or NexusEvidence.Resume or NexusEvidence.CancelPlan or NexusEvidence.CancelDevice;
            control |= command?.Id is "mode.manual" or "omega.cancel" or "omega.status" or "omega.report" or "omega.auto_off" or "omega.queue_status" or "omega.queue_clear";
            if (!control && ((hub && hub.IsExecuting) || (devices && devices.IsBusy)))
            { Set(NexusStage.Failed, "Finish or cancel the current native operation."); return; }

            Submit();
        }

        public void Tick()
        {
            if (Stage != NexusStage.Running) return;
            try { TickCore(); }
            catch (Exception ex) { DispatchException(ex); }
        }

        private void TickCore()
        {
            if (context.Snapshot?.Epoch != initial.Epoch)
            { Set(NexusStage.Unknown, "Level changed after submission. Check native state."); return; }
            if (command?.Id == "wire.undo" || stoppingExtraction)
            {
                if (NativeExtractionActive) { TimeoutIfRequired(); return; }
                var arms = executive.GetComponent<SparkTelescopicArms>();
                var level = executive.ActiveLevelManager;
                if (!arms || !arms.AreOriginalArmsResting || !level || !level.CircuitSystem)
                { Set(NexusStage.Failed, nativeWire.LastStatus); return; }
                if (stoppingExtraction) Set(NexusStage.Cancelled, nativeWire.LastStatus);
                else Set(reviewedWire != 0 && !level.CircuitSystem.HasConnection(reviewedWire)
                    ? NexusStage.Succeeded : NexusStage.Failed, nativeWire.LastStatus);
                return;
            }

            if (command.Evidence == NexusEvidence.Device)
            {
                if (devices.OperationRevision != operationRevision)
                { Set(NexusStage.Unknown, "The native device owner moved to another request."); return; }
                if (devices.IsBusy) { TimeoutIfRequired(); return; }
                Set(NexusStage.Verifying, devices.LastStatus);
                Set(devices.VerifiedOperationRevision == operationRevision ? NexusStage.Succeeded : NexusStage.Unknown, devices.LastStatus);
                return;
            }
            if (hub.WiringOperationRevision != operationRevision)
            { Set(NexusStage.Unknown, "The engineering owner moved to another wiring request."); return; }
            if (command.Evidence == NexusEvidence.Pause)
            {
                if (hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Paused)
                    Set(NexusStage.Succeeded, "Native wiring is paused between connections.");
                else if (!hub.IsExecuting) Set(NexusStage.Unknown, hub.LastMessage);
                else TimeoutIfRequired();
                return;
            }
            if (hub.IsExecuting) { TimeoutIfRequired(); return; }
            Set(NexusStage.Verifying, hub.LastMessage);
            var manager = executive.ActiveLevelManager;
            switch (hub.Phase)
            {
                case SparkEngineeringControlHub.ExecutionPhase.Completed:
                    var evidence = manager && manager.HasCurrentElectricalEvaluation
                        ? $" · {manager.SatisfiedTargetCount}/{manager.ActiveTargetCount} objectives verified by evaluator"
                        : " · Objective evidence unavailable";
                    Set(NexusStage.Succeeded, hub.LastMessage + evidence);
                    break;
                case SparkEngineeringControlHub.ExecutionPhase.Cancelled: Set(NexusStage.Cancelled, hub.LastMessage); break;
                case SparkEngineeringControlHub.ExecutionPhase.Failed: Set(NexusStage.Failed, hub.LastMessage); break;
                default: Set(NexusStage.Unknown, hub.LastMessage); break;
            }
        }

        private void TimeoutIfRequired()
        {
            if (Time.realtimeSinceStartup >= deadline)
                Set(NexusStage.TimedOut, "Native completion is still unconfirmed. Inspect status before sending another action.");
        }

        private void Submit()
        {
            Set(NexusStage.Revalidating, phrase);
            context.Tick();
            if (!Validate(out string reason)) { Set(NexusStage.Failed, reason); return; }
            bool scoped = command != null && command.ExecutionMode != NexusMode.Retain &&
                command.Evidence != NexusEvidence.Mode && reviewedEvidence != NexusEvidence.Resume;
            if (scoped && (!hub || !hub.TryBeginCommandMode(RequiredMode(command.ExecutionMode), out reason)))
            { Set(NexusStage.Failed, reason); return; }

            int previousMode = hub ? hub.ModeAcknowledgement : 0;
            int previousDevice = devices ? devices.OperationRevision : 0;
            int previousWiring = hub ? hub.WiringOperationRevision : 0;
            string reply = null;
            void Receipt(string answer) => reply = answer;
            bool accepted;
            try
            {
                Set(NexusStage.Submitted, phrase);
                executive.AnswerReady += Receipt;
                accepted = executive.TrySubmitNexus(phrase);
            }
            finally
            {
                executive.AnswerReady -= Receipt;
                if (scoped) hub.ReleaseCommandMode();
            }
            if (!accepted) { Set(NexusStage.Failed, "Spark Live could not accept the request."); return; }
            Set(NexusStage.Accepted, reply ?? phrase);
            deadline = Time.realtimeSinceStartup + 180f;
            if (command?.Id == "wire.undo" && NativeExtractionActive)
            {
                Set(NexusStage.Running, reply ?? "The original hand is extracting the connector.");
                return;
            }
            switch (reviewedEvidence)
            {
                case NexusEvidence.Mode:
                    Set(hub.ModeAcknowledgement != previousMode && hub.Mode == RequiredMode(command.Mode)
                        ? NexusStage.Succeeded : NexusStage.Failed, reply);
                    break;
                case NexusEvidence.Plan:
                case NexusEvidence.Wire:
                    operationRevision = hub.WiringOperationRevision;
                    Set(hub.IsExecuting && operationRevision == previousWiring + 1 ? NexusStage.Running : NexusStage.Failed, reply);
                    break;
                case NexusEvidence.Device:
                    operationRevision = devices.OperationRevision;
                    Set(devices.IsBusy && operationRevision == previousDevice + 1 ? NexusStage.Running : NexusStage.Failed, reply);
                    break;
                case NexusEvidence.Suggestion:
                    Set(hub.PendingStep != "None" ? NexusStage.Succeeded : NexusStage.Unknown, reply);
                    break;
                case NexusEvidence.Proposal:
                    Set(devices.Proposal != "None" ? NexusStage.Succeeded : NexusStage.Failed, reply);
                    break;
                case NexusEvidence.Pause:
                    operationRevision = previousWiring;
                    Set(hub.IsPaused && hub.IsExecuting ? NexusStage.Running : NexusStage.Failed, reply);
                    break;
                case NexusEvidence.Resume:
                    operationRevision = previousWiring;
                    Set(hub.IsExecuting && !hub.IsPaused && hub.WiringOperationRevision == previousWiring
                        ? NexusStage.Running : NexusStage.Failed, reply);
                    break;
                case NexusEvidence.CancelPlan:
                    Set(!hub.IsExecuting && hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Cancelled
                        ? NexusStage.Cancelled : NexusStage.Unknown, reply);
                    break;
                case NexusEvidence.CancelDevice:
                    Set(!devices.IsBusy && devices.Proposal == "None" ? NexusStage.Cancelled : NexusStage.Unknown, reply);
                    break;
                default:
                    // The existing transcript carries answers, including asynchronous and teaching responses.
                    bool answered = reply != null && (command == null || command.Evidence == NexusEvidence.Reply);
                    Set(answered ? NexusStage.Answered : NexusStage.Unknown,
                        reply ?? "Submitted to Spark Live. Follow the native transcript for a response.");
                    break;
            }
        }

        public void Cancel()
        {
            try { CancelCore(); }
            catch (Exception ex) { DispatchException(ex); }
        }

        private void CancelCore()
        {
            if (Stage == NexusStage.AwaitingApproval)
            { Set(NexusStage.Cancelled, "Cancelled before command dispatch."); return; }
            if (NativeExtractionActive)
            {
                if (executive.TrySubmitNexus("spark stop drawing"))
                {
                    initial = context.Snapshot;
                    deadline = Time.realtimeSinceStartup + 180f;
                    stoppingExtraction = true;
                    Set(NexusStage.Running, "Stopping at the next safe point. Spark is returning the hand.");
                }
                return;
            }
            if ((hub && hub.IsExecuting) || (devices && devices.IsBusy))
            {
                bool device = devices && devices.IsBusy;
                if (!executive.TrySubmitNexus(device ? "spark cancel device action" : "spark stop drawing"))
                { Set(NexusStage.Unknown, "Spark Live did not accept cancellation."); return; }
                bool stopped = device ? !devices.IsBusy && devices.Proposal == "None"
                    : !hub.IsExecuting && hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Cancelled;
                Set(stopped ? NexusStage.Cancelled : NexusStage.Unknown, "Native owner: " + (device ? devices.LastStatus : hub.LastMessage));
                return;
            }
            // Terminal UI errors are dismissible without issuing a physical command.
            // A live unknown owner is never labelled cancelled here.
            if (HasTerminalResult) ClearTerminalResult();
        }

        public void TogglePause()
        {
            if (!hub || !hub.IsExecuting || !executive.TrySubmitNexus(hub.IsPaused ? "spark resume drawing" : "spark pause drawing")) return;
            if (Stage != NexusStage.Running) return;
            Set(NexusStage.Running, hub.LastMessage);
        }

        private static SparkEngineeringControlHub.OperatingMode RequiredMode(NexusMode mode) =>
            (SparkEngineeringControlHub.OperatingMode)((int)mode - 1);
    }
}
