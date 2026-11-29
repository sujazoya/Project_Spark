#if UNITY_EDITOR
using UnityEditor;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    // Optional Editor-only synchronization. No runtime Update(), no Player build dependency.
    internal sealed class SparkAutoDrawFactorySync : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets,
            string[] movedAssets, string[] movedFromAssetPaths)
        {
            if (!SparkAutoDrawFactoryBuilder.AutoSync || EditorApplication.isPlayingOrWillChangePlaymode) return;
            // Generated output does not cause a self-rebuild loop. Only authoring assets / layout data / new campaign entries.
            if (Relevant(importedAssets) || Relevant(deletedAssets) || Relevant(movedAssets) || Relevant(movedFromAssetPaths))
                SparkAutoDrawFactoryBuilder.QueueSync();
        }
        private static bool Relevant(string[] paths)
        {
            if (paths == null) return false;
            foreach (string p in paths)
            {
                if (p.StartsWith(SparkAutoDrawFactoryBuilder.Plans + "/")) continue;
                if (p.StartsWith(SparkAutoDrawFactoryBuilder.Recipes + "/") ||
                    p.Contains("Level_") && (p.EndsWith(".prefab") || p.EndsWith(".asset") || p.EndsWith(".json") || p.EndsWith(".csv")))
                    return true;
            }
            return false;
        }
    }
}
#endif
