#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using ProjectSpark.Gameplay;
using UnityEditor;
using UnityEngine;
using Mode = ProjectSpark.SparkV5.Pro.SparkEngineeringControlHub.OperatingMode;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static partial class SparkSmartMasterVerification
    {
        internal const string Prefix = "master-smart-";
        private const string Folder = SparkMasterAbilityVerification.Folder;
        private const string Menu = "Project Spark/Super AI/Smart Master Verification/";
        private const string Cache = Folder + "/Evidence/Smart_Behavior_Cache.json";
        private const string Shadow = Folder + "/Progress_Checkpoint.json";
        private const string Registry = Folder + "/Ability_Registry.json";
        private const string Common = "Assets/ProjectSpark/SparkV5/Pro/Integration/";
        private const string Gameplay = "Assets/My_Assets/_Project_Spark/Scripts/ProjectSpark/";
        private const string Layout = "Assets/My_Assets/_Project_Spark/Prefabs/Levels/Chapter_03/Level_21_Layout/";
        private const string MainMenu = "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";
        private const string Robot = "Assets/ProjectSpark/SparkV5/Pro/Generated/Spark AI.prefab";

        private sealed class Batch
        {
            internal readonly string Id, Executor, Scope;
            internal readonly Mode Mode;
            internal readonly string[] Commands, Sources;
            internal readonly Func<Session, Task> Verify;
            internal Batch(string id, string executor, Mode mode, string scope, string commands, Func<Session, Task> verify, params string[] sources)
            {
                Id = id; Executor = executor; Mode = mode; Scope = scope; Verify = verify; Sources = sources;
                Commands = commands.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Select(command => command.Contains('.') ? command : "omega." + command).ToArray();
            }
        }

        [MenuItem(Menu + "Run All Eligible Tests")] private static void RunAll() => Queue("all");
        [MenuItem(Menu + "Run Pending Tests")] private static void RunPending() => Queue("pending");
        [MenuItem(Menu + "Run Failed Tests")] private static void RunFailed() => Queue("failed");
        [MenuItem(Menu + "Run Changed Ability Tests")] private static void RunChanged() => Queue("changed");
        [MenuItem(Menu + "Run Read-Only Tests")] private static void RunReadOnly() => Queue("read-only");
        [MenuItem(Menu + "Run Manual Mode Tests")] private static void RunManual() => Queue("manual");
        [MenuItem(Menu + "Run Assisted Mode Tests")] private static void RunAssisted() => Queue("assisted");
        [MenuItem(Menu + "Run Automatic Mode Tests")] private static void RunAutomatic() => Queue("auto");
        [MenuItem(Menu + "Run Native Preview Tests")] private static void RunPreview() => Queue("preview");
        [MenuItem(Menu + "Run Authorized Native Fixture Tests")] private static void RunNative() => Queue("native");
        [MenuItem(Menu + "Resume Previous Session")] private static void Resume() => Queue("resume");
        [MenuItem(Menu + "Export Compact Report")] private static void ExportMenu() => Queue("export");
        private static void Queue(string filter) => SparkGrandOmegaAbsoluteVerification.Enqueue(Prefix + filter);
        internal static string LogPath => Folder + "/Evidence/Smart_Behavior_" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + ".txt";
        private static readonly Lazy<Batch[]> installedBatches = new(() => Batches.Concat(AdditionalBatches()).ToArray());
        private static Batch[] InstalledBatches => installedBatches.Value;

        private static JObject Read(string path) => File.Exists(path) ? JObject.Parse(File.ReadAllText(path)) : new JObject();
        private static string HashFile(string path)
        {
            using var sha = SHA256.Create();
            using var file = File.OpenRead(path);
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
        }
        private static string HashText(string value)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(value))).Replace("-", "");
        }
        private static string SourcePath(string path) => path.StartsWith("Assets/", StringComparison.Ordinal) ? path : Common + path;
        private static void Store(string path, JObject document)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".next";
            File.WriteAllText(temporary, document.ToString());
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }

        private static Dictionary<string, JObject> Fingerprints()
        {
            string definitionPath = Layout + "Level_21.asset";
            string layoutPath = Layout + "Level_21_Layout.prefab";
            var definition = AssetDatabase.LoadAssetAtPath<SparkLevelDefinition>(definitionPath);
            var layout = AssetDatabase.LoadAssetAtPath<GameObject>(layoutPath)?.GetComponent<SparkLevelLayout>();
            if (!definition || !layout) throw new InvalidOperationException("Missing authored Level 21 verification dependency.");
            string authored = SparkEngineeringSourceRevision.Capture(definition, layout, Array.Empty<string>());
            if (string.IsNullOrEmpty(authored)) throw new InvalidOperationException("Could not fingerprint authored Level 21 bindings.");
            const string sleeveBinding = "Assets/ProjectSpark/FinalCharacter/Runtime/SparkFinalDesignB.cs";
            string scene = File.ReadAllText(MainMenu);
            string presentationFreeScene = WithoutDesignBSleeves(scene);
            var settings = new[] { "ProjectSettings/ProjectSettings.asset", "Packages/manifest.json",
                "Packages/packages-lock.json" }.Select(HashFile).ToArray();
            string configuration = HashText(string.Join("\n", settings.Append(HashText(presentationFreeScene))));
            string completeConfiguration = HashText(string.Join("\n", settings.Append(HashFile(MainMenu))));
            var sleeveSources = Directory.GetFiles("Assets/ProjectSpark/DesignB/Runtime", "*.cs")
                .Select(path => path.Replace('\\', '/')).Append(sleeveBinding);
            var sleeveAssets = new[] { "Assets/ProjectSpark/DesignB/DesignB_Graphite_Rubber.mat",
                "Assets/ProjectSpark/FinalCharacter/Runtime/SparkFinalFace.cs" };
            string nativeConfiguration = HashText(string.Join("\n", new[] { completeConfiguration, HashFile(Robot) }
                .Concat(sleeveSources.Concat(sleeveAssets).OrderBy(path => path, StringComparer.Ordinal)
                    .Select(path => path + " " + HashFile(path)))));
            var discoveredPaths = AssetDatabase.GetDependencies(new[] { definitionPath, layoutPath });
            var deps = discoveredPaths.Where(p => File.Exists(p) &&
                (p.EndsWith(".cs", StringComparison.Ordinal) || p.EndsWith(".asset", StringComparison.Ordinal) || p.EndsWith(".prefab", StringComparison.Ordinal)));
            var shared = new[] { "SparkProExecutive.cs", "SparkSuperAbilityDirector.cs", "SparkEngineeringControlHub.cs",
                "Nexus/SparkNexusCatalog.cs", "Editor/SparkMasterAbilityVerification.cs", "Editor/SparkWorkbenchVerification.cs",
                "Editor/SparkSmartMasterVerification.cs", "Editor/SparkSmartMasterVerification.Batches.cs",
                Gameplay + "Levels/LevelGamePlayManager.cs", Gameplay + "Electrical/SparkElectricalSolver.cs" }.Select(SourcePath);
            var hashes = shared.Concat(deps).Concat(InstalledBatches.SelectMany(b => b.Sources).Select(SourcePath))
                .Distinct(StringComparer.Ordinal).ToDictionary(path => path, HashFile, StringComparer.Ordinal);
            return InstalledBatches.ToDictionary(b => b.Id, b =>
            {
                var inputs = shared.Concat(deps).Concat(b.Sources.Select(SourcePath)).Distinct(StringComparer.Ordinal)
                    .OrderBy(path => path, StringComparer.Ordinal).Select(path => path + " " + hashes[path]);
                string dependency = HashText(string.Join("\n", inputs));
                string fixture = hashes[Common + "Editor/SparkSmartMasterVerification.Batches.cs"];
                string runtimeConfiguration = b.Scope switch
                {
                    "native" => nativeConfiguration,
                    "read-only" or "isolated" or "preview" => configuration,
                    _ => completeConfiguration
                };
                string revision = HashText(string.Join("\n", dependency, runtimeConfiguration, authored, fixture, Application.unityVersion,
                    EditorUserBuildSettings.activeBuildTarget.ToString(), b.Executor, b.Mode.ToString()));
                return new JObject { ["key"] = revision, ["dependencies"] = dependency, ["configuration"] = runtimeConfiguration,
                    ["authored_level"] = HashText(authored), ["fixture"] = fixture, ["unity"] = Application.unityVersion };
            }, StringComparer.Ordinal);
        }

        // Retain every scene object and field except the one presentation-only Design B
        // component and its owner reference. Any unexpected serialization keeps the full input.
        private static string WithoutDesignBSleeves(string scene)
        {
            const string script = "aeb5b182d9a97844aa1f2293f40ffc89";
            const string type = "Assembly-CSharp::ProjectSpark.FinalCharacter.SparkFinalDesignB";
            const StringComparison comparison = StringComparison.Ordinal;
            string identifier = $"m_EditorClassIdentifier: {type}";
            int at = scene.IndexOf(identifier, comparison);
            if (at < 0 || scene.IndexOf(identifier, at + identifier.Length, comparison) >= 0) return scene;
            int start = scene.LastIndexOf("\n--- !u!", at, comparison) + 1;
            int end = scene.IndexOf("\n--- !u!", at, comparison);
            if (end < 0) end = scene.Length;
            else end++;
            string sleeve = scene.Substring(start, end - start);
            var header = Regex.Match(sleeve, @"\A--- !u!114 &(?<id>[0-9]+)\r?\nMonoBehaviour:\r?\n");
            if (!header.Success || !sleeve.Contains($"guid: {script}, type: 3}}", comparison)) return scene;
            string id = header.Groups["id"].Value;
            string without = scene.Remove(start, end - start);
            string component = $@"(?m)^  - component: \{{fileID: {id}\}}\r?\n";
            if (Regex.Matches(without, $@"fileID: {id}(?=[,}}])").Count != 1 ||
                !Regex.IsMatch(without, component)) return scene;
            return Regex.Replace(without, component, "");
        }

        internal static bool Prepare(string request)
        {
            string filter = request.Substring(Prefix.Length);
            var ledger = Read(Cache);
            var results = ledger["batches"] as JObject ?? new JObject();
            var revisions = Fingerprints();
            bool Current(Batch batch) => (string)results[batch.Id]?["revision"]?["key"] == (string)revisions[batch.Id]["key"];
            bool Passed(Batch batch) => Current(batch) && (string)results[batch.Id]?["status"] == "passed";
            var previous = (ledger["resume_selection"] as JArray)?.Values<string>().ToHashSet(StringComparer.Ordinal);
            const string only = "only=";
            var requested = filter.StartsWith(only, StringComparison.Ordinal)
                ? filter.Substring(only.Length).Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal)
                : null;
            if (requested != null && (requested.Count == 0 || requested.Except(revisions.Keys).Any()))
                throw new InvalidOperationException("The requested Smart verification batch selection is empty or contains an unknown batch.");
            var selection = InstalledBatches.Where(b => filter switch
            {
                "all" => b.Scope != "native",
                "pending" => b.Scope != "native" && !Passed(b) && (!Current(b) || (string)results[b.Id]?["status"] != "failed"),
                "failed" => b.Scope != "native" && (string)results[b.Id]?["status"] == "failed",
                "changed" => b.Scope != "native" && results[b.Id] != null && !Current(b),
                "resume" => !Passed(b) && (previous == null || previous.Contains(b.Id)),
                "read-only" or "preview" or "native" => b.Scope == filter && !Passed(b),
                "manual" or "assisted" or "auto" => b.Scope != "native" && b.Mode.ToString().ToLowerInvariant() == filter && !Passed(b),
                "new" => b.Scope != "native" && results[b.Id] == null,
                "export" => false,
                _ when requested != null => requested.Contains(b.Id),
                _ => throw new InvalidOperationException("Unknown smart verification selection: " + filter)
            }).Select(b => b.Id).ToArray();
            ledger["selection"] = new JArray(selection);
            if (selection.Length > 0 && filter != "resume") ledger["resume_selection"] = new JArray(selection);
            ledger["batches"] = results;
            ledger["revisions"] = JObject.FromObject(revisions);
            ledger["filter"] = filter;
            Store(Cache, ledger);
            Publish(ledger);
            if (selection.Length == 0) UpdateRegistry(ledger);
            return selection.Length > 0;
        }

        internal static async Task Run(SparkProExecutive executive, LevelGamePlayManager manager, SparkEngineeringControlHub hub,
            Func<string, string> ask, Func<bool> statePreserved, string trace, Action<string> log)
        {
            var ledger = Read(Cache);
            var results = (JObject)ledger["batches"];
            var selected = ((JArray)ledger["selection"]).Values<string>().ToHashSet(StringComparer.Ordinal);
            var actualRevisions = Fingerprints();
            if (selected.Any(id => !JToken.DeepEquals(ledger["revisions"][id], actualRevisions[id])))
                throw new InvalidOperationException("Verification dependencies changed after preparation. Use the Changed Ability Tests menu to refresh the selection.");
            int failures = 0;
            string openingScene = HashFile(MainMenu);
            foreach (var batch in InstalledBatches.Where(b => selected.Contains(b.Id)))
            {
                var binding = manager.LayoutLoader.ActiveLayout;
                var session = new Session(executive, manager, ask, log);
                int topology = manager.CircuitSystem.TopologyVersion;
                int operation = hub.WiringOperationRevision;
                hub.SelectMode(batch.Mode);
                string state = "passed";
                string reason = null;
                try
                {
                    if (hub.Mode != batch.Mode) throw new InvalidOperationException("Engineering mode request was rejected.");
                    await batch.Verify(session);
                    if (!batch.Commands.SequenceEqual(session.Rows.Select(row => (string)row["id"])))
                        throw new InvalidOperationException("Batch command coverage differs from its declared sequence.");
                }
                catch (Exception error) { state = "failed"; reason = error.Message; }
                bool preserved = statePreserved() && manager.LayoutLoader.ActiveLayout == binding &&
                    manager.CircuitSystem.TopologyVersion == topology && hub.WiringOperationRevision == operation &&
                    HashFile(MainMenu) == openingScene;
                if (!preserved) { state = "failed"; reason = (reason == null ? "" : reason + " | ") + "Fixture preservation check failed."; }
                if (state == "failed") failures++;
                results[batch.Id] = new JObject { ["status"] = state, ["reason"] = reason,
                    ["executor"] = batch.Executor, ["scope"] = batch.Scope, ["mode"] = batch.Mode.ToString(),
                    ["revision"] = ledger["revisions"][batch.Id].DeepClone(), ["context"] = "Level 21, topology " + topology,
                    ["trace"] = trace.Replace('\\', '/'), ["steps"] = new JArray(session.Rows),
                    ["completed_utc"] = DateTime.UtcNow.ToString("O") };
                ledger["last_completed_batch"] = batch.Id;
                Store(Cache, ledger);
                Publish(ledger);
                log((state == "passed" ? "PASS " : "FAIL ") + batch.Id + " | " + session.Rows.Count + "/" + batch.Commands.Length +
                    " steps" + (reason == null ? "" : " | " + reason));
                if (!preserved) break;
            }
            UpdateRegistry(ledger);
            if (failures > 0) throw new InvalidOperationException($"{failures} smart verification batches failed. See the compact results and raw trace.");
        }

        private static void UpdateRegistry(JObject ledger)
        {
            var registry = Read(Registry);
            if (!(registry["entries"] is JArray entries)) return;
            var tested = new Dictionary<string, (JToken batch, JToken step)>(StringComparer.Ordinal);
            var planned = new HashSet<string>(InstalledBatches.SelectMany(batch => batch.Commands), StringComparer.Ordinal);
            var revisions = (JObject)ledger["revisions"];
            foreach (var group in ((JObject)ledger["batches"]).Properties())
            {
                if (!JToken.DeepEquals(group.Value["revision"], revisions[group.Name])) continue;
                foreach (var row in (JArray)group.Value["steps"])
                    tested[(string)row["id"]] = (group.Value, row);
            }
            foreach (var entry in entries.OfType<JObject>())
            {
                string id = (string)entry["ID"];
                string previous = (string)entry["Behavior tier before Smart runner"] ?? (string)entry["Runtime evidence tier"];
                entry["Behavior tier before Smart runner"] = previous;
                entry["Runtime evidence tier"] = previous;
                entry["Smart verification"] = planned.Contains(id) ? "Pending or invalidated" : "Fixture pending";
                entry["Smart executor"] = "";
                entry["Smart scope"] = "";
                entry["Smart observed outcome"] = "";
                entry["Smart evidence"] = "";
                entry["Smart dependency revision"] = "";
                if (!tested.TryGetValue(id, out var test)) continue;
                bool passed = (string)test.batch["status"] == "passed" && (bool)test.step["passed"];
                entry["Smart verification"] = passed ? "Behavior verified" : "Batch requires review";
                entry["Smart executor"] = (string)test.batch["executor"];
                entry["Smart scope"] = (string)test.batch["scope"];
                entry["Smart observed outcome"] = (string)test.step["actual"];
                entry["Smart evidence"] = (string)test.batch["trace"];
                entry["Smart dependency revision"] = (string)test.batch["revision"]["key"];
                if (passed) entry["Runtime evidence tier"] = "Current scoped behavior";
            }
            registry["runtime_tiers"] = JObject.FromObject(entries.GroupBy(entry => (string)entry["Runtime evidence tier"])
                .ToDictionary(group => group.Key, group => group.Count()));
            Store(Registry, registry);
            var columns = ((JObject)entries[0]).Properties().Select(property => property.Name).ToArray();
            string Cell(string value) => "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
            var lines = entries.Select(entry => string.Join(",", columns.Select(column => Cell((string)entry[column]))));
            File.WriteAllLines(Folder + "/Ability_Registry.csv", lines.Prepend(string.Join(",", columns.Select(Cell))));
        }

        private static void Publish(JObject ledger)
        {
            var result = (JObject)ledger["batches"];
            var revisions = (JObject)ledger["revisions"];
            var statuses = InstalledBatches.ToDictionary(batch => batch.Id, batch => result[batch.Id] == null ? "pending" :
                !JToken.DeepEquals(result[batch.Id]["revision"], revisions[batch.Id]) ? "invalidated" : (string)result[batch.Id]["status"]);
            var checkpoint = Read(Shadow);
            checkpoint["smart_verification"] = new JObject { ["cache"] = "Evidence/Smart_Behavior_Cache.json",
                ["last_completed_batch"] = ledger["last_completed_batch"]?.DeepClone(),
                ["batches"] = JObject.FromObject(statuses), ["valid_shared_executor_evidence"] = new JArray(),
                ["next_required_task"] = string.Join(", ", statuses.Where(entry => entry.Value != "passed").Select(entry => entry.Key)) };
            Store(Shadow, checkpoint);
            var lines = new List<string> { "Smart verification | Level 21 | one Play Mode session for each selected set of batches",
                $"Filter: {(string)ledger["filter"]} | Selected: {((JArray)ledger["selection"]).Count}" };
            foreach (var batch in InstalledBatches)
            {
                var record = result[batch.Id];
                lines.Add($"{statuses[batch.Id]} | {batch.Id} | {batch.Executor} | {(record?["steps"] as JArray)?.Count ?? 0}/{batch.Commands.Length} outcomes");
                if (statuses[batch.Id] != "failed") continue;
                lines.Add("  Reason: " + (string)record?["reason"]);
                foreach (var step in record?["steps"]?.Where(row => !(bool)row["passed"]) ?? Enumerable.Empty<JToken>())
                    lines.Add($"  {(string)step["id"]} | expected {(string)step["expected"]} | actual {(string)step["actual"]} | {batch.Sources.FirstOrDefault()} | inspect raw trace and rerun failed group");
            }
            File.WriteAllLines(Folder + "/Evidence/Smart_Behavior_Compact.txt", lines);
        }

        private sealed class Session
        {
            private readonly Dictionary<string, NexusCommand> commands = SparkNexusCatalog.Native().ToDictionary(entry => entry.Id);
            internal readonly List<JObject> Rows = new();
            internal readonly SparkProExecutive Executive;
            internal readonly LevelGamePlayManager Manager;
            internal readonly SparkSuperAbilityDirector Director;
            internal readonly Action<string> Log;
            private readonly Func<string, string> ask;
            internal Session(SparkProExecutive executive, LevelGamePlayManager manager, Func<string, string> ask, Action<string> log)
            { Executive = executive; Manager = manager; Director = executive.GetComponent<SparkSuperAbilityDirector>(); this.ask = ask; Log = log; }
            private string Phrase(string id, string value) => commands[id].Phrase.Contains("{value}", StringComparison.Ordinal)
                ? commands[id].Format(value) : commands[id].Phrase + value;
            internal string Send(string id, string suffix = "") => ask(Phrase(id, suffix));
            internal void Probe(string id, string expected, Func<string, (bool passed, string actual)> observe, string suffix = "")
            {
                string reply = Send(id, suffix);
                (bool passed, string actual) result;
                try { result = observe(reply); }
                catch (Exception error) { result = (false, error.GetType().Name + ": " + error.Message + " | " + reply); }
                Rows.Add(new JObject { ["id"] = id, ["phrase"] = Phrase(id, suffix), ["expected"] = expected,
                    ["actual"] = result.actual, ["passed"] = result.passed });
                Log($"ASSERT | {id} | {result.passed} | expected: {expected} | observed: {result.actual.Replace('\n', '/')}");
                if (!result.passed) throw new InvalidOperationException(id + " expected " + expected + "; observed " + result.actual);
            }
            internal static T Inspect<T>(object owner, string name)
            {
                if (owner == null) return default;
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                var type = owner.GetType();
                var field = type.GetField(name, flags);
                return (T)(field != null ? field.GetValue(owner) : type.GetProperty(name, flags).GetValue(owner));
            }
        }
    }
}
#endif
