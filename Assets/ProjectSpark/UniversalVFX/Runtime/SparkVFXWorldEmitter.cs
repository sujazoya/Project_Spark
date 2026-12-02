using System.Collections.Generic;
using UnityEngine;
namespace ProjectSpark.UniversalVFX
{
    public sealed class SparkVFXWorldEmitter : MonoBehaviour
    {
        public SparkVFXService service;public SparkVFXWorldProfile profile;public Transform[] anchors;
        readonly List<SparkVFXHandle> handles=new List<SparkVFXHandle>();
        void Start()=>Activate();
        public void Activate(){Deactivate();if(!service||!profile)return;service.world=profile;if(profile.quality)service.SetQuality(profile.quality);if(profile.ambient==null||anchors==null)return;foreach(var a in anchors)if(a)foreach(var effect in profile.ambient)if(effect)handles.Add(service.Play(effect,a.position,a));}
        public void Deactivate(){foreach(var h in handles)h.Stop();handles.Clear();}
        void OnDisable()=>Deactivate();
    }
}
