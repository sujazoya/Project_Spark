using System;
using UnityEngine;
namespace ProjectSpark.UniversalVFX {
    [Serializable] public sealed class SparkVFXStateMapping {public string state,effectId; public bool persistent; public Transform anchor; public SparkInspectionMode inspectionMode; public bool useInspection; [Range(0,1)]public float inspectionValue=.5f;}
    /// <summary>Map authoritative state notifications or UnityEvents to visual-only feedback.</summary>
    public sealed class SparkVFXStateChannel : MonoBehaviour {
        public SparkVFXService service;public SparkVFXMeshInspection inspection;public SparkVFXStateMapping[] mappings;
        public string CurrentState{get;private set;}="";SparkVFXHandle active;
        public void Publish(string state){if(!isActiveAndEnabled||string.IsNullOrEmpty(state)||state==CurrentState)return;ResetState();if(mappings==null)return;foreach(var m in mappings){if(m==null||m.state!=state)continue;CurrentState=state;var a=m.anchor?m.anchor:transform;if(service){var h=service.Play(m.effectId,a.position,m.persistent?a:null);if(m.persistent)active=h;}if(m.useInspection&&inspection)inspection.Show(m.inspectionMode,m.inspectionValue);return;}}
        public void ResetState(){active.Stop();if(inspection)inspection.Hide();CurrentState="";}void OnDisable()=>ResetState();
    }
}
