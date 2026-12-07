using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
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
        private const string RecoveryScene = "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";
        private const string WorkbenchQueue = "Logs/SparkWorkbench/run.request";
        internal const string RecoveryRequestPath = "Logs/SparkWorkbench/qa-recovery.request.json";
        internal const string RecoveryFixture = "animation-recover";

        [Serializable]
        private sealed class RecoveryRequest
        {
            public string run, action, requested;
            public int stage = -1;
        }

        [Serializable]
        private sealed class RecoveryLink
        {
            public string run, sourceRun, sourceRequest, status, updated;
            public int level;
        }

        private Step[] recoveryPlan;
        private int[] recoveryIndexes;
        private string recoveredFrom, expiredRequest, sceneDigest;
        private bool openedSavedRun;
        private int failedStageSelection;

        private static string RecoveryRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Reports", "Spark_Auto_QA", "Ultimate_Certification"));

        private static string SceneHash(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return "";
            using var stream = File.OpenRead(path);
            using var hash = SHA256.Create();
            return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "");
        }

        private static string SafeRunPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new InvalidDataException("The recovery request has no source run.");
            string fullPath = Path.GetFullPath(Path.Combine(RecoveryRoot, path));
            if (!string.Equals(Path.GetDirectoryName(fullPath), RecoveryRoot, StringComparison.OrdinalIgnoreCase) ||
                !Directory.Exists(fullPath)) throw new InvalidDataException("Select an existing run in the QA evidence folder.");
            return fullPath;
        }

        private static Checkpoint ReadRecoveryCheckpoint(string run)
        {
            string path = Path.Combine(SafeRunPath(run), "Progress_Checkpoint.json");
            Checkpoint checkpoint = null;
            foreach (string candidate in new[] { path, path + ".next" })
            {
                if (!File.Exists(candidate)) continue;
                try { checkpoint = JsonUtility.FromJson<Checkpoint>(File.ReadAllText(candidate)); }
                catch (ArgumentException) { continue; }
                if (checkpoint?.profile != null && checkpoint.steps is { Length: > 0 } && checkpoint.results != null &&
                    checkpoint.level > 0 && checkpoint.scene == RecoveryScene && !string.IsNullOrEmpty(checkpoint.scope))
                    return checkpoint;
            }
            throw new InvalidDataException("The run has no usable checkpoint for the saved MainMenu and an authored level.");
        }

        private static string LatestRecoveryRun()
        {
            if (!Directory.Exists(RecoveryRoot)) return null;
            // A crash can leave a committed checkpoint newer than the locator or a temporary write.
            var candidates = Directory.GetDirectories(RecoveryRoot)
                .Select(path => (path, checkpoint: Path.Combine(path, "Progress_Checkpoint.json")))
                .Where(item => File.Exists(item.checkpoint) || File.Exists(item.checkpoint + ".next"))
                .OrderByDescending(item => File.Exists(item.checkpoint) ? File.GetLastWriteTimeUtc(item.checkpoint) : File.GetLastWriteTimeUtc(item.checkpoint + ".next"));
            foreach (var candidate in candidates)
            {
                try { ReadRecoveryCheckpoint(candidate.path); return candidate.path; }
                catch (IOException) { }
                catch (InvalidDataException) { }
            }
            return null;
        }

        private static Dictionary<int, Result> PriorResults(Checkpoint checkpoint) => checkpoint.results
            .Where(row => row != null && row.stepIndex >= 0 && row.stepIndex < checkpoint.steps.Length)
            .GroupBy(row => row.stepIndex).ToDictionary(group => group.Key, group => group.Last());

        private static bool Retryable(Result result) => result.result is "Running" or "Interrupted" or "Awaiting player confirmation" or
            "Blocked" or "Timeout" or "Unverified" or "Invalid samples" or "Errors observed";

        private static int[] RecoveryStages(Checkpoint checkpoint, RecoveryRequest request)
        {
            var known = PriorResults(checkpoint);
            if (request.action == "restart")
            {
                if (known.TryGetValue(request.stage, out var stage) && Retryable(stage) && checkpoint.steps[request.stage].enabled)
                    return new[] { request.stage };
                throw new InvalidOperationException("Choose an unfinished or failed stage from the checkpoint.");
            }
            if (request.action == "interrupted" && !known.Values.Any(row => row.result is "Running" or "Interrupted" or "Awaiting player confirmation"))
                throw new InvalidOperationException("This checkpoint has no interrupted stage. Use Resume Previous Session or Restart Failed Stage.");

            return Enumerable.Range(0, checkpoint.steps.Length)
                .Where(i => checkpoint.steps[i].enabled && (!known.TryGetValue(i, out var prior) || Retryable(prior))).ToArray();
        }

        internal static int RequestedRecoveryLevel() => ReadRecoveryCheckpoint(ReadRecoveryRequest().run).level;

        private static RecoveryRequest ReadRecoveryRequest()
        {
            var request = JsonUtility.FromJson<RecoveryRequest>(File.ReadAllText(RecoveryRequestPath));
            if (request == null || request.action is not ("resume" or "restart" or "interrupted"))
                throw new InvalidDataException("The QA recovery request is invalid.");
            return request;
        }

        private void DrawRecoveryControls()
        {
            if (running || activeGuided && activeGuided != this && activeGuided.running) return;
            if (GUILayout.Button("Recover Interrupted Audit")) QueueRecovery("interrupted", -1, true);
            if (GUILayout.Button("Resume Previous Session")) QueueRecovery("resume", -1, false);
            try
            {
                string run = openedSavedRun ? folder : LatestRecoveryRun();
                if (run == null) return;
                var checkpoint = ReadRecoveryCheckpoint(run);
                var failed = PriorResults(checkpoint).Values.Where(Retryable).OrderBy(row => row.stepIndex).ToArray();
                if (failed.Length == 0) return;
                failedStageSelection = EditorGUILayout.Popup("Unfinished stage", Mathf.Clamp(failedStageSelection, 0, failed.Length - 1),
                    failed.Select(row => row.name + " · " + row.result).ToArray());
                if (GUILayout.Button("Restart Failed Stage")) QueueRecovery("restart", failed[failedStageSelection].stepIndex, false);
            }
            catch (Exception exception) { EditorGUILayout.HelpBox(exception.Message, MessageType.Info); }
        }

        private void QueueRecovery(string action, int stage, bool latest)
        {
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("Return to Edit Mode before recovering an isolated session. Live operations stay under Spark Live control.");
                if (File.Exists(WorkbenchQueue)) throw new InvalidOperationException("Another Workbench replay is queued.");
                string run = latest || !openedSavedRun ? LatestRecoveryRun() : folder;
                var request = new RecoveryRequest { run = SafeRunPath(run), action = action, stage = stage,
                    requested = DateTimeOffset.Now.ToString("o") };
                var checkpoint = ReadRecoveryCheckpoint(request.run);
                if (RecoveryStages(checkpoint, request).Length == 0)
                    throw new InvalidOperationException("All enabled stages already have a recorded outcome.");
                Directory.CreateDirectory(Path.GetDirectoryName(WorkbenchQueue));
                AtomicWrite(RecoveryRequestPath, JsonUtility.ToJson(request, true));
                AtomicWrite("Logs/SparkWorkbench/player-execution.request", RecoveryFixture);
                AtomicWrite(WorkbenchQueue, "master-player-controls");
                status = "Recovery queued for the saved MainMenu and Level " + checkpoint.level + ".";
            }
            catch (Exception exception) { status = "Recovery unavailable. " + exception.Message; }
        }

        internal static async Task RunRecovery(SparkProExecutive owner, Func<Button, bool, Task> click,
            Func<bool> checkpointPreserved, Action<string> log)
        {
            var request = ReadRecoveryRequest();
            string previousRun = SafeRunPath(request.run);
            var checkpoint = ReadRecoveryCheckpoint(previousRun);
            var stages = RecoveryStages(checkpoint, request);
            if (stages.Length == 0 || !checkpointPreserved()) throw new InvalidOperationException("No recoverable stages or the player checkpoint changed.");
            var tool = CreateInstance<SparkAutoQAStudio>();
            bool previousSpeech = owner.SpeakAnswers;
            try
            {
                tool.Bind();
                if (tool.executive != owner || !tool.rig || !tool.panel || !owner.ActiveSelectionController ||
                    checkpoint.scene != tool.rig.gameObject.scene.path || owner.ActiveLevelManager.ActiveLevel.LevelNumber != checkpoint.level ||
                    checkpoint.scope != Scope(owner.ActiveLevelManager) || tool.Busy())
                    throw new InvalidOperationException("The saved level revision, original rig or idle Spark Live binding did not match the checkpoint.");
                if (!string.IsNullOrEmpty(checkpoint.sceneDigest) && checkpoint.sceneDigest != SceneHash(checkpoint.scene))
                    throw new InvalidOperationException("The saved MainMenu changed since this checkpoint. Start a new audit for the edited scene.");

                tool.recoveryPlan = checkpoint.steps;
                tool.recoveryIndexes = stages;
                tool.recoveredFrom = previousRun;
                tool.profile = checkpoint.profile;
                tool.profile.steps = checkpoint.steps.ToList();
                tool.retrySteps = stages.Select(i => checkpoint.steps[i]).ToList();
                if (tool.retrySteps.Any(step => step.kind == Kind.PlayerCommand) &&
                    tool.retrySteps.Any(step => step.command is "spark ability motion left" or "spark ability motion right" or
                        "spark ability motion dual" or "draw current level"))
                    tool.profile.guided = true;
                tool.certification = checkpoint.certification || checkpoint.profile.guided;
                tool.inputReplay = click;
                tool.observeOnly = false;
                var previousGate = ReadPreviousGate(previousRun, checkpoint);
                if (previousGate != null)
                {
                    if (tool.WorkflowObject() is SparkNexusWorkflow workflow && workflow.RequestId.ToString() == previousGate.request)
                        throw new InvalidOperationException("The previous native request is still active. Resolve it in Spark Live before recovering.");
                    tool.expiredRequest = previousGate.request;
                }
                if (tool.retrySteps.Exists(NeedsMotionSelection))
                {
                    var candidate = tool.ResolvePinned(out string detail);
                    if (!tool.profile.restoreTarget || !candidate || owner.ActiveSelectionController.SelectedObject)
                        throw new InvalidOperationException("Recovery requires an empty selection and its exact authored target. " + detail);
                    float expectedOhms = checkpoint.targetResistanceOhms;
                    if (expectedOhms <= 0f && checkpoint.level == 21 && tool.profile.targetName == "Resistor_1 kΩ") expectedOhms = 1000f;
                    if (expectedOhms > 0f && (!(candidate is SparkResistor resistor) || Mathf.Abs(resistor.ResistanceOhms - expectedOhms) > .01f))
                        throw new InvalidOperationException("The authored resistor value no longer matches the recorded target.");
                    log($"PASS QA recovery resolved {candidate.name} at its recorded hierarchy key" +
                        (expectedOhms > 0f ? $" and verified its {expectedOhms:F0} Ω nominal value." : "."));
                }
                log($"PASS QA recovery checked the saved {Path.GetFileName(checkpoint.scene)}, Level {checkpoint.level}, existing Spark Live and authored dependency revision.");
                if (previousGate != null) log("PASS Expired request omitted from fresh runtime: " + previousGate.request);
                owner.SetSpeakAnswers(checkpoint.speakAnswers || checkpoint.profile.guided);
                if (checkpoint.profile.guided) activeGuided = tool;
                tool.Begin();
                if (!tool.running) throw new InvalidOperationException(tool.status);
                log("QA RECOVERY | " + tool.folder);
                await tool.WaitUntilManualDecisionsFinish();
                foreach (var result in tool.report.results) log($"QA {result.result} | {result.name} | {result.note}");
                if (!checkpointPreserved()) throw new InvalidOperationException("The saved player checkpoint changed during recovery.");
            }
            finally
            {
                tool.Finish("Recovery session ended");
                if (owner) owner.SetSpeakAnswers(previousSpeech);
                DestroyImmediate(tool);
            }
        }

        private static PlayerGate ReadPreviousGate(string run, Checkpoint checkpoint)
        {
            int index = checkpoint.index;
            string path = Path.Combine(run, $"{index + 1:00}-player-decision.json");
            return index >= 0 && File.Exists(path) ? JsonUtility.FromJson<PlayerGate>(File.ReadAllText(path)) : null;
        }

        private void RecordInterruptedGate(string reason)
        {
            if (playerGate?.state != "Awaiting player confirmation" || string.IsNullOrEmpty(folder) ||
                !(reason is "Play Mode ended" or "Assembly reload" or "Scene/rig unavailable" ||
                  reason.StartsWith("Active layout changed", StringComparison.Ordinal))) return;
            try
            {
                var archive = JsonUtility.FromJson<PlayerGate>(JsonUtility.ToJson(playerGate));
                archive.state = "Interrupted; request expired";
                archive.detail = reason;
                string json = JsonUtility.ToJson(archive, true);
                AtomicWrite(Path.Combine(folder, "Expired_Player_Gate.json"), json);
                string marker = Path.Combine(RecoveryRoot, "Guided_Player_Gate.json");
                if (File.Exists(marker) && JsonUtility.FromJson<PlayerGate>(File.ReadAllText(marker))?.request == archive.request)
                    AtomicWrite(marker, json);
                Event("guided_request_expired", archive.request + " | " + reason);
            }
            catch (Exception error) { Event("guided_expiration_log_failed", error.Message); }
        }

        private int LogicalStageIndex => index < 0 ? -1 : recoveryIndexes != null && index < recoveryIndexes.Length ? recoveryIndexes[index] : index;

        private void LoadPriorOutcomes()
        {
            if (string.IsNullOrEmpty(recoveredFrom)) return;
            var backup = ReadRecoveryCheckpoint(recoveredFrom);
            var restart = new HashSet<int>(recoveryIndexes);
            foreach (var pair in PriorResults(backup).OrderBy(pair => pair.Key))
            {
                if (restart.Contains(pair.Key)) continue;
                if (string.IsNullOrEmpty(pair.Value.evidenceRun)) pair.Value.evidenceRun = Path.GetFileName(recoveredFrom);
                report.results.Add(pair.Value);
            }
        }

        private void PersistRecoveryLink()
        {
            if (comparisonEvidenceRoot != null || string.IsNullOrEmpty(attemptScope) || report.scene != RecoveryScene) return;
            var link = new RecoveryLink { run = Path.GetFileName(folder), sourceRun = Path.GetFileName(recoveredFrom),
                sourceRequest = expiredRequest, status = report.status, updated = DateTimeOffset.Now.ToString("o"), level = report.level };
            string json = JsonUtility.ToJson(link, true);
            AtomicWrite(Path.Combine(RecoveryRoot, "Latest_Recovery_Audit.json"), json);
            if (!string.IsNullOrEmpty(recoveredFrom)) AtomicWrite(Path.Combine(folder, "Recovered_From.json"), json);
        }
    }
}
