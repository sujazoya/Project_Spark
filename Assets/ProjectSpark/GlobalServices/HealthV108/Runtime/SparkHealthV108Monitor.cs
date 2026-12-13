using System;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Profiling;

namespace ProjectSpark.GlobalServices.HealthV108
{
    // No bootstrap in production, no scene or save edits, no SDK calls or networking.
    [DisallowMultipleComponent]
    public sealed class SparkHealthV108Monitor : MonoBehaviour
    {
        static SparkHealthV108Monitor active;
        LocalBuffer buffer;
        LogCounters logs;
        Stopwatch clock;
        bool running;
        float elapsed;
        int frames, reachability;
        long warningCount, errorCount, exceptionCount, assertCount;
        public float Fps { get; private set; }
        public long AllocatedMiB { get; private set; }
        public long ReservedMiB { get; private set; }
        public long WarningCount => warningCount;
        public long ErrorCount => errorCount;
        public long ExceptionCount => exceptionCount;
        public long AssertCount => assertCount;
        public int Reachability => reachability;
        public static SparkHealthV108Monitor Active => active;
        public static bool LocalAllowed => Application.isEditor && Application.isPlaying;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { active = null; }
        // Explicit Editor start only. No implicit production boot or collection.
        public static bool StartLocal()
        {
            if (!LocalAllowed) return false;
            if (active != null && active.running) return true;
            if (active != null) return false;
            var go = new GameObject("[Spark V10.8 Local Health]");
            DontDestroyOnLoad(go);
            var monitor = go.AddComponent<SparkHealthV108Monitor>();
            return monitor.running;
        }
        public static void StopLocal()
        {
            var current = active;
            if (current == null) return;
            current.Shutdown();
            Destroy(current.gameObject);
        }
        void Awake()
        {
            if (!LocalAllowed || active != null) { enabled = false; return; }
            active = this;
            buffer = new LocalBuffer(); logs = new LogCounters(); clock = Stopwatch.StartNew();
            reachability = (int)Application.internetReachability;
            running = true;
            Application.lowMemory += OnLowMemory;
            Application.logMessageReceivedThreaded += OnLog;
            Record(Signal.ReachabilityChanged, reachability);
        }
        int Second => (int)Math.Min(int.MaxValue, clock.Elapsed.TotalSeconds);
        void Record(Signal signal, int value = 0, int detail = 0)
        {
            if (running) buffer.TryRecord(Source.Health, signal, Second, value, detail);
        }
        void OnLog(string ignoredMessage, string ignoredStack, LogType type)
        {
            // This callback may be on any thread. It never calls Unity or retains log text.
            var counter = logs;
            if (counter == null) return;
            switch (type)
            {
                case LogType.Warning: counter.Add(0); break;
                case LogType.Error: counter.Add(1); break;
                case LogType.Exception: counter.Add(2); break;
                case LogType.Assert: counter.Add(3); break;
            }
        }
        void DrainLogs()
        {
            int n = logs.Drain(0); warningCount += n; if (n > 0) Record(Signal.Warning);
            n = logs.Drain(1); errorCount += n; if (n > 0) Record(Signal.Error);
            n = logs.Drain(2); exceptionCount += n; if (n > 0) Record(Signal.Exception);
            n = logs.Drain(3); assertCount += n; if (n > 0) Record(Signal.Assert);
        }
        void Update()
        {
            if (!running) return;
            frames++; elapsed += Time.unscaledDeltaTime;
            if (elapsed < 2f) return;
            Fps = frames / elapsed; frames = 0; elapsed = 0;
            AllocatedMiB = Profiler.GetTotalAllocatedMemoryLong() / 1048576;
            ReservedMiB = Profiler.GetTotalReservedMemoryLong() / 1048576;
            Record(Signal.Sample, Mathf.Clamp(Mathf.RoundToInt(Fps * 10), 0, 1000), (int)Math.Min(1048576, Math.Max(0, AllocatedMiB)));
            int next = (int)Application.internetReachability;
            if (next != reachability) { reachability = next; Record(Signal.ReachabilityChanged, next); }
            DrainLogs();
        }
        void OnLowMemory() { Record(Signal.LowMemory); }
        void OnApplicationPause(bool pause) { Record(pause ? Signal.Pause : Signal.Resume); }
        void OnApplicationFocus(bool focus) { Record(focus ? Signal.FocusGained : Signal.FocusLost); }
        public Snapshot Capture() { if (!running) return null; DrainLogs(); return buffer.Capture(); }
        // Integration contract only. Call from a reviewed main-thread native observer, never from UI or simulated objective logic.
        // Disabled until a subsequent source-reviewed adapter package explicitly implements the binding.
        public static bool NativeBindingCertified => false;
        public static bool ObserveNative(Source source, Signal signal, int value, int detail, long sourceRevision)
        {
            if (!NativeBindingCertified || !LocalAllowed || active == null || !active.running || source == Source.Health) return false;
            return active.buffer.TryRecord(source, signal, active.Second, value, detail, sourceRevision);
        }
        void Shutdown()
        {
            if (!running) return;
            running = false;
            Application.lowMemory -= OnLowMemory;
            Application.logMessageReceivedThreaded -= OnLog;
            if (active == this) active = null;
        }
        void OnDisable() { Shutdown(); }
        void OnDestroy() { Shutdown(); }
    }
}
