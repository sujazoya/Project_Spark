using System;
using ProjectSpark.AdaptiveBody;
using ProjectSpark.AutoDrawAdvanced;
using ProjectSpark.AutoDrawFactory;
using ProjectSpark.SparkV5.Pro;
using UnityEngine;

namespace ProjectSpark.UnifiedEngineering
{
    /// <summary>
    /// Additive safety/status coordination. It NEVER touches electrical topology,
    /// changes approval state or claims the physical tool. All native execution
    /// remains exclusively in the project's existing Engineering Hub/Factory.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SparkUnifiedEngineeringCoordinator : MonoBehaviour
    {
        public enum RunStatus { Inactive, Ready, Executing, Paused, Blocked, Completed }
        [SerializeField] private bool showRuntimeDiagnostics = true;

        private SparkEngineeringControlHub hub;
        private SparkProExecutive executive;
        private SparkAdaptiveBodyOrchestrator body;
        private SparkAutoDrawAdvancedControl advancedControl;
        private SparkAutoDrawRuntime factoryRuntime;
        private RunStatus status;
        private string message = "Not initialized";
        private string statusHeading = "SPARK UNIFIED ENGINEERING  |  Inactive";
        private string diagnosticText;
        public bool BoardWorkspaceActive { get; set; }
        private (bool hasExecutive, SparkEngineeringControlHub.ExecutionPhase? phase, bool hasAdvanced,
            bool hasFactory, SparkAdaptiveBodyOrchestrator.State? bodyState, bool exam) diagnosticState;

        public RunStatus Status => status;
        public string LastMessage => message;
        public event Action<RunStatus, string> StatusChanged;

        private void OnEnable() => Bind();

        private void OnDisable()
        {
            if (hub) hub.StateChanged -= RefreshStatus;
        }

        public void Bind()
        {
            if (hub) hub.StateChanged -= RefreshStatus;
            hub = GetComponent<SparkEngineeringControlHub>();
            executive = GetComponent<SparkProExecutive>();
            body = GetComponent<SparkAdaptiveBodyOrchestrator>();
            advancedControl = GetComponent<SparkAutoDrawAdvancedControl>();
            factoryRuntime = GetComponent<SparkAutoDrawRuntime>();
            if (hub && isActiveAndEnabled) hub.StateChanged += RefreshStatus;
            RefreshStatus();
        }

        private void RefreshStatus() => SetStatus(hub ? hub.LastMessage : "Engineering Hub missing");

        private string SetStatus(string detail)
        {
            var next = !hub || !executive || executive.ExamMode ? RunStatus.Blocked : hub.Phase switch
            {
                SparkEngineeringControlHub.ExecutionPhase.Running => RunStatus.Executing,
                SparkEngineeringControlHub.ExecutionPhase.Paused => RunStatus.Paused,
                SparkEngineeringControlHub.ExecutionPhase.Completed => RunStatus.Completed,
                SparkEngineeringControlHub.ExecutionPhase.Failed => RunStatus.Blocked,
                _ => RunStatus.Ready
            };
            if (status != next || message != detail)
            {
                if (status != next) statusHeading = "SPARK UNIFIED ENGINEERING  |  " + next;
                status = next;
                message = detail;
                StatusChanged?.Invoke(next, detail);
            }
            return detail;
        }

        public string Diagnose()
        {
            var current = (hasExecutive: executive != null, phase: hub ? hub.Phase : (SparkEngineeringControlHub.ExecutionPhase?)null,
                hasAdvanced: advancedControl != null, hasFactory: factoryRuntime != null,
                bodyState: body ? body.CurrentState : (SparkAdaptiveBodyOrchestrator.State?)null,
                exam: executive && executive.ExamMode);
            if (diagnosticText == null || diagnosticState != current)
            {
                diagnosticState = current;
                diagnosticText = $"Executive={(current.hasExecutive ? "bound" : "missing")}, Hub={current.phase?.ToString() ?? "missing"}, " +
                    $"Advanced Control={(current.hasAdvanced ? "bound" : "missing")}, Factory={(current.hasFactory ? "bound" : "missing")}, " +
                    $"Adaptive Body={current.bodyState?.ToString() ?? "missing"}, Exam={current.exam}";
            }
            return diagnosticText;
        }

        public string RequestManual() => ChangeMode(SparkEngineeringControlHub.OperatingMode.Manual);
        public string RequestAssisted() => ChangeMode(SparkEngineeringControlHub.OperatingMode.Assisted);
        public string RequestAuto() => ChangeMode(SparkEngineeringControlHub.OperatingMode.Auto);

        private string ChangeMode(SparkEngineeringControlHub.OperatingMode mode) =>
            SetStatus(hub ? hub.SelectMode(mode) : "Engineering Hub missing");

        public string Preview() => SetStatus(hub ? hub.Preview() : "Engineering Hub missing");
        public string Suggest() => SetStatus(hub ? hub.SuggestNext() : "Engineering Hub missing");
        public string ApproveOneSuggestedStep() => SetStatus(hub ? hub.ApproveSuggested() : "Engineering Hub missing");

        public string StartReviewedAuto()
        {
            if (!hub || hub.Mode != SparkEngineeringControlHub.OperatingMode.Auto)
                return SetStatus("Select Auto mode before starting a reviewed plan.");
            return SetStatus(advancedControl ? advancedControl.StartReviewedAuto() : hub.DrawCurrentLevel());
        }

        public string Pause() => SetStatus(hub ? hub.Pause() : "Engineering Hub missing");
        public string Resume() => SetStatus(hub ? hub.Resume() : "Engineering Hub missing");
        public string Stop() => SetStatus(hub ? hub.CancelAutomation() : "Engineering Hub missing");

        private void OnGUI()
        {
            if (!showRuntimeDiagnostics || BoardWorkspaceActive) return;
            GUILayout.BeginArea(new Rect(15, Screen.height - 130, Mathf.Min(570, Screen.width - 30), 115), GUI.skin.box);
            GUILayout.Label(statusHeading);
            GUILayout.Label(message);
            GUILayout.Label(Diagnose());
            GUILayout.EndArea();
        }
    }
}
