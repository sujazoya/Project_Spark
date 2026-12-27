using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using ProjectSpark.Gameplay;
using UnityEngine.InputSystem;
using ProjectSpark.AdaptiveUI.GesturePilot;

namespace ProjectSpark.SmartSwitchControl
{
    /// <summary>One editor-baked, reusable, pointer-safe screen-space button.</summary>
    [DisallowMultipleComponent]
    public sealed class SparkSmartSwitchView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private Image face;
        [SerializeField] private Image indicator;
        [SerializeField] private Text title;
        [SerializeField] private Text action;
        [SerializeField] private SparkSmartSwitchCorner corner;
        [SerializeField] private SparkSmartSwitchAdjustmentHandle moveHandle;
        [SerializeField] private SparkSmartSwitchAdjustmentHandle resizeHandle;
        private const int NoPointer=int.MinValue;
        private static SparkSmartSwitchView bodyCapture;
        public static bool AnyBodyGestureActive => bodyCapture && bodyCapture.adjusting;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetBodyCapture()=>bodyCapture=null;
        private int first=NoPointer,second=NoPointer;
        private Vector2 firstPoint,secondPoint;
        private float pinchStart;
        private bool bodyDragged;
        private bool BodyAllowed => HasAdjustment && !compact && owner && target &&
            group && group.interactable && group.blocksRaycasts && Application.isFocused &&
            !SparkGestureWindow.AnyWindowGestureActive && (!bodyCapture || bodyCapture==this);
        private bool adjusting;
        private int adjustmentRevision, adjustmentPointer;
        [SerializeField] private Vector2 expandedSize = new Vector2(226, 102);
        private bool compact, presentationReady;
        private int bindingRevision;
        private static readonly Vector2 CompactSize = new Vector2(76, 76);
        private SparkSmartSwitchHud owner;
        private SparkSwitch target;
        private SparkSwitch pressedTarget;
        private bool pressedState, lastClosed, lastEnabled, rendered;
        private int pressedPointer, releasedFrame = -1;
        private float rejectUntil;

        private static readonly Color OffFace = new Color32(14, 25, 43, 252);
        private static readonly Color OnFace = new Color32(8, 53, 58, 252);
        private static readonly Color OffLight = new Color32(255, 170, 79, 255);
        private static readonly Color OnLight = new Color32(90, 255, 191, 255);
        private static readonly Color RejectFace = new Color32(122, 41, 43, 250);
        public RectTransform Rect => (RectTransform)transform;
        public bool InUse => target;
        public bool HasCorner => corner && corner.IsConfigured && corner.View == this;
        public RectTransform TitleRect => title ? title.rectTransform : null;
        public RectTransform ActionRect => action ? action.rectTransform : null;
        public bool HasAdjustment => HasCorner && moveHandle && resizeHandle && moveHandle != resizeHandle &&
            moveHandle.IsConfigured && resizeHandle.IsConfigured &&
            moveHandle.View == this && resizeHandle.View == this && !moveHandle.IsResize && resizeHandle.IsResize;
        public bool IsAdjusting => adjusting;
        public int BindingRevision => bindingRevision;
        public void ConfigureAdjustments(SparkSmartSwitchAdjustmentHandle move, SparkSmartSwitchAdjustmentHandle resize)
        { moveHandle = move; resizeHandle = resize; }

        private bool CanAdjust(int revision) => revision == bindingRevision && HasAdjustment &&
            owner && target && group.interactable && group.blocksRaycasts;

        internal bool BeginAdjustment(int revision, int pointer, bool resize, Vector2 screen)
        {
            if (adjusting || !CanAdjust(revision) || !owner.BeginAdjustment(target, this, revision, pointer, resize, screen))
                return false;
            Disarm();
            // Cancel competing pressed UI regions, never cancel the originating grip.
            if (!compact)
            {
                corner.Disarm();
                if (resize) moveHandle.CancelPending(); else resizeHandle.CancelPending();
            }
            adjusting = true;
            adjustmentRevision = revision;
            adjustmentPointer = pointer;
            button.interactable = false;
            return true;
        }

        internal bool UpdateAdjustment(int revision, int pointer, Vector2 screen)
        {
            if (!adjusting || revision != adjustmentRevision || pointer != adjustmentPointer) return false;
            if (CanAdjust(revision) && owner.UpdateAdjustment(target, this, revision, pointer, screen)) return true;
            CancelAdjustment();
            return false;
        }

        internal void EndAdjustment(int revision, int pointer)
        {
            if (adjusting && adjustmentRevision == revision && adjustmentPointer == pointer) CancelAdjustment();
        }

        private void CancelAdjustment()
        {
            if (!adjusting) return;
            if (owner && target) owner.EndAdjustment(target, this, adjustmentRevision, adjustmentPointer);
            adjusting = false;
            if(bodyCapture==this)bodyCapture=null;
            Disarm();
            if (button) button.interactable = !compact && group && group.interactable && group.blocksRaycasts;
        }

        internal void ResetAdjustment(int revision)
        {
            if (!adjusting && CanAdjust(revision)) owner.ResetAdjustment(target, this, revision);
        }
        public bool IsCompact => compact;
        public void ConfigureCorner(SparkSmartSwitchCorner control, Vector2 originalSize)
        { corner = control; expandedSize = originalSize; }

        // Presentation state is owned by the candidate, not by a reused pool slot.
        public void SetPresentation(bool requestedCompact)
        {
            if (!HasCorner) return; // V1 prefab remains usable until explicitly upgraded.
            if(HasAdjustment)
            {
                if(moveHandle.gameObject.activeSelf)moveHandle.gameObject.SetActive(false);
                if(resizeHandle.gameObject.activeSelf)resizeHandle.gameObject.SetActive(false);
            }
            if (presentationReady && compact == requestedCompact) return;
            ClearBody();
            CancelAdjustment();
            compact = requestedCompact;
            presentationReady = true;
            unchecked { bindingRevision++; }
            Disarm();
            corner.Disarm();
            Rect.sizeDelta = compact ? CompactSize : expandedSize;
            title.gameObject.SetActive(!compact);
            action.gameObject.SetActive(!compact);
            indicator.gameObject.SetActive(!compact);
            face.raycastTarget = !compact;
            // Corner has its own raycast surface; the collapsed body is never a power toggle.
            button.interactable = false;
            corner.SetLayout(compact);
            if (HasAdjustment)
            {
                moveHandle.gameObject.SetActive(false);
                resizeHandle.gameObject.SetActive(false);
            }
            rendered = false;
            rejectUntil = 0;
        }

        public void RequestPresentationToggle(int revision)
        {
            if (adjusting || revision != bindingRevision || !HasCorner || !target || !owner ||
                !group.interactable || !group.blocksRaycasts) return;
            owner.TryTogglePresentation(target, this);
        }
        public Vector2 ApplyTouchScale(float minLocalHeight, float userScale = 1f, Vector2 safeSize = default)
        {
            Vector2 size = Rect.rect.size;
            float floor = minLocalHeight / Mathf.Max(1f, size.y);
            // Keep the smallest interactive grip touch-friendly.
            if (HasCorner && !compact) floor = Mathf.Max(floor, minLocalHeight * .72f / 50f);
            float scale = Mathf.Max(floor, Mathf.Max(1f, floor) * SparkSmartSwitchRules.ClampUserScale(userScale));
            // Do not enlarge beyond the available screen. If even minimum touch size cannot fit,
            // leave the touch floor intact so the placement system safely suppresses this control.
            if (safeSize.x > 0 && safeSize.y > 0)
                scale = Mathf.Max(floor, Mathf.Min(scale, Mathf.Min(safeSize.x / Mathf.Max(1f, size.x),
                    safeSize.y / Mathf.Max(1f, size.y))));
            Vector3 desired = new Vector3(scale, scale, 1);
            if ((Rect.localScale - desired).sqrMagnitude > .0001f) Rect.localScale = desired;
            return size * scale;
        }
        public bool IsConfigured => button && group && face && indicator && title && action;

        public void Configure(Button b, CanvasGroup g, Image f, Image lamp, Text heading, Text text)
        { button = b; group = g; face = f; indicator = lamp; title = heading; action = text; }

        private void OnDisable() => CancelPointerGestures();
        private void OnApplicationFocus(bool focused) { if (!focused) CancelPointerGestures(); }
        private void OnApplicationPause(bool paused) { if (paused) CancelPointerGestures(); }
        private void CancelPointerGestures()
        {
            ClearBody();
            CancelAdjustment();
            Disarm();
            if (corner) corner.Disarm();
            if (moveHandle) moveHandle.SetEnabled(false);
            if (resizeHandle) resizeHandle.SetEnabled(false);
            rendered = false;
        }
        private void Disarm() { pressedTarget = null; releasedFrame = -1; }

        public void Bind(SparkSmartSwitchHud hud, SparkSwitch source, string label)
        {
            ClearBody();
            CancelAdjustment();
            owner = hud; target = source; Disarm(); rendered = false; rejectUntil = 0;
            unchecked { bindingRevision++; }
            if (corner) corner.Disarm();
            title.text = label;
            gameObject.SetActive(true);
        }

        public void Release()
        {
            ClearBody();
            CancelAdjustment();
            owner = null; target = null; Disarm(); rendered = false;
            unchecked { bindingRevision++; }
            if (corner) corner.SetDisabled();
            if (moveHandle) moveHandle.SetEnabled(false);
            if (resizeHandle) resizeHandle.SetEnabled(false);
            if (button) button.interactable = false;
            if (group) { group.blocksRaycasts = false; group.interactable = false; }
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        public void Draw(bool closed, bool enabled)
        {
            if (rendered && (lastClosed != closed || lastEnabled != enabled))
            {
                Disarm(); // A changed state or permission invalidates an in-flight tap.
                if(!enabled){ClearBody();CancelAdjustment();}
                if (corner && (!adjusting || !enabled)) corner.Disarm();
            }
            if (!rendered || lastClosed != closed || lastEnabled != enabled)
            {
                lastClosed = closed;
                lastEnabled = enabled;
                rendered = true;
                group.alpha = enabled ? 1f : .46f;
                group.interactable = enabled;
                group.blocksRaycasts = enabled;
                if (!enabled) { ClearBody(); CancelAdjustment(); }
                button.interactable = enabled && !compact && !adjusting;
                if (HasAdjustment)
                {
                    moveHandle.SetEnabled(false);
                    resizeHandle.SetEnabled(false);
                }
                if (HasCorner) corner.Draw(compact, closed, enabled);
                action.text = closed ? "ON  ·  OPEN" : "OFF  ·  CLOSE";
                indicator.color = closed ? OnLight : OffLight;
                face.color = closed ? OnFace : OffFace;
            }
            if (rejectUntil > 0 && Time.unscaledTime >= rejectUntil)
            {
                rejectUntil = 0;
                face.color = lastClosed ? OnFace : OffFace;
            }
        }

        public void ShowRejected()
        {
            Disarm();
            rejectUntil = Time.unscaledTime + .35f;
            face.color = RejectFace;
        }

        private void ClearBody()
        {
            first=second=NoPointer;bodyDragged=false;pinchStart=0;
            if(bodyCapture==this)bodyCapture=null;
        }
        private bool StartBody(int pointer,Vector2 position)
        {
            if(!BodyAllowed || !BeginAdjustment(bindingRevision,pointer,false,position))return false;
            bodyCapture=this;bodyDragged=true;return true;
        }
        private void AbortBody()
        {
            CancelAdjustment();ClearBody();Disarm();
        }
        public void OnPointerDown(PointerEventData e)
        {
            if(HasAdjustment && !compact && !BodyAllowed)return;
            if(e.button==PointerEventData.InputButton.Left && BodyAllowed)
            {
                if(first==NoPointer && !adjusting)
                {
                    first=e.pointerId;firstPoint=e.position;bodyDragged=false;
                }
                else if(first!=e.pointerId && second==NoPointer)
                {
                    second=e.pointerId;secondPoint=e.position;
                    Vector2 mid=(firstPoint+secondPoint)*.5f;
                    bodyDragged=true;Disarm();
                    if(!adjusting && !StartBody(first,mid)){AbortBody();return;}
                    pinchStart=Vector2.Distance(firstPoint,secondPoint);
                    if(!owner.RebaseBodyAdjustment(target,this,bindingRevision,adjustmentPointer,first,mid))
                    {AbortBody();return;}
                    return;
                }
                else if(e.pointerId!=first)return;
            }
            if (adjusting || compact || e.button != PointerEventData.InputButton.Left || !target ||
                !button.interactable || !group.blocksRaycasts) return;
            // Keep ownership with the first finger while it is pressed.
            if (pressedTarget && releasedFrame < 0 && pressedPointer != e.pointerId) return;
            Disarm();
            pressedTarget = target;
            pressedState = target.IsClosed;
            pressedPointer = e.pointerId;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Left && (e.pointerId==first || e.pointerId==second))
            {
                if(bodyDragged || adjusting || second!=NoPointer)
                {
                    Disarm();
                    if(second!=NoPointer)
                    {
                        if(e.pointerId==first){first=second;firstPoint=secondPoint;}
                        second=NoPointer;pinchStart=0;
                        if(!adjusting || !owner.RebaseBodyAdjustment(target,this,bindingRevision,adjustmentPointer,first,firstPoint))
                            AbortBody();
                        else adjustmentPointer=first;
                        return;
                    }
                    AbortBody();return;
                }
                ClearBody();
            }
            if (pressedTarget && e.pointerId == pressedPointer) releasedFrame = Time.frameCount;
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left || (e.pointerId!=first && e.pointerId!=second))return;
            bodyDragged=true;Disarm();
            if(!adjusting && !StartBody(first,e.pressPosition)){AbortBody();return;}
            OnDrag(e);
        }
        public void OnDrag(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left || (e.pointerId!=first && e.pointerId!=second) || !adjusting)return;
            if(!BodyAllowed){AbortBody();return;}
            if(e.pointerId==first)firstPoint=e.position;else secondPoint=e.position;
            Vector2 mid=second==NoPointer?firstPoint:(firstPoint+secondPoint)*.5f;
            if(second!=NoPointer && pinchStart<8f)
            {
                pinchStart=Vector2.Distance(firstPoint,secondPoint);
                if(pinchStart<8f)return;
                if(!owner.RebaseBodyAdjustment(target,this,bindingRevision,adjustmentPointer,first,mid))AbortBody();
                return;
            }
            float ratio=second==NoPointer?1f:Mathf.Max(.01f,Vector2.Distance(firstPoint,secondPoint)/pinchStart);
            if(!owner.UpdateBodyAdjustment(target,this,bindingRevision,adjustmentPointer,mid,ratio))AbortBody();
        }
        // PointerUp owns the two-to-one transition; EndDrag must not end the remaining finger.
        public void OnEndDrag(PointerEventData e) { }
        public void OnScroll(PointerEventData e)
        {
            var keyboard=Keyboard.current;
            if(!BodyAllowed || adjusting || first!=NoPointer || keyboard==null ||
               !(keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed))return;
            float steps=e.scrollDelta.y;
            if(Mathf.Abs(steps)>8f)steps/=120f;
            if(Mathf.Abs(steps)<.001f)return;
            owner.BodyWheel(target,this,bindingRevision,Mathf.Exp(Mathf.Clamp(steps,-3f,3f)*.12f));
        }

        public void OnPointerExit(PointerEventData e)
        {
            if (pressedTarget && e.pointerId == pressedPointer) Disarm();
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || e.pointerId != pressedPointer ||
                releasedFrame != Time.frameCount) return;
            SparkSwitch armed = pressedTarget;
            Disarm(); // One native command per accepted press and release; no programmatic button fallback.
            if ((HasAdjustment && !BodyAllowed) || adjusting || compact || !armed || armed != target || !owner || !button.interactable ||
                armed.IsClosed != pressedState) return;
            if (!owner.TryToggle(armed, this)) ShowRejected();
        }
    }
}
