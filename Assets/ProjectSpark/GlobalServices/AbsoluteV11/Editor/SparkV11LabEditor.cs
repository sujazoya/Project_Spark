using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectSpark.AbsoluteV13;
namespace ProjectSpark.GlobalServices.AbsoluteV11 {
    public sealed class SparkV11LabEditor : EditorWindow {
        const string Path="Assets/ProjectSpark/GlobalServices/AbsoluteV11/SparkAbsoluteV11Lab.unity";
        [MenuItem("Project Spark/Global Services/Absolute V11 Device Lab")]
        static void Open()=>GetWindow<SparkV11LabEditor>("Absolute V11 Lab");
        void OnGUI(){EditorGUILayout.HelpBox("Additive staging lab. Create in a disposable project clone only. Does not alter production settings, SDKs or build scenes. Never builds a player.",MessageType.Info);
            EditorGUILayout.LabelField("Allowed packages",SparkV11DeviceLab.LabPackage+" or "+SparkV13RemoteClient.StagingPackage);
            EditorGUILayout.LabelField("Current package",PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android));
            if(GUILayout.Button("Create isolated lab scene (no overwrite)"))Create();
            if(GUILayout.Button("Audit staging settings"))Debug.Log("[Spark V11] "+SparkV11BuildGuard.Audit());}
        static void Create(){if(EditorApplication.isPlayingOrWillChangePlaymode||AssetDatabase.LoadAssetAtPath<SceneAsset>(Path)!=null){Debug.LogWarning("[Spark V11] Scene exists or Play Mode active; no changes.");return;}
            string package=PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            if(!SparkV11DeviceLab.IsLabPackage(package)){Debug.LogWarning("[Spark V11] Use staging clone and staging package first.");return;}
            if(!EditorUtility.DisplayDialog("Create test scene","Create isolated test scene in staging clone? Existing scenes will not be saved or edited.","Create","Cancel"))return;
            Scene previous=SceneManager.GetActiveScene();Scene s=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            try{
                SceneManager.SetActiveScene(s);
                var camera=new GameObject("Lab Camera").AddComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.025f,.06f,.10f);
                var lab=new GameObject("Spark Device Lab Controls");
                lab.AddComponent<SparkV11DeviceLab>();
                if(package==SparkV13RemoteClient.StagingPackage){
                    var client=new SerializedObject(lab.AddComponent<SparkV13RemoteClient>());
                    client.FindProperty("policyUrl").stringValue="https://project-spark-v13-staging.web.app/policy.json";
                    client.FindProperty("notificationUrl").stringValue="https://project-spark-v13-staging.web.app/notifications.json";
                    client.ApplyModifiedPropertiesWithoutUndo();
                    Debug.Log("[Spark V13] Enter the reviewed staging public RSA modulus, then explicitly enable the V13 lab binding.");
                }
                if(!EditorSceneManager.SaveScene(s,Path))throw new InvalidOperationException("Save failed");
            }
            finally{if(previous.IsValid())SceneManager.SetActiveScene(previous);EditorSceneManager.CloseScene(s,true);} }
    }
    public sealed class SparkV11BuildGuard : IPreprocessBuildWithReport {
        public int callbackOrder=>-1000;
        static string[] Flags()=>PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android).Split(';');
        static bool Has(string[] a,string x)=>Array.IndexOf(a,x)>=0;
        static bool LabFlags(string[] a)=>Has(a,"SPARK_V11_AD_TEST")||Has(a,"SPARK_V11_PUSH_TEST")||Has(a,"SPARK_V11_LOCAL_NOTIFICATIONS");
        public static string Audit(){var flags=Flags();return "Lab symbols enabled="+LabFlags(flags)+"; staging package="+SparkV11DeviceLab.IsLabPackage(PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android))+"; existing ad symbols="+(Has(flags,"SPARK_ADMOB_TEST")||Has(flags,"SPARK_V107_AD_TEST"))+". Manifest, SDK and provider setup require local review.";}
        public void OnPreprocessBuild(BuildReport report){var flags=Flags();var scenes=EditorBuildSettings.scenes;bool lab=false;int enabled=0;foreach(var s in scenes)if(s.enabled){enabled++;if(System.IO.Path.GetFileNameWithoutExtension(s.path)==SparkV11DeviceLab.LabScene)lab=true;}
            if(!lab&&!LabFlags(flags))return;
            // Custom BuildPlayerOptions can bypass EditorBuildSettings; runtime gate is separate. Codex must validate actual build scene list.
            if(report.summary.platform!=BuildTarget.Android||(report.summary.options&BuildOptions.Development)==0||!lab||enabled!=1||!LabFlags(flags)||!SparkV11DeviceLab.IsLabPackage(PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android))||Has(flags,"SPARK_ADMOB_TEST")||Has(flags,"SPARK_V107_AD_TEST"))throw new BuildFailedException("The device lab requires an isolated Android development package and only the lab scene, without legacy ad test flags.");}
    }
}
