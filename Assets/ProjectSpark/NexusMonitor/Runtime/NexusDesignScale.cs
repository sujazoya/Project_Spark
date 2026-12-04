using UnityEngine;
namespace ProjectSpark.NexusMonitor
{
    public sealed class NexusDesignScale : MonoBehaviour
    {
        public RectTransform target;
        void LateUpdate(){if(target)transform.localScale=Vector3.one*Mathf.Max(.0001f,target.rect.width/1920f);}
    }
}
