#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.SparkV5.Pro.Editor;
using ProjectSpark.Gameplay;
using ProjectSpark.Measurement;
using ProjectSpark.Circuit;
using Object = UnityEngine.Object;

namespace ProjectSpark.FinalCharacter.Editor
{
    [InitializeOnLoad]
    internal static class SparkFinalNativeReplay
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

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) return;
            var request = File.ReadAllText(Request).Trim();
            if (request is not ("wire21" or "stock12" or "cancel12" or "meter21" or "probe21" or "probe21cancel" or "probe21interrupt" or "unpacked")) return;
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
            // Use the saved scene for the cleanup check while Unity preserves any open Edit Mode work.
            EditorSceneManager.playModeStartScene = request == "unpacked" ? asset : null;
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
                Log("Final pilot · runtime-only visual binding to the existing gameplay Spark · " + request);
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
                if (request == "unpacked")
                {
                    VerifyUnpacked(executive, directory, Log);
                    return;
                }
                var rig = Bind(executive);
                if (!SparkFinalValidation.Check(rig, false)) throw new InvalidOperationException("Final pilot rig mapping failed.");
                await Task.Delay(250);
                if (request is "meter21" or "probe21" or "probe21cancel" or "probe21interrupt")
                {
                    await VerifyMeter(executive, rig, directory, Log, request);
                    return;
                }
                var performer = executive.GetComponent<SparkNativeWireCinematic>();
                if (!performer) throw new InvalidOperationException("Native hand performer unavailable.");
                Log("PASS final visual rig bound to the current gameplay executive, original hand driver and active native performer.");
                var replay = request == "wire21" ? SparkWorkstationVerification.Verify(21, Log, forge: true) :
                    SparkFlightLevel20Verification.Verify(Log, request == "cancel12" ? "v304-field-cancel12" : "v304-field12");
                var stages = new HashSet<SparkNativeWireCinematic.CableStage>();
                var cues = new HashSet<SparkFinalFace.Activity>();
                int nativeSamples = 0, blocked = 0, alignedSamples = 0;
                float maxGrip = 0f, maxEndpoint = 0f;
                while (!replay.IsCompleted)
                {
                    if (!Application.isPlaying) throw new InvalidOperationException("Exited Play Mode before the native replay settled.");
                    var arm = rig.right;
                    if (performer.IsPerforming && rig.NativeOwnsArm(false) && arm.sampleValid)
                    {
                        nativeSamples++;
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
            bool physical = replay != "meter21";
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
                Capture(rig, directory, "Meter-open");
                if (physical)
                {
                    if (!manager.LayoutLoader.ActiveBindings.TryGetTerminal("Battery_negative", out var negative) || !negative)
                        throw new InvalidOperationException("The authored supply return is unavailable.");
                    var probes = Object.FindObjectsByType<SparkMultimeterProbe>(FindObjectsSortMode.None).Where(p => p.Meter == meter).ToArray();
                    var black = probes.Single(p => p.ProbeColor == SparkMultimeterProbeColor.Black);
                    var red = probes.Single(p => p.ProbeColor == SparkMultimeterProbeColor.Red);
                    var performer = executive.gameObject.AddComponent<SparkFinalProbeHandling>();
                    Vector3 blackRest = black.transform.position, redRest = red.transform.position;
                    int shot = 0;
                    bool expectedCancellationStage = false, cancellationObserved = false;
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
                                if (!cancelOnReading) return;
                                if (red.ConnectedTerminal != positive || black.ConnectedTerminal != negative || !reading.Stable)
                                    throw new InvalidOperationException("Interruption requires a stable reading with both physical contacts active.");
                                expectedCancellationStage = true;
                                performer.RequestCancel();
                            });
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
                    return;
                }
                var result = measurement.TryMeasureTerminal(positive, SparkMeasurementType.Voltage, out var reading);
                if (!result.Succeeded || !reading.Valid || reading.Value < 4.8f || reading.Value > 5.2f)
                    throw new InvalidOperationException("Authoritative 5 V source measurement failed. " + reading.Reason);
                await Wait(() => rig.face.RenderedActivity == SparkFinalFace.Activity.Measuring, "authoritative measurement cue");
                log($"PASS visor consumed the measurement system's verified {reading.Value:F3} {reading.Unit} reading.");
                Capture(rig, directory, "Meter-reading");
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

        private static SparkFinalRig Bind(SparkProExecutive executive)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Pilot);
            if (!asset) throw new InvalidOperationException("The existing final pilot prefab is unavailable.");
            var character = executive.GetComponent<SparkProCharacter>();
            var arms = executive.GetComponent<SparkTelescopicArms>();
            if (!arms || !arms.BindRig() || !arms.AreOriginalArmsResting || executive.GetComponent<SparkFinalRig>())
                throw new InvalidOperationException("The gameplay character has no idle original hand rig or already has a final overlay.");
            var inertRoot = new GameObject("Final pilot source binding");
            inertRoot.SetActive(false);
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
                rig.BindContactAxes();
                var face = executive.gameObject.AddComponent<SparkFinalFace>();
                EditorUtility.CopySerialized(source.face, face);
                face.character = character;
                face.cinematic = executive.GetComponent<SparkNativeWireCinematic>();
                rig.face = face;
                executive.gameObject.AddComponent<SparkFinalLegacyVisualGuard>().Refresh();
                var armOptions = new SerializedObject(arms);
                foreach (string property in new[] { "showMechanicalStages", "showJointBridges", "showTelescopicSleeves", "stretchOriginalArmMeshes" })
                {
                    var option = armOptions.FindProperty(property);
                    if (option != null) option.boolValue = false;
                }
                armOptions.ApplyModifiedPropertiesWithoutUndo();
                return rig;
            }
            finally { Object.Destroy(inertRoot); }

            Transform Anchor(string name) => character.GetAnchor(name) is { } value && value ? value :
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
            CapturePosition(path, stage, grip, front, up, visor ? .83f : .65f, visor ? .08f : .38f);
        }

        private static void CapturePosition(string path, string stage, Vector3 targetPoint, Vector3 front, Vector3 up,
            float distance, float elevation)
        {
            var cameraRoot = new GameObject("Native replay evidence camera");
            var camera = cameraRoot.AddComponent<Camera>();
            camera.enabled = false;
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
