using System;
using System.Collections.Generic;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.AutoDrawFactory;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectSpark.AutoDrawAdvanced
{
    /// <summary>
    /// Non-authoritative UI/control facade. Existing EngineeringControlHub and Factory
    /// remain the ONLY authority for approval, safety, native tool dispatch and verification.
    /// This component NEVER changes electrical topology or objective states.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SparkAutoDrawAdvancedControl : MonoBehaviour
    {
        public enum OperatorMode { Manual, Assisted, Auto }
        [SerializeField] private bool showRuntimePanel = true;
        [SerializeField] private bool showOnStart = false;
        [SerializeField] private Rect panelRect = new Rect(18, 65, 385, 405);
        [SerializeField] private int historyLimit = 16;
        [SerializeField] private bool enableDiagnostics = true;

        private SparkEngineeringControlHub hub;
        private SparkProExecutive executive;
        private SparkAutoDrawRuntime factory;
        private readonly List<string> history = new List<string>(16);
        private Vector2 logScroll;
        private string message = "Ready. Manual mode retains player tool ownership.";
        private bool visible;
        private string lastSafety = "Not checked";

        public string LastMessage { get { return message; } }
        public bool Visible { get { return visible; } set { visible = value; } }
        public SparkEngineeringControlHub Hub { get { Bind(); return hub; } }
        public event Action<string> OperationReported;

        private void Awake() { visible = showOnStart; Bind(); }
        private void OnEnable() { SceneManager.activeSceneChanged += SceneChanged; Bind(); }
        private void OnDisable() { SceneManager.activeSceneChanged -= SceneChanged; }
        private void SceneChanged(Scene oldScene, Scene newScene)
        {
            // Do NOT cancel other controllers here: their own scene handlers own cancellation.
            lastSafety = "Scene changed: revalidate the active layout and plan.";
            Report(lastSafety);
        }
        private void Bind()
        {
            if (!hub) hub = GetComponent<SparkEngineeringControlHub>();
            if (!executive) executive = GetComponent<SparkProExecutive>();
            if (!factory) factory = GetComponent<SparkAutoDrawRuntime>();
        }
        private void Report(string text)
        {
            message = string.IsNullOrEmpty(text) ? "No response from existing controller." : text;
            if (history.Count >= Mathf.Max(4, historyLimit)) history.RemoveAt(0);
            history.Add(message);
            if (enableDiagnostics) Debug.Log("[Spark Auto Draw Advanced] " + message, this);
            OperationReported?.Invoke(message);
        }
        public string CheckSystem()
        {
            Bind();
            if (!hub || !executive) return "Missing Engineering Control Hub or Spark Executive on the SAME GameObject.";
            string report = "Controller available. Mode=" + hub.Mode + ", phase=" + hub.Phase +
                ", native Hub executing=" + hub.IsExecuting + ", Factory=" + (factory ? "found" : "not attached") + ".";
            if (executive.ExamMode) report += " Exam mode: automatic operations are forbidden.";
            return report;
        }
        public string SetManual() { return ChangeMode(SparkEngineeringControlHub.OperatingMode.Manual); }
        public string SetAssisted() { return ChangeMode(SparkEngineeringControlHub.OperatingMode.Assisted); }
        public string SetAuto() { return ChangeMode(SparkEngineeringControlHub.OperatingMode.Auto); }
        private string ChangeMode(SparkEngineeringControlHub.OperatingMode next)
        {
            Bind();
            if (!hub) { Report("Engineering Control Hub missing."); return message; }
            // Hub retains safety and authorization checks.
            Report(hub.SelectMode(next)); return message;
        }
        public string Preview()
        {
            Bind(); if (!hub) return Failure("No Engineering Control Hub.");
            Report(hub.Preview()); return message;
        }
        public string Suggest()
        {
            Bind(); if (!hub) return Failure("No Engineering Control Hub.");
            Report(hub.SuggestNext()); return message;
        }
        public string ApproveSuggested()
        {
            Bind(); if (!hub) return Failure("No Engineering Control Hub.");
            Report(hub.ApproveSuggested()); return message;
        }
        private string Failure(string text) { Report(text); return message; }
        public string StartReviewedAuto()
        {
            Bind();
            if (!hub || !executive) return Failure("Spark Executive and Engineering Hub must be attached together.");
            if (executive.ExamMode) return Failure("Independent exam mode: AI construction is blocked.");
            if (hub.Mode != SparkEngineeringControlHub.OperatingMode.Auto)
                return Failure("Switch to Auto mode explicitly before starting a reviewed plan.");
            if (hub.IsExecuting) return Failure("A native automation job is already running.");
            Report(factory ? factory.StartApproved() : hub.DrawCurrentLevel());
            return message;
        }
        public string Pause()
        {
            Bind();
            if (!hub) return Failure("No Engineering Control Hub.");
            Report(hub.Pause()); return message;
        }
        public string Resume()
        {
            Bind();
            if (!hub) return Failure("No Engineering Control Hub.");
            Report(hub.Resume()); return message;
        }
        public string Stop()
        {
            Bind();
            if (!hub) return Failure("No Engineering Control Hub.");
            Report(hub.CancelAutomation()); return message;
        }
        public string RefreshPlans()
        {
            Bind(); if (!hub) return Failure("No Engineering Control Hub.");
            Report(hub.Reload()); return message;
        }
        private void OnGUI()
        {
            if (!showRuntimePanel || !visible) return;
            panelRect = GUI.Window(GetInstanceID(), panelRect, DrawWindow, "SPARK  |  AUTO DRAW CONTROL");
        }
        private void DrawWindow(int id)
        {
            Bind();
            GUILayout.BeginVertical();
            GUILayout.Label("Player-authorized engineering control", GUILayout.Height(20));
            GUILayout.Label(hub ? "Mode: " + hub.Mode + "     Phase: " + hub.Phase : "Hub missing", GUILayout.Height(20));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("MANUAL", GUILayout.Height(32))) SetManual();
            if (GUILayout.Button("ASSISTED", GUILayout.Height(32))) SetAssisted();
            if (GUILayout.Button("AUTO", GUILayout.Height(32))) SetAuto();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Preview", GUILayout.Height(28))) Preview();
            if (GUILayout.Button("Suggest", GUILayout.Height(28))) Suggest();
            if (GUILayout.Button("Approve Step", GUILayout.Height(28))) ApproveSuggested();
            GUILayout.EndHorizontal();
            if (GUILayout.Button("START REVIEWED AUTO DRAW", GUILayout.Height(38))) StartReviewedAuto();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Pause")) Pause();
            if (GUILayout.Button("Resume")) Resume();
            if (GUILayout.Button("STOP")) Stop();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Check")) Report(CheckSystem());
            if (GUILayout.Button("Reload plans")) RefreshPlans();
            if (GUILayout.Button("Hide")) visible = false;
            GUILayout.EndHorizontal();
            GUILayout.Label("Last: " + message, GUILayout.MinHeight(36));
            logScroll = GUILayout.BeginScrollView(logScroll, GUILayout.Height(90));
            for (int i = Mathf.Max(0, history.Count - 6); i < history.Count; i++) GUILayout.Label("• " + history[i]);
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
            GUI.DragWindow(new Rect(0, 0, 10000, 25));
        }
    }
}
