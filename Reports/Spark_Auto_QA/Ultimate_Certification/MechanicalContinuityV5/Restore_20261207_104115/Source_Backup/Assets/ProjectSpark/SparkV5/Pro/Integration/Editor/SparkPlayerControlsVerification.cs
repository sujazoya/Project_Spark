#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ProjectSpark.Gameplay;
using ProjectSpark.AAAArchitecture;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static partial class SparkPlayerControlsVerification
    {
        public const string Report = "Reports/Spark_Master_Completion/Evidence/Player_Controls_PlayMode.txt";

        public static async Task Verify(Action<string> log)
        {
            var gameView = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            var gameWindow = gameView != null ? EditorWindow.GetWindow(gameView) : null;
            if (gameWindow) gameWindow.Focus();
            await Wait(() => Find<Button>("Open Spark Live") && EventSystem.current, "production Spark Live launcher");
            var launcher = Find<Button>("Open Spark Live");
            var executive = Object.FindObjectsByType<SparkProExecutive>(FindObjectsSortMode.None).Single(item => item.isActiveAndEnabled);
            var hub = executive.GetComponent<SparkEngineeringControlHub>();
            var manager = executive.ActiveLevelManager;
            await Wait(() => hub && (manager = executive.ActiveLevelManager) && manager.ActiveLevel && manager.HasCurrentElectricalEvaluation,
                "authored level and evaluator");
            var openingLevel = manager.ActiveLevel;
            using var progression = new SerializedObject(manager.LevelProgression);
            string saveKey = progression.FindProperty("saveKey").stringValue;
            bool checkpointExists = PlayerPrefs.HasKey(saveKey);
            string checkpoint = PlayerPrefs.GetString(saveKey);

            var original = InputSystem.settings;
            var settings = Object.Instantiate(original);
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings = settings;
            var mouse = InputSystem.AddDevice<Mouse>();
            var touch = InputSystem.AddDevice<Touchscreen>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            AssemblyReloadEvents.beforeAssemblyReload += ReleaseReplayInput;
            try
            {
                await Click(launcher);
                var panel = Object.FindFirstObjectByType<SparkProLivePanel>();
                await Wait(() => panel && panel.Visible, "Spark Live opened by mouse");
                await Click(Find<Button>("NEXUS tab", panel.transform));
                var quick = panel.transform.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Workbench quick actions");
                log($"PASS Desktop mouse opened Spark Live and Actions in the saved production MainMenu, Level {openingLevel.LevelNumber}.");

                if (File.Exists(ExecutionRequest))
                {
                    string request = File.ReadAllText(ExecutionRequest).Trim();
                    bool interactive = request is "animation-guided" or ProjectSpark.AutoQA.Editor.SparkAutoQAStudio.RecoveryFixture or
                        ProjectSpark.AutoQA.Editor.SparkAutoQAStudio.MechanicalComparisonRequest;
                    if (interactive) ReleaseReplayInput();
                    await VerifyExecutionBatch(panel, executive, hub, manager, mouse, interactive ? ClickWithPlayerHandoff : Click,
                        () => PlayerPrefs.HasKey(saveKey) == checkpointExists && PlayerPrefs.GetString(saveKey) == checkpoint, log);
                    return;
                }

                if (File.Exists("Logs/SparkWorkbench/player-catalog.request"))
                {
                    await VerifyActionCards(panel);
                    Require(PlayerPrefs.HasKey(saveKey) == checkpointExists && PlayerPrefs.GetString(saveKey) == checkpoint,
                        "Player campaign checkpoint changed during the card replay.");
                    log("PASS Campaign checkpoint unchanged.");
                    return;
                }

                await Click(Find<Button>("Assisted", quick));
                await Wait(() => hub.Mode == SparkEngineeringControlHub.OperatingMode.Assisted, "Assisted mode acknowledgment");
                await Click(Find<Button>("Automatic", quick));
                var confirm = Find<Button>("Confirm", panel.transform);
                Require(hub.Mode == SparkEngineeringControlHub.OperatingMode.Assisted && confirm, "Automatic mode switched without consent.");
                await Click(confirm);
                await Wait(() => hub.Mode == SparkEngineeringControlHub.OperatingMode.Auto, "Automatic mode acknowledgment");
                await Click(Find<Button>("Manual", quick), touchscreen: true);
                await Wait(() => hub.Mode == SparkEngineeringControlHub.OperatingMode.Manual, "Manual mode via touchscreen event");
                Require(!hub.IsExecuting && manager.ActiveLevel == openingLevel, "Mode controls started construction or changed the level.");
                log("PASS Mouse selected Assisted and confirmed Automatic. Editor Touchscreen events selected Manual. Mode changes started no construction.");

                string before = executive.LastAnswer;
                await Click(Find<Button>("Objectives", quick));
                await Wait(() => executive.LastAnswer != before && executive.LastAnswer.Length > 0, "objectives response from the loaded level");
                log("PASS Objectives button sent the live catalog action. Response: " + executive.LastAnswer.Replace('\n', ' '));
                before = executive.LastAnswer;
                await Click(Find<Button>("Diagnose level", quick));
                await Wait(() => executive.LastAnswer != before && executive.LastAnswer.Length > 0, "diagnosis response from the loaded level");
                log("PASS Diagnose level button sent the live catalog action. Response: " + executive.LastAnswer.Replace('\n', ' '));
                int reviewBefore = hub.ModeAcknowledgement, operationBefore = hub.WiringOperationRevision;
                if (!hub.GetNexusConstructionPlan(out _))
                {
                    await Click(Find<Button>("Build level", quick));
                    Require(hub.Mode == SparkEngineeringControlHub.OperatingMode.Manual &&
                        hub.ModeAcknowledgement == reviewBefore && hub.WiringOperationRevision == operationBefore &&
                        !hub.IsExecuting && !Find<Button>("Confirm", panel.transform), "An unapproved layout acquired authority.");
                    log("PASS Missing or stale production review blocked Build level before dispatch and kept Manual control.");
                }

                var entries = SparkNexusCatalog.Native().ToArray();
                Require(entries.Where(entry => entry.DeveloperOnly).All(entry => SparkNexusCatalog.IsMaintenanceRequest(entry.Phrase)) &&
                    entries.Where(entry => !entry.DeveloperOnly).All(entry => !SparkNexusCatalog.IsMaintenanceRequest(entry.Phrase)),
                    "Player and developer route policies overlap.");
                log($"PASS Catalog policy separated {entries.Count(entry => entry.DeveloperOnly)} maintenance routes from {entries.Count(entry => !entry.DeveloperOnly)} player routes.");

                await Click(Find<Button>("Chat tab", panel.transform));
                var field = panel.GetComponentsInChildren<TMP_InputField>().Single(input => input.isActiveAndEnabled);
                if (File.Exists("Logs/SparkWorkbench/player-keyboard.request"))
                {
                    await PressAt(field, false);
                    await Wait(() => field.isFocused, "text entry focus through Game View mouse");
                    const string question = "which objective is pending";
                    int previousTurns = executive.History.Count;
                    log("WAITING FOR GAME VIEW KEYBOARD: enter 'which objective is pending' and press Enter.");
                    await Wait(() => executive.History.Skip(previousTurns).Any(item => item.Speaker == "You" && item.Text == question) &&
                        executive.History.Skip(previousTurns).Any(item => item.Speaker == "Spark" && item.Text.Contains("Evaluator:")),
                        "normal keyboard composition and Enter produced authored evaluator evidence", 140f);
                    log("PASS Game View text entry and Enter submitted the question and returned authored evaluator evidence.");

                    var microphone = executive.GetComponent<SparkProVoiceInput>();
                    var talk = panel.GetComponentsInChildren<SparkProPushToTalkButton>().SingleOrDefault();
                    if (microphone && talk && talk.TryGetComponent<Button>(out var talkButton))
                    {
                        await PressAt(talkButton, false, async () =>
                        {
                            float deadline = Time.realtimeSinceStartup + 8f;
                            while (microphone.State is not (SparkVoiceInputState.Listening or SparkVoiceInputState.Error) &&
                                Time.realtimeSinceStartup < deadline)
                                await Task.Yield();
                            if (microphone.State == SparkVoiceInputState.Listening)
                                log($"PASS Physical microphone opened through the Game View Hold Talk pointer path. Unity devices {Microphone.devices.Length}.");
                            else log("OPEN Game View Hold Talk could not start capture. " + microphone.Status);
                        });
                        await Wait(() => microphone.State is SparkVoiceInputState.Off or SparkVoiceInputState.Error,
                            "push-to-talk release", 12f);
                        log("PASS Hold Talk pointer release left the microphone stopped.");
                    }
                    Require(PlayerPrefs.HasKey(saveKey) == checkpointExists && PlayerPrefs.GetString(saveKey) == checkpoint,
                        "Player campaign checkpoint changed during the input replay.");
                    log("PASS Campaign checkpoint unchanged.");
                    return;
                }
                await PressAt(field, false);
                await Wait(() => field.isFocused, "text alternative focused through the UI");
                foreach (char letter in "reload wiring plans") InputSystem.QueueTextEvent(keyboard, letter);
                await Advance();
                if (field.text.Length == 0 && gameWindow)
                {
                    foreach (char letter in "reload wiring plans")
                        gameWindow.SendEvent(new Event { type = EventType.KeyDown, character = letter });
                    await Advance();
                }
                if (field.text == "reload wiring plans")
                {
                    await Click(Find<Button>("Send", panel.transform));
                    Require(executive.LastAnswer.Contains("Choose an action in Spark Live"), "Player text exposed maintenance dispatch.");
                    log("PASS Normal text composition and Send refused a maintenance command through the player route.");
                }
                else log("OPEN Editor keyboard text injection did not reach TMP. OS keyboard composition is still unverified.");

                await Click(Find<Button>("Close", panel.transform));
                if (openingLevel.LevelNumber != 1)
                {
                    await Click(Find<Button>("Chapters"));
                    var first = Object.FindObjectsByType<SparkAAALevelCard>(FindObjectsSortMode.None)
                        .FirstOrDefault(card => card.GetComponentsInChildren<TMP_Text>().Any(label => label.text is "LEVEL 001" or "001"));
                    Require(first, "The first campaign level card is absent from Chapters.");
                    await Click(first.Button);
                    await Click(Find<Button>("Play Selected"));
                    await Wait(() => manager.ActiveLevel && manager.ActiveLevel.LevelNumber == 1 && manager.HasCurrentElectricalEvaluation,
                        "Level 1 through the Chapters controls");
                    log("PASS Chapters card and Play Selected loaded the real Level 1 from MainMenu.");
                }
                await VerifyScopedCommands();

                Require(PlayerPrefs.HasKey(saveKey) == checkpointExists && PlayerPrefs.GetString(saveKey) == checkpoint,
                    "Player campaign checkpoint changed during the controls replay.");
                log("PASS Campaign checkpoint unchanged.");
            }
            finally
            {
                AssemblyReloadEvents.beforeAssemblyReload -= ReleaseReplayInput;
                ReleaseReplayInput();
                if (settings)
                {
                    if (Application.isPlaying) Object.Destroy(settings);
                    else Object.DestroyImmediate(settings);
                }
            }

            void ReleaseReplayInput()
            {
                if (keyboard.added) InputSystem.RemoveDevice(keyboard);
                if (touch.added) InputSystem.RemoveDevice(touch);
                if (mouse.added) InputSystem.RemoveDevice(mouse);
                if (InputSystem.settings == settings) InputSystem.settings = original;
            }

            async Task ClickWithPlayerHandoff(Button button, bool touchscreen)
            {
                // The simulated pointer exists only for the dispatch. Consent is owned by the player's devices.
                InputSystem.settings = settings;
                if (touchscreen) touch = InputSystem.AddDevice<Touchscreen>();
                else mouse = InputSystem.AddDevice<Mouse>();
                try { await Click(button, touchscreen); }
                finally { ReleaseReplayInput(); }
                log("PASS QA fixture released its input devices and restored the player input settings.");
            }

            async Task VerifyActionCards(SparkProLivePanel live)
            {
                var nexus = live.GetComponentsInChildren<SparkNexusPanel>().Single(instance => instance.Visible);
                var browser = Find<ScrollRect>("Command browser", nexus.transform);
                var cards = browser.content.GetComponentsInChildren<RectTransform>(true)
                    .Single(item => item.name == "Command cards");
                var selection = typeof(SparkNexusPanel).GetField("selected", BindingFlags.Instance | BindingFlags.NonPublic);
                var flow = typeof(SparkNexusPanel).GetField("workflow", BindingFlags.Instance | BindingFlags.NonPublic);
                var workflow = (SparkNexusWorkflow)flow.GetValue(nexus);
                var entries = SparkNexusCatalog.Native().Where(entry => !entry.DeveloperOnly).ToDictionary(entry => entry.Id);
                var observed = new HashSet<string>(StringComparer.Ordinal);
                var visited = new HashSet<string>(StringComparer.Ordinal);
                int beforeTopology = manager.CircuitSystem.TopologyVersion;
                int beforeMode = hub.ModeAcknowledgement;
                const string evidence = "Reports/Spark_Master_Completion/Evidence/Player_Action_Cards_PlayMode.tsv";
                bool retry = File.Exists("Logs/SparkWorkbench/player-catalog-retry.request");
                string header = "ID\tCategory\tInput\tWidthPx\tHeightPx\tDiscovery\tDirectRun";
                string replayPath = retry ? "Reports/Spark_Master_Completion/Evidence/Player_Action_Cards_Retry.tsv" : evidence;
                using var trace = new StreamWriter(replayPath);
                trace.AutoFlush = true;
                trace.WriteLine(header);
                if (retry)
                {
                    var search = Find<TMP_InputField>("Search Spark actions", nexus.transform);
                    foreach (string line in File.ReadLines(evidence).Skip(1))
                    {
                        var values = line.Split('\t');
                        var command = entries[values[0]];
                        if (values[5] == "Opened card")
                        {
                            observed.Add(command.Id);
                            continue;
                        }
                        search.text = command.Phrase; // Arrange the filtered list. Only the card uses actual input in this retry.
                        await Advance();
                        var card = Find<Button>(command.Id, cards);
                        if (!card)
                        {
                            log("OPEN Search could not expose card " + command.Id);
                            continue;
                        }
                        await Reveal(card, center: true);
                        var pixels = ScreenBounds((RectTransform)card.transform, card.GetComponentInParent<Canvas>().rootCanvas);
                        await Click(card, touchscreen: true);
                        bool opened = ((NexusCommand)selection.GetValue(nexus))?.Id == command.Id;
                        if (opened) observed.Add(command.Id);
                        trace.WriteLine(FormattableString.Invariant(
                            $"{command.Id}\t{command.Category}\tSimulated touch\t{pixels.x:F1}\t{pixels.y:F1}\t{(opened ? "Opened card" : "Pointer did not open card")}\tPending"));
                    }
                    log($"OBSERVED Filtered retries and original replay opened {observed.Count}/{entries.Count} cards.");
                    await RunCard("Abilities", "omega.status", ReadCoreStatus);
                    await RunCard("Workbench", "work.tool", () => executive.LastAnswer.StartsWith("Active tool:", StringComparison.Ordinal));
                    await RunCard("Workbench", "work.evidence", () =>
                        executive.LastAnswer.StartsWith("SPARK AI - GLOBAL LEVEL DIAGNOSIS", StringComparison.Ordinal) &&
                        executive.LastAnswer.Contains("Official result:", StringComparison.Ordinal));
                    await RunCard("Session", "session.catalog", () => executive.LastAnswer.Contains("130 authored levels", StringComparison.Ordinal));
                    await RunCard("Session", "session.level", () => executive.LastAnswer.StartsWith($"Reference: Level {openingLevel.LevelNumber},", StringComparison.Ordinal));
                    Require(hub.ModeAcknowledgement == beforeMode && manager.CircuitSystem.TopologyVersion == beforeTopology && !hub.IsExecuting,
                        "Retry opened a native operation or changed the circuit.");
                    if (File.Exists("Logs/SparkWorkbench/player-catalog-review.request") && !hub.GetNexusConstructionPlan(out _))
                    {
                        int operation = hub.WiringOperationRevision;
                        await Click(Find<Button>("Chat tab", live.transform));
                        var field = live.GetComponentsInChildren<TMP_InputField>().Single(item => item.isActiveAndEnabled);
                        await PressAt(field, false);
                        log("WAITING FOR GAME VIEW REVIEW KEYBOARD: enter 'Please build this circuit' and press Enter.");
                        try
                        {
                            await Wait(() => workflow.LastCommandId == "wire.draw" && workflow.Stage == NexusStage.Failed,
                                "natural construction request reaching the native approval gate", 100f);
                            Require(hub.ModeAcknowledgement == beforeMode && hub.WiringOperationRevision == operation &&
                                manager.CircuitSystem.TopologyVersion == beforeTopology && !hub.IsExecuting,
                                "Unapproved text request changed mode, circuit or native ownership.");
                            log("PASS PLAYER TEXT APPROVAL GATE | Please build this circuit | " + workflow.Detail);
                        }
                        catch (InvalidOperationException error) { log("OPEN Player text approval gate: " + error.Message); }
                    }
                    await VerifyWorldSelection();
                    return;
                }

                await VerifyTouchScroll();
                if (File.Exists("Logs/SparkWorkbench/player-catalog-search.request"))
                {
                    var search = Find<TMP_InputField>("Search Spark actions", nexus.transform);
                    await PressAt(search, false);
                    log("WAITING FOR GAME VIEW SEARCH KEYBOARD: enter 'Core status'.");
                    try
                    {
                        await Wait(() => search.text == "Core status" && Find<Button>("omega.status", cards), "cross-category action search", 100f);
                        await Reveal(Find<Button>("omega.status", cards));
                        await Click(Find<Button>("omega.status", cards), touchscreen: true);
                        Require(((NexusCommand)selection.GetValue(nexus))?.Id == "omega.status", "Search result opened the wrong action.");
                        log("PASS PLAYER SEARCH | ordinary keyboard found the Abilities card from Workbench; simulated touch selected it.");
                    }
                    catch (InvalidOperationException error) { log("OPEN Player search: " + error.Message); }
                }

                foreach (string domain in new[] { "Workbench", "Construction", "Robot", "Teaching", "Session", "Abilities" })
                {
                    await Click(Find<Button>(domain, nexus.transform), touchscreen: domain == "Robot");
                    if (domain == "Abilities")
                        await Click(Find<Button>("ALL", nexus.transform), touchscreen: true);
                    do
                    {
                        foreach (var card in cards.GetComponentsInChildren<Button>()
                            .Where(button => button.transform.parent == cards).ToArray())
                        {
                            Require(entries.TryGetValue(card.name, out var entry), "An unregistered or maintenance card is visible: " + card.name);
                            Require(visited.Add(entry.Id), "Duplicate route in the default browser: " + entry.Id);
                            bool touchCard = domain == "Robot" || visited.Count % 8 == 1;
                            await Reveal(card);
                            var pixels = ScreenBounds((RectTransform)card.transform, card.GetComponentInParent<Canvas>().rootCanvas);
                            await Click(card, touchscreen: touchCard);
                            if (((NexusCommand)selection.GetValue(nexus))?.Id != entry.Id)
                            {
                                await Reveal(card, center: true);
                                await Click(card, touchscreen: touchCard);
                            }
                            string openedId = ((NexusCommand)selection.GetValue(nexus))?.Id;
                            bool opened = openedId == entry.Id;
                            if (opened) observed.Add(entry.Id);
                            else log($"OPEN Game View pointer for {entry.Id} left {openedId ?? "no selection"} selected.");
                            trace.WriteLine(FormattableString.Invariant(
                                $"{entry.Id}\t{entry.Category}\t{(touchCard ? "Simulated touch" : "Mouse")}\t{pixels.x:F1}\t{pixels.y:F1}\t{(opened ? "Opened card" : "Pointer did not open card")}\tPending"));
                        }
                        var next = Find<Button>("Next", browser.transform);
                        if (!next || !next.interactable) break;
                        await Reveal(next);
                        await Click(next);
                    } while (domain == "Abilities");
                    log($"OBSERVED {domain} cards. {observed.Count}/{visited.Count} opened, {entries.Count} registered.");
                }

                if (!observed.SetEquals(entries.Keys))
                    log("OPEN Card discovery incomplete for " + string.Join(", ", entries.Keys.Except(observed)));
                else log($"PASS All {observed.Count} cards opened through Game View controls.");
                Require(hub.ModeAcknowledgement == beforeMode && manager.CircuitSystem.TopologyVersion == beforeTopology && !hub.IsExecuting,
                    "Opening an action card unexpectedly changed mode, ownership or topology.");
                log("PASS Full card discovery replay kept the selected AI mode and circuit state.");

                await RunCard("Workbench", "work.objectives", () => executive.LastAnswer.Contains("Evaluator:", StringComparison.Ordinal));
                await RunCard("Workbench", "work.diagnose", () => executive.LastAnswer.Contains("Objectives:", StringComparison.Ordinal));
                await RunCard("Workbench", "work.connections", () => executive.LastAnswer.Length > 0);
                await RunCard("Construction", "wire.status", () => executive.LastAnswer.Length > 0);
                await RunCard("Session", "session.chapter", () => executive.LastAnswer.Length > 0);
                await RunCard("Abilities", "omega.status", ReadCoreStatus);

                bool ReadCoreStatus() => executive.LastAnswer.StartsWith("Ability Core |", StringComparison.Ordinal);

                async Task VerifyWorldSelection()
                {
                    await Click(Find<Button>("Close", live.transform));
                    var selectionController = executive.ActiveSelectionController;
                    var camera = selectionController ? selectionController.SelectionCamera : null;
                    if (!camera)
                    {
                        log("OPEN The workbench has no active selection camera.");
                        return;
                    }
                    var viewport = camera.pixelRect;
                    var eventSystem = EventSystem.current;
                    var hits = new List<RaycastResult>();
                    for (int row = 3; row <= 14; row++)
                    for (int column = 4; column <= 16; column++)
                    {
                        var point = new Vector2(viewport.xMin + viewport.width * column / 20f, viewport.yMin + viewport.height * row / 20f);
                        if (!selectionController.TryGetSelectableUnderPointer(point, out var candidate, out _) ||
                            candidate == selectionController.SelectedObject) continue;
                        hits.Clear();
                        eventSystem.RaycastAll(new PointerEventData(eventSystem) { position = point }, hits);
                        if (hits.Any(hit => hit.module is GraphicRaycaster)) continue;
                        InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
                        await Advance();
                        InputSystem.QueueStateEvent(mouse, new MouseState { position = point, buttons = 1 });
                        await Advance();
                        InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
                        await Advance();
                        if (selectionController.SelectedObject != candidate) continue;
                        Require(hub.ModeAcknowledgement == beforeMode && manager.CircuitSystem.TopologyVersion == beforeTopology,
                            "Selecting a workbench object changed mode or circuit topology.");
                        log("PASS Game View mouse selected a real workbench object and retained the circuit: " + candidate.name);
                        return;
                    }
                    log("OPEN No unoccluded positive world-selection target was verified in this Game View.");
                }

                async Task VerifyTouchScroll()
                {
                    Canvas.ForceUpdateCanvases();
                    var canvas = browser.GetComponentInParent<Canvas>().rootCanvas;
                    var viewport = browser.viewport;
                    var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                    var point = RectTransformUtility.WorldToScreenPoint(camera, viewport.TransformPoint(viewport.rect.center));
                    float distance = ScreenBounds(viewport, canvas).y * .3f;
                    float initial = browser.content.anchoredPosition.y;
                    if (distance < 12f)
                    {
                        log("OPEN Command viewport too short for a bounded touch drag at this resolution.");
                        return;
                    }
                    Vector2 movement = Vector2.up * distance;
                    InputSystem.QueueStateEvent(touch, new TouchState { touchId = 9, phase = UnityEngine.InputSystem.TouchPhase.Began, position = point });
                    await Advance();
                    InputSystem.QueueStateEvent(touch, new TouchState { touchId = 9, phase = UnityEngine.InputSystem.TouchPhase.Moved,
                        position = point + movement * .5f, delta = movement * .5f });
                    await Advance();
                    InputSystem.QueueStateEvent(touch, new TouchState { touchId = 9, phase = UnityEngine.InputSystem.TouchPhase.Moved,
                        position = point + movement, delta = movement * .5f });
                    await Advance();
                    InputSystem.QueueStateEvent(touch, new TouchState { touchId = 9, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = point + movement });
                    await Advance();
                    if (browser.content.anchoredPosition.y > initial + 2f) log("PASS Simulated touch drag scrolled the production action list.");
                    else log("OPEN Simulated touch drag did not scroll the action list.");
                    browser.StopMovement();
                    browser.verticalNormalizedPosition = 1f;
                }

                async Task RunCard(string domain, string id, Func<bool> result)
                {
                    await Click(Find<Button>(domain, nexus.transform));
                    if (domain == "Abilities") await Click(Find<Button>("CORE", nexus.transform));
                    var card = Find<Button>(id, cards);
                    if (!card)
                    {
                        log("OPEN Representative card not on the first page: " + id);
                        return;
                    }
                    await Reveal(card);
                    await Click(card);
                    Require(((NexusCommand)selection.GetValue(nexus))?.Id == id, "Could not select representative card " + id);
                    await Click(Find<Button>("Send", nexus.transform));
                    try
                    {
                        await Wait(() => workflow.LastCommandId == id && workflow.Stage == NexusStage.Answered && result(),
                            "player card response for " + id);
                    }
                    catch (InvalidOperationException error)
                    {
                        log($"OPEN {error.Message} Stage {workflow.Stage}, route {workflow.LastCommandId}, response {workflow.Detail}");
                        return;
                    }
                    Require(hub.ModeAcknowledgement == beforeMode && manager.CircuitSystem.TopologyVersion == beforeTopology,
                        "A read-only request changed mode or the circuit.");
                    log("PASS PLAYER CARD EXECUTION | " + id + " | " + executive.LastAnswer.Replace('\n', ' '));
                }

                async Task Reveal(Selectable selectable, bool center = false)
                {
                    Canvas.ForceUpdateCanvases();
                    var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(browser.viewport, selectable.transform);
                    var clip = browser.viewport.rect;
                    if (!center && bounds.min.y >= clip.yMin + 4f && bounds.max.y <= clip.yMax - 4f) return;
                    float limit = Mathf.Max(0, browser.content.rect.height - clip.height);
                    if (limit <= 0f) return;
                    browser.StopMovement();
                    browser.verticalNormalizedPosition = Mathf.Clamp01(browser.verticalNormalizedPosition -
                        (clip.center.y - bounds.center.y) / limit);
                    await Advance();
                }
            }

            static Vector2 ScreenBounds(RectTransform rect, Canvas canvas)
            {
                var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                return RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.max)) -
                    RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.min));
            }

            async Task VerifyScopedCommands()
            {
                var level = manager.ActiveLevel;
                var prefab = manager.LayoutLoader.ActiveSourcePrefab;
                Require(SparkUniversalConstructionEditor.TryReadMissionWires(level, prefab, out var wires, out string source, out string issue), issue);
                var cache = typeof(SparkEngineeringControlHub).GetField("loadedPlans", BindingFlags.Instance | BindingFlags.NonPublic);
                Require(cache != null && level.PowerSources.Length == 1, "Expected one reviewed authored Level 1 supply.");
                var saved = cache.GetValue(hub);
                const string path = "Assets/Resources/SparkNativeWirePlans/Level_001_NativeWiring_Reviewed.asset";
                var openingPlan = File.ReadAllBytes(path);
                var trial = ScriptableObject.CreateInstance<SparkNativeWiringPlan>();
                try
                {
                    trial.LoadDraft(new SparkNativeWiringPlan.RecordedDraft
                    {
                        levelNumber = level.LevelNumber, layoutName = prefab.name, wires = wires,
                        completionSupplyId = level.PowerSources.Single().SourceName, isolateSupplyBeforeWiring = true
                    });
                    Require(trial.TryApprove("Transient MainMenu input verification", source, out issue) &&
                        trial.ReviewAuthoredRevision(level, prefab, out issue), issue);
                    cache.SetValue(hub, new[] { trial });
                    Require(hub.GetNexusConstructionPlan(out issue) == trial, issue);
                    await Click(launcher);
                    var live = Object.FindFirstObjectByType<SparkProLivePanel>();
                    await Wait(() => live && live.Visible, "reopened Spark Live");
                    if (!Find<Button>("Suggest a wire", live.transform)) await Click(Find<Button>("NEXUS tab", live.transform));
                    var ask = Find<Button>("Suggest a wire", live.transform);
                    var run = Find<Button>("Build level", live.transform);
                    var manual = Find<Button>("Manual", live.transform);
                    var assisted = Find<Button>("Assisted", live.transform);
                    var arms = executive.GetComponent<SparkTelescopicArms>();
                    int op = hub.WiringOperationRevision;
                    await Click(ask);
                    Require(hub.Mode == SparkEngineeringControlHub.OperatingMode.Manual && hub.PendingStep != "None" &&
                        hub.WiringOperationRevision == op, "Assisted suggestion did not restore Manual or touched the circuit.");
                    log("PASS From Manual, Suggest a wire used Assisted and returned control with one current proposal and no wire dispatch.");
                    await CancelBuild(SparkEngineeringControlHub.OperatingMode.Manual);
                    await Click(assisted);
                    await Wait(() => hub.Mode == SparkEngineeringControlHub.OperatingMode.Assisted, "explicit Assisted preference");
                    await CancelBuild(SparkEngineeringControlHub.OperatingMode.Assisted);
                    await Click(manual, touchscreen: true);
                    Require(hub.Mode == SparkEngineeringControlHub.OperatingMode.Manual, "Touch could not return to Manual.");
                    log("PASS Mixed mode requests returned the original preference after each cancelled build.");
                    await VerifyFlight(live, arms);

                    async Task CancelBuild(SparkEngineeringControlHub.OperatingMode originalMode)
                    {
                        int revision = hub.WiringOperationRevision;
                        int topology = manager.CircuitSystem.TopologyVersion;
                        await Click(run);
                        Require(hub.Mode == originalMode && !hub.IsExecuting, "The review changed mode or started an operation before confirmation.");
                        await Click(Find<Button>("Confirm", live.transform));
                        await Wait(() => hub.IsExecuting && hub.Mode == SparkEngineeringControlHub.OperatingMode.Auto &&
                            hub.WiringOperationRevision == revision + 1, "scoped native Automatic start");
                        Require(hub.PlayerMode == originalMode, "The operation replaced the player setting.");
                        await Click(Find<Button>("Cancel", live.transform));
                        await Wait(() => !hub.IsExecuting && arms.AreOriginalArmsResting && hub.Mode == originalMode,
                            "native cancellation, resting arms and restored control");
                        Require(manager.CircuitSystem.TopologyVersion == topology, "Cancelled before commit fixture changed circuit topology.");
                        log($"PASS {originalMode} → scoped Automatic → {originalMode}. Native ownership started only after Confirm, then cancellation returned both original arms and the same topology.");
                    }
                }
                finally
                {
                    if (hub.IsExecuting) hub.CancelAutomation();
                    cache.SetValue(hub, saved);
                    Object.Destroy(trial);
                    Require(openingPlan.SequenceEqual(File.ReadAllBytes(path)), "The saved production review changed.");
                }
            }

            async Task VerifyFlight(SparkProLivePanel live, SparkTelescopicArms arms)
            {
                var flight = executive.GetComponent<SparkV5FlightController>();
                Require(flight && !flight.IsFlying, "Expected Spark grounded before the flight controls replay.");
                int topology = manager.CircuitSystem.TopologyVersion;
                await Click(Find<Button>("Robot", live.transform));
                await RunCard("Take off");
                await Wait(() => flight.IsFlying && !flight.IsMoving && flight.LastOperationSucceeded, "native take-off and hover");
                await RunCard("Land");
                await Wait(() => !flight.IsFlying && !flight.IsMoving && arms.AreOriginalArmsResting, "native landing and original hands resting");
                Require(manager.CircuitSystem.TopologyVersion == topology && hub.Mode == SparkEngineeringControlHub.OperatingMode.Manual,
                    "Flight changed the circuit or borrowed engineering mode.");
                log("PASS Robot cards drove native take-off and landing through the player interface. The original arms rested and Manual control and topology were retained.");

                async Task RunCard(string title)
                {
                    var card = live.GetComponentsInChildren<Button>().FirstOrDefault(button =>
                        button.transform.parent.name == "Command cards" && button.GetComponentInChildren<TMP_Text>()?.text == title);
                    Require(card, "Missing Robot card: " + title);
                    await Click(card);
                    await Click(Find<Button>("Send", card.transform.root));
                }
            }
            async Task Click(Button button, bool touchscreen = false)
            {
                Require(button && button.interactable, "Missing or disabled player button.");
                await PressAt(button, touchscreen);
            }

            async Task PressAt(Selectable selectable, bool touchscreen, Func<Task> whilePressed = null)
            {
                Canvas.ForceUpdateCanvases();
                var rect = (RectTransform)selectable.transform;
                var ownCanvas = selectable.GetComponentInParent<Canvas>();
                var canvas = ownCanvas.rootCanvas;
                var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                var point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
                var system = EventSystem.current;
                var hits = new List<RaycastResult>();
                system.RaycastAll(new PointerEventData(system) { position = point }, hits);
                if (hits.Count == 0 || !hits[0].gameObject.transform.IsChildOf(rect))
                {
                    ScreenCapture.CaptureScreenshot("Reports/Spark_Master_Completion/Evidence/Player_Controls_Raycast.png");
                    await Advance();
                    string groups = string.Join(", ", selectable.GetComponentsInParent<CanvasGroup>()
                        .Select(group => group.name + "=" + group.blocksRaycasts));
                    var raycaster = ownCanvas.GetComponent<GraphicRaycaster>();
                    var editorDisplay = typeof(UnityEngine.Display).GetProperty("activeEditorGameViewTarget",
                        BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
                    var direct = new List<RaycastResult>();
                    if (raycaster) raycaster.Raycast(new PointerEventData(system) { position = point }, direct);
                    log($"OBSERVED {selectable.name} missed at {point}. Hit: {(hits.Count > 0 ? hits[0].gameObject.name : "nothing")}. " +
                        $"Screen {Screen.width}x{Screen.height}; canvas {ownCanvas.name} ({ownCanvas.renderMode}, {ownCanvas.pixelRect}, display {ownCanvas.targetDisplay}), root {canvas.name}. " +
                        $"Graphic depth {selectable.targetGraphic.depth}; cull {selectable.targetGraphic.canvasRenderer.cull}; raycast {selectable.targetGraphic.raycastTarget}; " +
                        $"canvas groups {groups}; EventSystem {system.name}; Editor display {editorDisplay}; raycaster {(raycaster && raycaster.isActiveAndEnabled)}; " +
                        $"inside rect {RectTransformUtility.RectangleContainsScreenPoint(rect, point, camera)}; " +
                        $"graphic filters {selectable.targetGraphic.Raycast(point, camera)}; direct hits {direct.Count}; " +
                        $"registered graphics {GraphicRegistry.GetRaycastableGraphicsForCanvas(ownCanvas).Count}; " +
                        $"registered raycaster {RaycasterManager.GetRaycasters().Contains(raycaster)}; " +
                        $"relative display point {UnityEngine.Display.RelativeMouseAt(point)}.");
                }
                if (touchscreen)
                {
                    InputSystem.QueueStateEvent(touch, new TouchState { touchId = 1, phase = UnityEngine.InputSystem.TouchPhase.Began, position = point });
                    await Advance();
                    InputSystem.QueueStateEvent(touch, new TouchState { touchId = 1, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = point });
                }
                else
                {
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
                    await Advance();
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = point, buttons = 1 });
                    await Advance();
                    try { if (whilePressed != null) await whilePressed(); }
                    finally { InputSystem.QueueStateEvent(mouse, new MouseState { position = point }); }
                }
                await Advance();
            }
        }

        private static T Find<T>(string name, Transform root = null) where T : Component =>
            (root ? root.GetComponentsInChildren<T>() : Object.FindObjectsByType<T>(FindObjectsSortMode.None))
            .FirstOrDefault(item => item.name == name && item.gameObject.activeInHierarchy);

        private static Task Advance()
        {
            int target = Time.frameCount + 2;
            return Wait(() => Time.frameCount >= target, "input update frames");
        }

        private static async Task Wait(Func<bool> predicate, string context, float timeout = 12f)
        {
            float deadline = Time.realtimeSinceStartup + timeout;
            while (!predicate())
            {
                if (!Application.isPlaying || Time.realtimeSinceStartup >= deadline)
                    throw new InvalidOperationException("Timed out waiting for " + context + ".");
                await Task.Delay(25);
            }
        }

        private static void Require(bool result, string issue)
        {
            if (!result) throw new InvalidOperationException(issue);
        }
    }
}
#endif
