#if UNITY_EDITOR
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    [InitializeOnLoad]
    internal sealed class SparkAutoDrawFactorySync : AssetPostprocessor, IPreprocessBuildWithReport
    {
        private static readonly ConcurrentQueue<string> Paths = new();
        private static readonly ConcurrentQueue<string> ExternalPaths = new();
        private static readonly FileSystemWatcher[] Watchers;
        private const string CampaignScene = "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";
        private const string LevelAssets = "Assets/My_Assets/_Project_Spark/Prefabs/Levels/";
        private const string NativePlans = "Assets/Resources/SparkNativeWirePlans/";
        private static List<SparkAutoDrawFactoryBuilder.LevelCandidate> registered;
        private static double quietUntil, nextExternalProbe;
        private static Dictionary<string, (long modified, long bytes)> externalSnapshot;
        private static string[] indexedExternalSources = Array.Empty<string>();
        private static DateTime discoveryIndexTime;
        internal static event Action Refreshed;

        static SparkAutoDrawFactorySync()
        {
            Watchers = new[] { Watch(SparkAutoDrawSourceDiscovery.DraftFolder),
                Watch(Path.GetDirectoryName(SparkAutoDrawSourceDiscovery.CampaignEvidence)),
                Watch("Game-Creations/Level Creations") }.Where(watcher => watcher != null).ToArray();
            AssemblyReloadEvents.beforeAssemblyReload += () =>
            {
                foreach (var watcher in Watchers) watcher.Dispose();
            };
            EditorApplication.update += Flush;
            EditorApplication.playModeStateChanged += change =>
            {
                if (change == PlayModeStateChange.ExitingEditMode) CheckReviews(throwOnStale: false);
            };
        }

        private static FileSystemWatcher Watch(string path)
        {
            if (!Directory.Exists(path)) return null;
            var watcher = new FileSystemWatcher(Path.GetFullPath(path)) { IncludeSubdirectories = true };
            void Queue(string value) => ExternalPaths.Enqueue(value.Replace('\\', '/'));
            watcher.Changed += (_, args) => Queue(args.FullPath);
            watcher.Created += (_, args) => Queue(args.FullPath);
            watcher.Deleted += (_, args) => Queue(args.FullPath);
            watcher.Renamed += (_, args) => { Queue(args.FullPath); Queue(args.OldFullPath); };
            watcher.EnableRaisingEvents = true;
            return watcher;
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (!SparkAutoDrawFactoryBuilder.AutoSync || EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach (string path in imported.Concat(deleted).Concat(moved).Concat(movedFrom))
            {
                if (path.StartsWith(SparkAutoDrawFactoryBuilder.Plans + "/", StringComparison.Ordinal) ||
                    path.StartsWith(SparkAutoDrawFactoryBuilder.Recipes + "/", StringComparison.Ordinal)) continue;
                if (path == CampaignScene || path.StartsWith(LevelAssets, StringComparison.Ordinal) ||
                    path.StartsWith(NativePlans, StringComparison.Ordinal) ||
                    path.StartsWith("Assets/ProjectSpark/AutoDrawFactory/AuthoringCSV/", StringComparison.Ordinal))
                    Paths.Enqueue(path);
            }
            quietUntil = EditorApplication.timeSinceStartup + 1.5;
        }

        private static void Flush()
        {
            double now = EditorApplication.timeSinceStartup;
            if (SparkAutoDrawFactoryBuilder.AutoSync && now >= nextExternalProbe &&
                !EditorApplication.isCompiling && !EditorApplication.isUpdating &&
                !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                nextExternalProbe = now + 3;
                PollExternalSources(now);
            }
            string root = Directory.GetCurrentDirectory().Replace('\\', '/') + "/";
            while (ExternalPaths.TryDequeue(out string path))
                if (path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                {
                    Paths.Enqueue(path.Substring(root.Length));
                    quietUntil = EditorApplication.timeSinceStartup + 1.5;
                }
            if (Paths.IsEmpty || EditorApplication.timeSinceStartup < quietUntil ||
                EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            var changes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (Paths.TryDequeue(out string changed)) changes.Add(changed);
            if (!SparkAutoDrawFactoryBuilder.AutoSync) return;
            try
            {
                if (changes.Contains(CampaignScene)) registered = null;
                var levels = registered ??= SparkAutoDrawFactoryBuilder.Discover();
                var affected = Affected(levels, changes);
                if (affected.Count == 0) return;
                var discovery = new SparkAutoDrawSourceDiscovery();
                var log = new List<string>();
                foreach (var level in levels.Where(level => affected.Contains(level.level) && level.level != 20))
                {
                    var result = SparkAutoDrawFactoryBuilder.Assess(level, discovery);
                    SparkAutoDrawFactoryBuilder.Persist(result);
                    log.Add(SparkAutoDrawCsv.Encode(new object[] { DateTime.UtcNow.ToString("O"), level.level, result.note }));
                }
                AssetDatabase.SaveAssets();
                Directory.CreateDirectory(SparkAutoDrawFactoryBuilder.ReportFolder);
                File.AppendAllLines(SparkAutoDrawFactoryBuilder.ReportFolder + "/Auto_Sync.csv", log);
                Refreshed?.Invoke();
            }
            catch (Exception error) { Debug.LogError("[Auto Draw Factory] Sync failed: " + error); }
        }

        private static void PollExternalSources(double now)
        {
            // Native filesystem events are combined with a cheap metadata probe.
            // The probe only touches indexed engineering documents and the draft directory.
            try
            {
                string indexPath = SparkAutoDrawFactoryBuilder.ReportFolder + "/Source_Discovery.csv";
                if (File.Exists(indexPath))
                {
                    DateTime indexTime = File.GetLastWriteTimeUtc(indexPath);
                    if (indexTime != discoveryIndexTime)
                    {
                        discoveryIndexTime = indexTime;
                        var index = new SparkAutoDrawCsv(indexPath);
                        indexedExternalSources = index.Rows.SelectMany(row => index.Get(row, "AuthoredEvidence").Split('|')
                            .Append(index.Get(row, "SourcePath"))).Select(SparkAutoDrawSourceDiscovery.SourcePath)
                            .Where(path => path.StartsWith("Game-Creations/", StringComparison.Ordinal))
                            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                    }
                }
                string draftFolder = SparkAutoDrawSourceDiscovery.DraftFolder;
                var drafts = Directory.Exists(draftFolder)
                    ? Directory.EnumerateFiles(draftFolder).Where(path =>
                        path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
                        path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                    : Array.Empty<string>();
                var current = new Dictionary<string, (long, long)>(StringComparer.OrdinalIgnoreCase);
                foreach (string entry in drafts.Concat(indexedExternalSources).Append(SparkAutoDrawSourceDiscovery.CampaignEvidence))
                {
                    string path = entry.Replace('\\', '/');
                    var info = new FileInfo(path);
                    if (info.Exists) current[path] = (info.LastWriteTimeUtc.Ticks, info.Length);
                }
                if (externalSnapshot != null)
                {
                    foreach (string path in current.Keys.Concat(externalSnapshot.Keys).Distinct(StringComparer.OrdinalIgnoreCase))
                        if (!current.TryGetValue(path, out var stamp) || !externalSnapshot.TryGetValue(path, out var prior) ||
                            stamp != prior)
                        {
                            Paths.Enqueue(path);
                            quietUntil = now + 1.5;
                        }
                }
                externalSnapshot = current;
            }
            catch (IOException) { /* An authoring file can be replaced during the probe. Retry at the next interval. */ }
            catch (UnauthorizedAccessException) { /* Unity may be waiting for an external write to finish. */ }
        }

        private static HashSet<int> Affected(List<SparkAutoDrawFactoryBuilder.LevelCandidate> levels, HashSet<string> changes)
        {
            var affected = new HashSet<int>();
            string path = SparkAutoDrawFactoryBuilder.ReportFolder + "/Source_Discovery.csv";
            var previous = new HashSet<(int, string, string)>();
            if (File.Exists(path))
            {
                var index = new SparkAutoDrawCsv(path);
                foreach (var row in index.Rows)
                {
                    if (!int.TryParse(index.Get(row, "Level"), out int level)) continue;
                    previous.Add((level, index.Get(row, "Definition"), index.Get(row, "Layout")));
                    if (index.Get(row, "AuthoredEvidence").Split('|').Append(index.Get(row, "SourcePath"))
                            .Select(SparkAutoDrawSourceDiscovery.SourcePath)
                            .Any(changes.Contains))
                        affected.Add(level);
                }
            }

            foreach (var level in levels)
            {
                string layoutDirectory = level.layout ? Path.GetDirectoryName(level.layoutPath).Replace('\\', '/') + "/" : "";
                if (changes.Contains(level.sourcePath ?? "") || changes.Contains(level.layoutPath ?? "") ||
                    layoutDirectory.Length > 0 && changes.Any(change => change.StartsWith(layoutDirectory, StringComparison.OrdinalIgnoreCase)) ||
                    changes.Contains(CampaignScene) && !previous.Contains((level.level, level.sourcePath, level.layoutPath)))
                    affected.Add(level.level);
            }
            foreach (string sourcePath in changes.Where(change => change.StartsWith(NativePlans, StringComparison.Ordinal)))
            {
                var asset = AssetDatabase.LoadAssetAtPath<ProjectSpark.SparkV5.Pro.SparkNativeWiringPlan>(sourcePath);
                if (asset) affected.Add(asset.LevelNumber);
            }

            // New external records are resolved by their schema and exact campaign binding.
            if (changes.Any(change => change.StartsWith(SparkAutoDrawSourceDiscovery.DraftFolder + "/", StringComparison.Ordinal) ||
                change.StartsWith("Assets/ProjectSpark/AutoDrawFactory/AuthoringCSV/", StringComparison.Ordinal)))
            {
                var json = new SparkAutoDrawJsonImporter();
                var board = new SparkAutoDrawBoardCsvImporter();
                var csv = new SparkAutoDrawEngineeringCsvImporter();
                foreach (var level in levels.Where(level => level.layout && level.level != 20))
                    if (json.Read(level).Concat(board.Read(level)).Concat(csv.Read(level)).Any(source => changes.Contains(source.path)))
                        affected.Add(level.level);
            }
            return affected;
        }

        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report) => CheckReviews(throwOnStale: true);

        private static void CheckReviews(bool throwOnStale)
        {
            var plans = Resources.LoadAll<SparkAutoDrawPlan>("SparkAutoDrawFactory").Where(plan => plan && plan.HasRecordedReview).ToArray();
            if (plans.Length == 0) return;
            try
            {
                var levels = SparkAutoDrawFactoryBuilder.Discover().ToDictionary(level => level.level);
                var sources = new SparkAutoDrawSourceDiscovery();
                foreach (var plan in plans.Where(plan => plan.LevelNumber != 20))
                {
                    bool stale = !levels.TryGetValue(plan.LevelNumber, out var level);
                    if (!stale)
                    {
                        var result = SparkAutoDrawFactoryBuilder.Assess(level, sources);
                        stale = result.state != SparkAutoDrawPlanState.Draft || !plan.IsApproved ||
                            !plan.MatchesAuthoredRevision(result.revision, () => SparkAutoDrawFactoryBuilder.EngineeringRevision(result)) ||
                            !plan.TryGetExecution(level.definition, level.layout, out _, out _);
                    }
                    if (!stale) continue;
                    plan.EditorMarkStale();
                    EditorUtility.SetDirty(plan);
                    AssetDatabase.SaveAssetIfDirty(plan);
                }
            }
            catch (Exception error)
            {
                if (throwOnStale) throw new BuildFailedException("Unable to verify Factory review revisions: " + error.Message);
                foreach (var plan in plans.Where(plan => plan.LevelNumber != 20)) plan.EditorMarkStale();
                Debug.LogError("[Auto Draw Factory] Review validation failed: " + error);
            }
        }
    }
}
#endif
