using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
namespace ProjectSpark.CircuitGate.Editor
{
    [InitializeOnLoad]
    internal static class SparkGateIntegrationCheck
    {
        const string Root="Reports/CircuitGateIntegration/";
        const string Boot="Assets/My_Assets/_Project_Spark/Scenes/Boot/Bootstrap.unity";
        const string Prefab="Assets/ProjectSpark/CircuitGate/SparkCircuitGate.prefab";
        static SparkGateIntegrationCheck(){EditorApplication.delayCall+=Run;}
        static void Note(string line)=>File.AppendAllText(Root+"bake.txt",line+"\n");
        static void Run(){
            if(!File.Exists(Root+"bake.request")||EditorApplication.isPlayingOrWillChangePlaymode)return;
            File.Move(Root+"bake.request",Root+"bake."+DateTime.UtcNow.Ticks);
            try{
                SparkGateOmegaTools.RunTests();
                Note("Ownership tests returned");
                if(!File.Exists(Prefab))SparkCircuitGateBaker.Bake();
                SparkGateOmegaTools.ValidatePrefab();
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
                var mat=AssetDatabase.LoadAssetAtPath<Material>("Assets/ProjectSpark/CircuitGate/CircuitGate.mat");
                if(!mat||ShaderUtil.ShaderHasError(mat.shader)||!mat.shader.isSupported||prefab.GetComponent<Canvas>().sortingOrder!=32767)throw new Exception("Shader or sort validation failed");
                Note("PASS prefab, shader, sorting");
                var sc=SceneManager.GetActiveScene();
                if(sc.path!=Boot||sc.isDirty||SceneManager.sceneCount!=1||!File.ReadAllBytes(Boot).SequenceEqual(File.ReadAllBytes(Root+"Original/"+Boot)))throw new Exception("Bootstrap not clean or changed, did not save");
                if(sc.GetRootGameObjects().Any(o=>o.GetComponentInChildren<SparkCircuitGate>(true)))throw new Exception("Existing gate");
                var added=(GameObject)PrefabUtility.InstantiatePrefab(prefab,sc);
                if(!added||added.transform.parent||!EditorSceneManager.SaveScene(sc))throw new Exception("Save failed");
                Note("PASS installed baked root in Bootstrap");
            }catch(Exception e){Note(e.ToString());Debug.LogException(e);}
        }
    }
}