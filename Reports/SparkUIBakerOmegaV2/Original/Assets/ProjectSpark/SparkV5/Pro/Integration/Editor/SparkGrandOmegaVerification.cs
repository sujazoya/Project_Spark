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
    internal static class SparkGrandOmegaVerification
    {
        internal const string Folder = "Reports/Grand_Omega_V19";
        internal const string Report = Folder + "/Evidence/Unity_PlayMode.txt";
        private const string Queue = "Logs/SparkWorkbench/run.request";

        [MenuItem("Project Spark/Grand OMEGA/01 Audit Campaign and Registry (Read Only)")]
        internal static void Audit() => Audit(Folder);

        internal static void Audit(string folder)
        {
            Directory.CreateDirectory(folder + "/Evidence");
            var catalog = Catalog();
            var entries = catalog.Commands.ToArray();
            var installed = SparkSuperAbilityDirector.Commands.ToHashSet(StringComparer.Ordinal);
            var omega = entries.Where(entry => entry.Category == "OMEGA").ToArray();
            using (var writer = File.CreateText(folder + "/Evidence/Installed_Registry.csv"))
            {
                writer.WriteLine("ID,Category,Title,Phrase,Aliases,Capability,Parameter,Approval,Director registration");
                foreach (var entry in entries)
                    writer.WriteLine(Csv(entry.Id, entry.Category, entry.Title, entry.Phrase, string.Join("|", entry.Aliases),
                        entry.Capability.ToString(), entry.Parameter.ToString(), entry.Approval.ToString(),
                        entry.Capability == NexusCapability.Ability ? installed.Contains(entry.Phrase.Substring(14)).ToString() : "Other native handler"));
            }
            File.WriteAllText(folder + "/Evidence/Registry_Assertions.txt", $"NEXUS {entries.Length}; OMEGA {omega.Length}; director {installed.Count}.\n" +
                $"Bijection: {installed.SetEquals(omega.Select(entry => entry.Phrase.Substring(14)))}.\n");

            var nativePlans = Resources.LoadAll<SparkNativeWiringPlan>("SparkNativeWirePlans");
            var plans = nativePlans.Where(plan => plan && plan.IsApproved).ToLookup(plan => plan.LevelNumber);
            using (var reviews = File.CreateText(folder + "/Evidence/Native_Stored_Review_Status.csv"))
            {
                reviews.WriteLine("Level,Plan,Recorded approval,Stored authored revision valid,Recorded revision,Current revision,Reason");
                foreach (var plan in nativePlans.Where(plan => plan && plan.HasRevisionReview))
                {
                    using var asset = new SerializedObject(plan);
                    var definition = asset.FindProperty("reviewedDefinition").objectReferenceValue as SparkLevelDefinition;
                    var source = asset.FindProperty("reviewedLayout").objectReferenceValue as SparkLevelLayout;
                    bool valid = plan.ValidateStoredAuthoredRevision(out string issue);
                    reviews.WriteLine(Csv(plan.LevelNumber.ToString(), AssetDatabase.GetAssetPath(plan), plan.IsApproved.ToString(),
                        valid.ToString(), plan.ReviewedRevision, SparkNativeWiringPlan.AuthoredRevision(definition, source, plan.SchematicReference), issue));
                }
            }
            using var levels = File.CreateText(folder + "/ALL_130_LEVELS_CERTIFICATION.csv");
            using var targets = File.CreateText(folder + "/UNIVERSAL_SELECTION_BINDINGS.csv");
            levels.WriteLine("Level,Title,Definition,Prefab,Definition valid,Layout valid,Bindings valid,Native components,Native terminals,Authored objectives,Reviewed construction,Issues,Live objective telemetry");
            targets.WriteLine("Level,Native objects,Authored selectors,Eligible root registrations,Native terminal objects,Selectability basis,Runtime evidence");
            try
            {
                SparkUniversalConstructionEditor.WithCampaign(manager =>
                {
                    var registered = manager.GetCampaignLevelIndices().Select(manager.GetLevel).Where(level => level).Distinct().ToLookup(level => level.LevelNumber);
                    for (int number = 1; number <= 130; number++)
                    {
                        if (EditorUtility.DisplayCancelableProgressBar("Grand OMEGA Campaign Audit", $"Level {number}/130", (number - 1) / 130f)) break;
                        var matches = registered[number].ToArray();
                        var level = matches.Length == 1 ? matches[0] : null;
                        var layout = level && manager.LayoutLoader ? manager.LayoutLoader.GetAuthoredPrefab(level) : null;
                        var bindings = layout ? layout.SceneBindings : null;
                        string definitionError = "No unique registered level", layoutError = "No authored layout", bindingError = "No authored bindings";
                        bool definitionOk = level && level.Validate(out definitionError);
                        bool layoutOk = layout && layout.LevelDefinition == level && layout.Validate(out layoutError);
                        bool bindingsOk = bindings && bindings.Validate(out bindingError);
                        var objects = layout ? layout.GetComponentsInChildren<SparkElectronicObject>(true) : Array.Empty<SparkElectronicObject>();
                        int register = objects.Count(item => item && !item.GetComponentInChildren<SparkSelectable>(true));
                        int authored = layout ? layout.GetComponentsInChildren<SparkSelectable>(true).Length : 0;
                        int terminals = layout ? layout.GetComponentsInChildren<SparkTerminal>(true).Length : 0;
                        string detail = string.Join(" / ", new[] { definitionError, layoutError, bindingError }.Where(error => !string.IsNullOrEmpty(error)));
                        string review = "No matched current reviewed plan";
                        if (layout && level)
                        {
                            var recorded = plans[number].Where(plan => plan.MatchesReviewedLayout(level, layout, out _)).ToArray();
                            var matchesNative = recorded.Where(plan => plan.ValidateStoredAuthoredRevision(out _)).ToArray();
                            if (matchesNative.Length == 1) review = "Reviewed native plan " + matchesNative[0].name;
                            else if (matchesNative.Length > 1) review = "Ambiguous reviewed native plans";
                            else if (ProjectSpark.AutoDrawFactory.SparkAutoDrawRuntime.Resolve(level, layout, out string reason) is SparkNativeWiringPlan plan && plan)
                                review = "Reviewed Factory plan " + plan.name;
                            else if (recorded.Length == 1 && !recorded[0].ValidateStoredAuthoredRevision(out string revisionIssue))
                                review = "Recorded native approval is stale: " + revisionIssue;
                            else if (!string.IsNullOrEmpty(reason)) review = reason;
                            if (number == 20) review += " | protected historical baseline";
                        }
                        levels.WriteLine(Csv(number.ToString(), level ? level.DisplayName : "", AssetDatabase.GetAssetPath(level), AssetDatabase.GetAssetPath(layout),
                            definitionOk.ToString(), layoutOk.ToString(), bindingsOk.ToString(), objects.Length.ToString(), terminals.ToString(),
                            (level ? level.TargetCount : 0).ToString(), review, detail, "Official evaluator availability depends on live solve"));
                        targets.WriteLine(Csv(number.ToString(), objects.Length.ToString(), authored.ToString(), register.ToString(), terminals.ToString(),
                            "Authored selectors retained. Missing root selectors use native electronic objects. Exact terminal selection requires native owner or binding.",
                            number == 20 ? "Historical only; protected" : "See runtime cases in Unity_PlayMode.txt"));
                    }
                });
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        [MenuItem("Project Spark/Grand OMEGA/02 Queue MainMenu Verification")]
        private static void QueueVerification()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || File.Exists(Queue))
                throw new InvalidOperationException("An existing Play Mode or verification request owns the session.");
            Directory.CreateDirectory(Path.GetDirectoryName(Queue));
            File.WriteAllText(Queue, "omega-v19-play");
        }

        private static string Csv(params string[] cells) => string.Join(",", cells.Select(value => "\"" + (value ?? "").Replace("\"", "\"\"") + "\""));

        private static SparkNexusCatalog Catalog()
        {
            var catalog = new SparkNexusCatalog();
            catalog.Register("Installed", SparkNexusCatalog.Native());
            return catalog;
        }

        internal static async Task Verify(Action<string> log)
        {
            void Check(bool ok, string label) => log((ok ? "PASS " : "FAIL ") + label);
            var manager = Object.FindFirstObjectByType<LevelGamePlayManager>();
            var executive = Object.FindObjectsByType<SparkProExecutive>(FindObjectsSortMode.None).Single();
            var director = executive.GetComponents<SparkSuperAbilityDirector>().Single();
            await Wait(() => executive.ActiveLevelManager == manager && executive.ActiveSelectionController, 15);
            var selection = executive.ActiveSelectionController;
            var arms = executive.GetComponent<SparkTelescopicArms>();
            var flight = executive.GetComponent<SparkV5FlightController>();
            Check(arms && flight, "One live Executive, its attached director, original arms and native flight.");
            executive.SetSpeakAnswers(false);
            using var context = new SparkNexusContext(executive);
            var workflow = new SparkNexusWorkflow(executive, context);
            var catalogue = Catalog().Commands.ToArray();
            var cards = catalogue.Where(entry => entry.Category == "OMEGA").ToArray();
            Check(catalogue.Length == 265 && cards.Length == 161 && SparkSuperAbilityDirector.Commands.Length == 161, "265 unique NEXUS IDs and 161 OMEGA routes.");

            string Ask(string phrase)
            {
                executive.Ask(phrase);
                string result = executive.LastAnswer ?? "";
                log("LIVE " + phrase + " | " + result.Replace("\r", "").Replace("\n", " / "));
                return result;
            }
            string Ability(string command) => Ask("spark ability " + command);
            string Card(string command, bool confirm = true)
            {
                var entry = cards.Single(item => item.Phrase == "spark ability " + command);
                workflow.Start(entry, "");
                if (confirm && workflow.Stage == NexusStage.AwaitingApproval) workflow.Confirm();
                log($"NEXUS {entry.Id} | {workflow.Stage} | {workflow.Detail.Replace('\r', ' ').Replace('\n', '/')} ");
                return workflow.Detail;
            }

            int passed = 0;
            foreach (var (command, count) in new[] { ("genesis self test", 6), ("infinity self test", 10), ("trans self test", 11),
                ("phoenix self test", 10), ("creator self test", 16), ("fusion self test", 10) })
            {
                string expected = $"{count}/{count}";
                bool live = Ability(command).Contains(expected, StringComparison.Ordinal);
                bool nexus = Card(command).Contains(expected, StringComparison.Ordinal);
                if (live && nexus) passed += count;
                Check(live && nexus, command + " " + expected);
            }
            string architect = SparkArchitectModel.SelfTest();
            log(architect);
            if (architect.Contains("8/8", StringComparison.Ordinal)) passed += 8;
            Check(passed == 71, $"Installed C# numerical and routing assertions {passed}/71.");

            if (executive.Microphone)
            {
                executive.Microphone.SetHealthMonitoring(true);
                bool speech = await Wait(() => executive.Microphone.ProviderStatus == "Speech server ready", 18);
                Check(speech, "Spark Live speech health | " + executive.Microphone.ProviderStatus);
                executive.Microphone.SetHealthMonitoring(false);
            }

            var progression = manager.LevelProgression;
            using var progress = new SerializedObject(progression);
            string saveKey = progress.FindProperty("saveKey").stringValue;
            string checkpoint = PlayerPrefs.HasKey(saveKey) ? PlayerPrefs.GetString(saveKey) : null;
            const string boardKey = ProjectSpark.Gameplay.RecoveryLab.SparkL130Workshop.CheckpointKey;
            string boardCheckpoint = PlayerPrefs.HasKey(boardKey) ? PlayerPrefs.GetString(boardKey) : null;
            progression.enabled = false;
            foreach (var bridge in Object.FindObjectsByType<SparkLevelRewardBridge>(FindObjectsSortMode.None)) bridge.enabled = false;
            using var settings = new SerializedObject(manager);
            settings.FindProperty("enforceProgressionAccess").boolValue = false;
            settings.FindProperty("autoAdvanceOnCompletion").boolValue = false;
            settings.ApplyModifiedPropertiesWithoutUndo();

            foreach (int levelNumber in new[] { 2, 40, 91, 130 })
            {
                int index = manager.GetCampaignLevelIndices().Single(slot => manager.GetLevel(slot).LevelNumber == levelNumber);
                if (!manager.StartLevel(index) || !await Wait(() => manager.ActiveLevel && manager.ActiveLevel.LevelNumber == levelNumber && manager.LayoutLoader.ActiveLayout, 20))
                { Check(false, "Level " + levelNumber + " binding"); continue; }
                await Task.Delay(250);
                var layout = manager.LayoutLoader.ActiveLayout;
                context.Tick();
                var snapshot = context.Snapshot;
                string level = $"Level {levelNumber}";
                var targets = layout.GetComponentsInChildren<SparkElectronicObject>(false);
                SparkElectronicObject target = targets.OfType<SparkResistor>().FirstOrDefault() ?? targets.FirstOrDefault();
                if (target) context.Focus(target);
                Check(target && selection.SelectedObject && selection.SelectedObject.transform == target.transform && director.OmegaBlocker("scan").Length == 0,
                    $"{level} native target selection | {target?.name} | {snapshot.Targets.Count} context targets | {layout.GetComponentsInChildren<SparkSelectable>(false).Length} active selectors | solve {snapshot.SolveRevision} | {snapshot.Objectives}");
                int topology = manager.CircuitSystem.TopologyVersion;
                Ability("mission audit");
                if (levelNumber == 2)
                {
                    var nonResistor = targets.FirstOrDefault(item => !(item is SparkResistor));
                    if (nonResistor)
                    {
                        context.Focus(nonResistor);
                        Check(Ask("inspect this resistor") == "Select a resistor in the active layout." && !director.OmegaVisualActive,
                            "Typed resistor goal rejected a non-resistor selection.");
                        context.Focus(target);
                    }
                    Check(Ask("goal preview design a 1 kHz low-pass filter").Contains("lowpass 1000", StringComparison.Ordinal), "Natural-language plan parameter extraction.");
                    Check(Ask("design a 1 kHz low-pass filter").StartsWith("COMPLETED: PROMETHEUS", StringComparison.Ordinal), "PROMETHEUS verified the intended isolated model through Spark Live.");
                    Check(Ability("fusion aegis").Contains("AEGIS | Native warning", StringComparison.Ordinal), "AEGIS read native safety and ownership.");
                    Ability("phoenix selected");
                    Card("phoenix report");
                    Ability("phoenix verify");
                    Check(Card("fusion apollo").StartsWith("COMPLETED: APOLLO", StringComparison.Ordinal), "APOLLO captured diagnostic evidence.");
                    Check(Card("fusion phoenix").StartsWith("COMPLETED: PHOENIX", StringComparison.Ordinal), "PHOENIX fusion compared captured evidence.");
                    Ability("creator divider");
                    Ability("creator pick 2");
                    Ability("creator verify");
                    Ability("creator transfer");
                    await VerifyPanel(executive, log);
                    Card("overlord plan");
                    Card("overlord add");
                    Card("overlord run");
                    await Wait(() => !director.TitanCanCancel, 40);
                    log("OVERLORD RESULT | " + Ability("overlord report"));
                    Card("fusion phantom");
                    await Wait(() => !director.TitanCanCancel, 40);
                    Check(Ability("fusion status").StartsWith("COMPLETED:", StringComparison.Ordinal), "PHANTOM required child inspection, visual recall and diagnostic evidence.");

                    Card("motion auto", false);
                    if (workflow.Stage == NexusStage.AwaitingApproval)
                    {
                        var replacement = targets.FirstOrDefault(item => item != target);
                        if (replacement) context.Focus(replacement);
                        workflow.Confirm();
                        Check(workflow.Stage == NexusStage.Failed && workflow.Detail.Contains("Selection changed", StringComparison.Ordinal), "Native motion approval rejected swapped target.");
                        if (target) context.Focus(target);
                    }
                    else log("BLOCKED Motion stale-approval test | " + workflow.Detail);

                    Ability("takeoff");
                    await Task.Delay(250);
                    await Wait(() => !flight.IsMoving, 15);
                    if (flight.IsFlying)
                    {
                        Ability("fly");
                        await Task.Delay(300);
                        await Wait(() => !flight.IsMoving, 28);
                        log("SELECTED FLIGHT | " + flight.FlightStatus);
                        Ability("hover");
                        Ability("land");
                        Check(await Wait(() => !flight.IsFlying, 20), "Native landing after selected flight | " + flight.FlightStatus);
                    }
                    log("AUTO DRAW GATE | " + Ask("hey Spark draw current level"));
                }
                else if (target)
                {
                    Card("scan");
                    Check(director.OmegaVisualActive, level + " native target scan started.");
                    Ability("cancel");
                    var terminal = snapshot.Targets.FirstOrDefault(item => item.Component is SparkTerminal);
                    if (terminal?.Component)
                    {
                        context.Focus(terminal.Component);
                        Check(selection.SelectedObject && selection.SelectedObject.transform == terminal.Component.transform,
                            level + " native terminal selection | " + terminal.NativeId);
                    }
                }
                Check(manager.CircuitSystem.TopologyVersion == topology, level + " fixture preserved native circuit topology.");
                if (levelNumber != 130) continue;
                manager.LayoutLoader.UnloadLevel();
                Check(!selection.SelectedObject, "Layout unload released native player selection.");
            }
            if (arms && flight && !flight.IsFlying)
            {
                int slot = manager.GetCampaignLevelIndices().Single(index => manager.GetLevel(index).LevelNumber == 2);
                if (manager.StartLevel(slot) && await Wait(() => manager.ActiveLevel && manager.ActiveLevel.LevelNumber == 2 && manager.LayoutLoader.ActiveLayout, 15))
                {
                    var target = manager.LayoutLoader.ActiveLayout.GetComponentInChildren<SparkResistor>();
                    if (target) context.Focus(target);
                    Card("fusion atlas");
                    await Task.Delay(450);
                    string status = Ability("fusion status");
                    Check(status.Contains("ATLAS", StringComparison.Ordinal) && !status.Contains("OWNS THE ORIGINAL HAND", StringComparison.OrdinalIgnoreCase),
                        "ATLAS parent status accessible during owned original-hand work.");
                    bool done = await Wait(() => !director.TitanCanCancel, 15);
                    if (!done)
                    {
                        string cancelled = Ability("fusion cancel");
                        Check(cancelled.StartsWith("CANCELLED:", StringComparison.Ordinal), "ATLAS parent cancellation routed while child owned motion.");
                    }
                    string outcome = Ability("fusion status");
                    if (!done)
                        Check(outcome.StartsWith("CANCELLED:", StringComparison.Ordinal) && (arms.AreOriginalArmsResting || outcome.Contains("RECOVERING:", StringComparison.Ordinal)),
                            "ATLAS preserved the cancellation result and reported original-hand recovery status.");
                    log("ATLAS RESULT | " + outcome.Replace('\n', '/') + " | arms resting=" + arms.AreOriginalArmsResting + " | " + arms.LastError);
                    if (!await Wait(() => arms.AreOriginalArmsResting, 8))
                        log("BLOCKED Original-hand rest was not independently verified after bounded recovery | " + arms.LastError);
                }
            }
            Check(checkpoint == (PlayerPrefs.HasKey(saveKey) ? PlayerPrefs.GetString(saveKey) : null), "Player progression checkpoint unchanged.");
            Check(boardCheckpoint == (PlayerPrefs.HasKey(boardKey) ? PlayerPrefs.GetString(boardKey) : null), "Level 130 recovery checkpoint unchanged.");
        }

        private static async Task VerifyPanel(SparkProExecutive executive, Action<string> log)
        {
            var ui = Object.FindFirstObjectByType<SparkUIManager>();
            var live = Object.FindObjectsByType<SparkProLivePanel>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single();
            if (!ui || !ui.Open(SparkProLivePanel.PanelId) || !await Wait(() => live.Visible, 8))
            { log("FAIL Could not open the registered Spark Live panel."); return; }
            live.SelectNexus(true);
            var panel = live.Nexus;
            if (!panel || !await Wait(() => panel.Visible, 8)) { log("FAIL NEXUS visibility."); return; }
            T Field<T>(string name) => (T)typeof(SparkNexusPanel).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(panel);
            Field<Dictionary<string, List<Button>>>("domainButtons")["OMEGA"][0].onClick.Invoke();
            var tabs = Field<Dictionary<string, Button>>("titanTabs");
            tabs["ALL"].onClick.Invoke();
            var search = Field<TMP_InputField>("omegaSearch");
            var page = Field<TMP_Text>("omegaPageLabel");
            log("UI OMEGA | " + page.text);
            Field<Button>("omegaNext").onClick.Invoke();
            log((page.text.StartsWith("Page 2/", StringComparison.Ordinal) ? "PASS " : "FAIL ") + "NEXUS next page | " + page.text);
            search.text = "apollo";
            log((page.text.Contains("1 abilities", StringComparison.Ordinal) ? "PASS " : "FAIL ") + "NEXUS search | " + page.text);
            search.text = "";
            tabs["LAB"].onClick.Invoke();
            Field<Button>("architectTabButton").onClick.Invoke();
            Canvas.ForceUpdateCanvases();
            var lab = Field<ScrollRect>("labScroll");
            var solve = Field<Button>("archSolve");
            log((solve.gameObject.activeInHierarchy && lab.content.rect.height > lab.viewport.rect.height ? "PASS " : "FAIL ") + "ARCHITECT tab opened with scrollable controls.");
            lab.content.GetComponentsInChildren<Button>().Single(button => button.name == "Use last TRANS").onClick.Invoke();
            if (solve.interactable) solve.onClick.Invoke();
            var record = Field<Button>("archRecord");
            bool verified = record.interactable && Field<string>("archCommand").StartsWith("trans dc ", StringComparison.Ordinal);
            if (verified) record.onClick.Invoke();
            log((verified ? "PASS " : "FAIL ") + "ARCHITECT imported, solved and submitted the CREATOR divider through its NEXUS controls.");
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(Folder + "/Evidence/Nexus_Architect.png"));
        }

        private static async Task<bool> Wait(Func<bool> condition, double seconds)
        {
            double until = Time.realtimeSinceStartupAsDouble + seconds;
            while (!condition() && Time.realtimeSinceStartupAsDouble < until) await Task.Delay(50);
            return condition();
        }
    }
}
#endif
