using System.Collections.Generic;
using UnityEngine;
namespace ProjectSpark.FinalCharacter
{
    [DefaultExecutionOrder(2050)]
    public sealed class SparkFinalLegacyVisualGuard : MonoBehaviour
    {
        readonly List<Renderer> hidden = new List<Renderer>();
        public static bool IsOld(string n) => n == "Spark_FlyingRobo_Visual" || n == "Spark_V4_ReferenceShell" ||
            n == "V4_Right_ArmSkin" || n == "V4_Left_ArmSkin" || n.StartsWith("V4_Shell_") || n.StartsWith("Spark AAA Telescopic ");
        void Start(){Refresh();}
        public void Refresh(){hidden.Clear();foreach(var r in GetComponentsInChildren<Renderer>(true)){for(var t=r.transform;t&&t!=transform;t=t.parent){if(IsOld(t.name)){hidden.Add(r);break;}}}}
        void LateUpdate(){foreach(var r in hidden)if(r)r.forceRenderingOff=true;}
    }
}
