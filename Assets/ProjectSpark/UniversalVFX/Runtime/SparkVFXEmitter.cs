using UnityEngine;
namespace ProjectSpark.UniversalVFX
{
    public sealed class SparkVFXEmitter : MonoBehaviour
    {
        public SparkVFXService service;public SparkVFXDefinition effect;public Transform anchor;public bool playOnEnable,attach=true;
        SparkVFXHandle handle;
        void OnEnable(){if(playOnEnable)Play();}
        public void Play(){Stop();if(service && effect){var t=anchor?anchor:transform;handle=service.Play(effect,t.position,attach?t:null);}}
        public void Stop()=>handle.Stop();
        void OnDisable()=>Stop();
    }
}
