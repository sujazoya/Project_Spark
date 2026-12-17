#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
namespace ProjectSpark.RuntimeOmega.Editor
{
    public static class OmegaAdaptiveMenu
    {
        private const string Menu = "Tools/Project Spark/Runtime Omega V8/";
        [MenuItem(Menu+"01 Run adaptive policy self-test")]
        private static void Run()
        {
            try { Debug.Log("[SparkRuntimeOmegaV8] SELF_TEST PASS " + OmegaFrameScheduler.RunAdaptivePolicySelfTest()); }
            catch(System.Exception e) { Debug.LogError("[SparkRuntimeOmegaV8] SELF_TEST FAIL"); Debug.LogException(e); }
        }
        [MenuItem(Menu+"02 Print scheduler metrics")]
        private static void Metrics() => Debug.Log(OmegaFrameScheduler.Snapshot());
        [MenuItem(Menu+"03 Enable adaptive scheduling (Play Mode)")]
        private static void Enable() { if(Application.isPlaying) OmegaFrameScheduler.SetAdaptiveSchedulingEnabled(true); }
        [MenuItem(Menu+"04 Use fixed V6 scheduling (Play Mode)")]
        private static void Disable() { if(Application.isPlaying) OmegaFrameScheduler.SetAdaptiveSchedulingEnabled(false); }
    }
}
#endif
