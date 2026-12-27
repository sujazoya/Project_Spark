#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using ProjectSpark.UIManagement;
namespace ProjectSpark.AdaptiveUI.Editor
{
    public static class SparkNativeWindowTests
    {

        public static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[NativeWindow TEST] Exit Play Mode before running isolated Editor fixtures.");
                return;
            }
            int passed=0,failed=0;
            void Check(bool condition,string name){if(condition){passed++;Debug.Log("[NativeWindow TEST PASS] "+name);}else{failed++;Debug.LogError("[NativeWindow TEST FAIL] "+name);}}
            var routes=SparkNativeWindowRoutes.Defaults();
            Check(routes.Length==routes.Select(x=>x.key).Distinct().Count(),"Unique route IDs");
            Check(routes.Any(x=>x.key=="wires"&&x.path.EndsWith("/Wire Registry Panel")),"Actual Wire Manager visual route");
            Check(routes.Any(x=>x.key=="tutorial"&&x.path.EndsWith("/TutorialHubRoot/Drawer")),"Actual Tutorial drawer route");
            Check(routes.Count(x=>x.mode==SparkNativeGeometryMode.NeutralCarrier)==1,"Carrier limited to reviewed native writer");
            Check(SparkNativeWindowSlot.NativeStateAllows(true,SparkUIPanelState.Open),"Open native panel eligible");
            Check(SparkNativeWindowSlot.NativeStateAllows(true,SparkUIPanelState.Opening),"Opening native panel eligible");
            Check(!SparkNativeWindowSlot.NativeStateAllows(true,SparkUIPanelState.Closed),"Closed active drawer has no chrome");
            Check(!SparkNativeWindowSlot.NativeStateAllows(true,SparkUIPanelState.Closing),"Closing native drawer has no chrome");
            Check(!SparkNativeWindowSlot.NativeStateAllows(true,SparkUIPanelState.Minimized),"Native minimized panel uses explicit restore path");
            Check(SparkNativeWindowSlot.NativeStateAllows(false,SparkUIPanelState.Closed),"Unregistered visual uses its own visibility");
            var safe=new Rect(0,0,100,100);
            Check(SparkAdaptiveGeometry.ClampCenter(new Vector2(200,-100),new Rect(-10,-10,20,20),safe)==new Vector2(90,10),"Bounds clamp");
            Check(SparkAdaptiveGeometry.Normalize(new Vector2(25,75),safe)==new Vector2(.25f,.75f),"Normalized persistence coordinate");
            var patched=SparkNativeWindowGuardInstaller.PatchText("SignalWireBuilder","        private static bool IsPointerOverUI()\n        {\n            return false;\n        }");
            Check(patched.Contains("SPARK_NATIVE_WINDOW_V3_GATE")&&patched.Contains("return false;"),"Preserve native guard body");
            bool refused=false;try{SparkNativeWindowGuardInstaller.PatchText("SignalWireBuilder",patched);}catch(InvalidOperationException){refused=true;}Check(refused,"Repeat patch refused");
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(SparkNativeWindowStudio.PrefabPath);
            if(prefab)
            {
                var host=prefab.GetComponent<SparkNativeWindowHost>();
                Check(host&&host.Slots.Length>=8&&host.Slots.All(x=>x&&x.IsConfigured),"Baked pool references");
                Check(host&&host.HasArrangeControl,"Baked ARRANGE UI toggle");
                Check(prefab.activeSelf,"Baked host root active");
                Check(!prefab.GetComponentsInChildren<Button>(true).Any(x=>SparkNativeWindowStudio.AuthoredActive(x.transform,prefab.transform)),"All baked Buttons inactive at install");
                Check(host&&host.Slots!=null&&prefab.GetComponentsInChildren<Button>(true).Length==host.Slots.Length*6+1,"Pool Button count");
                Check(prefab.GetComponentsInChildren<Button>(true).All(x=>x.onClick.GetPersistentEventCount()==1&&x.onClick.GetPersistentTarget(0)),"Baked Button targets exist");
                Check(prefab.GetComponentsInChildren<UnityEngine.EventSystems.EventSystem>(true).Length==0,"No duplicate EventSystem");
                Check(prefab.GetComponentsInChildren<Button>(true).All(x=>x.onClick.GetPersistentEventCount()==1),"Persistent action wiring");
            }
            else Debug.LogWarning("[NativeWindow TEST SKIP] Bake prefab then rerun structural checks.");
            var go=new GameObject("NativeWindowFixture",typeof(RectTransform),typeof(Canvas));
            try
            {
                // Canvas created in Edit Mode may retain a tiny provisional rect until a layout pass.
                // Explicitly configure the mode and size the positive test relative to the actual canvas.
                var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
                var canvasRect=(RectTransform)go.transform;canvasRect.ForceUpdateRectTransforms();
                var parent=new GameObject("Parent",typeof(RectTransform)).GetComponent<RectTransform>();
                parent.SetParent(canvasRect,false);parent.anchorMin=parent.anchorMax=parent.pivot=new Vector2(.5f,.5f);
                parent.localScale=Vector3.one;parent.localRotation=Quaternion.identity;parent.sizeDelta=new Vector2(800,600);
                var child=new GameObject("Floating",typeof(RectTransform)).GetComponent<RectTransform>();
                child.SetParent(parent,false);child.anchorMin=child.anchorMax=child.pivot=new Vector2(.5f,.5f);
                child.localScale=Vector3.one;child.localRotation=Quaternion.identity;
                child.sizeDelta=new Vector2(Mathf.Min(200f,Mathf.Max(.1f,canvasRect.rect.width)*.25f),
                                            Mathf.Min(100f,Mathf.Max(.1f,canvasRect.rect.height)*.25f));
                child.anchoredPosition=new Vector2(80,-25);child.ForceUpdateRectTransforms();
                var rejection=SparkNativeWindowSlot.Validate(child);
                Check(rejection==null,"Floating child eligible"+(rejection==null?"":" — "+rejection+
                    " | Canvas="+canvasRect.rect.size+" | Child="+child.rect.size+" | Mode="+canvas.renderMode));
                // Keep the near-fullscreen production exclusion intact and verify it independently.
                if(canvasRect.rect.width>1f&&canvasRect.rect.height>1f)
                {
                    var savedSize=child.sizeDelta;
                    child.sizeDelta=canvasRect.rect.size;child.ForceUpdateRectTransforms();
                    Check(SparkNativeWindowSlot.Validate(child)=="Near-fullscreen visual excluded","Near-fullscreen visual excluded");
                    child.sizeDelta=savedSize;child.ForceUpdateRectTransforms();
                }
                else Debug.LogWarning("[NativeWindow TEST SKIP] Canvas dimensions unresolved; near-fullscreen fixture deferred.");

                var before=new Vector3[4];var after=new Vector3[4];child.GetWorldCorners(before);
                var carrier=new GameObject("Carrier",typeof(RectTransform)).GetComponent<RectTransform>();carrier.SetParent(parent,false);carrier.anchorMin=Vector2.zero;carrier.anchorMax=Vector2.one;carrier.pivot=parent.pivot;carrier.offsetMin=carrier.offsetMax=Vector2.zero;child.SetParent(carrier,false);child.GetWorldCorners(after);
                Check(Enumerable.Range(0,4).All(i=>(before[i]-after[i]).sqrMagnitude<.001f),"Neutral carrier preserves authored world corners");
                child.gameObject.SetActive(false); // Never register a test-only Selectable in Edit Mode.
                child.gameObject.AddComponent<Button>();
                Check(SparkNativeWindowSlot.Validate(child)=="Control or layout-driven root","Interactive control excluded");
                canvas.renderMode=RenderMode.WorldSpace;
                Check(SparkNativeWindowSlot.Validate(child)=="Root/world-space Canvas excluded","World-space canvas excluded");
            }
            finally{UnityEngine.Object.DestroyImmediate(go);}
            Debug.Log("[NativeWindow TEST] Passed="+passed+" Failed="+failed+"; these are Editor fixture checks, not Play Mode/device certification.");
        }
    }
}
#endif
