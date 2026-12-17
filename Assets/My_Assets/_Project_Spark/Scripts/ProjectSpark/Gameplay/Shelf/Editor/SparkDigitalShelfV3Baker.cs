using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ProjectSpark.Gameplay.Shelf;
using ProjectSpark.Cameras;

namespace ProjectSpark.Gameplay.Shelf.Editor
{
    public static class SparkDigitalShelfV3Baker
    {
        private const string Menu="Tools/Project Spark/Digital Shelf V3/";
        private const string Folder="Assets/ProjectSpark/DigitalShelf/Generated";
        private const string Prefab=Folder+"/SparkDigitalShelfV3.prefab";
        private static readonly Color Bg=new Color32(6,17,28,248), Tile=new Color32(17,40,56,255), Accent=new Color32(32,101,126,255), TextColor=new Color32(231,250,255,255), Muted=new Color32(145,191,205,255);
        private static Font font;
        private static RectTransform Rect(string name,Transform parent,float x0,float y0,float x1,float y1)
        {
            var go=new GameObject(name,typeof(RectTransform));var rt=(RectTransform)go.transform;
            if(parent)rt.SetParent(parent,false);
            rt.anchorMin=new Vector2(x0,y0);rt.anchorMax=new Vector2(x1,y1);rt.offsetMin=Vector2.zero;rt.offsetMax=Vector2.zero;rt.localScale=Vector3.one;return rt;
        }
        private static Image Background(RectTransform rt,Color color,bool raycast=false){var image=rt.gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=raycast;return image;}
        private static Text Label(string name,Transform p,float x0,float y0,float x1,float y1,string value,int size,Color color,TextAnchor align=TextAnchor.MiddleLeft)
        {
            var rt=Rect(name,p,x0,y0,x1,y1);var t=rt.gameObject.AddComponent<Text>();t.font=font;t.text=value;t.fontSize=size;t.color=color;t.alignment=align;t.raycastTarget=false;t.resizeTextForBestFit=true;t.resizeTextMinSize=Mathf.Max(12,size-6);t.resizeTextMaxSize=size;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;return t;
        }
        private static Button Btn(string name,Transform p,float x0,float y0,float x1,float y1,string caption,out Text label,Color? color=null)
        {
            var rt=Rect(name,p,x0,y0,x1,y1);var im=Background(rt,color??Tile,true);var b=rt.gameObject.AddComponent<Button>();b.targetGraphic=im;var colors=b.colors;colors.highlightedColor=new Color32(176,237,255,255);colors.pressedColor=new Color32(107,195,220,255);colors.disabledColor=new Color32(100,118,128,140);b.colors=colors;
            var nav=b.navigation;nav.mode=Navigation.Mode.Automatic;b.navigation=nav;
            label=Label("Label",rt,.035f,.03f,.965f,.97f,caption,24,TextColor,TextAnchor.MiddleCenter);return b;
        }
        private static InputField Search(Transform p)
        {
            var rt=Rect("Search",p,.04f,.76f,.60f,.85f);var im=Background(rt,Tile,true);var input=rt.gameObject.AddComponent<InputField>();input.targetGraphic=im;
            var value=Label("Value",rt,.04f,.08f,.96f,.92f,"",24,TextColor);var hint=Label("Placeholder",rt,.04f,.08f,.96f,.92f,"Search component / value",24,Muted);
            input.textComponent=value;input.placeholder=hint;input.lineType=InputField.LineType.SingleLine;input.characterLimit=64;return input;
        }
        private static void EnsureFolder(){string current="Assets";foreach(string name in Folder.Substring(7).Split('/')){string next=current+"/"+name;if(!AssetDatabase.IsValidFolder(next))AssetDatabase.CreateFolder(current,name);current=next;}}
        [MenuItem(Menu+"01 Bake editable UI prefab")]
        public static void Bake()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode first.");
            if(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab)){Debug.Log("[SparkDigitalShelfV3] Prefab already exists. Preserving it: "+Prefab);return;}
            font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");if(!font)throw new InvalidOperationException("Unity built-in runtime font unavailable.");
            EnsureFolder();Scene preview=EditorSceneManager.NewPreviewScene();GameObject root=null;
            try
            {
                var rootRect=Rect("Spark Digital Shelf V3",null,0,0,1,1);root=rootRect.gameObject;SceneManager.MoveGameObjectToScene(root,preview);
                var canvas=root.AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=2500;
                var scaler=root.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1600,900);scaler.matchWidthOrHeight=.5f;root.AddComponent<GraphicRaycaster>();
                var safe=Rect("Safe Area",rootRect,0,0,1,1);
                var launch=Btn("Shelf launcher",safe,.18f,.945f,.255f,.993f,"SHELF",out var launchLabel,new Color32(9,39,54,255));
                launchLabel.fontSize=23; launchLabel.resizeTextMaxSize=23; launchLabel.resizeTextMinSize=16; launchLabel.fontStyle=FontStyle.Bold;
                Background(Rect("Cyan upper edge",launch.transform,.02f,.93f,.98f,.99f),new Color32(69,224,247,255));
                Background(Rect("Cyan lower edge",launch.transform,.02f,.01f,.98f,.07f),new Color32(24,132,160,255));
                var body=Rect("Digital inventory",safe,.15f,.13f,.85f,.92f);Background(body,Bg,true);
                var group=body.gameObject.AddComponent<CanvasGroup>();group.alpha=0;group.interactable=false;group.blocksRaycasts=false;
                Color edge=new Color32(35,190,217,255),dimEdge=new Color32(22,90,112,255);
                Background(Rect("Frame left",body,0,0,.003f,1),edge);
                Background(Rect("Frame right",body,.997f,0,1,1),edge);
                Background(Rect("Frame bottom",body,0,0,1,.004f),dimEdge);
                Background(Rect("Frame top",body,0,.996f,1,1),edge);
                Background(Rect("Header glass",body,.016f,.855f,.984f,.986f),new Color32(13,42,58,255));
                Background(Rect("Header accent",body,.02f,.966f,.98f,.973f),Accent);
                var heading=Label("Heading",body,.04f,.86f,.76f,.96f,"DIGITAL COMPONENT SHELF",34,TextColor);
                var close=Btn("Close",body,.86f,.87f,.96f,.95f,"X",out _);
                var input=Search(body);var filter=Btn("Category",body,.62f,.76f,.96f,.85f,"ALL TYPES",out var filterLabel,Accent);
                var tab=Btn("Stock tab",body,.04f,.705f,.36f,.752f,"OWNED STOCK",out var tabLabel,Accent);
                var cards=new SparkDigitalShelfV3Panel.Card[6];
                for(int i=0;i<6;i++)
                {
                    int col=i%2,row=i/2;float x=.04f+col*.47f,y=.57f-row*.145f;
                    var b=Btn("Reusable card "+(i+1),body,x,y,x+.45f,y+.125f,"",out var unused);
                    unused.gameObject.SetActive(false);
                    var t=Label("Value",b.transform,.21f,.47f,.955f,.95f,"Component",30,TextColor);
                    var sub=Label("State",b.transform,.21f,.05f,.955f,.47f,"Storage",19,Muted);
                    Background(Rect("Accent",b.transform,0,0,.012f,1),edge);
                    Background(Rect("Card upper edge",b.transform,.012f,.98f,1,1),dimEdge);
                    Background(Rect("Card lower edge",b.transform,.012f,0,1,.02f),dimEdge);
                    var icon=Background(Rect("Stock icon",b.transform,.025f,.13f,.19f,.87f),Color.white);icon.preserveAspect=true;icon.enabled=false;
                    cards[i]=new SparkDigitalShelfV3Panel.Card{button=b,title=t,subtitle=sub,icon=icon};
                }
                var prev=Btn("Previous",body,.04f,.185f,.13f,.26f,"<",out _);
                var next=Btn("Next",body,.87f,.185f,.96f,.26f,">",out _);
                var count=Label("Count",body,.15f,.185f,.85f,.26f,"0 items  |  1/1",24,Muted,TextAnchor.MiddleCenter);
                var detail=Label("Selected item",body,.04f,.115f,.96f,.18f,"No component selected",22,TextColor);
                var status=Label("Status",body,.04f,.06f,.96f,.115f,"Choose a component to begin.",19,Muted);
                // Bottom action strip sits just above the lower edge; dedicated text labels stay readable on landscape phones.
                var actions=Rect("Actions",safe,.15f,.025f,.85f,.12f); // must be inside the panel hierarchy to hide with it
                actions.SetParent(body,false);actions.anchorMin=new Vector2(0,-.12f);actions.anchorMax=new Vector2(1,-.015f);actions.offsetMin=actions.offsetMax=Vector2.zero;
                Background(actions,Bg,true);
                var back=Btn("Back",actions,.015f,.10f,.18f,.90f,"BACK",out _);
                var ret=Btn("Return",actions,.195f,.10f,.55f,.90f,"RETURN TO STORAGE",out var retLabel);
                var physical=Btn("Real slot",actions,.565f,.10f,.985f,.90f,"TAP REAL SLOT",out var physicalLabel,Accent);
                var panel=root.AddComponent<SparkDigitalShelfV3Panel>();panel.ConfigureView(safe,body.gameObject,launch,close,filter,prev,next,ret,physical,back,input,heading,filterLabel,count,status,detail,retLabel,physicalLabel,cards);
                panel.ConfigureStock(null,tab,tabLabel);panel.ConfigureTransition(null,group,body);
                body.gameObject.SetActive(false);
                // Launcher stays outside panel; can toggle during the transition.
                if(!panel.ViewValid)throw new InvalidOperationException("Baked view is incomplete.");
                var saved=PrefabUtility.SaveAsPrefabAsset(root,Prefab,out bool ok);if(!ok||!saved)throw new InvalidOperationException("Prefab save failed.");
                if(!saved.GetComponent<SparkDigitalShelfV3Panel>().ViewValid)throw new InvalidOperationException("Saved prefab reference verification failed.");
                AssetDatabase.SaveAssets();Debug.Log("[SparkDigitalShelfV3] BAKE PASS: "+Prefab+" (6 cards, no runtime hierarchy creation)");
            }
            finally {if(root)UnityEngine.Object.DestroyImmediate(root);EditorSceneManager.ClosePreviewScene(preview);}
        }
        private static List<T> InScene<T>(Scene scene) where T:Component {var result=new List<T>();foreach(var root in scene.GetRootGameObjects())result.AddRange(root.GetComponentsInChildren<T>(true));return result;}
        [MenuItem(Menu+"02 Attach to open MainMenu (Undoable)")]
        public static void Attach()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode first.");
            Scene scene=SceneManager.GetActiveScene();if(scene.name!="MainMenu" || string.IsNullOrEmpty(scene.path))throw new InvalidOperationException("Open saved MainMenu first.");
            foreach(var m in InScene<MonoBehaviour>(scene)) if(m && (m.GetType().FullName=="ProjectSpark.Gameplay.Shelf.SparkDigitalShelfV2Panel" || m.GetType().FullName=="ProjectSpark.Gameplay.Shelf.SparkDigitalShelfPanel")) throw new InvalidOperationException("Earlier shelf UI detected. Remove its standalone UI instance after backup; this standalone V3 is for a fresh installation.");
            if(InScene<SparkDigitalShelfV3Panel>(scene).Count!=0)throw new InvalidOperationException("Digital Shelf already exists. No duplicate created.");
            var shelves=InScene<SparkObjectShelf>(scene);var manuals=InScene<SparkManualShelfPlacement>(scene);var levels=InScene<SparkLevelShelfController>(scene);
            if(shelves.Count!=1||manuals.Count!=1||levels.Count!=1)throw new InvalidOperationException($"Ambiguous bindings: shelf={shelves.Count}, manual={manuals.Count}, level={levels.Count}. Drag the prefab into MainMenu and assign the correct three references manually.");
            var rigs=InScene<SparkGameCameraRig>(scene);if(rigs.Count!=1)throw new InvalidOperationException("Expected exactly one native SparkGameCameraRig. Review scene binding.");
            var spawners=InScene<ProjectSpark.Gameplay.SparkPurchasedComponentSpawner>(scene);if(spawners.Count!=1)throw new InvalidOperationException("Expected one native purchased component spawner; assign manually only after review.");
            if(InScene<EventSystem>(scene).Count!=1)Debug.LogWarning("[SparkDigitalShelfV3] Confirm that one existing EventSystem is active during gameplay. No EventSystem is created by this tool.");
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);if(!asset)throw new InvalidOperationException("Bake prefab first.");
            if(!EditorUtility.DisplayDialog("Attach Digital Shelf","Add one V3 prefab instance. This is a fresh installation; existing native storage is retained. Review and save manually.","Attach","Cancel"))return;
            var go=(GameObject)PrefabUtility.InstantiatePrefab(asset,scene);Undo.RegisterCreatedObjectUndo(go,"Attach Digital Shelf");var panel=go.GetComponent<SparkDigitalShelfV3Panel>();Undo.RecordObject(panel,"Bind Digital Shelf");panel.ConfigureAuthorities(shelves[0],manuals[0],levels[0]);panel.ConfigureStock(spawners[0],null,null);panel.ConfigureTransition(rigs[0],null,null);PrefabUtility.RecordPrefabInstancePropertyModifications(panel);EditorSceneManager.MarkSceneDirty(scene);Selection.activeGameObject=go;Validate();
        }
        [MenuItem(Menu+"03 Validate scene bindings")]
        public static void Validate()
        {
            var panels=InScene<SparkDigitalShelfV3Panel>(SceneManager.GetActiveScene());if(panels.Count!=1||!panels[0].ReferencesValid)throw new InvalidOperationException("Expected one correctly bound Digital Shelf panel in active scene.");
            Debug.Log("[SparkDigitalShelfV3] BINDING PASS: one panel, native authorities and six serialized reusable cards. Save intentionally after review.",panels[0]);
        }
    }
}
