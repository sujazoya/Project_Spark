using UnityEngine;
namespace ProjectSpark.UniversalVFX
{
    /// <summary>Owns only an independent overlay. Path must be supplied in native A-to-B order.</summary>
    [DisallowMultipleComponent]
    public sealed class SparkVFXWire : MonoBehaviour
    {
        public LineRenderer overlay;
        public LineRenderer nativePath;
        public bool trackMovingPath=true;
        public Material material;
        [Min(.0001f)] public float referenceAmps=.1f;
        [Min(.000001f)] public float deadband=.00001f;
        public Color positive=new Color(.05f,.8f,1), negative=new Color(.35f,.3f,1);
        [Min(.001f)] public float width=.025f;
        MaterialPropertyBlock block; Vector3[] buffer=new Vector3[0];
        static readonly int Tint=Shader.PropertyToID("_Tint"),Strength=Shader.PropertyToID("_Strength"),Direction=Shader.PropertyToID("_Direction"),Speed=Shader.PropertyToID("_Speed"),Fault=Shader.PropertyToID("_Fault");
        void Awake(){Prepare();Clear();}
        bool Prepare(){if(!overlay || overlay==nativePath || !material)return false;if(block==null)block=new MaterialPropertyBlock();overlay.sharedMaterial=material;overlay.useWorldSpace=true;overlay.textureMode=LineTextureMode.Stretch;overlay.widthMultiplier=width;return true;}
        public void RefreshPath(){if(!nativePath || !Prepare())return;int n=nativePath.positionCount;if(n<2){overlay.positionCount=0;return;}if(buffer.Length!=n)buffer=new Vector3[n];nativePath.GetPositions(buffer);if(!nativePath.useWorldSpace)for(int i=0;i<n;i++)buffer[i]=nativePath.transform.TransformPoint(buffer[i]);SetPath(buffer);}
        public void SetPath(Vector3[] worldPositions){if(!Prepare() || worldPositions==null)return;overlay.positionCount=worldPositions.Length;overlay.SetPositions(worldPositions);}
        public void Publish(float signedAmps,bool verified,bool fault=false){if(!Prepare())return;if(!verified || float.IsNaN(signedAmps)||float.IsInfinity(signedAmps)){Clear();return;}overlay.enabled=isActiveAndEnabled && (fault || Mathf.Abs(signedAmps)>deadband);block.SetColor(Tint,signedAmps<0?negative:positive);block.SetFloat(Strength,Mathf.Clamp01(Mathf.Abs(signedAmps)/Mathf.Max(.0001f,referenceAmps)));if(fault)block.SetFloat(Strength,1);block.SetFloat(Direction,signedAmps<0?-1:1);block.SetFloat(Speed,1.2f);block.SetFloat(Fault,fault?1:0);overlay.SetPropertyBlock(block);}
        public void Clear(){if(overlay && overlay!=nativePath)overlay.enabled=false;}
        void LateUpdate(){if(trackMovingPath&&overlay&&overlay!=nativePath&&overlay.enabled&&nativePath)RefreshPath();}
        void OnDisable()=>Clear();
    }
}
