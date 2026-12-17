using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using ProjectSpark.RuntimeOmega;
namespace ProjectSpark.RuntimeOmega.Editor
{
    public static class OmegaLifecycleMenu
    {
        [MenuItem("Tools/Project Spark/Runtime Omega V6/01 Run isolated lifecycle self-test")]
        private static void Run()
        {
            if(!Application.isPlaying || SceneManager.sceneCount!=1 || SceneManager.GetActiveScene().name!="OmegaLifecycleTest")
            {Debug.LogWarning("[SparkRuntimeOmegaV6] Open a saved empty OmegaLifecycleTest scene and enter Play Mode. Do not run in gameplay.");return;}
            if(Object.FindFirstObjectByType<OmegaLifecycleProbe>())return;
            new GameObject("Omega V6 isolated test").AddComponent<OmegaLifecycleProbe>();
        }
    }
}
