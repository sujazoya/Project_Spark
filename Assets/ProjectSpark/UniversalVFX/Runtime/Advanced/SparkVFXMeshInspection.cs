using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace ProjectSpark.UniversalVFX {
    public enum SparkInspectionMode { Hologram, Highlight, Thermal, Damage, Reconstruction, Scanner }
    /// <summary>Opt-in independent mesh overlays; no writes to the source material or renderer.</summary>
    [DisallowMultipleComponent] public sealed class SparkVFXMeshInspection : MonoBehaviour {
        public Material material; public Renderer[] sources; public SparkInspectionMode mode;
        [ColorUsage(true,true)] public Color tint=Color.cyan; [Range(0,1)] public float opacity=.65f;
        [Range(0,8)] public float strength=1.4f; public bool section; public Vector3 axis=Vector3.up;
        readonly List<Renderer> overlays=new List<Renderer>(); readonly List<Renderer> originals=new List<Renderer>();
        MaterialPropertyBlock block; float progress; bool showing, animate; float seconds=1; float start;
        static readonly int Tint=Shader.PropertyToID("_Tint"), Strength=Shader.PropertyToID("_Strength"),Opacity=Shader.PropertyToID("_Opacity"),Mode=Shader.PropertyToID("_Mode"),Progress=Shader.PropertyToID("_Progress"),BMin=Shader.PropertyToID("_BoundsMin"),BSize=Shader.PropertyToID("_BoundsSize"),Axis=Shader.PropertyToID("_Axis"),Clip=Shader.PropertyToID("_Clip");
        void OnEnable(){if(showing){Ensure();Apply();}}
        void Ensure(){if(overlays.Count>0||!material||sources==null)return;block=new MaterialPropertyBlock();foreach(var source in sources){if(!source||originals.Contains(source))continue;Mesh mesh=null;var sk=source as SkinnedMeshRenderer;var mf=source.GetComponent<MeshFilter>();if(sk)mesh=sk.sharedMesh;else if(source is MeshRenderer&&mf)mesh=mf.sharedMesh;if(!mesh)continue;var g=new GameObject("Spark inspection overlay");g.layer=source.gameObject.layer;g.transform.SetParent(source.transform,false);Renderer r;if(sk){var s=g.AddComponent<SkinnedMeshRenderer>();s.sharedMesh=mesh;s.bones=sk.bones;s.rootBone=sk.rootBone;s.localBounds=sk.localBounds;r=s;}else{g.AddComponent<MeshFilter>().sharedMesh=mesh;r=g.AddComponent<MeshRenderer>();}var mats=new Material[mesh.subMeshCount];for(int i=0;i<mats.Length;i++)mats[i]=material;r.sharedMaterials=mats;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;overlays.Add(r);originals.Add(source);}}
        public void Show(SparkInspectionMode value,float normalizedVisualValue){if(float.IsNaN(normalizedVisualValue)||float.IsInfinity(normalizedVisualValue)){Hide();return;}mode=value;progress=Mathf.Clamp01(normalizedVisualValue);animate=false;showing=true;if(isActiveAndEnabled){Ensure();Apply();}}
        public void Scan(float duration){Show(SparkInspectionMode.Scanner,0);seconds=Mathf.Max(.05f,duration);start=Time.time;animate=true;}
        public void SetProgress(float value){if(float.IsNaN(value)||float.IsInfinity(value)){Hide();return;}progress=Mathf.Clamp01(value);if(showing&&isActiveAndEnabled)Apply();}
        public void Hide(){showing=false;animate=false;foreach(var r in overlays)if(r)r.enabled=false;}
        void LateUpdate(){if(!showing)return;if(animate){progress=Mathf.Clamp01((Time.time-start)/seconds);if(progress>=1)animate=false;}Apply();}
        void Apply(){if(block==null)return;Bounds bounds=default;bool has=false;for(int i=0;i<originals.Count;i++){var r=originals[i];if(!r||!r.enabled||!r.gameObject.activeInHierarchy)continue;if(!has){bounds=r.bounds;has=true;}else bounds.Encapsulate(r.bounds);}if(!has){foreach(var r in overlays)if(r)r.enabled=false;return;}var a=new Vector3(Mathf.Abs(axis.x),Mathf.Abs(axis.y),Mathf.Abs(axis.z));a=a.sqrMagnitude<.0001f?Vector3.up:a/(a.x+a.y+a.z);block.SetColor(Tint,tint);block.SetFloat(Strength,strength);block.SetFloat(Opacity,opacity);block.SetFloat(Mode,(int)mode);block.SetFloat(Progress,progress);block.SetVector(BMin,bounds.min);block.SetVector(BSize,bounds.size);block.SetVector(Axis,a);block.SetFloat(Clip,section?1:0);for(int i=0;i<overlays.Count;i++){var r=overlays[i];var s=originals[i];if(!r)continue;r.enabled=showing&&s&&s.enabled&&s.gameObject.activeInHierarchy;if(r.enabled){if(s is SkinnedMeshRenderer original&&r is SkinnedMeshRenderer copy&&original.sharedMesh&&original.sharedMesh==copy.sharedMesh){for(int j=0;j<original.sharedMesh.blendShapeCount;j++)copy.SetBlendShapeWeight(j,original.GetBlendShapeWeight(j));}r.SetPropertyBlock(block);}}}
        void OnDisable(){Hide();}void OnDestroy(){foreach(var r in overlays)if(r)Destroy(r.gameObject);overlays.Clear();originals.Clear();}
    }
}
