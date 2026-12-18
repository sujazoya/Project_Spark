using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ProjectSpark.Gameplay.Shelf.Editor
{
    public static class SparkDigitalShelfV7WindowEditor
    {
        private const string Menu="Tools/Project Spark/Digital Shelf V7/";
        private const string FitName="V7 Fit",GripName="V7 Resize Grip";
        private static SparkDigitalShelfV3Panel Inspect(out Scene scene,out RectTransform body,out Image header,out Text heading)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode first.");
            scene=SceneManager.GetActiveScene();
            if(SceneManager.sceneCount!=1||scene.name!="MainMenu"||string.IsNullOrEmpty(scene.path)||scene.isDirty)throw new InvalidOperationException("Open only MainMenu in Edit Mode, save intentional changes, then retry.");
            var panels=new List<SparkDigitalShelfV3Panel>();foreach(var root in scene.GetRootGameObjects())panels.AddRange(root.GetComponentsInChildren<SparkDigitalShelfV3Panel>(true));
            if(panels.Count!=1||!panels[0].ReferencesValid)throw new InvalidOperationException("Expected one valid V3/V5/V6 Digital Shelf instance.");
            var p=panels[0];var so=new SerializedObject(p);
            body=so.FindProperty("bodyRect").objectReferenceValue as RectTransform;
            var safe=so.FindProperty("safeArea").objectReferenceValue as RectTransform;
            heading=so.FindProperty("heading").objectReferenceValue as Text;
            var ret=so.FindProperty("returnButton").objectReferenceValue as Button;
            if(!body||!safe||body.parent!=safe||!heading||heading.transform.parent!=body||!heading.font||!ret||ret.transform.parent.parent!=body)throw new InvalidOperationException("Unexpected panel layout; no edits made.");
            var h=body.Find("Header glass");header=h?h.GetComponent<Image>():null;
            var actions=ret.transform.parent as RectTransform;
            if(!header||!actions||Mathf.Abs(actions.anchorMin.y+.12f)>.001f||Mathf.Abs(actions.anchorMax.y+.015f)>.001f||actions.offsetMin.sqrMagnitude>.01f||actions.offsetMax.sqrMagnitude>.01f)throw new InvalidOperationException("Header/action geometry differs from supported baked layout; no edits made.");
            return p;
        }
        [MenuItem(Menu+"01 Preview floating window (Read Only)")]
        public static void Preview()
        {
            var p=Inspect(out _,out var body,out var header,out _);
            Debug.Log("[DigitalShelfV7] PREVIEW PASS: existing safe-area window, native bindings and action strip. Header drag="+(header.GetComponent<SparkDigitalShelfWindowHandle>()!=null)+"; fit="+(body.Find(FitName)!=null)+"; resize="+(body.Find(GripName)!=null),p);
        }
        private static Image NewControl(string name,RectTransform body,Vector2 min,Vector2 max,Font font,string caption,Color color)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));Undo.RegisterCreatedObjectUndo(go,"Create shelf window control");
            var rt=(RectTransform)go.transform;rt.SetParent(body,false);rt.anchorMin=min;rt.anchorMax=max;rt.offsetMin=rt.offsetMax=Vector2.zero;rt.localScale=Vector3.one;
            var image=go.GetComponent<Image>();image.color=color;image.raycastTarget=true;
            var child=new GameObject("Label",typeof(RectTransform),typeof(CanvasRenderer),typeof(Text));Undo.RegisterCreatedObjectUndo(child,"Create window control label");
            var cr=(RectTransform)child.transform;cr.SetParent(rt,false);cr.anchorMin=Vector2.zero;cr.anchorMax=Vector2.one;cr.offsetMin=cr.offsetMax=Vector2.zero;
            var label=child.GetComponent<Text>();label.font=font;label.fontSize=20;label.resizeTextForBestFit=true;label.resizeTextMinSize=12;label.resizeTextMaxSize=20;label.alignment=TextAnchor.MiddleCenter;label.color=new Color32(224,250,255,255);label.text=caption;label.raycastTarget=false;
            return image;
        }
        [MenuItem(Menu+"02 Bake floating window controls (Undoable)")]
        public static void Bake()
        {
            var p=Inspect(out var scene,out var body,out var header,out var heading);
            var handles=body.GetComponentsInChildren<SparkDigitalShelfWindowHandle>(true);
            if(handles.Length!=0||body.Find(FitName)||body.Find(GripName))throw new InvalidOperationException("Existing or partial V7 controls detected; use Preview and review before editing.");
            if(!EditorUtility.DisplayDialog("Bake floating Digital Shelf","Add a header drag handle, FIT button and SIZE grip to the existing scene instance. Inventory and placement are unchanged. A scene backup is made; review and save manually.","Bake","Cancel"))return;
            var backupDir=Path.Combine("Reports","SparkDigitalShelfV7");Directory.CreateDirectory(backupDir);
            var backup=Path.Combine(backupDir,"MainMenu_before_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+".unity.bak");File.Copy(scene.path,backup,false);
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Bake Digital Shelf V7 window");
            try
            {
                Undo.RecordObject(header,"Enable header drag raycast");header.raycastTarget=true;PrefabUtility.RecordPrefabInstancePropertyModifications(header);
                var drag=Undo.AddComponent<SparkDigitalShelfWindowHandle>(header.gameObject);drag.Configure(p,false);EditorUtility.SetDirty(drag);PrefabUtility.RecordPrefabInstancePropertyModifications(drag);
                var fit=NewControl(FitName,body,new Vector2(.765f,.87f),new Vector2(.85f,.95f),heading.font,"FIT",new Color32(23,86,110,255));
                var b=Undo.AddComponent<Button>(fit.gameObject);b.targetGraphic=fit;var nav=b.navigation;nav.mode=Navigation.Mode.None;b.navigation=nav;
                UnityEventTools.AddPersistentListener(b.onClick,p.FitWindow);EditorUtility.SetDirty(b);
                var grip=NewControl(GripName,body,new Vector2(.86f,.009f),new Vector2(.985f,.058f),heading.font,"SIZE",new Color32(23,86,110,255));
                var resize=Undo.AddComponent<SparkDigitalShelfWindowHandle>(grip.gameObject);resize.Configure(p,true);EditorUtility.SetDirty(resize);
                Undo.CollapseUndoOperations(group);EditorSceneManager.MarkSceneDirty(scene);Selection.activeGameObject=p.gameObject;
                Debug.Log("[DigitalShelfV7] BAKE PASS: drag header; drag SIZE; FIT; double-tap header to reset. Scene backup: "+backup+". Review and save MainMenu.",p);
            }
            catch{Undo.RevertAllDownToGroup(group);throw;}
        }
    }
}
