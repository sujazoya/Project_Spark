using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ProjectSpark.Gameplay;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static class SparkAdaptiveRuntimeV1Verification
    {
        private const string Root = "Assets/ProjectSpark/SparkV5/Pro";
        private const string Library = Root + "/Resources/SparkProTeachingLibrary.asset";
        private const string GameCatalog = Root + "/Generated/SparkProGameCatalog.asset";
        private const string Original = "Assets/My_Assets/_Project_Spark/Scripts/ProjectSpark/Levels/LevelLayoutCatalog/SparkLevelLayoutCatalog.asset";
        private const string Runtime = "Assets/ProjectSpark/MemoryRecoveryV1/Generated/RuntimeLayoutCatalog.asset";
        private const string Links = "Assets/ProjectSpark/MemoryRecoveryV1/Generated/Resources/";
        private const string Scene = "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";
        private const string Boot = "Assets/My_Assets/_Project_Spark/Scenes/Boot/Bootstrap.unity";
        private static readonly Dictionary<string, (string guid, long fileId)> Expected = new(StringComparer.OrdinalIgnoreCase)
        {
            { "resistor", ("eb93f0d176ec4104ebf0981dfc6e2213", 7112231723077257352L) },
            { "capacitor", ("6085128c32a65e64dbd45575396f8dca", 3934464232879755693L) },
            { "led", ("81ade2bd23b7965469dd800cfa32ca78", 919132149155446097L) },
            { "diode", ("db4e3e135f07bcd46946fb3501ccff44", 5526351283963123105L) },
            { "transistor", ("6b825b787e8042b47a46c434aadd4210", 919132149155446097L) },
            { "mosfet", ("0dd053b6338356c4e9a8b94b9ee6fed9", 919132149155446097L) },
            { "switch", ("52ceac522d367e14d85aeca27b2e6b2e", 919132149155446097L) },
            { "multimeter", ("5dfe09e00bac8904f8112af4baa4ff5e", 919132149155446097L) },
            { "power supply", ("df7823fd06cd88a4c8f4de42e346dbbf", 919132149155446097L) },
            { "integrated circuit", ("d7730908287cfb6498f85be49f44174d", 919132149155446097L) },
            { "pcb", ("0dbc3732cb494e34fa01038687314bb7", 919132149155446097L) },
            { "motherboard", ("4702f88cef8f6e74490afc9743a8d76a", 1039540876280178841L) },
            { "rdx-21 board", ("749ccda6b2354fd47a21c7de58abc230", 919132149155446097L) },
            { "rdx-21 heartbeat controller", ("3796712fbe6a73243800c755197e4015", 919132149155446097L) },
            { "axis forge dc link", ("500d8c80571e2f34799cedcd4ad36623", 919132149155446097L) },
            { "axis forge encoder reference", ("7f9d9f6d703230744af2792cdfc5ffce", 919132149155446097L) },
            { "axis forge sto guard zone", ("1dd86a0576d13614eb0eb8c5fe49374b", 919132149155446097L) },
        };

        [MenuItem("Project Spark/Adaptive Runtime/V1 - Verify Imported References")]
        internal static void Verify()
        {
            var lines = new List<string>();
            var failures = new List<string>();
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
                var library = AssetDatabase.LoadAssetAtPath<SparkProTeachingLibrary>(Library);
                if (!library) throw new InvalidOperationException("Teaching library missing.");
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var sourcePaths = new HashSet<string>();
                foreach (var row in library.models ?? Array.Empty<SparkProHologram.TeachingModel>())
                {
                    if (row == null || string.IsNullOrWhiteSpace(row.id) || !seen.Add(row.id))
                    {
                        failures.Add("Invalid or duplicate teaching row."); continue;
                    }
                    if (row.model || string.IsNullOrWhiteSpace(row.resourceKey) ||
                        !row.resourceKey.StartsWith(SparkProTeachingModelLink.ResourcePrefix, StringComparison.Ordinal))
                    {
                        failures.Add("Non-keyed teaching row: " + row.id); continue;
                    }
                    var path = Root + "/Resources/" + row.resourceKey + ".asset";
                    var link = AssetDatabase.LoadAssetAtPath<SparkProTeachingModelLink>(path);
                    if (!link || !link.Model ||
                        !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(link.Model, out string guid, out long fileId))
                    {
                        failures.Add("Unresolved model: " + row.id); continue;
                    }
                    if (Expected.TryGetValue(row.id, out var expected) && (guid != expected.guid || fileId != expected.fileId))
                        failures.Add("Model identity changed: " + row.id);
                    if (!link.Model.GetComponentsInChildren<MeshFilter>(true).Any(m => m.sharedMesh && m.GetComponent<MeshRenderer>()))
                        failures.Add("No drawable geometry: " + row.id);
                    string source = AssetDatabase.GetAssetPath(link.Model);
                    sourcePaths.Add(source);
                    lines.Add("MODEL " + row.id + " | " + guid + " | " + fileId + " | " + source);
                }
                foreach (var id in Expected.Keys)
                    if (!seen.Contains(id)) failures.Add("Missing original model: " + id);
                var libraryDeps = new HashSet<string>(AssetDatabase.GetDependencies(Library, true));
                if (sourcePaths.Any(libraryDeps.Contains)) failures.Add("Teaching metadata retains source model dependencies.");
                var gameDeps = new HashSet<string>(AssetDatabase.GetDependencies(GameCatalog, true));
                lines.Add("Game catalog imported dependencies: " + gameDeps.Count);
                lines.Add("Legacy layout catalog reachable from game metadata: " + gameDeps.Contains(Original));
                if (gameDeps.Contains(Original)) failures.Add("Actual game catalog retains legacy layout catalog.");
                var authoring = AssetDatabase.LoadAssetAtPath<SparkLevelLayoutCatalog>(Original);
                var runtime = AssetDatabase.LoadAssetAtPath<SparkLevelLayoutCatalog>(Runtime);
                if (!authoring || !runtime) throw new InvalidOperationException("Catalog path missing.");
                var oldRows = new SerializedObject(authoring).FindProperty("entries");
                var newRows = new SerializedObject(runtime).FindProperty("entries");
                if (oldRows.arraySize != 131 || newRows.arraySize != oldRows.arraySize)
                    failures.Add("Unexpected roster slot count; review mapping.");
                var layoutPaths = new HashSet<string>();
                int valid = 0;
                for (int i = 0; i < Math.Min(oldRows.arraySize, newRows.arraySize); i++)
                {
                    var a = oldRows.GetArrayElementAtIndex(i);
                    var b = newRows.GetArrayElementAtIndex(i);
                    var level = a.FindPropertyRelative("level").objectReferenceValue;
                    var prefab = a.FindPropertyRelative("prefab").objectReferenceValue;
                    string path = AssetDatabase.GetAssetPath(prefab);
                    string key = b.FindPropertyRelative("resourceKey").stringValue;
                    if (!prefab || !level || b.FindPropertyRelative("level").objectReferenceValue != level ||
                        b.FindPropertyRelative("prefab").objectReferenceValue ||
                        key != "SparkMemoryRecoveryV1/" + AssetDatabase.AssetPathToGUID(path))
                    {
                        failures.Add("Layout mapping mismatch row " + i); continue;
                    }
                    // Use serialized reference inspection rather than changing the layout loader.
                    var link = AssetDatabase.LoadMainAssetAtPath(Links + key + ".asset");
                    if (!link || new SerializedObject(link).FindProperty("prefab")?.objectReferenceValue != prefab)
                    {
                        failures.Add("Layout link mismatch row " + i); continue;
                    }
                    layoutPaths.Add(path);
                    valid++;
                }
                if (layoutPaths.Count != 130 || valid != 131)
                    failures.Add("Expected 130 unique layouts and 131 valid slots.");
                var runtimeDeps = new HashSet<string>(AssetDatabase.GetDependencies(Runtime, true));
                if (layoutPaths.Any(runtimeDeps.Contains)) failures.Add("Runtime catalog retains a direct/recursive layout prefab dependency.");
                var sceneDeps = new HashSet<string>(AssetDatabase.GetDependencies(new[] { Boot, Scene }, true));
                var remaining = layoutPaths.Where(sceneDeps.Contains).OrderBy(p => p).ToArray();
                lines.Add("Validated roster rows: " + valid + "; unique layout files: " + layoutPaths.Count);
                lines.Add("Startup scene imported dependencies: " + sceneDeps.Count);
                lines.Add("Layout prefabs reachable from startup: " + remaining.Length);
                foreach (var p in remaining) lines.Add("REACHABLE LAYOUT " + p);
                lines.Add("Teaching model source paths independently reachable from startup: " + sourcePaths.Count(sceneDeps.Contains));
                foreach (var p in sourcePaths.Where(sceneDeps.Contains).OrderBy(p => p))
                    lines.Add("SHARED OR OTHER ROOT " + p);
                // Startup reachability can be due to another feature; flag rather than remove it.
                if (remaining.Length != 0) failures.Add("Startup still reaches layout prefabs; inspect the actual owners.");
            }
            catch (Exception ex) { failures.Add(ex.ToString()); }
            lines.Insert(0, failures.Count == 0 ? "PASS: imported-reference and mapping checks" : "REVIEW REQUIRED: " + failures.Count + " findings");
            lines.AddRange(failures.Select(f => "FINDING " + f));
            const string reportDir = "Reports/SparkAdaptiveRuntimeV1";
            Directory.CreateDirectory(reportDir);
            File.WriteAllLines(reportDir + "/Imported_Reference_Verification.txt", lines);
            if (failures.Count == 0) Debug.Log("[Spark Adaptive V1] " + lines[0] + ". No play-mode or memory certification.");
            else Debug.LogError("[Spark Adaptive V1] " + lines[0] + ". See " + reportDir);
        }
    }
}
