using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectSpark.SceneIsolationV3.Editor
{
    public sealed class SparkIsolationV3Editor : IProcessSceneWithReport
    {
        const string Probe = "Assets/ProjectSpark/SceneIsolationV3/Diagnostics/SparkEmptyProbe.unity";
        const string Boot = "Assets/My_Assets/_Project_Spark/Scenes/Boot/Bootstrap.unity";
        const string Main = "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";
        const string Menu = "Tools/Project Spark/Scene Isolation V3/";
        public int callbackOrder => 0;
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report != null && scene.path == Probe && (report.summary.options & BuildOptions.Development) == 0)
                throw new BuildFailedException("Spark empty probe is diagnostic-only. Exclude it from the active build profile.");
        }
        [MenuItem(Menu + "01 Create and enable diagnostic probe")]
        static void Enable()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) throw new InvalidOperationException("Stop Play Mode/build first.");
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            var enabled = list.FindAll(s => s.enabled);
            if (enabled.Count < 2 || enabled[0].path != Boot || enabled[1].path != Main || enabled.Exists(s => s.path != Boot && s.path != Main && s.path != Probe))
                throw new InvalidOperationException("Expected Bootstrap and MainMenu as first two enabled global scenes, no other enabled scene except probe.");
            if (!EditorUtility.DisplayDialog("Diagnostic only", "Append a tiny test scene to the global scene list? Verify the active Android Build Profile uses this list. No build will start.", "Enable", "Cancel")) return;
            if (!File.Exists(Probe))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Probe));
                var previous = SceneManager.GetActiveScene();
                var probe = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                try
                {
                    if (!EditorSceneManager.SaveScene(probe, Probe)) throw new IOException("Could not save probe scene.");
                }
                finally
                {
                    if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(probe, true);
                }
            }
            else
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Probe) == null || SceneManager.GetSceneByPath(Probe).isLoaded)
                    throw new InvalidOperationException("Existing probe must be a valid, closed scene.");
                var previous = SceneManager.GetActiveScene();
                var existing = EditorSceneManager.OpenScene(Probe, OpenSceneMode.Additive);
                try
                {
                    if (existing.rootCount != 0 || existing.isDirty)
                        throw new InvalidOperationException("Existing probe is not an unchanged empty scene. Inspect it manually.");
                }
                finally
                {
                    if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(existing, true);
                }
            }
            list.RemoveAll(s => s.path == Probe);
            list.Add(new EditorBuildSettingsScene(Probe,true));
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log("[SparkIsolationV3] Probe enabled in global scene list. Verify active Android profile, Development Build, scene order 0 Bootstrap / 1 MainMenu / 2 SparkEmptyProbe. No build started.");
        }
        [MenuItem(Menu + "02 Exclude probe from global scene list")]
        static void Disable()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) throw new InvalidOperationException("Stop Play Mode/build first.");
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == Probe);
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log("[SparkIsolationV3] Probe excluded from global list. Also check active profile overrides. Scene asset retained.");
        }
    }
}
