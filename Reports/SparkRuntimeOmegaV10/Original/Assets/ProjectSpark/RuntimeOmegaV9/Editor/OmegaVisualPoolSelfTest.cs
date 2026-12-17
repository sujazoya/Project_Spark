using System;
using System.Collections.Generic;
using System.Reflection;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.UI.VisualTeaching;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.RuntimeOmega.Editor
{
    internal static class OmegaVisualPoolSelfTest
    {
        const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static FieldInfo Info(object o, string n) => o.GetType().GetField(n, Fields);
        static object Get(object o, string n) => Info(o,n).GetValue(o);
        static void Set(object o, string n, object v) => Info(o,n).SetValue(o,v);
        static void Call(object o,string n) => o.GetType().GetMethod(n,Fields).Invoke(o,null);
        static void Need(bool b,string n) { if (!b) throw new InvalidOperationException(n); }
        [MenuItem("Tools/Project Spark/Runtime Omega V9/01 Run isolated visual pool self-test (Play Mode)")]
        static void Run()
        {
            if (!Application.isPlaying) { Debug.LogWarning("Enter Play Mode in OmegaLifecycleTest first."); return; }
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "OmegaLifecycleTest")
            { Debug.LogWarning("Use the isolated OmegaLifecycleTest scene."); return; }
            GameObject root=null;
            try
            {
                root=new GameObject("Omega V9 isolated test");
                var model=GameObject.CreatePrimitive(PrimitiveType.Cube);
                model.transform.SetParent(root.transform,false);
                model.SetActive(false);
                var mesh=model.GetComponent<MeshFilter>().sharedMesh;
                var mats=model.GetComponent<MeshRenderer>().sharedMaterials;
                var many=new GameObject("Many source parts");
                many.transform.SetParent(root.transform,false);
                for(int i=0;i<40;i++)
                {
                    var child=new GameObject("Part "+i,typeof(MeshFilter),typeof(MeshRenderer));
                    child.transform.SetParent(many.transform,false);
                    child.transform.localPosition=Vector3.right*i*.1f;
                    child.GetComponent<MeshFilter>().sharedMesh=mesh;
                    child.GetComponent<MeshRenderer>().sharedMaterials=mats;
                }
                many.SetActive(false);
                var h=root.AddComponent<SparkProHologram>();
                Set(h,"library",new []{new SparkProHologram.TeachingModel{id="one",model=model},new SparkProHologram.TeachingModel{id="many",model=many}});
                Need(h.Show("one",out _),"first projection");
                var list=(List<Renderer>)Get(h,"parts");
                var first=list[0]; var projection=(Transform)Get(h,"displayed");
                Need(!first.GetComponent<Collider>(),"visual-only part");
                h.HighlightNextPart(); h.Zoom(1.5f); h.Clear();
                Need(!first.gameObject.activeSelf && !first.GetComponent<MeshFilter>().sharedMesh && first.sharedMaterials.Length==0 && h.CurrentId=="", "release asset references");
                Need(h.Show("one",out _) && list[0]==first && (Transform)Get(h,"displayed")==projection,"root and part reuse");
                Need(!first.HasPropertyBlock(),"highlight reset");
                Need(h.Show("many",out _) && list.Count==40,"active count not capped");
                h.Clear();
                Need(((Stack<MeshRenderer>)Get(h,"idleParts")).Count==32,"part retention cap");
                Call(h,"TrimIdleParts");
                Need(((Stack<MeshRenderer>)Get(h,"idleParts")).Count==0 && !(Transform)Get(h,"pooledRoot"),"idle trim");
                Need(h.Show("one",out _),"reopen after trim");
                h.Clear();
                var diagram=new GameObject("Diagram",typeof(RectTransform),typeof(CanvasRenderer),typeof(SparkTeachingVectorGraphic));
                diagram.transform.SetParent(root.transform,false);
                var rt=(RectTransform)diagram.transform; rt.sizeDelta=new Vector2(800,450);
                var r=diagram.AddComponent<SparkSchematicRenderer>();
                Set(r,"diagramContent",rt); Set(r,"lines",diagram.GetComponent<SparkTeachingVectorGraphic>());
                var data=new SparkSchematicData{parts=new []{new SparkSchematicPart{kind=SparkSchematicKind.Resistor,label="first"}}};
                r.Display(data);
                var labels=(List<GameObject>)Get(r,"labels");
                Need(labels.Count==1,"symbol count"); var label=labels[0];
                data.parts[0].label="second"; r.Rebuild();
                Need(labels.Count==1 && labels[0]==label && label.GetComponent<TMP_Text>().text=="second","symbol reuse and rebind");
                var objectiveData=new SparkSchematicData();
                var f=Info(objectiveData,"objectiveCards"); var type=f.FieldType.GetElementType();
                var a=Array.CreateInstance(type,1); var cardData=Activator.CreateInstance(type,true);
                Set(cardData,"Title","Test title"); Set(cardData,"Status","Test status"); Set(cardData,"Description","Description"); Set(cardData,"Accent",Color.cyan); a.SetValue(cardData,0); f.SetValue(objectiveData,a);
                r.Display(objectiveData); var card=labels[0];
                Need(card.transform.childCount==4 && card.transform.GetChild(3).gameObject.activeSelf,"card shape");
                Set(cardData,"Description",""); r.Rebuild();
                Need(labels[0]==card && !card.transform.GetChild(3).gameObject.activeSelf,"card reuse and description reset");
                r.Display(data); Need(labels[0]==label,"separate pools");
                r.Clear(); Need(labels.Count==0 && !label.activeSelf && !card.activeSelf,"clear");
                Call(r,"TrimAllIdle");
                Need(((Stack<GameObject>)Get(r,"idleSymbols")).Count==0 && ((Stack<GameObject>)Get(r,"idleCards")).Count==0,"schematic trim");
                Debug.Log("[SparkRuntimeOmegaV9] SELF_TEST PASS visual-only, root/mesh reuse, references cleared, active capacity, idle cap, trim/reopen, symbol/card reuse, description reset, cleanup");
            }
            catch(Exception e) { Debug.LogError("[SparkRuntimeOmegaV9] SELF_TEST FAIL "+e); }
            finally { if(root) UnityEngine.Object.Destroy(root); }
        }
    }
}
