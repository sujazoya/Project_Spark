#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using ProjectSpark.Gameplay;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static partial class SparkPlayerControlsVerification
    {
        private const string SmartEvidence = "Reports/Spark_Master_Completion/Evidence/Smart_Behavior_Cache.json";
        private const string CardEvidence = "Reports/Spark_Master_Completion/Evidence/Player_Action_Cards_";
        private const string TouchEvidence = CardEvidence + "Touch_Completion.tsv";
        private static readonly Dictionary<string, string[]> AuditedOperations = new(StringComparer.Ordinal)
        {
            ["diagnosis"] = new[] { "selected", "report", "plan", "verify", "auto", "graph", "clear" },
            ["live-observation-timeline"] = new[] { "capture", "compare", "timeline", "watch", "clear", "graph", "audit", "resistor" },
            ["spectrum-evidence"] = new[] { "capture", "report", "compare", "clear", "setup" },
            ["spectrum-geometry"] = new[] { "xray", "layers", "cancel" },
            ["spectrum-native-overlays"] = new[] { "voltage", "current", "power", "thermal", "plan", "dna" },
            ["generator-projection"] = new[] { "capture", "demo", "manifest", "next", "back", "assemble", "disassemble", "report", "cancel", "clear", "pause", "resume", "import" },
            ["generator-auto"] = new[] { "auto" },
            ["teaching-controls"] = new[] { "zoom", "isolate", "view", "hologram" },
            ["infinity-models"] = new[] { "rc", "rcdecay", "rl", "rldecay", "diode", "led", "bjt", "research", "network" },
            ["genesis-network"] = new[] { "series", "parallel", "bridge", "design", "sweep", "history", "clear" }
        };

        private static IEnumerable<RouteCase> DeriveExecutionCases(
            IReadOnlyDictionary<string, NexusCommand> catalog, IEnumerable<string> authoredCases)
        {
            if (!File.Exists(SmartEvidence)) yield break;
            var data = JObject.Parse(File.ReadAllText(SmartEvidence));
            var authored = new HashSet<string>(authoredCases, StringComparer.Ordinal);
            string additionalRevision = DigestFile(AdditionalFamilySource);
            string nativeRevision = DigestFile(NativeOutcomeSource);
            foreach (var pair in AuditedOperations.Concat(AdditionalOperations))
            {
                var batch = data["batches"]?[pair.Key];
                if ((string)batch?["status"] != "passed" ||
                    !JToken.DeepEquals(batch["revision"], data["revisions"]?[pair.Key]) ||
                    !((string)batch["context"] ?? "").StartsWith("Level 21,", StringComparison.Ordinal))
                    continue;
                string revision = (string)batch["revision"]["key"];
                foreach (var row in batch["steps"])
                {
                    string id = (string)row["id"];
                    string operation = OperationFor(pair.Key, id);
                    if ((bool?)row["passed"] != true || !catalog.TryGetValue(id, out var command) || authored.Contains(id) ||
                        (command.Capability != NexusCapability.Ability || command.Parameter != NexusParameter.None) && pair.Key != "teacher-session" ||
                        command.RequiresPlayerConfirmation != IsIsolatedConfirmation(id) ||
                        command.ExecutionMode != NexusMode.Retain && id != "omega.supervisor_run_inspect" ||
                        !pair.Value.Contains(operation))
                        continue;
                    bool selected = pair.Key is "live-observation-timeline" or "spectrum-geometry" or "spectrum-native-overlays" ||
                        id is "omega.phoenix_selected" or "omega.generator_capture" || NeedsBoardSelection(pair.Key);
                    string input = id switch { "teach.lesson" => "level 21", "teach.answer" => "the capacitor stores charge", _ => "" };
                    authored.Add(id);
                    yield return new RouteCase(id, operation, ResultKind.Derived, Selected: selected, value: input)
                    {
                        Family = pair.Key,
                        SmartRevision = pair.Key is "fusion-diagnostics" or "fusion-survey" or "teacher-session" or "warp-native-routes"
                            ? revision + ":" + nativeRevision
                            : AdditionalOperations.ContainsKey(pair.Key) ? revision + ":" + additionalRevision : revision
                    };
                }
            }
            foreach (var recipe in DeriveContinuationCases(data, catalog, authored)) yield return recipe;
        }

        private static string LastOperation(string id) => id.Substring(id.LastIndexOf('_') + 1);

        private static async Task<Func<string, Task<string>>> PrepareDerived(RouteCase recipe, SparkProExecutive spark,
            LevelGamePlayManager manager, Func<string, Task<string>> send)
        {
            var director = spark.GetComponent<SparkSuperAbilityDirector>();
            Require(director, "The live ability owner is missing.");
            if (recipe.Family.StartsWith("continuation:", StringComparison.Ordinal))
                return await PrepareContinuation(recipe, spark, director, manager, send);
            string operation = recipe.Expected;
            int topology = manager.CircuitSystem.TopologyVersion;
            int solve = manager.ElectricalSolver.CompletedSolveRevision;
            var layout = manager.LayoutLoader.ActiveLayout.transform;
            var selected = spark.ActiveSelectionController.SelectedObject;
            switch (recipe.Family)
            {
                case "diagnosis":
                {
                    if (operation is "report" or "plan" or "verify" or "clear")
                        await send("omega.phoenix_auto");
                    object before = ReadState(director, "phoenixLast");
                    return async reply =>
                    {
                        object record = ReadState(director, "phoenixLast");
                        var history = (IList)ReadState(director, "phoenixHistory");
                        if (operation == "clear")
                        {
                            Require(before != null && record == null && history.Count == 0, "PHOENIX retained diagnostic evidence.");
                            return "Fresh diagnostic state cleared.";
                        }
                        Require(record != null && (int)ReadState(record, "Topology") == topology &&
                            (int)ReadState(record, "Solve") == solve && history.Contains(record),
                            "The native diagnostic record did not match the live circuit.");
                        if (operation is "report" or "plan")
                            Require(ReferenceEquals(record, before) && Contains(reply, "PHOENIX"), "The readback lost its original diagnostic record.");
                        else Require(!ReferenceEquals(record, before) && (operation == "graph" || (int)ReadState(record, "Checked") > 0),
                            "No new native diagnostic snapshot was captured.");
                        if (operation == "selected")
                            Require((Transform)ReadState(record, "Target") == selected.transform, "Diagnostic target did not match the clicked part.");
                        if (operation == "graph")
                            Require((bool)ReadState(record, "GraphOnly"), "The graph check did not capture graph-only evidence.");
                        await Task.CompletedTask;
                        return $"PHOENIX {operation} verified at topology {topology}, solve {solve}.";
                    };
                }
                case "live-observation-timeline":
                {
                    if (operation is "timeline" or "compare" or "graph" or "clear") await send("omega.observe_capture");
                    if (operation == "compare") await send("omega.observe_capture");
                    int before = director.OmniscienceCount;
                    var resistor = selected ? selected.GetComponentInParent<SparkResistor>() : null;
                    Require(resistor, "The current click did not select an authored resistor.");
                    return async reply =>
                    {
                        if (operation == "watch")
                        {
                            await Wait(() => !director.OmniscienceWatching && director.OmniscienceCount > before,
                                "native observation watch completion", 15f);
                            Require(director.OmniscienceCount == Math.Min(before + 10, 12), "Watch retained the wrong number of samples.");
                        }
                        else if (operation == "capture")
                            Require(director.OmniscienceCount == Math.Min(before + 1, 12) &&
                                Contains(reply, selected.name) && Contains(reply, $"solve {solve}"), "Capture did not record the selected resistor and live solve.");
                        else if (operation == "clear")
                            Require(before > 0 && director.OmniscienceCount == 0, "The captured observations were not cleared.");
                        else if (operation is "graph" or "compare" or "timeline")
                            Require(before > 0 && director.OmniscienceCount == before && Contains(reply, selected.name) &&
                                Contains(reply, "historical"), "Historical readback did not preserve and identify the selected resistor's evidence.");
                        else
                        {
                            string rating = resistor.ResistanceOhms.ToString("G", System.Globalization.CultureInfo.InvariantCulture);
                            Require(Contains(reply, selected.name) && Contains(reply, rating) &&
                                (operation == "audit" ? Contains(reply, $"solve {solve}") : Contains(reply, "I=V/R")),
                                "Resistor readback did not match the authored value and expected source.");
                        }
                        return $"Observation {operation}, {director.OmniscienceCount} records; native resistor {resistor.ResistanceOhms} Ω.";
                    };
                }
                case "spectrum-evidence":
                case "spectrum-geometry":
                {
                    if (operation == "setup") return reply =>
                    {
                        Require(Contains(reply, FormattableString.Invariant($"ambient={Observe<float>(director, "spectrumAmbient"):G4} C")) &&
                            Contains(reply, FormattableString.Invariant($"Rtheta={Observe<float>(director, "spectrumTheta"):G4} K/W")),
                            "Thermal assumptions did not match the active hypothetical model settings.");
                        return Task.FromResult("Current hypothetical thermal settings verified.");
                    };
                    if (operation is "compare" or "report" or "clear") await send("omega.spectrum_capture");
                    if (operation == "cancel") await send("omega.spectrum_xray");
                    var before = ReadState(director, "spectrumLast");
                    return async reply =>
                    {
                        var snapshot = ReadState(director, "spectrumLast");
                        if (operation is "xray" or "layers")
                        {
                            Require(director.OmegaVisualActive && Contains(director.TitanActive, "spectrum"),
                                "No native SPECTRUM effect owned the selected model.");
                            await send("omega.spectrum_cancel");
                            Require(!director.OmegaVisualActive, "SPECTRUM cleanup did not release ownership.");
                        }
                        else if (operation == "cancel")
                            Require(!director.OmegaVisualActive, "SPECTRUM continued after player cancellation.");
                        else if (operation == "clear")
                            Require(before != null && snapshot == null, "SPECTRUM did not release its capture.");
                        else
                        {
                            Require(snapshot != null && (int)ReadState(snapshot, "Solve") == solve &&
                                (int)ReadState(snapshot, "Topology") == topology, "SPECTRUM snapshot was not bound to the current solve.");
                            if (operation is "compare" or "report")
                                Require(ReferenceEquals(snapshot, before) && Contains(reply,
                                    operation == "compare" ? "No comparable independent solve" : "Stored evidence"),
                                    "SPECTRUM readback did not preserve the historical capture.");
                        }
                        return $"SPECTRUM {operation} verified with layout topology {topology}.";
                    };
                }
                case "spectrum-native-overlays":
                {
                    if (operation is "plan" or "dna") return reply =>
                    {
                        Require(!director.OmegaVisualActive && (operation == "plan"
                            ? Contains(reply, "voltage/current/power/thermal")
                            : Contains(reply, "native two-terminal graph") && Contains(reply, $"revision {manager.LastEvaluatedSolveRevision}.") &&
                              Contains(reply, "Parallel pairs:")), "SPECTRUM planning or graph readback did not match its declared scope.");
                        return Task.FromResult($"SPECTRUM {operation} verified at the current evaluator solve.");
                    };
                    var resistor = selected ? selected.GetComponentInParent<SparkResistor>() : null;
                    Require(resistor, "The numerical overlay did not have an authored resistor selected.");
                    var electrical = resistor.ElectricalState;
                    return async _ =>
                    {
                        var snapshot = ReadState(director, "spectrumLast");
                        Require(snapshot != null && (int)ReadState(snapshot, "Solve") == solve &&
                            (int)ReadState(snapshot, "Topology") == topology &&
                            (Transform)ReadState(snapshot, "Selection") == selected.transform,
                            "Numerical overlay used a different selection or electrical solve.");
                        var sample = ((IList)ReadState(snapshot, "Samples")).Cast<object>()
                            .FirstOrDefault(item => (SparkElectricalComponent)ReadState(item, "Component") == resistor);
                        Require(sample != null && (bool)ReadState(sample, "Numbers") &&
                            Mathf.Approximately((float)ReadState(sample, "V"), electrical.Voltage) &&
                            Mathf.Approximately((float)ReadState(sample, "I"), electrical.Current) &&
                            Mathf.Approximately((float)ReadState(sample, "P"), electrical.Power) &&
                            (operation != "thermal" || (bool)ReadState(sample, "Thermal")),
                            "The projected data did not match the resistor's native electrical state.");
                        await Wait(() => ReadState(director, "visual") is GameObject visual && visual &&
                            visual.name == "SPECTRUM / " + operation &&
                            visual.GetComponentsInChildren<LineRenderer>().Any(line => line.positionCount > 1),
                            "rendered numerical overlay " + operation, 4f);
                        await send("omega.spectrum_cancel");
                        Require(!director.OmegaVisualActive, "Numerical overlay remained active after player cancellation.");
                        return $"SPECTRUM {operation} rendered the live resistor reading at solve {solve}.";
                    };
                }
                case "generator-projection":
                case "generator-auto":
                {
                    if (operation == "import")
                    {
                        await send("omega.trans_ac");
                        string model = director.TransLastCommand;
                        return _ =>
                        {
                            object plan = ReadState(director, "generatorPlan");
                            Require(plan != null && (string)ReadState(plan, "Command") == model &&
                                ((Array)ReadState(plan, "Branches")).Length == 2 && !director.OmegaVisualActive,
                                "GENERATOR did not import the two validated branches from the active isolated solve.");
                            return Task.FromResult("GENERATOR imported the active isolated model and retained idle visual ownership.");
                        };
                    }
                    if (operation is not ("capture" or "demo")) await send("omega.generator_demo");
                    if (operation is "next" or "back" or "assemble" or "disassemble" or "cancel" or "report" or "pause" or "resume")
                        await send("omega.generator_manifest");
                    if (operation == "resume")
                    {
                        await send("omega.generator_pause");
                        Require((bool)ReadState(director, "generatorPaused"), "Generator pause prerequisite did not take effect.");
                    }
                    var planBefore = ReadState(director, "generatorPlan");
                    if (operation is "back" or "disassemble")
                    {
                        await send("omega.generator_assemble");
                        await Wait(() => director.TitanStage == "GENERATOR ASSEMBLED", "isolated projection assembly", 8f);
                    }
                    return async reply =>
                    {
                        if (operation is "demo" or "capture")
                        {
                            var plan = ReadState(director, "generatorPlan");
                            Require(plan != null && Contains(reply, operation == "demo" ? "2 validated experimental branches" : selected.name),
                                "The current projection blueprint did not match its authored source.");
                        }
                        else if (operation == "clear")
                            Require(ReadState(director, "generatorPlan") == null && !director.OmegaVisualActive, "Projection memory was not cleared.");
                        else if (operation == "cancel")
                            Require(!director.OmegaVisualActive && ReadState(director, "generatorPlan") != null,
                                "Projection cancellation did not preserve its source plan.");
                        else
                        {
                            int goal = operation is "auto" or "assemble" ? 2 : operation == "next" ? 1 :
                                operation == "back" ? 1 : 0;
                            await Wait(() => director.OmegaVisualActive &&
                                Mathf.Abs((float)ReadState(director, "generatorPhase") - goal) < .02f,
                                "native generator pose " + goal, 8f);
                            Require(((IList)ReadState(director, "generatorParts")).Count == 2 &&
                                (operation != "report" || Contains(reply, "Divider demonstration")),
                                "Generator projection did not contain its two authoritative preview branches.");
                            if (operation is "pause" or "resume")
                                Require((bool)ReadState(director, "generatorPaused") == (operation == "pause") &&
                                    ReferenceEquals(ReadState(director, "generatorPlan"), planBefore),
                                    "Generator did not preserve its blueprint when changing its playback state.");
                            await send("omega.generator_cancel");
                            Require(!director.OmegaVisualActive, "Generator retained an active projection after cleanup.");
                        }
                        return $"GENERATOR {operation} verified on an isolated projection.";
                    };
                }
                case "teaching-controls":
                {
                    await send("teach.model");
                    var projection = GameObject.Find("SparkTeachingProjection");
                    Require(projection && spark.Hologram.CurrentId == "resistor", "The authored teaching model was not displayed.");
                    Vector3 scale = projection.transform.localScale;
                    if (operation == "view")
                    {
                        await send("omega.zoom");
                        Require(projection.transform.localScale != scale, "Reset prerequisite did not change the model scale.");
                    }
                    return async reply =>
                    {
                        if (operation == "hologram")
                            Require((!projection || !projection.activeInHierarchy) && spark.Hologram.CurrentId.Length == 0,
                                "The native projector was not cleared.");
                        else
                        {
                            Require(projection.activeInHierarchy && !projection.GetComponentInChildren<Collider>() &&
                                !projection.transform.IsChildOf(layout), "Teaching controls changed the native board or its presentation object.");
                            if (operation == "zoom")
                                Require((projection.transform.localScale - scale * 1.25f).sqrMagnitude < .00001f,
                                    "The teaching model did not zoom by the authored step.");
                            if (operation == "view")
                                Require((projection.transform.localScale - scale).sqrMagnitude < .00001f,
                                    "The teaching model did not reset its authored scale.");
                            if (operation == "isolate")
                            {
                                var renderers = projection.GetComponentsInChildren<MeshRenderer>();
                                Require(renderers.Length > 0 && renderers.Count(renderer => renderer.enabled) == 1,
                                    "The native teaching model did not isolate one visible part.");
                            }
                            await send("teach.model.close");
                        }
                        return $"Teaching {operation} verified on the render-only resistor.";
                    };
                }
                case "infinity-models":
                {
                    if (operation == "research") await send("omega.infinity_bjt");
                    object baseline = ReadState(director, "infinityLast");
                    return reply =>
                    {
                        var view = (SparkInfinityModels.View)ReadState(director, "infinityLast");
                        if (operation == "research")
                        {
                            Require(view?.Kind == "bjt" && ReferenceEquals(view, baseline) &&
                                new[] { ".5x:", "1x:", "2x:" }.All(label => Contains(reply, label + " end 0.2 V")),
                                "The BJT sweep did not preserve its baseline or report the three expected saturation voltages.");
                        }
                        else if (operation == "network")
                        {
                            Require(view?.Kind == "network" && !ReferenceEquals(view, baseline) &&
                                view.X.SequenceEqual(new[] { 0d, 1d, 2d }) && NearReading(view.V[2], 2.9375),
                                "The default three-node network did not produce the expected divider voltage.");
                        }
                        else
                        {
                            double decay = Math.Exp(-5);
                            var expected = operation switch
                            {
                                "rc" => (5 * (1 - decay), .005 * decay, 1000d),
                                "rcdecay" => (5 * decay, -.005 * decay, 1000d),
                                "rl" => (5 * decay, .05 * (1 - decay), 100d),
                                "rldecay" => (-5 * decay, .05 * decay, 100d),
                                "diode" => (.7 + 4.3 / 331, 4.3 / 331, 330d),
                                "led" => (2 + 3d / 331, 3d / 331, 330d),
                                _ => (.2, .0048, 1000d)
                            };
                            Require(view?.Kind == operation && !ReferenceEquals(view, baseline) && view.X.Length == 121 &&
                                NearReading(view.V.Last(), expected.Item1) && NearReading(view.I.Last(), expected.Item2) &&
                                NearReading(view.P.Last(), expected.Item2 * expected.Item2 * expected.Item3),
                                "The isolated model did not store the expected analytical voltage, current and power.");
                        }
                        return Task.FromResult($"INFINITY {operation} verified against its isolated reference values.");
                    };
                }
                case "genesis-network":
                {
                    if (operation is "history" or "sweep" or "clear") await send("omega.genesis_series");
                    string baseline = director.GenesisModelCommand;
                    var journal = (Queue<string>)ReadState(director, "genesisJournal");
                    return reply =>
                    {
                        if (operation == "clear")
                        {
                            Require(baseline.Length > 0 && journal.Count == 0 && director.GenesisModelCommand.Length == 0,
                                "Confirmed clearing did not release the isolated model and journal.");
                            return Task.FromResult("Cleared the session experiment and history after player confirmation.");
                        }
                        if (operation is "history" or "sweep")
                        {
                            Require(director.GenesisModelCommand == baseline && journal.Count > 0,
                                "Readback replaced the isolated experiment or lost its journal.");
                            Require(operation == "history" ? journal.All(entry => Contains(reply, entry)) :
                                Enumerable.Range(0, 6).All(i => Contains(reply, FormattableString.Invariant($"{i} V | {i * 470d / 800:G5} V |"))),
                                "The experiment readback omitted or changed stored results.");
                        }
                        else
                        {
                            var expected = operation switch
                            {
                                "series" => (2.9375, 5d / 800),
                                "parallel" => (5d, 5d / 330 + 5d / 470),
                                "bridge" => (0d, 10d / 800),
                                _ => (5d * 220 / 340, double.NaN)
                            };
                            string kind = operation == "design" ? "divider" : operation;
                            Require(director.GenesisModelCommand.StartsWith("genesis " + kind + " ", StringComparison.Ordinal) &&
                                director.GenesisPreview(director.GenesisModelCommand, out var model, out _) &&
                                (operation == "design" ? NearReading(model.Output, expected.Item1) :
                                    NearReading(model.Output, expected.Item1) && NearReading(model.Current, expected.Item2)) &&
                                NearReading(model.Power, 5 * model.Current),
                                "The isolated network did not solve with the expected voltage and power balance.");
                        }
                        return Task.FromResult($"GENESIS {operation} verified in the isolated circuit workspace.");
                    };
                }
                default:
                    return await PrepareAdditional(recipe, director, spark, manager, send);
            }
        }

        private static bool NearReading(double actual, double expected) => Math.Abs(actual - expected) <= 1e-8;

        private static object ReadState(object target, string field)
        {
            var member = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Require(member != null, $"Native verification field {field} was unavailable.");
            return member.GetValue(target);
        }

        private static async Task VerifyNaturalLanguageInput(SparkProLivePanel panel, SparkProExecutive spark,
            SparkEngineeringControlHub hub, LevelGamePlayManager manager, Func<Button, bool, Task> click,
            Func<bool> checkpointPreserved, Action<string> log)
        {
            if (File.Exists(NativeKeyboardRequest))
            {
                await VerifyDesktopKeyboard(panel, spark, hub, manager, click, checkpointPreserved, log);
                return;
            }
            using var focus = FocusGameView();
            await Wait(() => Application.isFocused, "Unity's player input focus");
            var cues = SparkNexusCatalog.Native();
            int mode = hub.ModeAcknowledgement, topology = manager.CircuitSystem.TopologyVersion;
            int operation = hub.WiringOperationRevision;
            await click(Find<Button>("Chat tab", panel.transform), false);
            var field = panel.GetComponentsInChildren<TMP_InputField>().Single(item => item.isActiveAndEnabled);
            var gameView = EditorWindow.focusedWindow;
            Require(gameView && gameView.GetType().FullName == "UnityEditor.GameView", "The production Game View did not own keyboard focus.");
            var enqueue = typeof(EditorGUIUtility).GetMethod("QueueGameViewInputEvent",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(Event) }, null);
            Require(enqueue != null, "This Unity Editor does not expose the Game View input queue.");
            foreach (string id in new[] { "work.connections", "session.chapter", "work.inventory" })
            {
                var action = cues.Single(item => item.Id == id);
                string alias = action.Aliases[0];
                string expected = id switch
                {
                    "work.connections" => "valid connections",
                    "session.chapter" => "ProjectSpark Academy",
                    _ => "inventory"
                };
                field.Select();
                field.ActivateInputField();
                await Wait(() => field.isFocused, "visible Spark Live keyboard field");
                Require(string.IsNullOrEmpty(field.text), "The previous submission did not clear the field.");
                if (id == "work.connections")
                {
                    gameView.SendEvent(new Event { type = EventType.KeyDown, character = 'x' });
                    await Advance();
                    log($"KEYBOARD TRANSPORT | Game View window SendEvent | characters received: {field.text.Length}");
                    if (field.text == "x") Queue(KeyCode.Backspace, '\b');
                    await Advance();
                }
                bool enter = id != "work.inventory";
                foreach (char letter in enter ? alias + "x" : alias) Queue(KeyCode.None, letter);
                await Advance();
                Require(field.text == (enter ? alias + "x" : alias), "Game View key events did not reach the focused production field for " + id);
                if (enter)
                {
                    Queue(KeyCode.Backspace, '\b');
                    await Advance();
                    Require(field.text == alias, "Backspace did not edit the production text.");
                }
                int start = spark.History.Count;
                if (enter) Queue(KeyCode.Return, '\n');
                else await click(Find<Button>("Send", panel.transform), false);
                await Wait(() => spark.History.Skip(start).Any(turn => turn.Speaker == "You" &&
                    string.Equals(turn.Text.TrimEnd('?', '.', '!'), alias, StringComparison.OrdinalIgnoreCase)) &&
                    spark.History.Skip(start).Any(turn => turn.Speaker == "Spark" && Contains(turn.Text, expected)),
                    "production Game View submission for " + id);
                Require(!hub.IsExecuting && hub.ModeAcknowledgement == mode && hub.WiringOperationRevision == operation &&
                    manager.CircuitSystem.TopologyVersion == topology && checkpointPreserved(),
                    "The natural-language readback changed native ownership or circuit state.");
                string submit = enter ? "typed, edited, Enter" : "typed, Game View mouse Send";
                log($"PASS NATURAL INPUT | {id} | {alias} | Editor Game View keyboard simulation: {submit} | {spark.LastAnswer.Replace('\n', ' ')}");
            }

            void Queue(KeyCode code, char character) => enqueue.Invoke(null, new object[]
                { new Event { type = EventType.KeyDown, keyCode = code, character = character } });
        }

        private static async Task VerifyMissingTouchCards(SparkProLivePanel panel, SparkEngineeringControlHub hub,
            LevelGamePlayManager manager, Func<Button, bool, Task> click, Func<bool> checkpointPreserved, Action<string> log)
        {
            var catalog = SparkNexusCatalog.Native().Where(entry => !entry.DeveloperOnly).ToArray();
            var observed = new HashSet<string>(StringComparer.Ordinal);
            foreach (string path in new[] { CardEvidence + "PlayMode.tsv", CardEvidence + "Retry.tsv", TouchEvidence })
            {
                if (!File.Exists(path)) continue;
                foreach (var line in File.ReadLines(path).Skip(1))
                {
                    var fields = line.Split('\t');
                    if (fields.Length >= 6 && fields[2] == "Simulated touch" && fields[5] == "Opened card")
                        observed.Add(fields[0]);
                }
            }
            var pending = catalog.Where(entry => !observed.Contains(entry.Id)).ToArray();
            string scene = DigestFile(MainMenu);
            int topology = manager.CircuitSystem.TopologyVersion, mode = hub.ModeAcknowledgement;
            var nexus = panel.GetComponentsInChildren<SparkNexusPanel>().Single(item => item.Visible);
            var browser = Find<ScrollRect>("Command browser", nexus.transform);
            var search = Find<TMP_InputField>("Search Spark actions", nexus.transform);
            bool exists = File.Exists(TouchEvidence);
            using var output = new StreamWriter(TouchEvidence, append: true) { AutoFlush = true };
            if (!exists) output.WriteLine("ID\tCategory\tInput\tWidthPx\tHeightPx\tDiscovery\tDirectRun");
            foreach (var entry in pending)
            {
                search.text = entry.Phrase;
                await Advance();
                var card = Find<Button>(entry.Id, browser.transform);
                if (!card) continue;
                await RevealExecutionCard(browser, card);
                await click(card, true);
                if (((NexusCommand)ReadState(nexus, "selected"))?.Id != entry.Id)
                {
                    await RevealExecutionCard(browser, card);
                    await click(card, true);
                }
                if (((NexusCommand)ReadState(nexus, "selected"))?.Id != entry.Id) continue;
                Require(checkpointPreserved() && topology == manager.CircuitSystem.TopologyVersion &&
                    mode == hub.ModeAcknowledgement && !hub.IsExecuting, "Touch selection changed native state.");
                var rect = (RectTransform)card.transform;
                var canvas = card.GetComponentInParent<Canvas>().rootCanvas;
                var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                Vector2 size = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.max)) -
                    RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.min));
                output.WriteLine(FormattableString.Invariant($"{entry.Id}\t{entry.Category}\tSimulated touch\t{size.x:F1}\t{size.y:F1}\tOpened card\tPending"));
                observed.Add(entry.Id);
            }
            Require(scene == DigestFile(MainMenu) && checkpointPreserved(), "The saved scene or campaign changed during touch selection.");
            log($"PASS Touch rerun completed with {catalog.Count(entry => observed.Contains(entry.Id))}/{catalog.Length} cards opened through simulated touch.");
        }
    }
}
#endif
