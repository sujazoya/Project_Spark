using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectSpark.SparkV5.Pro
{
    public sealed partial class SparkNexusPanel
    {
        private bool architectTab;
        private Button architectTabButton,archSolve,archRecord;
        private GameObject[] architectChildren;
        private SparkArchitectDraft archDraft=new SparkArchitectDraft();
        private readonly List<SparkArchitectDraft> archUndo=new List<SparkArchitectDraft>(),archRedo=new List<SparkArchitectDraft>();
        private SparkArchitectCanvas archCanvas;
        private TMP_Text archState,archResult,archCursor,archSelected,archReport;
        private TMP_InputField archValue,archRd,archSource,archStart,archEnd,archGoal;
        private SparkGenesisPlot archPlotA,archPlotB;
        private SparkTranscendenceModels.Model archView;
        private int archSelection=-1,archPending=-1,archSample;
        private string archTool="select",archPart="r",archMode="Manual",archCommand="",archSolved="",archNotice="",archValidation="";
        private bool archDirty=true,archWasLocked,archMoved,archValid;
        private SparkArchitectDraft archDragBefore;
        private readonly Dictionary<string,Button> archTools=new Dictionary<string,Button>(),archModes=new Dictionary<string,Button>(),archAnalysis=new Dictionary<string,Button>();
        private const string ArchitectKey="ProjectSpark.TitanV13.ArchitectDraft";
        private void HideArchitect(){architectTab=false;if(architectTabButton)architectTabButton.image.color=Surface;if(architectChildren!=null)foreach(var c in architectChildren)c.SetActive(false);archPending=-1;}
        private void SwitchArchitect(){
            transTab=false;infinityTab=false;architectTab=true;dcTabButton.image.color=Surface;infinityTabButton.image.color=Surface;transTabButton.image.color=Surface;architectTabButton.image.color=BlueGlass;
            foreach(var c in dcLabChildren)c.SetActive(false);foreach(var c in infinityChildren)c.SetActive(false);foreach(var c in transChildren)c.SetActive(false);foreach(var c in architectChildren)c.SetActive(true);
            if(labScroll)labScroll.verticalNormalizedPosition=1;ArchSync();RefreshArchitect();
        }
        private TMP_InputField ArchField(Transform row,string name,string value){var label=LabLabel(row,name,12,Muted,40);label.GetComponent<LayoutElement>().preferredWidth=96;var f=MakeInput((RectTransform)row);f.GetComponent<LayoutElement>().flexibleWidth=1;f.characterLimit=24;f.SetTextWithoutNotify(value);return f;}
        private void BuildArchitectLab(){
            var title=LabLabel(labStack,"ARCHITECT // VISUAL ENGINEERING",20,Cyan,42);title.fontStyle=FontStyles.Bold;
            LabLabel(labStack,"ISOLATED WORKSPACE  /  Draw, connect and solve. No live circuit edits.",12,Muted,40);
            var modes=Row(labStack,44);foreach(string m in new[]{"Manual","Assisted","Auto"}){string key=m;archModes.Add(key,ButtonFor(modes,key,()=>{archMode=key;foreach(var b in archModes)b.Value.image.color=b.Key==archMode?BlueGlass:Surface;archDirty=true;RefreshArchitect();}));}
            var tools=Row(labStack,44);foreach(string t in new[]{"select","wire","output"}){string key=t;archTools.Add(key,ButtonFor(tools,t.ToUpperInvariant(),()=>ArchTool(key)));}
            var parts=Row(labStack,44);foreach(string k in new[]{"r","c","l","d"}){string key=k;ButtonFor(parts,k=="r"?"+ R":k=="c"?"+ C":k=="l"?"+ L":"+ D",()=>{archPart=key;ArchTool("place");});}
            var board=Rect(labStack,"ARCHITECT schematic workspace");var le=board.gameObject.AddComponent<LayoutElement>();le.minHeight=340;le.preferredHeight=400;board.gameObject.AddComponent<CanvasRenderer>();archCanvas=board.gameObject.AddComponent<SparkArchitectCanvas>();archCanvas.Bind(this);archCanvas.raycastTarget=true;
            LabLabel(labStack,"Tap +R/C/L/D then the canvas to place. SELECT: drag a part. WIRE: tap two ports. OUTPUT: tap a port. Crossed lines are NOT junctions; cyan ports are terminals.",12,Muted,80);
            var edits=Row(labStack,44);ButtonFor(edits,"Rotate",()=>ArchEditSelected(p=>p.vertical=!p.vertical));ButtonFor(edits,"Unwire",ArchUnwire);ButtonFor(edits,"Remove",ArchRemove);
            var history=Row(labStack,44);ButtonFor(history,"Undo",()=>ArchHistory(false));ButtonFor(history,"Redo",()=>ArchHistory(true));ButtonFor(history,"Auto layout",()=>{if(ArchAllowed()){ArchPush();SparkArchitectModel.Layout(archDraft);ArchChanged();}});
            archSelected=LabLabel(labStack,"No component selected",14,Cyan,34);
            archValue=ArchField(Row(labStack,44),"Value","1000");archRd=ArchField(Row(labStack,44),"Diode Rd Ω","1");
            ButtonFor(Row(labStack,44),"Apply selected properties",ArchApplyPart);
            var analyses=Row(labStack,44);foreach(string a in new[]{"ac","step","dc"}){string key=a;archAnalysis.Add(key,ButtonFor(analyses,a.ToUpperInvariant(),()=>{if(!ArchAllowed())return;ArchPush();archDraft.mode=key;if(key=="step")archDraft.end=10;else if(key=="ac"){archDraft.start=10;archDraft.end=100000;if(archDraft.source<=0)archDraft.source=1;}ArchChanged();}));}
            archSource=ArchField(Row(labStack,44),"Source V","1");archStart=ArchField(Row(labStack,44),"Start Hz","10");archEnd=ArchField(Row(labStack,44),"End Hz / ms","100000");ButtonFor(Row(labStack,44),"Apply analysis settings",ArchApplySettings);
            var presets=Row(labStack,44);ButtonFor(presets,"RC filter",()=>ArchImport("trans ac 1 10 100000 2 r,1,2,1000 c,2,0,1"));ButtonFor(presets,"RLC step",()=>ArchImport("trans step 5 30 2 r,1,3,100 l,3,2,100 c,2,0,10"));ButtonFor(presets,"Diode",()=>ArchImport("trans dc 5 2 r,1,2,330 d,2,0,0.7,1"));
            archGoal=ArchField(Row(labStack,44),"Target Hz","1000");var ai=Row(labStack,44);ButtonFor(ai,"AI low-pass",()=>ArchDesign(false));ButtonFor(ai,"AI high-pass",()=>ArchDesign(true));
            var misc=Row(labStack,44);ButtonFor(misc,"New draft",()=>{if(ArchAllowed()){ArchPush();archDraft=new SparkArchitectDraft();archSelection=-1;ArchChanged();}});ButtonFor(misc,"Use last TRANS",()=>{if(omega)ArchImport(omega.TransLastCommand);});
            archState=LabLabel(labStack,"",13,Amber,74);
            var solve=Row(labStack,46);archSolve=ButtonFor(solve,"Solve preview",ArchCalculate);archRecord=ButtonFor(solve,"Record to Spark",()=>{if(!ArchAllowed()||workflow.Busy)return;if(archView==null||archSolved!=archCommand)return;if(omega.OmegaBlocker(archCommand).Length==0)LabSubmit(archCommand);});
            archResult=LabLabel(labStack,"",14,Ink,88);archPlotA=TransGraph("ARCHITECT channel A");archPlotB=TransGraph("ARCHITECT channel B");
            var curs=Row(labStack,44);ButtonFor(curs,"Sample −",()=>ArchSample(-1));ButtonFor(curs,"Sample +",()=>ArchSample(1));ButtonFor(curs,"End",()=>ArchSample(10000));archCursor=LabLabel(labStack,"",13,Cyan,78);
            var research=Row(labStack,44);ButtonFor(research,"AI compare R ±20%",ArchResearch);ButtonFor(research,"Self test",()=>{if(ArchAllowed())archReport.text=SparkArchitectModel.SelfTest();});archReport=LabLabel(labStack,"",12,Muted,220);
            var storage=Row(labStack,44);ButtonFor(storage,"Save / replace draft",ArchSave);ButtonFor(storage,"Load draft",ArchLoad);
            LabLabel(labStack,"Manual: solve on request. Assisted: validate and recommend. Auto: calculate after committed edits. Save is a separate local draft slot. Models are ideal, isolated predictions; no gameplay objects or native solver writes.",12,Muted,100);
            SparkArchitectModel.Import("trans ac 1 10 100000 2 r,1,2,1000 c,2,0,1",out archDraft,out _);ArchSync();
        }
        private bool ArchAllowed()=>omega&&omega.GenesisLabLock.Length==0&&omega.OmegaBlocker("trans ac").Length==0&&!workflow.Busy;
        private void ArchTool(string t){archTool=t;archPending=-1;archNotice=t=="place"?"Tap a free canvas location to place "+archPart.ToUpperInvariant():"Tool: "+t.ToUpperInvariant();ArchSync();RefreshArchitect();}
        private static void ArchBoundedPush(List<SparkArchitectDraft> list,SparkArchitectDraft d){if(list.Count>=24)list.RemoveAt(0);list.Add(d);}
        private void ArchPush(){ArchBoundedPush(archUndo,archDraft.Copy());archRedo.Clear();}
        private void ArchHistory(bool redo){if(!ArchAllowed())return;var a=redo?archRedo:archUndo;var b=redo?archUndo:archRedo;if(a.Count==0)return;ArchBoundedPush(b,archDraft.Copy());archDraft=a[a.Count-1];a.RemoveAt(a.Count-1);archSelection=-1;ArchChanged();}
        private void ArchChanged(){archPending=-1;archDirty=true;archNotice="";archSolved="";archView=null;archSample=0;archReport.text="";ArchSync();RefreshArchitect();}
        private void ArchSync(){
            if(!archCanvas||archDraft==null)return;archCanvas.SetDraft(archDraft,archSelection,archPending);
            foreach(var p in archTools)p.Value.image.color=p.Key==archTool?BlueGlass:Surface;
            foreach(var p in archModes)p.Value.image.color=p.Key==archMode?BlueGlass:Surface;
            foreach(var p in archAnalysis)p.Value.image.color=p.Key==archDraft.mode?BlueGlass:Surface;
            var part=SparkArchitectModel.Find(archDraft,archSelection);archSelected.text=part==null?"No component selected":part.kind.ToUpperInvariant()+part.id+" / "+(part.kind=="r"?"ohms":part.kind=="c"?"µF":part.kind=="l"?"mH":"forward V");
            archValue.SetTextWithoutNotify(part==null?"":SparkArchitectModel.N(part.value));archRd.SetTextWithoutNotify(part==null?"1":SparkArchitectModel.N(part.rd));archValue.interactable=part!=null;archRd.interactable=part!=null&&part.kind=="d";
            archSource.SetTextWithoutNotify(SparkArchitectModel.N(archDraft.source));archStart.SetTextWithoutNotify(SparkArchitectModel.N(archDraft.start));archEnd.SetTextWithoutNotify(SparkArchitectModel.N(archDraft.end));
        }
        private void ArchEditSelected(Action<SparkArchitectPart> act){if(!ArchAllowed())return;var p=SparkArchitectModel.Find(archDraft,archSelection);if(p==null)return;ArchPush();act(p);ArchChanged();}
        private void ArchUnwire(){if(!ArchAllowed()||archSelection<1)return;ArchPush();archDraft.wires.RemoveAll(w=>w.a/2==archSelection||w.b/2==archSelection);ArchChanged();}
        private void ArchRemove(){if(!ArchAllowed()||archSelection<1)return;ArchPush();archDraft.wires.RemoveAll(w=>w.a/2==archSelection||w.b/2==archSelection);archDraft.parts.RemoveAll(p=>p.id==archSelection);if(archDraft.output/2==archSelection)archDraft.output=1;archSelection=-1;ArchChanged();}
        private void ArchApplyPart(){if(!ArchAllowed())return;var p=SparkArchitectModel.Find(archDraft,archSelection);if(p==null)return;if(!SparkArchitectModel.Number(archValue.text,out double val)||!SparkArchitectModel.Number(archRd.text,out double rd)){ArchMessage("Invalid numeric property (use decimal point).");return;}var candidate=archDraft.Copy();var q=SparkArchitectModel.Find(candidate,p.id);q.value=val;q.rd=rd;if(!SparkArchitectModel.Structure(candidate,out var why)){ArchMessage(why);return;}ArchPush();archDraft=candidate;ArchChanged();}
        private void ArchApplySettings(){if(!ArchAllowed())return;if(!SparkArchitectModel.Number(archSource.text,out double v)||!SparkArchitectModel.Number(archStart.text,out double s)||!SparkArchitectModel.Number(archEnd.text,out double e)){ArchMessage("Invalid analysis settings.");return;}var candidate=archDraft.Copy();candidate.source=v;candidate.start=s;candidate.end=e;if(!SparkArchitectModel.Structure(candidate,out var why)){ArchMessage(why);return;}ArchPush();archDraft=candidate;ArchChanged();}
        private void ArchImport(string cmd){if(!ArchAllowed())return;if(!SparkArchitectModel.Import(cmd,out var draft,out var why)){ArchMessage(why);return;}ArchPush();archDraft=draft;archSelection=-1;ArchChanged();}
        private void ArchDesign(bool high){if(!ArchAllowed())return;if(!SparkArchitectModel.Number(archGoal.text,out double hz)||hz<.1||hz>100000){ArchMessage("Target cutoff: 0.1–100000 Hz.");return;}if(!SparkTranscendenceModels.Design("trans design "+SparkArchitectModel.N(hz),out var model,out var why)){ArchMessage(why);return;}
            if(!SparkArchitectModel.Import(model.Command,out var draft,out why)){ArchMessage(why);return;}
            if(high){var a=draft.parts[0];var b=draft.parts[1];string k=a.kind;double v=a.value;a.kind=b.kind;a.value=b.value;b.kind=k;b.value=v;}
            if(!SparkArchitectModel.Compile(draft,out var cmd,out why)||!omega.TransPreview(cmd,out _,out why)){ArchMessage(why);return;}
            ArchPush();archDraft=draft;archSelection=-1;ArchChanged();ArchCalculate();double actual=1/(2*Math.PI*draft.parts[0].value*draft.parts[1].value*1e-6);ArchMessage(FormattableString.Invariant($"AI {(high?"high-pass":"low-pass")} | cutoff {actual:G5} Hz (target {hz:G5} Hz)."));}
        private void ArchMessage(string text){archNotice=text;RefreshArchitect();}
        internal void ArchitectTap(Vector2 normalized,int terminal,int part){if(!ArchAllowed())return;
            if(archTool=="place"){if(archDraft.parts.Count>=16){ArchMessage("16 component limit.");return;}if(part>0||terminal>=0){ArchMessage("Place in a free canvas area.");return;}int id=1;while(SparkArchitectModel.Find(archDraft,id)!=null)id++;ArchPush();archDraft.parts.Add(new SparkArchitectPart{id=id,kind=archPart,value=archPart=="r"?1000:archPart=="d"?.7:10,x=Mathf.Clamp(normalized.x,.24f,.86f),y=Mathf.Clamp(normalized.y,.12f,.88f)});archSelection=id;archTool="select";ArchChanged();return;}
            if(archTool=="wire"){if(terminal<0)return;if(archPending<0){archPending=terminal;ArchMessage("Select second terminal.");archCanvas.SetDraft(archDraft,archSelection,archPending);return;}var candidate=archDraft.Copy();if(!SparkArchitectModel.AddWire(candidate,archPending,terminal,out var why)){archPending=-1;archCanvas.SetDraft(archDraft,archSelection,archPending);ArchMessage(why);return;}ArchPush();archDraft=candidate;ArchChanged();return;}
            if(archTool=="output"){if(terminal<0)return;ArchPush();archDraft.output=terminal;ArchChanged();return;}
            archSelection=part;ArchSync();}
        internal bool ArchitectBeginDrag(int part){if(archTool!="select"||!ArchAllowed()||part<1)return false;archSelection=part;archDragBefore=archDraft.Copy();archMoved=false;ArchSync();return true;}
        internal void ArchitectDrag(Vector2 normalized){if(archDragBefore==null||!ArchAllowed())return;var p=SparkArchitectModel.Find(archDraft,archSelection);if(p==null)return;p.x=Mathf.Clamp(normalized.x,.24f,.86f);p.y=Mathf.Clamp(normalized.y,.12f,.88f);archMoved=true;archCanvas.SetDraft(archDraft,archSelection,archPending);}
        internal void ArchitectEndDrag(){if(archDragBefore==null)return;if(archMoved){ArchBoundedPush(archUndo,archDragBefore);archRedo.Clear();}archDragBefore=null;archMoved=false;ArchSync();}
        private void ArchCalculate(){if(!ArchAllowed())return;if(!SparkArchitectModel.Compile(archDraft,out archCommand,out var why)||!omega.TransPreview(archCommand,out archView,out why)){archView=null;archSolved="";ArchRenderPlots();ArchMessage(why);return;}archValid=true;archDirty=false;archValidation="";archNotice="";archSolved=archCommand;archSample=0;ArchRenderPlots();RefreshArchitect();}
        private void ArchRenderPlots(){if(archView==null){archPlotA.SetData(null,null,false);archPlotB.SetData(null,null,false);archResult.text="No solved draft.";archCursor.text="";return;}var v=archView;archResult.text=v.Summary;archPlotA.SetData(v.X,v.A,true);archPlotB.SetData(v.X,v.B,true);ArchSample(0);}
        private void ArchSample(int delta){if(!ArchAllowed()||archView==null)return;var v=archView;archSample=Mathf.Clamp(archSample+delta,0,v.X.Length-1);int i=archSample;double x=v.Kind=="ac"?Math.Pow(10,v.X[i]):v.X[i];archCursor.text=FormattableString.Invariant($"Sample {i+1}/{v.X.Length} | {x:G5} {(v.Kind=="ac"?"Hz":v.Kind=="step"?"ms":"point")}\n{v.First}: {v.A[i]:G5}\n{v.Second}: {v.B[i]:G5}");archPlotA.SetCursor(i);archPlotB.SetCursor(i);}
        private void RefreshArchitect(){if(!architectTab||!LabVisible||!archCanvas||!omega)return;bool allowed=ArchAllowed();if(!allowed){if(!archWasLocked){archWasLocked=true;archDirty=true;archView=null;archSolved="";ArchRenderPlots();archReport.text="";}archState.text="BLOCKED / Finish current operation or exit restricted mode.";archSolve.interactable=archRecord.interactable=false;return;}if(archWasLocked){archWasLocked=false;archDirty=true;}
            if(archDirty){archDirty=false;archValid=SparkArchitectModel.Compile(archDraft,out archCommand,out archValidation);archView=null;archSolved="";if(archValid&&archMode=="Auto"){if(omega.TransPreview(archCommand,out archView,out var error))archSolved=archCommand;else archNotice=error;}ArchRenderPlots();}
            string state=(archValid?"VALID DRAFT / "+archMode+" / "+archDraft.parts.Count+" parts, "+archDraft.wires.Count+" wires": "DRAFT / "+archValidation)+(archMode=="Assisted"&&archValid?"\nSuggested: Solve preview, then Record to Spark.":"")+(archNotice.Length>0?"\n"+archNotice:"");if(archState.text!=state)archState.text=state;archSolve.interactable=archValid;archRecord.interactable=archValid&&archView!=null&&archSolved==archCommand;}
        private void ArchResearch(){if(!ArchAllowed())return;var p=archDraft.parts.Find(x=>x.kind=="r");if(p==null){ArchMessage("Add a resistor to compare.");return;}var report=new System.Text.StringBuilder("ISOLATED RESEARCH / final sample / "+p.kind.ToUpperInvariant()+p.id+"\n");foreach(double factor in new[]{.8,1,1.2}){var d=archDraft.Copy();SparkArchitectModel.Find(d,p.id).value*=factor;if(SparkArchitectModel.Compile(d,out var cmd,out var why)&&omega.TransPreview(cmd,out var v,out why)){int i=v.X.Length-1;report.AppendLine(FormattableString.Invariant($"{factor:G2}x: {v.First} {v.A[i]:G5} | {v.Second} {v.B[i]:G5}"));}else report.AppendLine(factor+"x: "+why);}archReport.text=report.ToString();}
        private void ArchSave(){if(!ArchAllowed())return;try{PlayerPrefs.SetString(ArchitectKey,JsonUtility.ToJson(archDraft));PlayerPrefs.Save();ArchMessage("Saved draft to ARCHITECT slot (replaces prior draft).");}catch(Exception e){ArchMessage("Save failed: "+e.GetType().Name);}}
        private void ArchLoad(){if(!ArchAllowed())return;try{string json=PlayerPrefs.GetString(ArchitectKey,"");if(json.Length==0||json.Length>30000){ArchMessage("No valid saved draft.");return;}var d=JsonUtility.FromJson<SparkArchitectDraft>(json);if(!SparkArchitectModel.Structure(d,out var why)){ArchMessage(why);return;}ArchPush();archDraft=d;archSelection=-1;ArchChanged();}catch(Exception e){ArchMessage("Load failed: "+e.GetType().Name);}}
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class SparkArchitectCanvas : MaskableGraphic, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        SparkNexusPanel owner;SparkArchitectDraft draft;int selected=-1,pending=-1;bool dragging;
        readonly List<TMP_Text> labels=new List<TMP_Text>();
        static readonly Color32 grid=new Color32(34,76,92,170),wire=new Color32(98,221,244,220),accent=new Color32(130,245,255,255),amber=new Color32(255,194,103,255),green=new Color32(134,238,186,255),fill=new Color32(17,52,68,255);
        internal void Bind(SparkNexusPanel panel){owner=panel;for(int i=0;i<18;i++){var go=new GameObject("Schematic label",typeof(RectTransform),typeof(CanvasRenderer));go.transform.SetParent(transform,false);var t=go.AddComponent<TextMeshProUGUI>();t.fontSize=11;t.color=accent;t.richText=false;t.raycastTarget=false;t.alignment=TextAlignmentOptions.Center;t.overflowMode=TextOverflowModes.Ellipsis;t.rectTransform.sizeDelta=new Vector2(76,22);labels.Add(t);}}
        internal void SetDraft(SparkArchitectDraft d,int s,int p){draft=d;selected=s;pending=p;RefreshLabels();SetVerticesDirty();}
        protected override void OnRectTransformDimensionsChange(){base.OnRectTransformDimensionsChange();if(labels.Count>0)RefreshLabels();}
        Vector2 P(float x,float y){var r=rectTransform.rect;return new Vector2(r.xMin+r.width*x,r.yMin+r.height*y);}
        float Half=>Mathf.Clamp(rectTransform.rect.width*.055f,13,23);
        Vector2 Center(SparkArchitectPart p)=>P(p.x,p.y);
        Vector2 Port(int t){if(t==0)return P(.10f,.35f);if(t==1)return P(.10f,.65f);var p=SparkArchitectModel.Find(draft,t/2);if(p==null)return Vector2.zero;var dir=p.vertical?Vector2.up:Vector2.right;return Center(p)+dir*Half*(t%2==0?-1:1);}
        void SetLabel(int i,string text,Vector2 uv,Vector2 offset){var t=labels[i];if(!t.gameObject.activeSelf)t.gameObject.SetActive(true);if(t.text!=text)t.text=text;t.rectTransform.sizeDelta=new Vector2(Mathf.Clamp(rectTransform.rect.width*.18f,42,76),22);t.rectTransform.anchorMin=t.rectTransform.anchorMax=uv;t.rectTransform.anchoredPosition=offset;}
        void RefreshLabels(){if(draft==null||labels.Count!=18)return;for(int i=2+draft.parts.Count;i<labels.Count;i++)if(labels[i].gameObject.activeSelf)labels[i].gameObject.SetActive(false);SetLabel(0,"+ / "+draft.source.ToString("G3",CultureInfo.InvariantCulture)+" V",new Vector2(.1f,.65f),new Vector2(0,12));SetLabel(1,"GND / 0",new Vector2(.1f,.35f),new Vector2(0,-13));int j=2;foreach(var p in draft.parts){SetLabel(j++,p.kind.ToUpperInvariant()+p.id+" "+p.value.ToString("G3",CultureInfo.InvariantCulture),new Vector2(p.x,p.y),new Vector2(0,p.vertical?-Half-12:-15));}}
        void Line(VertexHelper h,Vector2 a,Vector2 b,float w,Color32 c)=>SparkGenesisPlot.Stroke(h,a,b,w,c);
        void RectFill(VertexHelper h,Vector2 p,float x,float y,Color32 c)=>SparkGenesisPlot.Quad(h,p+new Vector2(-x,-y),p+new Vector2(-x,y),p+new Vector2(x,y),p+new Vector2(x,-y),c);
        void Ring(VertexHelper h,Vector2 p,float r,Color32 c){for(int i=0;i<16;i++){float a=i*Mathf.PI/8,b=(i+1)*Mathf.PI/8;Line(h,p+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r,p+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*r,1.5f,c);}}
        void Terminal(VertexHelper h,int t){var p=Port(t);RectFill(h,p,3,3,t==draft.output?green:accent);if(t==pending||t==draft.output)Ring(h,p,8,t==pending?amber:green);}
        protected override void OnPopulateMesh(VertexHelper h){h.Clear();var r=rectTransform.rect;if(r.width<20||r.height<20)return;RectFill(h,r.center,r.width/2,r.height/2,new Color32(7,22,32,250));for(int i=0;i<=16;i++){float f=i/16f;Line(h,P(f,0),P(f,1),.7f,grid);Line(h,P(0,f),P(1,f),.7f,grid);}if(draft==null)return;
            foreach(var w in draft.wires){var a=Port(w.a);var b=Port(w.b);float mid=(a.x+b.x)/2;var q=new Vector2(mid,a.y);var z=new Vector2(mid,b.y);Line(h,a,q,1.6f,wire);Line(h,q,z,1.6f,wire);Line(h,z,b,1.6f,wire);}
            var top=Port(1);var bottom=Port(0);var m=(top+bottom)/2;Line(h,top,m+Vector2.up*5,2,accent);Line(h,bottom,m-Vector2.up*5,2,accent);Line(h,m+new Vector2(-12,5),m+new Vector2(12,5),2,accent);Line(h,m+new Vector2(-7,-5),m+new Vector2(7,-5),2,accent);Terminal(h,0);Terminal(h,1);
            foreach(var p in draft.parts){var c=Center(p);var u=p.vertical?Vector2.up:Vector2.right;var v=new Vector2(-u.y,u.x);float half=Half;Color32 tint=p.id==selected?green:accent;Vector2 Q(float x,float y)=>c+u*x+v*y;
                Line(h,Port(p.id*2),Q(-half*.55f,0),2,tint);Line(h,Q(half*.55f,0),Port(p.id*2+1),2,tint);
                if(p.kind=="r"){float a=half*.55f;SparkGenesisPlot.Quad(h,Q(-a,-7),Q(-a,7),Q(a,7),Q(a,-7),fill);Line(h,Q(-a,-7),Q(-a,7),2,tint);Line(h,Q(-a,7),Q(a,7),2,tint);Line(h,Q(a,7),Q(a,-7),2,tint);Line(h,Q(a,-7),Q(-a,-7),2,tint);}
                else if(p.kind=="c"){Line(h,Q(-4,-9),Q(-4,9),2,tint);Line(h,Q(4,-9),Q(4,9),2,tint);Line(h,Q(-half*.55f,0),Q(-4,0),2,tint);Line(h,Q(4,0),Q(half*.55f,0),2,tint);}
                else if(p.kind=="d"){Line(h,Q(-half*.55f,-8),Q(-half*.55f,8),2,tint);Line(h,Q(-half*.55f,8),Q(half*.55f,0),2,tint);Line(h,Q(half*.55f,0),Q(-half*.55f,-8),2,tint);Line(h,Q(half*.55f,-9),Q(half*.55f,9),2,tint);}
                else{Vector2 prev=Q(-half*.55f,0);for(int i=1;i<=24;i++){float t=i/24f;var next=Q(Mathf.Lerp(-half*.55f,half*.55f,t),Mathf.Abs(Mathf.Sin(t*3*Mathf.PI))*7);Line(h,prev,next,2,tint);prev=next;}}
                Terminal(h,p.id*2);Terminal(h,p.id*2+1);
            }
        }
        bool Local(PointerEventData e,out Vector2 p)=>RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,e.position,e.pressEventCamera,out p);
        Vector2 Norm(Vector2 p){var r=rectTransform.rect;return new Vector2(Mathf.InverseLerp(r.xMin,r.xMax,p.x),Mathf.InverseLerp(r.yMin,r.yMax,p.y));}
        int HitPort(Vector2 p){if(draft==null)return -1;int best=-1;float dist=13*13;for(int t=0;t<=33;t++)if(SparkArchitectModel.HasTerminal(draft,t)){float d=(Port(t)-p).sqrMagnitude;if(d<dist){dist=d;best=t;}}return best;}
        int HitPart(Vector2 p){if(draft==null)return -1;int best=-1;float dist=(Half+9)*(Half+9);foreach(var part in draft.parts){float d=(Center(part)-p).sqrMagnitude;if(d<dist){dist=d;best=part.id;}}return best;}
        public void OnPointerClick(PointerEventData e){if(owner&&Local(e,out var p))owner.ArchitectTap(Norm(p),HitPort(p),HitPart(p));}
        public void OnBeginDrag(PointerEventData e){if(owner&&Local(e,out var p))dragging=owner.ArchitectBeginDrag(HitPart(p));}
        public void OnDrag(PointerEventData e){if(dragging&&owner&&Local(e,out var p))owner.ArchitectDrag(Norm(p));}
        public void OnEndDrag(PointerEventData e){if(dragging&&owner)owner.ArchitectEndDrag();dragging=false;/* EventSystem suppresses click once drag has begun. */}
        protected override void OnDisable(){if(dragging&&owner)owner.ArchitectEndDrag();dragging=false;base.OnDisable();}
    }
}
