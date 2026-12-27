#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

namespace ProjectSpark.AdaptiveUI.Editor
{
    public sealed class SparkNativeWindowStudio : EditorWindow
    {
        public const string Menu="Tools/Project Spark/Universal Adaptive UI/V3 Native Runtime/";
        const string NewPrefabBase="Assets/ProjectSpark/UniversalAdaptiveUI/NativeV3/Generated/SparkNativeWindowHost_V33.prefab";
        static string PrefabPreference=>"Spark.NativeWindow.V33.Generated."+Application.dataPath;
        public static string PrefabPath=>EditorPrefs.GetString(PrefabPreference,NewPrefabBase);
        static bool operationQueued;
        static readonly Color Ink=new Color(.035f,.07f,.105f,.97f), Edge=new Color(.13f,.75f,.94f,.94f), Tile=new Color(.085f,.16f,.23f,1);
        static Font font;
        int poolSize=32;
        Vector2 scroll;

        public static void Open()=>GetWindow<SparkNativeWindowStudio>("SPARK Native UI V3");
        static RectTransform RectNode(string name,Transform p,Vector2 size,Vector2 pos)
        {
            var go=new GameObject(name,typeof(RectTransform));var r=(RectTransform)go.transform;
            r.SetParent(p,false);r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.sizeDelta=size;r.anchoredPosition=pos;return r;
        }
        static Image Paint(RectTransform r,Color color,bool hit)
        {var i=r.gameObject.AddComponent<Image>();i.color=color;i.raycastTarget=hit;return i;}
        static void Border(RectTransform r)
        {var o=r.gameObject.AddComponent<Outline>();o.effectColor=Edge;o.effectDistance=new Vector2(1,-1);}
        static Text Label(RectTransform r,string text,int size,Color color,TextAnchor align)
        {
            var t=r.gameObject.AddComponent<Text>();t.font=font;t.text=text;t.fontSize=size;t.color=color;t.alignment=align;
            t.raycastTarget=false;t.resizeTextForBestFit=true;t.resizeTextMinSize=10;t.resizeTextMaxSize=size;return t;
        }
        static Button Control(RectTransform parent,string name,string text,float x,float width,UnityAction action,out Text caption)
        {
            var r=RectNode(name,parent,new Vector2(width,40),new Vector2(x,0));
            // Unity uGUI Selectable.OnEnable must never execute while the pool is constructed.
            if(r.gameObject.activeInHierarchy)throw new InvalidOperationException("Button construction requires inactive prefab staging.");
            var i=Paint(r,Tile,true);
            var b=r.gameObject.AddComponent<Button>();b.targetGraphic=i;var c=b.colors;c.highlightedColor=new Color(.25f,.75f,.95f);c.pressedColor=new Color(.12f,.44f,.60f);c.disabledColor=new Color(.30f,.36f,.40f,.65f);b.colors=c;
            var nav=b.navigation;nav.mode=Navigation.Mode.None;b.navigation=nav;
            caption=Label(RectNode("Label",r,new Vector2(width-6,38),Vector2.zero),text,18,Color.white,TextAnchor.MiddleCenter);
            UnityEventTools.AddPersistentListener(b.onClick,action);return b;
        }
        static SparkNativeWindowSlot MakeSlot(Transform root,int n)
        {
            var r=RectNode("Window slot "+n.ToString("00"),root,Vector2.zero,Vector2.zero);
            r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
            var slot=r.gameObject.AddComponent<SparkNativeWindowSlot>();
            var h=RectNode("Command strip",r,new Vector2(478,52),Vector2.zero);h.gameObject.SetActive(false);Paint(h,Ink,false);Border(h);
            var drag=RectNode("Move and pinch",h,new Vector2(180,44),new Vector2(-144,0));Paint(drag,Tile,true);
            drag.gameObject.AddComponent<SparkNativeWindowGrip>().Configure(slot,false);
            var title=Label(RectNode("Title",drag,new Vector2(166,23),new Vector2(0,9)),"WINDOW",17,Color.white,TextAnchor.MiddleLeft);
            var status=Label(RectNode("Zoom",drag,new Vector2(166,16),new Vector2(0,-11)),"100%",13,Edge,TextAnchor.MiddleLeft);
            var minus=Control(h,"Zoom out","−",-32,42,slot.ZoomOut,out _);
            var plus=Control(h,"Zoom in","+",14,42,slot.ZoomIn,out _);
            var fold=Control(h,"Minimize","−",60,42,slot.ToggleMinimize,out var foldText);
            var max=Control(h,"Maximize","□",106,42,slot.ToggleMaximize,out var maxText);
            var reset=Control(h,"Reset","↺",152,42,slot.ResetLayout,out _);
            var lockB=Control(h,"Lock","LOCK",205,58,slot.ToggleLock,out var lockText);
            var grip=RectNode("Resize grip",r,new Vector2(54,54),Vector2.zero);Paint(grip,Ink,true);Border(grip);
            Label(RectNode("Glyph",grip,new Vector2(50,50),Vector2.zero),"↘",24,Edge,TextAnchor.MiddleCenter);
            grip.gameObject.AddComponent<SparkNativeWindowGrip>().Configure(slot,true);
            var neutral=RectNode("Neutral carrier",r,Vector2.zero,Vector2.zero);
            var group=neutral.gameObject.AddComponent<CanvasGroup>();neutral.gameObject.SetActive(false);
            slot.Configure(h,grip,neutral,group,title,status,minus,plus,fold,max,reset,lockB,foldText,maxText,lockText);
            h.gameObject.SetActive(false);grip.gameObject.SetActive(false);return slot;
        }
        // Check activeSelf through the hierarchy, independent of prefab asset activeInHierarchy semantics.
        public static bool AuthoredActive(Transform t,Transform root)
        {
            for(var current=t;current;current=current.parent)
            {
                if(!current.gameObject.activeSelf)return false;
                if(current==root)return true;
            }
            return false;
        }
        public static void ValidateBaked(GameObject prefab,int count)
        {
            if(!prefab)throw new InvalidOperationException("Missing generated host.");
            var host=prefab.GetComponent<SparkNativeWindowHost>();
            if(!host||!host.HasArrangeControl||host.Slots==null||host.Slots.Length!=count||
                host.Slots.Any(x=>!x||!x.IsConfigured))throw new InvalidOperationException("Generated pool references incomplete.");
            if(!prefab.activeSelf)throw new InvalidOperationException("Host root must be active; only controls start inactive.");
            var buttons=prefab.GetComponentsInChildren<Button>(true);
            if(buttons.Length!=count*6+1)throw new InvalidOperationException("Unexpected generated Button count: "+buttons.Length);
            if(buttons.Any(x=>AuthoredActive(x.transform,prefab.transform)))throw new InvalidOperationException("Generated Button must start inactive.");
            if(buttons.Any(x=>x.onClick.GetPersistentEventCount()!=1||!x.onClick.GetPersistentTarget(0)||
                string.IsNullOrEmpty(x.onClick.GetPersistentMethodName(0))))throw new InvalidOperationException("Persistent Button action missing.");
            if(prefab.GetComponentsInChildren<UnityEngine.EventSystems.EventSystem>(true).Length!=0)
                throw new InvalidOperationException("Unexpected EventSystem.");
        }
        public static GameObject Bake(int count)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Bake in Edit Mode only.");
            count=Mathf.Clamp(count,8,64);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(NewPrefabBase));
            font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if(!font)throw new InvalidOperationException("Unity LegacyRuntime font unavailable.");
            // Never overwrite the existing/possibly damaged prefab; duplicate child names are irrelevant to a fresh asset.
            string path=AssetDatabase.GenerateUniqueAssetPath(NewPrefabBase);
            var preview=EditorSceneManager.NewPreviewScene();
            GameObject go=null;
            try
            {
                go=new GameObject("SPARK Native Window V3.3",typeof(RectTransform));
                go.SetActive(false);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,preview);
                var c=go.AddComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=450;
                var scaler=go.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
                go.AddComponent<GraphicRaycaster>();
                var host=go.AddComponent<SparkNativeWindowHost>();
                var slots=new SparkNativeWindowSlot[count];for(int i=0;i<count;i++)slots[i]=MakeSlot(go.transform,i+1);
                host.Configure(c,slots,SparkNativeWindowRoutes.Defaults());
                var arrange=Control((RectTransform)go.transform,"Arrange UI","ARRANGE UI",0,166,host.ToggleArrange,out var arrangeLabel);
                var ar=(RectTransform)arrange.transform;ar.anchoredPosition=new Vector2(0,-490);
                Border(ar);host.ConfigureArrange(arrange,arrangeLabel);
                // Every slot's strip is inactive; the runtime host alone reveals the arrange control.
                arrange.gameObject.SetActive(false);
                // Check child ancestry BEFORE activating the host; temporarily ignoring root inactivity.
                foreach(var button in go.GetComponentsInChildren<Button>(true))
                {
                    bool wouldActivate=true;
                    for(var t=button.transform;t&&t!=go.transform;t=t.parent)
                        if(!t.gameObject.activeSelf){wouldActivate=false;break;}
                    if(wouldActivate)throw new InvalidOperationException("Button would activate when staged root is enabled: "+button.name);
                }
                go.SetActive(true);ValidateBaked(go,count);
                var prefab=PrefabUtility.SaveAsPrefabAsset(go,path,out bool saved);
                if(!saved||!prefab)throw new InvalidOperationException("Fresh prefab save failed: "+path);
                var loaded=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                ValidateBaked(loaded,count);
                EditorPrefs.SetString(PrefabPreference,path);
                Debug.Log("[NativeWindow V3.3] Fresh inactive-control prefab verified: "+path,loaded);
                return loaded;
            }
            finally
            {
                if(go)DestroyImmediate(go);
                if(preview.IsValid())EditorSceneManager.ClosePreviewScene(preview);
            }
        }
        static void Queue(Action action)
        {
            if(operationQueued)return;
            operationQueued=true;
            EditorApplication.delayCall+=()=>
            {
                try{action();}
                catch(Exception ex){Debug.LogError("[NativeWindow V3.3] Operation stopped; existing host not intentionally overwritten.");Debug.LogException(ex);
                    EditorUtility.DisplayDialog("Native UI V3.3","Operation stopped. Check the first Console error and full stack trace. Existing prefab assets were not overwritten.","OK");}
                finally{operationQueued=false;}
            };
        }

        static void InstallDefault()=>Queue(()=>Install(32));
        static void Install(int count)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||PrefabStageUtility.GetCurrentPrefabStage()!=null){EditorUtility.DisplayDialog("Native UI","Exit Play Mode / Prefab Mode first.","OK");return;}
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(!scene.IsValid()||!scene.isLoaded||string.IsNullOrEmpty(scene.path)){EditorUtility.DisplayDialog("Native UI","Open and save the gameplay scene first.","OK");return;}
            var hosts=FindObjectsByType<SparkNativeWindowHost>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            if(hosts.Length>1||(hosts.Length==1&&(hosts[0].gameObject.scene!=scene||hosts[0].transform.parent!=null)))
            {EditorUtility.DisplayDialog("Native UI","Multiple hosts or a host outside the active scene root detected. Resolve this deliberately; no objects changed.","OK");return;}
            var old=hosts.Length==1?hosts[0]:null;
            string message=old?"Bake a NEW V3.3 prefab and safely replace the existing root host in "+scene.name+"? The old prefab asset stays untouched. Scene-host overrides will be replaced. Undo is available.":"Bake a NEW V3.3 prefab and install one host into "+scene.name+"?";
            if(!EditorUtility.DisplayDialog("Safe native UI upgrade",message,"Bake and upgrade","Cancel"))return;
            var prefab=Bake(count);
            // No scene destruction until a valid fresh prefab AND fresh scene instance exist.
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Upgrade Native UI to V3.3");
            GameObject instance=null;
            try
            {
                instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
                if(!instance)throw new InvalidOperationException("Fresh host instantiation failed.");
                Undo.RegisterCreatedObjectUndo(instance,"Install fresh SPARK Native UI host");
                ValidateBaked(instance,Mathf.Clamp(count,8,64));
                if(old)Undo.DestroyObjectImmediate(old.gameObject);
                EditorSceneManager.MarkSceneDirty(scene);Selection.activeGameObject=instance;
                Undo.CollapseUndoOperations(group);
                Debug.Log("[NativeWindow V3.3] Upgrade complete. Save the scene, run fixture tests, then test Play Mode.",instance);
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                if(instance)DestroyImmediate(instance);
                throw;
            }
        }

        static void Mark()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            var r=Selection.activeTransform as RectTransform;var reason=SparkNativeWindowSlot.Validate(r);
            if(reason!=null){EditorUtility.DisplayDialog("Not eligible",reason,"OK");return;}
            if(EditorUtility.IsPersistent(r)){EditorUtility.DisplayDialog("Prefab","Open Prefab Mode first.","OK");return;}
            if(r.GetComponent<SparkNativeWindowTarget>())return;
            if(!EditorUtility.DisplayDialog("Mark visual", "Register "+r.name+" as an independent floating visual? Do not mark both a parent and child.","Mark","Cancel"))return;
            var marker=Undo.AddComponent<SparkNativeWindowTarget>(r.gameObject);
            marker.Configure("manual-"+Guid.NewGuid().ToString("N"),r.name);
            EditorUtility.SetDirty(marker);PrefabUtility.RecordPrefabInstancePropertyModifications(marker);
            EditorSceneManager.MarkSceneDirty(r.gameObject.scene);
        }

        static void Remove()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            var h=Selection.activeGameObject?Selection.activeGameObject.GetComponent<SparkNativeWindowHost>():null;
            if(!h||EditorUtility.IsPersistent(h))return;
            if(EditorUtility.DisplayDialog("Remove V3","Remove only the selected scene host? Native objects and V1/V2 adapters remain.","Remove","Cancel")){var scene=h.gameObject.scene;Undo.DestroyObjectImmediate(h.gameObject);EditorSceneManager.MarkSceneDirty(scene);}
        }
        void OnInspectorUpdate(){if(EditorApplication.isPlaying)Repaint();}
        void OnGUI()
        {
            EditorGUILayout.LabelField("SPARK • NATIVE WINDOW RUNTIME V3.3",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Open MainMenu. SAFE BAKE + UPGRADE creates inactive controls in isolation, validates a fresh prefab, then swaps the old scene host with Undo. Existing prefab remains. Save and test; ARRANGE UI appears during gameplay.",MessageType.Info);
            poolSize=EditorGUILayout.IntSlider("Baked capacity",poolSize,8,64);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode||operationQueued))
            {
                if(GUILayout.Button("SAFE BAKE + UPGRADE HOST")){int count=poolSize;Queue(()=>Install(count));}
                if(GUILayout.Button("Mark selected floating visual"))Mark();
                if(GUILayout.Button("Run source / prefab fixture tests"))Queue(SparkNativeWindowTests.Run);
            }
            var host=FindFirstObjectByType<SparkNativeWindowHost>();
            if(!host){EditorGUILayout.HelpBox("No active V3 host.",MessageType.Warning);return;}
            EditorGUILayout.LabelField("Bound / chrome / overflow", host.BoundCount+" / "+host.VisibleCount+" / "+host.OverflowCount);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var slot in host.Slots??Array.Empty<SparkNativeWindowSlot>())if(slot&&slot.Bound)
            {using(new EditorGUILayout.HorizontalScope()){EditorGUILayout.LabelField(slot.Key,slot.ChromeVisible?"CONTROLS SHOWN":"CONTROLS HIDDEN");if(GUILayout.Button("Select root",GUILayout.Width(85))&&slot.Root)Selection.activeGameObject=slot.Root.gameObject;}}
            foreach(var pair in host.Status.OrderBy(x=>x.Key))EditorGUILayout.LabelField(pair.Key,pair.Value,EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
