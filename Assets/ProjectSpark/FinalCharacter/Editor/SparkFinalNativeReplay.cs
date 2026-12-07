#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using TMPro;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.SparkV5.Pro.Editor;
using ProjectSpark.Gameplay;
using ProjectSpark.Measurement;
using ProjectSpark.Circuit;
using Object = UnityEngine.Object;

namespace ProjectSpark.FinalCharacter.Editor
{
    [InitializeOnLoad]
    internal static partial class SparkFinalNativeReplay
    {
        private const string Pilot = "Assets/ProjectSpark/FinalCharacter/Generated/Spark Final Pilot.prefab";
        private const string MainMenu = "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";
        private const string Laboratory = "Assets/Spark_Final_Animation_Test.unity";
        private const string Request = "Logs/SparkFinalNativeReplay.request";
        private const string Key = "ProjectSpark.FinalCharacter.NativeReplay";
        private const string Output = "Reports/Spark_Final_Character/Final_Certification";
        private static double nextPoll;
        [Serializable] private sealed class SceneSession { public SceneSetup[] scenes; }

        static SparkFinalNativeReplay()
        {
            EditorApplication.update += Poll;
            EditorApplication.playModeStateChanged += StateChanged;
        }

        private static async Task VerifyProduction(SparkProExecutive executive, string directory, Action<string> log)
        {
            var initial = CheckCharacter(executive, "saved MainMenu startup");
            bool designBInstalled = initial.TryGetComponent<SparkFinalDesignB>(out var sleeves) && sleeves.isActiveAndEnabled;
            await CheckSleeves(initial, "saved MainMenu startup");
            var manager = executive.ActiveLevelManager;
            string checkpointKey = manager.LevelProgression ?
                new SerializedObject(manager.LevelProgression).FindProperty("saveKey")?.stringValue : null;
            string SavedProgress() => string.IsNullOrEmpty(checkpointKey) || !PlayerPrefs.HasKey(checkpointKey)
                ? null : PlayerPrefs.GetString(checkpointKey);
            string saved = SavedProgress();
            Isolate(manager);
            CapturePosition(directory, "Production-startup", initial.face.display.bounds.center,
                initial.face.display.transform.forward, initial.visualRoot.up, .94f, .11f);
            foreach (int level in new[] { 1, 12, 21, 100, 21, 1 })
            {
                int slot = manager.GetCampaignLevelIndices().Single(index => manager.GetLevel(index).LevelNumber == level);
                if (!manager.StartLevel(slot)) throw new InvalidOperationException("Authored level could not load: " + level);
                await Ready(() => manager.ActiveLevel && manager.ActiveLevel.LevelNumber == level &&
                    manager.LayoutLoader.ActiveBindings && manager.HasCurrentElectricalEvaluation, "Level " + level);
                if (CheckCharacter(executive, "Level " + level) != initial)
                    throw new InvalidOperationException("Level loading replaced the production character.");
                await CheckSleeves(initial, "Level " + level);
                if (level is 21 or 100)
                    CapturePosition(directory, "Production-level-" + level, initial.face.display.bounds.center,
                        initial.face.display.transform.forward, initial.visualRoot.up, 1.32f, .17f);
            }

            var reload = EditorSceneManager.LoadSceneAsyncInPlayMode(MainMenu, new LoadSceneParameters(LoadSceneMode.Single));
            await Ready(() => reload.isDone && SceneManager.GetActiveScene().path == MainMenu, "MainMenu reload");
            SparkProExecutive restarted = null;
            await Ready(() =>
            {
                restarted = Object.FindObjectsByType<SparkProExecutive>(FindObjectsSortMode.None).SingleOrDefault();
                return restarted && restarted.ActiveLevelManager && restarted.GetComponent<SparkFinalRig>();
            }, "restarted Spark");
            Isolate(restarted.ActiveLevelManager);
            var reloaded = CheckCharacter(restarted, "MainMenu reload");
            await CheckSleeves(reloaded, "MainMenu reload");
            if (designBInstalled) await VerifyDesignBQuality(reloaded, log);
            CapturePosition(directory, "Production-reloaded", reloaded.face.display.bounds.center,
                reloaded.face.display.transform.forward, reloaded.visualRoot.up, 1.15f, .14f);
            if (SavedProgress() != saved) throw new InvalidOperationException("The production replay changed the campaign checkpoint.");
            log("PASS campaign checkpoint preserved through level changes and MainMenu reload.");
            var voice = reloaded.character.Voice;
            if (!voice || !voice.isActiveAndEnabled || voice.gameObject.scene != reloaded.gameObject.scene)
                throw new InvalidOperationException("The reloaded character has no initialized native AudioSource.");
            log("PASS native AudioSource initialized on the reloaded character.");
            var missingScripts = SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Select(node => (Node: node, Count: GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject)))
                .Where(row => row.Count > 0).ToArray();
            log($"Editor stability: {missingScripts.Sum(row => row.Count)} missing script slots in the reloaded scene, " +
                $"{missingScripts.Where(row => row.Node.gameObject.activeInHierarchy).Sum(row => row.Count)} on active objects.");
            File.WriteAllLines(Path.Combine(directory, "MissingScripts.tsv"),
                missingScripts.Select(row => $"{row.Node.gameObject.activeInHierarchy}\t{row.Count}\t{Hierarchy(row.Node)}")
                    .Prepend("Active in hierarchy\tMissing script slots\tGameObject hierarchy"));
            using var allocations = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 96);
            int firstFrame = Time.frameCount;
            long startingHeap = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            await Ready(() => Time.frameCount >= firstFrame + 96, "96-frame Editor allocation sample");
            long finishedHeap = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            var samples = allocations.Valid ? allocations.ToArray().Select(value => value.Value).ToArray() : Array.Empty<long>();
            log(samples.Length == 0 ? "Editor stability: allocation counter unavailable." :
                $"Editor stability: {samples.Length} post-reload frames; global managed allocation avg {samples.Average():F0} B/frame, " +
                $"max {samples.Max()} B/frame; managed heap delta {finishedHeap - startingHeap} B.");

            static string Hierarchy(Transform node) => node.parent ? Hierarchy(node.parent) + "/" + node.name : node.name;

            async Task CheckSleeves(SparkFinalRig rig, string stage)
            {
                if (!designBInstalled) return;
                var adapter = rig.GetComponent<SparkFinalDesignB>();
                if (!adapter || !adapter.isActiveAndEnabled)
                    throw new InvalidOperationException("Design B configuration missing after " + stage);
                await WaitForFlight(() => adapter.Left && adapter.Right && adapter.Left.IsValid && adapter.Right.IsValid,
                    "Design B sleeves after " + stage, 12f);
                if (rig.GetComponentsInChildren<ProjectSpark.DesignB.SparkDesignBBellows>(true).Length != 2)
                    throw new InvalidOperationException("Unexpected sleeve count after " + stage);
                log("PASS Design B after " + stage + ". Both sleeves bound to the original character.");
            }

            SparkFinalRig CheckCharacter(SparkProExecutive candidate, string stage)
            {
                var actors = Object.FindObjectsByType<SparkProExecutive>(FindObjectsSortMode.None);
                var rig = candidate.GetComponent<SparkFinalRig>();
                if (actors.Length != 1 || !rig || !rig.face || !rig.face.display || !rig.face.display.enabled ||
                    candidate.GetComponentsInChildren<ProjectSpark.FlyingRoboReplacement.SparkRobotVisualRig>(true).Length != 0 ||
                    rig.visualRoot.GetComponentsInChildren<Transform>(true).Count(t => t.name is "Hand.L" or "Hand.R") != 2 ||
                    !rig.left.palmCalibrated || !rig.right.palmCalibrated || !rig.nativeArms || !rig.nativeArms.BindRig())
                    throw new InvalidOperationException("The saved scene has a missing or duplicate production rig at " + stage);
                var visor = rig.face.display.GetComponent<MeshFilter>();
                if (!visor || !visor.sharedMesh || visor.sharedMesh.vertexCount != 825 || !rig.face.display.sharedMaterial ||
                    AssetDatabase.GetAssetPath(visor.sharedMesh) != "Assets/ProjectSpark/FinalCharacter/Generated/FaceSurface.asset" ||
                    rig.face.display.sharedMaterial.shader.name != "ProjectSpark/Final/DigitalFace")
                    throw new InvalidOperationException("The reviewed visor mesh or material was replaced at " + stage);
                log("PASS " + stage + ": one gameplay owner, one final visor, two original calibrated palms, no Flying Robo visual branch.");
                return rig;
            }

            static void Isolate(LevelGamePlayManager level)
            {
                if (level.LevelProgression) level.LevelProgression.enabled = false;
                foreach (var bridge in Object.FindObjectsByType<SparkLevelRewardBridge>(FindObjectsSortMode.None)) bridge.enabled = false;
                var configuration = new SerializedObject(level);
                configuration.FindProperty("enforceProgressionAccess").boolValue = false;
                configuration.FindProperty("autoAdvanceOnCompletion").boolValue = false;
                configuration.ApplyModifiedPropertiesWithoutUndo();
            }

            static async Task Ready(Func<bool> predicate, string stage)
            {
                var timer = System.Diagnostics.Stopwatch.StartNew();
                while (!predicate())
                {
                    if (!Application.isPlaying || timer.Elapsed.TotalSeconds > 45) throw new TimeoutException(stage);
                    await Task.Delay(25);
                }
            }
        }

        [MenuItem("Project Spark/Final Character/16 Replay authored Level 21 with final pilot")]
        private static void Wire() => Enter("wire21");

        [MenuItem("Project Spark/Final Character/17 Replay native stock with final pilot")]
        private static void Stock() => Enter("stock12");

        [MenuItem("Project Spark/Final Character/20 Verify live meter cues with final pilot")]
        private static void Meter() => Enter("meter21");

        [MenuItem("Project Spark/Final Character/21 Replay physical probes on Level 21")]
        private static void Probes() => Enter("probe21");

        [MenuItem("Project Spark/Final Character/22 Cancel physical probe custody on Level 21")]
        private static void CancelProbes() => Enter("probe21cancel");

        [MenuItem("Project Spark/Final Character/23 Interrupt active physical measurement on Level 21")]
        private static void InterruptProbes() => Enter("probe21interrupt");

        [MenuItem("Project Spark/Final Character/24 Verify unpacked MainMenu character")]
        private static void Unpacked() => Enter("unpacked");

        [MenuItem("Project Spark/Final Character/25 Verify native connector extraction on Level 21")]
        private static void Extraction() => Enter("extract21");

        [MenuItem("Project Spark/Final Character/28 Verify production character across levels")]
        private static void Production() => Enter("production");

        [MenuItem("Project Spark/Final Character/29 Verify cooperative native hands")]
        private static void Cooperative() => Enter("cooperative");

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) return;
            var request = File.ReadAllText(Request).Trim();
            if (request == "migrate-main")
            {
                File.Delete(Request);
                SparkFinalProjectMigration.ApplyMainMenuVisual();
                return;
            }
            if (request == "maintain")
            {
                File.Delete(Request);
                SparkFinalValidation.MaintainActiveCharacter();
                return;
            }
            if (request is not ("wire21" or "commands21" or "stock12" or "cancel12" or "meter21" or "probe21" or "probe21cancel" or "probe21interrupt" or "probe21review" or "unpacked" or "extract21" or "production" or "cooperative" or "film-wire" or "film-stock" or "hardening-before" or "hardening-after" or "idle-hover" or "continuous-thrust" or "player-recovery" or "frame-pacing" or "frame-pacing120" or "design-b" or "design-b-visual" or "design-b-grip-shot" or "face21")) return;
            File.Delete(Request);
            try { Enter(request); }
            catch (Exception e)
            {
                string report = Path.Combine(Output, $"Native_{request}_Rejected_{DateTime.Now:yyyyMMdd_HHmmss_fff}");
                Directory.CreateDirectory(report);
                File.WriteAllText(Path.Combine(report, "Verification.txt"), "FAIL before Play Mode: " + e.Message);
                File.WriteAllText(Path.Combine(Output, "Latest_Native_" + request + ".txt"), report);
                Debug.LogException(e);
            }
        }

        private static void Enter(string request)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
            if (request == "design-b")
            {
                EditorApplication.ExecuteMenuItem("Project Spark/Design B/02 - Geometry Self-Test (Edit Mode)");
                EditorApplication.ExecuteMenuItem("Project Spark/Design B/05 - Advanced Geometry Self-Test");
            }
            bool useOpenMainMenu = SceneManager.sceneCount == 1 && SceneManager.GetActiveScene().path == MainMenu;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isDirty || useOpenMainMenu) continue;
                if (scene.path != Laboratory)
                    throw new InvalidOperationException("Save the open scene before running the isolated native replay: " + scene.path);
                string backup = Path.Combine(Output, "Backups", "Before_Native_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
                Directory.CreateDirectory(backup);
                File.Copy(Laboratory, Path.Combine(backup, "Spark_Final_Animation_Test.unity.bak"));
                if (!EditorSceneManager.SaveScene(scene))
                    throw new IOException("Could not save the current isolated laboratory.");
            }
            var asset = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenu);
            if (!asset) throw new InvalidOperationException("The authored MainMenu is unavailable.");
            string report = Path.Combine(Output, $"Native_{request}_{DateTime.Now:yyyyMMdd_HHmmss_fff}");
            Directory.CreateDirectory(report);
            SessionState.SetString(Key + ".mode", request);
            SessionState.SetString(Key + ".report", report);
            SessionState.SetString(Key + ".scene", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) ?? "");
            SessionState.SetString(Key + ".digest", Digest(MainMenu));
            SessionState.SetString(Key + ".returnPath", SceneManager.GetActiveScene().path);
            SessionState.SetString(Key + ".workspace", useOpenMainMenu ? "" :
                JsonUtility.ToJson(new SceneSession { scenes = EditorSceneManager.GetSceneManagerSetup() }));
            File.WriteAllText(Path.Combine(report, "Verification.txt"), "Requested isolated gameplay replay of " + request + Environment.NewLine);
            if (!useOpenMainMenu) EditorSceneManager.OpenScene(MainMenu, OpenSceneMode.Single);
            // The certification digest and the Play Mode fixture must use the same saved scene.
            EditorSceneManager.playModeStartScene = asset;
            EditorApplication.delayCall += EditorApplication.EnterPlaymode;
        }

        private static string Digest(string path)
        {
            using var hasher = SHA256.Create();
            return Convert.ToBase64String(hasher.ComputeHash(File.ReadAllBytes(path)));
        }

        private static async void StateChanged(PlayModeStateChange state)
        {
            var request = SessionState.GetString(Key + ".mode", "");
            if (request.Length == 0) return;
            var directory = SessionState.GetString(Key + ".report", "");
            void Log(string line) => File.AppendAllText(Path.Combine(directory, "Verification.txt"), line + Environment.NewLine);
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(Key + ".scene", ""));
                var workspace = SessionState.GetString(Key + ".workspace", "");
                var previous = workspace.Length == 0 ? null : JsonUtility.FromJson<SceneSession>(workspace);
                var returnPath = SessionState.GetString(Key + ".returnPath", "");
                SessionState.EraseString(Key + ".mode");
                Log(Digest(MainMenu) == SessionState.GetString(Key + ".digest", "") ?
                    "PASS MainMenu serialized bytes preserved." : "FAIL MainMenu serialized bytes changed.");
                Log("Returned to Edit Mode.");
                File.WriteAllText(Path.Combine(Output, "Latest_Native_" + request + ".txt"), directory);
                if (previous?.scenes?.Length > 0)
                    EditorApplication.delayCall += () => EditorSceneManager.RestoreSceneManagerSetup(previous.scenes);
                else if (!string.IsNullOrEmpty(returnPath) && returnPath != MainMenu)
                    EditorApplication.delayCall += () => EditorSceneManager.OpenScene(returnPath, OpenSceneMode.Single);
                return;
            }
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            bool previousBackground = Application.runInBackground;
            try
            {
                Application.runInBackground = true;
                if (SceneManager.GetActiveScene().path != MainMenu) throw new InvalidOperationException("Expected the authored gameplay scene.");
                Log("Saved MainMenu gameplay replay · " + request);
                var timer = System.Diagnostics.Stopwatch.StartNew();
                SparkProExecutive executive;
                do
                {
                    var options = Object.FindObjectsByType<SparkProExecutive>(FindObjectsSortMode.None);
                    if (options.Length > 1) throw new InvalidOperationException("Ambiguous live Spark executive.");
                    executive = options.SingleOrDefault();
                    if (executive && executive.ActiveLevelManager && executive.GetComponent<SparkProCharacter>().GetAnchor("Wrist_R")) break;
                    if (timer.Elapsed.TotalSeconds > 35) throw new TimeoutException("Gameplay character did not bind its authored original drivers.");
                    await Task.Delay(30);
                } while (Application.isPlaying);
                if (!Application.isPlaying || !executive) throw new InvalidOperationException("Isolated replay was interrupted.");
                if (request is "design-b" or "design-b-visual")
                {
                    await VerifyDesignB(executive, Log, fixedShots: request == "design-b-visual");
                    return;
                }
                if (request == "design-b-grip-shot")
                {
                    await RecordDesignBGrip(executive, directory, Log);
                    return;
                }
                if (request == "unpacked")
                {
                    VerifyUnpacked(executive, directory, Log);
                    return;
                }
                if (request == "production")
                {
                    await VerifyProduction(executive, directory, Log);
                    return;
                }
                if (request == "idle-hover")
                {
                    await VerifyIdleHover(executive, directory, Log);
                    return;
                }
                if (request is "frame-pacing" or "frame-pacing120")
                {
                    await SparkProductionProfile.RunFramePacing(executive, directory, Log, request == "frame-pacing120" ? 120 : 21);
                    return;
                }
                if (request is "hardening-before" or "hardening-after")
                {
                    await SparkProductionProfile.Run(executive, directory, Log, request == "hardening-after");
                    return;
                }
                if (request == "cooperative")
                {
                    var cooperativeRig = executive.GetComponent<SparkFinalRig>();
                    var shoulderCenter = (cooperativeRig.VisibleShoulder(cooperativeRig.left) + cooperativeRig.VisibleShoulder(cooperativeRig.right)) * .5f;
                    CapturePosition(directory, "Original-shoulder-collars", shoulderCenter,
                        cooperativeRig.face.display.transform.forward, cooperativeRig.visualRoot.up, 1.18f, .11f);
                    using var recording = new ReviewRecording(cooperativeRig, directory, "Cooperative-native", () =>
                        (cooperativeRig.VisibleShoulder(cooperativeRig.left) + cooperativeRig.VisibleShoulder(cooperativeRig.right) +
                         cooperativeRig.left.hand.position + cooperativeRig.right.hand.position) * .25f, 1.50f, .30f);
                    await SparkCooperativeHandVerification.Run(executive, directory, Log);
                    return;
                }
                var rig = Bind(executive);
                if (!SparkFinalValidation.Check(rig, false)) throw new InvalidOperationException("Final pilot rig mapping failed.");
                await Task.Delay(250);
                if (request == "continuous-thrust")
                {
                    // Measure quiet hover separately from the normal Joker showcase replay.
                    bool previousLivingIdle = rig.livingIdleEnabled;
                    rig.livingIdleEnabled = false;
                    try
                    {
                        await WaitForFlight(() => Mathf.Abs(rig.IdleHoverLift) < .00001f,
                            "quiet grounded pose before thrust capture", 5f);
                        using var gameView = new SparkNativeCableVisualCapture.MotionRecording("Continuous thrust",
                            Path.Combine(directory, "Continuous-thrust-gameplay"), capFrameRate: true);
                        await VerifyHoverFlight(executive, rig, Log);
                    }
                    finally
                    {
                        if (rig) rig.livingIdleEnabled = previousLivingIdle;
                    }
                    return;
                }
                if (request is "face21" or "meter21" or "probe21" or "probe21cancel" or "probe21interrupt" or "probe21review")
                {
                    await VerifyMeter(executive, rig, directory, Log, request);
                    return;
                }
                var performer = executive.GetComponent<SparkNativeWireCinematic>();
                if (!performer) throw new InvalidOperationException("Native hand performer unavailable.");
                Log("PASS final visual rig bound to the current gameplay executive, original hand driver and active native performer.");
                bool verifyPlayerRecovery = request == "player-recovery";
                using var player = verifyPlayerRecovery ? new RecoveryPlayerInput() : null;
                if (player != null) await VerifyIdleFramePacing(rig, Log);
                using var gameRecording = verifyPlayerRecovery ? new SparkNativeCableVisualCapture.MotionRecording("Player recovery",
                    Path.Combine(directory, "Player-hover-and-recovery"), capFrameRate: true) : null;
                using var film = request is "film-wire" or "film-stock" ? new ReviewRecording(rig, directory,
                    request == "film-wire" ? "Hover-to-native-work" : "Native-placement", () =>
                    {
                        Vector3 grip = (rig.right.indexTip.position + rig.right.thumbTip.position) * .5f;
                        return rig.NativeOwnsArm(false) ? grip : rig.face.display.bounds.center - rig.visualRoot.up * .20f;
                    }, 1.45f, .55f) : null;
                if (request is "film-wire" or "player-recovery") await VerifyHoverFlight(executive, rig, Log, player);
                var replay = request is "wire21" or "commands21" or "extract21" or "film-wire" or "player-recovery" ? SparkWorkstationVerification.Verify(21, Log, forge: true,
                    afterVerified: request is "commands21" or "extract21" or "film-wire" or "player-recovery" ?
                        () => VerifyExtraction(executive, performer, rig, directory, Log, player) : null,
                    canonicalCommands: request == "commands21",
                    playerBuild: player != null ? () => player.BuildReviewedLevel(executive, Log) : null) :
                    SparkFlightLevel20Verification.Verify(Log, request switch
                    {
                        "cancel12" => "v304-field-cancel12",
                        "film-stock" => "v212-stock12",
                        _ => "v304-field12"
                    });
                var stages = new HashSet<SparkNativeWireCinematic.CableStage>();
                var cues = new HashSet<SparkFinalFace.Activity>();
                int nativeSamples = 0, blocked = 0, alignedSamples = 0;
                var designB = rig.GetComponent<SparkFinalDesignB>();
                int sleeveSamples = 0, sleeveFallbacks = 0, sleeveFrame = -1;
                float maxGrip = 0f, maxEndpoint = 0f;
                while (!replay.IsCompleted)
                {
                    if (!Application.isPlaying) throw new InvalidOperationException("Exited Play Mode before the native replay settled.");
                    var arm = rig.right;
                    if (performer.IsPerforming && rig.NativeOwnsArm(false) && arm.sampleValid && arm.sampleOwnedByNativeDriver)
                    {
                        nativeSamples++;
                        if (designB && designB.isActiveAndEnabled && sleeveFrame != Time.frameCount)
                        {
                            sleeveFrame = Time.frameCount;
                            sleeveSamples++;
                            if (!designB.Right || !designB.Right.IsValid || !designB.Right.SleeveRenderer.enabled)
                                sleeveFallbacks++;
                        }
                        if (request == "film-wire") RequireActivePlume(executive.GetComponent<SparkV5FlightController>());
                        if (rig.IdleHoverOffset.sqrMagnitude > .0000001f)
                            throw new InvalidOperationException("Hover was still applied during native wire custody.");
                        maxGrip = Mathf.Max(maxGrip, arm.gripError);
                        maxEndpoint = Mathf.Max(maxEndpoint, arm.endpointError);
                        var stage = performer.Stage;
                        if (arm.clearanceBlocked || arm.capacityExceeded)
                        {
                            blocked++;
                            if (blocked <= 18)
                            {
                                var solve = arm.latestSolve;
                                Log($"Visual obstruction {stage}: {arm.activeLinks} links; collider " +
                                    $"{(solve.obstacle ? solve.obstacle.name : "none resolved")}; " +
                                    $"self {solve.selfContacts}; other arm {solve.otherArmContacts}; " +
                                    $"trial {solve.trialLinks} links over {solve.targetDistance:F4} m; error {solve.trialError:F4} m.");
                            }
                        }
                        cues.Add(rig.face.RenderedActivity);
                        if (stage == SparkNativeWireCinematic.CableStage.Inserting && !arm.clearanceBlocked && arm.gripError <= .012f)
                            alignedSamples++;
                        if (stages.Add(stage))
                        {
                            Log($"Visible phase {stage}: {arm.activeLinks} links; grip gap {arm.gripError:F4} m; " +
                                $"endpoint gap {arm.endpointError:F4} m; blocked {arm.clearanceBlocked}.");
                            if (stages.Count <= 12) Capture(rig, directory, stage.ToString());
                        }
                    }
                    await Task.Delay(22);
                }
                await replay;
                await Task.Delay(150);
                cues.Add(rig.face.RenderedActivity);
                Log("Final face observed native activities: " + string.Join(", ", cues.OrderBy(cue => cue)));
                Log($"Native-owner samples {nativeSamples}; final visual blocked samples {blocked}; " +
                    $"worst visual grip {maxGrip:F4} m, endpoint {maxEndpoint:F4} m; visually aligned insertion samples {alignedSamples}.");
                if (designB && designB.isActiveAndEnabled)
                    Log($"Design B native-owner samples {sleeveSamples}; sleeve fallback samples {sleeveFallbacks}.");
                Log(nativeSamples > 0 && blocked == 0 && (request != "wire21" || alignedSamples > 0) ?
                    "PASS final visual original hand followed the verified native operation." :
                    "FAIL visual acceptance remains open for the completed native operation.");
                Capture(rig, directory, "Restored");
            }
            catch (Exception error) { Log("FAIL " + error); Debug.LogException(error); }
            finally
            {
                Application.runInBackground = previousBackground;
                if (Application.isPlaying) EditorApplication.ExitPlaymode();
            }
        }

        private static async Task VerifyExtraction(SparkProExecutive executive, SparkNativeWireCinematic performer,
            SparkFinalRig rig, string directory, Action<string> log, RecoveryPlayerInput player = null)
        {
            var manager = executive.ActiveLevelManager;
            var circuit = manager.CircuitSystem;
            var director = executive.GetComponent<SparkNativeWireDirector>();
            var hub = executive.GetComponent<SparkEngineeringControlHub>();
            var port = executive.GetComponent<SparkAINativeSignalWirePort>();
            var operatorPort = executive.GetComponent<SparkEngineeringDeviceOperator>();
            var root = manager.LayoutLoader.ActiveLayout.transform;
            if (!manager.LayoutLoader.ActiveBindings.TryGetComponent("PowerSupply_01", out var component) ||
                component is not SparkPowerSupply supply || !operatorPort ||
                !operatorPort.IsolateInterruptedReplacement(supply, root) || supply.IsOutputActive)
                throw new InvalidOperationException("The native device operator could not isolate the workbench.");
            if (!director || !hub || !port || !port.ResolvedPlayerBuilder)
                throw new InvalidOperationException("Native player wire ownership is absent.");
            var tool = port.ResolvedPlayerBuilder;
            bool playerInputMode = tool.ExternalInputControl;
            ulong id = port.LastAIConnectionId;
            if (!circuit.TryGetConnection(id, out var link) || !tool.NativePathManager.TryGetPath(id, out var path))
                throw new InvalidOperationException("The completed native wire has no exact path binding.");
            int countA = circuit.GetConnectionCount(link.A), countB = circuit.GetConnectionCount(link.B);
            var before = Ids();
            var installedShape = path.GetRenderPoints();
            string start = "undo last AI wire", cancel = "cancel wire";
            if (player != null)
            {
                await WaitForFlight(() => hub.Mode == SparkEngineeringControlHub.OperatingMode.Manual,
                    "Automatic build returned the player's Manual preference", 6f);
                log("PASS Completed player build restored Manual after the automatically selected Automatic mode.");
                await player.Open();
            }
            await Run(player != null ? SparkNativeWireCinematic.CableStage.PreGrip : SparkNativeWireCinematic.CableStage.Prepare);
            await Run(SparkNativeWireCinematic.CableStage.Extracting);
            if (player != null) await Run(null);
            else await RecordExtraction();
            if (!Ids().SequenceEqual(before.Where(connection => connection != id)) ||
                circuit.GetConnectionCount(link.A) != countA - 1 || circuit.GetConnectionCount(link.B) != countB - 1 ||
                path && path.gameObject.activeInHierarchy)
                throw new InvalidOperationException("The exact wire or terminal occupancy diverged from the native circuit after extraction.");
            log("PASS native disconnection, terminal occupancy and every unrelated circuit connection after same-cable transport.");
            log("PASS wire.undo | the canonical Live command extracted the exact installed AI wire with both terminal occupancies and all unrelated connections verified.");
            if (!manager.LayoutLoader.ActiveBindings.TryResolveLivePair(manager.LayoutLoader.ActiveLayout,
                    "LCD_Terminal_B", "C_STORE_Output", out var from, out var to, out var pairError) || !link.Connects(from, to))
                throw new InvalidOperationException("Reconnection requires the original authored Level 21 pair. " + pairError);
            if (player != null)
            {
                int revision = hub.WiringOperationRevision;
                await player.Click("Suggest a wire");
                if (hub.Mode != SparkEngineeringControlHub.OperatingMode.Manual || hub.WiringOperationRevision != revision)
                    throw new InvalidOperationException("The player suggestion did not return its scoped Assisted mode.");
                log("PASS The mouse-driven Suggest a wire action selected Assisted for the proposal and restored Manual.");
            }
            else
            {
                executive.Ask("spark assisted mode");
                executive.Ask("spark suggest next wire");
            }
            if (hub.PendingStep != "LCD_Terminal_B -> C_STORE_Output")
                throw new InvalidOperationException("Assisted review did not resolve the extracted pair: " + executive.LastAnswer);
            if (player != null)
            {
                await player.Click("Connect one proposed wire");
                await player.Click("Confirm");
                if (hub.Mode != SparkEngineeringControlHub.OperatingMode.Assisted || !hub.IsExecuting)
                    throw new InvalidOperationException("The player confirmation did not borrow Assisted for the native reconnection.");
            }
            else executive.Ask("spark approve suggested wire");
            if (!hub.IsExecuting) throw new InvalidOperationException("Spark Live refused the reviewed reconnection: " + executive.LastAnswer);
            await WaitForDirector(waitForHub: true);
            if (player != null)
                await WaitForFlight(() => hub.Mode == SparkEngineeringControlHub.OperatingMode.Manual,
                    "reviewed reconnection returned the player's Manual preference", 6f);
            ulong reconnected = port.LastAIConnectionId;
            if (reconnected == 0 || reconnected == id || !circuit.TryGetConnection(reconnected, out var restored) ||
                !restored.Connects(from, to) || !tool.NativePathManager.TryGetPath(reconnected, out path) ||
                !Ids().Where(connection => connection != reconnected).SequenceEqual(before.Where(connection => connection != id)) ||
                circuit.GetConnectionCount(link.A) != countA || circuit.GetConnectionCount(link.B) != countB)
                throw new InvalidOperationException("Native reconnection did not restore the original terminal occupancy.");
            log("PASS the original-hand Wire Tool reconnected the same authored pair with a fresh native connection ID.");
            id = reconnected;
            before = Ids();
            installedShape = path.GetRenderPoints();
            await Run(SparkNativeWireCinematic.CableStage.Storing);
            if (!Ids().SequenceEqual(before.Where(connection => connection != id)) ||
                circuit.GetConnectionCount(link.A) != countA - 1 || circuit.GetConnectionCount(link.B) != countB - 1)
                throw new InvalidOperationException("Cancellation after disconnection left an inconsistent circuit.");
            log("PASS cancellation during native transport finished safe return with only the extracted connection removed.");
            if (player != null)
            {
                await player.Close();
                await VerifyWholeIdle(rig, log, airborne: false, seconds: 3f);
            }

            async Task WaitForDirector(Action observe = null, bool waitForHub = false)
            {
                var timer = System.Diagnostics.Stopwatch.StartNew();
                bool Active() => director.IsBusy || waitForHub && hub.IsExecuting;
                while (Active() && Application.isPlaying && timer.Elapsed.TotalSeconds < 75)
                {
                    observe?.Invoke();
                    await Task.Delay(12);
                }
                if (Active() || tool.ExternalInputControl != playerInputMode || !rig.nativeArms.AreOriginalArmsResting)
                    throw new InvalidOperationException("The native action did not restore player input and original-arm rest. " +
                        director.LastStatus + " " + rig.nativeArms.LastError);
            }

            ulong[] Ids()
            {
                var result = new List<SparkCircuitConnection>();
                circuit.CopyConnections(result);
                return result.Select(c => c.Id).OrderBy(id => id).ToArray();
            }

            async Task RecordExtraction()
            {
                var cameraObject = new GameObject("Extraction recording camera");
                var camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                var frames = new RenderTexture(960, 540, 24);
                string output = Path.Combine(directory, "Native-connector-extraction");
                SparkNativeCableVisualCapture.MotionRecording video = null;
                try
                {
                    frames.Create();
                    if (Camera.main) camera.CopyFrom(Camera.main);
                    camera.targetTexture = frames;
                    camera.fieldOfView = 42f;
                    camera.nearClipPlane = .02f;
                    camera.enabled = true;
                    PositionCamera();
                    try { video = new SparkNativeCableVisualCapture.MotionRecording("Native extraction", output, frames); }
                    catch (Exception error) { log("Recorder could not start: " + error.Message); }
                    EditorApplication.update += PositionCamera;
                    await Run(null);
                }
                finally
                {
                    EditorApplication.update -= PositionCamera;
                    try { video?.Dispose(); }
                    finally
                    {
                        Object.Destroy(cameraObject);
                        frames.Release();
                        Object.Destroy(frames);
                    }
                }
                if (File.Exists(output + ".mp4"))
                    log("Recorded continuous native extraction to " + Path.GetFileName(output) + ".mp4.");

                void PositionCamera()
                {
                    if (!camera || !rig || !link.B) return;
                    var up = rig.transform.up;
                    var front = rig.face.display.transform.forward;
                    var grip = (rig.right.indexTip.position + rig.right.thumbTip.position) * .5f;
                    var focus = Vector3.Lerp(link.B.transform.position, grip, .27f);
                    var position = focus + front * .82f + up * .66f + rig.transform.right * .27f;
                    camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position, up));
                }
            }

            async Task Run(SparkNativeWireCinematic.CableStage? cancelAt)
            {
                bool sent = false, sawStorage = false;
                Task playerCancel = null;
                Vector3 storageStart = default;
                var stages = new HashSet<SparkNativeWireCinematic.CableStage>();
                void Observe()
                {
                    var stage = performer.Stage;
                    if (!sawStorage && stage == SparkNativeWireCinematic.CableStage.Storing && path &&
                        path.gameObject.activeInHierarchy && !circuit.HasConnection(id))
                    {
                        sawStorage = true;
                        storageStart = path.PreviewPoint;
                    }
                    bool moved = stage switch
                    {
                        SparkNativeWireCinematic.CableStage.Extracting => path && path.HasPreview &&
                            Vector3.Distance(path.PreviewPoint, installedShape[^1]) > .002f,
                        SparkNativeWireCinematic.CableStage.Storing => sawStorage && path && path.HasPreview &&
                            Vector3.Distance(path.PreviewPoint, storageStart) > .002f,
                        _ => true
                    };
                    if (cancelAt.HasValue && !sent && stage == cancelAt && moved)
                    {
                        sent = true;
                        if (player != null) playerCancel = player.Click("Cancel", immediate: true);
                        else executive.Ask(cancel);
                    }
                    if (!cancelAt.HasValue && stages.Add(stage) && stage is SparkNativeWireCinematic.CableStage.GripClosure or
                        SparkNativeWireCinematic.CableStage.Extracting or SparkNativeWireCinematic.CableStage.Storing)
                        Capture(rig, directory, "Extraction-" + stage);
                }
                performer.StageChanged += Observe;
                try
                {
                    if (player != null)
                    {
                        await player.Click("Undo last AI wire");
                        if (director.IsBusy) throw new InvalidOperationException("Undo started before the player confirmed it.");
                        await player.Click("Confirm");
                    }
                    else executive.Ask(start);
                    if (!director.IsBusy) throw new InvalidOperationException("Spark Live did not start extraction: " + director.LastStatus);
                    await WaitForDirector(Observe);
                    if (playerCancel != null) await playerCancel;
                    log("Extraction result: " + director.LastStatus);
                    if (cancelAt.HasValue && cancelAt != SparkNativeWireCinematic.CableStage.Storing)
                    {
                        if (!sent || !path || !path.gameObject.activeInHierarchy || !Ids().SequenceEqual(before) ||
                            !path.GetRenderPoints().SequenceEqual(installedShape))
                            throw new InvalidOperationException("Cancellation did not preserve the original completed wire and circuit.");
                        log("PASS cancellation at " + cancelAt + " preserved the same installed wire and the circuit.");
                    }
                    else if (!sawStorage || performer.LastError != null || !performer.Succeeded || cancelAt.HasValue && !sent)
                        throw new InvalidOperationException("Native extraction did not complete with the same cable still visible during transport.");
                }
                finally { performer.StageChanged -= Observe; }
            }
        }

        private static void VerifyUnpacked(SparkProExecutive executive, string directory, Action<string> log)
        {
            var character = executive.GetComponent<SparkProCharacter>();
            var arms = executive.GetComponent<SparkTelescopicArms>();
            if (!character || !arms || !arms.BindRig() || !arms.AreOriginalArmsResting)
                throw new InvalidOperationException("The unpacked character lost its original native hand rig.");
            foreach (var side in new[] { "L", "R" })
                foreach (var joint in new[] { "Shoulder_", "Elbow_", "Wrist_" })
                    if (!character.ResolveOriginalAnchor(joint + side))
                        throw new InvalidOperationException("Missing original joint " + joint + side);
            var visual = Object.FindObjectsByType<ProjectSpark.FlyingRoboReplacement.SparkRobotVisualRig>(FindObjectsSortMode.None)
                .Single(candidate => candidate.transform.IsChildOf(executive.transform));
            if (!visual.HasCompleteModel || !visual.HasNativeBindings)
                throw new InvalidOperationException("The live visual model lost its original-hand bindings.");
            var body = visual.transform.Find("Body_Visuals");
            var face = body ? body.Find("Face_Visor_Neutral") : null;
            if (!face || !face.TryGetComponent(out Renderer visor) || !visor.enabled || visor.forceRenderingOff)
                throw new InvalidOperationException("The active visor was lost during cleanup.");
            if (body.childCount != 11)
                throw new InvalidOperationException($"The saved, cleaned MainMenu has 11 body children; this replay loaded {body.childCount}.");
            log($"PASS one unpacked gameplay Spark, all six original arm joints, both native hand bindings and the live visor. Body children: {body.childCount}.");
            Vector3 position = visual.transform.position;
            Vector3 front = Vector3.ProjectOnPlane(visor.bounds.center - position, visual.transform.up).normalized;
            if (front.sqrMagnitude < .5f) front = visual.transform.forward;
            CapturePosition(directory, "Unpacked-Spark", visor.bounds.center - visual.transform.up * .05f,
                front, visual.transform.up, 1.35f, .22f);
        }

        private static async Task VerifyMeter(SparkProExecutive executive, SparkFinalRig rig, string directory,
            Action<string> log, string replay)
        {
            bool physical = replay is not ("meter21" or "face21");
            bool review = replay == "probe21review";
            bool cancelAfterPickup = replay == "probe21cancel", cancelOnReading = replay == "probe21interrupt";
            var manager = executive.ActiveLevelManager;
            string checkpointKey = null;
            if (manager.LevelProgression)
            {
                checkpointKey = new SerializedObject(manager.LevelProgression).FindProperty("saveKey").stringValue;
                manager.LevelProgression.enabled = false;
            }
            string Campaign() => string.IsNullOrEmpty(checkpointKey) || !PlayerPrefs.HasKey(checkpointKey) ?
                null : PlayerPrefs.GetString(checkpointKey);
            var before = Campaign();
            foreach (var rewards in Object.FindObjectsByType<SparkLevelRewardBridge>(FindObjectsSortMode.None))
                rewards.enabled = false;
            var configuration = new SerializedObject(manager);
            configuration.FindProperty("enforceProgressionAccess").boolValue = false;
            configuration.FindProperty("autoAdvanceOnCompletion").boolValue = false;
            configuration.ApplyModifiedPropertiesWithoutUndo();
            int slot = manager.GetCampaignLevelIndices().Single(i => manager.GetLevel(i).LevelNumber == 21);
            if (!manager.StartLevel(slot)) throw new InvalidOperationException("Authored Level 21 did not load.");
            await Wait(() => manager.ActiveLevel && manager.ActiveLevel.LevelNumber == 21 &&
                manager.LayoutLoader.ActiveBindings && manager.HasCurrentElectricalEvaluation, "current authored electrical evaluation");
            var meter = Object.FindObjectsByType<SparkMultimeter>(FindObjectsSortMode.None)
                .Single(m => m.gameObject.scene == manager.gameObject.scene);
            var measurement = new SerializedObject(meter).FindProperty("measurementSystem").objectReferenceValue as SparkMeasurementSystem;
            if (!measurement) throw new InvalidOperationException("The live multimeter has no authoritative measurement provider.");
            if (!manager.LayoutLoader.ActiveBindings.TryGetTerminal("Battery_positive", out var positive) || !positive)
                throw new InvalidOperationException("The authored supply terminal is unavailable.");
            int topology = manager.CircuitSystem.TopologyVersion;
            ulong[] beforeConnections = ConnectionIds();
            var priorMode = meter.Mode;
            var priorPower = meter.IsPowered;
            try
            {
                meter.SetPower(false);
                meter.SetPower(true);
                meter.SetMode(SparkMultimeterMode.VoltageDC);
                await Wait(() => meter.CurrentReading.State == SparkMultimeterDisplayState.Open &&
                    rig.face.RenderedActivity == SparkFinalFace.Activity.MeasurementRejected, "actual open-probe readout in the visor");
                log("PASS native open probes displayed the meter's actual rejected reading cue.");
                if (replay == "face21") CaptureVisor("Meter-open");
                else Capture(rig, directory, "Meter-open");
                if (replay == "face21")
                {
                    var hub = executive.GetComponent<SparkEngineeringControlHub>();
                    if (hub.GetNexusConstructionPlan(out _))
                        throw new InvalidOperationException("The rejection fixture requires an unapproved Level 21 revision.");
                    using var player = new RecoveryPlayerInput();
                    await player.Open();
                    var mode = hub.Mode;
                    int operation = hub.WiringOperationRevision;
                    await player.Click("Automatic");
                    await Wait(() => rig.face.RenderedActivity == SparkFinalFace.Activity.AwaitingConfirmation,
                        "visor confirmation expression from the native review dialog");
                    if (hub.IsExecuting || hub.Mode != mode || hub.WiringOperationRevision != operation)
                        throw new InvalidOperationException("The review changed engineering state before confirmation.");
                    CaptureVisor("Confirmation");
                    await player.Click("Back");
                    await Wait(() => rig.face.RenderedActivity == SparkFinalFace.Activity.Cancelled,
                        "visor cancellation expression from the Back button");
                    CaptureVisor("Cancelled");
                    await player.Click("Build level");
                    await Wait(() => rig.face.RenderedActivity == SparkFinalFace.Activity.Blocked,
                        "visor failure expression from the missing reviewed plan");
                    CaptureVisor("Blocked");
                    if (hub.IsExecuting || hub.Mode != mode || hub.WiringOperationRevision != operation ||
                        manager.CircuitSystem.TopologyVersion != topology || !ConnectionIds().SequenceEqual(beforeConnections))
                        throw new InvalidOperationException("The refused command changed state, circuit or mode.");
                    log("PASS ordinary Game View controls rendered native confirmation, Back cancellation and unauthorized-build refusal. Mode, operation revision and circuit preserved.");
                    await player.Close();
                }
                if (physical)
                {
                    if (!manager.LayoutLoader.ActiveBindings.TryGetTerminal("Battery_negative", out var negative) || !negative)
                        throw new InvalidOperationException("The authored supply return is unavailable.");
                    var probes = Object.FindObjectsByType<SparkMultimeterProbe>(FindObjectsSortMode.None).Where(p => p.Meter == meter).ToArray();
                    var black = probes.Single(p => p.ProbeColor == SparkMultimeterProbeColor.Black);
                    var red = probes.Single(p => p.ProbeColor == SparkMultimeterProbeColor.Red);
                    var performer = executive.gameObject.AddComponent<SparkFinalProbeHandling>();
                    using var film = review ? new ReviewRecording(rig, directory, "Physical-probes", () =>
                    {
                        Vector3 separation = red.transform.position - black.transform.position;
                        return separation.sqrMagnitude < .65f ? Vector3.Lerp(red.transform.position, black.transform.position, .42f) : red.transform.position;
                    }, 1.12f, .57f) : null;
                    Vector3 blackRest = black.transform.position, redRest = red.transform.position;
                    int shot = 0;
                    bool expectedCancellationStage = false, cancellationObserved = false;
                    Task<bool> voiceEvidence = null;
                    AudioClip clipBefore = rig.character.Voice ? rig.character.Voice.clip : null;
                    try
                    {
                        await performer.Measure(black, red, negative, positive, reading =>
                            reading.Valid && reading.Stable && !reading.Negative && reading.Value >= 4.8f && reading.Value <= 5.2f,
                            phase => { log(phase); Capture(rig, directory, $"Probe-{++shot:D2}"); },
                            () =>
                            {
                                if (!cancelAfterPickup) return;
                                expectedCancellationStage = true;
                                performer.RequestCancel();
                            }, reading =>
                            {
                                log("Visor at the native reading: " + rig.face.RenderedActivity + ".");
                                Capture(rig, directory, "Meter-native-reading");
                                if (review) voiceEvidence = ObserveNarration(executive, rig, clipBefore, reading.Text, directory, log);
                                if (!cancelOnReading) return;
                                if (red.ConnectedTerminal != positive || black.ConnectedTerminal != negative || !reading.Stable)
                                    throw new InvalidOperationException("Interruption requires a stable reading with both physical contacts active.");
                                expectedCancellationStage = true;
                                performer.RequestCancel();
                            }, review ? rejected =>
                            {
                                if (rejected.Valid || rejected.State != SparkMultimeterDisplayState.Open)
                                    throw new InvalidOperationException("The meter accepted a physically incomplete measurement.");
                                log("PASS the native meter rejected the red probe held short while the black probe remained connected.");
                                Capture(rig, directory, "Meter-physical-miss");
                            } : null);
                    }
                    catch (OperationCanceledException) when (expectedCancellationStage) { cancellationObserved = true; }
                    if ((cancelAfterPickup || cancelOnReading) && !cancellationObserved)
                        throw new InvalidOperationException("Probe cancellation was not observed at the requested stage.");
                    if (black.ConnectedTerminal || red.ConnectedTerminal || !ConnectionIds().SequenceEqual(beforeConnections) || Campaign() != before)
                        throw new InvalidOperationException("Probe replay left a native connection or changed the campaign checkpoint.");
                    if (Vector3.Distance(blackRest, black.transform.position) > .009f || Vector3.Distance(redRest, red.transform.position) > .009f)
                        throw new InvalidOperationException("Probe return exceeded 9 mm from authored storage.");
                    log(replay switch
                    {
                        "probe21cancel" => "PASS cancellation during dual custody returned both actual probes within 9 mm of storage and preserved the circuit and checkpoint.",
                        "probe21interrupt" => "PASS interruption while measuring with both probes in native contact returned both probes to storage and restored open contacts.",
                        _ => "PASS stable positive native probe measurement and open storage recovery preserved circuit connections and the campaign checkpoint."
                    });
                    if (review && (voiceEvidence == null || !await voiceEvidence))
                        log("OPEN measured narration did not produce verified non-silent PCM during this run.");
                    return;
                }
                var result = measurement.TryMeasureTerminal(positive, SparkMeasurementType.Voltage, out var reading);
                if (!result.Succeeded || !reading.Valid || reading.Value < 4.8f || reading.Value > 5.2f)
                    throw new InvalidOperationException("Authoritative 5 V source measurement failed. " + reading.Reason);
                await Wait(() => rig.face.RenderedActivity == SparkFinalFace.Activity.Measuring, "authoritative measurement cue");
                log($"PASS visor consumed the measurement system's verified {reading.Value:F3} {reading.Unit} reading.");
                if (replay == "face21") CaptureVisor("Meter-reading");
                else Capture(rig, directory, "Meter-reading");
                if (topology != manager.CircuitSystem.TopologyVersion || Campaign() != before)
                    throw new InvalidOperationException("The measurement changed campaign progression or circuit topology.");
                log("PASS native measurement and visor readback preserved topology and campaign checkpoint.");
            }
            finally
            {
                if (physical)
                    log($"Physical replay preserved circuit connection IDs {ConnectionIds().SequenceEqual(beforeConnections)}; campaign checkpoint preserved {Campaign() == before}.");
                if (meter)
                {
                    meter.SetMode(priorMode);
                    meter.SetPower(priorPower);
                }
            }

            void CaptureVisor(string name)
            {
                var visor = rig.face.display;
                CapturePosition(directory, name, visor.bounds.center, visor.transform.forward, rig.transform.up, 1.05f, .02f);
            }

            ulong[] ConnectionIds()
            {
                var connections = new List<SparkCircuitConnection>();
                manager.CircuitSystem.CopyConnections(connections);
                return connections.Select(connection => connection.Id).OrderBy(id => id).ToArray();
            }

            static async Task Wait(Func<bool> ready, string label)
            {
                var timeout = System.Diagnostics.Stopwatch.StartNew();
                while (!ready())
                {
                    if (!Application.isPlaying || timeout.Elapsed.TotalSeconds > 20) throw new TimeoutException(label);
                    await Task.Delay(25);
                }
            }
        }

        private static async Task<bool> ObserveNarration(SparkProExecutive executive, SparkFinalRig rig, AudioClip previous,
            string reading, string directory, Action<string> log)
        {
            if (!executive.LastAnswer.Contains(reading)) return false;
            var source = rig.character.Voice;
            var samples = new float[512];
            float deadline = Time.realtimeSinceStartup + 16f;
            while (source && Application.isPlaying && Time.realtimeSinceStartup < deadline)
            {
                if (source.isPlaying && source.clip && source.clip != previous && !source.mute &&
                    source.volume > 0f && !AudioListener.pause && executive.SampleVoice(samples) > .003f)
                {
                    var clip = source.clip;
                    var pcm = new float[clip.samples * clip.channels];
                    if (!clip.GetData(pcm, 0)) return false;
                    using var file = new BinaryWriter(File.Create(Path.Combine(directory, "Measured-narration.wav")));
                    var ascii = System.Text.Encoding.ASCII;
                    file.Write(ascii.GetBytes("RIFF"));
                    file.Write(36 + pcm.Length * sizeof(short));
                    file.Write(ascii.GetBytes("WAVEfmt "));
                    file.Write(16);
                    file.Write((short)1);
                    file.Write((short)clip.channels);
                    file.Write(clip.frequency);
                    file.Write(clip.frequency * clip.channels * sizeof(short));
                    file.Write((short)(clip.channels * sizeof(short)));
                    file.Write((short)16);
                    file.Write(ascii.GetBytes("data"));
                    file.Write(pcm.Length * sizeof(short));
                    foreach (float sample in pcm) file.Write((short)Mathf.RoundToInt(Mathf.Clamp(sample, -1f, 1f) * short.MaxValue));
                    log($"PASS Spark's live AudioSource played non-silent narration of {reading}. Captured {clip.length:F2} s of the played clip.");
                    return true;
                }
                await Task.Delay(22);
            }
            return false;
        }

        private static async Task VerifyIdleHover(SparkProExecutive executive, string directory, Action<string> log)
        {
            var rig = executive.GetComponent<SparkFinalRig>();
            var flight = executive.GetComponent<SparkV5FlightController>();
            if (!rig || !rig.character || !rig.face || !flight || !rig.nativeArms || !rig.nativeArms.AreOriginalArmsResting)
                throw new InvalidOperationException("The saved production hover rig and original hands are unavailable.");
            var character = rig.character;
            var manager = executive.ActiveLevelManager;
            float startupDeadline = Time.unscaledTime + 30f;
            while (!manager.ActiveLevel || !manager.HasCurrentElectricalEvaluation)
            {
                if (!Application.isPlaying || Time.unscaledTime >= startupDeadline)
                    throw new InvalidOperationException("The saved MainMenu never finished loading the idle workbench.");
                await Task.Delay(30);
            }
            var arms = new[] { rig.left, rig.right };
            int topology = manager.CircuitSystem.TopologyVersion;
            if (flight.IsFlying || flight.IsMoving)
                throw new InvalidOperationException("The saved MainMenu did not start grounded.");
            RequireActivePlume(flight);
            character.SetState(SparkState.Idle);
            await WaitForFlight(() => rig.HasStableRestPose && arms.All(arm => arm.sampleValid && arm.activeLinks == 2),
                "grounded original hand pose", 5f);
            float previousTimeScale = Time.timeScale;
            try
            {
                Time.timeScale = 0f;
                for (int frame = 0; frame < 10; frame++)
                {
                    int previousFrame = Time.frameCount;
                    await WaitForFlight(() => Time.frameCount != previousFrame, "paused display frame", 2f);
                    if (arms.Any(arm => !arm.sampleValid || arm.activeLinks != 2 || arm.maximumJointChange > 45f))
                        throw new InvalidOperationException("Pausing the level changed the original resting arm chain.");
                    RequireActivePlume(flight);
                }
            }
            finally { Time.timeScale = previousTimeScale; }
            log("PASS The level pause preserved the two-link shoulder pose and visible thrust for both original hands.");
            if (!flight.RequestTakeoff(out string reason)) throw new InvalidOperationException(reason);
            await WaitForFlight(() => flight.IsFlying && !flight.IsMoving && flight.LastOperationSucceeded, "takeoff", 20f);
            await WaitForFlight(() => rig.HasStableRestPose, "shared shell and original-hand hover pose", 5f);
            await Task.Delay(1100);
            var plume = flight.VisualPlume;
            var visor = rig.face.display.transform;
            if (!plume || !plume.enabled || plume.sharedMaterial.shader.name != "ProjectSpark/Spark Flight Plasma")
                throw new InvalidOperationException("The authored nozzle did not produce a continuous URP plume.");

            foreach (int rate in new[] { 30, 60 })
            {
                var shellStart = rig.face.display.bounds.center;
                var rootStart = executive.transform.position;
                var rootHeading = executive.transform.rotation;
                var facing = visor.rotation;
                var palms = arms.Select(arm => arm.hand.rotation).ToArray();
                var wrists = arms.Select(arm => arm.hand.position - shellStart).ToArray();
                var fingers = arms.Select(arm => arm.joints.Select(j => j.visual.localRotation).ToArray()).ToArray();
                int linkChanges = arms.Sum(arm => arm.topologyChanges);
                float low = float.PositiveInfinity, high = float.NegativeInfinity, minThrust = 1f, maxThrust = 0f;
                float rootDrift = 0f, rootTurn = 0f, shellDrift = 0f, orientationChange = 0f, palmChange = 0f, fingerChange = 0f;
                float wristDrift = 0f, seam = 0f, fixedLengthError = 0f, thrustStep = 0f, previousThrust = flight.VisualThrust;
                int blockedSamples = 0, unlockedSamples = 0, samples = 0;
                var target = shellStart - Vector3.up * .36f;
                using (var film = new ReviewRecording(rig, directory, $"Idle-hover-{rate}fps", () => target,
                    2.80f, .12f, capFrameRate: true, fixedView: true, frameRate: rate))
                {
                    int firstFrame = Time.frameCount;
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    int lastFrame = firstFrame;
                    while (Time.frameCount - firstFrame < rate * 32 + 2)
                    {
                        await Task.Yield();
                        if (Time.frameCount == lastFrame) continue;
                        lastFrame = Time.frameCount;
                        if (watch.Elapsed.TotalSeconds > 135)
                            throw new TimeoutException($"Unity did not encode the required {rate} FPS hover duration.");
                        if (!Application.isPlaying || !flight.IsFlying || flight.IsMoving ||
                            !rig.nativeArms.AreOriginalArmsResting || !plume.enabled || plume.forceRenderingOff)
                            throw new InvalidOperationException("Airborne idle, visible exhaust or original resting hands were interrupted.");

                        Vector3 shell = rig.face.display.bounds.center;
                        rootDrift = Mathf.Max(rootDrift, Vector3.Distance(executive.transform.position, rootStart));
                        rootTurn = Mathf.Max(rootTurn, Quaternion.Angle(executive.transform.rotation, rootHeading));
                        shellDrift = Mathf.Max(shellDrift, Vector3.ProjectOnPlane(shell - shellStart, Vector3.up).magnitude);
                        orientationChange = Mathf.Max(orientationChange, Quaternion.Angle(facing, visor.rotation));
                        if (!rig.HasStableRestPose && unlockedSamples++ == 0)
                            log($"Hover pose released in {character.State}, focus {character.VisualFocusTarget?.name}, warning {character.WarningActive}.");
                        low = Mathf.Min(low, rig.IdleHoverLift);
                        high = Mathf.Max(high, rig.IdleHoverLift);
                        float thrust = flight.VisualThrust;
                        minThrust = Mathf.Min(minThrust, thrust);
                        maxThrust = Mathf.Max(maxThrust, thrust);
                        thrustStep = Mathf.Max(thrustStep, Mathf.Abs(previousThrust - thrust));
                        previousThrust = thrust;
                        if (Vector3.Dot(plume.transform.forward, Vector3.down) < .9995f ||
                            plume.transform.position.y >= shell.y || plume.bounds.size.y < rig.IdleModelHeight * .35f)
                            throw new InvalidOperationException("The plume lost its downward direction, nozzle position or full length.");

                        for (int side = 0; side < arms.Length; side++)
                        {
                            var arm = arms[side];
                            if (!arm.sampleValid || arm.capacityExceeded || arm.clearanceBlocked || arm.solver == null)
                            {
                                blockedSamples++;
                                continue;
                            }
                            var joints = arm.solver.Best;
                            seam = Mathf.Max(seam, Vector3.Distance(joints[0], rig.VisibleShoulder(arm)));
                            float pitch = arm.pitch * Mathf.Abs(rig.visualRoot.lossyScale.x);
                            for (int i = 0; i < arm.activeLinks; i++)
                                fixedLengthError = Mathf.Max(fixedLengthError, Mathf.Abs(Vector3.Distance(joints[i], joints[i + 1]) - pitch));
                            wristDrift = Mathf.Max(wristDrift, Vector3.Distance(wrists[side], arm.hand.position - shell));
                            palmChange = Mathf.Max(palmChange, Quaternion.Angle(palms[side], arm.hand.rotation));
                            for (int i = 0; i < arm.joints.Length; i++)
                                fingerChange = Mathf.Max(fingerChange, Quaternion.Angle(fingers[side][i], arm.joints[i].visual.localRotation));
                        }
                        samples++;
                    }
                    float height = rig.IdleModelHeight;
                    int rendered = Time.frameCount - firstFrame;
                    float observed = rendered / (float)watch.Elapsed.TotalSeconds;
                    int countChanges = arms.Sum(arm => arm.topologyChanges) - linkChanges;
                    string metrics = $"{rendered} rendered updates, {samples} pose samples, {observed:F1} average wall-clock FPS; " +
                        $"root drift {rootDrift:F6} m, root turn {rootTurn:F3}°, shell XZ {shellDrift:F6} m, orientation {orientationChange:F3}°, " +
                        $"lift {low:F4} to {high:F4} m, wrist drift {wristDrift:F6} m, palm {palmChange:F3}°, fingers {fingerChange:F3}°, " +
                        $"shoulder gap {seam:F6} m, fixed link error {fixedLengthError:F6} m, link changes {countChanges}, " +
                        $"thrust {minThrust:F3} to {maxThrust:F3}, largest step {thrustStep:F4}, blocked arm samples {blockedSamples}, unlocked pose samples {unlockedSamples}.";
                    if (rootDrift > .0001f || rootTurn > .05f || shellDrift > .0001f || orientationChange > .08f ||
                        low > -.014f * height || high < .014f * height || high - low > .034f * height ||
                        minThrust < .60f || maxThrust > .81f || thrustStep > .018f ||
                        countChanges != 0 || blockedSamples != 0 || unlockedSamples != 0 || seam > .0005f || fixedLengthError > .0005f ||
                        wristDrift > .0003f || palmChange > .10f || fingerChange > .10f || samples < rate * 31)
                        throw new InvalidOperationException($"{rate} FPS airborne hover exceeded tolerances. {metrics}");
                    log($"PASS {rate} FPS continuous airborne hover. {metrics}");
                }
            }
            CapturePosition(directory, "Airborne-nozzle", rig.face.display.bounds.center - Vector3.up * .34f,
                visor.forward, Vector3.up, 2.15f, .10f);
            VerifyIdleSampleRates(rig.IdleModelHeight, log);
            if (!flight.RequestLanding(out reason)) throw new InvalidOperationException(reason);
            await WaitForFlight(() => !flight.IsFlying && !flight.IsMoving && flight.LastOperationSucceeded, "landing", 25f);
            RequireActivePlume(flight);
            log("PASS The native flight controller landed with the downward plume still running.");
            await WaitForFlight(() => rig.HasStableRestPose, "settled pose after landing", 5f);
            var shoulderDriver = character.ResolveOriginalAnchor("Shoulder_R");
            Quaternion restShoulder = shoulderDriver.localRotation;
            Vector3 restPalm = rig.body.InverseTransformPoint(rig.right.hand.position);
            character.SetState(SparkState.Teaching);
            character.PlayGesture(SparkGesture.Explain, 1.65f);
            float gestureDeadline = Time.unscaledTime + 1.4f;
            float teachingMotion = 0f, palmTravel = 0f;
            while (Time.unscaledTime < gestureDeadline)
            {
                teachingMotion = Mathf.Max(teachingMotion, Quaternion.Angle(restShoulder, shoulderDriver.localRotation));
                palmTravel = Mathf.Max(palmTravel, Vector3.Distance(restPalm, rig.body.InverseTransformPoint(rig.right.hand.position)));
                await Task.Delay(32);
            }
            if (teachingMotion < 7f || palmTravel < .008f)
                throw new InvalidOperationException($"The timed teaching gesture moved the driver {teachingMotion:F2}° and visible palm {palmTravel:F3} m ({character.State}).");
            await Task.Delay(1000);
            if (character.State is not (SparkState.Idle or SparkState.Waiting) || !character.HasRelaxedHands ||
                Quaternion.Angle(restShoulder, shoulderDriver.localRotation) > 1f || manager.CircuitSystem.TopologyVersion != topology)
                throw new InvalidOperationException("The timed gesture did not settle back to its original resting pose.");
            log($"PASS The timed teaching gesture moved the visible palm {palmTravel:F3} m and returned to idle with the original hands relaxed. Circuit topology was preserved.");
        }

        private static void VerifyIdleSampleRates(float height, Action<string> log)
        {
            foreach (int rate in new[] { 30, 60, 120 })
            {
                int frames = (int)Math.Round(SparkFinalRig.IdleHoverPeriod * rate);
                var start = SparkFinalRig.SampleIdle(0, height);
                var last = start;
                float maxVelocity = 0f;
                for (int frame = 1; frame <= frames; frame++)
                {
                    var sample = SparkFinalRig.SampleIdle(frame / (double)rate, height);
                    maxVelocity = Mathf.Max(maxVelocity, Vector3.Distance(sample.offset, last.offset) * rate);
                    last = sample;
                }
                if (Vector3.Distance(last.offset, start.offset) > .00001f || maxVelocity > .055f * height)
                    throw new InvalidOperationException($"Idle loop discontinuity at {rate} Hz sampling.");
            }
            log("PASS The same runtime curve closed without jumps at 30, 60 and 120 Hz sampling. This check samples the pose curve independent of Editor render throughput.");
        }

        private static async Task VerifyHoverFlight(SparkProExecutive executive, SparkFinalRig rig, Action<string> log,
            RecoveryPlayerInput player = null)
        {
            var flight = executive.GetComponent<SparkV5FlightController>();
            var character = rig.character;
            character.SetState(SparkState.Idle);
            var camera = Camera.main;
            if (!camera) throw new InvalidOperationException("The production gameplay camera is unavailable.");
            var manager = executive.ActiveLevelManager;
            await WaitForFlight(() => manager && manager.ActiveLevel && manager.HasCurrentElectricalEvaluation,
                "production level readiness", 20f);
            int topology = manager.CircuitSystem.TopologyVersion;
            var initialPosition = executive.transform.position;
            if (flight.IsFlying) throw new InvalidOperationException("The production robot did not begin grounded.");
            int samples = 0;
            float minimum = 1f, maximum = 0f;
            await VerifyGroundedRest("startup");
            if (player != null) await player.FlightCard("Take off");
            else if (!flight.RequestTakeoff(out string reason)) throw new InvalidOperationException(reason);
            await WaitForFlight(() => flight.IsFlying && !flight.IsMoving && flight.LastOperationSucceeded,
                "takeoff and visible plume", 20f, Observe);
            float hoverUntil = Time.realtimeSinceStartup + 5f;
            await WaitForFlight(() => Time.realtimeSinceStartup >= hoverUntil, "sustained airborne thrust", 8f, Observe);
            if (player != null)
            {
                await VerifyWholeIdle(rig, log, airborne: true, seconds: 8f);
                await player.FlightCard("Land");
            }
            else if (!flight.RequestLanding(out string reason)) throw new InvalidOperationException(reason);
            await WaitForFlight(() => !flight.IsFlying && !flight.IsMoving && flight.LastOperationSucceeded &&
                Mathf.Abs(rig.IdleHoverLift) < .0001f, "landing and return to rest", 25f, Observe);
            await VerifyGroundedRest("after landing");
            if (player != null) await player.Close();
            if (Vector3.Distance(initialPosition, executive.transform.position) > .006f)
                throw new InvalidOperationException("Native landing did not return Spark to its original work position.");
            if (!rig.nativeArms.AreOriginalArmsResting || manager.CircuitSystem.TopologyVersion != topology)
                throw new InvalidOperationException("Flight changed original-hand rest or the circuit topology.");
            if (maximum < .68f) throw new InvalidOperationException("The plume did not increase with flight demand.");
            log($"PASS Continuous thrust stayed visible throughout grounded idle, takeoff, hover and landing across {samples} frames. Intensity {minimum:F3}–{maximum:F3}. Circuit topology preserved.");

            void Observe()
            {
                RequireActivePlume(flight);
                minimum = Mathf.Min(minimum, flight.VisualThrust);
                maximum = Mathf.Max(maximum, flight.VisualThrust);
                samples++;
            }

            async Task VerifyGroundedRest(string phase)
            {
                await WaitForFlight(() => rig.HasStableRestPose &&
                    Mathf.Abs(flight.VisualThrust - SparkV5FlightController.GroundedVisualThrust) < .005f,
                    "settled grounded rest " + phase, 6f, Observe);
                Vector3 shell = rig.body.position, right = rig.right.hand.position, left = rig.left.hand.position;
                Vector3 cameraPosition = camera.transform.position;
                Quaternion heading = rig.body.rotation, viewpoint = camera.transform.rotation;
                Vector2 screen = camera.WorldToScreenPoint(rig.face.display.bounds.center);
                float shellDrift = 0f, wristDrift = 0f, turn = 0f, cameraDrift = 0f, cameraTurn = 0f, screenDrift = 0f;
                int cases = 0;
                float finish = Time.realtimeSinceStartup + 3f;
                await WaitForFlight(() => Time.realtimeSinceStartup >= finish, "stationary Game View " + phase, 5f, () =>
                {
                    Observe();
                    if (flight.IsFlying || !rig.HasStableRestPose || !rig.nativeArms.AreOriginalArmsResting)
                        throw new InvalidOperationException("Original grounded rest was interrupted during " + phase);
                    cases++;
                    shellDrift = Mathf.Max(shellDrift, Vector3.Distance(rig.body.position, shell));
                    wristDrift = Mathf.Max(wristDrift, Mathf.Max(Vector3.Distance(rig.right.hand.position, right),
                        Vector3.Distance(rig.left.hand.position, left)));
                    turn = Mathf.Max(turn, Quaternion.Angle(rig.body.rotation, heading));
                    cameraDrift = Mathf.Max(cameraDrift, Vector3.Distance(camera.transform.position, cameraPosition));
                    cameraTurn = Mathf.Max(cameraTurn, Quaternion.Angle(camera.transform.rotation, viewpoint));
                    screenDrift = Mathf.Max(screenDrift, Vector2.Distance(screen,
                        camera.WorldToScreenPoint(rig.face.display.bounds.center)));
                });
                string metrics = $"{cases} frames, shell {shellDrift:F6} m, wrist {wristDrift:F6} m, heading {turn:F3}°, " +
                    $"camera {cameraDrift:F6} m and {cameraTurn:F3}°, visor on screen {screenDrift:F3} px.";
                if (shellDrift > .0001f || wristDrift > .0003f || turn > .08f ||
                    cameraDrift > .0001f || cameraTurn > .08f || screenDrift > .25f || cases < 40)
                    throw new InvalidOperationException("Grounded shake during " + phase + ": " + metrics);
                log("PASS Production grounded idle " + phase + ". " + metrics);
            }
        }

        private static async Task VerifyIdleFramePacing(SparkFinalRig rig, Action<string> log)
        {
            if (Time.captureDeltaTime != 0f)
                throw new InvalidOperationException("Actual frame pacing requires the recorder clock to be disabled.");
            await VerifyWholeIdle(rig, log, airborne: false, seconds: 8f);
        }

        private static async Task VerifyWholeIdle(SparkFinalRig rig, Action<string> log, bool airborne, float seconds)
        {
            var flight = rig.GetComponent<SparkV5FlightController>();
            await WaitForFlight(() => rig.HasStableRestPose && flight.VisualPlume && flight.VisualPlume.enabled,
                "settled original character", 10f);
            var arms = new[] { rig.left, rig.right };
            var collars = rig.body.GetComponentsInChildren<MeshRenderer>().Where(r =>
                r.enabled && !r.forceRenderingOff && r.name is "Arm.L" or "Arm.R" or "FinalShoulder_L" or "FinalShoulder_R").ToArray();
            if (collars.Length < 2 || !rig.AuthoredNozzle || arms.Any(a => !a.hand || !a.wristDriver || a.activeLinks < 2))
                throw new InvalidOperationException("Full idle audit requires both authored collars, hands, deployed chains and the original nozzle.");
            var parts = collars.Select(r => r.transform).Concat(new[] { rig.body, rig.AuthoredNozzle, flight.VisualPlume.transform })
                .Concat(arms.SelectMany(a => new[] { a.hand }.Concat(a.links.Take(a.activeLinks))
                    .Concat(a.joints.Select(j => j.visual)).Concat(a.fingerTips).Append(a.thumbTip))).Where(t => t).Distinct().ToArray();
            var relative = parts.Select(p => p.position - rig.body.position).ToArray();
            var rotations = parts.Select(p => p.rotation).ToArray();
            var links = arms.Select(a => a.activeLinks).ToArray();
            Vector3 basePosition = rig.body.position - rig.IdleHoverOffset;
            Vector3 root = rig.transform.position;
            Quaternion heading = rig.transform.rotation;
            float drift = 0, rotation = 0, rootTravel = 0, shellTravel = 0;
            string moved = "", turned = "";
            var intervals = new List<double>(600);
            double previous = Time.realtimeSinceStartupAsDouble;
            int lastFrame = Time.frameCount;
            await WaitForFlight(() => intervals.Sum() >= seconds, "full-character idle sampling", seconds + 8f, () =>
            {
                if (Time.frameCount == lastFrame) return;
                lastFrame = Time.frameCount;
                double now = Time.realtimeSinceStartupAsDouble;
                intervals.Add(now - previous);
                previous = now;
                RequireActivePlume(flight);
                if (flight.IsFlying != airborne || flight.IsMoving || !rig.HasStableRestPose ||
                    !rig.nativeArms.AreOriginalArmsResting || arms[0].activeLinks != links[0] || arms[1].activeLinks != links[1])
                    throw new InvalidOperationException("Whole-character rest or mechanical topology changed during stationary idle.");
                rootTravel = Mathf.Max(rootTravel, Vector3.Distance(root, rig.transform.position));
                shellTravel = Mathf.Max(shellTravel, Vector3.Distance(basePosition, rig.body.position - rig.IdleHoverOffset));
                if (Quaternion.Angle(heading, rig.transform.rotation) > .08f)
                    throw new InvalidOperationException("The gameplay root turned during stationary idle.");
                for (int i = 0; i < parts.Length; i++)
                {
                    float movement = Vector3.Distance(parts[i].position - rig.body.position, relative[i]);
                    float angle = Quaternion.Angle(parts[i].rotation, rotations[i]);
                    if (movement > drift) { drift = movement; moved = parts[i].name; }
                    if (angle > rotation) { rotation = angle; turned = parts[i].name; }
                }
            });
            string metrics = $"{parts.Length} transforms, {intervals.Count} frames; root {rootTravel:F6} m, shell drift {shellTravel:F6} m; " +
                $"largest part drift {drift:F6} m ({moved}), rotation {rotation:F3}° ({turned}).";
            if (Time.captureDeltaTime == 0f)
            {
                intervals.Sort();
                log($"PASS Uncapped Editor frame pacing measured separately from recording. " +
                    $"Median {intervals[intervals.Count / 2] * 1000:F1} ms, " +
                    $"p95 {intervals[(int)((intervals.Count - 1) * .95f)] * 1000:F1} ms, " +
                    $"peak {intervals[^1] * 1000:F1} ms, actual mean {intervals.Count / intervals.Sum():F1} FPS.");
            }
            if (rootTravel > .0001f || shellTravel > .0001f || drift > .0006f || rotation > .20f)
                throw new InvalidOperationException("Full-character shake during " + (airborne ? "airborne" : "grounded") + " rest. " + metrics);
            log($"PASS Full-character {(airborne ? "airborne" : "grounded")} idle. " + metrics);
        }

        private static void RequireActivePlume(SparkV5FlightController flight)
        {
            if (!flight || !flight.VisualPlume || !flight.VisualPlume.enabled ||
                flight.VisualPlume.forceRenderingOff ||
                flight.VisualThrust < SparkV5FlightController.GroundedVisualThrust - .005f)
                throw new InvalidOperationException("The production thruster switched off.");
        }

        private static async Task WaitForFlight(Func<bool> ready, string action, float seconds, Action observe = null)
        {
            float timeout = Time.realtimeSinceStartup + seconds;
            int sampledFrame = -1;
            while (!ready())
            {
                if (!Application.isPlaying || Time.realtimeSinceStartup >= timeout) throw new TimeoutException(action);
                if (observe == null) await Task.Delay(25);
                else
                {
                    if (sampledFrame != Time.frameCount)
                    {
                        observe();
                        sampledFrame = Time.frameCount;
                    }
                    await Task.Yield();
                }
            }
        }

        private sealed class RecoveryPlayerInput : IDisposable
        {
            private readonly InputSettings previous = InputSystem.settings;
            private readonly InputSettings settings;
            private readonly Mouse mouse;
            private SparkProLivePanel panel;

            public RecoveryPlayerInput()
            {
                var gameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
                if (gameViewType != null) EditorWindow.GetWindow(gameViewType).Focus();
                settings = Object.Instantiate(previous);
                settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings = settings;
                mouse = InputSystem.AddDevice<Mouse>();
            }

            public async Task Open()
            {
                panel = Object.FindFirstObjectByType<SparkProLivePanel>();
                if (!panel || !panel.Visible) await ClickButton(Find("Open Spark Live", null));
                await WaitForFlight(() => (panel = Object.FindFirstObjectByType<SparkProLivePanel>()) && panel.Visible,
                    "production Spark Live panel", 5f);
                if (!Find("Workbench", panel.transform)) await Click("NEXUS tab");
                await Click("Workbench");
            }

            public Task Close() => panel && panel.Visible ? Click("Close") : Task.CompletedTask;

            public async Task FlightCard(string title)
            {
                await Open();
                await Click("Robot");
                await Click(title);
                await Click("Send");
            }

            public async Task BuildReviewedLevel(SparkProExecutive executive, Action<string> log)
            {
                var hub = executive.GetComponent<SparkEngineeringControlHub>();
                await Open();
                await Click("Manual");
                await WaitForFlight(() => hub.Mode == SparkEngineeringControlHub.OperatingMode.Manual, "Manual preference", 6f);
                int revision = hub.WiringOperationRevision;
                await Click("Build level");
                if (hub.Mode != SparkEngineeringControlHub.OperatingMode.Manual || hub.IsExecuting ||
                    hub.WiringOperationRevision != revision)
                    throw new InvalidOperationException("The Build level button started work before the player's confirmation.");
                await Click("Confirm");
                if (hub.Mode != SparkEngineeringControlHub.OperatingMode.Auto || !hub.IsExecuting ||
                    hub.WiringOperationRevision != revision + 1)
                    throw new InvalidOperationException("The confirmed player build did not acquire Automatic mode. " + hub.LastMessage);
                await Close();
                log("PASS The mouse-driven Build level button selected Automatic from Manual after confirmation.");
            }

            public Task Click(string name, bool immediate = false) =>
                ClickButton(Find(name, panel ? panel.transform : null), immediate);

            private static Button Find(string name, Transform root)
            {
                var candidates = root ? root.GetComponentsInChildren<Button>() :
                    Object.FindObjectsByType<Button>(FindObjectsSortMode.None);
                return candidates.FirstOrDefault(b => b.isActiveAndEnabled && b.interactable &&
                    (b.name == name || b.GetComponentInChildren<TMP_Text>()?.text == name));
            }

            private async Task ClickButton(Button button, bool immediate = false)
            {
                if (!button) throw new InvalidOperationException("The expected production button was unavailable.");
                Canvas.ForceUpdateCanvases();
                var rect = (RectTransform)button.transform;
                var canvas = button.GetComponentInParent<Canvas>().rootCanvas;
                Vector2 point = RectTransformUtility.WorldToScreenPoint(
                    canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera,
                    rect.TransformPoint(rect.rect.center));
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
                if (hits.Count == 0 || !hits[0].gameObject.transform.IsChildOf(rect))
                {
                    var scroll = button.GetComponentInParent<ScrollRect>();
                    if (scroll) { scroll.verticalNormalizedPosition = .25f; Canvas.ForceUpdateCanvases(); }
                    point = RectTransformUtility.WorldToScreenPoint(
                        canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera,
                        rect.TransformPoint(rect.rect.center));
                    hits.Clear();
                    EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
                    if (hits.Count == 0 || !hits[0].gameObject.transform.IsChildOf(rect))
                        throw new InvalidOperationException($"Player button {button.name} was covered by {(hits.Count == 0 ? "nothing" : hits[0].gameObject.name)}.");
                }
                InputSystem.QueueStateEvent(mouse, new MouseState { position = point, buttons = 1 });
                await Advance(immediate ? 1 : 2);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
                await Advance();
            }

            private static async Task Advance(int updates = 2)
            {
                int frame = Time.frameCount + updates;
                while (Time.frameCount < frame && Application.isPlaying) await Task.Yield();
            }

            public void Dispose()
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.settings = previous;
                Object.Destroy(settings);
            }
        }

        private sealed class ReviewRecording : IDisposable
        {
            private readonly SparkFinalRig rig;
            private readonly Camera camera;
            private readonly RenderTexture texture;
            private readonly SparkNativeCableVisualCapture.MotionRecording recording;
            private readonly Func<Vector3> focus;
            private readonly float distance, elevation;
            private readonly Vector3? viewDirection;
            private Vector3 aim;
            private double sampledAt;

            internal ReviewRecording(SparkFinalRig rig, string directory, string name, Func<Vector3> focus, float distance, float elevation,
                bool capFrameRate = false, bool fixedView = false, int frameRate = 24,
                Vector3? viewDirection = null, float orthographicSize = 0f)
            {
                this.rig = rig;
                this.focus = focus;
                this.distance = distance;
                this.elevation = elevation;
                this.viewDirection = viewDirection;
                camera = new GameObject("Spark review camera").AddComponent<Camera>();
                if (Camera.main) camera.CopyFrom(Camera.main);
                texture = new RenderTexture(960, 540, 24);
                texture.Create();
                camera.targetTexture = texture;
                camera.fieldOfView = 43f;
                if (orthographicSize > 0f)
                {
                    camera.orthographic = true;
                    camera.orthographicSize = orthographicSize;
                }
                camera.nearClipPlane = .02f;
                aim = focus();
                Tick();
                try { recording = new SparkNativeCableVisualCapture.MotionRecording(name, Path.Combine(directory, name), texture, capFrameRate, frameRate); }
                catch { Dispose(); throw; }
                if (!fixedView) EditorApplication.update += Tick;
            }

            private void Tick()
            {
                if (!rig || !camera) return;
                double now = EditorApplication.timeSinceStartup;
                float step = Mathf.Min((float)(now - sampledAt), .08f);
                sampledAt = now;
                aim = Vector3.Lerp(aim, focus(), 1f - Mathf.Exp(-6f * step));
                Vector3 up = rig.visualRoot.up;
                Vector3 forward = viewDirection ?? rig.face.display.transform.forward;
                Vector3 offset = viewDirection.HasValue ? Vector3.zero : rig.visualRoot.right * .33f;
                Vector3 position = aim + forward * distance + up * elevation + offset;
                camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(aim - position, up));
            }

            internal bool Contains(Vector3 point)
            {
                Vector3 projected = camera.WorldToViewportPoint(point);
                return projected.z > camera.nearClipPlane && projected.x is > .02f and < .98f && projected.y is > .02f and < .98f;
            }

            public void Dispose()
            {
                EditorApplication.update -= Tick;
                try { recording?.Dispose(); }
                finally
                {
                    if (camera) { camera.targetTexture = null; Object.Destroy(camera.gameObject); }
                    if (texture) { texture.Release(); Object.Destroy(texture); }
                }
            }
        }

        internal static SparkFinalRig Bind(SparkProExecutive executive, bool serialize = false)
        {
            if (executive.TryGetComponent(out SparkFinalRig existing)) return existing;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Pilot);
            if (!asset) throw new InvalidOperationException("The existing final pilot prefab is unavailable.");
            var character = executive.GetComponent<SparkProCharacter>();
            var arms = executive.GetComponent<SparkTelescopicArms>();
            if (!character || !arms || !serialize && (!arms.BindRig() || !arms.AreOriginalArmsResting))
                throw new InvalidOperationException("The gameplay character has no available original hand rig.");
            var inertRoot = new GameObject("Final pilot source binding");
            inertRoot.SetActive(false);
            if (serialize) SceneManager.MoveGameObjectToScene(inertRoot, executive.gameObject.scene);
            try
            {
                var donor = Object.Instantiate(asset, inertRoot.transform);
                var source = donor.GetComponentInChildren<SparkFinalRig>(true);
                if (!source || !source.visualRoot || !source.face) throw new InvalidOperationException("Missing final pilot source rig.");
                var visual = source.visualRoot;
                var driverHead = Anchor("Head");
                Rebind(source.left);
                Rebind(source.right);
                visual.SetParent(executive.transform, false);
                var rig = executive.gameObject.AddComponent<SparkFinalRig>();
                EditorUtility.CopySerialized(source, rig);
                rig.character = character;
                rig.nativeArms = arms;
                rig.headDriver = driverHead;
                rig.legacyRenderers = character.OriginalModelRoots.Where(t => t)
                    .SelectMany(t => t.GetComponentsInChildren<Renderer>(true)).Distinct().ToArray();
                if (serialize)
                {
                    foreach (var renderer in rig.legacyRenderers) if (renderer) renderer.enabled = false;
                    foreach (var lod in character.GetComponents<LODGroup>()) lod.enabled = false;
                }
                rig.BindContactAxes();
                var face = executive.gameObject.AddComponent<SparkFinalFace>();
                EditorUtility.CopySerialized(source.face, face);
                face.character = character;
                face.cinematic = executive.GetComponent<SparkNativeWireCinematic>();
                rig.face = face;
                if (!serialize) executive.gameObject.AddComponent<SparkFinalLegacyVisualGuard>().Refresh();
                var armOptions = new SerializedObject(arms);
                foreach (string property in new[] { "showMechanicalStages", "showJointBridges", "showTelescopicSleeves", "stretchOriginalArmMeshes" })
                {
                    var option = armOptions.FindProperty(property);
                    if (option != null) option.boolValue = false;
                }
                armOptions.ApplyModifiedPropertiesWithoutUndo();
                return rig;
            }
            finally { if (serialize) Object.DestroyImmediate(inertRoot); else Object.Destroy(inertRoot); }

            Transform Anchor(string name) => character.ResolveOriginalAnchor(name) is { } value && value ? value :
                throw new InvalidOperationException("Missing original gameplay driver " + name);

            void Rebind(SparkFinalRig.Arm arm)
            {
                var wrist = Anchor(arm.wristDriver.name);
                arm.wristDriver = wrist;
                arm.elbowDriver = Anchor(arm.elbowDriver.name);
                var fingers = wrist.GetComponentsInChildren<Transform>(true);
                Transform Relative(Transform driver) => driver ? fingers.FirstOrDefault(t => t.name == driver.name) : null;
                arm.legacyGrip = Relative(arm.legacyGrip);
                arm.legacyIndex = Relative(arm.legacyIndex);
                arm.legacyThumb = Relative(arm.legacyThumb);
                foreach (var joint in arm.joints)
                    joint.driver = Relative(joint.driver) ? Relative(joint.driver) :
                        throw new InvalidOperationException("Missing original gameplay finger " + joint.driver.name);
            }
        }

        private static void Capture(SparkFinalRig rig, string path, string stage)
        {
            bool visor = stage.StartsWith("Meter-", StringComparison.Ordinal);
            var grip = visor ? rig.face.display.bounds.center : (rig.right.thumbTip.position + rig.right.indexTip.position) * .5f;
            var up = rig.visualRoot.up;
            var front = rig.face.display.transform.forward;
            if (!visor)
            {
                CapturePosition(path, stage, grip, front, up, .65f, .38f);
                return;
            }
            const float distance = .91f;
            float elevation = .14f;
            if (rig.nativeArms && rig.nativeArms.IsActive)
            {
                var arms = new[] { rig.left, rig.right };
                var bounds = arms.SelectMany(arm => arm.links.Where(link => link && link.gameObject.activeInHierarchy)
                    .Select(link => link.GetComponentInChildren<Renderer>())
                    .Concat(arm.hand.GetComponentsInChildren<Renderer>()))
                    .Where(renderer => renderer && renderer.enabled).Select(renderer => renderer.bounds).ToArray();
                Vector3 right = rig.face.display.transform.right;
                Vector3[] facePoints = { grip, grip - right * .08f, grip + right * .08f, grip + up * .055f };
                int best = int.MaxValue;
                Vector3 baseFront = front;
                foreach (float height in new[] { .14f, .30f, .48f })
                foreach (float yaw in new[] { 0f, 22f, -22f, 34f, -34f })
                {
                    Vector3 direction = Quaternion.AngleAxis(yaw, up) * baseFront;
                    Vector3 eye = grip + direction * distance + up * height;
                    int occlusions = 0;
                    foreach (var point in facePoints)
                    {
                        var ray = new Ray(eye, point - eye);
                        float length = Vector3.Distance(eye, point);
                        if (bounds.Any(part => part.IntersectRay(ray, out float hit) && hit < length)) occlusions++;
                    }
                    if (occlusions >= best) continue;
                    best = occlusions;
                    front = direction;
                    elevation = height;
                    if (best == 0) break;
                }
            }
            CapturePosition(path, stage, grip, front, up, distance, elevation);
        }

        private static void CapturePosition(string path, string stage, Vector3 targetPoint, Vector3 front, Vector3 up,
            float distance, float elevation, float orthographicSize = 0f)
        {
            var cameraRoot = new GameObject("Native replay evidence camera");
            var camera = cameraRoot.AddComponent<Camera>();
            camera.enabled = false;
            if (orthographicSize > 0f)
            {
                camera.orthographic = true;
                camera.orthographicSize = orthographicSize;
            }
            var position = targetPoint + front * distance + up * elevation;
            cameraRoot.transform.SetPositionAndRotation(position, Quaternion.LookRotation(targetPoint - position, up));
            var target = RenderTexture.GetTemporary(960, 540, 24);
            var previous = RenderTexture.active;
            var screenshot = new Texture2D(960, 540, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                screenshot.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                screenshot.Apply();
                File.WriteAllBytes(Path.Combine(path, stage + ".png"), screenshot.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(screenshot);
                Object.Destroy(cameraRoot);
            }
        }
    }
}
#endif
