#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    public sealed class SparkAutoDrawFactoryWindow : EditorWindow
    {
        private List<SparkAutoDrawFactoryBuilder.LevelCandidate> candidates = new List<SparkAutoDrawFactoryBuilder.LevelCandidate>();
        private Vector2 listScroll, detailScroll;
        private string filter = "";
        private int selected = -1;
        private bool missingOnly;
        private string message = "Click Scan to discover authored level assets.";
        private GUIStyle heading;

        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Open Dashboard")]
        public static void Open() { var w = GetWindow<SparkAutoDrawFactoryWindow>("Auto Draw Factory"); w.minSize = new Vector2(830, 480); w.Scan(); w.Show(); }
        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Scan All Levels")]
        private static void ScanMenu() { Open(); }
        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Generate or Refresh Drafts (All)")]
        private static void GenerateMenu() { SparkAutoDrawFactoryBuilder.GenerateAll(); Open(); }
        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Generate or Refresh Current Selection")]
        private static void SelectedMenu()
        {
            var active = Selection.activeObject;
            if (!active) { Debug.LogWarning("Select a level asset or layout prefab first."); return; }
            string path = AssetDatabase.GetAssetPath(active);
            var match = SparkAutoDrawFactoryBuilder.Discover().FirstOrDefault(c =>
                (!string.IsNullOrEmpty(c.sourcePath) && c.sourcePath == path) || c.prefab == active);
            if (match == null) { Debug.LogWarning("Selected object does not resolve to an indexed Level_* asset. Use Dashboard to choose an explicit level."); return; }
            Debug.Log("[Auto Draw Factory] " + SparkAutoDrawFactoryBuilder.Generate(match));
            AssetDatabase.SaveAssets();
        }
        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Validate Drafts")]
        private static void ValidateMenu()
        {
            int clean = 0, blocked = 0;
            foreach (var c in SparkAutoDrawFactoryBuilder.Discover())
            {
                var r = SparkAutoDrawFactoryBuilder.GetRecipe(c.level);
                if (r && SparkAutoDrawFactoryBuilder.Validate(r).Count == 0) clean++; else blocked++;
            }
            Debug.Log($"[Auto Draw Factory] Valid authored recipes: {clean}; missing/blocked: {blocked}. Validation is not gameplay verification.");
        }
        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Export Level Coverage CSV")]
        private static void ExportMenu() => SparkAutoDrawFactoryBuilder.ExportCsv();
        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Auto Sync on Level Changes")]
        private static void ToggleMenu() { SparkAutoDrawFactoryBuilder.AutoSync = !SparkAutoDrawFactoryBuilder.AutoSync; }
        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Auto Sync on Level Changes", true)]
        private static bool ToggleMenuValidate()
        {
            Menu.SetChecked("Project Spark/SUPER AI/Auto Draw Factory/Auto Sync on Level Changes", SparkAutoDrawFactoryBuilder.AutoSync);
            return true;
        }
        private void OnEnable() { Scan(); EditorApplication.projectChanged += OnProjectChanged; }
        private void OnDisable() { EditorApplication.projectChanged -= OnProjectChanged; }
        private void OnProjectChanged() { Repaint(); }
        private void Scan()
        {
            candidates = SparkAutoDrawFactoryBuilder.Discover();
            if (selected > 0 && !candidates.Any(c => c.level == selected)) selected = -1;
            message = "Discovered " + candidates.Count + " possible level records. Missing recipes are NOT inferred from terminals.";
            Repaint();
        }
        private void OnGUI()
        {
            if (heading == null) heading = new GUIStyle(EditorStyles.boldLabel) { fontSize = 15 };
            EditorGUILayout.LabelField("SPARK SUPER AI  /  AUTO DRAW FACTORY", heading);
            EditorGUILayout.HelpBox("Generates REVIEW-REQUIRED plans from authored records. Never guesses circuits or automatically approves. Existing SparkNativeWiringPlan assets and Level 20 are protected.", MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("SCAN", GUILayout.Width(90))) Scan();
                if (GUILayout.Button("GENERATE ALL DRAFTS", GUILayout.Width(175))) { SparkAutoDrawFactoryBuilder.GenerateAll(); Scan(); }
                if (GUILayout.Button("IMPORT NATIVE PLANS", GUILayout.Width(160)))
                { SparkAutoDrawFactoryBuilder.ImportExistingPlansFromDashboard(); Scan(); }
                if (GUILayout.Button("EXPORT COVERAGE", GUILayout.Width(150))) SparkAutoDrawFactoryBuilder.ExportCsv();
                bool sync = SparkAutoDrawFactoryBuilder.AutoSync;
                bool next = GUILayout.Toggle(sync, "Automatic Sync", GUILayout.Width(150));
                if (sync != next) SparkAutoDrawFactoryBuilder.AutoSync = next;
            }
            EditorGUILayout.LabelField(message, EditorStyles.wordWrappedMiniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(Mathf.Max(300, position.width * .43f))))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        filter = EditorGUILayout.TextField("Search", filter);
                        missingOnly = GUILayout.Toggle(missingOnly, "Needs work", GUILayout.Width(100));
                    }
                    listScroll = EditorGUILayout.BeginScrollView(listScroll);
                    foreach (var c in candidates)
                    {
                        var plan = SparkAutoDrawFactoryBuilder.GetPlan(c.level);
                        string status = plan ? (plan.IsApproved ? "APPROVED" : plan.State.ToString()) : "NOT GENERATED";
                        if (!string.IsNullOrEmpty(filter) && !c.level.ToString().Contains(filter) && !status.ToLowerInvariant().Contains(filter.ToLowerInvariant())) continue;
                        if (missingOnly && plan && plan.IsApproved) continue;
                        bool isSelected = selected == c.level;
                        if (GUILayout.Toggle(isSelected, $"Level {c.level:000}    |    {status}", "Button")) selected = c.level;
                    }
                    EditorGUILayout.EndScrollView();
                }
                using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true)))
                {
                    detailScroll = EditorGUILayout.BeginScrollView(detailScroll);
                    DrawSelected();
                    EditorGUILayout.EndScrollView();
                }
            }
        }
        private void DrawSelected()
        {
            var c = candidates.FirstOrDefault(x => x.level == selected);
            if (c == null) { EditorGUILayout.HelpBox("Select a level to view its authored recipe and generated draft.", MessageType.None); return; }
            var recipe = SparkAutoDrawFactoryBuilder.GetRecipe(c.level);
            var plan = SparkAutoDrawFactoryBuilder.GetPlan(c.level);
            EditorGUILayout.LabelField($"LEVEL {c.level:000}", heading);
            EditorGUILayout.LabelField("Discovered source", c.sourcePath ?? "Unknown");
            EditorGUILayout.ObjectField("Layout prefab", c.prefab, typeof(GameObject), false);
            EditorGUILayout.ObjectField("Recipe", recipe, typeof(SparkAutoDrawRecipe), false);
            EditorGUILayout.ObjectField("Generated plan", plan, typeof(SparkAutoDrawPlan), false);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Create / Open Recipe"))
                {
                    recipe = SparkAutoDrawFactoryBuilder.EnsureRecipe(c);
                    Selection.activeObject = recipe; EditorGUIUtility.PingObject(recipe);
                }
                if (GUILayout.Button("Generate Draft"))
                {
                    message = SparkAutoDrawFactoryBuilder.Generate(c);
                    AssetDatabase.SaveAssets();
                }
            }
            if (c.level == 20) EditorGUILayout.HelpBox("Level 20 protection: Factory will not change the original Level 20 plan or assets. Any Factory record for this level is not production-authoritative.", MessageType.Warning);
            if (!recipe) return;
            var errors = SparkAutoDrawFactoryBuilder.Validate(recipe);
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Validation", EditorStyles.boldLabel);
            if (errors.Count == 0) EditorGUILayout.HelpBox("Authored recipe is structurally valid. Play Mode and physical tool behavior are NOT certified.", MessageType.Info);
            else foreach (var error in errors.Take(20)) EditorGUILayout.HelpBox(error, MessageType.Warning);
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Authored actions", EditorStyles.boldLabel);
            if (recipe.steps != null) foreach (var step in recipe.steps)
            {
                if (step == null) continue;
                EditorGUILayout.LabelField(step.id + "  |  " + step.action + "  |  " + step.fromId + " → " + step.toId, EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField("Evidence: " + step.evidence, EditorStyles.miniLabel);
            }
            EditorGUILayout.Space(6);
            using (new EditorGUI.DisabledScope(!plan || plan.State != SparkAutoDrawPlanState.Draft || errors.Count != 0 || c.level == 20))
            {
                if (GUILayout.Button("EXPLICIT REVIEW / APPROVE EXACT DRAFT", GUILayout.Height(32)))
                {
                    message = SparkAutoDrawFactoryBuilder.Review(c.level);
                    Repaint();
                }
            }
            if (plan != null) EditorGUILayout.SelectableLabel("Revision: " + plan.SourceRevision, EditorStyles.wordWrappedMiniLabel, GUILayout.MinHeight(32));
        }
    }
}
#endif
