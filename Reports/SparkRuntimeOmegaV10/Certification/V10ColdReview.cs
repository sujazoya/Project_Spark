using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System;
using System.IO;
using System.Linq;
public static class V10ColdReview
{
    public static void Run()
    {
        if(Application.companyName!="Project Spark Cinematic QA"||!Application.productName.EndsWith("-OMEGA-SANDBOX"))throw new Exception("Profile mismatch");
        var log="Reports/QA/cold.txt";
        File.WriteAllText(log,"Reload checks\n");
        try {V10QA.Cold();File.AppendAllText(log,"Cold profile comparison passed\n");}
        catch(Exception e){File.AppendAllText(log,"Cold check failed "+e+"\n");Debug.LogException(e);}
        foreach(var name in new[]{"Boot/Bootstrap","MainMenu/MainMenu"}){
            var scene=EditorSceneManager.OpenScene("Assets/My_Assets/_Project_Spark/Scenes/"+name+".unity");
            int missing=0;
            foreach(var root in scene.GetRootGameObjects())
            foreach(var t in root.GetComponentsInChildren<Transform>(true)){
                var count=GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                if(count==0)continue;
                missing+=count;
                File.AppendAllText(log,AnimationUtility.CalculateTransformPath(t,null)+" missing="+count+"\n");
            }
            File.AppendAllText(log,name+" missing components="+missing+"\n");
        }
    }
}
