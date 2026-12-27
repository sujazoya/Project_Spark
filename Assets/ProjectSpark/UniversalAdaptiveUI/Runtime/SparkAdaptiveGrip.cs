using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectSpark.AdaptiveUI
{
    [DisallowMultipleComponent]
    public sealed class SparkAdaptiveGrip : MonoBehaviour, IPointerDownHandler,IPointerUpHandler,IPointerClickHandler,IBeginDragHandler,IDragHandler,IEndDragHandler,IScrollHandler
    {
        [SerializeField] private SparkAdaptivePanel owner;
        [SerializeField] private bool resize;
        [SerializeField] private Image graphic;
        private static readonly Color Idle = new Color32(10,37,55,248), Active = new Color32(19,105,129,255);
        public SparkAdaptivePanel Owner=>owner;
        public bool IsResize=>resize;
        public void Configure(SparkAdaptivePanel panel,bool isResize,Image image){owner=panel;resize=isResize;graphic=image;}
        public void Highlight(bool active){if(graphic)graphic.color=active?Active:Idle;}
        public void OnPointerDown(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left||!owner)return;
            if(owner.BeginPointer(this,e.pointerId,e.position))Highlight(true);
        }
        public void OnPointerClick(PointerEventData e) { /* Consume a grip tap; never forward to a native parent button. */ }
        public void OnBeginDrag(PointerEventData e){OnDrag(e);}
        public void OnDrag(PointerEventData e){if(owner)owner.MovePointer(this,e.pointerId,e.position);}
        public void OnPointerUp(PointerEventData e){if(owner)owner.EndPointer(this,e.pointerId);}
        public void OnEndDrag(PointerEventData e){if(owner)owner.EndPointer(this,e.pointerId);}
        public void OnScroll(PointerEventData e){if(owner&&!resize)owner.WheelZoom(e.scrollDelta.y);}
        private void OnDisable(){if(owner)owner.CancelSource(this);Highlight(false);}
    }
}
