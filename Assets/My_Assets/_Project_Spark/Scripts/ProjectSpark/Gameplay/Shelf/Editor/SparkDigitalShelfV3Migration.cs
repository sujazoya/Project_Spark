using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace ProjectSpark.Gameplay.Shelf.Editor
{
    // Read-only inbound reference audit; does not claim to find code-driven references.
    public static class SparkDigitalShelfV3Migration
    {
        private const string Menu="Tools/Project Spark/Digital Shelf V3/";
        private static string PathOf(Transform t){string path=t.name;while(t.parent){t=t.parent;path=t.name+"/"+path;}return path;}
        private static string Q(string s)=>"\""+(s??"").Replace("\"","\"\"")+"\"";
        private static string Describe(Object o)
        {if(o is Component c)return PathOf(c.transform)+" ["+c.GetType().Name+"]";if(o is GameObject g)return PathOf(g.transform);return o?o.name:"";}
        private static Scene RequireScene()
        {
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || scene.name!="MainMenu" || string.IsNullOrEmpty(scene.path) || scene.isDirty || SceneManager.sceneCount!=1)
                throw new InvalidOperationException("Open only the saved MainMenu scene in Edit Mode, save intentional changes, then retry.");
            return scene;
        }
        private static List<Component> Components(Scene scene)
        {var result=new List<Component>();foreach(var root in scene.GetRootGameObjects())result.AddRange(root.GetComponentsInChildren<Component>(true));return result;}
        private static Dictionary<int,string> Targets(GameObject root)
        {var result=new Dictionary<int,string>();foreach(var t in root.GetComponentsInChildren<Transform>(true)){result[t.gameObject.GetInstanceID()]=Describe(t.gameObject);foreach(var c in t.GetComponents<Component>())if(c)result[c.GetInstanceID()]=Describe(c);}return result;}
        private static void FindInbound(List<Component> sceneComponents,Dictionary<int,string> targets,List<string> rows,List<string> errors,bool excludeTargetSources=true)
        {
            foreach(var c in sceneComponents)
            {
                if(!c){errors.Add("Missing component; serialized references cannot be certified.");continue;}
                if(excludeTargetSources && targets.ContainsKey(c.GetInstanceID()))continue;
                try
                {
                    using(var so=new SerializedObject(c))
                    {
                        var prop=so.GetIterator();
                        while(prop.Next(true))
                        {
                            if(prop.propertyType!=SerializedPropertyType.ObjectReference)continue;
                            // Expected Transform hierarchy bookkeeping, not a gameplay reference.
                            if(prop.propertyPath=="m_GameObject")continue;
                            if(c is Transform && (prop.propertyPath=="m_Father"||prop.propertyPath.StartsWith("m_Children.Array.data[",StringComparison.Ordinal)))continue;
                            var value=prop.objectReferenceValue;
                            if(value && targets.TryGetValue(value.GetInstanceID(),out var target))rows.Add(Q(Describe(c))+","+Q(prop.propertyPath)+","+Q(target));
                        }
                    }
                }
                catch(Exception ex){errors.Add(Describe(c)+": "+ex.GetType().Name+" "+ex.Message);}
            }
        }
        [MenuItem(Menu+"04 Audit native shelf replacement (Read Only)")]
        public static void Audit()
        {
            var scene=RequireScene();var components=Components(scene);
            string folder=Path.Combine("Reports","SparkDigitalShelfV3",DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff"));Directory.CreateDirectory(folder);
            var items=new List<string>{"item_id,category,scene_path,preferred_storage,preferred_workstation,prefab_source"};
            var slots=new List<string>{"slot_id,kind,category,scene_path"};
            var refs=new List<string>{"source,property,target"};var errors=new List<string>();var targets=new Dictionary<int,string>();
            var shelfVisuals=new List<string>{"controller,property,visual"};
            int itemCount=0,slotCount=0,controllerCount=0;
            foreach(var c in components)
            {
                if(c is SparkShelfItem item)
                {
                    itemCount++;foreach(var pair in Targets(item.gameObject))targets[pair.Key]=pair.Value;
                    items.Add(string.Join(",",Q(item.ItemId),Q(item.Category.ToString()),Q(PathOf(item.transform)),Q(Describe(item.PreferredStorageSlot)),Q(Describe(item.PreferredWorkstationSlot)),Q(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(item.gameObject))));
                }
                else if(c is SparkShelfSlot slot)
                {
                    slotCount++;foreach(var pair in Targets(slot.gameObject))targets[pair.Key]=pair.Value;
                    slots.Add(string.Join(",",Q(slot.SlotId),Q(slot.Kind.ToString()),Q(slot.Category.ToString()),Q(PathOf(slot.transform))));
                }
                else if(c is SparkLevelShelfController level)
                {
                    controllerCount++;
                    using(var so=new SerializedObject(level))
                    {
                        var configurations=so.FindProperty("configurations");
                        if(configurations==null){errors.Add("Missing configurations property: "+Describe(level));continue;}
                        var prop=configurations.Copy();var end=prop.GetEndProperty();
                        while(prop.Next(true)&&!SerializedProperty.EqualContents(prop,end))
                        {
                            if(prop.propertyType!=SerializedPropertyType.ObjectReference || !prop.propertyPath.Contains(".shelfVisuals.Array.data["))continue;
                            if(prop.objectReferenceValue is GameObject visual)
                            {
                                shelfVisuals.Add(Q(Describe(level))+","+Q(prop.propertyPath)+","+Q(Describe(visual)));
                                foreach(var pair in Targets(visual))targets[pair.Key]=pair.Value;
                            }
                        }
                    }
                }
            }
            // A broad visual target may contain the controllers; the source inventory below remains independent.
            FindInbound(components,targets,refs,errors,false);
            File.WriteAllLines(Path.Combine(folder,"Native_Items.csv"),items,Encoding.UTF8);
            File.WriteAllLines(Path.Combine(folder,"Native_Slots.csv"),slots,Encoding.UTF8);
            File.WriteAllLines(Path.Combine(folder,"Shelf_Visuals.csv"),shelfVisuals,Encoding.UTF8);
            File.WriteAllLines(Path.Combine(folder,"Inbound_References.csv"),refs,Encoding.UTF8);
            File.WriteAllLines(Path.Combine(folder,"Errors.txt"),errors,Encoding.UTF8);
            File.WriteAllText(Path.Combine(folder,"Summary.txt"),$"scene={scene.path}\nitems={itemCount}\nslots={slotCount}\nlevel_controllers={controllerCount}\nscene_reference_leads={refs.Count-1}\nerrors={errors.Count}\nNo assets changed. References among targeted subtrees may be included; runtime code, string/animation paths, prefab assets, ScriptableObjects and other scenes are not exhaustively inspected. Not a deletion authorization.\n");
            Debug.Log("[SparkDigitalShelfV3] AUDIT COMPLETE: "+Path.GetFullPath(folder));
        }
        [MenuItem(Menu+"05 Retire selected standalone shelf decoration (Undoable)")]
        public static void RetireDecoration()
        {
            var scene=RequireScene();var go=Selection.activeGameObject;
            if(!go || go.scene!=scene || Selection.gameObjects.Length!=1 || PrefabUtility.IsPartOfPrefabInstance(go))throw new InvalidOperationException("Select one standalone non-prefab scene decoration object.");
            // Do not remove a root with functional scripts, physics, cameras, animation, lights, UI or slots.
            var all=go.GetComponentsInChildren<Component>(true);int renderers=0;
            foreach(var c in all)
            {
                if(!c || PrefabUtility.IsPartOfPrefabInstance(c) || !(c is Transform || c is MeshFilter || c is MeshRenderer))throw new InvalidOperationException("Blocked: functional or unknown component in selected subtree: "+(c?c.GetType().Name:"missing script"));
                if(c is MeshRenderer)renderers++;
            }
            if(renderers==0 || go.GetComponentInParent<SparkShelfItem>() || go.GetComponentInParent<SparkShelfSlot>())throw new InvalidOperationException("Not independent decorative geometry.");
            var refs=new List<string>();var errors=new List<string>();FindInbound(Components(scene),Targets(go),refs,errors);
            if(refs.Count!=0 || errors.Count!=0)throw new InvalidOperationException($"Blocked: {refs.Count} inbound serialized references, {errors.Count} scan errors. Run audit and review first.");
            if(!EditorUtility.DisplayDialog("Retire standalone decoration", "Remove ONLY the selected pure mesh decoration from the open scene. No asset files are deleted. Static serialized checks cannot rule out runtime name lookups or animation paths. Confirm you have a backup and that this object is purely decorative. Undo before saving if needed.","Remove selected decoration","Cancel"))return;
            Undo.DestroyObjectImmediate(go);EditorSceneManager.MarkSceneDirty(scene);Debug.Log("[SparkDigitalShelfV3] Decoration removed from open scene only. Review and save manually.");
        }
    }
}
