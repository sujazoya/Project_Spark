#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace ProjectSpark.AdaptiveUI.Editor
{
    public static class SparkAdaptiveSelfTest
    {

        public static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            int passed=0;
            void Check(bool condition,string label)
            {if(!condition)throw new InvalidOperationException("[AdaptiveUI] FAIL "+label);passed++;}
            Scene fixture=default;
            try
            {
                var safe=new Rect(-500,-300,1000,600);
                Vector2 size=new Vector2(380,160),scale=Vector2.one;
                Rect bounds=SparkAdaptiveGeometry.RelativeBounds(size,scale,false);
                Check(Mathf.Approximately(bounds.width,380),"frame wider than toolbar");
                Check(Mathf.Approximately(bounds.yMax,132),"toolbar included in bounds");
                Check(Mathf.Approximately(bounds.yMin,-127),"resize grip included in bounds");
                Check(Mathf.Approximately(SparkAdaptiveGeometry.RelativeBounds(new Vector2(200,80),scale,false).width,352),"toolbar wider than tiny frame");
                var p=SparkAdaptiveGeometry.ClampCenter(new Vector2(999,999),bounds,safe);
                Check(p.x+bounds.xMax<=safe.xMax+.001f&&p.y+bounds.yMax<=safe.yMax+.001f,"upper-right clamp");
                p=SparkAdaptiveGeometry.ClampCenter(new Vector2(-999,-999),bounds,safe);
                Check(p.x+bounds.xMin>=safe.xMin-.001f&&p.y+bounds.yMin>=safe.yMin-.001f,"lower-left clamp");
                var normalized=SparkAdaptiveGeometry.Normalize(new Vector2(250,-150),safe);
                Check((normalized-new Vector2(.75f,.25f)).sqrMagnitude<.00001f,"safe-area normalize");
                Check((SparkAdaptiveGeometry.Denormalize(normalized,new Rect(-300,-500,600,1000))-
                    new Vector2(150,-250)).sqrMagnitude<.00001f,"orientation mapping");
                float zoom=SparkAdaptiveGeometry.FitZoom(size,scale,new Rect(0,0,220,200),false,.65f,1.8f,1.8f);
                Check(zoom*size.x<=220.001f,"small screen fit");
                Check(SparkAdaptiveGeometry.FitZoom(size,scale,safe,false,.65f,1.8f,3)<=1.8f,"user zoom ceiling");
                Check(SparkAdaptiveGeometry.Blend(0,.065f)==0,"zero delta no movement");
                Check(SparkAdaptiveGeometry.Blend(.016f,.065f)>0&&SparkAdaptiveGeometry.Blend(.016f,.065f)<1,"smooth fractional step");
                var dock=SparkAdaptiveGeometry.Snap(new Vector2(295,0),bounds,safe,40,false);
                Check(Mathf.Abs(dock.x+bounds.xMax-safe.xMax)<.001f,"right magnetic edge snap");
                Check(SparkAdaptiveGeometry.Snap(Vector2.zero,bounds,safe,10,false)==Vector2.zero,"no far-edge snap");
                Check(SparkAdaptiveGeometry.RelativeBounds(size,scale,true).height<bounds.height,"fold excludes resize grip");

                // No changes to open project scenes: fixture is created in a disposable preview scene.
                fixture=EditorSceneManager.NewPreviewScene();
                var canvasGo=new GameObject("Fixture Canvas",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
                SceneManager.MoveGameObjectToScene(canvasGo,fixture);
                var canvas=canvasGo.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
                ((RectTransform)canvasGo.transform).sizeDelta=new Vector2(1200,800);
                var panelGo=new GameObject("Fixture Wire Manager Panel",typeof(RectTransform),typeof(Image));
                panelGo.transform.SetParent(canvasGo.transform,false);
                var rect=(RectTransform)panelGo.transform;rect.anchorMin=rect.anchorMax=Vector2.one*.5f;rect.sizeDelta=new Vector2(420,220);
                var content=new GameObject("Existing native content",typeof(RectTransform),typeof(Image));content.transform.SetParent(rect,false);
                Check(SparkAdaptiveBaker.Inspect((RectTransform)canvasGo.transform,true)!="Ready","root Canvas rejected");
                Check(SparkAdaptiveBaker.Inspect(rect,true)=="Ready","floating rect passes compatibility");
                // V2 dry-run fixture: generic parent, independent functional children and a separate root.
                RectTransform MakePanel(string name,Transform parent,Vector2 dimensions)
                {
                    var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);
                    var rt=(RectTransform)go.transform;rt.anchorMin=rt.anchorMax=Vector2.one*.5f;rt.sizeDelta=dimensions;
                    return rt;
                }
                var outer=MakePanel("Generic Floating Panel",canvasGo.transform,new Vector2(420,220));
                var wire=MakePanel("WireController",outer,new Vector2(200,100));
                var shop=MakePanel("ShopQuickAccess",outer,new Vector2(200,100));
                var whiteboard=MakePanel("WhiteboardPanel",canvasGo.transform,new Vector2(240,130));
                var bg=MakePanel("bg",outer,new Vector2(210,105));
                var background=MakePanel("panel",bg,new Vector2(200,100));
                var effect=MakePanel("Panel_Effect",outer,new Vector2(200,100));
                var input=new[]{outer,wire,shop,whiteboard,background,effect,wire};
                Check(SparkAdaptiveBaker.Inspect(outer)=="Ready"&&SparkAdaptiveBaker.Inspect(wire)=="Ready"&&
                    SparkAdaptiveBaker.Inspect(shop)=="Ready"&&SparkAdaptiveBaker.Inspect(whiteboard)=="Ready","V2 fixture eligible roots");
                Check(SparkAdaptiveBaker.Inspect(background)=="Decorative/internal container","bg/panel decoration excluded");
                Check(SparkAdaptiveBaker.Inspect(effect)=="Decorative/internal container","Panel_Effect excluded");
                Check(SparkAdaptiveBaker.RecommendationRank(wire)>SparkAdaptiveBaker.RecommendationRank(outer),"functional priority over generic parent");
                var smart=SparkAdaptiveSelectionPlanner.Build(input,SparkAdaptiveSelectionPlanner.NestedPolicy.SmartRecommended,false);
                Check(smart.Roots.Count==3&&smart.Roots.Contains(wire)&&smart.Roots.Contains(shop)&&smart.Roots.Contains(whiteboard),
                    "smart resolves parent/children and retains independent siblings");
                Check(smart.RequestedCount==6&&smart.SkippedCount==3,"duplicates consolidated; explicit skip counts");
                Check(smart.Decisions.Any(d=>d.Target==outer&&!d.WillBake&&d.Reason.StartsWith("Nested:")),"nested skip reason recorded");
                Check(!smart.Roots.Any(a=>smart.Roots.Any(b=>SparkAdaptiveSelectionPlanner.Related(a,b))),"planned roots form independent set");
                var outerPlan=SparkAdaptiveSelectionPlanner.Build(input,SparkAdaptiveSelectionPlanner.NestedPolicy.PreferOuter,false);
                Check(outerPlan.Roots.Count==2&&outerPlan.Roots.Contains(outer)&&outerPlan.Roots.Contains(whiteboard),"outer preference");
                var innerPlan=SparkAdaptiveSelectionPlanner.Build(input,SparkAdaptiveSelectionPlanner.NestedPolicy.PreferInner,false);
                Check(innerPlan.Roots.Count==3&&innerPlan.Roots.Contains(wire)&&innerPlan.Roots.Contains(shop)&&innerPlan.Roots.Contains(whiteboard),"inner preference");
                var reverse=SparkAdaptiveSelectionPlanner.Build(input.Reverse(),SparkAdaptiveSelectionPlanner.NestedPolicy.SmartRecommended,false);
                Check(reverse.Roots.SequenceEqual(smart.Roots),"deterministic plan independent of check order");
                Check(!outer.GetComponent<SparkAdaptivePanel>()&&!wire.GetComponent<SparkAdaptivePanel>()&&!shop.GetComponent<SparkAdaptivePanel>(),
                    "preview never modifies hierarchy");
                wire.name="Panel_Effect";
                var changed=SparkAdaptiveSelectionPlanner.Build(new[]{wire},SparkAdaptiveSelectionPlanner.NestedPolicy.SmartRecommended,false);
                Check(changed.Roots.Count==0&&changed.SkippedCount==1,"live inspection excludes changed candidate");
                wire.name="WireController";
                Check(SparkAdaptiveSelectionPlanner.Build(new[]{(RectTransform)canvasGo.transform,null},SparkAdaptiveSelectionPlanner.NestedPolicy.SmartRecommended,false).Roots.Count==0,
                    "protected Canvas and missing object skipped");
                Check(SparkAdaptiveSelectionPlanner.Build(new[]{wire},SparkAdaptiveSelectionPlanner.NestedPolicy.SmartRecommended,false).Roots.Count==1,
                    "single eligible root unaffected");
                var beforeParent=content.transform.parent;
                var beforeSize=rect.sizeDelta;var beforePosition=rect.anchoredPosition;
                var panel=SparkAdaptiveBaker.Bake(rect,false,false);
                Check(panel&&panel.IsConfigured,"baked references");
                Check(content.transform.parent==beforeParent&&rect.sizeDelta==beforeSize&&rect.anchoredPosition==beforePosition,"native hierarchy and geometry untouched at bake");
                Check(panel.GetComponentsInChildren<SparkAdaptiveGrip>(true).Length==2,"two independent gesture grips");
                Check(panel.Toolbar.GetComponentsInChildren<Button>(true).Length==6,"six baked action buttons");
                foreach(var button in panel.Toolbar.GetComponentsInChildren<Button>(true))
                    Check(button.onClick.GetPersistentEventCount()==1&&button.onClick.GetPersistentTarget(0)==panel,"persistent action "+button.name);
                Check(SparkAdaptiveBaker.Bake(rect,false,false)==panel&&panel.GetComponentsInChildren<SparkAdaptiveGrip>(true).Length==2,"repeat bake idempotent");
                Check(SparkAdaptiveBaker.Inspect((RectTransform)content.transform,true)!="Ready","nested panel blocked");
                var installed=SparkAdaptiveSelectionPlanner.Build(new[]{rect,(RectTransform)content.transform},SparkAdaptiveSelectionPlanner.NestedPolicy.SmartRecommended,false);
                Check(installed.Roots.Count==0&&installed.SkippedCount==2,"installed and nested roots preserved");
                Debug.Log("[AdaptiveUI] PASS "+passed+" isolated geometry, compatibility and baked-control assertions. No scene saved. Native Play Mode and device tests still required.");
            }
            catch(Exception ex){Debug.LogError(ex);}
            finally{if(fixture.IsValid())EditorSceneManager.ClosePreviewScene(fixture);}
        }
    }
}
#endif
