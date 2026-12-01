using UnityEngine;

namespace ProjectSpark.VisualV4
{
    // Presentation only: reads existing visual anchors; never moves them or native colliders.
    [ExecuteAlways, DisallowMultipleComponent, DefaultExecutionOrder(950)]
    public sealed class SparkAaaV4ArmSkin : MonoBehaviour
    {
        [SerializeField] private Transform leftShoulder, rightShoulder, leftWrist, rightWrist;
        [SerializeField] private Transform[] leftSegments, rightSegments;
        [SerializeField] private MeshFilter leftFilter, rightFilter;
        [SerializeField] private Renderer display;
        [SerializeField] private Renderer[] shellRenderers;
        [SerializeField, Min(.0001f)] private float bodyRadius = .19f;
        [SerializeField, Range(.04f,.16f)] private float shoulderRatio=.116f;
        [SerializeField, Range(.03f,.12f)] private float wristRatio=.079f;
        const int Sides=24, Sub=16, Anchors=11, Rings=(Anchors-1)*Sub+1;
        sealed class Tube
        {
            public Mesh Mesh;
            public readonly Vector3[] Points=new Vector3[Anchors], Previous=new Vector3[Anchors], Path=new Vector3[Rings];
            public readonly Vector3[] Vertices=new Vector3[Rings*Sides+2];
            public bool Valid;
            public float Radius, Shoulder, Wrist;
        }
        Tube left, right;
        public void Configure(Transform ls, Transform rs, Transform[] la, Transform[] ra, Transform lw, Transform rw,
            MeshFilter lf, MeshFilter rf, Renderer visor, float radius, Renderer[] shell)
        {
            Release(); leftShoulder=ls;rightShoulder=rs;leftSegments=la;rightSegments=ra;leftWrist=lw;rightWrist=rw;
            leftFilter=lf;rightFilter=rf;display=visor;bodyRadius=radius;shellRenderers=shell;
        }
        void LateUpdate()
        {
            SetShellVisibility(display&&display.enabled&&display.gameObject.activeInHierarchy);
            if (leftFilter) UpdateTube(ref left,leftShoulder,leftSegments,leftWrist,leftFilter);
            if (rightFilter) UpdateTube(ref right,rightShoulder,rightSegments,rightWrist,rightFilter);
        }
        void UpdateTube(ref Tube tube,Transform shoulder,Transform[] segments,Transform wrist,MeshFilter filter)
        {
            var renderer=filter.GetComponent<MeshRenderer>();
            if(!renderer)return;
            bool ready=shoulder&&wrist&&segments!=null&&segments.Length==9&&bodyRadius>0f;
            if(ready)for(int i=0;i<9;i++)if(!segments[i]){ready=false;break;}
            renderer.enabled=ready&&display&&display.enabled&&display.gameObject.activeInHierarchy;
            if(!renderer.enabled)return;
            if(tube==null){tube=new Tube();tube.Mesh=new Mesh{name="Spark V4 continuous armored arm",hideFlags=HideFlags.DontSave};tube.Mesh.MarkDynamic();}
            var tr=filter.transform;var p=tube.Points;p[0]=tr.InverseTransformPoint(shoulder.position);
            for(int i=0;i<9;i++)p[i+1]=tr.InverseTransformPoint(segments[i].position);
            p[10]=tr.InverseTransformPoint(wrist.position);
            bool dirty=!tube.Valid||tube.Radius!=bodyRadius||tube.Shoulder!=shoulderRatio||tube.Wrist!=wristRatio;
            float eps=Mathf.Max(bodyRadius*.0001f,1e-6f);for(int i=0;i<Anchors;i++)if((p[i]-tube.Previous[i]).sqrMagnitude>eps*eps)dirty=true;
            if(!dirty){if(filter.sharedMesh!=tube.Mesh)filter.sharedMesh=tube.Mesh;return;}
            float length=0;for(int i=1;i<Anchors;i++)length+=Vector3.Distance(p[i-1],p[i]);
            if(length<eps){renderer.enabled=false;return;}
            for(int k=0;k<Anchors-1;k++)for(int j=0;j<Sub;j++){
                Vector3 a=p[Mathf.Max(0,k-1)],b=p[k],c=p[k+1],d=p[Mathf.Min(Anchors-1,k+2)];float t=(float)j/Sub;
                tube.Path[k*Sub+j]=.5f*(2*b+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t);
            }
            tube.Path[Rings-1]=p[Anchors-1];Vector3 normal=Vector3.zero,previousTangent=Vector3.forward;
            for(int i=0;i<Rings;i++){
                Vector3 tangent=tube.Path[Mathf.Min(i+1,Rings-1)]-tube.Path[Mathf.Max(i-1,0)];
                tangent=tangent.sqrMagnitude>eps*eps?tangent.normalized:previousTangent;previousTangent=tangent;
                normal-=Vector3.Dot(normal,tangent)*tangent;
                if(normal.sqrMagnitude<.000001f)normal=Vector3.Cross(tangent,Mathf.Abs(tangent.y)<.9f?Vector3.up:Vector3.right);
                normal.Normalize();Vector3 binormal=Vector3.Cross(tangent,normal).normalized;
                int phase=i%Sub;
                // One continuous surface: dark hinge, illuminated collar and rounded armor.
                float profile=phase<=1?.86f:phase==2?.77f:phase==3?.87f:phase==4?.96f:phase>=14?(phase==14?.96f:.86f):1f;
                float radius=bodyRadius*Mathf.Lerp(shoulderRatio,wristRatio,(float)i/(Rings-1))*profile;
                for(int j=0;j<Sides;j++){float a=j*2*Mathf.PI/Sides;tube.Vertices[i*Sides+j]=tube.Path[i]+radius*(Mathf.Cos(a)*normal+Mathf.Sin(a)*binormal);}
            }
            tube.Vertices[Rings*Sides]=tube.Path[0];tube.Vertices[Rings*Sides+1]=tube.Path[Rings-1];
            tube.Mesh.vertices=tube.Vertices;
            if(!tube.Valid)SetSubmeshes(tube.Mesh);
            tube.Mesh.RecalculateNormals();tube.Mesh.RecalculateBounds();filter.sharedMesh=tube.Mesh;
            System.Array.Copy(p,tube.Previous,Anchors);tube.Valid=true;tube.Radius=bodyRadius;tube.Shoulder=shoulderRatio;tube.Wrist=wristRatio;
        }
        static void SetSubmeshes(Mesh mesh)
        {
            var groups=new System.Collections.Generic.List<int>[4];
            for(int j=0;j<4;j++)groups[j]=new System.Collections.Generic.List<int>();
            for(int i=0;i<Rings-1;i++){
                int phase=i%Sub, segment=i/Sub;
                int material=phase==0?2:phase<=2||phase==15?0:segment%3==2?3:1;
                var t=groups[material];
                for(int j=0;j<Sides;j++){
                    int a=i*Sides+j,b=i*Sides+(j+1)%Sides,c=b+Sides,d=a+Sides;
                    t.Add(a);t.Add(b);t.Add(c);t.Add(a);t.Add(c);t.Add(d);
                }
            }
            for(int j=0;j<Sides;j++){
                int a=j,b=(j+1)%Sides;groups[0].Add(Rings*Sides);groups[0].Add(b);groups[0].Add(a);
                a+=(Rings-1)*Sides;b+=(Rings-1)*Sides;groups[0].Add(Rings*Sides+1);groups[0].Add(a);groups[0].Add(b);
            }
            mesh.subMeshCount=4;for(int i=0;i<4;i++)mesh.SetTriangles(groups[i],i,false);
        }
        void ReleaseTube(ref Tube tube,MeshFilter filter)
        {
            if(tube==null)return;if(filter&&filter.sharedMesh==tube.Mesh)filter.sharedMesh=null;
            if(tube.Mesh){if(Application.isPlaying)Destroy(tube.Mesh);else DestroyImmediate(tube.Mesh);}tube=null;
        }
        void Release(){ReleaseTube(ref left,leftFilter);ReleaseTube(ref right,rightFilter);}
        void SetShellVisibility(bool visible){if(shellRenderers==null)return;foreach(var r in shellRenderers)if(r&&r.enabled!=visible)r.enabled=visible;}
        void OnDisable(){SetShellVisibility(false);Release();if(leftFilter&&leftFilter.TryGetComponent<MeshRenderer>(out var l))l.enabled=false;if(rightFilter&&rightFilter.TryGetComponent<MeshRenderer>(out var r))r.enabled=false;} void OnDestroy(){Release();}
    }
}
