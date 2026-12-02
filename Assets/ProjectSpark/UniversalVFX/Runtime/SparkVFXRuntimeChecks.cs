using System.Collections;
using UnityEngine;
namespace ProjectSpark.UniversalVFX
{
    public sealed class SparkVFXRuntimeChecks : MonoBehaviour
    {
        public SparkVFXService service;
        public string LastResult{get;private set;}="Not run";
        bool running;
        public void Run(){if(!running&&service&&service.database)StartCoroutine(Check());}
        IEnumerator Check(){running=true;int passed=0,total=0;service.StopAll();var position=transform.position;var h=service.Play("interaction.select",position);total++;if(h.IsAlive)passed++;h.Stop();total++;if(!h.IsAlive&&service.ActiveCount==0&&service.ReservedParticles==0)passed++;var next=service.Play("interaction.select",position);total++;if(next.IsAlive&&!h.IsAlive)passed++;next.Stop();var target=new GameObject("VFX test target");var attached=service.Play("ai.idle_core",position,target.transform);Destroy(target);yield return null;yield return null;total++;if(!attached.IsAlive)passed++;for(int i=0;i<300;i++)service.Play("interaction.select",position);total++;if(service.ActiveCount<=(service.quality?service.quality.maxEffects:32)&&service.ReservedParticles<=(service.quality?service.quality.maxParticles:256))passed++;service.StopAll();total++;if(service.ActiveCount==0&&service.ReservedParticles==0)passed++;LastResult=$"{passed}/{total} checks passed";Debug.Log("[Spark VFX] "+LastResult,this);running=false;}
    }
}
