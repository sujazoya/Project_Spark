using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.GlobalServices.HealthV108
{
    [InitializeOnLoad]
    public sealed class SparkHealthV108Window : EditorWindow
    {
        const string AutoKey = "ProjectSpark.HealthV108.AutoSession";
        const string Root = "Project Spark/Global Services/Health and Telemetry V10.8";
        static SparkHealthV108Window()
        {
            EditorApplication.playModeStateChanged -= OnPlayState;
            EditorApplication.playModeStateChanged += OnPlayState;
        }
        static void OnPlayState(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(AutoKey, false)) SparkHealthV108Monitor.StartLocal();
            if (state == PlayModeStateChange.ExitingPlayMode) SparkHealthV108Monitor.StopLocal();
        }
        [MenuItem(Root)] static void Open() { GetWindow<SparkHealthV108Window>("Spark Health V10.8"); }
        double nextPaint;
        Vector2 scroll;
        void OnInspectorUpdate() { if (EditorApplication.timeSinceStartup >= nextPaint) { nextPaint = EditorApplication.timeSinceStartup + .5; Repaint(); } }
        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Space(8);
            var header = new GUIStyle(EditorStyles.boldLabel) { fontSize = 18, wordWrap = true };
            header.normal.textColor = new Color(.25f, .8f, .95f);
            GUILayout.Label("SPARK // HEALTH INTELLIGENCE", header);
            EditorGUILayout.HelpBox("LOCAL DIAGNOSTICS • Production blocked • No SDK initialization • Native event bindings not certified", MessageType.Info);
            bool auto = SessionState.GetBool(AutoKey, false);
            bool next = EditorGUILayout.ToggleLeft("Auto-start local monitor on next Play Mode (this Editor session)", auto);
            if (next != auto) SessionState.SetBool(AutoKey, next);
            var m = SparkHealthV108Monitor.Active;
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying || m != null))
                if (GUILayout.Button("Start local monitor")) SparkHealthV108Monitor.StartLocal();
            using (new EditorGUI.DisabledScope(m == null))
                if (GUILayout.Button("Stop and discard session")) SparkHealthV108Monitor.StopLocal();
            EditorGUILayout.EndHorizontal();
            if (m != null)
            {
                GUILayout.Space(8);
                EditorGUILayout.LabelField("LIVE PERFORMANCE", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("FPS (2-second average)", m.Fps.ToString("F1"));
                Rect rect = EditorGUILayout.GetControlRect();
                EditorGUI.ProgressBar(rect, Mathf.Clamp01(m.Fps / 60f), "60 FPS reference (Editor only)");
                EditorGUILayout.LabelField("Unity allocated / reserved MiB", m.AllocatedMiB + " / " + m.ReservedMiB);
                EditorGUILayout.LabelField("Warning / error / exception / assert", m.WarningCount + " / " + m.ErrorCount + " / " + m.ExceptionCount + " / " + m.AssertCount);
                EditorGUILayout.LabelField("Network reachability (not connectivity)", ((NetworkReachability)m.Reachability).ToString());
                if (GUILayout.Button("Export local runtime evidence")) WriteRuntime(m);
            }
            else EditorGUILayout.HelpBox("Enter Play Mode, then start the monitor (or enable session auto-start before Play Mode). No collection is active.", MessageType.None);
            GUILayout.Space(8);
            EditorGUILayout.LabelField("CERTIFICATION", EditorStyles.boldLabel);
            if (GUILayout.Button("01  SDK / environment audit")) Write(Audit());
            if (GUILayout.Button("02  Isolated policy tests")) Write(Tests());
            if (GUILayout.Button("03  Run both local checks")) { Write(Audit()); Write(Tests()); }
            if (GUILayout.Button("Open report directory")) { Directory.CreateDirectory(ReportDir); EditorUtility.RevealInFinder(ReportDir); }
            EditorGUILayout.EndScrollView();
        }
        [Serializable] sealed class Check { public string name; public bool passed; }
        [Serializable] sealed class Report
        {
            public string schema = "spark.health.cert.v108", kind, generatedUtc, status, authority, package, unity;
            public string production = "BLOCKED", remoteDelivery = "NOT_IMPLEMENTED", nativeBindings = "NOT_CERTIFIED";
            public bool sdkInitialized = false, buildPerformed = false;
            public int total, passed;
            public Check[] checks;
        }
        [Serializable] sealed class RuntimeReport
        {
            public string schema = "spark.health.runtime.v108", status, authority = "EDITOR_PLAY_MODE_LOCAL_ONLY";
            public float fps; public long allocatedMiB, reservedMiB, warnings, errors, exceptions, asserts;
            public int reachability, samples;
            public Snapshot buffer;
        }
        static string ReportDir => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Reports", "SparkGlobalServices", "HealthV108");
        static void Save(string prefix, string json)
        {
            Directory.CreateDirectory(ReportDir);
            string path = Path.Combine(ReportDir, prefix + "_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + "_" + Guid.NewGuid().ToString("N").Substring(0,8) + ".json");
            File.WriteAllText(path, json); Debug.Log("[Spark V10.8] Local evidence: " + path);
        }
        static void Write(Report r) { Save(r.kind, JsonUtility.ToJson(r, true)); Debug.Log("[Spark V10.8] " + r.status + " " + r.passed + "/" + r.total); }
        static void WriteRuntime(SparkHealthV108Monitor m)
        {
            var snapshot = m.Capture(); if (snapshot == null) return;
            int count = 0; foreach (var entry in snapshot.entries) if (entry.signal == Signal.Sample) count++;
            var report = new RuntimeReport { status = count >= 3 ? "LOCAL_SAMPLING_EVIDENCE" : "INSUFFICIENT_SAMPLES", fps = m.Fps, allocatedMiB = m.AllocatedMiB, reservedMiB = m.ReservedMiB, warnings = m.WarningCount, errors = m.ErrorCount, exceptions = m.ExceptionCount, asserts = m.AssertCount, reachability = m.Reachability, samples = count, buffer = snapshot };
            Save("RuntimeEvidence", JsonUtility.ToJson(report, true));
        }
        sealed class Checks
        {
            readonly List<Check> checks = new List<Check>();
            public void Add(string name, Func<bool> test) { bool result; try { result = test(); } catch { result = false; } checks.Add(new Check { name = name, passed = result }); }
            public Report Finish(string kind, string authority)
            {
                int passed = 0; foreach (var c in checks) if (c.passed) passed++;
                return new Report { kind = kind, authority = authority, package = PlayerSettings.applicationIdentifier, unity = Application.unityVersion, generatedUtc = DateTime.UtcNow.ToString("o"), status = passed == checks.Count ? "LOCAL_CHECKS_PASS" : "LOCAL_CHECKS_FAILED", total = checks.Count, passed = passed, checks = checks.ToArray() };
            }
        }
        static bool HasType(string name)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies()) if (assembly.GetType(name, false) != null) return true;
            return false;
        }
        static Report Audit()
        {
            var c = new Checks();
            c.Add("Unity version", () => Application.unityVersion == "6000.3.19f1");
            c.Add("Android selected", () => EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android);
            c.Add("Package identifier", () => PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android) == "com.sarabix.spark");
            c.Add("IL2CPP configured", () => PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android) == ScriptingImplementation.IL2CPP);
            c.Add("ARM64 configured", () => (PlayerSettings.Android.targetArchitectures & AndroidArchitecture.ARM64) != 0);
            c.Add("Minimum API 25", () => (int)PlayerSettings.Android.minSdkVersion == 25);
            c.Add("Target API 36", () => (int)PlayerSettings.Android.targetSdkVersion == 36);
            c.Add("No reported compilation failure", () => !EditorUtility.scriptCompilationFailed);
            c.Add("Firebase Core type visible", () => HasType("Firebase.FirebaseApp"));
            c.Add("Analytics type visible", () => HasType("Firebase.Analytics.FirebaseAnalytics"));
            c.Add("Crashlytics type visible", () => HasType("Firebase.Crashlytics.Crashlytics"));
            c.Add("Native bindings disabled", () => !SparkHealthV108Monitor.NativeBindingCertified);
            return c.Finish("HealthAudit", "EDITOR_API_PRESENCE_ONLY");
        }
        static Report Tests()
        {
            var c = new Checks();
            c.Add("Empty buffer", () => new LocalBuffer().Capture().entries.Length == 0);
            c.Add("Invalid capacity", () => { try { new LocalBuffer(513); return false; } catch (ArgumentOutOfRangeException) { return true; } });
            c.Add("Valid sample", () => new LocalBuffer().TryRecord(Source.Health, Signal.Sample, 0, 600, 1024));
            c.Add("Negative values denied", () => !new LocalBuffer().TryRecord(Source.Health, Signal.Sample, 0, -1));
            c.Add("Negative time denied", () => !new LocalBuffer().TryRecord(Source.Health, Signal.LowMemory, -1));
            c.Add("Invalid source denied", () => !new LocalBuffer().TryRecord((Source)99, Signal.Sample, 0));
            c.Add("Invalid event denied", () => !new LocalBuffer().TryRecord(Source.Health, (Signal)99, 0));
            c.Add("No health objective spoofing", () => !new LocalBuffer().TryRecord(Source.Health, Signal.ObjectiveVerified, 0, 1));
            c.Add("Wrong native source denied", () => !new LocalBuffer().TryRecord(Source.NativeAI, Signal.ObjectiveVerified, 0, 1, 0, 1));
            c.Add("Valid native schema (synthetic)", () => new LocalBuffer().TryRecord(Source.NativeObjectiveEvaluator, Signal.ObjectiveVerified, 0, 130, 0, 1));
            c.Add("Level zero denied", () => !new LocalBuffer().TryRecord(Source.NativeProgression, Signal.LevelStarted, 0, 0, 0, 1));
            c.Add("Level 131 denied", () => !new LocalBuffer().TryRecord(Source.NativeProgression, Signal.LevelStarted, 0, 131, 0, 1));
            c.Add("Native sequence required", () => !new LocalBuffer().TryRecord(Source.NativeProgression, Signal.LevelStarted, 0, 1));
            c.Add("Duplicate sequence denied", () => { var b = new LocalBuffer(); return b.TryRecord(Source.NativeProgression, Signal.LevelStarted, 0, 1, 0, 1) && !b.TryRecord(Source.NativeProgression, Signal.LevelEnded, 1, 1, 0, 1); });
            c.Add("Stale sequence denied", () => { var b = new LocalBuffer(); return b.TryRecord(Source.NativeAI, Signal.AbilitySucceeded, 0, 0, 100, 3) && !b.TryRecord(Source.NativeAI, Signal.AbilityFailed, 1, 0, 100, 2); });
            c.Add("Backward time denied", () => { var b = new LocalBuffer(); return b.TryRecord(Source.Health, Signal.LowMemory, 2) && !b.TryRecord(Source.Health, Signal.LowMemory, 1); });
            c.Add("Bounded FIFO order", () => { var b = new LocalBuffer(2); for (int i=0;i<3;i++) b.TryRecord(Source.Health, Signal.LowMemory, i); var s=b.Capture(); return s.entries.Length==2 && s.overwritten==1 && s.entries[0].sequence==2 && s.entries[1].sequence==3; });
            c.Add("Rate limit and reset", () => { var b = new LocalBuffer(); for(int i=0;i<24;i++) if(!b.TryRecord(Source.Health,Signal.LowMemory,0)) return false; return !b.TryRecord(Source.Health,Signal.LowMemory,0) && b.TryRecord(Source.Health,Signal.LowMemory,1) && b.Capture().rateLimited==1; });
            c.Add("Snapshot isolation", () => { var b = new LocalBuffer(); b.TryRecord(Source.Health,Signal.LowMemory,0); var s=b.Capture(); s.entries[0].value=99; return b.Capture().entries[0].value==0; });
            c.Add("Invalid service ID denied", () => !new LocalBuffer().TryRecord(Source.NativeService, Signal.ServiceReady, 0, 13, 0, 1));
            c.Add("Invalid reachability denied", () => !new LocalBuffer().TryRecord(Source.Health, Signal.ReachabilityChanged, 0, 3));
            c.Add("Log counters drain", () => { var l=new LogCounters(); l.Add(0); l.Add(0); l.Add(1); return l.Drain(0)==2 && l.Drain(0)==0 && l.Drain(1)==1; });
            c.Add("Invalid log category ignored", () => { var l=new LogCounters(); l.Add(-1); l.Add(4); return l.Drain(4)==0 && l.Drain(0)==0; });
            c.Add("Remote delivery blocked", () => new LocalBuffer().Capture().production=="BLOCKED" && new LocalBuffer().Capture().remoteDelivery=="NOT_IMPLEMENTED");
            c.Add("Native observer gate denies", () => !SparkHealthV108Monitor.ObserveNative(Source.NativeObjectiveEvaluator,Signal.ObjectiveVerified,1,0,1));
            c.Add("Closed schema contains no raw payload", () => { var b=new LocalBuffer(); b.TryRecord(Source.Health,Signal.Exception,0); string json=JsonUtility.ToJson(b.Capture()); return !json.Contains("stackTrace") && !json.Contains("accountId") && !json.Contains("message"); });
            return c.Finish("PolicyTests", "ISOLATED_SYNTHETIC_ONLY");
        }
    }
}
