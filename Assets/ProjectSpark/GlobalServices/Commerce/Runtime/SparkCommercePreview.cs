using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace ProjectSpark.GlobalServices.Commerce
{
    // Isolated presentation only: no SDK calls, player data, or entitlement mutation.
    public sealed class SparkCommercePreview : MonoBehaviour
    {
        [SerializeField] SparkCommerceCatalog catalog;
        [SerializeField] TMP_FontAsset font;
        [SerializeField] Color accent = new Color(.30f,.88f,1f);
        public bool Built { get; private set; }
        public int ProductCount { get; private set; }
        public PreviewState State { get; private set; }
        public int Selected { get; private set; } = -1;
        public SparkCommerceCatalog Catalog { get => catalog; set => catalog=value; }
        TextMeshProUGUI detail;
        Canvas previewCanvas;
        CommerceProduct[] products;
        void Start()
        {
            if (Built) return;
            products = catalog != null ? catalog.products : SparkCommercePolicy.Defaults();
            if (!SparkCommercePolicy.ValidCatalog(products)) { Debug.LogWarning("[Spark Commerce] Invalid preview catalog.",this); return; }
            var c = new GameObject("Commerce Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            c.transform.SetParent(transform,false);
            previewCanvas = c.GetComponent<Canvas>();
            previewCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            ApplyPresentationRestriction();
            var scaler=c.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution=new Vector2(1280,720); scaler.matchWidthOrHeight=0.5f;
            var root=Panel(c.transform,"Shell",new Color(.025f,.065f,.10f)); Stretch(root,0,0,1,1,16);
            var vertical=root.gameObject.AddComponent<VerticalLayoutGroup>(); vertical.padding=new RectOffset(18,18,14,14); vertical.spacing=8; vertical.childControlWidth=true; vertical.childControlHeight=true; vertical.childForceExpandHeight=false; vertical.childForceExpandWidth=true;
            Label(root,"SPARK // COMMERCE",30,42,accent);
            Label(root,"SARABIX INTERACTIVE  /  DEVELOPMENT PREVIEW  /  REAL PURCHASES LOCKED",17,32,Color.white);
            var strip=Panel(root,"Accent line",accent); Height(strip,2);
            var scroll=Panel(root,"Product catalog",new Color(.045f,.12f,.17f)); var le=scroll.gameObject.AddComponent<LayoutElement>(); le.flexibleHeight=1; le.minHeight=90;
            var view=Panel(scroll,"Viewport",Color.clear); Stretch(view,0,0,1,1,8); view.gameObject.AddComponent<RectMask2D>();
            var content=new GameObject("Cards",typeof(RectTransform)).GetComponent<RectTransform>(); content.SetParent(view,false); content.anchorMin=new Vector2(0,1); content.anchorMax=new Vector2(1,1); content.pivot=new Vector2(.5f,1); content.anchoredPosition=Vector2.zero; content.sizeDelta=Vector2.zero;
            var list=content.gameObject.AddComponent<VerticalLayoutGroup>(); list.spacing=6; list.padding=new RectOffset(4,4,4,4); list.childControlHeight=true; list.childControlWidth=true; list.childForceExpandHeight=false; list.childForceExpandWidth=true;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            var sr=scroll.gameObject.AddComponent<ScrollRect>(); sr.viewport=view; sr.content=content; sr.horizontal=false; sr.movementType=ScrollRect.MovementType.Clamped;
            for(int i=0;i<products.Length;i++){ int n=i; var p=products[i]; Button(content,p.title+"  |  "+(p.kind==CommerceKind.Subscription?"MEMBERSHIP":"ONE-TIME")+"  |  PRICE UNSET",()=>Select(n),52); }
            detail=Label(root,"Select a product to inspect its proposal.",19,78,Color.white); detail.enableWordWrapping=true;
            var controls=Panel(root,"Controls",new Color(.045f,.12f,.17f)); Height(controls,54); var row=controls.gameObject.AddComponent<HorizontalLayoutGroup>(); row.spacing=8; row.padding=new RectOffset(4,4,4,4); row.childControlWidth=true; row.childControlHeight=true; row.childForceExpandWidth=true; row.childForceExpandHeight=true;
            Button(controls,"SIMULATE PENDING",()=>Simulate(PreviewState.Pending),42);
            Button(controls,"SIMULATE ACTIVE",()=>Simulate(PreviewState.Active),42);
            Button(controls,"SIMULATE REVOKED",()=>Simulate(PreviewState.Revoked),42);
            var actions=Panel(root,"Actions",new Color(.045f,.12f,.17f)); Height(actions,48); var ar=actions.gameObject.AddComponent<HorizontalLayoutGroup>(); ar.spacing=8; ar.childControlWidth=true; ar.childControlHeight=true; ar.childForceExpandWidth=true;
            Button(actions,"BUY / BLOCKED",null,44); Button(actions,"RESTORE / BLOCKED",null,44); Button(actions,"CLEAR SIMULATION",()=>{State=PreviewState.Locked; Refresh();},44);
            Label(root,"PREVIEW ONLY  /  No purchases, no real entitlements, no player-save changes",16,30,accent);
            ProductCount=products.Length; Built=true; Select(0);
        }
        void LateUpdate() => ApplyPresentationRestriction();
        void ApplyPresentationRestriction()
        {
            if (!previewCanvas) return;
            bool visible = !ProjectSpark.AbsoluteV13.SparkV13RemoteClient.BlocksStore;
            if (previewCanvas.enabled != visible) previewCanvas.enabled = visible;
        }
        void Select(int i){Selected=i;State=PreviewState.Locked;Refresh();}
        void Simulate(PreviewState s){if(Selected>=0){State=s;Refresh();}}
        void Refresh(){if(detail==null||Selected<0)return; var p=products[Selected]; bool access=SparkCommercePolicy.PreviewAccess(State,200,100,p.kind); detail.text=p.title+" — "+p.description+"\nSIMULATION: "+State+"  |  Preview access: "+(access?"YES":"NO")+"  |  Real access: BLOCKED";}
        RectTransform Panel(Transform parent,string name,Color color){var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);go.GetComponent<Image>().color=color;return go.GetComponent<RectTransform>();}
        static void Stretch(RectTransform r,float x,float y,float x2,float y2,float pad){r.anchorMin=new Vector2(x,y);r.anchorMax=new Vector2(x2,y2);r.offsetMin=new Vector2(pad,pad);r.offsetMax=new Vector2(-pad,-pad);}
        static void Height(RectTransform r,float h){var l=r.gameObject.AddComponent<LayoutElement>();l.minHeight=h;l.preferredHeight=h;l.flexibleHeight=0;}
        TextMeshProUGUI Label(Transform parent,string text,int size,float h,Color color){var go=new GameObject("Label",typeof(RectTransform),typeof(TextMeshProUGUI));go.transform.SetParent(parent,false);var t=go.GetComponent<TextMeshProUGUI>();if(font!=null)t.font=font;t.text=text;t.fontSize=size;t.color=color;t.alignment=TextAlignmentOptions.MidlineLeft;t.raycastTarget=false;Height(go.GetComponent<RectTransform>(),h);return t;}
        void Button(Transform parent,string text,Action click,float h){var r=Panel(parent,text,new Color(.09f,.24f,.31f));Height(r,h);var b=r.gameObject.AddComponent<Button>();b.targetGraphic=r.GetComponent<Image>();b.interactable=click!=null;if(click!=null)b.onClick.AddListener(()=>click());var t=Label(r,text,17,h,accent);t.alignment=TextAlignmentOptions.Center;t.enableAutoSizing=true;t.fontSizeMin=10;t.fontSizeMax=17;Stretch(t.rectTransform,0,0,1,1,6);}
    }
}
