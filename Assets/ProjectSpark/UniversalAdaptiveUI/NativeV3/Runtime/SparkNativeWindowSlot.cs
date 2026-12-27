using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ProjectSpark.UIManagement;
using AAAUI.VFX;

namespace ProjectSpark.AdaptiveUI
{
    [DisallowMultipleComponent]
    public sealed class SparkNativeWindowSlot : MonoBehaviour
    {
        [SerializeField] RectTransform chrome,resize,carrier;
        [SerializeField] CanvasGroup carrierGroup;
        [SerializeField] Text title,readout;
        [SerializeField] Button minus,plus,minimize,maximize,reset,lockButton;
        [SerializeField] Text minimizeText,maximizeText,lockText;
        [SerializeField] float smoothing=.045f;
        SparkNativeWindowHost host;
        SparkNativeWindowBridge.Registration binding;
        RectTransform root,parent,carrierHome;
        Canvas sourceCanvas;
        readonly Vector3[] corners=new Vector3[4];
        readonly List<SparkAdaptivePanel> legacy=new List<SparkAdaptivePanel>(4);
        readonly List<CanvasGroup> groups=new List<CanvasGroup>(8);
        struct Pose
        {
            public Vector3 anchored,scale;
            public Vector2 size;
            public static Pose Read(RectTransform r)=>new Pose{anchored=r.anchoredPosition3D,scale=r.localScale,size=r.sizeDelta};
            public void Apply(RectTransform r){r.sizeDelta=size;r.localScale=scale;r.anchoredPosition3D=anchored;}
        }
        [Serializable] class Layout
        {
            public int version=1;
            public float x=.5f,y=.5f,w=1,h=1,zoom=1;
            public bool locked,custom;
        }
        Pose native,lastWritten;
        Layout layout=new Layout(),beforeMax;
        bool written,initialized,usingCarrier,custom,locked,maxed,folded,visible,wasNativeVisible;
        bool legacySuspended,readoutDirty;
        int originalIndex,writeConflicts,reportedConflicts,lastPercent=-1;
        Rect safe;
        Vector2 displayCenter,displaySize,desiredCenter,desiredSize,dragPoint,startCenter,startRatio,startMid;
        float displayZoom=1,desiredZoom=1,startZoom,startDistance;
        const int None=int.MinValue;
        int a=None,b=None;
        bool resizing,changed;
        Vector2 aScreen,bScreen;
        Camera eventCamera;
        bool nativeMinimized;
        bool expandedChrome,chromeConfigured;
        RectTransform dragArea;
        Vector2 fullChromeSize,fullDragSize,fullDragPosition,fullTitleSize,fullTitlePosition;
        public bool Editing=>host&&host.IsSelected(this);
        public void ToggleChrome(){if(Allowed()&&host)host.ToggleSelection(this);}
        string prefs;
        public bool Bound=>binding!=null;
        public RectTransform Root=>root;
        public string Key=>binding?.key;
        public bool HasPointer=>a!=None;
        public bool Owns(int id)=>id!=None&&(a==id||b==id);
        public bool HitChrome(Vector2 point)=>ChromeVisible&&(RectTransformUtility.RectangleContainsScreenPoint(chrome,point,null)||(resize&&resize.gameObject.activeSelf&&RectTransformUtility.RectangleContainsScreenPoint(resize,point,null)));
        public bool ChromeVisible=>chrome&&chrome.gameObject.activeSelf;
        public bool IsConfigured=>chrome&&resize&&carrier&&carrierGroup&&title&&readout&&minus&&plus&&minimize&&maximize&&reset&&lockButton&&minimizeText&&maximizeText&&lockText;
        public void Configure(RectTransform header,RectTransform grip,RectTransform neutral,CanvasGroup group,Text caption,Text status,
            Button zoomMinus,Button zoomPlus,Button fold,Button max,Button rst,Button lockControl,Text foldLabel,Text maxLabel,Text lockLabel)
        {chrome=header;resize=grip;carrier=neutral;carrierGroup=group;title=caption;readout=status;minus=zoomMinus;plus=zoomPlus;minimize=fold;maximize=max;reset=rst;lockButton=lockControl;minimizeText=foldLabel;maximizeText=maxLabel;lockText=lockLabel;}
        public static string Validate(RectTransform r)
        {
            if(!r||!(r.parent is RectTransform))return "Visual must have RectTransform parent";
            var c=r.GetComponentInParent<Canvas>(true);
            if(!c||!c.rootCanvas||c.rootCanvas.renderMode==RenderMode.WorldSpace||c.rootCanvas.transform==r)return "Root/world-space Canvas excluded";
            var cr=c.rootCanvas.transform as RectTransform;
            if(cr&&cr.rect.width>1&&cr.rect.height>1&&r.rect.width>=cr.rect.width*.9f&&r.rect.height>=cr.rect.height*.9f)return "Near-fullscreen visual excluded";
            if(c.rootCanvas.renderMode==RenderMode.ScreenSpaceCamera&&!c.rootCanvas.worldCamera)return "UI camera missing";
            if(r.GetComponent<Selectable>()||r.GetComponent<ScrollRect>()||r.GetComponent<ContentSizeFitter>()||r.GetComponent<AspectRatioFitter>())return "Control or layout-driven root";
            var pl=r.parent.GetComponent<LayoutGroup>();var le=r.GetComponent<LayoutElement>();
            if(pl&&pl.enabled&&(!le||!le.ignoreLayout))return "Parent layout owns geometry";
            for(var t=r.transform;t&&t!=c.rootCanvas.transform;t=t.parent)
            {
                if(t!=r&&(t.GetComponent<Mask>()||t.GetComponent<RectMask2D>()||t.GetComponent<ScrollRect>()))return "Clipped ancestor; choose outer visual root";
                if(Quaternion.Angle(t.localRotation,Quaternion.identity)>.1f||t.localScale.x<=0||t.localScale.y<=0)return "Rotated/mirrored hierarchy";
                foreach(var m in t.GetComponents<MonoBehaviour>())
                    if(m&&m.GetType().Name.StartsWith("SparkSmartSwitch",StringComparison.Ordinal))return "Dedicated Smart Switch HUD";
            }
            return null;
        }
        public void AttachHost(SparkNativeWindowHost owner)
        {
            host=owner;carrierHome=carrier?carrier.parent as RectTransform:null;
            dragArea=title?title.transform.parent as RectTransform:null;
            if(!chromeConfigured&&chrome&&dragArea&&title)
            {
                chromeConfigured=true;
                fullChromeSize=chrome.sizeDelta;fullDragSize=dragArea.sizeDelta;fullDragPosition=dragArea.anchoredPosition;
                fullTitleSize=title.rectTransform.sizeDelta;fullTitlePosition=title.rectTransform.anchoredPosition;
                expandedChrome=true;SetChromeMode(false);
            }
            Show(false,false);
        }
        void SetChromeMode(bool expanded)
        {
            if(expandedChrome==expanded||!dragArea)return;
            expandedChrome=expanded;
            chrome.sizeDelta=expanded?fullChromeSize:new Vector2(168,44);
            dragArea.sizeDelta=expanded?fullDragSize:new Vector2(160,36);
            dragArea.anchoredPosition=expanded?fullDragPosition:Vector2.zero;
            title.rectTransform.sizeDelta=expanded?fullTitleSize:new Vector2(150,34);
            title.rectTransform.anchoredPosition=expanded?fullTitlePosition:Vector2.zero;
            title.alignment=expanded?TextAnchor.MiddleLeft:TextAnchor.MiddleCenter;
            if(binding!=null)title.text=expanded?binding.label:"EDIT · "+binding.label;
            readout.gameObject.SetActive(expanded);
            minus.gameObject.SetActive(expanded);plus.gameObject.SetActive(expanded);
            minimize.gameObject.SetActive(expanded);maximize.gameObject.SetActive(expanded);
            reset.gameObject.SetActive(expanded);lockButton.gameObject.SetActive(expanded);
        }
        internal bool Bind(SparkNativeWindowBridge.Registration target)
        {
            if(!IsConfigured||!target.root)return false;
            binding=target;root=target.root;parent=root.parent as RectTransform;
            sourceCanvas=root.GetComponentInParent<Canvas>(true);native=Pose.Read(root);
            prefs="Spark.NativeWindow.v3."+target.key;
            layout=new Layout();custom=locked=maxed=folded=initialized=written=nativeMinimized=false;
            writeConflicts=reportedConflicts=0;lastPercent=-1;visible=false;beforeMax=null;wasNativeVisible=false;
            try{if(PlayerPrefs.HasKey(prefs)){var x=JsonUtility.FromJson<Layout>(PlayerPrefs.GetString(prefs));if(Valid(x))layout=x;}}catch(Exception){layout=new Layout();}
            custom=layout.custom;locked=layout.locked;
            title.text=expandedChrome?target.label:"EDIT · "+target.label;
            // Existing V1/V2 adapters are disabled only while this particular V3 root is owned.
            var ancestor=root.GetComponentInParent<SparkAdaptivePanel>(true);
            if(ancestor)legacy.Add(ancestor);
            foreach(var item in root.GetComponentsInChildren<SparkAdaptivePanel>(true))if(item&&!legacy.Contains(item))legacy.Add(item);
            foreach(var item in legacy)host.SuspendLegacy(item);legacySuspended=true;
            native=Pose.Read(root);
            // Carrier mode is explicit and only defaulted for the inspected Engineering workspace writer.
            usingCarrier=target.mode==SparkNativeGeometryMode.NeutralCarrier&&carrier&&carrierHome;
            if(usingCarrier)
            {
                originalIndex=root.GetSiblingIndex();
                carrier.SetParent(parent,false);carrier.SetSiblingIndex(originalIndex);
                carrier.anchorMin=Vector2.zero;carrier.anchorMax=Vector2.one;carrier.pivot=parent.pivot;
                carrier.offsetMin=carrier.offsetMax=Vector2.zero;carrier.localScale=Vector3.one;carrier.localRotation=Quaternion.identity;
                carrierGroup.alpha=1;carrierGroup.interactable=carrierGroup.blocksRaycasts=true;
                carrier.gameObject.SetActive(true);
                root.SetParent(carrier,false);native.Apply(root);
            }
            groups.Clear();groups.AddRange(root.GetComponentsInParent<CanvasGroup>(true));
            return true;
        }
        static bool Valid(Layout x)=>x!=null&&x.version==1&&SparkAdaptiveGeometry.Finite(new Vector2(x.x,x.y))&&
            SparkAdaptiveGeometry.Finite(new Vector2(x.w,x.h))&&SparkAdaptiveGeometry.Finite(x.zoom);
        bool Safe()
        {
            if(!root||!parent||!sourceCanvas||!sourceCanvas.rootCanvas)return false;
            var c=sourceCanvas.rootCanvas;eventCamera=c.renderMode==RenderMode.ScreenSpaceOverlay?null:c.worldCamera;
            Rect s=Screen.safeArea;var margin=new Vector2(10,55);
            if(s.width<=2*margin.x||s.height<=2*margin.y)margin=new Vector2(4,4);
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,s.min+margin,eventCamera,out var lo)||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,s.max-margin,eventCamera,out var hi))return false;
            safe=Rect.MinMaxRect(Mathf.Min(lo.x,hi.x),Mathf.Min(lo.y,hi.y),Mathf.Max(lo.x,hi.x),Mathf.Max(lo.y,hi.y));return safe.width>1&&safe.height>1;
        }
        bool ToParent(Vector2 screen,out Vector2 p)=>RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,screen,eventCamera,out p);
        Vector2 Center()=>parent.InverseTransformPoint(root.TransformPoint(root.rect.center));
        Vector2 NativeSize()=>Vector2.Scale(((RectTransform)root.parent).rect.size,root.anchorMax-root.anchorMin)+native.size;
        Vector2 BaseScale()=>new Vector2(Mathf.Max(.001f,Mathf.Abs(native.scale.x)),Mathf.Max(.001f,Mathf.Abs(native.scale.y)));
        float Fit(Vector2 size,float zoom)
        {
            var plane=Vector2.Scale(size,BaseScale());
            return Mathf.Max(.02f,Mathf.Min(Mathf.Clamp(zoom,.55f,maxed?5f:2.2f),Mathf.Min(safe.width/Mathf.Max(1,plane.x),safe.height/Mathf.Max(1,plane.y))));
        }
        Vector2 ClampCenter(Vector2 center,Vector2 size,float zoom)
        {
            var half=Vector2.Scale(size,BaseScale())*zoom*.5f;
            return SparkAdaptiveGeometry.ClampCenter(center,Rect.MinMaxRect(-half.x,-half.y,half.x,half.y),safe);
        }
        public static bool NativeStateAllows(bool registered,SparkUIPanelState state)
            =>!registered||state==SparkUIPanelState.Open||state==SparkUIPanelState.Opening;
        bool NativeVisible()
        {
            if(!root||!root.gameObject.activeInHierarchy||!sourceCanvas||!sourceCanvas.isActiveAndEnabled||!sourceCanvas.rootCanvas.isActiveAndEnabled)return false;
            foreach(var group in groups)
            {
                if(!group||!group.isActiveAndEnabled||group==carrierGroup)continue;
                if(group.alpha<=.01f)return false;
                if(group.ignoreParentGroups)break;
            }
            return true;
        }
        bool Allowed()=>Bound&&root&&visible&&SparkNativeWindowBridge.ModalAllows(binding.nativeId,binding.modal)&&
            Application.isFocused&&host&&host.Arranging&&SparkNativeWindowBridge.CanCapture(this);
        void ObserveNative()
        {
            if(usingCarrier){native=Pose.Read(root);return;}
            Pose actual=Pose.Read(root);
            if(!written){native=actual;return;}
            bool changedNative=false;
            if((actual.anchored-lastWritten.anchored).sqrMagnitude>.05f){native.anchored=actual.anchored;changedNative=true;}
            if((actual.scale-lastWritten.scale).sqrMagnitude>.00001f){native.scale=actual.scale;changedNative=true;}
            if((actual.size-lastWritten.size).sqrMagnitude>.05f){native.size=actual.size;changedNative=true;}
            if(changedNative)writeConflicts++;
        }
        void InitializePose()
        {
            ObserveNative();var size=NativeSize();
            if(size.x<10||size.y<10)return;
            displayCenter=Center();displaySize=size;displayZoom=1;initialized=true;
            if(!custom){layout.x=SparkAdaptiveGeometry.Normalize(displayCenter,safe).x;layout.y=SparkAdaptiveGeometry.Normalize(displayCenter,safe).y;}
        }
        internal void Tick()
        {
            if(!Bound||!root||!parent)return;
            var layoutOwner=parent.GetComponent<LayoutGroup>();var element=root.GetComponent<LayoutElement>();
            if(layoutOwner&&layoutOwner.enabled&&(!element||!element.ignoreLayout)){host.Report(Key,"Native parent layout activated; V3 released");Unbind();return;}
            if(root.parent!=(usingCarrier?carrier:parent))
            {host.Report(Key,"Native parent changed; V3 released");Unbind();return;}
            var nativePanel=SparkNativeWindowBridge.GetNative(binding.nativeId);
            if(nativeMinimized&&(!nativePanel||nativePanel.State!=SparkUIPanelState.Minimized))nativeMinimized=false;
            bool actual=NativeVisible()&&NativeStateAllows(nativePanel!=null,nativePanel?nativePanel.State:SparkUIPanelState.Open);
            if(nativeMinimized&&nativePanel&&nativePanel.State==SparkUIPanelState.Minimized)actual=false;
            bool modal=SparkNativeWindowBridge.ModalAllows(binding.nativeId,binding.modal)&&!SignalWireBuilder.AnyWireDrawing;
            visible=modal&&(actual||nativeMinimized);
            if(!visible){CancelGesture();Show(false,false);wasNativeVisible=false;if(host)host.Forget(this);return;}
            if(!actual&&nativeMinimized)
            {
                if(host.Arranging){SetChromeMode(Editing);Show(PlaceChrome(true),false);RefreshButtons(true);}
                else Show(false,false);
                return;
            }
            if(!Safe()){Show(false,false);return;}
            if(!wasNativeVisible){initialized=false;wasNativeVisible=true;}
            ObserveNative();
            if(!initialized)InitializePose();
            if(!initialized){Show(false,false);return;}
            if(HasPointer&&!Allowed())CancelGesture();
            var authored=NativeSize();
            if(authored.x<10||authored.y<10){Show(false,false);return;}
            // Direct mode composes player geometry after native layout. Carrier mode never writes the native root.
            if(custom||maxed)
            {
                Vector2 ratio=usingCarrier?Vector2.one*Mathf.Clamp(layout.w,.45f,2.4f):new Vector2(Mathf.Clamp(layout.w,.45f,2.4f),Mathf.Clamp(layout.h,.45f,2.4f));
                desiredSize=usingCarrier?authored:Vector2.Scale(authored,ratio);
                float targetZoom=maxed?5f:Mathf.Clamp(layout.zoom,.55f,2.2f)*(usingCarrier?ratio.x:1f);
                desiredZoom=Fit(desiredSize,targetZoom);
                desiredCenter=ClampCenter(maxed?safe.center:SparkAdaptiveGeometry.Denormalize(new Vector2(layout.x,layout.y),safe),desiredSize,desiredZoom);
                float blend=1-Mathf.Exp(-Time.unscaledDeltaTime/Mathf.Max(.01f,smoothing));
                displayCenter=Vector2.Lerp(displayCenter,desiredCenter,blend);
                displaySize=Vector2.Lerp(displaySize,desiredSize,blend);
                displayZoom=Mathf.Lerp(displayZoom,desiredZoom,blend);
                if((displayCenter-desiredCenter).sqrMagnitude<.04f)displayCenter=desiredCenter;
                if((displaySize-desiredSize).sqrMagnitude<.04f)displaySize=desiredSize;
                if(Mathf.Abs(displayZoom-desiredZoom)<.001f)displayZoom=desiredZoom;
                Apply();
            }
            if(writeConflicts-reportedConflicts>=120){reportedConflicts=writeConflicts;host.Report(Key,"Native geometry writes reconciled: "+writeConflicts+"; consider reviewed carrier mode");}
            if(!host.Arranging){CancelGesture();Show(false,false);return;}
            SetChromeMode(Editing);
            bool positioned=PlaceChrome(folded);
            Show(positioned,positioned&&Editing&&!folded&&!nativeMinimized&&!locked&&!maxed);
            if(positioned)RefreshButtons(false);
        }
        void Apply()
        {
            float z=Fit(displaySize,displayZoom);
            var center=ClampCenter(displayCenter,displaySize,z);
            if(usingCarrier)
            {
                Vector2 c=(Vector2)root.localPosition+Vector2.Scale(root.rect.center,new Vector2(root.localScale.x,root.localScale.y));
                var scale=new Vector3(z,z,1);
                if((carrier.localScale-scale).sqrMagnitude>.000001f)carrier.localScale=scale;
                var pos=(Vector3)(center-c*z);
                if((carrier.localPosition-pos).sqrMagnitude>.0001f)carrier.localPosition=pos;
                return;
            }
            if(Mathf.Abs(root.rect.width-displaySize.x)>.05f)root.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,displaySize.x);
            if(Mathf.Abs(root.rect.height-displaySize.y)>.05f)root.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,displaySize.y);
            Vector2 scale2=BaseScale()*z;
            var localScale=new Vector3(scale2.x,scale2.y,native.scale.z);
            if((root.localScale-localScale).sqrMagnitude>.000001f)root.localScale=localScale;
            Vector2 pivot=center-Vector2.Scale(root.rect.center,scale2);
            var local=new Vector3(pivot.x,pivot.y,root.localPosition.z);
            if((root.localPosition-local).sqrMagnitude>.0001f)root.localPosition=local;
            lastWritten=Pose.Read(root);written=true;
        }
        bool PlaceChrome(bool detached)
        {
            var plane=host.Plane;if(!plane)return false;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(plane,Screen.safeArea.min,null,out var lo)||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(plane,Screen.safeArea.max,null,out var hi))return false;
            Vector2 leftTop=Vector2.zero,rightBottom=Vector2.zero;
            if(!detached)
            {
                root.GetWorldCorners(corners);
                Vector2 tl=RectTransformUtility.WorldToScreenPoint(eventCamera,corners[1]);
                Vector2 br=RectTransformUtility.WorldToScreenPoint(eventCamera,corners[3]);
                if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(plane,tl,null,out leftTop)||
                    !RectTransformUtility.ScreenPointToLocalPointInRectangle(plane,br,null,out rightBottom))return false;
                if(rightBottom.x<=lo.x||leftTop.x>=hi.x||leftTop.y<=lo.y||rightBottom.y>=hi.y)return false;
            }
            float w=hi.x-lo.x,h=hi.y-lo.y;
            float scale=Mathf.Min(1f,Mathf.Max(.05f,Mathf.Min(w/chrome.rect.width,h/chrome.rect.height)*.92f));
            chrome.localScale=new Vector3(scale,scale,1);
            float width=chrome.rect.width*scale,height=chrome.rect.height*scale;
            Vector2 center=detached?chrome.anchoredPosition:
                new Vector2(Editing?(leftTop.x+rightBottom.x)*.5f:rightBottom.x-width*.5f,leftTop.y+height*.5f+3);
            if(!detached&&center.y+height*.5f>hi.y)center.y=leftTop.y-height*.5f-3;
            center=host.ReserveChrome(center,new Vector2(width,height),lo,hi,!HasPointer&&!Editing);
            if((chrome.anchoredPosition-center).sqrMagnitude>.01f)chrome.anchoredPosition=center;
            if(!detached)
            {
                float gripScale=Mathf.Min(1f,Mathf.Max(.05f,Mathf.Min(w/resize.rect.width,h/resize.rect.height)*.92f));
                resize.localScale=new Vector3(gripScale,gripScale,1);
                Vector2 half=resize.rect.size*gripScale*.5f;
                Vector2 rp=new Vector2(Mathf.Clamp(rightBottom.x,lo.x+half.x,Mathf.Max(lo.x+half.x,hi.x-half.x)),
                    Mathf.Clamp(rightBottom.y-half.y,lo.y+half.y,Mathf.Max(lo.y+half.y,hi.y-half.y)));
                if(Editing&&!locked&&!maxed)rp=host.ReserveChrome(rp,half*2,lo,hi,false);
                if((resize.anchoredPosition-rp).sqrMagnitude>.01f)resize.anchoredPosition=rp;
            }
            return true;
        }
        void Show(bool header,bool grip)
        {if(chrome&&chrome.gameObject.activeSelf!=header)chrome.gameObject.SetActive(header);if(resize&&resize.gameObject.activeSelf!=grip)resize.gameObject.SetActive(grip);}
        void RefreshButtons(bool minimized)
        {
            int percent=Mathf.RoundToInt((custom?displayZoom:1f)*100);
            if(percent!=lastPercent){readout.text=percent+"%";lastPercent=percent;}
            var panel=SparkNativeWindowBridge.GetNative(binding.nativeId);
            bool enabled=Allowed()&&!locked&&!minimized&&!folded;
            minus.interactable=plus.interactable=maximize.interactable=enabled;
            reset.interactable=Allowed()&&!minimized;lockButton.interactable=Allowed()&&!minimized;
            minimize.interactable=Allowed()&&(minimized||folded||(panel&&panel.AllowMinimize&&!panel.AlwaysVisible&&panel.IsVisible)||usingCarrier);
            minimizeText.text=minimized||folded?"+":"−";maximizeText.text=maxed?"↙":"□";lockText.text=locked?"UNLOCK":"LOCK";
        }
        void Rebase()
        {
            if(!ToParent(aScreen,out dragPoint))return;
            startCenter=SparkAdaptiveGeometry.Denormalize(new Vector2(layout.x,layout.y),safe);
            startRatio=new Vector2(layout.w,layout.h);startZoom=layout.zoom;
            if(b!=None&&ToParent(bScreen,out var second)){startMid=(dragPoint+second)*.5f;startDistance=Mathf.Max(1,Vector2.Distance(dragPoint,second));}
        }
        public void Begin(int id,Vector2 screen,bool resizeGesture)
        {
            if(!Editing||!Allowed()||locked||maxed||!initialized||((nativeMinimized||folded)&&resizeGesture)||!SparkNativeWindowBridge.CanCapture(this))return;
            if(a!=None){if(b==None&&!resizing&&!resizeGesture&&!nativeMinimized&&!folded&&a!=id){b=id;bScreen=screen;Rebase();}return;}
            if(!Safe())return;
            if(!custom){displayCenter=Center();displaySize=NativeSize();displayZoom=1;Vector2 n=SparkAdaptiveGeometry.Normalize(displayCenter,safe);layout.x=n.x;layout.y=n.y;}
            a=id;aScreen=screen;resizing=resizeGesture;changed=false;Rebase();SparkNativeWindowBridge.Capture(this);
            var m=SparkUIManager.Instance;var p=SparkNativeWindowBridge.GetNative(binding.nativeId);
            if(m&&p&&p.IsVisible)m.BringToFront(p.Id);
            // Chrome ordering only; never reorder native Canvas layers.
            host.Promote(this);
        }
        public void Move(int id,Vector2 screen)
        {
            if(!Owns(id))return;
            if(!Allowed()){CancelGesture();return;}
            Vector2 oldScreen=id==a?aScreen:bScreen;
            if(id==a)aScreen=screen;else bScreen=screen;
            if(!ToParent(aScreen,out var local))return;
            if((nativeMinimized||folded)&&id==a&&host.Plane&&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(host.Plane,oldScreen,null,out var oldLocal)&&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(host.Plane,screen,null,out var newLocal)&&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(host.Plane,Screen.safeArea.min,null,out var lo)&&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(host.Plane,Screen.safeArea.max,null,out var hi))
            {
                Vector2 pos=chrome.anchoredPosition+newLocal-oldLocal,half=chrome.rect.size*.5f;
                chrome.anchoredPosition=new Vector2(Mathf.Clamp(pos.x,lo.x+half.x,Mathf.Max(lo.x+half.x,hi.x-half.x)),
                    Mathf.Clamp(pos.y,lo.y+half.y,Mathf.Max(lo.y+half.y,hi.y-half.y)));
            }
            custom=layout.custom=changed=true;
            Vector2 center=startCenter;
            if(b!=None&&ToParent(bScreen,out var second))
            {
                layout.zoom=Mathf.Clamp(startZoom*Vector2.Distance(local,second)/startDistance,.55f,2.2f);
                center=(local+second)*.5f+(startCenter-startMid)*(layout.zoom/Mathf.Max(.05f,startZoom));
            }
            else if(resizing)
            {
                Vector2 delta=local-dragPoint,size=NativeSize();
                Vector2 scaled=Vector2.Scale(size,BaseScale())*Mathf.Max(.1f,displayZoom);
                if(usingCarrier)
                {layout.w=layout.h=Mathf.Clamp(startRatio.x*(1+(delta.x-delta.y)/Mathf.Max(1,scaled.x+scaled.y)*2),.45f,2.4f);}
                else
                {layout.w=Mathf.Clamp(startRatio.x+delta.x/Mathf.Max(1,scaled.x),.45f,2.4f);layout.h=Mathf.Clamp(startRatio.y-delta.y/Mathf.Max(1,scaled.y),.45f,2.4f);}
                center=startCenter+new Vector2(delta.x*.5f,delta.y*.5f);
            }
            else center=startCenter+local-dragPoint;
            Vector2 n=SparkAdaptiveGeometry.Normalize(center,safe);layout.x=n.x;layout.y=n.y;
        }
        public void End(int id)
        {
            if(!Owns(id))return;
            if(b!=None){if(id==a){a=b;aScreen=bScreen;}b=None;Rebase();return;}
            CancelGesture();
        }
        public void CancelGesture()
        {bool save=changed;a=b=None;changed=false;SparkNativeWindowBridge.Release(this);if(save)Save();}
        public void ZoomIn()=>Wheel(1);
        public void ZoomOut()=>Wheel(-1);
        public void Wheel(float delta)
        {
            if(!Editing||!Allowed()||locked||folded||nativeMinimized||maxed||HasPointer||Mathf.Abs(delta)<.001f||!initialized)return;
            if(!custom){var n=SparkAdaptiveGeometry.Normalize(Center(),safe);layout.x=n.x;layout.y=n.y;}
            custom=layout.custom=true;layout.zoom=Mathf.Clamp(layout.zoom+Mathf.Sign(delta)*.12f,.55f,2.2f);Save();
        }
        public void ToggleLock(){if(!Allowed()||HasPointer)return;locked=layout.locked=!locked;Save();}
        public void ToggleMaximize()
        {
            if(!Allowed()||locked||HasPointer||folded||nativeMinimized||!initialized)return;
            if(!maxed){beforeMax=JsonUtility.FromJson<Layout>(JsonUtility.ToJson(layout));maxed=true;custom=true;}
            else{maxed=false;layout=beforeMax??new Layout();custom=layout.custom;locked=layout.locked;if(!custom)RestoreGeometry();}
            RefreshButtons(false);
        }
        public void ToggleMinimize()
        {
            if(!Allowed()||HasPointer)return;
            var manager=SparkUIManager.Instance;var panel=SparkNativeWindowBridge.GetNative(binding.nativeId);
            if(nativeMinimized){if(manager&&panel&&manager.Open(panel.Id))nativeMinimized=false;return;}
            if(folded){carrierGroup.alpha=1;carrierGroup.interactable=carrierGroup.blocksRaycasts=true;folded=false;return;}
            if(manager&&panel&&panel.AllowMinimize&&!panel.AlwaysVisible&&panel.IsVisible){nativeMinimized=manager.Minimize(panel.Id);return;}
            if(usingCarrier){carrierGroup.alpha=0;carrierGroup.interactable=carrierGroup.blocksRaycasts=false;folded=true;}
        }
        public void ResetLayout()
        {
            if(!Allowed()||HasPointer||nativeMinimized)return;
            if(folded){carrierGroup.alpha=1;carrierGroup.interactable=carrierGroup.blocksRaycasts=true;folded=false;}
            RestoreGeometry();layout=new Layout();custom=locked=maxed=false;beforeMax=null;initialized=false;
            PlayerPrefs.DeleteKey(prefs);host.MarkDirty();
        }
        void RestoreGeometry()
        {
            if(!root)return;
            if(usingCarrier&&carrier){carrier.localScale=Vector3.one;carrier.localPosition=Vector3.zero;}
            else if(written){ObserveNative();native.Apply(root);written=false;}
        }
        void Save()
        {
            if(!Bound||string.IsNullOrEmpty(prefs))return;
            var save=maxed&&beforeMax!=null?beforeMax:layout;
            // Persist geometry/lock only, not native visibility/minimized state.
            PlayerPrefs.SetString(prefs,JsonUtility.ToJson(save));host.MarkDirty();
        }
        internal void Unbind()
        {
            if(!Bound)return;
            CancelGesture();RestoreGeometry();
            if(usingCarrier&&carrier)
            {
                carrierGroup.alpha=1;carrierGroup.interactable=carrierGroup.blocksRaycasts=true;
                if(root&&parent&&root.parent==carrier){Pose pose=Pose.Read(root);root.SetParent(parent,false);root.SetSiblingIndex(originalIndex);pose.Apply(root);}
                if(carrierHome){carrier.SetParent(carrierHome,false);carrier.gameObject.SetActive(false);}
            }
            if(legacySuspended)foreach(var item in legacy)host.RestoreLegacy(item);
            if(host)host.Forget(this);legacy.Clear();groups.Clear();legacySuspended=false;binding=null;root=null;parent=null;sourceCanvas=null;
            visible=initialized=usingCarrier=folded=written=nativeMinimized=false;Show(false,false);
        }
    }
}
