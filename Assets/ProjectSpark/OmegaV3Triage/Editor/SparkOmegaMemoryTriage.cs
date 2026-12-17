using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ProjectSpark.OmegaTriage.Editor
{
    // Editor only: does not alter gameplay, assets, or scenes.
    internal static class SparkOmegaMemoryTriage
    {
        private const string Menu = "Tools/Project Spark/Omega V3 Triage/";
        private static string NewFolder(string label)
        {
            string path = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
                "Reports", "SparkOmegaV3Triage", DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) + "_" + label);
            Directory.CreateDirectory(path);
            return path;
        }
        private static string Csv(params object[] cells)
        {
            var result = new string[cells.Length];
            for (int i = 0; i < cells.Length; i++)
                result[i] = "\"" + (Convert.ToString(cells[i], CultureInfo.InvariantCulture) ?? "").Replace("\"", "\"\"") + "\"";
            return string.Join(",", result);
        }
        private static string Hierarchy(Transform t)
        {
            var path = new List<string>();
            for (; t != null; t = t.parent) path.Add(t.name + "[" + t.GetSiblingIndex() + "]");
            path.Reverse(); return string.Join("/", path);
        }
        private sealed class Entry
        {
            internal string Category, Type, Name, Path, Guid, Flags;
            internal long Bytes;
            internal int Id;
            internal bool Persistent;
        }
        private static string Category(Object obj)
        {
            if (obj is RenderTexture) return "RenderTexture";
            if (obj is Texture2D) return "Texture2D";
            if (obj is Texture) return "OtherTexture";
            if (obj is Mesh) return "Mesh";
            if (obj is Material) return "Material";
            if (obj is Shader) return "Shader";
            if (obj is AudioClip) return "AudioClip";
            if (obj is AnimationClip) return "AnimationClip";
            if (obj is Font || obj.GetType().FullName == "TMPro.TMP_FontAsset") return "Font";
            if (obj is Sprite) return "Sprite";
            if (obj is GameObject) return "GameObject";
            if (obj is MonoBehaviour) return "MonoBehaviour";
            if (obj is Component) return "OtherComponent";
            return "Other";
        }
        [MenuItem(Menu + "01 Capture hub (Play Mode)")]
        private static void Hub() { Capture("hub"); }
        [MenuItem(Menu + "02 Capture laboratory (Play Mode)")]
        private static void Lab() { Capture("lab"); }
        [MenuItem(Menu + "03 Capture after panel cycles (Play Mode)")]
        private static void Panels() { Capture("panels"); }
        [MenuItem(Menu + "04 Locate missing scripts in loaded scenes")]
        private static void LocateMissing()
        {
            string dir = NewFolder("missing");
            int missing = Missing(dir);
            Debug.Log("[OmegaV3Triage] Missing components: " + missing + " (loaded scenes). Report: " + dir);
        }
        private static int Missing(string dir)
        {
            int count = 0;
            using (var writer = new StreamWriter(Path.Combine(dir, "Missing_Loaded_Scenes.csv")))
            {
                writer.WriteLine("scene,hierarchy,instance_id,missing_count,nearest_prefab");
                foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
                {
                    if (!go || EditorUtility.IsPersistent(go) || !go.scene.IsValid() || !go.scene.isLoaded || EditorSceneManagerIsPreview(go.scene)) continue;
                    int n = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                    if (n == 0) continue;
                    count += n;
                    writer.WriteLine(Csv(go.scene.path.Length > 0 ? go.scene.path : go.scene.name,
                        Hierarchy(go.transform), go.GetInstanceID(), n, PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go)));
                }
            }
            return count;
        }
        private static bool EditorSceneManagerIsPreview(Scene scene)
        {
            return UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(scene);
        }
        private static void Capture(string label)
        {
            if (!EditorApplication.isPlaying || EditorApplication.isPaused)
            {
                Debug.LogWarning("[OmegaV3Triage] Capture requires unpaused Play Mode."); return;
            }
            // Take totals before allocations from report generation. This is Editor-wide, not Android PSS.
            long allocated = Profiler.GetTotalAllocatedMemoryLong();
            long reserved = Profiler.GetTotalReservedMemoryLong();
            long mono = Profiler.GetMonoUsedSizeLong();
            string scene = SceneManager.GetActiveScene().name;
            var objects = Resources.FindObjectsOfTypeAll<Object>();
            string dir = NewFolder(label);
            var entries = new List<Entry>(objects.Length);
            var errors = new List<string>();
            var deps = new HashSet<string>(StringComparer.Ordinal);
            int rects = 0, canvases = 0, activeCanvases = 0, graphics = 0, buttons = 0;
            foreach (var obj in objects)
            {
                if (!obj) continue;
                try
                {
                    if (obj is Component c && !EditorUtility.IsPersistent(c) && c.gameObject.scene.IsValid() && c.gameObject.scene.isLoaded && !EditorSceneManagerIsPreview(c.gameObject.scene))
                    {
                        if (c is RectTransform) rects++;
                        if (c is Canvas canvas) { canvases++; if (canvas.isActiveAndEnabled) activeCanvases++; }
                        // Avoid dependency on optional UI assemblies in this diagnostic.
                        for (Type t = c.GetType(); t != null; t = t.BaseType)
                        {
                            if (t.FullName == "UnityEngine.UI.Graphic") { graphics++; break; }
                            if (t.FullName == "UnityEngine.UI.Button") { buttons++; break; }
                        }
                    }
                    string cat = Category(obj);
                    // Avoid enumerating huge amounts of unrelated editor object types in detail.
                    if (cat == "Other") continue;
                    string path = AssetDatabase.GetAssetPath(obj) ?? "";
                    entries.Add(new Entry { Category = cat, Type = obj.GetType().FullName, Name = obj.name,
                        Path = path, Guid = path.Length == 0 ? "" : AssetDatabase.AssetPathToGUID(path),
                        Bytes = Profiler.GetRuntimeMemorySizeLong(obj), Id = obj.GetInstanceID(),
                        Persistent = EditorUtility.IsPersistent(obj), Flags = obj.hideFlags.ToString() });
                }
                catch (Exception ex) { errors.Add(ex.GetType().Name + ": " + ex.Message); }
            }
            // Dependency queries are deliberately performed after the memory sampling.
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (!s.isLoaded || string.IsNullOrEmpty(s.path)) continue;
                try { foreach (string p in AssetDatabase.GetDependencies(s.path, true)) deps.Add(p); }
                catch (Exception ex) { errors.Add("Dependencies " + s.path + ": " + ex.Message); }
            }
            entries.Sort((a, b) => b.Bytes.CompareTo(a.Bytes));
            var sums = new SortedDictionary<string, long[]>();
            using (var writer = new StreamWriter(Path.Combine(dir, "Resident_Objects.csv")))
            {
                writer.WriteLine("category,type,name,asset_path,guid,estimated_native_bytes,instance_id,persistent,hide_flags,saved_scene_dependency");
                foreach (var e in entries)
                {
                    writer.WriteLine(Csv(e.Category, e.Type, e.Name, e.Path, e.Guid, e.Bytes, e.Id, e.Persistent, e.Flags, deps.Contains(e.Path)));
                    if (!sums.TryGetValue(e.Category, out var sum)) { sum = new long[2]; sums.Add(e.Category, sum); }
                    sum[0]++; sum[1] += e.Bytes;
                }
            }
            using (var writer = new StreamWriter(Path.Combine(dir, "Memory_Categories.csv")))
            {
                writer.WriteLine("category,object_count,estimated_native_bytes_nonexclusive");
                foreach (var pair in sums) writer.WriteLine(Csv(pair.Key, pair.Value[0], pair.Value[1]));
            }
            using (var writer = new StreamWriter(Path.Combine(dir, "Saved_Scene_Dependencies.csv")))
            {
                writer.WriteLine("asset_path,guid");
                var ordered = new List<string>(deps); ordered.Sort(StringComparer.Ordinal);
                foreach (string p in ordered) writer.WriteLine(Csv(p, AssetDatabase.AssetPathToGUID(p)));
            }
            int missing = Missing(dir);
            using (var writer = new StreamWriter(Path.Combine(dir, "Summary.csv")))
            {
                writer.WriteLine("metric,value");
                writer.WriteLine(Csv("stage", label)); writer.WriteLine(Csv("scene", scene));
                writer.WriteLine(Csv("unity", Application.unityVersion)); writer.WriteLine(Csv("screen_width", Screen.width)); writer.WriteLine(Csv("screen_height", Screen.height));
                writer.WriteLine(Csv("allocated_bytes", allocated)); writer.WriteLine(Csv("reserved_bytes", reserved)); writer.WriteLine(Csv("mono_used_bytes", mono));
                writer.WriteLine(Csv("rect_transforms", rects)); writer.WriteLine(Csv("canvases", canvases)); writer.WriteLine(Csv("active_canvases", activeCanvases));
                writer.WriteLine(Csv("graphics", graphics)); writer.WriteLine(Csv("buttons", buttons)); writer.WriteLine(Csv("loaded_scene_missing_components", missing));
                writer.WriteLine(Csv("resident_entries", entries.Count)); writer.WriteLine(Csv("errors", errors.Count));
            }
            File.WriteAllLines(Path.Combine(dir, "Errors.txt"), errors);
            File.WriteAllText(Path.Combine(dir, "LIMITS.txt"), "Editor process-wide snapshot; loaded assets may belong to Editor and not player. Object sizes are nonexclusive estimates; shared native storage and GPU allocations are not fully attributed. Do not sum as total RAM. Saved-scene dependencies are not runtime ownership. Dynamic, package and persistent references need further inspection. Capture itself allocates and stalls; do not use this capture for frame timing. No scene or gameplay changes.");
            Debug.Log("[OmegaV3Triage] " + label + " capture complete: " + dir);
        }
    }
}
