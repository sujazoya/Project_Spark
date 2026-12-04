#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ProjectSpark.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static class SparkGrandOmegaAbsoluteVerification
    {
        internal const string Folder = "Reports/Grand_Omega_V30_Absolute";
        internal const string PlayReport = Folder + "/Evidence/MainMenu_PlayMode.txt";
        private const string Request = "Logs/SparkWorkbench/run.request";
        private const string BatchPrefix = "absolute-v30-levels:";
        private const string AbilityPrefix = "spark ability ";
        private static readonly string[] Suites =
        {
            "genesis", "infinity", "trans", "phoenix", "creator", "fusion", "field", "chronos",
            "spectrum", "matrix", "sentinel", "forge", "warp", "generator", "prime", "absolute"
        };

        [MenuItem("Project Spark/Grand OMEGA Absolute/Audit campaign and registry (read only)")]
        private static void AuditMenu() => Enqueue("absolute-v30-audit");

        [MenuItem("Project Spark/Grand OMEGA Absolute/Run installed suites in Play Mode")]
        private static void PlayMenu() => Enqueue("absolute-v30-play");

        [MenuItem("Project Spark/Grand OMEGA Absolute/Audit and validate in Unity Editor")]
        private static void ValidateMenu() => Enqueue("absolute-v30-validate");

        [MenuItem("Project Spark/Grand OMEGA Absolute/Resume campaign context checks (18 levels)")]
        private static void ResumeCampaignMenu()
        {
            string folder = Folder + "/Evidence/Campaign_Batches";
            var tested = new HashSet<int> { 20 };
            if (Directory.Exists(folder))
                foreach (var file in Directory.GetFiles(folder, "Batch_*.csv"))
                    foreach (var line in File.ReadLines(file).Skip(1))
                        if (int.TryParse(line.Split(',')[0].Trim('"'), out int level)) tested.Add(level);
            int first = Enumerable.Range(1, 130).FirstOrDefault(level => !tested.Contains(level));
            if (first == 0) { Debug.Log("Campaign context checks already have a recorded attempt for all eligible levels."); return; }
            Enqueue(BatchPrefix + first + "-" + Math.Min(130, first + 17));
        }

        // Explicit rechecks of the previous evaluator-unavailable ranges; Level 20 is excluded.
        [MenuItem("Project Spark/Grand OMEGA Absolute/Retry evaluator evidence/Levels 32-34")]
        private static void Retry32() => Enqueue(BatchPrefix + "32-34");
        [MenuItem("Project Spark/Grand OMEGA Absolute/Retry evaluator evidence/Levels 40-57")]
        private static void Retry40() => Enqueue(BatchPrefix + "40-57");
        [MenuItem("Project Spark/Grand OMEGA Absolute/Retry evaluator evidence/Levels 58-66")]
        private static void Retry58() => Enqueue(BatchPrefix + "58-66");

        [MenuItem("Project Spark/Grand OMEGA Absolute/Retry evaluator evidence/V30.3 probe Level 32")]
        private static void Probe32() => Enqueue(BatchPrefix + "32-32");
        [MenuItem("Project Spark/Grand OMEGA Absolute/Retry evaluator evidence/V30.3 probe Level 40")]
        private static void Probe40() => Enqueue(BatchPrefix + "40-40");

        internal static bool TryCampaignBatch(string request, out int first, out int last)
        {
            first = last = 0;
            if (!request.StartsWith(BatchPrefix, StringComparison.Ordinal)) return false;
            var parts = request.Substring(BatchPrefix.Length).Split('-');
            return parts.Length == 2 && int.TryParse(parts[0], out first) && int.TryParse(parts[1], out last) &&
                first >= 1 && last <= 130 && first <= last && last - first < 18;
        }

        internal static string CampaignLog(int first, int last) => Folder + $"/Evidence/Campaign_Batches/Batch_{first:D3}-{last:D3}_{DateTime.UtcNow:yyyyMMddHHmmssfff}.txt";

        internal static void Enqueue(string request)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || File.Exists(Request))
                throw new InvalidOperationException("An active Unity session already owns the verification runner.");
            Directory.CreateDirectory(Path.GetDirectoryName(Request));
            File.WriteAllText(Request, request);
        }

        private static SparkNexusCatalog InstalledCatalog()
        {
            var catalog = new SparkNexusCatalog();
            catalog.Register("Installed", SparkNexusCatalog.Native());
            return catalog;
        }

        internal static void Audit() => Audit(Folder);

        internal static void Audit(string folder)
        {
            SparkGrandOmegaVerification.Audit(folder);
            var catalog = InstalledCatalog();
            var registered = SparkSuperAbilityDirector.Commands.ToHashSet(StringComparer.Ordinal);
            using var registry = File.CreateText(folder + "/COMPLETE_NEXUS_REGISTRY.csv");
            registry.WriteLine("ID,Category,Title,Syntax,Aliases,Handler,Parameter,Mode,Approval,Expected evidence,Director route");
            foreach (var item in catalog.Commands.OrderBy(item => item.Id, StringComparer.Ordinal))
                registry.WriteLine(Row(item.Id, item.Category, item.Title, item.Phrase, string.Join("|", item.Aliases), item.Capability.ToString(),
                    item.Parameter.ToString(), item.Mode.ToString(), item.Approval.ToString(), item.Evidence.ToString(),
                    item.Capability == NexusCapability.Ability && item.Phrase.StartsWith(AbilityPrefix, StringComparison.Ordinal)
                        ? registered.Contains(item.Phrase.Substring(AbilityPrefix.Length)).ToString() : "Native non-OMEGA adapter"));
        }

        internal static async Task Verify(Action<string> log, string request = "", string batchLog = null)
        {
            var executive = Object.FindObjectsByType<SparkProExecutive>(FindObjectsSortMode.None).Single();
            var director = executive.GetComponents<SparkSuperAbilityDirector>().Single();
            var manager = Object.FindFirstObjectByType<LevelGamePlayManager>();
            if (!manager || !await Wait(() => executive.ActiveLevelManager == manager && executive.ActiveSelectionController, 14))
                throw new InvalidOperationException("Could not bind the existing MainMenu director and campaign manager.");
            executive.SetSpeakAnswers(false);
            string checkpointKey = null;
            if (manager.LevelProgression)
            {
                using var serialized = new SerializedObject(manager.LevelProgression);
                checkpointKey = serialized.FindProperty("saveKey").stringValue;
                manager.LevelProgression.enabled = false;
            }
            foreach (var reward in Object.FindObjectsByType<SparkLevelRewardBridge>(FindObjectsSortMode.None)) reward.enabled = false;
            string checkpoint = Checkpoint(checkpointKey);
            using var settings = new SerializedObject(manager);
            settings.FindProperty("enforceProgressionAccess").boolValue = false;
            settings.FindProperty("autoAdvanceOnCompletion").boolValue = false;
            settings.ApplyModifiedPropertiesWithoutUndo();

            using var context = new SparkNexusContext(executive);
            if (TryCampaignBatch(request, out int first, out int last))
            {
                await RecordCampaign(Enumerable.Range(first, last - first + 1), Path.ChangeExtension(batchLog, ".csv"));
                return;
            }

            var catalog = InstalledCatalog();
            var cards = catalog.Commands.Where(item => item.Capability == NexusCapability.Ability).ToArray();
            var installed = SparkSuperAbilityDirector.Commands;
            var phrases = cards.Select(card => card.Phrase.StartsWith(AbilityPrefix, StringComparison.Ordinal) ? card.Phrase.Substring(AbilityPrefix.Length) : "").ToHashSet(StringComparer.Ordinal);
            log($"REGISTRY | NEXUS={catalog.Commands.Count()} | OMEGA cards={cards.Length} | director entries={installed.Length} | unique={installed.Distinct().Count()} | matching={phrases.SetEquals(installed)}");
            if (!await Open(2) || !await Wait(() => manager.HasCurrentElectricalEvaluation, 8))
                throw new InvalidOperationException("Could not load and solve an isolated Level 2 test context.");
            var workflow = new SparkNexusWorkflow(executive, context);
            context.Tick();
            int total = 0, liveVerified = 0, cardsTotal = 0, cardsVerified = 0;
            foreach (var family in Suites)
            {
                string phrase = AbilityPrefix + family + " self test";
                string live = Ask(phrase);
                var actual = Counts(live);
                total += actual.total;
                liveVerified += actual.passed;
                var card = cards.SingleOrDefault(item => item.Phrase == phrase);
                if (card == null) { log("SUITE card missing | " + phrase); continue; }
                workflow.Start(card, "");
                if (workflow.Stage == NexusStage.AwaitingApproval) workflow.Confirm();
                string detail = workflow.Detail ?? "";
                var viaCard = Counts(detail);
                cardsTotal += viaCard.total;
                cardsVerified += viaCard.passed;
                log($"SUITE | {family} | live={actual.passed}/{actual.total} | card={viaCard.passed}/{viaCard.total} | {workflow.Stage} | {OneLine(detail)}");
            }
            string architect = SparkArchitectModel.SelfTest();
            var arc = Counts(architect);
            log("ARCHITECT | " + architect);
            total += arc.total;
            liveVerified += arc.passed;
            log($"ASSERTIONS | {liveVerified}/{total} installed C# tests | card replay {cardsVerified}/{cardsTotal} | requested package baseline 179");

            using (var csv = File.CreateText(Folder + "/Evidence/Live_Command_Gates_Level2.csv"))
            {
                csv.WriteLine("ID,Command,Approval,Parameters,Current context gate,Execution evidence");
                foreach (var card in cards)
                {
                    string command = card.Phrase.Substring(AbilityPrefix.Length);
                    string blocker;
                    try { blocker = director.OmegaBlocker(command); }
                    catch (Exception error) { blocker = error.GetType().Name + ": " + error.Message; }
                    csv.WriteLine(Row(card.Id, command, card.Approval.ToString(), card.Parameter.ToString(), blocker,
                        Suites.Contains(command.Replace(" self test", "")) && command.EndsWith(" self test", StringComparison.Ordinal)
                            ? "See executed C# suite trace" : "Gate queried in live Level 2 context"));
                }
            }

            await VerifyExperimentalWorkflows(manager, executive, director, Ask, log);

            await RecordCampaign(new[] { 2, 30, 40, 62, 91, 127 }, Folder + "/Evidence/Representative_Campaign_PlayMode.csv");

            async Task RecordCampaign(IEnumerable<int> levels, string path)
            {
                using var csv = File.CreateText(path);
                csv.WriteLine("Level,Layout loaded,Native selectable components,Selection verified,Terminal count,Solve revision,Official objectives,Checkpoint matched,Current official evaluation,Detail");
                foreach (int number in levels)
                {
                    if (number == 20) continue;
                    string[] result = await InspectLevel(number);
                    csv.WriteLine(Row(result));
                    csv.Flush();
                    log($"CAMPAIGN | Level {number} | loaded={result[1]} | selected={result[3]} | solve={result[5]} | evaluation={result[8]} | checkpoints={result[7]} | {result[9]}");
                    if (result[7] == "False") break;
                }
                log($"CHECKPOINT | unchanged={Checkpoint(checkpointKey) == checkpoint}");
            }

            async Task<string[]> InspectLevel(int number)
            {
                var result = Enumerable.Repeat("", 10).ToArray();
                result[0] = number.ToString();
                int slot = manager.GetCampaignLevelIndices().Single(index => manager.GetLevel(index).LevelNumber == number);
                var prefab = manager.LayoutLoader.GetAuthoredPrefab(manager.GetLevel(slot));
                var keys = prefab ? prefab.GetComponentsInChildren<MonoBehaviour>(true).Where(item => item)
                    .Select(item => item.GetType()).Distinct().SelectMany(type => type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                    .Where(field => field.IsLiteral && field.FieldType == typeof(string) && field.Name.EndsWith("Key", StringComparison.Ordinal))
                    .Select(field => field.GetRawConstantValue() as string).Where(key => key != null && key.StartsWith("ProjectSpark.Level", StringComparison.Ordinal))
                    .Distinct().ToArray() : Array.Empty<string>();
                var isolated = new List<string>();
                try
                {
                    foreach (var key in keys) { SparkBoardCheckpointStore.BeginFixture(key); isolated.Add(key); }
                    bool loaded = await Open(number);
                    result[1] = loaded.ToString();
                    if (!loaded) { result[9] = "The level did not load through the campaign manager."; return result; }
                    var layout = manager.LayoutLoader.ActiveLayout;
                    var items = layout.GetComponentsInChildren<SparkElectronicObject>();
                    var target = items.OfType<SparkResistor>().FirstOrDefault() ?? items.FirstOrDefault();
                    bool selected = target && executive.ActiveSelectionController.SelectLayoutTarget(layout, target) &&
                        executive.ActiveSelectionController.SelectedObject && executive.ActiveSelectionController.SelectedObject.transform == target.transform;
                    bool evaluation = await Wait(() => manager.HasCurrentElectricalEvaluation, 8);
                    string initialEvidence = EvaluationEvidence();
                    string retry = "not needed";
                    if (!evaluation)
                    {
                        var solver = manager.ElectricalSolver;
                        // One retry through the existing authoritative evaluator, only in the
                        // checkpoint-isolated campaign fixture and only on the same loaded level.
                        if (manager.ActiveLevel && manager.ActiveLevel.LevelNumber == number &&
                            manager.LayoutLoader.ActiveLayout == layout &&
                            manager.RuntimeState == LevelGamePlayManager.LevelRuntimeState.Playing &&
                            solver && solver.isActiveAndEnabled && !solver.IsSolving)
                        {
                            manager.EvaluateNow();
                            evaluation = await Wait(() => manager.HasCurrentElectricalEvaluation, 3);
                            retry = "native EvaluateNow invoked; current=" + evaluation;
                        }
                        else retry = "skipped: context, runtime state or solver busy/disabled";
                    }
                    context.Tick();
                    result[2] = items.Length.ToString(); result[3] = selected.ToString();
                    result[4] = layout.GetComponentsInChildren<SparkTerminal>().Length.ToString();
                    result[5] = context.Snapshot.SolveRevision.ToString();
                    result[6] = evaluation ? $"{manager.SatisfiedTargetCount}/{manager.ActiveTargetCount}" : "Unavailable";
                    result[8] = evaluation.ToString();
                    result[9] = (selected ? "Selection verified" : "No verified native selection") +
                        "; initial=[" + initialEvidence + "]; retry=" + retry + "; final=[" + EvaluationEvidence() + "]";
                    string EvaluationEvidence()
                    {
                        var solver = manager.ElectricalSolver;
                        return manager.DescribeElectricalEvaluationReadiness() +
                            "; solverAttempt=" + (solver ? OneLine(solver.LastSolveDiagnostic ?? "") : "missing") +
                            "; discoveredDevices=" + (solver && solver.ElectricalComponents != null ? solver.ElectricalComponents.Count : 0);
                    }
                    return result;
                }
                catch (Exception error) { result[9] = error.GetType().Name + ": " + error.Message; return result; }
                finally
                {
                    if (manager.ActiveLevel && manager.ActiveLevel.LevelNumber == number && manager.LayoutLoader.ActiveLayout)
                    {
                        manager.LayoutLoader.UnloadLevel();
                        await Task.Yield();
                    }
                    bool protectedSaves = Checkpoint(checkpointKey) == checkpoint;
                    foreach (var key in isolated) protectedSaves &= SparkBoardCheckpointStore.EndFixture(key);
                    result[7] = protectedSaves.ToString();
                }
            }

            string Ask(string phrase)
            {
                executive.Ask(phrase);
                string answer = executive.LastAnswer ?? "";
                log($"LIVE | {phrase} | {OneLine(answer)}");
                return answer;
            }

            async Task<bool> Open(int number)
            {
                int slot = manager.GetCampaignLevelIndices().Single(index => manager.GetLevel(index).LevelNumber == number);
                return manager.StartLevel(slot) && await Wait(() => manager.ActiveLevel && manager.ActiveLevel.LevelNumber == number &&
                    manager.LayoutLoader.ActiveLayout, 12);
            }
        }

        private static async Task VerifyExperimentalWorkflows(LevelGamePlayManager manager, SparkProExecutive executive,
            SparkSuperAbilityDirector director, Func<string, string> ask, Action<string> log)
        {
            string Ability(string command) => ask(AbilityPrefix + command);
            var layout = manager.LayoutLoader.ActiveLayout;
            var target = layout.GetComponentInChildren<SparkResistor>();
            int topology = manager.CircuitSystem.TopologyVersion;
            float timeScale = Time.timeScale;
            if (target && executive.ActiveSelectionController.SelectLayoutTarget(layout, target))
            {
                Vector3 nativePosition = target.transform.position;
                Ability("field open");
                var field = (Scene)typeof(SparkSuperAbilityDirector).GetField("fieldScene", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(director);
                if (field.IsValid() && field.isLoaded)
                {
                    var body = field.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Rigidbody>()).SingleOrDefault();
                    if (body)
                    {
                        Vector3 initial = body.position;
                        Ability("chronos record");
                        Ability("field lift");
                        bool moved = await Wait(() => (body.position - initial).sqrMagnitude > .0016f, 5);
                        Ability("chronos stop record");
                        ask("hey Spark freeze the experiment");
                        Ability("chronos first");
                        Vector3 first = body.position;
                        Ability("chronos last");
                        Vector3 last = body.position;
                        Ability("chronos reverse");
                        bool reverse = await Wait(() => (body.position - first).sqrMagnitude < .000001f, 5);
                        Ability("chronos replay");
                        bool forward = await Wait(() => (body.position - last).sqrMagnitude < .000001f, 5);
                        Ability("chronos resume");
                        log($"ISOLATED PHYSICS | lifted={moved} | recorded displacement={Vector3.Distance(first,last):F4} | reverse={reverse} | forward={forward} | live target unchanged={target.transform.position == nativePosition} | global time unchanged={Time.timeScale == timeScale}");
                    }
                    Ability("field close");
                    log($"FIELD CLEANUP | isolated scene unloaded={await Wait(() => !field.isLoaded, 5)}");
                }
                else log("FIELD BLOCKED | No isolated rigidbody scene opened from the native selection.");
            }

            Ability("trans step 5 20 2 r,1,2,1000 c,2,0,1");
            Ability("matrix import");
            Ability("matrix auto");
            ask("compare three alternative circuits");
            ask("create a digital twin");
            Ability("generator matrix");
            Ability("generator status");

            const string primeKey = "ProjectSpark.TitanV28.Experience";
            string originalHistory = Checkpoint(primeKey);
            director.KeepPrimeExperienceInSession = true;
            try
            {
                ask("hey spark design a one khz low pass filter");
                Ability("prime run");
                await Wait(() => director.PrimeRibbon == "PRIME / IDLE", 8);
                Ability("prime report");
                Ability("absolute automatic");
                Ability("absolute add 1 demonstrate");
                Ability("absolute add 3 design lowpass 1000");
                Ability("absolute run");
                await Wait(() => !director.AbsoluteRibbon.Contains("ACTIVE", StringComparison.Ordinal), 10);
                Ability("absolute history");
                Ability("absolute status");
                Ability("absolute add 2 demonstrate");
                Ability("absolute run");
                bool childStarted = await Wait(() => director.PrimeRibbon != "PRIME / IDLE", 4);
                ask("stop all Spark operations");
                bool stopped = await Wait(() => !director.AbsoluteRibbon.Contains("ACTIVE", StringComparison.Ordinal), 5);
                log($"EMERGENCY ALIAS | scheduled child active={childStarted} | owner and child stopped={stopped && director.PrimeRibbon == "PRIME / IDLE"}");
            }
            finally
            {
                Ability("absolute cancel");
                Ability("prime cancel");
                director.KeepPrimeExperienceInSession = false;
            }
            log($"EXPERIMENT ISOLATION | topology unchanged={manager.CircuitSystem.TopologyVersion == topology} | player PRIME history unchanged={Checkpoint(primeKey) == originalHistory}");
        }

        private static (int passed, int total) Counts(string message)
        {
            Match match = Regex.Match(message, @"\b(?<pass>\d+)\s*/\s*(?<total>\d+)\b");
            return match.Success ? (int.Parse(match.Groups["pass"].Value), int.Parse(match.Groups["total"].Value)) : (0, 0);
        }

        private static string Checkpoint(string key) => !string.IsNullOrEmpty(key) && PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;
        private static string OneLine(string value) => value.Replace("\r", "").Replace("\n", " / ");
        private static string Row(params string[] cells) => string.Join(",", cells.Select(value => "\"" + (value ?? "").Replace("\"", "\"\"") + "\""));

        private static async Task<bool> Wait(Func<bool> ready, float timeout)
        {
            double until = Time.realtimeSinceStartupAsDouble + timeout;
            while (!ready() && Time.realtimeSinceStartupAsDouble < until) await Task.Delay(50);
            return ready();
        }
    }
}
#endif
