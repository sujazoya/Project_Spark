using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectSpark.VisualV5.Editor
{
    // Replaces only MeshFilter data and presentation materials. No transform, joint,
    // collider, native controller, animation or contact-point modifications.
    public static class SparkHandRefinementV5Editor
    {
        const string Menu = "Project Spark/Robot Visual V5/";
        const string Root = "Assets/ProjectSpark/SparkVisualV5";
        [Serializable] sealed class Part { public string name, kind, side, materialSource; public string[] anchors; public float referenceLength, scale, frontSign; public float[] vertices,normals; public int[] triangles; }
        [Serializable] sealed class Data { public Part[] parts; public string[] hide; }
        sealed class Entry { public MeshFilter filter; public MeshRenderer renderer; public Material material; public Mesh mesh; }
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
        static MeshFilter Filter(MeshRenderer r)
        {
            var f=r.GetComponent<MeshFilter>();
            if(!f)throw new InvalidOperationException("Missing MeshFilter: "+r.name);
            if(!f.sharedMesh)throw new InvalidOperationException("Missing sharedMesh: "+r.name);
            // V5.1: Edit Mode can access mesh data even when runtime Read/Write is disabled.
            // Inspect() rejects Play Mode. Replacement geometry is stored in the package.
            return f;
        }
        static Vector3 Center(Dictionary<string,MeshRenderer> rr,string n)
        { var r=Get(rr,n);var f=Filter(r);return f.transform.TransformPoint(f.sharedMesh.bounds.center); }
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
                var source=target.sharedMesh;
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
        static Plan Inspect()
        {
            var selected=Selection.activeGameObject;if(!selected||EditorUtility.IsPersistent(selected)||EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Select the Spark scene instance in Edit Mode (or its open Prefab Mode instance).");
            MonoBehaviour rig=null;foreach(var b in selected.GetComponentsInChildren<MonoBehaviour>(true))if(b&&b.GetType().Name=="SparkRobotVisualRig"){if(rig)throw new InvalidOperationException("Select exactly one robot.");rig=b;}
            if(!rig)throw new InvalidOperationException("Compatible SparkRobotVisualRig not found.");
            bool v4=false;foreach(var b in rig.GetComponents<MonoBehaviour>())if(b&&b.GetType().Name=="SparkAaaV4ArmSkin")v4=true;
            if(!v4)throw new InvalidOperationException("Apply V4 reference rebuild first.");
            var rr=new Dictionary<string,MeshRenderer>();var duplicates=new HashSet<string>();foreach(var r in rig.GetComponentsInChildren<MeshRenderer>(true)){if(rr.ContainsKey(r.name))duplicates.Add(r.name);else rr.Add(r.name,r);}
            foreach(string n in duplicates)rr.Remove(n);
            var asset=AssetDatabase.LoadAssetAtPath<TextAsset>(Root+"/Geometry/HandRefinement.json");if(!asset)throw new InvalidOperationException("Missing HandRefinement.json");var d=JsonUtility.FromJson<Data>(asset.text);
            if(d==null||d.parts==null||d.parts.Length!=64||d.hide==null||d.hide.Length!=12)throw new InvalidOperationException("Unexpected geometry manifest.");
            var plan=new Plan{rig=rig.transform};
            try{
                // Compute every replacement from untouched original centers before assigning anything.
                foreach(var p in d.parts){var r=Get(rr,p.name);var f=Filter(r);if(f.sharedMesh.name.StartsWith("SparkV5_",StringComparison.Ordinal))throw new InvalidOperationException("V5 already applied. Undo/revert the existing mesh overrides before reapplying.");if(r.sharedMaterials.Length!=1)throw new InvalidOperationException("Unexpected material slots: "+p.name);var mat=Get(rr,p.materialSource).sharedMaterial;if(!mat)throw new InvalidOperationException("Missing original material: "+p.materialSource);plan.entries.Add(new Entry{filter=f,renderer=r,material=mat,mesh=Create(p,f,rr,rig.transform)});}
                foreach(var n in d.hide)plan.hide.Add(Get(rr,n));return plan;
            }catch{Dispose(plan);throw;}
        }
        static void Dispose(Plan p){foreach(var e in p.entries)if(e.mesh&&!AssetDatabase.Contains(e.mesh))UnityEngine.Object.DestroyImmediate(e.mesh);}
        [MenuItem(Menu+"1 - Audit hand refinement (no changes)")]
        static void Audit(){Plan p=null;try{p=Inspect();Debug.Log("[Spark V5] Compatible: 64 replacement meshes, 12 obsolete decorative renderers. No transforms changed.",p.rig);}catch(Exception e){Debug.LogError("[Spark V5] "+e.Message);}finally{if(p!=null)Dispose(p);}}
        [MenuItem(Menu+"2 - Apply compact shoulders and hands (Undo supported)")]
        static void Apply(){Plan p=null;int group=-1;try{
            p=Inspect();if(!EditorUtility.DisplayDialog("Spark V5","Replace decorative shoulder and hand meshes on the existing rig? Original transforms, colliders and contact points will remain unchanged.","Apply","Cancel"))return;
            if(!AssetDatabase.IsValidFolder(Root+"/Generated"))AssetDatabase.CreateFolder(Root,"Generated");
            foreach(var e in p.entries){string path=AssetDatabase.GenerateUniqueAssetPath(Root+"/Generated/"+e.mesh.name+".asset");AssetDatabase.CreateAsset(e.mesh,path);}
            Undo.IncrementCurrentGroup();group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Spark V5 hand refinement");
            foreach(var e in p.entries){Undo.RecordObject(e.filter,"Replace visual mesh");Undo.RecordObject(e.renderer,"Assign hand material");e.filter.sharedMesh=e.mesh;e.renderer.sharedMaterial=e.material;PrefabUtility.RecordPrefabInstancePropertyModifications(e.filter);PrefabUtility.RecordPrefabInstancePropertyModifications(e.renderer);}
            foreach(var r in p.hide){Undo.RecordObject(r,"Hide bulky old decorative mesh");r.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(r);}
            EditorSceneManager.MarkSceneDirty(p.rig.gameObject.scene);AssetDatabase.SaveAssets();Undo.CollapseUndoOperations(group);Debug.Log("[Spark V5] Both compact shoulders and tapered hands applied. Test native grip, full stretch and safe return before saving prefab overrides.",p.rig);
        }catch(Exception e){if(group>=0)Undo.RevertAllDownToGroup(group);Debug.LogError("[Spark V5] Apply failed; scene changes reverted. Unused generated assets may remain. "+e);}finally{if(p!=null)Dispose(p);}}
    }
}
