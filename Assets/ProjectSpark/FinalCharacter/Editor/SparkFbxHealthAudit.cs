#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using ProjectSpark.Gameplay;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.FinalCharacter.Editor
{
    [InitializeOnLoad]
    internal static class SparkFbxHealthAudit
    {
        private const string Evidence = "Reports/Spark_Master_Completion/Evidence/";
        private const string Request = "Logs/SparkFbxHealthAudit.request";
        private const string SourceAudit = Evidence + "FbxSourceAudit.json";
        private const string ImportScratch = "Assets/SparkFbxImportAuditScratch";
        private static double nextPoll;

        static SparkFbxHealthAudit() => EditorApplication.update += Poll;

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 2;
            if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Request)) return;
            var mode = File.ReadAllText(Request).Trim();
            File.Delete(Request);
            try
            {
                if (mode == "converted-samples") AuditConvertedSamples();
                else Audit();
            }
            catch (Exception error)
            {
                File.WriteAllText(Evidence + "FbxUnityAudit.error.txt", error.ToString());
                Debug.LogException(error);
            }
        }

        [MenuItem("Project Spark/Final Character/Audit flagged FBX imports")]
        private static void Audit()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Run the audit in Edit Mode.");
            if (!File.Exists(SourceAudit)) throw new IOException("The grouped source audit input is missing: " + SourceAudit);
            var manager = UnityEngine.Object.FindFirstObjectByType<LevelGamePlayManager>(FindObjectsInactive.Include);
            if (!manager || !manager.Campaign || !manager.LayoutLoader) throw new InvalidOperationException("Open the authored MainMenu with the campaign and layout loader.");
            var rows = JArray.Parse(File.ReadAllText(SourceAudit)).OfType<JObject>().ToDictionary(row => (string)row["path"], StringComparer.Ordinal);
            var references = rows.Keys.ToDictionary(path => path, _ => new List<int>(), StringComparer.Ordinal);
            var levels = new JArray();
            foreach (var definition in manager.Campaign.Chapters.Where(chapter => chapter && chapter.Levels != null)
                         .SelectMany(chapter => chapter.Levels).Where(level => level).Distinct().OrderBy(level => level.LevelNumber))
            {
                var prefab = manager.LayoutLoader.GetAuthoredPrefab(definition);
                string path = prefab ? AssetDatabase.GetAssetPath(prefab) : null;
                var matched = string.IsNullOrEmpty(path) ? Array.Empty<string>() : AssetDatabase.GetDependencies(path, true)
                    .Where(references.ContainsKey).Distinct().ToArray();
                foreach (string asset in matched) references[asset].Add(definition.LevelNumber);
                levels.Add(new JObject { ["level"] = definition.LevelNumber, ["layout"] = path, ["flaggedDependencies"] = matched.Length,
                    ["missingScripts"] = prefab ? prefab.GetComponentsInChildren<Transform>(true).Sum(node => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject)) : 0,
                    ["emptyVisibleMeshFilters"] = prefab ? prefab.GetComponentsInChildren<MeshFilter>(true)
                        .Count(filter => !filter.sharedMesh && filter.TryGetComponent<MeshRenderer>(out var renderer) && renderer.enabled) : 0 });
            }
            foreach (var row in rows.Values)
            {
                string path = (string)row["path"];
                row["campaignReferences"] = new JArray(references[path]);
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                row["importer"] = importer ? $"scale {importer.globalScale:R}; file scale {importer.useFileScale}; normals {importer.importNormals}; " +
                    $"tangents {importer.importTangents}; hierarchy {importer.preserveHierarchy}; materials {importer.materialImportMode}" : "model importer unavailable";
                row["importedMeshes"] = MeshCount(path);
            }
            var samples = new JArray();
            if (AssetDatabase.IsValidFolder(ImportScratch) || Directory.Exists(ImportScratch))
                throw new InvalidOperationException("The dedicated temporary import folder is occupied.");
            if (string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets", Path.GetFileName(ImportScratch))))
                throw new IOException("Unable to create the temporary sample folder.");
            try
            {
                foreach (var row in rows.Values.Where(row => row["footerSample"] != null))
                {
                    string source = (string)row["path"], corrected = (string)row["footerSample"];
                    if (!File.Exists(corrected)) continue;
                    string before = ImportScratch + "/Original_" + Path.GetFileName(source);
                    string after = ImportScratch + "/Footer_" + Path.GetFileName(source);
                    File.Copy(source, before);
                    File.Copy(corrected, after);
                    AssetDatabase.ImportAsset(before, ImportAssetOptions.ForceSynchronousImport);
                    AssetDatabase.ImportAsset(after, ImportAssetOptions.ForceSynchronousImport);
                    samples.Add(new JObject { ["source"] = source, ["originalCopyMeshes"] = MeshCount(before), ["footerCopyMeshes"] = MeshCount(after) });
                }
            }
            finally { AssetDatabase.DeleteAsset(ImportScratch); }
            File.WriteAllText(Evidence + "FbxUnityAudit.json", new JObject { ["unity"] = Application.unityVersion,
                ["scene"] = manager.gameObject.scene.path, ["levels"] = levels, ["samples"] = samples,
                ["assets"] = new JArray(rows.Values) }.ToString());
        }

        private static int MeshCount(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().Count(mesh => mesh && mesh.vertexCount > 0);

        private static void AuditConvertedSamples()
        {
            const string samplesPath = "Temp/SparkFbxAuditSamples/Converted/Samples.json";
            var samples = JArray.Parse(File.ReadAllText(samplesPath));
            if (AssetDatabase.IsValidFolder(ImportScratch) || Directory.Exists(ImportScratch))
                throw new InvalidOperationException("The temporary model import folder is occupied.");
            if (string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets", Path.GetFileName(ImportScratch))))
                throw new IOException("Unable to create the temporary model import folder.");
            try
            {
                int index = 0;
                foreach (var sample in samples.OfType<JObject>())
                {
                    var original = (string)sample["original"];
                    var converted = (string)sample["converted"];
                    sample["originalUnityMeshes"] = MeshCount(original);
                    if (string.IsNullOrEmpty(converted)) continue;
                    string target = ImportScratch + "/Converted_" + ++index + ".fbx";
                    File.Copy(converted, target);
                    AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceSynchronousImport);
                    var meshes = AssetDatabase.LoadAllAssetsAtPath(target).OfType<Mesh>().Where(mesh => mesh.vertexCount > 0).ToArray();
                    sample["convertedUnityMeshes"] = meshes.Length;
                    sample["convertedUnityVertices"] = meshes.Sum(mesh => (long)mesh.vertexCount);
                }
            }
            finally { AssetDatabase.DeleteAsset(ImportScratch); }
            File.WriteAllText(Evidence + "FbxConversionSamples.json", samples.ToString());
        }
    }
}
#endif
