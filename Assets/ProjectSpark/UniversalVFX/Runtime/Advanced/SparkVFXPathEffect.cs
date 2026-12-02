using UnityEngine;
using UnityEngine.Rendering;
namespace ProjectSpark.UniversalVFX {
    public enum SparkPathMode { Arc, Measurement, Sine, PWM, MagneticLoop, Voice }
    /// <summary>Dedicated line overlay. Sine/PWM/field are conceptual, never live solver data.</summary>
    [DisallowMultipleComponent] public sealed class SparkVFXPathEffect : MonoBehaviour {
        public Transform start,end; public Material material; public SparkPathMode mode;
        [Range(8,128)] public int segments=48; [Min(.001f)] public float width=.014f;
        [Min(0)] public float amplitude=.12f; [Min(0)] public float frequency=2; [Range(.05f,.95f)] public float duty=.5f;
        public Color color=Color.cyan; public bool animate=true; LineRenderer line; Vector3[] points; float voice;
        public void SetVoiceAmplitude(float value){voice=float.IsNaN(value)||float.IsInfinity(value)?0:Mathf.Clamp01(value);}
        void OnEnable(){if(!material)return;var g=new GameObject("Spark dedicated path");g.layer=gameObject.layer;g.transform.SetParent(transform,false);line=g.AddComponent<LineRenderer>();line.sharedMaterial=material;line.useWorldSpace=true;line.textureMode=LineTextureMode.Stretch;line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;line.numCornerVertices=2;line.numCapVertices=2;}
        void LateUpdate(){if(!line)return;if(!start||!end){line.enabled=false;return;}var a=start.position;var b=end.position;var axis=b-a;if(axis.sqrMagnitude<.0000001f){line.enabled=false;return;}var side=Vector3.Cross(axis.normalized,Vector3.up);if(side.sqrMagnitude<.001f)side=Vector3.Cross(axis.normalized,Vector3.right);side.Normalize();var up=Vector3.Cross(axis.normalized,side);int count=Mathf.Clamp(segments,8,128)+1;if(points==null||points.Length!=count)points=new Vector3[count];float time=animate?Time.time:0;for(int i=0;i<count;i++){float t=(float)i/(count-1),phase=t*frequency*6.283185f-time*3;var p=Vector3.Lerp(a,b,t);float taper=Mathf.Sin(t*Mathf.PI);switch(mode){case SparkPathMode.Arc:p+=side*(Mathf.PerlinNoise(t*14,time*18)-.5f)*amplitude*taper+up*(Mathf.PerlinNoise(t*20,time*13+5)-.5f)*amplitude*taper;break;case SparkPathMode.Sine:p+=up*Mathf.Sin(phase)*amplitude;break;case SparkPathMode.PWM:p+=up*(Mathf.Repeat(phase/6.283185f,1)<duty?amplitude:0);break;case SparkPathMode.MagneticLoop:p=(a+b)*.5f+axis*.5f*Mathf.Cos(t*6.283185f)+up*amplitude*Mathf.Sin(t*6.283185f);break;case SparkPathMode.Voice:p+=up*Mathf.Sin(phase*3)*amplitude*voice*taper;break;}points[i]=p;}line.positionCount=count;line.SetPositions(points);line.widthMultiplier=width;line.startColor=line.endColor=color;line.enabled=true;}
        void OnDisable(){if(line){line.enabled=false;Destroy(line.gameObject);}line=null;}
    }
}
