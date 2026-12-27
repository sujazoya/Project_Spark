#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    public sealed class SparkAutoDrawFactoryWindow : EditorWindow
    {
        private List<SparkAutoDrawFactoryBuilder.LevelCandidate> levels = new();
        private SparkAutoDrawSourceDiscovery discovery;
        private SparkAutoDrawFactoryBuilder.Assessment detail;
        private Vector2 listScroll, detailScroll;
        private int selected = -1;
        private string filter = "", reviewer = "", message = "";
        private string reviewedRevision;

        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Open Dashboard")]
        public static void Open()
        {
            var window = GetWindow<SparkAutoDrawFactoryWindow>("Auto Draw Factory");
            window.minSize = new Vector2(840, 490);
            window.Scan();
        }

        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Scan All Levels")]
        private static void ScanAll() => Open();

        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Reconcile Campaign and Export v23 Reports %#&f")]
        public static void ReconcileCampaign()
        {
            SparkAutoDrawFactoryBuilder.GenerateAll();
            SparkAutoDrawFactorySelfTest.Run();
        }

        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Validate and Export CSV %#&e")]
        private static void Export() => SparkAutoDrawFactoryBuilder.ExportCsv();

        private void OnEnable()
        {
            SparkAutoDrawFactorySync.Refreshed += Scan;
            EditorApplication.delayCall += Populate;
        }

        private void Populate()
        {
            if (this && levels.Count == 0 && !EditorApplication.isPlayingOrWillChangePlaymode) Scan();
        }
        private void OnDisable()
        {
            SparkAutoDrawFactorySync.Refreshed -= Scan;
            EditorApplication.delayCall -= Populate;
        }

        private void Scan()
        {
            try
            {
                levels = SparkAutoDrawFactoryBuilder.Discover();
                discovery = new SparkAutoDrawSourceDiscovery();
                Select(selected);
                Repaint();
            }
            catch (System.Exception error) { message = error.Message; Debug.LogException(error); }
        }

        private void Select(int number)
        {
            selected = number;
            reviewedRevision = null;
            var level = levels.FirstOrDefault(item => item.level == number);
            detail = level == null ? null : SparkAutoDrawFactoryBuilder.Assess(level, discovery);
        }

        private void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("Scan all levels", EditorStyles.toolbarButton)) Scan();
                if (GUILayout.Button("Reconcile all sources", EditorStyles.toolbarButton))
                {
                    SparkAutoDrawFactoryBuilder.GenerateAll();
                    Scan();
                }
                if (GUILayout.Button("Validate all / Export CSV", EditorStyles.toolbarButton)) SparkAutoDrawFactoryBuilder.ExportCsv();
                GUILayout.FlexibleSpace();
                bool sync = SparkAutoDrawFactoryBuilder.AutoSync;
                bool enabled = GUILayout.Toggle(sync, sync ? "Automatic Sync On" : "Automatic Sync Off", EditorStyles.toolbarButton);
                if (enabled != sync) SparkAutoDrawFactoryBuilder.AutoSync = enabled;
            }
            if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(275)))
                {
                    filter = EditorGUILayout.TextField("Find", filter);
                    using (var scroll = new EditorGUILayout.ScrollViewScope(listScroll))
                    {
                        listScroll = scroll.scrollPosition;
                        foreach (var level in levels)
                        {
                            var plan = SparkAutoDrawFactoryBuilder.GetPlan(level.level);
                            string status = level.level == 20 ? "Protected" :
                                plan && plan.Steps.Count > 0 ? DisplayState(plan) : "MissingSource";
                            string row = $"{level.level:D3}   {status}";
                            if ((row + " " + level.layout?.name).IndexOf(filter, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                            if (GUILayout.Toggle(level.level == selected, row, "Button") && level.level != selected) Select(level.level);
                        }
                    }
                }

                using (var scroll = new EditorGUILayout.ScrollViewScope(detailScroll))
                {
                    detailScroll = scroll.scrollPosition;
                    if (detail == null) EditorGUILayout.LabelField("Select a registered campaign level.");
                    else DrawLevel(detail);
                }
            }
        }

        private void QueueReplay(int level)
        {
            const string request = "Logs/SparkWorkbench/run.request";
            Directory.CreateDirectory(Path.GetDirectoryName(request));
            try
            {
                using var stream = new FileStream(request, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                using var writer = new StreamWriter(stream);
                writer.Write(SparkAutoDrawCampaignVerification.V32Prefix + level);
                message = $"Queued isolated Level {level} replay. Review the result in Reports/SuperAI_v32/Evidence.";
            }
            catch (IOException error)
            {
                message = "Replay could not be queued. Check for an existing request. " + error.Message;
            }
        }

        private static string DisplayState(SparkAutoDrawPlan plan) =>
            plan.State == SparkAutoDrawPlanState.Draft ? "NeedsReview" : plan.State.ToString();

        private void DrawLevel(SparkAutoDrawFactoryBuilder.Assessment result)
        {
            var level = result.candidate;
            var plan = SparkAutoDrawFactoryBuilder.GetPlan(level.level);
            EditorGUILayout.LabelField($"Level {level.level}  •  {level.layout?.name}", EditorStyles.boldLabel);
            EditorGUILayout.ObjectField("Authored layout", level.prefab, typeof(GameObject), false);
            EditorGUILayout.ObjectField("Authored definition", level.definition, typeof(ScriptableObject), false);
            EditorGUILayout.ObjectField("Generated plan", plan, typeof(SparkAutoDrawPlan), false);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Scan / validate selected")) Scan();
                using (new EditorGUI.DisabledScope(level.level == 20))
                    if (GUILayout.Button("Generate selected draft"))
                    {
                        message = SparkAutoDrawFactoryBuilder.Generate(level);
                        Scan();
                    }
                using (new EditorGUI.DisabledScope(!plan))
                    if (GUILayout.Button("Open generated plan")) Selection.activeObject = plan;
                using (new EditorGUI.DisabledScope(!level.prefab))
                    if (GUILayout.Button("Open layout")) AssetDatabase.OpenAsset(level.prefab);
            }

            EditorGUILayout.LabelField("Current source revision", result.revision ?? "");
            EditorGUILayout.LabelField("Saved plan revision", plan ? plan.SourceRevision : "");
            EditorGUILayout.LabelField("Reviewed revision", plan ? plan.ReviewedRevision : "");
            EditorGUILayout.LabelField("Factory Play Mode", SparkAutoDrawFactoryReports.KelvinPassed(result) ? "PlayModePassed" : "No exact replay evidence");
            if (!string.IsNullOrEmpty(result.note)) EditorGUILayout.LabelField(result.note, EditorStyles.wordWrappedLabel);
            foreach (string issue in result.issues.Take(25))
                EditorGUILayout.HelpBox(issue, MessageType.Warning);
            if (result.issues.Count > 25) EditorGUILayout.LabelField("See the incomplete requirements CSV for all findings.");

            foreach (var source in result.sources)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField($"{source.format}   {source.steps.Count} actions", EditorStyles.boldLabel);
                    if (File.Exists(source.path) && GUILayout.Button("Open source evidence", GUILayout.Width(155)))
                    {
                        var asset = AssetDatabase.LoadMainAssetAtPath(source.path);
                        if (asset) AssetDatabase.OpenAsset(asset);
                        else EditorUtility.OpenWithDefaultApp(Path.GetFullPath(source.path));
                    }
                }
                EditorGUILayout.LabelField(source.path, EditorStyles.wordWrappedLabel);
                if (!string.IsNullOrEmpty(source.blocker))
                    EditorGUILayout.LabelField(source.blocker, EditorStyles.wordWrappedLabel);
            }

            bool canReplay = SparkAutoDrawCampaignVerification.CanVerifyWiring(result, plan);
            using (new EditorGUI.DisabledScope(!canReplay || EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button("Queue isolated native replay"))
                    QueueReplay(level.level);

            reviewer = EditorGUILayout.TextField("Reviewer", reviewer);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(level.level == 20 || result.state != SparkAutoDrawPlanState.Draft))
                    if (GUILayout.Button("Review exact draft")) reviewedRevision = result.revision;
                using (new EditorGUI.DisabledScope(level.level == 20 || !plan || plan.HasRecordedReview ||
                    reviewedRevision == null || reviewedRevision != result.revision || result.sources.Any(source => source.nativeApproved)))
                    if (GUILayout.Button("Approve reviewed revision"))
                    {
                        var current = SparkAutoDrawFactoryBuilder.Assess(level, new SparkAutoDrawSourceDiscovery());
                        message = current.revision != reviewedRevision ? "The source changed. Review the current draft." :
                            SparkAutoDrawFactoryBuilder.Approve(current, reviewer);
                        Scan();
                    }
                using (new EditorGUI.DisabledScope(level.level == 20 || !plan || !plan.HasRecordedReview))
                    if (GUILayout.Button("Revoke review")) { message = SparkAutoDrawFactoryBuilder.Revoke(level.level); Scan(); }
            }
            if (reviewedRevision != null)
                foreach (var step in result.steps)
                    EditorGUILayout.LabelField($"{step.id}   {step.action}   " +
                        (step.targetId ?? $"{step.fromId} → {step.toId}") + "\n" + step.evidence, EditorStyles.wordWrappedLabel);
        }
    }
}
#endif
