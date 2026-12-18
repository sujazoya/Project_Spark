using UnityEngine;
using UnityEngine.EventSystems;
namespace ProjectSpark.Gameplay.Shelf
{
    [DisallowMultipleComponent]
    public sealed class SparkDigitalShelfWindowHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler, IInitializePotentialDragHandler
    {
        [SerializeField] private SparkDigitalShelfV3Panel panel;
        [SerializeField] private bool resize;
        [SerializeField] private int edgeX,edgeY;
        private int pointer=int.MinValue;
        private float lastTap=-10f;
        private Vector2 lastPosition;
        public void Configure(SparkDigitalShelfV3Panel owner,bool isResize)=>Configure(owner,isResize?1:0,isResize?-1:0);
        public void Configure(SparkDigitalShelfV3Panel owner,int x,int y){panel=owner;edgeX=x;edgeY=y;resize=x!=0||y!=0;}
        public void OnInitializePotentialDrag(PointerEventData e){e.useDragThreshold=true;}
        public void OnBeginDrag(PointerEventData e)
        {lastTap=-10f;if(pointer!=int.MinValue||!panel)return;int x=edgeX,y=edgeY;if(resize&&x==0&&y==0){x=1;y=-1;}if(panel.BeginWindowGesture(e,x,y))pointer=e.pointerId;}
        public void OnDrag(PointerEventData e){if(pointer==e.pointerId&&panel)panel.MoveWindowGesture(e);}
        public void OnEndDrag(PointerEventData e){if(pointer!=e.pointerId)return;if(panel)panel.EndWindowGesture(pointer);pointer=int.MinValue;}
        public void OnPointerClick(PointerEventData e)
        {if(resize||!panel||e.button!=PointerEventData.InputButton.Left||e.dragging)return;float now=Time.unscaledTime;if(now-lastTap<=.35f&&(e.position-lastPosition).sqrMagnitude<=1600f){lastTap=-10f;panel.ResetWindow();}else{lastTap=now;lastPosition=e.position;}}
        private void ReleasePointer(){if(pointer!=int.MinValue&&panel)panel.EndWindowGesture(pointer);pointer=int.MinValue;lastTap=-10f;}
        private void OnDisable()=>ReleasePointer();
        private void OnApplicationFocus(bool focused){if(!focused)ReleasePointer();}
    }
}
