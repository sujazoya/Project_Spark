#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using ProjectSpark.Gameplay;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static class SparkV30561SupervisorVerification
    {
        private const string Menu = "Project Spark/Grand OMEGA V30.5/Verify supervisor inspection (Level 21)";

        [MenuItem(Menu)]
        private static void Run()
        {
            var log = new StringBuilder();
            log.AppendLine("V30.5.6 supervisor inspection verification (Editor only)");
            log.AppendLine(DateTimeOffset.Now.ToString("O"));
            SparkSelectionController selection = null;
            Action<SparkSelectable, SparkSelectable> changed = null;
            try
            {
                Require(EditorApplication.isPlaying, "Run in Play Mode on Level 21.");
                SparkProExecutive exec = null;
                foreach (var candidate in UnityEngine.Object.FindObjectsByType<SparkProExecutive>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (!candidate.isActiveAndEnabled || !candidate.ActiveLevelManager || !candidate.ActiveLevelManager.ActiveLevel || candidate.ActiveLevelManager.ActiveLevel.LevelNumber != 21) continue;
                    Require(exec == null, "Multiple active Level 21 executives.");
                    exec = candidate;
                }
                Require(exec != null, "No active Level 21 executive.");
                var manager = exec.ActiveLevelManager;
                Require(manager.IsPlaying && manager.LayoutLoader && manager.LayoutLoader.ActiveLayout && manager.CircuitSystem, "Active playing layout/circuit required.");
                Require(!exec.ExamMode && !exec.SuperAbilityWarning && !exec.IsProcessing, "Executive must be idle and outside exam or warning state.");
                var layout = manager.LayoutLoader.ActiveLayout;
                var level = manager.ActiveLevel;
                selection = exec.ActiveSelectionController;
                Require(selection != null && selection.SelectedObject != null, "Select the actual Level 21 resistor before running.");
                var target = selection.SelectedObject;
                Require(target.name.StartsWith("Resistor_1 k", StringComparison.Ordinal) && target.isActiveAndEnabled && target.transform.IsChildOf(layout.transform), "Select the installed 1 kOhm resistor in the active layout.");
                int topology = manager.CircuitSystem.TopologyVersion;
                int transitions = 0;
                changed = (oldTarget, newTarget) => { transitions++; log.AppendLine("SelectionChanged: " + (oldTarget ? oldTarget.name : "none") + " -> " + (newTarget ? newTarget.name : "none")); };
                selection.SelectionChanged += changed;
                log.AppendLine("Selected: " + target.name + "; instance=" + target.GetInstanceID() + "; topology=" + topology + "; frame=" + Time.frameCount);

                void CheckContext()
                {
                    Require(exec && exec.ActiveLevelManager == manager && manager && manager.IsPlaying && manager.ActiveLevel == level && manager.LayoutLoader && manager.LayoutLoader.ActiveLayout == layout, "Level/layout/state changed.");
                    Require(manager.CircuitSystem && manager.CircuitSystem.TopologyVersion == topology, "Topology changed.");
                    Require(exec.ActiveSelectionController == selection && target && target.isActiveAndEnabled && selection.SelectedObject == target && transitions == 0, "Selection changed during command sequence.");
                    Require(!exec.SuperAbilityWarning && !exec.ExamMode, "Safety/exam state changed.");
                }
                string Ask(string command)
                {
                    CheckContext();
                    string answer = null;
                    Action<string> received = value => answer = value;
                    exec.AnswerReady += received;
                    try { exec.Ask(command); }
                    finally { exec.AnswerReady -= received; }
                    log.AppendLine("COMMAND: " + command);
                    log.AppendLine(answer ?? "NO SYNCHRONOUS RESPONSE");
                    CheckContext();
                    Require(!string.IsNullOrEmpty(answer), "No fresh synchronous executive response.");
                    return answer;
                }
                Require(Ask("spark ability supervisor self test").StartsWith("SUPERVISOR policy self-test 1024/1024.", StringComparison.Ordinal), "Supervisor policy self-test did not pass.");
                Require(Ask("spark ability workflow status").StartsWith("No staged workflow.", StringComparison.Ordinal), "Existing workflow present; clear it explicitly before testing.");
                string status = Ask("spark ability supervisor status");
                Require(status.StartsWith("SUPERVISOR | READY |", StringComparison.Ordinal), "Supervisor is not READY. Review the full status above.");
                Require(status.Contains("engineering mode=Manual |") && status.Contains("pending native review=False"), "Use Manual mode with no pending native review.");
                string plan = Ask("spark ability supervisor inspect");
                Require(HasLine(plan, "WORKFLOW PLAN ONLY:"), "Supervisor did not create the inspection plan.");
                string diagnosis = Ask("spark ability supervisor next");
                Require(HasLine(diagnosis, "WORKFLOW STAGE 1/2:"), "Supervisor did not verify fresh PHOENIX capture.");
                string preview = Ask("spark ability supervisor next");
                Require(HasLine(preview, "WORKFLOW PREVIEW HANDOFF 2/2:"), "Supervisor did not verify WARP preview handoff.");
                string history = Ask("spark ability supervisor history");
                Require(HasLine(history, "SUPERVISOR HISTORY | Historical decisions only;"), "Decision history unavailable.");
                log.AppendLine("PASS: supervisor policy and both manual planning stages completed through executive; selected instance and topology unchanged. No physical approval command submitted.");
                log.AppendLine("Manual planning only: this does not certify Auto run, construction, UI click handling or native flight. Exit Play Mode without executing the pending WARP preview.");
            }
            catch (Exception e) { log.AppendLine("FAIL: " + e.Message); }
            finally
            {
                if (selection && changed != null) selection.SelectionChanged -= changed;
                var dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Reports", "Grand_Omega_V30_5");
                Directory.CreateDirectory(dir);
                var path = Path.Combine(dir, "v305-supervisor21_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".txt");
                File.WriteAllText(path, log.ToString(), Encoding.UTF8);
                Debug.Log("[Spark Supervisor Verification] Report: " + path + "\n" + log);
            }
        }
        private static bool HasLine(string response, string prefix)
        {
            foreach (string line in response.Split('\n'))
                if (line.StartsWith(prefix, StringComparison.Ordinal)) return true;
            return false;
        }
        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
#endif
