using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ProjectSpark.Gameplay;
using ProjectSpark.SparkV5.Pro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectSpark.AutoQA.Editor
{
    public sealed partial class SparkAutoQAStudio
    {
        internal const string MechanicalComparisonRequest = "animation-mechanical-v5";
        private string comparisonEvidenceRoot;

        [MenuItem("Project Spark/QA Studio/Run Level 21 Mechanical Continuity V5 A-B")]
        private static void QueueMechanicalComparison()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || File.Exists(WorkbenchQueue))
            {
                Debug.LogWarning("Return to Edit Mode and let the current Workbench job finish before starting a comparison.");
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(WorkbenchQueue));
            AtomicWrite("Logs/SparkWorkbench/player-execution.request", MechanicalComparisonRequest);
            AtomicWrite(WorkbenchQueue, "master-player-controls");
        }

        [Serializable] private sealed class MechanicalPass
        {
            public string variant, sceneSha256, authoredScope, target, targetKey, graphics;
            public bool nativeLinkContinuityV5, parkInspectionSiblingV5;
            public int targetFps, recordingFps, width, height;
            public float sampleHz;
        }

        internal static async Task RunMechanicalComparison(SparkProExecutive owner, Func<Button, bool, Task> click,
            Func<bool> checkpointPreserved, Action<string> log)
        {
            var tool = CreateInstance<SparkAutoQAStudio>();
            string sceneHash = SceneHash(RecoveryScene);
            int previousVsync = QualitySettings.vSyncCount;
            int previousFps = Application.targetFrameRate;
            bool previousSpeech = owner.SpeakAnswers;
            bool initialContinuity = false, initialParking = false;
            try
            {
                tool.Bind();
                if (!tool.rig || tool.executive != owner || tool.rig.gameObject.scene.path != RecoveryScene || !checkpointPreserved())
                    throw new InvalidOperationException("The existing final rig, saved MainMenu or player checkpoint is unavailable.");
                initialContinuity = tool.rig.nativeLinkContinuityV5;
                initialParking = tool.rig.parkInspectionSiblingV5;
                log($"V5 active rig flags: continuity={initialContinuity}, sibling parking={initialParking}.");
                if (!initialContinuity || !initialParking)
                    throw new InvalidOperationException("The active saved rig is not configured with both V5 flags enabled.");
                var manager = owner.ActiveLevelManager;
                var layout = manager.LayoutLoader.ActiveLayout;
                var part = layout.GetComponentsInChildren<SparkResistor>(false).Single(item => item.name == "Resistor_1 kΩ" &&
                    Mathf.Abs(item.ResistanceOhms - 1000f) <= .01f);
                if (owner.ActiveSelectionController.SelectedObject)
                    throw new InvalidOperationException("An existing player selection is present.");

                owner.SetSpeakAnswers(false);
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = 30;
                string authoring = Scope(manager);
                string comparison = Path.Combine(RecoveryRoot, "MechanicalContinuityV5", "Matched_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
                tool.inputReplay = click;
                tool.profile = new Profile { restoreTarget = true, targetName = part.name, targetLayout = layout.name,
                    targetKey = TargetKey(part, layout.transform) };

                foreach (bool v5 in new[] { false, true })
                {
                    if (!EditorApplication.isPlaying) return;
                    tool.rig.nativeLinkContinuityV5 = v5;
                    tool.rig.parkInspectionSiblingV5 = v5;
                    await WaitFor(() => tool.rig.HasStableRestPose && tool.rig.nativeArms.AreOriginalArmsResting && !tool.Busy(), "settled original hand pose", 15f);
                    string variant = v5 ? "V5" : "Baseline";
                    tool.comparisonEvidenceRoot = Path.Combine(comparison, variant);
                    tool.BeginGuided(GuidedSteps().Take(3).ToArray());
                    if (!tool.running) throw new InvalidOperationException(tool.status);
                    var metadata = new MechanicalPass { variant = variant, sceneSha256 = sceneHash, authoredScope = authoring,
                        target = part.name, targetKey = tool.profile.targetKey, graphics = SystemInfo.graphicsDeviceType.ToString(),
                        nativeLinkContinuityV5 = v5, parkInspectionSiblingV5 = v5, targetFps = Application.targetFrameRate,
                        recordingFps = tool.profile.fps, width = tool.profile.width, height = tool.profile.width * 9 / 16, sampleHz = tool.profile.sampleHz };
                    AtomicWrite(Path.Combine(tool.folder, "Match_Configuration.json"), JsonUtility.ToJson(metadata, true));
                    File.AppendAllText(Path.Combine(comparison, "Run_Paths.txt"), variant + " | " + tool.folder + Environment.NewLine);
                    log($"V5 A/B {variant} | {tool.folder}");
                    await tool.WaitUntilManualDecisionsFinish();
                    if (!EditorApplication.isPlaying) return;
                    foreach (var row in tool.report.results) log($"V5 A/B {variant} {row.result} | {row.name} | {row.note}");
                    if (!checkpointPreserved() || SceneHash(RecoveryScene) != sceneHash || Scope(manager) != authoring)
                        throw new InvalidOperationException("MainMenu bytes, player progress or the authored layout changed during the comparison.");
                    if (tool.report.results.Count != 3 || tool.report.results.Any(row => row.result != "Passed")) return;
                }
            }
            finally
            {
                tool.Finish("Mechanical continuity comparison ended");
                if (tool.rig && EditorApplication.isPlaying)
                {
                    tool.rig.nativeLinkContinuityV5 = initialContinuity;
                    tool.rig.parkInspectionSiblingV5 = initialParking;
                }
                if (owner) owner.SetSpeakAnswers(previousSpeech);
                QualitySettings.vSyncCount = previousVsync;
                Application.targetFrameRate = previousFps;
                DestroyImmediate(tool);
            }
        }
    }
}
