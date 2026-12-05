using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectSpark.SparkV5.Pro;

namespace ProjectSpark.FinalCharacter.Editor
{
    public static class SparkFinalValidation
    {
        [MenuItem("Project Spark/Final Character/26 Maintain active character")]
        internal static void MaintainActiveCharacter()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Character maintenance requires Edit Mode.");

            var scene = SceneManager.GetActiveScene();
            var characters = new List<SparkProCharacter>();
            var notes = new List<string> { "Scene: " + scene.path };
            foreach (var root in scene.GetRootGameObjects())
                characters.AddRange(root.GetComponentsInChildren<SparkProCharacter>(true));
            if (characters.Count != 1)
                notes.Add($"Review required: found {characters.Count} Spark character owners. No repair applied.");
            else
                Inspect(characters[0], scene, notes);

            const string report = "Reports/Spark_Final_Character/Final_Certification/Character_Maintenance.txt";
            Directory.CreateDirectory(Path.GetDirectoryName(report));
            File.WriteAllLines(report, notes);
            Debug.Log(string.Join("\n", notes));
        }

        private static void Inspect(SparkProCharacter character, Scene scene, List<string> notes)
        {
            foreach (string side in new[] { "L", "R" })
                foreach (string joint in new[] { "Shoulder_", "Elbow_", "Wrist_" })
                    if (!character.ResolveOriginalAnchor(joint + side))
                        notes.Add("Review required: original anchor missing " + joint + side);

            int missingScripts = 0;
            var rigs = character.GetComponentsInChildren<SparkFinalRig>(true);
            foreach (var child in character.GetComponentsInChildren<Transform>(true))
                missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject);
            if (missingScripts != 0) notes.Add($"Review required: {missingScripts} missing scripts in Spark's hierarchy.");
            if (rigs.Length != 1 || rigs[0].character != character || !rigs[0].isActiveAndEnabled ||
                missingScripts != 0 || !Check(rigs[0], false))
            {
                notes.Add($"Review required: {rigs.Length} final rig owners. Existing visual and gameplay bindings preserved.");
                return;
            }

            var rig = rigs[0];
            int repairs = 0;
            var restored = new HashSet<Renderer>();
            foreach (var renderer in rig.legacyRenderers ?? Array.Empty<Renderer>())
            {
                if (!renderer || !renderer.enabled || !renderer.transform.IsChildOf(character.transform) ||
                    renderer.transform.IsChildOf(rig.visualRoot) || !restored.Add(renderer)) continue;
                Undo.RecordObject(renderer, "Suppress retired Spark renderer");
                renderer.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                repairs++;
            }
            if (repairs != 0) EditorSceneManager.MarkSceneDirty(scene);
            notes.Add($"Final rig passed structural validation. Suppressed {repairs} mapped legacy renderers.");
        }

        [MenuItem("Project Spark/Final Character/06 Validate selected rig")]
        static void Selected(){var o=Selection.activeGameObject;var r=o?o.GetComponentInParent<SparkFinalRig>():null;if(!r&&o)r=o.GetComponentInChildren<SparkFinalRig>(true);if(!r)throw new InvalidOperationException("Select migrated Spark");Check(r,true);}
        public static bool Check(SparkFinalRig rig,bool write)
        {
            var errors=new List<string>();var notes=new List<string>();
            if(!rig.character||!rig.visualRoot||!rig.body||!rig.face||!rig.face.display)errors.Add("Missing core reference");
            if(rig.visualRoot){int hands=0;foreach(var t in rig.visualRoot.GetComponentsInChildren<Transform>(true))if(t.name=="Hand.L"||t.name=="Hand.R")hands++;if(hands!=2)errors.Add("Expected exactly two original hand roots; found "+hands);notes.Add("Original hand roots: "+hands);}
            foreach(var a in new[]{rig.left,rig.right}){
                if(a==null){errors.Add("Missing arm");continue;}
                if(!a.hand||!a.shoulder||!a.wristDriver||!a.indexTip||!a.thumbTip||a.pitch<=0)errors.Add(a.side+" missing mechanical mapping");
                if(a.joints==null||a.joints.Length<15)errors.Add(a.side+" incomplete finger articulation");else foreach(var j in a.joints)if(j==null||!j.visual||!j.driver||j.axis.sqrMagnitude<.5f)errors.Add(a.side+" invalid joint mapping");
                if(a.links==null||a.linkRestScales==null||a.links.Length!=a.linkRestScales.Length)errors.Add(a.side+" link pool missing");else for(int i=0;i<a.links.Length;i++){var l=a.links[i];if(!l||l.childCount!=1){errors.Add(a.side+" link "+i+" missing geometry");continue;}if((l.GetChild(0).localScale-a.linkRestScales[i]).sqrMagnitude>.000001f)errors.Add(a.side+" link "+i+" changed mesh scale");}
                if(Application.isPlaying){if(a.clearanceBlocked)errors.Add(a.side+" no acceptable chain route");if(a.desiredAperture>0&&a.apertureError>.005f)errors.Add(a.side+" aperture mismatch "+a.apertureError);if(a.capacityExceeded)errors.Add(a.side+" capacity exceeded");if(a.endpointError>.002f)errors.Add(a.side+" endpoint mismatch "+a.endpointError);if(a.gripError>.005f)errors.Add(a.side+" grip mismatch "+a.gripError);if(a.bendDegrees>rig.maximumLinkBend+SparkFinalChainSolver.BendToleranceDegrees)errors.Add(a.side+" bend above limit "+a.bendDegrees);notes.Add(a.side+" sampled links="+a.activeLinks+" endpoint="+a.endpointError+" grip="+a.gripError);}
            }
            var result=(errors.Count==0?"STRUCTURAL/SAMPLED CHECK PASS":"CHECK FAILED")+"\n"+string.Join("\n",errors)+"\n"+string.Join("\n",notes)+"\nThis is not animation quality certification; visual review and native gameplay regressions required.";
            if(write){Directory.CreateDirectory("Reports/Spark_Final_Character");File.WriteAllText("Reports/Spark_Final_Character/Validation.txt",result);}
            if(errors.Count==0)Debug.Log(result,rig);else Debug.LogError(result,rig);return errors.Count==0;
        }
    }
}
