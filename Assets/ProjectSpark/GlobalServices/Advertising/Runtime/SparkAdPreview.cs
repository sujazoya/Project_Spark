using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
namespace ProjectSpark.GlobalServices.Advertising
{
    public sealed class SparkAdPreview:MonoBehaviour
    {
        public TMP_FontAsset font;
        public bool Built {get;private set;}
        public int SimulatedAttempts {get;private set;}
        public string LastDecision {get;private set;}="None";
        readonly SparkAdInput input=new SparkAdInput();
        SparkAdSession session=new SparkAdSession();
        double clock=0;
        TMP_Text status; RectTransform body;
        readonly Color cyan=new Color(.35f,.87f,1f), panel=new Color(.055f,.15f,.21f), dark=new Color(.02f,.055f,.085f);
        void Start(){Build();}
        RectTransform Child(Transform parent,string name){var o=new GameObject(name,typeof(RectTransform));o.transform.SetParent(parent,false);return (RectTransform)o.transform;}
        void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
        void Height(RectTransform r,float h){var l=r.gameObject.AddComponent<LayoutElement>();l.minHeight=h;l.preferredHeight=h;l.flexibleHeight=0;}
        TMP_Text Text(Transform p,string value,float size,float h){var r=Child(p,"Label");Height(r,h);var t=r.gameObject.AddComponent<TextMeshProUGUI>();if(font!=null)t.font=font;t.text=value;t.fontSize=size;t.color=cyan;t.raycastTarget=false;t.alignment=TextAlignmentOptions.MidlineLeft;return t;}
        void Button(Transform p,string name,Action action){var r=Child(p,name);Height(r,42);var im=r.gameObject.AddComponent<Image>();im.color=panel;var b=r.gameObject.AddComponent<Button>();b.targetGraphic=im;b.onClick.AddListener(()=>{action();Refresh();});var t=Child(r,"Text");Stretch(t);var label=t.gameObject.AddComponent<TextMeshProUGUI>();if(font!=null)label.font=font;label.text=name;label.fontSize=19;label.color=Color.white;label.alignment=TextAlignmentOptions.Center;label.raycastTarget=false;}
        void Row(params (string,Action)[] items){var r=Child(body,"Controls");Height(r,44);var l=r.gameObject.AddComponent<HorizontalLayoutGroup>();l.spacing=6;l.childControlWidth=true;l.childForceExpandWidth=true;l.childControlHeight=true;l.childForceExpandHeight=false;foreach(var item in items)Button(r,item.Item1,item.Item2);}
        public void Build(){if(Built)return;var root=Child(transform,"Sentinel Ad Lab Canvas");var c=root.gameObject.AddComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;var scaler=root.gameObject.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=0;root.gameObject.AddComponent<GraphicRaycaster>();
            var bg=Child(root,"Background");Stretch(bg);bg.gameObject.AddComponent<Image>().color=dark;
            var view=Child(bg,"Viewport");Stretch(view);view.offsetMin=new Vector2(24,20);view.offsetMax=new Vector2(-24,-20);view.gameObject.AddComponent<Image>().color=dark;view.gameObject.AddComponent<RectMask2D>();var scroll=view.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.viewport=view;
            body=Child(view,"Content");body.anchorMin=new Vector2(0,1);body.anchorMax=Vector2.one;body.pivot=new Vector2(.5f,1);body.offsetMin=body.offsetMax=Vector2.zero;var layout=body.gameObject.AddComponent<VerticalLayoutGroup>();layout.spacing=7;layout.padding=new RectOffset(14,14,10,10);layout.childControlHeight=true;layout.childForceExpandHeight=false;layout.childControlWidth=true;layout.childForceExpandWidth=true;body.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;scroll.content=body;
            Text(body,"SPARK // AD NETWORK",34,47);Text(body,"SARABIX INTERACTIVE  /  LOCAL POLICY SIMULATION  /  NO ADS OR REWARDS",18,30);
            status=Text(body,"",21,116);
            Row(("Enable / disable",()=>input.enabled=!input.enabled),("Consent",()=>input.consent=!input.consent),("Audience",()=>input.audienceApproved=!input.audienceApproved),("Online",()=>input.online=!input.online));
            Row(("Menu",()=>input.context=SparkAdContext.Menu),("Level select",()=>input.context=SparkAdContext.LevelSelection),("Level complete",()=>input.context=SparkAdContext.LevelComplete));
            Row(("Construction",()=>input.context=SparkAdContext.Construction),("Measurement",()=>input.context=SparkAdContext.Measurement),("Teaching",()=>input.context=SparkAdContext.Teaching));
            Row(("Robot motion",()=>input.context=SparkAdContext.RobotMotion),("Warning",()=>input.context=SparkAdContext.Warning),("Busy",()=>input.busy=!input.busy));
            Row(("Ownership known",()=>input.entitlementKnown=!input.entitlementKnown),("Ad-free",()=>input.adFree=!input.adFree),("Reward opt-in",()=>input.optIn=!input.optIn),("Banner space",()=>input.bannerSpaceReserved=!input.bannerSpaceReserved));
            Row(("Rewarded",()=>input.format=SparkAdFormat.Rewarded),("Interstitial",()=>input.format=SparkAdFormat.Interstitial),("Banner",()=>input.format=SparkAdFormat.Banner),("App open",()=>input.format=SparkAdFormat.AppOpen));
            Row(("Simulate attempt",Attempt),("Finish mock ad",()=>session.Finish()),("Advance 180s",()=>clock+=180),("Reset simulation",()=>{session=new SparkAdSession();clock=0;SimulatedAttempts=0;LastDecision="None";}));
            Text(body,"PROTECTED: production ads / real rewards / paid ownership changes BLOCKED",19,40);Built=true;Refresh();}
        void Attempt(){LastDecision=session.Evaluate(input,clock).ToString();SimulatedAttempts++;if(input.format!=SparkAdFormat.Banner&&session.TryReserve(input,clock))LastDecision="Simulated reservation only";}
        void Refresh(){if(status==null)return;status.text=$"{input.context} / {input.format}  |  {session.Evaluate(input,clock)}\nEnabled {input.enabled}  Consent {input.consent}  Audience {input.audienceApproved}  Online {input.online}  Busy {input.busy}\nOwnership {input.entitlementKnown}  Ad-free {input.adFree}  Opt-in {input.optIn}  Banner space {input.bannerSpaceReserved}\nClock {clock}s   Interstitial {session.Interstitials}/3   Rewarded {session.Rewards}/5   Last: {LastDecision}";}
    }
}
