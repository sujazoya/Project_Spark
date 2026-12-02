using UnityEngine;
namespace ProjectSpark.UniversalVFX
{
    /// <summary>Explicit UnityEvent entry points; never drives game state.</summary>
    public sealed class SparkVFXEventRouter : MonoBehaviour
    {
        public SparkVFXService service;public Transform anchor; public string effectId="interaction.select";public bool attach=true;
        SparkVFXHandle current;
        public void Trigger()=>TriggerId(effectId);
        public void TriggerId(string id){Stop();if(!service)return;var t=anchor?anchor:transform;current=service.Play(id,t.position,attach?t:null);}
        public void Stop()=>current.Stop();
        void OnDisable()=>Stop();
    }
}
