using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ProjectSpark.FlyingRoboReplacement;
using ProjectSpark.VisualV4;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectSpark.VisualV5.Editor
{
    // Replaces only MeshFilter data and presentation materials. No transform, joint,
    // collider, native controller, animation or contact-point modifications.
    public static partial class SparkHandRefinementV5Editor
    {
        const string Menu = "Project Spark/Robot Visual V5/";
        const string Root = "Assets/ProjectSpark/SparkVisualV5";
        const string OriginalMeshRoot = "Assets/ProjectSpark/FlyingRoboReplacement/Meshes/";
        [Serializable] sealed class Part { public string name, kind, side, materialSource; public string[] anchors; public float referenceLength, scale, frontSign; public float[] vertices,normals; public int[] triangles; }
        [Serializable] sealed class Data { public Part[] parts; public string[] hide; }
        sealed class Entry { public MeshFilter filter; public MeshRenderer renderer; public Material material; public Mesh mesh; public string assetPath; }
        sealed class Plan { public Transform rig; public List<Entry> entries=new List<Entry>(); public List<MeshRenderer> hide=new List<MeshRenderer>(); }
        struct Frame { public Vector3 origin,x,y,z; public float length, parity; }
        static Frame Basis(Vector3 o,Vector3 x,Vector3 y,float parity=1f)
        {
            float l=x.magnitude;
            if(l<1e-6f)throw new InvalidOperationException("Degenerate reference axis.");
            x/=l;y-=Vector3.Dot(y,x)*x;
            if(y.sqrMagnitude<1e-12f)throw new InvalidOperationException("Degenerate reference plane.");
            y.Normalize();return new Frame{origin=o,x=x,y=y,z=Vector3.Cross(x,y)*parity,length=l,parity=parity};
        }
        static MeshRenderer Get(Dictionary<string,MeshRenderer> rr,string n)
        { if(!rr.TryGetValue(n,out var r)||!r)throw new InvalidOperationException("Missing original renderer: "+n);return r; }
        static Mesh Original(string part)
        {
            var models = AssetDatabase.LoadAllAssetsAtPath(OriginalMeshRoot + part + ".obj").OfType<Mesh>().ToArray();
            if (models.Length != 1 || !Valid(models[0])) throw new InvalidOperationException("Missing or ambiguous original model mesh: " + part);
            return models[0];
        }

        static Vector3 Center(Dictionary<string,MeshRenderer> rr,string n)
        {
            var renderer = Get(rr, n);
            return renderer.transform.TransformPoint(Original(n).bounds.center);
        }
        static Frame Palm(Dictionary<string,MeshRenderer> rr,string[] names,int start,float sign,string side)
        {
            Vector3 w=Center(rr,names[start]),a=Center(rr,names[start+1]),b=Center(rr,names[start+4]);Vector3 mean=Vector3.zero;
            for(int i=1;i<=4;i++)mean+=Center(rr,names[start+i]);mean/=4f;
            var f=Basis(w,mean-w,b-a);
            if(sign!=0f){float liveSign=Vector3.Dot(Center(rr,side+"_Hand_Front_Armor")-w,f.z);if(Mathf.Abs(liveSign)<f.length*.01f)throw new InvalidOperationException("Ambiguous palm orientation: "+side);if(Mathf.Sign(liveSign)!=Mathf.Sign(sign)){f.z=-f.z;f.parity=-1f;}}
            return f;
        }
        static Frame GetFrame(Part p,Dictionary<string,MeshRenderer> rr,Transform rig)
        {
            if(p.kind=="palm")return Palm(rr,p.anchors,0,p.frontSign,p.side);
            if(p.kind=="finger"){
                var h=Palm(rr,p.anchors,2,0,p.side);var a=Center(rr,p.anchors[0]);return Basis(a,Center(rr,p.anchors[1])-a,h.z);
            }
            if(p.kind=="shoulder"){
                Vector3 o=Center(rr,p.anchors[0]);Vector3 radial=o-Center(rr,p.anchors[1]);radial-=Vector3.Dot(radial,rig.up)*rig.up;return Basis(o,radial,rig.up);
            }
            throw new InvalidOperationException("Unknown replacement: "+p.kind);
        }
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        static Vector3 Read(float[] v,int i)=>new Vector3(v[i],v[i+1],v[i+2]);
        static Mesh Create(Part p,MeshFilter target,Dictionary<string,MeshRenderer> rr,Transform rig)
        {
            if(p.kind=="joint"){
                var source=Original(p.name);
                var v=new Vector3[source.vertexCount];
                using(var data=MeshUtility.AcquireReadOnlyMeshData(source))
                using(var positions=new Unity.Collections.NativeArray<Vector3>(source.vertexCount,Unity.Collections.Allocator.Temp))
                {
                    data[0].GetVertices(positions);positions.CopyTo(v);
                }
                var c=source.bounds.center;for(int i=0;i<v.Length;i++)v[i]=c+(v[i]-c)*p.scale;
                // Clone retains indices, normals, UVs and other source mesh channels.
                var copy=UnityEngine.Object.Instantiate(source);copy.name="SparkV5_"+p.name;
                try{copy.vertices=v;copy.RecalculateBounds();return copy;}
                catch{UnityEngine.Object.DestroyImmediate(copy);throw;}
            }
            if(p.vertices==null||p.normals==null||p.triangles==null||p.vertices.Length<9||p.vertices.Length%3!=0||p.normals.Length!=p.vertices.Length||p.triangles.Length%3!=0||p.referenceLength<=0f)throw new InvalidOperationException("Malformed replacement: "+p.name);
            var f=GetFrame(p,rr,rig);float scale=f.length/p.referenceLength;
            if(!Finite(scale)||scale<=1e-5f||scale>10000f)throw new InvalidOperationException("Invalid model scale: "+p.name);
            // Reference axes are reconstructed from existing named mesh centers in the current pose.
            var tr=target.transform;var vtx=new Vector3[p.vertices.Length/3];var nr=new Vector3[vtx.Length];
            Matrix4x4 normalMatrix=tr.localToWorldMatrix.transpose;
            for(int j=0;j<vtx.Length;j++){
                var a=Read(p.vertices,j*3);var b=Read(p.normals,j*3);
                if(!Finite(a.x)||!Finite(a.y)||!Finite(a.z)||!Finite(b.x)||!Finite(b.y)||!Finite(b.z))throw new InvalidOperationException("Nonfinite geometry: "+p.name);
                vtx[j]=tr.InverseTransformPoint(f.origin+scale*(f.x*a.x+f.y*a.y+f.z*a.z));
                nr[j]=normalMatrix.MultiplyVector(f.x*b.x+f.y*b.y+f.z*b.z).normalized;
            }
            var indices=(int[])p.triangles.Clone();foreach(int i in indices)if(i<0||i>=vtx.Length)throw new InvalidOperationException("Invalid triangle index: "+p.name);
            // A mirrored import changes winding; handle frame reflection and transform parity.
            if(f.parity*tr.localToWorldMatrix.determinant<0f)for(int i=0;i<indices.Length;i+=3){int j=indices[i+1];indices[i+1]=indices[i+2];indices[i+2]=j;}
            var mesh=new Mesh{name="SparkV5_"+p.name,indexFormat=vtx.Length>65535?IndexFormat.UInt32:IndexFormat.UInt16};mesh.vertices=vtx;mesh.normals=nr;mesh.triangles=indices;mesh.RecalculateBounds();return mesh;
        }
        static bool Valid(Mesh mesh) => mesh && mesh.vertexCount >= 3 && mesh.subMeshCount > 0 && mesh.GetIndexCount(0) >= 3 &&
            Finite(mesh.bounds.size.sqrMagnitude) && mesh.bounds.size.sqrMagnitude > 0;

        static SparkRobotVisualRig SelectedRig()
        {
            var selected = Selection.activeGameObject;
            if (!selected || EditorUtility.IsPersistent(selected) || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Select Spark in the scene or open the prefab in Prefab Mode, in Edit Mode.");
            var parent = selected.GetComponentInParent<SparkRobotVisualRig>(true);
            var rigs = parent ? new[] { parent } : selected.GetComponentsInChildren<SparkRobotVisualRig>(true);
            if (rigs.Length != 1) throw new InvalidOperationException("Select exactly one compatible Spark robot.");
            return rigs[0];
        }

        static Plan Inspect(SparkRobotVisualRig rig, bool restore = false)
        {
            if (!rig.GetComponent<SparkAaaV4ArmSkin>()) throw new InvalidOperationException("The selected robot requires the V4 reference rebuild.");
            var rr=new Dictionary<string,MeshRenderer>();var duplicates=new HashSet<string>();foreach(var r in rig.GetComponentsInChildren<MeshRenderer>(true)){if(rr.ContainsKey(r.name))duplicates.Add(r.name);else rr.Add(r.name,r);}
            foreach(string n in duplicates)rr.Remove(n);
            var asset=AssetDatabase.LoadAssetAtPath<TextAsset>(Root+"/Geometry/HandRefinement.json");if(!asset)throw new InvalidOperationException("Missing HandRefinement.json");var d=JsonUtility.FromJson<Data>(asset.text);
            if(d==null||d.parts==null||d.parts.Length!=64||d.hide==null||d.hide.Length!=12)throw new InvalidOperationException("Unexpected geometry manifest.");
            var plan=new Plan{rig=rig.transform};
            try{
                foreach (var p in d.parts)
                {
                    var renderer = Get(rr, p.name);
                    if (!renderer.TryGetComponent<MeshFilter>(out var filter)) throw new InvalidOperationException("Missing MeshFilter: " + p.name);
                    if (renderer.sharedMaterials.Length != 1) throw new InvalidOperationException("Unexpected material slots: " + p.name);
                    string assetPath = Root + "/Generated/SparkV5_" + p.name + ".asset";
                    var material = Get(rr, p.materialSource).sharedMaterial;
                    if (restore && p.name.EndsWith("_Hand_Palm_Core", StringComparison.Ordinal))
                        material = AssetDatabase.LoadAssetAtPath<Material>("Assets/ProjectSpark/SparkVisualV4/Generated/V4_Graphite.mat");
                    if (!material) throw new InvalidOperationException("Missing original material: " + p.materialSource);
                    var mesh = restore ? Original(p.name) : AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
                    if (!Valid(mesh)) mesh = Create(p, filter, rr, rig.transform);
                    plan.entries.Add(new Entry { filter = filter, renderer = renderer, material = material, mesh = mesh, assetPath = assetPath });
                }
                foreach(var n in d.hide)plan.hide.Add(Get(rr,n));return plan;
            }catch{Dispose(plan);throw;}
        }
        static void Dispose(Plan p){foreach(var e in p.entries)if(e.mesh&&!AssetDatabase.Contains(e.mesh))UnityEngine.Object.DestroyImmediate(e.mesh);}
        [MenuItem(Menu + "1 - Audit selected robot")]
        static void Audit() => Run(false, false, false);

        [MenuItem(Menu + "2 - Apply compact shoulders and hands (Undo supported)")]
        static void Apply() => Run(true, false, false);

        [MenuItem(Menu + "3 - Repair missing mesh references")]
        static void Repair() => Run(true, true, false);

        [MenuItem(Menu + "4 - Validate both hands")]
        static void ValidateHands() => Run(false, false, false);

        [MenuItem(Menu + "5 - Restore V4 shoulders and hands (Undo supported)")]
        static void Restore() => Run(true, false, true);

        internal static string VerifyPrefab(string path)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var rig = root.GetComponentsInChildren<SparkRobotVisualRig>(true).Single();
                var current = Inspect(rig);
                try
                {
                    if (current.entries.Any(e => e.filter.sharedMesh != e.mesh) || current.hide.Any(r => r.enabled))
                        throw new InvalidOperationException("The bound production prefab has incomplete V5 visuals.");
                    var character = root.GetComponentInChildren<ProjectSpark.SparkV5.Pro.SparkProCharacter>(true);
                    if (!character || !character.ResolveOriginalAnchor("Wrist_L") || !character.ResolveOriginalAnchor("Wrist_R") ||
                        character.OriginalModelRoots.Count(item => item) != 4)
                        throw new InvalidOperationException("The inherited native wrist or four original LOD bindings are incomplete.");
                    var restore = Inspect(rig, true);
                    try
                    {
                        if (restore.entries.Any(e => !Valid(e.mesh))) throw new InvalidOperationException("The V4 source mesh set is incomplete.");
                        var shoulder = current.entries.Single(e => e.filter.name == "L_Shoulder_Hub_Outer");
                        var prior = shoulder.filter.sharedMesh;
                        shoulder.filter.sharedMesh = null;
                        try
                        {
                            var repair = Inspect(rig);
                            try { if (repair.entries.Single(e => e.filter == shoulder.filter).mesh != prior) throw new InvalidOperationException("The planned repair did not resolve the original generated asset."); }
                            finally { Dispose(repair); }
                        }
                        finally { shoulder.filter.sharedMesh = prior; }
                        return $"PASS {current.entries.Count} stable V5 mesh references. {current.hide.Count} redundant renderers hidden. Original V4 meshes resolve. A cleared shoulder reference resolves to its canonical asset. Four original LOD roots and distinct wrist references resolve. Both visual hands structurally complete={rig.HasCompleteModel}.";
                    }
                    finally { Dispose(restore); }
                }
                finally { Dispose(current); }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void Run(bool apply, bool missingOnly, bool restore)
        {
            Plan plan = null;
            int undoGroup = -1;
            var created = new List<string>();
            try
            {
                if (apply) ProjectSpark.FinalCharacter.Editor.SparkFinalReleaseGate.RequireLegacyVisualBuilder();
                var rig = SelectedRig();
                if (!rig.HasCompleteModel) throw new InvalidOperationException("The original hands, articulation, contact, and presentation bindings must be complete.");
                plan = Inspect(rig, restore);
                var changes = plan.entries.Where(e => missingOnly ? !Valid(e.filter.sharedMesh) :
                    e.filter.sharedMesh != e.mesh || e.renderer.sharedMaterial != e.material).ToArray();
                int visible = plan.hide.Count(r => r.enabled);
                if (!apply)
                {
                    Debug.Log($"[Spark V5] {plan.entries.Count - changes.Length}/{plan.entries.Count} canonical V5 mesh and material bindings. {visible} old pieces remain visible. Two original hand rigs verified structurally.", rig);
                    return;
                }
                var visibility = missingOnly ? Array.Empty<MeshRenderer>() : plan.hide.Where(r => r.enabled == !restore).ToArray();
                if (changes.Length == 0 && visibility.Length == 0) { Debug.Log("[Spark V5] The selected visuals already match. No changes were needed.", rig); return; }

                string source = PrefabStageUtility.GetPrefabStage(rig.gameObject)?.assetPath ?? rig.gameObject.scene.path;
                if (!string.IsNullOrEmpty(source) && File.Exists(source))
                {
                    string backup = Path.Combine("SparkUpgradeBackups", "RobotVisualV5_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
                    Directory.CreateDirectory(backup);
                    File.Copy(source, Path.Combine(backup, Path.GetFileName(source)));
                }

                Undo.IncrementCurrentGroup();
                undoGroup = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName(restore ? "Restore Spark V4 visuals" : "Repair Spark V5 visuals");
                foreach (var e in changes)
                {
                    if (!AssetDatabase.Contains(e.mesh))
                    {
                        if (!AssetDatabase.IsValidFolder(Root + "/Generated")) AssetDatabase.CreateFolder(Root, "Generated");
                        if (AssetDatabase.LoadMainAssetAtPath(e.assetPath)) throw new InvalidOperationException("Invalid generated mesh asset. Restore it from backup before rebuilding: " + e.assetPath);
                        AssetDatabase.CreateAsset(e.mesh, e.assetPath);
                        created.Add(e.assetPath);
                    }
                    Undo.RecordObjects(new UnityEngine.Object[] { e.filter, e.renderer }, "Bind Spark hand visual");
                    e.filter.sharedMesh = e.mesh;
                    if (!missingOnly) e.renderer.sharedMaterial = e.material;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(e.filter);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(e.renderer);
                }
                foreach (var renderer in visibility)
                {
                    Undo.RecordObject(renderer, "Set Spark decorative visibility");
                    renderer.enabled = restore;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
                EditorSceneManager.MarkSceneDirty(rig.gameObject.scene);
                AssetDatabase.SaveAssets();
                Undo.CollapseUndoOperations(undoGroup);
                Debug.Log($"[Spark V5] Updated {changes.Length} mesh bindings and {visibility.Length} decorative renderers. Undo restores the previous visual state.", rig);
            }
            catch (Exception error)
            {
                if (undoGroup >= 0) Undo.RevertAllDownToGroup(undoGroup);
                foreach (string path in created) AssetDatabase.DeleteAsset(path);
                Debug.LogError("[Spark V5] " + error.Message);
            }
            finally { if (plan != null) Dispose(plan); }
        }
    }
}
