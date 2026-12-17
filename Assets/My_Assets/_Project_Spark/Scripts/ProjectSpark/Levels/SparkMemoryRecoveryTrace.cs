using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
namespace ProjectSpark.Gameplay
{
    internal static class SparkMemoryRecoveryTrace
    {
        private static int lowCount;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Application.lowMemory -= Low;
            SceneManager.sceneLoaded -= Loaded;
            lowCount = 0;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            Application.lowMemory -= Low;
            Application.lowMemory += Low;
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
            Write("before_scene");
        }
        private static void Loaded(Scene scene, LoadSceneMode mode) => Write("scene_loaded:" + scene.name);
        private static void Low() { ++lowCount; if (lowCount == 1 || lowCount % 5 == 0) Write("low_memory:" + lowCount); }
        private static void Write(string phase)
        {
            const long mb = 1024L * 1024L;
            Debug.Log($"[SparkMemoryV1] phase={phase} uptime={Time.realtimeSinceStartupAsDouble:F2} allocatedMiB={Profiler.GetTotalAllocatedMemoryLong()/mb} reservedMiB={Profiler.GetTotalReservedMemoryLong()/mb} monoUsedMiB={Profiler.GetMonoUsedSizeLong()/mb} systemMiB={SystemInfo.systemMemorySize}");
        }
    }
}
