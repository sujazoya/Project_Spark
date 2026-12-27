using UnityEngine;
namespace ProjectSpark.AdaptiveUI
{
    [DisallowMultipleComponent]
    public sealed class SparkNativeWindowTarget : MonoBehaviour
    {
        [SerializeField] string stableKey,label,nativePanelId;
        [SerializeField] SparkNativeGeometryMode geometryMode;
        [SerializeField] bool permitModalInnerWindow;
        void OnEnable()
        {
            if(Application.isPlaying&&transform is RectTransform rt)
                SparkNativeWindowBridge.Register(rt,stableKey,label,nativePanelId,geometryMode,permitModalInnerWindow);
        }
        public void Configure(string key,string caption,string nativeId="",SparkNativeGeometryMode mode=SparkNativeGeometryMode.DirectRelative,bool modal=false)
        {stableKey=key;label=caption;nativePanelId=nativeId;geometryMode=mode;permitModalInnerWindow=modal;}
    }
}
