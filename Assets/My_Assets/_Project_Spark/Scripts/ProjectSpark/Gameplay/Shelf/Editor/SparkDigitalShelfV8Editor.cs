using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
namespace ProjectSpark.Gameplay.Shelf.Editor
{
    public static class SparkDigitalShelfV8Editor
    {
        const string Menu="Tools/Project Spark/Digital Shelf V8/";
        static readonly Color Accent=new Color32(23,86,110,255), Ink=new Color32(224,250,255,255);
        static SparkDigitalShelfV3Panel Inspect(out Scene scene,out RectTransform body,out RectTransform actions,out Image header,out Text heading)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode first.");
            scene=SceneManager.GetActiveScene();if(SceneManager.sceneCount!=1||scene.name!="MainMenu"||string.IsNullOrEmpty(scene.path)||scene.isDirty)throw new InvalidOperationException("Open only saved MainMenu in Edit Mode.");
            var panels=new List<SparkDigitalShelfV3Panel>();foreach(var root in scene.GetRootGameObjects())panels.AddRange(root.GetComponentsInChildren<SparkDigitalShelfV3Panel>(true));
            if(panels.Count!=1||!panels[0].ReferencesValid)throw new InvalidOperationException("Expected one valid native Digital Shelf panel.");
            var p=panels[0];var so=new SerializedObject(p);body=so.FindProperty("bodyRect").objectReferenceValue as RectTransform;
            var safe=so.FindProperty("safeArea").objectReferenceValue as RectTransform;heading=so.FindProperty("heading").objectReferenceValue as Text;
            var ret=so.FindProperty("returnButton").objectReferenceValue as Button;
            if(!body||!safe||body.parent!=safe||!heading||!heading.font||heading.transform.parent!=body||!ret||ret.transform.parent.parent!=body)throw new InvalidOperationException("Unexpected shelf hierarchy; no edits made.");
            actions=ret.transform.parent as RectTransform;var h=body.Find("Header glass");header=h?h.GetComponent<Image>():null;
            if(!actions||!header||!body.Find("Close"))throw new InvalidOperationException("Expected original header, close and action strip.");
            if(so.FindProperty("liveStyleLayout").boolValue||body.Find("V8 Layout Menu"))throw new InvalidOperationException("V8 already baked or partially configured. Review instead of rebaking.");
            if(Mathf.Abs(actions.anchorMin.y+.12f)>.001f||Mathf.Abs(actions.anchorMax.y+.015f)>.001f||actions.offsetMin.sqrMagnitude>.01f||actions.offsetMax.sqrMagnitude>.01f)throw new InvalidOperationException("Action strip differs from known V3/V7 geometry. No edits made.");
            return p;
        }
        static void SetRect(RectTransform r,Vector2 min,Vector2 max)
        {Undo.RecordObject(r,"Shelf V8 layout");r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;PrefabUtility.RecordPrefabInstancePropertyModifications(r);EditorUtility.SetDirty(r);}
        static RectTransform NewRect(string n,Transform parent,Vector2 min,Vector2 max)
        {var go=new GameObject(n,typeof(RectTransform));Undo.RegisterCreatedObjectUndo(go,"Shelf V8 controls");var r=(RectTransform)go.transform;r.SetParent(parent,false);r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;r.localScale=Vector3.one;return r;}
        static Text Label(string n,Transform parent,Vector2 min,Vector2 max,string value,Font font,int size=20)
        {var r=NewRect(n,parent,min,max);var t=Undo.AddComponent<Text>(r.gameObject);t.font=font;t.text=value;t.fontSize=size;t.resizeTextForBestFit=true;t.resizeTextMinSize=12;t.resizeTextMaxSize=size;t.color=Ink;t.alignment=TextAnchor.MiddleCenter;t.raycastTarget=false;return t;}
        static Button Btn(string n,Transform parent,Vector2 min,Vector2 max,string value,Font font,UnityAction act)
        {var r=NewRect(n,parent,min,max);var im=Undo.AddComponent<Image>(r.gameObject);im.color=Accent;im.raycastTarget=true;var b=Undo.AddComponent<Button>(r.gameObject);b.targetGraphic=im;var nav=b.navigation;nav.mode=Navigation.Mode.None;b.navigation=nav;UnityEventTools.AddPersistentListener(b.onClick,act);Label("Label",r,Vector2.zero,Vector2.one,value,font);return b;}
        static void Row(Transform p,float y,string title,Font f,UnityAction minus,UnityAction plus)
        {Label(title,p,new Vector2(.07f,y),new Vector2(.55f,y+.105f),title,f);Btn(title+" minus",p,new Vector2(.58f,y),new Vector2(.73f,y+.105f),"−",f,minus);Btn(title+" plus",p,new Vector2(.77f,y),new Vector2(.92f,y+.105f),"+",f,plus);}
        [MenuItem(Menu+"01 Preview (Read Only)")]
        public static void Preview(){var p=Inspect(out _,out _,out _,out _,out _);Debug.Log("[DigitalShelfV8] PREVIEW PASS. Existing panel, inventory references and action strip match. V7 controls may be present or absent.",p);}
        [MenuItem(Menu+"02 Bake Spark Live style window (Undoable)")]
        public static void Bake()
        {
            var p=Inspect(out var scene,out var body,out var actions,out var header,out var heading);var f=heading.font;
            if(!EditorUtility.DisplayDialog("Digital Shelf V8","Upgrade the existing shelf UI only. Move action strip inside the panel; add layout settings and eight grips. Native inventory stays untouched. A scene backup will be created.","Bake","Cancel"))return;
            var dir=Path.Combine("Reports","SparkDigitalShelfV8");Directory.CreateDirectory(dir);var backup=Path.Combine(dir,"MainMenu_before_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+".unity.bak");File.Copy(scene.path,backup,false);
            Undo.IncrementCurrentGroup();int g=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Bake Spark Live style Digital Shelf");
            try
            {
                for(int i=0;i<body.childCount;i++)
                {
                    var r=body.GetChild(i) as RectTransform;if(!r||r==actions||r.name.StartsWith("Frame ",StringComparison.Ordinal))continue;
                    if(r.name=="V7 Fit"||r.name=="V7 Resize Grip"){Undo.RecordObject(r.gameObject,"Disable legacy controls");r.gameObject.SetActive(false);PrefabUtility.RecordPrefabInstancePropertyModifications(r.gameObject);continue;}
                    var lo=r.anchorMin;var hi=r.anchorMax;lo.y=.14f+.86f*lo.y;hi.y=.14f+.86f*hi.y;SetRect(r,lo,hi);
                }
                SetRect(actions,new Vector2(.04f,.025f),new Vector2(.96f,.125f));
                SetRect(heading.rectTransform,new Vector2(.04f,.88f),new Vector2(.61f,.965f));
                SetRect((RectTransform)body.Find("Close"),new Vector2(.90f,.88f),new Vector2(.96f,.965f));
                Undo.RecordObject(header,"Enable title drag");header.raycastTarget=true;PrefabUtility.RecordPrefabInstancePropertyModifications(header);
                var mover=header.GetComponent<SparkDigitalShelfWindowHandle>();if(!mover)mover=Undo.AddComponent<SparkDigitalShelfWindowHandle>(header.gameObject);Undo.RecordObject(mover,"Set drag mode");mover.Configure(p,0,0);PrefabUtility.RecordPrefabInstancePropertyModifications(mover);
                Btn("V8 Layout",body,new Vector2(.62f,.88f),new Vector2(.77f,.965f),"LAYOUT",f,p.ToggleLayoutMenu);
                Btn("V8 Fit",body,new Vector2(.78f,.88f),new Vector2(.89f,.965f),"FIT",f,p.FitWindow);
                var menu=NewRect("V8 Layout Menu",body,new Vector2(.13f,.15f),new Vector2(.87f,.87f));var bg=Undo.AddComponent<Image>(menu.gameObject);bg.color=new Color32(9,30,43,255);bg.raycastTarget=true;
                Label("Title",menu,new Vector2(.04f,.88f),new Vector2(.96f,.98f),"SHELF WINDOW LAYOUT",f,24);
                var readout=Label("Readout",menu,new Vector2(.04f,.72f),new Vector2(.96f,.88f),"Layout",f,20);
                Row(menu,.60f,"UI SCALE",f,p.ScaleLess,p.ScaleMore);Row(menu,.48f,"WIDTH",f,p.WidthLess,p.WidthMore);Row(menu,.36f,"HEIGHT",f,p.HeightLess,p.HeightMore);Row(menu,.24f,"OPACITY",f,p.OpacityLess,p.OpacityMore);
                Btn("Snap",menu,new Vector2(.05f,.12f),new Vector2(.47f,.22f),"SNAP",f,p.ToggleLayoutSnap);Btn("Lock",menu,new Vector2(.53f,.12f),new Vector2(.95f,.22f),"LOCK / UNLOCK",f,p.ToggleLayoutLock);
                Btn("Reset",menu,new Vector2(.05f,.01f),new Vector2(.47f,.10f),"RESET",f,p.ResetWindow);Btn("Done",menu,new Vector2(.53f,.01f),new Vector2(.95f,.10f),"DONE",f,p.ToggleLayoutMenu);
                menu.gameObject.SetActive(false);
                for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++)
                {
                    if(x==0&&y==0)continue;var a=new Vector2((x+1)*.5f,(y+1)*.5f);var r=NewRect("V8 Grip "+x+" "+y,body,a,a);r.pivot=a;r.anchoredPosition=Vector2.zero;r.sizeDelta=new Vector2(x==0?64:22,y==0?64:22);
                    var im=Undo.AddComponent<Image>(r.gameObject);im.color=new Color32(67,207,232,(byte)(x!=0&&y!=0?175:60));im.raycastTarget=true;var grip=Undo.AddComponent<SparkDigitalShelfWindowHandle>(r.gameObject);grip.Configure(p,x,y);
                }
                Undo.RecordObject(p,"Bind V8 settings");p.ConfigureLiveWindow(menu.gameObject,readout);PrefabUtility.RecordPrefabInstancePropertyModifications(p);EditorUtility.SetDirty(p);
                if(!p.ReferencesValid)throw new InvalidOperationException("Existing shelf references failed after bake.");
                Undo.CollapseUndoOperations(g);EditorSceneManager.MarkSceneDirty(scene);Debug.Log("[DigitalShelfV8] BAKE PASS: title drag, 8 grips, fit, layout settings, internal action strip. Backup: "+backup+". Save MainMenu.",p);
            }
            catch{Undo.RevertAllDownToGroup(g);throw;}
        }
    }
}
