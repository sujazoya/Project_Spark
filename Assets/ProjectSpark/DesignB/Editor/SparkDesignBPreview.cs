using UnityEditor;
using UnityEngine;

namespace ProjectSpark.DesignB.Editor
{
    // Entirely isolated procedural preview; no scene GameObjects, native pivots or assets are modified.
    public sealed class SparkDesignBPreview:EditorWindow
    {
        private PreviewRenderUtility preview;
        private Mesh mesh;
        private Material material;
        private float reach=.52f,bend=35f,yaw=25f,pitch=15f;
        private int radial=24;
        private bool dirty=true,valid;
        private string status="Not built";
        private const int Folds=24;
        private readonly Vector3[] path=new Vector3[SparkDesignBGeometry.PathPoints];
        private readonly float[] lengths=new float[SparkDesignBGeometry.PathPoints];
        [MenuItem("Project Spark/Design B/04 - Isolated 3D Preview")]
        private static void Open()=>GetWindow<SparkDesignBPreview>("Design B Preview");
        private void OnDisable()
        {if(preview!=null){preview.Cleanup();preview=null;}if(mesh)DestroyImmediate(mesh);if(material)DestroyImmediate(material);mesh=null;material=null;dirty=true;}
        private void Init()
        {
            if(preview!=null)return;
            preview=new PreviewRenderUtility();preview.cameraFieldOfView=35f;
            preview.camera.clearFlags=CameraClearFlags.Color;preview.camera.backgroundColor=new Color(.055f,.075f,.095f,1f);
            preview.camera.nearClipPlane=.01f;preview.camera.farClipPlane=20f;
            preview.lights[0].intensity=1.4f;preview.lights[0].transform.rotation=Quaternion.Euler(35,35,0);
            preview.lights[1].intensity=.8f;preview.lights[1].transform.rotation=Quaternion.Euler(320,215,0);
            preview.ambientColor=new Color(.4f,.4f,.4f);
            Shader shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)shader=Shader.Find("Standard");
            if(shader){material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};material.color=new Color(.085f,.095f,.11f,1f);if(material.HasProperty("_Smoothness"))material.SetFloat("_Smoothness",.35f);}
            mesh=new Mesh{name="Design B isolated preview",hideFlags=HideFlags.HideAndDontSave};
        }
        private void OnGUI()
        {
            EditorGUILayout.HelpBox("Synthetic arm sample: same V2 surface algorithm, not a preview of the installed Spark rig. Overtravel or tight bends are rejected rather than stretched.",MessageType.Info);
            EditorGUI.BeginChangeCheck();
            reach=EditorGUILayout.Slider("Segment length sum (m)",reach,.24f,.78f);
            bend=EditorGUILayout.Slider("Elbow turn",bend,0,135);
            radial=EditorGUILayout.IntSlider("Radial samples",radial,8,32);
            if(EditorGUI.EndChangeCheck())dirty=true;
            yaw=EditorGUILayout.Slider("View yaw",yaw,-180,180);pitch=EditorGUILayout.Slider("View elevation",pitch,-60,60);
            Rect rect=GUILayoutUtility.GetRect(100,10000,250,10000,GUILayout.ExpandWidth(true),GUILayout.ExpandHeight(true));
            if(Event.current.type==EventType.Repaint)
            {
                Init();if(dirty){Build();dirty=false;}
                if(valid&&material)
                {
                    var bounds=mesh.bounds;Vector3 center=bounds.center;
                    Quaternion orbit=Quaternion.Euler(pitch,yaw,0);
                    preview.camera.transform.position=center+orbit*Vector3.back*Mathf.Max(.35f,bounds.size.magnitude*2.1f);
                    preview.camera.transform.rotation=Quaternion.LookRotation(center-preview.camera.transform.position,Vector3.up);
                    preview.BeginPreview(rect,GUIStyle.none);
                    preview.DrawMesh(mesh,Matrix4x4.identity,material,0);
                    preview.Render(true);preview.EndAndDrawPreview(rect);
                }
                else EditorGUI.DrawRect(rect,new Color(.07f,.09f,.12f));
            }
            EditorGUILayout.HelpBox(status,valid?MessageType.Info:MessageType.Warning);
        }
        private void Build()
        {
            valid=false;mesh.Clear();Vector3 a=Vector3.zero,b=Vector3.right*reach*.5f,c=b+Quaternion.AngleAxis(bend,Vector3.forward)*Vector3.right*reach*.5f;
            const float inner=.018f,maxDepth=.025f,materialLength=.031f;
            if(!SparkDesignBGeometry.TryCircularPath(a,b,c,.45f,path,lengths,out float length,out float radius)){status="Invalid path";return;}
            if(!SparkDesignBGeometry.TryDepth(length/Folds,materialLength,maxDepth,out float depth)){status="Outside fold travel";return;}
            if(radius<(inner+depth)*1.5f){status="Bend too tight for selected surface radius";return;}
            int rings=Folds*SparkDesignBGeometry.SamplesPerFold+1,count=rings*(radial+1);
            var v=new Vector3[count];var n=new Vector3[count];var t=new Vector4[count];var uv=new Vector2[count];var idx=new int[(rings-1)*radial*6];
            if(!SparkDesignBSurface.TryBuild(path,lengths,length,inner,depth,Folds,radial,Vector3.up,Vector3.forward,Matrix4x4.identity,v,n,t,materialLength,out float deviation,out status))return;
            SparkDesignBSurface.FillTopology(Folds,radial,uv,idx);mesh.vertices=v;mesh.normals=n;mesh.tangents=t;mesh.uv=uv;mesh.triangles=idx;mesh.RecalculateBounds();
            status="Length "+length.ToString("F3")+" m | fold depth "+depth.ToString("F4")+" m | "+count+" vertices | max local meridian deviation "+(deviation*100).ToString("F2")+"%";valid=true;
            if(!material){valid=false;status="No supported preview shader found; assign compatible URP material in scene.";}
        }
    }
}
