#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using ProjectSpark.FinalCharacter;
using ProjectSpark.Gameplay;
using ProjectSpark.SmartBuild;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static class SparkReleaseEditorEvidence
    {
        private const string Folder = "Reports/Spark_Final_Release_Readiness/Evidence";
        private const string MainMenu = "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";
        private const string Pilot = "Assets/ProjectSpark/FinalCharacter/Generated/Spark Final Pilot.prefab";

        [MenuItem("Project Spark/Smart Build/Audit saved Android dependencies - No Build")]
        private static void AuditSavedAndroidDependencies()
        {
            Directory.CreateDirectory(Folder);
            var settings = ProjectSpark.SmartBuild.SmartBuild.Load();
            settings.mode = BuildMode.ReleaseAAB;
            // Read the build inputs from their saved assets even when the player's open scene has edits.
            var preflight = ProjectSpark.SmartBuild.SmartBuild.Preflight(settings, deep: false);
            SmartBuildAdvanced.Audit(preflight, false, interactive: false);
            preflight.result = preflight.HasErrors ? "PREFLIGHT_BLOCKED" : "PREFLIGHT_PASSED";
            File.WriteAllText(Folder + "/Android_Preflight_Deep.json", JsonUtility.ToJson(preflight, true));
        }

        [MenuItem("Project Spark/Smart Build/Inspect legacy Android reference findings - No Build")]
        private static void InspectLegacyReferenceFindings()
        {
            const string prefabs = "Assets/My_Assets/_Project_Spark/Prefabs/";
            var paths = new[] { prefabs + "Components/Level01/BATTERY.prefab",
                prefabs + "Components/Level01/Bulb.prefab", prefabs + "UI/MonitorScreen canvas.prefab" };
            var findings = new JArray();
            void Inspect(GameObject root, string asset)
            {
                if (!root)
                    throw new InvalidDataException("Missing audit root: " + asset);
                foreach (var node in root.GetComponentsInChildren<Transform>(true))
                {
                    var owner = node.gameObject;
                    int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(owner);
                    string hierarchy = string.Join("/", owner.GetComponentsInParent<Transform>(true)
                        .Reverse().Select(parent => parent.name));
                    if (missing > 0)
                        findings.Add(new JObject { ["asset"] = asset, ["object"] = hierarchy,
                            ["missingScripts"] = missing, ["active"] = owner.activeInHierarchy });
                    foreach (var component in owner.GetComponents<Component>())
                    {
                        if (!component || component is Transform)
                            continue;
                        using var serialized = new SerializedObject(component);
                        using var property = serialized.GetIterator();
                        while (property.Next(true))
                        {
                            if (property.propertyType != SerializedPropertyType.ObjectReference ||
                                property.objectReferenceValue || property.objectReferenceInstanceIDValue == 0)
                                continue;
                            findings.Add(new JObject { ["asset"] = asset, ["object"] = hierarchy,
                                ["component"] = component.GetType().FullName, ["property"] = property.propertyPath,
                                ["active"] = owner.activeInHierarchy,
                                ["ownerId"] = GlobalObjectId.GetGlobalObjectIdSlow(component).ToString() });
                        }
                    }
                }
            }

            foreach (var path in paths)
                Inspect(AssetDatabase.LoadAssetAtPath<GameObject>(path), path);
            var scene = EditorSceneManager.OpenPreviewScene(MainMenu);
            try
            {
                foreach (var root in scene.GetRootGameObjects())
                    Inspect(root, MainMenu);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Folder + "/Android_Reference_Details.json", findings.ToString());
        }

        internal static void Capture()
        {
            Directory.CreateDirectory(Folder);
            CaptureCampaignAndCharacter();
            RecordSmartComparison("", "");
            RecordSmartComparison("_Supervisor", ".Before_Supervisor");
            InspectLegacyReferenceFindings();

            var settings = ProjectSpark.SmartBuild.SmartBuild.Load();
            settings.mode = BuildMode.ReleaseAAB;
            settings.auditAllAssets = false;
            var preflight = ProjectSpark.SmartBuild.SmartBuild.Preflight(settings);
            preflight.result = preflight.HasErrors ? "PREFLIGHT_BLOCKED" : "PREFLIGHT_PASSED";
            File.WriteAllText(Folder + "/Android_Preflight.json", JsonUtility.ToJson(preflight, true));

            var voiceRoot = Path.Combine(Application.streamingAssetsPath, "Piper");
            var graphics = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android).Select(api => api.ToString());
            var environment = new JObject
            {
                ["editor"] = Application.unityVersion,
                ["activeBuildTarget"] = EditorUserBuildSettings.activeBuildTarget.ToString(),
                ["unityAndroidSupport"] = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android),
                ["graphicsApis"] = new JArray(graphics),
                ["renderPipeline"] = AssetDatabase.GetAssetPath(GraphicsSettings.currentRenderPipeline),
                ["windowsPiperInSharedStreamingAssets"] = Directory.Exists(voiceRoot),
                ["windowsPiperStagedSourceAvailable"] = File.Exists(Path.Combine(SparkWindowsSpeechBuild.PiperSource, "piper.exe")),
            };
            File.WriteAllText(Folder + "/Android_Environment.json", environment.ToString());
            AuditSavedAndroidDependencies();
        }

        private static void RecordSmartComparison(string pass, string cacheSuffix)
        {
            const string integration = "Assets/ProjectSpark/SparkV5/Pro/Integration/";
            const string gameplay = "Assets/My_Assets/_Project_Spark/Scripts/ProjectSpark/";
            const string layout = "Assets/My_Assets/_Project_Spark/Prefabs/Levels/Chapter_03/Level_21_Layout/";
            const string legacy = integration + "Editor/SparkMasterAbilityVerification.cs";
            string previousSource = Folder + "/SparkMasterAbilityVerification.Before" + pass + ".cs";
            string previousCache = Folder + "/Smart_Behavior_Cache" + cacheSuffix + ".json";
            string report = Folder + "/Smart_Dependency_Comparison" + pass + ".json";
            // Retain the exact comparison used to transition the original cache.
            if ((string.IsNullOrEmpty(pass) && File.Exists(report)) ||
                !File.Exists(previousSource) || !File.Exists(previousCache))
                return;
            const BindingFlags scope = BindingFlags.NonPublic | BindingFlags.Static;
            const BindingFlags field = BindingFlags.NonPublic | BindingFlags.Instance;
            var type = typeof(SparkSmartMasterVerification);
            var current = (Dictionary<string, JObject>)type.GetMethod("Fingerprints", scope).Invoke(null, null);
            var installed = (Array)type.GetProperty("InstalledBatches", scope).GetValue(null);
            var historical = JObject.Parse(File.ReadAllText(previousCache));
            string Digest(byte[] bytes)
            {
                using var hash = SHA256.Create();
                return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "");
            }
            string projected = Digest(File.ReadAllBytes(previousSource));
            var shared = new[] { "SparkProExecutive.cs", "SparkSuperAbilityDirector.cs", "SparkEngineeringControlHub.cs",
                "Nexus/SparkNexusCatalog.cs", "Editor/SparkMasterAbilityVerification.cs", "Editor/SparkWorkbenchVerification.cs",
                "Editor/SparkSmartMasterVerification.cs", "Editor/SparkSmartMasterVerification.Batches.cs",
                gameplay + "Levels/LevelGamePlayManager.cs", gameplay + "Electrical/SparkElectricalSolver.cs" };
            var discovered = AssetDatabase.GetDependencies(new[] { layout + "Level_21.asset", layout + "Level_21_Layout.prefab" })
                .Where(path => File.Exists(path) &&
                    (path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".asset", StringComparison.Ordinal) ||
                    path.EndsWith(".prefab", StringComparison.Ordinal)));
            string FullPath(string candidate) => candidate.StartsWith("Assets/", StringComparison.Ordinal) ? candidate : integration + candidate;
            var paths = new Dictionary<string, (string old, string current)>(StringComparer.Ordinal);
            var comparison = new JObject();
            foreach (var batch in installed)
            {
                string id = (string)batch.GetType().GetField("Id", field).GetValue(batch);
                var sources = (string[])batch.GetType().GetField("Sources", field).GetValue(batch);
                var inputs = shared.Select(FullPath).Concat(discovered).Concat(sources.Select(FullPath))
                    .Distinct(StringComparer.Ordinal).OrderBy(path => path, StringComparer.Ordinal).ToArray();
                foreach (var path in inputs)
                {
                    if (paths.ContainsKey(path)) continue;
                    string hash = Digest(File.ReadAllBytes(path));
                    paths[path] = (path == legacy ? projected : hash, hash);
                }
                string Aggregate(bool before) => Digest(Encoding.UTF8.GetBytes(string.Join("\n",
                    inputs.Select(path => path + " " + (before ? paths[path].old : paths[path].current)))));
                var prior = (JObject)historical["revisions"][id];
                var revision = current[id];
                bool inputMatch = (string)prior["dependencies"] == Aggregate(true) && (string)revision["dependencies"] == Aggregate(false);
                bool restMatch = prior.Properties().Where(prop => prop.Name != "key" && prop.Name != "dependencies")
                    .All(prop => JToken.DeepEquals(prop.Value, revision[prop.Name]));
                comparison[id] = new JObject
                {
                    ["previous"] = prior.DeepClone(), ["current"] = revision.DeepClone(),
                    ["dependencyReconstructionMatches"] = inputMatch,
                    ["allOtherFingerprintFieldsMatch"] = restMatch,
                };
            }
            File.WriteAllText(report, comparison.ToString());
        }

        private static void CaptureCampaignAndCharacter()
        {
            var characterFiles = new HashSet<string>(StringComparer.Ordinal) { MainMenu, Pilot };
            var guides = Resources.LoadAll<SparkProAutoGuide>("SparkAutoGuides")
                .Where(guide => guide && guide.IsUsable(out _)).ToLookup(guide => guide.level);
            var rows = new List<JObject>();
            SparkUniversalConstructionEditor.WithCampaign(manager =>
            {
                foreach (int slot in manager.GetCampaignLevelIndices())
                {
                    var level = manager.GetLevel(slot);
                    if (!level) continue;
                    var layout = manager.LayoutLoader ? manager.LayoutLoader.GetAuthoredPrefab(level) : null;
                    var bindings = layout ? layout.SceneBindings : null;
                    var artwork = $"SparkAAAVisuals/PS-L{level.LevelNumber:000}/";
                    rows.Add(new JObject
                    {
                        ["level"] = level.LevelNumber,
                        ["title"] = level.DisplayName,
                        ["definition"] = AssetDatabase.GetAssetPath(level),
                        ["definitionValid"] = level.Validate(out _),
                        ["layout"] = AssetDatabase.GetAssetPath(layout),
                        ["layoutValid"] = layout && layout.LevelDefinition == level && layout.Validate(out _),
                        ["bindingsValid"] = bindings && bindings.Validate(out _),
                        ["componentCount"] = layout ? layout.GetComponentsInChildren<SparkElectronicObject>(true).Length : 0,
                        ["terminalCount"] = layout ? layout.GetComponentsInChildren<SparkTerminal>(true).Length : 0,
                        ["objectives"] = level.TargetCount,
                        ["usableObjectiveGuides"] = guides[level.LevelNumber].Count(),
                        ["resourceThumbnail"] = AssetDatabase.GetAssetPath(Resources.Load<Sprite>(artwork + "Thumbnail")),
                        ["resourceBanner"] = AssetDatabase.GetAssetPath(Resources.Load<Sprite>(artwork + "Banner")),
                    });
                }
                var rigs = manager.gameObject.scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<SparkFinalRig>(true)).ToArray();
                var rig = rigs.Single(candidate => candidate.GetComponent<SparkFinalDesignB>() != null);
                if (!SparkFinalDesignB.TryResolve(rig, out _, out string reason))
                    throw new InvalidOperationException("Character freeze requires the original rig. " + reason);
                foreach (var filter in rig.GetComponentsInChildren<MeshFilter>(true)) Add(filter.sharedMesh);
                foreach (var renderer in rig.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer is SkinnedMeshRenderer skin) Add(skin.sharedMesh);
                    foreach (var material in renderer.sharedMaterials) Add(material);
                }
                foreach (var animator in rig.GetComponentsInChildren<Animator>(true)) Add(animator.runtimeAnimatorController);
                foreach (var behaviour in rig.GetComponentsInChildren<MonoBehaviour>(true))
                    if (behaviour) Add(MonoScript.FromMonoBehaviour(behaviour));
                using var sleeve = new SerializedObject(rig.GetComponent<SparkFinalDesignB>());
                Add(sleeve.FindProperty("rubber").objectReferenceValue);

                var pivots = new JArray();
                foreach (var hand in new[] { rig.left, rig.right })
                {
                    pivots.Add(new JObject
                    {
                        ["side"] = hand.side,
                        ["visualShoulder"] = PathWithinScene(hand.shoulder),
                        ["originalShoulder"] = PathWithinScene(hand.elbowDriver.parent),
                        ["originalElbow"] = PathWithinScene(hand.elbowDriver),
                        ["originalWrist"] = PathWithinScene(hand.wristDriver),
                        ["visualHand"] = PathWithinScene(hand.hand),
                        ["thumbTip"] = PathWithinScene(hand.thumbTip),
                        ["indexTip"] = PathWithinScene(hand.indexTip),
                        ["fingerTipCount"] = hand.fingerTips?.Count(tip => tip) ?? 0,
                        ["jointCount"] = hand.joints?.Count(joint => joint != null && joint.visual) ?? 0,
                    });
                }
                File.WriteAllText(Folder + "/Original_Rig_Bindings.json", new JObject
                {
                    ["scene"] = MainMenu,
                    ["owner"] = PathWithinScene(rig.transform),
                    ["resolution"] = reason,
                    ["originalHands"] = pivots,
                }.ToString());
            });
            File.WriteAllText(Folder + "/Campaign_Audit.json", new JArray(rows.OrderBy(row => (int)row["level"])).ToString());

            // Walk only character presentation dependencies. The complete serialized MainMenu is archived separately.
            var dependencies = AssetDatabase.GetDependencies(characterFiles.Where(path => path != MainMenu).ToArray())
                .Where(path => path.StartsWith("Assets/", StringComparison.Ordinal) && File.Exists(path));
            File.WriteAllLines(Folder + "/Character_Asset_Paths.txt",
                characterFiles.Concat(dependencies).Distinct(StringComparer.Ordinal).OrderBy(path => path, StringComparer.Ordinal),
                Encoding.UTF8);

            void Add(Object asset)
            {
                string path = AssetDatabase.GetAssetPath(asset);
                if (path.StartsWith("Assets/", StringComparison.Ordinal) && File.Exists(path)) characterFiles.Add(path);
            }
        }

        private static string PathWithinScene(Transform node) =>
            !node ? "" : node.parent ? PathWithinScene(node.parent) + "/" + node.name : node.name;
    }
}
#endif
