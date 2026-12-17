using UnityEngine;
using UnityEngine.UI;
namespace ProjectSpark.UIManagement
{
    public sealed class OmegaWallView:MonoBehaviour
    {
        public Button master,monitor;
        public RectTransform safeArea;
#if UNITY_EDITOR
        public static OmegaWallView Bake(GameObject host)=>host.AddComponent<SparkWorkshopWallDisplays>().CreateView();
#endif
    }
}
