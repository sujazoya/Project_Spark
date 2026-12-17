using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace ProjectSpark.GlobalServices.Health
{
    [DisallowMultipleComponent]
    public sealed class SparkHealthDashboard:MonoBehaviour
    {
        public SparkHealthMonitor monitor;public TMP_FontAsset font;
        public bool Built{get;private set;}
        readonly Color cyan=new Color(.35f,.87f,1),panel=new Color(.06f,.15f,.21f),dark=new Color(.02f,.055f,.085f);
        RectTransform body,canvas;TMP_Text fps,p95,memory,alloc,signals,work,advice,graphLabel;SparkHealthGraph graph;
        void Start(){Build();}
        void OnEnable(){if(monitor!=null)monitor.SamplePublished+=QueueSampleRefresh;if(Built)Refresh();}
        void OnDisable(){if(monitor!=null)monitor.SamplePublished-=QueueSampleRefresh;ProjectSpark.RuntimeOmega.OmegaFrameScheduler.CancelOwner(this);}
        private Func<bool> omegaSampleStep;
        private void QueueSampleRefresh(){if(!Built||!isActiveAndEnabled)return;if(omegaSampleStep==null)omegaSampleStep=RunSampleRefresh;if(!ProjectSpark.RuntimeOmega.OmegaFrameScheduler.TrySchedule(this,"health.sample",ProjectSpark.RuntimeOmega.OmegaPriority.Background,omegaSampleStep))Refresh();}
        private bool RunSampleRefresh(){Refresh();return true;}
        RectTransform Child(Transform p,string name){var o=new GameObject(name,typeof(RectTransform));o.transform.SetParent(p,false);return (RectTransform)o.transform;}
        void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
        void Height(RectTransform r,float h){var l=r.gameObject.AddComponent<LayoutElement>();l.minHeight=l.preferredHeight=h;l.flexibleHeight=0;}
        TMP_Text Text(Transform p,string value,float size,float h){var r=Child(p,"Label");Height(r,h);var t=r.gameObject.AddComponent<TextMeshProUGUI>();if(font!=null)t.font=font;t.text=value;t.fontSize=size;t.color=cyan;t.raycastTarget=false;t.alignment=TextAlignmentOptions.MidlineLeft;return t;}
        RectTransform Panel(Transform p,string name,float h){var r=Child(p,name);Height(r,h);r.gameObject.AddComponent<Image>().color=panel;var l=r.gameObject.AddComponent<VerticalLayoutGroup>();l.padding=new RectOffset(14,14,8,8);l.spacing=4;l.childControlHeight=true;l.childForceExpandHeight=false;l.childControlWidth=true;l.childForceExpandWidth=true;return r;}
        void Button(Transform p,string name,Action act){var r=Child(p,name);Height(r,42);var im=r.gameObject.AddComponent<Image>();im.color=panel;var b=r.gameObject.AddComponent<Button>();b.targetGraphic=im;b.onClick.AddListener(()=>{act();Refresh();});var t=Child(r,"Text");Stretch(t);var label=t.gameObject.AddComponent<TextMeshProUGUI>();if(font!=null)label.font=font;label.text=name;label.fontSize=21;label.color=Color.white;label.alignment=TextAlignmentOptions.Center;label.raycastTarget=false;}
        public void Build(){
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var __sparkUiOmegaStart = System.Diagnostics.Stopwatch.GetTimestamp();
            UnityEngine.Debug.Log("[SparkUIOmega] BEGIN SparkUIOmega/SparkHealthDashboard/Build");
            UnityEngine.Profiling.Profiler.BeginSample("SparkUIOmega/SparkHealthDashboard/Build");
            try
            {
#endif
if(Built)return;canvas=Child(transform,"Nexus Health Canvas");var c=canvas.gameObject.AddComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=100;var sc=canvas.gameObject.AddComponent<CanvasScaler>();sc.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;sc.referenceResolution=new Vector2(1280,720);sc.matchWidthOrHeight=0;canvas.gameObject.AddComponent<GraphicRaycaster>();var bg=Child(canvas,"Background");Stretch(bg);bg.gameObject.AddComponent<Image>().color=dark;
            var view=Child(bg,"Viewport");Stretch(view);view.offsetMin=new Vector2(24,16);view.offsetMax=new Vector2(-24,-16);view.gameObject.AddComponent<Image>().color=dark;view.gameObject.AddComponent<RectMask2D>();var scroll=view.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.viewport=view;
            body=Child(view,"Content");body.anchorMin=new Vector2(0,1);body.anchorMax=Vector2.one;body.pivot=new Vector2(.5f,1);body.offsetMin=body.offsetMax=Vector2.zero;var layout=body.gameObject.AddComponent<VerticalLayoutGroup>();layout.spacing=8;layout.padding=new RectOffset(12,12,8,8);layout.childControlHeight=true;layout.childForceExpandHeight=false;layout.childControlWidth=true;layout.childForceExpandWidth=true;body.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;scroll.content=body;
            Text(body,"SPARK // NEXUS HEALTH",34,43);Text(body,"SARABIX INTERACTIVE  /  LOCAL DIAGNOSTICS  /  TELEMETRY OFF",18,28);
            var row=Child(body,"Metrics");Height(row,114);var h=row.gameObject.AddComponent<HorizontalLayoutGroup>();h.spacing=8;h.childControlWidth=h.childForceExpandWidth=true;h.childControlHeight=true;h.childForceExpandHeight=false;
            var a=Panel(row,"Frame rate",114);Text(a,"FRAME RATE / FPS",18,24);fps=Text(a,"--",35,52);
            var b=Panel(row,"Frame time",114);Text(b,"P95 FRAME TIME / ms",18,24);p95=Text(b,"--",35,52);
            var d=Panel(row,"Unity memory",114);Text(d,"UNITY ALLOCATED / MiB",18,24);memory=Text(d,"--",35,52);
            var gp=Panel(body,"Frame history",178);graphLabel=Text(gp,"P95 HISTORY / gold: target budget",20,28);var g=Child(gp,"Graph");Height(g,125);if(g.GetComponent<CanvasRenderer>()==null)g.gameObject.AddComponent<CanvasRenderer>();graph=g.gameObject.AddComponent<SparkHealthGraph>();graph.monitor=monitor;graph.color=cyan;graph.raycastTarget=false;
            alloc=Text(Panel(body,"Memory counters",70),"",21,50);signals=Text(Panel(body,"Health signals",104),"",20,84);work=Text(Panel(body,"Native timings",70),"",20,50);advice=Text(Panel(body,"Recommendation",65),"",20,45);
            var buttons=Child(body,"Controls");Height(buttons,44);var l=buttons.gameObject.AddComponent<HorizontalLayoutGroup>();l.spacing=8;l.childControlWidth=l.childForceExpandWidth=true;l.childControlHeight=true;l.childForceExpandHeight=false;
            Button(buttons,"Pause / resume",()=>{if(monitor!=null)monitor.SetPaused(!monitor.Paused);});Button(buttons,"Clear archive",()=>{if(monitor!=null)monitor.ClearArchive();});Text(body,"NO AUTOMATIC QUALITY CHANGES / NO NETWORK UPLOAD / STALLS ARE NOT CONFIRMED ANRs",18,32);Built=true;Refresh();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            }
            finally
            {
                UnityEngine.Profiling.Profiler.EndSample();
                var __sparkUiOmegaMs = (System.Diagnostics.Stopwatch.GetTimestamp() - __sparkUiOmegaStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                UnityEngine.Debug.Log("[SparkUIOmega] END SparkUIOmega/SparkHealthDashboard/Build elapsed_ms=" + __sparkUiOmegaMs.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
            }
#endif
}
        static string MiB(long n)=>n<0?"N/A":(n/1048576d).ToString("F1");
        static string FrameMs(double ms)=>ms<0?"N/A":ms.ToString("F2")+" ms";
        static string Timing(int n,double ms)=>n==0?"UNBOUND / NO SAMPLES":$"{ms:F2} ms ({n})";
        public void Refresh(){if(!Built)return;graph.Refresh();if(monitor==null||!monitor.HasSample){fps.text=p95.text=memory.text="--";alloc.text=signals.text=work.text="Waiting for local samples";advice.text=monitor==null?"Monitor not assigned":monitor.Paused?"PAUSED":"Collecting frame window";graphLabel.text="P95 HISTORY / gold: target budget";return;}var s=monitor.Latest;fps.text=s.fps.ToString("F1");p95.text=s.p95Ms.ToString("F1");memory.text=MiB(s.unityAllocatedBytes);alloc.text=$"Reserved {MiB(s.unityReservedBytes)} MiB   |   Managed {MiB(s.managedBytes)} MiB\nGC allocation (latest recorded frame) {MiB(s.gcFrameBytes)} MiB   |   GC generation counts +{s.gcCollections}";signals.text=$"Frames {s.frames}   Slow {s.slowFrames}   Stalls {s.stalls}   Peak {s.maxMs:F1} ms\nCPU {FrameMs(s.cpuFrameMs)}   |   GPU {FrameMs(s.gpuFrameMs)} (latest supported timing)\nWarning {s.warnings}   Error {s.errors}   Exception {s.exceptions}   Low memory {s.lowMemory}   Thermal {(s.thermal<0?"N/A":s.thermal.ToString())}   Battery {(s.battery<0?"N/A":(s.battery*100).ToString("F0")+"%")}";work.text=$"NATIVE SLOT {(s.nativeSlot<0?"N/A":s.nativeSlot.ToString())}   |   SOLVER {Timing(s.solverCount,s.solverMeanMs)}   |   AI {Timing(s.aiCount,s.aiMeanMs)}\nLEVEL LOAD {Timing(s.loadCount,s.loadMeanMs)}";advice.text=(monitor.Paused?"PAUSED / LAST SAMPLE  |  ":"")+SparkHealthPolicy.Advice(s,Mathf.Clamp(monitor.targetFps,30,120));float max=50;for(int i=0;i<monitor.Archive.Count;i++)max=Mathf.Max(max,(float)monitor.Archive.At(i).p95Ms);graphLabel.text=$"P95 HISTORY / 0-{max:F0} ms / {monitor.Archive.Count} windows / gold: target budget";}
    }
}
