using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectSpark.FinalCharacter.EditorTools
{
    // Editor-only; never changes FBX importer settings or runtime scripts.
    internal static class SparkMaterialRecovery
    {
        const string SourceFolder = "Assets/ProjectSpark/FinalCharacter/Source";
        const string Menu = "Tools/Project Spark/Character Materials/";

        [MenuItem(Menu + "1. Audit selected character")]
        static void Audit() => Run(false);

        [MenuItem(Menu + "2. Restore missing materials")]
        static void Repair() => Run(true);

        static Mesh MeshOf(Renderer renderer)
        {
            if (renderer is SkinnedMeshRenderer skin) return skin.sharedMesh;
            if (renderer is MeshRenderer)
            {
                var filter = renderer.GetComponent<MeshFilter>();
                return filter != null ? filter.sharedMesh : null;
            }
            return null;
        }

        static bool Valid(Material material)
        {
            return material != null && material.shader != null
                && material.shader.name != "Hidden/InternalErrorShader";
        }

        static bool SameSlots(Material[] a, Material[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        static string HierarchyPath(Transform t)
        {
            var names = new List<string>();
            for (; t != null; t = t.parent) names.Add(t.name);
            names.Reverse();
            return string.Join("/", names);
        }

        static void Run(bool apply)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Spark materials", "Exit Play Mode first.", "OK");
                return;
            }

            var root = Selection.activeGameObject;
            if (root == null || EditorUtility.IsPersistent(root) || !root.scene.IsValid())
            {
                EditorUtility.DisplayDialog("Spark materials",
                    "Select Spark_Final_Visual or SparkV5Pro in the scene Hierarchy, or open its prefab in Prefab Mode and select its root.", "OK");
                return;
            }

            var paths = AssetDatabase.FindAssets("Spark t:Model", new[] { SourceFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => string.Equals(System.IO.Path.GetFileName(p), "Spark.fbx", StringComparison.OrdinalIgnoreCase))
                .Distinct().ToArray();
            if (paths.Length != 1)
            {
                Debug.LogError("[Spark Materials] Expected exactly one Spark.fbx under " + SourceFolder + "; found " + paths.Length + ". No changes made.");
                return;
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(paths[0]);
            if (model == null)
            {
                Debug.LogError("[Spark Materials] Source FBX could not be loaded. No changes made.");
                return;
            }

            var sources = new Dictionary<Mesh, List<Material[]>>();
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var mesh = MeshOf(renderer);
                if (mesh == null) continue;
                if (!sources.TryGetValue(mesh, out var lists))
                    sources.Add(mesh, lists = new List<Material[]>());
                lists.Add(renderer.sharedMaterials);
            }

            var edits = new List<KeyValuePair<Renderer, Material[]>>();
            int scanned = 0, missing = 0, restored = 0, unresolved = 0, shaderWarnings = 0;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)) continue;
                var mesh = MeshOf(renderer);
                var current = renderer.sharedMaterials;
                scanned++;
                int holes = current.Count(m => m == null);
                if (current.Length == 0 && mesh != null) holes = mesh.subMeshCount;
                missing += holes;
                foreach (var material in current)
                {
                    if (material != null && (!Valid(material) || !material.shader.isSupported))
                    {
                        shaderWarnings++;
                        Debug.LogWarning("[Spark Materials] Existing material may have a shader issue; left unchanged: "
                            + HierarchyPath(renderer.transform) + " / " + material.name, renderer);
                    }
                }
                if (holes == 0) continue;
                string path = HierarchyPath(renderer.transform);
                if (mesh == null || !sources.TryGetValue(mesh, out var candidates))
                {
                    unresolved += holes;
                    Debug.LogWarning("[Spark Materials] No identical FBX mesh reference: " + path + ". Skipped.", renderer);
                    continue;
                }
                var reference = candidates[0];
                if (reference.Length == 0 || reference.Length != mesh.subMeshCount
                    || reference.Any(m => !Valid(m))
                    || candidates.Any(c => !SameSlots(reference, c))
                    || (current.Length != 0 && current.Length != reference.Length))
                {
                    unresolved += holes;
                    Debug.LogWarning("[Spark Materials] Source slot layout is incomplete or ambiguous: " + path + ". Skipped.", renderer);
                    continue;
                }
                var replacement = current.Length == 0 ? new Material[reference.Length] : (Material[])current.Clone();
                // A non-null slot that differs can signal a different material layout.
                // Do not infer missing slots on a deliberately customized renderer.
                if (replacement.Where((m, i) => m != null && m != reference[i]).Any())
                {
                    unresolved += holes;
                    Debug.LogWarning("[Spark Materials] Existing assignments differ from FBX: " + path + ". Skipped to preserve custom materials.", renderer);
                    continue;
                }
                for (int i = 0; i < replacement.Length; i++)
                    if (replacement[i] == null) replacement[i] = reference[i];

                edits.Add(new KeyValuePair<Renderer, Material[]>(renderer, replacement));
                restored += holes;
                Debug.Log("[Spark Materials] Safe recovery candidate: " + path + " (" + holes + " slots)", renderer);
            }

            string report = "Scanned renderers: " + scanned + "\nMissing slots: " + missing +
                "\nRecoverable slots: " + restored + "\nUnresolved slots: " + unresolved +
                "\nExisting shader warnings: " + shaderWarnings;
            Debug.Log("[Spark Materials] " + (apply ? "Repair preview" : "Audit") + "\n" + report, root);
            if (!apply || edits.Count == 0)
            {
                EditorUtility.DisplayDialog("Spark materials", report + "\n\nNo assets changed.", "OK");
                return;
            }

            if (!EditorUtility.DisplayDialog("Restore Spark materials", report +
                "\n\nRestore recoverable slots only? Changes can be undone. Save the scene or prefab after inspecting.", "Restore", "Cancel"))
                return;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Restore Spark FBX materials");
            foreach (var edit in edits)
            {
                Undo.RecordObject(edit.Key, "Restore Spark FBX materials");
                edit.Key.sharedMaterials = edit.Value;
                if (PrefabUtility.IsPartOfPrefabInstance(edit.Key))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(edit.Key);
                EditorUtility.SetDirty(edit.Key);
                EditorSceneManager.MarkSceneDirty(edit.Key.gameObject.scene);
            }
            Undo.CollapseUndoOperations(group);
            Debug.Log("[Spark Materials] Restored " + restored + " slots on " + edits.Count +
                " renderers. Unresolved slots: " + unresolved + ". Inspect and save your scene or prefab.", root);
            EditorUtility.DisplayDialog("Spark materials", "Restored " + restored +
                " material slots.\nUnresolved: " + unresolved +
                "\nInspect Spark and save the scene or prefab. Ctrl+Z can undo.", "OK");
        }
    }
}
