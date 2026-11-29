using UnityEngine;

namespace ProjectSpark.AdaptiveBody
{
    /// <summary>Low-allocation diagnostic snapshot. Never changes gameplay state.</summary>
    [DisallowMultipleComponent]
    public sealed class SparkAdaptiveBodyTelemetry : MonoBehaviour
    {
        [SerializeField] private SparkAdaptiveBodyController controller;
        [SerializeField] private SparkAdaptiveBodyOrchestrator orchestrator;
        [SerializeField] private SparkBodyFullCycleSolver solver;
        [SerializeField] private bool logFailures = true;
        [SerializeField] private string currentLevelMarker;
        private SparkAdaptiveBodyOrchestrator.State lastState;
        private void Awake()
        {
            if (!controller) controller=GetComponent<SparkAdaptiveBodyController>();
            if (!orchestrator) orchestrator=GetComponent<SparkAdaptiveBodyOrchestrator>();
            if (!solver) solver=GetComponent<SparkBodyFullCycleSolver>();
            if (orchestrator) orchestrator.StateChanged+=OnChanged;
        }
        private void OnDestroy() { if(orchestrator) orchestrator.StateChanged-=OnChanged; }
        private void OnChanged(SparkAdaptiveBodyOrchestrator.State state,string reason)
        {
            lastState=state;
            if(logFailures && state==SparkAdaptiveBodyOrchestrator.State.Blocked)
                Debug.LogWarning("[Spark Adaptive Body v25] " + currentLevelMarker + " | " + reason,this);
        }
        public string Snapshot()
        {
            string native=controller ? controller.LastStatus : "Missing controller";
            string plan=solver && solver.LastPlan!=null ? solver.LastPlan.result + ": " + solver.LastPlan.explanation : "No cycle checked";
            return "Level=" + currentLevelMarker + " | State=" + lastState + " | Native=" + native + " | Preflight=" + plan;
        }
        public void SetLevelMarker(string label) { currentLevelMarker=label; }
    }
}
