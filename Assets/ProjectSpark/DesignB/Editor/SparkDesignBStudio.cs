using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEditor.SceneManagement;

namespace ProjectSpark.DesignB.Editor
{
    public sealed class SparkDesignBStudio : EditorWindow
    {
        private Transform root;
        private Material material;
        private float radius=.025f, depth=.020f;
        private string report="Select one actual LOD/rig root (not the whole multi-LOD prefab).";
        private Vector2 scroll;
        private const string Menu="Project Spark/Design B/";
        [MenuItem(Menu+"01 - Binding Studio")]
        private static void Open()=>GetWindow<SparkDesignBStudio>("Design B Studio");
        private void OnGUI()
        {
            EditorGUILayout.LabelField("DESIGN B V2 | V5 visual follower",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Read-only audit first. Installation adds visual followers only. No pivot, hand, controller, or native plan is replaced. Existing arm renderers remain visible until explicitly configured.",MessageType.Info);
            root=(Transform)EditorGUILayout.ObjectField("Actual rig / LOD root",root,typeof(Transform),true);
            if(GUILayout.Button("Use selected scene object"))root=Selection.activeTransform;
            if (GUILayout.Button("Audit saved character bindings"))
                EditorApplication.ExecuteMenuItem(Menu + "07 - Audit Production V5 Rig");
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Verify production sleeves in Play Mode"))
                    EditorApplication.ExecuteMenuItem(Menu + "08 - Verify Production Sleeves in Play Mode");
                if (GUILayout.Button("Add production sleeve component to selection"))
                    EditorApplication.ExecuteMenuItem(Menu + "09 - Install Production Sleeve Candidate");
            }
            material=(Material)EditorGUILayout.ObjectField("Existing rubber material",material,typeof(Material),false);
            if(GUILayout.Button("Create separate URP rubber material"))material=CreateRubber();
            radius=EditorGUILayout.FloatField("Inner radius (world units)",radius);
            depth=EditorGUILayout.FloatField("Max fold depth (world units)",depth);
            using(new EditorGUI.DisabledScope(!root || EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if(GUILayout.Button("Audit original pivot chains"))Audit(false);
                if(GUILayout.Button("Install both visual followers (Undo supported)"))Audit(true);
            }
            EditorGUILayout.HelpBox("Choose LOD0 or a single actual native rig when multiple chains exist. Manually assign offsets and legacy renderers in each follower Inspector. This package does not alter the native reach limit or LODGroup renderer lists.",MessageType.Warning);
            scroll=EditorGUILayout.BeginScrollView(scroll);EditorGUILayout.TextArea(report,GUILayout.ExpandHeight(true));EditorGUILayout.EndScrollView();
        }
        private sealed class Chain {public Transform a,b,c;}
        private static List<Chain> FindChains(Transform r,string side)
        {
            var result=new List<Chain>();
            Transform[] nodes=r.GetComponentsInChildren<Transform>(true);
            foreach(Transform a in nodes)if(a.name=="Shoulder_"+side)
            foreach(Transform b in nodes)if(b.name=="Elbow_"+side && b.IsChildOf(a))
            foreach(Transform c in nodes)if(c.name=="Wrist_"+side && c.IsChildOf(b))result.Add(new Chain{a=a,b=b,c=c});
            return result;
        }
        private static string PathOf(Transform t)
        {string path=t.name;while(t.parent){t=t.parent;path=t.name+"/"+path;}return path;}
        private void Audit(bool install)
        {
            var l=FindChains(root,"L");var r=FindChains(root,"R");
            var lines=new System.Text.StringBuilder();
            lines.AppendLine("Left chains: "+l.Count+" | Right chains: "+r.Count);
            foreach(Chain c in l)lines.AppendLine("L: "+PathOf(c.c)+" | active="+c.c.gameObject.activeInHierarchy+" | scale="+c.c.lossyScale);
            foreach(Chain c in r)lines.AppendLine("R: "+PathOf(c.c)+" | active="+c.c.gameObject.activeInHierarchy+" | scale="+c.c.lossyScale);
            foreach(var lod in root.GetComponentsInChildren<LODGroup>(true))lines.AppendLine("LODGroup: "+PathOf(lod.transform)+" | levels="+lod.lodCount+" (native integration required)");
            report=lines.ToString();
            if(l.Count!=1 || r.Count!=1){report+="STOP: missing or ambiguous original chains. Select one rig/LOD or bind manually. No pivots created.";return;}
            if(!l[0].c.gameObject.activeInHierarchy || !r[0].c.gameObject.activeInHierarchy){report+="STOP: inactive chain; choose active original rig.";return;}
            if(!install){report+="PASS: unique nested names found. Native ownership still requires live preflight.";return;}
            if(EditorUtility.IsPersistent(root) || !root.gameObject.scene.IsValid() || !root.gameObject.scene.isLoaded || PrefabStageUtility.GetCurrentPrefabStage()!=null){report+="STOP: select a normal loaded scene instance, not a prefab asset or Prefab Stage.";return;}
            if(System.Text.RegularExpressions.Regex.IsMatch(root.gameObject.scene.name, @"(?i)(?:level|lvl|l)[ _-]*0*20(?:\D|$)")){report+="STOP: protected Level 20 scene.";return;}
            if(!material || !SparkDesignBGeometry.Finite(radius) || !SparkDesignBGeometry.Finite(depth) || radius<=0 || depth<=0){report+="STOP: assign material and positive dimensions.";return;}
            if(root.GetComponentsInChildren<SparkDesignBBellows>(true).Length>0){report+="STOP: followers already exist below this root. Use their Inspector or remove them with Undo.";return;}
            if(!EditorUtility.DisplayDialog("Install Design B preview?","Adds two visual-only followers to this scene. Save only after inspection. Do not install on protected Level 20.","Install","Cancel"))return;
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Install Design B visual followers");
            try
            {
                var a=CreateFollower(root,l[0],"L");var b=CreateFollower(root,r[0],"R");
                bool okA=a.CalibrateAtCurrentPose(out string msgA),okB=b.CalibrateAtCurrentPose(out string msgB);
                if(!okA || !okB){Undo.RevertAllDownToGroup(group);report+="Calibration failed; installation reverted. L: "+msgA+" R: "+msgB;return;}
                EditorUtility.SetDirty(a);EditorUtility.SetDirty(b);EditorSceneManager.MarkSceneDirty(root.gameObject.scene);Undo.CollapseUndoOperations(group);
                report+="Installed both followers. L: "+msgA+" R: "+msgB+"\nPlay Mode to preview. Existing renderers untouched.";
                Selection.objects=new Object[]{a.gameObject,b.gameObject};
            }
            catch(System.Exception e){Undo.RevertAllDownToGroup(group);report+="Installation reverted: "+e.Message;}
        }
        private SparkDesignBBellows CreateFollower(Transform parent,Chain chain,string side)
        {
            var go=new GameObject("DesignB_"+side+"_VisualFollower");
            Undo.RegisterCreatedObjectUndo(go,"Create Design B follower");Undo.SetTransformParent(go.transform,parent,"Parent Design B follower");
            go.transform.localPosition=Vector3.zero;go.transform.localRotation=Quaternion.identity;go.transform.localScale=Vector3.one;
            go.layer=parent.gameObject.layer;
            var c=Undo.AddComponent<SparkDesignBBellows>(go);c.useCircularElbow=true;c.shoulder=chain.a;c.elbow=chain.b;c.wrist=chain.c;c.rubberMaterial=material;c.innerRadius=radius;c.maximumFoldDepth=depth;return c;
        }
        private static Material CreateRubber()
        {
            Shader shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader){EditorUtility.DisplayDialog("URP shader missing","Assign an existing compatible rubber material instead.","OK");return null;}
            var m=new Material(shader);m.SetColor("_BaseColor",new Color(.055f,.065f,.075f,1));m.SetFloat("_Metallic",.02f);m.SetFloat("_Smoothness",.28f);
            string path=AssetDatabase.GenerateUniqueAssetPath("Assets/ProjectSpark/DesignB/DesignB_Rubber.mat");AssetDatabase.CreateAsset(m,path);AssetDatabase.SaveAssets();return m;
        }
        [MenuItem(Menu+"02 - Geometry Self-Test (Edit Mode)")]
        private static void Test()
        {
            int checks=0;
            void Check(bool ok,string name){if(!ok)throw new System.InvalidOperationException("Design B FAIL: "+name);checks++;}
            float material=SparkDesignBGeometry.FoldLength(.02f,.012f);
            foreach(float pitch in new[]{.012f,.018f,.020f,.025f,material})
            {
                Check(SparkDesignBGeometry.TryDepth(pitch,material,.03f,out float d),"valid pitch "+pitch);
                Check(Mathf.Abs(SparkDesignBGeometry.FoldLength(pitch,d)-material)<2e-6f,"fixed fold length");
            }
            Check(!SparkDesignBGeometry.TryDepth(material+.01f,material,.03f,out _),"overextension rejected");
            Check(!SparkDesignBGeometry.TryDepth(.001f,material,.001f,out _),"overcompression rejected");
            var p=new Vector3[SparkDesignBGeometry.PathPoints];var s=new float[p.Length];
            Check(SparkDesignBGeometry.TryPath(Vector3.zero,Vector3.forward,Vector3.forward*2,.35f,p,s,out float len,out _),"straight path");
            Check(Mathf.Abs(len-2f)<1e-5f,"straight length");
            Check(SparkDesignBGeometry.TryPath(Vector3.zero,Vector3.forward,Vector3.forward+Vector3.right,.35f,p,s,out len,out float rad),"rounded bend");
            Check(rad>0f && len<2f && len>1.4f,"rounded geometry");
            Check(Vector3.Distance(SparkDesignBGeometry.Sample(p,s,0),Vector3.zero)<1e-6f,"shoulder endpoint");
            Check(Vector3.Distance(SparkDesignBGeometry.Sample(p,s,len),Vector3.forward+Vector3.right)<1e-6f,"wrist endpoint");
            Check(!SparkDesignBGeometry.TryPath(Vector3.zero,Vector3.forward,Vector3.zero,.35f,p,s,out _,out _),"reversal rejected");
            Debug.Log("[Design B] "+checks+" geometry assertions PASS. Not native gameplay certification.");
        }
    }

    [CustomEditor(typeof(SparkDesignBBellows))]
    public sealed class SparkDesignBBellowsInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();var c=(SparkDesignBBellows)target;
            EditorGUILayout.LabelField("Visual travel",c.MinimumCenterlineLength.ToString("F3")+" – "+c.MaximumCenterlineLength.ToString("F3")+" world units (straight geometry)");
            if(Application.isPlaying){EditorGUILayout.LabelField("Surface meridian deviation",c.MeasuredMeridianDeviation<0f?"Disabled":(c.MeasuredMeridianDeviation*100f).ToString("F2")+"% max per fold");EditorGUILayout.LabelField("Radial resolution",c.ActiveRadialSegments.ToString());}
            if(GUILayout.Button("Open multi-pose calibration"))SparkDesignBEnvelopeWindow.OpenFor(c);
            if(c.ValidateBinding(out string reason))EditorGUILayout.HelpBox("Binding check passed. Native preflight is separate.",MessageType.Info);else EditorGUILayout.HelpBox(reason,MessageType.Warning);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorUtility.IsPersistent(c) || !c.gameObject.scene.IsValid() || PrefabStageUtility.GetCurrentPrefabStage()!=null || System.Text.RegularExpressions.Regex.IsMatch(c.gameObject.scene.name,@"(?i)(?:level|lvl|l)[ _-]*0*20(?:\D|$)")))
                if(GUILayout.Button("Calibrate at current rest pose")){Undo.RecordObject(c,"Calibrate Design B");if(c.CalibrateAtCurrentPose(out string msg)){EditorUtility.SetDirty(c);EditorSceneManager.MarkSceneDirty(c.gameObject.scene);Debug.Log(msg,c);}else Debug.LogWarning(msg,c);}
            if(Application.isPlaying)EditorGUILayout.HelpBox(c.Status,MessageType.Info);
        }
    }
}
