using UnityEngine;
namespace ProjectSpark.NexusMonitor
{
    public sealed class NexusReopenControl : MonoBehaviour
    {
        public NexusLiveMonitor monitor;
        CanvasGroup group;
        void Awake(){group=gameObject.AddComponent<CanvasGroup>();}
        void LateUpdate(){if(!group||!monitor)return;bool open=monitor.IsOpen;group.alpha=open?0:1;group.blocksRaycasts=!open;group.interactable=!open;}
    }
}
