using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectSpark.Gameplay.Shelf
{
    [DisallowMultipleComponent]
    public sealed class SparkDigitalShelfWindowHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        [SerializeField] private SparkDigitalShelfV3Panel panel;
        [SerializeField] private bool resize;
        private int pointer=int.MinValue;
        private float lastTap=-10f;
        private Vector2 lastPosition;
        public void Configure(SparkDigitalShelfV3Panel owner,bool isResize){panel=owner;resize=isResize;}
        public void OnBeginDrag(PointerEventData e)
        { lastTap=-10f;if(pointer==int.MinValue&&panel&&panel.BeginWindowGesture(e,resize))pointer=e.pointerId; }
        public void OnDrag(PointerEventData e)
        { if(pointer==e.pointerId&&panel)panel.MoveWindowGesture(e); }
        public void OnEndDrag(PointerEventData e)
        { if(pointer!=e.pointerId)return;if(panel)panel.EndWindowGesture(pointer);pointer=int.MinValue; }
        public void OnPointerClick(PointerEventData e)
        {
            if(resize||!panel||e.button!=PointerEventData.InputButton.Left)return;
            float now=Time.unscaledTime;
            if(now-lastTap<=.35f&&(e.position-lastPosition).sqrMagnitude<=1600f){lastTap=-10f;panel.ResetWindow();}
            else{lastTap=now;lastPosition=e.position;}
        }
        private void OnDisable(){if(pointer!=int.MinValue&&panel)panel.EndWindowGesture(pointer);pointer=int.MinValue;lastTap=-10f;}
    }
}
