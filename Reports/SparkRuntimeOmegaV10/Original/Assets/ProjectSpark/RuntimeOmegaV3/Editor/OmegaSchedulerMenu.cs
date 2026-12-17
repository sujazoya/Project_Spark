using UnityEditor;
using UnityEngine;
using ProjectSpark.RuntimeOmega;
namespace ProjectSpark.RuntimeOmega.Editor
{
    public static class OmegaSchedulerMenu
    {
        private const string Menu="Tools/Project Spark/Runtime Omega V3/";
        [MenuItem(Menu+"01 Run scheduler self-test (Play Mode)")]
        private static void Test()
        {
            if(!EditorApplication.isPlaying){Debug.LogWarning("Enter Play Mode first.");return;}
            if(Object.FindFirstObjectByType<OmegaSchedulerSelfTest>()){Debug.LogWarning("Self-test already running.");return;}
            new GameObject("Omega scheduler self-test").AddComponent<OmegaSchedulerSelfTest>();
        }
        [MenuItem(Menu+"02 Print scheduler metrics")]
        private static void Metrics(){Debug.Log(OmegaFrameScheduler.Snapshot());}
    }
}
