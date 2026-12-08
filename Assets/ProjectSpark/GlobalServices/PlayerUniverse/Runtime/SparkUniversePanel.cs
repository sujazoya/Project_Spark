using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace ProjectSpark.GlobalServices.PlayerUniverse
{
    // Bind manually to an existing UI or a dedicated preview scene. No automatic scene changes.
    public sealed class SparkUniversePanel : MonoBehaviour
    {
        [SerializeField] TMP_Text status;
        [SerializeField] Button achievements, leaderboards;
        SparkUniverseSettings settings;
        void OnEnable(){settings=Resources.Load<SparkUniverseSettings>("SparkUniverseSettings");if(achievements)achievements.onClick.AddListener(OpenAchievements);if(leaderboards)leaderboards.onClick.AddListener(OpenLeaderboards);Refresh();}
        void OnDisable(){if(achievements)achievements.onClick.RemoveListener(OpenAchievements);if(leaderboards)leaderboards.onClick.RemoveListener(OpenLeaderboards);}
        public void Refresh(){bool can=SparkUniversePlayGames.CanBrowse(settings);if(achievements)achievements.interactable=can;if(leaderboards)leaderboards.interactable=can;if(status)status.text=can?"PLAY GAMES CONNECTED — BROWSE ONLY":"OFFLINE / STAGING NOT READY";}
        public void OpenAchievements(){SparkUniversePlayGames.ShowAchievements(settings);Refresh();}
        public void OpenLeaderboards(){SparkUniversePlayGames.ShowLeaderboards(settings);Refresh();}
    }
}
