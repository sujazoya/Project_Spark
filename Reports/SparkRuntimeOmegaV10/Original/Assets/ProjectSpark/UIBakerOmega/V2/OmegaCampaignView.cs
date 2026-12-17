using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace ProjectSpark.UI
{
    public sealed class OmegaCampaignView:MonoBehaviour
    {
        public TMP_Text title;
        public Button[] pages;
        public TMP_Text[] typography;
        public RectTransform objectiveContainer;
        public Image accessPlate;
        public RectTransform overlay;
        public RectTransform shell;
        public RectTransform chapterColumn;
        public RectTransform missionColumn;
        public RectTransform briefColumn;
        public RectTransform body;
        public ScrollRect chapterScroll;
        public ScrollRect missionScroll;
        public ScrollRect briefScroll;
        public GridLayoutGroup missionGrid;
        public Image briefArtwork;
        public RectTransform header;
        public RectTransform compactTabs;
        public RectTransform headerTitleRect;
        public RectTransform showcase;
        public RectTransform cover;
        public RectTransform galleryHeading;
        public TMP_Text campaignEyebrow;
        public TMP_Text showcaseTitle;
        public TMP_Text showcaseIndex;
        public TMP_Text showcaseState;
        public TMP_Text galleryCount;
        public Image showcaseRail;
        public Button previousMission;
        public Button nextMission;
        public Image chapterIcon;
        public ContentSizeFitter missionFitter;
        public Button themeButton;
        public Button motionButton;
        public TMP_Text themeLabel;
        public TMP_Text motionLabel;
        public Button close;
        public Button launch;
        public Button resume;
        public TMP_Text total;
        public TMP_Text chapterHeading;
        public TMP_Text chapterDescription;
        public TMP_Text briefNumber;
        public TMP_Text briefTitle;
        public TMP_Text description;
        public TMP_Text rule;
        public TMP_Text objectivesHeading;
        public TMP_Text objectives;
        public TMP_Text status;
        public TMP_Text launchText;
        public RectTransform completionFill;
    }
}
