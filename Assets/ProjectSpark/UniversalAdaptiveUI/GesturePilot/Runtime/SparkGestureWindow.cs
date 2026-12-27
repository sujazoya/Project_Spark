using System;
using AAAUI.VFX;
using ProjectSpark.Gameplay;
using ProjectSpark.UIManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace ProjectSpark.AdaptiveUI.GesturePilot
{
    /// <summary>One native visual, no replacement graphics, no input polling.</summary>
    [DisallowMultipleComponent]
    public sealed class SparkGestureWindow : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        const int None = int.MinValue;
        const float MinScale=.75f, MaxScale=1.75f, Response=.032f, Settle=.12f;
        static SparkGestureWindow captured;
        public static bool AnyWindowGestureActive => captured && captured.a!=None;
        public static bool AnyGestureActive => AnyWindowGestureActive || ProjectSpark.SmartSwitchControl.SparkSmartSwitchView.AnyBodyGestureActive;
        RectTransform root, parent;
        Canvas canvas;
        SparkUIManager manager;
        SparkWireListUI owner;
        SparkShelfDragHandler shelf;
        string id, key;
        bool bound, ready, moving, pinched, maximized, settle, savePending, minimizeVerified;
        int a=None,b=None,right=None;
        Vector2 aPos,bPos,startA,startMid,baseSize,defaultCenter,desiredCenter,normalCenter,normalizedNormal;
        float defaultScale,desiredScale,normalScale,startScale,startDistance,downTime,lastTap=-10f,settleTime;
        Vector2 startCenter,lastTapScreen,downScreen;
        Rect safe,lastScreenSafe;
        Vector2Int lastScreen;
        Vector2 lastParentSize;
        bool hasNormal, changed, rebaseAfterLift;
        bool cohort;
        Func<bool> nativeReady;
        Func<bool> nativeInputReady;
        Vector2 nativeAnchor;
        string nativeId;
        bool CohortReady() => !cohort || (nativeReady != null && nativeReady());
        // Read-only diagnostics; accessed on demand by the Editor audit.
        public string DiagnosticRoute => id;
        public bool DiagnosticBound => bound;
        public bool DiagnosticReady => ready && isActiveAndEnabled;
        public bool DiagnosticCaptured => captured==this;
        Camera EventCamera => canvas && canvas.renderMode!=RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCapture() { captured=null; }

        public static bool Bind(RectTransform visual,string stableId,SparkUIManager manager,
            SparkWireListUI owner,SparkShelfDragHandler shelf,bool minimizeVerified)
        {
            return BindInternal(visual,stableId,stableId,manager,owner,shelf,minimizeVerified,null,false);
        }

        public static bool BindNative(RectTransform visual,string stableId,string managerId,SparkUIManager manager,
            SparkWireListUI owner,SparkShelfDragHandler shelf,Func<bool> visibleAndStable,bool verifiedMinimize,Func<bool> inputReady=null)
        {
            if(visibleAndStable==null)return false;
            return BindInternal(visual,stableId,managerId,manager,owner,shelf,verifiedMinimize,visibleAndStable,true,inputReady);
        }

        static bool BindInternal(RectTransform visual,string stableId,string managerId,SparkUIManager manager,
            SparkWireListUI owner,SparkShelfDragHandler shelf,bool minimizeVerified,Func<bool> visibleAndStable,bool extended,Func<bool> inputReady=null)
        {
            if (!Application.isPlaying || !visual || !manager || !owner || string.IsNullOrEmpty(stableId) ||
                (!string.IsNullOrEmpty(managerId) && !manager.Find(managerId))) return false;
            if (SparkNativeWindowBridge.Host && SparkNativeWindowBridge.Host.isActiveAndEnabled)
            { Debug.LogWarning("[Gesture Pilot] Native V3 host is active; pilot left native.",visual); return false; }
            if (!LegacySafe(visual,extended))
            { Debug.LogWarning("[Gesture Pilot] Legacy geometry owner detected; pilot left native.",visual); return false; }
            var plane=visual.parent as RectTransform;
            var c=visual.GetComponentInParent<Canvas>(true);
            if (!plane || !c || c.renderMode==RenderMode.WorldSpace ||
                Quaternion.Angle(visual.localRotation,Quaternion.identity)>.01f ||
                visual.localScale.x<=0f || Mathf.Abs(visual.localScale.x-visual.localScale.y)>.001f)
            { Debug.LogWarning("[Gesture Pilot] Unsupported native geometry; pilot left native.",visual); return false; }
            if(extended && (plane.GetComponent<LayoutGroup>() || HasClippingAncestor(visual)))
            { Debug.LogWarning("[Gesture Cohort] Layout or clipping ancestor; skipped "+stableId,visual);return false; }
            var panel=visual.GetComponent<SparkGestureWindow>();
            if(panel) return panel.bound && panel.id==stableId;
            if(visual.GetComponentInParent<SparkGestureWindow>(true) || visual.GetComponentInChildren<SparkGestureWindow>(true))return false;
            panel=visual.gameObject.AddComponent<SparkGestureWindow>();
            panel.root=visual;panel.parent=plane;panel.canvas=c.rootCanvas;panel.manager=manager;panel.owner=owner;panel.shelf=shelf;
            panel.id=stableId;panel.nativeId=managerId;
            panel.cohort=extended;panel.nativeReady=visibleAndStable;panel.nativeInputReady=inputReady;
            panel.key=ProfilePrefix(Application.isMobilePlatform)+stableId+".";panel.minimizeVerified=minimizeVerified;
            panel.defaultScale=visual.localScale.x;
            panel.defaultCenter=panel.ReadCenter();
            panel.bound=true;
            Debug.Log("[Gesture Pilot] Bound native visual "+stableId,visual);
            return true;
        }

        public static string ProfilePrefix(bool mobile) => mobile?"SPARK.GestureUnified.v1.Mobile.":"SPARK.GestureUnified.v1.Desktop.";
        public static bool OwnsGeometry(RectTransform visual)
        {
            var w=visual?visual.GetComponent<SparkGestureWindow>():null;
            return w && w.ready && w.isActiveAndEnabled && w.CohortReady();
        }

        static bool HasClippingAncestor(RectTransform visual)
        {
            for(var t=visual.parent;t;t=t.parent)
                if(t.GetComponent<Mask>() || t.GetComponent<RectMask2D>())return true;
            return false;
        }

        public static bool LegacySafe(RectTransform visual,bool allowDisabledExact)
        {
            if(!visual)return false;
            foreach(var legacy in visual.GetComponentsInParent<SparkAdaptivePanel>(true))
                if(legacy && (legacy.enabled || (legacy.Toolbar && legacy.Toolbar.gameObject.activeSelf) ||
                   (legacy.ResizeGrip && legacy.ResizeGrip.gameObject.activeSelf)))return false;
            foreach(var legacy in visual.GetComponentsInChildren<SparkAdaptivePanel>(true))
                if(legacy && (legacy.enabled || (legacy.Toolbar && legacy.Toolbar.gameObject.activeSelf) ||
                   (legacy.ResizeGrip && legacy.ResizeGrip.gameObject.activeSelf)))return false;
            return true;
        }

        // Native drawer animation has exclusive geometry ownership from this point.
        // The closed or animating visual is never clamped back onto the screen.
        public static void NativeWillWrite(RectTransform visual)
        {
            if(!visual)return;
            var window=visual.GetComponent<SparkGestureWindow>();
            if(window && window.cohort)window.YieldNative(true);
        }

        void YieldNative(bool preserveX=false)
        {
            if(!ready && a==None && b==None)return;
            Cancel();settle=false;maximized=false;
            if(root)
            {
                var scale=root.localScale;
                root.localScale=new Vector3(defaultScale,defaultScale,scale.z);
                // A native animation interpolates from the current x; ordinary visibility
                // transitions must restore both axes or the next default pose would drift.
                var pos=preserveX?new Vector2(root.anchoredPosition.x,nativeAnchor.y):nativeAnchor;
                root.anchoredPosition=pos;
            }
            Flush();ready=false;
        }

        public static bool IsNeutral(Transform window,Transform hit)
        {
            if(!window || !hit || window.GetComponent<Selectable>() || window.GetComponent<ScrollRect>() || (window!=hit&&!hit.IsChildOf(window)))return false;
            for(var t=hit;t&&t!=window;t=t.parent)
            {
                if(t.GetComponent<Selectable>() || t.GetComponent<ScrollRect>() ||
                   t.GetComponent<EventTrigger>() ||
                   ExecuteEvents.GetEventHandler<IPointerClickHandler>(t.gameObject)==t.gameObject ||
                   ExecuteEvents.GetEventHandler<IDragHandler>(t.gameObject)==t.gameObject ||
                   ExecuteEvents.GetEventHandler<IScrollHandler>(t.gameObject)==t.gameObject ||
                   ExecuteEvents.GetEventHandler<IPointerDownHandler>(t.gameObject)==t.gameObject)
                    return false;
            }
            return true;
        }

        bool Gate() => bound && ready && isActiveAndEnabled && Application.isFocused &&
            canvas && canvas.isActiveAndEnabled && manager && owner && owner.isActiveAndEnabled && !owner.GestureRouteEditing && CohortReady() &&
            (nativeInputReady==null || nativeInputReady()) &&
            (!shelf || !shelf.IsDragging) && !SignalWireBuilder.AnyWireDrawing &&
            !ProjectSpark.SmartSwitchControl.SparkSmartSwitchView.AnyBodyGestureActive &&
            !SparkAdaptiveAuthority.IsAnyGestureActive && !SparkNativeWindowBridge.IsGestureActive &&
            SparkNativeWindowBridge.ModalAllows(nativeId,false) &&
            (!captured || captured==this);

        Vector2 ReadCenter() => (Vector2)root.localPosition + root.rect.center*root.localScale.x;
        float ReadScale() => root.localScale.x/defaultScale;
        bool Local(Vector2 screen,out Vector2 point) =>
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,screen,EventCamera,out point) &&
            SparkGesturePose.Finite(point);

        bool RefreshBounds()
        {
            if(!parent || !root || !canvas || canvas.renderMode==RenderMode.WorldSpace || defaultScale<=0f) return false;
            Rect a=Screen.safeArea;
            if(!Local(a.min,out var lo)||!Local(a.max,out var hi)) return false;
            var p=parent.rect;
            // Cohort parents may be small neutral positioning roots, not clipping planes.
            // They passed the ancestor mask/layout audit, so use the converted full safe area.
            safe=cohort?Rect.MinMaxRect(Mathf.Min(lo.x,hi.x),Mathf.Min(lo.y,hi.y),Mathf.Max(lo.x,hi.x),Mathf.Max(lo.y,hi.y)):
                Rect.MinMaxRect(Mathf.Max(p.xMin,Mathf.Min(lo.x,hi.x)),Mathf.Max(p.yMin,Mathf.Min(lo.y,hi.y)),
                Mathf.Min(p.xMax,Mathf.Max(lo.x,hi.x)),Mathf.Min(p.yMax,Mathf.Max(lo.y,hi.y)));
            baseSize=root.rect.size*defaultScale;
            lastScreenSafe=a;lastScreen=new Vector2Int(Screen.width,Screen.height);lastParentSize=p.size;
            return SparkGesturePose.Valid(safe) && SparkGesturePose.Finite(baseSize) && baseSize.x>.01f && baseSize.y>.01f;
        }

        bool BoundsChanged() => lastScreenSafe!=Screen.safeArea || lastScreen.x!=Screen.width || lastScreen.y!=Screen.height ||
            lastParentSize!=parent.rect.size || baseSize!=root.rect.size*defaultScale;

        void SetTarget(Vector2 center,float scale,float max=MaxScale)
        {
            float next=SparkGesturePose.FitScale(baseSize,safe,scale,MinScale,max);
            if(next<=0f)return;
            desiredScale=next;desiredCenter=SparkGesturePose.ClampCenter(center,baseSize*next*.5f,safe);
        }

        void Write(Vector2 center,float factor)
        {
            float scale=defaultScale*factor;
            if(!SparkGesturePose.Finite(center)||!SparkGesturePose.Finite(scale)||scale<=0f)return;
            Vector3 local=root.localPosition;
            Vector2 pos=SparkGesturePose.ClampCenter(center,baseSize*factor*.5f,safe)-root.rect.center*scale;
            var prevScale=root.localScale;
            if(!Mathf.Approximately(prevScale.x,scale)||!Mathf.Approximately(prevScale.y,scale))
                root.localScale=new Vector3(scale,scale,prevScale.z);
            if(((Vector2)local-pos).sqrMagnitude>.000001f)
                root.localPosition=new Vector3(pos.x,pos.y,local.z);
        }

        void InitializePose()
        {
            if(cohort)
            {
                if(!CohortReady())return;
                nativeAnchor=root.anchoredPosition;defaultScale=root.localScale.x;defaultCenter=ReadCenter();
            }
            ready=RefreshBounds();
            if(!ready)return;
            bool existing=PlayerPrefs.HasKey(key+"scale")&&PlayerPrefs.HasKey(key+"x")&&PlayerPrefs.HasKey(key+"y");
            float stored=PlayerPrefs.GetFloat(key+"scale",1f);
            var uv=new Vector2(PlayerPrefs.GetFloat(key+"x",.5f),PlayerPrefs.GetFloat(key+"y",.5f));
            existing=existing&&SparkGesturePose.Finite(stored)&&stored>0f&&stored<=MaxScale&&SparkGesturePose.Finite(uv)&&
                uv.x>=0&&uv.x<=1&&uv.y>=0&&uv.y<=1;
            SetTarget(existing?SparkGesturePose.Denormalize(uv,safe):defaultCenter,existing?stored:1f);
            Write(desiredCenter,desiredScale);
            RememberNormal();
        }

        void RememberNormal()
        {
            normalCenter=desiredCenter;normalScale=desiredScale;
            normalizedNormal=SparkGesturePose.Normalize(normalCenter,safe);hasNormal=true;
        }
        void SaveNormal()
        {
            if(!ready || maximized || !hasNormal)return;
            PlayerPrefs.SetFloat(key+"x",normalizedNormal.x);PlayerPrefs.SetFloat(key+"y",normalizedNormal.y);
            PlayerPrefs.SetFloat(key+"scale",normalScale);savePending=true;
        }
        void Flush() { if(savePending){PlayerPrefs.Save();savePending=false;} }
        float Slop => Mathf.Clamp(Screen.dpi>0?8f*Screen.dpi/160f:12f,6f,36f);
        public void OnPointerDown(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Right)
            {
                if(Gate() && a==None && minimizeVerified && IsNeutral(root,e.pointerCurrentRaycast.gameObject?e.pointerCurrentRaycast.gameObject.transform:null)){right=e.pointerId;downScreen=e.position;}
                return;
            }
            if(e.button!=PointerEventData.InputButton.Left || !Gate() ||
               !IsNeutral(root,e.pointerCurrentRaycast.gameObject?e.pointerCurrentRaycast.gameObject.transform:null) ||
               !Local(e.position,out var point) || e.pointerId==a || e.pointerId==b) return;
            // Existing native control owns the pointer if its down was not on our neutral body.
            if(a==None)
            {
                captured=this;a=e.pointerId;aPos=point;startA=point;downScreen=e.position;
                downTime=Time.unscaledTime;moving=pinched=changed=rebaseAfterLift=false;settle=false;
                startCenter=ReadCenter();startScale=ReadScale();
                if(!maximized) SetTarget(startCenter,startScale);
            }
            else if(b==None && !maximized)
            {
                b=e.pointerId;bPos=point;pinched=moving=true;rebaseAfterLift=false;lastTap=-10f;
                RebasePair();
            }
        }
        public void OnInitializePotentialDrag(PointerEventData e)
        { if(e.pointerId==a||e.pointerId==b)e.useDragThreshold=false; }
        public void OnBeginDrag(PointerEventData e) { }
        public void OnDrag(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left || (e.pointerId!=a && e.pointerId!=b))return;
            if(!Gate()){Cancel();return;}
            if(!Local(e.position,out var point)){Cancel();return;}
            if(e.pointerId==a)aPos=point;else bPos=point;
            if(maximized)return;
            if(b!=None)
            {
                Vector2 mid=(aPos+bPos)*.5f;
                float distance=Vector2.Distance(aPos,bPos);
                if(startDistance<=.01f){RebasePair();return;}
                float requested=SparkGesturePose.PinchScale(startScale,startDistance,distance);
                float fit=SparkGesturePose.FitScale(baseSize,safe,requested,MinScale,MaxScale);
                if(fit<=0)return;
                SetTarget(mid+(startCenter-startMid)*(fit/startScale),fit);
                changed=true;moving=true;
            }
            else
            {
                if(!moving && (e.position-downScreen).sqrMagnitude<Slop*Slop)return;
                if(rebaseAfterLift){startCenter=ReadCenter();startScale=ReadScale();rebaseAfterLift=false;}
                moving=true;SetTarget(startCenter+aPos-startA,startScale);changed=true;
            }
        }
        void RebasePair()
        {
            startCenter=ReadCenter();startScale=ReadScale();startMid=(aPos+bPos)*.5f;
            startDistance=Vector2.Distance(aPos,bPos);SetTarget(startCenter,startScale);
        }
        public void OnPointerUp(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Right)
            {
                bool accepted=right!=None && e.pointerId==right;
                right=None;
                if(accepted && Gate() && a==None && minimizeVerified &&
                   (e.position-downScreen).sqrMagnitude<=Slop*Slop &&
                   IsNeutral(root,e.pointerCurrentRaycast.gameObject?e.pointerCurrentRaycast.gameObject.transform:null))
                    TestNativeMinimize();
                return;
            }
            End(e);
        }
        public void OnEndDrag(PointerEventData e) { if(e.button==PointerEventData.InputButton.Left)End(e); }
        void End(PointerEventData e)
        {
            if(e.pointerId!=a&&e.pointerId!=b)return;
            if(!Gate()){Cancel();return;}
            if(b!=None)
            {
                if(e.pointerId==a){a=b;aPos=bPos;}
                b=None;startA=aPos;startCenter=ReadCenter();startScale=ReadScale();
                // Keep the last pinch target if both fingers lift without another drag.
                // Rebase from the rendered pose at the first continuing drag.
                rebaseAfterLift=true;moving=true;pinched=true;
                return;
            }
            bool tap=!moving&&!pinched&&(e.position-downScreen).sqrMagnitude<=Slop*Slop &&
                IsNeutral(root,e.pointerCurrentRaycast.gameObject?e.pointerCurrentRaycast.gameObject.transform:null);
            a=b=None;if(captured==this)captured=null;
            if(changed&&!maximized){RememberNormal();SaveNormal();BeginSettle();lastTap=-10f;return;}
            if(!tap){lastTap=-10f;return;}
            float now=Time.unscaledTime;
            if(now-downTime>=.65f)
            {
                lastTap=-10f;
                if(minimizeVerified) TestNativeMinimize();

                return;
            }
            if(now-downTime>.3f){lastTap=-10f;return;}
            if(now-lastTap<=.3f&&(e.position-lastTapScreen).sqrMagnitude<=Slop*Slop*4f)
            {lastTap=-10f;ToggleMaximize();}
            else {lastTap=now;lastTapScreen=e.position;}
        }

        public bool TestNativeMinimize()
        {
            if(!Application.isPlaying || !manager || string.IsNullOrEmpty(nativeId))return false;
            var panel=manager.Find(nativeId);
            return panel && panel.AllowMinimize && manager.Minimize(nativeId);
        }

        void ToggleMaximize()
        {
            if(!maximized)
            {
                RememberNormal();maximized=true;
                SetTarget(safe.center,Mathf.Min(safe.width/baseSize.x,safe.height/baseSize.y),100f);
            }
            else
            {maximized=false;SetTarget(SparkGesturePose.Denormalize(normalizedNormal,safe),normalScale);}
            BeginSettle();
        }
        public void OnScroll(PointerEventData e)
        {
            if(!ControlHeld()||!Gate()||a!=None||maximized||!IsNeutral(root,e.pointerCurrentRaycast.gameObject?e.pointerCurrentRaycast.gameObject.transform:null)||
               Mathf.Abs(e.scrollDelta.y)<.001f||!Local(e.position,out var point))return;
            float before=desiredScale,target=SparkGesturePose.FitScale(baseSize,safe,before*Mathf.Exp(WheelSteps(e.scrollDelta.y)*.12f),MinScale,MaxScale);
            if(target<=0)return;
            SetTarget(point+(desiredCenter-point)*(target/before),target);RememberNormal();SaveNormal();BeginSettle();
        }

        public static float WheelSteps(float delta) => Mathf.Clamp(Mathf.Abs(delta)>8f?delta/120f:delta,-3f,3f);
        static bool ControlHeld()
        {
            var k=Keyboard.current;
            return k!=null && (k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed);
        }
        void BeginSettle(){settle=true;settleTime=Time.unscaledTime;}
        void Cancel()
        {
            bool active=a!=None||b!=None;
            a=b=right=None;if(captured==this)captured=null;moving=pinched=changed=rebaseAfterLift=false;lastTap=-10f;
            if(active && ready && !maximized && hasNormal){SetTarget(SparkGesturePose.Denormalize(normalizedNormal,safe),normalScale);BeginSettle();}
        }

        void LateUpdate()
        {
            if(!bound || !root || !parent)return;
            if(cohort&&!CohortReady()){YieldNative();return;}
            if(!ready){InitializePose();return;}
            if(BoundsChanged())
            {
                Cancel();if(!RefreshBounds()){ready=false;return;}
                if(maximized)SetTarget(safe.center,Mathf.Min(safe.width/baseSize.x,safe.height/baseSize.y),100f);
                else {SetTarget(SparkGesturePose.Denormalize(normalizedNormal,safe),normalScale);RememberNormal();}
                Write(desiredCenter,desiredScale);settle=false;
            }
            if(nativeInputReady!=null && !nativeInputReady())
            {
                if(a!=None)Cancel();
                if(settle){Write(desiredCenter,desiredScale);settle=false;}
                Flush();return;
            }
            if(a!=None&&!Gate())Cancel();
            if((a!=None&&moving)||settle)
            {
                float blend=1f-Mathf.Exp(-Mathf.Max(0f,Time.unscaledDeltaTime)/Response);
                if(settle&&Time.unscaledTime-settleTime>=Settle){Write(desiredCenter,desiredScale);settle=false;}
                else Write(Vector2.Lerp(ReadCenter(),desiredCenter,blend),Mathf.Lerp(ReadScale(),desiredScale,blend));
            }
            // A single save after settling, never every frame during a drag.
            if(savePending&&!settle&&a==None)Flush();
        }
        void OnDisable()
        {
            if(cohort){YieldNative();return;}
            Cancel();settle=false;
            if(ready && hasNormal){maximized=false;SetTarget(SparkGesturePose.Denormalize(normalizedNormal,safe),normalScale);Write(desiredCenter,desiredScale);}
            Flush();ready=false;
        }
        void OnApplicationPause(bool pause){if(pause){Cancel();Flush();}}
        void OnApplicationFocus(bool focus){if(!focus){Cancel();Flush();}}
        void OnApplicationQuit(){Flush();}
        void OnDestroy(){if(captured==this)captured=null;}
    }
}
