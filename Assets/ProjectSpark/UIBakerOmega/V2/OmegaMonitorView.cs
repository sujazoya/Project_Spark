using UnityEngine;
namespace ProjectSpark.UIManagement
{
    [DisallowMultipleComponent]
    public sealed class OmegaMonitorView:MonoBehaviour
    {
        public GameObject[] nodes;
        public Component[] components;
        public bool Valid(){
            if(nodes==null||nodes.Length==0||nodes[0]!=gameObject||components==null)return false;
            foreach(var item in nodes)if(!item||!item.transform.IsChildOf(transform))return false;
            foreach(var component in components)if(!component)return false;
            return true;
        }
    }
}
