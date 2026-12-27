
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectSpark.Gameplay
{
    /// <summary>
    /// Provides scene reset functionality for Project Spark.
    ///
    /// Reloading the active scene restores all scene objects
    /// to their serialized scene state.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SparkSceneReset : MonoBehaviour
    {
        /// <summary>
        /// Resets the currently active scene.
        /// </summary>
        public void ResetScene()
        {
            Scene activeScene =
                SceneManager.GetActiveScene();

            ProjectSpark.Bootstrap.Bootstrap.ResetThroughOwner(()=>RequestReset(() => SceneManager.LoadSceneAsync(activeScene.buildIndex, LoadSceneMode.Single)));
        }

        /// <summary>
        /// Resets the currently active scene by name.
        /// </summary>
        public void ResetSceneByName()
        {
            Scene activeScene =
                SceneManager.GetActiveScene();

            ProjectSpark.Bootstrap.Bootstrap.ResetThroughOwner(()=>RequestReset(() => SceneManager.LoadSceneAsync(activeScene.name, LoadSceneMode.Single)));
        }

        private static AsyncOperation pendingReset;

        private static void RequestReset(System.Func<AsyncOperation> load)
        {
            if (pendingReset != null && !pendingReset.isDone) return;
            pendingReset = load();
            if (pendingReset == null)
                throw new System.InvalidOperationException("Unity rejected the scene reset request.");
        }

        /// <summary>
        /// Can be connected directly to a Unity UI Button.
        /// </summary>
        public void ResetFromButton()
        {
            ResetScene();
        }
    }
}
