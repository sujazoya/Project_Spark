using System;
using System.Collections.Generic;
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
        const int Sides = 24, Sub = 16, Anchors = 11, Modules = Anchors - 1, Rings = Modules * Sub + 1;
        const int BandRings = 15, CoreVertexCount = Rings * Sides;
        // Each module has a pitch shoulder, a recessed optical ring, a pearl
        // sleeve and a smaller titanium slider. The continuous core closes the gaps.
        static readonly float[] BandPosition = { 0, .038f, .067f, .091f, .121f, .148f, .188f, .245f, .58f, .70f, .76f, .81f, .89f, .95f, 1 };
        static readonly float[] BandRadius = { .54f, .83f, .90f, .78f, .78f, .95f, 1.08f, 1.12f, 1.02f, .96f, .78f, .82f, .78f, .70f, .54f };
        static readonly int[] BandMaterial = { 0, 3, 3, 2, 3, 1, 1, 1, 1, 3, 3, 3, 3, 0 };
        sealed class Tube
        {
            public Mesh Mesh;
            public readonly Vector3[] Points = new Vector3[Anchors], Previous = new Vector3[Anchors];
            public readonly Vector3[] Path = new Vector3[Rings], Even = new Vector3[Rings], Normals = new Vector3[Rings], Binormals = new Vector3[Rings];
            public readonly float[] Distances = new float[Rings];
            public readonly Vector3[] Vertices = new Vector3[CoreVertexCount + Modules * BandRings * Sides + 2];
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
            if(tube==null){tube=new Tube();tube.Mesh=new Mesh{name="Spark V6 continuous core and telescopic armor",hideFlags=HideFlags.DontSave};tube.Mesh.MarkDynamic();}
            var tr=filter.transform;var p=tube.Points;p[0]=tr.InverseTransformPoint(shoulder.position);
            for(int i=0;i<9;i++)p[i+1]=tr.InverseTransformPoint(segments[i].position);
            p[10]=tr.InverseTransformPoint(wrist.position);
            bool dirty=!tube.Valid||tube.Radius!=bodyRadius||tube.Shoulder!=shoulderRatio||tube.Wrist!=wristRatio;
            float eps=Mathf.Max(bodyRadius*.0001f,1e-6f);for(int i=0;i<Anchors;i++)if((p[i]-tube.Previous[i]).sqrMagnitude>eps*eps)dirty=true;
            if(!dirty){if(filter.sharedMesh!=tube.Mesh)filter.sharedMesh=tube.Mesh;return;}
            if ((p[0] - p[Anchors - 1]).sqrMagnitude < eps * eps && (p[0] - p[Anchors / 2]).sqrMagnitude < eps * eps)
            { renderer.enabled = false; return; }
            for(int k=0;k<Anchors-1;k++)for(int j=0;j<Sub;j++){
                Vector3 a=p[Mathf.Max(0,k-1)],b=p[k],c=p[k+1],d=p[Mathf.Min(Anchors-1,k+2)];float t=(float)j/Sub;
                tube.Path[k*Sub+j]=.5f*(2*b+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t);
            }
            tube.Path[Rings - 1] = p[Anchors - 1];
            float length = SpaceByLength(tube);
            if (length < eps) { renderer.enabled = false; return; }
            FrameAndBuild(tube, length, eps);
            tube.Mesh.vertices=tube.Vertices;
            if(!tube.Valid)SetSubmeshes(tube.Mesh);
            tube.Mesh.RecalculateNormals();tube.Mesh.RecalculateBounds();filter.sharedMesh=tube.Mesh;
            Array.Copy(p,tube.Previous,Anchors);tube.Valid=true;tube.Radius=bodyRadius;tube.Shoulder=shoulderRatio;tube.Wrist=wristRatio;
        }

        static float SpaceByLength(Tube tube)
        {
            var d = tube.Distances;
            for (int i = 1; i < Rings; i++) d[i] = d[i - 1] + Vector3.Distance(tube.Path[i - 1], tube.Path[i]);
            float length = d[Rings - 1];
            int next = 1;
            for (int i = 0; i < Rings; i++)
            {
                float distance = length * i / (Rings - 1);
                while (next < Rings - 1 && d[next] < distance) next++;
                tube.Even[i] = Vector3.Lerp(tube.Path[next - 1], tube.Path[next], Mathf.InverseLerp(d[next - 1], d[next], distance));
            }
            return length;
        }

        void FrameAndBuild(Tube tube, float length, float epsilon)
        {
            Vector3 normal = Vector3.zero, lastTangent = Vector3.forward;
            for (int i = 0; i < Rings; i++)
            {
                Vector3 tangent = tube.Even[Mathf.Min(i + 1, Rings - 1)] - tube.Even[Mathf.Max(i - 1, 0)];
                tangent = tangent.sqrMagnitude > epsilon * epsilon ? tangent.normalized : lastTangent;
                lastTangent = tangent;
                normal = Vector3.ProjectOnPlane(normal, tangent);
                if (normal.sqrMagnitude < .000001f) normal = Vector3.Cross(tangent, Mathf.Abs(tangent.y) < .9f ? Vector3.up : Vector3.right);
                normal.Normalize();
                tube.Normals[i] = normal;
                tube.Binormals[i] = Vector3.Cross(tangent, normal).normalized;
                WriteRing(tube, i * Sides, i, .63f, true);
            }

            float stretch = Mathf.InverseLerp(bodyRadius * 3.1f, bodyRadius * 24f, length);
            for (int module = 0; module < Modules; module++)
            {
                // Pearl armor retracts over a longer exposed slider on extension.
                float pearlEnd = Mathf.Lerp(.70f, .40f, stretch);
                for (int ring = 0; ring < BandRings; ring++)
                {
                    float phase = BandPosition[ring];
                    float axial = phase <= .70f ? phase * pearlEnd / .70f : Mathf.Lerp(pearlEnd, 1f, (phase - .70f) / .30f);
                    if (module == 0) axial *= .96f;
                    if (module == Modules - 1) axial = Mathf.Lerp(.085f, 1f, axial);
                    float frame = (module + Mathf.Lerp(.035f, .965f, axial)) * Sub;
                    float bevel = BandRadius[ring] * (module == 0 ? 1.13f : 1f);
                    WriteRing(tube, CoreVertexCount + (module * BandRings + ring) * Sides, frame, bevel, false);
                }
            }
            tube.Vertices[^2] = tube.Even[0];
            tube.Vertices[^1] = tube.Even[Rings - 1];
        }

        void WriteRing(Tube tube, int vertex, float frame, float radius, bool core)
        {
            int before = Mathf.FloorToInt(frame), after = Mathf.Min(before + 1, Rings - 1);
            float blend = frame - before;
            Vector3 center = Vector3.Lerp(tube.Even[before], tube.Even[after], blend);
            Vector3 normal = Vector3.Lerp(tube.Normals[before], tube.Normals[after], blend).normalized;
            Vector3 binormal = Vector3.Lerp(tube.Binormals[before], tube.Binormals[after], blend).normalized;
            float t = frame / (Rings - 1);
            radius *= bodyRadius * Mathf.Lerp(shoulderRatio * 1.18f, wristRatio, t);
            for (int side = 0; side < Sides; side++)
            {
                float angle = side * (2f * Mathf.PI / Sides);
                float flute = core ? 1f + .075f * Mathf.Cos(angle * 6f + t * 10f) : 1f;
                tube.Vertices[vertex + side] = center + radius * flute * (Mathf.Cos(angle) * normal + Mathf.Sin(angle) * binormal);
            }
        }
        static void SetSubmeshes(Mesh mesh)
        {
            var groups = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
            for (int i = 0; i < Rings - 1; i++) Join(groups[0], i * Sides);
            for (int module = 0; module < Modules; module++)
            for (int ring = 0; ring < BandRings - 1; ring++)
                Join(groups[BandMaterial[ring]], CoreVertexCount + (module * BandRings + ring) * Sides);
            int cap = CoreVertexCount + Modules * BandRings * Sides;
            for (int i = 0; i < Sides; i++)
            {
                int next = (i + 1) % Sides, end = (Rings - 1) * Sides;
                groups[0].Add(cap); groups[0].Add(next); groups[0].Add(i);
                groups[0].Add(cap + 1); groups[0].Add(end + i); groups[0].Add(end + next);
            }
            mesh.subMeshCount = groups.Length;
            for (int i = 0; i < groups.Length; i++) mesh.SetTriangles(groups[i], i, false);
        }

        static void Join(List<int> indices, int ring)
        {
            for (int side = 0; side < Sides; side++)
            {
                int a = ring + side, b = ring + (side + 1) % Sides, c = b + Sides, d = a + Sides;
                indices.Add(a); indices.Add(b); indices.Add(c);
                indices.Add(a); indices.Add(c); indices.Add(d);
            }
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
