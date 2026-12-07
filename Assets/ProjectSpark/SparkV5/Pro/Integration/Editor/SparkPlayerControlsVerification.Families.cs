#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ProjectSpark.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static partial class SparkPlayerControlsVerification
    {
        private const string AdditionalFamilySource = Pro + "Editor/SparkPlayerControlsVerification.Families.cs";

        private static readonly Dictionary<string, string[]> AdditionalOperations = new(StringComparer.Ordinal)
        {
            ["omega-geometry"] = new[] { "scan", "barrier", "swarm", "ascension", "blueprint", "combo", "deconstruct", "telekinesis_preview", "manifest_tool", "patrol" },
            ["titan-sequence"] = new[] { "scan", "swarm", "investigate", "status", "clear" },
            ["electrical-timeline"] = new[] { "divider", "demo", "capture", "double", "half", "off", "resistor_double", "undo", "redo", "baseline", "compare", "status" },
            ["transcendence"] = new[] { "ac", "dc", "step", "report" },
            ["matrix"] = new[] { "import", "demo", "fork", "pick_1", "pick_2", "pick_3", "solve", "auto", "compare", "transfer", "clear" },
            ["creator-design"] = new[] { "divider", "led", "lowpass", "highpass", "compare", "pick1", "pick2", "pick3", "verify", "inventory", "report", "transfer" },
            ["spectrum-native-sweep"] = new[] { "auto", "survey" },
            ["sentinel-readback"] = new[] { "selected", "patrol" },
            ["supervisor-automatic-workflows"] = new[] { "run_inspect", "history", "construct" },
            ["field-manual"] = new[] { "plan", "open", "add", "next", "hold", "lift", "lower", "left", "right", "forward", "back", "rotate", "release", "close" },
            ["field-auto"] = new[] { "auto", "halt" },
            ["chronos-workspace"] = new[] { "capture", "record", "stop_record", "freeze", "first", "forward", "last", "rewind", "compare", "trail", "replay", "pause", "reverse", "status", "resume", "clear" },
            ["sentinel-monitor"] = new[] { "baseline", "zone_add", "zone_show", "zone_clear", "scan", "auto", "guard_on", "guard_off", "report", "history", "acknowledge", "stop", "clear", "status" },
            ["genesis-visualization"] = new[] { "holo", "multiverse", "demo" },
            ["matrix-generator"] = new[] { "holo", "cancel", "matrix", "status" },
            ["overlord-survey"] = new[] { "plan", "add", "remove" },
            ["prime-manual"] = new[] { "goal_design_lowpass_1000", "start", "next", "export", "reconstruct", "report", "clear" },
            ["prime-auto"] = new[] { "goal_demonstrate", "run", "pause", "resume", "cancel" },
            ["prime-planner"] = new[] { "goal_diagnose", "goal_experiment", "remove", "plan", "recommend" },
            ["model-research"] = new[] { "design", "research", "mission" },
            ["absolute-scheduler"] = new[] { "manual", "assisted", "forget" },
            ["absolute-auto"] = new[] { "automatic" },
            ["absolute-readback"] = new[] { "recommend", "recover", "stop_all" },
            ["creator-auto"] = new[] { "auto" },
            ["supervisor-manual-workflows"] = new[] { "supervisor_inspect", "supervisor_next", "warp_clear", "workflow_clear", "workflow_inspect" },
            ["recovery-ownership"] = new[] { "workflow_construct", "workflow_next", "recovery_inspect", "recovery_construct" },
            ["omega-inspection-controls"] = new[] { "plan", "investigate", "status", "cancel", "electrical", "inspect_mission", "guardian" },
            ["fusion-diagnostics"] = new[] { "apollo", "auto_diagnose", "phoenix", "auto_recover", "aegis", "auto_safety", "prometheus", "auto_design" },
            ["fusion-survey"] = new[] { "phantom", "auto_survey" },
            ["teacher-session"] = new[] { "lesson", "pause", "resume", "answer", "next", "stop" },
            ["warp-native-routes"] = new[] { "plan", "portal", "selected", "bookmark", "auto", "hover", "return" }
        };

        private static string OperationFor(string family, string id) => family switch
        {
            "omega-geometry" => id.Substring("omega.".Length),
            "electrical-timeline" when id.StartsWith("omega.chronos_lab_", StringComparison.Ordinal) =>
                id.Substring("omega.chronos_lab_".Length),
            "matrix" => id.Substring("omega.matrix_".Length),
            "supervisor-automatic-workflows" => id.Substring("omega.supervisor_".Length),
            "chronos-workspace" => id.Substring("omega.chronos_".Length),
            "sentinel-monitor" => id.Substring("omega.sentinel_".Length),
            "prime-manual" or "prime-auto" or "prime-planner" => id.Substring("omega.prime_".Length),
            "fusion-diagnostics" or "fusion-survey" => id.Substring("omega.fusion_".Length),
            "teacher-session" => id.Substring(id.LastIndexOf('.') + 1),
            "absolute-readback" => id.Substring("omega.absolute_".Length),
            "supervisor-manual-workflows" or "recovery-ownership" or "omega-inspection-controls" => id.Substring("omega.".Length),
            _ => LastOperation(id)
        };

        private static bool NeedsBoardSelection(string family) =>
            family is "omega-geometry" or "titan-sequence" or "spectrum-native-sweep" or "sentinel-readback" or "supervisor-automatic-workflows" or
                "field-manual" or "field-auto" or "chronos-workspace" or "sentinel-monitor" or "overlord-survey" or "prime-planner" or
                "supervisor-manual-workflows" or "recovery-ownership" or "omega-inspection-controls" or "absolute-readback" or
                "fusion-diagnostics" or "fusion-survey" or "warp-native-routes";

        private static async Task<Func<string, Task<string>>> PrepareAdditional(RouteCase recipe,
            SparkSuperAbilityDirector director, SparkProExecutive spark, LevelGamePlayManager manager,
            Func<string, Task<string>> send)
        {
            string action = recipe.Expected;
            var target = spark.ActiveSelectionController.SelectedObject;
            switch (recipe.Family)
            {
                case "fusion-diagnostics":
                case "fusion-survey":
                    return await PrepareFusionOutcome(action, spark, director, manager, send);
                case "teacher-session":
                    return await PrepareGuidedLesson(action, spark, send);
                case "warp-native-routes":
                    return await PrepareNativeFlightOutcome(action, spark, director, send);
                case "field-manual":
                case "field-auto":
                case "chronos-workspace":
                    return await PrepareProxyWorkspace(recipe, director, spark, send);
                case "sentinel-monitor":
                    return await PrepareSurveillance(action, director, manager, target.transform, send);
                case "genesis-visualization":
                case "matrix-generator":
                    return await PrepareModelProjection(recipe, director, send);
                case "overlord-survey":
                    return await PrepareFleetRoster(action, director, target.transform, send);
                case "prime-manual":
                case "prime-auto":
                case "prime-planner":
                    return await PreparePrimePlan(action, director, manager, send);
                case "model-research":
                    return await PrepareNumericalResearch(action, director, manager, send);
                case "absolute-scheduler":
                case "absolute-auto":
                case "absolute-readback":
                    return await PrepareSchedulerPolicy(action, director, spark, manager, send);
                case "supervisor-manual-workflows":
                case "recovery-ownership":
                    return await PrepareOwnedReview(action, director, spark, manager, send);
                case "omega-inspection-controls":
                    return await PrepareInspectionControl(action, director, spark, manager, send);
                case "creator-auto":
                {
                    var before = Observe<SparkCreatorDesign.Design>(director, "creatorDesign");
                    return reply =>
                    {
                        var design = Observe<SparkCreatorDesign.Design>(director, "creatorDesign");
                        Require(design?.Kind == "divider" && !ReferenceEquals(design, before) && design.Options.Count == 3 &&
                            Observe<int>(director, "creatorChoice") == 0 && design.Options.All(CandidateMatches) &&
                            design.Options[0].Error <= design.Options[1].Error && Contains(reply, "verified against TRANSCENDENCE"),
                            "The automatic design did not pick and independently check the best isolated divider candidate.");
                        return Task.FromResult("CREATOR selected and verified the best isolated divider from three evaluated designs.");
                    };
                }
                case "omega-geometry":
                {
                    string mode = action switch
                    {
                        "combo" => "inspect combo",
                        "telekinesis_preview" => "telekinesis preview",
                        "manifest_tool" => "manifest tool",
                        _ => action
                    };
                    bool quantum = action is "deconstruct" or "telekinesis_preview" or "manifest_tool" or "patrol";
                    string drawing = (quantum ? "Spark QUANTUM - " : "Spark OMEGA - ") + mode;
                    int lines = action switch { "ascension" => 6, "barrier" => 4, "scan" or "combo" => 3,
                        "swarm" or "manifest_tool" or "patrol" => 2, _ => 1 };
                    Vector3 origin = target.transform.position;
                    return async _ =>
                    {
                        try
                        {
                            Require(Observe<Coroutine>(director, "effect") != null && Observe<string>(director, "activeMode") == mode,
                                "The selected scene projection did not acquire its visual owner.");
                            await Wait(() => Observe<GameObject>(director, "visual") is GameObject visual && visual &&
                                visual.name == drawing && visual.GetComponentsInChildren<LineRenderer>().Count(line => line.positionCount > 1) >= lines &&
                                visual.GetComponentsInChildren<Collider>().All(collider => !collider.enabled) &&
                                target.transform.position == origin, "actual scene projection for " + mode, 5f);
                        }
                        finally { await send("omega.cancel"); }
                        Require(!director.OmegaVisualActive && target.transform.position == origin,
                            "Geometry cancellation left an effect or displaced the authored part.");
                        return $"{drawing} rendered and released the live selected part.";
                    };
                }
                case "titan-sequence":
                {
                    var jobs = Observe<Queue<string>>(director, "jobs");
                    if (jobs.Count != 0) await send("omega.queue_clear");
                    if (action is "status" or "clear")
                        foreach (string item in new[] { "scan", "swarm" }) await send("omega.queue_" + item);
                    var previous = jobs.ToArray();
                    string expectedJob = action == "investigate"
                        ? (target.GetComponentsInChildren<Renderer>().Count(renderer => renderer.enabled &&
                            renderer is not (LineRenderer or ParticleSystemRenderer)) > 4 ? "inspect combo" : "scan")
                        : action;
                    return reply =>
                    {
                        bool outcome = action switch
                        {
                            "clear" => previous.Length == 2 && jobs.Count == 0 && Observe<Coroutine>(director, "queueRunner") == null,
                            "status" => previous.Length == 2 && jobs.SequenceEqual(previous) && Contains(reply, string.Join(" > ", previous)),
                            _ => jobs.Count == 1 && jobs.Peek() == expectedJob
                        };
                        Require(outcome, "TITAN did not report or change the actual queue as requested.");
                        return Task.FromResult($"TITAN {action} verified on {target.name}; jobs {string.Join(", ", jobs)}.");
                    };
                }
                case "electrical-timeline":
                    return await PrepareTimeline(action, director, send);
                case "transcendence":
                {
                    if (action == "report") await send("omega.trans_step");
                    var previous = Observe<SparkTranscendenceModels.Model>(director, "transLast");
                    return reply =>
                    {
                        var model = Observe<SparkTranscendenceModels.Model>(director, "transLast");
                        Require(model != null, "TRANSCENDENCE produced no stored isolated model.");
                        bool valid = action switch
                        {
                            "ac" => model.Kind == "ac" && model.A.Length == 49 &&
                                NearReading(model.A.Last(), -10 * Math.Log10(1 + Math.Pow(200 * Math.PI, 2))) &&
                                NearReading(model.B.Last(), -Math.Atan(200 * Math.PI) * 180 / Math.PI),
                            "dc" => model.Kind == "dc" && NearReading(model.B[0], 4.3 / 331) &&
                                NearReading(model.A[0], .7 + 4.3 / 331),
                            "step" => model.Kind == "step" && model.A.Length == 121 &&
                                model.A.Zip(model.A.Skip(1), (a, b) => a < b).All(rises => rises) &&
                                Math.Abs(model.A.Last() - 5 * (1 - Math.Exp(-10))) <= .00015,
                            _ => ReferenceEquals(model, previous) && Contains(reply, "power residual checks passed")
                        };
                        Require(valid && (action == "report" || !ReferenceEquals(model, previous)),
                            "The stored model did not match its independent circuit reference.");
                        return Task.FromResult($"{model.Kind} numerical result verified with {model.A.Length} samples.");
                    };
                }
                case "matrix":
                    return await PrepareWorlds(action, director, send);
                case "creator-design":
                    return await PrepareCreator(action, director, manager, send);
                case "spectrum-native-sweep":
                {
                    int solve = manager.ElectricalSolver.CompletedSolveRevision;
                    return async _ =>
                    {
                        try
                        {
                            object snapshot = Observe<object>(director, "spectrumLast");
                            Require(snapshot != null && Observe<int>(snapshot, "Solve") == solve &&
                                Observe<bool>(snapshot, "All") == (action == "survey") &&
                                Observe<Transform>(snapshot, "Selection") == target.transform &&
                                Observe<IList>(snapshot, "Samples").Count > 0, "Sweep did not use the current selection and live solve.");
                            foreach (string layer in new[] { "voltage", "current", "power", "thermal" })
                                await Wait(() => Observe<GameObject>(director, "visual") is GameObject visual && visual &&
                                    visual.name == "SPECTRUM / " + layer && visual.GetComponentsInChildren<LineRenderer>().Any(line => line.positionCount > 1),
                                    "native " + layer + " phase", 6f);
                            await Wait(() => !Observe<bool>(director, "SpectrumActive") && director.TitanStage == "COMPLETED",
                                "automatic sweep completed", 8f);
                        }
                        finally { if (Observe<bool>(director, "SpectrumActive")) await send("omega.spectrum_cancel"); }
                        return $"SPECTRUM {action} rendered four layers at solve {solve} and released ownership.";
                    };
                }
                case "sentinel-readback":
                {
                    var resistor = target.GetComponentInParent<SparkResistor>();
                    Require(resistor, "SENTINEL needs an authored resistor.");
                    var reading = resistor.ElectricalState;
                    return async reply =>
                    {
                        if (action == "selected")
                            Require(Contains(reply, FormattableString.Invariant(
                                $"{resistor.name}: {reading.Voltage:G6} V, {reading.Current:G6} A, {reading.Power:G6} W")) &&
                                Contains(reply, "solve " + manager.LastEvaluatedSolveRevision),
                                "SENTINEL readback diverged from the native resistor state.");
                        else
                        {
                            try
                            {
                                await Wait(() => Observe<bool>(director, "SentinelRunning") &&
                                    Observe<IDictionary>(director, "sentinelBaseline").Count > 0 &&
                                    Observe<int>(director, "sentinelScans") > 0, "first passive surveillance scan", 7f);
                            }
                            finally { await send("omega.sentinel_stop"); }
                            Require(!Observe<bool>(director, "SentinelRunning"), "SENTINEL kept surveillance after Stop.");
                        }
                        return $"SENTINEL {action} verified on the authored board.";
                    };
                }
                case "supervisor-automatic-workflows":
                {
                    var hub = spark.GetComponent<SparkEngineeringControlHub>();
                    var flight = spark.GetComponent<SparkV5FlightController>();
                    var arms = spark.GetComponent<SparkTelescopicArms>();
                    await send("omega.warp_clear");
                    await send("omega.workflow_clear");
                    if (action == "history") await send("omega.supervisor_run_inspect");
                    var mode = hub.PlayerMode;
                    int preferences = hub.ModeAcknowledgement;
                    return async reply =>
                    {
                        try
                        {
                            var workflow = Observe<object>(director, "intelligenceWorkflow");
                            Require(hub.Mode == mode && hub.PlayerMode == mode && hub.ModeAcknowledgement == preferences &&
                                !hub.IsExecuting && flight && !flight.IsFlying && !flight.IsMoving && arms && arms.AreOriginalArmsResting,
                                "Supervisor did not restore the player preference or acquired physical ownership during a preview.");
                            if (action == "run_inspect")
                                Require(mode != SparkEngineeringControlHub.OperatingMode.Auto && Contains(reply, "SUPERVISOR | INSPECT | Auto") &&
                                    Contains(reply, "WORKFLOW PREVIEW HANDOFF 2/2") && workflow == null &&
                                    Observe<object>(director, "warpPlan") != null, "Supervisor did not scope Automatic to a validated inspection preview.");
                            else if (action == "history")
                                Require(Contains(reply, "Historical decisions only") && Contains(reply, "WORKFLOW PREVIEW HANDOFF 2/2"),
                                    "Supervisor did not retain the validated preview decision.");
                            else Require(workflow != null && Observe<string>(workflow, "Goal") == "construct" &&
                                Observe<object>(director, "warpPlan") == null, "Supervisor failed to stage a construction goal without native dispatch.");
                        }
                        finally
                        {
                            await send("omega.warp_clear");
                            await send("omega.workflow_clear");
                        }
                        return $"Supervisor {action} verified and preserved the {mode} preference and player ownership.";
                    };
                }
                default:
                    throw new InvalidOperationException("No observation contract for " + recipe.Family);
            }
        }

        private static async Task<Func<string, Task<string>>> PrepareTimeline(string action,
            SparkSuperAbilityDirector director, Func<string, Task<string>> send)
        {
            var timeline = Observe<object>(director, "chronosLab");
            if (action == "capture") await send("omega.genesis_divider");
            if (action is not ("demo" or "capture" or "divider"))
            {
                string prerequisite = Observe<int>(timeline, "Count") == 0 ? "demo" : "baseline";
                await send("omega.chronos_lab_" + prerequisite);
            }
            object baseline = Observe<object>(timeline, "Baseline");
            double voltsAtBaseline = baseline == null ? 0d : Observe<double>(baseline, "Output");
            double ampsAtBaseline = baseline == null ? 0d : Observe<double>(baseline, "Current");
            if (action is "undo" or "redo" or "baseline" or "compare") await send("omega.chronos_lab_double");
            if (action == "redo") await send("omega.chronos_lab_undo");
            object current = Observe<object>(timeline, "Current");
            int cursor = Observe<int>(timeline, "Cursor");
            double resistorRatio = 0;
            if (action == "resistor_double")
            {
                var terms = Observe<string>(baseline, "Command").Split(' ');
                Require(terms.Length == 5 && terms[1] == "divider", "The authored CHRONOS fixture needs a two-resistor divider.");
                double r1 = double.Parse(terms[3], System.Globalization.CultureInfo.InvariantCulture);
                double r2 = double.Parse(terms[4], System.Globalization.CultureInfo.InvariantCulture);
                resistorRatio = (r1 + r2) / (2 * r1 + r2);
            }
            return reply =>
            {
                if (action == "divider")
                {
                    Require(director.GenesisPreview(director.GenesisModelCommand, out var model, out _) &&
                        model.Kind == "divider" && NearReading(model.Output, 2.9375) && NearReading(model.Current, .00625),
                        "GENESIS did not solve the default voltage divider.");
                    return Task.FromResult("Isolated 5 V divider measured 2.9375 V, 6.25 mA.");
                }
                var frame = Observe<object>(timeline, "Current");
                Require(frame != null, "CHRONOS stored no current electrical frame.");
                double voltage = Observe<double>(frame, "Output"), amps = Observe<double>(frame, "Current");
                int position = Observe<int>(timeline, "Cursor");
                bool matches = action switch
                {
                    "demo" => Changed(2.5, .0025),
                    "capture" => Changed(2.9375, .00625),
                    "double" => Changed(voltsAtBaseline * 2, ampsAtBaseline * 2),
                    "half" => Changed(voltsAtBaseline / 2, ampsAtBaseline / 2),
                    "off" => Changed(0, 0),
                    "resistor_double" => Changed(voltsAtBaseline * resistorRatio, ampsAtBaseline * resistorRatio),
                    "undo" => position == cursor - 1 && NearReading(voltage, voltsAtBaseline),
                    "redo" => position == cursor + 1 && NearReading(voltage, voltsAtBaseline * 2),
                    "baseline" => position == 0 && ReferenceEquals(frame, baseline),
                    "compare" => position == cursor && ReferenceEquals(frame, current) &&
                        Contains(reply, FormattableString.Invariant($"Vout {voltage - Observe<double>(baseline, "Output"):G8} V")),
                    _ => position == cursor && ReferenceEquals(frame, current) &&
                        Contains(reply, $"frame {position + 1}/{Observe<int>(timeline, "Count")}")
                };
                Require(matches, "The actual electrical frame or timeline cursor diverged from the expected result.");
                return Task.FromResult(FormattableString.Invariant($"CHRONOS {action}: frame {position + 1}, {voltage:G8} V, {amps:G8} A."));

                bool Changed(double expectedVoltage, double expectedAmps) => !ReferenceEquals(frame, current) &&
                    NearReading(voltage, expectedVoltage) && NearReading(amps, expectedAmps);
            };
        }

        private static async Task<Func<string, Task<string>>> PrepareWorlds(string action,
            SparkSuperAbilityDirector director, Func<string, Task<string>> send)
        {
            await send("omega.matrix_clear");
            if (action == "import") await send("omega.trans_dc");
            else if (action != "demo") await send("omega.matrix_demo");
            if (action is "pick_1" or "pick_2" or "pick_3" or "compare" or "transfer")
                await send("omega.matrix_auto");
            var worlds = Observe<Array>(director, "matrixWorlds");
            SparkTranscendenceModels.Model Model(int index) => worlds.GetValue(index) is object world
                ? Observe<SparkTranscendenceModels.Model>(world, "Model") : null;
            var previous = Model(Observe<int>(director, "matrixSelected"));
            return reply =>
            {
                int selected = Observe<int>(director, "matrixSelected");
                var model = Model(selected);
                bool valid = action switch
                {
                    "import" => model?.Kind == "dc" && NearReading(model.A[0], .7 + 4.3 / 331),
                    "demo" => model?.Kind == "ac" && model.A.Length == 49,
                    "fork" => selected == 1 && model != null && !ReferenceEquals(model, previous) && model.A.SequenceEqual(previous.A),
                    "solve" => model != null && !ReferenceEquals(model, previous) && model.A.SequenceEqual(previous.A),
                    "auto" => selected == 1 && Enumerable.Range(0, 3).All(i => Model(i)?.Kind == "ac") &&
                        Model(0).A.Last() > Model(1).A.Last() && Model(1).A.Last() > Model(2).A.Last(),
                    "compare" => ReferenceEquals(model, previous) && Contains(reply, "Aligned output/sample axis"),
                    "transfer" => Observe<SparkTranscendenceModels.Model>(director, "transLast") is { } copy &&
                        !ReferenceEquals(copy, previous) && copy.Command == previous.Command && copy.A.SequenceEqual(previous.A),
                    "clear" => selected == 0 && worlds.Cast<object>().All(world => world == null),
                    _ => selected == action[action.Length - 1] - '1' && model?.Kind == "ac"
                };
                Require(valid, "The isolated MATRIX worlds did not reflect the player action.");
                return Task.FromResult($"MATRIX {action}: selected world {selected + 1}, {worlds.Cast<object>().Count(world => world != null)} active models.");
            };
        }

        private static async Task<Func<string, Task<string>>> PrepareCreator(string action,
            SparkSuperAbilityDirector director, LevelGamePlayManager manager, Func<string, Task<string>> send)
        {
            bool creates = action is "divider" or "led" or "lowpass" or "highpass";
            if (!creates) await send("omega.creator_divider");
            if (action is "verify" or "report" or "inventory" or "transfer") await send("omega.creator_pick3");
            var previous = Observe<SparkCreatorDesign.Design>(director, "creatorDesign");
            return reply =>
            {
                var design = Observe<SparkCreatorDesign.Design>(director, "creatorDesign");
                int rank = Observe<int>(director, "creatorChoice");
                Require(design?.Options.Count == 3, "CREATOR did not have three evaluated models.");
                if (creates)
                {
                    Require(design.Kind == action && rank == -1 && !ReferenceEquals(design, previous) &&
                        design.Options.All(CandidateMatches) && design.Options[0].Error <= design.Options[1].Error &&
                        design.Options[1].Error <= design.Options[2].Error, "The ranked models disagree with their independent calculations.");
                }
                else
                {
                    Require(ReferenceEquals(design, previous), "CREATOR replaced the active design during an inspection.");
                    var choice = design.Options[rank < 0 ? 0 : rank];
                    int Count(double ohms) => manager.LayoutLoader.ActiveLayout.GetComponentsInChildren<SparkResistor>()
                        .Count(part => part.ElectricalEnabled && NearReading(part.ResistanceOhms, ohms));
                    bool valid = action switch
                    {
                        "compare" => rank == -1 && design.Options.All(option => Contains(reply, option.Parts)),
                        "verify" => rank == 2 && CandidateMatches(choice) && Contains(reply, "agreement PASS"),
                        "inventory" => rank == 2 && Contains(reply, $"R1 {Count(choice.R1)}; R2 {Count(choice.R2)}"),
                        "report" => rank == 2 && Contains(reply, choice.Command),
                        "transfer" => Observe<SparkTranscendenceModels.Model>(director, "transLast") is { } model &&
                            model.Command == choice.Command && NearReading(model.A[0], choice.Actual) && NearReading(model.B[0], choice.Current),
                        _ => rank == action[action.Length - 1] - '1' && Contains(reply, choice.Parts)
                    };
                    Require(valid, "CREATOR did not preserve or use the selected candidate as requested.");
                }
                return Task.FromResult($"CREATOR {action} verified in the {design.Kind} design.");
            };
        }

        private static bool CandidateMatches(SparkCreatorDesign.Candidate candidate)
        {
            double expected = candidate.Kind switch
            {
                "divider" => 5 / (1 + candidate.R1 / candidate.R2 + candidate.R1 / 10000),
                "led" => 3000 / (candidate.R1 + 1),
                _ => 1 / (2 * Math.PI * candidate.R1 *
                    double.Parse(candidate.Command.Split(' ').Single(term => term.StartsWith("c,", StringComparison.Ordinal))
                        .Split(',')[3], System.Globalization.CultureInfo.InvariantCulture) * 1e-6)
            };
            return NearReading(candidate.Actual, expected) && NearReading(candidate.Error, Math.Abs(expected - candidate.Target) / candidate.Target);
        }

        private static async Task<Func<string, Task<string>>> PrepareProxyWorkspace(RouteCase recipe,
            SparkSuperAbilityDirector director, SparkProExecutive spark, Func<string, Task<string>> send)
        {
            string action = recipe.Expected;
            var source = spark.ActiveSelectionController.SelectedObject.transform;
            Vector3 sourcePosition = source.position;
            Quaternion sourceRotation = source.rotation;
            bool Live() => Observe<Coroutine>(director, "fieldRoutine") != null;
            bool Unmoved() => source && source.position == sourcePosition && source.rotation == sourceRotation;
            var parts = Observe<IList>(director, "fieldParts");
            int Index() => Observe<int>(director, "fieldIndex");
            object Part() => parts.Count != 0 ? parts[Index()] : null;
            Rigidbody Body() => Observe<Rigidbody>(Part(), "Body");
            bool Proxy() => Part() != null && Body() && Live() && Body().gameObject.scene == Observe<Scene>(director, "fieldScene") &&
                Body().gameObject.scene != source.gameObject.scene;

            if (Live()) await send("omega.field_close");
            var unload = Observe<AsyncOperation>(director, "fieldUnload");
            if (unload != null) await Wait(() => unload.isDone, "isolated physics scene unload", 8f);
            bool temporal = recipe.Family == "chronos-workspace";
            try
            {
                if (temporal || action is not ("open" or "auto" or "plan")) await send("omega.field_open");
                if (temporal) return await PrepareTemporalReplay(action, director, Body, Unmoved, Close, send);
                Transform secondary = null;
                if (action is "add" or "next")
                {
                    Require(await SelectWorkbenchComponent(spark, Mouse.current, "switch"),
                        "The authored second component was not accessible through the Game View pointer.");
                    secondary = spark.ActiveSelectionController.SelectedObject.transform;
                    Require(secondary != source, "The active proxy and second source resolved to the same component.");
                    if (action == "next") await send("omega.field_add");
                }
                if (action == "halt") await send("omega.field_auto");
                if (action == "release" || FieldDelta(action) != Vector3.zero || action == "rotate") await send("omega.field_hold");
                if (Part() != null && action != "halt") Require(Proxy(), "Setup did not create an isolated Rigidbody.");
                Vector3 goal = Part() == null ? default : Observe<Vector3>(Part(), "Goal");
                float yaw = Part() == null ? 0 : Observe<float>(Part(), "Yaw");
                return async reply =>
                {
                    try
                    {
                        bool matched = action switch
                        {
                            "plan" => !Live() && parts.Count == 0 && Contains(reply, source.name),
                            "open" or "auto" => Proxy() && parts.Count == 1 && Observe<Transform>(Part(), "Source") == source,
                            "add" => Proxy() && parts.Count == 2 && Index() == 1 && Observe<Transform>(Part(), "Source") == secondary,
                            "next" => Proxy() && parts.Count == 2 && Index() == 0 && Observe<Transform>(Part(), "Source") == source,
                            "hold" => Proxy() && Observe<bool>(Part(), "Held"),
                            "release" or "halt" => Proxy() && !Observe<bool>(Part(), "Held") && !Observe<bool>(director, "fieldAuto"),
                            "close" => !Live() && parts.Count == 0 && !Observe<Scene>(director, "fieldScene").IsValid(),
                            "rotate" => Proxy() && Mathf.Abs(Mathf.DeltaAngle(yaw + 45f, Observe<float>(Part(), "Yaw"))) < .01f,
                            _ => Proxy() && Observe<bool>(Part(), "Held") &&
                                Vector3.Distance(Observe<Vector3>(Part(), "Goal"), ClampFieldGoal(goal + FieldDelta(action))) < .001f
                        };
                        Require(matched, "The current isolated Rigidbody, force target or workspace ownership did not match the action.");
                        if (action == "auto") await Wait(() => !Observe<bool>(director, "fieldAuto") &&
                            director.TitanStage == "FIELD FORMATION COMPLETE", "isolated formation settled", 52f);
                        else if (FieldDelta(action) != Vector3.zero)
                            await Wait(() => Vector3.Distance(Body().position, Observe<Vector3>(director, "fieldOrigin") +
                                Observe<Vector3>(Part(), "Goal")) < .045f, "isolated Rigidbody approaching the new goal", 6f);
                    }
                    finally { await Close(); }
                    return $"TELEKINETIC {action} verified on the isolated physics proxy of {source.name}.";
                };
            }
            catch (InvalidOperationException) { await Close(); throw; }

            async Task Close()
            {
                if (Live()) await send("omega.field_close");
                Require(!Live() && parts.Count == 0 && Unmoved(), "Isolated operation left ownership active or changed the authored component.");
            }
        }

        private static Vector3 FieldDelta(string action) => .08f * (action switch
        {
            "lift" => Vector3.up, "lower" => Vector3.down,
            "left" => Vector3.left, "right" => Vector3.right,
            "forward" => Vector3.forward, "back" => Vector3.back,
            _ => Vector3.zero
        });

        private static Vector3 ClampFieldGoal(Vector3 goal) => new(Mathf.Clamp(goal.x, -.32f, .32f),
            Mathf.Clamp(goal.y, .12f, .40f), Mathf.Clamp(goal.z, -.23f, .23f));

        private static async Task<Func<string, Task<string>>> PrepareTemporalReplay(string action, SparkSuperAbilityDirector director,
            Func<Rigidbody> body, Func<bool> sourceUnchanged, Func<Task> close, Func<string, Task<string>> send)
        {
            var frames = Observe<IList>(director, "chronosFrames");
            int Cursor() => Observe<int>(director, "chronosCursor");
            int Direction() => Observe<int>(director, "chronosDirection");
            bool Frozen() => Observe<bool>(director, "chronosFrozen");
            bool Recording() => Observe<bool>(director, "chronosRecording");
            Vector3 Pose(int frame) => Observe<Vector3>(Observe<Array>(frames[frame], "Bodies").GetValue(0), "Position");
            bool At(int frame) => Frozen() && Cursor() == frame && Vector3.Distance(body().position, Pose(frame)) < .001f;

            float timeScale = Time.timeScale;
            Require(body(), "CHRONOS needs a live isolated Rigidbody.");
            if (action != "capture") await send("omega.chronos_capture");
            if (action is not ("capture" or "record" or "freeze"))
            {
                await send("omega.chronos_record");
                await send("omega.field_lift");
                await Wait(() => frames.Count >= (action == "pause" ? 28 : 6) &&
                    Vector3.Distance(Pose(0), body().position) > .02f, "recording real proxy motion", 10f);
                if (action != "stop_record")
                {
                    await send("omega.chronos_stop_record");
                    await send("omega.chronos_freeze");
                }
            }
            if (action is "forward" or "resume") await send("omega.chronos_first");
            if (action == "last") await send("omega.chronos_first");
            if (action == "pause") await send("omega.chronos_replay");
            if (action == "clear") await send("omega.chronos_resume");
            int before = frames.Count, priorCursor = Cursor();
            return async reply =>
            {
                try
                {
                    bool matched = action switch
                    {
                        "capture" => frames.Count == 1 && Cursor() == 0 && Vector3.Distance(body().position, Pose(0)) < .025f,
                        "record" => Recording() && frames.Count > before,
                        "stop_record" => !Recording() && frames.Count > before && Cursor() == frames.Count - 1,
                        "freeze" => At(frames.Count - 1) && frames.Count > before,
                        "first" => At(0), "forward" => At(priorCursor + 1), "last" => At(before - 1), "rewind" => At(priorCursor - 1),
                        "compare" => At(priorCursor) && Contains(reply, $"displacement {Vector3.Distance(Pose(0), Pose(before - 1)):F3} m"),
                        "trail" => Observe<LineRenderer>(director, "chronosLine") is { } line && line && line.enabled &&
                            line.positionCount == before && line.GetPosition(before - 1) == Pose(before - 1),
                        "replay" => Frozen() && Direction() == 1,
                        "reverse" => Frozen() && Direction() == -1,
                        "pause" => Frozen() && Direction() == 0 && Cursor() < before - 1,
                        "status" => At(priorCursor) && Contains(reply, $"frames {before}/240 | cursor {priorCursor + 1}"),
                        "resume" => !Frozen() && frames.Count == 1 && Cursor() == 0,
                        _ => frames.Count == 0 && Cursor() == -1 && !Frozen()
                    };
                    Require(matched && (action != "clear" || before > 0) && Time.timeScale == timeScale && sourceUnchanged(),
                        "The authoritative temporal state, frame cursor or isolated body did not match the action.");
                    if (action is "replay" or "reverse")
                        await Wait(() => Direction() == 0 && At(action == "replay" ? before - 1 : 0), "playback reached its recorded endpoint", 10f);
                }
                finally { await close(); }
                return $"CHRONOS {action} verified against {before} preceding isolated physics frames.";
            };
        }

        private static async Task<Func<string, Task<string>>> PrepareSurveillance(string action, SparkSuperAbilityDirector director,
            LevelGamePlayManager manager, Transform selected, Func<string, Task<string>> send)
        {
            bool Running() => Observe<bool>(director, "SentinelRunning");
            bool Guard() => Observe<bool>(director, "sentinelGuard");
            int Scans() => Observe<int>(director, "sentinelScans");
            if (Running()) await send("omega.sentinel_stop");
            await send("omega.sentinel_clear");
            var baseline = Observe<IDictionary>(director, "sentinelBaseline");
            var zones = Observe<IList>(director, "sentinelZones");
            var history = Observe<Queue<string>>(director, "sentinelHistory");
            var root = manager.LayoutLoader.ActiveLayout.transform;
            if (action is "zone_show" or "zone_clear") await send("omega.sentinel_zone_add");
            if (action is "scan" or "report" or "history" or "clear") await send("omega.sentinel_baseline");
            if (action is "report" or "history") await send("omega.sentinel_scan");
            if (action is "guard_on" or "guard_off" or "stop" or "acknowledge" or "status")
            {
                await send("omega.sentinel_auto");
                await Wait(() => Scans() > 0, "passive surface surveillance samples the authored board", 7f);
            }
            if (action is "guard_off" or "stop") await send("omega.sentinel_guard_on");
            int before = Scans();
            return async reply =>
            {
                try
                {
                    if (action == "auto") await Wait(() => Running() && Scans() > before,
                        "automatic passive scan recorded real observations", 7f);
                    bool matched = action switch
                    {
                        "baseline" => baseline.Count > 1 && baseline.Values.Cast<object>().All(sample =>
                            Observe<Component>(sample, "Model") is { } model && model && model.transform.IsChildOf(root) &&
                            Vector3.Distance(Observe<Vector3>(sample, "Position"), root.InverseTransformPoint(model.transform.position)) < .001f),
                        "zone_add" => zones.Count == 1 && Observe<Vector3>(zones[0], "Center") == root.InverseTransformPoint(selected.position) &&
                            Mathf.Approximately(Observe<float>(zones[0], "Radius"), .25f),
                        "zone_show" => zones.Count == 1 && !Observe<bool>(director, "sentinelShow") && !Observe<GameObject>(director, "sentinelOverlay"),
                        "zone_clear" => zones.Count == 0 && !Observe<GameObject>(director, "sentinelOverlay"),
                        "scan" => Scans() == before + 1 && Observe<int>(director, "sentinelChecked") > 0 &&
                            Observe<int>(director, "sentinelTopology") == manager.CircuitSystem.TopologyVersion,
                        "auto" => Running() && baseline.Count > 0 && !Guard(),
                        "guard_on" => Running() && Guard(), "guard_off" => Running() && !Guard(),
                        "report" => Scans() > 0 && Contains(reply, $"Sweep {Scans()}"),
                        "history" => history.Count > 0 && history.All(entry => Contains(reply, entry)),
                        "acknowledge" => history.Count == 0 && Running() && baseline.Count > 0,
                        "stop" => !Running() && !Guard() && !Observe<GameObject>(director, "sentinelOverlay"),
                        "clear" => !Running() && baseline.Count == 0 && zones.Count == 0 && history.Count == 0 && Scans() == 0,
                        _ => Running() && Contains(reply, $"baseline {baseline.Count}") && Contains(reply, "AUTO ACTIVE")
                    };
                    Require(matched, "SENTINEL state did not match the requested observation, guard or cleanup.");
                }
                finally { if (Running()) await send("omega.sentinel_stop"); }
                return $"SENTINEL {action} verified against the active layout and released any passive scan owner.";
            };
        }

        private static async Task<Func<string, Task<string>>> PrepareModelProjection(RouteCase recipe,
            SparkSuperAbilityDirector director, Func<string, Task<string>> send)
        {
            string action = recipe.Expected;
            if (recipe.Family == "genesis-visualization")
            {
                await send("omega.genesis_divider");
                string baseline = director.GenesisModelCommand;
                int panels = action == "multiverse" ? 3 : 1;
                return async _ =>
                {
                    try
                    {
                        await Wait(() => Observe<GameObject>(director, "visual") is { } visual && visual &&
                            visual.transform.childCount == panels && visual.GetComponentsInChildren<LineRenderer>().Length >= panels,
                            "GENESIS renders the expected number of simulated circuit panels", 5f);
                        if (action == "demo") await Wait(() => director.TitanStage == "DEMO 2/3", "demonstration advances a simulation phase", 8f);
                        Require(director.GenesisModelCommand == baseline, "The hologram changed the current experiment.");
                    }
                    finally { await send("omega.cancel"); }
                    Require(!director.OmegaVisualActive, "The GENESIS visual owner did not release.");
                    return $"GENESIS {action} rendered {panels} panel(s) and preserved the isolated model.";
                };
            }
            await send("omega.matrix_clear");
            await send("omega.matrix_demo");
            await send("omega.matrix_fork");
            var worlds = Observe<Array>(director, "matrixWorlds");
            var before = worlds.Cast<object>().ToArray();
            var model = Observe<SparkTranscendenceModels.Model>(before[1], "Model");
            if (action == "cancel")
            {
                await send("omega.matrix_holo");
                await Wait(HasMatrixDrawing, "MATRIX draws both comparison models", 5f);
            }
            if (action == "status")
            {
                await send("omega.generator_matrix");
                await send("omega.generator_auto");
                await Wait(() => director.TitanStage == "GENERATOR ASSEMBLED", "MATRIX-derived GENERATOR finishes the projection", 8f);
            }
            return async reply =>
            {
                try
                {
                    if (action == "holo") await Wait(HasMatrixDrawing, "MATRIX draws both comparison models", 5f);
                    else if (action == "cancel") Require(!director.OmegaVisualActive, "MATRIX retained visual ownership after Cancel.");
                    else
                    {
                        var plan = Observe<object>(director, "generatorPlan");
                        Require(plan != null && Observe<string>(plan, "Command") == model.Command,
                            "GENERATOR did not use the selected MATRIX model.");
                        if (action == "status") Require(director.TitanStage == "GENERATOR ASSEMBLED" && Contains(reply, model.Command),
                            "GENERATOR status did not match the visible assembled comparison.");
                    }
                    Require(worlds.Cast<object>().SequenceEqual(before), "MATRIX lost its evaluated models during rendering or import.");
                }
                finally
                {
                    if (action == "holo") await send("omega.matrix_cancel");
                    if (action == "status") await send("omega.generator_cancel");
                }
                return $"MATRIX/GENERATOR {action} verified with two independently solved worlds.";
            };

            bool HasMatrixDrawing() => Observe<GameObject>(director, "visual") is { } drawing && drawing &&
                drawing.name == "MATRIX isolated comparison" && drawing.GetComponentsInChildren<LineRenderer>().Length >= 4;
        }

        private static async Task<Func<string, Task<string>>> PrepareFleetRoster(string action, SparkSuperAbilityDirector director,
            Transform selected, Func<string, Task<string>> send)
        {
            var targets = Observe<IList>(director, "overlordRoster");
            if (targets.Contains(selected)) await send("omega.overlord_remove");
            if (action == "remove") await send("omega.overlord_add");
            int count = targets.Count;
            return async reply =>
            {
                Require(!Observe<bool>(director, "OverlordActive") && (action switch
                {
                    "plan" => targets.Count == count && Contains(reply, "Drone 1"),
                    "add" => targets.Count == count + 1 && targets.Contains(selected),
                    _ => targets.Count == count - 1 && !targets.Contains(selected)
                }), "Fleet preview changed physical authority or failed to update its actual prospective roster.");
                if (action == "add") await send("omega.overlord_remove");
                return $"OVERLORD {action} verified its roster for {selected.name} with the fleet idle.";
            };
        }

        private static async Task<Func<string, Task<string>>> PreparePrimePlan(string action, SparkSuperAbilityDirector director,
            LevelGamePlayManager manager, Func<string, Task<string>> send)
        {
            bool Busy() => Observe<bool>(director, "PrimeBusy");
            int Index() => Observe<int>(director, "primeIndex");
            string Outcome() => Observe<string>(director, "primeOutcome");
            string[] Steps() => Observe<IList>(Observe<object>(director, "primePlan"), "Steps")
                .Cast<object>().Select(step => step.ToString()).ToArray();
            bool previous = director.KeepPrimeExperienceInSession;
            director.KeepPrimeExperienceInSession = true;
            try
            {
                await send("omega.prime_cancel");
                await send("omega.prime_clear");
                if (action is "plan" or "recommend") await send("omega.prime_goal_diagnose");
                else if (action == "run") await send("omega.prime_goal_demonstrate");
                else if (!action.StartsWith("goal_", StringComparison.Ordinal)) await send("omega.prime_goal_design_lowpass_1000");
                if (action is "next" or "cancel" or "pause" or "resume" or "export" or "reconstruct" or "report" or "clear" or "recommend")
                    await send("omega.prime_start");
                if (action == "resume") await send("omega.prime_pause");
                if (action is "export" or "reconstruct" or "report" or "clear")
                {
                    for (int step = 0; step < 3; step++) await send("omega.prime_next");
                    Require(Index() == 3 && Outcome() == "completed", "The three-step isolated design prerequisite did not finish.");
                }
                if (action == "recommend")
                {
                    await send("omega.prime_next");
                    var evidence = Observe<IList>(director, "primeEvidence");
                    Require(Index() == 1 && evidence.Count == 1 &&
                        Contains((string)evidence[0], $"Selected (native solve {manager.ElectricalSolver.CompletedSolveRevision})"),
                        "The advisory prerequisite did not verify the selected part on the current solve.");
                }
                var baseline = Observe<SparkTranscendenceModels.Model>(director, "primeModel");
                int cursor = Index();
                return async reply =>
                {
                    try
                    {
                        bool paused = Observe<bool>(director, "primePaused");
                        bool automatic = Observe<bool>(director, "primeAuto");
                        if (action == "run") await Wait(() => Index() > cursor, "PRIME automatic planner performed its first typed step", 7f);
                        bool valid = action switch
                        {
                            "goal_diagnose" => Steps().SequenceEqual(new[] { "Selected" }) && !Busy(),
                            "goal_experiment" => Steps().SequenceEqual(new[] { "Twin", "Variants", "Blueprint" }) && !Busy(),
                            "goal_design_lowpass_1000" => Steps().SequenceEqual(new[] { "Design", "Verify", "Blueprint" }) && Index() == 0,
                            "goal_demonstrate" => Steps().Length == 4 && Index() == 0,
                            "remove" => Steps().SequenceEqual(new[] { "Design", "Verify" }) && !Busy(),
                            "plan" => Steps().SequenceEqual(new[] { "Selected" }) && !Busy() && Contains(reply, "0/1"),
                            "recommend" => !Busy() && Outcome() == "completed" && Contains(reply, "Historical completed plans for this profile: 1/1"),
                            "start" => Busy() && !automatic && Index() == 0,
                            "next" => Busy() && Index() == 1 && Observe<object>(director, "primeDesign") != null,
                            "run" => automatic && Index() > cursor && Observe<IList>(director, "primeEvidence").Count > 0,
                            "pause" => Busy() && paused && Index() == cursor,
                            "resume" => Busy() && !paused && Index() == cursor,
                            "cancel" => !Busy() && Outcome() == "cancelled",
                            "clear" => !Busy() && Index() == 0 && Steps().Length == 0 && Observe<object>(director, "primeModel") == null,
                            "report" => !Busy() && Index() == 3 && Contains(reply, "Blueprint branches:") && Observe<Array>(director, "primeBlueprint").Length > 0,
                            "export" => baseline?.Kind == "ac" && Observe<SparkTranscendenceModels.Model>(director, "transLast") is { } export &&
                                export.Command == baseline.Command && !ReferenceEquals(export, baseline),
                            "reconstruct" => baseline != null && Observe<object>(director, "generatorPlan") is { } blueprint &&
                                Observe<string>(blueprint, "Command") == baseline.Command && !director.OmegaVisualActive,
                            _ => false
                        };
                        Require(valid, "The actual typed plan, model handoff or scheduler state did not match the player request.");
                    }
                    finally { await End(); }
                    return $"PRIME {action} verified with temporary session history and restored player ownership.";
                };
            }
            catch (InvalidOperationException) { await End(); throw; }

            async Task End()
            {
                try { if (Busy()) await send("omega.prime_cancel"); }
                finally { director.KeepPrimeExperienceInSession = previous; }
                Require(!Busy(), "PRIME kept the in-memory scheduler after cleanup.");
            }
        }

        private static async Task<Func<string, Task<string>>> PrepareNumericalResearch(string action, SparkSuperAbilityDirector director,
            LevelGamePlayManager manager, Func<string, Task<string>> send)
        {
            if (action != "design") await send("omega.trans_ac");
            var before = Observe<SparkTranscendenceModels.Model>(director, "transLast");
            return reply =>
            {
                var current = Observe<SparkTranscendenceModels.Model>(director, "transLast");
                Require(current?.Kind == "ac" && current.A.Length == 49, "The expected AC research model was missing.");
                var terms = current.Command.Split(' ');
                double ComponentValue(string prefix) => double.Parse(terms.Single(term => term.StartsWith(prefix, StringComparison.Ordinal))
                    .Split(',')[3], System.Globalization.CultureInfo.InvariantCulture);
                double cutoff = 1 / (2 * Math.PI * ComponentValue("r,") * ComponentValue("c,") * 1e-6);
                double ratio = Math.Pow(10, current.X[action == "design" ? 24 : 48]) / cutoff;
                bool valid = action switch
                {
                    "design" => !ReferenceEquals(current, before) && Math.Abs(cutoff - 1000) < 50 &&
                        Math.Abs(current.A[24] + 10 * Math.Log10(1 + ratio * ratio)) < .001 &&
                        Math.Abs(current.B[24] + Math.Atan(ratio) * 180 / Math.PI) < .01,
                    "research" => ReferenceEquals(current, before) && new[] { .5, 1, 2 }.All(factor =>
                        Contains(reply, FormattableString.Invariant($"{-10 * Math.Log10(1 + Math.Pow(ratio * factor, 2)):G6}"))),
                    _ => ReferenceEquals(current, before) && Contains(reply, $"Level {manager.ActiveLevel.LevelNumber}") &&
                        Contains(reply, $"evaluator passed {manager.SatisfiedTargetCount}")
                };
                Require(valid, "The isolated research or mission readback did not agree with its model and live evaluator.");
                return Task.FromResult($"TRANSCENDENCE {action} verified using the numerical AC model and current mission context.");
            };
        }

        private static async Task<Func<string, Task<string>>> PrepareSchedulerPolicy(string action,
            SparkSuperAbilityDirector director, SparkProExecutive spark, LevelGamePlayManager manager, Func<string, Task<string>> send)
        {
            var hub = spark.GetComponent<SparkEngineeringControlHub>();
            var arms = spark.GetComponent<SparkTelescopicArms>();
            var original = hub.Mode;
            int acknowledgement = hub.ModeAcknowledgement;
            var queue = Observe<IList>(director, "absoluteJobs");
            var history = Observe<Queue<string>>(director, "absoluteHistory");
            if (action == "forget") await send("omega.absolute_cancel");
            if (action == "stop_all") await send("omega.investigate");
            bool active = director.OmegaVisualActive;
            int completed = Observe<int>(director, "absoluteDone");
            return reply =>
            {
                bool valid = action switch
                {
                    "manual" or "assisted" or "automatic" =>
                        string.Equals(Observe<object>(director, "absoluteProfile").ToString(), action, StringComparison.OrdinalIgnoreCase) &&
                        Observe<Coroutine>(director, "absoluteRoutine") == null && queue.Count == 0,
                    "forget" => history.Count == 0 && completed == Observe<int>(director, "absoluteDone"),
                    "recommend" => spark.ActiveSelectionController.SelectedObject && manager.HasCurrentElectricalEvaluation &&
                        Contains(reply, "Suggested goal: diagnose selected") && Contains(reply, "Priority 3 = high"),
                    "recover" => Contains(reply, "Native busy: False") && arms && arms.AreOriginalArmsResting &&
                        Contains(reply, "Original arms resting: True"),
                    _ => active && !director.OmegaVisualActive && !Observe<bool>(director, "automatic") && !Observe<bool>(director, "assisted")
                };
                Require(valid && hub.Mode == original && hub.ModeAcknowledgement == acknowledgement && !hub.IsExecuting,
                    "ABSOLUTE did not apply its own scheduler/readback contract or changed engineering control.");
                return Task.FromResult($"ABSOLUTE {action}: verified scheduler policy while engineering control remained {original}.");
            };
        }

        private static async Task<Func<string, Task<string>>> PrepareOwnedReview(string action,
            SparkSuperAbilityDirector director, SparkProExecutive spark, LevelGamePlayManager manager, Func<string, Task<string>> send)
        {
            var flight = spark.GetComponent<SparkV5FlightController>();
            var arms = spark.GetComponent<SparkTelescopicArms>();
            Require(flight && arms && arms.AreOriginalArmsResting, "The original rig was not at rest for the review.");
            await send("omega.warp_clear");
            await send("omega.workflow_clear");
            if (action is "warp_clear" or "recovery_inspect" or "recovery_construct") await send("omega.warp_preview");
            if (action is "supervisor_next" or "workflow_clear") await send("omega.workflow_inspect");
            if (action == "workflow_next") await send("omega.workflow_construct");
            object previous = Observe<object>(director, "intelligenceWorkflow");
            object review = Observe<object>(director, "warpPlan");
            int ticket = flight.WarpTicket;
            return async reply =>
            {
                try
                {
                    var plan = Observe<object>(director, "intelligenceWorkflow");
                    var currentReview = Observe<object>(director, "warpPlan");
                    bool valid = action switch
                    {
                        "warp_clear" => review != null && currentReview == null,
                        "workflow_clear" => previous != null && plan == null && currentReview == null,
                        "supervisor_next" or "workflow_next" => previous != null && ReferenceEquals(plan, previous) && currentReview == null &&
                            Observe<object>(plan, "Diagnosis") is { } capture &&
                            Observe<int>(capture, "Topology") == manager.CircuitSystem.TopologyVersion,
                        "recovery_inspect" or "recovery_construct" => review != null && ReferenceEquals(review, currentReview) && plan == null &&
                            Contains(reply, "NATIVE_REVIEW_PENDING"),
                        _ => plan != null && previous == null && currentReview == null &&
                            Observe<string>(plan, "Goal") == (action == "workflow_construct" ? "construct" : "inspect") &&
                            Observe<object>(plan, "Diagnosis") == null && Contains(reply, "WORKFLOW PLAN ONLY")
                    };
                    Require(valid && flight.WarpTicket == ticket && !flight.IsFlying && !flight.IsMoving && arms.AreOriginalArmsResting,
                        "Planning or recovery changed a native review, solve revision or motion ownership outside its contract.");
                }
                finally
                {
                    await send("omega.warp_clear");
                    await send("omega.workflow_clear");
                }
                return $"{action} verified on the current authored level, with no physical dispatch.";
            };
        }

        private static async Task<Func<string, Task<string>>> PrepareInspectionControl(string action,
            SparkSuperAbilityDirector director, SparkProExecutive spark, LevelGamePlayManager manager, Func<string, Task<string>> send)
        {
            var target = spark.ActiveSelectionController.SelectedObject.transform;
            if (director.OmegaVisualActive) await send("omega.cancel");
            if (action is "status" or "cancel") await send("omega.investigate");
            bool ownedBefore = director.OmegaVisualActive;
            var advisor = spark.GetComponent<SparkEngineeringMissionAdvisor>();
            Vector3 original = target.position;
            return async reply =>
            {
                try
                {
                    bool valid = action switch
                    {
                        "plan" => !director.OmegaVisualActive && Contains(reply, "Target: " + target.name) && Contains(reply, "proposed:"),
                        "investigate" => !ownedBefore && director.OmegaVisualActive && Observe<bool>(director, "investigating") &&
                            Observe<Transform>(director, "activeTarget") == target,
                        "status" => ownedBefore && director.OmegaVisualActive && Contains(reply, "Mode " + director.OmegaMode),
                        "cancel" => ownedBefore && !director.OmegaVisualActive && !Observe<GameObject>(director, "visual"),
                        "electrical" => target.GetComponentInParent<SparkResistor>() is { } resistor && resistor &&
                            Contains(reply, resistor.name) && Contains(reply, "Solve revision " + manager.ElectricalSolver.CompletedSolveRevision),
                        "inspect_mission" => advisor && reply == advisor.LastReport &&
                            Contains(reply, $"Level {manager.ActiveLevel.LevelNumber} | Layout:"),
                        _ => Contains(reply, "warning: " + (spark.SuperAbilityWarning ? "ACTIVE" : "not reported")) &&
                            Contains(reply, "own visual: idle")
                    };
                    Require(valid && target.position == original, "The selected inspection state or authoritative readback did not match the request.");
                }
                finally { if (director.OmegaVisualActive) await send("omega.cancel"); }
                return $"OMEGA {action} verified for {target.name}, with the current circuit and visual ownership preserved.";
            };
        }

        private static T Observe<T>(object owner, string name)
        {
            const BindingFlags members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Require(owner != null, "No native state owner for " + name + ".");
            var type = owner.GetType();
            var field = type.GetField(name, members);
            if (field != null) return (T)field.GetValue(owner);
            var property = type.GetProperty(name, members);
            Require(property != null, "No native verification member " + name + " on " + type.Name + ".");
            return (T)property.GetValue(owner);
        }
    }
}
#endif
