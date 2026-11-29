#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    internal static class SparkAutoDrawFactorySelfTest
    {
        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Run Editor Safety Self-Test")]
        private static void Run()
        {
            bool ok = true;
            SparkAutoDrawRecipe recipe = ScriptableObject.CreateInstance<SparkAutoDrawRecipe>();
            try
            {
                recipe.levelNumber = 131;
                recipe.layoutName = "UnregisteredTestLayout";
                recipe.authoringEvidence = "No authored circuit evidence";
                recipe.steps.Add(new SparkAutoDrawStep { id="wire-1", action=SparkAutoDrawActionKind.NativeWire,
                    fromId="X", toId="X", evidence="not_a_valid_connection" });
                var errors = SparkAutoDrawFactoryBuilder.Validate(recipe);
                bool rejectsSelfWire = errors.Exists(e => e.Contains("invalid terminal pair"));
                bool rejectsMissingPrefab = errors.Exists(e => e.Contains("prefab"));
                string hash1 = SparkAutoDrawFactoryBuilder.Revision(recipe);
                recipe.steps[0].toId = "Y";
                string hash2 = SparkAutoDrawFactoryBuilder.Revision(recipe);
                bool hashChanges = hash1 != hash2;
                ok = rejectsSelfWire && rejectsMissingPrefab && hashChanges;
                Debug.Log("[Auto Draw Factory] Editor safety self-test: " + (ok ? "PASS" : "FAIL") +
                          " | rejects self-wires=" + rejectsSelfWire +
                          " | rejects unbound prefab=" + rejectsMissingPrefab +
                          " | detects revision drift=" + hashChanges);
            }
            finally { Object.DestroyImmediate(recipe); }
            if (!ok) Debug.LogError("Auto Draw Factory self-test failed. Do not approve production plans.");
        }
    }
}
#endif
