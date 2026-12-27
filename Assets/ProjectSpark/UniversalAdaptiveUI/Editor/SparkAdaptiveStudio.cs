#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ProjectSpark.UIManagement;

namespace ProjectSpark.AdaptiveUI.Editor
{
    public static class SparkAdaptiveBaker
    {
        private static readonly string[] CandidateWords={"panel","window","drawer","whiteboard","tutorialhub","faultinspector","wiremanager","wirecontroller","shopquickaccess","objective","threemodetools","dashboard","nexus","telemetrycard"};
        private static readonly string[] UnsafeWords={"backdrop","loading","splash","blocker","modal","fullscreen","safearea","viewport","scrollcontent","smart switch","switch view","adaptivestudiobar","adaptiveresizegrip"};
        private static readonly HashSet<string> FunctionalNames=new HashSet<string>(StringComparer.Ordinal)
        {
            "wirecontroller","wiremanager","wiremanagerpanel","faultinspector","faultinspectorpanel",
            "shopquickaccess","whiteboardpanel","teachingwhiteboard","tutorialhubroot","tutorialhubpanel",
            "unifiedtutorialhubcard","sparkaiunifiedtutorialhubroot","sparkthreemodetools","toolspanel",
            "objectivepanel","objectivespanel","liveelectricaltelemetrycard","aiquestion","aiquestionpanel"
        };
        private static readonly HashSet<string> InternalNames=new HashSet<string>(StringComparer.Ordinal)
        {
            "bg","background","backgroundpanel","backplate","paneleffect","effectpanel","effects",
            "glow","glowpanel","shadow","shadowpanel","border","borderpanel","frame","framepanel",
            "header","headerpanel","footer","footerpanel","divider","separator","spacer","icon","iconpanel",
            "content","contentpanel","contentholder","scrollcontent","viewport","itemtemplate","rowtemplate",
            "buttonpanel","buttons","drawertoggle","mask","hitarea"
        };
        private static string NormalizeName(string name)
            =>new string((name??"").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
        private static bool IsProtectedLayer(SparkUIPanel panel)
            =>panel&&(panel.Layer==SparkUILayer.Modal||panel.Layer==SparkUILayer.Fullscreen||
                panel.Layer==SparkUILayer.Background||panel.Layer==SparkUILayer.System);
        private static bool DecorativeOrInternal(RectTransform r)
        {
            string n=NormalizeName(r.name);
            if(InternalNames.Contains(n)||n.EndsWith("paneleffect",StringComparison.Ordinal))return true;
            // Unity frequently nests an otherwise generic 'panel' or 'image' beneath a background.
            if((n=="panel"||n=="image"||n=="root"||n=="container")&&r.parent&&
                InternalNames.Contains(NormalizeName(r.parent.name)))return true;
            return false;
        }
        public static int RecommendationRank(RectTransform r)
        {
            if(!r)return 0;
            // Exact functional names outrank vague container terminology, never imply compatibility.
            if(r.GetComponent<SparkUIPanel>())return 100;
            string n=NormalizeName(r.name);
            if(n=="toolspanel"||n=="tutorialhubroot"||n=="sparkaiunifiedtutorialhubroot")return 45;
            if(FunctionalNames.Contains(n))return 80;
            return 0;
        }
        public static bool Candidate(RectTransform r)
        {
            if(!r)return false;
            if(r.GetComponent<SparkAdaptivePanel>()||r.GetComponent<SparkUIPanel>()||RecommendationRank(r)>0)return true;
            if(r.childCount==0)return false;
            string n=r.name.ToLowerInvariant().Replace(" ","").Replace("_","");
            return CandidateWords.Any(w=>n.Contains(w))||r.name.IndexOf("Panel",StringComparison.OrdinalIgnoreCase)>=0;
        }
        public static string Inspect(RectTransform r,bool allowPersistent=false)
        {
            if(!r)return "Missing";
            var installed=r.GetComponent<SparkAdaptivePanel>();
            if(installed)return installed.IsConfigured?"Installed":"Installed: incomplete refs (review)";
            if(EditorUtility.IsPersistent(r)&&!allowPersistent)return "Open Prefab Mode to edit";
            string name=r.name.ToLowerInvariant();
            string compactName=name.Replace(" ","").Replace("_","");
            if(UnsafeWords.Any(w=>name.Contains(w)||compactName.Contains(w.Replace(" ",""))))return "Protected/unsafe named container";
            if(DecorativeOrInternal(r))return "Decorative/internal container";
            if(NormalizeName(r.name).EndsWith("uiregistration",StringComparison.Ordinal))return "Native registration proxy";
            var panel=r.GetComponent<SparkUIPanel>();
            if(IsProtectedLayer(panel))return "Protected SparkUI layer";
            var canvas=r.GetComponentInParent<Canvas>(true);
            if(!canvas||!canvas.rootCanvas)return "No Canvas";
            if(canvas.rootCanvas.renderMode==RenderMode.WorldSpace)return "World-space monitor";
            if(canvas.rootCanvas.transform==r)return "Root Canvas";
            if(IsProtectedLayer(canvas.rootCanvas.GetComponent<SparkUIPanel>()))return "Inside protected SparkUI root Canvas";
            if(!canvas.GetComponent<GraphicRaycaster>())return "Canvas has no GraphicRaycaster";
            if(canvas.rootCanvas.renderMode==RenderMode.ScreenSpaceCamera&&!canvas.rootCanvas.worldCamera)
                return "Canvas UI camera missing";
            if(!(r.parent is RectTransform))return "No RectTransform parent";
            if(r.GetComponent<ScrollRect>()||r.GetComponent<Selectable>())return "Interactive control/scroll container";
            if(r.GetComponent<ContentSizeFitter>()||r.GetComponent<AspectRatioFitter>())return "Root driven by fitter";
            var parentLayout=r.parent.GetComponent<LayoutGroup>();
            var element=r.GetComponent<LayoutElement>();
            if(parentLayout&&parentLayout.enabled&&(!element||!element.ignoreLayout))return "Parent layout drives this root";
            for(Transform t=r; t&&t!=canvas.rootCanvas.transform; t=t.parent)
            {
                if(t!=r&&IsProtectedLayer(t.GetComponent<SparkUIPanel>()))return "Inside protected SparkUI layer";
                if(t.GetComponent<Animator>()||t.GetComponent<Animation>())return "Animation owner needs manual adapter";
                if(t.GetComponent<ScrollRect>()||t.GetComponent<Mask>()||t.GetComponent<RectMask2D>())
                    return "Masked/scrolling hierarchy";
                if(t!=r&&t.GetComponent<SparkAdaptivePanel>())return "Nested adaptive panel";
                foreach(var m in t.GetComponents<MonoBehaviour>())
                    if(m&&m.GetType().Name.StartsWith("SparkSmartSwitch",StringComparison.Ordinal))
                        return "Existing dedicated Smart Switch controls";
                if(Quaternion.Angle(t.localRotation,Quaternion.identity)>.01f||t.localScale.x<=0||t.localScale.y<=0)
                    return "Rotated or mirrored transform";
            }
            if(r.GetComponentInChildren<SparkAdaptivePanel>(true))return "Contains adaptive panel";
            if(r.GetComponentsInChildren<MonoBehaviour>(true).Any(m=>m&&m.GetType().Name.StartsWith("SparkSmartSwitch",StringComparison.Ordinal)))
                return "Contains dedicated Smart Switch controls";
            var root=canvas.rootCanvas.transform as RectTransform;
            if(r.rect.width<110||r.rect.height<55)return "Too small or unresolved";
            if(root&&root.rect.width>0&&root.rect.height>0&&
                r.rect.width>=root.rect.width*.88f&&r.rect.height>=root.rect.height*.88f)
                return "Near-fullscreen content";
            if(r.anchorMin.x<=.02f&&r.anchorMin.y<=.02f&&r.anchorMax.x>=.98f&&r.anchorMax.y>=.98f&&
                Mathf.Abs(r.sizeDelta.x)<40&&Mathf.Abs(r.sizeDelta.y)<40)return "Full-stretch owner";
            if(!r.GetComponentInChildren<Graphic>(true))return "No uGUI graphics";
            return "Ready";
        }
        private static RectTransform NewRect(string name,Transform parent,bool undo,params Type[] types)
        {
            var all=new List<Type>{typeof(RectTransform)};all.AddRange(types);
            var go=new GameObject(name,all.ToArray());go.layer=parent.gameObject.layer;
            go.transform.SetParent(parent,false);
            var rect=(RectTransform)go.transform;rect.localRotation=Quaternion.identity;rect.localScale=Vector3.one;
            if(undo)Undo.RegisterCreatedObjectUndo(go,"Bake adaptive UI chrome");return rect;
        }
        private static Text Label(Transform parent,string name,Font font,string text,int size,Color color,bool undo)
        {
            var rect=NewRect(name,parent,undo,typeof(Text));
            rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=new Vector2(2,2);rect.offsetMax=new Vector2(-2,-2);
            var t=rect.GetComponent<Text>();t.font=font;t.fontSize=size;t.fontStyle=FontStyle.Bold;
            t.alignment=TextAnchor.MiddleCenter;t.color=color;t.text=text;t.raycastTarget=false;
            t.resizeTextForBestFit=true;t.resizeTextMinSize=10;t.resizeTextMaxSize=size;
            return t;
        }
        private static RectTransform Slot(Transform bar,string name,float x,float width,bool undo,params Type[] components)
        {
            var rect=NewRect(name,bar,undo,components);
            rect.anchorMin=rect.anchorMax=new Vector2(0,.5f);rect.pivot=new Vector2(0,.5f);
            rect.anchoredPosition=new Vector2(x,0);rect.sizeDelta=new Vector2(width-2,SparkAdaptiveGeometry.ToolbarHeight-6);
            return rect;
        }
        private static Button MakeButton(Transform bar,string name,string label,float x,Font font,UnityAction callback,bool undo,out Text text)
        {
            var rect=Slot(bar,name,x,44,undo,typeof(Image),typeof(Button),typeof(Outline));
            var img=rect.GetComponent<Image>();img.color=new Color32(16,46,64,255);img.raycastTarget=true;
            var outline=rect.GetComponent<Outline>();outline.effectColor=new Color32(56,156,192,150);outline.effectDistance=new Vector2(1,1);
            var btn=rect.GetComponent<Button>();btn.targetGraphic=img;btn.transition=Selectable.Transition.ColorTint;
            var colours=btn.colors;colours.normalColor=Color.white;colours.highlightedColor=new Color32(170,240,255,255);
            colours.pressedColor=new Color32(85,186,212,255);colours.disabledColor=new Color32(90,102,114,105);btn.colors=colours;
            btn.navigation=new Navigation{mode=Navigation.Mode.None};
            text=Label(rect,"Glyph",font,label,label.Length>2?12:23,new Color32(169,239,255,255),undo);
            UnityEventTools.AddPersistentListener(btn.onClick,callback);
            return btn;
        }
        public static SparkAdaptivePanel Bake(RectTransform root,bool undo=true,bool persist=true)
        {
            var existing=root?root.GetComponent<SparkAdaptivePanel>():null;
            if(existing)
            {if(!existing.IsConfigured)throw new InvalidOperationException("Incomplete existing adapter; inspect or remove it first.");return existing;}
            string status=Inspect(root,!undo);
            if(status!="Ready")throw new InvalidOperationException(root.name+": "+status);
            if(root.Find("AdaptiveStudioBar")||root.Find("AdaptiveResizeGrip"))
                throw new InvalidOperationException("Existing unbound chrome; review before baking.");
            Font font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if(!font)throw new InvalidOperationException("Unity UI font unavailable.");
            var panel=undo?Undo.AddComponent<SparkAdaptivePanel>(root.gameObject):root.gameObject.AddComponent<SparkAdaptivePanel>();
            var bar=NewRect("AdaptiveStudioBar",root,undo,typeof(Image),typeof(Outline),typeof(LayoutElement));
            bar.GetComponent<LayoutElement>().ignoreLayout=true;
            bar.anchorMin=bar.anchorMax=new Vector2(.5f,1);bar.pivot=new Vector2(.5f,0);
            bar.sizeDelta=new Vector2(SparkAdaptiveGeometry.ToolbarWidth,SparkAdaptiveGeometry.ToolbarHeight);
            bar.anchoredPosition=new Vector2(0,SparkAdaptiveGeometry.ToolbarGap);
            var bg=bar.GetComponent<Image>();bg.color=new Color32(8,23,37,250);bg.raycastTarget=false;
            var border=bar.GetComponent<Outline>();border.effectColor=new Color32(72,190,222,200);border.effectDistance=new Vector2(1,1);
            var move=Slot(bar,"Move and Pinch",2,86,undo,typeof(Image),typeof(SparkAdaptiveGrip));
            var moveImage=move.GetComponent<Image>();moveImage.color=new Color32(10,37,55,248);moveImage.raycastTarget=true;
            var moveGrip=move.GetComponent<SparkAdaptiveGrip>();moveGrip.Configure(panel,false,moveImage);
            // Single hit area: first pointer drags; second pointer on this same grip pinches.
            var moveIcon=Label(move,"Move icon",font,"≡",25,new Color32(97,222,252,255),undo);
            moveIcon.rectTransform.anchorMax=new Vector2(.34f,1);
            var zoomLabel=Label(move,"Zoom readout",font,"100%",14,new Color32(210,248,255,255),undo);
            zoomLabel.rectTransform.anchorMin=new Vector2(.34f,0);
            float x=88;
            var minus=MakeButton(bar,"Zoom Out","−",x,font,panel.ZoomOut,undo,out _);x+=44;
            var plus=MakeButton(bar,"Zoom In","+",x,font,panel.ZoomIn,undo,out _);x+=44;
            var dock=MakeButton(bar,"Dock","DOCK",x,font,panel.DockNearest,undo,out _);x+=44;
            var reset=MakeButton(bar,"Reset","RST",x,font,panel.ResetLayout,undo,out _);x+=44;
            var lockButton=MakeButton(bar,"Lock","LOCK",x,font,panel.ToggleLock,undo,out Text lockLabel);x+=44;
            var fold=MakeButton(bar,"Fold","−",x,font,panel.ToggleFold,undo,out Text foldLabel);
            fold.interactable=false; // requires reviewed optional body CanvasGroup configuration
            var resize=NewRect("AdaptiveResizeGrip",root,undo,typeof(Image),typeof(Outline),typeof(LayoutElement),typeof(SparkAdaptiveGrip));
            resize.GetComponent<LayoutElement>().ignoreLayout=true;
            resize.anchorMin=resize.anchorMax=new Vector2(1,0);resize.pivot=new Vector2(1,1);
            resize.sizeDelta=new Vector2(56,SparkAdaptiveGeometry.ResizeHeight);
            resize.anchoredPosition=new Vector2(0,-SparkAdaptiveGeometry.ResizeGap);
            var im=resize.GetComponent<Image>();im.color=new Color32(10,37,55,248);im.raycastTarget=true;
            var ob=resize.GetComponent<Outline>();ob.effectColor=new Color32(72,190,222,190);ob.effectDistance=new Vector2(1,1);
            Label(resize,"Resize glyph",font,"↘",26,new Color32(110,226,251,255),undo);
            var resizeGrip=resize.GetComponent<SparkAdaptiveGrip>();resizeGrip.Configure(panel,true,im);
            if(undo)Undo.RecordObject(panel,"Bind adaptive UI");
            panel.Configure(Guid.NewGuid().ToString("N"),bar,moveGrip,resizeGrip,minus,plus,reset,lockButton,dock,fold,
                zoomLabel,lockLabel,foldLabel,persist);
            if(undo)
            {
                EditorUtility.SetDirty(panel);
                PrefabUtility.RecordPrefabInstancePropertyModifications(panel);
                if(root.gameObject.scene.IsValid())EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            }
            return panel;
        }
        public static bool Remove(SparkAdaptivePanel panel)
        {
            if(!panel||EditorUtility.IsPersistent(panel))return false;
            var bar=panel.Toolbar;var resize=panel.ResizeGrip;
            if(!bar||bar.parent!=panel.transform||!resize||resize.Owner!=panel||resize.transform.parent!=panel.transform)
                throw new InvalidOperationException("Unknown or incomplete chrome ownership; remove manually.");
            var scene=panel.gameObject.scene;
            Undo.DestroyObjectImmediate(bar.gameObject);Undo.DestroyObjectImmediate(resize.gameObject);Undo.DestroyObjectImmediate(panel);
            EditorSceneManager.MarkSceneDirty(scene);return true;
        }
    }

    public sealed class SparkAdaptiveStudio : EditorWindow
    {
        private sealed class Row
        {
            public RectTransform target;public string path,origin,status;public bool selected,recommended;
        }
        private readonly List<Row> rows=new List<Row>();
        private readonly HashSet<int> seenRows=new HashSet<int>();
        private Vector2 scroll,planScroll;
        private string filter="";
        private bool showExcluded=true,showPlan=true,previewApplied;
        private SparkAdaptiveSelectionPlanner.NestedPolicy policy=SparkAdaptiveSelectionPlanner.NestedPolicy.SmartRecommended;
        private SparkAdaptiveSelectionPlanner.Plan preview;
        private Dictionary<int,SparkAdaptiveSelectionPlanner.Decision> previewById=new Dictionary<int,SparkAdaptiveSelectionPlanner.Decision>();
        private const string Menu="Tools/Project Spark/Universal Adaptive UI/";

        public static void Open(){var w=GetWindow<SparkAdaptiveStudio>("Adaptive UI Studio");w.minSize=new Vector2(650,460);}
        private static string Hierarchy(Transform t)=>SparkAdaptiveSelectionPlanner.Hierarchy(t);
        private void ClearScan(){rows.Clear();seenRows.Clear();InvalidatePlan();}
        private void InvalidatePlan(){preview=null;previewApplied=false;previewById.Clear();}
        private void AddRoot(GameObject root,string origin,bool persistent,bool force=false)
        {
            if(!root)return;
            foreach(var r in root.GetComponentsInChildren<RectTransform>(true))
            {
                if(!SparkAdaptiveBaker.Candidate(r)&&!(force&&r==root.transform))continue;
                if(!seenRows.Add(r.GetInstanceID()))continue;
                string status=SparkAdaptiveBaker.Inspect(r,persistent);
                rows.Add(new Row{target=r,path=Hierarchy(r),origin=origin,
                    status=persistent&&status=="Ready"?"Prefab: review in Prefab Mode":status,
                    recommended=SparkAdaptiveBaker.RecommendationRank(r)>0});
            }
        }
        private void ScanOpen()
        {
            ClearScan();
            var stage=PrefabStageUtility.GetCurrentPrefabStage();
            if(stage!=null){AddRoot(stage.prefabContentsRoot,stage.assetPath,false);return;}
            for(int i=0;i<SceneManager.sceneCount;i++)
            {
                var scene=SceneManager.GetSceneAt(i);if(!scene.isLoaded)continue;
                foreach(var root in scene.GetRootGameObjects())AddRoot(root,string.IsNullOrEmpty(scene.path)?scene.name:scene.path,false);
            }
        }
        private void ScanSelected()
        {
            ClearScan();
            foreach(var go in Selection.gameObjects)
            {
                bool persistent=EditorUtility.IsPersistent(go);
                AddRoot(go,persistent?AssetDatabase.GetAssetPath(go):go.scene.path,persistent,true);
            }
        }
        private void ScanPrefabs()
        {
            ClearScan();string[] ids=AssetDatabase.FindAssets("t:Prefab",new[]{"Assets"});
            try
            {
                for(int i=0;i<ids.Length;i++)
                {
                    string path=AssetDatabase.GUIDToAssetPath(ids[i]);
                    if(EditorUtility.DisplayCancelableProgressBar("Read-only prefab audit",path,ids.Length==0?1f:(float)i/ids.Length))break;
                    if(path.Contains("/_Recovery/")||path.Contains("/Editor/"))continue;
                    var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if(root&&root.GetComponentInChildren<RectTransform>(true)&&root.GetComponentInChildren<Graphic>(true))AddRoot(root,path,true);
                }
            }
            finally{EditorUtility.ClearProgressBar();}
        }
        private bool MatchesFilter(Row row)=>string.IsNullOrEmpty(filter)||
            (row.path+" "+row.origin+" "+row.status+" "+(row.recommended?"Recommended":"")).IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0;
        private void RefreshStatus(Row row)
        {
            if(!row.target){row.status="Missing";return;}
            bool persistent=EditorUtility.IsPersistent(row.target);
            string status=SparkAdaptiveBaker.Inspect(row.target,persistent);
            row.status=persistent&&status=="Ready"?"Prefab: review in Prefab Mode":status;
            row.recommended=SparkAdaptiveBaker.RecommendationRank(row.target)>0;
            row.path=Hierarchy(row.target);
        }
        private void SelectFiltered(bool recommendedOnly)
        {
            foreach(var row in rows)
            {
                // Clear hidden checks too; bulk select never unexpectedly includes previous filter results.
                row.selected=false;
                if(!MatchesFilter(row))continue;
                RefreshStatus(row);
                row.selected=row.status=="Ready"&&(!recommendedOnly||row.recommended)&&row.target&&!EditorUtility.IsPersistent(row.target);
            }
            BuildPreview();
        }
        private SparkAdaptiveSelectionPlanner.Plan BuildPreview()
        {
            preview=SparkAdaptiveSelectionPlanner.Build(rows.Where(r=>r.selected).Select(r=>r.target),policy);
            previewApplied=false;previewById.Clear();
            foreach(var d in preview.Decisions)if(d.Target)previewById[d.Target.GetInstanceID()]=d;
            showPlan=true;Repaint();return preview;
        }
        private void KeepPlannedOnly()
        {
            var planned=BuildPreview();
            var keep=new HashSet<int>(planned.Roots.Select(r=>r.GetInstanceID()));
            // Keep the original dry-run decision list visible, including skipped reasons.
            foreach(var row in rows)row.selected=row.target&&keep.Contains(row.target.GetInstanceID());
            Repaint();
        }
        private static bool EditorBusy()=>EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating;
        private static string PreviewText(SparkAdaptiveSelectionPlanner.Plan plan)
        {
            var list=plan.Roots.Take(12).Select(r=>"• "+Hierarchy(r)).ToArray();
            return string.Join("\n",list)+(plan.Roots.Count>list.Length?"\n… plus "+(plan.Roots.Count-list.Length)+" more (see plan).":"");
        }
        private static bool ConfirmAndBake(SparkAdaptiveSelectionPlanner.Plan plan)
        {
            if(EditorBusy()||plan.Roots.Count==0)return false;
            string message="Bake "+plan.Roots.Count+" independent visual root(s); skip "+plan.SkippedCount+" checked item(s).\n\n"+
                PreviewText(plan)+"\n\nNested/invalid roots are skipped. Original hierarchy, runtime ownership and existing adapters remain unchanged. Undo is supported; nothing is saved automatically.";
            if(!EditorUtility.DisplayDialog("Adaptive UI V2 — bake plan",message,"Bake planned roots","Cancel"))return false;
            // Revalidate immediately after confirmation. A stale plan never mutates the scene.
            var validation=SparkAdaptiveSelectionPlanner.Build(plan.Roots,SparkAdaptiveSelectionPlanner.NestedPolicy.SmartRecommended);
            if(validation.Roots.Count!=plan.Roots.Count||validation.SkippedCount!=0||
                plan.Roots.Any(r=>!validation.Roots.Contains(r))||EditorBusy())
            {Debug.LogWarning("[AdaptiveUI] Plan changed before apply. Rescan and preview again; nothing baked.");return false;}
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Bake Spark Adaptive UI V2");
            try
            {
                bool persist=PrefabStageUtility.GetCurrentPrefabStage()==null;
                foreach(var r in plan.Roots)SparkAdaptiveBaker.Bake(r,true,persist);
                Undo.CollapseUndoOperations(group);
                foreach(var d in plan.Decisions)
                    Debug.Log("[AdaptiveUI] "+(d.WillBake?"BAKED ":"SKIPPED ")+d.Path+" — "+d.Reason);
                Debug.Log("[AdaptiveUI] Baked "+plan.Roots.Count+" independent panel(s), skipped "+plan.SkippedCount+". Review visually and save the scene/prefab manually.");
                return true;
            }
            catch(Exception ex){Undo.RevertAllDownToGroup(group);Debug.LogError("[AdaptiveUI] Transaction rolled back: "+ex.Message);return false;}
        }
        private void BakeChecked()
        {
            if(EditorBusy())return;
            var plan=BuildPreview();
            if(plan.Roots.Count==0)
            {ShowNotification(new GUIContent("No eligible checked roots; review the plan."));return;}
            if(!ConfirmAndBake(plan))return;
            // Keep the decision summary visible; rows now reflect installed and nested/excluded status.
            foreach(var row in rows){RefreshStatus(row);row.selected=false;}
            previewApplied=true;Repaint();
        }
        private void Export()
        {
            string path=EditorUtility.SaveFilePanel("Save Adaptive UI scan",Application.dataPath,"SparkAdaptiveUI_V2_Scan","csv");
            if(string.IsNullOrEmpty(path))return;
            string Quote(string value)=>"\""+(value??"").Replace("\"","\"\"")+"\"";
            var lines=new List<string>{"Asset or scene,Hierarchy,Status,Recommended,Checked,Plan action,Reason"};
            foreach(var r in rows)
            {
                SparkAdaptiveSelectionPlanner.Decision decision=null;
                if(r.target)previewById.TryGetValue(r.target.GetInstanceID(),out decision);
                lines.Add(Quote(r.origin)+","+Quote(r.path)+","+Quote(r.status)+","+Quote(r.recommended?"Yes":"No")+","+
                    Quote(r.selected?"Yes":"No")+","+Quote(decision==null?"":decision.WillBake?(previewApplied?"Baked":"Bake"):"Skip")+","+Quote(decision?.Reason));
            }
            File.WriteAllLines(path,lines);Debug.Log("[AdaptiveUI] Exported scan/plan: "+path);
        }
        private void DrawPlan()
        {
            if(preview==null)return;
            showPlan=EditorGUILayout.Foldout(showPlan,(previewApplied?"Last applied: ":"Last plan: ")+preview.Roots.Count+
                (previewApplied?" baked / ":" to bake / ")+preview.SkippedCount+" skipped",true);
            if(!showPlan)return;
            using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.HelpBox(previewApplied?"Plan applied. Review the installed controls, then save the intended scene/prefab manually.":
                    "Automatic conflict resolution retains independent roots only. Review skipped reasons before baking. No changes are made by preview.",MessageType.Info);
                planScroll=EditorGUILayout.BeginScrollView(planScroll,GUILayout.MaxHeight(165));
                foreach(var decision in preview.Decisions)
                {
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        var old=GUI.color;GUI.color=decision.WillBake?new Color(.55f,.95f,.80f):new Color(1f,.77f,.43f);
                        GUILayout.Label(decision.WillBake?(previewApplied?"BAKED":"BAKE"):"SKIP",EditorStyles.boldLabel,GUILayout.Width(48));GUI.color=old;
                        using(new EditorGUILayout.VerticalScope())
                        {
                            EditorGUILayout.LabelField(decision.Path,EditorStyles.boldLabel);
                            EditorGUILayout.LabelField(decision.Reason,EditorStyles.miniLabel);
                        }
                        if(decision.Target&&GUILayout.Button("Select",GUILayout.Width(55)))
                        {Selection.activeObject=decision.Target.gameObject;EditorGUIUtility.PingObject(decision.Target);}
                    }
                }
                EditorGUILayout.EndScrollView();
            }
        }
        private void OnGUI()
        {
            EditorGUILayout.LabelField("SPARK • Universal Adaptive UI Studio V2",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Scan, select recommended or reviewed Ready roots, then preview/bake. Nested checks are resolved automatically. Prefab assets are audit-only: open Prefab Mode or use their scene instance.",MessageType.Info);
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("Scan Open Scenes / Stage"))ScanOpen();
                if(GUILayout.Button("Scan Selection"))ScanSelected();
                if(GUILayout.Button("Audit Project Prefabs"))ScanPrefabs();
            }
            EditorGUILayout.LabelField(rows.Count+" candidates • "+rows.Count(r=>r.status=="Ready")+" Ready • "+
                rows.Count(r=>r.status=="Ready"&&r.recommended)+" recommended • "+rows.Count(r=>r.status=="Installed")+" installed • "+
                rows.Count(r=>r.selected)+" checked");
            filter=EditorGUILayout.TextField("Filter",filter);showExcluded=EditorGUILayout.Toggle("Show excluded / review",showExcluded);
            var chosenPolicy=(SparkAdaptiveSelectionPlanner.NestedPolicy)EditorGUILayout.EnumPopup("Nested resolution",policy);
            if(chosenPolicy!=policy){policy=chosenPolicy;if(rows.Any(r=>r.selected))BuildPreview();else InvalidatePlan();}
            using(new EditorGUILayout.HorizontalScope())
            {
                using(new EditorGUI.DisabledScope(EditorBusy()))
                {
                    if(GUILayout.Button("Select Recommended"))SelectFiltered(true);
                    if(GUILayout.Button("Select All Ready (Filter)"))SelectFiltered(false);
                }
                if(GUILayout.Button("Uncheck All")){foreach(var row in rows)row.selected=false;InvalidatePlan();}
            }
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("Preview Plan"))BuildPreview();
                if(GUILayout.Button("Keep Planned Only"))KeepPlannedOnly();
                if(GUILayout.Button("Export Scan CSV"))Export();
                using(new EditorGUI.DisabledScope(EditorBusy()))
                    if(GUILayout.Button("Bake Checked Safely"))BakeChecked();
            }
            DrawPlan();
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var row in rows)
            {
                if(!showExcluded&&row.status!="Ready"&&row.status!="Installed")continue;
                if(!MatchesFilter(row))continue;
                using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                using(new EditorGUILayout.HorizontalScope())
                {
                    using(new EditorGUI.DisabledScope(row.status!="Ready"||EditorBusy()))
                    {
                        bool selected=EditorGUILayout.Toggle(row.selected,GUILayout.Width(19));
                        if(selected!=row.selected){row.selected=selected;InvalidatePlan();}
                    }
                    using(new EditorGUILayout.VerticalScope())
                    {
                        EditorGUILayout.LabelField(row.path,EditorStyles.boldLabel);
                        string tag=row.status+(row.status=="Ready"&&row.recommended?" • Recommended":"");
                        if(row.target&&previewById.TryGetValue(row.target.GetInstanceID(),out var decision))
                            tag+=" • "+(decision.WillBake?(previewApplied?"Baked":"Plan: bake"):"Plan: skip");
                        EditorGUILayout.LabelField(tag+"  |  "+row.origin,EditorStyles.miniLabel);
                    }
                    if(GUILayout.Button("Select",GUILayout.Width(58))&&row.target){Selection.activeObject=row.target.gameObject;EditorGUIUtility.PingObject(row.target);}
                }
            }
            EditorGUILayout.EndScrollView();
        }

        public static void BakeSelection()
        {
            if(EditorBusy())return;
            var roots=Selection.gameObjects.Select(g=>g.transform as RectTransform).Where(r=>r).Distinct().ToArray();
            var plan=SparkAdaptiveSelectionPlanner.Build(roots,SparkAdaptiveSelectionPlanner.NestedPolicy.SmartRecommended);
            if(plan.Roots.Count==0)
            {
                foreach(var decision in plan.Decisions)Debug.LogWarning("[AdaptiveUI] Skip "+decision.Path+": "+decision.Reason);
                Debug.LogWarning("[AdaptiveUI] Select eligible scene visual roots or open Prefab Mode.");return;
            }
            ConfirmAndBake(plan);
        }

        public static void AssignSceneIds()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||PrefabStageUtility.GetCurrentPrefabStage()!=null)return;
            var panels=Selection.gameObjects.Select(g=>g.GetComponent<SparkAdaptivePanel>()).Where(p=>p&&!EditorUtility.IsPersistent(p)).ToArray();
            if(panels.Length==0)return;
            if(!EditorUtility.DisplayDialog("Unique layout identities","Assign each selected scene panel a new persistent layout ID? This intentionally starts a new saved layout identity (old player preferences are not deleted).","Assign","Cancel"))return;
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();
            foreach(var panel in panels)
            {
                Undo.RecordObject(panel,"Assign unique layout ID");
                panel.ConfigurePersistence(Guid.NewGuid().ToString("N"),true);
                PrefabUtility.RecordPrefabInstancePropertyModifications(panel);
                EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);
            }
            Undo.CollapseUndoOperations(group);
        }

        public static void RemoveSelection()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)return;
            var panels=Selection.gameObjects.Select(g=>g.GetComponent<SparkAdaptivePanel>()).Where(p=>p&&!EditorUtility.IsPersistent(p)).ToArray();
            if(panels.Length==0)return;
            if(!EditorUtility.DisplayDialog("Remove Adaptive UI","Remove only the adapter and its referenced generated controls? Native panels remain unchanged. Undo is supported.","Remove","Cancel"))return;
            Undo.IncrementCurrentGroup();var group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Remove adaptive UI");
            try{foreach(var panel in panels)SparkAdaptiveBaker.Remove(panel);Undo.CollapseUndoOperations(group);}
            catch(Exception ex){Undo.RevertAllDownToGroup(group);Debug.LogError("[AdaptiveUI] Rolled back: "+ex.Message);}
        }
    }
}
#endif
