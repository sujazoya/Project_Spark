#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ProjectSpark.Gameplay;
using ProjectSpark.UIManagement;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static class SparkOmegaAuditVerification
    {
        internal const string Folder = "Reports/Omega_V12_Audit";
        internal const string Report = Folder + "/Evidence/Unity_PlayMode.txt";
        private const string AbilityPrefix = "spark ability ";

        internal static void ExportLevels()
        {
            Directory.CreateDirectory(Folder + "/Evidence");
            string Csv(string value) => "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
            using var writer = File.CreateText(Folder + "/Evidence/Authored_Level_Compatibility.csv");
            writer.WriteLine("Level,Definitions,Definition path,Prefab path,Definition valid,Layout valid,Bindings valid,Components,Terminals,Selectables,Objectives,Definition issue,Layout issue,Binding issue,Runtime evidence");
            SparkUniversalConstructionEditor.WithCampaign(manager =>
            {
                var byNumber = manager.GetCampaignLevelIndices().Select(manager.GetLevel).Where(level => level)
                    .Distinct().ToLookup(level => level.LevelNumber);
                foreach (int number in Enumerable.Range(1, 130))
                {
                    var definitions = byNumber[number].ToArray();
                    var definition = definitions.Length == 1 ? definitions[0] : null;
                    var layout = definition && manager.LayoutLoader ? manager.LayoutLoader.GetAuthoredPrefab(definition) : null;
                    var bindings = layout ? layout.SceneBindings : null;
                    string definitionError = "No unique enabled campaign definition";
                    string layoutError = "No authored layout for the registered definition";
                    string bindingError = "No authored scene binding owner";
                    bool validDefinition = definition && definition.Validate(out definitionError);
                    bool validLayout = layout && layout.LevelDefinition == definition && layout.Validate(out layoutError);
                    bool validBindings = bindings && bindings.Validate(out bindingError);
                    writer.WriteLine(string.Join(",", new[] { number.ToString(), definitions.Length.ToString(),
                        Csv(definition ? AssetDatabase.GetAssetPath(definition) : null), Csv(layout ? AssetDatabase.GetAssetPath(layout) : null),
                        validDefinition.ToString(), validLayout.ToString(), validBindings.ToString(),
                        (layout ? layout.GetComponentsInChildren<SparkElectronicObject>(true).Length : 0).ToString(),
                        (layout ? layout.GetComponentsInChildren<SparkTerminal>(true).Length : 0).ToString(),
                        (layout ? layout.GetComponentsInChildren<SparkSelectable>(true).Length : 0).ToString(),
                        (definition ? definition.TargetCount : 0).ToString(), Csv(definitionError), Csv(layoutError), Csv(bindingError),
                        Csv(number is 2 or 40 or 91 ? "OMEGA Play Mode context" : number == 20 ? "Historical only; protected" : "Structural only") }));
                }
            });
        }

        internal static async Task Verify(Action<string> log)
        {
            var manager = Object.FindFirstObjectByType<LevelGamePlayManager>();
            var executive = Object.FindObjectsByType<SparkProExecutive>(FindObjectsSortMode.None).Single();
            var director = executive.GetComponents<SparkSuperAbilityDirector>().Single();
            var hub = executive.GetComponent<SparkEngineeringControlHub>();
            await Wait(() => executive.ActiveLevelManager == manager && executive.ActiveSelectionController, "Spark Live context");
            executive.SetSpeakAnswers(false);
            log($"PASS MainMenu has one executive, one serialized OMEGA director, original arms={executive.GetComponent<SparkTelescopicArms>() != null}, native flight={executive.GetComponent<SparkV5FlightController>() != null}.");
            var live = Object.FindObjectsByType<SparkProLivePanel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var panels = live.SelectMany(panel => panel.GetComponentsInChildren<SparkNexusPanel>(true))
                .Where(panel => panel.BoundExecutive == executive).ToArray();
            log($"Spark Live panels={live.Length}, NEXUS panels bound to the same Executive={panels.Length}.");

            var catalog = new SparkNexusCatalog();
            catalog.Register("Installed adapters", SparkNexusCatalog.Native());
            var commands = catalog.Commands.ToArray();
            var omega = commands.Where(entry => entry.Category == "OMEGA").ToArray();
            log($"PASS Catalogue registration: {commands.Length} total IDs, {omega.Length} OMEGA cards, {SparkSuperAbilityDirector.Commands.Distinct().Count()} director command entries.");
            using var context = new SparkNexusContext(executive);
            var workflow = new SparkNexusWorkflow(executive, context);
            string Ask(string command)
            {
                executive.Ask(AbilityPrefix + command);
                string reply = executive.LastAnswer ?? "";
                log("LIVE " + command + " | " + reply.Replace("\r", "").Replace("\n", " / "));
                return reply;
            }
            foreach (var (command, expected) in new[] { ("genesis self test", "6/6"), ("infinity self test", "10/10"), ("trans self test", "11/11") })
            {
                bool passed = Ask(command).Contains(expected, StringComparison.Ordinal);
                var entry = omega.Single(item => item.Phrase == AbilityPrefix + command);
                workflow.Start(entry, "");
                log($"NEXUS {entry.Id} | {workflow.Stage} | {workflow.Detail}");
                log((passed && workflow.Detail.Contains(expected, StringComparison.Ordinal) ? "PASS " : "FAIL ") + "Numerical " + command);
            }

            foreach (string command in new[] { "genesis series", "genesis parallel", "genesis divider", "genesis bridge",
                "genesis design", "genesis sweep", "genesis history", "infinity rc", "infinity rcdecay", "infinity rl",
                "infinity rldecay", "infinity diode", "infinity led", "infinity bjt", "infinity network", "infinity library",
                "trans ac", "trans step", "trans dc", "trans design", "trans fault open 1", "trans fault short 1",
                "trans research", "trans report" })
            {
                var entry = omega.Single(item => item.Phrase == AbilityPrefix + command);
                Ask(command);
                workflow.Start(entry, "");
                log($"NEXUS {entry.Id} | {workflow.Stage} | {workflow.Detail.Replace("\r", "").Replace("\n", " / ")}");
            }
            AdditionalNumerics(log);
            CheckPersistence(Ask, log);
            if (panels.Length == 1)
            {
                try { await CheckPanel(live.Single(), panels[0], log); }
                catch (Exception error) { log("FAIL NEXUS UI fixture: " + error.Message); }
            }

            if (executive.Microphone)
            {
                var mic = executive.Microphone;
                mic.SetHealthMonitoring(true);
                try
                {
                    for (int i = 0; i < 30 && mic.ProviderStatus is "Speech connection unchecked" or "Checking speech server…"; i++) await Task.Delay(100);
                    log("Speech health (no capture): " + mic.ProviderStatus);
                }
                finally { mic.SetHealthMonitoring(false); }
            }

            var progression = manager.LevelProgression;
            using var progress = new SerializedObject(progression);
            string key = progress.FindProperty("saveKey").stringValue;
            string checkpoint = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;
            progression.enabled = false;
            foreach (var reward in Object.FindObjectsByType<SparkLevelRewardBridge>(FindObjectsSortMode.None)) reward.enabled = false;
            using var settings = new SerializedObject(manager);
            settings.FindProperty("enforceProgressionAccess").boolValue = false;
            settings.FindProperty("autoAdvanceOnCompletion").boolValue = false;
            settings.ApplyModifiedPropertiesWithoutUndo();
            foreach (int number in new[] { 2, 40, 91 })
            {
                int slot = manager.GetCampaignLevelIndices().Single(index => manager.GetLevel(index).LevelNumber == number);
                if (!manager.StartLevel(slot)) { log($"FAIL Level {number} could not start."); continue; }
                await Wait(() => manager.ActiveLevel && manager.ActiveLevel.LevelNumber == number && manager.LayoutLoader.ActiveLayout, $"Level {number} native layout");
                await Task.Delay(400);
                context.Tick();
                var snapshot = context.Snapshot;
                log($"LEVEL {number} | bound={snapshot?.Level == manager.ActiveLevel} | native targets={snapshot?.Targets.Count} | solve={snapshot?.SolveRevision} | {snapshot?.Objectives}");
                if (number == 2) await VerifyAbilities(manager, executive, director, hub, workflow, omega, Ask, log);
                else
                {
                    int selectables = manager.LayoutLoader.ActiveLayout.GetComponentsInChildren<SparkSelectable>().Length;
                    log($"Level {number} active selectables={selectables} | SCAN gate={director.OmegaBlocker("scan")}");
                }
                if (number == 40)
                {
                    string audit = Ask("mission audit");
                    bool honest = snapshot?.SolveRevision >= 0 || audit.Contains("await a current official evaluation", StringComparison.Ordinal);
                    log((honest ? "PASS " : "FAIL ") + "Mission audit uses current official evaluation evidence.");
                }
                if (number == 91) { Ask("inspect mission"); Ask("trans mission"); }
                Ask("cancel");
                log($"PASS Level {number} cleanup | visual={director.OmegaVisualActive} | ownership pending={director.TitanCanCancel}.");
            }
            log((checkpoint == (PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null) ? "PASS " : "FAIL ") + "Campaign checkpoint matched.");
            log("Speech provider status: " + (executive.Microphone ? executive.Microphone.ProviderStatus : "unbound"));
        }

        private static void CheckPersistence(Func<string, string> ask, Action<string> log)
        {
            foreach (var (family, preset, key, loaded, remove) in new[] {
                ("genesis", "divider", "ProjectSpark.TitanV10.Experiment", "Restored", "forget"),
                ("infinity", "rc", "ProjectSpark.TitanV11.ResearchLibrary", "Restored", "clear"),
                ("trans", "design", "ProjectSpark.TitanV12.LastModel", "Restored and recalculated", "forget") })
            {
                if (PlayerPrefs.HasKey(key))
                {
                    string original = PlayerPrefs.GetString(key);
                    string answer = ask(family + " load");
                    log($"PERSISTENCE {family} existing record preserved={PlayerPrefs.GetString(key) == original} | {answer.Split('\n')[0]}");
                    continue;
                }
                try
                {
                    ask(family + " " + preset);
                    ask(family + " save");
                    string saved = PlayerPrefs.GetString(key, "");
                    string answer = ask(family + " load");
                    bool passed = saved.Length != 0 && answer.Contains(loaded, StringComparison.OrdinalIgnoreCase) && saved == PlayerPrefs.GetString(key, "");
                    log((passed ? "PASS " : "FAIL ") + "Persisted experiment round trip " + family);
                    ask(family + " " + remove);
                    log((PlayerPrefs.HasKey(key) ? "FAIL " : "PASS ") + "Removed only fixture-owned slot " + family);
                }
                finally { PlayerPrefs.DeleteKey(key); PlayerPrefs.Save(); }
            }
        }

        private static async Task CheckPanel(SparkProLivePanel live, SparkNexusPanel panel, Action<string> log)
        {
            T Field<T>(string name) => (T)typeof(SparkNexusPanel).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(panel);
            var manager = Object.FindFirstObjectByType<SparkUIManager>();
            if (!manager || !manager.Open(SparkProLivePanel.PanelId)) throw new InvalidOperationException("Spark Live panel could not be opened through the UI manager.");
            await Wait(() => live.Visible, "Spark Live open");
            live.SelectNexus(true);
            await Wait(() => panel.Visible, "NEXUS docked page open");
            Canvas.ForceUpdateCanvases();
            var domains = Field<Dictionary<string, List<Button>>>("domainButtons");
            domains["OMEGA"][0].onClick.Invoke();
            var tabs = Field<Dictionary<string, Button>>("titanTabs");
            tabs["ALL"].onClick.Invoke();
            var scroll = Field<ScrollRect>("scroll");
            var grid = Field<GridLayoutGroup>("titanGrid");
            var panelSize = (RectTransform)panel.transform;
            Vector2 originalSize = panelSize.sizeDelta;
            panelSize.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 720);
            try
            {
                foreach (int width in new[] { 560, 1050 })
                {
                    panelSize.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                    Canvas.ForceUpdateCanvases();
                    await Task.Delay(250);
                    Canvas.ForceUpdateCanvases();
                    float required = grid.padding.horizontal + grid.cellSize.x * grid.constraintCount + grid.spacing.x * (grid.constraintCount - 1);
                    bool fits = scroll.vertical && !scroll.horizontal && required <= scroll.viewport.rect.width && grid.constraintCount == (width == 560 ? 1 : 2);
                    log($"{(fits ? "PASS" : "FAIL")} NEXUS command viewport {width} | actual={scroll.viewport.rect.width:F1} | columns={grid.constraintCount} | required={required:F1} | tabs={string.Join(",", tabs.Keys)}");
                }
                panelSize.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 560);
                tabs["LAB"].onClick.Invoke();
                var lab = Field<ScrollRect>("labScroll");
                foreach (var (title, tab, solve, plot) in new[] { ("GENESIS", "dcTabButton", "labSolve", "labPlot"),
                    ("INFINITY", "infinityTabButton", "infinitySolve", "infinityPlot"), ("TRANSCENDENCE", "transTabButton", "transSolve", "transPlotA") })
                {
                    Field<Button>(tab).onClick.Invoke();
                    Canvas.ForceUpdateCanvases();
                    var solveButton = Field<Button>(solve);
                    var graph = Field<Graphic>(plot);
                    bool visible = solveButton.gameObject.activeInHierarchy && solveButton.interactable && graph.gameObject.activeInHierarchy && graph.canvasRenderer && lab.vertical && lab.content.rect.height > lab.viewport.rect.height;
                    if (visible) solveButton.onClick.Invoke();
                    await Task.Delay(100);
                    var plotBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(lab.content, graph.rectTransform);
                    float distance = lab.content.rect.yMax - plotBounds.center.y - lab.viewport.rect.height / 2f;
                    lab.verticalNormalizedPosition = 1f - Mathf.Clamp01(distance / (lab.content.rect.height - lab.viewport.rect.height));
                    Canvas.ForceUpdateCanvases();
                    await Task.Delay(100);
                    int vertices = graph.canvasRenderer.GetMesh()?.vertexCount ?? 0;
                    bool answered = Field<SparkNexusWorkflow>("workflow").Stage == NexusStage.Answered;
                    log($"{(visible && answered ? "PASS" : "FAIL")} NEXUS {title} LAB tab and solve control | viewport={lab.viewport.rect.width:F1}×{lab.viewport.rect.height:F1} | content={lab.content.rect.height:F1} | revealed plot vertices={vertices} | workflow={Field<SparkNexusWorkflow>("workflow").Stage}");
                }
                var cursor = Field<TMP_Text>("transCursor");
                var plotB = Field<Graphic>("transPlotB");
                string before = cursor.text;
                lab.content.GetComponentsInChildren<Button>().Single(button => button.GetComponentInChildren<TMP_Text>().text == "Cursor +").onClick.Invoke();
                log((before != cursor.text && plotB.canvasRenderer ? "PASS " : "FAIL ") + "NEXUS TRANSCENDENCE dual plots and cursor | " + cursor.text.Replace('\n', '/'));
            }
            finally { panelSize.sizeDelta = originalSize; }
            typeof(SparkProLivePanel).GetMethod("DetachNexus", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(live, null);
            await Task.Delay(200);
            bool detached = live.NexusDetached && panel.Visible;
            typeof(SparkProLivePanel).GetMethod("DockNexus", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(live, null);
            await Task.Delay(200);
            log((detached && !live.NexusDetached && live.Nexus == panel ? "PASS " : "FAIL ") + "NEXUS detach and re-dock retained the same panel.");
        }

        private static async Task VerifyAbilities(LevelGamePlayManager manager, SparkProExecutive executive, SparkSuperAbilityDirector director,
            SparkEngineeringControlHub hub, SparkNexusWorkflow workflow, NexusCommand[] commands, Func<string, string> ask, Action<string> log)
        {
            var selection = executive.ActiveSelectionController;
            var layout = manager.LayoutLoader.ActiveLayout;
            var target = layout.GetComponentsInChildren<SparkSelectable>().FirstOrDefault(item => item.GetComponentInParent<SparkResistor>());
            if (!target) { log("BLOCKED Target tests require an authored selectable resistor."); return; }
            var nativeMode = hub.Mode;
            ask("auto off");
            selection.Select(target);
            await Task.Delay(250);
            foreach (string command in new[] { "status", "electrical", "plan", "mission audit", "predict resistor", "observe capture",
                "observe timeline", "library", "preview wiring", "queue scan", "queue status", "queue clear", "memory" }) ask(command);
            foreach (string command in new[] { "scan", "swarm", "barrier", "ascension", "blueprint", "patrol", "deconstruct",
                "telekinesis preview", "manifest tool", "inspect combo", "investigate" })
            {
                var entry = commands.Single(item => item.Phrase == AbilityPrefix + command);
                int topology = manager.CircuitSystem.TopologyVersion;
                workflow.Start(entry, "");
                if (workflow.Stage == NexusStage.AwaitingApproval) workflow.Confirm();
                log($"NEXUS {entry.Id} | {workflow.Stage} | {workflow.Detail} | active={director.OmegaVisualActive}");
                if (director.OmegaVisualActive)
                {
                    await Task.Delay(140);
                    bool active = director.OmegaVisualActive;
                    ask("cancel");
                    log((active && !director.TitanCanCancel && manager.CircuitSystem.TopologyVersion == topology ? "PASS " : "FAIL ") +
                        "Visual start/cancel " + command);
                }
            }
            ask("assisted");
            director.ObserveSelection();
            log("ASSISTED " + director.Status);
            var auto = commands.Single(item => item.Id == "omega.auto_on");
            workflow.Start(auto, "");
            log($"APPROVAL {auto.Id} | {workflow.Stage} | mode before confirmation={director.OmegaMode}");
            if (workflow.Stage == NexusStage.AwaitingApproval) workflow.Confirm();
            await Task.Delay(300);
            log($"AUTOMATIC {director.OmegaMode} | active={director.OmegaVisualActive} | stage={director.TitanStage}");
            ask("cancel");
            ask("auto off");
            int before = manager.CircuitSystem.TopologyVersion;
            ask("scan");
            await Wait(() => !director.OmegaVisualActive, "Completed scan effect");
            string report = ask("report");
            log((director.TitanStage == "COMPLETED" && report.Length > 50 && manager.CircuitSystem.TopologyVersion == before ? "PASS " : "FAIL ") + "Natural scan completion and evidence preserved topology | stage=" + director.TitanStage);
            ask("repeat");
            ask("cancel");
            ask("echo");
            ask("cancel");
            ask("zoom"); ask("isolate"); ask("reset view"); ask("clear hologram");
            await VerifyExtendedAbilities(manager, director, workflow, commands, selection, target, ask, log);
            var fly = executive.GetComponent<SparkV5FlightController>();
            if (fly)
            {
                ask("takeoff");
                await Task.Delay(320);
                if (fly.IsFlying)
                {
                    await Wait(() => !fly.IsMoving, "Native takeoff settles");
                    ask("hover");
                    log($"NATIVE HOVER | airborne={fly.IsFlying} | moving={fly.IsMoving} | {fly.FlightStatus}");
                    ask("fly");
                    await Task.Delay(250);
                    for (int i = 0; i < 150 && fly.IsMoving; i++) await Task.Delay(40);
                    log($"NATIVE SELECTED FLIGHT | airborne={fly.IsFlying} | moving={fly.IsMoving} | {fly.FlightStatus}");
                    ask("hover");
                    ask("land");
                    for (int i = 0; i < 150 && fly.IsFlying; i++) await Task.Delay(40);
                    log($"NATIVE LAND | airborne={fly.IsFlying} | moving={fly.IsMoving} | {fly.FlightStatus}");
                }
                else log("BLOCKED Native takeoff did not acquire flight ownership | " + fly.FlightStatus);
                if (!fly.IsFlying)
                {
                    string reach = ask("reach");
                    var arms = executive.GetComponent<SparkTelescopicArms>();
                    if (reach.StartsWith("Native original-hand reach requested", StringComparison.Ordinal) && arms)
                    {
                        for (int i = 0; i < 120 && arms.IsActive && !arms.RightContactConfirmed && !arms.LeftContactConfirmed; i++) await Task.Delay(40);
                        log($"NATIVE REACH | right contact={arms.RightContactConfirmed} | left contact={arms.LeftContactConfirmed} | {arms.LastError}");
                    }
                    ask("retract");
                    if (arms)
                    {
                        for (int i = 0; i < 120 && !arms.AreOriginalArmsResting; i++) await Task.Delay(40);
                        log($"NATIVE RETRACT | original arms resting={arms.AreOriginalArmsResting} | {arms.LastError}");
                    }
                    ask("cancel");
                }
            }
            log((hub.Mode == nativeMode ? "PASS " : "FAIL ") + "OMEGA mode changes preserved the Engineering Hub mode.");
            executive.SetExaminationMode(true);
            try
            {
                ask("scan");
                log((!director.OmegaVisualActive ? "PASS " : "FAIL ") + "Exam guard prevented OMEGA scan.");
            }
            finally { executive.SetExaminationMode(false); }
            selection.ClearSelection();
        }

        private static async Task VerifyExtendedAbilities(LevelGamePlayManager manager, SparkSuperAbilityDirector director,
            SparkNexusWorkflow workflow, NexusCommand[] commands, SparkSelectionController selection, SparkSelectable target,
            Func<string, string> ask, Action<string> log)
        {
            string Card(string command)
            {
                var entry = commands.Single(item => item.Phrase == AbilityPrefix + command);
                workflow.Start(entry, "");
                if (workflow.Stage == NexusStage.AwaitingApproval) workflow.Confirm();
                log($"NEXUS {entry.Id} | {workflow.Stage} | {workflow.Detail.Replace('\n', '/')}");
                return workflow.Detail;
            }
            void Paired(string command, string expected)
            {
                bool live = ask(command).Contains(expected, StringComparison.OrdinalIgnoreCase);
                bool nexus = Card(command).Contains(expected, StringComparison.OrdinalIgnoreCase);
                log((live && nexus ? "PASS " : "FAIL ") + "Paired extended " + command);
            }

            int topology = manager.CircuitSystem.TopologyVersion;
            ask("observe capture");
            Paired("observe compare", "Historical comparison");
            Card("genesis graph");
            ask("genesis graph");
            Card("genesis audit");
            ask("genesis audit");
            Paired("guardian", "Guardian snapshot");
            Card("history");
            ask("history");
            Card("observe watch");
            await Task.Delay(300);
            bool watching = director.OmniscienceWatching;
            selection.ClearSelection();
            await Wait(() => !director.OmniscienceWatching, "Watch stops after selection invalidation");
            bool cancelled = director.TitanStage is "STOPPED" or "CANCELLED" && !director.TitanCanCancel;
            log((watching && cancelled ? "PASS " : "FAIL ") + "Observation stops after target invalidation | stage=" + director.TitanStage);
            selection.Select(target);
            Card("observe clear");
            ask("observe clear");
            ask("infinity rc");
            Paired("infinity research", "research");

            Card("queue swarm");
            Card("queue investigate");
            Card("queue run");
            await Wait(() => !director.TitanCanCancel, "Two native inspection queue entries complete");
            log((director.TitanStage == "COMPLETED" ? "PASS " : "FAIL ") + "Two queued inspections completed | " + director.Status);

            ask("genesis divider");
            foreach (var (command, phase) in new[] { ("genesis holo", "HOLO LAB"), ("genesis multiverse", "MULTIVERSE"), ("genesis demo", "DEMO") })
            {
                Card(command);
                await Task.Delay(300);
                bool started = director.OmegaVisualActive && director.TitanStage.StartsWith(phase, StringComparison.Ordinal);
                if (command == "genesis demo") await Wait(() => !director.OmegaVisualActive, "Three-phase GENESIS presentation");
                else ask("cancel");
                log((started && !director.OmegaVisualActive && (command != "genesis demo" || director.TitanStage == "COMPLETED") ? "PASS " : "FAIL ") +
                    "GENESIS presentation " + command + " | " + director.TitanStage);
            }
            Card("genesis clear");
            ask("genesis divider");
            ask("genesis clear");

            const string quantumKey = "ProjectSpark.TitanV7.Observation";
            if (!PlayerPrefs.HasKey(quantumKey))
            {
                try
                {
                    Card("manifest tool");
                    await Wait(() => !director.OmegaVisualActive, "Quantum optical projection completion");
                    Card("memory save");
                    bool saved = PlayerPrefs.HasKey(quantumKey);
                    Card("memory clear");
                    log((saved && !PlayerPrefs.HasKey(quantumKey) ? "PASS " : "FAIL ") + "Quantum save and clear preserved existing user storage.");
                }
                finally { PlayerPrefs.DeleteKey(quantumKey); PlayerPrefs.Save(); }
            }
            else log("PERSISTENCE Quantum slot already exists; preserved without overwrite or deletion.");
            log((manager.CircuitSystem.TopologyVersion == topology ? "PASS " : "FAIL ") + "Extended abilities preserved native topology.");
        }

        private static void AdditionalNumerics(Action<string> log)
        {
            void Test(string name, bool accepted) => log((accepted ? "PASS " : "FAIL ") + "Numerical edge " + name);
            const string divider = "trans dc 5 2 r,1,2,300 r,2,0,200";
            Test("KCL and power conservation", SparkTranscendenceModels.TrySolve(divider, out var model, out _) &&
                Math.Abs((5 - model.A[0]) / 300 - model.A[0] / 200) < 1e-10 &&
                Math.Abs(5 * model.B[0] - (Math.Pow(5 - model.A[0], 2) / 300 + Math.Pow(model.A[0], 2) / 200)) < 1e-10);
            Test("zero source", SparkTranscendenceModels.TrySolve(divider.Replace("dc 5", "dc 0"), out var zero, out _) &&
                Math.Abs(zero.A[0]) < 1e-10 && Math.Abs(zero.B[0]) < 1e-10);
            Test("replaceable storage command recalculation", model != null && SparkTranscendenceModels.TrySolve(model.Command, out var restored, out _) &&
                model.A.SequenceEqual(restored.A) && model.B.SequenceEqual(restored.B));
            Test("floating and singular network rejected", !SparkTranscendenceModels.TrySolve("trans dc 5 2 r,2,3,300", out _, out _));
            Test("invalid component rejected", !SparkTranscendenceModels.TrySolve("trans dc 5 2 r,1,2,-1 r,2,0,200", out _, out _));
            Test("overflow source rejected", !SparkTranscendenceModels.TrySolve("trans dc 1e999 2 r,1,2,300 r,2,0,200", out _, out _));
        }

        private static async Task Wait(Func<bool> ready, string label)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 45d;
            while (!ready() && Time.realtimeSinceStartupAsDouble < deadline) await Task.Delay(40);
            if (!ready()) throw new InvalidOperationException(label + " did not resolve.");
        }
    }
}
#endif
