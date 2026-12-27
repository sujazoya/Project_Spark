using UnityEngine;
using UnityEngine.EventSystems;
namespace ProjectSpark.AdaptiveUI
{
    public sealed class SparkNativeWindowGrip : MonoBehaviour, IPointerDownHandler,IPointerUpHandler,IPointerClickHandler,IBeginDragHandler,IDragHandler,IEndDragHandler,IScrollHandler
    {
        [SerializeField] SparkNativeWindowSlot slot;
        [SerializeField] bool resize;
        public void Configure(SparkNativeWindowSlot owner,bool isResize){slot=owner;resize=isResize;}
        public void OnPointerDown(PointerEventData e){if(e.button==PointerEventData.InputButton.Left&&slot)slot.Begin(e.pointerId,e.position,resize);}
        public void OnBeginDrag(PointerEventData e){OnDrag(e);}
        public void OnDrag(PointerEventData e){if(slot)slot.Move(e.pointerId,e.position);}
        public void OnPointerUp(PointerEventData e){if(slot)slot.End(e.pointerId);}
        public void OnEndDrag(PointerEventData e){if(slot)slot.End(e.pointerId);}
        public void OnPointerClick(PointerEventData e){if(slot&&!resize&&!e.dragging&&e.button==PointerEventData.InputButton.Left)slot.ToggleChrome();}
        public void OnScroll(PointerEventData e){if(slot&&!resize)slot.Wheel(e.scrollDelta.y);}
        void OnDisable(){if(slot)slot.CancelGesture();}
    }
}
