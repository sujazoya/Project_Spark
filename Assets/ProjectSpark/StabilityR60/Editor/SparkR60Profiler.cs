#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Profiling;

namespace ProjectSpark.Stability.R60.Editor
{
    // Opt-in Editor-only recorder. No scene objects, player scripts or graphics settings are modified.
    public sealed class SparkR60Profiler : EditorWindow
    {
        private sealed class Counter
        {
            public readonly string Name;
            public readonly ProfilerCategory Category;
            public ProfilerRecorder Recorder;
            public bool Open;
            public string State = "NOT_STARTED";
            public Counter(ProfilerCategory category, string name) { Category = category; Name = name; }
            public void Start()
            {
                try
                {
                    Recorder = ProfilerRecorder.StartNew(Category, Name, 1);
                    Open = true;
                    State = Recorder.Valid ? "AVAILABLE" : "UNAVAILABLE";
                }
                catch (Exception e) { State = "UNAVAILABLE_" + e.GetType().Name; }
            }
            public string Value()
            {
                if (!Open || !Recorder.Valid || Recorder.Count == 0) return "";
                return Recorder.LastValue.ToString(CultureInfo.InvariantCulture);
            }
            public void Close()
            {
                if (Open) { Open = false; Recorder.Dispose(); }
            }
        }

        private static readonly string[] Workloads = { "MainMenu_Idle", "Level21_Idle", "Level21_Interaction", "Motherboard_Idle", "Motherboard_Interaction", "Other" };
        private static readonly Counter[] Counters = {
            new Counter(ProfilerCategory.Internal, "Main Thread"),
            new Counter(ProfilerCategory.Internal, "Render Thread"),
            new Counter(ProfilerCategory.Memory, "GC Allocated In Frame"),
            new Counter(ProfilerCategory.Memory, "GC Used Memory"),
            new Counter(ProfilerCategory.Memory, "GC Reserved Memory"),
            new Counter(ProfilerCategory.Memory, "Total Used Memory"),
            new Counter(ProfilerCategory.Memory, "Total Reserved Memory"),
            new Counter(ProfilerCategory.Render, "Draw Calls Count"),
            new Counter(ProfilerCategory.Render, "SetPass Calls Count"),
            new Counter(ProfilerCategory.Render, "Triangles Count"),
            new Counter(ProfilerCategory.Render, "Vertices Count")
        };
        private static StreamWriter writer;
        private static string folder, scene, label, status = "Idle";
        private static double start, next, seconds;
        private static int lastFrame, samples, startFrame;
        private static bool running;
        private int workload, duration = 60;

        [MenuItem("Project Spark/Stability/R6 Runtime Profiler")]
        private static void ShowWindow() { GetWindow<SparkR60Profiler>("Spark R6 Profiler"); }
        private void OnGUI()
        {
            EditorGUILayout.LabelField("R6.0 | Editor runtime baseline", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Enter Play Mode, load the intended level and allow it to settle. Capture one workload at a time. Missing counters remain blank. No Android performance certification.", MessageType.Info);
            using (new EditorGUI.DisabledScope(running))
            {
                workload = EditorGUILayout.Popup("Workload", workload, Workloads);
                duration = EditorGUILayout.IntSlider("Seconds", duration, 30, 180);
                using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying || EditorApplication.isPaused || EditorApplication.isCompiling))
                    if (GUILayout.Button("Start capture")) Begin(Workloads[workload], duration);
            }
            if (running && GUILayout.Button("Stop and save partial capture")) Finish("MANUAL_STOP");
            EditorGUILayout.LabelField("Status", status);
            EditorGUILayout.LabelField("Samples", samples.ToString(CultureInfo.InvariantCulture));
            if (!string.IsNullOrEmpty(folder) && GUILayout.Button("Open report folder")) EditorUtility.RevealInFinder(folder);
        }
        private void OnInspectorUpdate() { if (running) Repaint(); }
        private static string Csv(string s) { return "\"" + (s ?? "").Replace("\"", "\"\"") + "\""; }
        private static string Num(double d) { return d.ToString("F4", CultureInfo.InvariantCulture); }
        private static void Begin(string workloadName, int durationSeconds)
        {
            if (running || !EditorApplication.isPlaying || EditorApplication.isPaused || EditorApplication.isCompiling) return;
            samples = 0; label = workloadName; seconds = durationSeconds;
            scene = SceneManager.GetActiveScene().name;
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            folder = Path.Combine(root, "Reports", "SparkStabilityR60", DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) + "_" + Guid.NewGuid().ToString("N").Substring(0,8));
            try
            {
                Directory.CreateDirectory(folder);
                foreach (Counter c in Counters) c.Start();
                using (var w = new StreamWriter(Path.Combine(folder, "CounterAvailability.csv")))
                {
                    w.WriteLine("Counter,Status,Unit");
                    foreach (Counter c in Counters) w.WriteLine(Csv(c.Name) + "," + Csv(c.State) + "," + Csv(c.Open && c.Recorder.Valid ? c.Recorder.UnitType.ToString() : ""));
                }
                using (var w = new StreamWriter(Path.Combine(folder, "Session.txt")))
                {
                    w.WriteLine("Schema=Spark.R60.EditorSample.v1"); w.WriteLine("Unity=" + Application.unityVersion); w.WriteLine("GraphicsAPI=" + SystemInfo.graphicsDeviceType);
                    w.WriteLine("Workload=" + label); w.WriteLine("Scene=" + scene); w.WriteLine("RequestedSeconds=" + seconds.ToString(CultureInfo.InvariantCulture));
                    w.WriteLine("StartUtc=" + DateTime.UtcNow.ToString("o")); w.WriteLine("Screen=" + Screen.width + "x" + Screen.height);
                    w.WriteLine("Quality=" + QualitySettings.GetQualityLevel()); w.WriteLine("Scope=Editor sampled counters; not every frame; profiler overhead included");
                }
                writer = new StreamWriter(Path.Combine(folder, "Samples.csv"));
                writer.Write("ElapsedSeconds,FrameCount,Scene,UnscaledDeltaSeconds");
                foreach (Counter c in Counters) writer.Write("," + Csv(c.Name));
                writer.WriteLine();
                start = EditorApplication.timeSinceStartup; next = start + 1; startFrame = lastFrame = Time.frameCount;
                running = true; status = "Capturing " + label;
                EditorApplication.update += Tick;
                EditorApplication.playModeStateChanged += PlayState;
                AssemblyReloadEvents.beforeAssemblyReload += Reload;
                EditorApplication.quitting += Quit;
            }
            catch (Exception e) { Finish("START_FAILURE_" + e.GetType().Name); Debug.LogError("[Spark R6] Capture could not start: " + e.Message); }
        }
        private static void Tick()
        {
            if (!running) return;
            try
            {
                if (!EditorApplication.isPlaying || EditorApplication.isPaused) { Finish("PLAY_STOP_OR_PAUSE"); return; }
                if (SceneManager.GetActiveScene().name != scene) { Finish("SCENE_CHANGED"); return; }
                double now = EditorApplication.timeSinceStartup;
                if (now >= start + seconds) { Finish("DURATION_COMPLETE"); return; }
                if (now < next || Time.frameCount == lastFrame) return;
                next = now + 1; lastFrame = Time.frameCount;
                writer.Write(Num(now-start) + "," + lastFrame.ToString(CultureInfo.InvariantCulture) + "," + Csv(scene) + "," + Num(Time.unscaledDeltaTime));
                foreach (Counter c in Counters) writer.Write("," + c.Value());
                writer.WriteLine(); writer.Flush(); samples++;
            }
            catch (Exception e) { Finish("SAMPLE_FAILURE_" + e.GetType().Name); Debug.LogError("[Spark R6] Capture failed: " + e.Message); }
        }
        private static void PlayState(PlayModeStateChange change) { if (change == PlayModeStateChange.ExitingPlayMode) Finish("PLAY_MODE_EXIT"); }
        private static void Reload() { Finish("ASSEMBLY_RELOAD"); }
        private static void Quit() { Finish("EDITOR_QUIT"); }
        private static void Finish(string reason)
        {
            running = false;
            EditorApplication.update -= Tick; EditorApplication.playModeStateChanged -= PlayState;
            AssemblyReloadEvents.beforeAssemblyReload -= Reload; EditorApplication.quitting -= Quit;
            bool cleanupOk = true;
            try { if (writer != null) writer.Dispose(); } catch { cleanupOk = false; } finally { writer = null; }
            foreach (Counter c in Counters) { try { c.Close(); } catch { cleanupOk = false; } }
            status = reason + " | " + samples + " samples";
            try
            {
                if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                    File.WriteAllLines(Path.Combine(folder,"Completion.txt"), new[]{"Reason="+reason,"Samples="+samples.ToString(CultureInfo.InvariantCulture),"StartFrame="+startFrame.ToString(CultureInfo.InvariantCulture),"LastSampleFrame="+lastFrame.ToString(CultureInfo.InvariantCulture),"CleanupOK="+cleanupOk,"EndUtc="+DateTime.UtcNow.ToString("o"),"FullRuntimeCertification=false"});
            }
            catch (Exception e) { Debug.LogError("[Spark R6] Completion report failed: " + e.Message); }
        }
    }
}
#endif
