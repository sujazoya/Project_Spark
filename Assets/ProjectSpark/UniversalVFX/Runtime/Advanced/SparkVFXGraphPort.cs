using UnityEngine;
namespace ProjectSpark.UniversalVFX {
    /// <summary>Optional explicitly authored GPU prefab. CPU fallback on mobile or missing compute capability. Prefab must be visual-only.</summary>
    public sealed class SparkVFXGraphPort : MonoBehaviour {
        public GameObject gpuVisualPrefab; public SparkVFXService service;public string fallbackEffect="electrical.contact_sparks";public bool allowMobileGPU=false;public Transform anchor;
        GameObject instance;SparkVFXHandle fallback;bool playing;
        public void Play(){Stop();if(!isActiveAndEnabled)return;var t=anchor?anchor:transform;if(gpuVisualPrefab&&SystemInfo.supportsComputeShaders&&(!Application.isMobilePlatform||allowMobileGPU)){instance=Instantiate(gpuVisualPrefab,t,false);instance.SetActive(true);playing=true;}else if(service){fallback=service.Play(fallbackEffect,t.position,t);playing=fallback.IsAlive;}}
        public void Stop(){if(instance){instance.SetActive(false);Destroy(instance);}instance=null;fallback.Stop();playing=false;}
        public bool IsPlaying=>playing&&(instance||fallback.IsAlive);void OnDisable()=>Stop();
    }
}
