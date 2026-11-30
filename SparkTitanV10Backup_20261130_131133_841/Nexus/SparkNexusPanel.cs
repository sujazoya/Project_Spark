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
    public sealed class SparkNexusPanel : MonoBehaviour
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
        private readonly List<string> stageHistory = new();
        private RectTransform targets, related;
        private GameObject approval;
        private NexusCommand selected;
        private IReadOnlyList<NexusTarget> displayedTargets;
        private string domain = "Workbench";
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
        private string TitanGroup(string id){
            if(id is "omega.observe_capture" or "omega.observe_compare" or "omega.observe_timeline" or "omega.observe_watch" or "omega.mission_audit" or "omega.predict_resistor" or "omega.patrol" or "omega.electrical" or "omega.scan" or "omega.swarm" or "omega.blueprint" or "omega.echo" or "omega.combo" or "omega.investigate" or "omega.repeat")return "SCIENCE";
            if(id.StartsWith("omega.genesis_",StringComparison.Ordinal))return "SCIENCE";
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
            Vector2 cell = new Vector2(cellWidth, on ? (columns == 1 ? 76f : 68f) : 42f);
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
            // Single persistent compact ribbon; avoid repeating status in scrolling content.
            omegaStatus.gameObject.SetActive(false);
            if (omegaNote) omegaNote.gameObject.SetActive(false);
            titanDetail.gameObject.SetActive(false);titanBar.SetActive(show && omega.OmegaVisualActive);
            if(leftTitle)leftTitle.gameObject.SetActive(!show);
            if(instrument)instrument.gameObject.SetActive(true);
            titanFilters.gameObject.SetActive(show);PaintTitanTabs();TitanLayout();
            if (omniRibbon) omniRibbon.gameObject.SetActive(show);
            if (!show) return;
            if(omniRibbon) {
                string line="GENESIS / "+omega.OmegaMode+" / "+omega.TitanStage+" "+Mathf.RoundToInt(omega.SingularityProgress*100)+"% | "+omega.SingularityQueue+
                    "\nSelected: "+omega.OmniscienceSelection+" | Observations "+omega.OmniscienceCount+"/12 | Experiments "+omega.GenesisCount+"/6"+
                    "\nOperation target: "+omega.TitanTarget;
                if(omniRibbon.text!=line)omniRibbon.text=line;
            }
            titanFill.rectTransform.anchorMax=new Vector2(omega.SingularityProgress,1);
            stop.interactable=omega.TitanCanCancel || workflow.Busy || (hub && hub.IsExecuting) || (executive.TryGetComponent<SparkEngineeringDeviceOperator>(out var op) && op.IsBusy);
        }
        private void PaintDomains()
        {
            foreach (var entry in domainButtons)
                foreach (var button in entry.Value)
                    button.image.color = entry.Key == domain ? BlueGlass : Surface;
        }

        public bool Visible => window && window.activeInHierarchy;
        public SparkProExecutive BoundExecutive => executive;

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
            if (window && window.activeSelf) SetVisible(true);
        }

        private void Tick()
        {
            if (context == null || (!Visible && !workflow.Busy)) return;
            context.Tick();
            workflow.Tick();
            if (!Visible) return;
            Resize();
            TitanLayout(); // Also handles dock/reparent and late viewport layout changes.
            UpdateVoice();
            if (Time.unscaledTime >= nextOmegaSample)
            {
                nextOmegaSample = Time.unscaledTime + .25f;
                RefreshOmega();
                if (domain == "OMEGA") { RefreshRows(); UpdatePreview(); run.interactable = !workflow.Busy && (selected == null || string.IsNullOrEmpty(workflow.Blocker(selected, context.Snapshot))); }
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
            run.interactable = !workflow.Busy && (selected == null || string.IsNullOrEmpty(workflow.Blocker(selected, snapshot)));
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
            if (stageHistory.Count == 0 || stageHistory[^1] != workflow.Stage.ToString())
                stageHistory.Add(workflow.Stage.ToString());
            if (stageHistory.Count > 6) stageHistory.RemoveAt(0);
            timeline.text = string.Join("  ›  ", stageHistory) + (string.IsNullOrEmpty(workflow.Detail) ? "" : "\n" + workflow.Detail);
            timeline.color = workflow.Stage switch
            {
                NexusStage.AwaitingApproval => Amber, NexusStage.Succeeded => Green,
                NexusStage.Failed or NexusStage.TimedOut => Red, _ => Muted
            };
            bool awaiting = workflow.Stage == NexusStage.AwaitingApproval;
            approval.SetActive(awaiting);
            approvalText.text = workflow.Detail;
            if (awaiting && !lastApprovalVisible) dismiss.Select();
            if (!awaiting && lastApprovalVisible) run.Select();
            lastApprovalVisible = awaiting;
            pause.interactable = hub && hub.IsExecuting;
            stop.interactable = workflow.Busy || (hub && hub.IsExecuting) ||
                (executive.TryGetComponent<SparkEngineeringDeviceOperator>(out var devices) && devices.IsBusy);
            run.interactable = !workflow.Busy && (selected == null || string.IsNullOrEmpty(workflow.Blocker(selected, context.Snapshot)));
            RefreshRows();
        }

        private void RefreshRows()
        {
            if (!Visible || content == null) return;
            var snapshot = context.Snapshot;
            var entries = catalog.Commands.Where(command => command.Category == domain && (domain!="OMEGA" || titanFilter=="ALL" || TitanGroup(command.Id)==titanFilter || command.Id=="omega.cancel")).ToArray();
            var blockers = entries.Select(command => workflow.Blocker(command, snapshot)).ToArray();
            string current = domain + (omega ? omega.TitanActive + omega.OmegaVisualActive : "") + titanFilter + (selected?.Id ?? "") + "|" + string.Join("|", entries.Select(entry => entry.Id)) + "|" + string.Join("|", blockers);
            if (rowStamp != current)
            {
                rowStamp = current;
                FillRows(rows, content, entries.Select((command, index) =>
                    (command.Title + (domain=="OMEGA"?(omega && omega.OmegaVisualActive && command.Phrase=="spark ability "+omega.TitanActive?"\nACTIVE":blockers[index].Length==0?"\nREADY":"\nBLOCKED: "+blockers[index]):(blockers[index].Length == 0 ? "" : "  ·  " + blockers[index])),
                    blockers[index].Length == 0 ? Ink : Muted, (Action)(() => Choose(command)))));
                for(int i=0;i<entries.Length;i++){
                    StyleTitanCard(rows[i], entries[i], blockers[i]);
                }
            }
            var suggestions = catalog.Commands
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
            selected = command;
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
            preview.text = (selected?.Format(input.text) ?? "Ask Spark") +
                (string.IsNullOrEmpty(blocker) ? "" : "\n" + blocker);
        }

        private void Execute()
        {
            if (workflow.Busy) return;
            stageHistory.Clear();
            workflow.Start(selected, input.text);
        }

        private void Build()
        {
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
                    if (!workflow.Busy) Choose(null);
                    PaintDomains();
                    RefreshOmega();
                    leftTitle.text = domain.ToUpperInvariant();
                    RefreshRows();
                    scroll.verticalNormalizedPosition = 1;
                }
                var compactButton = ButtonFor(i < 3 ? compactRow : compactRow2, item, Browse);
                var radialButton = ButtonFor(radial, item, Browse);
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
            foreach(string filter in new[]{"ALL","CORE","SCIENCE","MOTION","HOLO"})
            {
                string f=filter;
                var button=ButtonFor(titanFilters,f,()=>{titanFilter=f;rowStamp=null;PaintTitanTabs();RefreshRows();scroll.verticalNormalizedPosition=1;});
                button.GetComponentInChildren<TMP_Text>().fontSize=11;
                button.GetComponent<LayoutElement>().minHeight=36;
                titanTabs.Add(f,button);
            }
            titanFilters.gameObject.SetActive(false);
            omniRibbon=Label(safe,"GENESIS / STANDBY",12,Cyan);omniRibbon.enableWordWrapping=false;omniRibbon.overflowMode=TextOverflowModes.Ellipsis;
            var ribbonSize=omniRibbon.gameObject.AddComponent<LayoutElement>();ribbonSize.minHeight=54;ribbonSize.preferredHeight=54;ribbonSize.flexibleHeight=0;omniRibbon.gameObject.SetActive(false);
            var scrollRoot = Rect(safe, "Command browser");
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
            leftTitle = Label(stack, "COMMANDS", 12, Muted);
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

            preview = Label(safe, "Ask Spark", 15, Ink);
            preview.maxVisibleLines = 2;
            preview.overflowMode = TextOverflowModes.Ellipsis;
            preview.enableWordWrapping=true;preview.gameObject.AddComponent<LayoutElement>().preferredHeight = 42;
            input = MakeInput(safe);
            input.onValueChanged.AddListener(_ => UpdatePreview());
            input.onSubmit.AddListener(_ => Execute());
            var actions = Row(safe, 44);
            ButtonFor(actions, "Ask", () => Choose(null));
            run = ButtonFor(actions, "Send", Execute);
            pause = ButtonFor(actions, "Pause / Resume", () => workflow.TogglePause());
            stop = ButtonFor(actions, "Cancel", () => { if(domain=="OMEGA" && !workflow.Busy && omega && omega.TitanCanCancel) omega.CancelOwned(); else workflow.Cancel(); });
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
                case "omega.genesis_series": case "omega.genesis_divider": P(vh,-14,0,-8,0);Box(vh,-8,-4,7,8);P(vh,-1,0,1,0);Box(vh,1,-4,7,8);P(vh,8,0,14,0);break;
                case "omega.genesis_parallel": P(vh,-12,-9,-12,9);P(vh,12,-9,12,9);P(vh,-12,-9,12,-9);P(vh,-12,9,12,9);Box(vh,-4,-13,8,8);Box(vh,-4,5,8,8);break;
                case "omega.genesis_bridge": P(vh,0,14,14,0);P(vh,14,0,0,-14);P(vh,0,-14,-14,0);P(vh,-14,0,0,14);P(vh,-14,0,14,0);break;
                case "omega.genesis_design": Box(vh,-12,-12,24,24);P(vh,-8,0,0,8);P(vh,0,8,8,-5);break;
                case "omega.genesis_sweep": case "omega.genesis_graph": P(vh,-14,-10,14,-10);P(vh,-14,-10,-14,13);P(vh,-12,-8,-3,2);P(vh,-3,2,4,-2);P(vh,4,-2,13,12);break;
                case "omega.genesis_audit": case "omega.genesis_self_test": Ring(vh,0,0,14);P(vh,-7,0,-2,-5);P(vh,-2,-5,8,7);break;
                case "omega.genesis_history": Ring(vh,0,0,14);P(vh,0,0,0,9);P(vh,0,0,8,0);break;
                case "omega.genesis_clear": Box(vh,-8,-10,16,18);P(vh,-11,11,11,11);P(vh,-4,7,-4,-7);P(vh,4,7,4,-7);break;
                case "omega.observe_capture": Box(vh,-13,-10,26,20);Ring(vh,0,0,6);P(vh,-5,12,5,12);break;
                case "omega.observe_compare": P(vh,-14,-9,-14,12);P(vh,-14,-9,14,-9);P(vh,-9,-4,-2,7);P(vh,-2,7,6,1);P(vh,6,1,13,12);break;
                case "omega.observe_timeline": P(vh,-12,0,12,0);Ring(vh,-10,0,3);Ring(vh,0,0,3);Ring(vh,10,0,3);break;
                case "omega.observe_watch": Ring(vh,0,0,14);P(vh,0,0,0,10);P(vh,0,0,9,0);break;
                case "omega.observe_clear": Ring(vh,0,0,14);P(vh,-7,-7,7,7);P(vh,-7,7,7,-7);break;
                case "omega.mission_audit": Box(vh,-11,-14,22,28);P(vh,-6,1,-1,-5);P(vh,-1,-5,7,7);break;
                case "omega.predict_resistor": P(vh,-15,0,-9,0);P(vh,-9,0,-6,7);P(vh,-6,7,-2,-7);P(vh,-2,-7,2,7);P(vh,2,7,6,-7);P(vh,6,-7,9,0);P(vh,9,0,15,0);break;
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

}
