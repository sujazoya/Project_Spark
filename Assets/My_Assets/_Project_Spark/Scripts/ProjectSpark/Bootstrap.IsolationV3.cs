using System;
using System.Collections;
using System.Globalization;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace ProjectSpark.Bootstrap
{
    public sealed partial class Bootstrap
    {
        const string IsolationProbePath = "Assets/ProjectSpark/SceneIsolationV3/Diagnostics/SparkEmptyProbe.unity";
        static bool IsolationEnabled => Debug.isDebugBuild && !Application.isEditor && Application.platform == RuntimePlatform.Android;
        static bool IsolationProbeAvailable => IsolationEnabled && SceneUtility.GetBuildIndexByScenePath(IsolationProbePath) >= 0;
        static void IsolationTrace(string phase, AsyncOperation op = null)
        {
            if (!IsolationEnabled) return;
            const long mib = 1048576;
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[SparkIsolationV3] phase={0} uptime={1:F3} frame={2} progress={3:F3} done={4} active={5} allocatedMiB={6} reservedMiB={7} focused={8}",
                phase, Time.realtimeSinceStartupAsDouble, Time.frameCount, op == null ? -1f : op.progress,
                op != null && op.isDone, SceneManager.GetActiveScene().name,
                Profiler.GetTotalAllocatedMemoryLong()/mib, Profiler.GetTotalReservedMemoryLong()/mib, Application.isFocused));
        }
        static void IsolationPoll(string phase, AsyncOperation op, ref double next)
        {
            if (!IsolationEnabled) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < next) return;
            next = now + 2;
            IsolationTrace(phase, op);
        }
        void IsolationEnterProbe()
        {
            if (!IsolationProbeAvailable || navigation != Navigation.Welcome) return;
            navigation = Navigation.Loading;
            loadStarted = Time.realtimeSinceStartupAsDouble;
            Begin(Page.Loading);
            PresentIntro("DEV: Loading empty scene", 0);
            StartCoroutine(IsolationRunProbe());
        }
        IEnumerator IsolationRunProbe()
        {
            yield return null;
            int index = SceneUtility.GetBuildIndexByScenePath(IsolationProbePath);
            AsyncOperation op = null;
            IsolationTrace("PROBE_REQUEST_BEFORE");
            try { if (index >= 0) op = SceneManager.LoadSceneAsync(index, LoadSceneMode.Single); }
            catch (Exception e) { IsolationTrace("PROBE_EXCEPTION_" + e.GetType().Name); }
            IsolationTrace("PROBE_REQUEST_RETURNED", op);
            if (op == null)
            {
                IsolationTrace("PROBE_REJECTED");
                stage.text = "DEV: Probe request failed. Restart app.";
                yield break;
            }
            double next = 0;
            while (!op.isDone)
            {
                IsolationPoll("PROBE_PROGRESS", op, ref next);
                if (bar) bar.anchorMax = new Vector2(op.progress, 1);
                if (stage && Time.realtimeSinceStartupAsDouble-loadStarted > 45)
                    stage.text = "DEV: Empty scene still loading";
                yield return null;
            }
            IsolationTrace("PROBE_OPERATION_DONE", op);
            bool valid = SceneManager.GetActiveScene().path == IsolationProbePath;
            IsolationTrace(valid ? "PROBE_ACTIVE_CONFIRMED" : "PROBE_WRONG_ACTIVE_SCENE");
            if (bar) bar.anchorMax = Vector2.one;
            if (stage) stage.text = valid ? "DEV: Empty scene PASS. Restart app for MainMenu test." : "DEV: Wrong active scene. Restart app.";
            // Intentionally stop here. No MainMenu request, no Bind(), no campaign mutations.
        }
    }
}
