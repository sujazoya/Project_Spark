#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using ProjectSpark.AAAArchitecture.Editor;
using AAAUI.VFX;
using ProjectSpark.AdaptiveBody;
using ProjectSpark.AutoDrawFactory;
using ProjectSpark.Gameplay;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.SparkV5.Pro.Editor;
using ProjectSpark.UnifiedEngineering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace ProjectSpark.FlyingRoboReplacement.Editor
{
    internal static class SparkFlyingRoboV5Migration
    {
        private const string Menu = "Project Spark/SUPER AI/Flying Robo/";
        private const string Package = SparkRobotPrefabAssembler.Root;
        private const string Source = "Assets/ProjectSpark/SparkV5/Pro/Generated/Spark AI.prefab";
        private const string MainMenu = "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";
        private const string Model = Package + "/Generated/Spark_FlyingRobo_Visual.prefab";
        private const string Staged = Package + "/Generated/SparkV5Pro_FlyingRobo_AUTO_STAGED.prefab";
        private const string Request = "Logs/SparkWorkbench/run.request";
        internal const string Reports = "Reports/FlyingRobo_v5";
        internal const string Replay = Reports + "/NativeToolSmoke.txt";
        private const string Receipt = Reports + "/ProductionReceipt.json";
        private const string Pending = Reports + "/PendingMigration.json";

        [Serializable]
        private sealed class Migration
        {
            public string backup, sourceHash, sceneHash, modelHash, productionHash;
        }

        [MenuItem(Menu + "ONE CLICK FULL REPLACEMENT")]
        internal static void StageAndQueue()
        {
            ProjectSpark.FinalCharacter.Editor.SparkFinalReleaseGate.RequireLegacyVisualBuilder();
            Require(!EditorApplication.isCompiling && !EditorApplication.isPlayingOrWillChangePlaymode && !File.Exists(Request),
                "Finish the active Unity verification before replacing Spark.");
            Require(!File.Exists(Receipt), "Flying Robo is active. Restore the original configuration before starting another migration.");
            VerifyCampaignBinding();
            var migration = new Migration
            {
                backup = Reports + "/Backups/" + DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmssfff'Z'"),
                sourceHash = Hash(Source), sceneHash = Hash(MainMenu)
            };
            Directory.CreateDirectory(migration.backup);
            File.Copy(Source, migration.backup + "/Spark AI.prefab.original");
            File.Copy(MainMenu, migration.backup + "/MainMenu.unity.original");
            Require(SparkRobotPrefabAssembler.BuildModel(interactive: false), "The installed mesh or rig audit failed. " + SparkRobotPrefabAssembler.LastAssemblyReport);
            migration.modelHash = Hash(Model);

            var stage = PrefabUtility.LoadPrefabContents(Source);
            try
            {
                Attach(stage);
                Require(PrefabUtility.SaveAsPrefabAsset(stage, Staged), "The staged campaign character could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(stage); }
            var saved = AssetDatabase.LoadAssetAtPath<GameObject>(Staged);
            Require(saved && saved.GetComponentInChildren<SparkFlyingRoboReadiness>(true) is { StructurallyReady: true },
                "Unity could not resolve the serialized staged wrist and tool bindings.");
            string lightingCheck = VerifyMobileLighting();
            RenderVisualPreview();
            File.WriteAllText(Reports + "/AssemblyEvidence.txt", SparkRobotPrefabAssembler.LastAssemblyReport + "\n" +
                "Verified exact MainMenu campaign prefab ownership. Staged wrist, rig and existing native tool references resolve.\n" +
                lightingCheck + "\n" +
                "Backups " + migration.backup + "\n");
            File.WriteAllText(Replay, "Queued the staged Flying Robo native-tool smoke.\n");
            File.WriteAllText(Pending, JsonUtility.ToJson(migration));
            File.WriteAllText(Request, "flying-robo-v5");
        }

        [MenuItem(Menu + "RENDER VISUAL PREVIEW")]
        internal static void RenderVisualPreview()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var draft = PrefabUtility.LoadPrefabContents(Model);
            var settings = ScriptableObject.CreateInstance<SparkAAAVisualSettings>();
            try
            {
                var sample = new MaterialPropertyBlock();
                sample.SetFloat("_VoiceLevel", .72f);
                draft.transform.Find("Body_Visuals/Face_Visor_Neutral").GetComponent<Renderer>().SetPropertyBlock(sample);
                sample.Clear();
                sample.SetFloat("_Power", .82f);
                foreach (var renderer in draft.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!renderer.name.StartsWith("Thruster_Exhaust_Light_", StringComparison.Ordinal)) continue;
                    renderer.enabled = true;
                    renderer.SetPropertyBlock(sample);
                }
                settings.background = new Color(.027f, .041f, .069f, 1f);
                settings.padding = 1.13f;
                using var studio = new SparkAAAStudio(draft, settings);
                File.WriteAllBytes(Reports + "/FlyingRobo_VisualPreview.png", studio.Capture(1100, 760, new Vector3(.15f, .16f, 1f)));
            }
            finally
            {
                Object.DestroyImmediate(settings);
                PrefabUtility.UnloadPrefabContents(draft);
            }
        }

        private static string VerifyMobileLighting()
        {
            var preview = PrefabUtility.LoadPrefabContents(Model);
            try
            {
                var renderers = preview.GetComponentsInChildren<MeshRenderer>(true);
                var shadowCasters = renderers.Where(renderer => renderer.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off).ToArray();
                var enabled = renderers.Select(renderer => renderer.enabled).ToArray();
                preview.GetComponent<SparkRobotVisualRig>().ApplyMobileArmShadowBudget();
                int remaining = shadowCasters.Count(renderer => renderer.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off);
                Require(remaining > 0 && remaining < shadowCasters.Length && renderers.Select(renderer => renderer.enabled).SequenceEqual(enabled),
                    "The Android lighting budget must retain body shadows and all visible meshes.");
                return $"Edit Mode Android lighting profile retains every renderer and reduces shadow casters from {shadowCasters.Length} to {remaining}.";
            }
            finally { PrefabUtility.UnloadPrefabContents(preview); }
        }

        private static void VerifyCampaignBinding()
        {
            SparkUniversalConstructionEditor.WithCampaign(manager =>
            {
                var roots = manager.gameObject.scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<SparkProExecutive>(true)).ToArray();
                Require(roots.Length == 1 && PrefabUtility.GetCorrespondingObjectFromSourceAtPath(roots[0], Source),
                    "MainMenu must have one Executive backed by the campaign Spark AI prefab.");
            });
        }

        private static SparkRobotVisualRig Attach(GameObject root)
        {
            var executives = root.GetComponentsInChildren<SparkProExecutive>(true);
            Require(executives.Length == 1 && root.GetComponentsInChildren<SparkV5FlightController>(true).Length == 1 &&
                !root.GetComponentInChildren<SparkRobotVisualRig>(true),
                "The campaign prefab must contain one Executive, one flight owner and no pre-existing visual migration.");
            root = executives[0].gameObject;
            var character = root.GetComponent<SparkProCharacter>();
            var flight = root.GetComponent<SparkV5FlightController>();
            var director = root.GetComponent<SparkNativeWireDirector>();
            var performer = root.GetComponent<SparkNativeWireCinematic>();
            var nativeBridge = root.GetComponent<SparkTelescopicNativeWireBridge>();
            Require(character && flight && director && performer && nativeBridge && root.GetComponent<SparkProExecutive>() &&
                root.GetComponent<SparkEngineeringControlHub>() && root.GetComponent<SparkTelescopicArms>() &&
                root.GetComponent<SparkAdaptiveBodyOrchestrator>() && root.GetComponent<SparkAutoDrawRuntime>() &&
                root.GetComponent<SparkUnifiedEngineeringCoordinator>(),
                "The Executive owner must carry the native character, flight, original hand, wire and engineering stack. " +
                $"Character={!!character}, flight={!!flight}, wire director={!!director}, performer={!!performer}, native bridge={!!nativeBridge}, " +
                $"hub={!!root.GetComponent<SparkEngineeringControlHub>()}, arms={!!root.GetComponent<SparkTelescopicArms>()}, " +
                $"adaptive={!!root.GetComponent<SparkAdaptiveBodyOrchestrator>()}, Factory={!!root.GetComponent<SparkAutoDrawRuntime>()}, " +
                $"coordinator={!!root.GetComponent<SparkUnifiedEngineeringCoordinator>()}.");
            using var serialized = new SerializedObject(character);
            var modelRoots = serialized.FindProperty("modelRoots");
            var roots = Enumerable.Range(0, modelRoots.arraySize).Select(i => modelRoots.GetArrayElementAtIndex(i).objectReferenceValue as Transform).ToArray();
            var left = character.ResolveOriginalAnchor("Wrist_L");
            var right = character.ResolveOriginalAnchor("Wrist_R");
            Require(roots.Length > 0 && roots.All(item => item && item != root.transform && item.IsChildOf(root.transform)) &&
                left && right && left != right && left.IsChildOf(roots[0]) && right.IsChildOf(roots[0]),
                "The authored original model roots and distinct first-LOD wrists are required.");

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            Require(model && model.GetComponent<SparkRobotVisualRig>() is { HasCompleteModel: true }, "The rebuilt model has incomplete geometry or pivots.");
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.scene);
            visual.transform.SetParent(root.transform, false);
            var rig = visual.GetComponent<SparkRobotVisualRig>();
            rig.FitToNativeRig(character);
            var migration = root.AddComponent<SparkRobotReplacementBridge>();
            migration.Configure(rig, left, right);
            migration.ConfigureVisibility(roots, showFlyingRobo: true);
            var readiness = root.AddComponent<SparkFlyingRoboReadiness>();
            readiness.Configure(flight, director, performer, character, nativeBridge, rig, left, right);
            Require(migration.ReadyForVisualReplacement && readiness.StructurallyReady && !visual.GetComponentInChildren<Collider>(true),
                "The replacement must bind the original hands without changing physical ownership.");
            return rig;
        }

        internal static async Task VerifyRuntime(Action<string> log)
        {
            Require(File.Exists(Pending), "No staged migration is authorized for this run.");
            var executive = Object.FindObjectsByType<SparkProExecutive>(FindObjectsSortMode.None).Single();
            var root = executive.gameObject;
            var manager = Object.FindFirstObjectByType<LevelGamePlayManager>();
            var flight = root.GetComponent<SparkV5FlightController>();
            var agent = root.GetComponent<NavMeshAgent>();
            var arms = root.GetComponent<SparkTelescopicArms>();
            var hub = root.GetComponent<SparkEngineeringControlHub>();
            var port = root.GetComponent<SparkAINativeSignalWirePort>();
            await Wait(() => executive.ActiveLevelManager == manager, "the existing Spark Live manager");
            var rig = Attach(root);
            var bridge = root.GetComponent<SparkRobotReplacementBridge>();
            int colliderCount = root.GetComponentsInChildren<Collider>(true).Length;
            foreach (var rewards in Object.FindObjectsByType<SparkLevelRewardBridge>(FindObjectsSortMode.None)) rewards.enabled = false;
            string checkpointKey = null;
            if (manager.LevelProgression)
            {
                using var progression = new SerializedObject(manager.LevelProgression);
                checkpointKey = progression.FindProperty("saveKey").stringValue;
                manager.LevelProgression.enabled = false;
            }
            string checkpoint = Checkpoint(checkpointKey);
            using var settings = new SerializedObject(manager);
            settings.FindProperty("enforceProgressionAccess").boolValue = false;
            settings.FindProperty("autoAdvanceOnCompletion").boolValue = false;
            settings.ApplyModifiedPropertiesWithoutUndo();
            int slot = manager.GetCampaignLevelIndices().Single(index => manager.GetLevel(index).LevelNumber == 1);
            Require(manager.StartLevel(slot), "Level 1 could not start in the isolated fixture.");
            await Wait(() => manager.ActiveLevel && manager.ActiveLevel.LevelNumber == 1 && port.IsConfigured, "the Level 1 native tool binding");
            Require(bridge.LegacyPresentationHidden && rig.FollowsNativeHands && agent, "The new visuals are not exclusively visible or the native mover is missing.");
            var workbench = root.GetComponent<SparkNativeWireDirector>().Workbench;
            Require(workbench, "The native tabletop navigation owner is missing.");
            Require(workbench.TryPrepare(root.GetComponent<SparkProCharacter>(), manager.LayoutLoader.ActiveLayout.transform,
                out _, out _, out string setupError), setupError);
            Vector3 landed = root.transform.position;
            executive.Ask("spark take off");
            log("Spark Live takeoff reply: " + executive.LastAnswer);
            await Wait(() => flight.IsFlying && !flight.IsMoving && flight.LastOperationSucceeded, "native takeoff and hover");
            Vector3 hover = root.transform.position;
            await Task.Delay(300);
            Require(!agent.enabled && Vector3.Distance(hover, root.transform.position) < .02f && hover.y - landed.y > .15f,
                "The original flight did not hold a stable hover with ground movement released.");
            Require(rig.ExhaustPower > .75f, "The visual exhaust did not respond to active native flight.");
            log($"PASS Stable native hover at {hover:F3}. Rise {hover.y - landed.y:F3} m.");
            executive.Ask("spark land");
            log("Spark Live landing reply: " + executive.LastAnswer);
            try { await Wait(() => !flight.IsFlying && agent.enabled && agent.isOnNavMesh, "native landing and NavMesh ownership"); }
            catch (InvalidOperationException error) { throw new InvalidOperationException(error.Message + " " + flight.FlightStatus, error); }
            log($"PASS Spark Live native takeoff, stable hover and landing. Rise {hover.y - landed.y:F3} m. Ground mover released while airborne.");
            await Wait(() => rig.ExhaustPower < .005f, "the visual exhaust to fade after native landing");
            log("PASS Exhaust activated in native flight and faded after landing.");

            Require(port.TryFindPlayerBuilder(out var builder, out string reason), reason);
            int registered = 0;
            float greatestGap = 0f;
            void Observe(SparkTerminal from, SparkTerminal to, SignalPath path)
            {
                if (!path || !manager.CircuitSystem.HasConnectionBetween(from, to) ||
                    !arms.TryGetGripPosition(SparkTelescopicArms.ManipulatorSide.Right, out var physical)) return;
                greatestGap = Mathf.Max(greatestGap, Vector3.Distance(physical, rig.RightContact.position));
                registered++;
            }
            builder.TerminalWireConnected += Observe;
            try { await SparkFlightLevel20Verification.Verify(log, "v201-level1"); }
            finally { builder.TerminalWireConnected -= Observe; }
            Require(registered == 3 && greatestGap < .065f && arms.IsRightArmResting && !hub.IsExecuting && !builder.IsDrawing &&
                manager.HasCurrentElectricalEvaluation && manager.IsCompleted && manager.SatisfiedTargetCount == 1 &&
                bridge.LegacyPresentationHidden && root.GetComponentsInChildren<Collider>(true).Length == colliderCount &&
                Checkpoint(checkpointKey) == checkpoint,
                $"Native promotion smoke failed. Registrations {registered}/3, visual grip gap {greatestGap:F4} m, official {manager.SatisfiedTargetCount}/1, Hub {hub.Phase}.");
            log($"PASS Flying Robo native-tool promotion gate. Original hand {registered}/3, visual pinch gap at most {greatestGap:F4} m, official 1/1, original arm at rest and checkpoint matched.");
        }

        internal static async Task VerifyPromoted(Action<string> log, bool sampleVoice)
        {
            var executive = Object.FindObjectsByType<SparkProExecutive>(FindObjectsSortMode.None).Single();
            var character = executive.GetComponent<SparkProCharacter>();
            await Wait(() => executive.ActiveLevelManager && character && character.GetAnchor("Wrist_R"), "the persisted campaign character");
            var bridge = executive.GetComponent<SparkRobotReplacementBridge>();
            var readiness = executive.GetComponent<SparkFlyingRoboReadiness>();
            var visual = executive.GetComponentInChildren<SparkRobotVisualRig>();
            Require(bridge && bridge.LegacyPresentationHidden && readiness && readiness.StructurallyReady && visual && visual.FollowsNativeHands,
                "MainMenu did not load the promoted visual and the original hand bindings.");
            log("PASS Fresh MainMenu Play Mode loaded the promoted Flying Robo, with one Executive and the original model renderers hidden.");
            if (!sampleVoice) return;
            executive.SetSpeakAnswers(true);
            bool requested = executive.PublishScheduledWireNarration("Flying Robo voice check. Original Spark speaking.", allowSpeech: true);
            double deadline = Time.realtimeSinceStartupAsDouble + 12;
            bool heard = false;
            while (requested && Time.realtimeSinceStartupAsDouble < deadline && !heard)
            {
                heard = character.Voice && character.Voice.isPlaying && visual.VisorVoiceLevel > .02f;
                if (!heard) await Task.Delay(20);
            }
            log(heard ? "PASS Existing synthesized speech drove the Flying Robo visor waveform during playback." :
                "Voice output was not observed through the existing provider during this replay.");
            executive.SetSpeakAnswers(false);
        }

        internal static async Task VerifyLevelTransitions(Action<string> log)
        {
            await VerifyPromoted(log, sampleVoice: true);
            var executive = Object.FindObjectsByType<SparkProExecutive>(FindObjectsSortMode.None).Single();
            var manager = executive.ActiveLevelManager;
            var port = executive.GetComponent<SparkAINativeSignalWirePort>();
            var rig = executive.GetComponentInChildren<SparkRobotVisualRig>();
            var progression = manager.LevelProgression;
            Require(progression && port, "The transition fixture requires the campaign progression and native wire port.");
            using var progressionSettings = new SerializedObject(progression);
            string key = progressionSettings.FindProperty("saveKey").stringValue;
            Require(!string.IsNullOrEmpty(key), "The campaign checkpoint key did not resolve.");
            string checkpoint = Checkpoint(key);
            progression.enabled = false;
            foreach (var rewards in Object.FindObjectsByType<SparkLevelRewardBridge>(FindObjectsSortMode.None)) rewards.enabled = false;
            using var settings = new SerializedObject(manager);
            settings.FindProperty("enforceProgressionAccess").boolValue = false;
            settings.FindProperty("autoAdvanceOnCompletion").boolValue = false;
            settings.ApplyModifiedPropertiesWithoutUndo();

            foreach (int number in new[] { 2, 91, 2 })
            {
                int slot = manager.GetCampaignLevelIndices().Single(index => manager.GetLevel(index).LevelNumber == number);
                var definition = manager.GetLevel(slot);
                var prefab = manager.LayoutLoader.GetAuthoredPrefab(definition);
                Require(prefab && manager.StartLevel(slot), $"The authored Level {number} did not start.");
                await Wait(() => manager.ActiveLevel == definition && manager.LayoutLoader.ActiveSourcePrefab == prefab &&
                    port.TryFindPlayerBuilder(out var builder, out _) && builder.Circuit == manager.CircuitSystem,
                    $"the Level {number} layout and native circuit bindings");
                Require(Object.FindObjectsByType<SparkProExecutive>(FindObjectsSortMode.None).Single() == executive &&
                    executive.ActiveLevelManager == manager && executive.GetComponentInChildren<SparkRobotVisualRig>() == rig &&
                    rig.FollowsNativeHands && Checkpoint(key) == checkpoint,
                    $"Level {number} did not preserve the Executive, original hands and campaign checkpoint.");
                log($"PASS Level {number} loaded {prefab.name} through the campaign manager. Original Executive, Flying Robo rig and native player-tool ownership retained. Checkpoint matched.");
            }
        }

        internal static bool TryFinish()
        {
            if (!File.Exists(Pending) || !File.Exists(Replay)) return false;
            string evidence = File.ReadAllText(Replay);
            if (!evidence.Contains("Returned to Edit Mode.", StringComparison.Ordinal)) return false;
            var migration = JsonUtility.FromJson<Migration>(File.ReadAllText(Pending));
            File.Delete(Pending);
            if (!evidence.Contains("PASS Flying Robo native-tool promotion gate.", StringComparison.Ordinal) ||
                evidence.Contains("FAIL ", StringComparison.Ordinal))
            {
                File.AppendAllText(Replay, "Promotion withheld. The original campaign prefab remains active.\n");
                return true;
            }
            string backup = migration.backup + "/Spark AI.prefab.original";
            bool attemptedSave = false;
            try
            {
                Require(Hash(backup) == migration.sourceHash && Hash(Source) == migration.sourceHash &&
                    Hash(MainMenu) == migration.sceneHash && Hash(Model) == migration.modelHash,
                    "A backed-up source or validated model changed during verification.");
                VerifyCampaignBinding();
                var original = PrefabUtility.LoadPrefabContents(Source);
                try
                {
                    Attach(original);
                    attemptedSave = true;
                    Require(PrefabUtility.SaveAsPrefabAsset(original, Source), "Unity did not save the approved visual migration.");
                }
                finally { PrefabUtility.UnloadPrefabContents(original); }
                VerifyCampaignBinding();
                var imported = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
                Require(imported && imported.GetComponentInChildren<SparkFlyingRoboReadiness>(true) is { StructurallyReady: true } &&
                    Hash(MainMenu) == migration.sceneHash, "The promoted asset did not preserve the validated scene binding.");
                migration.productionHash = Hash(Source);
                File.WriteAllText(Receipt, JsonUtility.ToJson(migration, true));
            }
            catch (Exception error)
            {
                if (attemptedSave)
                {
                    File.Copy(backup, Source, overwrite: true);
                    AssetDatabase.ImportAsset(Source, ImportAssetOptions.ForceSynchronousImport);
                    File.Delete(Receipt);
                    File.AppendAllText(Replay, "The exact campaign backup was restored after promotion validation failed.\n");
                }
                File.AppendAllText(Replay, "FAIL Promotion " + error.Message + "\n");
                Debug.LogException(error);
                return true;
            }
            File.AppendAllText(Replay, "PASS Production promotion saved to " + Source + ". MainMenu scene bytes unchanged.\n");
            return true;
        }

        [MenuItem(Menu + "RESTORE ORIGINAL SPARK")]
        internal static void RestoreOriginal()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && File.Exists(Receipt),
                "Restore requires a completed promotion receipt and an idle Editor.");
            var migration = JsonUtility.FromJson<Migration>(File.ReadAllText(Receipt));
            string backup = migration.backup + "/Spark AI.prefab.original";
            Require(Hash(Source) == migration.productionHash && Hash(backup) == migration.sourceHash,
                "The promoted asset or backup changed. Preserve the current asset for review before restoring.");
            VerifyCampaignBinding();
            byte[] promoted = File.ReadAllBytes(Source);
            string sceneHash = Hash(MainMenu);
            try
            {
                File.Copy(backup, Source, overwrite: true);
                AssetDatabase.ImportAsset(Source, ImportAssetOptions.ForceSynchronousImport);
                var original = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
                Require(original && original.GetComponentsInChildren<SparkProExecutive>(true).Length == 1 &&
                    !original.GetComponentInChildren<SparkRobotReplacementBridge>(true) &&
                    Hash(Source) == migration.sourceHash && Hash(MainMenu) == sceneHash,
                    "Unity did not resolve the restored original Spark with its MainMenu scene intact.");
                VerifyCampaignBinding();
                File.Move(Receipt, migration.backup + "/RestoredReceipt.json");
            }
            catch
            {
                File.WriteAllBytes(Source, promoted);
                AssetDatabase.ImportAsset(Source, ImportAssetOptions.ForceSynchronousImport);
                throw;
            }
            Debug.Log("[Flying Robo] Restored and validated the exact original campaign prefab. MainMenu bindings retained.");
        }

        private static string Checkpoint(string key) => key != null && PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;
        private static string Hash(string path)
        {
            using var algorithm = SHA256.Create();
            using var input = File.OpenRead(path);
            return BitConverter.ToString(algorithm.ComputeHash(input));
        }

        private static async Task Wait(Func<bool> ready, string description)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (!ready() && watch.Elapsed.TotalSeconds < 50) await Task.Delay(30);
            Require(ready(), "Timed out waiting for " + description + ".");
        }

        private static void Require(bool valid, string message)
        {
            if (!valid) throw new InvalidOperationException(message);
        }
    }
}
#endif
