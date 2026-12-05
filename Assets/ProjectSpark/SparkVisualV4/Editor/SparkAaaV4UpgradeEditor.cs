using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using ProjectSpark.VisualV4;

namespace ProjectSpark.VisualV4.Editor
{
    // Works with the named V2 visual puppet; no gameplay transforms or colliders are replaced.
    public static class SparkAaaV4UpgradeEditor
    {
        const string Menu="Project Spark/Robot Visual V4/";
        const string Root="Assets/ProjectSpark/SparkVisualV4";
        static readonly string[] ShellRoles={"Pearl","Graphite","Cyan","Ink","Lens","Titanium"};
        [Serializable] sealed class Geometry { public float[] vertices,normals;public int[] triangles; }
        sealed class Plan {
            public MonoBehaviour Rig; public Behaviour Previous; public MeshRenderer[] Renderers;
            public Transform Left,Right,LeftWrist,RightWrist,Core; public Transform[] LA,RA;
            public Renderer Visor,Thruster;public Renderer[] Exhaust;public Vector3 Center,Scale;
            public Quaternion Basis; public float Radius; public int Hidden,Tinted;
            public readonly Dictionary<string,Geometry> Data=new Dictionary<string,Geometry>();
        }
        static Transform Get(SerializedObject s,string name){var p=s.FindProperty(name);return p==null?null:p.objectReferenceValue as Transform;}
        static Renderer Render(SerializedObject s,string name){var p=s.FindProperty(name);return p==null?null:p.objectReferenceValue as Renderer;}
        static Transform[] Anchors(SerializedObject s,string name){var p=s.FindProperty(name);if(p==null||!p.isArray||p.arraySize!=9)throw new InvalidOperationException(name+" must contain nine native visual anchors.");var a=new Transform[9];for(int i=0;i<9;i++){a[i]=p.GetArrayElementAtIndex(i).objectReferenceValue as Transform;if(!a[i])throw new InvalidOperationException(name+" has missing anchor");}return a;}
        static Renderer[] Exhausts(SerializedObject s){var p=s.FindProperty("exhaust");if(p==null||!p.isArray||p.arraySize!=2)throw new InvalidOperationException("Expected two original animated exhaust renderers.");var a=new Renderer[2];for(int i=0;i<2;i++){a[i]=p.GetArrayElementAtIndex(i).objectReferenceValue as Renderer;if(!a[i])throw new InvalidOperationException("Missing exhaust reference.");}return a;}
        static bool Prefix(string n,params string[] choices){foreach(var c in choices)if(n.StartsWith(c,StringComparison.Ordinal))return true;return false;}
        static bool Hide(string n)=>Prefix(n,"Body_Front_Armor_","Body_Outer_Armor_","Body_Rear_Armor_","Body_Rear_Cap_","Body_Seam_Rib_","Body_Visor_Screw_","Crown_","Sensor_","Vent_","V3_Left_FlexSleeve","V3_Right_FlexSleeve")||Regex.IsMatch(n,@"^[LR]_(Arm_(Armor|Core|Joint|Cuff)_|AAA_ContinuousSleeve_)");
        static string Role(string n){
            if(n=="Body_Core")return "Graphite";
            if(n=="Face_Visor_Gasket")return "Rubber";
            if(Prefix(n,"Sensor_"))return n.EndsWith("Armor")?"Pearl":n.EndsWith("Lens")?"Lens":"Graphite";
            if(Prefix(n,"Vent_"))return n.Contains("Housing")?"Graphite":"Titanium";
            if(Regex.IsMatch(n,@"^[LR]_Shoulder_"))return n.EndsWith("Hub_Outer")||n.EndsWith("Hub_Face")?"Pearl":n.EndsWith("Trim")?"Cyan":n.EndsWith("Bolt_Logo")?"Titanium":"Graphite";
            if(Regex.IsMatch(n,@"^[LR]_(Hand_|Finger_|Thumb_|Wrist_Cuff)"))return n.Contains("Armor")||n.Contains("Phalanx")||n.EndsWith("_Tip")?"Pearl":n.Contains("Backplate")||n.Contains("Wrist")?"Titanium":"Graphite";
            return null;
        }
        static Transform Named(MeshRenderer[] rr,string name){Transform t=null;foreach(var r in rr)if(r.name==name){if(t)throw new InvalidOperationException("Ambiguous original mesh: "+name);t=r.transform;}return t;}
        static Vector3 CenterIn(Transform root,Transform t){var f=t.GetComponent<MeshFilter>();if(!f||!f.sharedMesh)throw new InvalidOperationException("Missing mesh: "+t.name);return root.InverseTransformPoint(t.TransformPoint(f.sharedMesh.bounds.center));}
        static bool Finite(float n)=>!float.IsNaN(n)&&!float.IsInfinity(n);
        static Geometry Read(string role){var a=AssetDatabase.LoadAssetAtPath<TextAsset>(Root+"/Geometry/"+role+".json");if(!a)throw new InvalidOperationException("Missing geometry data: "+role);var d=JsonUtility.FromJson<Geometry>(a.text);
            if(d==null||d.vertices==null||d.normals==null||d.triangles==null||d.vertices.Length==0||d.vertices.Length%3!=0||d.normals.Length!=d.vertices.Length||d.triangles.Length%3!=0)throw new InvalidOperationException("Malformed geometry: "+role);
            foreach(float v in d.vertices)if(!Finite(v))throw new InvalidOperationException("Nonfinite mesh vertex");foreach(float n in d.normals)if(!Finite(n))throw new InvalidOperationException("Nonfinite mesh normal");foreach(int i in d.triangles)if(i<0||i>=d.vertices.Length/3)throw new InvalidOperationException("Invalid mesh index");return d;
        }
        static Plan Inspect(){
            var g=Selection.activeGameObject;if(!g||EditorUtility.IsPersistent(g)||EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Select the existing Spark robot scene instance or open its prefab in Prefab Mode, in Edit Mode.");
            MonoBehaviour rig=null;foreach(var b in g.GetComponentsInChildren<MonoBehaviour>(true))if(b&&b.GetType().Name=="SparkRobotVisualRig"){if(rig)throw new InvalidOperationException("Selection contains more than one visual rig.");rig=b;}
            if(!rig)throw new InvalidOperationException("No compatible SparkRobotVisualRig. Export the current bound prefab rather than replacing it with the GLB.");
            if(rig.GetComponent<SparkAaaV4ArmSkin>()||rig.transform.Find("Spark_V4_ReferenceShell"))throw new InvalidOperationException("V4 already applied. Revert its overrides before reapplying.");
            var s=new SerializedObject(rig);var p=new Plan{Rig=rig,Renderers=rig.GetComponentsInChildren<MeshRenderer>(true),Left=Get(s,"leftShoulder"),Right=Get(s,"rightShoulder"),LA=Anchors(s,"leftSegments"),RA=Anchors(s,"rightSegments"),Visor=Render(s,"visor"),Thruster=Render(s,"thruster"),Exhaust=Exhausts(s)};
            foreach(var b in rig.GetComponents<MonoBehaviour>())if(b&&b.GetType().Name=="SparkAaaV3Sleeves")p.Previous=b;
            p.Core=Named(p.Renderers,"Body_Core");p.LeftWrist=Named(p.Renderers,"L_Wrist_Cuff");p.RightWrist=Named(p.Renderers,"R_Wrist_Cuff");
            if(!p.Core||!p.Visor||!p.Thruster||!p.Left||!p.Right||!p.LeftWrist||!p.RightWrist||!Get(s,"leftHand")||!Get(s,"rightHand"))throw new InvalidOperationException("Required V2 model anchors are missing; no changes made.");
            var gasket=Named(p.Renderers,"Face_Visor_Gasket");if(!gasket)throw new InvalidOperationException("Original visor gasket is missing.");
            Transform root=rig.transform;p.Center=CenterIn(root,p.Core);Vector3 forward=CenterIn(root,p.Visor.transform)-p.Center;
            if(forward.sqrMagnitude<1e-8f||Vector3.Cross(forward.normalized,Vector3.up).sqrMagnitude<.8f)throw new InvalidOperationException("Unexpected body coordinate frame.");
            p.Basis=Quaternion.LookRotation(forward.normalized,Vector3.up);Quaternion inverse=Quaternion.Inverse(p.Basis);
            // The original source model is an ellipsoid. Fit the actual imported core in the visor-aligned frame.
            var mf=p.Core.GetComponent<MeshFilter>();if(!mf||!mf.sharedMesh)throw new InvalidOperationException("Missing body mesh.");
            Vector3 extent=Vector3.zero;foreach(var v in mf.sharedMesh.vertices){var q=inverse*(root.InverseTransformPoint(p.Core.TransformPoint(v))-p.Center);extent=Vector3.Max(extent,new Vector3(Mathf.Abs(q.x),Mathf.Abs(q.y),Mathf.Abs(q.z)));}
            p.Scale=new Vector3(extent.x/.190f,extent.y/.184f,extent.z/.173f);p.Radius=extent.x;
            if(!Finite(p.Scale.x)||!Finite(p.Scale.y)||!Finite(p.Scale.z)||p.Scale.x<=0||p.Scale.y<=0||p.Scale.z<=0||Mathf.Max(p.Scale.x,p.Scale.y,p.Scale.z)/Mathf.Min(p.Scale.x,p.Scale.y,p.Scale.z)>1.12f)throw new InvalidOperationException("Body dimensions differ from reference model; no changes made.");
            var gm=gasket.GetComponent<MeshFilter>();if(!gm||!gm.sharedMesh)throw new InvalidOperationException("Visor gasket has no mesh.");
            Vector3 ge=Vector3.zero;var gc=CenterIn(root,gasket);foreach(var v in gm.sharedMesh.vertices){var q=inverse*(root.InverseTransformPoint(gasket.TransformPoint(v))-gc);ge=Vector3.Max(ge,new Vector3(Mathf.Abs(q.x),Mathf.Abs(q.y),Mathf.Abs(q.z)));}
            if(Mathf.Abs(ge.x/extent.x-.7605f)>.06f||Mathf.Abs(ge.y/extent.y-.5438f)>.06f)throw new InvalidOperationException("Visor dimensions are not compatible with the rebuilt shell opening.");
            foreach(var r in p.Renderers){if(r==p.Visor||r==p.Thruster||Array.IndexOf(p.Exhaust,r)>=0)continue;if(Hide(r.name))p.Hidden++;else if(Role(r.name)!=null)p.Tinted++;}
            if(p.Hidden<20||p.Tinted<20)throw new InvalidOperationException("Original named geometry is incomplete.");
            if(!Shader.Find("Universal Render Pipeline/Lit"))throw new InvalidOperationException("URP/Lit shader missing.");
            foreach(string role in ShellRoles)p.Data.Add(role,Read(role));return p;
        }
        [MenuItem(Menu+"1 - Audit original model (no changes)")]
        static void Audit(){try{var p=Inspect();Debug.Log($"[Spark V4] Compatible source model. {p.Hidden} decorative renderers, {p.Tinted} material assignments, scale {p.Scale}. Existing animated visor and native hands retained.",p.Rig);}catch(Exception e){Debug.LogError("[Spark V4] "+e.Message);}}
        static Material Mat(string role,Color32 color,float metallic,float smooth,bool emissive=false){string path=Root+"/Generated/V4_"+role+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m)return m;
            m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Spark V4 "+role};m.SetColor("_BaseColor",color);m.SetFloat("_Metallic",metallic);m.SetFloat("_Smoothness",smooth);
            if(emissive){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",new Color(.025f,.65f,1f)*2.3f);m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;}
            AssetDatabase.CreateAsset(m,path);return m;
        }
        static Mesh MeshAsset(string role,Geometry d){string path=Root+"/Generated/V4_Shell_"+role+".asset";var m=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(m)return m;
            m=new Mesh{name="Spark V4 shell "+role};int count=d.vertices.Length/3;if(count>65535)m.indexFormat=IndexFormat.UInt32;var vv=new Vector3[count];var nn=new Vector3[count];for(int i=0;i<count;i++){int k=i*3;vv[i]=new Vector3(-d.vertices[k],d.vertices[k+1],d.vertices[k+2]);nn[i]=new Vector3(-d.normals[k],d.normals[k+1],d.normals[k+2]);}var indices=(int[])d.triangles.Clone();for(int i=0;i<indices.Length;i+=3){int x=indices[i+1];indices[i+1]=indices[i+2];indices[i+2]=x;}m.vertices=vv;m.normals=nn;m.triangles=indices;m.RecalculateBounds();AssetDatabase.CreateAsset(m,path);return m;
        }
        static GameObject Child(Transform root,string name){var g=new GameObject(name);Undo.RegisterCreatedObjectUndo(g,"Add Spark V4 mesh");Undo.SetTransformParent(g.transform,root,"Parent Spark V4 mesh");g.transform.localPosition=Vector3.zero;g.transform.localRotation=Quaternion.identity;g.transform.localScale=Vector3.one;g.layer=root.gameObject.layer;return g;}
        static MeshFilter Arm(Transform root,string name,Material[] mats){var g=Child(root,name);var f=Undo.AddComponent<MeshFilter>(g);var r=Undo.AddComponent<MeshRenderer>(g);r.sharedMaterials=mats;r.shadowCastingMode=ShadowCastingMode.Off;return f;}
        [MenuItem(Menu+"2 - Apply reference HD rebuild (Undo supported)")]
        static void Apply(){Plan p;try{ProjectSpark.FinalCharacter.Editor.SparkFinalReleaseGate.RequireLegacyVisualBuilder();p=Inspect();}catch(Exception e){Debug.LogError("[Spark V4] "+e.Message);return;}
            if(!EditorUtility.DisplayDialog("Spark V4 HD reference rebuild",$"Apply the rebuilt armor and flexible arm skin to {p.Rig.name}?\nThis preserves existing visor, hands, animation, flight, exhaust and native colliders. Test a scene instance before applying prefab overrides.","Apply","Cancel"))return;
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Spark V4 HD reference model");
            try{
                if(!AssetDatabase.IsValidFolder(Root+"/Generated"))AssetDatabase.CreateFolder(Root,"Generated");
                var mats=new Dictionary<string,Material>{
                    {"Pearl",Mat("Pearl",new Color32(239,242,246,255),.10f,.70f)}, {"Graphite",Mat("Graphite",new Color32(24,32,43,255),.4f,.67f)},
                    {"Rubber",Mat("Rubber",new Color32(17,23,32,255),.12f,.52f)}, {"Titanium",Mat("Titanium",new Color32(163,179,195,255),.62f,.71f)},
                    {"Cyan",Mat("Cyan",new Color32(18,159,238,255),.25f,.76f,true)}, {"Ink",Mat("Ink",new Color32(16,23,32,255),.15f,.54f)},
                    {"Lens",Mat("Lens",new Color32(28,42,86,255),.5f,.87f)}};
                if(p.Previous){Undo.RecordObject(p.Previous,"Disable previous sleeve skin");p.Previous.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(p.Previous);}
                foreach(var r in p.Renderers){if(!r||r==p.Visor||r==p.Thruster||Array.IndexOf(p.Exhaust,r)>=0)continue;bool hide=Hide(r.name);string role=Role(r.name);if(!hide&&role==null)continue;
                    Undo.RecordObject(r,"Apply Spark V4 appearance");if(hide)r.enabled=false;else{var mm=r.sharedMaterials;for(int j=0;j<mm.Length;j++)mm[j]=mats[role];r.sharedMaterials=mm;}PrefabUtility.RecordPrefabInstancePropertyModifications(r);}
                var shell=Child(p.Rig.transform,"Spark_V4_ReferenceShell");shell.transform.localPosition=p.Center;shell.transform.localRotation=p.Basis;shell.transform.localScale=p.Scale;
                var shellRenderers=new List<Renderer>();foreach(string role in ShellRoles){var g=Child(shell.transform,"V4_Shell_"+role);var f=Undo.AddComponent<MeshFilter>(g);f.sharedMesh=MeshAsset(role,p.Data[role]);var r=Undo.AddComponent<MeshRenderer>(g);r.sharedMaterial=mats[role];shellRenderers.Add(r);}
                var armMats=new[]{mats["Rubber"],mats["Pearl"],mats["Cyan"],mats["Titanium"]};var left=Arm(p.Rig.transform,"V4_Left_ArmSkin",armMats);var right=Arm(p.Rig.transform,"V4_Right_ArmSkin",armMats);
                var skin=Undo.AddComponent<SparkAaaV4ArmSkin>(p.Rig.gameObject);Undo.RecordObject(skin,"Bind original pivots");skin.Configure(p.Left,p.Right,p.LA,p.RA,p.LeftWrist,p.RightWrist,left,right,p.Visor,p.Radius,shellRenderers.ToArray());EditorUtility.SetDirty(skin);PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
                EditorSceneManager.MarkSceneDirty(p.Rig.gameObject.scene);AssetDatabase.SaveAssets();Undo.CollapseUndoOperations(group);Debug.Log("[Spark V4] Reference shell and continuous articulated skin applied. Native rig, visor, thruster and exhaust unchanged. Ctrl+Z to undo scene changes.",p.Rig);
            }catch(Exception e){Undo.RevertAllDownToGroup(group);Debug.LogError("[Spark V4] Scene changes reverted. Unused generated assets may remain. "+e);}
        }
    }
}
