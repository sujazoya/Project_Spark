using System;
using System.Collections.Generic;
using System.Linq;

namespace ProjectSpark.SparkV5.Pro
{
    internal enum NexusCapability { Ask, Engineering, NativeRecorder, NativeWire, Lab, Demo, Mission, Flight, Arms, Devices, Teaching, Ability }
    internal enum NexusParameter { None, Text, Level, Terminal, Device, Metres }
    internal enum NexusEvidence { Reply, Mode, Plan, Wire, Suggestion, Device, Proposal, Pause, Resume, CancelPlan, CancelDevice, Observe, Continue }
    internal enum NexusMode { Retain, Manual, Assisted, Auto }
    internal enum NexusApproval { None, Confirm, NativeProposal }

    internal sealed class NexusCommand
    {
        public string Id { get; }
        public string Category { get; }
        public string Title { get; }
        public string Phrase { get; }
        public NexusCapability Capability { get; }
        public NexusParameter Parameter { get; }
        public NexusEvidence Evidence { get; }
        public NexusMode Mode { get; }
        public NexusMode ExecutionMode => Id switch
        {
            "omega.forge_plan" or "omega.forge_auto" or
            "omega.generator_native_plan" or "omega.generator_native_approve" or
            "omega.prime_native_plan" or "omega.prime_native_approve" or
            "omega.absolute_native_plan" or "omega.absolute_native_approve" or
            "omega.supervisor_run_inspect" or "omega.supervisor_run_construct" => NexusMode.Auto,
            "omega.forge_suggest" or "omega.forge_approve" => NexusMode.Assisted,
            _ => Mode
        };
        public NexusApproval Approval { get; }
        public bool RequiresPlayerConfirmation => Approval != NexusApproval.None || Id is
            "omega.forge_approve" or "omega.forge_auto" or "omega.generator_native_approve" or
            "omega.prime_native_approve" or "omega.absolute_native_approve" or
            "omega.field_native_approve" or "omega.sentinel_physical_approve" or "omega.warp_execute";
        public IReadOnlyList<string> Aliases { get; }
        public IReadOnlyList<string> Related { get; }
        public bool DeveloperOnly => Id is "wire.reload" or "wire.record.reload" ||
            Id.StartsWith("omega.", StringComparison.Ordinal) && Id.EndsWith("_test", StringComparison.Ordinal);

        public NexusCommand(string id, string category, string title, string phrase, NexusCapability capability,
            NexusParameter parameter = NexusParameter.None, NexusEvidence evidence = NexusEvidence.Reply,
            NexusMode mode = NexusMode.Retain, NexusApproval approval = NexusApproval.None,
            string aliases = "", string related = "")
        {
            Id = id; Category = category; Title = title; Phrase = phrase; Capability = capability;
            Parameter = parameter; Evidence = evidence; Mode = mode; Approval = approval;
            Aliases = Array.AsReadOnly(aliases.Split('|', StringSplitOptions.RemoveEmptyEntries));
            Related = Array.AsReadOnly(related.Split('|', StringSplitOptions.RemoveEmptyEntries));
        }

        public string Format(string value) => Phrase.Replace("{value}", value ?? "");
    }

    // Explicit adapters for existing handlers. Ask remains the only parser and action dispatcher.
    internal sealed class SparkNexusCatalog
    {
        private readonly Dictionary<string, NexusCommand[]> providers = new();
        public event Action Changed;
        public IEnumerable<NexusCommand> Commands => providers.Values.SelectMany(group => group);
        public IEnumerable<NexusCommand> PlayerCommands => Commands.Where(command => !command.DeveloperOnly);

        private static readonly Lazy<HashSet<string>> MaintenancePhrases = new(() =>
            new HashSet<string>(Native().Where(command => command.DeveloperOnly)
                .SelectMany(command => command.Aliases.Prepend(command.Phrase)).Select(RemoveCommandPrefix),
                StringComparer.OrdinalIgnoreCase));

        internal static bool IsMaintenanceRequest(string phrase) =>
            MaintenancePhrases.Value.Contains(RemoveCommandPrefix(phrase));

        private static readonly Lazy<NexusCommand[]> PlayerReviews = new(() => Native().Where(command =>
            !command.DeveloperOnly && (command.ExecutionMode != NexusMode.Retain || command.RequiresPlayerConfirmation)).ToArray());

        internal static bool TryResolvePlayerReview(string phrase, out NexusCommand request, out string parameter)
        {
            foreach (string prefix in PlayerRequestPrefixes)
            {
                if (!phrase.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                phrase = phrase.Substring(prefix.Length).Trim();
                break;
            }
            const string please = " please";
            if (phrase.EndsWith(please, StringComparison.OrdinalIgnoreCase))
                phrase = phrase.Substring(0, phrase.Length - please.Length).TrimEnd();
            foreach (var command in PlayerReviews.Value)
            {
                foreach (string syntax in command.Aliases.Prepend(command.Phrase))
                {
                    int argument = syntax.IndexOf("{value}", StringComparison.Ordinal);
                    if (argument < 0)
                    {
                        if (!string.Equals(syntax, phrase, StringComparison.OrdinalIgnoreCase)) continue;
                        parameter = "";
                    }
                    else
                    {
                        string start = syntax.Substring(0, argument);
                        string end = syntax.Substring(argument + 7);
                        if (phrase.Length <= start.Length + end.Length ||
                            !phrase.StartsWith(start, StringComparison.OrdinalIgnoreCase) ||
                            !phrase.EndsWith(end, StringComparison.OrdinalIgnoreCase)) continue;
                        parameter = phrase.Substring(start.Length, phrase.Length - start.Length - end.Length).Trim();
                    }
                    request = command;
                    return true;
                }
            }
            request = null;
            parameter = "";
            return false;
        }

        private static readonly string[] PlayerRequestPrefixes =
            { "could you please ", "can you please ", "would you please ", "could you ", "can you ", "would you ", "please " };

        private static string RemoveCommandPrefix(string phrase)
        {
            foreach (string prefix in new[] { "spark ability ", "spark ", "ability ", "omega " })
                if (phrase.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return phrase.Substring(prefix.Length);
            return phrase;
        }

        public void Register(string provider, IEnumerable<NexusCommand> commands)
        {
            var incoming = commands.ToArray();
            var all = providers.Where(entry => entry.Key != provider).SelectMany(entry => entry.Value).Concat(incoming).ToArray();
            var phrases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var command in all)
            {
                if (!ids.Add(command.Id)) throw new InvalidOperationException("Duplicate NEXUS command ID: " + command.Id);
                foreach (var phrase in command.Aliases.Prepend(command.Phrase))
                    if (!phrases.Add(phrase)) throw new InvalidOperationException("Duplicate NEXUS phrase: " + phrase);
            }
            providers[provider] = incoming;
            Changed?.Invoke();
        }

        public void Unregister(string provider)
        {
            if (providers.Remove(provider)) Changed?.Invoke();
        }

        public static IEnumerable<NexusCommand> Native()
        {
            const string circuit = "Construction", live = "Workbench", robot = "Robot", teach = "Teaching", session = "Session";
            const NexusCapability engineering = NexusCapability.Engineering, ask = NexusCapability.Ask;
            yield return new("mode.manual", circuit, "Manual mode", "spark manual mode", engineering, evidence: NexusEvidence.Mode, mode: NexusMode.Manual, aliases: "manual mode|give me manual control|let me do it");
            yield return new("mode.assisted", circuit, "Assisted mode", "spark assisted mode", engineering, evidence: NexusEvidence.Mode, mode: NexusMode.Assisted, aliases: "assisted mode", related: "wire.suggest");
            yield return new("mode.auto", circuit, "Auto mode", "spark auto mode", engineering, evidence: NexusEvidence.Mode, mode: NexusMode.Auto, approval: NexusApproval.Confirm, aliases: "auto ai mode", related: "wire.preview|wire.draw");
            yield return new("wire.draw", circuit, "Build reviewed plan", "draw current level", engineering, evidence: NexusEvidence.Plan, mode: NexusMode.Auto, approval: NexusApproval.Confirm, aliases: "spark draw current level|spark draw this level|wire current level|spark wire current level|spark auto draw|hey spark draw current level|build this circuit|build the current circuit|build this level", related: "wire.status|wire.pause|wire.cancel");
            yield return new("wire.continue", circuit, "Continue drawing", "spark continue drawing", engineering, evidence: NexusEvidence.Continue, mode: NexusMode.Auto, approval: NexusApproval.Confirm);
            yield return new("wire.pause", circuit, "Pause drawing", "spark pause drawing", engineering, evidence: NexusEvidence.Pause, aliases: "spark pause automation|pause auto wiring");
            yield return new("wire.resume", circuit, "Resume drawing", "spark resume drawing", engineering, evidence: NexusEvidence.Resume, aliases: "spark resume automation|resume auto wiring");
            yield return new("wire.cancel", circuit, "Stop drawing", "spark stop drawing", engineering, evidence: NexusEvidence.CancelPlan, aliases: "spark cancel automation|cancel auto wiring|spark stop|cancel wire|stop wiring");
            yield return new("wire.status", circuit, "Drawing status", "spark drawing status", engineering);
            yield return new("wire.explain", circuit, "Construction evidence", "spark explain current construction", engineering, aliases: "spark inspect current level");
            yield return new("wire.explain.next", circuit, "Explain the next action", "spark explain next action", engineering);
            yield return new("wire.explain.failure", circuit, "Explain construction failure", "spark explain construction failure", engineering);
            yield return new("wire.preview.construction", circuit, "Preview current construction", "spark preview construction", engineering);
            yield return new("wire.engineering", circuit, "Engineering status", "spark engineering status", engineering, aliases: "engineering status|auto wiring status");
            yield return new("wire.preview", circuit, "Preview reviewed plan", "spark preview practice plan", engineering, aliases: "preview wiring plan|preview approved wiring plan", related: "wire.suggest|wire.draw");
            yield return new("wire.suggest", circuit, "Suggest next wire", "spark suggest next wire", engineering, evidence: NexusEvidence.Suggestion, mode: NexusMode.Assisted, aliases: "spark suggest next step|spark suggest the next wire|spark inspect the next connection|suggest the next wire", related: "wire.source|wire.approve|wire.failure");
            yield return new("wire.source", circuit, "Locate source terminal", "spark show me where the source terminal is", engineering);
            yield return new("wire.failure", circuit, "Explain connection failure", "spark explain why this connection failed", engineering);
            yield return new("wire.approve", circuit, "Connect one proposed wire", "spark approve suggested wire", engineering, evidence: NexusEvidence.Wire, mode: NexusMode.Assisted, approval: NexusApproval.NativeProposal, aliases: "spark perform approved step|spark connect the approved wire|connect this wire|spark connect this wire", related: "work.objectives|wire.suggest");
            yield return new("wire.approved", circuit, "Start approved practice plan", "spark start approved plan", engineering, evidence: NexusEvidence.Plan, mode: NexusMode.Auto, approval: NexusApproval.Confirm, aliases: "auto wire practice level|spark wire this practice level", related: "wire.status");
            yield return new("wire.reload", circuit, "Reload engineering plans", "spark reload engineering plans", engineering);
            yield return new("wire.narrate.on", circuit, "Enable engineering narration", "spark engineering narration on", engineering);
            yield return new("wire.narrate.off", circuit, "Disable engineering narration", "spark engineering narration off", engineering);
            yield return new("wire.record", circuit, "Record native wiring", "start wiring recording", NexusCapability.NativeRecorder, aliases: "record my wiring");
            yield return new("wire.record.stop", circuit, "Save wiring recording", "stop wiring recording", NexusCapability.NativeRecorder, aliases: "finish wiring recording");
            yield return new("wire.record.status", circuit, "Wiring recorder status", "spark wiring status", NexusCapability.NativeRecorder);
            yield return new("wire.record.reload", circuit, "Reload recorded plans", "reload wiring plans", NexusCapability.NativeRecorder);
            yield return new("wire.native.status", circuit, "Native wire status", "native wire status", NexusCapability.NativeWire, aliases: "real wire status");
            yield return new("wire.undo", circuit, "Undo last AI wire", "undo last AI wire", NexusCapability.NativeWire, evidence: NexusEvidence.Observe, approval: NexusApproval.Confirm, aliases: "undo last spark wire");
            yield return new("lab.help", circuit, "Laboratory actions", "agent help", NexusCapability.Lab, aliases: "laboratory actions|what can you do in the laboratory");
            yield return new("lab.status", circuit, "Laboratory agent status", "agent status", NexusCapability.Lab, aliases: "auto solve status");
            yield return new("lab.preview", circuit, "Preview assisted solution", "preview level solution", NexusCapability.Lab, aliases: "preview assisted plan|show level wiring plan");
            yield return new("lab.guide", teach, "Demonstrate next objective", "show next objective in 3d", NexusCapability.Lab, aliases: "demonstrate next objective automatically|guide me to next objective");
            yield return new("work.objectives", live, "Pending objectives", "which objective is pending", ask, related: "work.evidence|wire.preview");
            yield return new("work.evidence", live, "Objective evidence", "show objective evidence", ask, related: "work.diagnose");
            yield return new("work.diagnose", live, "Diagnose this level", "diagnose level", ask, aliases: "explain pending objectives|audit bindings");
            yield return new("work.progress", live, "Level progress", "show level progress", ask);
            yield return new("work.hint", live, "Get a workbench hint", "give me a hint", ask);
            yield return new("work.connections", live, "Circuit connections", "show circuit connections", ask, aliases: "which terminals are connected");
            yield return new("work.selected", live, "Point to selected component", "point at selected component", ask, aliases: "point at this|show me this component");
            yield return new("work.positive", live, "Find positive terminal", "show me the positive terminal", ask);
            yield return new("work.negative", live, "Find negative terminal", "show me the negative terminal", ask);
            yield return new("work.clear", live, "Clear highlight", "clear highlight", ask);
            yield return new("work.inventory", live, "Inventory", "show my inventory", ask, aliases: "what is in my inventory|inventory");
            yield return new("work.tool", live, "Active tool", "which tool is active", ask, aliases: "what tool am i using");
            yield return new("work.power", live, "Power supply settings", "power supply settings", ask, aliases: "what is this power supply set to");
            yield return new("work.voltage", live, "Ask for voltage", "what is the voltage", ask);
            yield return new("work.current", live, "Ask for current", "what is the current", ask);
            yield return new("work.resistance", live, "Ask for resistance", "what is the resistance", ask);
            yield return new("work.watts", live, "Ask for power", "what is the power", ask);
            yield return new("mission.status", live, "Inspect mission", "spark inspect mission", NexusCapability.Mission, aliases: "spark mission status");
            yield return new("mission.export", live, "Export mission report", "spark export mission report", NexusCapability.Mission);
            yield return new("device.list", robot, "Inspect devices", "spark inspect devices", NexusCapability.Devices);
            yield return new("device.status", robot, "Device status", "spark device status", NexusCapability.Devices);
            yield return new("device.on", robot, "Propose device ON", "spark propose device {value} on", NexusCapability.Devices, NexusParameter.Device, NexusEvidence.Proposal, NexusMode.Assisted, related: "device.approve|device.cancel");
            yield return new("device.off", robot, "Propose device OFF", "spark propose device {value} off", NexusCapability.Devices, NexusParameter.Device, NexusEvidence.Proposal, NexusMode.Assisted, related: "device.approve|device.cancel");
            yield return new("device.approve", robot, "Approve proposed device action", "spark approve device action", NexusCapability.Devices, evidence: NexusEvidence.Device, mode: NexusMode.Assisted, approval: NexusApproval.NativeProposal, related: "device.status");
            yield return new("device.cancel", robot, "Cancel device action", "spark cancel device action", NexusCapability.Devices, evidence: NexusEvidence.CancelDevice);
            yield return new("flight.up", robot, "Take off", "spark take off", NexusCapability.Flight, aliases: "take off|spark fly", evidence: NexusEvidence.Observe);
            yield return new("flight.down", robot, "Land", "spark land", NexusCapability.Flight, aliases: "land spark", evidence: NexusEvidence.Observe);
            yield return new("flight.hover", robot, "Hover", "spark hover", NexusCapability.Flight, evidence: NexusEvidence.Observe);
            yield return new("flight.selected", robot, "Fly to selection", "spark fly to selected", NexusCapability.Flight, aliases: "fly to selected", evidence: NexusEvidence.Observe);
            yield return new("flight.status", robot, "Flight status", "spark flight status", NexusCapability.Flight, aliases: "flight status");
            yield return new("arm.status", robot, "Arm status", "spark arm status", NexusCapability.Arms, aliases: "spark arms status");
            yield return new("arm.retract", robot, "Retract arms", "spark retract arms", NexusCapability.Arms, aliases: "spark retract arm", evidence: NexusEvidence.Observe);
            yield return new("arm.right", robot, "Reach with right arm", "spark extend right arm to {value}", NexusCapability.Arms, NexusParameter.Terminal, NexusEvidence.Observe, aliases: "spark reach terminal {value}");
            yield return new("arm.left", robot, "Reach with left arm", "spark extend left arm to {value}", NexusCapability.Arms, NexusParameter.Terminal, NexusEvidence.Observe);
            yield return new("arm.range", robot, "Set maximum arm reach", "spark set arm reach {value}", NexusCapability.Arms, NexusParameter.Metres, NexusEvidence.Observe);
            yield return new("teach.whiteboard", teach, "Open level whiteboard", "show current level on whiteboard", ask, related: "teach.wiring|teach.objectives");
            yield return new("teach.wiring", teach, "Show live circuit", "show live circuit on whiteboard", ask);
            yield return new("teach.objectives", teach, "Draw objective map", "draw objective map in 2d", ask);
            yield return new("teach.workbench", teach, "Highlight current workbench", "show current level in 3d", ask);
            yield return new("teach.draw", teach, "Draw the loaded level number", "draw level {value}", ask, NexusParameter.Level);
            yield return new("teach.models", teach, "List teaching models", "teaching models", NexusCapability.Teaching, related: "teach.model");
            yield return new("teach.model", teach, "Open teaching model", "show teaching model {value}", NexusCapability.Teaching, NexusParameter.Text, aliases: "show {value} in 3d");
            yield return new("teach.model.close", teach, "Close teaching model", "close teaching model", NexusCapability.Teaching);
            yield return new("teach.lesson", teach, "Start a lesson", "teach me {value}", ask, NexusParameter.Text);
            yield return new("teach.definition", teach, "Define a term", "define {value}", ask, NexusParameter.Text);
            yield return new("teach.online", teach, "Request an online explanation", "online explain {value}", ask, NexusParameter.Text, aliases: "model explain {value}");
            yield return new("teach.practice", teach, "Start practice", "practice", ask, aliases: "give me a practice question", related: "teach.practice.hint|teach.answer");
            yield return new("teach.practice.topic", teach, "Practice a topic", "practice {value}", ask, NexusParameter.Text);
            yield return new("teach.practice.hint", teach, "Practice hint", "practice hint", ask, aliases: "hint");
            yield return new("teach.answer", teach, "Submit an answer", "answer {value}", ask, NexusParameter.Text);
            yield return new("teach.lesson.pause", teach, "Pause lesson", "pause the lesson", ask);
            yield return new("teach.lesson.resume", teach, "Resume lesson", "continue our lesson", ask);
            yield return new("teach.lesson.next", teach, "Next lesson step", "go to the next lesson step", ask);
            yield return new("teach.lesson.stop", teach, "End lesson", "cancel the lesson", ask);
            yield return new("teach.practice.stop", teach, "Stop practice", "stop practice", ask);
            yield return new("teach.report", teach, "Learning report", "my learning report", ask, aliases: "my practice report|what did i learn previously");
            yield return new("demo.diode", teach, "Diode polarity demo", "demonstrate diode polarity", NexusCapability.Demo);
            yield return new("demo.switch", teach, "Switch demo", "demonstrate a switch", NexusCapability.Demo);
            yield return new("demo.meter", teach, "Multimeter demo", "demonstrate voltage measurement", NexusCapability.Demo);
            yield return new("demo.next", teach, "Next demo step", "next demo", NexusCapability.Demo, aliases: "continue demo|advance demo|proceed demo", related: "demo.status|demo.repeat");
            yield return new("demo.repeat", teach, "Repeat demo step", "repeat demo", NexusCapability.Demo, aliases: "retry demo|redo demo|show again demo");
            yield return new("demo.stop", teach, "Stop demo", "stop demo", NexusCapability.Demo, aliases: "end demo|cancel demo|close demo");
            yield return new("demo.status", teach, "Demo status", "demo status", NexusCapability.Demo, aliases: "demo progress|where are we in the demo");
            yield return new("omega.status", "OMEGA", "Core status", "spark ability status", NexusCapability.Ability);
            yield return new("omega.context_status", "OMEGA", "Intelligence / Status", "spark ability context status", NexusCapability.Ability);
            yield return new("omega.context_objectives", "OMEGA", "Intelligence / Objectives", "spark ability context objectives", NexusCapability.Ability);
            yield return new("omega.context_selection", "OMEGA", "Intelligence / Selection", "spark ability context selection", NexusCapability.Ability);
            yield return new("omega.context_operations", "OMEGA", "Intelligence / Operations", "spark ability context operations", NexusCapability.Ability);
            yield return new("omega.context_readiness", "OMEGA", "Intelligence / Readiness", "spark ability context readiness", NexusCapability.Ability);
            yield return new("omega.context_self_test", "OMEGA", "Intelligence / Self Test", "spark ability context self test", NexusCapability.Ability);
            yield return new("omega.intent_help", "OMEGA", "Intelligence / Intent help", "spark ability intent help", NexusCapability.Ability);
            yield return new("omega.intent_self_test", "OMEGA", "Intelligence / Intent self-test", "spark ability intent self test", NexusCapability.Ability);
            yield return new("omega.selection_self_test", "OMEGA", "Intelligence / Ability selection self-test", "spark ability selection self test", NexusCapability.Ability);
            yield return new("omega.workflow_inspect", "OMEGA", "Intelligence / Workflow Inspect", "spark ability workflow inspect", NexusCapability.Ability);
            yield return new("omega.workflow_construct", "OMEGA", "Intelligence / Workflow Construct", "spark ability workflow construct", NexusCapability.Ability);
            yield return new("omega.workflow_next", "OMEGA", "Intelligence / Workflow Next", "spark ability workflow next", NexusCapability.Ability);
            yield return new("omega.workflow_status", "OMEGA", "Intelligence / Workflow Status", "spark ability workflow status", NexusCapability.Ability);
            yield return new("omega.workflow_clear", "OMEGA", "Intelligence / Workflow Clear", "spark ability workflow clear", NexusCapability.Ability);
            yield return new("omega.workflow_self_test", "OMEGA", "Intelligence / Workflow Self Test", "spark ability workflow self test", NexusCapability.Ability);
            yield return new("omega.recovery_status", "OMEGA", "Intelligence / Recovery Status", "spark ability recovery status", NexusCapability.Ability);
            yield return new("omega.recovery_inspect", "OMEGA", "Intelligence / Recovery Inspect", "spark ability recovery inspect", NexusCapability.Ability);
            yield return new("omega.recovery_construct", "OMEGA", "Intelligence / Recovery Construct", "spark ability recovery construct", NexusCapability.Ability);
            yield return new("omega.recovery_self_test", "OMEGA", "Intelligence / Recovery Self Test", "spark ability recovery self test", NexusCapability.Ability);
            yield return new("omega.supervisor_status", "OMEGA", "Intelligence / Supervisor Status", "spark ability supervisor status", NexusCapability.Ability);
            yield return new("omega.supervisor_inspect", "OMEGA", "Intelligence / Supervisor Inspect", "spark ability supervisor inspect", NexusCapability.Ability);
            yield return new("omega.supervisor_construct", "OMEGA", "Intelligence / Supervisor Construct", "spark ability supervisor construct", NexusCapability.Ability);
            yield return new("omega.supervisor_next", "OMEGA", "Intelligence / Supervisor Next", "spark ability supervisor next", NexusCapability.Ability);
            yield return new("omega.supervisor_run_inspect", "OMEGA", "Intelligence / Supervisor Run Inspect", "spark ability supervisor run inspect", NexusCapability.Ability);
            yield return new("omega.supervisor_run_construct", "OMEGA", "Intelligence / Supervisor Run Construct", "spark ability supervisor run construct", NexusCapability.Ability);
            yield return new("omega.supervisor_history", "OMEGA", "Intelligence / Supervisor History", "spark ability supervisor history", NexusCapability.Ability);
            yield return new("omega.supervisor_self_test", "OMEGA", "Intelligence / Supervisor Self Test", "spark ability supervisor self test", NexusCapability.Ability);
            yield return new("omega.auto_off", "OMEGA", "Manual mode", "spark ability auto off", NexusCapability.Ability);
            yield return new("omega.assisted", "OMEGA", "Assisted suggestions", "spark ability assisted", NexusCapability.Ability);
            yield return new("omega.auto_on", "OMEGA", "Auto inspection", "spark ability auto on", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.report", "OMEGA", "Inspection evidence", "spark ability report", NexusCapability.Ability);
            yield return new("omega.trans_ac", "OMEGA", "AC frequency response / RLC", "spark ability trans ac", NexusCapability.Ability);
            yield return new("omega.trans_step", "OMEGA", "Mixed RLC transient / Isolated", "spark ability trans step", NexusCapability.Ability);
            yield return new("omega.trans_dc", "OMEGA", "Diode network / DC", "spark ability trans dc", NexusCapability.Ability);
            yield return new("omega.trans_design", "OMEGA", "RC filter designer / 1 kHz", "spark ability trans design", NexusCapability.Ability);
            yield return new("omega.trans_fault_open", "OMEGA", "Open resistor fault / Approximate", "spark ability trans fault open 1", NexusCapability.Ability);
            yield return new("omega.trans_fault_short", "OMEGA", "Short resistor fault / Approximate", "spark ability trans fault short 1", NexusCapability.Ability);
            yield return new("omega.trans_research", "OMEGA", "Three-case engineering research", "spark ability trans research", NexusCapability.Ability);
            yield return new("omega.trans_report", "OMEGA", "Engineering model report", "spark ability trans report", NexusCapability.Ability);
            yield return new("omega.trans_mission", "OMEGA", "Mission research suggestions", "spark ability trans mission", NexusCapability.Ability);
            yield return new("omega.trans_save", "OMEGA", "Save engineering model / Replace slot", "spark ability trans save", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.trans_load", "OMEGA", "Restore engineering model", "spark ability trans load", NexusCapability.Ability);
            yield return new("omega.trans_forget", "OMEGA", "Forget saved engineering model", "spark ability trans forget", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.trans_self_test", "OMEGA", "TRANSCENDENCE numerical self-test", "spark ability trans self test", NexusCapability.Ability);
            yield return new("omega.infinity_rc", "OMEGA", "RC charging / Analytical", "spark ability infinity rc", NexusCapability.Ability);
            yield return new("omega.infinity_rcdecay", "OMEGA", "RC discharge / Analytical", "spark ability infinity rcdecay", NexusCapability.Ability);
            yield return new("omega.infinity_rl", "OMEGA", "RL step response / Analytical", "spark ability infinity rl", NexusCapability.Ability);
            yield return new("omega.infinity_rldecay", "OMEGA", "RL current decay / Analytical", "spark ability infinity rldecay", NexusCapability.Ability);
            yield return new("omega.infinity_diode", "OMEGA", "Diode forward curve / Simplified", "spark ability infinity diode", NexusCapability.Ability);
            yield return new("omega.infinity_led", "OMEGA", "LED forward curve / Simplified", "spark ability infinity led", NexusCapability.Ability);
            yield return new("omega.infinity_bjt", "OMEGA", "NPN switch / Simplified", "spark ability infinity bjt", NexusCapability.Ability);
            yield return new("omega.infinity_network", "OMEGA", "Freeform DC network / Isolated", "spark ability infinity network", NexusCapability.Ability);
            yield return new("omega.infinity_research", "OMEGA", "Three-case research / Isolated", "spark ability infinity research", NexusCapability.Ability);
            yield return new("omega.infinity_library", "OMEGA", "Saved research library", "spark ability infinity library", NexusCapability.Ability);
            yield return new("omega.infinity_save", "OMEGA", "Save research model locally", "spark ability infinity save", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.infinity_load", "OMEGA", "Load latest research model", "spark ability infinity load", NexusCapability.Ability);
            yield return new("omega.infinity_clear", "OMEGA", "Clear saved research library", "spark ability infinity clear", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.infinity_self_test", "OMEGA", "INFINITY numerical self-test", "spark ability infinity self test", NexusCapability.Ability);
            yield return new("omega.genesis_holo", "OMEGA", "Present 3D circuit / Isolated", "spark ability genesis holo", NexusCapability.Ability);
            yield return new("omega.genesis_demo", "OMEGA", "Automatic scientific demo / Isolated", "spark ability genesis demo", NexusCapability.Ability);
            yield return new("omega.genesis_multiverse", "OMEGA", "Three scenario holograms / Isolated", "spark ability genesis multiverse", NexusCapability.Ability);
            yield return new("omega.genesis_save", "OMEGA", "Save last experiment locally", "spark ability genesis save", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.genesis_load", "OMEGA", "Load and solve saved experiment", "spark ability genesis load", NexusCapability.Ability);
            yield return new("omega.genesis_forget", "OMEGA", "Forget saved experiment", "spark ability genesis forget", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.genesis_series", "OMEGA", "Series experiment / Isolated DC", "spark ability genesis series", NexusCapability.Ability);
            yield return new("omega.genesis_parallel", "OMEGA", "Parallel experiment / Isolated DC", "spark ability genesis parallel", NexusCapability.Ability);
            yield return new("omega.genesis_divider", "OMEGA", "Voltage divider / Isolated DC", "spark ability genesis divider", NexusCapability.Ability);
            yield return new("omega.genesis_bridge", "OMEGA", "Wheatstone bridge / Isolated DC", "spark ability genesis bridge", NexusCapability.Ability);
            yield return new("omega.genesis_design", "OMEGA", "Design 3.3 V divider / Ideal", "spark ability genesis design", NexusCapability.Ability);
            yield return new("omega.genesis_sweep", "OMEGA", "Voltage sweep / Isolated DC", "spark ability genesis sweep", NexusCapability.Ability);
            yield return new("omega.genesis_graph", "OMEGA", "Historical analytics / Native snapshots", "spark ability genesis graph", NexusCapability.Ability);
            yield return new("omega.genesis_audit", "OMEGA", "Resistor consistency / Native evidence", "spark ability genesis audit", NexusCapability.Ability);
            yield return new("omega.genesis_history", "OMEGA", "Experiment history / Session", "spark ability genesis history", NexusCapability.Ability);
            yield return new("omega.genesis_clear", "OMEGA", "Clear experiment history", "spark ability genesis clear", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.genesis_self_test", "OMEGA", "Numerical self-test", "spark ability genesis self test", NexusCapability.Ability);
            yield return new("omega.observe_capture", "OMEGA", "Capture observation / Native evidence", "spark ability observe capture", NexusCapability.Ability);
            yield return new("omega.observe_compare", "OMEGA", "Compare last two observations", "spark ability observe compare", NexusCapability.Ability);
            yield return new("omega.observe_timeline", "OMEGA", "Observation timeline / Historical", "spark ability observe timeline", NexusCapability.Ability);
            yield return new("omega.observe_watch", "OMEGA", "Observe for 10 samples", "spark ability observe watch", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.observe_clear", "OMEGA", "Clear session observations", "spark ability observe clear", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.mission_audit", "OMEGA", "Mission evidence audit", "spark ability mission audit", NexusCapability.Ability);
            yield return new("omega.predict_resistor", "OMEGA", "Ideal resistor preview / 5 V", "spark ability predict resistor", NexusCapability.Ability);
            yield return new("omega.electrical", "OMEGA", "Electrical evidence / Native solver", "spark ability electrical", NexusCapability.Ability);
            yield return new("omega.queue_scan", "OMEGA", "Queue neural scan", "spark ability queue scan", NexusCapability.Ability);
            yield return new("omega.queue_swarm", "OMEGA", "Queue neural swarm", "spark ability queue swarm", NexusCapability.Ability);
            yield return new("omega.queue_investigate", "OMEGA", "Queue smart inspection", "spark ability queue investigate", NexusCapability.Ability);
            yield return new("omega.queue_run", "OMEGA", "Run inspection queue", "spark ability queue run", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.queue_status", "OMEGA", "Queue status", "spark ability queue status", NexusCapability.Ability);
            yield return new("omega.queue_clear", "OMEGA", "Clear inspection queue", "spark ability queue clear", NexusCapability.Ability);
            yield return new("omega.plan", "OMEGA", "Cognitive plan / Evaluator", "spark ability plan", NexusCapability.Ability);
            yield return new("omega.investigate", "OMEGA", "Investigate selection / Geometry", "spark ability investigate", NexusCapability.Ability);
            yield return new("omega.history", "OMEGA", "Execution history", "spark ability history", NexusCapability.Ability);
            yield return new("omega.repeat", "OMEGA", "Repeat verified visual sequence", "spark ability repeat", NexusCapability.Ability);
            yield return new("omega.combo", "OMEGA", "Titan inspect sequence / Geometry", "spark ability inspect combo", NexusCapability.Ability);
            yield return new("omega.scan", "OMEGA", "Neural scan  /  Geometry / visual", "spark ability scan", NexusCapability.Ability);
            yield return new("omega.swarm", "OMEGA", "Neural swarm  /  Geometry / visual", "spark ability swarm", NexusCapability.Ability);
            yield return new("omega.ascension", "OMEGA", "Ascension  /  Visual", "spark ability ascension", NexusCapability.Ability);
            yield return new("omega.barrier", "OMEGA", "Energy barrier  /  Visual only", "spark ability barrier", NexusCapability.Ability);
            yield return new("omega.blueprint", "OMEGA", "Reality blueprint  /  Geometry", "spark ability blueprint", NexusCapability.Ability);
            yield return new("omega.echo", "OMEGA", "Temporal echo  /  Position history", "spark ability echo", NexusCapability.Ability);
            yield return new("omega.reach", "OMEGA", "Original-hand reach  /  Native request", "spark ability reach", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.motion_plan", "OMEGA", "Hand reach screening", "spark ability motion plan", NexusCapability.Ability);
            yield return new("omega.motion_right", "OMEGA", "Right original-hand pose cycle", "spark ability motion right", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.motion_left", "OMEGA", "Left original-hand pose cycle", "spark ability motion left", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.motion_auto", "OMEGA", "Auto hand selection / Pose cycle", "spark ability motion auto", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.motion_dual", "OMEGA", "Sequential dual-hand pose cycle", "spark ability motion dual", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.motion_status", "OMEGA", "Motion status / Native evidence", "spark ability motion status", NexusCapability.Ability);
            yield return new("omega.motion_history", "OMEGA", "Motion evidence history", "spark ability motion history", NexusCapability.Ability);
            yield return new("omega.motion_cancel", "OMEGA", "Cancel owned motion", "spark ability motion cancel", NexusCapability.Ability);
            yield return new("omega.motion_assembly_preview", "OMEGA", "Reviewed assembly / Inspect plan", "spark ability motion assembly preview", NexusCapability.Ability);
            yield return new("omega.motion_assembly_start", "OMEGA", "Reviewed assembly / Native handoff", "spark ability motion assembly start", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.retract", "OMEGA", "Retract hand  /  Native request", "spark ability retract", NexusCapability.Ability);
            yield return new("omega.takeoff", "OMEGA", "Takeoff  /  Native request", "spark ability takeoff", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.fly", "OMEGA", "Fly to selected  /  Native request", "spark ability fly", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.hover", "OMEGA", "Hover  /  Native request", "spark ability hover", NexusCapability.Ability);
            yield return new("omega.land", "OMEGA", "Land  /  Native request", "spark ability land", NexusCapability.Ability);
            yield return new("omega.inspect_mission", "OMEGA", "Inspect mission  /  Native advisor", "spark ability inspect mission", NexusCapability.Ability);
            yield return new("omega.preview_wiring", "OMEGA", "Preview wiring  /  Native preview", "spark ability preview wiring", NexusCapability.Ability);
            yield return new("omega.library", "OMEGA", "Hologram library", "spark ability library", NexusCapability.Ability);
            yield return new("omega.zoom", "OMEGA", "Zoom hologram", "spark ability zoom", NexusCapability.Ability);
            yield return new("omega.isolate", "OMEGA", "Isolate hologram", "spark ability isolate", NexusCapability.Ability);
            yield return new("omega.reset_view", "OMEGA", "Reset hologram view", "spark ability reset view", NexusCapability.Ability);
            yield return new("omega.clear_hologram", "OMEGA", "Clear hologram", "spark ability clear hologram", NexusCapability.Ability);
            yield return new("omega.patrol", "OMEGA", "Drone survey / Geometry", "spark ability patrol", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.overlord_plan", "OMEGA", "Fleet plan / Nearest targets", "spark ability overlord plan", NexusCapability.Ability);
            yield return new("omega.overlord_add", "OMEGA", "Assign selected target", "spark ability overlord add", NexusCapability.Ability);
            yield return new("omega.overlord_remove", "OMEGA", "Remove selected assignment", "spark ability overlord remove", NexusCapability.Ability);
            yield return new("omega.overlord_clear", "OMEGA", "Clear fleet roster and evidence", "spark ability overlord clear", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.overlord_run", "OMEGA", "Manual fleet / Parallel visual survey", "spark ability overlord run", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.overlord_auto", "OMEGA", "Auto fleet / Nearest-target survey", "spark ability overlord auto", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.overlord_recall", "OMEGA", "Recall inspection fleet", "spark ability overlord recall", NexusCapability.Ability);
            yield return new("omega.overlord_status", "OMEGA", "Tactical roster / Fleet status", "spark ability overlord status", NexusCapability.Ability);
            yield return new("omega.overlord_report", "OMEGA", "Fleet report / Historical evidence", "spark ability overlord report", NexusCapability.Ability);
            yield return new("omega.phoenix_selected", "OMEGA", "Fault hunter / Selected component", "spark ability phoenix selected", NexusCapability.Ability);
            yield return new("omega.phoenix_auto", "OMEGA", "Auto diagnosis / Ranked findings", "spark ability phoenix auto", NexusCapability.Ability);
            yield return new("omega.phoenix_graph", "OMEGA", "Reviewed graph / Connection audit", "spark ability phoenix graph", NexusCapability.Ability);
            yield return new("omega.phoenix_report", "OMEGA", "Diagnostic report / Evidence", "spark ability phoenix report", NexusCapability.Ability);
            yield return new("omega.phoenix_plan", "OMEGA", "Repair planner / Suggested checks", "spark ability phoenix plan", NexusCapability.Ability);
            yield return new("omega.phoenix_verify", "OMEGA", "Verify / Before and after", "spark ability phoenix verify", NexusCapability.Ability);
            yield return new("omega.phoenix_history", "OMEGA", "Diagnostic history / Six snapshots", "spark ability phoenix history", NexusCapability.Ability);
            yield return new("omega.phoenix_clear", "OMEGA", "Clear diagnostic history", "spark ability phoenix clear", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.phoenix_repair", "OMEGA", "Native repair preview / Review only", "spark ability phoenix repair preview", NexusCapability.Ability);
            yield return new("omega.phoenix_test", "OMEGA", "PHOENIX classifier self-test", "spark ability phoenix self test", NexusCapability.Ability);
            yield return new("omega.phoenix_guardian", "OMEGA", "PHOENIX guardian / Native safety", "spark ability phoenix guardian", NexusCapability.Ability);
            yield return new("omega.creator_divider", "OMEGA", "Design / Loaded voltage divider", "spark ability creator divider", NexusCapability.Ability);
            yield return new("omega.creator_led", "OMEGA", "Design / LED current limiter", "spark ability creator led", NexusCapability.Ability);
            yield return new("omega.creator_lowpass", "OMEGA", "Design / RC low-pass", "spark ability creator lowpass", NexusCapability.Ability);
            yield return new("omega.creator_highpass", "OMEGA", "Design / RC high-pass", "spark ability creator highpass", NexusCapability.Ability);
            yield return new("omega.creator_auto", "OMEGA", "Automatic design and verification", "spark ability creator auto", NexusCapability.Ability);
            yield return new("omega.creator_compare", "OMEGA", "Compare / Top three designs", "spark ability creator compare", NexusCapability.Ability);
            yield return new("omega.creator_pick1", "OMEGA", "Select candidate 1", "spark ability creator pick 1", NexusCapability.Ability);
            yield return new("omega.creator_pick2", "OMEGA", "Select candidate 2", "spark ability creator pick 2", NexusCapability.Ability);
            yield return new("omega.creator_pick3", "OMEGA", "Select candidate 3", "spark ability creator pick 3", NexusCapability.Ability);
            yield return new("omega.creator_verify", "OMEGA", "Verify / Independent solver", "spark ability creator verify", NexusCapability.Ability);
            yield return new("omega.creator_transfer", "OMEGA", "Transfer design to TRANS / ARCHITECT", "spark ability creator transfer", NexusCapability.Ability);
            yield return new("omega.creator_inventory", "OMEGA", "Inventory / Native resistor rating matches", "spark ability creator inventory", NexusCapability.Ability);
            yield return new("omega.creator_report", "OMEGA", "Design report / BOM and network", "spark ability creator report", NexusCapability.Ability);
            yield return new("omega.creator_save", "OMEGA", "Save / Replace CREATOR design", "spark ability creator save", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.creator_load", "OMEGA", "Restore saved CREATOR design", "spark ability creator load", NexusCapability.Ability);
            yield return new("omega.creator_forget", "OMEGA", "Forget saved CREATOR design", "spark ability creator forget", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.creator_clear", "OMEGA", "Clear session design", "spark ability creator clear", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.creator_test", "OMEGA", "CREATOR numerical self-test", "spark ability creator self test", NexusCapability.Ability);
            yield return new("omega.fusion_phantom", "OMEGA", "PHANTOM / Survey and diagnose", "spark ability fusion phantom", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.fusion_apollo", "OMEGA", "APOLLO / Diagnose and explain", "spark ability fusion apollo", NexusCapability.Ability);
            yield return new("omega.fusion_atlas", "OMEGA", "ATLAS / Original-hand and diagnosis", "spark ability fusion atlas", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.fusion_prometheus", "OMEGA", "PROMETHEUS / Design and verify", "spark ability fusion prometheus", NexusCapability.Ability);
            yield return new("omega.fusion_phoenix", "OMEGA", "PHOENIX / Compare recovery evidence", "spark ability fusion phoenix", NexusCapability.Ability);
            yield return new("omega.fusion_aegis", "OMEGA", "AEGIS / Native safety snapshot", "spark ability fusion aegis", NexusCapability.Ability);
            yield return new("omega.fusion_auto_survey", "OMEGA", "AUTO / Survey goal", "spark ability fusion auto survey", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.fusion_auto_diagnose", "OMEGA", "AUTO / Diagnose goal", "spark ability fusion auto diagnose", NexusCapability.Ability);
            yield return new("omega.fusion_auto_reach", "OMEGA", "AUTO / Reach goal", "spark ability fusion auto reach", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.fusion_auto_design", "OMEGA", "AUTO / Design goal", "spark ability fusion auto design", NexusCapability.Ability);
            yield return new("omega.fusion_auto_recover", "OMEGA", "AUTO / Recovery goal", "spark ability fusion auto recover", NexusCapability.Ability);
            yield return new("omega.fusion_auto_safety", "OMEGA", "AUTO / Safety goal", "spark ability fusion auto safety", NexusCapability.Ability);
            yield return new("omega.fusion_plan", "OMEGA", "Protocol planner / Preview", "spark ability fusion plan", NexusCapability.Ability);
            yield return new("omega.fusion_status", "OMEGA", "Protocol status", "spark ability fusion status", NexusCapability.Ability);
            yield return new("omega.fusion_history", "OMEGA", "Protocol history", "spark ability fusion history", NexusCapability.Ability);
            yield return new("omega.fusion_cancel", "OMEGA", "Cancel fusion sequence", "spark ability fusion cancel", NexusCapability.Ability);
            yield return new("omega.fusion_test", "OMEGA", "Fusion routing self-test", "spark ability fusion self test", NexusCapability.Ability);
            yield return new("omega.field_native_plan", "OMEGA", "Native stock / Review Level 12", "spark ability field native plan", NexusCapability.Ability);
            yield return new("omega.field_native_approve", "OMEGA", "Native stock / Approve transfer", "spark ability field native approve", NexusCapability.Ability);
            yield return new("omega.field_native_status", "OMEGA", "Native stock / Evidence", "spark ability field native status", NexusCapability.Ability);
            yield return new("omega.field_native_cancel", "OMEGA", "Native stock / Cancel", "spark ability field native cancel", NexusCapability.Ability);
            yield return new("omega.field_plan", "OMEGA", "Field plan / Isolated physics", "spark ability field plan", NexusCapability.Ability);
            yield return new("omega.field_open", "OMEGA", "Open field / Copy selected mesh", "spark ability field open", NexusCapability.Ability);
            yield return new("omega.field_add", "OMEGA", "Add selected / Isolated copy", "spark ability field add", NexusCapability.Ability);
            yield return new("omega.field_next", "OMEGA", "Select next field body", "spark ability field next", NexusCapability.Ability);
            yield return new("omega.field_lift", "OMEGA", "Lift / Force target up", "spark ability field lift", NexusCapability.Ability);
            yield return new("omega.field_lower", "OMEGA", "Lower / Force target down", "spark ability field lower", NexusCapability.Ability);
            yield return new("omega.field_left", "OMEGA", "Translate left", "spark ability field left", NexusCapability.Ability);
            yield return new("omega.field_right", "OMEGA", "Translate right", "spark ability field right", NexusCapability.Ability);
            yield return new("omega.field_forward", "OMEGA", "Translate forward", "spark ability field forward", NexusCapability.Ability);
            yield return new("omega.field_back", "OMEGA", "Translate back", "spark ability field back", NexusCapability.Ability);
            yield return new("omega.field_rotate", "OMEGA", "Rotate 45 degrees", "spark ability field rotate", NexusCapability.Ability);
            yield return new("omega.field_hold", "OMEGA", "Hold / Force stabilization", "spark ability field hold", NexusCapability.Ability);
            yield return new("omega.field_release", "OMEGA", "Release / Local gravity", "spark ability field release", NexusCapability.Ability);
            yield return new("omega.field_auto", "OMEGA", "Automatic transport formation", "spark ability field auto", NexusCapability.Ability);
            yield return new("omega.field_halt", "OMEGA", "Halt automatic sequence", "spark ability field halt", NexusCapability.Ability);
            yield return new("omega.field_status", "OMEGA", "Field status / Evidence", "spark ability field status", NexusCapability.Ability);
            yield return new("omega.field_close", "OMEGA", "Close field / Cleanup", "spark ability field close", NexusCapability.Ability);
            yield return new("omega.field_self_test", "OMEGA", "Field model self-test", "spark ability field self test", NexusCapability.Ability);
            yield return new("omega.chronos_plan", "OMEGA", "Chronos temporal plan", "spark ability chronos plan", NexusCapability.Ability);
            yield return new("omega.chronos_freeze", "OMEGA", "Time freeze / Local physics", "spark ability chronos freeze", NexusCapability.Ability);
            yield return new("omega.chronos_resume", "OMEGA", "Resume / Branch timeline", "spark ability chronos resume", NexusCapability.Ability);
            yield return new("omega.chronos_capture", "OMEGA", "Capture temporal snapshot", "spark ability chronos capture", NexusCapability.Ability);
            yield return new("omega.chronos_record", "OMEGA", "Automatic timeline record", "spark ability chronos record", NexusCapability.Ability);
            yield return new("omega.chronos_stop_record", "OMEGA", "Stop timeline recording", "spark ability chronos stop record", NexusCapability.Ability);
            yield return new("omega.chronos_rewind", "OMEGA", "Rewind one frame", "spark ability chronos rewind", NexusCapability.Ability);
            yield return new("omega.chronos_forward", "OMEGA", "Advance one frame", "spark ability chronos forward", NexusCapability.Ability);
            yield return new("omega.chronos_first", "OMEGA", "Restore earliest frame", "spark ability chronos first", NexusCapability.Ability);
            yield return new("omega.chronos_last", "OMEGA", "Restore latest frame", "spark ability chronos last", NexusCapability.Ability);
            yield return new("omega.chronos_replay", "OMEGA", "Automatic forward replay", "spark ability chronos replay", NexusCapability.Ability);
            yield return new("omega.chronos_reverse", "OMEGA", "Automatic reverse replay", "spark ability chronos reverse", NexusCapability.Ability);
            yield return new("omega.chronos_pause", "OMEGA", "Pause replay", "spark ability chronos pause", NexusCapability.Ability);
            yield return new("omega.chronos_compare", "OMEGA", "Temporal comparison", "spark ability chronos compare", NexusCapability.Ability);
            yield return new("omega.chronos_trail", "OMEGA", "Trajectory visualization", "spark ability chronos trail", NexusCapability.Ability);
            yield return new("omega.chronos_status", "OMEGA", "Chronos status", "spark ability chronos status", NexusCapability.Ability);
            yield return new("omega.chronos_clear", "OMEGA", "Clear temporal memory", "spark ability chronos clear", NexusCapability.Ability);
            yield return new("omega.chronos_self_test", "OMEGA", "Chronos model self-test", "spark ability chronos self test", NexusCapability.Ability);
            yield return new("omega.chronos_lab_demo", "OMEGA", "Chronos lab / Start demo divider", "spark ability chronos lab demo", NexusCapability.Ability);
            yield return new("omega.chronos_lab_capture", "OMEGA", "Chronos lab / Capture GENESIS model", "spark ability chronos lab capture", NexusCapability.Ability);
            yield return new("omega.chronos_lab_half", "OMEGA", "Chronos lab / Halve source", "spark ability chronos lab half", NexusCapability.Ability);
            yield return new("omega.chronos_lab_double", "OMEGA", "Chronos lab / Double source", "spark ability chronos lab double", NexusCapability.Ability);
            yield return new("omega.chronos_lab_off", "OMEGA", "Chronos lab / Zero source", "spark ability chronos lab off", NexusCapability.Ability);
            yield return new("omega.chronos_lab_resistor_double", "OMEGA", "Chronos lab / Double R1", "spark ability chronos lab resistor double", NexusCapability.Ability);
            yield return new("omega.chronos_lab_undo", "OMEGA", "Chronos lab / Undo snapshot", "spark ability chronos lab undo", NexusCapability.Ability);
            yield return new("omega.chronos_lab_redo", "OMEGA", "Chronos lab / Redo snapshot", "spark ability chronos lab redo", NexusCapability.Ability);
            yield return new("omega.chronos_lab_baseline", "OMEGA", "Chronos lab / Restore baseline", "spark ability chronos lab baseline", NexusCapability.Ability);
            yield return new("omega.chronos_lab_compare", "OMEGA", "Chronos lab / Compare baseline", "spark ability chronos lab compare", NexusCapability.Ability);
            yield return new("omega.chronos_lab_status", "OMEGA", "Chronos lab / Timeline status", "spark ability chronos lab status", NexusCapability.Ability);
            yield return new("omega.chronos_lab_clear", "OMEGA", "Chronos lab / Clear timeline", "spark ability chronos lab clear", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.chronos_lab_self_test", "OMEGA", "Chronos lab / Electrical timeline self-test", "spark ability chronos lab self test", NexusCapability.Ability);
            yield return new("omega.spectrum_plan", "OMEGA", "Spectrum perception plan", "spark ability spectrum plan", NexusCapability.Ability);
            yield return new("omega.spectrum_xray", "OMEGA", "X-ray / Authored geometry", "spark ability spectrum xray", NexusCapability.Ability);
            yield return new("omega.spectrum_layers", "OMEGA", "Explode authored mesh layers", "spark ability spectrum layers", NexusCapability.Ability);
            yield return new("omega.spectrum_voltage", "OMEGA", "Voltage magnitude vision", "spark ability spectrum voltage", NexusCapability.Ability);
            yield return new("omega.spectrum_current", "OMEGA", "Current magnitude and resistor direction", "spark ability spectrum current", NexusCapability.Ability);
            yield return new("omega.spectrum_power", "OMEGA", "Power magnitude vision", "spark ability spectrum power", NexusCapability.Ability);
            yield return new("omega.spectrum_thermal", "OMEGA", "Hypothetical resistor thermal vision", "spark ability spectrum thermal", NexusCapability.Ability);
            yield return new("omega.spectrum_thermal_setup", "OMEGA", "Thermal model assumptions", "spark ability spectrum thermal setup", NexusCapability.Ability);
            yield return new("omega.spectrum_dna", "OMEGA", "Circuit DNA / Native node patterns", "spark ability spectrum dna", NexusCapability.Ability);
            yield return new("omega.spectrum_auto", "OMEGA", "Automatic selected spectrum sweep", "spark ability spectrum auto", NexusCapability.Ability);
            yield return new("omega.spectrum_survey", "OMEGA", "Automatic nearby spectrum survey", "spark ability spectrum survey", NexusCapability.Ability);
            yield return new("omega.spectrum_capture", "OMEGA", "Capture native spectrum evidence", "spark ability spectrum capture", NexusCapability.Ability);
            yield return new("omega.spectrum_report", "OMEGA", "Spectrum evidence report", "spark ability spectrum report", NexusCapability.Ability);
            yield return new("omega.spectrum_compare", "OMEGA", "Compare solve revisions", "spark ability spectrum compare", NexusCapability.Ability);
            yield return new("omega.spectrum_status", "OMEGA", "Spectrum status", "spark ability spectrum status", NexusCapability.Ability);
            yield return new("omega.spectrum_clear", "OMEGA", "Clear spectrum capture", "spark ability spectrum clear", NexusCapability.Ability);
            yield return new("omega.spectrum_cancel", "OMEGA", "Cancel spectrum scan", "spark ability spectrum cancel", NexusCapability.Ability);
            yield return new("omega.spectrum_self_test", "OMEGA", "Spectrum model self-test", "spark ability spectrum self test", NexusCapability.Ability);
            yield return new("omega.matrix_plan", "OMEGA", "Matrix world plan", "spark ability matrix plan", NexusCapability.Ability);
            yield return new("omega.matrix_capture", "OMEGA", "Capture supported native resistor network", "spark ability matrix capture", NexusCapability.Ability);
            yield return new("omega.matrix_import", "OMEGA", "Clone last TRANS model", "spark ability matrix import", NexusCapability.Ability);
            yield return new("omega.matrix_demo", "OMEGA", "Create RC demonstration world", "spark ability matrix demo", NexusCapability.Ability);
            yield return new("omega.matrix_fork", "OMEGA", "Fork selected world", "spark ability matrix fork", NexusCapability.Ability);
            yield return new("omega.matrix_pick_1", "OMEGA", "Select world 1", "spark ability matrix pick 1", NexusCapability.Ability);
            yield return new("omega.matrix_pick_2", "OMEGA", "Select world 2", "spark ability matrix pick 2", NexusCapability.Ability);
            yield return new("omega.matrix_pick_3", "OMEGA", "Select world 3", "spark ability matrix pick 3", NexusCapability.Ability);
            yield return new("omega.matrix_source", "OMEGA", "Edit world source voltage", "spark ability matrix source {value}", NexusCapability.Ability, NexusParameter.Text);
            yield return new("omega.matrix_resistor", "OMEGA", "Edit world resistor branch", "spark ability matrix resistor {value}", NexusCapability.Ability, NexusParameter.Text);
            yield return new("omega.matrix_solve", "OMEGA", "Recalculate selected world", "spark ability matrix solve", NexusCapability.Ability);
            yield return new("omega.matrix_auto", "OMEGA", "Automatic three-world comparison", "spark ability matrix auto", NexusCapability.Ability);
            yield return new("omega.matrix_compare", "OMEGA", "Compare worlds", "spark ability matrix compare", NexusCapability.Ability);
            yield return new("omega.matrix_report", "OMEGA", "World model report", "spark ability matrix report", NexusCapability.Ability);
            yield return new("omega.matrix_transfer", "OMEGA", "Transfer world to TRANS", "spark ability matrix transfer", NexusCapability.Ability);
            yield return new("omega.matrix_holo", "OMEGA", "Holographic parallel worlds", "spark ability matrix holo", NexusCapability.Ability);
            yield return new("omega.matrix_cancel", "OMEGA", "Cancel Matrix projection", "spark ability matrix cancel", NexusCapability.Ability);
            yield return new("omega.matrix_clear", "OMEGA", "Clear world memory", "spark ability matrix clear", NexusCapability.Ability);
            yield return new("omega.matrix_self_test", "OMEGA", "Matrix model self-test", "spark ability matrix self test", NexusCapability.Ability);
            yield return new("omega.sentinel_plan", "OMEGA", "Surveillance plan", "spark ability sentinel plan", NexusCapability.Ability);
            yield return new("omega.sentinel_baseline", "OMEGA", "Capture workshop baseline", "spark ability sentinel baseline", NexusCapability.Ability);
            yield return new("omega.sentinel_selected", "OMEGA", "Inspect selected electrical model", "spark ability sentinel selected", NexusCapability.Ability);
            yield return new("omega.sentinel_scan", "OMEGA", "Manual sensor sweep", "spark ability sentinel scan", NexusCapability.Ability);
            yield return new("omega.sentinel_auto", "OMEGA", "Automatic surveillance", "spark ability sentinel auto", NexusCapability.Ability);
            yield return new("omega.sentinel_stop", "OMEGA", "Stop surveillance", "spark ability sentinel stop", NexusCapability.Ability);
            yield return new("omega.sentinel_guard_on", "OMEGA", "Enable native-warning guard", "spark ability sentinel guard on", NexusCapability.Ability);
            yield return new("omega.sentinel_guard_off", "OMEGA", "Advisory-only guard", "spark ability sentinel guard off", NexusCapability.Ability);
            yield return new("omega.sentinel_zone_add", "OMEGA", "Add observation zone", "spark ability sentinel zone add", NexusCapability.Ability);
            yield return new("omega.sentinel_zone_clear", "OMEGA", "Clear observation zones", "spark ability sentinel zone clear", NexusCapability.Ability);
            yield return new("omega.sentinel_zone_show", "OMEGA", "Toggle zone rings", "spark ability sentinel zone show", NexusCapability.Ability);
            yield return new("omega.sentinel_threshold", "OMEGA", "Displacement thresholds", "spark ability sentinel threshold {value}", NexusCapability.Ability, NexusParameter.Text);
            yield return new("omega.sentinel_interval", "OMEGA", "Surveillance interval", "spark ability sentinel interval {value}", NexusCapability.Ability, NexusParameter.Text);
            yield return new("omega.sentinel_report", "OMEGA", "Current observation report", "spark ability sentinel report", NexusCapability.Ability);
            yield return new("omega.sentinel_history", "OMEGA", "Alert transition history", "spark ability sentinel history", NexusCapability.Ability);
            yield return new("omega.sentinel_status", "OMEGA", "Sentinel status", "spark ability sentinel status", NexusCapability.Ability);
            yield return new("omega.sentinel_clear", "OMEGA", "Clear session memory", "spark ability sentinel clear", NexusCapability.Ability);
            yield return new("omega.sentinel_self_test", "OMEGA", "Sentinel model self-test", "spark ability sentinel self test", NexusCapability.Ability);
            yield return new("omega.sentinel_acknowledge", "OMEGA", "Acknowledge history", "spark ability sentinel acknowledge", NexusCapability.Ability);
            yield return new("omega.sentinel_patrol", "OMEGA", "Automatic sensor patrol", "spark ability sentinel patrol", NexusCapability.Ability);
            yield return new("omega.sentinel_physical_plan", "OMEGA", "SENTINEL physical / Plan", "spark ability sentinel physical plan", NexusCapability.Ability);
            yield return new("omega.sentinel_physical_approve", "OMEGA", "SENTINEL physical / Approve", "spark ability sentinel physical approve", NexusCapability.Ability);
            yield return new("omega.sentinel_physical_status", "OMEGA", "SENTINEL physical / Status", "spark ability sentinel physical status", NexusCapability.Ability);
            yield return new("omega.sentinel_physical_cancel", "OMEGA", "SENTINEL physical / Cancel", "spark ability sentinel physical cancel", NexusCapability.Ability);
            yield return new("omega.forge_plan", "OMEGA", "Reviewed assembly plan", "spark ability forge plan", NexusCapability.Ability);
            yield return new("omega.forge_inventory", "OMEGA", "Reviewed stock requirements", "spark ability forge inventory", NexusCapability.Ability);
            yield return new("omega.forge_tools", "OMEGA", "Native tool capabilities", "spark ability forge tools", NexusCapability.Ability);
            yield return new("omega.forge_inspect", "OMEGA", "Inspect native construction", "spark ability forge inspect", NexusCapability.Ability);
            yield return new("omega.forge_manual", "OMEGA", "Manual engineering mode", "spark ability forge manual", NexusCapability.Ability);
            yield return new("omega.forge_assisted", "OMEGA", "Assisted engineering mode", "spark ability forge assisted", NexusCapability.Ability);
            yield return new("omega.forge_auto_mode", "OMEGA", "Auto engineering mode", "spark ability forge auto mode", NexusCapability.Ability);
            yield return new("omega.forge_suggest", "OMEGA", "Suggest reviewed wire", "spark ability forge suggest", NexusCapability.Ability);
            yield return new("omega.forge_approve", "OMEGA", "Approve suggested wire", "spark ability forge approve", NexusCapability.Ability);
            yield return new("omega.forge_auto", "OMEGA", "Execute reviewed assembly", "spark ability forge auto", NexusCapability.Ability);
            yield return new("omega.forge_pause", "OMEGA", "Pause reviewed operation", "spark ability forge pause", NexusCapability.Ability);
            yield return new("omega.forge_resume", "OMEGA", "Resume reviewed operation", "spark ability forge resume", NexusCapability.Ability);
            yield return new("omega.forge_cancel", "OMEGA", "Cancel owned assembly", "spark ability forge cancel", NexusCapability.Ability);
            yield return new("omega.forge_status", "OMEGA", "Native execution status", "spark ability forge status", NexusCapability.Ability);
            yield return new("omega.forge_history", "OMEGA", "Engineering history", "spark ability forge history", NexusCapability.Ability);
            yield return new("omega.forge_verify", "OMEGA", "Verify native completion", "spark ability forge verify", NexusCapability.Ability);
            yield return new("omega.forge_clear", "OMEGA", "Clear FORGE history", "spark ability forge clear", NexusCapability.Ability);
            yield return new("omega.forge_recover", "OMEGA", "Original arm recovery status", "spark ability forge recover", NexusCapability.Ability);
            yield return new("omega.forge_repair_preview", "OMEGA", "Reviewed replacement preview", "spark ability forge repair preview", NexusCapability.Ability);
            yield return new("omega.forge_self_test", "OMEGA", "FORGE review self-test", "spark ability forge self test", NexusCapability.Ability);
            yield return new("omega.warp_plan", "OMEGA", "Review selected waypoint", "spark ability warp plan", NexusCapability.Ability);
            yield return new("omega.warp_preview", "OMEGA", "Preview spatial route", "spark ability warp preview", NexusCapability.Ability);
            yield return new("omega.warp_selected", "OMEGA", "Manual selected flight", "spark ability warp selected", NexusCapability.Ability);
            yield return new("omega.warp_auto", "OMEGA", "Automatic alternative route", "spark ability warp auto", NexusCapability.Ability);
            yield return new("omega.warp_execute", "OMEGA", "Execute reviewed waypoint", "spark ability warp execute", NexusCapability.Ability);
            yield return new("omega.warp_bookmark", "OMEGA", "Save hover bookmark", "spark ability warp bookmark", NexusCapability.Ability);
            yield return new("omega.warp_return", "OMEGA", "Return to bookmark", "spark ability warp return", NexusCapability.Ability);
            yield return new("omega.warp_land", "OMEGA", "Native landing request", "spark ability warp land", NexusCapability.Ability);
            yield return new("omega.warp_hover", "OMEGA", "Cancel WARP to hover", "spark ability warp hover", NexusCapability.Ability);
            yield return new("omega.warp_status", "OMEGA", "Spatial flight status", "spark ability warp status", NexusCapability.Ability);
            yield return new("omega.warp_history", "OMEGA", "Route history", "spark ability warp history", NexusCapability.Ability);
            yield return new("omega.warp_clear", "OMEGA", "Clear spatial memory", "spark ability warp clear", NexusCapability.Ability);
            yield return new("omega.warp_cancel", "OMEGA", "Cancel owned route", "spark ability warp cancel", NexusCapability.Ability);
            yield return new("omega.warp_self_test", "OMEGA", "WARP routing self-test", "spark ability warp self test", NexusCapability.Ability);
            yield return new("omega.warp_portal", "OMEGA", "Holographic route portals", "spark ability warp portal", NexusCapability.Ability);
            yield return new("omega.warp_height", "OMEGA", "Destination height", "spark ability warp height {value}", NexusCapability.Ability, NexusParameter.Text);
            yield return new("omega.generator_native_plan", "OMEGA", "GENERATOR native / Plan", "spark ability generator native plan", NexusCapability.Ability);
            yield return new("omega.generator_native_approve", "OMEGA", "GENERATOR native / Approve", "spark ability generator native approve", NexusCapability.Ability);
            yield return new("omega.generator_native_status", "OMEGA", "GENERATOR native / Status", "spark ability generator native status", NexusCapability.Ability);
            yield return new("omega.generator_native_cancel", "OMEGA", "GENERATOR native / Cancel", "spark ability generator native cancel", NexusCapability.Ability);
            yield return new("omega.generator_plan", "OMEGA", "Matter reconstruction plan", "spark ability generator plan", NexusCapability.Ability);
            yield return new("omega.generator_capture", "OMEGA", "Capture selected mesh", "spark ability generator capture", NexusCapability.Ability);
            yield return new("omega.generator_import", "OMEGA", "Import TRANS blueprint", "spark ability generator import", NexusCapability.Ability);
            yield return new("omega.generator_matrix", "OMEGA", "Import MATRIX world", "spark ability generator matrix", NexusCapability.Ability);
            yield return new("omega.generator_demo", "OMEGA", "Generate circuit demo", "spark ability generator demo", NexusCapability.Ability);
            yield return new("omega.generator_manifest", "OMEGA", "Manifest exploded projection", "spark ability generator manifest", NexusCapability.Ability);
            yield return new("omega.generator_auto", "OMEGA", "Automatic reconstruction", "spark ability generator auto", NexusCapability.Ability);
            yield return new("omega.generator_next", "OMEGA", "Assemble next part", "spark ability generator next", NexusCapability.Ability);
            yield return new("omega.generator_back", "OMEGA", "Disassemble previous part", "spark ability generator back", NexusCapability.Ability);
            yield return new("omega.generator_assemble", "OMEGA", "Assemble all parts", "spark ability generator assemble", NexusCapability.Ability);
            yield return new("omega.generator_disassemble", "OMEGA", "Explode all parts", "spark ability generator disassemble", NexusCapability.Ability);
            yield return new("omega.generator_pause", "OMEGA", "Pause reconstruction", "spark ability generator pause", NexusCapability.Ability);
            yield return new("omega.generator_resume", "OMEGA", "Resume reconstruction", "spark ability generator resume", NexusCapability.Ability);
            yield return new("omega.generator_status", "OMEGA", "Matter status", "spark ability generator status", NexusCapability.Ability);
            yield return new("omega.generator_report", "OMEGA", "Blueprint report", "spark ability generator report", NexusCapability.Ability);
            yield return new("omega.generator_cancel", "OMEGA", "Cancel projection", "spark ability generator cancel", NexusCapability.Ability);
            yield return new("omega.generator_clear", "OMEGA", "Clear blueprint", "spark ability generator clear", NexusCapability.Ability);
            yield return new("omega.generator_self_test", "OMEGA", "GENERATOR self-test", "spark ability generator self test", NexusCapability.Ability);
            yield return new("omega.prime_plan", "OMEGA", "Cognitive plan", "spark ability prime plan", NexusCapability.Ability);
            yield return new("omega.prime_goal", "OMEGA", "Goal help", "spark ability prime goal {value}", NexusCapability.Ability, NexusParameter.Text);
            yield return new("omega.prime_goal_diagnose", "OMEGA", "Auto-route diagnosis", "spark ability prime goal diagnose", NexusCapability.Ability);
            yield return new("omega.prime_goal_experiment", "OMEGA", "Digital twin goal", "spark ability prime goal experiment", NexusCapability.Ability);
            yield return new("omega.prime_goal_demonstrate", "OMEGA", "Science demonstration goal", "spark ability prime goal demonstrate", NexusCapability.Ability);
            yield return new("omega.prime_goal_design_lowpass_1000", "OMEGA", "Design 1 kHz filter goal", "spark ability prime goal design lowpass 1000", NexusCapability.Ability);
            yield return new("omega.prime_add", "OMEGA", "Add typed operation", "spark ability prime add {value}", NexusCapability.Ability, NexusParameter.Text);
            yield return new("omega.prime_remove", "OMEGA", "Remove last step", "spark ability prime remove", NexusCapability.Ability);
            yield return new("omega.prime_start", "OMEGA", "Start manual plan", "spark ability prime start", NexusCapability.Ability);
            yield return new("omega.prime_next", "OMEGA", "Execute next step", "spark ability prime next", NexusCapability.Ability);
            yield return new("omega.prime_run", "OMEGA", "Run automatic plan", "spark ability prime run", NexusCapability.Ability);
            yield return new("omega.prime_pause", "OMEGA", "Pause plan", "spark ability prime pause", NexusCapability.Ability);
            yield return new("omega.prime_resume", "OMEGA", "Resume plan", "spark ability prime resume", NexusCapability.Ability);
            yield return new("omega.prime_recommend", "OMEGA", "Context recommendation", "spark ability prime recommend", NexusCapability.Ability);
            yield return new("omega.prime_status", "OMEGA", "Prime progress", "spark ability prime status", NexusCapability.Ability);
            yield return new("omega.prime_report", "OMEGA", "Evidence report", "spark ability prime report", NexusCapability.Ability);
            yield return new("omega.prime_history", "OMEGA", "Experience history", "spark ability prime history", NexusCapability.Ability);
            yield return new("omega.prime_export", "OMEGA", "Export verified model", "spark ability prime export", NexusCapability.Ability);
            yield return new("omega.prime_reconstruct", "OMEGA", "Transfer blueprint", "spark ability prime reconstruct", NexusCapability.Ability);
            yield return new("omega.prime_cancel", "OMEGA", "Cancel plan", "spark ability prime cancel", NexusCapability.Ability);
            yield return new("omega.prime_clear", "OMEGA", "Clear current plan", "spark ability prime clear", NexusCapability.Ability);
            yield return new("omega.prime_forget", "OMEGA", "Forget experience history", "spark ability prime forget", NexusCapability.Ability);
            yield return new("omega.prime_native_plan", "OMEGA", "PRIME native / Plan", "spark ability prime native plan", NexusCapability.Ability);
            yield return new("omega.prime_native_approve", "OMEGA", "PRIME native / Approve", "spark ability prime native approve", NexusCapability.Ability);
            yield return new("omega.prime_native_status", "OMEGA", "PRIME native / Status", "spark ability prime native status", NexusCapability.Ability);
            yield return new("omega.prime_native_cancel", "OMEGA", "PRIME native / Cancel", "spark ability prime native cancel", NexusCapability.Ability);
            yield return new("omega.prime_self_test", "OMEGA", "PRIME self-test", "spark ability prime self test", NexusCapability.Ability);
            yield return new("omega.absolute_plan", "OMEGA", "Unified ability plan", "spark ability absolute plan", NexusCapability.Ability);
            yield return new("omega.absolute_catalog", "OMEGA", "Discover registered abilities", "spark ability absolute catalog", NexusCapability.Ability);
            yield return new("omega.absolute_check", "OMEGA", "Check ability availability", "spark ability absolute check", NexusCapability.Ability);
            yield return new("omega.absolute_manual", "OMEGA", "Manual scheduling", "spark ability absolute manual", NexusCapability.Ability);
            yield return new("omega.absolute_assisted", "OMEGA", "Assisted scheduling", "spark ability absolute assisted", NexusCapability.Ability);
            yield return new("omega.absolute_automatic", "OMEGA", "Automatic scheduling", "spark ability absolute automatic", NexusCapability.Ability);
            yield return new("omega.absolute_recommend", "OMEGA", "Recommend next goal", "spark ability absolute recommend", NexusCapability.Ability);
            yield return new("omega.absolute_add", "OMEGA", "Add prioritized goal", "spark ability absolute add {value}", NexusCapability.Ability, NexusParameter.Text);
            yield return new("omega.absolute_remove", "OMEGA", "Remove latest goal", "spark ability absolute remove", NexusCapability.Ability);
            yield return new("omega.absolute_next", "OMEGA", "Execute next goal", "spark ability absolute next", NexusCapability.Ability);
            yield return new("omega.absolute_run", "OMEGA", "Run prioritized queue", "spark ability absolute run", NexusCapability.Ability);
            yield return new("omega.absolute_pause", "OMEGA", "Pause queue", "spark ability absolute pause", NexusCapability.Ability);
            yield return new("omega.absolute_resume", "OMEGA", "Resume queue", "spark ability absolute resume", NexusCapability.Ability);
            yield return new("omega.absolute_status", "OMEGA", "Unified system status", "spark ability absolute status", NexusCapability.Ability);
            yield return new("omega.absolute_history", "OMEGA", "Session history", "spark ability absolute history", NexusCapability.Ability);
            yield return new("omega.absolute_recover", "OMEGA", "Native recovery status", "spark ability absolute recover", NexusCapability.Ability);
            yield return new("omega.absolute_cancel", "OMEGA", "Cancel scheduled goals", "spark ability absolute cancel", NexusCapability.Ability);
            yield return new("omega.absolute_stop_all", "OMEGA", "Cancel OMEGA operations", "spark ability absolute stop all", NexusCapability.Ability);
            yield return new("omega.absolute_clear", "OMEGA", "Clear pending goals", "spark ability absolute clear", NexusCapability.Ability);
            yield return new("omega.absolute_forget", "OMEGA", "Clear session history", "spark ability absolute forget", NexusCapability.Ability);
            yield return new("omega.absolute_native_plan", "OMEGA", "ABSOLUTE native / Plan", "spark ability absolute native plan", NexusCapability.Ability);
            yield return new("omega.absolute_native_approve", "OMEGA", "ABSOLUTE native / Approve", "spark ability absolute native approve", NexusCapability.Ability);
            yield return new("omega.absolute_native_status", "OMEGA", "ABSOLUTE native / Status", "spark ability absolute native status", NexusCapability.Ability);
            yield return new("omega.absolute_native_cancel", "OMEGA", "ABSOLUTE native / Cancel", "spark ability absolute native cancel", NexusCapability.Ability);
            yield return new("omega.absolute_self_test", "OMEGA", "ABSOLUTE self-test", "spark ability absolute self test", NexusCapability.Ability);
            yield return new("omega.deconstruct", "OMEGA", "Quantum deconstruction / Projection", "spark ability deconstruct", NexusCapability.Ability);
            yield return new("omega.telekinesis_preview", "OMEGA", "Telekinesis / Isolated preview", "spark ability telekinesis preview", NexusCapability.Ability);
            yield return new("omega.manifest_tool", "OMEGA", "Optical pointer / Visual", "spark ability manifest tool", NexusCapability.Ability);
            yield return new("omega.guardian", "OMEGA", "Guardian / Safety snapshot", "spark ability guardian", NexusCapability.Ability);
            yield return new("omega.memory", "OMEGA", "Quantum memory / Historical", "spark ability memory", NexusCapability.Ability);
            yield return new("omega.memory_save", "OMEGA", "Save latest observation locally", "spark ability memory save", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.memory_clear", "OMEGA", "Clear saved observation", "spark ability memory clear", NexusCapability.Ability, approval: NexusApproval.Confirm);
            yield return new("omega.cancel", "OMEGA", "Cancel ability  /  Cleanup", "spark ability cancel", NexusCapability.Ability);
            yield return new("session.chapter", session, "Current chapter", "current chapter", ask, aliases: "which chapter|current campaign|explain the current mission|explain current mission");
            yield return new("session.catalog", session, "Campaign catalog coverage", "catalog coverage", ask);
            yield return new("session.level", session, "Look up a level", "catalog level {value}", ask, NexusParameter.Level);
            yield return new("session.stop", session, "Interrupt speech", "stop speaking", ask, aliases: "stop|wait|wait a second|wait stop speaking");
            yield return new("session.mute", session, "Mute microphone", "mute microphone", ask);
            yield return new("session.coach.on", session, "Enable proactive coaching", "turn proactive coaching on", ask);
            yield return new("session.coach.off", session, "Disable proactive coaching", "turn proactive coaching off", ask);
            yield return new("session.reset", session, "Reset optional personalization", "reset optional personalization", ask, approval: NexusApproval.Confirm);
        }
    }
}
