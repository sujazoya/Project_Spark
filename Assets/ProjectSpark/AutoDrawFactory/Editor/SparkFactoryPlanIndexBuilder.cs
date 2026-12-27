using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory
{
    // Editor-time only. Index metadata contains NO approval flag, so runtime always
    // reads actual plan assets and performs the original authorization checks.
    [InitializeOnLoad]
    public sealed class SparkFactoryPlanIndexBuilder : IPreprocessBuildWithReport
    {
        private const string Output = "Assets/ProjectSpark/AutoDrawFactory/Resources/SparkFactoryPlanIndex.json";
        static SparkFactoryPlanIndexBuilder()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.ExitingEditMode) return;
                try { Generate(); }
                catch (Exception ex) { Debug.LogError("[SparkFactoryIndex] " + ex); EditorApplication.isPlaying = false; }
            };
        }
        public int callbackOrder => -1000;
        public void OnPreprocessBuild(BuildReport report)
        {
            try { Generate(); }
            catch (Exception ex) { throw new BuildFailedException("Spark plan catalog: " + ex.Message); }
        }
        [MenuItem("Project Spark/SUPER AI/Rebuild Factory Plan Index")]
        public static void Generate()
        {
            var entries = new List<SparkFactoryPlanIndex.Entry>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string guid in AssetDatabase.FindAssets("t:SparkAutoDrawPlan"))
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                const string marker = "/Resources/SparkAutoDrawFactory/";
                int start = assetPath.LastIndexOf(marker, StringComparison.Ordinal);
                if (start < 0) continue;
                string relative = assetPath.Substring(start + "/Resources/".Length);
                string resource = relative.Substring(0, relative.Length - Path.GetExtension(relative).Length);
                var plans = AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<SparkAutoDrawPlan>().ToArray();
                if (plans.Length != 1 || !AssetDatabase.IsMainAsset(plans[0]) || !seen.Add(resource))
                    throw new InvalidOperationException("Ambiguous resource or sub-asset: " + assetPath);
                var plan = plans[0];
                if (plan.LevelNumber <= 0 || string.IsNullOrEmpty(plan.LayoutName))
                {
                    Debug.LogWarning("[SparkFactoryIndex] Ignored plan with no valid level/layout: " + assetPath);
                    continue;
                }
                entries.Add(new SparkFactoryPlanIndex.Entry { level = plan.LevelNumber, layout = plan.LayoutName, path = resource });
            }
            var document = new SparkFactoryPlanIndex.Document
            {
                schema = SparkFactoryPlanIndex.Schema,
                entries = entries.OrderBy(e => e.path, StringComparer.Ordinal).ToArray()
            };
            string json = JsonUtility.ToJson(document, true);
            if (!File.Exists(Output) || File.ReadAllText(Output) != json)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Output));
                File.WriteAllText(Output, json);
                AssetDatabase.ImportAsset(Output, ImportAssetOptions.ForceSynchronousImport);
            }
            Debug.Log("[SparkFactoryIndex] Indexed " + entries.Count + " Factory assets. No reviews modified.");
        }
    }
}
