#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using ProjectSpark.SparkV5.Pro;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    /// <summary>
    /// Read-only discovery of the project's existing, authored native wiring plans.
    /// Copies verified terminal pairs into an UNAPPROVED factory recipe, never into
    /// the original plan, and never modifies Level 20. Source paths/hashes are evidence.
    /// </summary>
    internal static class SparkAutoDrawExistingPlanImport
    {
        internal static bool TryImport(SparkAutoDrawFactoryBuilder.LevelCandidate candidate,
            SparkAutoDrawRecipe recipe)
        {
            if (candidate == null || recipe == null || candidate.level == 20) return false;
            if (recipe.steps != null && recipe.steps.Count > 0 &&
                !(recipe.authoringEvidence ?? string.Empty).StartsWith("LEGACY_NATIVE_PLAN|", StringComparison.Ordinal))
                return false; // never overwrite hand-authored or CSV-imported actions

            SparkNativeWiringPlan match = null;
            string sourcePath = null;
            string[] ids = AssetDatabase.FindAssets("t:SparkNativeWiringPlan");
            for (int i = 0; i < ids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(ids[i]);
                var plan = AssetDatabase.LoadAssetAtPath<SparkNativeWiringPlan>(path);
                if (!plan || plan.LevelNumber != candidate.level || plan.Wires == null || plan.Wires.Count == 0)
                    continue;
                if (!string.IsNullOrWhiteSpace(plan.LayoutName) && candidate.prefab &&
                    !string.Equals(plan.LayoutName, candidate.prefab.name, StringComparison.Ordinal))
                    continue;
                if (match != null)
                {
                    Debug.LogWarning("[Auto Draw Factory] Level " + candidate.level +
                        " has multiple source wiring plans; manual source selection required.");
                    return false;
                }
                match = plan;
                sourcePath = path;
            }
            if (!match || string.IsNullOrEmpty(sourcePath)) return false;
            string evidence = "LEGACY_NATIVE_PLAN|" + sourcePath + "|" +
                              AssetDatabase.GetAssetDependencyHash(sourcePath);
            if (string.Equals(recipe.authoringEvidence, evidence, StringComparison.Ordinal) &&
                recipe.steps != null && recipe.steps.Count > 0) return false;

            var result = new List<SparkAutoDrawStep>();
            for (int i = 0; i < match.Wires.Count; i++)
            {
                var wire = match.Wires[i];
                if (wire == null || string.IsNullOrWhiteSpace(wire.fromId) ||
                    string.IsNullOrWhiteSpace(wire.toId))
                {
                    Debug.LogWarning("[Auto Draw Factory] Invalid source wire in " + sourcePath);
                    return false;
                }
                result.Add(new SparkAutoDrawStep
                {
                    id = "wire_" + (i + 1).ToString("000"),
                    action = SparkAutoDrawActionKind.NativeWire,
                    fromId = wire.fromId,
                    toId = wire.toId,
                    evidence = sourcePath + "#Wires[" + i + "]",
                    dependsOn = i == 0 ? "" : "wire_" + i.ToString("000")
                });
            }
            if (result.Count == 0) return false;
            Undo.RecordObject(recipe, "Import existing authored native wiring plan as draft");
            recipe.steps = result;
            recipe.authoringEvidence = evidence;
            if (!recipe.layoutPrefab) recipe.layoutPrefab = candidate.prefab;
            if (string.IsNullOrEmpty(recipe.layoutName) && candidate.prefab)
                recipe.layoutName = candidate.prefab.name;
            EditorUtility.SetDirty(recipe);
            return true;
        }

        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Import Existing Native Wiring Plans")]
        private static void ImportAll()
        {
            int imported = 0;
            foreach (var candidate in SparkAutoDrawFactoryBuilder.Discover())
            {
                if (candidate.level == 20) continue;
                var recipe = SparkAutoDrawFactoryBuilder.EnsureRecipe(candidate);
                if (TryImport(candidate, recipe)) imported++;
            }
            SparkAutoDrawFactoryBuilder.GenerateAll();
            Debug.Log("[Auto Draw Factory] Existing authored native wiring plans imported: " +
                      imported + ". All new Factory plans remain unapproved drafts.");
        }
    }
}
#endif
