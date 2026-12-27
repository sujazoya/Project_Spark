using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ProjectSpark.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectSpark.SparkV5.Pro
{
    [DisallowMultipleComponent]
    public sealed partial class SparkNexusPanel : MonoBehaviour
    {
        private const float FullNavigationWidth = 620f;
        private static readonly Color Cyan = new Color32(111, 236, 255, 255);
        private static readonly Color Ink = new Color32(228, 243, 249, 255);
        private static readonly Color Muted = new Color32(161, 193, 206, 255);
        private static readonly Color Deep = new Color32(8, 19, 29, 252);
        private static readonly Color Surface = new Color32(17, 42, 57, 255);
        private static readonly Color Amber = new Color32(255, 196, 104, 255);
        private static readonly Color Red = new Color32(255, 122, 128, 255);
        private static readonly Color Green = new Color32(129, 239, 181, 255);
        private static readonly Color Violet = new Color32(206, 179, 251, 255);
        private static readonly Color BlueGlass = new Color32(22, 64, 78, 255);
        private static readonly string[] Domains = { "Construction", "Workbench", "Robot", "Teaching", "Session", "OMEGA" };

        [SerializeField] private bool reducedMotion;
        [SerializeField] private Material glass;
        private SparkProExecutive executive;
        private SparkEngineeringControlHub hub;
        private SparkNexusCatalog catalog;
        private SparkNexusContext context;
        private SparkNexusWorkflow workflow;
        private GameObject window;
        private RectTransform safe;
        private RectTransform dial;
        private RectTransform radial;
        private RectTransform domainGrid;
        private LayoutElement navigationSize;
        private TMP_Text voiceSignal;
        private float nextVoiceSample;
        private readonly float[] voiceSamples = new float[256];
        private RectTransform content;
        private ScrollRect scroll;
        private TMP_Text leftTitle, header, instrument, fault, preview, timeline, transcript, approvalText;
        private TMP_InputField input;
        private Button run, approve, dismiss, pause, stop;
        private readonly List<Button> rows = new();
        private readonly List<Button> targetRows = new();
        private readonly List<Button> relatedRows = new();
        private RectTransform targets, related;
        private GameObject approval;
        private NexusCommand selected;
        private IReadOnlyList<NexusTarget> displayedTargets;
        private string domain = "Workbench";
        private GameObject workbenchActions;
        private string rowStamp;
        private string relatedStamp;
        private Vector2 displaySize;
        private bool compact;
        private bool lastApprovalVisible;
        private TMP_Text omegaStatus, omegaNote;
        private float nextOmegaSample;
        private GridLayoutGroup titanGrid;
        private TMP_Text titanDetail, omniRibbon;
        private Image titanFill;
        private GameObject titanBar;
        private string titanFilter="SCIENCE";
        private RectTransform titanFilters;
        private const int OmegaPageSize = 18;
        private static readonly string[] OmegaReleases = { "All", "V2–V12", "V14", "V15", "V16", "V17", "V18" };
        private TMP_InputField actionSearch;
        private string actionQuery = "";
        private RectTransform omegaBrowserControls, omegaFilters;
        private Button omegaPrevious, omegaNext, omegaFavorite;
        private TMP_Text omegaPageLabel, omegaReleaseLabel, omegaViewLabel;
        private int omegaPage, omegaRelease, omegaView;
        private readonly HashSet<string> omegaFavorites = new(StringComparer.Ordinal);
        private readonly List<string> omegaRecent = new();
        private string TitanGroup(string id){
            if(id.StartsWith("omega.field_",StringComparison.Ordinal))return "MOTION";
            if(id.StartsWith("omega.chronos_",StringComparison.Ordinal))return "MOTION";
            if(id.StartsWith("omega.spectrum_",StringComparison.Ordinal))return "SCIENCE";
            if(id.StartsWith("omega.matrix_",StringComparison.Ordinal))return "SCIENCE";
            if(id.StartsWith("omega.sentinel_",StringComparison.Ordinal))return "CORE";
            if(id.StartsWith("omega.forge_",StringComparison.Ordinal))return "MOTION";
            if(id.StartsWith("omega.warp_",StringComparison.Ordinal))return "MOTION";
            if(id.StartsWith("omega.generator_",StringComparison.Ordinal))return "SCIENCE";
            if(id.StartsWith("omega.prime_",StringComparison.Ordinal))return "CORE";
            if(id.StartsWith("omega.absolute_",StringComparison.Ordinal))return "CORE";
            if(id.StartsWith("omega.fusion_",StringComparison.Ordinal))return "CORE";
            if(id.StartsWith("omega.creator_",StringComparison.Ordinal))return "SCIENCE";
            if(id.StartsWith("omega.phoenix_",StringComparison.Ordinal))return "SCIENCE";
            if(id.StartsWith("omega.overlord_",StringComparison.Ordinal))return "SCIENCE";
            if(id.StartsWith("omega.motion_",StringComparison.Ordinal))return "MOTION";
            if(id is "omega.observe_capture" or "omega.observe_compare" or "omega.observe_timeline" or "omega.observe_watch" or "omega.mission_audit" or "omega.predict_resistor" or "omega.patrol" or "omega.electrical" or "omega.scan" or "omega.swarm" or "omega.blueprint" or "omega.echo" or "omega.combo" or "omega.investigate" or "omega.repeat")return "SCIENCE";
            if(id.StartsWith("omega.genesis_",StringComparison.Ordinal)||id.StartsWith("omega.infinity_",StringComparison.Ordinal)||id.StartsWith("omega.trans_",StringComparison.Ordinal))return "SCIENCE";
            if(id.StartsWith("omega.queue_",StringComparison.Ordinal))return "CORE";
            if(id is "omega.reach" or "omega.retract" or "omega.takeoff" or "omega.fly" or "omega.hover" or "omega.land")return "MOTION";
            if(id is "omega.deconstruct" or "omega.telekinesis_preview" or "omega.manifest_tool" or "omega.ascension" or "omega.barrier" or "omega.library" or "omega.zoom" or "omega.isolate" or "omega.reset_view" or "omega.clear_hologram")return "HOLO";
            return "CORE";
        }
        private readonly Dictionary<string, Button> titanTabs = new();
        private readonly Dictionary<Button, SparkTitanCardArt> titanArt = new();
        private void TitanLayout()
        {
            if (!titanGrid || !scroll || !scroll.viewport) return;
            // The viewport, not the grid's preferred width, is the authority.
            float width = scroll.viewport.rect.width;
            if (width <= 1f) return; // First layout pass has not resolved yet.
            bool on = domain == "OMEGA";
            float usable = Mathf.Max(1f, width - titanGrid.padding.horizontal - 1f);
            int columns = on && usable >= 720f ? 2 : 1;
            float cellWidth = Mathf.Max(1f, Mathf.Floor((usable - titanGrid.spacing.x * (columns - 1)) / columns));
            Vector2 cell = new Vector2(cellWidth, on ? (columns == 1 ? 76f : 68f) : 48f);
            if (titanGrid.constraintCount != columns) titanGrid.constraintCount = columns;
            if ((titanGrid.cellSize - cell).sqrMagnitude > 0.01f) titanGrid.cellSize = cell;
        }
        private void PaintTitanTabs()
        {
            foreach (var pair in titanTabs)
                pair.Value.image.color = pair.Key == titanFilter ? BlueGlass : Surface;
        }
        private void StyleTitanCard(Button button, NexusCommand command, string blocker)
        {
            var label = button.GetComponentInChildren<TMP_Text>(true);
            bool on = domain == "OMEGA";
            if (!titanArt.TryGetValue(button, out var art))
            {
                var r = Rect(button.transform, "Titan vector art");
                Stretch(r);
                if (!r.GetComponent<CanvasRenderer>())
                    r.gameObject.AddComponent<CanvasRenderer>();
                art = r.gameObject.AddComponent<SparkTitanCardArt>();
                art.raycastTarget = false;
                r.SetAsFirstSibling();
                titanArt.Add(button, art);
            }
            art.gameObject.SetActive(on);
            label.alignment = on ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Midline;
            label.rectTransform.offsetMin = new Vector2(on ? 52 : 5, 2);
            label.rectTransform.offsetMax = new Vector2(-7, -2);
            label.fontSize = on ? 13 : 14;
            label.enableWordWrapping = on;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.richText = on;
            bool active = omega && omega.OmegaVisualActive && command.Phrase == "spark ability " + omega.TitanActive;
            bool chosen = command == selected;
            bool blocked = !string.IsNullOrEmpty(blocker);
            Color accent = active ? Cyan : blocked ? Amber : Green;
            button.image.color = chosen ? BlueGlass : on ? new Color32(10, 31, 44, 242) : Surface;
            if (!on) { button.image.color = chosen ? BlueGlass : Surface; return; }
            string title = command.Title.Replace("<", "‹").Replace(">", "›");
            string reason = blocker.Replace("<", "‹").Replace(">", "›");
            label.color = Ink;
            label.text = "<b>" + title + "</b>\n<size=10><color=#" + ColorUtility.ToHtmlStringRGB(accent) + ">" +
                (active ? "ACTIVE" : blocked ? "BLOCKED" : "READY") + "</color>  /  " + TitanGroup(command.Id) + "</size>" +
                (blocked && !active ? "\n<size=10><color=#A1C1CE>" + reason + "</color></size>" : "");
            art.Configure(command.Id, accent, chosen, active);
        }

        private readonly Dictionary<string, List<Button>> domainButtons = new();
        private SparkSuperAbilityDirector omega;
        private void RefreshOmega()
        {
            if (!omegaStatus || !executive || !titanDetail || !stop) return;
            if (!omega) omega = SparkSuperAbilityDirector.Ensure(executive);
            if (!omega) return;
            bool show=domain=="OMEGA";
            UpdateBrowserVisibility();
            // Single persistent compact ribbon; avoid repeating status in scrolling content.
            omegaStatus.gameObject.SetActive(false);
            if (omegaNote) omegaNote.gameObject.SetActive(false);
            titanDetail.gameObject.SetActive(false);titanBar.SetActive(show && omega.OmegaVisualActive);
            if(leftTitle)leftTitle.gameObject.SetActive(!show);
            if(instrument)instrument.gameObject.SetActive(true);
            titanFilters.gameObject.SetActive(show);PaintTitanTabs();TitanLayout();
            if (omniRibbon) omniRibbon.gameObject.SetActive(show);
            LabVisibility();
            if (!show) return;
            if(omniRibbon) {
                string line="GRAND OMEGA V19 / "+omega.OmegaMode+" / "+omega.TitanStage+" "+Mathf.RoundToInt(omega.SingularityProgress*100)+"% | "+omega.SingularityQueue+
                    "\nSelected: "+omega.OmniscienceSelection+" | Observations "+omega.OmniscienceCount+"/12 | Experiments "+omega.GenesisCount+"/6"+
                    "\nOperation target: "+omega.TitanTarget;
                line=omega.AbsoluteRibbon+" | "+omega.PrimeRibbon+" | "+omega.GeneratorRibbon+" | "+omega.WarpRibbon+" | "+omega.ForgeRibbon+" | "+omega.SentinelRibbon+" | "+line;
                if(omniRibbon.text!=line)omniRibbon.text=line;
            }
            titanFill.rectTransform.anchorMax=new Vector2(omega.SingularityProgress,1);
            stop.interactable=omega.TitanCanCancel || workflow.Busy || workflow.NativeExtractionActive || (hub && hub.IsExecuting) || (executive.TryGetComponent<SparkEngineeringDeviceOperator>(out var op) && op.IsBusy);
        }
        // Dedicated experimental lab. Existing NEXUS workflow remains the command owner.
        private RectTransform commandBrowser, labBrowser, labStack;
        private ScrollRect labScroll;
        private readonly TMP_InputField[] labFields=new TMP_InputField[5];
        private readonly RectTransform[] labParameterRows=new RectTransform[5];
        private readonly Dictionary<string,Button> labTopologyButtons=new();
        private readonly Dictionary<string,Button> labMetricButtons=new();
        private string labKind="divider", labMetric="V", labSource="DRAFT", labPaintStamp="";
        private TMP_Text labReadout,labDetail,labPlotCaption,labCommitted,labLock;
        private Button labSolve,labPresent,labDemo,labMultiverse,labUseLast,labSave,labLoad,labForget,labHistory,labDraft;
        private SparkGenesisPlot labPlot;
        private SparkGenesisSchematic labSchematic;
        private string labDraftStamp="",labDraftError="";
        private SparkSuperAbilityDirector.GenesisView labDraftView;
        private bool LabVisible => domain=="OMEGA" && titanFilter=="LAB" && actionQuery.Length == 0;
        private void LabVisibility(){
            if(!labBrowser || !commandBrowser)return;
            bool show=LabVisible;
            if(commandBrowser.gameObject.activeSelf==show)commandBrowser.gameObject.SetActive(!show);
            if(labBrowser.gameObject.activeSelf!=show){labBrowser.gameObject.SetActive(show);labPaintStamp="";labDraftStamp="";labDraftView=null;if(show)labScroll.verticalNormalizedPosition=1;}
            if(show)RefreshLab();
        }
        private TMP_Text LabLabel(Transform parent,string text,float font,Color tint,float height){
            var label=Label(parent,text,font,tint);label.enableWordWrapping=true;label.overflowMode=TextOverflowModes.Ellipsis;
            var sizing=label.gameObject.AddComponent<LayoutElement>();sizing.minHeight=height;sizing.preferredHeight=height;sizing.flexibleHeight=0;return label;
        }
        // Third LAB view. Two synchronized plots with sampled cursor readout.
        private bool transTab;
        private Button transTabButton,transSolve;
        private GameObject[] transChildren;
        private TMP_InputField transInput;
        private TMP_Text transStatus,transReadout,transCursor,transDetail,transAxes;
        private SparkGenesisPlot transPlotA,transPlotB;
        private SparkTranscendenceModels.Model transView;
        private string transStamp="",transError="";
        private int transIndex;
        private void SwitchTrans(){
            HideArchitect();
            transTab=true;infinityTab=false;dcTabButton.image.color=Surface;infinityTabButton.image.color=Surface;transTabButton.image.color=BlueGlass;
            foreach(var c in dcLabChildren)c.SetActive(false);foreach(var c in infinityChildren)c.SetActive(false);foreach(var c in transChildren)c.SetActive(true);
            transStamp="";if(labScroll)labScroll.verticalNormalizedPosition=1;RefreshLab();
        }
        private void TransDraft(string s){transInput.SetTextWithoutNotify(s);transStamp="";transIndex=0;RefreshTrans();}
        private string TransDraftCommand()=>string.Join(" ",transInput.text.ToLowerInvariant().Split((char[])null,StringSplitOptions.RemoveEmptyEntries));
        private void TransSubmit(string command){if(!omega||workflow.Busy)return;string why=omega.OmegaBlocker(command);if(why.Length>0){transStatus.text=why;return;}LabSubmit(command);}
        private SparkGenesisPlot TransGraph(string name){var p=Rect(labStack,name);var s=p.gameObject.AddComponent<LayoutElement>();s.minHeight=120;s.preferredHeight=150;p.gameObject.AddComponent<CanvasRenderer>();var plot=p.gameObject.AddComponent<SparkGenesisPlot>();plot.raycastTarget=false;return plot;}
        private void BuildTransLab(){
            var title=LabLabel(labStack,"TRANSCENDENCE // ENGINEERING LAB",20,Cyan,38);title.fontStyle=FontStyles.Bold;
            LabLabel(labStack,"RLC / AC / TRANSIENT / DIODE DC  •  ISOLATED MODEL",12,Muted,36);
            var presets=Row(labStack,46);ButtonFor(presets,"RC filter",()=>TransDraft("trans ac 1 10 100000 2 r,1,2,1000 c,2,0,1"));ButtonFor(presets,"RLC step",()=>TransDraft("trans step 5 30 2 r,1,3,100 l,3,2,100 c,2,0,10"));ButtonFor(presets,"Diode DC",()=>TransDraft("trans dc 5 2 r,1,2,330 d,2,0,0.7,1"));
            var edit=Row(labStack,100);transInput=MakeInput(edit);transInput.GetComponent<LayoutElement>().flexibleWidth=1;transInput.characterLimit=850;transInput.lineType=TMP_InputField.LineType.MultiLineNewline;transInput.SetTextWithoutNotify("trans ac 1 10 100000 2 r,1,2,1000 c,2,0,1");transInput.onValueChanged.AddListener(_=>RefreshTrans());
            LabLabel(labStack,"0=ground, 1=source, 2–7=internal nodes. R ohm, C uF, L mH, D forward V and dynamic ohm. Up to 16 branches. AC: V fmin fmax output; step: V duration_ms output; DC: V output. Separate branches with spaces.",12,Muted,104);
            transStatus=LabLabel(labStack,"",12,Amber,42);
            var actions=Row(labStack,46);transSolve=ButtonFor(actions,"Solve / record",()=>TransSubmit(TransDraftCommand()));ButtonFor(actions,"Use last",()=>{if(omega&&omega.TransLastCommand.Length>0)TransDraft(omega.TransLastCommand);});ButtonFor(actions,"Design 1 kHz",()=>TransSubmit("trans design"));
            transReadout=LabLabel(labStack,"",15,Ink,78);transAxes=LabLabel(labStack,"",12,Cyan,70);
            transPlotA=TransGraph("Gain or voltage");transPlotB=TransGraph("Phase or current");
            var cursors=Row(labStack,44);ButtonFor(cursors,"Cursor −",()=>{transIndex=Math.Max(0,transIndex-1);TransCursorRead();});ButtonFor(cursors,"Cursor +",()=>{if(transView!=null)transIndex=Math.Min(transView.X.Length-1,transIndex+1);TransCursorRead();});ButtonFor(cursors,"End",()=>{if(transView!=null)transIndex=transView.X.Length-1;TransCursorRead();});transCursor=LabLabel(labStack,"",13,Cyan,66);
            transDetail=LabLabel(labStack,"",13,Muted,180);
            var experiments=Row(labStack,44);ButtonFor(experiments,"Research",()=>TransSubmit("trans research"));ButtonFor(experiments,"Open R1",()=>TransSubmit("trans fault open 1"));ButtonFor(experiments,"Short R1",()=>TransSubmit("trans fault short 1"));
            var storage=Row(labStack,44);ButtonFor(storage,"Save last",()=>TransSubmit("trans save"));ButtonFor(storage,"Load",()=>TransSubmit("trans load"));ButtonFor(storage,"Report",()=>TransSubmit("trans report"));
            var tools=Row(labStack,44);ButtonFor(tools,"Mission",()=>TransSubmit("trans mission"));ButtonFor(tools,"Help",()=>TransSubmit("trans help"));
            LabLabel(labStack,"Draft graphs are predictions. Research and finite open/short faults use the last recorded model and do not change it. The cursor reports a sampled point, not an interpolated measurement. Save replaces one local slot. No native circuit writes.",12,Muted,90);
        }
        private void TransCursorRead(){if(transView==null){transCursor.text="No valid sample";return;}var v=transView;int i=Math.Max(0,Math.Min(transIndex,v.X.Length-1));transIndex=i;double x=v.Kind=="ac"?Math.Pow(10,v.X[i]):v.X[i];transCursor.text=FormattableString.Invariant($"SAMPLE {i+1}/{v.X.Length} | {x:G5} {(v.Kind=="ac"?"Hz":v.Kind=="step"?"ms":"point")}\n{v.First}: {v.A[i]:G6}\n{v.Second}: {v.B[i]:G6}");transPlotA.SetCursor(i);transPlotB.SetCursor(i);}
        private void RefreshTrans(){
            if(!LabVisible||!transTab||!omega||!transInput)return;
            string command=TransDraftCommand(),lockReason=omega.GenesisLabLock,key=command+"|"+lockReason;
            string blocker=omega.OmegaBlocker(command);transStatus.text=blocker.Length>0?blocker:"READY / Isolated engineering draft";
            if(transStamp!=key){transStamp=key;omega.TransPreview(command,out transView,out transError);var v=transView;
                if(v==null){transPlotA.SetData(null,null,false);transPlotB.SetData(null,null,false);transReadout.text=transError;transAxes.text="";transDetail.text="";}
                else{transReadout.text="DRAFT / "+v.Summary;transAxes.text=v.Axis+"\nA: "+v.First+"\nB: "+v.Second;transPlotA.SetData(v.X,v.A,true);transPlotB.SetData(v.X,v.B,true);transDetail.text=v.Detail;}
                TransCursorRead();
            }
            if(transView==null&&lockReason.Length==0)transStatus.text=transError;
            transSolve.interactable=!workflow.Busy&&blocker.Length==0&&transView!=null;
        }

        // INFINITY is a second view in the existing scrollable LAB, not a separate window.
        private bool infinityTab;
        private GameObject[] dcLabChildren,infinityChildren;
        private Button infinityTabButton,dcTabButton,infinitySolve,infinityResearch,infinitySave,infinityLoad,infinityLibrary,infinityClear;
        private readonly Dictionary<string,Button> infinityKinds=new();
        private readonly Dictionary<string,Button> infinityMetrics=new();
        private readonly TMP_InputField[] infinityFields=new TMP_InputField[5];
        private readonly TMP_Text[] infinityLabels=new TMP_Text[5];
        private readonly RectTransform[] infinityRows=new RectTransform[5];
        private TMP_InputField infinityNet,infinitySlot;
        private RectTransform infinityNetRow;
        private TMP_Text infinityStatus,infinityReadout,infinityCaption,infinityDetail,infinityCommitted;
        private SparkGenesisPlot infinityPlot;
        private string infinityKind="rc",infinityMetric="V",infinityStamp="",infinityError="";
        private SparkInfinityModels.View infinityView;
        private void SwitchInfinity(bool on){
            HideArchitect();
            transTab=false;if(transTabButton)transTabButton.image.color=Surface;if(transChildren!=null)foreach(var c in transChildren)c.SetActive(false);
            infinityTab=on;dcTabButton.image.color=on?Surface:BlueGlass;infinityTabButton.image.color=on?BlueGlass:Surface;
            if(dcLabChildren!=null)foreach(var c in dcLabChildren)c.SetActive(!on);
            if(infinityChildren!=null)foreach(var c in infinityChildren)c.SetActive(on);
            if(on)InfinityInputs();else UpdateLabTopology();
            if(labScroll)labScroll.verticalNormalizedPosition=1;
            RefreshLab();
        }
        private GameObject[] LabChildren(int from){var result=new List<GameObject>();for(int i=from;i<labStack.childCount;i++)result.Add(labStack.GetChild(i).gameObject);return result.ToArray();}
        private void BuildInfinityLab(){
            var title=LabLabel(labStack,"INFINITY // RESEARCH LAB",20,Cyan,32);title.fontStyle=FontStyles.Bold;
            LabLabel(labStack,"Analytical models / Isolated DC and transients. Not live measurements.",12,Muted,34);
            foreach(var group in new[]{new[]{"rc","rcdecay","rl","rldecay"},new[]{"diode","led","bjt","network"}}){var row=Row(labStack,44);foreach(string kind in group){string k=kind;string name=k=="rcdecay"?"RC decay":k=="rldecay"?"RL decay":k=="network"?"Network":k.ToUpperInvariant();infinityKinds.Add(k,ButtonFor(row,name,()=>{infinityKind=k;InfinityDefaults();InfinityInputs();RefreshInfinity();}));}}
            for(int i=0;i<5;i++){var row=Row(labStack,42);infinityRows[i]=row;var label=LabLabel(row,"",13,Muted,38);label.GetComponent<LayoutElement>().preferredWidth=122;infinityLabels[i]=label;var field=MakeInput(row);field.GetComponent<LayoutElement>().flexibleWidth=1;field.characterLimit=24;field.SetTextWithoutNotify("0");field.onValueChanged.AddListener(_=>RefreshInfinity());infinityFields[i]=field;}
            infinityNetRow=Row(labStack,76);var net=MakeInput(infinityNetRow);net.GetComponent<LayoutElement>().flexibleWidth=1;net.characterLimit=500;net.lineType=TMP_InputField.LineType.MultiLineNewline;net.SetTextWithoutNotify("1,2,330 2,0,470");((TMP_Text)net.placeholder).text="A,B,ohm per branch";net.onValueChanged.AddListener(_=>RefreshInfinity());infinityNet=net;
            infinityStatus=LabLabel(labStack,"",12,Amber,38);
            var action=Row(labStack,46);infinitySolve=ButtonFor(action,"Solve / record",()=>InfinitySubmit(InfinityDraft()));infinityResearch=ButtonFor(action,"Auto research",()=>InfinitySubmit("infinity research"));
            infinityReadout=LabLabel(labStack,"",15,Ink,68);
            infinityCommitted=LabLabel(labStack,"",12,Cyan,46);
            var metric=Row(labStack,44);foreach(string m in new[]{"V","I","P"}){string key=m;infinityMetrics.Add(key,ButtonFor(metric,key=="V"?"Voltage":key=="I"?"Current":"Power",()=>{infinityMetric=key;infinityStamp="";RefreshInfinity();}));}
            infinityCaption=LabLabel(labStack,"",12,Cyan,54);
            var plot=Rect(labStack,"INFINITY analytical plot");var size=plot.gameObject.AddComponent<LayoutElement>();size.minHeight=150;size.preferredHeight=200;plot.gameObject.AddComponent<CanvasRenderer>();infinityPlot=plot.gameObject.AddComponent<SparkGenesisPlot>();infinityPlot.raycastTarget=false;
            infinityDetail=LabLabel(labStack,"",13,Muted,245);
            var storage=Row(labStack,46);infinitySave=ButtonFor(storage,"Save last",()=>InfinitySubmit("infinity save"));infinityLibrary=ButtonFor(storage,"Library",()=>InfinitySubmit("infinity library"));infinityClear=ButtonFor(storage,"Clear saved",()=>InfinitySubmit("infinity clear"));
            var load=Row(labStack,42);infinitySlot=MakeInput(load);infinitySlot.characterLimit=1;infinitySlot.contentType=TMP_InputField.ContentType.IntegerNumber;infinitySlot.SetTextWithoutNotify("1");infinitySlot.GetComponent<LayoutElement>().flexibleWidth=1;infinityLoad=ButtonFor(load,"Load slot 1–8",()=>{if(int.TryParse(infinitySlot.text,out int n)&&n>=1&&n<=8)InfinitySubmit(n==1?"infinity load":"infinity load "+n);});
            var tools=Row(labStack,44);ButtonFor(tools,"Use last",InfinityUseLast);ButtonFor(tools,"Help",()=>InfinitySubmit("infinity help"));
            LabLabel(labStack,"Library: 8 local models, newest first; no automatic overwrite. Load re-solves the model. Auto research compares three parameter cases and reports them via Spark Live. For freeform: 0=ground, 1=source, 2–7=unknown nodes, max 16 resistors.",12,Muted,95);
            InfinityDefaults();InfinityInputs();
        }
        private void InfinityUseLast(){
            if(!omega)return;var tokens=omega.InfinityLastCommand.Split(' ');if(tokens.Length<3||!infinityKinds.ContainsKey(tokens[1]))return;
            infinityKind=tokens[1];InfinityDefaults();
            if(infinityKind=="network"){infinityFields[0].SetTextWithoutNotify(tokens[2]);infinityNet.SetTextWithoutNotify(string.Join(" ",tokens.Skip(3)));}
            else for(int i=0;i<tokens.Length-2&&i<5;i++)infinityFields[i].SetTextWithoutNotify(tokens[i+2]);
            InfinityInputs();RefreshInfinity();
        }
        private void InfinityDefaults(){
            string[] p=infinityKind.StartsWith("rc")?new[]{"5","1000","100","500"}:infinityKind.StartsWith("rl")?new[]{"5","100","100","5"}:infinityKind=="bjt"?new[]{"5","1000","10000","100","5"}:infinityKind=="network"?new[]{"5"}:new[]{"5","330",infinityKind=="led"?"2":"0.7","1"};
            for(int i=0;i<5;i++)infinityFields[i].SetTextWithoutNotify(i<p.Length?p[i]:"");infinityMetric="V";infinityStamp="";
        }
        private void InfinityInputs(){
            string[] labels=infinityKind.StartsWith("rc")?new[]{"Step / initial V","R (ohm)","C (uF)","Duration (ms)"}:infinityKind.StartsWith("rl")?new[]{"Step / initial V","R (ohm)","L (mH)","Duration (ms)"}:infinityKind=="bjt"?new[]{"Vcc (V)","Rc (ohm)","Rb (ohm)","Beta","Drive (V)"}:infinityKind=="network"?new[]{"Source (V)"}:new[]{"Max source V","R (ohm)","Forward V","Dynamic R (ohm)"};
            for(int i=0;i<5;i++){infinityRows[i].gameObject.SetActive(i<labels.Length);if(i<labels.Length)infinityLabels[i].text=labels[i];}
            infinityNetRow.gameObject.SetActive(infinityKind=="network");if(infinityKind=="network")infinityMetric="V";
            foreach(var pair in infinityKinds)pair.Value.image.color=pair.Key==infinityKind?BlueGlass:Surface;infinityStamp="";
        }
        private string InfinityDraft(){
            int n=infinityKind=="network"?1:infinityKind=="bjt"?5:4;
            var p=infinityFields.Take(n).Select(f=>f.text.Trim()).ToArray();
            if(p.Any(t=>t.Length==0||t.Any(char.IsWhiteSpace)))return "infinity invalid";
            return "infinity "+infinityKind+" "+string.Join(" ",p)+(infinityKind=="network"?" "+string.Join(" ",infinityNet.text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries)):"");
        }
        private void InfinitySubmit(string c){
            if(!omega||workflow.Busy)return;string why=omega.OmegaBlocker(c);if(why.Length>0){infinityStatus.text=why;return;}
            LabSubmit(c);
        }
        private void RefreshInfinity(){
            if(!LabVisible||!infinityTab||!omega||!infinityPlot)return;
            string cmd=InfinityDraft(),locked=omega.GenesisLabLock,last=omega.InfinityLastCommand;
            string key=cmd+"|"+locked+"|"+infinityMetric;
            bool idle=!workflow.Busy;
            infinitySolve.interactable=idle&&omega.OmegaBlocker(cmd).Length==0;
            infinityResearch.interactable=idle&&omega.OmegaBlocker("infinity research").Length==0;
            infinitySave.interactable=idle&&omega.OmegaBlocker("infinity save").Length==0;
            infinityLibrary.interactable=idle&&omega.OmegaBlocker("infinity library").Length==0;
            infinityLoad.interactable=idle&&omega.OmegaBlocker("infinity load").Length==0;
            infinityClear.interactable=idle&&omega.OmegaBlocker("infinity clear").Length==0;
            infinityStatus.text=locked.Length>0?locked:omega.OmegaBlocker(cmd).Length>0?omega.OmegaBlocker(cmd):"READY / Isolated analytical research";
            infinityCommitted.text=last.Length==0?"Last recorded: none":"Last recorded: "+last;
            foreach(var pair in infinityMetrics){pair.Value.interactable=infinityKind!="network"||pair.Key=="V";pair.Value.image.color=pair.Key==infinityMetric?BlueGlass:Surface;}
            if(key==infinityStamp){infinitySolve.interactable&=infinityView!=null;if(infinityView==null)infinityStatus.text=infinityError;return;}infinityStamp=key;
            omega.InfinityPreview(cmd,out infinityView,out infinityError);var v=infinityView;infinitySolve.interactable&=v!=null;
            if(v==null){infinityStatus.text=infinityError;infinityReadout.text=infinityError;infinityCaption.text="No valid graph";infinityDetail.text="";infinityPlot.SetData(null,null,false);return;}
            double[] y=infinityMetric=="V"?v.V:infinityMetric=="I"?v.I:v.P;
            string series=infinityMetric=="V"?v.VoltageLabel:infinityMetric=="I"?v.CurrentLabel:v.PowerLabel;
            infinityPlot.SetData(v.X,y,v.Connect);
            infinityReadout.text="DRAFT / "+v.Summary;
            infinityCaption.text=FormattableString.Invariant($"{v.Axis}: {v.X[0]:G5} to {v.X[v.X.Length-1]:G5}\n{series}: {y.Min():G5} to {y.Max():G5} {infinityMetric.Replace("I","A").Replace("P","W")} | {y.Length} samples");
            infinityDetail.text=v.Detail;
            float height=v.Kind=="network"?Mathf.Max(245,90+24*v.Detail.Split('\n').Length):245;
            var detailSize=infinityDetail.GetComponent<LayoutElement>();detailSize.minHeight=height;detailSize.preferredHeight=height;
        }

        private void BuildGenesisLab(){
            labBrowser=Rect(safe,"GENESIS experimental lab");
            var flex=labBrowser.gameObject.AddComponent<LayoutElement>();flex.flexibleHeight=1;flex.minHeight=30;
            labScroll=labBrowser.gameObject.AddComponent<ScrollRect>();labScroll.horizontal=false;labScroll.scrollSensitivity=35;
            var view=Rect(labBrowser,"Lab viewport");Stretch(view);view.gameObject.AddComponent<RectMask2D>();view.gameObject.AddComponent<Image>().color=new Color(0,0,0,.01f);
            labStack=Rect(view,"Lab content");labStack.anchorMin=new Vector2(0,1);labStack.anchorMax=Vector2.one;labStack.pivot=new Vector2(.5f,1);labStack.anchoredPosition=Vector2.zero;labStack.sizeDelta=Vector2.zero;
            Vertical(labStack,5,3);labStack.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            labScroll.viewport=view;labScroll.content=labStack;
            var switchRow=Row(labStack,46);dcTabButton=ButtonFor(switchRow,"GENESIS / DC",()=>SwitchInfinity(false));infinityTabButton=ButtonFor(switchRow,"INFINITY / Research",()=>SwitchInfinity(true));transTabButton=ButtonFor(switchRow,"TRANS / Engineering",SwitchTrans);
            var architectRow=Row(labStack,46);architectTabButton=ButtonFor(architectRow,"ARCHITECT / Visual circuit",SwitchArchitect);int dcStart=labStack.childCount;
            var title=LabLabel(labStack,"GENESIS // HOLO LAB",20,Cyan,30);title.fontStyle=FontStyles.Bold;
            LabLabel(labStack,"ISOLATED IDEAL DC  /  No live circuit changes",12,Muted,30);
            labLock=LabLabel(labStack,"",12,Amber,30);
            var topology=Row(labStack,44);
            foreach(string k in new[]{"series","parallel","divider","bridge"}){string key=k;labTopologyButtons.Add(key,ButtonFor(topology,char.ToUpperInvariant(key[0])+key.Substring(1),()=>{labKind=key;labSource="DRAFT";UpdateLabTopology();RefreshLab();}));}
            string[] labels={"Source V","R1 (ohm)","R2 (ohm)","R3 (ohm)","R4 (ohm)"};string[] defaults={"5","330","470","330","470"};
            for(int i=0;i<5;i++){
                var row=Row(labStack,40);labParameterRows[i]=row;
                var name=LabLabel(row,labels[i],14,Muted,36);name.gameObject.GetComponent<LayoutElement>().preferredWidth=100;
                var field=MakeInput(row);field.gameObject.GetComponent<LayoutElement>().flexibleWidth=1;field.characterLimit=24;field.contentType=TMP_InputField.ContentType.Standard;
                field.SetTextWithoutNotify(defaults[i]);field.onValueChanged.AddListener(_=>{labSource="DRAFT";RefreshLab();});labFields[i]=field;
            }
            var diagram=Rect(labStack,"Circuit schematic");var diagramSize=diagram.gameObject.AddComponent<LayoutElement>();diagramSize.minHeight=112;diagramSize.preferredHeight=136;
            diagram.gameObject.AddComponent<CanvasRenderer>();labSchematic=diagram.gameObject.AddComponent<SparkGenesisSchematic>();labSchematic.raycastTarget=false;
            LabLabel(labStack,"Schematic: ideal source, resistors and unloaded output nodes. See calculated values below.",11,Muted,32);
            var voltage=Row(labStack,42);
            ButtonFor(voltage,"-0.5 V",()=>LabVoltageStep(-.5));ButtonFor(voltage,"+0.5 V",()=>LabVoltageStep(.5));
            labUseLast=ButtonFor(voltage,"Use last",LabLoadDraft);
            var actions=Row(labStack,46);labSolve=ButtonFor(actions,"Solve / record",()=>LabSubmit(LabCommand()));labPresent=ButtonFor(actions,"3D last",()=>LabSubmit("genesis holo"));
            var automatic=Row(labStack,46);labDemo=ButtonFor(automatic,"Auto demo",()=>LabSubmit("genesis demo"));labMultiverse=ButtonFor(automatic,"3 scenarios",()=>LabSubmit("genesis multiverse"));
            labReadout=LabLabel(labStack,"DRAFT / No calculation",15,Ink,58);labCommitted=LabLabel(labStack,"Last solved model: none",12,Cyan,36);
            var sources=Row(labStack,42);labDraft=ButtonFor(sources,"Draft sweep",()=>{labSource="DRAFT";RefreshLab();});labHistory=ButtonFor(sources,"Native history",()=>{labSource="HISTORY";RefreshLab();});
            var metrics=Row(labStack,42);foreach(string key in new[]{"V","I","P"}){string metric=key;labMetricButtons.Add(key,ButtonFor(metrics,key=="V"?"Voltage":key=="I"?"Current":"Power",()=>{labMetric=metric;RefreshLab();}));}
            labPlotCaption=LabLabel(labStack,"",12,Cyan,42);
            var plot=Rect(labStack,"Scientific plot");var plotSize=plot.gameObject.AddComponent<LayoutElement>();plotSize.minHeight=150;plotSize.preferredHeight=180;plotSize.flexibleHeight=0;
            plot.gameObject.AddComponent<CanvasRenderer>();labPlot=plot.gameObject.AddComponent<SparkGenesisPlot>();labPlot.raycastTarget=false;
            labDetail=LabLabel(labStack,"",13,Muted,164);
            var storage=Row(labStack,44);labSave=ButtonFor(storage,"Save last",()=>LabSubmit("genesis save"));labLoad=ButtonFor(storage,"Load saved",()=>LabSubmit("genesis load"));labForget=ButtonFor(storage,"Forget saved",()=>LabSubmit("genesis forget"));
            LabLabel(labStack,"Save stores one last solved model on this device. Auto demo runs three voltage conditions of the last solved model; it never changes live wiring. Graphs are ideal sweeps or historical native samples, not oscilloscope waveforms.",12,Muted,78);
            dcLabChildren=LabChildren(dcStart);int infStart=labStack.childCount;BuildInfinityLab();infinityChildren=LabChildren(infStart);int transStart=labStack.childCount;BuildTransLab();transChildren=LabChildren(transStart);int archStart=labStack.childCount;BuildArchitectLab();architectChildren=LabChildren(archStart);SwitchInfinity(false);labBrowser.gameObject.SetActive(false);
        }
        private string LabCommand(){
            var tokens=labFields.Take(labKind=="bridge"?5:3).Select(f=>f.text.Trim()).ToArray();
            if(tokens.Any(t=>t.Length==0 || t.Any(char.IsWhiteSpace)))return "genesis "+labKind+" invalid";
            return "genesis "+labKind+" "+string.Join(" ",tokens);
        }
        private void UpdateLabTopology(){
            for(int i=3;i<5;i++)if(labParameterRows[i])labParameterRows[i].gameObject.SetActive(labKind=="bridge");
            foreach(var pair in labTopologyButtons)pair.Value.image.color=pair.Key==labKind?BlueGlass:Surface;
            labPaintStamp="";
        }
        private void LabVoltageStep(double step){
            if(!double.TryParse(labFields[0].text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var v)||double.IsNaN(v)||double.IsInfinity(v))v=0;
            labFields[0].text=Math.Max(-1000,Math.Min(1000,v+step)).ToString("G6",System.Globalization.CultureInfo.InvariantCulture);
        }
        private void LabLoadDraft(){
            if(!omega)return;var parts=omega.GenesisModelCommand.Split(' ');if(parts.Length<5)return;
            labKind=parts[1];for(int i=0;i<parts.Length-2 && i<5;i++)labFields[i].SetTextWithoutNotify(parts[i+2]);labSource="DRAFT";UpdateLabTopology();RefreshLab();
        }
        private void LabSubmit(string command){
            if(!omega || workflow.Busy)return;
            string reason=omega.OmegaBlocker(command);if(reason.Length>0){labLock.text=reason;return;}
            var entry=catalog.Commands.FirstOrDefault(x=>x.Phrase=="spark ability "+command);
            Choose(entry);if(entry==null)input.SetTextWithoutNotify("spark ability "+command);
            UpdatePreview();workflow.Start(entry,entry==null?input.text:"");
        }
        private void RefreshLab(){
            if(!LabVisible || !labBrowser || !omega || labFields[0]==null)return;
            if(architectTab){RefreshArchitect();return;}
            if(transTab){RefreshTrans();return;}
            if(infinityTab){RefreshInfinity();return;}
            string command=LabCommand();string lockReason=omega.GenesisLabLock;
            string draftKey=command+"|"+lockReason;
            if(labDraftStamp!=draftKey){labDraftStamp=draftKey;omega.GenesisPreview(command,out labDraftView,out labDraftError);}
            var draft=labDraftView;string reason=labDraftError;bool valid=draft!=null;
            string presentation=omega.GenesisPresentationLock;bool idle=!workflow.Busy;
            labLock.text=lockReason.Length>0?lockReason:omega.OmegaVisualActive?"ACTIVE / "+omega.TitanStage:presentation.Length>0?"3D: "+presentation:"READY / Read-only experiment";
            labSolve.interactable=idle && valid && omega.OmegaBlocker(command).Length==0;
            labPresent.interactable=labDemo.interactable=labMultiverse.interactable=idle && presentation.Length==0;
            string last=omega.GenesisModelCommand;labUseLast.interactable=last.Length>0;
            labSave.interactable=idle && omega.OmegaBlocker("genesis save").Length==0;
            labLoad.interactable=idle && omega.OmegaBlocker("genesis load").Length==0;
            labForget.interactable=idle && omega.OmegaBlocker("genesis forget").Length==0;
            labDraft.image.color=labSource=="DRAFT"?BlueGlass:Surface;labHistory.image.color=labSource=="HISTORY"?BlueGlass:Surface;
            foreach(var pair in labMetricButtons)pair.Value.image.color=pair.Key==labMetric?BlueGlass:Surface;
            SparkSuperAbilityDirector.GenesisView graph=draft;string graphError=reason;
            if(labSource=="HISTORY")omega.GenesisHistorical(out graph,out graphError);
            var x=graph?.X;var y=graph==null?null:labMetric=="V"?graph.V:labMetric=="I"?graph.I:graph.P;
            string stamp=command+"|"+last+"|"+reason+"|"+labSource+"|"+labMetric+"|"+graphError+"|"+graph?.Summary+"|"+graph?.Detail+"|"+(x==null?"":string.Join(",",x.Select(n=>n.ToString("R",System.Globalization.CultureInfo.InvariantCulture))))+"|"+(y==null?"":string.Join(",",y.Select(n=>n.ToString("R",System.Globalization.CultureInfo.InvariantCulture))));
            if(stamp==labPaintStamp)return;labPaintStamp=stamp;
            labSchematic.SetModel(labKind,valid);
            labReadout.text=valid?"DRAFT / Validated numerical preview\n"+draft.Summary:"DRAFT / "+reason;
            labCommitted.text=last.Length==0?"Last solved model: none":"Last solved: "+last.Substring(8);
            labPlot.SetData(x,y,labSource!="HISTORY");
            string unit=labMetric=="V"?"V":labMetric=="I"?"A":"W";
            string axis=labSource=="HISTORY"?"Session time (s)":"Source voltage (V)";
            string series=labSource=="HISTORY"?"Native "+labMetric:labMetric=="V"?"Output V":labMetric=="I"?"Source I":"Total P";
            labPlotCaption.text=x==null||x.Length==0?graphError:FormattableString.Invariant($"{axis}: {x[0]:G4} to {x[x.Length-1]:G4}\n{series} range: {y.Min():G5} to {y.Max():G5} {unit} | {x.Length} samples");
            labDetail.text=graph==null?"No data available.":graph.Detail;
        }

        private void PaintDomains()
        {
            foreach (var entry in domainButtons)
                foreach (var button in entry.Value)
                    button.image.color = entry.Key == domain ? BlueGlass : Surface;
        }

        public bool Visible => window && window.activeInHierarchy;
        public SparkProExecutive BoundExecutive => executive;
        internal SparkNexusWorkflow Workflow => workflow;

        internal static SparkNexusPanel Create(SparkProExecutive spark, Transform parent)
        {
            var prefab = Resources.Load<SparkNexusPanel>("SparkNexusPanel");
            var panel = prefab ? Instantiate(prefab, parent, false) :
                new GameObject("Spark NEXUS", typeof(RectTransform), typeof(SparkNexusPanel)).GetComponent<SparkNexusPanel>();
            if (panel.transform.parent != parent) panel.transform.SetParent(parent, false);
            panel.Bind(spark);
            return panel;
        }

        private void Bind(SparkProExecutive spark)
        {
            executive = spark;
            hub = executive.GetComponent<SparkEngineeringControlHub>();
            context = new SparkNexusContext(spark);
            workflow = new SparkNexusWorkflow(spark, context);
            if (spark.TryGetComponent<ProjectSpark.FinalCharacter.SparkFinalFace>(out var face))
                face.PlayerWorkflow = this;
            catalog = new SparkNexusCatalog();
            catalog.Register("Spark Live native adapters", SparkNexusCatalog.Native());
            Build();
            window.SetActive(false);
            executive.ConversationChanged += RenderConversation;
            executive.NexusTick += Tick;
            context.Changed += RenderContext;
            catalog.Changed += RefreshRows;
            workflow.Changed += RenderWorkflow;
        }

        private void OnDestroy()
        {
            if (executive)
            {
                executive.ConversationChanged -= RenderConversation;
                executive.NexusTick -= Tick;
            }
            if (context != null) { context.Changed -= RenderContext; context.Dispose(); }
            if (workflow != null) workflow.Changed -= RenderWorkflow;
            if (catalog != null) { catalog.Changed -= RefreshRows; catalog.Unregister("Spark Live native adapters"); }
        }

        public void SetVisible(bool visible)
        {
            if (!window) return;
            window.SetActive(visible);
            if (!Visible) return;
            Resize();
            context.Tick();
            RenderContext();
            RenderConversation();
            RenderWorkflow();
            if (approval.activeSelf) dismiss.Select();
        }

        private void OnEnable()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var __sparkUiOmegaStart = System.Diagnostics.Stopwatch.GetTimestamp();
            UnityEngine.Debug.Log("[SparkUIOmega] BEGIN SparkUIOmega/SparkNexusPanel/OnEnable");
            UnityEngine.Profiling.Profiler.BeginSample("SparkUIOmega/SparkNexusPanel/OnEnable");
            try
            {
#endif

            if (window && window.activeSelf) SetVisible(true);
        
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            }
            finally
            {
                UnityEngine.Profiling.Profiler.EndSample();
                var __sparkUiOmegaMs = (System.Diagnostics.Stopwatch.GetTimestamp() - __sparkUiOmegaStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                UnityEngine.Debug.Log("[SparkUIOmega] END SparkUIOmega/SparkNexusPanel/OnEnable elapsed_ms=" + __sparkUiOmegaMs.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
            }
#endif
}

        private bool workflowRowsDirty;

        private void Tick()
        {
            if (context == null || (!Visible && !workflow.Busy)) return;
            context.Tick();
            workflow.Tick();
            if (!Visible) return;
            if (workflowRowsDirty) { workflowRowsDirty = false; RefreshRows(); }
            Resize();
            TitanLayout(); // Also handles dock/reparent and late viewport layout changes.
            UpdateVoice();
            if (Time.unscaledTime >= nextOmegaSample)
            {
                nextOmegaSample = Time.unscaledTime + .25f;
                RefreshOmega();
                if (domain == "OMEGA" || actionQuery.Length > 0) { RefreshRows(); UpdatePreview(); run.interactable = !workflow.Busy; }
            }
            if (!reducedMotion && dial) dial.Rotate(0f, 0f, Time.unscaledDeltaTime * (omega && omega.OmegaVisualActive ? 24f : 7f));
        }

        private void Resize()
        {
            Vector2 size = ((RectTransform)transform).rect.size;
            if ((displaySize - size).sqrMagnitude < 0.25f || size.x <= 0 || size.y <= 0) return;
            displaySize = size;
            compact = size.x < FullNavigationWidth || size.y < 460f;
            leftTitle.text = domain.ToUpperInvariant();
            radial.gameObject.SetActive(!compact);
            domainGrid.gameObject.SetActive(compact);
            navigationSize.preferredHeight = compact ? 92 : 152;TitanLayout();
        }

        private void UpdateVoice()
        {
            if (Time.unscaledTime < nextVoiceSample) return;
            nextVoiceSample = Time.unscaledTime + 0.1f;
            if(domain=="OMEGA" && omega && omega.OmegaVisualActive){voiceSignal.text=omega.TitanStage+"\n"+Mathf.RoundToInt(omega.SingularityProgress*100)+"%";return;}
            if (!executive.SpeechOutputAvailable) { voiceSignal.text = "Voice offline"; return; }
            if (!executive.PlaybackActive) { voiceSignal.text = "Voice idle"; return; }
            float level = executive.SampleVoice(voiceSamples);
            voiceSignal.text = level > 0.0001f ? $"Voice signal  {level:P0}" : "Speaking";
        }

        private void RenderContext()
        {
            if (!Visible || context.Snapshot == null) return;
            var snapshot = context.Snapshot;
            header.text = $"NEXUS    /    {(snapshot.Level ? $"Level {snapshot.Level.LevelNumber}" : "Workshop")}    ·    {(hub ? hub.Mode.ToString() : "Mode unavailable")}    ·    Evaluator: {snapshot.Objectives}";
            instrument.text = snapshot.Telemetry;
            RefreshOmega();
            fault.gameObject.SetActive(!string.IsNullOrEmpty(snapshot.Fault));
            fault.text = snapshot.Fault;
            UpdatePreview();
            run.interactable = !workflow.Busy;
            if (!ReferenceEquals(displayedTargets, snapshot.Targets))
            {
                displayedTargets = snapshot.Targets;
                RefreshTargets();
            }
            RefreshRows();
        }

        private void RenderConversation()
        {
            if (!Visible || transcript == null) return;
            var log = executive.History;
            StringBuilder text = new();
            for (int i = Math.Max(0, log.Count - 5); i < log.Count; i++)
                text.Append(log[i].Speaker).Append("  /  ").AppendLine(log[i].Text);
            transcript.text = text.Length == 0 ? "Spark Live transcript" : text.ToString();
        }

        private void RenderWorkflow()
        {
            if (!Visible || timeline == null) return;
            string progress = workflow.Stage switch
            {
                NexusStage.AwaitingApproval => "Waiting for confirmation",
                NexusStage.Running => "Spark is working",
                NexusStage.Verifying => "Checking the result",
                NexusStage.Succeeded => "Operation completed",
                NexusStage.Cancelled => "Returning control",
                NexusStage.Failed or NexusStage.TimedOut => "Could not complete the request",
                _ => ""
            };
            timeline.text = string.IsNullOrEmpty(progress) ? workflow.Detail : progress + "\n" + workflow.Detail;
            timeline.color = workflow.Stage switch
            {
                NexusStage.AwaitingApproval => Amber, NexusStage.Succeeded => Green,
                NexusStage.Failed or NexusStage.TimedOut => Red, _ => Muted
            };
            bool awaiting = workflow.Stage == NexusStage.AwaitingApproval;
            if (workflow.Stage is NexusStage.Answered or NexusStage.Succeeded && workflow.LastCommandId?.StartsWith("omega.", StringComparison.Ordinal) == true)
            {
                omegaRecent.Remove(workflow.LastCommandId);
                omegaRecent.Insert(0, workflow.LastCommandId);
                if (omegaRecent.Count > OmegaPageSize) omegaRecent.RemoveAt(OmegaPageSize);
            }
            approval.SetActive(awaiting);
            approvalText.text = workflow.Detail;
            if (awaiting && !lastApprovalVisible) dismiss.Select();
            if (!awaiting && lastApprovalVisible) run.Select();
            lastApprovalVisible = awaiting;
            pause.interactable = hub && hub.IsExecuting;
            stop.interactable = workflow.HasTerminalResult || workflow.Busy || workflow.NativeExtractionActive || (hub && hub.IsExecuting) ||
                (executive.TryGetComponent<SparkEngineeringDeviceOperator>(out var devices) && devices.IsBusy);
            run.interactable = !workflow.Busy;
            workflowRowsDirty = true; // Coalesce rapid workflow stage notifications.
        }

        private void RefreshRows()
        {
            if (!Visible || content == null || LabVisible) return;
            var snapshot = context.Snapshot;
            bool isOmega = domain == "OMEGA";
            bool searching = actionQuery.Length > 0;
            bool paged = isOmega || searching;
            var entries = catalog.PlayerCommands.Where(command => searching
                ? MatchesActionSearch(command)
                : command.Category == domain && (!isOmega || OmegaMatches(command))).ToArray();
            if (paged)
            {
                if (!searching && omegaView == 2) entries = entries.OrderBy(command => omegaRecent.IndexOf(command.Id)).ToArray();
                int pages = Mathf.Max(1, (entries.Length + OmegaPageSize - 1) / OmegaPageSize);
                omegaPage = Mathf.Clamp(omegaPage, 0, pages - 1);
                omegaPageLabel.text = entries.Length == 0 ? "No matching actions" : $"Page {omegaPage + 1}/{pages} · {entries.Length} actions";
                omegaPrevious.interactable = omegaPage > 0;
                omegaNext.interactable = omegaPage + 1 < pages;
                entries = entries.Skip(omegaPage * OmegaPageSize).Take(OmegaPageSize).ToArray();
            }
            var blockers = entries.Select(command => workflow.Blocker(command, snapshot)).ToArray();
            string current = domain + (omega ? omega.TitanActive + omega.OmegaVisualActive : "") + titanFilter + (selected?.Id ?? "") + "|" + string.Join("|", entries.Select(entry => entry.Id)) + "|" + string.Join("|", blockers);
            if (rowStamp != current)
            {
                rowStamp = current;
                FillRows(rows, content, entries.Select((command, index) =>
                    (command.Title + (domain=="OMEGA"?(omega && omega.OmegaVisualActive && command.Phrase=="spark ability "+omega.TitanActive?"\nACTIVE":blockers[index].Length==0?"\nREADY":"\nBLOCKED: "+blockers[index]):(blockers[index].Length == 0 ? "" : "  ·  " + blockers[index])),
                    blockers[index].Length == 0 ? Ink : Muted, (Action)(() => Choose(command)))));
                for(int i=0;i<entries.Length;i++){
                    rows[i].name = entries[i].Id;
                    StyleTitanCard(rows[i], entries[i], blockers[i]);
                }
            }
            var suggestions = catalog.PlayerCommands
                .Select(command => (command, score: Score(command, snapshot)))
                .Where(entry => entry.score > 0 && string.IsNullOrEmpty(workflow.Blocker(entry.command, snapshot)))
                .OrderByDescending(entry => entry.score)
                .ThenBy(entry => entry.command.Id, StringComparer.Ordinal)
                .Take(3).Select(entry => entry.command).ToArray();
            string stamp = string.Join("|", suggestions.Select(entry => entry.Id));
            if (stamp != relatedStamp)
            {
                relatedStamp = stamp;
                FillRows(relatedRows, related, suggestions.Select(command =>
                    (command.Title, Cyan, (Action)(() => Choose(command)))));
            }
        }

        private bool OmegaMatches(NexusCommand command)
        {
            if (titanFilter != "ALL" && TitanGroup(command.Id) != titanFilter && command.Id != "omega.cancel") return false;
            if (omegaView == 1 && !omegaFavorites.Contains(command.Id) || omegaView == 2 && !omegaRecent.Contains(command.Id)) return false;
            string release = command.Id switch
            {
                var id when id.StartsWith("omega.motion_", StringComparison.Ordinal) => "V14",
                var id when id.StartsWith("omega.overlord_", StringComparison.Ordinal) => "V15",
                var id when id.StartsWith("omega.phoenix_", StringComparison.Ordinal) => "V16",
                var id when id.StartsWith("omega.creator_", StringComparison.Ordinal) => "V17",
                var id when id.StartsWith("omega.fusion_", StringComparison.Ordinal) => "V18",
                _ => "V2–V12"
            };
            if (omegaRelease != 0 && release != OmegaReleases[omegaRelease]) return false;
            return true;
        }

        private bool MatchesActionSearch(NexusCommand command) =>
            command.Title.Contains(actionQuery, StringComparison.OrdinalIgnoreCase) ||
            command.Phrase.Contains(actionQuery, StringComparison.OrdinalIgnoreCase) ||
            command.Aliases.Any(alias => alias.Contains(actionQuery, StringComparison.OrdinalIgnoreCase));

        private void ChangeActionSearch(string query)
        {
            actionQuery = query.Trim();
            UpdateBrowserVisibility();
            LabVisibility();
            ChangeOmegaPage(0);
        }

        private void UpdateBrowserVisibility()
        {
            bool searching = actionQuery.Length > 0;
            workbenchActions.SetActive(domain == "Workbench" && !searching);
            omegaBrowserControls.gameObject.SetActive(domain == "OMEGA" || searching);
            omegaFilters.gameObject.SetActive(domain == "OMEGA" && !searching);
        }

        private void ChangeOmegaPage(int page)
        {
            omegaPage = page;
            RefreshRows();
            scroll.verticalNormalizedPosition = 1;
        }

        private int Score(NexusCommand command, NexusSnapshot snapshot)
        {
            if (command == selected) return 0;
            if (domain == "OMEGA" && command.Id.StartsWith("omega.", StringComparison.Ordinal))
            {
                if (command.Id == "omega.report") return 34;
                if (command.Id == "omega.cancel" && omega && omega.OmegaVisualActive) return 40;
                if (snapshot?.Selected && command.Id is "omega.scan" or "omega.blueprint") return 32;
                if (command.Id == "omega.status") return 28;
            }
            if (selected != null && selected.Related.Contains(command.Id)) return 30;
            if (hub && hub.IsExecuting && command.Id is "wire.status" or "wire.pause" or "wire.cancel") return 26;
            if (hub && hub.PendingStep != "None" && command.Id is "wire.source" or "wire.approve") return 24;
            if (!string.IsNullOrEmpty(snapshot?.Fault) && command.Id is "work.diagnose" or "work.evidence") return 22;
            var target = snapshot?.Selected;
            if (target && (target is SparkEngineeringDevicePort || target.GetComponentInParent<SparkEngineeringDevicePort>())
                && command.Id is "device.on" or "device.off" or "device.status") return 20;
            if (target && (target is SparkTerminal || target is SparkElectricalComponent)
                && command.Id is "work.voltage" or "work.current" or "work.connections") return 15;
            if (snapshot?.Level && command.Id is "work.objectives" or "teach.whiteboard" or "wire.preview") return 10;
            return 0;
        }

        private void RefreshTargets()
        {
            if (targets == null) return;
            FillRows(targetRows, targets, displayedTargets.Select(target => (target.Label, Muted, (Action)(() =>
            {
                context.Focus(target.Component);
                if (selected?.Parameter is NexusParameter.Device or NexusParameter.Terminal)
                    input.SetTextWithoutNotify(target.NativeId ?? "");
                UpdatePreview();
            }))));
        }

        private void Choose(NexusCommand command)
        {
            if (workflow.Busy) return;
            selected = command;
            workflow.ClearTerminalResult();
            if (omegaFavorite)
            {
                omegaFavorite.interactable = command?.Category == "OMEGA";
                omegaFavorite.GetComponentInChildren<TMP_Text>().text = command != null && omegaFavorites.Contains(command.Id) ? "Unfavorite" : "Favorite";
            }
            input.SetTextWithoutNotify("");
            var snapshot = context.Snapshot;
            if (command?.Parameter == NexusParameter.Level && snapshot?.Level)
                input.SetTextWithoutNotify(snapshot.Level.LevelNumber.ToString());
            else if (command?.Parameter is NexusParameter.Terminal or NexusParameter.Device && snapshot?.Selected)
            {
                var target = snapshot.Targets.FirstOrDefault(item => item.Component == snapshot.Selected);
                if (target != null) input.SetTextWithoutNotify(target.NativeId ?? "");
            }
            input.contentType = command?.Parameter == NexusParameter.Level
                ? TMP_InputField.ContentType.IntegerNumber : TMP_InputField.ContentType.Standard;
            input.gameObject.SetActive(command == null || command.Parameter != NexusParameter.None);
            ((TMP_Text)input.placeholder).text = command?.Parameter switch
            {
                NexusParameter.Level => "Level number", NexusParameter.Metres => "Reach in metres",
                NexusParameter.Terminal => "Choose an authored terminal or enter its ID",
                NexusParameter.Device => "Choose a device or enter its exact ID",
                _ => command == null ? "Ask Spark…" : "Enter a topic or answer"
            };
            UpdatePreview();
            RenderWorkflow();
        }

        private void UpdatePreview()
        {
            var blocker = selected == null ? "" : workflow.Blocker(selected, context.Snapshot);
            preview.text = (selected?.Title ?? "Ask Spark") +
                (string.IsNullOrEmpty(blocker) ? "" : "\n" + blocker);
        }

        private void Execute()
        {
            if (workflow.Busy) return;
            if (selected == null)
            {
                string question = input.text.Trim();
                if (string.IsNullOrWhiteSpace(question)) return;
                workflow.ClearTerminalResult();
                try
                {
                    // Keep the normal player review router, including confirmation gates.
                    input.SetTextWithoutNotify("");
                    if(!executive.TryAskPlayer(question))
                    {
                        input.SetTextWithoutNotify(question);
                        timeline.text="Spark Live is not ready to accept text. Retry or cancel the active request.";
                    }
                }
                catch (Exception ex)
                {
                    input.SetTextWithoutNotify(question);
                    workflow.DispatchException(ex);
                }
                return;
            }
            workflow.Start(selected, input.text);
        }

        private void RunWorkbenchAction(string id)
        {
            var command = catalog.PlayerCommands.FirstOrDefault(entry => entry.Id == id);
            if (command == null) return;
            SubmitPlayerRequest(command, "");
        }

        internal void SubmitPlayerRequest(NexusCommand command, string parameter)
        {
            if (command.Id == "mode.manual" && workflow.Busy)
            {
                workflow.Cancel();
                executive.TrySubmitNexus(command.Phrase);
                return;
            }
            if (workflow.Busy)
            {
                timeline.text = "Spark is working. Wait for it to finish or choose Cancel.";
                return;
            }
            Choose(command);
            if (!string.IsNullOrWhiteSpace(parameter)) input.SetTextWithoutNotify(parameter);
            Execute();
        }

        private void Build()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var __sparkUiOmegaStart = System.Diagnostics.Stopwatch.GetTimestamp();
            UnityEngine.Debug.Log("[SparkUIOmega] BEGIN SparkUIOmega/SparkNexusPanel/Build");
            UnityEngine.Profiling.Profiler.BeginSample("SparkUIOmega/SparkNexusPanel/Build");
            try
            {
#endif

            var root = (RectTransform)transform;
            Stretch(root);
            window = Rect(root, "Nexus console").gameObject;
            Stretch((RectTransform)window.transform);
            window.AddComponent<RectMask2D>();
            safe = Rect(window.transform, "Safe area");
            Stretch(safe);
            var frame = safe.gameObject.AddComponent<Image>();
            frame.color = Deep;
            frame.material = glass ? glass : Resources.Load<Material>("SparkNexusGlass");
            Vertical(safe, 5f, 7);

            var title = Row(safe, 30);
            header = Label(title, "NEXUS", 15, Cyan, true);
            header.alignment = TextAlignmentOptions.MidlineLeft;
            header.overflowMode = TextOverflowModes.Ellipsis;
            var motionButton = ButtonFor(title, "Motion", () => reducedMotion = !reducedMotion, 62);
            motionButton.GetComponent<LayoutElement>().minHeight = 30;
            var navigation = Row(safe, 152);
            navigationSize = navigation.GetComponent<LayoutElement>();
            var navigationControls = Rect(navigation, "Domain controls");
            navigationControls.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            radial = Rect(navigationControls, "Radial navigation");
            Stretch(radial);
            dial = Rect(radial, "Holographic dial");
            dial.sizeDelta = new Vector2(150, 150);
            var segments = dial.gameObject.AddComponent<SparkNexusDial>();
            segments.color = Cyan;
            segments.raycastTarget = false;
            domainGrid = Rect(navigationControls, "Compact navigation");
            Stretch(domainGrid);
            Vertical(domainGrid, 5, 0);
            var compactRow = Row(domainGrid, 42);
            var compactRow2 = Row(domainGrid, 42);
            for (int i = 0; i < Domains.Length; i++)
            {
                string item = Domains[i];
                void Browse()
                {
                    domain = item;
                    actionSearch.SetTextWithoutNotify("");
                    actionQuery = "";
                    UpdateBrowserVisibility();
                    omegaPage = 0;
                    if (!workflow.Busy) Choose(null);
                    PaintDomains();
                    RefreshOmega();
                    leftTitle.text = domain.ToUpperInvariant();
                    RefreshRows();
                    scroll.verticalNormalizedPosition = 1;
                }
                string caption = item == "OMEGA" ? "Abilities" : item;
                var compactButton = ButtonFor(i < 3 ? compactRow : compactRow2, caption, Browse);
                var radialButton = ButtonFor(radial, caption, Browse);
                domainButtons[item] = new List<Button> { compactButton, radialButton };
                var card = (RectTransform)radialButton.transform;
                float angle = (90f - i * (360f / Domains.Length)) * Mathf.Deg2Rad;
                card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
                card.anchoredPosition = new Vector2(192f * Mathf.Cos(angle), 54f * Mathf.Sin(angle));
                card.sizeDelta = new Vector2(112, 42);
            }
            PaintDomains();
            voiceSignal = Label(radial, "Voice idle", 13, Muted);
            voiceSignal.alignment = TextAlignmentOptions.Midline;
            voiceSignal.rectTransform.anchorMin = voiceSignal.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            voiceSignal.rectTransform.sizeDelta = new Vector2(122, 32);

            // One scroll surface keeps the command and component cards reachable on narrow touch screens.
            titanFilters=Row(safe,36);
            foreach(string filter in new[]{"ALL","CORE","SCIENCE","MOTION","HOLO","LAB"})
            {
                string f=filter;
                var button=ButtonFor(titanFilters,f,()=>{titanFilter=f;rowStamp=null;PaintTitanTabs();LabVisibility();ChangeOmegaPage(0);});
                button.GetComponentInChildren<TMP_Text>().fontSize=11;
                button.GetComponent<LayoutElement>().minHeight=36;
                titanTabs.Add(f,button);
            }
            titanFilters.gameObject.SetActive(false);
            omniRibbon=Label(safe,"GENESIS / STANDBY",12,Cyan);omniRibbon.enableWordWrapping=false;omniRibbon.overflowMode=TextOverflowModes.Ellipsis;
            var ribbonSize=omniRibbon.gameObject.AddComponent<LayoutElement>();ribbonSize.minHeight=54;ribbonSize.preferredHeight=54;ribbonSize.flexibleHeight=0;omniRibbon.gameObject.SetActive(false);
            actionSearch = MakeInput(safe);
            actionSearch.name = "Search Spark actions";
            actionSearch.GetComponent<LayoutElement>().preferredHeight = 44;
            if (actionSearch.placeholder is TMP_Text searchHint) searchHint.text = "Find an action or ability";
            actionSearch.onValueChanged.AddListener(ChangeActionSearch);
            var scrollRoot = Rect(safe, "Command browser");commandBrowser=scrollRoot;
            var flex = scrollRoot.gameObject.AddComponent<LayoutElement>();
            flex.flexibleHeight = 1f; flex.minHeight = 30;
            scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.scrollSensitivity = 34;
            var view = Rect(scrollRoot, "Viewport");
            Stretch(view); view.gameObject.AddComponent<RectMask2D>();
            var hit = view.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0.01f);
            var stack = Rect(view, "Content");
            stack.anchorMin = new Vector2(0, 1); stack.anchorMax = Vector2.one; stack.pivot = new Vector2(0.5f, 1);
            stack.anchoredPosition = Vector2.zero; stack.sizeDelta = Vector2.zero;
            Vertical(stack, 5, 0);
            stack.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = view; scroll.content = stack;
            var quick = Rect(stack, "Workbench quick actions");
            workbenchActions = quick.gameObject;
            Vertical(quick, 4, 0);
            Label(quick, "Choose how Spark helps", 16, Ink, true);
            var modes = Row(quick, 46);
            ButtonFor(modes, "Manual", () => RunWorkbenchAction("mode.manual"));
            ButtonFor(modes, "Assisted", () => RunWorkbenchAction("mode.assisted"));
            ButtonFor(modes, "Automatic", () => RunWorkbenchAction("mode.auto"));
            var help = Label(quick, "Manual: you build. Assisted: Spark guides you or performs a step you confirm. Automatic: Spark runs supported, reviewed plans.", 14, Muted);
            help.enableWordWrapping = true;
            var startingActions = Row(quick, 46);
            ButtonFor(startingActions, "Get a hint", () => RunWorkbenchAction("work.hint"));
            ButtonFor(startingActions, "Objectives", () => RunWorkbenchAction("work.objectives"));
            ButtonFor(startingActions, "Diagnose level", () => RunWorkbenchAction("work.diagnose"));
            var buildActions = Row(quick, 46);
            ButtonFor(buildActions, "Suggest a wire", () => RunWorkbenchAction("wire.suggest"));
            ButtonFor(buildActions, "Build level", () => RunWorkbenchAction("wire.draw"));
            var wireActions = Row(quick, 46);
            ButtonFor(wireActions, "Connect one proposed wire", () => RunWorkbenchAction("wire.approve"));
            ButtonFor(wireActions, "Undo last AI wire", () => RunWorkbenchAction("wire.undo"));
            leftTitle = Label(stack, "COMMANDS", 12, Muted);
            omegaBrowserControls = Rect(stack, "OMEGA ability browser controls");
            Vertical(omegaBrowserControls, 4, 0);
            omegaFilters = Row(omegaBrowserControls, 44);
            omegaReleaseLabel = ButtonFor(omegaFilters, "Release: All", () =>
            {
                omegaRelease = (omegaRelease + 1) % OmegaReleases.Length;
                omegaReleaseLabel.text = "Release: " + OmegaReleases[omegaRelease];
                ChangeOmegaPage(0);
            }).GetComponentInChildren<TMP_Text>();
            omegaViewLabel = ButtonFor(omegaFilters, "All abilities", () =>
            {
                omegaView = (omegaView + 1) % 3;
                omegaViewLabel.text = omegaView == 1 ? "Favorites" : omegaView == 2 ? "Recent" : "All abilities";
                ChangeOmegaPage(0);
            }).GetComponentInChildren<TMP_Text>();
            omegaFavorite = ButtonFor(omegaFilters, "Favorite", () =>
            {
                if (selected?.Category != "OMEGA") return;
                if (!omegaFavorites.Remove(selected.Id)) omegaFavorites.Add(selected.Id);
                omegaFavorite.GetComponentInChildren<TMP_Text>().text = omegaFavorites.Contains(selected.Id) ? "Unfavorite" : "Favorite";
                RefreshRows();
            });
            omegaFavorite.interactable = false;
            var pages = Row(omegaBrowserControls, 44);
            omegaPrevious = ButtonFor(pages, "Previous", () => ChangeOmegaPage(omegaPage - 1));
            omegaPageLabel = Label(pages, "", 12, Cyan, true);
            omegaPageLabel.alignment = TextAlignmentOptions.Midline;
            omegaNext = ButtonFor(pages, "Next", () => ChangeOmegaPage(omegaPage + 1));
            omegaBrowserControls.gameObject.SetActive(false);
            instrument = Label(stack, "", 14, Cyan);
            omegaStatus = Label(stack, "OMEGA", 14, Cyan);
            omegaStatus.gameObject.SetActive(false);
            omegaNote = Label(stack, "OMEGA actions use Spark Live. Native requests are not contact verification; visual effects are not electrical evidence.", 12, Muted);
            omegaNote.gameObject.SetActive(false);
            fault = Label(stack, "", 14, Red);
            titanDetail=Label(stack,"TITAN",14,Cyan);titanDetail.enableWordWrapping=true;titanDetail.gameObject.SetActive(false);
            var bar=Row(stack,8);titanBar=bar.gameObject;bar.gameObject.AddComponent<Image>().color=Surface;
            var barFill=Rect(bar,"Execution progress");barFill.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;Stretch(barFill);titanFill=barFill.gameObject.AddComponent<Image>();titanFill.color=Cyan;titanFill.rectTransform.anchorMax=new Vector2(0,1);titanBar.SetActive(false);

            content = Rect(stack, "Command cards"); titanGrid=content.gameObject.AddComponent<GridLayoutGroup>();titanGrid.spacing=new Vector2(5,5);titanGrid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;titanGrid.constraintCount=1;
            titanGrid.childAlignment = TextAnchor.UpperLeft;
            titanGrid.cellSize = new Vector2(1f, 76f);
            // Override only width contributions; GridLayoutGroup still supplies height.
            var cardWidthPolicy = content.gameObject.AddComponent<LayoutElement>();
            cardWidthPolicy.layoutPriority = 2;
            cardWidthPolicy.minWidth = 0f;
            cardWidthPolicy.preferredWidth = 0f;
            cardWidthPolicy.flexibleWidth = 1f;
            omegaStatus.enableWordWrapping=true;omegaNote.enableWordWrapping=true;
            Label(stack, "RELATED COMMANDS", 12, Violet);
            related = Rect(stack, "Related commands"); Vertical(related, 3, 0);
            Label(stack, "LIVE COMPONENTS AND TERMINALS", 12, Cyan);
            targets = Rect(stack, "Component cards"); Vertical(targets, 3, 0);
            transcript = Label(stack, "", 15, Muted);

            BuildGenesisLab();
            preview = Label(safe, "Ask Spark", 15, Ink);
            preview.maxVisibleLines = 2;
            preview.overflowMode = TextOverflowModes.Ellipsis;
            preview.enableWordWrapping=true;preview.gameObject.AddComponent<LayoutElement>().preferredHeight = 42;
            input = MakeInput(safe);
            input.onValueChanged.AddListener(_ => UpdatePreview());
            input.onSubmit.AddListener(_ => Execute());
            var actions = Row(safe, 44);
            ButtonFor(actions, "Ask", () =>
            {
                if (workflow.Busy) { timeline.text = "Current request is active. Finish or cancel it first."; return; }
                Choose(null);
                input.Select();
                input.ActivateInputField();
            });
            run = ButtonFor(actions, "Send", Execute);
            pause = ButtonFor(actions, "Pause / Resume", () => workflow.TogglePause());
            stop = ButtonFor(actions, "Cancel", () =>
            {
                if(domain=="OMEGA" && !workflow.Busy && omega && omega.TitanCanCancel) omega.CancelOwned();
                else workflow.Cancel();
                if (!workflow.Busy && workflow.Stage == NexusStage.Idle) Choose(null);
            });
            timeline = Label(safe, "", 13, Muted);
            timeline.maxVisibleLines = 3;
            timeline.overflowMode = TextOverflowModes.Ellipsis;
            var timelineSize = timeline.gameObject.AddComponent<LayoutElement>();
            timeline.enableWordWrapping=true;timelineSize.preferredHeight = 56;
            timelineSize.flexibleHeight = 0;

            approval = Rect(window.transform, "Confirm native action").gameObject;
            var approvalRoot = (RectTransform)approval.transform;
            Stretch(approvalRoot);
            var overlay = approval.AddComponent<Image>(); overlay.color = new Color(0, 0, 0, 0.78f);
            var dialog = Rect(approvalRoot, "Approval dialog");
            dialog.anchorMin = new Vector2(0.08f, 0.28f);
            dialog.anchorMax = new Vector2(0.92f, 0.72f);
            dialog.offsetMin = dialog.offsetMax = Vector2.zero;
            dialog.gameObject.AddComponent<Image>().color = Surface;
            Vertical(dialog, 10, 20);
            Label(dialog, "CONFIRM NATIVE ACTION", 19, Amber);
            approvalText = Label(dialog, "", 16, Ink, true);
            var confirmRow = Row(dialog, 46);
            dismiss = ButtonFor(confirmRow, "Back", () => workflow.Cancel());
            approve = ButtonFor(confirmRow, "Confirm", () => workflow.Confirm());
            var backNav = dismiss.navigation; backNav.mode = Navigation.Mode.Explicit; backNav.selectOnRight = approve;
            dismiss.navigation = backNav;
            var confirmNav = approve.navigation; confirmNav.mode = Navigation.Mode.Explicit; confirmNav.selectOnLeft = dismiss;
            approve.navigation = confirmNav;
            approval.SetActive(false);
        
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            }
            finally
            {
                UnityEngine.Profiling.Profiler.EndSample();
                var __sparkUiOmegaMs = (System.Diagnostics.Stopwatch.GetTimestamp() - __sparkUiOmegaStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                UnityEngine.Debug.Log("[SparkUIOmega] END SparkUIOmega/SparkNexusPanel/Build elapsed_ms=" + __sparkUiOmegaMs.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
            }
#endif
}

        private static RectTransform Rect(Transform parent, string name)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(parent, false);
            return (RectTransform)child.transform;
        }

        private static void Stretch(RectTransform item)
        {
            item.anchorMin = Vector2.zero; item.anchorMax = Vector2.one;
            item.offsetMin = item.offsetMax = Vector2.zero;
        }

        private static void Vertical(RectTransform parent, float spacing, int padding)
        {
            var group = parent.gameObject.AddComponent<VerticalLayoutGroup>();
            group.spacing = spacing; group.padding = new RectOffset(padding, padding, padding, padding);
            group.childControlWidth = true; group.childControlHeight = true;
            group.childForceExpandWidth = true; group.childForceExpandHeight = false;
        }

        private static RectTransform Row(Transform parent, float height)
        {
            var item = Rect(parent, "Controls");
            var group = item.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.spacing = 5; group.childControlWidth = group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = true;
            var size = item.gameObject.AddComponent<LayoutElement>();
            size.preferredHeight = height;
            size.flexibleHeight = 0;
            return item;
        }

        private static TMP_Text Label(Transform parent, string text, float size, Color color, bool flex = false)
        {
            var label = Rect(parent, "Label").gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text; label.fontSize = size; label.color = color;
            label.richText = false; label.raycastTarget = false;
            if (flex) label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            return label;
        }

        private static Button ButtonFor(Transform parent, string caption, Action pressed, float width = 0)
        {
            var item = Rect(parent, caption);
            var image = item.gameObject.AddComponent<Image>(); image.color = Surface;
            var button = item.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            var colors = button.colors; colors.highlightedColor = new Color(1.2f, 1.45f, 1.55f);
            colors.selectedColor = new Color(1.2f, 1.45f, 1.55f); button.colors = colors;
            var dimensions = item.gameObject.AddComponent<LayoutElement>();
            dimensions.minHeight = 42;
            dimensions.flexibleWidth = width > 0 ? 0 : 1;
            if (width > 0) { dimensions.preferredWidth = width; dimensions.flexibleWidth = 0; }
            var text = Label(item, caption, 14, Ink);
            text.alignment = TextAlignmentOptions.Midline;
            text.overflowMode = TextOverflowModes.Ellipsis;
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(5, 1); text.rectTransform.offsetMax = new Vector2(-5, -1);
            if (pressed != null) button.onClick.AddListener(() => pressed());
            return button;
        }

        private static TMP_InputField MakeInput(RectTransform parent)
        {
            var item = Rect(parent, "Command parameter");
            item.gameObject.AddComponent<Image>().color = BlueGlass;
            item.gameObject.AddComponent<LayoutElement>().preferredHeight = 36;
            var field = item.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic = item.GetComponent<Image>();
            field.characterLimit = 900;
            var viewport = Rect(item, "Text viewport");
            Stretch(viewport);
            viewport.offsetMin = new Vector2(10, 3); viewport.offsetMax = new Vector2(-10, -3);
            viewport.gameObject.AddComponent<RectMask2D>();
            field.textViewport = viewport;
            var text = Label(viewport, "", 16, Ink);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            var hint = Label(viewport, "Ask Spark…", 16, Muted);
            hint.alignment = TextAlignmentOptions.MidlineLeft;
            Stretch(text.rectTransform); Stretch(hint.rectTransform);
            field.textComponent = text; field.placeholder = hint;
            return field;
        }

        private static void FillRows(List<Button> pool, RectTransform parent,
            IEnumerable<(string caption, Color color, Action handler)> values)
        {
            int index = 0;
            foreach (var entry in values)
            {
                if (pool.Count == index) pool.Add(ButtonFor(parent, "", null));
                var button = pool[index++];
                var label = button.GetComponentInChildren<TMP_Text>(true);
                label.text = entry.caption; label.color = entry.color;
                button.onClick.RemoveAllListeners();
                var handler = entry.handler;
                button.onClick.AddListener(() => handler());
                button.gameObject.SetActive(true);
            }
            for (; index < pool.Count; index++) pool[index].gameObject.SetActive(false);
        }
    }
    // Runtime vector artwork. No texture import, font glyph dependency, or per-frame allocation.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class SparkTitanCardArt : MaskableGraphic
    {
        private string iconId;
        private Color accent;
        private bool selected, active;
        public void Configure(string id, Color tint, bool chosen, bool running)
        { iconId=id; accent=tint; selected=chosen; active=running; SetVerticesDirty(); }
        private void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color c)
        {
            Vector2 d=b-a; if(d.sqrMagnitude<0.0001f)return;
            Vector2 n=new Vector2(-d.y,d.x).normalized*width*.5f;
            int i=vh.currentVertCount;
            vh.AddVert(a-n,c,Vector2.zero); vh.AddVert(a+n,c,Vector2.zero);
            vh.AddVert(b+n,c,Vector2.zero); vh.AddVert(b-n,c,Vector2.zero);
            vh.AddTriangle(i,i+1,i+2); vh.AddTriangle(i,i+2,i+3);
        }
        private Vector2 origin;
        private void P(VertexHelper v,float ax,float ay,float bx,float by)
        { Line(v,origin+new Vector2(ax,ay),origin+new Vector2(bx,by),1.65f,accent); }
        private void Ring(VertexHelper v,float x,float y,float r,int segments=24)
        { for(int i=0;i<segments;i++){float a=i*Mathf.PI*2/segments,b=(i+1)*Mathf.PI*2/segments;P(v,x+r*Mathf.Cos(a),y+r*Mathf.Sin(a),x+r*Mathf.Cos(b),y+r*Mathf.Sin(b));} }
        private void Box(VertexHelper v,float x,float y,float w,float h)
        { P(v,x,y,x+w,y);P(v,x+w,y,x+w,y+h);P(v,x+w,y+h,x,y+h);P(v,x,y+h,x,y); }
        private void Arrow(VertexHelper v,float x,float y,float dx,float dy)
        { P(v,x-dx,y-dy,x+dx,y+dy);P(v,x+dx,y+dy,x+dx*.2f-dy*.6f,y+dy*.2f+dx*.6f);P(v,x+dx,y+dy,x+dx*.2f+dy*.6f,y+dy*.2f-dx*.6f); }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); Rect r=rectTransform.rect;
            if(r.width<20 || r.height<20)return;
            Color edge=accent;edge.a=(selected || active) ? .95f : .30f;
            float l=r.xMin+2, t=r.yMax-2, b=r.yMin+2, q=r.xMax-2;
            Line(vh,new Vector2(l,b),new Vector2(l,t),2,edge);
            Line(vh,new Vector2(l,t),new Vector2(q-9,t),1,edge);
            Line(vh,new Vector2(q-9,t),new Vector2(q,t-9),1,edge);
            Line(vh,new Vector2(q,t-9),new Vector2(q,b),1,edge);
            Line(vh,new Vector2(q,b),new Vector2(l,b),1,edge);
            origin=new Vector2(r.xMin+26,r.center.y);
            switch(iconId)
            {
                case "omega.trans_ac": case "omega.trans_step": case "omega.trans_research": P(vh,-14,-10,14,-10);P(vh,-14,-10,-14,13);P(vh,-12,0,-6,9);P(vh,-6,9,2,-8);P(vh,2,-8,8,9);P(vh,8,9,14,0);break;
                case "omega.trans_dc": case "omega.trans_design": Box(vh,-12,-10,24,20);P(vh,-8,0,8,0);P(vh,0,-7,0,7);break;
                case "omega.trans_fault_open": case "omega.trans_fault_short": P(vh,-14,0,-4,0);P(vh,4,0,14,0);P(vh,-4,0,6,8);break;
                case "omega.trans_save": case "omega.trans_load": case "omega.trans_forget": Box(vh,-11,-12,22,24);Box(vh,-6,3,12,7);break;
                case "omega.trans_report": case "omega.trans_mission": case "omega.trans_self_test": Ring(vh,0,0,14);P(vh,-7,0,-2,-5);P(vh,-2,-5,8,7);break;
                case "omega.infinity_rc": case "omega.infinity_rcdecay": P(vh,-14,0,-4,0);P(vh,-4,-11,-4,11);P(vh,4,-11,4,11);P(vh,4,0,14,0);break;
                case "omega.infinity_rl": case "omega.infinity_rldecay": P(vh,-14,0,-10,0);Ring(vh,-6,0,4);Ring(vh,2,0,4);Ring(vh,10,0,4);break;
                case "omega.infinity_diode": case "omega.infinity_led": P(vh,-14,0,-9,0);P(vh,-9,-9,-9,9);P(vh,-9,9,6,0);P(vh,6,0,-9,-9);P(vh,6,-10,6,10);P(vh,6,0,14,0);break;
                case "omega.infinity_bjt": Ring(vh,0,0,14);P(vh,-5,-8,-5,8);P(vh,-14,0,-5,0);P(vh,-5,4,8,11);P(vh,-5,-4,8,-11);P(vh,8,-11,1,-10);P(vh,8,-11,7,-4);break;
                case "omega.infinity_network": P(vh,-11,-9,0,10);P(vh,0,10,11,-9);P(vh,-11,-9,11,-9);Ring(vh,-11,-9,3);Ring(vh,0,10,3);Ring(vh,11,-9,3);break;
                case "omega.infinity_research": P(vh,-14,-10,14,-10);P(vh,-14,-10,-14,13);P(vh,-12,-8,-3,2);P(vh,-3,2,4,-2);P(vh,4,-2,13,12);break;
                case "omega.infinity_library": case "omega.infinity_save": case "omega.infinity_load": Box(vh,-11,-12,22,24);Box(vh,-6,3,12,7);Box(vh,-6,-8,12,7);break;
                case "omega.infinity_clear": Box(vh,-8,-10,16,18);P(vh,-11,11,11,11);P(vh,-4,7,-4,-7);P(vh,4,7,4,-7);break;
                case "omega.infinity_self_test": Ring(vh,0,0,14);P(vh,-7,0,-2,-5);P(vh,-2,-5,8,7);break;
                case "omega.genesis_holo": case "omega.genesis_multiverse": case "omega.genesis_demo": Box(vh,-13,-10,26,20);P(vh,-9,-6,0,7);P(vh,0,7,9,-6);P(vh,-9,-6,9,-6);break;
                case "omega.genesis_save": case "omega.genesis_load": Box(vh,-11,-12,22,24);Box(vh,-6,3,12,7);Box(vh,-6,-8,12,7);break;
                case "omega.genesis_forget":
                case "omega.genesis_clear": Box(vh,-8,-10,16,18);P(vh,-11,11,11,11);P(vh,-4,7,-4,-7);P(vh,4,7,4,-7);break;
                case "omega.genesis_series": case "omega.genesis_divider": P(vh,-14,0,-8,0);Box(vh,-8,-4,7,8);P(vh,-1,0,1,0);Box(vh,1,-4,7,8);P(vh,8,0,14,0);break;
                case "omega.genesis_parallel": P(vh,-12,-9,-12,9);P(vh,12,-9,12,9);P(vh,-12,-9,12,-9);P(vh,-12,9,12,9);Box(vh,-4,-13,8,8);Box(vh,-4,5,8,8);break;
                case "omega.genesis_bridge": P(vh,0,14,14,0);P(vh,14,0,0,-14);P(vh,0,-14,-14,0);P(vh,-14,0,0,14);P(vh,-14,0,14,0);break;
                case "omega.genesis_design": Box(vh,-12,-12,24,24);P(vh,-8,0,0,8);P(vh,0,8,8,-5);break;
                case "omega.genesis_sweep": case "omega.genesis_graph": P(vh,-14,-10,14,-10);P(vh,-14,-10,-14,13);P(vh,-12,-8,-3,2);P(vh,-3,2,4,-2);P(vh,4,-2,13,12);break;
                case "omega.genesis_audit": case "omega.genesis_self_test": Ring(vh,0,0,14);P(vh,-7,0,-2,-5);P(vh,-2,-5,8,7);break;
                case "omega.genesis_history": Ring(vh,0,0,14);P(vh,0,0,0,9);P(vh,0,0,8,0);break;

                case "omega.observe_capture": Box(vh,-13,-10,26,20);Ring(vh,0,0,6);P(vh,-5,12,5,12);break;
                case "omega.observe_compare": P(vh,-14,-9,-14,12);P(vh,-14,-9,14,-9);P(vh,-9,-4,-2,7);P(vh,-2,7,6,1);P(vh,6,1,13,12);break;
                case "omega.observe_timeline": P(vh,-12,0,12,0);Ring(vh,-10,0,3);Ring(vh,0,0,3);Ring(vh,10,0,3);break;
                case "omega.observe_watch": Ring(vh,0,0,14);P(vh,0,0,0,10);P(vh,0,0,9,0);break;
                case "omega.observe_clear": Ring(vh,0,0,14);P(vh,-7,-7,7,7);P(vh,-7,7,7,-7);break;
                case "omega.mission_audit": Box(vh,-11,-14,22,28);P(vh,-6,1,-1,-5);P(vh,-1,-5,7,7);break;
                case "omega.predict_resistor": P(vh,-15,0,-9,0);P(vh,-9,0,-6,7);P(vh,-6,7,-2,-7);P(vh,-2,-7,2,7);P(vh,2,7,6,-7);P(vh,6,-7,9,0);P(vh,9,0,15,0);break;
                case "omega.overlord_plan": case "omega.overlord_status": Ring(vh,0,0,14);Ring(vh,0,0,6);P(vh,-12,0,12,0);P(vh,0,-12,0,12);break;
                case "omega.overlord_add": Ring(vh,0,0,13);P(vh,-7,0,7,0);P(vh,0,-7,0,7);break;
                case "omega.overlord_remove": Ring(vh,0,0,13);P(vh,-7,0,7,0);break;
                case "omega.overlord_clear": Ring(vh,0,0,13);P(vh,-8,-8,8,8);P(vh,-8,8,8,-8);break;
                case "omega.overlord_run": case "omega.overlord_auto": Ring(vh,0,9,5);Ring(vh,-10,-7,5);Ring(vh,10,-7,5);P(vh,-3,4,-7,-2);P(vh,3,4,7,-2);P(vh,-5,-7,5,-7);break;
                case "omega.overlord_recall": Ring(vh,0,0,5);Arrow(vh,-14,0,-5,0);Arrow(vh,14,0,5,0);Arrow(vh,0,14,0,5);break;
                case "omega.overlord_report": Box(vh,-11,-13,22,26);P(vh,-6,6,6,6);P(vh,-6,0,6,0);P(vh,-6,-6,6,-6);break;
                case "omega.phoenix_selected": Ring(vh,-3,3,9);P(vh,4,-4,13,-13);P(vh,-7,3,1,3);P(vh,-3,-1,-3,7);break;
                case "omega.phoenix_auto": Ring(vh,0,0,13);Ring(vh,0,0,5);P(vh,-13,0,13,0);P(vh,0,-13,0,13);break;
                case "omega.phoenix_graph": Ring(vh,-10,9,4);Ring(vh,10,9,4);Ring(vh,0,-10,4);P(vh,-6,9,6,9);P(vh,-8,5,-2,-6);P(vh,8,5,2,-6);break;
                case "omega.phoenix_report": case "omega.phoenix_plan": Box(vh,-11,-13,22,26);P(vh,-6,6,6,6);P(vh,-6,0,6,0);P(vh,-6,-6,6,-6);break;
                case "omega.phoenix_verify": P(vh,-12,0,-4,-7);P(vh,-4,-7,12,10);Ring(vh,0,0,14);break;
                case "omega.phoenix_history": Ring(vh,0,0,13);P(vh,0,0,0,9);P(vh,0,0,7,-4);break;
                case "omega.phoenix_clear": Ring(vh,0,0,13);P(vh,-8,-8,8,8);P(vh,-8,8,8,-8);break;
                case "omega.phoenix_repair": Ring(vh,-7,7,5);P(vh,-3,3,12,-12);P(vh,9,-12,12,-9);break;
                case "omega.phoenix_test": Box(vh,-13,-9,26,18);P(vh,-10,0,-5,0);P(vh,-5,0,-2,6);P(vh,-2,6,3,-6);P(vh,3,-6,6,0);P(vh,6,0,10,0);break;
                case "omega.phoenix_guardian": P(vh,-11,10,11,10);P(vh,11,10,9,-4);P(vh,9,-4,0,-13);P(vh,0,-13,-9,-4);P(vh,-9,-4,-11,10);P(vh,-5,0,-1,-4);P(vh,-1,-4,6,5);break;
                case "omega.creator_divider": case "omega.creator_led": case "omega.creator_lowpass": case "omega.creator_highpass": Box(vh,-13,-9,26,18);P(vh,-10,0,-4,0);P(vh,-4,0,0,5);P(vh,0,5,4,-5);P(vh,4,-5,10,0);break;
                case "omega.creator_auto": Ring(vh,0,0,13);Ring(vh,0,0,5);P(vh,-13,0,13,0);P(vh,0,-13,0,13);break;
                case "omega.creator_compare": case "omega.creator_report": case "omega.creator_inventory": Box(vh,-11,-13,22,26);P(vh,-6,6,6,6);P(vh,-6,0,6,0);P(vh,-6,-6,6,-6);break;
                case "omega.creator_pick1": case "omega.creator_pick2": case "omega.creator_pick3": case "omega.creator_verify": case "omega.creator_test": Ring(vh,0,0,13);P(vh,-8,0,-3,-5);P(vh,-3,-5,9,8);break;
                case "omega.creator_transfer": case "omega.creator_load": Box(vh,-12,-11,24,22);Arrow(vh,-9,0,9,0);break;
                case "omega.creator_save": Box(vh,-11,-13,22,26);Box(vh,-6,3,12,7);Box(vh,-6,-9,12,8);break;
                case "omega.creator_forget": case "omega.creator_clear": Ring(vh,0,0,13);P(vh,-8,-8,8,8);P(vh,-8,8,8,-8);break;
                case "omega.fusion_phantom": case "omega.fusion_auto_survey": Ring(vh,0,0,14);Ring(vh,0,0,6);Arrow(vh,0,0,11,9);break;
                case "omega.fusion_apollo": case "omega.fusion_auto_diagnose": case "omega.fusion_phoenix": case "omega.fusion_auto_recover": Box(vh,-12,-10,24,20);P(vh,-10,0,-4,0);P(vh,-4,0,0,6);P(vh,0,6,4,-6);P(vh,4,-6,10,0);break;
                case "omega.fusion_atlas": case "omega.fusion_auto_reach": Ring(vh,0,0,5);Arrow(vh,-5,0,-13,10);Arrow(vh,5,0,13,10);break;
                case "omega.fusion_prometheus": case "omega.fusion_auto_design": Box(vh,-11,-11,22,22);P(vh,-11,-11,11,11);P(vh,-11,11,11,-11);break;
                case "omega.fusion_aegis": case "omega.fusion_auto_safety": case "omega.fusion_test": Ring(vh,0,0,13);P(vh,-8,0,-3,-5);P(vh,-3,-5,9,8);break;
                case "omega.fusion_plan": case "omega.fusion_status": case "omega.fusion_history": Box(vh,-11,-13,22,26);P(vh,-6,6,6,6);P(vh,-6,0,6,0);P(vh,-6,-6,6,-6);break;
                case "omega.fusion_cancel": Ring(vh,0,0,13);P(vh,-8,-8,8,8);P(vh,-8,8,8,-8);break;
                case "omega.field_plan": case "omega.field_status": case "omega.field_self_test": Box(vh,-11,-13,22,26);P(vh,-6,6,6,6);P(vh,-6,0,6,0);P(vh,-6,-6,6,-6);break;
                case "omega.field_open": case "omega.field_hold": Ring(vh,0,0,13);Box(vh,-5,-5,10,10);break;
                case "omega.field_add": Ring(vh,0,0,13);P(vh,-8,0,8,0);P(vh,0,-8,0,8);break;
                case "omega.field_next": case "omega.field_right": Arrow(vh,-12,0,12,0);break;
                case "omega.field_left": Arrow(vh,12,0,-12,0);break;
                case "omega.field_lift": case "omega.field_forward": Arrow(vh,0,-12,0,12);break;
                case "omega.field_lower": case "omega.field_back": case "omega.field_release": Arrow(vh,0,12,0,-12);break;
                case "omega.field_rotate": Ring(vh,0,0,11);Arrow(vh,3,11,12,4);break;
                case "omega.field_auto": Ring(vh,0,0,14);Ring(vh,-7,-3,3);Ring(vh,7,-3,3);Ring(vh,0,7,3);break;
                case "omega.field_halt": Box(vh,-9,-9,18,18);break;
                case "omega.field_close": Ring(vh,0,0,13);P(vh,-8,-8,8,8);P(vh,-8,8,8,-8);break;
                case "omega.chronos_plan": case "omega.chronos_status": case "omega.chronos_self_test": Ring(vh,0,0,13);P(vh,0,0,0,8);P(vh,0,0,6,-3);break;
                case "omega.chronos_freeze": case "omega.chronos_pause": Box(vh,-8,-11,5,22);Box(vh,3,-11,5,22);break;
                case "omega.chronos_resume": case "omega.chronos_replay": case "omega.chronos_forward": Arrow(vh,-11,0,12,0);break;
                case "omega.chronos_rewind": case "omega.chronos_reverse": Arrow(vh,11,0,-12,0);break;
                case "omega.chronos_first": Arrow(vh,11,0,-9,0);P(vh,-13,-10,-13,10);break;
                case "omega.chronos_last": Arrow(vh,-11,0,9,0);P(vh,13,-10,13,10);break;
                case "omega.chronos_capture": case "omega.chronos_record": Ring(vh,0,0,13);Ring(vh,0,0,6);break;
                case "omega.chronos_stop_record": Box(vh,-9,-9,18,18);break;
                case "omega.chronos_compare": Box(vh,-13,-10,10,20);Box(vh,3,-10,10,20);break;
                case "omega.chronos_trail": P(vh,-12,-8,-5,4);P(vh,-5,4,4,-3);P(vh,4,-3,12,9);Ring(vh,-12,-8,2);Ring(vh,12,9,2);break;
                case "omega.chronos_clear": Ring(vh,0,0,13);P(vh,-8,-8,8,8);P(vh,-8,8,8,-8);break;
                case "omega.spectrum_plan": case "omega.spectrum_report": case "omega.spectrum_self_test": Box(vh,-11,-13,22,26);P(vh,-6,6,6,6);P(vh,-6,0,6,0);P(vh,-6,-6,6,-6);break;
                case "omega.spectrum_xray": case "omega.spectrum_survey": Ring(vh,0,0,13);Ring(vh,0,0,5);P(vh,-15,0,15,0);P(vh,0,-15,0,15);break;
                case "omega.spectrum_layers": case "omega.spectrum_compare": Box(vh,-12,-9,18,18);Box(vh,-6,-3,18,18);break;
                case "omega.spectrum_voltage": case "omega.spectrum_power": P(vh,2,13,-7,0);P(vh,-7,0,4,0);P(vh,4,0,-2,-13);break;
                case "omega.spectrum_current": Arrow(vh,-12,0,12,0);break;
                case "omega.spectrum_thermal": case "omega.spectrum_thermal_setup": Ring(vh,0,-8,5);Box(vh,-3,-6,6,18);break;
                case "omega.spectrum_dna": Ring(vh,-9,8,3);Ring(vh,9,8,3);Ring(vh,0,-9,3);P(vh,-9,5,0,-6);P(vh,9,5,0,-6);P(vh,-6,8,6,8);break;
                case "omega.spectrum_auto": Ring(vh,0,0,13);Arrow(vh,-6,0,7,0);break;
                case "omega.spectrum_capture": Box(vh,-12,-8,24,16);Ring(vh,0,0,5);break;
                case "omega.spectrum_status": Ring(vh,0,0,13);P(vh,-9,0,-3,0);P(vh,-3,0,0,7);P(vh,0,7,4,-6);P(vh,4,-6,9,0);break;
                case "omega.spectrum_clear": case "omega.spectrum_cancel": Ring(vh,0,0,13);P(vh,-8,-8,8,8);P(vh,-8,8,8,-8);break;
                case "omega.matrix_plan": case "omega.matrix_report": case "omega.matrix_self_test": Box(vh,-11,-13,22,26);P(vh,-6,6,6,6);P(vh,-6,0,6,0);P(vh,-6,-6,6,-6);break;
                case "omega.matrix_capture": Ring(vh,0,0,13);Ring(vh,0,0,5);P(vh,-15,0,15,0);P(vh,0,-15,0,15);break;
                case "omega.matrix_import": case "omega.matrix_transfer": Box(vh,-12,-10,18,20);Arrow(vh,-4,0,14,0);break;
                case "omega.matrix_demo": case "omega.matrix_holo": case "omega.matrix_compare": Box(vh,-14,-9,8,18);Box(vh,-4,-9,8,18);Box(vh,6,-9,8,18);break;
                case "omega.matrix_fork": P(vh,-12,0,0,0);P(vh,0,0,10,9);P(vh,0,0,10,-9);Ring(vh,11,9,3);Ring(vh,11,-9,3);break;
                case "omega.matrix_pick_1": Box(vh,-14,-9,8,18);Ring(vh,-10,0,3);Box(vh,-4,-9,8,18);Box(vh,6,-9,8,18);break;
                case "omega.matrix_pick_2": Box(vh,-14,-9,8,18);Box(vh,-4,-9,8,18);Ring(vh,0,0,3);Box(vh,6,-9,8,18);break;
                case "omega.matrix_pick_3": Box(vh,-14,-9,8,18);Box(vh,-4,-9,8,18);Box(vh,6,-9,8,18);Ring(vh,10,0,3);break;
                case "omega.matrix_source": P(vh,2,13,-7,0);P(vh,-7,0,4,0);P(vh,4,0,-2,-13);break;
                case "omega.matrix_resistor": Box(vh,-8,-5,16,10);P(vh,-15,0,-8,0);P(vh,8,0,15,0);break;
                case "omega.matrix_solve": case "omega.matrix_auto": Ring(vh,0,0,13);Arrow(vh,-6,0,7,0);break;
                case "omega.matrix_clear": case "omega.matrix_cancel": Ring(vh,0,0,13);P(vh,-8,-8,8,8);P(vh,-8,8,8,-8);break;
                case "omega.sentinel_plan": case "omega.sentinel_baseline": case "omega.sentinel_report": case "omega.sentinel_history": case "omega.sentinel_acknowledge": Box(vh,-11,-13,22,26);P(vh,-6,6,6,6);P(vh,-6,0,6,0);P(vh,-6,-6,6,-6);break;
                case "omega.sentinel_selected": case "omega.sentinel_scan": Ring(vh,0,0,13);Ring(vh,0,0,5);P(vh,-15,0,15,0);P(vh,0,-15,0,15);break;
                case "omega.sentinel_auto": case "omega.sentinel_status": case "omega.sentinel_patrol": Ring(vh,0,0,13);Ring(vh,0,0,7);P(vh,0,0,10,8);break;
                case "omega.sentinel_stop": case "omega.sentinel_zone_clear": case "omega.sentinel_clear": Ring(vh,0,0,13);P(vh,-8,-8,8,8);P(vh,-8,8,8,-8);break;
                case "omega.sentinel_guard_on": case "omega.sentinel_guard_off": case "omega.sentinel_self_test": P(vh,-12,11,12,11);P(vh,12,11,10,-4);P(vh,10,-4,0,-13);P(vh,0,-13,-10,-4);P(vh,-10,-4,-12,11);P(vh,-5,0,-1,-4);P(vh,-1,-4,6,5);break;
                case "omega.sentinel_zone_add": case "omega.sentinel_zone_show": Ring(vh,0,0,13);Ring(vh,0,0,9);Ring(vh,0,0,3);break;
                case "omega.sentinel_threshold": case "omega.sentinel_interval": P(vh,-12,8,12,8);P(vh,-12,0,12,0);P(vh,-12,-8,12,-8);Ring(vh,-5,8,3);Ring(vh,5,0,3);Ring(vh,0,-8,3);break;
                case "omega.forge_plan": case "omega.forge_inventory": case "omega.forge_inspect": case "omega.forge_history": case "omega.forge_repair_preview": Box(vh,-11,-13,22,26);P(vh,-6,6,6,6);P(vh,-6,0,6,0);P(vh,-6,-6,6,-6);break;
                case "omega.forge_tools": case "omega.forge_manual": case "omega.forge_assisted": case "omega.forge_auto_mode": Ring(vh,0,0,12);P(vh,-10,-7,10,7);P(vh,-7,10,7,-10);break;
                case "omega.forge_suggest": case "omega.forge_approve": case "omega.forge_auto": case "omega.forge_resume": Box(vh,-12,-10,16,20);P(vh,4,-10,14,0);P(vh,14,0,4,10);break;
                case "omega.forge_pause": P(vh,-5,-10,-5,10);P(vh,5,-10,5,10);break;
                case "omega.forge_cancel": case "omega.forge_clear": Ring(vh,0,0,13);P(vh,-8,-8,8,8);P(vh,-8,8,8,-8);break;
                case "omega.forge_status": case "omega.forge_recover": Ring(vh,0,0,13);P(vh,-10,0,-5,0);P(vh,-5,0,0,8);P(vh,0,8,5,-8);P(vh,5,-8,10,0);break;
                case "omega.forge_verify": case "omega.forge_self_test": Ring(vh,0,0,13);P(vh,-7,0,-2,-5);P(vh,-2,-5,8,7);break;
                case "omega.warp_plan": case "omega.warp_preview": case "omega.warp_portal": Ring(vh,0,0,13);Ring(vh,0,0,8);P(vh,-13,0,13,0);break;
                case "omega.warp_selected": case "omega.warp_auto": case "omega.warp_execute": P(vh,-13,-9,11,0);P(vh,11,0,-13,9);P(vh,-13,9,-7,0);P(vh,-7,0,-13,-9);break;
                case "omega.warp_bookmark": case "omega.warp_return": Box(vh,-10,-12,20,24);P(vh,-6,5,6,5);P(vh,-6,-4,6,-4);break;
                case "omega.warp_land": case "omega.warp_height": P(vh,0,12,0,-9);P(vh,-6,-3,0,-9);P(vh,0,-9,6,-3);P(vh,-12,-12,12,-12);break;
                case "omega.warp_hover": case "omega.warp_cancel": case "omega.warp_clear": Ring(vh,0,0,13);P(vh,-7,-7,7,7);P(vh,-7,7,7,-7);break;
                case "omega.warp_status": case "omega.warp_history": case "omega.warp_self_test": Ring(vh,0,0,13);P(vh,-8,0,-2,-6);P(vh,-2,-6,8,7);break;
                case "omega.generator_plan": case "omega.generator_report": Box(vh,-10,-13,20,26);P(vh,-6,6,6,6);P(vh,-6,0,6,0);P(vh,-6,-6,3,-6);break;
                case "omega.generator_capture": case "omega.generator_import": case "omega.generator_matrix": Box(vh,-12,-8,19,17);Box(vh,-6,-13,18,17);break;
                case "omega.generator_demo": case "omega.generator_manifest": case "omega.generator_auto": case "omega.generator_assemble": Box(vh,-10,-10,20,20);Ring(vh,0,0,15);P(vh,0,-14,0,14);break;
                case "omega.generator_next": case "omega.generator_back": P(vh,-10,0,10,0);P(vh,0,-10,0,10);break;
                case "omega.generator_disassemble": Box(vh,-13,-13,8,8);Box(vh,5,5,8,8);P(vh,-5,-5,5,5);break;
                case "omega.generator_pause": case "omega.generator_resume": P(vh,-4,-11,-4,11);P(vh,4,-11,4,11);break;
                case "omega.generator_status": case "omega.generator_self_test": Ring(vh,0,0,13);P(vh,-7,0,-2,-5);P(vh,-2,-5,8,7);break;
                case "omega.generator_cancel": case "omega.generator_clear": Ring(vh,0,0,13);P(vh,-7,-7,7,7);P(vh,-7,7,7,-7);break;
                case "omega.prime_plan": case "omega.prime_status": case "omega.prime_report": case "omega.prime_history": Box(vh,-10,-13,20,26);P(vh,-6,6,6,6);P(vh,-6,0,6,0);P(vh,-6,-6,3,-6);break;
                case "omega.prime_goal": case "omega.prime_goal_diagnose": case "omega.prime_goal_experiment": case "omega.prime_goal_demonstrate": case "omega.prime_goal_design_lowpass_1000": case "omega.prime_add": case "omega.prime_recommend": Ring(vh,0,0,13);P(vh,-10,0,10,0);P(vh,0,-10,0,10);break;
                case "omega.prime_remove": case "omega.prime_start": case "omega.prime_next": case "omega.prime_run": case "omega.prime_export": case "omega.prime_reconstruct": Box(vh,-11,-11,22,22);P(vh,-6,0,6,0);break;
                case "omega.prime_self_test": Ring(vh,0,0,13);P(vh,-7,0,-2,-5);P(vh,-2,-5,8,7);break;
                case "omega.prime_pause": case "omega.prime_resume": P(vh,-4,-11,-4,11);P(vh,4,-11,4,11);break;
                case "omega.prime_cancel": case "omega.prime_clear": case "omega.prime_forget": Ring(vh,0,0,13);P(vh,-7,-7,7,7);P(vh,-7,7,7,-7);break;
                case "omega.absolute_plan": case "omega.absolute_catalog": case "omega.absolute_status": case "omega.absolute_history": case "omega.absolute_recover": Box(vh,-10,-13,20,26);P(vh,-6,6,6,6);P(vh,-6,0,6,0);P(vh,-6,-6,3,-6);break;
                case "omega.absolute_manual": case "omega.absolute_assisted": case "omega.absolute_automatic": case "omega.absolute_recommend": case "omega.absolute_add": Ring(vh,0,0,13);P(vh,-10,0,10,0);P(vh,0,-10,0,10);break;
                case "omega.absolute_remove": case "omega.absolute_next": case "omega.absolute_run": Box(vh,-11,-11,22,22);P(vh,-6,0,6,0);break;
                case "omega.absolute_check": case "omega.absolute_self_test": Ring(vh,0,0,13);P(vh,-7,0,-2,-5);P(vh,-2,-5,8,7);break;
                case "omega.absolute_pause": case "omega.absolute_resume": P(vh,-4,-11,-4,11);P(vh,4,-11,4,11);break;
                case "omega.absolute_cancel": case "omega.absolute_stop_all": case "omega.absolute_clear": case "omega.absolute_forget": Ring(vh,0,0,13);P(vh,-7,-7,7,7);P(vh,-7,7,7,-7);break;
                case "omega.patrol": Ring(vh,0,0,14);Ring(vh,0,0,7);Arrow(vh,0,0,11,9);break;
                case "omega.deconstruct": Box(vh,-13,-13,10,10);Box(vh,3,3,10,10);Arrow(vh,-2,-2,8,8);break;
                case "omega.telekinesis_preview": Ring(vh,0,6,7);Arrow(vh,0,-14,0,-3);P(vh,-12,-13,12,-13);break;
                case "omega.manifest_tool": Ring(vh,0,0,10);P(vh,-15,0,15,0);P(vh,0,-15,0,15);break;
                case "omega.guardian": Ring(vh,0,0,14);P(vh,-8,0,-2,-6);P(vh,-2,-6,9,7);break;
                case "omega.memory": case "omega.memory_save": case "omega.memory_clear": Box(vh,-12,-12,24,24);Box(vh,-6,2,12,8);P(vh,-6,-5,6,-5);break;
                case "omega.electrical": P(vh,-14,0,-8,0);P(vh,-8,0,-4,10);P(vh,-4,10,2,-10);P(vh,2,-10,7,0);P(vh,7,0,14,0);break;
                case "omega.queue_scan": case "omega.queue_swarm": case "omega.queue_investigate": case "omega.queue_status": Box(vh,-12,-12,24,24);P(vh,-7,7,7,7);P(vh,-7,0,7,0);P(vh,-7,-7,7,-7);break;
                case "omega.queue_run": Arrow(vh,-11,0,13,0);break;
                case "omega.queue_clear": Ring(vh,0,0,14);P(vh,-8,-8,8,8);P(vh,-8,8,8,-8);break;
                case "omega.scan": Ring(vh,0,0,15);Ring(vh,0,0,8);P(vh,0,0,11,10);Ring(vh,0,0,2,8);break;
                case "omega.swarm": Ring(vh,0,9,5);Ring(vh,-10,-7,5);Ring(vh,10,-7,5);P(vh,-3,4,-7,-2);P(vh,3,4,7,-2);P(vh,-5,-7,5,-7);break;
                case "omega.investigate": case "omega.repeat": case "omega.combo": Ring(vh,-6,0,9);Ring(vh,6,0,9);P(vh,-3,0,3,0);break;
                case "omega.blueprint": Box(vh,-12,-12,17,17);Box(vh,-5,-5,17,17);P(vh,-12,-12,-5,-5);P(vh,-12,5,-5,12);P(vh,5,-12,12,-5);P(vh,5,5,12,12);break;
                case "omega.echo": Ring(vh,0,0,14);P(vh,0,0,0,10);P(vh,0,0,8,-4);break;
                case "omega.motion_plan": case "omega.motion_status": case "omega.motion_history": Box(vh,-11,-13,22,26);P(vh,-6,6,6,6);P(vh,-6,0,6,0);P(vh,-6,-6,6,-6);break;
                case "omega.motion_right": Arrow(vh,-13,-9,12,9);Ring(vh,-12,-9,4);break;
                case "omega.motion_left": Arrow(vh,13,-9,-12,9);Ring(vh,12,-9,4);break;
                case "omega.motion_auto": case "omega.motion_dual": Ring(vh,0,0,5);Arrow(vh,-12,-12,-3,-3);Arrow(vh,12,-12,3,-3);Ring(vh,0,0,14);break;
                case "omega.motion_cancel": Ring(vh,0,0,14);P(vh,-8,-8,8,8);P(vh,-8,8,8,-8);break;
                case "omega.motion_assembly_preview": case "omega.motion_assembly_start": Box(vh,-12,-12,24,24);P(vh,-7,-1,0,-7);P(vh,0,-7,8,7);break;
                case "omega.reach": case "omega.retract": Ring(vh,-11,-10,4);P(vh,-8,-7,0,6);Ring(vh,0,6,3);P(vh,3,6,12,11);P(vh,12,11,15,7);P(vh,12,11,9,15);if(iconId=="omega.retract")Arrow(vh,4,-7,-7,0);break;
                case "omega.takeoff": Arrow(vh,0,0,0,12);P(vh,-10,-13,10,-13);break;
                case "omega.land": Arrow(vh,0,0,0,-12);P(vh,-10,-15,10,-15);break;
                case "omega.fly": Arrow(vh,0,0,13,0);P(vh,-14,7,-6,7);P(vh,-14,-7,-6,-7);break;
                case "omega.hover": Ring(vh,0,4,9);P(vh,-14,-8,14,-8);P(vh,-8,-13,8,-13);break;
                case "omega.ascension": P(vh,3,15,-9,0);P(vh,-9,0,0,0);P(vh,0,0,-3,-15);P(vh,-3,-15,10,4);P(vh,10,4,2,4);P(vh,2,4,3,15);break;
                case "omega.barrier": P(vh,0,15,13,9);P(vh,13,9,10,-6);P(vh,10,-6,0,-14);P(vh,0,-14,-10,-6);P(vh,-10,-6,-13,9);P(vh,-13,9,0,15);break;
                case "omega.library": Box(vh,-13,-12,10,24);Box(vh,1,-12,11,24);break;
                case "omega.zoom": Ring(vh,-3,3,9);P(vh,4,-4,13,-13);P(vh,-8,3,2,3);P(vh,-3,-2,-3,8);break;
                case "omega.isolate": Box(vh,-7,-7,14,14);P(vh,-14,-8,-14,-14);P(vh,-14,-14,-8,-14);P(vh,14,8,14,14);P(vh,14,14,8,14);break;
                case "omega.cancel": case "omega.clear_hologram": Ring(vh,0,0,14);P(vh,-8,-8,8,8);P(vh,-8,8,8,-8);break;
                case "omega.auto_on": case "omega.auto_off": case "omega.assisted": Ring(vh,0,0,13);P(vh,0,14,0,3);if(iconId=="omega.assisted")P(vh,-6,-3,6,-3);else P(vh,-5,-2,0,-7);break;
                case "omega.plan": case "omega.history": case "omega.report": case "omega.inspect_mission": Box(vh,-10,-14,20,28);P(vh,-5,7,5,7);P(vh,-5,0,5,0);P(vh,-5,-7,3,-7);break;
                case "omega.preview_wiring": Ring(vh,-10,-8,4);Ring(vh,10,8,4);P(vh,-6,-8,0,-8);P(vh,0,-8,0,8);P(vh,0,8,6,8);break;
                case "omega.reset_view": Ring(vh,0,0,13);Arrow(vh,-9,8,4,4);break;
                default: Ring(vh,0,0,14);P(vh,-10,0,-4,0);P(vh,-4,0,0,7);P(vh,0,7,4,-6);P(vh,4,-6,10,0);break;
            }
        }
    }

    // Maskable uGUI graph, explicit renderer dependency. No textures, materials or scene writes.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class SparkGenesisPlot : MaskableGraphic {
        private double[] xs,ys;private bool connect;private int cursor=-1;
        public void SetCursor(int index){if(cursor==index)return;cursor=index;SetVerticesDirty();}
        public void SetData(double[] x,double[] y,bool lines){xs=x;ys=y;connect=lines;cursor=-1;SetVerticesDirty();}
        internal static void Quad(VertexHelper vh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color32 color){int n=vh.currentVertCount;vh.AddVert(a,color,Vector2.zero);vh.AddVert(b,color,Vector2.zero);vh.AddVert(c,color,Vector2.zero);vh.AddVert(d,color,Vector2.zero);vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n,n+2,n+3);}
        internal static void Stroke(VertexHelper vh,Vector2 a,Vector2 b,float width,Color32 color){Vector2 delta=b-a;if(delta.sqrMagnitude<.0001f)return;Vector2 p=new Vector2(-delta.y,delta.x).normalized*width*.5f;Quad(vh,a+p,b+p,b-p,a-p,color);}
        protected override void OnPopulateMesh(VertexHelper vh){
            vh.Clear();Rect r=GetPixelAdjustedRect();if(r.width<12||r.height<12)return;
            Quad(vh,new Vector2(r.xMin,r.yMin),new Vector2(r.xMin,r.yMax),new Vector2(r.xMax,r.yMax),new Vector2(r.xMax,r.yMin),new Color32(7,22,32,246));
            float l=r.xMin+9,b=r.yMin+9,w=r.width-18,h=r.height-18;if(w<=0||h<=0)return;
            var grid=new Color32(38,83,101,190);var accent=new Color32(114,235,255,255);
            for(int i=0;i<=5;i++){float t=i/5f;Stroke(vh,new Vector2(l+w*t,b),new Vector2(l+w*t,b+h),1,grid);Stroke(vh,new Vector2(l,b+h*t),new Vector2(l+w,b+h*t),1,grid);}
            if(xs==null||ys==null||xs.Length==0||xs.Length!=ys.Length)return;
            double xmin=xs.Min(),xmax=xs.Max(),ymin=ys.Min(),ymax=ys.Max();
            // Include zero in vertical scale; show signed native values, not absolute magnitudes.
            ymin=Math.Min(0,ymin);ymax=Math.Max(0,ymax);double xr=xmax-xmin,yr=ymax-ymin;
            Vector2 previous=Vector2.zero;
            float zero=b+h*(yr==0 ? .5f : (float)(-ymin/yr));Stroke(vh,new Vector2(l,zero),new Vector2(l+w,zero),1.5f,new Color32(100,147,160,220));
            for(int i=0;i<xs.Length;i++){
                var p=new Vector2(l+w*(xr==0?(xs.Length==1 ? .5f : (float)i/(xs.Length-1)):(float)((xs[i]-xmin)/xr)),b+h*(yr==0 ? .5f : (float)((ys[i]-ymin)/yr)));
                if(i>0&&connect)Stroke(vh,previous,p,2.5f,accent);
                if(i==cursor)Stroke(vh,new Vector2(p.x,b),new Vector2(p.x,b+h),1.5f,new Color32(255,190,96,255));
                Quad(vh,p+new Vector2(-3,-3),p+new Vector2(-3,3),p+new Vector2(3,3),p+new Vector2(3,-3),accent);previous=p;
            }
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class SparkGenesisSchematic : MaskableGraphic {
        private string kind="divider";private bool valid;
        public void SetModel(string topology,bool usable){if(kind==topology&&valid==usable)return;kind=topology;valid=usable;SetVerticesDirty();}
        protected override void OnPopulateMesh(VertexHelper vh){
            vh.Clear();Rect r=GetPixelAdjustedRect();if(r.width<20||r.height<20)return;
            float l=r.xMin+8,b=r.yMin+8,w=r.width-16,h=r.height-16;
            Vector2 P(float x,float y)=>new Vector2(l+w*x,b+h*y);
            Color32 line=valid?new Color32(113,235,255,255):new Color32(112,145,157,215);
            Color32 grid=new Color32(31,67,83,170);
            SparkGenesisPlot.Quad(vh,P(0,0),P(0,1),P(1,1),P(1,0),new Color32(7,22,32,246));
            for(int j=1;j<8;j++){float f=j/8f;SparkGenesisPlot.Stroke(vh,P(f,0),P(f,1),1,grid);SparkGenesisPlot.Stroke(vh,P(0,f),P(1,f),1,grid);}
            void Wire(float x,float y,float x2,float y2,float thickness=2)=>SparkGenesisPlot.Stroke(vh,P(x,y),P(x2,y2),thickness,line);
            void Resistor(float x,float top,float bottom){float mid=(top+bottom)*.5f;float half=Mathf.Min(.1f,(top-bottom)*.32f);float width=Mathf.Min(.045f,9f/w);Wire(x,top,x,mid+half);Wire(x,mid-half,x,bottom);var a=P(x-width,mid-half);var c=P(x+width,mid+half);SparkGenesisPlot.Quad(vh,a,new Vector2(a.x,c.y),c,new Vector2(c.x,a.y),new Color32(20,59,76,255));Wire(x-width,mid-half,x+width,mid-half);Wire(x-width,mid+half,x+width,mid+half);Wire(x-width,mid-half,x-width,mid+half);Wire(x+width,mid-half,x+width,mid+half);}
            void Node(float x,float y){var p=P(x,y);SparkGenesisPlot.Quad(vh,p+new Vector2(-3,-3),p+new Vector2(-3,3),p+new Vector2(3,3),p+new Vector2(3,-3),line);}
            bool parallel=kind=="parallel",bridge=kind=="bridge";
            float last=bridge||parallel ? .83f : .76f;
            Wire(.14f,.85f,last,.85f);Wire(.14f,.15f,last,.15f);Wire(.14f,.85f,.14f,.55f);Wire(.14f,.45f,.14f,.15f);
            Wire(.075f,.55f,.205f,.55f,3);Wire(.105f,.45f,.175f,.45f,3);
            if(parallel||bridge){foreach(float x in new[]{.48f,.83f}){if(parallel)Resistor(x,.85f,.15f);else{Resistor(x,.85f,.5f);Resistor(x,.5f,.15f);Node(x,.5f);}}}
            else{Resistor(last,.85f,.5f);Resistor(last,.5f,.15f);Node(last,.5f);Wire(last,.5f,.91f,.5f);Node(.91f,.5f);}
            // Bridge output is unloaded: two separate open output markers, no connecting conductive branch.
            if(bridge){Wire(.48f,.5f,.58f,.5f);Wire(.73f,.5f,.83f,.5f);Node(.58f,.5f);Node(.73f,.5f);}
        }
    }

}
