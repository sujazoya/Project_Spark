#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using ProjectSpark.AI;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.Gameplay;
using ProjectSpark.UI.VisualTeaching;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static partial class SparkPlayerControlsVerification
    {
        private const string ContinuationSource = Pro + "Editor/SparkPlayerControlsVerification.Continuation.cs";
        private static readonly Dictionary<string, string> ContinuationInputs = new(StringComparer.Ordinal)
        {
            ["teach.online"] = "resistor", ["teach.draw"] = "21", ["session.level"] = "21", ["teach.practice.topic"] = "power",
            ["omega.matrix_source"] = "10", ["omega.matrix_resistor"] = "1 2000",
            ["omega.sentinel_threshold"] = "0.025 12", ["omega.sentinel_interval"] = "2",
            ["omega.absolute_add"] = "1 demonstrate", ["omega.prime_goal"] = "demonstrate",
            ["omega.prime_add"] = "design", ["omega.warp_height"] = "0.65"
        };
        private static readonly Dictionary<string, string[]> ContinuationBatches = new(StringComparer.Ordinal)
        {
            ["workbench-evaluator"] = new[] { "work.objectives", "work.diagnose", "work.connections" },
            ["workbench-lab"] = new[] { "lab.guide" },
            ["objective-evidence-and-hint"] = new[] { "work.evidence" },
            ["workbench-beacon"] = new[] { "work.selected", "work.clear" },
            ["workbench-sources"] = new[] { "work.tool" },
            ["level-drawing"] = new[] { "teach.whiteboard", "teach.wiring", "teach.objectives", "teach.draw", "teach.workbench" },
            ["executive-mission"] = new[] { "mission.export", "session.chapter", "session.catalog", "session.level" },
            ["executive-session"] = new[] { "teach.practice", "teach.practice.topic", "teach.practice.hint", "teach.practice.stop", "teach.report" },
            ["engineering-modes"] = new[] { "wire.narrate.on", "wire.narrate.off", "wire.status" },
            ["online-teaching-fallback"] = new[] { "teach.online" },
            ["omega-inspection-controls"] = new[] { "omega.repeat", "omega.report", "omega.history" },
            ["transcendence"] = new[] { "omega.trans_fault_open", "omega.trans_fault_short" },
            ["matrix"] = new[] { "omega.matrix_source", "omega.matrix_resistor" },
            ["electrical-timeline"] = new[] { "omega.chronos_lab_clear" },
            ["model-persistence"] = new[] { "omega.genesis_save", "omega.genesis_load", "omega.genesis_forget",
                "omega.infinity_save", "omega.infinity_load", "omega.infinity_library", "omega.infinity_clear",
                "omega.trans_save", "omega.trans_load", "omega.trans_forget" },
            ["creator-design"] = new[] { "omega.creator_save", "omega.creator_load", "omega.creator_clear", "omega.creator_forget" },
            ["sentinel-monitor"] = new[] { "omega.sentinel_threshold", "omega.sentinel_interval" },
            ["absolute-scheduler"] = new[] { "omega.absolute_plan", "omega.absolute_add", "omega.absolute_remove",
                "omega.absolute_next", "omega.absolute_pause", "omega.absolute_resume", "omega.absolute_cancel", "omega.absolute_clear" },
            ["absolute-auto"] = new[] { "omega.absolute_run" },
            ["overlord-survey"] = new[] { "omega.overlord_run", "omega.overlord_recall", "omega.overlord_report", "omega.overlord_clear" },
            ["overlord-auto"] = new[] { "omega.overlord_auto" },
            ["prime-planner"] = new[] { "omega.prime_add", "omega.prime_forget" },
            ["guidance-contracts"] = new[] { "omega.prime_goal" },
            ["fusion-readback"] = new[] { "omega.fusion_history" },
        };
        private static readonly HashSet<string> ContinuationConsents = new(StringComparer.Ordinal)
        {
            "omega.chronos_lab_clear", "omega.genesis_save", "omega.genesis_forget", "omega.infinity_save",
            "omega.infinity_clear", "omega.trans_save", "omega.trans_forget", "omega.creator_save", "omega.creator_forget",
            "omega.creator_clear", "omega.overlord_clear", "omega.overlord_run", "omega.overlord_auto",
        };
        private static readonly Dictionary<string, string> ResearchKeys = new(StringComparer.Ordinal)
        {
            ["genesis"] = "ProjectSpark.TitanV10.Experiment", ["infinity"] = "ProjectSpark.TitanV11.ResearchLibrary",
            ["trans"] = "ProjectSpark.TitanV12.LastModel", ["creator"] = "ProjectSpark.TitanV17.Design",
            ["prime"] = "ProjectSpark.TitanV28.Experience"
        };

        private static Dictionary<string, string> CaptureTestPreferences() =>
            ResearchKeys.Values.ToDictionary(key => key, key => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null);

        private static void RestoreTestPreferences(Dictionary<string, string> preferences)
        {
            bool changed = false;
            foreach (var (key, before) in preferences)
            {
                string after = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;
                if (before == after) continue;
                if (before == null) PlayerPrefs.DeleteKey(key);
                else PlayerPrefs.SetString(key, before);
                changed = true;
            }
            if (changed) PlayerPrefs.Save();
        }

        private static IEnumerable<RouteCase> DeriveContinuationCases(JObject smart,
            IReadOnlyDictionary<string, NexusCommand> catalog, HashSet<string> declared)
        {
            string revision = DigestFile(ContinuationSource) + ":" + DigestFile(WorkflowReplaySource);
            foreach (var (family, routes) in ContinuationBatches)
            {
                var batch = smart["batches"]?[family];
                if ((string)batch?["status"] != "passed" || !JToken.DeepEquals(batch["revision"], smart["revisions"]?[family]) ||
                    !((string)batch["context"] ?? "").StartsWith("Level 21,", StringComparison.Ordinal)) continue;
                foreach (string id in routes)
                {
                    if (declared.Contains(id) || !catalog.TryGetValue(id, out var command) ||
                        !batch["steps"].Any(row => (string)row["id"] == id && (bool?)row["passed"] == true) ||
                        command.ExecutionMode != NexusMode.Retain || command.RequiresPlayerConfirmation != ContinuationConsents.Contains(id)) continue;
                    string value = ContinuationInputs.GetValueOrDefault(id, "");
                    if (command.Parameter != NexusParameter.None && value.Length == 0) continue;
                    declared.Add(id);
                    yield return new RouteCase(id, id, ResultKind.Derived,
                        Selected: family is "workbench-beacon" or "overlord-survey" or "overlord-auto" or "prime-planner" or "omega-inspection-controls", value: value)
                    {
                        Family = "continuation:" + family,
                        SmartRevision = (string)batch["revision"]["key"] + ":" + revision
                    };
                }
            }

            // These six cards have independent native outcome checks below. The shared
            // WARP batch is a current prerequisite, not a per-route execution pass.
            var warpBatch = smart["batches"]?["warp-native-routes"];
            if ((string)warpBatch?["status"] == "passed" &&
                JToken.DeepEquals(warpBatch["revision"], smart["revisions"]?["warp-native-routes"]) &&
                ((string)warpBatch["context"] ?? "").StartsWith("Level 21,", StringComparison.Ordinal))
            {
                foreach (string id in new[] { "omega.warp_status", "omega.warp_height", "omega.warp_preview",
                    "omega.warp_execute", "omega.warp_cancel", "omega.warp_land" })
                {
                    if (declared.Contains(id) || !catalog.TryGetValue(id, out var command) ||
                        command.Capability != NexusCapability.Ability || command.Parameter != NexusParameter.None ||
                        command.ExecutionMode != NexusMode.Retain || command.RequiresPlayerConfirmation) continue;
                    declared.Add(id);
                    yield return new RouteCase(id, id, ResultKind.Derived, Selected: true, value: "")
                    {
                        Family = "continuation:warp-extended",
                        SmartRevision = (string)warpBatch["revision"]["key"] + ":" + revision + ":" + DigestFile(NativeOutcomeSource)
                    };
                }
            }
        }

        private static async Task<Func<string, Task<string>>> PrepareContinuation(RouteCase route, SparkProExecutive spark,
            SparkSuperAbilityDirector director, LevelGamePlayManager manager, Func<string, Task<string>> send)
        {
            string id = route.Id;
            string family = route.Family["continuation:".Length..];
            if (family == "warp-extended")
                return await PrepareNativeFlightOutcome(LastOperation(id), spark, director, send);
            if (id == "teach.online")
            {
                var provider = spark.GetComponent<SparkProCloudExplainer>();
                var knowledge = Observe<SparkAIKnowledge>(spark, "knowledge");
                Require(provider && !provider.Available && knowledge,
                    "Offline teaching fixture requires the existing provider to be disabled or unavailable.");
                Require(knowledge.TryFindEntryForQuestion("resistor", out var authored) && authored != null &&
                    !string.IsNullOrWhiteSpace(authored.Definition) && !string.IsNullOrWhiteSpace(authored.Explanation),
                    "Authored resistor knowledge is missing.");
                return reply =>
                {
                    Require(!provider.Available && Contains(reply, "Online explanations disabled or unavailable") &&
                        Contains(reply, authored.Definition + " " + authored.Explanation),
                        "Offline response did not match the authored knowledge entry.");
                    return Task.FromResult("Existing online route used the independently read authored offline fallback; no live service claim.");
                };
            }
            if (family == "omega-inspection-controls")
                return await PrepareInspectionHistory(id, spark, director, send);
            if (family is "absolute-scheduler" or "absolute-auto")
                return await PrepareAbsoluteReplay(LastOperation(id), director, send);
            if (family is "overlord-survey" or "overlord-auto")
                return await PrepareFleetReplay(LastOperation(id), director, spark.ActiveSelectionController.SelectedObject.transform, send);
            if (family is "model-persistence" or "creator-design")
                return await PrepareModelStorage(id, director, send);
            if (family is "transcendence" or "matrix" or "electrical-timeline")
                return await PrepareNumericalEdit(family, id, director, send);
            if (family is "prime-planner" or "guidance-contracts")
                return await PrepareTypedPlan(id, director, send);
            if (family == "executive-session") return await PreparePractice(id, spark, send);

            if (family == "level-drawing")
            {
                var drawing = UnityEngine.Object.FindFirstObjectByType<SparkDrawCurrentLevel>(FindObjectsInactive.Include);
                Require(drawing, "Production loaded-level drawing component is missing.");
                var owner = Observe<SparkVisualTeachingManager>(drawing, "teachingManager");
                return reply =>
                {
                    try
                    {
                        bool world = id == "teach.workbench";
                        Require(owner && owner.LevelDrawing == drawing && Observe<bool>(drawing, "hasDrawn") &&
                            Observe<SparkLevelLayout>(drawing, "lastDisplayedLayout") == manager.LayoutLoader.ActiveLayout &&
                            Observe<object>(drawing, "currentView").ToString() == (world ? "WorldOnly" : "WhiteboardOnly") &&
                            (world || owner.PanelOpen && Observe<bool>(drawing, "wiring") == (id == "teach.wiring") &&
                                Observe<bool>(drawing, "objectivesOnly") == (id == "teach.objectives")),
                            "The drawn level or displayed view did not match the authored layout and requested mode.");
                    }
                    finally { if (owner) owner.ClearLevelPresentation(); }
                    return Task.FromResult("The live authored layout was drawn in the requested view.");
                };
            }
            if (family is "workbench-beacon" or "workbench-lab")
            {
                var owner = spark.GetComponent<SparkLabTeachingDirector>();
                Require(owner, "Native teaching beacon is missing.");
                var layout = manager.LayoutLoader.ActiveLayout;
                var selection = spark.ActiveSelectionController.SelectedObject;
                Transform primary = selection ? selection.transform : null, secondary = null;
                if (id == "lab.guide")
                {
                    var target = SparkAILevelContext.Capture(manager).NextTarget();
                    SparkTerminal positive = null, negative = null;
                    Require(target != null && target.HasRequiredConnectionPair &&
                        layout.SceneBindings.TryGetTerminal(target.RequiredPositiveTerminalId, out positive) &&
                        layout.SceneBindings.TryGetTerminal(target.RequiredNegativeTerminalId, out negative),
                        "The pending objective has no resolvable authored terminal pair.");
                    primary = positive.transform;
                    secondary = negative.transform;
                }
                if (id == "work.clear") await send("work.selected");
                return reply =>
                {
                    try
                    {
                        var beacon = Observe<SparkLabBeaconVisual>(owner, "visual");
                        Require(id == "work.clear" ? !owner.ShowingInspection && spark.ActiveSelectionController.SelectedObject == selection :
                            beacon && beacon.IsShowing && Observe<Transform>(beacon, "primary") == primary &&
                            (secondary == null || Observe<Transform>(beacon, "secondary") == secondary), "The authoritative beacon target did not match.");
                    }
                    finally { owner.CancelInspection(); }
                    return Task.FromResult("Native authored target marker and cleanup verified.");
                };
            }
            if (family == "executive-mission") return PrepareMissionReadback(id, spark, manager);
            if (family == "engineering-modes")
            {
                var hub = spark.GetComponent<SparkEngineeringControlHub>();
                bool before = hub.SpokenActionNarration;
                if (id == "wire.narrate.off" && !before) await send("wire.narrate.on");
                return async reply =>
                {
                    if (id == "wire.status")
                        Require(reply == hub.ConstructionStatus() && Contains(reply, hub.CompletedSteps + "/" + hub.TotalSteps),
                            "Status did not reflect the engineering hub.");
                    else
                    {
                        bool on = id.EndsWith(".on", StringComparison.Ordinal);
                        try { Require(hub.SpokenActionNarration == on, "The native wire coach setting did not change."); }
                        finally { if (before != on) await send(before ? "wire.narrate.on" : "wire.narrate.off"); }
                    }
                    return "Engineering state read directly from the native workbench owner.";
                };
            }
            if (family == "sentinel-monitor")
            {
                return reply =>
                {
                    Require(id.EndsWith("threshold", StringComparison.Ordinal) ?
                        Mathf.Approximately(Observe<float>(director, "sentinelDistance"), .025f) &&
                        Mathf.Approximately(Observe<float>(director, "sentinelAngle"), 12f) :
                        Mathf.Approximately(Observe<float>(director, "sentinelInterval"), 2f),
                        "The passive surveillance owner did not accept the entered settings.");
                    return Task.FromResult("SENTINEL settings verified on the passive surveillance owner.");
                };
            }
            if (family == "fusion-readback")
            {
                await send("omega.fusion_prometheus");
                return reply =>
                {
                    string finished = Observe<string>(director, "fusionLast");
                    Require(Observe<Queue<string>>(director, "fusionLog").Contains(finished) && Contains(reply, finished) &&
                        Observe<SparkTranscendenceModels.Model>(director, "transLast")?.Kind == "dc", "Recorded handoff did not match the solved model.");
                    return Task.FromResult("The actual completed FUSION handoff is present in history.");
                };
            }

            return reply =>
            {
                var context = SparkAILevelContext.Capture(manager);
                bool valid;
                if (id is "work.connections" or "work.tool")
                {
                    var snapshot = Observe<object>(Observe<object>(spark, "world"), "CurrentSnapshot");
                    if (id == "work.tool")
                    {
                        var native = UnityEngine.Object.FindObjectsByType<SparkGameplayController>(FindObjectsSortMode.None)
                            .Single(item => item.isActiveAndEnabled).ToolController;
                        valid = reply == "Active tool: " + native.ActiveToolType;
                    }
                    else
                    {
                        var lines = Observe<IEnumerable>(snapshot, "Connections").Cast<object>()
                            .Where(item => Observe<bool>(item, "Valid")).ToArray();
                        valid = Contains(reply, lines.Length + " valid connections") && lines.Take(12).All(line =>
                            Contains(reply, Observe<string>(line, "SourceTerminalName") + " to " + Observe<string>(line, "TargetTerminalName")));
                    }
                }
                else
                {
                    var target = context.NextTarget();
                    valid = target != null && context.Status(target) == false && manager.HasCurrentElectricalEvaluation &&
                        Contains(reply, SparkAILevelContext.TargetName(target));
                }
                Require(valid, "Player readback differs from the active native tool, topology, or evaluator.");
                return Task.FromResult("Readback checked against the current authored workbench state.");
            };
        }

        private static async Task<Func<string, Task<string>>> PrepareInspectionHistory(string id,
            SparkProExecutive spark, SparkSuperAbilityDirector director, Func<string, Task<string>> send)
        {
            var selected = spark.ActiveSelectionController.SelectedObject;
            Require(selected, "An authored Game View selection is required for inspection history.");
            Transform target = selected.transform;
            Vector3 position = target.position;
            if (director.OmegaVisualActive) await send("omega.cancel");
            try
            {
                await send("omega.scan");
                await Wait(() => Observe<string>(director, "activeMode") == "" &&
                    Observe<string>(director, "stage") == "COMPLETED", "completed selected scan for history", 18f);
                Require(!director.OmegaVisualActive && spark.ActiveSelectionController.SelectedObject == selected,
                    "Scan did not complete on the same selected authored object.");
            }
            catch
            {
                if (director.OmegaVisualActive) await send("omega.cancel");
                throw;
            }
            return async reply =>
            {
                try
                {
                    bool valid = id switch
                    {
                        "omega.repeat" => Observe<string>(director, "activeMode") == "scan" &&
                            Observe<Transform>(director, "activeTarget") == target && director.OmegaVisualActive,
                        "omega.report" => Contains(reply, "scan completed for " + selected.name) && Contains(reply, "eligible renderers:"),
                        "omega.history" => reply == director.CognitiveTimeline && Contains(reply, "Completed scan"),
                        _ => false
                    };
                    Require(valid && target.position == position && spark.ActiveSelectionController.SelectedObject == selected,
                        "Inspection replay or history did not match the completed native scan and selection.");
                }
                finally { if (director.OmegaVisualActive) await send("omega.cancel"); }
                Require(!director.OmegaVisualActive, "The inspection replay retained visual ownership after cleanup.");
                return "Completed inspection history verified using the production Game View cards, without moving the authored target.";
            };
        }

        private static Func<string, Task<string>> PrepareMissionReadback(string id, SparkProExecutive spark, LevelGamePlayManager manager)
        {
            var advisor = spark.GetComponent<SparkEngineeringMissionAdvisor>();
            string previousExport = advisor.LastExportPath;
            return reply =>
            {
                var level = manager.ActiveLevel;
                var chapter = manager.Campaign.FindChapter(level);
                var catalog = Observe<SparkProGameCatalog>(spark, "catalog");
                bool valid = id switch
                {
                    "session.chapter" => chapter != null && Contains(reply, chapter.DisplayName) && Contains(reply, "chapter " + chapter.ChapterNumber),
                    "session.catalog" => catalog && Contains(reply, catalog.Count + " authored levels") && Contains(reply, catalog.gaps.Length + " audit findings"),
                    "session.level" => catalog && catalog.TryLevel(level.LevelNumber, out var row) &&
                        Contains(reply, row.title) && row.objectives.All(objective => Contains(reply, objective)),
                    _ => CheckExport()
                };
                Require(valid, "The current authored campaign or exported report did not match the player request.");
                return Task.FromResult("The native campaign or mission report was independently verified.");

                bool CheckExport()
                {
                    string file = advisor.LastExportPath;
                    string folder = Path.GetFullPath(Path.Combine(Application.persistentDataPath, "SparkEngineeringAdvisor")) + Path.DirectorySeparatorChar;
                    if (string.IsNullOrWhiteSpace(file) || file == previousExport || file != reply ||
                        !Path.GetFullPath(file).StartsWith(folder, StringComparison.OrdinalIgnoreCase) || !File.Exists(file)) return false;
                    try { return Contains(File.ReadAllText(file), advisor.LastReport) && Contains(advisor.LastReport, "Level " + level.LevelNumber); }
                    finally { File.Delete(file); }
                }
            };
        }

        private static async Task<Func<string, Task<string>>> PreparePractice(string id, SparkProExecutive spark, Func<string, Task<string>> send)
        {
            var academy = Observe<SparkProAcademy>(spark, "academy");
            if (academy.IsPracticing) await send("teach.practice.stop");
            if (id is "teach.practice.hint" or "teach.practice.stop") await send("teach.practice");
            return async reply =>
            {
                try
                {
                    bool valid = id switch
                    {
                        "teach.practice" => academy.IsPracticing && Observe<int>(academy, "attempts") == 0 &&
                            Contains(reply, Observe<string>(academy, "question")),
                        "teach.practice.topic" => academy.IsPracticing && Observe<string>(academy, "concept") == "power",
                        "teach.practice.hint" => academy.IsPracticing && Observe<int>(academy, "hints") == 1 && Observe<int>(academy, "attempts") == 0,
                        "teach.practice.stop" => !academy.IsPracticing && Observe<object>(Observe<object>(academy, "profile"), "practice") == null,
                        _ => !academy.IsPracticing && reply == academy.Report()
                    };
                    Require(valid, "The ungraded Academy practice did not reach the requested native state.");
                }
                finally { if (academy.IsPracticing) await send("teach.practice.stop"); }
                return "The existing Academy owner verified the requested ungraded exercise state.";
            };
        }
    }
}
#endif
