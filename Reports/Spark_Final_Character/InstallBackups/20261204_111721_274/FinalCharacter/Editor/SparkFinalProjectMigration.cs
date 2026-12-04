using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectSpark.FinalCharacter.Editor
{
    public static class SparkFinalProjectMigration
    {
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
