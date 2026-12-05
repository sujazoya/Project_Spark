using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AAAUI.VFX;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.AutoDrawFactory.Editor;
using ProjectSpark.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    [InitializeOnLoad]
    internal static class SparkWorkbenchVerification
    {
        private const string Scene = "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";
        private const string Boot = "Assets/My_Assets/_Project_Spark/Scenes/Boot/Bootstrap.unity";
        private const string Report = "Logs/SparkWorkbenchVerification.txt";
        private const string FlightReport = "Logs/SparkFlightV13Repair/Verification.txt";
        private const string CableReportFolder = "Logs/SparkMasterAudit/NativeWireVisualRepair";
        private const string Request = "Logs/SparkWorkbench/run.request";
        private const string Flag = "Spark.Workbench.Verification";
        private const string Source = "Battery_negative";
        private const string Destination = "LED_Cathode";

        static SparkWorkbenchVerification()
        {
            EditorApplication.update += Poll;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorSceneManager.sceneSaving += ObserveVerificationSceneSave;
        }

        private static void ObserveVerificationSceneSave(UnityEngine.SceneManagement.Scene scene, string path)
        {
            if (path == Scene && SessionState.GetString(Flag + ".mainMenuDigest", "").Length > 0)
                Log("OBSERVED Editor sceneSaving for MainMenu during isolated verification.");
        }

        private static string SceneDigest()
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            using var scene = File.OpenRead(Scene);
            return BitConverter.ToString(sha.ComputeHash(scene)).Replace("-", "");
        }

        [MenuItem("Project Spark/Spark V5 Pro/AAA Laboratory/Test Worktable Navigation and Wire Tool")]
        private static void Queue()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Request));
            File.WriteAllText(Request, "");
        }

        [MenuItem("Project Spark/Grand OMEGA V30.4/TELEKINETIC native stock Level 12")]
        private static void QueueNativeFieldStock() => QueueNativeField("v304-field12");
        [MenuItem("Project Spark/Grand OMEGA V30.4/TELEKINETIC cancel held stock Level 12")]
        private static void QueueNativeFieldCancel() => QueueNativeField("v304-field-cancel12");
        private static void QueueNativeField(string request)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || File.Exists(Request)) { Debug.LogWarning("Wait for Edit Mode and no pending verification."); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(Request));
            File.WriteAllText(Request, request);
        }

        [MenuItem("Project Spark/SUPER AI/Adaptive Body/Run Campaign Body Play Mode Test")]
        private static void QueueAdaptiveBody()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || File.Exists(Request))
            {
                Debug.LogWarning("[Spark Adaptive Body] Wait for the current verification to return to Edit Mode.");
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Request));
            File.WriteAllText(Request, "v27-body");
        }

[MenuItem("Project Spark/Spark V5 Pro/AAA Laboratory/Test Level 20 Flight and Native Wires")]
private static void QueueFlight()
{
    if (EditorApplication.isPlayingOrWillChangePlaymode)
    {
        EditorUtility.DisplayDialog(
            "Spark Level 20 Verification",
            "Stop Play Mode before running this test.\n\n" +
            "The verification tool will enter Play Mode " +
            "automatically and return to Edit Mode afterward.",
            "OK");

        return;
    }

    string requestPath = Path.GetFullPath(Request);

    Directory.CreateDirectory(
        Path.GetDirectoryName(requestPath));

    File.WriteAllText(requestPath, "flight");

    Debug.Log(
        "[Spark Verification] Level 20 flight test queued. " +
        "Starting Play Mode verification...");

    // Process the request on the next safe Editor callback.
    EditorApplication.delayCall += Poll;
}


        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || SessionState.GetBool(Flag, false)) return;
            if (ProjectSpark.FlyingRoboReplacement.Editor.SparkFlyingRoboV5Migration.TryFinish()) return;
            if (!File.Exists(Request)) return;
            string request = File.ReadAllText(Request).Trim();
            if (request.StartsWith(SparkSmartMasterVerification.Prefix, StringComparison.Ordinal))
            {
                try
                {
                    if (!SparkSmartMasterVerification.Prepare(request)) { File.Delete(Request); return; }
                }
                catch (Exception error)
                {
                    File.Delete(Request);
                    File.WriteAllText(SparkMasterAbilityVerification.Folder + "/Evidence/Smart_Preparation_Error.txt", error.ToString());
                    Debug.LogException(error);
                    return;
                }
            }
            if (request == "master-ability-audit")
            {
                File.Delete(Request);
                string folder = SparkMasterAbilityVerification.Folder + "/Evidence";
                Directory.CreateDirectory(folder);
                try
                {
                    SparkMasterAbilityVerification.Audit();
                    File.WriteAllText(folder + "/EditMode.txt", "Registry and campaign audit exported. Master Teacher rubric and authored guide checks passed.");
                }
                catch (Exception error) { File.WriteAllText(folder + "/EditMode.txt", "FAIL " + error); }
                return;
            }
            if (request is "absolute-v30-audit" or "absolute-v30-validate")
            {
                File.Delete(Request);
                string folder = SparkGrandOmegaAbsoluteVerification.Folder + "/Evidence";
                Directory.CreateDirectory(folder);
                try
                {
                    SparkGrandOmegaAbsoluteVerification.Audit();
                    File.WriteAllText(folder + "/EditMode_Audit.txt", "The Editor exported the installed registry and scanned the authored campaign. See the CSV outputs for per-entry results.\n");
                    if (request == "absolute-v30-validate") SparkGrandOmegaAbsoluteVerification.Enqueue("absolute-v30-play");
                }
                catch (Exception error) { File.WriteAllText(folder + "/EditMode_Audit.txt", "FAIL " + error); }
                return;
            }
            if (request == "robot-visual-v6-bake")
            {
                File.Delete(Request);
                string folder = ProjectSpark.VisualV5.Editor.SparkHandRefinementV5Editor.CinematicReport + "/Evidence";
                Directory.CreateDirectory(folder);
                try { File.WriteAllText(folder + "/Bake.txt", ProjectSpark.VisualV5.Editor.SparkHandRefinementV5Editor.BakeCinematicPrefab()); }
                catch (Exception error) { File.WriteAllText(folder + "/Bake.txt", "FAIL " + error); }
                return;
            }
            if (request == "robot-visual-audit")
            {
                File.Delete(Request);
                string folder = SparkRobotVisualRepairVerification.Folder + "/Evidence";
                Directory.CreateDirectory(folder);
                try
                {
                    File.WriteAllText(folder + "/Editor_Validation.txt", ProjectSpark.VisualV5.Editor.SparkHandRefinementV5Editor.VerifyPrefab(
                        "Assets/ProjectSpark/SparkV5/Pro/Generated/Spark AI.prefab"));
                }
                catch (Exception error) { File.WriteAllText(folder + "/Editor_Validation.txt", "FAIL " + error); }
                return;
            }
            if (request == "flying-robo-v5-restore")
            {
                File.Delete(Request);
                string evidence = ProjectSpark.FlyingRoboReplacement.Editor.SparkFlyingRoboV5Migration.Reports + "/EditMode_Verification.txt";
                try
                {
                    ProjectSpark.FlyingRoboReplacement.Editor.SparkFlyingRoboV5Migration.RestoreOriginal();
                    File.WriteAllText(evidence, "PASS Unity reimported the exact backed-up campaign prefab with one original Executive, no replacement bridge, and the authored MainMenu binding.\n");
                }
                catch (Exception error)
                {
                    File.WriteAllText(evidence, "FAIL Flying Robo restore verification.\n" + error);
                    Debug.LogException(error);
                }
                return;
            }
            if (request == "flying-robo-v5-stage")
            {
                File.Delete(Request);
                try { ProjectSpark.FlyingRoboReplacement.Editor.SparkFlyingRoboV5Migration.StageAndQueue(); }
                catch (Exception error)
                {
                    string folder = ProjectSpark.FlyingRoboReplacement.Editor.SparkFlyingRoboV5Migration.Reports;
                    Directory.CreateDirectory(folder);
                    File.WriteAllText(folder + "/StageFailure.txt", error.ToString());
                    Debug.LogException(error);
                }
                return;
            }
            if (request == "v31-edit-tests")
            {
                File.Delete(Request);
                SparkAutoDrawEditModeTests.VerifyInOpenEditor(SparkAutoDrawCampaign.ReliabilityReplays);
                return;
            }
            if (request == "omega-v12-level-audit")
            {
                File.Delete(Request);
                try { SparkOmegaAuditVerification.ExportLevels(); }
                catch (Exception error)
                {
                    File.WriteAllText(SparkOmegaAuditVerification.Folder + "/Evidence/LevelAuditFailure.txt", error.ToString());
                    Debug.LogException(error);
                }
                return;
            }
            if (request == "omega-v19-audit")
            {
                File.Delete(Request);
                try { SparkGrandOmegaVerification.Audit(); }
                catch (Exception error)
                {
                    File.WriteAllText(SparkGrandOmegaVerification.Folder + "/Evidence/Structural_Audit_Failure.txt", error.ToString());
                    Debug.LogException(error);
                }
                return;
            }
            if (request is "v32-audit" or "v32-recover" or "v32-reconcile" or "v32-refresh" or "v32-resume")
            {
                File.Delete(Request);
                Directory.CreateDirectory(SparkV32CampaignAudit.Evidence);
                try
                {
                    if (request == "v32-recover") SparkV32CampaignAudit.RecoverStarterDrafts();
                    else if (request == "v32-reconcile") SparkV32CampaignAudit.RefreshUnreviewedDrafts();
                    else if (request == "v32-refresh")
                    {
                        SparkAutoDrawEditModeTests.VerifyInOpenEditor(SparkV32CampaignAudit.Evidence);
                        SparkV32CampaignAudit.Export(new System.Collections.Generic.HashSet<int> { 1, 2, 21, 25, 37, 94, 95, 96, 97, 98, 99, 100 });
                    }
                    else if (request == "v32-resume") SparkV32CampaignAudit.Resume();
                    else
                    {
                        SparkAutoDrawEditModeTests.VerifyInOpenEditor(SparkV32CampaignAudit.Evidence);
                        SparkV32CampaignAudit.Export();
                    }
                }
                catch (Exception error)
                {
                    File.WriteAllText(SparkV32CampaignAudit.Evidence + "/AuditFailure.txt", error.ToString());
                    Debug.LogException(error);
                }
                return;
            }
            if (request is "v28-complete-campaign" or "v31-verify-campaign-resume")
            {
                File.Delete(Request);
                if (request == "v31-verify-campaign-resume") SparkAutoDrawCampaign.StartBatches(2);
                else SparkAutoDrawCampaign.CompleteCampaign();
                return;
            }
            if (request == "v28-export")
            {
                File.Delete(Request);
                SparkAutoDrawCampaign.Export();
                return;
            }
            bool adaptiveReplay = request is "v27-board96" or "v27-board98" or "v31-board96" or "v32-board98" or
                "flying-robo-v5-board96" or "flying-robo-v5-board98";
            bool factoryCampaign = SparkAutoDrawCampaignVerification.TryRequest(request, out _);
            bool campaignV28 = request.StartsWith(SparkAutoDrawCampaignVerification.CampaignPrefix, StringComparison.Ordinal);
            bool campaignV31 = request.StartsWith(SparkAutoDrawCampaignVerification.ReliabilityPrefix, StringComparison.Ordinal);
            bool campaignV32 = request.StartsWith(SparkAutoDrawCampaignVerification.V32Prefix, StringComparison.Ordinal);
            string requestedFixture = request;
            if ((request.StartsWith("v23.1-factory-", StringComparison.Ordinal) || campaignV28 || campaignV31 || campaignV32) && !factoryCampaign)
                return;
            string factoryReport = request switch
            {
                "omega-v12-audit" => SparkOmegaAuditVerification.Report,
                "omega-v19-play" => SparkGrandOmegaVerification.Report,
                "absolute-v30-play" => SparkGrandOmegaAbsoluteVerification.PlayReport,
                "master-ability-play" => SparkMasterAbilityVerification.Report,
                "master-functional-play" => SparkMasterAbilityVerification.FunctionalReport,
                "master-blueprint1" => SparkMasterAbilityVerification.Folder + "/Evidence/Level_001_Production_Candidate.txt",
                "master-blueprint21" => SparkMasterAbilityVerification.Folder + "/Evidence/Level_021_Production_Candidate.txt",
                "master-blueprint25" => SparkMasterAbilityVerification.Folder + "/Evidence/Level_025_Production_Candidate.txt",
                "master-nexus-continue21" => SparkMasterAbilityVerification.Folder + "/Evidence/Nexus_Continue_PlayMode.txt",
                "master-warp21" => SparkMasterAbilityVerification.WarpReport,
                "master-player-controls" => SparkPlayerControlsVerification.Report,
                _ when request.StartsWith(SparkSmartMasterVerification.Prefix, StringComparison.Ordinal) => SparkSmartMasterVerification.LogPath,
                "v30-matrix-native" => SparkGrandOmegaAbsoluteVerification.Folder + "/Evidence/Native_Matrix_PlayMode.txt",
                _ when SparkGrandOmegaAbsoluteVerification.TryCampaignBatch(request, out int firstLevel, out int lastLevel) =>
                    SparkGrandOmegaAbsoluteVerification.CampaignLog(firstLevel, lastLevel),
                "robot-visual-baseline" => SparkRobotVisualRepairVerification.Folder + "/Evidence/Baseline_PlayMode.txt",
                "robot-visual-verify" => SparkRobotVisualRepairVerification.Folder + "/Evidence/Final_PlayMode.txt",
                "robot-visual-v6" => ProjectSpark.VisualV5.Editor.SparkHandRefinementV5Editor.CinematicReport + "/Evidence/MainMenu_PlayMode.txt",
                "flying-robo-v5" => ProjectSpark.FlyingRoboReplacement.Editor.SparkFlyingRoboV5Migration.Replay,
                "v32-power1" => SparkV32CampaignAudit.Evidence + "/Level_001_Commissioning.txt",
                "v32-board98" => SparkV32CampaignAudit.Evidence + "/Level_098_Board.txt",
                "flying-robo-v5-airborne91" => ProjectSpark.FlyingRoboReplacement.Editor.SparkFlyingRoboV5Migration.Reports + "/AirborneNativeSmoke.txt",
                "flying-robo-v5-transitions" => ProjectSpark.FlyingRoboReplacement.Editor.SparkFlyingRoboV5Migration.Reports + "/LevelTransitions.txt",
                "flying-robo-v5-board96" or "flying-robo-v5-board98" => ProjectSpark.FlyingRoboReplacement.Editor.SparkFlyingRoboV5Migration.Reports + "/" + request + ".txt",
                "v23-level37-native" => "Reports/SuperAI_v23/Level_037_Native_PlayMode.txt",
                "v23-level37-factory" => "Reports/SuperAI_v23/Level_037_Factory_PlayMode.txt",
                "v23-board98-native" => "Reports/SuperAI_v23/Level_098_Board_PlayMode.txt",
                "v232-board96" => "Reports/SuperAI_v23/v23.2/Level_096_Board_PlayMode.txt",
                "v232-board97" => "Reports/SuperAI_v23/v23.2/Level_097_Board_PlayMode.txt",
                "v232-board98" => "Reports/SuperAI_v23/v23.2/Level_098_Board_PlayMode.txt",
                "v304-forge21" or "v304-forge25" or "v304-generator21" or "v304-generator25" or "v304-prime21" or "v304-prime25" or "v304-absolute21" or "v304-absolute25" or "v304-absolute-cancel25" or "v304-field12" or "v304-field-cancel12" => "Reports/Grand_Omega_V30_4/" + request + "_" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + ".txt",
                "v232-stock21" => "Reports/SuperAI_v23/v23.2/Level_021_Stock_PlayMode.txt",
                "v232-stock25" => "Reports/SuperAI_v23/v23.2/Level_025_Stock_PlayMode.txt",
                "v25-body" => "Reports/SuperAI_v25/AdaptiveBody_PlayMode.txt",
                "v25-board96" => "Reports/SuperAI_v25/Level_096_Board_PlayMode.txt",
                "v25-board98" => "Reports/SuperAI_v25/Level_098_Board_PlayMode.txt",
                "v27-body" => "Reports/SuperAI_v27/AdaptiveBody_PlayMode.txt",
                "v27-board96" => "Reports/SuperAI_v27/Level96_PlayMode.txt",
                "v27-board98" => "Reports/SuperAI_v27/Level98_PlayMode.txt",
                "v28-board96" or "v28-board97" or "v28-board98" or "v28-stock21" or "v28-stock25" or
                "v31-board96" or "v31-board97" or "v31-board98" or "v31-stock21" or "v31-stock25" =>
                    SparkAutoDrawCampaign.FixtureReport(request),
                _ => null
            };
            request = request switch
            {
                "v23-level37-native" => "v212-level37-kelvin",
                "v23-board98-native" => "v214-board98-auto",
                "v232-board96" => "v214-board96-auto",
                "v232-board97" => "v232-board97-native",
                "v232-board98" => "v214-board98-auto",
                "v25-board96" => "v214-board96-auto",
                "v25-board98" => "v214-board98-auto",
                "v27-board96" => "v214-board96-auto",
                "v27-board98" => "v214-board98-auto",
                "v28-board96" or "v31-board96" or "flying-robo-v5-board96" => "v214-board96-auto",
                "v28-board97" or "v31-board97" => "v232-board97-native",
                "v28-board98" or "v31-board98" or "v32-board98" or "flying-robo-v5-board98" => "v214-board98-auto",
                "v28-stock21" or "v31-stock21" => "v232-stock21",
                "v28-stock25" or "v31-stock25" => "v232-stock25",
                _ => request
            };
            bool testPanelBoard = request is "v214-board99-auto" or "v214-board98-auto" or "v232-board97-native" or "v214-board96-auto" or "v214-board95-auto" or "v214-board94-auto";
            bool testBoundSources = request == "v214-bound-sources";
            bool testWorkstation = request is "v232-stock21" or "v232-stock25" or "v304-forge21" or "v304-forge25" or "v304-generator21" or "v304-generator25" or "v304-prime21" or "v304-prime25" or "v304-absolute21" or "v304-absolute25" or "v304-absolute-cancel25";
            bool testBody = request is "v25-body" or "v27-body";
            string v21Request = request is "v21-level1" or "v21-level20" or "v212-level1" or "v212-level20" or
                "v21-level48" or "v21-board100" or
                "v21-draft-dependencies" or "v211-level48-auto" or "v212-level48-safe" or "v211-board100-native" or
                "v212-board100-physical" or "v212-board100-physical-batch" or "v212-board100-physical-copper" or
                "v212-board99-physical" or "v212-board99-physical-copper" or "v213-board100-auto" or "v213-board100-commissioning" or
                "v212-level29-backup" or "v212-level37-kelvin" or
                "v211-powered12" or "v211-powered13" or "v211-powered14" or "v211-powered15" or
                "v212-power-ready12" or "v212-power-ready13" or "v212-power-ready14" or "v212-power-ready15" or
                "v212-stock12" or "v212-stock-cancel12" or "v304-field12" or "v304-field-cancel12" or "v214-board99-auto" or "v214-board98-auto" or "v214-board96-auto" or "v214-board95-auto" or "v214-board94-auto"
                || testBoundSources ? request : null;
            bool testDraftDependencies = request == "v21-draft-dependencies";
            bool testMixedToolRecipe = request is "v212-level29-backup" or "v212-level37-kelvin" or "v23-level37-factory";
            bool testRegistrationAuto = request is "v211-level48-auto" or "v212-level48-safe";
            bool testBoardAssembly = request is "v211-board100-native" or "v212-board100-physical" or
                "v212-board100-physical-batch" or "v212-board100-physical-copper" or "v212-board99-physical" or
                "v212-board99-physical-copper" or "v213-board100-auto" or "v213-board100-commissioning";
            bool testPhysicalReplacement = request is "v212-physical12" or "v212-physical13" or
                "v212-physical14" or "v212-physical15" or
                "v214-auto11" or "v212-auto12" or "v212-auto13" or "v212-auto14" or "v212-auto15";
            bool testPoweredReplacement = request is "v211-powered12" or "v211-powered13" or "v211-powered14" or
                "v211-powered15" or "v212-power-ready12" or "v212-power-ready13" or
                "v212-power-ready14" or "v212-power-ready15" or "v212-stock12" or "v212-stock-cancel12" or "v304-field12" or "v304-field-cancel12";
            if (testPhysicalReplacement)
            {
                v21Request = request;
                testPoweredReplacement = true;
            }
            if (v21Request != null && !testDraftDependencies && !testMixedToolRecipe && !testRegistrationAuto &&
                !testBoardAssembly && !testPoweredReplacement && !testPanelBoard && !testBoundSources)
                request = request == "v21-board100" ? "v191-board100" : "v201-" + request.Substring(request.IndexOf('-') + 1);
            bool testBoot = request is "boot" or "flying-robo-v5-transitions";
            bool testCable = request == "cable" || request == "cable-before" || request == "phase2";
            bool testSwitch = request == "switch";
            bool testV19 = request is "v19" or "v201-level20";
            bool testStarter = request is "v19-starter" or "v201-level1";
            bool testV20Wire10 = request == "v20-level48-wire10";
            bool testV20Mission48 = request == "v20-level48" || testV20Wire10 || request == "v201-level48";
            bool testMission48 = request == "v19-level48" || testV20Mission48;
            bool testBoard100 = request == "v191-board100" || testBoardAssembly;
            bool testFlight = request == "flight" || testCable || testSwitch || testV19 || testStarter || testMission48 ||
                testBoard100 || testDraftDependencies || testMixedToolRecipe || testRegistrationAuto || testPoweredReplacement;
            File.Delete(Request);
            string campaignFolder = campaignV32 ? SparkV32CampaignAudit.Evidence : campaignV31 ? SparkAutoDrawCampaign.ReliabilityReplays :
                campaignV28 ? SparkAutoDrawCampaign.Replays : SparkAutoDrawCampaignVerification.Folder;
            if (factoryCampaign) Directory.CreateDirectory(campaignFolder);
            if (factoryReport != null) Directory.CreateDirectory(Path.GetDirectoryName(factoryReport));
            if (testFlight) Directory.CreateDirectory(Path.GetDirectoryName(FlightReport));
            if (testCable) Directory.CreateDirectory(CableReportFolder);
            if (testV20Mission48 || request.StartsWith("v201-", StringComparison.Ordinal)) Directory.CreateDirectory("Logs/SuperAI_v20");
            if (v21Request != null) Directory.CreateDirectory("Reports/SuperAI_v21/Evidence");
            SessionState.SetString(Flag + ".report", factoryCampaign
                ? $"{campaignFolder}/Batch_{request.Substring(campaignV28 || campaignV31 || campaignV32 ? SparkAutoDrawCampaignVerification.CampaignPrefix.Length : 14)}_{DateTime.UtcNow:yyyyMMddHHmmssfff}.txt"
                : factoryReport ?? (v21Request != null ? $"Reports/SuperAI_v21/Evidence/{v21Request}.txt" :
                testBoard100 ? "Logs/SuperAI_v19/Level100BoardPlayMode.txt" :
                testV20Wire10 ? "Logs/SuperAI_v20/Level48Wire10.txt" :
                request.StartsWith("v201-", StringComparison.Ordinal) ? $"Logs/SuperAI_v20/{request}.txt" :
                testV20Mission48 ? "Logs/SuperAI_v20/Level48PlayMode.txt" :
                testMission48 ? "Logs/SuperAI_v19/Level48PlayMode.txt" :
                testStarter ? "Logs/SuperAI_v19/StarterPlayMode.txt" :
                testV19 ? "Logs/SuperAI_v19/Level20PlayMode.txt" :
                testCable ? Path.Combine(CableReportFolder, request + ".txt") :
                testSwitch ? Path.Combine(Path.GetDirectoryName(FlightReport), "StandingSwitch.txt") :
                testFlight ? FlightReport : Report));
            File.WriteAllText(SessionState.GetString(Flag + ".report", Report),
                "Spark MainMenu verification " + DateTimeOffset.Now + Environment.NewLine);
            if (request == "flying-robo-v5-transitions")
            {
                try { ProjectSpark.FlyingRoboReplacement.Editor.SparkFlyingRoboV5Migration.RenderVisualPreview(); }
                catch (Exception error)
                {
                    Log("FAIL Visual preview " + error);
                    Debug.LogException(error);
                    return;
                }
            }
            bool useOpenMainMenu = EditorSceneManager.GetActiveScene().path == Scene;
            var openScenes = EditorSceneManager.GetSceneManagerSetup();
            for (int i = 0; i < openScenes.Length; i++)
                if (!useOpenMainMenu && openScenes[i].isLoaded && EditorSceneManager.GetSceneByPath(openScenes[i].path).isDirty)
                {
                    Log("SKIPPED Open Unity scene has unsaved changes.");
                    return;
                }
            SessionState.SetString(Flag + ".previous", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) ?? "");
            string boardCheckpointKey = request switch
            {
                "v212-board99-physical" or "v212-board99-physical-copper" => SparkLevel99Process.CheckpointKey,
                "v214-board99-auto" => SparkLevel99Process.CheckpointKey,
                "v214-board98-auto" => SparkLevel98Process.CheckpointKey,
                "v214-board95-auto" => SparkLevel95Process.CheckpointKey,
                "v214-board94-auto" => SparkLevel94Process.CheckpointKey,
                "v214-board96-auto" => SparkLevel103Process.BoardCheckpointKey,
                "v232-board97-native" => SparkLevel104Process.SaveKey,
                _ when testBoard100 => SparkLevel100Process.CheckpointKey,
                _ => ""
            };
            if (boardCheckpointKey.Length > 0)
            {
                try { SparkBoardCheckpointStore.BeginFixture(boardCheckpointKey); }
                catch (InvalidOperationException error) { Log("FAIL " + error.Message); return; }
                SessionState.SetString(Flag + ".boardCheckpointKey", boardCheckpointKey);
            }
            SessionState.SetBool(Flag + ".boot", testBoot);
            SessionState.SetBool(Flag + ".flight", testFlight);
            SessionState.SetBool(Flag + ".adaptiveReplay", adaptiveReplay);
            SessionState.SetString(Flag + ".requestedFixture", requestedFixture);
            if (requestedFixture.StartsWith("master-", StringComparison.Ordinal))
                SessionState.SetString(Flag + ".mainMenuDigest", SceneDigest());
            SessionState.SetString(Flag + ".cable", testCable || testSwitch || testV19 || testStarter || testMission48 ||
                testBoard100 || testDraftDependencies || testMixedToolRecipe || testRegistrationAuto || testPoweredReplacement || testPanelBoard || testBoundSources || testWorkstation || testBody || factoryCampaign || request is "flying-robo-v5" or "flying-robo-v5-airborne91" or "v32-power1"
                ? request : "");
            SessionState.SetBool(Flag, true);
            // The Smart results fingerprint MainMenu on disk. Verify that exact scene while
            // Unity preserves any unsaved work in the open Edit Mode scene.
            bool verifySavedMainMenu = requestedFixture == "master-player-controls" ||
                requestedFixture.StartsWith(SparkSmartMasterVerification.Prefix, StringComparison.Ordinal);
            EditorSceneManager.playModeStartScene =
                testBoot ? AssetDatabase.LoadAssetAtPath<SceneAsset>(Boot) :
                useOpenMainMenu && !verifySavedMainMenu ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(Scene);
            EditorApplication.EnterPlaymode();
        }

        private static async void OnPlayMode(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Flag, false)) return;
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                string key = SessionState.GetString(Flag + ".boardCheckpointKey", "");
                if (key.Length > 0)
                {
                    Log(SparkBoardCheckpointStore.EndFixture(key)
                        ? "PASS Player board checkpoint presence and digest unchanged. Discarded isolated fixture data."
                        : "FAIL Player board checkpoint changed during the fixture. No persistent value was overwritten by cleanup.");
                    SessionState.EraseString(Flag + ".boardCheckpointKey");
                }
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(
                    SessionState.GetString(Flag + ".previous", ""));
                SessionState.EraseString(Flag + ".previous");
                SessionState.EraseBool(Flag + ".boot");
                SessionState.EraseBool(Flag + ".flight");
                SessionState.EraseBool(Flag + ".adaptiveReplay");
                SessionState.EraseString(Flag + ".cable");
                SessionState.EraseBool(Flag);
                string sceneDigest = SessionState.GetString(Flag + ".mainMenuDigest", "");
                SessionState.EraseString(Flag + ".mainMenuDigest");
                if (sceneDigest.Length > 0)
                {
                    bool stable = string.Equals(sceneDigest, SceneDigest(), StringComparison.Ordinal);
                    Log(stable ? "PASS MainMenu serialized bytes unchanged during verification." :
                        "FAIL MainMenu serialized bytes changed during verification. No scene was saved or restored by the runner.");
                }
                Log("Returned to Edit Mode.");
                string completedReport = SessionState.GetString(Flag + ".report", "");
                SessionState.EraseString(Flag + ".report");
                string completedRequest = SessionState.GetString(Flag + ".requestedFixture", "");
                SessionState.EraseString(Flag + ".requestedFixture");
                if (completedRequest.StartsWith("v28-", StringComparison.Ordinal) || completedRequest.StartsWith("v31-", StringComparison.Ordinal))
                    EditorApplication.delayCall += () => SparkAutoDrawCampaign.OnFixtureReturned(completedRequest, completedReport);
                if (completedRequest.StartsWith(SparkAutoDrawCampaignVerification.V32Prefix, StringComparison.Ordinal))
                    EditorApplication.delayCall += () => SparkV32CampaignAudit.FinishBatch(completedRequest, completedReport);
            }
            if (state != PlayModeStateChange.EnteredPlayMode) return;

            bool background = Application.runInBackground;
            try
            {
                Application.runInBackground = true;
                bool startedAtBoot = SessionState.GetBool(Flag + ".boot", false);
                if (startedAtBoot)
                {
                    Require(AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) == Boot,
                        "The Bootstrap fixture did not select Bootstrap as the Play Mode start scene.");
                    Log("Bootstrap selected. Active scene " + SceneManager.GetActiveScene().path +
                        ". MainMenu build index " + SceneUtility.GetBuildIndexByScenePath(Scene) + ".");
                }
                await WaitFor(() =>
                {
                    var active = SceneManager.GetActiveScene();
                    return active.path == Scene;
                }, "Bootstrap to MainMenu", startedAtBoot ? 120f : 45f);
                string fixture = SessionState.GetString(Flag + ".requestedFixture", "");
                bool flyingRoboBoard = fixture is "flying-robo-v5-board96" or "flying-robo-v5-board98";
                bool flyingRoboAirborne = fixture == "flying-robo-v5-airborne91";
                bool reliabilityReplay = flyingRoboBoard || fixture == "v32-board98" || fixture.StartsWith("v31-", StringComparison.Ordinal);
                if (flyingRoboBoard || flyingRoboAirborne)
                    await ProjectSpark.FlyingRoboReplacement.Editor.SparkFlyingRoboV5Migration.VerifyPromoted(Log, sampleVoice: fixture == "flying-robo-v5-board96");
                if (startedAtBoot)
                {
                    Log("PASS Bootstrap loaded the configured MainMenu scene.");
                    if (fixture == "flying-robo-v5-transitions")
                        await ProjectSpark.FlyingRoboReplacement.Editor.SparkFlyingRoboV5Migration.VerifyLevelTransitions(Log);
                }
                else if (SessionState.GetString(Flag + ".cable", "") == "flying-robo-v5")
                    await ProjectSpark.FlyingRoboReplacement.Editor.SparkFlyingRoboV5Migration.VerifyRuntime(Log);
                else if (fixture is "v32-power1" or "v30-matrix-native" or "master-blueprint1")
                    await SparkFlightLevel20Verification.Verify(Log, fixture);
                else if (fixture == "master-player-controls")
                    await SparkPlayerControlsVerification.Verify(Log);
                else if (fixture is "master-blueprint21" or "master-blueprint25" or "master-nexus-continue21")
                    await SparkWorkstationVerification.Verify(fixture == "master-blueprint25" ? 25 : 21, Log,
                        factoryCandidate: true, nexusContinue: fixture == "master-nexus-continue21");
                else if (fixture == "omega-v12-audit")
                    await SparkOmegaAuditVerification.Verify(Log);
                else if (fixture == "omega-v19-play")
                    await SparkGrandOmegaVerification.Verify(Log);
                else if (fixture == "absolute-v30-play")
                    await SparkGrandOmegaAbsoluteVerification.Verify(Log);
                else if (fixture is "master-ability-play" or "master-functional-play")
                    await SparkMasterAbilityVerification.Verify(Log, functional: fixture == "master-functional-play");
                else if (fixture == "master-warp21")
                    await SparkMasterAbilityVerification.Verify(Log, nativeWarp: true);
                else if (fixture.StartsWith(SparkSmartMasterVerification.Prefix, StringComparison.Ordinal))
                    await SparkMasterAbilityVerification.Verify(Log, smartTrace: SessionState.GetString(Flag + ".report", ""));
                else if (SparkGrandOmegaAbsoluteVerification.TryCampaignBatch(fixture, out _, out _))
                    await SparkGrandOmegaAbsoluteVerification.Verify(Log, fixture, SessionState.GetString(Flag + ".report", ""));
                else if (fixture is "robot-visual-baseline" or "robot-visual-verify")
                    await SparkRobotVisualRepairVerification.Verify(Log, fixture == "robot-visual-baseline" ? "Before" : "Final", fixture == "robot-visual-verify");
                else if (fixture == "robot-visual-v6")
                    await SparkRobotVisualRepairVerification.Verify(Log, "Studio", true, cinematic: true);
                else if (flyingRoboAirborne)
                    await SparkAutoDrawCampaignVerification.Verify(new[] { 91 }, Log,
                        ProjectSpark.FlyingRoboReplacement.Editor.SparkFlyingRoboV5Migration.Reports, airborneSmoke: true);
                else if (SparkAutoDrawCampaignVerification.TryRequest(SessionState.GetString(Flag + ".cable", ""), out var levels))
                    await SparkAutoDrawCampaignVerification.Verify(levels, Log, Path.GetDirectoryName(SessionState.GetString(Flag + ".report", Report)));
                else if (SessionState.GetString(Flag + ".cable", "") == "v214-board99-auto")
                    await SparkPanelBoardVerification.Verify(99, Log);
                else if (SessionState.GetString(Flag + ".cable", "") == "v214-board98-auto")
                    await SparkPanelBoardVerification.Verify(98, Log, SessionState.GetBool(Flag + ".adaptiveReplay", false), reliabilityReplay,
                        verifyStationaryBoardHover: fixture == "v32-board98");
                else if (SessionState.GetString(Flag + ".cable", "") == "v214-board95-auto")
                    await SparkPanelBoardVerification.Verify(95, Log);
                else if (SessionState.GetString(Flag + ".cable", "") == "v214-board94-auto")
                    await SparkPanelBoardVerification.Verify(94, Log);
                else if (SessionState.GetString(Flag + ".cable", "") == "v214-board96-auto")
                    await SparkPanelBoardVerification.Verify(96, Log, SessionState.GetBool(Flag + ".adaptiveReplay", false), reliabilityReplay);
                else if (SessionState.GetString(Flag + ".cable", "") == "v232-board97-native")
                    await SparkPanelBoardVerification.Verify(97, Log, reliabilityReplay: reliabilityReplay);
                else if (SessionState.GetString(Flag + ".cable", "") == "v214-bound-sources")
                    await VerifyBoundSources();
                else if (fixture == "v304-absolute-cancel25")
                    await SparkWorkstationVerification.Verify(25, Log, forge: true, absolute: true, cancelAbsolute: true);
                else if (fixture is "v304-absolute21" or "v304-absolute25")
                    await SparkWorkstationVerification.Verify(fixture == "v304-absolute21" ? 21 : 25, Log, forge: true, absolute: true);
                else if (fixture is "v304-prime21" or "v304-prime25")
                    await SparkWorkstationVerification.Verify(fixture == "v304-prime21" ? 21 : 25, Log, forge: true, prime: true);
                else if (fixture is "v304-generator21" or "v304-generator25")
                    await SparkWorkstationVerification.Verify(fixture == "v304-generator21" ? 21 : 25, Log, forge: true, generator: true);
                else if (fixture is "v304-forge21" or "v304-forge25")
                    await SparkWorkstationVerification.Verify(fixture == "v304-forge21" ? 21 : 25, Log,
                        forge: true, forgeControls: fixture == "v304-forge21");
                else if (SessionState.GetString(Flag + ".cable", "") is "v232-stock21" or "v232-stock25")
                    await SparkWorkstationVerification.Verify(SessionState.GetString(Flag + ".cable", "") == "v232-stock21" ? 21 : 25, Log);
                else if (SessionState.GetString(Flag + ".cable", "") is "v25-body" or "v27-body")
                    await ProjectSpark.AdaptiveBody.Editor.SparkAdaptiveBodyDiagnostics.VerifyCampaign(Log);
                else if (SessionState.GetBool(Flag + ".flight", false))
                    await SparkFlightLevel20Verification.Verify(Log, SessionState.GetString(Flag + ".cable", ""));
                else
                    await Verify();
                Log("PASS Verification complete.");
            }
            catch (Exception error) { Log("FAIL " + error); }
            finally
            {
                Application.runInBackground = background;
                EditorApplication.ExitPlaymode();
            }
        }

        [MenuItem("Project Spark/Spark V5 Pro/AAA Laboratory/Test AAA Native Cable Visuals")]
        private static void QueueCableVisuals()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Request));
            File.WriteAllText(Request, "cable");
            EditorApplication.delayCall += Poll;
        }

        private static async Task VerifyBoundSources()
        {
            var manager = Object.FindFirstObjectByType<LevelGamePlayManager>();
            Require(manager && manager.LayoutLoader, "The live campaign manager and layout loader are required.");
            if (manager.LevelProgression) manager.LevelProgression.enabled = false;
            using var options = new SerializedObject(manager);
            options.FindProperty("enforceProgressionAccess").boolValue = false;
            options.FindProperty("autoAdvanceOnCompletion").boolValue = false;
            options.ApplyModifiedPropertiesWithoutUndo();
            int CampaignIndex(int number) => manager.GetCampaignLevelIndices().Single(i => manager.GetLevel(i).LevelNumber == number);

            var discovery = new SparkAutoDrawSourceDiscovery();
            foreach (int number in new[] { 94, 95 })
            {
                var definition = manager.GetLevel(CampaignIndex(number));
                var layout = manager.LayoutLoader.GetAuthoredPrefab(definition);
                Require(layout, $"The authored Level {number} prefab is missing.");
                string source = AssetDatabase.GetAssetPath(definition), path = AssetDatabase.GetAssetPath(layout);
                var candidate = new SparkAutoDrawFactoryBuilder.LevelCandidate
                {
                    level = number, definition = definition, layout = layout, sourcePath = source, layoutPath = path,
                    definitionGuid = AssetDatabase.AssetPathToGUID(source), layoutGuid = AssetDatabase.AssetPathToGUID(path)
                };
                var plan = SparkAutoDrawFactoryBuilder.Assess(candidate, discovery);
                var procedure = number == 94 ? SparkNativeWiringPlan.BoardProcedure.BoardFoundryCommissioning :
                    SparkNativeWiringPlan.BoardProcedure.PulseArchitectCommissioning;
                Require(plan.native?.boardProcedure == procedure && plan.issues.Count == 0 &&
                    plan.steps.Count == (number == 94 ? 141 : 189),
                    $"Level {number} Factory native adapter or action sequence failed. " + string.Join(" | ", plan.issues));
                Require(SparkUniversalConstructionEditor.TryReadBoardProcedure(definition, layout, procedure,
                    out string evidence, out string issue), issue);
                string nativeRevision = SparkNativeWiringPlan.AuthoredRevision(definition, layout, evidence);
                int attachments = number == 94 ? 42 : 60;
                string replay = File.ReadAllText($"Reports/SuperAI_v21/Evidence/v214-board{number}-auto.txt");
                Require(replay.Contains(SparkUniversalConstructionEditor.PanelBoardReplayResult(number, attachments, 6, nativeRevision),
                    StringComparison.Ordinal), $"Level {number} no longer matches the verified board revision.");
                Log($"PASS Level {number} Factory resolved {plan.steps.Count} native actions, and the live authored revision matches the passed full replay.");
            }

            int slot = CampaignIndex(25);
            var level25 = manager.GetLevel(slot);
            Require(manager.StartLevel(slot), "The native Level 25 layout did not load.");
            await WaitFor(() => manager.ActiveLevel == level25 && manager.LayoutLoader.ActiveLayout &&
                manager.LayoutLoader.ActiveBindings && manager.CircuitSystem, "Level 25 loaded bindings");
            var bindings = manager.LayoutLoader.ActiveBindings;
            SparkSwitch CheckSwitch(string componentId, string inputId, string outputId)
            {
                Require(bindings.TryGetComponent(componentId, out var component) && component is SparkSwitch,
                    "Missing active native switch " + componentId);
                var control = (SparkSwitch)component;
                Require(bindings.TryGetTerminal(inputId, out var input) && input == control.InputTerminal && input.Owner == control &&
                    bindings.TryGetTerminal(outputId, out var output) && output == control.OutputTerminal && output.Owner == control &&
                    control.TryGetComponent<SwitchLeverController>(out var lever) && lever.Switch == control,
                    "The bound native contacts or lever do not belong to " + componentId);
                return control;
            }
            var a = CheckSwitch("Power_Switch", "SwitchInput", "SwitchOutput");
            var b = CheckSwitch("Power_Switch_B", "SwitchB_Input", "SwitchB_Output");
            Require(a != b && a.InputTerminal != b.InputTerminal && a.OutputTerminal != b.OutputTerminal,
                "The active Level 25 switches must have independent native contacts.");
            Log("PASS Level 25 resolved two independent live switches, their own levers and all four terminal bindings. No construction action was dispatched.");
        }

        private static async Task Verify()
        {
            var directors = Object.FindObjectsByType<SparkNativeWireDirector>(FindObjectsSortMode.None);
            var manager = Object.FindFirstObjectByType<LevelGamePlayManager>();
            Require(directors.Length == 1 && manager, $"Expected one native director and active manager, found {directors.Length} directors.");
            var director = directors[0];
            var executive = director.GetComponent<SparkProExecutive>();
            var port = director.GetComponent<SparkAINativeSignalWirePort>();
            var agent = director.GetComponent<NavMeshAgent>();
            Require(executive && port && agent, "Spark's native wiring components are absent.");
            var directorBindings = new SerializedObject(director);
            var workbench = directorBindings.FindProperty("workbench").objectReferenceValue as SparkWorkbenchNavigation;
            var builder = new SerializedObject(port).FindProperty("playerBuilder").objectReferenceValue as SignalWireBuilder;
            Require(workbench && builder && Object.FindObjectsByType<SparkAINativeSignalWirePort>(FindObjectsSortMode.None).Length == 1,
                "Expected one tabletop, one native wire port and its bound player builder.");
            var table = workbench.GetComponent<BoxCollider>().bounds;
            Log($"Table {table.size.x:F2} × {table.size.z:F2} at y={table.max.y:F3}. Spark starts at {agent.transform.position:F2}.");

            await WaitFor(() => executive.ActiveLevelManager == manager, "MainMenu Spark Live session binding");
            executive.SetSpeakAnswers(false);
            if (manager.LevelProgression) manager.LevelProgression.enabled = false;
            var managerSettings = new SerializedObject(manager);
            managerSettings.FindProperty("enforceProgressionAccess").boolValue = false;
            managerSettings.FindProperty("autoAdvanceOnCompletion").boolValue = false;
            managerSettings.ApplyModifiedPropertiesWithoutUndo();
            int level1 = manager.GetCampaignLevelIndices().Single(index => manager.GetLevel(index).LevelNumber == 1);
            int level2 = manager.GetCampaignLevelIndices().Single(index => manager.GetLevel(index).LevelNumber == 2);
            Require(manager.StartLevel(level1), "Level manager failed to start Level 1.");
            await WaitFor(() => SparkAILevelContext.Capture(manager).HasEvaluation && port.IsConfigured, "native layout and wire builder");

            var level = SparkAILevelContext.Capture(manager);
            var circuit = manager.CircuitSystem;
            var bindings = level.Layout.SceneBindings;
            bool sourceFound = bindings.TryGetTerminal(Source, out var a);
            bool destinationFound = bindings.TryGetTerminal(Destination, out var b);
            Require(sourceFound && destinationFound && a && b, "Level 1 return terminals are missing.");
            Require(!circuit.HasConnectionBetween(a, b), "Level 1 return terminals already connected.");
            Log($"Level 1 terminals {Source} {a.transform.position:F2}, {Destination} {b.transform.position:F2}.");

            Ask(executive, "draw wire from " + Source + " to " + Destination, "No circuit change yet");
            await Task.Delay(100);
            Require(!director.IsBusy && !builder.IsDrawing && !circuit.HasConnectionBetween(a, b),
                "Wire preview must not start movement or cable creation.");
            Log("PASS Preview waits for confirmation.");

            Ask(executive, "confirm wire", "walking to the source");
            Require(agent.isOnNavMesh && Mathf.Abs(agent.transform.position.y - table.max.y) < .2f,
                "Spark did not attach to the tabletop at its real elevation.");
            var start = agent.transform.position;
            await WaitFor(() => builder.IsDrawing || !director.IsBusy, "native source attachment");
            Require(builder.IsDrawing && !circuit.HasConnectionBetween(a, b), director.LastStatus);
            float traveled = Vector3.Distance(start, agent.transform.position);
            Require(traveled > .35f, "Spark's position did not move on the tabletop before source attachment.");
            Log($"PASS Spark reached the real source stance after moving {traveled:F2} units.");

            Ask(executive, "cancel wire", "cancelled");
            Require(!director.IsBusy && !builder.IsDrawing && !agent.hasPath && !circuit.HasConnectionBetween(a, b),
                "Cancel must release the builder and leave topology unchanged.");
            Log("PASS Cancel stopped movement and removed the in-progress cable.");

            Ask(executive, "draw wire from " + Source + " to " + Destination, "No circuit change yet");
            Ask(executive, "confirm wire", "walking to the source");
            var beforeDestination = agent.transform.position;
            await WaitFor(() => !director.IsBusy, "native route completion");
            Require(circuit.HasConnectionBetween(a, b), director.LastStatus);
            ulong wire = port.LastAIConnectionId;
            var registries = Object.FindObjectsByType<SparkWireRegistry>(FindObjectsSortMode.None);
            Require(wire != 0 && circuit.HasConnection(wire) && registries.Any(registry => registry.TryGetWire(wire, out _)),
                "Completed cable must exist in both native topology and the wire registry.");
            Require(agent.isOnNavMesh && !agent.hasPath && Vector3.Distance(beforeDestination, agent.transform.position) > .35f,
                "Spark did not walk to the destination stance.");
            Log($"PASS Spark walked to the destination and committed native visual/electrical wire {wire}.");
            Ask(executive, "undo last AI wire", "Last AI-native wire removed");
            Require(!circuit.HasConnectionBetween(a, b), "Undo left a circuit connection.");

            executive.SetExaminationMode(true);
            executive.Ask("draw wire from " + Source + " to " + Destination);
            Require(executive.LastAnswer.Contains("Independent examination") && !director.IsBusy &&
                !circuit.HasConnectionBetween(a, b), "Independent examination failed to block assistance.");
            executive.SetExaminationMode(false);
            Log("PASS Independent examination blocked wiring.");

            Ask(executive, "draw wire from " + Source + " to " + Destination, "No circuit change yet");
            var blocked = new GameObject("Verification obstruction");
            blocked.transform.SetParent(level.Layout.transform, true);
            blocked.transform.position = new Vector3(table.center.x, table.max.y + .3f, table.center.z);
            blocked.AddComponent<BoxCollider>().size = new Vector3(table.size.x + 1f, .6f, table.size.z + 1f);
            Physics.SyncTransforms();
            executive.Ask("confirm wire");
            Require(!director.IsBusy && !builder.IsDrawing && !circuit.HasConnectionBetween(a, b) &&
                !executive.LastAnswer.Contains("walking to the source"), "Clearance was bypassed by a blocked table.");
            Log("PASS Full tabletop obstruction blocked the action. " + executive.LastAnswer);
            blocked.SetActive(false);
            Object.Destroy(blocked);

            Ask(executive, "draw wire from " + Source + " to " + Destination, "No circuit change yet");
            Ask(executive, "confirm wire", "walking to the source");
            Require(manager.StartLevel(level2), "Level manager failed to switch to Level 2.");
            await WaitFor(() => !director.IsBusy, "level switch cancellation");
            Require(!builder.IsDrawing && !agent.hasPath, "Level switch left a wire gesture or walk active.");
            Log("PASS Switching levels cancelled the in-progress action.");
        }

        private static void Ask(SparkProExecutive executive, string question, string expected)
        {
            executive.Ask(question);
            Require(executive.LastAnswer.Contains(expected, StringComparison.OrdinalIgnoreCase), executive.LastAnswer);
        }

        private static async Task WaitFor(Func<bool> check, string stage, float seconds = 45f)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!check())
            {
                Require(Time.realtimeSinceStartup < deadline, "Timed out waiting for " + stage);
                await Task.Delay(20);
            }
        }

        private static void Require(bool condition, string failure)
        {
            if (!condition) throw new InvalidOperationException(failure);
        }

        private static void Log(string line) =>
            File.AppendAllText(SessionState.GetString(Flag + ".report", Report), line + Environment.NewLine);
    }
}
