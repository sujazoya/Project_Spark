using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectSpark.DesignB.Editor
{
    public sealed class SparkDesignBEnvelopeWindow:EditorWindow
    {
        [Serializable] private sealed class Samples {public string signature;public List<SparkDesignBPoseSample> poses=new List<SparkDesignBPoseSample>();}
        [SerializeField] private SparkDesignBBellows follower;
        private const string Key="ProjectSpark.DesignB.V2.PoseSamples";
        private string message="Capture rest, intermediate, maximum approved reach and tight bend poses. No rig motion is generated.";
        [MenuItem("Project Spark/Design B/03 - Multi-Pose Calibration")]
        public static void Open()=>GetWindow<SparkDesignBEnvelopeWindow>("Design B Envelope");
        public static void OpenFor(SparkDesignBBellows target){var w=GetWindow<SparkDesignBEnvelopeWindow>("Design B Envelope");w.follower=target;}
        private static string Signature(SparkDesignBBellows c)
        {
            var invariant=CultureInfo.InvariantCulture;
            string Id(UnityEngine.Object o)=>o?GlobalObjectId.GetGlobalObjectIdSlow(o).ToString():"none";
            string F(float v)=>v.ToString("R",invariant);
            string V(Vector3 v)=>F(v.x)+","+F(v.y)+","+F(v.z);
            return Id(c)+"|"+Id(c.shoulder)+"|"+Id(c.elbow)+"|"+Id(c.wrist)+"|"+c.folds+"|"+F(c.innerRadius)+"|"+F(c.maximumFoldDepth)+"|"+F(c.bendClearance)+"|"+F(c.elbowRounding)+"|"+c.useCircularElbow+"|"+V(c.shoulderOffset)+"|"+V(c.wristOffset);
        }
        private void OnGUI()
        {
            EditorGUILayout.HelpBox("Use a saved, backed-up test scene. Capture actual approved poses; results are a sampled visual envelope, not native motion or collision certification. Samples are kept in this Editor session across domain reloads.",MessageType.Info);
            follower=(SparkDesignBBellows)EditorGUILayout.ObjectField("Visual follower",follower,typeof(SparkDesignBBellows),true);
            if(!follower)return;
            var scene=follower.gameObject.scene;
            if(EditorUtility.IsPersistent(follower)||!scene.IsValid()||!scene.isLoaded||string.IsNullOrEmpty(scene.path)||PrefabStageUtility.GetCurrentPrefabStage()!=null||System.Text.RegularExpressions.Regex.IsMatch(scene.name,@"(?i)(?:level|lvl|l)[ _-]*0*20(?:\D|$)")){EditorGUILayout.HelpBox("Choose a saved non-protected test scene instance, not a prefab or Level 20.",MessageType.Warning);return;}
            string signature=Signature(follower);
            Samples data=JsonUtility.FromJson<Samples>(SessionState.GetString(Key,"{}"))??new Samples();
            if(data.poses==null)data.poses=new List<SparkDesignBPoseSample>();
            bool matches=data.signature==signature;
            if(!matches&&data.poses.Count>0)EditorGUILayout.HelpBox("Stored samples belong to another binding or geometry configuration. Clear them explicitly before recording new poses.",MessageType.Warning);
            if(GUILayout.Button("Clear stored samples")){data=new Samples{signature=signature};SessionState.SetString(Key,JsonUtility.ToJson(data));matches=true;}
            using(new EditorGUI.DisabledScope(!matches&&data.poses.Count>0))
            if(GUILayout.Button("Capture current native pose (read only)"))
            {
                if(follower.CapturePose(out var sample,out message)){data.signature=signature;data.poses.Add(sample);SessionState.SetString(Key,JsonUtility.ToJson(data));matches=true;}
            }
            if(matches)
            {
                EditorGUILayout.LabelField("Captured poses",data.poses.Count.ToString());
                for(int i=0;i<data.poses.Count;i++){var p=data.poses[i];EditorGUILayout.LabelField((i+1)+". Length "+p.Length.ToString("F4"),"Radius "+(p.BendRadius>1e20f?"straight":p.BendRadius.ToString("F4")));}
                bool ok=SparkDesignBGeometry.TryEnvelope(data.poses.ToArray(),follower.folds,follower.innerRadius,follower.maximumFoldDepth,follower.bendClearance,out float material,out float pitch,out string reason);
                EditorGUILayout.HelpBox(ok?reason+"\nVisual range: "+(pitch*follower.folds).ToString("F4")+" – "+(material*follower.folds).ToString("F4"):reason,ok?MessageType.Info:MessageType.Warning);
                using(new EditorGUI.DisabledScope(!ok||EditorApplication.isPlayingOrWillChangePlaymode))
                if(GUILayout.Button("Apply sampled envelope (Undo supported)"))
                {Undo.RecordObject(follower,"Calibrate Design B envelope");if(follower.CalibrateEnvelope(data.poses.ToArray(),out message)){EditorUtility.SetDirty(follower);EditorSceneManager.MarkSceneDirty(scene);}}
            }
            EditorGUILayout.HelpBox(message,MessageType.None);
        }
    }
}
