using UnityEditor;
using UnityEngine;
namespace ProjectSpark.FinalCharacter.Editor
{
    [CustomEditor(typeof(SparkFinalHandlingFixture))]
    public sealed class SparkFinalFixtureEditor:UnityEditor.Editor
    {
        public override void OnInspectorGUI(){DrawDefaultInspector();var f=(SparkFinalHandlingFixture)target;EditorGUILayout.HelpBox("Isolated visual fixture only. No native object acquisition or electrical mutation. Test object and destination must be children of this fixture.",MessageType.Info);EditorGUILayout.LabelField(f.State.ToString(),f.Result);using(new EditorGUI.DisabledScope(!Application.isPlaying)){if(GUILayout.Button("Run pickup / rotate / place fixture"))f.Begin();if(GUILayout.Button("Cancel fixture"))f.Cancel();}if(Application.isPlaying)Repaint();}
        [MenuItem("Project Spark/Final Character/09 Create isolated handling fixture")]
        static void Create(){var go=Selection.activeGameObject;var rig=go?go.GetComponentInParent<SparkFinalRig>():null;if(!rig&&go)rig=go.GetComponentInChildren<SparkFinalRig>(true);if(!rig||rig.right==null||!rig.right.hand)return;
            if(!EditorUtility.DisplayDialog("Isolated QA fixture","Create a non-gameplay test object near the selected pilot hand? Use an isolated scene only.","Create","Cancel"))return;
            var root=new GameObject("Spark Isolated Handling QA");Undo.RegisterCreatedObjectUndo(root,"Create Spark QA fixture");var f=root.AddComponent<SparkFinalHandlingFixture>();f.rig=rig;var a=rig.right;Vector3 grip=(a.indexTip.position+a.thumbTip.position)*.5f;var item=GameObject.CreatePrimitive(PrimitiveType.Cube);item.name="QA test object (not gameplay)";item.transform.SetParent(root.transform);item.transform.position=grip+rig.visualRoot.forward*a.pitch;item.transform.localScale=Vector3.one*a.pitch*.3f;var col=item.GetComponent<Collider>();if(col)col.enabled=false;f.testObject=item.transform;var d=new GameObject("QA placement target").transform;d.SetParent(root.transform);d.position=item.transform.position+rig.visualRoot.right*a.pitch*2;d.rotation=Quaternion.AngleAxis(65,rig.visualRoot.up)*item.transform.rotation;f.destination=d;f.approachClearance=a.pitch;f.contactTolerance=Mathf.Max(.001f,a.pitch*.15f);Selection.activeGameObject=root;}
    }
}
