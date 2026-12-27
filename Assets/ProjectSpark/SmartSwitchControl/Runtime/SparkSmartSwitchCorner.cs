using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ProjectSpark.SmartSwitchControl
{
    /// <summary>UI-only collapse/restore control. Never invokes a native electrical switch command.</summary>
    [DisallowMultipleComponent]
    public sealed class SparkSmartSwitchCorner : MonoBehaviour, IPointerDownHandler,
        IPointerUpHandler, IPointerClickHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private SparkSmartSwitchView view;
        [SerializeField] private Button button;
        [SerializeField] private Image face;
        [SerializeField] private Text glyph;
        [SerializeField] private Text compactStatus;
        private bool armed, dragging, didDrag;
        private int pointer, revision, releasedFrame = -1;
        private static readonly Color Closed = new Color32(90, 255, 191, 255);
        private static readonly Color Open = new Color32(255, 170, 79, 255);
        private static readonly Color Neutral = new Color32(140, 235, 255, 255);
        public bool IsConfigured => view && button && face && glyph;
        public SparkSmartSwitchView View => view;
        public bool HasCompactStatus => compactStatus;
        public void ConfigureCompactStatus(Text status) { compactStatus = status; }

        public void Configure(SparkSmartSwitchView owner, Button b, Image f, Text g)
        { view = owner; button = b; face = f; glyph = g; }

        public void Disarm()
        {
            if (dragging && view) view.EndAdjustment(revision, pointer);
            armed = dragging = didDrag = false;
            releasedFrame = -1;
        }
        private void OnDisable() => Disarm();

        public void SetLayout(bool compact)
        {
            Disarm();
            RectTransform rect = (RectTransform)transform;
            rect.pivot = new Vector2(.5f, .5f);
            if (compact)
            {
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
                glyph.fontSize = 38;
            }
            else
            {
                rect.anchorMin = rect.anchorMax = Vector2.one;
                rect.sizeDelta = new Vector2(50, 50);
                rect.anchoredPosition = new Vector2(-30, -30);
                glyph.fontSize = 31;
            }
            glyph.text = compact ? "+" : "−";
            if (compactStatus)
            {
                compactStatus.gameObject.SetActive(compact);
                var g = glyph.rectTransform;
                g.anchorMin = compact ? new Vector2(0, .25f) : Vector2.zero;
                g.anchorMax = Vector2.one;
                g.offsetMin = g.offsetMax = Vector2.zero;
                if (compact) glyph.fontSize = 32;
            }
        }

        public void Draw(bool compact, bool closed, bool enabled)
        {
            if (button.interactable != enabled) Disarm();
            button.interactable = enabled;
            glyph.color = compact ? (closed ? Closed : Open) : Neutral;
            if (compactStatus)
            {
                compactStatus.text = closed ? "ON" : "OFF";
                compactStatus.color = closed ? Closed : Open;
            }
            face.color = compact
                ? (closed ? new Color32(8, 57, 61, 255) : new Color32(14, 30, 48, 255))
                : new Color32(10, 36, 54, 255);
        }

        public void SetDisabled() { Disarm(); if (button) button.interactable = false; }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || !IsConfigured ||
                !view.InUse || view.IsAdjusting || !button.interactable) return;
            if (armed && releasedFrame < 0 && pointer != e.pointerId) return;
            Disarm();
            armed = true;
            pointer = e.pointerId;
            revision = view.BindingRevision;
        }

        public void OnPointerUp(PointerEventData e)
        { if (armed && e.pointerId == pointer) releasedFrame = Time.frameCount; }

        public void OnPointerExit(PointerEventData e)
        {
            // Keep a compact tile's pointer captured while the player pulls it.
            // EventSystem will not send a click to this corner after a release elsewhere.
            if (armed && e.pointerId == pointer && (!view || !view.IsCompact)) Disarm();
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (!armed || e.pointerId != pointer || !view || view.BindingRevision != revision) return;
            didDrag = true;
            if (!view.IsCompact || !view.HasAdjustment || !button.interactable) return;
            dragging = view.BeginAdjustment(revision, pointer, false, e.pressPosition);
            if (dragging) OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (!dragging || e.pointerId != pointer || !view) return;
            if (!view.UpdateAdjustment(revision, pointer, e.position)) Disarm();
        }

        public void OnEndDrag(PointerEventData e)
        { if (e.pointerId == pointer) Disarm(); }

        public void OnPointerClick(PointerEventData e)
        {
            if (!armed || didDrag || e.pointerId != pointer || e.button != PointerEventData.InputButton.Left ||
                releasedFrame != Time.frameCount) return;
            int originalRevision = revision;
            Disarm();
            if (button && button.interactable && view && view.BindingRevision == originalRevision)
                view.RequestPresentationToggle(originalRevision);
        }
    }
}
