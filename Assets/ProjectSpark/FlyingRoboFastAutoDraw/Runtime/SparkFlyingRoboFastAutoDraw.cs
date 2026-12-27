using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using ProjectSpark.SparkV5.Pro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectSpark.FlyingRoboFastAutoDraw
{
    /// <summary>
    /// Non-authoritative flight-first policy and diagnostic journal for the existing
    /// Spark Engineering Control Hub. No new wiring executor or circuit mutations.
    /// A guarded source patch adds the corresponding switch to the native cinematic.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SparkFlyingRoboFastAutoDraw : MonoBehaviour
    {
        [Serializable]
        public sealed class JournalEntry
        {
            public string Utc;
            public string Kind;
            public int Level;
            public string Phase;
            public string Action;
            public string Flight;
            public string Detail;
            public float RuntimeSeconds;
        }

        [Header("Existing authoritative systems")]
        [SerializeField] private SparkProExecutive executive;
        [SerializeField] private SparkEngineeringControlHub hub;
        [SerializeField] private SparkNativeWireCinematic cinematic;
        [SerializeField] private SparkNativeWireDirector director;
        [SerializeField] private SparkV5FlightController flight;

        [Header("Flying Robo safe policy")]
        [SerializeField] private bool enableFlightFirstForAuto = true;
        [SerializeField] private bool excludeProtectedLevel20 = true;
        [SerializeField] private bool recordDiagnosticJournal = true;
        [SerializeField, Range(64, 1000)] private int maxJournalEntries = 256;
        [SerializeField, Range(5f, 240f)] private float warnIfNoProgressSeconds = 75f;
        [SerializeField, Range(.2f, 2f)] private float samplingSeconds = .5f;
        [SerializeField] private bool logWarningsToConsole = true;

        private static readonly FieldInfo FlightFirstField = typeof(SparkNativeWireCinematic).GetField(
            "preferFlightForOriginalHand", BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly List<JournalEntry> journal = new List<JournalEntry>(256);
        private Coroutine watcher;
        private SparkEngineeringControlHub.ExecutionPhase observedPhase;
        private string observedAction = "";
        private SparkNativeWireCinematic.CableStage observedStage;
        private int observedCompleted = -1;
        private bool wasExecuting;
        private bool noProgressWarning;
        private bool runtimeFlightFirst;
        private bool fieldOriginalValue;
        private bool ownsField;
        private float lastProgressAt;
        private string lastFailureKey = "";
        private int repeatedFailureCount;

        public IReadOnlyList<JournalEntry> Journal => journal;
        public bool FlightFirstSourceAvailable => FlightFirstField != null;
        public bool FlightFirstActive => runtimeFlightFirst;
        public string LastBlocker { get; private set; } = "None";
        public int RepeatedBlockerCount => repeatedFailureCount;
        public string Status =>
            "Flight-first: " + (runtimeFlightFirst ? "ACTIVE" : FlightFirstSourceAvailable ? "STANDBY" : "SOURCE PATCH REQUIRED") +
            "; mode: " + (hub ? hub.Mode.ToString() : "Hub missing") +
            "; phase: " + (hub ? hub.Phase.ToString() : "Unavailable") +
            "; level: " + CurrentLevel +
            "; progress: " + (hub ? hub.CompletedSteps + "/" + hub.TotalSteps : "-") +
            "; flight: " + (flight ? flight.FlightStatus : "Missing") +
            "; last blocker: " + LastBlocker;

        public int CurrentLevel
        {
            get
            {
                var manager = executive ? executive.ActiveLevelManager : null;
                var level = manager ? manager.ActiveLevel : null;
                return level ? level.LevelNumber : -1;
            }
        }

        public void BindExisting()
        {
            if (!executive) executive = GetComponent<SparkProExecutive>();
            if (!hub) hub = GetComponent<SparkEngineeringControlHub>();
            if (!cinematic) cinematic = GetComponent<SparkNativeWireCinematic>();
            if (!director) director = GetComponent<SparkNativeWireDirector>();
            if (!flight) flight = GetComponent<SparkV5FlightController>();
        }

        private void Awake() { BindExisting(); lastProgressAt = Time.realtimeSinceStartup; }

        private void OnEnable()
        {
            BindExisting();
            if (hub) hub.StateChanged += OnHubChanged;
            if (cinematic) cinematic.StageChanged += OnStageChanged;
            SceneManager.activeSceneChanged += OnSceneChanged;
            watcher = StartCoroutine(Watch());
            Add("Startup", FlightFirstSourceAvailable ? "Using existing Hub and native director." :
                "Flight-first cinematic patch is missing; monitoring only.");
        }

        private void OnDisable()
        {
            if (hub) hub.StateChanged -= OnHubChanged;
            if (cinematic) cinematic.StageChanged -= OnStageChanged;
            SceneManager.activeSceneChanged -= OnSceneChanged;
            if (watcher != null) StopCoroutine(watcher);
            watcher = null;
            RestoreFlightSwitch();
        }

        private void OnSceneChanged(Scene before, Scene after)
        {
            ApplyPolicy();
            MarkProgress();
            Add("Scene", "Scene changed; live-state revalidation required before any native action.");
        }

        private void OnHubChanged()
        {
            if (hub) hub.TraceUiStage("FLIGHT_POLICY_BEGIN");
            ApplyPolicy();
            if (hub) hub.TraceUiStage("FLIGHT_POLICY_END");
            if (hub) hub.TraceUiStage("FLIGHT_SAMPLE_BEGIN");
            Sample(false);
            if (hub) hub.TraceUiStage("FLIGHT_SAMPLE_END");
        }
        private void OnStageChanged() { Sample(false); }

        private IEnumerator Watch()
        {
            var wait = new WaitForSecondsRealtime(samplingSeconds);
            while (enabled)
            {
                ApplyPolicy();
                Sample(true);
                yield return wait;
            }
        }

        private void ApplyPolicy()
        {
            bool allowed = isActiveAndEnabled && enableFlightFirstForAuto &&
                FlightFirstField != null && cinematic && flight && hub && executive &&
                flight.AllowAutoWiringFlight && !executive.ExamMode &&
                hub.Mode == SparkEngineeringControlHub.OperatingMode.Auto &&
                (!excludeProtectedLevel20 || CurrentLevel != 20) && CurrentLevel > 0;

            if (allowed == runtimeFlightFirst) return;
            if (allowed)
            {
                try
                {
                    // Capture the previous value and own only the switch on THIS performer.
                    hub.TraceUiStage("FLIGHT_REFLECTION_READ_BEGIN");
                    fieldOriginalValue = (bool)FlightFirstField.GetValue(cinematic);
                    hub.TraceUiStage("FLIGHT_REFLECTION_READ_END");
                    hub.TraceUiStage("FLIGHT_REFLECTION_WRITE_BEGIN");
                    FlightFirstField.SetValue(cinematic, true);
                    hub.TraceUiStage("FLIGHT_REFLECTION_WRITE_END");
                    ownsField = true;
                    runtimeFlightFirst = true;
                    Add("Policy", "Flight-first native motion enabled for Auto mode; collision/lead safety remain authoritative.");
                }
                catch (Exception ex)
                {
                    runtimeFlightFirst = false;
                    Add("Warning", "Failed to enable flight-first safely: " + ex.Message);
                }
            }
            else
            {
                RestoreFlightSwitch();
                Add("Policy", "Flight-first disabled; Manual, exam, protected level, or flight unavailable.");
            }
        }

        private void RestoreFlightSwitch()
        {
            if (ownsField && cinematic && FlightFirstField != null)
            {
                try { FlightFirstField.SetValue(cinematic, fieldOriginalValue); }
                catch (Exception) { /* Object may be destroyed during scene transition. */ }
            }
            ownsField = false;
            runtimeFlightFirst = false;
        }

        private void MarkProgress()
        {
            lastProgressAt = Time.realtimeSinceStartup;
            noProgressWarning = false;
        }

        private void Sample(bool periodic)
        {
            if (!hub) return;
            var phase = hub.Phase;
            string action = hub.CurrentAction ?? "";
            var stage = cinematic ? cinematic.Stage : SparkNativeWireCinematic.CableStage.Idle;
            int completed = hub.CompletedSteps;
            bool executing = hub.IsExecuting;

            if (completed != observedCompleted)
            {
                if (observedCompleted >= 0 && completed > observedCompleted)
                    Add("VerifiedProgress", "Hub confirmed " + completed + "/" + hub.TotalSteps + " reviewed actions. " +
                        "The official evaluator remains authoritative.");
                observedCompleted = completed;
                MarkProgress();
            }
            if (action != observedAction)
            {
                observedAction = action;
                if (executing) Add("Action", action);
                MarkProgress();
            }
            if (stage != observedStage)
            {
                observedStage = stage;
                if (executing && (stage == SparkNativeWireCinematic.CableStage.Prepare ||
                    stage == SparkNativeWireCinematic.CableStage.Carrying ||
                    stage == SparkNativeWireCinematic.CableStage.Retracting ||
                    stage == SparkNativeWireCinematic.CableStage.Complete))
                    Add("NativeStage", stage.ToString());
                MarkProgress();
            }
            if (phase != observedPhase || (wasExecuting && !executing))
            {
                observedPhase = phase;
                if (phase == SparkEngineeringControlHub.ExecutionPhase.Failed)
                {
                    string reason = hub.LastMessage ?? "Unknown native error.";
                    string failure = cinematic && !string.IsNullOrEmpty(cinematic.LastError)
                        ? cinematic.LastError : director && !string.IsNullOrEmpty(director.LastStatus)
                            ? director.LastStatus : reason;
                    NoteBlocker(failure);
                }
                else Add("Phase", phase + ": " + hub.LastMessage);
                MarkProgress();
            }
            wasExecuting = executing;
            if (periodic && executing && !hub.IsPaused && !noProgressWarning &&
                Time.realtimeSinceStartup - lastProgressAt >= warnIfNoProgressSeconds)
            {
                noProgressWarning = true;
                Add("SlowAction", "No observed Hub or native stage progress for " +
                    warnIfNoProgressSeconds.ToString("F0") + " seconds; inspect collision, tool and power diagnostics.");
            }
        }

        private void NoteBlocker(string detail)
        {
            LastBlocker = Classify(detail) + ": " + detail;
            string key = CurrentLevel + "|" + observedAction + "|" + LastBlocker;
            repeatedFailureCount = key == lastFailureKey ? repeatedFailureCount + 1 : 1;
            lastFailureKey = key;
            Add("Blocked", LastBlocker + "; repeated identical blocker " + repeatedFailureCount + " time(s).");
        }

        public static string Classify(string reason)
        {
            if (string.IsNullOrEmpty(reason)) return "Unknown";
            string s = reason.ToLowerInvariant();
            if (s.Contains("power") || s.Contains("energiz") || s.Contains("output is on")) return "PowerIsolation";
            if (s.Contains("approv") || s.Contains("review") || s.Contains("exam") || s.Contains("mode")) return "Authorization";
            if (s.Contains("contacts") || s.Contains("collid") || s.Contains("corridor") ||
                s.Contains("obstruct") || s.Contains("withdraw") || s.Contains("blocked")) return "Collision";
            if (s.Contains("wire length") || s.Contains("span") || s.Contains("extension limit") ||
                s.Contains("rest length") || s.Contains("cable stretch")) return "LeadConstraint";
            if (s.Contains("bind") || s.Contains("terminal") || s.Contains("layout") || s.Contains("revision")) return "BindingOrRevision";
            if (s.Contains("timed out") || s.Contains("timeout") || s.Contains("deadline")) return "Timeout";
            return "NativeExecution";
        }

        private void Add(string kind, string detail)
        {
            if (!recordDiagnosticJournal) return;
            if (journal.Count >= maxJournalEntries) journal.RemoveAt(0);
            var entry = new JournalEntry
            {
                Utc = DateTime.UtcNow.ToString("o"),
                Kind = kind,
                Level = CurrentLevel,
                Phase = hub ? hub.Phase.ToString() : "Unknown",
                Action = hub ? hub.CurrentAction : "None",
                Flight = flight ? (flight.IsFlying ? "Flying" : "Ground") : "Missing",
                Detail = detail ?? "",
                RuntimeSeconds = Time.realtimeSinceStartup
            };
            journal.Add(entry);
            if (logWarningsToConsole && (kind == "Blocked" || kind == "Warning" || kind == "SlowAction"))
                Debug.LogWarning("[Spark Fast Auto Draw] " + entry.Kind + ": " + entry.Detail, this);
        }
    }
}
