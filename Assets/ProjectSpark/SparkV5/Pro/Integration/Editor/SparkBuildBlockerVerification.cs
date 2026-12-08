#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.Level01;
using ProjectSpark.PCBVirtualStudio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    [InitializeOnLoad]
    internal static class SparkBuildBlockerVerification
    {
        private const string Report = "Reports/SmartBuild_V3/Final_Blockers/Targeted_Asset_Verification.txt";
        private const string Request = "Logs/SmartBuildBlockers.request";
        private const string Root = "Assets/My_Assets/_Project_Spark/";
        private const string MainMenu = Root + "Scenes/MainMenu/MainMenu.unity";
        private const string Candidate = "Reports/SmartBuild_V3/Final_Blockers/MainMenu_PCB_Tab_Repair.unity";

        static SparkBuildBlockerVerification() => EditorApplication.update += Poll;

        private static void Poll()
        {
            if (!File.Exists(Request) || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string operation = File.ReadAllText(Request).Trim();
            File.Delete(Request);
            if (operation is "vfx-create-model" or "vfx-verify")
            {
                try
                {
                    if (operation == "vfx-create-model") SparkVfxDisplayRecovery.CreateModel();
                    else SparkVfxDisplayRecovery.VerifyAndCapture();
                }
                catch (Exception error)
                {
                    File.WriteAllText("Reports/SmartBuild_V3/Final_Certification/" + operation + "_Error.txt", error.ToString());
                    Debug.LogException(error);
                }
                return;
            }
            if (operation == "final-readback")
            {
                VerifyFinalReadback();
                return;
            }
            var evidence = new List<string> { "Unity " + Application.unityVersion };
            if (operation is "marker-scripts" or "marker-prefabs")
            {
                VerifyAuthoringMarkers(operation == "marker-prefabs", evidence);
                return;
            }
            try { Verify(evidence); }
            catch (Exception error) { evidence.Add("FAIL " + error); }
            evidence.Add("Verification finished.");
            File.WriteAllLines(Report, evidence);
        }

        private static void VerifyFinalReadback()
        {
            const string folder = "Reports/SmartBuild_V3/Final_Certification/";
            var reference = JObject.Parse(File.ReadAllText(folder + "Before/After_DevelopmentAPK.json"));
            var paths = reference["findings"].Where(entry => (string)entry["severity"] == "WARN")
                .Select(entry => (string)entry["asset"]).Where(path => !string.IsNullOrEmpty(path))
                .Append(MainMenu).Distinct(StringComparer.Ordinal);
            var findings = new JArray();
            var inspected = new JArray();
            bool mainMenuTabs = false;
            foreach (string path in paths)
            {
                Scene preview = default;
                try
                {
                    GameObject[] roots;
                    if (path.EndsWith(".unity", StringComparison.Ordinal))
                    {
                        preview = EditorSceneManager.OpenPreviewScene(path);
                        roots = preview.GetRootGameObjects();
                    }
                    else
                    {
                        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                        if (!asset) throw new InvalidDataException("Asset could not be loaded.");
                        roots = new[] { asset };
                    }
                    if (path == MainMenu) mainMenuTabs = ThreeTabsBound(roots);
                    foreach (var node in roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)))
                    {
                        string hierarchy = string.Join("/", node.GetComponentsInParent<Transform>(true).Reverse().Select(item => item.name));
                        int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject);
                        if (missing > 0)
                            findings.Add(new JObject { ["asset"] = path, ["object"] = hierarchy, ["missingScripts"] = missing,
                                ["id"] = GlobalObjectId.GetGlobalObjectIdSlow(node.gameObject).targetObjectId.ToString() });
                        foreach (var component in node.GetComponents<Component>())
                        {
                            if (!component || component is Transform) continue;
                            using var data = new SerializedObject(component);
                            using var field = data.GetIterator();
                            while (field.Next(true))
                            {
                                if (field.propertyType != SerializedPropertyType.ObjectReference ||
                                    field.objectReferenceValue || field.objectReferenceInstanceIDValue == 0) continue;
                                findings.Add(new JObject { ["asset"] = path, ["object"] = hierarchy,
                                    ["component"] = component.GetType().FullName, ["field"] = field.propertyPath,
                                    ["id"] = GlobalObjectId.GetGlobalObjectIdSlow(component).targetObjectId.ToString() });
                            }
                        }
                    }
                    inspected.Add(path);
                }
                catch (Exception error)
                {
                    findings.Add(new JObject { ["asset"] = path, ["error"] = error.ToString() });
                }
                finally { if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview); }
            }
            var references = new JObject();
            foreach (string guid in new[] { "b6072214267a2764cbdc0ea13703123a", "8aafaa78fe944854997fef757ff4ba72", "cc43c1385315d554ba6b0a5cad49aa19" })
                references[guid] = AssetDatabase.GUIDToAssetPath(guid);
            File.WriteAllText(folder + "Unity_Reference_Readback.json",
                new JObject { ["unity"] = Application.unityVersion,
                    ["mainMenuSha256"] = SmartBuild.SmartBuild.HashFile(MainMenu),
                    ["mainMenuTabs"] = mainMenuTabs, ["references"] = references,
                    ["inspected"] = inspected, ["findings"] = findings }.ToString());
        }

        private static void VerifyAuthoringMarkers(bool prefabs, List<string> evidence)
        {
            const string folder = "Reports/SmartBuild_V3/Final_Blockers/";
            string filename = folder + (prefabs ? "Authoring_Marker_Prefabs.txt" : "Authoring_Marker_Scripts.txt");
            try
            {
                var manifest = JObject.Parse(File.ReadAllText(folder + "Authoring_Marker_Manifest.json"));
                var scripts = (JObject)manifest["scripts"];
                var types = new HashSet<Type>();
                foreach (var entry in scripts.Properties())
                {
                    string path = (string)entry.Value["path"];
                    var script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                    Type type = script ? script.GetClass() : null;
                    if (type == null || !typeof(MonoBehaviour).IsAssignableFrom(type) ||
                        type.Assembly.GetName().Name + "::" + type.FullName != entry.Name ||
                        !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(script, out string guid, out long fileId) ||
                        guid != (string)entry.Value["guid"] || fileId != 11500000)
                        throw new InvalidDataException($"The exact authoring MonoScript did not resolve: {entry.Name} ({path}).");
                    types.Add(type);
                    evidence.Add("PASS " + entry.Name + " " + guid + " / " + fileId);
                }
                evidence.Add($"PASS {types.Count}/{scripts.Count} specific MonoScripts resolved.");
                if (prefabs)
                {
                    int slots = 0;
                    var entries = (JArray)manifest["files"];
                    foreach (var entry in entries)
                    {
                        string path = (string)entry["path"];
                        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                        int bound = asset ? asset.GetComponentsInChildren<MonoBehaviour>(true)
                            .Count(marker => marker && types.Contains(marker.GetType())) : 0;
                        if (!asset || NativeMissingScripts(asset) != 0 || bound < (int)entry["slots"])
                            throw new InvalidDataException("An authoring prefab binding remains unresolved: " + path);
                        slots += (int)entry["slots"];
                    }
                    evidence.Add($"PASS {entries.Count} authoring prefabs and {slots} restored marker bindings.");
                }
            }
            catch (Exception error) { evidence.Add("FAIL " + error); }
            File.WriteAllLines(filename, evidence);
        }

        private static void Verify(List<string> evidence)
        {
            void Check(bool passed, string detail) => evidence.Add((passed ? "PASS " : "FAIL ") + detail);
            var battery = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Components/Level01/BATTERY.prefab");
            var bulb = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Components/Level01/Bulb.prefab");
            var batteryDevice = battery.GetComponent<SparkBattery>();
            var rating = battery.GetComponent<BatteryController>();
            Check(batteryDevice && rating && batteryDevice.NominalVoltage == 9f && rating.Voltage == 1.5f &&
                batteryDevice.PositiveTerminal == rating.Positive && batteryDevice.NegativeTerminal == rating.Negative &&
                rating.Positive && rating.Negative && rating.Positive.Owner == batteryDevice && rating.Negative.Owner == batteryDevice &&
                rating.Positive.Polarity == SparkTerminalPolarity.Positive && rating.Negative.Polarity == SparkTerminalPolarity.Negative &&
                rating.Positive.name == "pos" && rating.Negative.name == "neg" &&
                NativeMissingScripts(battery) == 0, "Battery ratings, original terminal objects, native owner and polarity.");
            var bulbView = bulb.GetComponent<BulbController>();
            Check(bulbView && bulb.GetComponent<AudioSource>() && NativeMissingScripts(bulb) == 0,
                "Original bulb render/audio controller resolves.");
            if (bulbView)
            {
                using var data = new SerializedObject(bulbView);
                Check(data.FindProperty("bulb").objectReferenceValue is MeshRenderer &&
                    data.FindProperty("pointLight").objectReferenceValue is Light &&
                    data.FindProperty("turnOn").objectReferenceValue is AudioClip &&
                    data.FindProperty("intensity").floatValue == 9f, "Bulb renderer, light, sound and authored intensity resolve.");
            }

            string roomPath = Root + "Models/Work Shop/RoomTry2.fbx";
            var room = AssetDatabase.LoadAssetAtPath<GameObject>(roomPath);
            if (room)
            {
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(room, out string guid, out long rootId);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(room.transform, out _, out long transformId);
                var renderers = room.GetComponentsInChildren<MeshRenderer>(true);
                evidence.Add($"INFO RoomTry2 candidate {guid}; root {rootId}; transform {transformId}; meshes {renderers.Length}; materials {renderers.SelectMany(x => x.sharedMaterials).Distinct().Count()}.");
                var environment = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Models/Work Shop/Env.prefab");
                var restored = environment.GetComponentsInChildren<Transform>(true).SingleOrDefault(node => node.name == "RoomTry2a");
                Check(restored && restored.GetComponentsInChildren<MeshFilter>(true).Any(filter => filter.sharedMesh) &&
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(restored.gameObject) == roomPath,
                    "Workshop Env resolves its original nested object name and authored replacement mesh.");
            }

            var open = SceneManager.GetSceneByPath(MainMenu);
            evidence.Add("INFO Live MainMenu dirty: " + (open.IsValid() && open.isDirty));
            var scene = EditorSceneManager.OpenPreviewScene(MainMenu);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
                foreach (var id in new long[] { 7778283798225982443, 2052051527 })
                {
                    var meshCollider = all.SelectMany(node => node.GetComponents<MeshCollider>())
                        .Single(collider => GlobalObjectId.GetGlobalObjectIdSlow(collider).targetObjectId == (ulong)id);
                    Check(meshCollider.sharedMesh && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(meshCollider.sharedMesh, out string guid,
                        out long meshId) && guid == "3f8b0667747d2c14e97a8bddfa937a3e" && meshId == 6209164307731938744,
                        "Original multimeter collision mesh on " + meshCollider.name + ".");
                }
                var studio = all.Select(node => node.GetComponent<SparkVirtualPCBWorkstation>()).Single(item => item);
                using var state = new SerializedObject(studio);
                var tabs = state.FindProperty("tabs");
                for (var i = 0; i < tabs.arraySize; i++)
                {
                    var item = tabs.GetArrayElementAtIndex(i);
                    evidence.Add($"INFO Workstation tabs[{i}] resolves {item.objectReferenceValue}; instance {item.objectReferenceInstanceIDValue}.");
                }
                var scan = all.Single(node => node.name == "Tab_SCAN");
                var scanTab = scan.GetComponent<SparkPCBToolTab>();
                evidence.Add($"INFO SCAN tab source: {scanTab}; missing scripts {GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(scan.gameObject)}.");
                foreach (long id in new long[] { 1143967761, 77487414 })
                {
                    var label = all.SelectMany(node => node.GetComponents<TMPro.TextMeshProUGUI>())
                        .Single(text => GlobalObjectId.GetGlobalObjectIdSlow(text).targetObjectId == (ulong)id);
                    Check(label.fontSharedMaterial && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(label.fontSharedMaterial, out string guid,
                        out long materialId) && guid == "7f99e36bff374fb4d8ad269e79654f9e" && materialId == -8309548408027516462,
                        "Original Oxanium material on " + label.name + ".");
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }

            VerifyCandidateAndRepairOpenScene(evidence, open);
        }

        private static bool ThreeTabsBound(GameObject[] roots)
        {
            var studio = roots.SelectMany(root => root.GetComponentsInChildren<SparkVirtualPCBWorkstation>(true)).Single();
            using var state = new SerializedObject(studio);
            var tabs = state.FindProperty("tabs");
            if (tabs.arraySize != 3) return false;
            string[] expected = { "Tab_SCAN", "Tab_REPAIR", "Tab_ADVANCED" };
            for (int i = 0; i < expected.Length; i++)
            {
                var tab = tabs.GetArrayElementAtIndex(i).objectReferenceValue as SparkPCBToolTab;
                if (!tab || tab.name != expected[i]) return false;
                using var binding = new SerializedObject(tab);
                if (binding.FindProperty("tab").intValue != i || binding.FindProperty("workstation").objectReferenceValue != studio ||
                    !binding.FindProperty("frame").objectReferenceValue || !binding.FindProperty("label").objectReferenceValue)
                    return false;
            }
            return true;
        }

        private static void VerifyCandidateAndRepairOpenScene(List<string> evidence, Scene open)
        {
            if (!File.Exists(Candidate)) return;
            string path = "Assets/ProjectSpark/SmartBuild/Editor/VerifyMainMenu_" + Guid.NewGuid().ToString("N") + ".unity";
            var preview = default(Scene);
            try
            {
                File.Copy(Candidate, path);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                preview = EditorSceneManager.OpenPreviewScene(path);
                if (!ThreeTabsBound(preview.GetRootGameObjects()))
                    throw new InvalidDataException("The staged MainMenu candidate did not restore all three PCB tab bindings.");
                evidence.Add("PASS The saved-scene candidate resolves SCAN, REPAIR and ADVANCED with their existing frame, label and controller.");
            }
            finally
            {
                if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
                AssetDatabase.DeleteAsset(path);
            }

            if (!open.IsValid() || !open.isLoaded) return;
            var roots = open.GetRootGameObjects();
            var studio = roots.SelectMany(root => root.GetComponentsInChildren<SparkVirtualPCBWorkstation>(true)).Single();
            var scan = studio.GetComponentsInChildren<Transform>(true).Single(node => node.name == "Tab_SCAN");
            var frame = scan.GetComponent<SparkPCBRoundedPanelGraphic>();
            var label = scan.GetComponentInChildren<Text>(true);
            if (!scan.GetComponent<Button>() || !frame || !label)
                throw new InvalidDataException("Open MainMenu Scan tab differs from the checked scene and will require a manual merge.");
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Repair the PCB Scan tab binding");
            var tab = scan.GetComponent<SparkPCBToolTab>() ?? Undo.AddComponent<SparkPCBToolTab>(scan.gameObject);
            Undo.RecordObject(tab, "Restore PCB Scan tab settings");
            tab.Configure(0, studio, frame, label);
            using var state = new SerializedObject(studio);
            state.FindProperty("tabs").GetArrayElementAtIndex(0).objectReferenceValue = tab;
            state.ApplyModifiedProperties();
            Undo.CollapseUndoOperations(undo);
            EditorSceneManager.MarkSceneDirty(open);
            if (!ThreeTabsBound(roots))
                throw new InvalidDataException("PCB tab validation failed in the open MainMenu scene.");
            evidence.Add("PASS Open MainMenu repair is Undoable and applied only to the Scan tab. Saved scene file left intact.");
        }

        private static int NativeMissingScripts(GameObject root) =>
            root.GetComponentsInChildren<Transform>(true).Sum(node => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject));
    }
}
#endif
