using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ProjectSpark.Gameplay.Shelf.Editor
{
    // Scene-only, explicit migration. Preserve native GameObjects, scripts, slots, colliders and prefab assets.
    public static class SparkDigitalShelfV5Editor
    {
        const string Menu = "Tools/Project Spark/Digital Shelf V5/";
        const string Main = "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";
        static readonly string ReportDir = Path.Combine("Reports", "SparkDigitalShelfV5");
        static readonly HashSet<string> ReviewedNames = new HashSet<string>(StringComparer.Ordinal)
        {
"Base_Cyan_Trim",
            "Base_Plinth",
            "Bay_Front_Indicator_1_1",
            "Bay_Front_Indicator_1_2",
            "Bay_Front_Indicator_1_3",
            "Bay_Front_Indicator_1_4",
            "Bay_Front_Indicator_1_5",
            "Bay_Front_Indicator_1_6",
            "Bay_Front_Indicator_2_1",
            "Bay_Front_Indicator_2_2",
            "Bay_Front_Indicator_2_3",
            "Bay_Front_Indicator_2_4",
            "Bay_Front_Indicator_2_5",
            "Bay_Front_Indicator_2_6",
            "Bay_Front_Indicator_3_1",
            "Bay_Front_Indicator_3_2",
            "Bay_Front_Indicator_3_3",
            "Bay_Front_Indicator_3_4",
            "Bay_Front_Indicator_3_5",
            "Bay_Front_Indicator_3_6",
            "Bay_Front_Indicator_4_1",
            "Bay_Front_Indicator_4_2",
            "Bay_Front_Indicator_4_3",
            "Bay_Front_Indicator_4_4",
            "Bay_Front_Indicator_4_5",
            "Bay_Front_Indicator_4_6",
            "Bay_Pad_1_1",
            "Bay_Pad_1_2",
            "Bay_Pad_1_3",
            "Bay_Pad_1_4",
            "Bay_Pad_1_5",
            "Bay_Pad_1_6",
            "Bay_Pad_2_1",
            "Bay_Pad_2_2",
            "Bay_Pad_2_3",
            "Bay_Pad_2_4",
            "Bay_Pad_2_5",
            "Bay_Pad_2_6",
            "Bay_Pad_3_1",
            "Bay_Pad_3_2",
            "Bay_Pad_3_3",
            "Bay_Pad_3_4",
            "Bay_Pad_3_5",
            "Bay_Pad_3_6",
            "Bay_Pad_4_1",
            "Bay_Pad_4_2",
            "Bay_Pad_4_3",
            "Bay_Pad_4_4",
            "Bay_Pad_4_5",
            "Bay_Pad_4_6",
            "Bay_Rear_Light_1_1",
            "Bay_Rear_Light_1_2",
            "Bay_Rear_Light_1_3",
            "Bay_Rear_Light_1_4",
            "Bay_Rear_Light_1_5",
            "Bay_Rear_Light_1_6",
            "Bay_Rear_Light_2_1",
            "Bay_Rear_Light_2_2",
            "Bay_Rear_Light_2_3",
            "Bay_Rear_Light_2_4",
            "Bay_Rear_Light_2_5",
            "Bay_Rear_Light_2_6",
            "Bay_Rear_Light_3_1",
            "Bay_Rear_Light_3_2",
            "Bay_Rear_Light_3_3",
            "Bay_Rear_Light_3_4",
            "Bay_Rear_Light_3_5",
            "Bay_Rear_Light_3_6",
            "Bay_Rear_Light_4_1",
            "Bay_Rear_Light_4_2",
            "Bay_Rear_Light_4_3",
            "Bay_Rear_Light_4_4",
            "Bay_Rear_Light_4_5",
            "Bay_Rear_Light_4_6",
            "Category_Plaque_1",
            "Category_Plaque_2",
            "Category_Plaque_3",
            "Category_Plaque_4",
            "Category_Plaque_Bar_1",
            "Category_Plaque_Bar_2",
            "Category_Plaque_Bar_3",
            "Category_Plaque_Bar_4",
            "Column_Accent_-1",
            "Column_Accent_1",
            "Fastener_-2.0_0.38",
            "Fastener_-2.0_2.48",
            "Fastener_2.0_0.38",
            "Fastener_2.0_2.48",
            "Left_Column",
            "Logo_Signal_0",
            "Logo_Signal_1",
            "Logo_Signal_2",
            "Logo_Signal_3",
            "Logo_Signal_4",
            "ProjectSpark_Logo_Plate",
            "Rear_Backplate",
            "Right_Column",
            "Shelf_Deck_1",
            "Shelf_Deck_2",
            "Shelf_Deck_3",
            "Shelf_Deck_4",
            "Shelf_Deck_Light_1",
            "Shelf_Deck_Light_2",
            "Shelf_Deck_Light_3",
            "Shelf_Deck_Light_4",
            "Top_Crown",
            "Top_Cyan_Light"
        };
        sealed class Candidate
        {
            public MeshFilter filter;
            public MeshRenderer renderer;
            public readonly List<string> inbound = new List<string>();
        }
        static string PathOf(Transform t) { string p=t.name; while(t.parent){t=t.parent;p=t.name+"/"+p;} return p; }
        static List<T> All<T>(Scene scene) where T:Component
        { var list=new List<T>(); foreach(var root in scene.GetRootGameObjects()) list.AddRange(root.GetComponentsInChildren<T>(true)); return list; }
        static Scene RequireSavedScene()
        {
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.sceneCount!=1 || !scene.IsValid() || scene.path!=Main || scene.isDirty)
                throw new InvalidOperationException("Open only saved MainMenu in Edit Mode.");
            return scene;
        }
        static List<Candidate> Inspect(out Scene scene)
        {
            scene=RequireSavedScene();
            // Reuse the exact V4 scope and inventory checks, including all 279 references.
            SparkDigitalShelfV4Editor.Preview();
            var views=All<SparkDigitalShelfV4Presentation>(scene);
            if(views.Count!=1 || !views[0].isActiveAndEnabled || PathOf(views[0].transform)!="ProjectSpark_Gameplay/Component_Shelf")
                throw new InvalidOperationException("Expected one enabled V4 presentation on the reviewed shelf root.");
            var view=views[0];
            var bound=new HashSet<Renderer>();
            using(var so=new SerializedObject(view))
            {
                var a=so.FindProperty("decoration");
                if(a==null || !a.isArray) throw new InvalidOperationException("V4 renderer bindings missing.");
                for(int i=0;i<a.arraySize;i++)
                {
                    var r=a.GetArrayElementAtIndex(i).objectReferenceValue as Renderer;
                    string reason=null;
                    if(!r) reason="missing renderer";
                    else if(!r.transform.IsChildOf(view.transform)) reason="outside shelf root";
                    else if(r.GetComponentInParent<SparkShelfItem>(true)) reason="native stock renderer";
                    else if(r.GetComponent("TMP_SubMesh")) reason="transient TMP submesh";
                    else if(!bound.Add(r)) reason="duplicate renderer";
                    if(reason!=null) throw new InvalidOperationException("V4 decoration["+i+"]: "+reason+(r?" | "+PathOf(r.transform):"")+". Run V5 > 00 Repair V4 renderer bindings, save, retry.");
                }
            }
            var candidates=new List<Candidate>();
            var targets=new Dictionary<Object,Candidate>();
            var report=new List<string>{"V5 scene-only rack mesh retirement preview", "Native stock and slots retained. Prefab assets untouched.", "V4 bound renderers: "+bound.Count, "---"};
            var names=new HashSet<string>(StringComparer.Ordinal);
            foreach(Transform child in view.transform)
            {
                if(!ReviewedNames.Contains(child.name)) continue;
                if(!names.Add(child.name)) throw new InvalidOperationException("Duplicate reviewed rack child: "+child.name);
                var go=child.gameObject;
                var components=go.GetComponents<Component>();
                var filter=go.GetComponent<MeshFilter>(); var renderer=go.GetComponent<MeshRenderer>();
                if(child.childCount!=0 || components.Length!=3 || !filter || !renderer || !bound.Contains(renderer))
                { report.Add("KEEP (not pure leaf mesh): "+PathOf(child)); continue; }
                bool pure=true;
                foreach(var c in components) if(!c || (c!=child && c!=filter && c!=renderer)) pure=false;
                if(!pure || child.GetComponentInParent<SparkShelfItem>(true)) { report.Add("KEEP (non-decorative component): "+PathOf(child)); continue; }
                if(!filter.sharedMesh && renderer.sharedMaterials.Length==0 && !renderer.enabled)
                { report.Add("ALREADY RETIRED: "+PathOf(child)); continue; }
                var candidate=new Candidate{filter=filter,renderer=renderer}; candidates.Add(candidate);
                targets.Add(go,candidate); targets.Add(child,candidate); targets.Add(filter,candidate); targets.Add(renderer,candidate);
            }
            var all=All<Component>(scene);
            int missing=0; var scanErrors=new List<string>();
            try
            {
                for(int i=0;i<all.Count;i++)
                {
                    var c=all[i];
                    if(!c){missing++;continue;}
                    if(c is Transform || targets.ContainsKey(c)) continue; // hierarchy ownership, not external consumer
                    if(i%256==0 && EditorUtility.DisplayCancelableProgressBar("V5 rack reference scan",PathOf(c.transform),(float)i/Math.Max(1,all.Count)))
                        throw new OperationCanceledException("Reference scan cancelled. No scene changes made.");
                    try
                    {
                        using(var so=new SerializedObject(c))
                        {
                            var p=so.GetIterator(); int visited=0;
                            while(p.Next(true))
                            {
                                if(++visited>250000) throw new InvalidOperationException("Serialized property scan exceeded safety budget.");
                                if(p.propertyType!=SerializedPropertyType.ObjectReference) continue;
                                var obj=p.objectReferenceValue;
                                if(!obj || !targets.TryGetValue(obj,out var candidate)) continue;
                                // Existing V4 renderer mask is deliberately retained, and renderer is not destroyed.
                                if(c==view && obj==candidate.renderer && p.propertyPath.StartsWith("decoration.Array.data[",StringComparison.Ordinal)) continue;
                                candidate.inbound.Add(PathOf(c.transform)+" ["+c.GetType().Name+"] "+p.propertyPath);
                            }
                        }
                    }
                    catch(Exception ex) { scanErrors.Add(PathOf(c.transform)+" : "+ex.Message); }
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
            bool complete=missing==0 && scanErrors.Count==0;
            var approved=new List<Candidate>();
            foreach(var c in candidates)
            {
                if(complete && c.inbound.Count==0) { approved.Add(c);report.Add("APPROVED: "+PathOf(c.renderer.transform)); }
                else {report.Add("KEEP: "+PathOf(c.renderer.transform)+(complete?" | inbound refs":" | scan incomplete")); foreach(var hit in c.inbound) report.Add("  "+hit);}
            }
            report.Add("Missing components: "+missing); report.Add("Scan errors: "+scanErrors.Count); report.AddRange(scanErrors);
            report.Add("Approved mesh retirements: "+approved.Count+" / "+candidates.Count);
            report.Add("No GameObjects, Components, assets or native references deleted. No asset memory saving claimed.");
            Directory.CreateDirectory(ReportDir); File.WriteAllLines(Path.Combine(ReportDir,"RetirementPreview.txt"),report);
            Debug.Log("[DigitalShelfV5] Preview: "+approved.Count+" approved pure meshes; "+missing+" missing components; "+scanErrors.Count+" scan errors. See RetirementPreview.txt.",view);
            return approved;
        }
        [MenuItem(Menu+"01 Preview rack mesh retirement (Read Only)")]
        public static void Preview() { Inspect(out _); }
        [MenuItem(Menu+"02 Bake approved rack retirement (Undoable)")]
        public static void Bake()
        {
            var approved=Inspect(out var scene);
            if(approved.Count==0) { Debug.LogWarning("[DigitalShelfV5] No approved mesh retirements. Review preview; no scene changes.");return; }
            if(!EditorUtility.DisplayDialog("V5 scene-only rack retirement", "Review RetirementPreview.txt. Clear mesh/material references and disable "+approved.Count+" pure decorative renderers on MainMenu scene instances only. Native storage and prefab assets remain. A saved scene backup will be made. Proceed?", "Bake approved", "Cancel")) return;
            string backup=Path.Combine(ReportDir,"MainMenu_before_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+".unity.bak");
            File.Copy(scene.path,backup,false);
            Undo.IncrementCurrentGroup(); int group=Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("V5 rack mesh retirement");
            try
            {
                foreach(var c in approved)
                {
                    Undo.RecordObject(c.renderer,"Retire decorative renderer"); Undo.RecordObject(c.filter,"Retire decorative mesh");
                    c.renderer.enabled=false; c.renderer.sharedMaterials=Array.Empty<Material>(); c.filter.sharedMesh=null;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(c.renderer); PrefabUtility.RecordPrefabInstancePropertyModifications(c.filter);
                    EditorUtility.SetDirty(c.renderer); EditorUtility.SetDirty(c.filter);
                    if(c.renderer.enabled || c.filter.sharedMesh || c.renderer.sharedMaterials.Length!=0) throw new InvalidOperationException("Retirement verification failed: "+PathOf(c.renderer.transform));
                }
                Undo.CollapseUndoOperations(group); EditorSceneManager.MarkSceneDirty(scene);
            }
            catch { Undo.RevertAllDownToGroup(group); throw; }
            Debug.Log("[DigitalShelfV5] Baked "+approved.Count+" decorative mesh retirements. Backup: "+backup+". Review and manually save MainMenu.");
        }
        [MenuItem(Menu+"03 Capture live presentation status (Play Mode)")]
        public static void Capture()
        {
            if(!EditorApplication.isPlaying) throw new InvalidOperationException("Enter Play Mode first.");
            var lines=new List<string>{"V5 live presentation status", "Time: "+DateTime.UtcNow.ToString("O")}; int count=0;
            for(int i=0;i<SceneManager.sceneCount;i++)
            {
                var scene=SceneManager.GetSceneAt(i); if(!scene.isLoaded)continue;
                foreach(var view in All<SparkDigitalShelfV4Presentation>(scene))
                {
                    count++; lines.Add(PathOf(view.transform)+" | active="+view.isActiveAndEnabled+" | applied="+view.Applied+" | "+view.LastStatus);
                    using(var so=new SerializedObject(view))
                    {
                        var a=so.FindProperty("decoration"); int masked=0, unmasked=0, missing=0;
                        for(int j=0;j<a.arraySize;j++)
                        {
                            var r=a.GetArrayElementAtIndex(j).objectReferenceValue as Renderer;
                            if(!r){missing++;continue;}
                            if(r.forceRenderingOff || !r.enabled || !r.gameObject.activeInHierarchy)masked++;
                            else {unmasked++;lines.Add("UNMASKED: "+PathOf(r.transform));}
                        }
                        lines.Add("Rack masked/inactive="+masked+" unmasked="+unmasked+" missing="+missing);
                    }
                    foreach(var slot in view.GetComponentsInChildren<SparkShelfSlot>(true))
                    { var item=slot.Occupant; lines.Add("SLOT "+slot.SlotId+" digital="+slot.DigitalStoragePresentation+" item="+(item?item.ItemId+" hidden="+item.DigitalStorageHidden+" moving="+item.IsMoving:"none")); }
                }
                foreach(var t in All<Transform>(scene)) if(t.name=="Component_Shelf") lines.Add("SHELF ROOT: "+PathOf(t)+" | active="+t.gameObject.activeInHierarchy);
            }
            lines.Add("Presentation instances: "+count); Directory.CreateDirectory(ReportDir); File.WriteAllLines(Path.Combine(ReportDir,"LivePresentation.txt"),lines);
            Debug.Log("[DigitalShelfV5] Captured live presentation; "+count+" instances. See LivePresentation.txt.");
        }
    }
}
