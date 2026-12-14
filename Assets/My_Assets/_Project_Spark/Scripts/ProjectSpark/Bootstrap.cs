using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectSpark.Bootstrap
{
    public sealed partial class Bootstrap : MonoBehaviour
    {
        private const string MainMenuPath = "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";

        private void Start()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (IsPlayTestLoop())
            {
                StartCoroutine(RunOnTestDevice());
                return;
            }
#endif
            StartPlayer();
        }
    }
}
