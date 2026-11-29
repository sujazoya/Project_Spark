#if UNITY_EDITOR
using UnityEditor;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    internal static class SparkAutoDrawImportMenus
    {
        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Import Existing Native Wiring Plans")]
        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Import v21 Construction Drafts")]
        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Import Authored Engineering Data")]
        private static void Reconcile() => SparkAutoDrawFactoryBuilder.GenerateAll();
    }
}
#endif
