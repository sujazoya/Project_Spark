using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.IO;

namespace ProjectSpark.RuntimeOmega.Editor
{
    [InitializeOnLoad]
    public class OmegaCenter : EditorWindow
    {
        const string UiKey="Spark.OmegaV2.Run";
        const string Restore="Spark.V10.Restore";
        const string Follow="Spark.V10.Follow";
        const string Boot="Assets/My_Assets/_Project_Spark/Scenes/Boot/Bootstrap.unity";
        static OmegaCenter(){EditorApplication.playModeStateChanged+=Changed;}
        static void Changed(PlayModeStateChange state)
        {
            if(state!=PlayModeStateChange.EnteredEditMode)return;
            if(SessionState.GetBool(Restore,false)){
                EditorSceneManager.playModeStartScene=null;
                SessionState.EraseBool(Restore);
                SessionState.EraseString(UiKey);
            }
            if(SessionState.GetBool(Follow,false)){
                SessionState.EraseBool(Follow);
                EditorApplication.delayCall+=Regression;
            }
        }
        public static void FollowWithUI()=>SessionState.SetBool(Follow,true);
        static void Regression()
        {
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||scene.name!="OmegaLifecycleTest"||
                SceneManager.sceneCount!=1||EditorSceneManager.playModeStartScene) return;
            var boot=AssetDatabase.LoadAssetAtPath<SceneAsset>(Boot);
            if(!boot)return;
            SessionState.SetBool(Restore,true);
            EditorSceneManager.playModeStartScene=boot;
            SessionState.SetString(UiKey,"runV10_"+System.DateTime.UtcNow.Ticks);
            EditorApplication.EnterPlaymode();
        }
        [MenuItem("Tools/Project Spark/Runtime Omega V10/Control Center")]
        static void Open()=>GetWindow<OmegaCenter>("Runtime Omega");
        void OnInspectorUpdate(){if(EditorApplication.isPlaying)Repaint();}
        void OnGUI(){
            GUILayout.Label("Runtime Omega   /   V10",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(OmegaFrameScheduler.Snapshot(),MessageType.Info);
            GUILayout.Label("V1 Campaign    V2 Drag    V3 Queue    V4 Solver");
            GUILayout.Label("V5 AI    V6 Lifecycle    V7 Probe    V8 Adaptive");
            GUILayout.Label("V9 Visual pools    V10 UI Baker and wire rows");
            EditorGUILayout.HelpBox("Tests require clean OmegaLifecycleTest alone with no Play Mode start override. UI regression runs Bootstrap using the current Editor profile.",MessageType.None);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode||EditorSceneManager.playModeStartScene||SceneManager.GetActiveScene().name!="OmegaLifecycleTest"||SceneManager.GetActiveScene().isDirty||SceneManager.sceneCount!=1)){
                if(GUILayout.Button("Run isolated suite"))OmegaIntegrationChecks.Run("suite_"+System.DateTime.UtcNow.Ticks);
                if(GUILayout.Button("Run Bootstrap UI regression"))Regression();
                if(GUILayout.Button("Run native wire and level checks"))OmegaNativeCheck.Run();
            }
            if(GUILayout.Button("Open evidence"))EditorUtility.RevealInFinder(Path.GetFullPath(OmegaIntegrationChecks.Folder.TrimEnd('/')));
        }
    }
}