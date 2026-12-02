using System;using System.Collections;using System.Collections.Generic;using UnityEngine;
namespace ProjectSpark.UniversalVFX {
    [Serializable] public sealed class SparkVFXCue { [Min(0)]public float delay;public string effectId;public Transform anchor;public bool attach;[Range(0,4)]public float intensity=1; }
    public sealed class SparkVFXSequence : MonoBehaviour {public SparkVFXService service;public SparkVFXCue[] cues;readonly List<SparkVFXHandle> handles=new List<SparkVFXHandle>();Coroutine task;
        public void Play(){Stop();if(isActiveAndEnabled&&service&&cues!=null&&cues.Length>0)task=StartCoroutine(Run());}
        IEnumerator Run(){yield return null;foreach(var cue in cues){if(cue==null)continue;if(cue.delay>0)yield return new WaitForSeconds(cue.delay);if(!service)break;var t=cue.anchor?cue.anchor:transform;var h=service.Play(cue.effectId,t.position,cue.attach?t:null,cue.intensity);if(h.IsAlive)handles.Add(h);}task=null;}
        public void Stop(){if(task!=null)StopCoroutine(task);task=null;foreach(var h in handles)h.Stop();handles.Clear();}void OnDisable()=>Stop();
    }
}
