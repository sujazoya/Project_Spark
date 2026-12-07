#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using ProjectSpark.Gameplay;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static partial class SparkPlayerControlsVerification
    {
        private const string ExecutionRequest = "Logs/SparkWorkbench/player-execution.request";
        private const string ExecutionLedger = "Reports/Spark_Master_Completion/Evidence/Player_Execution_Checkpoint.json";
        private const string QueueKey = "ProjectSpark.PlayerControls.ExecutionQueue";
        private const string MainMenu = "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";
        private const string Pro = "Assets/ProjectSpark/SparkV5/Pro/Integration/";
        private const string Gameplay = "Assets/My_Assets/_Project_Spark/Scripts/ProjectSpark/";
        private const int BatchLimit = 30;
        private enum ResultKind { Answer, Authorization, Prerequisite, Mode, DemonstrationStart, DemonstrationStep, DemonstrationStop, Hologram, Flight, Derived }
        private sealed class RouteCase
        {
            public readonly string Id;
            public readonly string Expected;
            public readonly ResultKind Kind;
            public readonly bool Selected;
            public readonly string Value;
            public string SmartRevision { get; set; }
            public string Family { get; set; }

            public RouteCase(string id, string expected, ResultKind kind = ResultKind.Answer, bool Selected = false, string value = "")
            {
                Id = id;
                Expected = expected;
                Kind = kind;
                this.Selected = Selected;
                Value = value;
            }
        }

        // A catalog entry alone does not authorize replay. Register only cases with a safe
        // authored setup and a result check. Other catalog entries stay in the same ledger.
        private static readonly RouteCase[] ExecutionCases =
        {
            new("work.progress", "Level progress:"), new("work.inventory", "inventory"),
            new("work.power", "current limit", Selected: true), new("work.hint", "Progress:"),
            new("work.voltage", "relative to", Selected: true),
            new("work.current", "authored terminal direction", Selected: true),
            new("work.resistance", "effective", Selected: true), new("work.watts", "calculated from", Selected: true),
            new("wire.engineering", "tool owner=Player"), new("wire.explain", "Evaluator:"),
            new("wire.explain.next", "Pending reviewed suggestion:"), new("wire.explain.failure", "Last native tool result:"),
            new("wire.failure", "native wiring"), new("wire.native.status", "Native player wire port:"),
            new("wire.record.status", "recording"), new("arm.status", "original-hand arms: rig=True"),
            new("flight.status", "Flight landed"), new("lab.help", "Action commands:"),
            new("lab.preview", "reviewed assisted"), new("lab.status", ""),
            new("device.list", "PHYSICAL DEVICE PORTS"), new("device.status", "busy=False"),
            new("mission.status", "MISSION ADVISOR"), new("teach.models", "resistor"),
            new("omega.context_status", "Evidence: CURRENT"), new("omega.context_objectives", "Authored objectives:"),
            new("omega.context_selection", "No active-layout selection"), new("omega.context_operations", "Native operation observations"),
            new("omega.context_readiness", "Evidence: CURRENT"), new("omega.forge_tools", "Native reviewed Wire Tool"),
            new("omega.forge_status", "FORGE operation"), new("omega.forge_recover", "Original arms report rest"),
            new("omega.chronos_plan", "ISOLATED TIME CONTROL"), new("omega.mission_audit", "evaluator passed"),
            new("omega.spectrum_status", "SPECTRUM"), new("omega.motion_status", "original-hand arms"),
            new("omega.fusion_status", "Protocol"), new("omega.prime_status", "PRIME"),
            new("omega.absolute_status", "Native busy:"), new("omega.overlord_status", "OVERLORD"),
            new("omega.phoenix_history", "Run PHOENIX diagnosis", ResultKind.Prerequisite), new("omega.intent_help", "INTENT: ask"),
            new("omega.library", "resistor"), new("omega.creator_inventory", "Choose a candidate first", ResultKind.Prerequisite),
            new("wire.draw", "approved", ResultKind.Authorization), new("wire.approved", "approved", ResultKind.Authorization),
            new("wire.continue", "approved", ResultKind.Authorization), new("wire.suggest", "approved", ResultKind.Authorization),
            new("wire.preview", "Construction blocked: No unique approved", ResultKind.Authorization),
            new("wire.approve", "Suggest next wire", ResultKind.Prerequisite),
            new("wire.pause", "No construction in progress", ResultKind.Prerequisite),
            new("wire.resume", "No paused construction", ResultKind.Prerequisite),
            new("device.approve", "Propose a device action first", ResultKind.Prerequisite),
            new("device.on", "no controllable device port", ResultKind.Prerequisite),
            new("device.off", "no controllable device port", ResultKind.Prerequisite),
            new("mode.assisted", "Assisted", ResultKind.Mode), new("mode.auto", "Auto", ResultKind.Mode),
            new("demo.diode", "diode", ResultKind.DemonstrationStart),
            new("demo.switch", "switch", ResultKind.DemonstrationStart),
            new("demo.meter", "multimeter", ResultKind.DemonstrationStart),
            new("demo.status", "next", ResultKind.DemonstrationStep),
            new("demo.repeat", "", ResultKind.DemonstrationStep),
            new("demo.next", "", ResultKind.DemonstrationStep),
            new("demo.stop", "Demonstration stopped", ResultKind.DemonstrationStop),
            new("teach.definition", "Resistor:", value: "resistor"),
            new("teach.model", "resistor", ResultKind.Hologram, value: "resistor"),
            new("teach.model.close", "Teaching model closed", ResultKind.Hologram),
            new("flight.up", "airborne", ResultKind.Flight), new("flight.hover", "airborne", ResultKind.Flight),
            new("flight.down", "landed", ResultKind.Flight),
            new("omega.workflow_status", "WORKFLOW"), new("omega.recovery_status", "RECOVERY"),
            new("omega.supervisor_status", "SUPERVISOR"), new("omega.matrix_plan", "MATRIX"),
            new("omega.sentinel_plan", "SENTINEL"), new("omega.generator_plan", "GENERATOR"),
            new("omega.field_status", "No telekinetic session"), new("omega.absolute_catalog", "Registered OMEGA command entries:"),
            new("omega.absolute_history", "No session history"), new("omega.prime_history", "Historical outcomes only"),
            new("omega.warp_history", "WARP"),
        };

        [InitializeOnLoadMethod]
        private static void BindExecutionQueue() =>
            EditorApplication.playModeStateChanged += ContinueExecutionQueue;

        [MenuItem("Project Spark/SUPER AI/Verification/Resume Player Execution")]
        private static void ResumePlayerExecution()
        {
            QueueExecutionBatch("next");
            SessionState.SetBool(QueueKey, true);
        }

        [MenuItem("Project Spark/SUPER AI/Verification/Retry Unresolved Player Execution")]
        private static void RetryPlayerExecution()
        {
            QueueExecutionBatch("retry");
            SessionState.SetBool(QueueKey, true);
        }

        private static void QueueExecutionBatch(string request)
        {
            SparkGrandOmegaAbsoluteVerification.Enqueue("master-player-controls");
            File.WriteAllText(ExecutionRequest, request);
        }

        private static void ContinueExecutionQueue(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(QueueKey, false)) return;
            EditorApplication.delayCall += () =>
            {
                if (!SessionState.GetBool(QueueKey, false)) return;
                SessionState.EraseBool(QueueKey);
                if (!File.Exists(ExecutionRequest) || !File.Exists(Report)) return;
                string request = File.ReadAllText(ExecutionRequest).Trim();
                File.Delete(ExecutionRequest);
                var latest = File.ReadLines(Report).LastOrDefault(line => line.StartsWith("PASS Player execution batch checkpointed ", StringComparison.Ordinal));
                if (latest == null || !File.Exists(ExecutionLedger)) return;
                var ledger = JObject.Parse(File.ReadAllText(ExecutionLedger));
                bool pending = request == "retry"
                    ? ((JObject)ledger["results"]).Properties().Any(row =>
                        ((string)row.Value["result"] is "Unresolved" or "Interrupted") && (int)row.Value["attempts"] < 2)
                    : !latest.EndsWith("Remaining eligible 0.", StringComparison.Ordinal);
                if (pending)
                {
                    QueueExecutionBatch(request);
                    SessionState.SetBool(QueueKey, true);
                }
            };
        }

        private static async Task VerifyExecutionBatch(SparkProLivePanel live, SparkProExecutive spark,
            SparkEngineeringControlHub hub, LevelGamePlayManager manager, Mouse mouse,
            Func<Button, bool, Task> click, Func<bool> checkpointPreserved, Action<string> log)
        {
            string request = File.ReadAllText(ExecutionRequest).Trim();
            if (request == "touch")
            {
                await VerifyMissingTouchCards(live, hub, manager, click, checkpointPreserved, log);
                return;
            }
            if (request == "natural")
            {
                await VerifyNaturalLanguageInput(live, spark, hub, manager, click, checkpointPreserved, log);
                return;
            }
            if (request == "review")
            {
                InspectAuthoredConstructionReviews(log);
                return;
            }
            bool recovering = request == ProjectSpark.AutoQA.Editor.SparkAutoQAStudio.RecoveryFixture;
            bool comparingMechanical = request == ProjectSpark.AutoQA.Editor.SparkAutoQAStudio.MechanicalComparisonRequest;
            Require(recovering || comparingMechanical || request is "next" or "retry" or "device" or "animation-certification" or "animation-landing" or "animation-guided" or "animation-personality", "Use a supported player verification request.");
            var catalog = SparkNexusCatalog.Native().Where(command => !command.DeveloperOnly).ToDictionary(command => command.Id);
            var fixtures = ExecutionCases.ToDictionary(item => item.Id);
            Require(fixtures.Keys.All(catalog.ContainsKey), "A player fixture refers to an unavailable catalog route.");
            var ledger = File.Exists(ExecutionLedger) ? JObject.Parse(File.ReadAllText(ExecutionLedger)) : new JObject();
            var results = (JObject)(ledger["results"] ?? (ledger["results"] = new JObject()));
            int requestedLevelNumber = recovering ? ProjectSpark.AutoQA.Editor.SparkAutoQAStudio.RequestedRecoveryLevel() : 21;
            int slot = manager.GetCampaignLevelIndices().Single(index => manager.GetLevel(index).LevelNumber == requestedLevelNumber);
            bool speak = spark.SpeakAnswers;
            var progression = manager.LevelProgression;
            bool progressionEnabled = progression && progression.enabled;
            using var settings = new SerializedObject(manager);
            var enforce = settings.FindProperty("enforceProgressionAccess");
            var advance = settings.FindProperty("autoAdvanceOnCompletion");
            bool previousEnforce = enforce.boolValue, previousAdvance = advance.boolValue;
            var research = CaptureTestPreferences();
            spark.SetSpeakAnswers(false);
            if (progression) progression.enabled = false;
            enforce.boolValue = false;
            advance.boolValue = false;
            settings.ApplyModifiedPropertiesWithoutUndo();
            try
            {
                Require(manager.StartLevel(slot), $"Cannot prepare authored Level {requestedLevelNumber} without writing player progress.");
                await Wait(() => manager.ActiveLevel && manager.ActiveLevel.LevelNumber == requestedLevelNumber &&
                    manager.LayoutLoader.ActiveLayout && manager.HasCurrentElectricalEvaluation, $"authored Level {requestedLevelNumber} evaluator");
                if (recovering)
                {
                    await ProjectSpark.AutoQA.Editor.SparkAutoQAStudio.RunRecovery(spark, click, checkpointPreserved, log);
                    return;
                }
                if (comparingMechanical)
                {
                    await ProjectSpark.AutoQA.Editor.SparkAutoQAStudio.RunMechanicalComparison(spark, click, checkpointPreserved, log);
                    return;
                }
                if (request is "animation-certification" or "animation-landing" or "animation-guided" or "animation-personality")
                {
                    await ProjectSpark.AutoQA.Editor.SparkAutoQAStudio.RunCertification(spark, click, checkpointPreserved, log,
                        landingRegression: request == "animation-landing", guidedRun: request == "animation-guided",
                        personalityRun: request == "animation-personality");
                    return;
                }
                if (!live.Visible) await click(Find<Button>("Open Spark Live"), false);
                await Wait(() => live.Visible, "Spark Live after the authored level transition");
                if (!live.GetComponentsInChildren<SparkNexusPanel>().Any(item => item.Visible))
                    await click(Find<Button>("NEXUS tab", live.transform), false);
                await Wait(() => live.GetComponentsInChildren<SparkNexusPanel>().Any(item => item.Visible),
                    "production Actions after level transition");
                string layout = AssetDatabase.GetAssetPath(manager.LayoutLoader.ActiveSourcePrefab);
                string level = AssetDatabase.GetAssetPath(manager.ActiveLevel);
                Require(!string.IsNullOrEmpty(layout) && !string.IsNullOrEmpty(level), "Cannot fingerprint authored inputs.");
                string sceneDigest = DigestFile(MainMenu);
                string shared = Fingerprint(level, layout, sceneDigest);
                var cases = ExecutionCases.Concat(DeriveExecutionCases(catalog, fixtures.Keys)).ToArray();
                var revisions = cases.ToDictionary(item => item.Id, item => RouteRevision(shared, item, catalog[item.Id]));
                var pending = cases.Where(item => NeedsRun(item, request == "retry"))
                    .OrderBy(item => results[item.Id] != null).Take(BatchLimit).ToArray();
                ledger["run"] = DateTimeOffset.Now.ToString("O");
                ledger["unity"] = Application.unityVersion;
                ledger["graphics"] = SystemInfo.graphicsDeviceType.ToString();
                ledger["viewport"] = $"{Screen.width}x{Screen.height}";
                ledger["level"] = 21;
                ledger["scene_sha256"] = sceneDigest;
                ledger["interrupted_route"] = null;
                Publish();

                var nexus = live.GetComponentsInChildren<SparkNexusPanel>().Single(item => item.Visible);
                var browser = Find<ScrollRect>("Command browser", nexus.transform);
                var search = Find<TMP_InputField>("Search Spark actions", nexus.transform);
                var selection = typeof(SparkNexusPanel).GetField("selected", BindingFlags.Instance | BindingFlags.NonPublic);
                var previewField = typeof(SparkNexusPanel).GetField("preview", BindingFlags.Instance | BindingFlags.NonPublic);
                var workflowField = typeof(SparkNexusPanel).GetField("workflow", BindingFlags.Instance | BindingFlags.NonPublic);
                var workflow = (SparkNexusWorkflow)workflowField.GetValue(nexus);
                var demo = spark.GetComponent<SparkLabDemonstrationDirector>();
                var flight = spark.GetComponent<SparkV5FlightController>();
                var arms = spark.GetComponent<SparkTelescopicArms>();
                var preview = (TMP_Text)previewField.GetValue(nexus);
                if (request == "device")
                {
                    await VerifyIsolatedDevicePort(spark, manager, hub, nexus, workflow, click, OpenCard, FillParameter, checkpointPreserved, log);
                    return;
                }
                foreach (var item in pending)
                {
                    string revision = revisions[item.Id];
                    int attempts = (string)results[item.Id]?["revision"] == revision ? (int?)results[item.Id]?["attempts"] ?? 0 : 0;
                    var row = new JObject { ["revision"] = revision, ["attempts"] = attempts + 1, ["level"] = 21,
                        ["input"] = "Game View mouse", ["result"] = "Interrupted", ["intent"] = item.Id,
                        ["started"] = DateTimeOffset.Now.ToString("O"), ["trace"] = Report,
                        ["selected_card"] = false, ["submit_input"] = false, ["expected"] = item.Expected };
                    results[item.Id] = row;
                    ledger["interrupted_route"] = item.Id;
                    Publish();
                    var originalMode = hub.Mode;
                    var preference = hub.PlayerMode;
                    int operation = hub.WiringOperationRevision, topology = manager.CircuitSystem.TopologyVersion;
                    try
                    {
                        Func<string, Task<string>> setup = async (string id) =>
                        {
                            await OpenCard(id);
                            string parameter = id switch
                            {
                                "teach.model" => "resistor", "teach.lesson" => "level 21", "teach.answer" => "the capacitor stores charge",
                                _ => ContinuationInputs.GetValueOrDefault(id)
                            };
                            if (parameter != null) FillParameter(parameter);
                            var control = Find<Button>("Send", nexus.transform);
                            Require(control && control.interactable, "Setup card unavailable: " + id + ". " + preview.text);
                            await click(control, false);
                            if (workflow.LastCommandId == id && workflow.Stage == NexusStage.AwaitingApproval && IsIsolatedConfirmation(id))
                                await click(Find<Button>("Confirm", nexus.transform), false);
                            Require(workflow.LastCommandId == id && workflow.Stage == NexusStage.Answered,
                                "Setup did not complete through the player card: " + id);
                            return workflow.Detail;
                        };
                        if (item.Selected)
                        {
                            await click(Find<Button>("Close", live.transform), false);
                            bool selected = await SelectWorkbenchComponent(spark, mouse,
                                item.Id == "work.power" ? "PowerSupply" : "resistor");
                            await click(Find<Button>("Open Spark Live"), false);
                            await Wait(() => live.Visible, "Spark Live after workbench selection");
                            if (!nexus.Visible) await click(Find<Button>("NEXUS tab", live.transform), false);
                            Require(selected, "No matching authored component under the unobstructed Game View pointer.");
                            row["native_selection"] = spark.ActiveSelectionController.SelectedObject.name;
                        }
                        if (item.Kind is ResultKind.DemonstrationStep or ResultKind.DemonstrationStop && demo && !demo.HasDemonstration)
                            await StageDemo();
                        if (item.Kind == ResultKind.Hologram && item.Id == "teach.model.close" && spark.Hologram.CurrentId.Length == 0)
                        {
                            await OpenCard("teach.model");
                            FillParameter("resistor");
                            await click(Find<Button>("Send", nexus.transform), false);
                            Require(Contains(spark.Hologram.CurrentId, "resistor"), "Teaching model prerequisite did not open.");
                        }
                        if (item.Kind == ResultKind.Flight)
                            Require(flight && arms && !flight.IsMoving, "The native flight or original-arm owner is unavailable.");
                        if (item.Kind == ResultKind.Flight && item.Id != "flight.up" && !flight.IsFlying)
                            await MoveForSetup("flight.up", true);
                        var verifyDerived = item.Kind == ResultKind.Derived
                            ? await PrepareDerived(item, spark, manager, setup)
                            : null;
                        await OpenCard(item.Id);
                        row["selected_card"] = true;
                        if (item.Value.Length > 0)
                        {
                            FillParameter(item.Value);
                            row["parameter_origin"] = "Editor fixture arranges the visible field";
                        }
                        var send = Find<Button>("Send", nexus.transform);
                        if (item.Kind == ResultKind.Prerequisite)
                        {
                            Require(!send.interactable && Contains(preview.text, item.Expected), "Expected live prerequisite was not shown.");
                            row["response"] = preview.text;
                            row["result"] = "Expected prerequisite";
                        }
                        else
                        {
                            Require(send.interactable, "Player cannot send this card. " + preview.text);
                            bool simulatedTouch = item.Kind == ResultKind.Derived;
                            await click(send, simulatedTouch);
                            if (simulatedTouch) row["input"] = "Game View simulated touch";
                            row["submit_input"] = true;
                            Require(workflow.LastCommandId == item.Id, "Spark Live routed to a different intent.");
                            if (item.Kind == ResultKind.Derived && IsIsolatedConfirmation(item.Id))
                            {
                                Require(workflow.Stage == NexusStage.AwaitingApproval && !hub.IsExecuting &&
                                    hub.Mode == originalMode && hub.WiringOperationRevision == operation &&
                                    manager.CircuitSystem.TopologyVersion == topology,
                                    "An isolated command ran before the player confirmation.");
                                await click(Find<Button>("Confirm", nexus.transform), true);
                                row["confirmation"] = "Simulated touch, isolated gameplay command";
                            }
                            row["stage"] = workflow.Stage.ToString();
                            row["response"] = workflow.Detail;
                            if (item.Kind == ResultKind.Derived)
                            {
                                Require(workflow.Stage == NexusStage.Answered, "Derived route did not reach its audited outcome: " + workflow.Detail);
                                row["native_state"] = await verifyDerived(workflow.Detail);
                                row["derived_family"] = item.Family;
                                row["smart_revision"] = item.SmartRevision;
                                row["result"] = "Verified execution";
                            }
                            else if (item.Kind == ResultKind.Authorization)
                            {
                                bool rejected = workflow.Stage == NexusStage.Failed ||
                                    item.Id == "wire.preview" && workflow.Stage == NexusStage.Answered;
                                Require(rejected && Contains(workflow.Detail, item.Expected) &&
                                    !Find<Button>("Confirm", nexus.transform), "Expected production approval gate did not reject the request.");
                                row["result"] = "Expected authorization";
                            }
                            else if (item.Kind == ResultKind.Mode)
                            {
                                if (catalog[item.Id].RequiresPlayerConfirmation)
                                {
                                    Require(workflow.Stage == NexusStage.AwaitingApproval && hub.Mode == originalMode &&
                                        hub.WiringOperationRevision == operation && !hub.IsExecuting,
                                        "The mode changed before the player confirmed.");
                                    await click(Find<Button>("Confirm", nexus.transform), true);
                                    row["confirmation"] = "Simulated touch";
                                }
                                var targetMode = Enum.Parse<SparkEngineeringControlHub.OperatingMode>(item.Expected);
                                Require(workflow.Stage == NexusStage.Succeeded && hub.Mode == targetMode && hub.PlayerMode == targetMode,
                                    "The explicit player mode did not become active.");
                                row["native_state"] = hub.Mode.ToString();
                                string restore = originalMode switch
                                {
                                    SparkEngineeringControlHub.OperatingMode.Auto => "mode.auto",
                                    SparkEngineeringControlHub.OperatingMode.Assisted => "mode.assisted",
                                    _ => "mode.manual"
                                };
                                await OpenCard(restore);
                                await click(Find<Button>("Send", nexus.transform), false);
                                if (workflow.Stage == NexusStage.AwaitingApproval)
                                    await click(Find<Button>("Confirm", nexus.transform), false);
                                row["result"] = "Verified execution";
                            }
                            else if (item.Kind == ResultKind.Flight)
                            {
                                bool airborne = item.Id != "flight.down";
                                await Wait(() => flight && flight.IsFlying == airborne && !flight.IsMoving &&
                                    flight.LastOperationSucceeded && arms && arms.AreOriginalArmsResting, "native flight outcome", 14f);
                                Require(flight.VisualPlume && flight.VisualPlume.enabled,
                                    "The native flight plume was not visible at the resulting pose.");
                                row["native_state"] = airborne ? "Airborne at rest" : "Landed, original arms at rest";
                                row["visual_state"] = "Native propulsion renderer enabled";
                                if (airborne) await MoveForSetup("flight.down", false);
                                row["result"] = "Verified execution";
                            }
                            else
                            {
                                Require(workflow.Stage == NexusStage.Answered && Contains(workflow.Detail, item.Expected), "Player route did not return its expected outcome.");
                                if (item.Id == "lab.status")
                                    Require(workflow.Detail == spark.GetComponent<SparkLabAutonomyAgent>().LastStatus,
                                        "Player readback differed from the native lab owner's status.");
                                if (item.Kind == ResultKind.DemonstrationStart)
                                    Require(demo && demo.HasDemonstration && Contains(demo.Status, item.Expected), "Native demonstration state did not start.");
                                if (item.Kind == ResultKind.DemonstrationStep)
                                    Require(demo && demo.HasDemonstration && Contains(demo.Status, "step"), "Native demonstration step was lost.");
                                if (item.Kind == ResultKind.DemonstrationStop)
                                    Require(demo && !demo.HasDemonstration, "Native demonstration stayed active.");
                                if (item.Kind == ResultKind.Hologram)
                                {
                                    var projection = GameObject.Find("SparkTeachingProjection");
                                    bool open = item.Id == "teach.model";
                                    Require(open ? spark.Hologram.CurrentId == item.Value && projection &&
                                        projection.GetComponentInChildren<Renderer>() && !projection.GetComponentInChildren<Collider>() :
                                        spark.Hologram.CurrentId.Length == 0 && !projection, "Teaching rendering state did not match the action.");
                                    row["native_state"] = open ? "Render-only teaching model displayed" : "Teaching model cleared";
                                }
                                else if (item.Kind != ResultKind.Answer) row["native_state"] = demo.Status;
                                row["result"] = "Verified execution";
                            }
                        }
                        Require(!hub.IsExecuting && hub.Mode == originalMode && hub.PlayerMode == preference &&
                            hub.WiringOperationRevision == operation && manager.CircuitSystem.TopologyVersion == topology &&
                            manager.HasCurrentElectricalEvaluation && manager.ActiveLevel.LevelNumber == 21 && checkpointPreserved(),
                            "Circuit, mode, ownership, or campaign state changed unexpectedly.");
                        row["preserved"] = true;
                        row["result_scope"] = item.Kind switch
                        {
                            ResultKind.Answer => "Readback",
                            ResultKind.Mode => "Player mode state",
                            ResultKind.Flight => "Native flight and arm-rest state",
                            ResultKind.Hologram => "Render-only teaching state",
                            ResultKind.Derived => "Shared outcome contract verified through player input",
                            ResultKind.Authorization or ResultKind.Prerequisite => "Admission",
                            _ => "Teaching state"
                        };
                        log($"PLAYER EXECUTION | {item.Id} | {row["result"]}");
                    }
                    catch (InvalidOperationException error)
                    {
                        row["result"] = "Unresolved";
                        row["reason"] = error.Message;
                        log($"OPEN PLAYER EXECUTION | {item.Id} | {error.Message}");
                    }
                    row["finished"] = DateTimeOffset.Now.ToString("O");
                    ledger["interrupted_route"] = null;
                    Publish();
                    if (!checkpointPreserved() || hub.IsExecuting || hub.Mode != originalMode ||
                        (flight && (flight.IsFlying || flight.IsMoving)) ||
                        manager.CircuitSystem.TopologyVersion != topology)
                        throw new InvalidOperationException("Stopped the batch after a player-state preservation failure.");
                }
                Require(sceneDigest == DigestFile(MainMenu) && checkpointPreserved(), "Saved MainMenu or campaign checkpoint changed.");
                log($"PASS Player execution batch checkpointed {pending.Length} routes. Remaining eligible {cases.Count(item => NeedsRun(item, false))}.");

                bool NeedsRun(RouteCase item, bool retry)
                {
                    var existing = results[item.Id];
                    if ((string)existing?["revision"] != revisions[item.Id]) return true;
                    string state = (string)existing?["result"];
                    return (state == "Interrupted" || retry && state == "Unresolved") &&
                        (int?)existing?["attempts"] < 2;
                }

                void Publish()
                {
                    ledger["routes"] = new JObject(catalog.Keys.Select(id =>
                    {
                        bool eligible = revisions.TryGetValue(id, out string revision);
                        var result = results[id];
                        string state = !eligible ? "Needs authored execution fixture" :
                            (string)result?["revision"] != revision ? "Pending" : (string)result["result"];
                        return new JProperty(id, new JObject { ["state"] = state, ["revision"] = revision });
                    }));
                    ledger["counts"] = new JObject(((JObject)ledger["routes"]).Properties()
                        .GroupBy(entry => (string)entry.Value["state"]).Select(group => new JProperty(group.Key, group.Count())));
                    Directory.CreateDirectory(Path.GetDirectoryName(ExecutionLedger));
                    string temporary = ExecutionLedger + ".next";
                    File.WriteAllText(temporary, ledger.ToString());
                    if (File.Exists(ExecutionLedger)) File.Replace(temporary, ExecutionLedger, null);
                    else File.Move(temporary, ExecutionLedger);
                }

                async Task OpenCard(string id)
                {
                    if (!live.Visible)
                    {
                        await click(Find<Button>("Open Spark Live"), false);
                        await Wait(() => live.Visible, "Spark Live after a visual action");
                    }
                    if (!nexus.Visible) await click(Find<Button>("NEXUS tab", live.transform), false);
                    await Wait(() => nexus.Visible, "Actions after a visual action");
                    // Fixture arrangement only. The card and Send are real input events.
                    search.text = catalog[id].Phrase;
                    await Advance();
                    var card = Find<Button>(id, browser.transform);
                    Require(card, "Action search did not expose the authored card.");
                    await RevealExecutionCard(browser, card);
                    await click(card, false);
                    if (((NexusCommand)selection.GetValue(nexus))?.Id != id)
                    {
                        await RevealExecutionCard(browser, card);
                        await click(card, true);
                    }
                    Require(((NexusCommand)selection.GetValue(nexus))?.Id == id, "Game View input did not select the expected card.");
                }

                async Task StageDemo()
                {
                    await OpenCard("demo.meter");
                    await click(Find<Button>("Send", nexus.transform), false);
                    Require(demo && demo.HasDemonstration, "The contextual demonstration could not be started through its player card.");
                }

                void FillParameter(string value)
                {
                    var input = Find<TMP_InputField>("Command parameter", nexus.transform);
                    Require(input, "No production parameter field is visible.");
                    input.text = value;
                }

                async Task MoveForSetup(string id, bool airborne)
                {
                    await OpenCard(id);
                    await click(Find<Button>("Send", nexus.transform), false);
                    await Wait(() => flight && flight.IsFlying == airborne && !flight.IsMoving &&
                        flight.LastOperationSucceeded, "native flight prerequisite or cleanup", 14f);
                }
            }
            finally
            {
                RestoreTestPreferences(research);
                spark.SetSpeakAnswers(speak);
                if (progression) progression.enabled = progressionEnabled;
                settings.Update();
                enforce.boolValue = previousEnforce;
                advance.boolValue = previousAdvance;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static async Task RevealExecutionCard(ScrollRect browser, Button card)
        {
            Canvas.ForceUpdateCanvases();
            var viewport = browser.viewport.rect;
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(browser.viewport, card.transform);
            float limit = Mathf.Max(0f, browser.content.rect.height - viewport.height);
            if (limit > 0f && (bounds.min.y < viewport.yMin + 4f || bounds.max.y > viewport.yMax - 4f))
            {
                browser.StopMovement();
                browser.verticalNormalizedPosition = Mathf.Clamp01(browser.verticalNormalizedPosition -
                    (viewport.center.y - bounds.center.y) / limit);
                await Advance();
            }
        }

        private static async Task<bool> SelectWorkbenchComponent(SparkProExecutive spark, Mouse mouse, string name)
        {
            var selection = spark.ActiveSelectionController;
            if (!selection || !selection.SelectionCamera) return false;
            var camera = selection.SelectionCamera;
            var hits = new List<RaycastResult>();
            foreach (var part in spark.ActiveLevelManager.LayoutLoader.ActiveLayout.GetComponentsInChildren<SparkSelectable>())
            {
                if (!Contains(part.name, name)) continue;
                if (selection.SelectedObject == part) return true;
                foreach (var collider in part.GetComponentsInChildren<Collider>())
                {
                    Vector3 projected = camera.WorldToScreenPoint(collider.bounds.center);
                    Vector2 point = projected;
                    if (projected.z <= 0f || !camera.pixelRect.Contains(point) ||
                        !selection.TryGetSelectableUnderPointer(point, out var candidate, out _) || candidate != part) continue;
                    hits.Clear();
                    EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
                    if (hits.Any(hit => hit.module is GraphicRaycaster)) continue;
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
                    await Advance();
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = point, buttons = 1 });
                    await Advance();
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
                    await Advance();
                    if (selection.SelectedObject == part) return true;
                }
            }
            return false;
        }

        private static bool Contains(string text, string expected) =>
            expected.Length == 0 || text?.IndexOf(expected, StringComparison.OrdinalIgnoreCase) >= 0;

        private static string Fingerprint(string level, string layout, string sceneDigest)
        {
            var input = new[] { Pro + "Nexus/SparkNexusCatalog.cs", Pro + "Nexus/SparkNexusPanel.cs",
                Pro + "Nexus/SparkNexusWorkflow.cs", Pro + "Nexus/SparkNexusContext.cs", Pro + "SparkProExecutive.cs",
                Pro + "SparkProLivePanel.cs", Pro + "SparkEngineeringControlHub.cs", Pro + "SparkLabDemonstrationDirector.cs",
                Pro + "SparkV5FlightController.cs", Pro + "SparkTelescopicArms.cs",
                Pro + "Editor/SparkPlayerControlsVerification.cs", Pro + "Editor/SparkPlayerControlsVerification.Execution.cs",
                Gameplay + "Gameplay/SparkGameplayController.cs", Gameplay + "Levels/LevelGamePlayManager.cs",
                Gameplay + "Electrical/SparkElectricalSolver.cs", "Packages/packages-lock.json" };
            return DigestText(string.Join("\n", input.Select(path => path + " " + DigestFile(path))) +
                $"\n{sceneDigest}\n{AssetDatabase.GetAssetDependencyHash(level)}\n{AssetDatabase.GetAssetDependencyHash(layout)}\n" +
                $"{Application.unityVersion}\n{EditorUserBuildSettings.activeBuildTarget}");
        }

        private static string RouteRevision(string shared, RouteCase item, NexusCommand command)
        {
            // Per-family implementations change independently of the shared input gateway.
            var paths = new List<string>();
            if (command.Capability == NexusCapability.Ability)
            {
                paths.Add(Pro + "SparkSuperAbilityDirector.cs");
                string family = command.Id.Substring("omega.".Length).Split('_')[0];
                paths.AddRange(Directory.GetFiles(Pro, "SparkSuperAbilityDirector.*.cs").Where(path =>
                    Path.GetFileNameWithoutExtension(path).EndsWith("." + family, StringComparison.OrdinalIgnoreCase)));
            }
            if (command.Id.StartsWith("work.", StringComparison.Ordinal))
            {
                paths.Add(Gameplay + "AI/Tutorial System/Runtime/SparkAIUnifiedAssistant.cs");
                paths.Add(Gameplay + "AI/Tutorial System/Runtime/SparkAIObjectiveReasoner.cs");
            }
            if (item.Kind == ResultKind.Derived)
                paths.Add(Pro + "Editor/SparkPlayerControlsVerification.Derived.cs");
            return DigestText($"{shared}\n{item.Id}\n{item.Expected}\n{item.Kind}\n{item.Selected}\n{item.Value}\n{command.Phrase}\n{item.SmartRevision}\n" +
                string.Join("\n", paths.OrderBy(path => path, StringComparer.Ordinal).Select(DigestFile)));
        }

        private static string DigestFile(string path)
        {
            using var input = File.OpenRead(path);
            using var hash = SHA256.Create();
            return BitConverter.ToString(hash.ComputeHash(input)).Replace("-", "");
        }

        private static string DigestText(string text)
        {
            using var hash = SHA256.Create();
            return BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text))).Replace("-", "");
        }
    }
}
#endif
