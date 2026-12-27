using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ProjectSpark.SmartSwitchControl
{
    /// <summary>Dedicated editor-baked grip; UI drag/resize never goes through the power button.</summary>
    [DisallowMultipleComponent]
    public sealed class SparkSmartSwitchAdjustmentHandle : MonoBehaviour, IPointerDownHandler,
        IPointerUpHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private SparkSmartSwitchView view;
        [SerializeField] private Image hitArea;
        [SerializeField] private Text glyph;
        [SerializeField] private bool resize;
        private bool enabledForInput, armed, dragging, didDrag;
        private int pointer, revision, releasedFrame = -1, lastTapRevision = -1;
        private float lastTap = -10f;
        private static readonly Color IdleGlyph = new Color32(110, 219, 244, 255);
        private static readonly Color ActiveGlyph = new Color32(218, 255, 255, 255);
        private static readonly Color GripFace = new Color32(9, 27, 43, 210);
        private static readonly Color ActiveFace = new Color32(14, 112, 137, 245);

        public SparkSmartSwitchView View => view;
        public bool IsResize => resize;
        public bool IsConfigured => view && hitArea && glyph;
        public bool InputEnabled => enabledForInput;

        public void Configure(SparkSmartSwitchView owner, Image hit, Text label, bool isResize)
        { view = owner; hitArea = hit; glyph = label; resize = isResize; }

        public void SetEnabled(bool allowed)
        {
            if (!allowed) { Disarm(); lastTapRevision = -1; }
            enabledForInput = allowed;
            if (hitArea) hitArea.raycastTarget = allowed;
        }

        private void SetHighlight(bool active)
        {
            if (hitArea) hitArea.color = resize ? (active ? ActiveFace : GripFace) :
                (active ? new Color32(25, 140, 175, 65) : new Color32(18, 86, 111, 14));
            if (glyph) glyph.color = active ? ActiveGlyph : IdleGlyph;
        }

        private void Disarm()
        {
            if (dragging && view) view.EndAdjustment(revision, pointer);
            armed = dragging = didDrag = false;
            releasedFrame = -1;
            SetHighlight(false);
        }

        internal void CancelPending() { Disarm(); lastTapRevision = -1; }

        private void OnDisable()
        {
            Disarm();
            lastTapRevision = -1;
            enabledForInput = false;
            if (hitArea) hitArea.raycastTarget = false;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (!IsConfigured || !enabledForInput || !view.InUse || view.IsCompact || view.IsAdjusting ||
                e.button != PointerEventData.InputButton.Left) return;
            if (armed && releasedFrame < 0 && pointer != e.pointerId) return;
            Disarm();
            armed = true; pointer = e.pointerId; revision = view.BindingRevision;
            SetHighlight(true);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (!armed || e.pointerId != pointer || !enabledForInput || !view ||
                view.BindingRevision != revision) return;
            didDrag = true; // Even a rejected adjustment must not become a reset tap.
            lastTapRevision = -1;
            dragging = view.BeginAdjustment(revision, pointer, resize, e.pressPosition);
            if (dragging) OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (!dragging || e.pointerId != pointer || !view) return;
            if (!view.UpdateAdjustment(revision, pointer, e.position)) Disarm();
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (e.pointerId == pointer) Disarm();
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (!armed || e.pointerId != pointer) return;
            releasedFrame = Time.frameCount;
            if (!dragging) SetHighlight(false);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (!armed || didDrag || !enabledForInput || e.pointerId != pointer ||
                e.button != PointerEventData.InputButton.Left || releasedFrame != Time.frameCount) return;
            int originalRevision = revision;
            Disarm();
            if (resize || !view || view.BindingRevision != originalRevision) return;
            float now = Time.unscaledTime;
            // Binding-scoped double tap, not the EventSystem's previous pooled-target click count.
            if (lastTapRevision == originalRevision && now - lastTap <= .38f)
            {
                lastTapRevision = -1;
                view.ResetAdjustment(originalRevision);
            }
            else { lastTap = now; lastTapRevision = originalRevision; }
        }
    }
}
