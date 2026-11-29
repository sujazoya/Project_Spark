using UnityEditor;
using UnityEngine;
namespace ProjectSpark.SparkV5.Pro
{
    [CustomEditor(typeof(SparkSuperAbilityDirector))]
    public sealed class SparkSuperAbilityEditor  : global::UnityEditor.Editor
    {
        [MenuItem("Project Spark/Super Abilities/Install on selected Spark")]
        static void Install(){var go=Selection.activeGameObject;var e=go?go.GetComponentInParent<SparkProExecutive>():null;if(!e){Debug.LogError("Select the object with SparkProExecutive or its child.");return;}if(!e.GetComponent<SparkSuperAbilityDirector>())Undo.AddComponent<SparkSuperAbilityDirector>(e.gameObject);Selection.activeGameObject=e.gameObject;}
        public override void OnInspectorGUI(){DrawDefaultInspector();var d=(SparkSuperAbilityDirector)target;EditorGUILayout.HelpBox(d.Status,MessageType.Info);using(new EditorGUI.DisabledScope(!Application.isPlaying)){foreach(var command in SparkSuperAbilityDirector.Commands)if(GUILayout.Button(command))d.Submit(command);}if(Application.isPlaying)Repaint();}
    }
}
