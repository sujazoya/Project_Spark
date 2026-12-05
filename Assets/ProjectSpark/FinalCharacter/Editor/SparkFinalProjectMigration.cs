using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectSpark.FlyingRoboReplacement;
using ProjectSpark.SparkV5.Pro;
using Object = UnityEngine.Object;

namespace ProjectSpark.FinalCharacter.Editor
{
    public static class SparkFinalProjectMigration
    {
        private const string MainMenu = "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";

        internal static void ApplyMainMenuVisual()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before migration.");
            var previous = SceneManager.GetActiveScene();
            var scene = SceneManager.GetSceneByPath(MainMenu);
            bool openedHere = !scene.IsValid() || !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(MainMenu, OpenSceneMode.Additive);
            if (scene.isDirty) throw new InvalidOperationException("Save the open MainMenu edits before applying the production visual.");
            SparkFinalMigration.Begin("Authorized MainMenu visual migration");
            try
            {
                SparkFinalMigration.Backup(MainMenu);
                var roots = scene.GetRootGameObjects();
                var owner = roots.SelectMany(root => root.GetComponentsInChildren<SparkProExecutive>(true)).Single();
                var old = owner.GetComponentsInChildren<SparkRobotVisualRig>(true);
                var current = owner.GetComponent<SparkFinalRig>();
                if (old.Length == 0 && current && SparkFinalValidation.Check(current, false))
                {
                    SparkFinalMigration.report.Add("Existing production binding is valid. No scene changes.");
                    return;
                }
                if (old.Length != 1 || old[0].gameObject == owner.gameObject || old[0].name != "Spark_FlyingRobo_Visual")
                    throw new InvalidOperationException("The exact serialized Flying Robo branch is ambiguous.");
                var rootToRetire = old[0].gameObject;
                var retired = new HashSet<Object>();
                foreach (var node in rootToRetire.GetComponentsInChildren<Transform>(true))
                {
                    retired.Add(node.gameObject);
                    foreach (var component in node.GetComponents<Component>()) if (component) retired.Add(component);
                }
                var replacement = owner.GetComponent<SparkRobotReplacementBridge>();
                var readiness = owner.GetComponent<SparkFlyingRoboReadiness>();
                if (replacement) retired.Add(replacement);
                if (readiness) retired.Add(readiness);
                foreach (var root in roots)
                foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (!component || retired.Contains(component)) continue;
                    using var serialized = new SerializedObject(component);
                    using var iterator = serialized.GetIterator();
                    while (iterator.Next(true))
                    {
                        if (iterator.propertyType == SerializedPropertyType.ObjectReference &&
                            iterator.objectReferenceValue && retired.Contains(iterator.objectReferenceValue))
                            throw new InvalidOperationException($"Cannot retire old visuals still used by {component.GetType().Name}.{iterator.propertyPath}.");
                    }
                }
                var rig = SparkFinalNativeReplay.Bind(owner, serialize: true);
                if (!SparkFinalValidation.Check(rig, false) || !rig.left.palmCalibrated || !rig.right.palmCalibrated)
                    throw new InvalidOperationException("The final scene binding failed structural or palm validation.");
                if (replacement) Object.DestroyImmediate(replacement);
                if (readiness) Object.DestroyImmediate(readiness);
                Object.DestroyImmediate(rootToRetire);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("MainMenu could not be saved.");
                SparkFinalMigration.report.Add("Serialized the existing final FBX rig on the original Spark owner. Retired the verified visual-only Flying Robo branch and its two presentation components.");
            }
            catch (Exception error)
            {
                SparkFinalMigration.report.Add("STOPPED: " + error);
                throw;
            }
            finally
            {
                if (openedHere && scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                SparkFinalMigration.End();
            }
        }

        [MenuItem("Project Spark/Final Character/07 Migrate candidate scenes (after pilot approval)")]
        public static void Scenes(){
            SparkFinalReleaseGate.Require();
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode first");
            if(!Application.isBatchMode){if(!EditorUtility.DisplayDialog("Spark final migration","Migrate saved scene candidates? Only character visual rigs and known legacy overlays will be changed. Backups will be created. Run the pilot and validate first.","Migrate","Cancel"))return;if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;}
            var previous=EditorSceneManager.GetSceneManagerSetup();
            SparkFinalMigration.Begin("SCENE MIGRATION");
            try{
                foreach(var p in SparkFinalMigration.Candidates().Where(p=>p.EndsWith(".unity",StringComparison.OrdinalIgnoreCase)).Distinct().ToArray()){
                    var scene=EditorSceneManager.OpenScene(p,OpenSceneMode.Single);bool changed=false;
                    foreach(var root in scene.GetRootGameObjects())changed|=SparkFinalMigration.ApplyRoot(root);
                    if(changed){SparkFinalMigration.Backup(p);EditorSceneManager.MarkSceneDirty(scene);if(!EditorSceneManager.SaveScene(scene))throw new IOException("Scene save failed: "+p);SparkFinalMigration.report.Add("Migrated scene: "+p);}else SparkFinalMigration.report.Add("No scene changes: "+p);
                }
                AssetDatabase.SaveAssets();
            }catch(Exception e){SparkFinalMigration.report.Add("STOPPED: "+e);throw;}
            finally{try{if(previous.Length>0)EditorSceneManager.RestoreSceneManagerSetup(previous);}finally{SparkFinalMigration.End();}}
        }
        // Explicit opt-in batch entry point. Run only after pilot inspection and backup.
        public static void ApplyEverythingBatch(){if(!Application.isBatchMode)throw new InvalidOperationException("Batch entry only");SparkFinalReleaseGate.Require();SparkFinalReleaseGate.BatchAuthorized=true;try{SparkFinalMigration.ApplyAuto();Scenes();}finally{SparkFinalReleaseGate.BatchAuthorized=false;}}
    }
}
