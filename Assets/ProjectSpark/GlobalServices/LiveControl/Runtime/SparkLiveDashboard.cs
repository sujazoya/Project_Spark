using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace ProjectSpark.GlobalServices.LiveControl {
 [DisallowMultipleComponent] public sealed class SparkLiveDashboard:MonoBehaviour {
  public SparkLiveController controller;public TMP_FontAsset font;public bool Built{get;private set;}
  readonly Color cyan=new Color(.35f,.87f,1),panel=new Color(.06f,.16f,.22f),dark=new Color(.025f,.06f,.09f);TMP_Text status,policy,notices,events,content;RectTransform body;float nextRefresh;
  RectTransform Child(Transform p,string n){var o=new GameObject(n,typeof(RectTransform));o.transform.SetParent(p,false);return (RectTransform)o.transform;}
  void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
  void Height(RectTransform r,float h){var l=r.gameObject.AddComponent<LayoutElement>();l.minHeight=l.preferredHeight=h;l.flexibleHeight=0;}
  TMP_Text Text(Transform p,string name,string value,float size,float height){var r=Child(p,name);Height(r,height);r.gameObject.AddComponent<CanvasRenderer>();var t=r.gameObject.AddComponent<TextMeshProUGUI>();if(font!=null)t.font=font;t.richText=false;t.text=value;t.fontSize=size;t.color=cyan;t.raycastTarget=false;t.alignment=TextAlignmentOptions.MidlineLeft;return t;}
  TMP_Text Panel(string name,float h){var r=Child(body,name);Height(r,h);r.gameObject.AddComponent<CanvasRenderer>();r.gameObject.AddComponent<Image>().color=panel;var l=r.gameObject.AddComponent<VerticalLayoutGroup>();l.padding=new RectOffset(14,14,8,8);l.childControlHeight=true;l.childForceExpandHeight=false;return Text(r,"Value","",19,h-16);}
  void Button(Transform p,string name,Action act){var r=Child(p,name);Height(r,48);r.gameObject.AddComponent<CanvasRenderer>();var im=r.gameObject.AddComponent<Image>();im.color=panel;var b=r.gameObject.AddComponent<Button>();b.targetGraphic=im;b.onClick.AddListener(()=>{if(controller!=null&&controller.isolatedPreview&&Application.isEditor)act();Refresh();});var t=Child(r,"Text");Stretch(t);t.gameObject.AddComponent<CanvasRenderer>();var label=t.gameObject.AddComponent<TextMeshProUGUI>();if(font!=null)label.font=font;label.text=name;label.fontSize=19;label.color=Color.white;label.alignment=TextAlignmentOptions.Center;label.raycastTarget=false;}
  RectTransform Row(){var r=Child(body,"Controls");Height(r,48);var l=r.gameObject.AddComponent<HorizontalLayoutGroup>();l.spacing=8;l.childControlWidth=l.childForceExpandWidth=true;l.childControlHeight=true;l.childForceExpandHeight=false;return r;}
  void Start(){Build();}
  void Update(){if(Built&&Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+2;Refresh();}}
  public void Build(){
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var __sparkUiOmegaStart = System.Diagnostics.Stopwatch.GetTimestamp();
            UnityEngine.Debug.Log("[SparkUIOmega] BEGIN SparkUIOmega/SparkLiveDashboard/Build");
            UnityEngine.Profiling.Profiler.BeginSample("SparkUIOmega/SparkLiveDashboard/Build");
            try
            {
#endif
if(Built)return;var canvas=Child(transform,"Live Control Canvas");var c=canvas.gameObject.AddComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=100;var sc=canvas.gameObject.AddComponent<CanvasScaler>();sc.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;sc.referenceResolution=new Vector2(1280,720);sc.matchWidthOrHeight=.5f;canvas.gameObject.AddComponent<GraphicRaycaster>();var bg=Child(canvas,"Background");Stretch(bg);bg.gameObject.AddComponent<CanvasRenderer>();bg.gameObject.AddComponent<Image>().color=dark;
   var view=Child(bg,"Viewport");Stretch(view);view.offsetMin=new Vector2(20,14);view.offsetMax=new Vector2(-20,-14);view.gameObject.AddComponent<CanvasRenderer>();view.gameObject.AddComponent<Image>().color=dark;view.gameObject.AddComponent<RectMask2D>();var scroll=view.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.viewport=view;
   body=Child(view,"Content");body.anchorMin=new Vector2(0,1);body.anchorMax=Vector2.one;body.pivot=new Vector2(.5f,1);body.offsetMin=body.offsetMax=Vector2.zero;var layout=body.gameObject.AddComponent<VerticalLayoutGroup>();layout.spacing=8;layout.padding=new RectOffset(12,12,8,8);layout.childControlHeight=true;layout.childForceExpandHeight=false;layout.childControlWidth=true;layout.childForceExpandWidth=true;body.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;scroll.content=body;
   Text(body,"Title","SPARK // LIVE CONTROL",32,44);Text(body,"Brand","SARABIX INTERACTIVE  /  LOCAL CONFIGURATION LAB  /  V8.0",18,26);
   status=Panel("Configuration",100);policy=Panel("Protected services",104);var row=Row();Button(row,"Stage sample",()=>{var s=controller.Session;if(s.Highest<int.MaxValue)s.Stage(JsonUtility.ToJson(SparkLivePolicy.Example(SparkLivePolicy.Now,s.Highest+1)),SparkLivePolicy.Now);});Button(row,"Stage assigned JSON",()=>controller.StageLocal());Button(row,"Apply staged",()=>controller.ApplyPreview());
   row=Row();Button(row,"Reject bad input",()=>controller.Session.Stage("{}",SparkLivePolicy.Now));Button(row,"Rollback",()=>controller.RollbackPreview());Button(row,"Safe defaults",()=>controller.Session.Reset());
   notices=Panel("Announcements",150);events=Panel("Scheduled events",115);content=Panel("Content metadata",94);Text(body,"Footer","OFFLINE PLAY PRESERVED / NO REMOTE ACTIVATION / NO CONTENT DOWNLOAD",18,36);Built=true;Refresh();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            }
            finally
            {
                UnityEngine.Profiling.Profiler.EndSample();
                var __sparkUiOmegaMs = (System.Diagnostics.Stopwatch.GetTimestamp() - __sparkUiOmegaStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                UnityEngine.Debug.Log("[SparkUIOmega] END SparkUIOmega/SparkLiveDashboard/Build elapsed_ms=" + __sparkUiOmegaMs.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
            }
#endif
}
  public void Refresh(){if(!Built||controller==null)return;var c=controller.Effective;var s=controller.Session;long now=SparkLivePolicy.Now;status.text=$"CONFIGURATION / REV {c.revision}  |  STAGED {s.StagedRevision}  |  HIGH WATER {s.Highest}\n{s.Decision}\n{SparkLivePolicy.VersionAdvice(c,controller.buildCode)} / {(c.maintenance?"Maintenance advisory":"Normal advisory")}";
   policy.text=$"CORE PLAY AVAILABLE / COMMERCE, ADS, RANKS, TELEMETRY & UPLOAD BLOCKED\nRequested hide flags: store {c.hideStore}, ads {c.hideAds}, ranks {c.hideRanks}, telemetry {c.hideTelemetry}\nFlags are advisory only; native bindings not implemented";
   string a="ANNOUNCEMENTS / ACTIVE\n";int count=0;foreach(var n in c.notices)if(SparkLivePolicy.Active(n.startUtc,n.endUtc,now)){if(count++<2)a+=n.title+" / "+n.body+"\n";}notices.text=a+(count==0?"None":count>2?"Additional active notices: "+(count-2):"");
   string b="SCHEDULED EVENTS / ACTIVE\n";count=0;foreach(var n in c.events)if(SparkLivePolicy.Active(n.startUtc,n.endUtc,now)){if(count++<3)b+=n.title+"\n";}events.text=b+(count==0?"None":count>3?"Additional active events: "+(count-3):"");content.text=$"CONTENT CATALOG / {c.content.Length} METADATA RECORDS\nDownloads and entitlement changes blocked. No gameplay changes.";
  }
 }
}
