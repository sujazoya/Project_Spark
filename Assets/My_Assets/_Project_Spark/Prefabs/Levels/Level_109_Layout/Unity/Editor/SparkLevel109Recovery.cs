using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using ProjectSpark.AutoLevelGenerator;
using ProjectSpark.AutoDrawFactory.Editor;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.ThermalEndurance;
using ProjectSpark.SmartBuild;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using BuildAudit = ProjectSpark.SmartBuild.SmartBuild;
using SparkLevel109Process = ProjectSpark.Gameplay.ThermalEndurance.SparkLevel109Process;

namespace ProjectSpark.EditorTools.ThermalEndurance
{
    [InitializeOnLoad]
    internal static class SparkLevel109Recovery
    {
        private const string Folder = "Reports/SmartBuild_V3/Level109_Recovery";
        private const string ScenePath = SparkLevel109Builder.Folder + "/Level_109_Layout.unity";
        private const string Request = "Logs/Level109Recovery.request";
        private const long ModelRootObjectId = 919132149155446097L;
        private const long ModelRootTransformId = -8679921383154817045L;
        private static readonly Regex Reference = new(@"\{fileID: (-?\d+), guid: ([0-9a-f]{32}), type: 3\}", RegexOptions.CultureInvariant);

        [Serializable] private sealed class Inputs { public string sceneSha256; public Model[] models; }
        [Serializable] private sealed class Model
        {
            public string name, originalGuid, candidateGuid, candidatePath, candidateSha256;
        }
        [Serializable] private sealed class Campaign
        {
            public int registered;
            public List<LayoutResult> levels = new();
        }
        [Serializable] private sealed class LayoutResult
        {
            public int level, missingScripts, missingPrefabs, missingEnabledMeshes, objectives, terminalBindings;
            public string definition, prefab, issue;
        }

        static SparkLevel109Recovery() => EditorApplication.update += Poll;

        private static void Poll()
        {
            if (!File.Exists(Request) || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string operation = File.ReadAllText(Request).Trim();
            File.Delete(Request);
            try
            {
                if (operation == "audit") RunSmartAudit();
                else if (operation == "recover") Run();
                else if (operation == "verify")
                {
                    var inputs = JsonUtility.FromJson<Inputs>(File.ReadAllText(Folder + "/Model_Recovery_Inputs.json"));
                    Require(inputs?.models?.Length == 161, "The original recovered model manifest is required.");
                    ValidateScene(inputs);
                    AuditCampaign();
                    SparkAutoDrawEditModeTests.VerifyInOpenEditor(Folder);
                }
                else if (operation == "edit-tests")
                {
                    Require(Enumerable.Range(0, SceneManager.sceneCount).All(index => !SceneManager.GetSceneAt(index).isDirty),
                        "The Unity Test Runner can save dirty scenes before testing. Use a clean Editor session to preserve the current scene edits.");
                    SparkAutoDrawEditModeTests.RunEditMode();
                }
                else throw new InvalidDataException("Expected a recover, audit, verify or edit-tests request.");
            }
            catch (Exception failure)
            {
                File.WriteAllText(Folder + "/Unity_Recovery_Error.txt", failure.ToString());
                Debug.LogException(failure);
            }
        }

        private static void RunSmartAudit()
        {
            var settings = BuildAudit.Load();
            var record = BuildAudit.Preflight(settings, false, false);
            SmartBuildAdvanced.Audit(record, true, interactive: false);
            record.result = record.HasErrors || settings.strictWarnings && record.HasWarnings ? "PREFLIGHT_BLOCKED" : "PREFLIGHT_PASSED";
            BuildAudit.WriteReport(record);
            File.WriteAllText(Folder + "/SmartBuild_Final_Audit.json", JsonUtility.ToJson(record, true));
            foreach (var group in record.findings.Where(item => item.severity == "BLOCK").GroupBy(item => item.code))
                Debug.LogWarning($"[Spark Build] BLOCK {group.Key} ({group.Count()}): {group.First().message}");
        }

        [MenuItem("Tools/Project Spark/Levels/109/Recover Artwork Scene and Audit Campaign")]
        private static void Run()
        {
            var inputs = JsonUtility.FromJson<Inputs>(File.ReadAllText(Folder + "/Model_Recovery_Inputs.json"));
            Require(inputs?.models?.Length == 161 && inputs.models.Select(model => model.originalGuid).Distinct().Count() == 161,
                "The exact missing-model inventory is required.");
            var variants = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var model in inputs.models)
            {
                Require(AssetDatabase.GUIDToAssetPath(model.candidateGuid) == model.candidatePath &&
                    Hash(model.candidatePath) == model.candidateSha256, "Candidate file or metadata changed: " + model.name);
                var original = AssetDatabase.GUIDToAssetPath(model.originalGuid);
                Require(string.IsNullOrEmpty(original), "The original now resolves and takes precedence: " + model.name);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(model.candidatePath);
                Require(asset && asset.GetComponentsInChildren<MeshFilter>(true).Any(filter => filter.sharedMesh),
                    "Candidate imports without renderable geometry: " + model.name);
                Require(LocalId(asset) == ModelRootObjectId && LocalId(asset.transform) == ModelRootTransformId,
                    "Model local IDs differ from the serialized override targets: " + model.name);
                variants.Add(model.originalGuid, model.candidateGuid);
            }

            string scene = File.ReadAllText(ScenePath);
            if (Hash(ScenePath) == inputs.sceneSha256)
            {
                Require(!SceneManager.GetSceneByPath(ScenePath).isLoaded, "Close the authoring scene before recovery.");
                string recovered = Reference.Replace(scene, match =>
                {
                    if (!variants.TryGetValue(match.Groups[2].Value, out var guid)) return match.Value;
                    long id = long.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                    Require(id is ModelRootObjectId or ModelRootTransformId or 100100000,
                        "Unexpected serialized object ID in a Level 109 model reference: " + id);
                    return "{fileID: " + match.Groups[1].Value + ", guid: " + guid + ", type: 3}";
                });
                recovered = RestoreScript<SparkAutoPlacementTarget>(recovered, 474161182, 124);
                recovered = RestoreScript<SparkAutoGeneratedMarker>(recovered, 1193894763, 1);
                string staged = ScenePath + ".recovery";
                string rollback = ScenePath + ".rollback";
                Require(!File.Exists(staged) && !File.Exists(rollback), "Previous transaction artifacts require manual review.");
                File.WriteAllText(staged, recovered, new UTF8Encoding(false));
                File.Replace(staged, ScenePath, rollback);
                try
                {
                    AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceSynchronousImport);
                    ValidateScene(inputs);
                    File.Delete(rollback);
                }
                catch
                {
                    File.Replace(rollback, ScenePath, null);
                    AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceSynchronousImport);
                    throw;
                }
            }
            else
            {
                Require(inputs.models.All(model => !scene.Contains(model.originalGuid) && scene.Contains(model.candidateGuid)),
                    "The scene differs from the backup and is not the expected recovered scene.");
                ValidateScene(inputs);
            }
            AuditCampaign();
            var rows = inputs.models.Select(model => Csv(model.name, model.originalGuid, model.candidateGuid, model.candidatePath, "Validated Unity mesh and local IDs"));
            File.WriteAllLines(Folder + "/Recovered_Assets.csv", new[] { "Name,OriginalGUID,CurrentGUID,Path,Validation" }.Concat(rows));
            File.WriteAllLines(Folder + "/Unity_Recovery_Result.txt", new[] {
                "PASS Preview scene loaded. 161 manifest-backed model instances and 125 generator script references recovered.",
                "PASS Authoring scene SHA-256 " + Hash(ScenePath) });
        }

        private static string RestoreScript<T>(string scene, int formerId, int expected) where T : MonoBehaviour
        {
            var script = MonoImporter.GetAllRuntimeMonoScripts().SingleOrDefault(candidate => candidate.GetClass() == typeof(T));
            string guid = null;
            long currentId = 0;
            Require(script && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(script, out guid, out currentId),
                "Native MonoScript could not resolve for " + typeof(T).Name);
            string from = "m_Script: {fileID: " + formerId + "}";
            Require(scene.Split(new[] { from }, StringSplitOptions.None).Length == expected + 1,
                "Unexpected number of old script references for " + typeof(T).Name);
            return scene.Replace(from, "m_Script: {fileID: " + currentId + ", guid: " + guid + ", type: 3}");
        }

        private static void ValidateScene(Inputs inputs)
        {
            var scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var root = scene.GetRootGameObjects().Single();
                var objects = root.GetComponentsInChildren<Transform>(true);
                Require(objects.All(item => !PrefabUtility.IsPrefabAssetMissing(item.gameObject) &&
                    GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject) == 0),
                    "The restored authoring scene still contains missing model instances or scripts.");
                var sources = objects.Where(item => PrefabUtility.IsAnyPrefabInstanceRoot(item.gameObject))
                    .GroupBy(item => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(item.gameObject))
                    .ToDictionary(group => group.Key, group => group.ToArray());
                foreach (var model in inputs.models)
                {
                    Require(sources.TryGetValue(model.candidatePath, out var matches) &&
                        matches.Any(item => item.name == model.name && item.GetComponentsInChildren<MeshFilter>(true).Any(filter => filter.sharedMesh)),
                        "The restored instance does not match its serialized identity: " + model.name);
                }
                Require(root.GetComponentsInChildren<SparkAutoPlacementTarget>(true).Length == 124 &&
                    root.GetComponentsInChildren<SparkAutoGeneratedMarker>(true).Length == 1,
                    "The 124 placement targets or generator marker did not deserialize.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void AuditCampaign()
        {
            var menu = EditorSceneManager.OpenPreviewScene(SparkLevel109Builder.Scene);
            try
            {
                var manager = menu.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<LevelGamePlayManager>(true)).Single();
                var receipt = new Campaign();
                foreach (int index in manager.GetCampaignLevelIndices())
                {
                    var definition = manager.GetLevel(index);
                    if (!definition) continue;
                    var layout = manager.LayoutLoader.GetAuthoredPrefab(definition);
                    var result = new LayoutResult { level = definition.LevelNumber, objectives = definition.TargetCount,
                        definition = AssetDatabase.GetAssetPath(definition), prefab = AssetDatabase.GetAssetPath(layout) };
                    receipt.levels.Add(result);
                    if (!definition.Validate(out string issue)) result.issue = issue;
                    else if (!layout) result.issue = "Campaign loader returned no authored prefab.";
                    else if (layout.LevelDefinition != definition) result.issue = "Layout definition mismatch.";
                    else if (!layout.Validate(out issue)) result.issue = issue;
                    if (!layout) continue;
                    var transforms = layout.GetComponentsInChildren<Transform>(true);
                    result.missingScripts = transforms.Sum(item => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject));
                    result.missingPrefabs = transforms.Count(item => PrefabUtility.IsPrefabAssetMissing(item.gameObject));
                    result.missingEnabledMeshes = layout.GetComponentsInChildren<MeshFilter>(true).Count(filter =>
                        !filter.sharedMesh && filter.TryGetComponent<Renderer>(out var renderer) && renderer.enabled);
                    if (layout.SceneBindings)
                    {
                        using var serialized = new SerializedObject(layout.SceneBindings);
                        result.terminalBindings = serialized.FindProperty("terminals")?.arraySize ?? 0;
                    }
                    if (result.level != 109) continue;
                    var board = layout.GetComponent<SparkLevel109Process>();
                    Require(board && board.parts.Length == 124 && board.routes.Length == 164 && board.routes.Count(route => route.barrel) == 54 &&
                        board.routes.SelectMany(route => new[] { route.from, route.to }).Where(pin => pin).Distinct().Count() == 328 &&
                        board.jumper.from && board.jumper.to && definition.TargetCount == 6, "Campaign Level 109 board serialized topology is incomplete.");
                    File.WriteAllText(Folder + "/Electrical_Validation.json", JsonUtility.ToJson(new Level109Electrical
                    {
                        prefab = result.prefab, objectives = definition.TargetCount, placements = board.parts.Length,
                        routes = board.routes.Length, platedSpans = board.routes.Count(route => route.barrel),
                        boundRouteEndpoints = 328, jumperFrom = board.jumper.from.name, jumperTo = board.jumper.to.name,
                        bindingIssue = result.issue
                    }, true));
                }
                receipt.registered = receipt.levels.Count;
                File.WriteAllText(Folder + "/Campaign_Integrity_Report.json", JsonUtility.ToJson(receipt, true));
            }
            finally { EditorSceneManager.ClosePreviewScene(menu); }
        }

        [Serializable] private sealed class Level109Electrical
        {
            public string prefab, jumperFrom, jumperTo, bindingIssue;
            public int objectives, placements, routes, platedSpans, boundRouteEndpoints;
        }

        private static long LocalId(Object item) =>
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(item, out _, out long id) ? id : 0;
        private static string Hash(string path)
        {
            using var algorithm = SHA256.Create();
            using var file = File.OpenRead(path);
            return BitConverter.ToString(algorithm.ComputeHash(file)).Replace("-", "");
        }
        private static string Csv(params string[] fields) => string.Join(",", fields.Select(field => "\"" + field.Replace("\"", "\"\"") + "\""));
        private static void Require(bool valid, string reason)
        {
            if (!valid) throw new InvalidDataException(reason);
        }
    }
}
