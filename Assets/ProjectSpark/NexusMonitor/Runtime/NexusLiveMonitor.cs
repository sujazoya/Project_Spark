using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using ProjectSpark.Gameplay;
using ProjectSpark.Circuit;

namespace ProjectSpark.NexusMonitor
{
    [DisallowMultipleComponent]
    public sealed class NexusLiveMonitor : MonoBehaviour
    {
        [Header("Existing Project Spark integration")]
        [SerializeField] LevelGamePlayManager manager;
        [SerializeField] bool autoFindManager = true;
        [SerializeField] TMP_FontAsset font;
        [SerializeField] UnityEvent openExistingSparkAI = new UnityEvent();
        [Header("Monitor only")]
        [Range(.25f,1)] public float brightness=1;
        public bool reducedMotion;
        [Range(2,10)] public int graphHz=10;
        public bool showClock=true;
        static readonly Color Cyan=new Color(.22f,.85f,1), Muted=new Color(.48f,.68f,.78f), White=new Color(.84f,.95f,1), Green=new Color(.35f,1,.37f), Amber=new Color(1,.73f,.25f), Red=new Color(1,.28f,.32f);
        static readonly string[] Pages={"OVERVIEW","ELECTRICAL","DIAGNOSTICS","OBJECTIVES","HISTORY","SPARK AI","SETTINGS"};
        RectTransform surface,overview,detail,frameRoot,body;
        CanvasGroup group;
        RawImage screenFx;
        TMP_Text stateIcon, progressCenter, status, message, level, title, description, online, source, ret, diagnostics, progress, objectives, graphLegend, topologyCaption, footer, detailTitle, detailText, clock, sourceName;
        readonly TMP_Text[] values=new TMP_Text[3], navLabels=new TMP_Text[7];
        readonly NexusMonitorGraphic[] gauges=new NexusMonitorGraphic[3], sparklines=new NexusMonitorGraphic[3];
        NexusMonitorGraphic stateRing, progressRing, graph, topology, sweep, statusTrace, rail;
        TMP_Text graphTimeLabel, graphMidLabel, graphTitle, graphModeLabel;
        float graphWindow = 30f;
        readonly float[] windows = {10f,30f,60f};
        int windowIndex = 1;
        Material runtimeFx;
        readonly List<Vector3> history=new List<Vector3>(600);
        readonly List<float> times=new List<float>(600);
        readonly List<string> events=new List<string>(64);
        readonly List<SparkCircuitConnection> edges=new List<SparkCircuitConnection>(64);
        readonly List<TMP_Text> nodeLabels=new List<TMP_Text>(40);
        SparkLevelDefinition lastLevel;
        LevelGamePlayManager lastManager;
        SparkCircuitSystem lastCircuit;
        int topologyVersion=-1, page;
        float nextRefresh,nextSample,nextFind,nextMotion,openedAt;
        bool visible=true,collapsed,hold,hasRead;
        string lastEventKey="";
        Vector3 lower,upper;
        float[] gaugeTargets=new float[3];
        string objectiveText="", diagnosticsText="", electricalText="";
        string lastObjectiveKey="";
        public void Bind(LevelGamePlayManager value){ manager=value; nextRefresh=nextFind=0; }
        public void SetFont(TMP_FontAsset value){font=value;}
        public void Open(){visible=true;collapsed=false; if(frameRoot)frameRoot.gameObject.SetActive(true);if(body)body.gameObject.SetActive(true);openedAt=Time.unscaledTime;nextRefresh=0;}
        public void Close(){visible=false;if(frameRoot)frameRoot.gameObject.SetActive(false);}
        public void Toggle(){if(visible)Close();else Open();}
        void Awake(){Build();Open();}
        void OnEnable(){nextRefresh=nextFind=nextSample=0;}
        void OnDisable(){nextSample=0;}
        void OnDestroy(){if(runtimeFx)Destroy(runtimeFx);if(surface)Destroy(surface.gameObject);}
        void Update()
        {
            if(!surface||!rail||!graph) return;
            float now=Time.unscaledTime;
            if(!manager&&autoFindManager&&now>=nextFind){nextFind=now+1;manager=FindFirstObjectByType<LevelGamePlayManager>();}
            if(!visible||collapsed)return;
            if(now>=nextRefresh){nextRefresh=now+.1f;Read();}
            if(now>=nextSample){nextSample=now+1f/Mathf.Clamp(graphHz,2,10);if(!hold)Sample();}
            if(now>=nextMotion){nextMotion=now+1f/30;float phase=now*.25f%1;stateRing.phase=phase;progressRing.phase=phase;sweep.phase=phase;rail.phase=phase;statusTrace.phase=phase;topology.phase=phase;
                rail.motion=statusTrace.motion=topology.motion=!reducedMotion;rail.Refresh();
                if(page==0){statusTrace.Refresh();topology.Refresh();
                stateRing.motion=progressRing.motion=sweep.motion=!reducedMotion;stateRing.Refresh();progressRing.Refresh();sweep.Refresh();
                for(int i=0;i<3;i++){gauges[i].value=reducedMotion?gaugeTargets[i]:Mathf.MoveTowards(gauges[i].value,gaugeTargets[i],.10f);gauges[i].motion=false;gauges[i].Refresh();}}}
            if(screenFx)screenFx.enabled=!reducedMotion&&runtimeFx&&runtimeFx.shader&&runtimeFx.shader.name=="ProjectSpark/Nexus/ScreenAtmosphere";
            group.alpha=Mathf.Clamp01(brightness)*(reducedMotion?1:Mathf.Clamp01((now-openedAt)*3));
        }
        void Read()
        {
            var m=manager;var active=m?m.ActiveLevel:null;
            if(m!=lastManager||active!=lastLevel){lastManager=m;lastLevel=active;history.Clear();events.Clear();lastEventKey=lastObjectiveKey="";lastCircuit=null;topologyVersion=-1;hasRead=false;hold=false;if(holdLabel)Set(holdLabel,"LIVE / HOLD",White);topology.nodes.Clear();topology.connections.Clear();edges.Clear();foreach(var label in nodeLabels)label.gameObject.SetActive(false);ClearGraphs();}
            bool ready=m&&active&&m.HasCurrentElectricalEvaluation;
            var s=SparkLevelMonitorSnapshot.FromManager(m);
            bool valid=ready&&Finite(s.voltage)&&Finite(s.current)&&Finite(s.power);
            hasRead=valid;
            string state=!m?"OFFLINE":!active?"NO LEVEL":m.IsFailed?"FAILED":m.IsCompleted?"COMPLETE":!ready?"WAITING":s.faultActive?s.stateText:active.HasPowerSources&&!s.sourceAvailable?"POWER WAIT":active.RequireClosedReturn&&!s.returnClosed?"OPEN RETURN":s.stateText;
            Color c=!m||!active?Muted:m.IsFailed||ready&&s.faultActive?Red:m.IsCompleted?Green:!ready?Amber:s.sourceAvailable&&s.returnClosed?Green:Amber;
            Set(status,state,c);Set(message,!m?"Assign LevelGamePlayManager":!active?"Awaiting active level":!ready&&!m.IsCompleted&&!m.IsFailed?"Awaiting current electrical evaluation":s.message,Muted);
            Set(level,active?"LEVEL "+active.LevelNumber.ToString("000"):"LEVEL ---",Cyan);Set(title,active?active.DisplayName:"Workshop monitor",White);Set(description,active?active.Description:"Connect an existing gameplay manager to begin.",Muted);
            Set(online,m&&active?"● ONLINE":"○ OFFLINE",m&&active?Green:Muted);
            Set(source,ready?(s.sourceAvailable?"ONLINE":"WAITING"):"UNKNOWN",ready&&s.sourceAvailable?Green:Amber);
            Set(ret,ready?(s.returnClosed?"CLOSED":"OPEN"):"UNKNOWN",ready&&s.returnClosed?Green:Amber);
            Set(sourceName,ready?s.sourceName:"Not available",Muted);
            stateRing.accent=c;statusTrace.accent=c;statusTrace.valid=ready;stateRing.valid=m&&active;stateRing.value=1;Set(stateIcon,!m||!active?"–":m.IsFailed||ready&&s.faultActive?"!":m.IsCompleted||ready&&s.sourceAvailable&&s.returnClosed?"✓":"…",c);
            float[] nums={s.voltage,s.current,s.power}; string[] units={" V"," A"," W"};
            for(int i=0;i<3;i++){Set(values[i],valid?nums[i].ToString(i==0?"0.00":"0.000")+units[i]:"—"+units[i],White);gauges[i].valid=valid;gaugeTargets[i]=valid?Mathf.Clamp01(Mathf.Abs(nums[i])/Mathf.Max(.001f,Mathf.Max(Mathf.Abs(lower[i]),Mathf.Abs(upper[i])))):0;}
            // No invented per-target objectives: the manager owns both count and each row.
            bool targetValid=m&&active&&(ready||m.IsCompleted||m.IsFailed);
            int total=active?active.TargetCount:0,done=targetValid?s.satisfiedTargets:0;
            float fraction=targetValid&&s.totalTargets>0?Mathf.Clamp01((float)done/s.totalTargets):0;
            Set(progress,targetValid?$"{done}/{s.totalTargets}  ({fraction:P0})":$"—/{total}",Cyan);progressRing.value=fraction;progressRing.valid=targetValid;Set(progressCenter,targetValid?fraction.ToString("P0"):"—",Green);
            var list=m?m.TargetResults:null;var sb=new System.Text.StringBuilder();var compact=new System.Text.StringBuilder();
            if(targetValid&&list!=null&&list.Count>0){for(int i=0;i<list.Count;i++){var t=list[i];string line=$"{(t.satisfied?"[✓]":"[ ]")}  {i+1:00}  {Escape(t.displayName)}";sb.AppendLine(line);if(i<5)compact.AppendLine("<color="+(t.satisfied?"#5DF49A":"#BDD9E8")+">"+line+"</color>");}if(list.Count>5)compact.AppendLine($"+ {list.Count-5} more • Objectives page");}
            else {sb.Append(targetValid?"No individual target results available.":"Waiting for target evaluation.");compact.Append(sb);}
            objectiveText=sb.ToString();Set(objectives,compact.ToString(),White);
            bool faultKnown=ready||m&&m.IsFailed;string faultTitle=!faultKnown?"DIAGNOSTICS UNAVAILABLE":s.faultActive||m.IsFailed?"FAULT DETECTED":"NO VALIDATION FAULT";
            diagnosticsText=faultTitle+"\n"+(faultKnown?(m.IsFailed?m.LastFailureReason:s.message):"No current evaluation.")+(string.IsNullOrEmpty(s.affectedTerminalName)?"":"\nTerminal: "+s.affectedTerminalName)+(string.IsNullOrEmpty(s.affectedTargetName)?"":"\nTarget: "+s.affectedTargetName);
            Color diagColor=faultKnown?(s.faultActive||m.IsFailed?Red:Green):Amber;Set(diagnostics,diagnosticsText,diagColor);Set(diagnosticIcon,!faultKnown?"…":s.faultActive||m.IsFailed?"!":"✓",diagColor);if(diagnosticsShell.accent!=diagColor){diagnosticsShell.accent=diagColor;diagnosticsShell.Refresh();}
            electricalText="SOURCE    "+(ready?s.sourceName:"Unavailable")+"\nVOLTAGE   "+values[0].text+"\nCURRENT   "+values[1].text+"\nPOWER     "+values[2].text+"\n\n"+(ready?s.GetConnectionText():"Electrical evaluation pending.")+"\n\nReadings are the level evaluator's target readings, not necessarily supply totals.";
            var key=state+"|"+(ready?s.faultText:"")+"|"+(ready?s.sourceAvailable.ToString()+s.returnClosed:"");if(key!=lastEventKey){Record(state+" — "+(ready?s.message:message.text));lastEventKey=key;}
            string objectiveKey=targetValid?$"{done}/{s.totalTargets}":"pending";if(objectiveKey!=lastObjectiveKey){Record("Targets: "+objectiveKey);lastObjectiveKey=objectiveKey;}
            RefreshTopology(m?m.CircuitSystem:null,ready);
            Set(footer,$"CONNECTION  {(ready?"LIVE":"WAITING")}     |     POWER  {(ready?(s.sourceAvailable?"AVAILABLE":"UNAVAILABLE"):"UNKNOWN")}     |     WORKSHOP  {state}     |     NEXUS MONITOR  3.0",c);
            Set(clock,showClock?DateTime.Now.ToString("HH:mm:ss"):"",Muted);
            RefreshDetail();
        }
        int Capacity=>Mathf.Clamp(graphHz,2,10)*60;
        void CycleWindow(){windowIndex=(windowIndex+1)%windows.Length;graphWindow=windows[windowIndex];Set(graphTimeLabel,"−"+graphWindow.ToString("0")+" s",Muted);Set(graphMidLabel,"−"+(graphWindow*.5f).ToString("0")+" s",Muted);Set(graphTitle,"LIVE TRENDS  /  "+graphWindow.ToString("0")+"s",Cyan);if(!hold)ApplyGraph(graph);else{graph.windowSeconds=graphWindow;graph.sampleCapacity=Mathf.Max(1,Mathf.RoundToInt(graphWindow*graphHz));graph.Refresh();}}
        void ToggleGraphMode(){graph.stacked=!graph.stacked;Set(graphModeLabel,graph.stacked?"LANES":"OVERLAY",White);graph.Refresh();}
        static bool Finite(float x)=>!float.IsNaN(x)&&!float.IsInfinity(x);
        static string Escape(string x)=>string.IsNullOrEmpty(x)?"Unnamed target":x.Replace("<","‹").Replace(">","›");
        void Record(string text){events.Add(DateTime.Now.ToString("HH:mm:ss")+"  "+text);if(events.Count>64)events.RemoveAt(0);}
        void ClearGraphs(){history.Clear();times.Clear();lower=Vector3.zero;upper=new Vector3(1,.1f,.1f);graph.samples.Clear();graph.times.Clear();graph.Refresh();foreach(var g in sparklines){g.samples.Clear();g.times.Clear();g.Refresh();}}
        void Sample()
        {
            var s=manager?manager.ValidationResult:default(SparkLevelValidationResult);
            float now=Time.unscaledTime;bool good=hasRead&&manager&&manager.ActiveLevel==lastLevel&&manager.HasCurrentElectricalEvaluation&&Finite(s.targetVoltage)&&Finite(s.targetCurrent)&&Finite(s.targetPower);
            history.Add(good?new Vector3(s.targetVoltage,s.targetCurrent,s.targetPower):new Vector3(float.NaN,float.NaN,float.NaN));times.Add(now);while(history.Count>Capacity||times[0]<now-60){history.RemoveAt(0);times.RemoveAt(0);}
            lower=Vector3.zero;upper=new Vector3(1, .1f,.1f);
            foreach(var p in history){for(int i=0;i<3;i++)if(Finite(p[i])){lower[i]=Mathf.Min(lower[i],p[i]);upper[i]=Mathf.Max(upper[i],p[i]);}}
            Set(graphLegend,$"V {lower.x:0.##}…{upper.x:0.##} V     |     I {lower.y:0.###}…{upper.y:0.###} A     |     P {lower.z:0.###}…{upper.z:0.###} W  ·  independent scales",Muted);
            ApplyGraph(graph);foreach(var g in sparklines)ApplyGraph(g);
        }
        void ApplyGraph(NexusMonitorGraphic g){g.samples.Clear();g.samples.AddRange(history);g.times.Clear();g.times.AddRange(times);g.windowEnd=Time.unscaledTime;g.lower=lower;g.upper=upper;g.windowSeconds=g==graph?graphWindow:30f;g.sampleCapacity=Mathf.Max(1,Mathf.RoundToInt(g.windowSeconds*graphHz));g.Refresh();}
        void RefreshTopology(SparkCircuitSystem circuit,bool ready)
        {
            topology.valid=ready;int revision=circuit?circuit.TopologyVersion:-1;
            if(circuit!=lastCircuit||revision!=topologyVersion){lastCircuit=circuit;topologyVersion=revision;edges.Clear();if(circuit)circuit.CopyConnections(edges);topology.nodes.Clear();topology.connections.Clear();
                foreach(var e in edges){if(!e.A||!e.B)continue;int missing=(topology.nodes.Contains(e.A)?0:1)+(topology.nodes.Contains(e.B)?0:1);if(topology.nodes.Count+missing>40||topology.connections.Count>=100)continue;if(!topology.nodes.Contains(e.A))topology.nodes.Add(e.A);if(!topology.nodes.Contains(e.B))topology.nodes.Add(e.B);topology.connections.Add(e);}
                for(int i=0;i<nodeLabels.Count;i++)nodeLabels[i].gameObject.SetActive(false);
            }
            for(int i=0;i<topology.nodes.Count;i++){var t=topology.nodes[i];if(i>=nodeLabels.Count)nodeLabels.Add(Label(topology.rectTransform,"Node",0,0,80,16,12,Muted,TextAlignmentOptions.Center));var l=nodeLabels[i];l.gameObject.SetActive(true);l.fontSize=topology.nodes.Count>15?10:12;var p=topology.NodePosition(i);l.rectTransform.anchoredPosition=new Vector2(p.x-40,p.y-8);Set(l,t?(t.Owner?t.Owner.name+" / ":"")+t.name:"—",Muted);}
            Set(topologyCaption,circuit?$"{edges.Count} WIRES  ·  {topology.nodes.Count} TERMINALS SHOWN"+(edges.Count>topology.connections.Count?"  ·  LIMITED":""):"TOPOLOGY UNAVAILABLE",Muted);topology.Refresh();
        }
        void RefreshDetail()
        {
            if(page==0||page==6)return;
            Set(detailTitle,Pages[page],Cyan);
            string content=page==1?electricalText:page==2?diagnosticsText:page==3?objectiveText:page==4?string.Join("\n",events):"Open your existing Spark AI interface using the configured button.\nNo second AI system is created.";
            Set(detailText,content,White);
        }
        void Navigate(int index){page=Mathf.Clamp(index,0,6);overview.gameObject.SetActive(page==0);detail.gameObject.SetActive(page!=0);for(int i=0;i<navLabels.Length;i++){var l=navLabels[i];if(!l)continue;l.color=i==page?White:Muted;var g=l.transform.parent.GetComponent<NexusMonitorGraphic>();if(g){g.selected=i==page;g.Refresh();}}Set(detailTitle,Pages[page],Cyan);settingsRoot.gameObject.SetActive(page==6);aiButton.gameObject.SetActive(page==5);detailText.gameObject.SetActive(page!=6);RefreshDetail();}
        RectTransform settingsRoot,aiButton;
        TMP_Text holdLabel;
        NexusMonitorGraphic diagnosticsShell;
        TMP_Text diagnosticIcon;
        void Icon(Transform p,string asset,float x,float y,float w,float h){var r=RectAt(p,"Icon "+asset,x,y,w,h).gameObject.AddComponent<RawImage>();r.texture=Resources.Load<Texture2D>("NexusMonitor/Icon"+asset);r.raycastTarget=false;r.enabled=r.texture!=null;}
        static void Set(TMP_Text t,string text,Color color){if(!t)return;text=text??"";if(t.text!=text)t.text=text;if(t.color!=color)t.color=color;}
        static RectTransform RectAt(Transform parent,string name,float x,float y,float w,float h){var go=new GameObject(name,typeof(RectTransform));var r=(RectTransform)go.transform;r.SetParent(parent,false);r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;}
        TMP_Text Label(Transform parent,string name,float x,float y,float w,float h,float size,Color c,TextAlignmentOptions align=TextAlignmentOptions.MidlineLeft){var r=RectAt(parent,name,x,y,w,h);var t=r.gameObject.AddComponent<TextMeshProUGUI>();if(font)t.font=font;t.fontSize=size;t.color=c;if(size>=30)t.fontStyle=FontStyles.Bold;t.alignment=align;t.raycastTarget=false;t.richText=false;t.textWrappingMode = TMPro.TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Ellipsis;return t;}
        TMP_Text Txt(Transform p,string s,float x,float y,float w,float h,float size,Color c,TextAlignmentOptions a=TextAlignmentOptions.MidlineLeft){var t=Label(p,s,x,y,w,h,size,c,a);t.text=s;return t;}
        NexusMonitorGraphic Graphic(Transform p,string name,float x,float y,float w,float h,NexusMonitorGraphic.Mode mode,Color accent){var r=RectAt(p,name,x,y,w,h);var g=r.gameObject.AddComponent<NexusMonitorGraphic>();g.mode=mode;g.accent=accent;g.raycastTarget=false;return g;}
        RectTransform Panel(Transform p,string name,float x,float y,float w,float h){var g=Graphic(p,name,x,y,w,h,NexusMonitorGraphic.Mode.Panel,Cyan);return g.rectTransform;}
        TMP_Text ButtonAt(Transform p,string label,float x,float y,float w,float h,Action action){var r=Panel(p,label,x,y,w,h);r.GetComponent<NexusMonitorGraphic>().style=1;var hitRect=RectAt(r,"Button Hit",0,0,w,h);var image=hitRect.gameObject.AddComponent<Image>();image.color=Color.white;var b=r.gameObject.AddComponent<Button>();b.targetGraphic=image;var cb=b.colors;cb.normalColor=new Color(.1f,.35f,.48f,.06f);cb.highlightedColor=new Color(.1f,.65f,.9f,.32f);cb.pressedColor=new Color(.1f,.8f,1,.38f);cb.selectedColor=new Color(.1f,.6f,.8f,.18f);b.colors=cb;b.onClick.AddListener(()=>action());return Txt(r,label,7,0,w-14,h,23,White,TextAlignmentOptions.Center);}
        void Build()
        {
            if(surface)return;var root=transform as RectTransform;if(!root){Debug.LogError("NexusLiveMonitor requires a RectTransform under a Canvas.",this);return;}
            surface=new GameObject("Nexus Generated Display",typeof(RectTransform),typeof(AspectRatioFitter)).GetComponent<RectTransform>();surface.SetParent(root,false);surface.anchorMin=Vector2.zero;surface.anchorMax=Vector2.one;surface.offsetMin=surface.offsetMax=Vector2.zero;var fit=surface.GetComponent<AspectRatioFitter>();fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;fit.aspectRatio=1920f/1080;
            // A fixed design coordinate space inside the aspect-fitted surface.
            frameRoot=RectAt(surface,"Frame & display",0,0,1920,1080);frameRoot.localScale=Vector3.one;group=frameRoot.gameObject.AddComponent<CanvasGroup>();frameRoot.gameObject.AddComponent<NexusDesignScale>().target=surface;
            var bg=RectAt(frameRoot,"Metal bezel",0,0,1920,1080).gameObject.AddComponent<RawImage>();bg.texture=Resources.Load<Texture2D>("NexusMonitor/NexusBezel");bg.color=bg.texture?Color.white:new Color(.025f,.045f,.06f);bg.raycastTarget=false;
            
            body=RectAt(frameRoot,"Live content",0,0,1920,1080);
            var header=Panel(frameRoot,"Header",68,43,1784,90);header.GetComponent<NexusMonitorGraphic>().style=2;Icon(header,"Logo",18,10,72,72);Txt(header,"PROJECT\nSPARK",100,3,184,84,33,Cyan);Txt(header,"WORKSHOP COMPUTER",300,6,750,43,32,White);Txt(header,"N E X U S   E N G I N E E R I N G   M O N I T O R",300,48,850,31,19,Muted);online=Txt(header,"○ OFFLINE",1260,12,220,60,25,Muted,TextAlignmentOptions.Center);
            ButtonAt(header,"−",1490,17,86,56,()=>{collapsed=!collapsed;body.gameObject.SetActive(!collapsed);});ButtonAt(header,"□",1584,17,86,56,Open);ButtonAt(header,"×",1678,17,86,56,Close);
            rail=Graphic(header,"Header energy rail",310,84,1150,3,NexusMonitorGraphic.Mode.Rail,Cyan);
            var side=Panel(body,"Navigation",68,145,220,738);string[] icons={"Overview","Electrical","Diagnostics","Objectives","History","SparkAI","Settings"};for(int i=0;i<Pages.Length;i++){int j=i;navLabels[i]=ButtonAt(side,Pages[i],12,16+i*91,196,75,()=>Navigate(j));var r=navLabels[i].rectTransform;r.anchoredPosition=new Vector2(48,0);r.sizeDelta=new Vector2(142,75);navLabels[i].fontSize=18;Icon(r.parent,icons[i],11,20,35,35);}
            Txt(side,"NEXUS / 03",20,662,180,28,18,Muted,TextAlignmentOptions.Center);Txt(side,"ENGINEERING DISPLAY",15,692,190,26,13,Muted,TextAlignmentOptions.Center);
            var banner=Panel(body,"Level Banner",312,145,1540,106);banner.GetComponent<NexusMonitorGraphic>().style=2;var levelPlate=Panel(banner,"Level identification",12,12,231,82);levelPlate.GetComponent<NexusMonitorGraphic>().style=1;levelPlate.GetComponent<NexusMonitorGraphic>().selected=true;level=Txt(banner,"LEVEL ---",26,17,204,70,29,Cyan);title=Txt(banner,"Workshop monitor",260,8,935,58,42,White);description=Txt(banner,"Waiting for level",262,66,935,28,21,Muted);var chip=RectAt(banner,"Decorative Nexus PCB",1210,12,312,82).gameObject.AddComponent<RawImage>();chip.texture=Resources.Load<Texture2D>("NexusMonitor/NexusChipArt");chip.raycastTarget=false;chip.enabled=chip.texture!=null;
            overview=RectAt(body,"Overview",312,265,1540,620);
            var sys=Panel(overview,"System Status",0,0,570,160);sys.GetComponent<NexusMonitorGraphic>().style=2;stateRing=Graphic(sys,"Status ring",16,12,138,138,NexusMonitorGraphic.Mode.Ring,Green);stateIcon=Txt(sys,"–",16,12,138,138,60,Muted,TextAlignmentOptions.Center);Txt(sys,"SYSTEM STATUS",167,12,385,35,24,Muted);status=Txt(sys,"OFFLINE",165,46,390,55,40,Green);statusTrace=Graphic(sys,"Status activity",424,20,125,24,NexusMonitorGraphic.Mode.StatusTrace,Green);message=Txt(sys,"Waiting",166,105,385,42,19,Muted);message.textWrappingMode = TMPro.TextWrappingModes.Normal;
            var integrity=Panel(overview,"Circuit Integrity",585,0,420,160);Txt(integrity,"CIRCUIT INTEGRITY",16,6,388,38,24,Cyan);Txt(integrity,"POWER SOURCE",20,48,200,38,22,White);source=Txt(integrity,"UNKNOWN",226,48,174,38,23,Amber);Txt(integrity,"RETURN PATH",20,89,200,38,22,White);ret=Txt(integrity,"UNKNOWN",226,89,174,38,23,Amber);sourceName=Txt(integrity,"—",20,127,370,24,16,Muted);
            var circ=Panel(overview,"Circuit Preview",1020,0,520,160);circ.GetComponent<NexusMonitorGraphic>().style=2;Txt(circ,"HOLOGRAPHIC TERMINAL MAP",14,4,490,28,21,Cyan);topology=Graphic(circ,"Wires & terminals",12,30,496,102,NexusMonitorGraphic.Mode.Topology,Cyan);topologyCaption=Txt(circ,"TOPOLOGY UNAVAILABLE",12,132,496,22,16,Muted);
            var telemetry=Panel(overview,"Electrical Telemetry",0,174,900,220);Txt(telemetry,"ELECTRICAL TELEMETRY",18,4,650,43,26,Cyan);Txt(telemetry,"EVALUATOR DATA",688,10,196,30,17,Muted);
            string[] names={"VOLTAGE (V)","CURRENT (A)","POWER (W)"};for(int i=0;i<3;i++){var card=Panel(telemetry,names[i],12+i*294,48,284,160);var cardGraphic=card.GetComponent<NexusMonitorGraphic>();cardGraphic.style=3;cardGraphic.accent=NexusMonitorGraphic.Channels[i];gauges[i]=Graphic(card,"Gauge",9,10,100,100,NexusMonitorGraphic.Mode.Ring,NexusMonitorGraphic.Channels[i]);gauges[i].instrument=true;Txt(card,names[i],112,12,168,32,20,Muted);values[i]=Txt(card,"—",112,44,164,57,32,White);sparklines[i]=Graphic(card,"Live sparkline",14,111,256,36,NexusMonitorGraphic.Mode.Graph,NexusMonitorGraphic.Channels[i]);sparklines[i].channel=i;}
            var obj=Panel(overview,"Objectives",915,174,625,220);Txt(obj,"OBJECTIVES",18,4,360,42,26,Cyan);progress=Txt(obj,"—",390,6,218,36,23,Cyan,TextAlignmentOptions.Center);objectives=Txt(obj,"Waiting for targets",20,48,430,164,20,White,TextAlignmentOptions.TopLeft);objectives.textWrappingMode = TMPro.TextWrappingModes.Normal;objectives.richText=true;progressRing=Graphic(obj,"Progress",450,67,155,145,NexusMonitorGraphic.Mode.Ring,Green);progressCenter=Txt(obj,"—",450,67,155,145,32,Green,TextAlignmentOptions.Center);
            var trends=Panel(overview,"Live trends",0,408,900,210);graphTitle=Txt(trends,"LIVE TRENDS  /  30s",18,4,420,35,25,Cyan);ButtonAt(trends,"10/30/60s",448,6,122,31,CycleWindow).fontSize=16;graphModeLabel=ButtonAt(trends,"LANES",578,6,104,31,ToggleGraphMode);graphModeLabel.fontSize=16;holdLabel=ButtonAt(trends,"LIVE / HOLD",690,6,194,31,()=>{hold=!hold;Set(holdLabel,hold?"HELD / RESUME":"LIVE / HOLD",hold?Amber:White);});graph=Graphic(trends,"Three independent traces",20,45,860,114,NexusMonitorGraphic.Mode.Graph,Cyan);graphLegend=Txt(trends,"Independent scales",20,160,860,24,17,Muted);graphTimeLabel=Txt(trends,"−30 s",20,184,160,20,16,Muted);graphMidLabel=Txt(trends,"−15 s",350,184,200,20,16,Muted,TextAlignmentOptions.Center);Txt(trends,"NOW",720,184,160,20,16,Muted,TextAlignmentOptions.Right);
            var diag=Panel(overview,"Diagnostics",915,408,625,210);Txt(diag,"DIAGNOSTICS",18,4,590,42,26,Cyan);var inset=Panel(diag,"Fault status enclosure",14,50,597,145);diagnosticsShell=inset.GetComponent<NexusMonitorGraphic>();diagnosticsShell.style=3;diagnosticsShell.accent=Amber;diagnosticIcon=Txt(inset,"…",12,20,80,96,52,Amber,TextAlignmentOptions.Center);diagnostics=Txt(inset,"Awaiting current evaluation",104,14,475,118,23,Amber,TextAlignmentOptions.TopLeft);diagnostics.textWrappingMode = TMPro.TextWrappingModes.Normal;
            detail=Panel(body,"Application Page",312,265,1540,620);detailTitle=Txt(detail,"ELECTRICAL",24,10,1492,55,34,Cyan);
            var viewport=RectAt(detail,"Detail viewport",24,76,1492,520);viewport.gameObject.AddComponent<RectMask2D>();var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;detailText=Txt(viewport,"",0,0,1480,520,26,White,TextAlignmentOptions.TopLeft);detailText.textWrappingMode = TMPro.TextWrappingModes.Normal;detailText.overflowMode=TextOverflowModes.Overflow;detailText.raycastTarget=false;var hit=viewport.gameObject.AddComponent<Image>();hit.color=new Color(0,0,0,.001f);scroll.content=detailText.rectTransform;scroll.verticalNormalizedPosition=1;var fitter=detailText.gameObject.AddComponent<ContentSizeFitter>();fitter.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            settingsRoot=RectAt(detail,"Monitor settings",24,85,1480,500);Txt(settingsRoot,"SCREEN BRIGHTNESS",0,0,800,48,28,White);ButtonAt(settingsRoot,"DIM",0,55,200,58,()=>brightness=Mathf.Max(.25f,brightness-.15f));ButtonAt(settingsRoot,"BRIGHTEN",210,55,220,58,()=>brightness=Mathf.Min(1,brightness+.15f));ButtonAt(settingsRoot,"TOGGLE REDUCED MOTION",0,145,500,60,()=>reducedMotion=!reducedMotion);ButtonAt(settingsRoot,"TOGGLE CLOCK",0,230,500,60,()=>showClock=!showClock);ButtonAt(settingsRoot,"CLEAR HISTORY",0,315,500,60,()=>{ClearGraphs();events.Clear();});
            aiButton=ButtonAt(detail,"OPEN EXISTING SPARK AI",24,480,470,70,()=>openExistingSparkAI.Invoke()).rectTransform.parent as RectTransform;
            var foot=Panel(body,"Footer",68,915,1784,90);footer=Txt(foot,"CONNECTION WAITING",25,4,1490,82,24,Green);clock=Txt(foot,"",1510,4,240,82,31,Muted,TextAlignmentOptions.Center);
            sweep=Graphic(body,"Subtle scan sweep",313,265,1539,618,NexusMonitorGraphic.Mode.Pulse,Cyan);
            // Glass sits above the content, not below opaque panels. No input interception.
            var overlay=screenFx=RectAt(frameRoot,"Screen atmosphere",51,34,1818,1012).gameObject.AddComponent<RawImage>();overlay.raycastTarget=false;
            var fx=Resources.Load<Material>("NexusMonitor/NexusScreenFX");var shader=Shader.Find("ProjectSpark/Nexus/ScreenAtmosphere");
            if(fx||shader){runtimeFx=fx?new Material(fx):new Material(shader);overlay.material=runtimeFx;}else overlay.enabled=false;
            // The reopen control sits outside the hidden frame, so close remains reversible.
            ButtonAt(surface,"OPEN MONITOR",12,12,250,55,Open).rectTransform.parent.gameObject.AddComponent<NexusReopenControl>().monitor=this;
            Navigate(0);
        }
        public bool IsOpen=>visible;
    }
}
