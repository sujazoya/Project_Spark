using UnityEngine;
using System.Collections.Generic;

namespace ProjectSpark.DesignB
{
    /// <summary>Visual-only follower. Native controllers remain the sole owners of motion and collision.</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(12000)]
    public sealed partial class SparkDesignBBellows : MonoBehaviour
    {
        [Header("Original native transforms (no proxies)")]
        public Transform shoulder, elbow, wrist;
        public Vector3 shoulderOffset, wristOffset;
        [Header("Explicit material and calibrated world-unit dimensions")]
        public Material rubberMaterial;
        [Min(.001f)] public float innerRadius=.025f;
        [Min(.001f)] public float maximumFoldDepth=.020f;
        [Range(8,96)] public int folds=24;
        [Range(8,32)] public int radialSegments=16;
        [Range(.05f,.45f)] public float elbowRounding=.35f;
        [Min(.0001f)] public float materialLengthPerFold=.045f;
        [Min(.0001f)] public float minimumPitch=.004f;
        [Range(1.1f,3f)] public float bendClearance=1.5f;
        [Header("V2 quality and diagnostics")]
        public bool useCircularElbow; // Existing V1 calibration remains on the quadratic option.
        public bool useDistanceQuality;
        public Camera qualityCamera;
        [Range(8,32)] public int distantRadialSegments=12;
        [Min(.01f)] public float distantEnter=8f, distantExit=6f;
        public bool measureMeridianDeviation=true;
        [Range(0f,2f)] public float maximumMeridianDeviation; // 0 = report only; bending changes surface lengths.
        [SerializeField] private float measuredMeridianDeviation;
        [SerializeField] private int activeRadialSegments;
        public float MeasuredMeridianDeviation=>measuredMeridianDeviation;
        public int ActiveRadialSegments=>activeRadialSegments;
        public float MinimumCenterlineLength=>folds*SparkDesignBGeometry.MinimumFeasiblePitch(materialLengthPerFold,maximumFoldDepth,minimumPitch);
        [Header("Opt-in replacement: only verified arm-only renderers; never hands or combined body meshes")]
        public bool replaceLegacyVisuals;
        public Renderer[] legacyArmOnlyRenderers = new Renderer[0];
        [Header("Read-only in Play Mode")]
        [SerializeField] private string status="Not evaluated";
        [SerializeField] private float currentLength, currentDepth;
        public string Status=>status;
        public float CurrentLength=>currentLength;
        public float CurrentDepth=>currentDepth;
        public float MaximumCenterlineLength=>usesSolvedChain ? MaximumDeployedFolds*materialLengthPerFold*DeploymentPitchRatio : folds*materialLengthPerFold;
        public bool IsValid {get;private set;}
        public Mesh GeneratedMesh=>mesh;
        private readonly Vector3[] path=new Vector3[SparkDesignBGeometry.PathPoints];
        private readonly float[] cumulative=new float[SparkDesignBGeometry.PathPoints];
        private Mesh mesh;
        private MeshFilter filter;
        private MeshRenderer visual;
        private GameObject generated;
        private Vector3[] vertices,normals;
        private Vector2[] uv;
        private Vector4[] tangents;
        private bool distant;
        private static readonly Dictionary<Renderer,SparkDesignBBellows> owners=new Dictionary<Renderer,SparkDesignBBellows>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOwners()=>owners.Clear();
        private int[] indices;
        private int rings,stride,allocatedFolds,allocatedRadial;
        private Renderer[] hidden;
        private bool[] originalEnabled;
        private bool dirty=true, hiddenActive, rendererConflict;
        private int oldSettings;
        private Vector3 oldA,oldB,oldC,oldUp,oldRight;
        private Matrix4x4 oldMatrix;

        public bool ValidateBinding(out string reason)
        {
            reason="OK";
            if(!shoulder || !elbow || !wrist || shoulder==elbow || elbow==wrist || shoulder==wrist || !elbow.IsChildOf(shoulder) || !wrist.IsChildOf(elbow)) {reason="Missing or non-nested original shoulder/elbow/wrist chain";return false;}
            if(!usesSolvedChain && (!shoulder.gameObject.activeInHierarchy || !elbow.gameObject.activeInHierarchy || !wrist.gameObject.activeInHierarchy)) {reason="Original chain inactive (check LOD)";return false;}
            if(!rubberMaterial) {reason="Assign rubber material";return false;}
            if(!SparkDesignBGeometry.Finite(innerRadius) || !SparkDesignBGeometry.Finite(maximumFoldDepth) || !SparkDesignBGeometry.Finite(materialLengthPerFold) || !SparkDesignBGeometry.Finite(minimumPitch) || !SparkDesignBGeometry.Finite(bendClearance) || innerRadius<=0 || maximumFoldDepth<=0 || minimumPitch<=0 || materialLengthPerFold<minimumPitch || bendClearance<1.1f || folds<8 || folds>96 || radialSegments<8 || radialSegments>32) {reason="Invalid geometry settings";return false;}
            if(!SparkDesignBGeometry.Finite(elbowRounding) || elbowRounding<.05f || elbowRounding>.45f || !SparkDesignBGeometry.Finite(maximumMeridianDeviation) || maximumMeridianDeviation<0f || maximumMeridianDeviation>2f) {reason="Invalid V2 geometry limits";return false;}
            if(useDistanceQuality && (!qualityCamera || !SparkDesignBGeometry.Finite(distantEnter) || !SparkDesignBGeometry.Finite(distantExit) || distantExit<=0f || distantEnter<=distantExit || distantRadialSegments<8 || distantRadialSegments>32)) {reason="Assign explicit quality camera and valid hysteresis distances";return false;}
            if(replaceLegacyVisuals && !usesSolvedChain)
            {
                if(legacyArmOnlyRenderers==null || legacyArmOnlyRenderers.Length==0) {reason="Replacement requires explicit verified arm-only renderers";return false;}
                for(int i=0;i<legacyArmOnlyRenderers.Length;i++)
                {
                    Renderer r=legacyArmOnlyRenderers[i];
                    if(!r || !(r is MeshRenderer) || !(r.transform==shoulder || r.transform.IsChildOf(shoulder)) || r.transform==shoulder || r.transform==elbow || r.transform==wrist || r.transform.IsChildOf(wrist) || r.transform.IsChildOf(transform)) {reason="Unsafe renderer selection: hand, foreign renderer or generated visual";return false;}
                    for(int j=0;j<i;j++) if(legacyArmOnlyRenderers[j]==r) {reason="Duplicate renderer selection";return false;}
                }
            }
            return true;
        }

        // Call from Editor at an approved rest pose. No native reach setting is changed.
        public bool CalibrateAtCurrentPose(out string reason)
        {
            reason="Calibration requires a valid original chain";
            if(!shoulder || !elbow || !wrist || !elbow.IsChildOf(shoulder) || !wrist.IsChildOf(elbow)) return false;
            if(!SparkDesignBGeometry.Finite(innerRadius) || !SparkDesignBGeometry.Finite(maximumFoldDepth) || innerRadius<=0 || maximumFoldDepth<=0) {reason="Invalid radius/depth";return false;}
            if(!TryCenterline(shoulder.TransformPoint(shoulderOffset),elbow.position,wrist.TransformPoint(wristOffset),out float length,out float radius)) {reason="Invalid rest path";return false;}
            int count=Mathf.Clamp(Mathf.RoundToInt(length/Mathf.Max(.001f,innerRadius*.65f)),8,96);
            float pitch=length/count;
            float depth=maximumFoldDepth*.65f;
            if(radius<(innerRadius+depth)*bendClearance) {reason="Rest bend too tight for selected radius; reduce radius or recalibrate offsets";return false;}
            folds=count; minimumPitch=Mathf.Max(.0001f,pitch*.40f);
            materialLengthPerFold=SparkDesignBGeometry.FoldLength(pitch,depth);
            dirty=true;
            reason="Calibrated. Maximum visual centerline "+MaximumCenterlineLength.ToString("F3")+" world units. Native limits unchanged.";
            return true;
        }

        private bool TryCenterline(Vector3 a,Vector3 b,Vector3 c,out float length,out float radius)
        {
            return useCircularElbow ? SparkDesignBGeometry.TryCircularPath(a,b,c,elbowRounding,path,cumulative,out length,out radius) : SparkDesignBGeometry.TryPath(a,b,c,elbowRounding,path,cumulative,out length,out radius);
        }
        public bool CapturePose(out SparkDesignBPoseSample sample,out string reason)
        {
            sample=default;
            if(!ValidateBinding(out reason))return false;
            if (usesSolvedChain)
            {
                reason = "Native sleeve pose is unavailable";
                if (!IsValid) return false;
                sample = new SparkDesignBPoseSample(currentLength,
                    float.IsPositiveInfinity(MinimumBendRadius) ? float.MaxValue : MinimumBendRadius);
                reason = "Captured the rendered native centerline and bend radius";
                return true;
            }
            if(!TryCenterline(shoulder.TransformPoint(shoulderOffset),elbow.position,wrist.TransformPoint(wristOffset),out float length,out float radius)) {reason="Invalid native centerline";return false;}
            sample=new SparkDesignBPoseSample(length,float.IsPositiveInfinity(radius)?float.MaxValue:radius);
            reason="Measured centerline and sampled bend radius; native reach unchanged";return true;
        }
        public bool CalibrateEnvelope(SparkDesignBPoseSample[] poses,out string reason)
        {
            if(!SparkDesignBGeometry.TryEnvelope(poses,folds,innerRadius,maximumFoldDepth,bendClearance,out float material,out float pitch,out reason))return false;
            materialLengthPerFold=material;minimumPitch=pitch;dirty=true;return true;
        }
        private int ChooseRadial(Vector3 center)
        {
            if(!useDistanceQuality || !qualityCamera){distant=false;return radialSegments;}
            float d=(qualityCamera.transform.position-center).sqrMagnitude;
            if(distant){if(d<=distantExit*distantExit)distant=false;}else if(d>=distantEnter*distantEnter)distant=true;
            return distant?Mathf.Min(radialSegments,distantRadialSegments):radialSegments;
        }
        private void OnValidate(){dirty=true;}
        private void OnEnable(){dirty=true;rendererConflict=false;}
        private void LateUpdate(){if (!usesSolvedChain) RefreshVisual();}
        private void OnDisable(){RestoreLegacy();if(visual) visual.enabled=false;IsValid=false;dirty=true;}
        private void OnDestroy(){RestoreLegacy();if(generated) Destroy(generated);if(mesh) Destroy(mesh);}
        private void Fail(string reason){status=reason;IsValid=false;RestoreLegacy();if(visual)visual.enabled=false;dirty=true;}

        public bool RefreshVisual()
        {
            if(!Application.isPlaying || !isActiveAndEnabled) return false;
            if(!ValidateBinding(out string reason)){Fail(reason);return false;}
            if(!replaceLegacyVisuals) rendererConflict=false;
            if(rendererConflict){Fail("Legacy renderer ownership conflict; disable replacement or re-enable follower after fixing ownership");return false;}
            int settings=SettingsHash();
            Vector3 a=shoulder.TransformPoint(shoulderOffset),b=elbow.position,c=wrist.TransformPoint(wristOffset),up=shoulder.up;
            activeRadialSegments=ChooseRadial((a+c)*.5f);
            Matrix4x4 matrix=transform.localToWorldMatrix;
            if(!SparkDesignBGeometry.Finite(matrix.determinant) || matrix.determinant<=1e-10f){Fail("Visual parent has invalid or mirrored scale");return false;}
            if(!dirty && IsValid && generated && visual && mesh && settings==oldSettings && a.Equals(oldA) && b.Equals(oldB) && c.Equals(oldC) && up.Equals(oldUp) && shoulder.right.Equals(oldRight) && matrix.Equals(oldMatrix) && allocatedFolds==folds && allocatedRadial==activeRadialSegments)
            {if(visual.sharedMaterial!=rubberMaterial)visual.sharedMaterial=rubberMaterial; if(!SyncLegacy()){rendererConflict=true;Fail("Legacy renderer state changed externally; replacement suspended");return false;} return true;}
            if(!TryCenterline(a,b,c,out float length,out float minRadius)){Fail("Invalid or near-reversing native pose");return false;}
            currentLength=length;
            float pitch=length/folds;
            if(pitch+1e-7f<minimumPitch || !SparkDesignBGeometry.TryDepth(pitch,materialLengthPerFold,maximumFoldDepth,out float depth)) {Fail("Native pose outside calibrated bellows travel; legacy restored (no stretch)");return false;}
            currentDepth=depth;
            if(minRadius<(innerRadius+depth)*bendClearance){Fail("Bend radius below visual clearance; legacy restored");return false;}
            EnsureMesh();
            if(!SparkDesignBSurface.TryBuild(path,cumulative,length,innerRadius,depth,folds,activeRadialSegments,up,shoulder.right,transform.worldToLocalMatrix,vertices,normals,tangents,materialLengthPerFold,out measuredMeridianDeviation,out reason,measureMeridianDeviation||maximumMeridianDeviation>0f)){Fail(reason);return false;}
            if(maximumMeridianDeviation>0f && measuredMeridianDeviation>maximumMeridianDeviation){Fail("Measured surface meridian deviation exceeds configured limit; legacy restored");return false;}
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetTangents(tangents);mesh.RecalculateBounds();
            visual.sharedMaterial=rubberMaterial;
            if(!SyncLegacy()){rendererConflict=true;Fail("Legacy renderer state changed externally; replacement suspended");return false;}
            visual.enabled=true;IsValid=true;status="Valid visual pose (native motion unchanged)";
            oldA=a;oldB=b;oldC=c;oldUp=up;oldRight=shoulder.right;oldMatrix=matrix;oldSettings=settings;dirty=false;return true;
        }

        private int SettingsHash()
        {
            unchecked {int h=17; h=h*31+innerRadius.GetHashCode();h=h*31+maximumFoldDepth.GetHashCode();h=h*31+materialLengthPerFold.GetHashCode();h=h*31+minimumPitch.GetHashCode();h=h*31+elbowRounding.GetHashCode();h=h*31+bendClearance.GetHashCode();h=h*31+folds;h=h*31+radialSegments;h=h*31+maximumMeridianDeviation.GetHashCode();h=h*31+useCircularElbow.GetHashCode();h=h*31+measureMeridianDeviation.GetHashCode();return h;}
        }

        private void EnsureMesh()
        {
            if(!generated)
            {
                if(mesh)Destroy(mesh);allocatedFolds=0;allocatedRadial=0;
                generated=new GameObject("DesignB_Bellows_RuntimeVisual");generated.transform.SetParent(transform,false);generated.layer=gameObject.layer;
                filter=generated.AddComponent<MeshFilter>();visual=generated.AddComponent<MeshRenderer>();visual.enabled=false;
                mesh=new Mesh{name="Spark Design B runtime bellows"};mesh.MarkDynamic();filter.sharedMesh=mesh;
            }
            if(allocatedFolds==folds && allocatedRadial==activeRadialSegments && vertices!=null)return;
            allocatedFolds=folds;allocatedRadial=activeRadialSegments;
            rings=folds*SparkDesignBGeometry.SamplesPerFold+1;stride=activeRadialSegments+1;
            vertices=new Vector3[rings*stride];normals=new Vector3[vertices.Length];tangents=new Vector4[vertices.Length];uv=new Vector2[vertices.Length];indices=new int[(rings-1)*activeRadialSegments*6];
            SparkDesignBSurface.FillTopology(folds,activeRadialSegments,uv,indices);
            mesh.Clear();mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetIndices(indices,MeshTopology.Triangles,0,false);
        }

        private bool SyncLegacy()
        {
            if(!replaceLegacyVisuals){RestoreLegacy();return true;}
            if(hiddenActive)
            {
                if(hidden.Length!=legacyArmOnlyRenderers.Length)return false;
                for(int i=0;i<hidden.Length;i++)if(hidden[i]!=legacyArmOnlyRenderers[i] || !hidden[i] || hidden[i].enabled || !owners.TryGetValue(hidden[i],out var activeOwner) || activeOwner!=this)return false;
                return true;
            }
            for(int i=0;i<legacyArmOnlyRenderers.Length;i++)
                if(owners.TryGetValue(legacyArmOnlyRenderers[i],out var owner) && owner && owner!=this)return false;
            hidden=(Renderer[])legacyArmOnlyRenderers.Clone();originalEnabled=new bool[hidden.Length];
            for(int i=0;i<hidden.Length;i++){owners[hidden[i]]=this;originalEnabled[i]=hidden[i].enabled;hidden[i].enabled=false;}
            hiddenActive=true;return true;
        }
        private void RestoreLegacy()
        {
            if(!hiddenActive)return;
            for(int i=0;i<hidden.Length;i++)
                if(!ReferenceEquals(hidden[i],null) && (!owners.TryGetValue(hidden[i],out var owner) || owner==this))
                {owners.Remove(hidden[i]);if(hidden[i] && !hidden[i].enabled)hidden[i].enabled=originalEnabled[i];}
            hiddenActive=false;hidden=null;originalEnabled=null;
        }
    }
}
