using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectSpark.Gameplay;

namespace ProjectSpark.Gameplay.Shelf.Editor
{
    public static class SparkDigitalShelfV4Editor
    {
        const string Menu = "Tools/Project Spark/Digital Shelf V4/";
        static Scene RequireScene()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.sceneCount != 1 ||
                !scene.IsValid() || scene.isDirty || scene.path != "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity")
                throw new InvalidOperationException("Open only saved MainMenu in Edit Mode.");
            return scene;
        }
        static string PathOf(Transform t) { string p=t.name; while(t.parent){t=t.parent;p=t.name+"/"+p;}return p; }
        static List<T> All<T>(Scene scene) where T:Component
        { var list=new List<T>(); foreach(var root in scene.GetRootGameObjects()) list.AddRange(root.GetComponentsInChildren<T>(true)); return list; }
        static void Inspect(out Transform root,out SparkDigitalShelfV3Panel panel,out SparkShelfSlot[] slots,out Renderer[] decoration)
        {
            var scene=RequireScene(); root=null;
            foreach(var go in scene.GetRootGameObjects()) if(go.name=="ProjectSpark_Gameplay")
            { if(root) throw new InvalidOperationException("Duplicate gameplay root."); root=go.transform.Find("Component_Shelf"); }
            if(!root) throw new InvalidOperationException("Expected exact Component_Shelf hierarchy not found.");
            var panels=All<SparkDigitalShelfV3Panel>(scene);
            if(panels.Count!=1 || !panels[0].ReferencesValid || !panels[0].isActiveAndEnabled) throw new InvalidOperationException("V3 must be attached, active and validated first.");
            panel=panels[0];
            slots=root.GetComponentsInChildren<SparkShelfSlot>(true);
            var items=root.GetComponentsInChildren<SparkShelfItem>(true);
            if(slots.Length!=12 || items.Length!=9) throw new InvalidOperationException("Shelf inventory changed since audit. Refusing automatic migration.");
            var slotIds=new HashSet<string>(StringComparer.Ordinal);
            foreach(var s in slots) if(s.Kind!=SparkShelfSlotKind.Storage || !slotIds.Add(s.SlotId)) throw new InvalidOperationException("Unexpected slot kind or duplicate slot ID.");
            for(int row=1;row<=2;row++) for(int col=1;col<=6;col++)
                if(!slotIds.Contains($"Placement_{row:00}_{col:00}")) throw new InvalidOperationException("Storage slot IDs differ from audit.");
            var controllers=All<SparkLevelShelfController>(scene);
            if(controllers.Count!=1) throw new InvalidOperationException("Expected one level shelf controller.");
            var expected=new HashSet<SparkShelfItem>(items); int refs=0;
            using(var so=new SerializedObject(controllers[0]))
            {
                var configs=so.FindProperty("configurations"); if(configs==null) throw new InvalidOperationException("Configurations missing.");
                for(int i=0;i<configs.arraySize;i++)
                {
                    var available=configs.GetArrayElementAtIndex(i).FindPropertyRelative("availableItems");
                    if(available==null) throw new InvalidOperationException("Inventory array missing.");
                    for(int j=0;j<available.arraySize;j++)
                    { var item=available.GetArrayElementAtIndex(j).objectReferenceValue as SparkShelfItem; if(!item) continue; if(!expected.Contains(item)) throw new InvalidOperationException("Unexpected external level stock."); refs++; }
                }
            }
            if(refs!=279) throw new InvalidOperationException("Expected 279 native level inventory references, found "+refs+". Re-audit required.");
            var list=new List<Renderer>();
            foreach(var r in root.GetComponentsInChildren<Renderer>(true))
                if(!r.GetComponentInParent<SparkShelfItem>(true)) list.Add(r);
            decoration=list.ToArray();
            if(decoration.Length==0) throw new InvalidOperationException("No rack renderers found.");
            var folder=Path.Combine("Reports","SparkDigitalShelfV4"); Directory.CreateDirectory(folder);
            var lines=new List<string>{"Native items: 9", "Storage slots: 12", "Native level inventory references: 279", "Rack renderer candidates: "+decoration.Length, "Review every renderer below. No colliders, gameplay scripts or GameObjects are deleted.", "---"};
            foreach(var r in decoration) lines.Add(PathOf(r.transform)+" ["+r.GetType().Name+"]");
            foreach(var item in items) lines.Add("STOCK: "+PathOf(item.transform)+" | "+item.ItemId+" | "+item.StorageLabel);
            File.WriteAllLines(Path.Combine(folder,"PresentationPreview.txt"),lines);
            Debug.Log("[DigitalShelfV4] PREVIEW PASS: 9 stock / 12 slots / 279 native refs / "+decoration.Length+" renderer candidates. Review Reports/SparkDigitalShelfV4/PresentationPreview.txt");
        }
        [MenuItem(Menu+"01 Preview digital presentation (Read Only)")]
        public static void Preview() { Inspect(out _,out _,out _,out _); }
        [MenuItem(Menu+"02 Enable digital presentation (Undoable)")]
        public static void Enable()
        {
            Inspect(out var root,out var panel,out var slots,out var renderers);
            if(root.GetComponent<SparkDigitalShelfV4Presentation>()) throw new InvalidOperationException("Presentation already attached.");
            if(!EditorUtility.DisplayDialog("Enable digital shelf presentation", "Review PresentationPreview.txt first. Hide "+renderers.Length+" rack renderers and stored components during Play Mode. Native objects and colliders remain. No scene assets are deleted. Confirm backup and correct renderer scope.","Enable","Cancel"))return;
            var view=Undo.AddComponent<SparkDigitalShelfV4Presentation>(root.gameObject);
            Undo.RecordObject(view,"Bind digital storage presentation"); view.Configure(panel,slots,renderers);
            PrefabUtility.RecordPrefabInstancePropertyModifications(view); EditorUtility.SetDirty(view); EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            Debug.Log("[DigitalShelfV4] BAKED: review and save MainMenu, then test Play Mode.",view);
        }
        [MenuItem(Menu+"03 Remove digital presentation (Undoable)")]
        public static void Remove()
        {
            var scene=RequireScene(); var views=All<SparkDigitalShelfV4Presentation>(scene);
            if(views.Count!=1) throw new InvalidOperationException("Expected exactly one V4 presentation.");
            Undo.DestroyObjectImmediate(views[0]); EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[DigitalShelfV4] Removed presentation. Save MainMenu to restore original shelf visuals on next launch.");
        }
    }
}
