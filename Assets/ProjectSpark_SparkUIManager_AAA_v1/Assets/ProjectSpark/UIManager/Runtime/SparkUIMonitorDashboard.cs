using System;
using System.Collections.Generic;
using System.Linq;
using ProjectSpark.Gameplay;
using ProjectSpark.UI;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectSpark.UIManagement
{
    /// <summary>
    /// Creates an interactive UI manager console over the supplied monitor artwork.
    /// This is an ADMIN/DEBUG dashboard; do not show it to players unless intended.
    /// Add this to a separate scene GameObject and assign the manager.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SparkUIMonitorDashboard : MonoBehaviour
    {
        [SerializeField] private SparkUIManager manager;
        [SerializeField] private Sprite monitorFrame;
        [SerializeField] private bool showOnStart = true;
        [SerializeField] private KeyCode toggleKey = KeyCode.F8;
        [SerializeField] private int dashboardSortOrder = 30000;
        [SerializeField] private bool keepConsoleOnTop = true;
        [SerializeField] private Color cyan = new Color(.05f, .83f, 1f);
        [SerializeField] private Color baseBlue = new Color(.015f, .065f, .12f, .92f);
        [SerializeField] private Color panelBlue = new Color(.025f, .10f, .16f, .94f);
        [SerializeField] private Color textWhite = new Color(.84f, .96f, 1f);
        private Canvas canvas;
        private RectTransform root;
        private RectTransform registryContent;
        private Text selectedLabel, countLabel, stackLabel, focusLabel, modalLabel, inputLabel, eventLabel, layerLabel, stateLabel;
        private string selectedId = "";
        private string filter = "All";
        private readonly List<string> events = new List<string>();
        sealed class RegistryRow {
            public Image background;
            public Text title,layer,state;
            public SparkUIPanel panel;
        }
        readonly List<RegistryRow> rowPool=new List<RegistryRow>();
        readonly List<SparkUIPanel> filtered=new List<SparkUIPanel>();
        int firstRow=-1;
        void ScrollRows(Vector2 position){RenderRows(false);}
        void RenderRows(bool force)
        {
            int extra=ProjectSpark.SparkV5.Pro.OmegaSettings.Current.overscan;
            int count=Mathf.Min(filtered.Count,Mathf.CeilToInt(247f/31)+1+extra*2);
            int first=Mathf.Clamp(Mathf.FloorToInt(registryContent.anchoredPosition.y/31)-extra,0,filtered.Count-count);
            if(!force&&firstRow==first)return;
            firstRow=first;
            while(rowPool.Count<count){
                var item=new RegistryRow();
                item.background=Box(registryContent,"Registry item",0,0,347,29,panelBlue);
                var button=item.background.gameObject.AddComponent<Button>();
                button.onClick.AddListener(()=>{if(item.panel){selectedId=item.panel.Id;Refresh();}});
                item.title=Label(item.background.transform,"",5,0,198,29,14,textWhite);
                item.layer=Label(item.background.transform,"",208,0,68,29,12,cyan);
                item.state=Label(item.background.transform,"",281,0,66,29,11,textWhite);
                rowPool.Add(item);
            }
            for(int slot=0;slot<rowPool.Count;slot++){
                var row=rowPool[slot];
                row.background.gameObject.SetActive(slot<count);
                if(slot>=count){row.panel=null;continue;}
                int i=first+slot;
                var p=row.panel=filtered[i];if(!p){row.background.gameObject.SetActive(false);continue;}
                row.background.rectTransform.anchoredPosition=new Vector2(0,-31*i);
                row.background.name="Row "+p.Id;
                row.background.color=selectedId==p.Id?new Color(.02f,.34f,.44f,1f):(i%2==0?panelBlue:baseBlue);
                row.title.text=p.DisplayName;row.layer.text=p.Layer.ToString();
                row.state.text=p.State.ToString().ToUpperInvariant();
                row.state.color=p.IsVisible?new Color(.4f,1f,.65f):textWhite;
            }
        }

        private readonly List<(SparkUIPanel panel, SparkUIPanelState state)> observedPanels =
            new List<(SparkUIPanel, SparkUIPanelState)>();
        private Font uiFont;
        private float refreshAt;
        private bool initialized;
        private bool observedConsoleVisible;
        private string registrySignature = "";
        private GameObject launcher;
        private RectTransform workshopScreen;
        private RectTransform closeBar;
        private Action locateMaster;
        private Action leaveMaster;
        private Action locateWorkshop;
        public bool IsWallMounted => canvas && canvas.renderMode == RenderMode.WorldSpace;
        // Runtime lifecycle: controls are retained and rebound, not destroyed on every transition.
        private sealed class CloseControl
        {
            public Button Button;
            public RectTransform Rect;
            public Text Label;
            public SparkUIPanel Panel;
        }
        private readonly List<CloseControl> closePool = new List<CloseControl>();
        private readonly List<SparkUIPanel> closeTargets = new List<SparkUIPanel>();
        private LevelGamePlayManager campaignLevels;
        private SparkCampaignPanel campaignPanel;
        private SparkLevelProgression campaignProgression;
        private Text campaignProgress, campaignNext;
        private Button campaignButton;
        private static SparkUIMonitorDashboard current;

        public static bool IsConsoleVisible => current && !current.IsWallMounted && current.canvas && current.canvas.gameObject.activeInHierarchy;

        internal static bool OwnsShortcut(KeyCode key) =>
            Debug.isDebugBuild && current && current.isActiveAndEnabled && current.toggleKey == key;

        private void Awake()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var __sparkUiOmegaStart = System.Diagnostics.Stopwatch.GetTimestamp();
            UnityEngine.Debug.Log("[SparkUIOmega] BEGIN SparkUIOmega/SparkUIMonitorDashboard/Awake");
            UnityEngine.Profiling.Profiler.BeginSample("SparkUIOmega/SparkUIMonitorDashboard/Awake");
            try
            {
#endif

            current = this;
            if (!manager) manager = SparkUIManager.Instance;
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!uiFont) uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            BindMonitor();
            if (manager) { manager.Changed += QueueRegistryRefresh; manager.LogEvent += OnEvent; }
            canvas.gameObject.SetActive(showOnStart);
        
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            }
            finally
            {
                UnityEngine.Profiling.Profiler.EndSample();
                var __sparkUiOmegaMs = (System.Diagnostics.Stopwatch.GetTimestamp() - __sparkUiOmegaStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                UnityEngine.Debug.Log("[SparkUIOmega] END SparkUIOmega/SparkUIMonitorDashboard/Awake elapsed_ms=" + __sparkUiOmegaMs.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
            }
#endif
}
        private void OnDestroy()
        {
            if (current == this) current = null;
            ProjectSpark.RuntimeOmega.OmegaFrameScheduler.CancelOwner(this);
            UnbindCampaign();
            if (launcher) Destroy(launcher);
            if (IsWallMounted) Destroy(canvas.gameObject);
            else if (workshopScreen) Destroy(workshopScreen.gameObject);
            if (manager) { manager.Changed -= QueueRegistryRefresh; manager.LogEvent -= OnEvent; }
        }
        private void Update()
        {
            if (Debug.isDebugBuild && SparkBenchPointer.KeyDown(toggleKey))
            {
                if (IsWallMounted) locateMaster?.Invoke();
                else SetVisible(!canvas.gameObject.activeSelf);
            }
            if (IsConsoleVisible && SparkBenchPointer.BackPressed)
            {
                ProjectSpark.Bootstrap.Bootstrap.ConsumeBack();
                SetVisible(false);
            }
            FitWorkshopScreen();
            if (Time.unscaledTime >= refreshAt)
            {
                refreshAt = Time.unscaledTime + .5f;
                if (PanelStateChanged()) Refresh();
            }
        }
        public void SetVisible(bool visible)
        {
            if (!canvas) return;
            canvas.gameObject.SetActive(IsWallMounted || visible);
            if (launcher) launcher.SetActive(!visible);
            Refresh();
        }

        public void AttachToWorkshopMonitor(Canvas workshopCanvas)
        {
            if (!workshopCanvas || launcher) return;
            workshopScreen=(RectTransform)Obj("Spark Master Monitor Screen",workshopCanvas.transform).transform;
            workshopScreen.anchorMin=Vector2.zero;
            workshopScreen.anchorMax=Vector2.one;
            workshopScreen.offsetMin=workshopScreen.offsetMax=Vector2.zero;
            root.SetParent(workshopScreen,false);
            root.anchorMin=root.anchorMax=new Vector2(.5f,.5f);
            root.pivot=new Vector2(.5f,.5f);
            root.anchoredPosition=Vector2.zero;
            root.sizeDelta=new Vector2(1672,941);
            FitWorkshopScreen();

            launcher=Obj("Spark Master Monitor Launcher",workshopCanvas.transform);
            var rect=(RectTransform)launcher.transform;
            rect.anchorMin=rect.anchorMax=new Vector2(1,1);
            rect.pivot=new Vector2(1,1);
            rect.anchoredPosition=new Vector2(-24,-22);
            rect.sizeDelta=new Vector2(252,48);
            var launcherCanvas=launcher.AddComponent<Canvas>();
            launcherCanvas.overrideSorting=true;
            launcherCanvas.sortingOrder=2100;
            launcher.AddComponent<GraphicRaycaster>();
            var input=launcher.AddComponent<Image>();
            input.color=new Color(.025f,.14f,.22f,.98f);
            var button=launcher.AddComponent<Button>();
            button.targetGraphic=input;
            button.onClick.AddListener(()=>SetVisible(true));
            var label=Obj("Monitor label",launcher.transform).AddComponent<Text>();
            label.font=uiFont;
            label.fontSize=16;
            label.fontStyle=FontStyle.Bold;
            label.alignment=TextAnchor.MiddleCenter;
            label.color=textWhite;
            label.text="MASTER MONITOR    F8";
            label.raycastTarget=false;
            label.rectTransform.anchorMin=Vector2.zero;
            label.rectTransform.anchorMax=Vector2.one;
            label.rectTransform.offsetMin=label.rectTransform.offsetMax=Vector2.zero;
            launcher.SetActive(!IsConsoleVisible);
        }
        internal void AttachToWall(Canvas surface, Action locate, Action leave, Action locateRight)
        {
            locateMaster = locate;
            leaveMaster = leave;
            locateWorkshop = locateRight;
            workshopScreen = (RectTransform)surface.transform;
            root.SetParent(workshopScreen, false);
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = surface.worldCamera;
            canvas.overrideSorting = false;
            var scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler) scaler.enabled = false;
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f);
            root.anchoredPosition3D = Vector3.zero;
            root.sizeDelta = new Vector2(1672, 941);
            FitWorkshopScreen();
            canvas.gameObject.SetActive(true);
            RelabelButton("Button CLOSE  ×", "VIEW RIGHT WALL");
            RelabelButton("Button HIDE CONSOLE  [F8]", "VIEW WORKTOP");
            CreateCloseBar();
        }

        internal void AttachCampaign(LevelGamePlayManager levels, SparkCampaignPanel panel)
        {
            UnbindCampaign();
            campaignLevels = levels;
            campaignPanel = panel;
            campaignProgression = levels ? levels.LevelProgression : null;
            if (campaignProgression)
                campaignProgression.ProgressChanged += RefreshCampaign;
            if (campaignLevels)
                campaignLevels.LevelStarted += OnCampaignLevelStarted;
            RefreshCampaign();
        }

        private void UnbindCampaign()
        {
            if (campaignProgression)
                campaignProgression.ProgressChanged -= RefreshCampaign;
            if (campaignLevels)
                campaignLevels.LevelStarted -= OnCampaignLevelStarted;
        }

        private void OnCampaignLevelStarted(SparkLevelDefinition level) => RefreshCampaign();

        private void RefreshCampaign()
        {
            campaignButton.interactable = campaignPanel && campaignLevels && campaignLevels.Campaign;
            if (!campaignButton.interactable)
                return;

            int completed = 0;
            int total = 0;
            foreach (int index in campaignLevels.GetCampaignLevelIndices())
            {
                total++;
                if (campaignProgression && campaignProgression.IsCompleted(index))
                    completed++;
            }

            int nextIndex = campaignProgression ? campaignProgression.GetFirstIncompleteLevel() :
                campaignLevels.GetFirstCampaignIndex();
            var next = campaignLevels.GetLevel(nextIndex);
            campaignProgress.text = $"{campaignLevels.Campaign.ChapterCount} chapters     /     {completed} of {total} levels complete";
            campaignNext.text = next ? $"Continue at Level {next.LevelNumber:00}  /  {next.DisplayName}" : "Campaign complete";
        }

        private void RelabelButton(string name, string caption)
        {
            var button = root.Find(name);
            if (button) button.GetComponentInChildren<Text>().text = caption;
        }

        private void ReturnToWorktop()
        {
            if (IsWallMounted) leaveMaster?.Invoke();
            else SetVisible(false);
        }

        internal void RegisterRecyclingHelp()
        {
            var notice = Obj("Recycling Help", transform);
            var noticeCanvas = notice.AddComponent<Canvas>();
            noticeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            noticeCanvas.sortingOrder = 2100;
            var scaler = notice.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            var background = Box(notice.transform, "Recycling card", 0, 0, 432, 142, new Color(.023f, .11f, .17f, .98f));
            background.raycastTarget = false;
            var rect = background.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-24, -88);
            Label(rect, "COMPONENT RECYCLING", 18, 14, 390, 28, 19, cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            Label(rect, "Select a shelf component, then use its recycle icon.", 18, 50, 390, 58, 17)
                .horizontalOverflow = HorizontalWrapMode.Wrap;
            manager.RegisterNative("recycle", "Component Recycling", SparkUILayer.Tool, "workshop", false,
                visible => notice.SetActive(visible), () => notice.activeInHierarchy);
        }

        private void CreateCloseBar()
        {
            closeBar = (RectTransform)Obj("Open Panel Close Controls", transform).transform;
            var closeCanvas = closeBar.gameObject.AddComponent<Canvas>();
            closeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            closeCanvas.sortingOrder = dashboardSortOrder - 10;
            closeBar.gameObject.AddComponent<GraphicRaycaster>();
            var scaler = closeBar.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            closeBar.anchorMin = Vector2.zero;
            closeBar.anchorMax = Vector2.one;
            closeBar.offsetMin = closeBar.offsetMax = Vector2.zero;
            UpdateCloseButtons();
        }

        private void UpdateCloseButtons()
        {
            if (!closeBar || !manager) return;
            closeTargets.Clear();
            var panels = manager.Panels;
            for (int i = 0; i < panels.Count; i++)
            {
                var candidate = panels[i];
                if (candidate && candidate.IsVisible && !candidate.AlwaysVisible)
                    closeTargets.Add(candidate);
            }
            int count = closeTargets.Count;
            bool visible = !IsConsoleVisible && count > 0;
            if (closeBar.gameObject.activeSelf != visible) closeBar.gameObject.SetActive(visible);
            if (visible)
            {
                while (closePool.Count < count)
                {
                    var item = new CloseControl();
                    item.Button = Btn(closeBar, "Close", 0, 0, 210, 41, null, false, 15);
                    item.Rect = (RectTransform)item.Button.transform;
                    item.Rect.anchorMin = item.Rect.anchorMax = new Vector2(.5f, 1f);
                    item.Rect.pivot = new Vector2(.5f, 1f);
                    item.Label = item.Button.GetComponentInChildren<Text>();
                    item.Label.horizontalOverflow = HorizontalWrapMode.Wrap;
                    item.Label.resizeTextForBestFit = true;
                    item.Label.resizeTextMinSize = 10;
                    item.Label.resizeTextMaxSize = 15;
                    item.Button.onClick.AddListener(() =>
                    {
                        var target = item.Panel;
                        if (manager && target && target.IsVisible && !target.AlwaysVisible && manager.Find(target.Id) == target)
                            manager.Close(target.Id);
                    });
                    closePool.Add(item);
                }
            }
            float width = Mathf.Min(210f, 1450f / Mathf.Max(1, count) - 8f);
            width = Mathf.Max(1f, width);
            for (int i = 0; i < closePool.Count; i++)
            {
                var item = closePool[i];
                bool active = visible && i < count;
                if (active)
                {
                    var target = closeTargets[i];
                    if (item.Panel != target) item.Button.gameObject.name = "Close " + target.Id;
                    item.Panel = target;
                    string caption = "Close " + target.DisplayName;
                    if (item.Label.text != caption) item.Label.text = caption;
                    Vector2 size = new Vector2(width, 41);
                    Vector2 position = new Vector2((i - (count - 1) * .5f) * (width + 8f), -16f);
                    if (item.Rect.sizeDelta != size) item.Rect.sizeDelta = size;
                    // Preserve label inset used by Btn even when the pooled width changes.
                    var labelRect = item.Label.rectTransform;
                    Vector2 labelSize = new Vector2(width - 10f, 41f);
                    if (labelRect.sizeDelta != labelSize) labelRect.sizeDelta = labelSize;
                    if (item.Rect.anchoredPosition != position) item.Rect.anchoredPosition = position;
                }
                else item.Panel = null;
                if (item.Button.gameObject.activeSelf != active) item.Button.gameObject.SetActive(active);
            }
        }

        private void FitWorkshopScreen()
        {
            if (!workshopScreen) return;
            Vector2 size=workshopScreen.rect.size;
            float scale=Mathf.Min(size.x/1672f,size.y/941f);
            var targetScale = new Vector3(scale, scale, 1f);
            if (root.localScale != targetScale) root.localScale = targetScale;
        }

        public void ToggleDashboard() { if (canvas) SetVisible(!canvas.gameObject.activeSelf); }
        private void OnEvent(string entry)
        {
            events.Insert(0, DateTime.Now.ToString("HH:mm:ss") + "  " + entry);
            if (events.Count > 8) events.RemoveAt(events.Count - 1);
        }

        OmegaMonitorView baked;
        List<GameObject> recording;
        int cursor;

#if UNITY_EDITOR
        public OmegaMonitorView BakeMonitor()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Bake in Edit Mode");
            uiFont=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            recording=new List<GameObject>();
            Build();
            var view=canvas.gameObject.AddComponent<OmegaMonitorView>();
            view.nodes=recording.ToArray();
            view.components=view.GetComponentsInChildren<Component>(true);
            recording=null;
            return view;
        }
#endif
        void BindMonitor()
        {
            var go=Resources.Load<GameObject>("OmegaMasterMonitor");
            var template=go?go.GetComponent<OmegaMonitorView>():null;
            if(template && template.Valid()){
                baked=Instantiate(template,transform,false);
                baked.name="Spark UI MASTER MONITOR [Generated UI]";
            }
            else Debug.LogWarning("[SparkUIOmega] Missing monitor bake. Using original structure.");
            try{
                using(new Unity.Profiling.ProfilerMarker("Omega.Monitor.Bind").Auto())Build();
                if(baked&&cursor!=baked.nodes.Length)throw new InvalidOperationException("Monitor binding count mismatch");
            } finally {baked=null;}
            initialized=true;Refresh();
        }
        T Part<T>(GameObject go) where T:Component
        {
            return baked ? go.GetComponent<T>() : go.AddComponent<T>();
        }
        private GameObject Obj(string name, Transform parent)
        {
            if(baked){
                var node=baked.nodes[cursor++];
                if(node.transform.parent!=parent)throw new InvalidOperationException("Unexpected monitor node "+name);
                return node;
            }
            var go = new GameObject(name, typeof(RectTransform));
            recording?.Add(go);
            go.transform.SetParent(parent, false); return go;
        }
        private RectTransform Place(GameObject go, float x, float y, float w, float h)
        {
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1); rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h); return rt;
        }
        private Image Box(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var o = Obj(name, parent); Place(o, x, y, w, h);
            var im = Part<Image>(o); im.color = color; return im;
        }
        private Text Label(Transform parent, string content, float x, float y, float w, float h, int size = 17, Color? color = null, TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var go = Obj("Text " + content, parent); Place(go, x, y, w, h);
            var t = Part<Text>(go); t.font = uiFont; t.text = content; t.fontSize = size; t.fontStyle = style;
            t.color = color ?? textWhite; t.alignment = align; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }
        private Button Btn(Transform parent, string caption, float x, float y, float w, float h, Action click, bool accent = false, int fontSize = 16)
        {
            var image = Box(parent, "Button " + caption, x, y, w, h, accent ? new Color(.015f, .28f, .39f, .98f) : new Color(.015f, .13f, .21f, .98f));
            var outline = Part<Outline>(image.gameObject); outline.effectColor = accent ? cyan : new Color(.04f, .52f, .67f, .95f); outline.effectDistance = new Vector2(1, -1);
            var button = Part<Button>(image.gameObject); button.targetGraphic = image;
            var c = button.colors; c.highlightedColor = new Color(.10f, .35f, .47f); c.pressedColor = new Color(.03f, .55f, .64f); button.colors = c;
            Label(image.transform, caption, 5, 0, w - 10, h, fontSize, textWhite, TextAnchor.MiddleCenter, FontStyle.Bold);
            if (click != null) button.onClick.AddListener(() => click());
            return button;
        }
        private void Header(Transform parent, string title, int x, int y, int w, int h)
        {
            Box(parent, "Panel " + title, x, y, w, h, baseBlue);
            Box(parent, "Panel Line " + title, x, y, w, 2, cyan);
            Label(parent, title, x + 12, y + 7, w - 24, 25, 17, cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
        }
        private void Tile(string title, int x, int width, out Text metric)
        {
            Box(root, title, x, 133, width, 55, panelBlue);
            Label(root, title, x + 10, 137, width - 20, 19, 13, cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            metric = Label(root, "--", x + 10, 157, width - 20, 27, 20, textWhite, TextAnchor.MiddleLeft, FontStyle.Bold);
        }
        private void Build()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var __sparkUiOmegaStart = System.Diagnostics.Stopwatch.GetTimestamp();
            UnityEngine.Debug.Log("[SparkUIOmega] BEGIN SparkUIOmega/SparkUIMonitorDashboard/Build");
            UnityEngine.Profiling.Profiler.BeginSample("SparkUIOmega/SparkUIMonitorDashboard/Build");
            try
            {
#endif

            var holder = Obj("Spark UI MASTER MONITOR [Generated UI]", transform);
            canvas = Part<Canvas>(holder); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.overrideSorting = true;
            canvas.sortingOrder = dashboardSortOrder;
            Part<GraphicRaycaster>(holder);
            var scaler = Part<CanvasScaler>(holder); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1672, 941); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = .5f;
            root = (RectTransform)holder.transform;
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;
            var frame = Box(root, "Monitor Frame", 0, 0, 1672, 941, Color.white);
            var sprite = monitorFrame ? monitorFrame : Resources.Load<Sprite>("SparkMonitorFrame");
            if (sprite) { frame.sprite = sprite; frame.type = Image.Type.Simple; frame.preserveAspect = false; }
            else frame.color = new Color(.006f, .025f, .04f, 1f);
            frame.raycastTarget = false;
            Label(root, "SPARK UI MANAGER", 530, 24, 610, 44, 37, textWhite, TextAnchor.MiddleCenter, FontStyle.Bold);
            Label(root, "CENTRAL PANEL ORCHESTRATION SYSTEM", 580, 65, 510, 22, 16, cyan, TextAnchor.MiddleCenter);
            Btn(root, "VIEW LEFT WALL", 55, 30, 150, 39, () =>
            {
                if (locateMaster == null) return;
                SetVisible(false);
                locateMaster();
            }, false, 14);
            Btn(root, "CLOSE  ×", 1450, 30, 145, 39, () => { if (IsWallMounted) locateWorkshop?.Invoke(); else SetVisible(false); }, true, 16);
            Label(root, "PROJECTSPARK  //  CONTROL CONSOLE", 243, 104, 470, 25, 14, cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            Label(root, "LIVE SYSTEM", 1370, 104, 205, 25, 14, cyan, TextAnchor.MiddleRight);

            Box(root, "Sidebar fill", 56, 99, 149, 690, new Color(.015f, .065f, .10f, .78f));
            Label(root, "⚡", 83, 110, 92, 55, 37, cyan, TextAnchor.MiddleCenter);
            Label(root, "PROJECTSPARK", 62, 156, 138, 29, 15, textWhite, TextAnchor.MiddleCenter, FontStyle.Bold);
            Label(root, "UI CONTROL", 65, 182, 135, 20, 11, cyan, TextAnchor.MiddleCenter);
            string[] nav = { "Dashboard", "Layers", "Panels", "Navigation", "Tools", "Modals", "Overlay", "Debug", "Settings" };
            for (int i = 0; i < nav.Length; i++)
            {
                string n = nav[i]; Btn(root, n, 65, 211 + i * 52, 132, 42, () => SetFilter(n), i == 0, 15);
            }
            Tile("REGISTERED PANELS", 234, 185, out countLabel);
            Tile("ACTIVE STACK", 427, 175, out stackLabel);
            Tile("FOCUS OWNER", 610, 195, out focusLabel);
            Tile("TOP MODAL", 813, 193, out modalLabel);
            Tile("GAME INPUT", 1014, 173, out inputLabel);
            Text unused; Tile("LAYOUT PROFILE", 1195, 191, out unused);
            unused.text = "Workshop";
            Tile("MANAGER", 1394, 191, out unused); unused.text = "ONLINE";

            Header(root, "PANEL REGISTRY", 234, 200, 375, 391);
            Label(root, "Select any panel to inspect and control", 246, 234, 340, 26, 14, textWhite);
            Btn(root, "ALL", 247, 266, 76, 30, () => SetFilter("All"), true, 13);
            Btn(root, "MAIN", 329, 266, 78, 30, () => SetFilter("Main"), false, 13);
            Btn(root, "TOOL", 413, 266, 78, 30, () => SetFilter("Tool"), false, 13);
            Btn(root, "MODAL", 497, 266, 96, 30, () => SetFilter("Modal"), false, 13);
            Label(root, "PANEL", 250, 302, 195, 23, 13, cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            Label(root, "LAYER", 455, 302, 72, 23, 13, cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            Label(root, "STATE", 529, 302, 64, 23, 13, cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            var reg = Obj("Registry Scroll View", root); Place(reg, 246, 329, 350, 247);
            var img = Part<Image>(reg); img.color = new Color(0, 0, 0, .04f);
            var mask = Part<RectMask2D>(reg);
            registryContent = ((RectTransform)Obj("Rows", reg.transform).transform);
            registryContent.anchorMin = new Vector2(0, 1); registryContent.anchorMax = new Vector2(1, 1);
            registryContent.pivot = new Vector2(.5f, 1); registryContent.anchoredPosition = Vector2.zero;
            registryContent.sizeDelta = new Vector2(0, 0);
            var scroll = Part<ScrollRect>(reg); scroll.content = registryContent; scroll.viewport = (RectTransform)reg.transform;
            scroll.horizontal = false; scroll.vertical = true; scroll.scrollSensitivity = 25;

            Header(root, "UI LAYER ARCHITECTURE", 620, 200, 655, 391);
            Label(root, "FRONT  /  HIGH PRIORITY", 639, 240, 300, 25, 13, cyan, TextAnchor.MiddleLeft);
            SparkUILayer[] layers = { SparkUILayer.System, SparkUILayer.Fullscreen, SparkUILayer.Modal, SparkUILayer.Popup, SparkUILayer.Overlay, SparkUILayer.Tool, SparkUILayer.Main, SparkUILayer.HUD, SparkUILayer.Background };
            for (int i = 0; i < layers.Length; i++)
            {
                SparkUILayer layer = layers[i]; int yy = 269 + i * 32;
                Box(root, "Layer color", 640, yy + 4, 10, 22, layer == SparkUILayer.Modal ? new Color(.64f, .43f, 1f) : cyan);
                Label(root, "L" + (8 - i) + "  " + layer.ToString().ToUpperInvariant(), 660, yy, 250, 31, 17, textWhite, TextAnchor.MiddleLeft, FontStyle.Bold);
                Text number = Label(root, "0 panels", 1073, yy, 177, 30, 14, cyan, TextAnchor.MiddleRight);
                layerCounts[layer] = number;
                Box(root, "separator", 640, yy + 31, 608, 1, new Color(.05f, .36f, .47f, .7f));
            }
            Label(root, "Order: higher layers render over lower layers; within a layer, focus wins.", 639, 566, 615, 20, 12, cyan);

            Header(root, "PANEL INSPECTOR", 1286, 200, 300, 391);
            selectedLabel = Label(root, "Select a panel", 1300, 238, 270, 35, 22, textWhite, TextAnchor.MiddleLeft, FontStyle.Bold);
            layerLabel = Label(root, "Layer: --", 1300, 278, 275, 30, 16, cyan);
            stateLabel = Label(root, "State: --", 1300, 308, 275, 30, 16, textWhite);
            Label(root, "OPERATIONS", 1300, 349, 275, 24, 14, cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            Btn(root, "OPEN", 1300, 380, 82, 42, () => WithSelected(p => OpenForUse(p.Id)), false, 14);
            Btn(root, "CLOSE", 1392, 380, 82, 42, () => WithSelected(p => manager.Close(p.Id)), false, 14);
            Btn(root, "TOGGLE", 1484, 380, 88, 42, () => WithSelected(p => { if(p.IsVisible) manager.Close(p.Id); else OpenForUse(p.Id); }), false, 14);
            Btn(root, "FOCUS", 1300, 433, 82, 42, () => WithSelected(p => OpenForUse(p.Id)), false, 14);
            Btn(root, "MINIMIZE", 1392, 433, 88, 42, () => WithSelected(p => manager.Minimize(p.Id)), false, 12);
            Btn(root, "BACK", 1490, 433, 82, 42, () => { if (manager) manager.Back(); }, false, 14);
            Btn(root, "CLOSE ALL MANAGED PANELS", 1300, 493, 272, 46, () => { if (manager) manager.CloseAll(true); }, true, 13);
            Label(root, "Reopen panels from the registry", 1300, 545, 274, 28, 12, cyan);

            Header(root, "CAMPAIGN", 234, 606, 440, 180);
            campaignProgress = Label(root, "", 249, 643, 405, 24, 17, cyan);
            campaignNext = Label(root, "", 249, 669, 405, 25, 16, textWhite);
            campaignNext.horizontalOverflow = HorizontalWrapMode.Wrap;
            campaignNext.resizeTextForBestFit = true;
            campaignNext.resizeTextMinSize = 12;
            campaignNext.resizeTextMaxSize = 16;
            campaignButton = Btn(root, "OPEN LEVELS", 249, 713, 405, 48,
                () => campaignPanel.OpenFromMasterPanel(ReturnToWorktop), true, 18);
            campaignButton.interactable = false;
            Header(root, "RECENT UI EVENTS", 685, 606, 590, 180);
            eventLabel = Label(root, "No activity yet", 701, 642, 558, 132, 14, textWhite, TextAnchor.UpperLeft);
            Header(root, "OPERATIONS", 1286, 606, 300, 180);
            Btn(root, "REFRESH REGISTRY", 1301, 648, 269, 42, () => { registrySignature = ""; Refresh(); }, false, 14);
            Btn(root, "HIDE CONSOLE  [F8]", 1301, 711, 269, 42, ReturnToWorktop, true, 14);
            string[] foot = { "HOME", "LAYERS", "REGISTRY", "TOOLS", "LAYOUTS", "SYSTEM" };
            for (int i = 0; i < foot.Length; i++)
            {
                var f = foot[i]; Btn(root, f, 56 + i * 256, 824, 246, 59, () => SetFilter(f == "REGISTRY" ? "All" : f == "TOOLS" ? "Tool" : f == "LAYERS" ? "All" : "All"), i == 1, 20);
            }
            if(Application.isPlaying)scroll.onValueChanged.AddListener(ScrollRows);
        
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            }
            finally
            {
                UnityEngine.Profiling.Profiler.EndSample();
                var __sparkUiOmegaMs = (System.Diagnostics.Stopwatch.GetTimestamp() - __sparkUiOmegaStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                UnityEngine.Debug.Log("[SparkUIOmega] END SparkUIOmega/SparkUIMonitorDashboard/Build elapsed_ms=" + __sparkUiOmegaMs.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
            }
#endif
}
        private readonly Dictionary<SparkUILayer, Text> layerCounts = new Dictionary<SparkUILayer, Text>();
        private void SetFilter(string next)
        {
            if (next == "Panels" || next == "Dashboard" || next == "Layers" || next == "Debug" || next == "Settings" || next == "Navigation") next = "All";
            if (next == "Tools") next = "Tool";
            if (next == "Modals") next = "Modal";
            filter = next; Refresh();
        }
        public bool OpenForUse(string id)
        {
            if (!manager || !manager.Open(id)) return false;
            if (IsWallMounted && id == "workshop") locateWorkshop?.Invoke();
            if (id != "workshop") leaveMaster?.Invoke();
            SetVisible(false);
            return true;
        }

        private void WithSelected(Action<SparkUIPanel> action)
        {
            if (!manager) return;
            var p = manager.Find(selectedId);
            if (p != null) action(p);
            Refresh();
        }
        private const string OmegaRegistryKey = "monitor.registry";
        private Func<bool> omegaRegistryStep;
        private void QueueRegistryRefresh()
        {
            if (!initialized || !manager || !root || !countLabel) return;
            // Keep actionable close controls current. Only the descriptive registry is deferred.
            UpdateCloseButtons();
            if (!isActiveAndEnabled) return;
            if (omegaRegistryStep == null) omegaRegistryStep = RunRegistryRefresh;
            if (!ProjectSpark.RuntimeOmega.OmegaFrameScheduler.TrySchedule(this, OmegaRegistryKey,
                ProjectSpark.RuntimeOmega.OmegaPriority.Interactive, omegaRegistryStep)) Refresh();
        }
        private bool RunRegistryRefresh()
        {
            RefreshCore();
            return true;
        }
        private void Refresh()
        {
            // Direct user actions must stay immediate and supersede queued display work.
            ProjectSpark.RuntimeOmega.OmegaFrameScheduler.Cancel(this, OmegaRegistryKey);
            RefreshCore();
        }
        private void RefreshCore()
        {
            if (!initialized || !manager || !root || !countLabel) return;
            observedConsoleVisible = IsConsoleVisible;
            observedPanels.Clear();
            foreach (var panel in manager.Panels)
                observedPanels.Add((panel, panel ? panel.State : SparkUIPanelState.Closed));
            UpdateCloseButtons();
            countLabel.text = manager.Panels.Count.ToString();
            stackLabel.text = manager.OpenCount.ToString(); focusLabel.text = manager.FocusedId;
            var modal = manager.Panels.LastOrDefault(p => p && p.IsVisible && (p.Layer == SparkUILayer.Modal || p.Layer == SparkUILayer.Fullscreen));
            modalLabel.text = modal ? modal.DisplayName : "None";
            inputLabel.text = manager.IsGameplayInputBlocked ? "BLOCKED" : "AVAILABLE";
            foreach (var entry in layerCounts)
                entry.Value.text = manager.Panels.Count(p => p && p.Layer == entry.Key && p.IsVisible) + " / " + manager.Panels.Count(p => p && p.Layer == entry.Key) + " active";
            var selected = manager.Find(selectedId);
            selectedLabel.text = selected ? selected.DisplayName : "Select a panel";
            layerLabel.text = selected ? "Layer: " + selected.Layer : "Layer: --";
            stateLabel.text = selected ? "State: " + selected.State : "State: --";
            eventLabel.text = events.Count > 0 ? string.Join("\n", events.Take(6).ToArray()) : "No activity yet";
            string signature = filter + "|" + selectedId + "|" + string.Join(";", manager.Panels.Where(p => p).Select(p => p.Id + ":" + p.State));
            if (signature != registrySignature) { registrySignature = signature; RebuildRows(); }
        }

        private bool PanelStateChanged()
        {
            if (!manager) return false;
            if (observedConsoleVisible != IsConsoleVisible) return true;
            var panels = manager.Panels;
            if (panels.Count != observedPanels.Count) return true;
            for (int i = 0; i < panels.Count; i++)
            {
                var panel = panels[i];
                if (observedPanels[i].panel != panel ||
                    observedPanels[i].state != (panel ? panel.State : SparkUIPanelState.Closed)) return true;
            }
            return false;
        }
        private void RebuildRows()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var __sparkUiOmegaStart = System.Diagnostics.Stopwatch.GetTimestamp();
            UnityEngine.Debug.Log("[SparkUIOmega] BEGIN SparkUIOmega/SparkUIMonitorDashboard/RebuildRows");
            UnityEngine.Profiling.Profiler.BeginSample("SparkUIOmega/SparkUIMonitorDashboard/RebuildRows");
            try
            {
#endif

            filtered.Clear();
            foreach(var p in manager.Panels){
                if(!p)continue;
                if((filter=="Main"||filter=="Tool"||filter=="Modal"||filter=="Overlay")&&!filter.Equals(p.Layer.ToString(),StringComparison.OrdinalIgnoreCase))continue;
                filtered.Add(p);
            }
            registryContent.sizeDelta=new Vector2(0,Mathf.Max(247,filtered.Count*31));
            RenderRows(true);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            }
            finally
            {
                UnityEngine.Profiling.Profiler.EndSample();
                var __sparkUiOmegaMs = (System.Diagnostics.Stopwatch.GetTimestamp() - __sparkUiOmegaStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                UnityEngine.Debug.Log("[SparkUIOmega] END SparkUIOmega/SparkUIMonitorDashboard/RebuildRows elapsed_ms=" + __sparkUiOmegaMs.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
            }
#endif
}
    }
}
