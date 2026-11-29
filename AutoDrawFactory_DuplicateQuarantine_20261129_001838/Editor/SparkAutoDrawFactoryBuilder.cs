#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using ProjectSpark.Gameplay;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    internal static class SparkAutoDrawFactoryBuilder
    {
        internal const string Recipes = "Assets/ProjectSpark/AutoDrawFactory/AuthoringRecipes";
        internal const string Plans = "Assets/ProjectSpark/AutoDrawFactory/Resources/SparkAutoDrawFactory";
        internal const string EditorPref = "ProjectSpark.AutoDrawFactory.AutoSync.v22";
        private static readonly Regex LevelFolder = new Regex(@"(?:^|/)Level_0*(\d+)_Layout(?:/|\.|$)", RegexOptions.IgnoreCase);
        private static readonly Regex LevelDefinitionFile = new Regex(@"(?:^|/)Level_0*(\d+)\.asset$", RegexOptions.IgnoreCase);
        private static bool scheduled;
        internal static bool AutoSync { get => EditorPrefs.GetBool(EditorPref, true); set => EditorPrefs.SetBool(EditorPref, value); }

        internal sealed class LevelCandidate
        {
            internal int level;
            internal string sourcePath;
            internal GameObject prefab;
        }

        internal static List<LevelCandidate> Discover()
        {
            var map = new SortedDictionary<int, LevelCandidate>();
            // Candidate discovery is NOT circuit evidence and does not register production plans.
            foreach (string path in AssetDatabase.GetAllAssetPaths())
            {
                if (!path.StartsWith("Assets/", StringComparison.Ordinal)) continue;
                Match m = LevelFolder.Match(path);
                if (!m.Success) m = LevelDefinitionFile.Match(path);
                if (!m.Success || !int.TryParse(m.Groups[1].Value, out int level) || level < 1) continue;
                if (!map.TryGetValue(level, out var record))
                { record = new LevelCandidate { level = level }; map.Add(level, record); }
                if (record.sourcePath == null || (path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) &&
                    !record.sourcePath.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))) record.sourcePath = path;
                if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                {
                    GameObject obj = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (obj && obj.GetComponentInChildren<SparkLevelSceneBindings>(true) && record.prefab == null)
                        record.prefab = obj;
                }
            }
            return map.Values.ToList();
        }

        internal static SparkAutoDrawRecipe GetRecipe(int level)
        {
            string path = Recipes + "/Level_" + level.ToString("000") + "_Recipe.asset";
            return AssetDatabase.LoadAssetAtPath<SparkAutoDrawRecipe>(path);
        }
        internal static SparkAutoDrawPlan GetPlan(int level)
        {
            string path = Plans + "/Level_" + level.ToString("000") + "_AutoDraw.asset";
            return AssetDatabase.LoadAssetAtPath<SparkAutoDrawPlan>(path);
        }
        internal static void EnsureFolders()
        {
            EnsureFolder(Recipes);
            EnsureFolder(Plans);
        }
        private static void EnsureFolder(string dir)
        {
            string[] parts = dir.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string child = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(child)) AssetDatabase.CreateFolder(current, parts[i]);
                current = child;
            }
        }
        internal static SparkAutoDrawRecipe EnsureRecipe(LevelCandidate candidate)
        {
            var recipe = GetRecipe(candidate.level);
            if (recipe) return recipe;
            EnsureFolders();
            recipe = ScriptableObject.CreateInstance<SparkAutoDrawRecipe>();
            recipe.levelNumber = candidate.level;
            recipe.layoutPrefab = candidate.prefab;
            recipe.layoutName = candidate.prefab ? candidate.prefab.name : "";
            AssetDatabase.CreateAsset(recipe, Recipes + "/Level_" + candidate.level.ToString("000") + "_Recipe.asset");
            return recipe;
        }

        internal static string Revision(SparkAutoDrawRecipe recipe)
        {
            // Source payload + Unity dependency hash: any altered authored asset invalidates review.
            var b = new StringBuilder();
            b.Append(recipe.levelNumber).Append('|').Append(recipe.layoutName).Append('|').Append(recipe.authoringEvidence);
            if (recipe.layoutPrefab)
            {
                string path = AssetDatabase.GetAssetPath(recipe.layoutPrefab);
                b.Append('|').Append(AssetDatabase.AssetPathToGUID(path));
                b.Append('|').Append(AssetDatabase.GetAssetDependencyHash(path).ToString());
            }
            foreach (var s in recipe.steps)
                if (s != null) b.Append('|').Append(s.id).Append('|').Append(s.action).Append('|').Append(s.fromId)
                    .Append('|').Append(s.toId).Append('|').Append(s.targetId).Append('|').Append(s.evidence).Append('|').Append(s.dependsOn);
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(b.ToString()));
                var hex = new StringBuilder(bytes.Length * 2);
                foreach (byte byt in bytes) hex.Append(byt.ToString("x2"));
                return hex.ToString();
            }
        }

        internal static List<string> Validate(SparkAutoDrawRecipe r)
        {
            var issues = new List<string>();
            if (!r || r.levelNumber < 1) { issues.Add("Missing recipe/level number"); return issues; }
            if (string.IsNullOrWhiteSpace(r.layoutName)) issues.Add("Exact layout name is missing");
            if (!r.layoutPrefab) issues.Add("Authoritative layout prefab not assigned; cannot validate stable terminal bindings");
            if (string.IsNullOrWhiteSpace(r.authoringEvidence)) issues.Add("Missing authored source evidence");
            if (r.steps == null || r.steps.Count == 0) issues.Add("No authored action records: enter real wiring/board recipe first");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var graph = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            SparkLevelSceneBindings bindings = r.layoutPrefab ? r.layoutPrefab.GetComponentInChildren<SparkLevelSceneBindings>(true) : null;
            if (r.layoutPrefab && !bindings) issues.Add("Prefab does not contain SparkLevelSceneBindings");
            if (bindings != null && !bindings.Validate(out string bindingError)) issues.Add("SceneBindings: " + bindingError);
            foreach (var s in r.steps ?? new List<SparkAutoDrawStep>())
            {
                if (s == null) { issues.Add("Null action"); continue; }
                if (string.IsNullOrWhiteSpace(s.id) || !ids.Add(s.id)) issues.Add("Blank/duplicate action ID: " + s.id);
                if (string.IsNullOrWhiteSpace(s.evidence)) issues.Add(s.id + ": missing row-level authored evidence");
                if (s.action == SparkAutoDrawActionKind.NativeWire)
                {
                    if (string.IsNullOrWhiteSpace(s.fromId) || string.IsNullOrWhiteSpace(s.toId) || s.fromId == s.toId)
                        issues.Add(s.id + ": invalid terminal pair");
                    else if (bindings != null && (!bindings.IsTerminalIdDeclared(s.fromId) || !bindings.IsTerminalIdDeclared(s.toId)))
                        issues.Add(s.id + ": one or both stable terminal IDs are not declared");
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(s.targetId))
                        issues.Add(s.id + ": " + s.action + " requires a stable native targetId");
                    if (!HasNativeAdapterType(s.action))
                        issues.Add(s.id + ": " + s.action + " has no installed native adapter implementation; cannot approve");
                }
                graph[s.id ?? ""] = (s.dependsOn ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(v => v.Trim()).Where(v => v.Length > 0).ToList();
            }
            var state = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var key in graph.Keys)
                Visit(key, graph, state, issues);
            return issues;
        }
        private static bool HasNativeAdapterType(SparkAutoDrawActionKind kind)
        {
            // An installed native adapter is a necessary, not sufficient, condition.
            // Runtime checks unique matching adapter and verified tool postconditions.
            foreach (Type type in TypeCache.GetTypesDerivedFrom<MonoBehaviour>())
                if (!type.IsAbstract && typeof(ISparkAutoDrawNativeActionAdapter).IsAssignableFrom(type))
                    return true;
            return false;
        }
        private static List<SparkAutoDrawStep> SortSteps(List<SparkAutoDrawStep> steps)
        {
            var byId = new Dictionary<string, SparkAutoDrawStep>(StringComparer.Ordinal);
            foreach (var s in steps) if (s != null && !string.IsNullOrWhiteSpace(s.id)) byId[s.id] = s;
            var ordered = new List<SparkAutoDrawStep>();
            var done = new HashSet<string>(StringComparer.Ordinal);
            foreach (var s in steps) VisitSort(s, byId, done, ordered);
            return ordered;
        }
        private static void VisitSort(SparkAutoDrawStep s, Dictionary<string, SparkAutoDrawStep> byId,
            HashSet<string> done, List<SparkAutoDrawStep> ordered)
        {
            if (s == null || string.IsNullOrWhiteSpace(s.id) || !done.Add(s.id)) return;
            foreach (string raw in (s.dependsOn ?? "").Split(','))
                if (byId.TryGetValue(raw.Trim(), out var dep)) VisitSort(dep, byId, done, ordered);
            ordered.Add(s);
        }
        private static void Visit(string key, Dictionary<string, List<string>> graph, Dictionary<string, int> marks, List<string> issues)
        {
            if (marks.TryGetValue(key, out int value))
            { if (value == 1) issues.Add("Cycle detected at " + key); return; }
            marks[key] = 1;
            foreach (var dep in graph[key])
                if (!graph.ContainsKey(dep)) issues.Add(key + ": missing prerequisite " + dep);
                else Visit(dep, graph, marks, issues);
            marks[key] = 2;
        }

        internal static string Generate(LevelCandidate candidate)
        {
            if (candidate == null) return "No selected level";
            if (candidate.level == 20) return "SKIPPED: Level 20 is protected by user instruction";
            var recipe = EnsureRecipe(candidate);
            SparkAutoDrawRecipeCsvImport.TryAutoLoad(candidate, recipe);
            SparkAutoDrawExistingPlanImport.TryImport(candidate, recipe);
            var issues = Validate(recipe);
            string revision = Revision(recipe);
            var plan = GetPlan(candidate.level);
            if (plan && plan.IsApproved)
            {
                if (plan.SourceRevision != revision || issues.Count > 0)
                {
                    Undo.RecordObject(plan, "Invalidate changed Auto Draw reviewed plan");
                    plan.EditorInvalidate(); EditorUtility.SetDirty(plan);
                    return "INVALIDATED: reviewed plan source changed; frozen plan preserved";
                }
                return "PROTECTED: reviewed plan unchanged";
            }
            if (plan && plan.SourceRevision == revision && plan.State != SparkAutoDrawPlanState.Invalidated &&
                ((issues.Count == 0 && plan.State == SparkAutoDrawPlanState.Draft) ||
                 (issues.Count > 0 && plan.State == SparkAutoDrawPlanState.NeedsEvidence)))
                return plan.State + ": up-to-date, no changes";
            // Also protect any pre-existing SparkNativeWiringPlan assets; those are never touched.
            if (!plan)
            {
                EnsureFolders();
                plan = ScriptableObject.CreateInstance<SparkAutoDrawPlan>();
                AssetDatabase.CreateAsset(plan, Plans + "/Level_" + candidate.level.ToString("000") + "_AutoDraw.asset");
            }
            var copy = new List<SparkAutoDrawStep>();
            foreach (var s in recipe.steps ?? new List<SparkAutoDrawStep>())
            {
                if (s == null) continue;
                copy.Add(new SparkAutoDrawStep { id=s.id, action=s.action, fromId=s.fromId,
                    toId=s.toId, targetId=s.targetId, evidence=s.evidence, dependsOn=s.dependsOn });
            }
            if (issues.Count == 0) copy = SortSteps(copy);
            Undo.RecordObject(plan, "Generate Auto Draw draft");
            plan.EditorAssign(recipe.levelNumber, recipe.layoutName, revision,
                AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(recipe)), copy,
                issues.Count == 0 ? SparkAutoDrawPlanState.Draft : SparkAutoDrawPlanState.NeedsEvidence);
            EditorUtility.SetDirty(plan);
            return issues.Count == 0 ? "DRAFT: review required" : "NEEDS EVIDENCE: " + string.Join("; ", issues.Take(3));
        }

        internal static string Review(int level)
        {
            if (level == 20) return "Level 20 production plans are protected; review them through their existing engineering workflow.";
            var recipe = GetRecipe(level);
            var plan = GetPlan(level);
            if (!recipe || !plan) return "Missing recipe or generated plan.";
            var problems = Validate(recipe);
            if (problems.Count != 0) return "Validation failed: " + string.Join("; ", problems.Take(5));
            if (plan.SourceRevision != Revision(recipe)) return "Source revision changed; regenerate and review first.";
            if (plan.State != SparkAutoDrawPlanState.Draft) return "Plan must be a validated draft.";
            if (!EditorUtility.DisplayDialog("Approve exact Auto Draw revision?",
                "Level " + level + ": approve this exact native-wire revision for autonomous use?\n\n" +
                "Only do this after verifying the authored circuit and safety requirements.\n\nRevision: " + plan.SourceRevision,
                "Explicitly Approve", "Cancel")) return "Review cancelled.";
            Undo.RecordObject(plan, "Explicitly approve Auto Draw plan");
            plan.EditorApprove(); EditorUtility.SetDirty(plan);
            AssetDatabase.SaveAssets();
            return "REVIEWED: exact revision approved by Editor user.";
        }

        internal static void ImportExistingPlansFromDashboard()
        {
            int count = 0;
            foreach (var c in Discover())
            {
                if (c.level == 20) continue;
                var recipe = EnsureRecipe(c);
                if (SparkAutoDrawExistingPlanImport.TryImport(c, recipe)) count++;
            }
            GenerateAll();
            Debug.Log("[Spark Auto Draw Factory] Imported " + count +
                " existing wiring plan source(s) as review-required drafts.");
        }

        internal static void GenerateAll()
        {
            int total = 0, valid = 0;
            foreach (var candidate in Discover())
            {
                if (candidate.level == 20) continue;
                string result = Generate(candidate);
                total++;
                if (result.StartsWith("DRAFT") || result.StartsWith("PROTECTED") || result.StartsWith("Draft") || result.StartsWith("Reviewed")) valid++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Spark Auto Draw Factory] Scanned " + total + " candidates; " + valid +
                " draft/reviewed; other levels need authored evidence. No automatic approvals.");
        }
        internal static void QueueSync()
        {
            if (!AutoSync || scheduled || EditorApplication.isPlayingOrWillChangePlaymode) return;
            scheduled = true;
            EditorApplication.delayCall += () =>
            {
                scheduled = false;
                if (!AutoSync || EditorApplication.isPlayingOrWillChangePlaymode) return;
                GenerateAll();
            };
        }
        internal static void ExportCsv()
        {
            string root = Directory.GetCurrentDirectory();
            string dir = Path.Combine(root, "Reports", "SuperAI_v22");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "AutoDrawFactory_Coverage.csv");
            var output = new StringBuilder("Level,Recipe,PlanState,Approved,ActionCount,Notes\n");
            foreach (var c in Discover())
            {
                var r = GetRecipe(c.level);
                var p = GetPlan(c.level);
                string notes = r ? string.Join(" | ", Validate(r)).Replace('"', '\'') : "No recipe";
                output.Append(c.level).Append(',').Append(r ? "Present" : "Missing").Append(',')
                    .Append(p ? p.State.ToString() : "Missing").Append(',')
                    .Append(p && p.IsApproved ? "Yes" : "No").Append(',')
                    .Append(p != null ? p.Steps.Count : 0).Append(',').Append('"').Append(notes).Append('"').Append('\n');
            }
            File.WriteAllText(path, output.ToString(), Encoding.UTF8);
            Debug.Log("[Spark Auto Draw Factory] Coverage report: " + path);
            EditorUtility.RevealInFinder(path);
        }
    }
}
#endif
