using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ProjectSpark.Circuit;
using ProjectSpark.AI;
using ProjectSpark.AI.Tutorial;
namespace ProjectSpark.Gameplay {
 [DisallowMultipleComponent] public sealed class SparkNexusFit : MonoBehaviour {
  [SerializeField] LevelGamePlayManager manager;
  [SerializeField] SparkAIUnifiedAssistant assistant;
  [SerializeField] SparkCharacterAnimationController character;
  [SerializeField] Sprite frame;
  [SerializeField] TMP_FontAsset font;
  [SerializeField] bool drawFrame=true;
  [SerializeField, Range(.1f,1f)] float sampleInterval=.25f;
  [SerializeField, Range(.35f,1f)] float brightness=1;
  [SerializeField] bool reducedMotion;
  [SerializeField, Range(5,30)] int animationHz=24;
  [SerializeField] bool preferMonitorFont=false;
  [Header("NEXUS V9 • Display optics")]
  [SerializeField, Range(10f,30f)] float historySeconds=30f;
  [SerializeField, Range(0f,1f)] float opticsStrength=.48f;
  [SerializeField] bool opticalEffects=true;
  [Header("NEXUS V9 / Instrument finish")]
  [SerializeField] bool proceduralSurfaces=true;
  [SerializeField, Range(0f,1f)] float metalFinish=.26f;
  [SerializeField, Range(0f,1f)] float surfaceDetail=1f;
  [SerializeField] int displayPreset=3;
  readonly Dictionary<string,Material> surfaceMaterials=new Dictionary<string,Material>();
  Shader surfaceShader; Texture2D microfinish; bool surfaceShaderResolved;
  CanvasGroup pageTransition; float pageBorn;
  readonly NexusFitGraphic[] analysisTraces=new NexusFitGraphic[3];
  readonly TMP_Text[] analysisStats=new TMP_Text[3];
  readonly TMP_Text[] metricValidity=new TMP_Text[3];
  TMP_Text graphAvailability;
  Image statusSurface, diagnosticSurface, windowSurface; Color lastSurfaceState=Color.clear;
  Material opticalMaterial; Image opticsLayer, statusIcon, diagnosticIcon;
  TMP_Text levelNumber, trendTimeLeft, trendTimeMid, trendTimeEnd, sourceLabel, returnLabel;
  Transform nativeInspection, nativeScreenOut;
  readonly Dictionary<TMP_Text,ScrollRect> scrollFields=new Dictionary<TMP_Text,ScrollRect>();
  const int HistoryCapacity=320;
  readonly float[] sampleTimes=new float[HistoryCapacity];
  float pauseAt;
  float HistoryRight => paused ? pauseAt : Time.unscaledTime;
  float HistorySpan => Mathf.Clamp(historySeconds,10f,30f);
  readonly List<NexusFitGraphic> panelFx=new List<NexusFitGraphic>();
  readonly TMP_Text[] metricScale=new TMP_Text[3];
  readonly TMP_Text[] targetLabels=new TMP_Text[6];
  readonly NexusFitGraphic[] targetMarks=new NexusFitGraphic[6];
  string eventHistoryText = "";
  TMP_Text progressSummary, diagnosticTitle;
  NexusFitGraphic diagnosticLamp;
  readonly TMP_Text[] channelLegend=new TMP_Text[3];
  readonly NexusFitGraphic[] footerLights=new NexusFitGraphic[5];
  NexusFitGraphic sourceLight,returnLight,diagnosticEdge,statusEdge;
  static readonly Color Cyan=new Color32(20,219,255,255), Violet=new Color32(172,92,255,255), Amber=new Color32(255,169,40,255), Green=new Color32(52,245,124,255), Red=new Color32(255,83,102,255), Muted=new Color32(154,188,213,255), White=new Color32(235,247,255,255), Panel=new Color32(5,16,34,255);
  static readonly string[] Names={"Overview","Electrical","Diagnostics","Objectives","History","Spark AI","Settings","Simulation"};
  RectTransform design, content, pageRoot, fittedHost; Transform nativeScan;
  readonly Dictionary<string,Sprite> artwork=new Dictionary<string,Sprite>();
  readonly List<CanvasGroup> legacyGroups=new List<CanvasGroup>(); readonly List<Vector3> legacyState=new List<Vector3>();
  bool legacyMode, nativeLayout; TMP_Text levelDescription, statusGlyph; readonly NexusFitGraphic[] miniTraces=new NexusFitGraphic[3];
  readonly string[] oldRegions={"left panel","Lower panel","LiveLevelStatusPanel","STATUS","Connection","Level Completion","Level-Status","POWER SOURCE","Fault panel","Progress panel"};
  const float DW=1600,DH=1000; CanvasGroup pageGroup; TMP_Text level,footerConnection,footerPower,footerLevel,footerTime,footerData,windowStatus,windowToggle;
  TMP_Text state, detail, source, integrity, progress, diagnostic, voltage,current,power, stats, objectives, history, aiText, aiVoice, circuitCaption;
  TMP_Text integrityCount; NexusFitGraphic integrityRing;
  NexusFitGraphic statusRing, progressRing, voltGauge, ampGauge, wattGauge, graph, circuitGraphic, voiceGraphic;
  readonly List<Button> nav=new List<Button>(); readonly List<string> events=new List<string>(); readonly List<SparkCircuitConnection> connections=new List<SparkCircuitConnection>();
  readonly float[,] samples=new float[3,HistoryCapacity]; readonly bool[] validSamples=new bool[HistoryCapacity]; int head,count,page,objectivePage; bool minimized,closed,paused, dirty=true, previousValid; float nextSample,nextVisual,nextSearch,bootStart; string lastEvent="",lastAnswer="No native answer received.",lastQuestion=""; SparkLevelDefinition lastLevel; LevelGamePlayManager bound; SparkAIUnifiedAssistant boundAI;
  public void Configure(LevelGamePlayManager m, Sprite s, TMP_FontAsset f, bool useFrame){manager=m;frame=s;font=f;drawFrame=useFrame;}
  void OnEnable(){if(!design) Build(); if(design)design.gameObject.SetActive(true); SetLegacy(false);bootStart=Time.unscaledTime; Bind();dirty=true;}
  void OnDisable(){Unbind();RestoreLegacy();if(design)design.gameObject.SetActive(false);}
  void OnDestroy(){RestoreLegacy();if(design) Destroy(design.gameObject);if(opticalMaterial)Destroy(opticalMaterial);foreach(var mat in surfaceMaterials.Values)if(mat)Destroy(mat);surfaceMaterials.Clear();foreach(var sprite in artwork.Values)if(sprite)Destroy(sprite);}
  void Bind(){if(bound!=manager){ClearHistory();UnbindManager();bound=manager;if(bound){bound.LevelEvaluationChanged+=Changed;bound.LevelStarted+=ResetLevel;bound.LevelReset+=ResetLevel;bound.LevelCompleted+=Changed;bound.LevelFailed+=Failed;}} if(boundAI!=assistant){if(boundAI)boundAI.AnswerReady-=Answer;boundAI=assistant;if(boundAI)boundAI.AnswerReady+=Answer;}}
  void UnbindManager(){if(bound){bound.LevelEvaluationChanged-=Changed;bound.LevelStarted-=ResetLevel;bound.LevelReset-=ResetLevel;bound.LevelCompleted-=Changed;bound.LevelFailed-=Failed;}bound=null;}
  void Unbind(){UnbindManager();if(boundAI)boundAI.AnswerReady-=Answer;boundAI=null;}
  void Changed(SparkLevelDefinition l){dirty=true;} void Failed(SparkLevelDefinition l,string reason){dirty=true;} void ResetLevel(SparkLevelDefinition l){ClearHistory();dirty=true;}
  void Answer(string q,string a){lastQuestion=q;lastAnswer=a;dirty=true;}
  void ClearHistory(){head=count=objectivePage=0;paused=false;pauseAt=0;events.Clear();lastEvent=eventHistoryText="";lastAnswer="No native answer received.";lastQuestion="";previousValid=false;}
  void Update(){if(!design)return;Fit();if(nativeLayout){
    bool nativeOverlay=(nativeScan&&nativeScan.gameObject.activeInHierarchy)||(nativeInspection&&nativeInspection.gameObject.activeInHierarchy)||(nativeScreenOut&&nativeScreenOut.gameObject.activeInHierarchy);
    bool show=!legacyMode&&!closed&&!minimized&&!nativeOverlay;
    if(content&&content.gameObject.activeSelf!=show)content.gameObject.SetActive(show);
    if(footerRoot&&footerRoot.gameObject.activeSelf!=(!legacyMode&&!nativeOverlay))footerRoot.gameObject.SetActive(!legacyMode&&!nativeOverlay);
   }float now=Time.unscaledTime;if(pageTransition){float a=reducedMotion?1f:Mathf.SmoothStep(.78f,1f,Mathf.Clamp01((now-pageBorn)/.16f));if(!Mathf.Approximately(pageTransition.alpha,a))pageTransition.alpha=a;}if(pageGroup){float alpha=brightness*(reducedMotion?1:Mathf.SmoothStep(.35f,1,Mathf.Clamp01((now-bootStart)/.5f)));if(!Mathf.Approximately(pageGroup.alpha,alpha))pageGroup.alpha=alpha;}if(now>=nextSearch){nextSearch=now+2;if(!manager){var owner=GetComponentInParent<SparkLevelMonitor>();if(owner&&owner.Manager)manager=owner.Manager;else{var candidates=FindObjectsByType<LevelGamePlayManager>(FindObjectsSortMode.None);if(candidates.Length==1)manager=candidates[0];}}if(!assistant){var candidates=FindObjectsByType<SparkAIUnifiedAssistant>(FindObjectsSortMode.None);if(candidates.Length==1)assistant=candidates[0];}
    if(!character){var candidates=FindObjectsByType<SparkCharacterAnimationController>(FindObjectsSortMode.None);if(candidates.Length==1)character=candidates[0];}Bind();}
   bool fresh=manager&&manager.HasCurrentElectricalEvaluation;if(fresh!=previousValid){dirty=true;previousValid=fresh;}
   if(manager&&manager.ActiveLevel!=lastLevel){lastLevel=manager.ActiveLevel;ClearHistory();dirty=true;}
   if(!closed&&!minimized&&(dirty||now>=nextSample)){bool record=now>=nextSample;if(record)nextSample=now+sampleInterval;RefreshData(record);dirty=false;}
   if(now>=nextVisual){UpdateSurfaceSettings();if(opticalMaterial){opticalMaterial.SetFloat("_Motion",reducedMotion?0:1);opticalMaterial.SetFloat("_Strength",opticsStrength);if(opticsLayer&&opticsLayer.enabled!=opticalEffects)opticsLayer.enabled=opticalEffects;}nextVisual=now+(reducedMotion ? .2f : 1f/Mathf.Max(5,animationHz));UpdateClock();if(!closed&&!minimized){if(!legacyMode && pageRoot && pageRoot.gameObject.activeInHierarchy){ AnimateRing(statusRing,now);AnimateRing(integrityRing,now);AnimateRing(diagnosticLamp,now);AnimateRing(progressRing,now);AnimateRing(voltGauge,now);AnimateRing(ampGauge,now);AnimateRing(wattGauge,now);if(circuitGraphic&&circuitGraphic.HasPoweredLinks&&circuitGraphic.gameObject.activeInHierarchy&&(!reducedMotion||circuitGraphic.phase!=0)){circuitGraphic.phase=reducedMotion?0:now*.36f;circuitGraphic.SetVerticesDirty();}}if(page==5&&voiceGraphic&&voiceGraphic.gameObject.activeInHierarchy){voiceGraphic.value=character&&character.IsTalking()?Mathf.Clamp01(character.GetVoiceAmplitude()):0;voiceGraphic.SetVerticesDirty();Set(aiVoice,character?(character.IsTalking()?"SPEAKING":"IDLE"):"VOICE UNAVAILABLE");}}}
  }
  private long shownClockSecond = -1;
  private void UpdateClock()
  {
   if (!footerTime || !footerTime.isActiveAndEnabled) return;
   var now = DateTime.Now;
   long second = now.Ticks / TimeSpan.TicksPerSecond;
   if (second == shownClockSecond) return;
   shownClockSecond = second;
   Set(footerTime, now.ToString("HH:mm:ss"));
  }
  void AnimateRing(NexusFitGraphic g,float now){if(!g||!g.gameObject.activeInHierarchy)return;float v=reducedMotion||!g.validValue?g.value:Mathf.Lerp(g.displayValue,g.value,1-Mathf.Exp(-12f/Mathf.Max(5,animationHz)));if(Mathf.Abs(v-g.value)<.001f)v=g.value;if(Mathf.Approximately(g.displayValue,v)&&g.phase==0)return;g.phase=0;g.displayValue=v;g.SetVerticesDirty();}
  void Fit(){if(!fittedHost||!design)return;var r=fittedHost.rect;if(r.width<=0||r.height<=0)return;var scale=new Vector3(r.width/DW,r.height/DH,1);if(design.localScale!=scale)design.localScale=scale;}
  RectTransform LocateHost(){for(Transform t=transform;t;t=t.parent){if(t.Find("Motitor Boady")&&t.Find("controller"))return t as RectTransform;}return transform as RectTransform;}
  void CaptureLegacy(){if(!nativeLayout)return;foreach(string name in oldRegions){var t=fittedHost.Find(name);if(!t)continue;var g=t.GetComponent<CanvasGroup>();if(!g)g=t.gameObject.AddComponent<CanvasGroup>();legacyGroups.Add(g);legacyState.Add(new Vector3(g.alpha,g.interactable?1:0,g.blocksRaycasts?1:0));}}
  void RestoreLegacy(){for(int i=0;i<legacyGroups.Count;i++){var g=legacyGroups[i];if(!g)continue;var v=legacyState[i];g.alpha=v.x;g.interactable=v.y>0;g.blocksRaycasts=v.z>0;}}
  void SetLegacy(bool show){legacyMode=show;if(show)RestoreLegacy();else foreach(var g in legacyGroups)if(g){g.alpha=0;g.interactable=false;g.blocksRaycasts=false;}if(content)content.gameObject.SetActive(!show);if(footerRoot)footerRoot.gameObject.SetActive(!show);if(legacyLabel)legacyLabel.text=show?"NEXUS":"LEGACY";dirty=true;}
  // Generated UI surfaces use reusable materials, not baked screenshots. The old art
  // remains as a shader-capability fallback and for independent graphical icons.
  Material SurfaceMaterial(int kind,float w,float h,Color tint){
   if(!proceduralSurfaces)return null;
   if(!surfaceShaderResolved){surfaceShader=Resources.Load<Shader>("NexusV9/InstrumentSurface");if(!surfaceShader||!surfaceShader.isSupported)surfaceShader=Resources.Load<Shader>("NexusV8/InstrumentSurface");if(!surfaceShader||!surfaceShader.isSupported)surfaceShader=Resources.Load<Shader>("NexusV7/InstrumentSurface");microfinish=Resources.Load<Texture2D>("NexusV9/Microfinish");surfaceShaderResolved=true;}
   if(!surfaceShader||!surfaceShader.isSupported)return null;
   Color32 keyColor=tint;
   string key=kind+":"+w.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+":"+h.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+":"+keyColor.r+":"+keyColor.g+":"+keyColor.b;
   Material mat;if(surfaceMaterials.TryGetValue(key,out mat))return mat;
   mat=new Material(surfaceShader){name="NEXUS V9 / surface "+kind,hideFlags=HideFlags.DontSave};
   if(microfinish&&mat.HasProperty("_MicroTex"))mat.SetTexture("_MicroTex",microfinish);mat.SetVector("_Size",new Vector4(w,h,0,0));mat.SetFloat("_Kind",kind);mat.SetColor("_Accent",tint);
   ConfigureSurface(mat);surfaceMaterials.Add(key,mat);return mat;
  }
  void ConfigureSurface(Material mat){mat.SetFloat("_Finish",metalFinish);mat.SetFloat("_Detail",surfaceDetail);mat.SetFloat("_Motion",reducedMotion?0:1);}
  float appliedFinish=-1,appliedDetail=-1;bool appliedMotion;
  void UpdateSurfaceSettings(){if(Mathf.Approximately(appliedFinish,metalFinish)&&Mathf.Approximately(appliedDetail,surfaceDetail)&&appliedMotion==reducedMotion)return;appliedFinish=metalFinish;appliedDetail=surfaceDetail;appliedMotion=reducedMotion;foreach(var mat in surfaceMaterials.Values)if(mat)ConfigureSurface(mat);}
  void ApplySurface(Image im,string id,Color accent){
   int kind=id=="Button"?1:id=="Selected"?2:id=="Banner"?3:id=="Footer"?4:id=="Rail"?5:0;
   var sz=im.rectTransform.sizeDelta;var mat=SurfaceMaterial(kind,sz.x,sz.y,accent);
   if(mat){im.sprite=null;im.type=Image.Type.Simple;im.material=mat;im.color=Color.white;}
   else {im.material=null;im.sprite=Art(id);im.type=im.sprite?Image.Type.Sliced:Image.Type.Simple;im.pixelsPerUnitMultiplier=2f;im.color=im.sprite?Color.white:Panel;}
  }
  Image SurfaceAt(Transform parent,string id,float x,float y,float w,float h,Color accent,bool hit=false){var im=ImageAt(parent,id,x,y,w,h,Color.white,hit);ApplySurface(im,id,accent);return im;}
  void ApplyDisplayPreset(int p){displayPreset=Mathf.Clamp(p,0,4);switch(displayPreset){
   case 0:animationHz=5;surfaceDetail=0;opticsStrength=0;opticalEffects=false;break;
   case 1:animationHz=10;surfaceDetail=.25f;opticsStrength=.2f;opticalEffects=true;break;
   case 2:animationHz=15;surfaceDetail=.65f;opticsStrength=.28f;opticalEffects=true;break;
   case 3:animationHz=24;surfaceDetail=1;opticsStrength=.48f;opticalEffects=true;break;
   default:animationHz=30;surfaceDetail=1;opticsStrength=.65f;opticalEffects=true;break;
   }UpdateSurfaceSettings();}
  static readonly string[] DisplayPresets={"LOW","MOBILE","BALANCED","HIGH","ULTRA"};
  Sprite Art(string id){Sprite a;if(artwork.TryGetValue(id,out a))return a;var tex=Resources.Load<Texture2D>("NexusV9/"+id);if(!tex)tex=Resources.Load<Texture2D>("NexusV8/"+id);if(!tex)tex=Resources.Load<Texture2D>("NexusV6/"+id);if(!tex)tex=Resources.Load<Texture2D>("NexusV5/"+id);if(!tex)tex=Resources.Load<Texture2D>("NexusV4/"+id);if(!tex)return null;a=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,IsSliced(id)?new Vector4(32,32,32,32):Vector4.zero);artwork.Add(id,a);return a;}
  Image ArtAt(Transform p,string id,float x,float y,float w,float h,Color c,bool hit=false){var im=ImageAt(p,id,x,y,w,h,c,hit);im.sprite=Art(id);if(!im.sprite)im.color=Panel;if(im.sprite&&IsSliced(id)){im.type=Image.Type.Sliced;im.pixelsPerUnitMultiplier=2.0f;}return im;}
  static bool IsSliced(string id){return id=="Panel"||id=="Selected"||id=="Button"||id=="Rail"||id=="Banner"||id=="Footer";}
  void BuildOptics(){
   var shader=Resources.Load<Shader>("NexusV9/ScreenOptics");if(!shader||!shader.isSupported)shader=Resources.Load<Shader>("NexusV8/ScreenOptics");if(!shader||!shader.isSupported)shader=Resources.Load<Shader>("NexusV6/ScreenOptics");
   if(!shader||!shader.isSupported)return;
   opticalMaterial=new Material(shader){name="NEXUS V9 optical glass",hideFlags=HideFlags.DontSave};
   opticsLayer=ImageAt(content,"Optical glass / non-interactive",224,118,1304,730,Color.white);
   opticsLayer.material=opticalMaterial;opticsLayer.enabled=opticalEffects;
   opticalMaterial.SetFloat("_Motion",reducedMotion?0:1);opticalMaterial.SetFloat("_Strength",opticsStrength);
  }
  RectTransform footerRoot; TMP_Text legacyLabel;
  RectTransform Rect(Transform p,string name,float x,float y,float w,float h){var g=new GameObject(name,typeof(RectTransform));var r=(RectTransform)g.transform;r.SetParent(p,false);g.layer=p.gameObject.layer;r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;}
  Image ImageAt(Transform p,string n,float x,float y,float w,float h,Color c,bool hit=false){var r=Rect(p,n,x,y,w,h);var i=r.gameObject.AddComponent<Image>();i.color=c;i.raycastTarget=hit;return i;}
  TMP_Text Text(Transform p,string n,float x,float y,float w,float h,string v,float size,Color c,TextAlignmentOptions align=TextAlignmentOptions.Left){var r=Rect(p,n,x,y,w,h);var t=r.gameObject.AddComponent<TextMeshProUGUI>();if(preferMonitorFont&&font)t.font=font;else if(TMP_Settings.defaultFontAsset)t.font=TMP_Settings.defaultFontAsset;else if(font)t.font=font;t.richText=false;t.text=v;t.fontSize=size;t.color=c;t.alignment=align;t.textWrappingMode = TMPro.TextWrappingModes.Normal;t.margin=Vector4.zero;t.overflowMode=TextOverflowModes.Ellipsis;t.raycastTarget=false;return t;}
  TMP_Text ScrollText(Transform parent,string name,float x,float y,float w,float h,float size,Color col){
   var root=Rect(parent,name,x,y,w,h);var hit=root.gameObject.AddComponent<Image>();hit.color=new Color(.015f,.045f,.065f,.30f);hit.raycastTarget=true;
   var scroll=root.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=30;
   var viewport=Rect(root,"Viewport",8,6,w-16,h-12);viewport.gameObject.AddComponent<RectMask2D>();
   var body=Text(viewport,"Text",0,0,w-18,h-12,"",size,col,TextAlignmentOptions.TopLeft);body.overflowMode=TextOverflowModes.Overflow;
   var rt=(RectTransform)body.transform;scroll.viewport=viewport;scroll.content=rt;scrollFields.Add(body,scroll);return body;
  }
  void FitScroll(TMP_Text text){if(!text)return;ScrollRect scroll;if(!scrollFields.TryGetValue(text,out scroll)||!scroll)return;var rect=(RectTransform)text.transform;float h=Mathf.Max(scroll.viewport.rect.height,text.GetPreferredValues(text.text,rect.rect.width,0).y+10);rect.sizeDelta=new Vector2(rect.sizeDelta.x,h);scroll.verticalNormalizedPosition=1;}
  Button Btn(Transform p,string label,float x,float y,float w,float h,Action action){var i=SurfaceAt(p,"Button",x,y,w,h,Cyan,true);i.gameObject.name=label;var b=i.gameObject.AddComponent<Button>();b.targetGraphic=i;var colors=b.colors;colors.normalColor=Color.white;colors.highlightedColor=new Color(.72f,.94f,1f);colors.pressedColor=new Color(.52f,.75f,.93f);colors.selectedColor=Color.white;colors.fadeDuration=.12f;colors.disabledColor=new Color(.4f,.4f,.4f);b.colors=colors;b.onClick.AddListener(()=>action());var txt=Text(i.transform,"Label",6,0,w-12,h,label,25,White,TextAlignmentOptions.Center);txt.fontStyle=FontStyles.Bold;txt.textWrappingMode = TMPro.TextWrappingModes.NoWrap;txt.enableAutoSizing=true;txt.fontSizeMin=17;txt.fontSizeMax=25;return b;}
  RectTransform Card(string title,float x,float y,float w,float h,Color accent){
   var r=Rect(pageRoot,title,x,y,w,h);
   var face=SurfaceAt(r,"Panel",0,0,w,h,accent);
   if(!face.material||face.material==face.defaultMaterial)ArtAt(r,"HeaderWash",10,9,w-20,40,new Color(accent.r,accent.g,accent.b,.40f));
   var fx=Graphic(r,"Edge illumination",0,0,w,h,5,accent);panelFx.Add(fx);
   Graphic(r,"Angled header insignia",13,12,15,24,9,accent);
   var t=Text(r,"Title",27,9,w-44,33,title,26,White);t.fontStyle=FontStyles.Bold;t.textWrappingMode = TMPro.TextWrappingModes.NoWrap;t.enableAutoSizing=true;t.fontSizeMin=19;t.fontSizeMax=26;t.characterSpacing=.72f;
   ImageAt(r,"Header divider",17,43,w-34,1.5f,new Color(.08f,.66f,.92f,.50f));
   return r;
  }
  NexusFitGraphic Graphic(Transform p,string name,float x,float y,float w,float h,int mode,Color c){
   var r=Rect(p,name,x,y,w,h);var g=r.gameObject.AddComponent<NexusFitGraphic>();g.mode=mode;g.color=c;g.accent=c;g.raycastTarget=false;g.SetAllDirty();return g;
  }
  void TargetRows(Transform p,float x,float y,float w,float rowHeight,int max){for(int i=0;i<max;i++){var r=Rect(p,"Target row "+(i+1),x,y+i*rowHeight,w,rowHeight);ImageAt(r,"Separator",0,rowHeight-2,w,1,new Color32(115,128,132,46));if(i%2==0){var back=ImageAt(r,"Row shade",0,0,w,rowHeight-2,new Color32(116,128,133,23));back.transform.SetAsFirstSibling();}targetMarks[i]=Graphic(r,"Native target check",0,4,24,24,6,Green);targetLabels[i]=Text(r,"Objective",33,0,w-33,rowHeight,"",22,White);targetLabels[i].textWrappingMode = TMPro.TextWrappingModes.NoWrap;}}
  void Build(){fittedHost=LocateHost();nativeLayout=fittedHost&&fittedHost.Find("Motitor Boady")&&fittedHost.Find("controller");nativeScan=nativeLayout?fittedHost.Find("CIRCUIT OVERVIEW"):null;nativeInspection=nativeLayout?fittedHost.Find("COMPONENT INSPECTION"):null;nativeScreenOut=nativeLayout?fittedHost.Find("Monitor-creen-out"):null;CaptureLegacy();design=Rect(fittedHost,"NEXUS V9 Foreground",0,0,DW,DH);design.anchorMin=design.anchorMax=design.pivot=new Vector2(.5f,.5f);design.anchoredPosition=Vector2.zero;design.SetAsLastSibling();
   if(!nativeLayout&&drawFrame&&frame){var bg=ImageAt(design,"Original bezel",0,0,DW,DH,Color.white);bg.sprite=frame;}
   if(!nativeLayout){SurfaceAt(design,"Banner",35,13,1530,87,Cyan);ArtAt(design,"NexusLogo",52,24,60,60,Cyan);Text(design,"Title",122,29,1100,53,"PROJECT SPARK  //  WORKSHOP COMPUTER",34,Cyan);Btn(design,"−",1320,20,75,60,()=>ToggleMin());Btn(design,"□",1400,20,75,60,()=>Restore());var close=Btn(design,"×",1480,20,75,60,()=>ToggleClose());windowToggle=close.GetComponentInChildren<TMP_Text>();}
   content=Rect(design,"Screen contents",0,0,DW,DH);pageGroup=content.gameObject.AddComponent<CanvasGroup>();
   SurfaceAt(content,"Rail",35,111,179,745,Cyan);
   SurfaceAt(content,"Rail",216,111,1320,745,Cyan);
   ArtAt(content,"NexusLogo",91,119,67,57,Cyan).preserveAspect=true;
   var brand=Text(content,"Rail tag",42,170,165,34,"NEXUS OS",25,White,TextAlignmentOptions.Center);brand.fontStyle=FontStyles.Bold;brand.characterSpacing=2;
   int[] order={0,1,2,3,5,7,4,6};
   for(int j=0;j<order.Length;j++){int k=order[j];var btn=Btn(content,"",44,210+j*70,161,63,()=>ShowPage(k));btn.gameObject.name=Names[k];var label=btn.GetComponentInChildren<TMP_Text>();label.text=Names[k].ToUpperInvariant();label.fontSize=20;label.fontSizeMax=20;label.fontSizeMin=13;label.fontStyle=FontStyles.Bold;label.textWrappingMode = TMPro.TextWrappingModes.NoWrap;var lr=(RectTransform)label.transform;lr.anchoredPosition=new Vector2(49,-3);lr.sizeDelta=new Vector2(107,57);var icon=ArtAt(btn.transform,Names[k].Replace(" ",""),10,12,35,39,Muted);icon.preserveAspect=true;nav.Add(btn);}
   if(nativeLayout){var legacy=Btn(design,"LEGACY",44,780,161,55,()=>SetLegacy(!legacyMode));legacyLabel=legacy.GetComponentInChildren<TMP_Text>();legacyLabel.fontSize=18;}
   
   SurfaceAt(content,"Banner",224,118,1304,92,Cyan);
   
   ImageAt(content,"Level accent",241,136,5,56,Cyan);
   Text(content,"Level label",256,131,132,24,"LEVEL",20,Muted).characterSpacing=2;
   levelNumber=Text(content,"Level number",256,154,135,43,"---",39,Cyan);levelNumber.fontStyle=FontStyles.Bold;levelNumber.enableAutoSizing=true;levelNumber.fontSizeMin=23;levelNumber.fontSizeMax=39;
   ImageAt(content,"Level divider",401,133,2,64,new Color32(65,139,167,160));
   level=Text(content,"Level banner",420,128,720,43,"WAITING FOR LEVEL",37,White);level.fontStyle=FontStyles.Bold;level.enableAutoSizing=true;level.fontSizeMin=24;level.fontSizeMax=37;level.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
   levelDescription=Text(content,"Description",421,174,713,29,"",22,Muted);levelDescription.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
   windowSurface=SurfaceAt(content,"Button",1157,132,354,62,Amber);windowStatus=Text(content,"System",1173,142,321,41,"CONNECTING",24,Cyan,TextAlignmentOptions.Center);windowStatus.fontStyle=FontStyles.Bold;windowStatus.enableAutoSizing=true;windowStatus.fontSizeMin=18;windowStatus.fontSizeMax=24;windowStatus.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
   BuildOptics();
   footerRoot=Rect(design,"Live footer",0,0,DW,DH);SurfaceAt(footerRoot,"Rail",29,869,1542,101,Cyan);float[] widths={310,270,365,228,250};string[] labels={"CONNECTION","POWER SOURCE","ACTIVE LEVEL","LOCAL TIME","DATA / V10"};TMP_Text[] footer=new TMP_Text[5];float x=40;for(int i=0;i<5;i++){float w=widths[i];SurfaceAt(footerRoot,"Footer",x,881,w,80,Cyan);footerLights[i]=Graphic(footerRoot,"Indicator",x+13,914,20,20,7,Muted);Text(footerRoot,labels[i],x+15,890,w-30,25,labels[i],19,Muted);footer[i]=Text(footerRoot,labels[i]+" value",x+40,915,w-53,36,"--",26,White);footer[i].fontStyle=FontStyles.Bold;footer[i].textWrappingMode = TMPro.TextWrappingModes.NoWrap;footer[i].enableAutoSizing=true;footer[i].fontSizeMin=18;footer[i].fontSizeMax=26;x+=w+9;}footerConnection=footer[0];footerPower=footer[1];footerLevel=footer[2];footerTime=footer[3];footerData=footer[4];ShowPage(0);Fit();Debug.Log("[NEXUS V10] Native monitor visual layer ready. Existing bezel: "+nativeLayout,this);}
  void ToggleMin(){if(closed){Restore();return;}minimized=!minimized;content.gameObject.SetActive(!closed&&!minimized);Set(windowStatus,minimized?"MINIMIZED":"CONNECTING");dirty=true;}void Restore(){closed=minimized=false;content.gameObject.SetActive(true);if(windowToggle)windowToggle.text="×";dirty=true;}void ToggleClose(){if(closed){Restore();return;}closed=true;content.gameObject.SetActive(false);if(windowToggle)windowToggle.text="↻";windowStatus.text="DISPLAY OFF";}
  void ShowPage(int p){page=p;lastSurfaceState=Color.clear;statusSurface=diagnosticSurface=null;graphAvailability=null;for(int i=0;i<3;i++){analysisTraces[i]=null;analysisStats[i]=null;metricValidity[i]=null;}scrollFields.Clear();statusIcon=diagnosticIcon=null;trendTimeLeft=trendTimeMid=trendTimeEnd=sourceLabel=returnLabel=null;objectivePage=0;panelFx.Clear();progressSummary=diagnosticTitle=null;diagnosticLamp=null;for(int i=0;i<3;i++)channelLegend[i]=null;sourceLight=returnLight=diagnosticEdge=statusEdge=null;for(int i=0;i<6;i++){targetLabels[i]=null;targetMarks[i]=null;}for(int i=0;i<3;i++)metricScale[i]=null;if(pageRoot){pageRoot.gameObject.SetActive(false);Destroy(pageRoot.gameObject);}state=detail=source=integrity=progress=diagnostic=voltage=current=power=stats=objectives=history=aiText=aiVoice=circuitCaption=statusGlyph=null;integrityRing=null;integrityCount=null;statusRing=progressRing=voltGauge=ampGauge=wattGauge=graph=circuitGraphic=voiceGraphic=null;pageRoot=Rect(content,Names[p]+" page",0,0,DW,DH);pageTransition=pageRoot.gameObject.AddComponent<CanvasGroup>();pageBorn=Time.unscaledTime;pageTransition.alpha=reducedMotion?1f:.78f;for(int i=0;i<3;i++)miniTraces[i]=null;for(int i=0;i<nav.Count;i++){bool selected=nav[i].gameObject.name==Names[p];var im=nav[i].targetGraphic as Image;ApplySurface(im,selected?"Selected":"Button",Cyan);var label=nav[i].GetComponentInChildren<TMP_Text>();if(label)label.color=selected?White:Muted;var icons=nav[i].GetComponentsInChildren<Image>(true);for(int k=0;k<icons.Length;k++)if(icons[k]!=im)icons[k].color=selected?Cyan:Muted;}
   if(p==0){
    var a=Card("SYSTEM STATUS",224,220,456,202,Cyan);statusSurface=a.Find("Panel").GetComponent<Image>();statusEdge=panelFx[panelFx.Count-1];
    statusRing=Graphic(a,"Live status instrument",8,46,166,150,1,Cyan);statusRing.instrument=1;
    statusIcon=ArtAt(a,"StatusWait",58,92,66,58,Amber);statusIcon.preserveAspect=true;
    state=Text(a,"State",181,56,260,52,"--",38,White);state.fontStyle=FontStyles.Bold;state.enableAutoSizing=true;state.fontSizeMin=21;state.fontSizeMax=38;
    detail=Text(a,"Detail",183,109,256,77,"",23,Muted);
    var b=Card("CIRCUIT INTEGRITY",690,220,386,202,Cyan);
    integrityRing=Graphic(b,"Verified checks",8,48,146,146,1,Green);integrityRing.instrument=2;
    integrityCount=Text(b,"Verified check count",32,99,98,42,"--",30,White,TextAlignmentOptions.Center);integrityCount.fontStyle=FontStyles.Bold;
    Text(b,"Check label",31,140,100,24,"CHECKS",15,Muted,TextAlignmentOptions.Center);
    sourceLight=Graphic(b,"Source symbol",158,67,20,20,7,Muted);sourceLabel=Text(b,"Source label",184,51,187,22,"POWER SOURCE",16,Muted);sourceLabel.textWrappingMode = TMPro.TextWrappingModes.NoWrap;sourceLabel.enableAutoSizing=true;sourceLabel.fontSizeMin=12;sourceLabel.fontSizeMax=16;source=Text(b,"Source",184,75,187,31,"--",21,White);source.textWrappingMode = TMPro.TextWrappingModes.NoWrap;source.enableAutoSizing=true;source.fontSizeMin=14;source.fontSizeMax=21;
    ImageAt(b,"Integrity divider",158,114,209,1,new Color32(20,175,240,110));
    returnLight=Graphic(b,"Return symbol",158,145,20,20,7,Muted);returnLabel=Text(b,"Return label",184,126,187,22,"RETURN PATH",16,Muted);integrity=Text(b,"Return",184,150,187,34,"--",21,White);integrity.textWrappingMode = TMPro.TextWrappingModes.NoWrap;integrity.enableAutoSizing=true;integrity.fontSizeMin=14;integrity.fontSizeMax=21;
    var c=Card("LIVE CIRCUIT",1086,220,442,202,Cyan);
    circuitGraphic=Graphic(c,"Topology",18,50,406,121,3,Cyan);circuitCaption=Text(c,"Map caption",18,173,406,25,"--",18,Muted);circuitCaption.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
    OverviewMetrics(224,432,790,201);
    var d=Card("OBJECTIVES",1024,432,504,201,Green);((RectTransform)d.Find("Title")).sizeDelta=new Vector2(223,33);progressSummary=Text(d,"Target count",260,9,226,32,"--",23,Green,TextAlignmentOptions.Right);
    progressRing=Graphic(d,"Progress instrument",342,48,145,144,1,Cyan);progressRing.instrument=2;
    progress=Text(d,"Progress",349,98,131,42,"--",34,White,TextAlignmentOptions.Center);progress.fontStyle=FontStyles.Bold;
    objectives=Text(d,"Availability",20,63,309,119,"--",25,Muted);TargetRows(d,20,50,313,34,4);
    var e=Card("LIVE TRENDS / REAL-TIME ANALYSIS",224,643,790,205,Cyan);
    graph=Graphic(e,"History traces",48,52,530,102,2,Cyan);graphAvailability=Text(e,"History availability",54,76,518,50,"NO VALID SAMPLES",22,Muted,TextAlignmentOptions.Center);Text(e,"Upper axis",10,48,33,25,"1.0",17,Muted);Text(e,"Lower axis",10,137,33,25,"0.0",17,Muted);
    trendTimeLeft=Text(e,"History start",48,156,115,23,"-30s",17,Muted);trendTimeMid=Text(e,"History midpoint",250,156,130,23,"-15s",17,Muted,TextAlignmentOptions.Center);trendTimeEnd=Text(e,"History end",478,156,100,23,"NOW",17,Muted,TextAlignmentOptions.Right);
    for(int k=0;k<3;k++){var gc=k==0?Cyan:k==1?Violet:Amber;ImageAt(e,"Trace key",595,62+k*34,15,5,gc);channelLegend[k]=Text(e,"Channel range",619,49+k*34,151,35,"--",19,gc);}
    stats=Text(e,"Statistics",48,181,721,23,"--",17,Muted);stats.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
    var f=Card("DIAGNOSTICS",1024,643,504,205,Amber);diagnosticSurface=f.Find("Panel").GetComponent<Image>();diagnosticEdge=panelFx[panelFx.Count-1];
    ArtAt(f,"HoloCore",14,48,175,128,Color.white).preserveAspect=true;Text(f,"Illustration label",17,179,170,18,"CORE DISPLAY",13,Muted,TextAlignmentOptions.Center);
    diagnosticIcon=ArtAt(f,"StatusWait",192,52,28,28,Amber);diagnosticIcon.preserveAspect=true;
    diagnosticTitle=Text(f,"Severity",225,49,264,39,"--",27,Amber);diagnosticTitle.fontStyle=FontStyles.Bold;diagnosticTitle.enableAutoSizing=true;diagnosticTitle.fontSizeMin=17;diagnosticTitle.fontSizeMax=27;
    diagnostic=Text(f,"Diagnostic",195,92,292,104,"--",22,White);
   }else if(p==1){
    Metrics(224,220,1304,205);
    var a=Card("ELECTRICAL HISTORY / INDEPENDENT CHANNELS",224,435,1304,413,Cyan);
    Color[] cc={Cyan,Violet,Amber};string[] units={"VOLTAGE / V","CURRENT / A","POWER / W"};
    for(int k=0;k<3;k++){
     float y=55+k*104;var bay=Rect(a,"Analysis channel "+k,17,y,1270,96);
     ImageAt(bay,"Channel accent",0,4,3,87,cc[k]);Text(bay,"Channel",13,4,221,27,units[k],22,cc[k]);
     analysisStats[k]=Text(bay,"Measured range",13,33,221,59,"NO SAMPLES",19,Muted);analysisStats[k].textWrappingMode = TMPro.TextWrappingModes.Normal;
     analysisTraces[k]=Graphic(bay,"Measured history",251,5,1003,80,2,cc[k]);analysisTraces[k].channel=k;
     ImageAt(bay,"Separator",12,94,1248,1,new Color32(57,100,122,80));
    }
    stats=Text(a,"History status",30,372,1000,30,"--",20,Muted);
    Btn(a,paused?"RESUME":"HOLD",1100,365,176,39,()=>{paused=!paused;if(paused)pauseAt=Time.unscaledTime;else{validSamples[head]=false;sampleTimes[head]=Time.unscaledTime;head=(head+1)%HistoryCapacity;count=Mathf.Min(count+1,HistoryCapacity);}ShowPage(1);});
   }
   else if(p==2){var a=Card("NATIVE VALIDATION & FAULTS",224,220,1304,628,Amber);diagnosticSurface=a.Find("Panel").GetComponent<Image>();diagnosticEdge=panelFx[panelFx.Count-1];diagnostic=ScrollText(a,"Native evaluator details / scroll",28,61,1248,337,27,White);source=Text(a,"Source",30,420,1240,75,"--",28,Cyan);integrity=Text(a,"Return",30,505,1240,90,"--",28,Muted);}
   else if(p==3){var a=Card("AUTHORED OBJECTIVES",224,220,1304,628,Green);progressRing=Graphic(a,"Progress",30,60,165,165,1,Green);progressRing.instrument=2;progress=Text(a,"Total",220,93,1040,75,"--",40,White);objectives=Text(a,"Availability",30,245,1240,270,"--",28,Muted);TargetRows(a,30,242,1240,45,6);Btn(a,"Previous",30,545,180,60,()=>{objectivePage=Mathf.Max(0,objectivePage-1);dirty=true;});Btn(a,"Next",225,545,180,60,()=>{int n=manager?manager.TargetResults.Count:0;objectivePage=Mathf.Min(Mathf.Max(0,(n-1)/6),objectivePage+1);dirty=true;});}
   else if(p==4){var a=Card("VALIDATION EVENT LOG / LAST 32 TRANSITIONS",224,220,1304,628,Cyan);history=ScrollText(a,"History / scroll",28,56,1248,550,25,White);}
   else if(p==5){var a=Card("SPARK AI / NATIVE RESPONSE FEED",224,220,1304,628,Violet);aiVoice=Text(a,"Voice state",30,60,1240,55,"--",32,Violet);voiceGraphic=Graphic(a,"Voice amplitude",30,130,1244,120,4,Violet);aiText=ScrollText(a,"Latest response / scroll",28,269,1248,330,27,White);}
   else if(p==7){
    var a=Card("SIMULATION / NATIVE CIRCUIT TOPOLOGY",224,220,1304,628,Cyan);
    circuitGraphic=Graphic(a,"Live topology projection",25,60,1254,425,3,Cyan);
    circuitCaption=Text(a,"Projection status",30,500,1235,43,"--",26,White);
    Text(a,"Read only notice",30,551,1235,54,"READ-ONLY LIVE PROJECTION / Native terminal positions and connections. No independent simulation or predicted values.",22,Muted);
   }
   else {
    var a=Card("DISPLAY / INSTRUMENT CONFIGURATION",224,220,1304,628,Cyan);
    Text(a,"Rendering quality",30,64,1200,37,"RENDERING QUALITY",26,Cyan).fontStyle=FontStyles.Bold;
    for(int q=0;q<5;q++){int n=q;var button=Btn(a,DisplayPresets[q],30+q*248,112,236,64,()=>{ApplyDisplayPreset(n);ShowPage(6);});if(displayPreset==q)ApplySurface((Image)button.targetGraphic,"Selected",Cyan);}
    Text(a,"Finish",30,203,1200,36,"MACHINED SURFACE FINISH",26,Cyan).fontStyle=FontStyles.Bold;
    Btn(a,metalFinish<.5f?"GRAPHITE / SELECTED":"GRAPHITE",30,249,400,60,()=>{metalFinish=.26f;UpdateSurfaceSettings();ShowPage(6);});
    Btn(a,metalFinish>=.5f?"TITANIUM / SELECTED":"TITANIUM",445,249,400,60,()=>{metalFinish=.85f;UpdateSurfaceSettings();ShowPage(6);});
    Text(a,"Visual preferences",30,335,1200,35,"DISPLAY & ACCESSIBILITY",26,Cyan).fontStyle=FontStyles.Bold;
    Btn(a,"Brightness −",30,379,230,61,()=>{brightness=Mathf.Max(.35f,brightness-.1f);ShowPage(6);});
    Btn(a,"Brightness +",270,379,230,61,()=>{brightness=Mathf.Min(1,brightness+.1f);ShowPage(6);});
    Btn(a,"Motion: "+(reducedMotion?"REDUCED":"LIVE"),510,379,370,61,()=>{reducedMotion=!reducedMotion;ShowPage(6);});
    Btn(a,"Glass: "+(opticalEffects?"ON":"OFF"),890,379,370,61,()=>{opticalEffects=!opticalEffects;ShowPage(6);});
    Btn(a,"Sampling: "+sampleInterval.ToString("0.00")+" s",30,459,400,61,()=>{sampleInterval=sampleInterval<.5f?.5f:.25f;head=count=0;ShowPage(6);});
    Btn(a,"History: "+HistorySpan.ToString("0")+" s",445,459,400,61,()=>{historySeconds=HistorySpan>=30?10:HistorySpan+10;ShowPage(6);});
    Text(a,"Brightness value",865,459,395,61,"BRIGHTNESS  "+Mathf.RoundToInt(brightness*100)+"%",23,White,TextAlignmentOptions.Center);
    Text(a,"Settings note",30,548,1230,60,"Presentation only / no circuit, AI or gameplay settings are changed.",23,Muted);
   }
   if(opticsLayer)opticsLayer.transform.SetAsLastSibling();pageGroup.alpha=brightness;dirty=true;
  }
  void OverviewMetrics(float x,float y,float width,float h){
   var a=Card("ELECTRICAL METRICS",x,y,width,h,Cyan);Color[] cc={Cyan,Violet,Amber};string[] nn={"VOLTAGE","CURRENT","POWER"};float w=(width-24)/3;
   for(int i=0;i<3;i++){
    float xx=12+i*w;if(i>0)ImageAt(a,"Gauge separator",xx,58,1,123,new Color32(30,142,205,105));
    var g=Graphic(a,"Radial instrument "+i,xx+(w-152)*.5f,42,152,143,1,cc[i]);g.instrument=0;
    var icon=ArtAt(a,i==1?"Diagnostics":"Electrical",xx+w*.5f-14,75,28,26,cc[i]);icon.preserveAspect=true;
    var reading=Text(a,"Reading "+i,xx+14,101,w-28,42,"--",32,White,TextAlignmentOptions.Center);reading.fontStyle=FontStyles.Bold;reading.enableAutoSizing=true;reading.fontSizeMin=17;reading.fontSizeMax=32;reading.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
    SurfaceAt(a,"Button",xx+55,158,w-110,30,cc[i]);var label=Text(a,"Metric label",xx+54,158,w-108,30,nn[i],19,White,TextAlignmentOptions.Center);label.fontStyle=FontStyles.Bold;label.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
    metricScale[i]=Text(a,"Auto scale",xx+8,185,w-16,15,"SCALE --",13,Muted,TextAlignmentOptions.Center);metricScale[i].textWrappingMode = TMPro.TextWrappingModes.NoWrap;
    if(i==0){voltGauge=g;voltage=reading;}else if(i==1){ampGauge=g;current=reading;}else{wattGauge=g;power=reading;}
   }
  }
  void Metrics(float x,float y,float width,float h){float w=(width-16)/3;Color[] cc={Cyan,Violet,Amber};string[] nn={"VOLTAGE","CURRENT","POWER"};for(int i=0;i<3;i++){
   var a=Card(nn[i],x+i*(w+8),y,w,h,cc[i]);var g=Graphic(a,"Radial instrument",9,45,119,112,1,cc[i]);g.instrument=0;
   var center=Text(a,"Unit glyph",27,77,83,44,new[]{"V","A","W"}[i],29,cc[i],TextAlignmentOptions.Center);center.fontStyle=FontStyles.Bold;
   var t=Text(a,"Reading",131,49,w-144,58,"--",42,White);t.fontStyle=FontStyles.Bold;t.enableAutoSizing=true;t.fontSizeMin=24;t.fontSizeMax=42;t.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
   metricScale[i]=Text(a,"Scale",131,106,w-144,25,"SCALE --",19,Muted);metricScale[i].textWrappingMode = TMPro.TextWrappingModes.NoWrap;metricScale[i].enableAutoSizing=true;metricScale[i].fontSizeMin=15;metricScale[i].fontSizeMax=20;
   metricValidity[i]=Text(a,"Measurement validity",131,130,w-144,23,"NO DATA",16,Muted);metricValidity[i].textWrappingMode = TMPro.TextWrappingModes.NoWrap;miniTraces[i]=Graphic(a,"Sparkline",18,158,w-36,h-169,2,cc[i]);miniTraces[i].channel=i;
   if(i==0){voltGauge=g;voltage=t;}else if(i==1){ampGauge=g;current=t;}else{wattGauge=g;power=t;}
  }}
  void SetLamp(int i,Color c){if(footerLights[i])footerLights[i].color=c;}
  void Set(TMP_Text t,string v){if(t&&t.text!=v){t.text=v;FitScroll(t);}} bool Finite(float v){return !float.IsNaN(v)&&!float.IsInfinity(v);} string Reading(bool ok,float v,string unit){return ok&&Finite(v)?v.ToString("0.###")+" "+unit:"-- "+unit;}
  void RefreshData(bool record){var s=SparkLevelMonitorSnapshot.FromManager(manager);bool has=manager&&manager.ActiveLevel;bool fresh=has&&manager.HasCurrentElectricalEvaluation;bool valid=fresh&&Finite(s.voltage)&&Finite(s.current)&&Finite(s.power);
   // Mission outcome and solver freshness are independent. A terminal native outcome remains
   // reportable even after a protection shutdown invalidates the electrical solve revision.
   bool failed=has&&manager.IsFailed;
   bool fault=failed||(fresh&&s.faultActive);
   bool completed=has&&!fault&&(manager.IsCompleted||(fresh&&s.state==SparkLevelValidationState.Completed));
   bool reported=fresh||failed||completed;
   bool lastReport=reported&&!fresh;
   string reportState=failed?(s.faultActive?s.stateText:"LEVEL FAILED"):completed?"COMPLETE":s.stateText;
   string reportMessage=failed&&!string.IsNullOrWhiteSpace(manager.LastFailureReason)?manager.LastFailureReason:fault&&!string.IsNullOrWhiteSpace(s.faultText)?s.faultText:s.message;
   string reportPrefix=lastReport?"LAST REPORT / ":"";
   Color c=fault?Red:completed?Green:!fresh?Amber:s.sourceAvailable&&s.returnClosed?Green:Cyan;if(c!=lastSurfaceState){lastSurfaceState=c;if(statusSurface)ApplySurface(statusSurface,"Panel",c);if(diagnosticSurface)ApplySurface(diagnosticSurface,"Panel",c);if(windowSurface)ApplySurface(windowSurface,"Button",c);}Set(levelNumber,has?(manager.ActiveLevel.LevelNumber>0?manager.ActiveLevel.LevelNumber.ToString("000"):s.levelId):"---");Set(level,has?s.levelName:"NO ACTIVE LEVEL");Set(levelDescription,has?s.levelDescription:"");Set(windowStatus,closed?"DISPLAY OFF":minimized?"MINIMIZED":fault?(valid?"FAULT / LIVE DATA":"FAULT / NO LIVE DATA"):completed?(valid?"COMPLETE / LIVE DATA":"COMPLETE / NO LIVE DATA"):valid?"DATA LIVE":fresh?"READING INVALID":"WAITING FOR DATA");if(windowStatus)windowStatus.color=c;Set(footerConnection,reported?(lastReport?"LAST / ":"")+(s.returnClosed?"RETURN CLOSED":"RETURN OPEN"):"UNAVAILABLE");Set(footerPower,reported?(lastReport?"LAST / ":"")+(s.sourceAvailable?"SOURCE VALID":"SOURCE WAIT"):"UNAVAILABLE");Set(footerLevel,has?(manager.ActiveLevel.LevelNumber>0?manager.ActiveLevel.LevelNumber.ToString("000")+" / ":"")+s.levelName:"NO LEVEL");Set(footerData,fault?(valid?"FAULT / LIVE":"FAULT / V10"):completed?(valid?"DONE / LIVE":"DONE / V10"):valid?"LIVE / V10":fresh?"INVALID / V10":"WAIT / V10");Set(state,!reported?"WAITING":fault||completed?reportState:!s.sourceAvailable?"STANDBY":!s.returnClosed?"RETURN OPEN":s.stateText);if(state)state.color=c;Set(statusGlyph,fault?"!":completed?"OK":!fresh?"...":s.sourceAvailable&&s.returnClosed?"ON":"IDLE");if(statusGlyph)statusGlyph.color=c;SetStatusIcon(statusIcon,fault?"StatusFault":completed?"StatusOK":!fresh?"StatusWait":s.sourceAvailable&&s.returnClosed?"StatusOK":"StatusIdle",c);Set(detail,reported?reportPrefix+reportMessage:"Current evaluation unavailable");Set(source,reported?(lastReport?"LAST / ":"")+(s.sourceAvailable?(page==0?"VALID": "SOURCE VALID / "+s.sourceName):"SOURCE WAIT"):"UNAVAILABLE");if(sourceLabel)Set(sourceLabel,reported&&!string.IsNullOrWhiteSpace(s.sourceName)&&s.sourceName!="NONE"?s.sourceName.ToUpperInvariant():"POWER SOURCE");if(source)source.color=lastReport?Muted:fresh&&s.sourceAvailable?Green:Amber;Set(integrity,reported?(lastReport?"LAST / ":"")+(s.returnClosed?(page==0?"CLOSED":"RETURN CLOSED"):(page==0?"OPEN":"RETURN OPEN")):(page==0?"UNAVAILABLE":"Waiting for native evaluation"));if(integrity)integrity.color=fresh&&s.returnClosed?Green:Muted;
   if(integrityRing){int checks=(s.sourceAvailable?1:0)+(s.returnClosed?1:0);integrityRing.validValue=fresh;integrityRing.value=fresh?checks/2f:0;integrityRing.color=fresh?(fault?Red:checks==2?Green:Amber):Muted;integrityRing.SetVerticesDirty();Set(integrityCount,fresh?checks+"/2":"--");if(integrityCount)integrityCount.color=fresh?White:Muted;}
   Set(progress,reported&&s.totalTargets>0?(page==0?Mathf.RoundToInt(s.progress01*100)+"%":reportPrefix+s.GetProgressText()+"  /  "+Mathf.RoundToInt(s.progress01*100)+"%") : "--");string readiness=has&&!fresh?manager.DescribeElectricalEvaluationReadiness().Replace("; ","\n"):!has?"No active level.":"";
   string outcome=reported?(fault?"FAULT / "+reportState:completed?"LEVEL COMPLETE":"NO VALIDATION FAULT")+"\n"+reportPrefix+reportMessage+"\n"+s.affectedTerminalName+"  "+s.affectedTargetName:"DATA UNAVAILABLE";
   Set(diagnostic,outcome+(!fresh?"\nLIVE ELECTRICAL DATA UNAVAILABLE\n"+readiness:""));
   if(diagnosticTitle){Set(diagnosticTitle,fault?reportState:completed?"LEVEL COMPLETE":!fresh?"DATA UNAVAILABLE": "NO VALIDATION FAULT");diagnosticTitle.color=c;Set(diagnostic,reported?(reportPrefix+reportMessage+(fault&&!string.IsNullOrWhiteSpace(s.affectedTerminalName)?"\n"+s.affectedTerminalName:"")+(!valid?"\nLive readings unavailable.":"")):"Awaiting native evaluation. Open Diagnostics for details.");diagnostic.color=White;}else if(diagnostic)diagnostic.color=c;
   if(diagnosticLamp){diagnosticLamp.color=c;diagnosticLamp.value=reported?1:.25f;}SetStatusIcon(diagnosticIcon,fault?"StatusFault":completed?"StatusOK":!fresh?"StatusWait":"StatusOK",c);if(diagnosticEdge)diagnosticEdge.color=c;if(statusEdge)statusEdge.color=c;if(sourceLight)sourceLight.color=fresh?(s.sourceAvailable?Green:Amber):Muted;if(returnLight)returnLight.color=fresh?(s.returnClosed?Green:Amber):Muted;SetLamp(0,fresh?(s.returnClosed?Green:Amber):Muted);SetLamp(1,fresh?(s.sourceAvailable?Green:Amber):Muted);SetLamp(2,has?Cyan:Muted);SetLamp(3,Cyan);SetLamp(4,valid?Green:Amber);
   Set(voltage,Reading(valid,s.voltage,"V"));Set(current,Reading(valid,s.current,"A"));Set(power,Reading(valid,s.power,"W"));for(int k=0;k<3;k++)if(metricValidity[k]){Set(metricValidity[k],valid?"VALID READING":"NO DATA");metricValidity[k].color=valid?Green:Muted;}if(record&&!paused){samples[0,head]=s.voltage;samples[1,head]=s.current;samples[2,head]=s.power;validSamples[head]=valid;sampleTimes[head]=Time.unscaledTime;head=(head+1)%HistoryCapacity;count=Mathf.Min(count+1,HistoryCapacity);}
   if(statusRing){statusRing.color=c;statusRing.value=reported?1:.25f;statusRing.validValue=true;statusRing.SetVerticesDirty();}if(progressRing){progressRing.value=reported?s.progress01:0;progressRing.validValue=reported&&s.totalTargets>0;progressRing.color=lastReport?Muted:Cyan;progressRing.SetVerticesDirty();}if(progress)progress.color=lastReport?Muted:White;if(progressSummary)progressSummary.color=lastReport?Muted:fresh?Green:Muted;Gauge(voltGauge,0,valid,s.voltage);Gauge(ampGauge,1,valid,s.current);Gauge(wattGauge,2,valid,s.power);Feed(graph);for(int j=0;j<3;j++){Feed(miniTraces[j]);Feed(analysisTraces[j]);if(analysisStats[j]){float min,max;Range(j,out min,out max);Set(analysisStats[j],Finite(min)?"MIN "+min.ToString("0.###")+"\nMAX "+max.ToString("0.###"):"NO VALID SAMPLES");}}if(graphAvailability){float min,max;Range(0,out min,out max);graphAvailability.gameObject.SetActive(!Finite(min));}if(stats){string result="";string[] units={"V","A","W"};for(int k=0;k<3;k++){float lo,hi;Range(k,out lo,out hi);string range=Finite(lo)?lo.ToString("0.###")+"–"+hi.ToString("0.###"):"--";result+=units[k]+": "+range+"    ";if(channelLegend[k])Set(channelLegend[k],units[k]+"  "+range);}Set(trendTimeEnd,paused?"HOLD":"NOW");Set(trendTimeLeft,"-"+HistorySpan.ToString("0")+"s");Set(trendTimeMid,"-"+(HistorySpan*.5f).ToString("0")+"s");Set(stats,page==0?"INDEPENDENT MIN–MAX  /  "+HistorySpan.ToString("0")+"s  /  "+(paused?"PAUSED":valid?"LIVE HISTORY":"PAST SAMPLES / NO LIVE DATA"):"WINDOW "+HistorySpan.ToString("0")+" s  /  INDEPENDENT AXES  /  "+(paused?"HISTORY HELD":valid?"LIVE HISTORY":"PAST SAMPLES / NO LIVE DATA"));}
   if(circuitGraphic){connections.Clear();if(has&&manager.CircuitSystem)manager.CircuitSystem.CopyConnections(connections);circuitGraphic.SetTopology(connections,fresh);Set(circuitCaption,has&&manager.CircuitSystem?(connections.Count==0?"No native links present":connections.Count+(fresh?" native links / projected view":" native links / unverified")):"Topology unavailable");}
   string ev=reported?reportPrefix+reportState+" / "+reportMessage:"EVALUATION UNAVAILABLE";if(ev!=lastEvent){lastEvent=ev;events.Insert(0,DateTime.Now.ToString("HH:mm:ss")+"   "+ev);if(events.Count>32)events.RemoveAt(32);eventHistoryText=string.Join("\n",events);}if(history)Set(history,eventHistoryText);if(objectives){int visible=0;int start=page==0?0:objectivePage*6;int limit=page==0?4:6;
    if(fresh)
    {
     var targets = manager.TargetResults;
     visible = Mathf.Clamp(targets.Count - start, 0, limit);
     Set(objectives, visible == 0 ? "No target results available." : "");
     if (progressSummary) Set(progressSummary, s.GetProgressText() + " TARGETS");
     for (int j = 0; j < visible; j++)
     {
      var target = targets[start + j];
      var label = targetLabels[j];
      if (label)
      {
       Set(label, (start + j + 1).ToString("00") + "  " + target.displayName);
       label.color = target.satisfied ? Green : White;
      }
      var mark = targetMarks[j];
      if (mark)
      {
       mark.value = target.satisfied ? 1 : 0;
       mark.SetVerticesDirty();
      }
     }
    }
    else if(lastReport&&s.totalTargets>0){Set(objectives,"Last reported targets: "+s.GetProgressText()+".\nLive evaluation unavailable.");Set(progressSummary,"LAST "+s.GetProgressText());}
    else{Set(objectives,"Waiting for current target results.");Set(progressSummary,"-- TARGETS");}
    for(int j=0;j<limit;j++){if(targetLabels[j])targetLabels[j].transform.parent.gameObject.SetActive(j<visible);}
   }Set(aiText,assistant?lastQuestion+"\n\n"+lastAnswer:"Native Spark AI unavailable.");
  }
  [ContextMenu("NEXUS V10 / Log native evaluation readiness")]
  void LogReadiness(){var m=manager;if(!m){var owner=GetComponentInParent<SparkLevelMonitor>();if(owner)m=owner.Manager;}Debug.Log(m?m.DescribeElectricalEvaluationReadiness():"[NEXUS V10] No native manager assigned or found.",this);}
  void SetStatusIcon(Image image,string id,Color c){if(!image)return;var sprite=Art(id);if(image.sprite!=sprite)image.sprite=sprite;image.color=c;}
  void Feed(NexusFitGraphic g){if(!g)return;g.samples=samples;g.valid=validSamples;g.times=sampleTimes;g.historyRight=HistoryRight;g.historySpan=HistorySpan;g.maxGap=Mathf.Max(.5f,sampleInterval*2.5f);g.head=head;g.count=count;g.SetVerticesDirty();}
  void Range(int k,out float lo,out float hi){lo=float.PositiveInfinity;hi=float.NegativeInfinity;for(int j=0;j<count;j++){int i=(head-1-j+HistoryCapacity)%HistoryCapacity;if(!validSamples[i]||sampleTimes[i]<HistoryRight-HistorySpan||sampleTimes[i]>HistoryRight)continue;float v=samples[k,i];lo=Mathf.Min(lo,v);hi=Mathf.Max(hi,v);}} void Gauge(NexusFitGraphic g,int k,bool ok,float v){if(!g)return;float lo,hi;Range(k,out lo,out hi);float max=Finite(hi)?Mathf.Max(Mathf.Abs(lo),Mathf.Abs(hi),.000001f):Mathf.Max(Mathf.Abs(v),.000001f);if(ok)max=Mathf.Max(max,Mathf.Abs(v));g.value=ok&&Mathf.Abs(v)>0?Mathf.Clamp01(Mathf.Abs(v)/max):0;g.validValue=ok;if(metricScale[k])Set(metricScale[k],ok?"SCALE "+max.ToString("0.######"):"SCALE --");g.SetVerticesDirty();}
 }
}
