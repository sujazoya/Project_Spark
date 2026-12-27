using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ProjectSpark.SparkV5.Pro
{
    /// <summary>
    /// Self-contained responsive TextMeshPro/uGUI engineering-mode console.
    /// Uses the scene EventSystem when available; it never duplicates an existing one.
    /// State notifications mark the panel dirty; presentation work is coalesced.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SparkEngineeringControlPanel : MonoBehaviour
    {
        [SerializeField] private bool visibleAtStart = true;
        [SerializeField] private bool traceMobileCommands = true;
        private Action pendingCommand;
        private Func<bool> pendingContextValid;
        private string pendingTitle;
        private int queuedFrame;
        private bool dispatching;
        private bool refreshDirty = true;
        private int refreshNotBeforeFrame;
        private float nextRefreshTime;
        private bool traceNextRefresh;
        private int heartbeatFrame = -1;
        private int heartbeatFinalFrame = -1;
        private readonly StringBuilder logBuilder = new StringBuilder(1024);
        private const float RefreshInterval = .12f;
        private const int MaxLogEntryChars = 360;
        private TMP_Text noticeText;
        private GameObject noticeObject;
        private RectTransform noticeRect;
        private float noticeUntil;
        private string queuedNotice;
        private string activeRecoveryRoute;
        private string recoveryFailure;
        private float lastBusyNotice;
        private const float NoticeSeconds = 5f;

        // Non-modal and non-interactive. Never owns player input or electrical tools.
        private void Notice(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            queuedNotice = LimitDisplay(message, 360);
        }

        private void ClearNotice()
        {
            queuedNotice = null;
            if (noticeObject) noticeObject.SetActive(false);
        }

        private void TickNotice()
        {
            if (!noticeObject || !noticeText) return;
            if (queuedNotice != null)
            {
                noticeText.text = queuedNotice;
                queuedNotice = null;
                noticeUntil = Time.unscaledTime + NoticeSeconds;
                noticeObject.SetActive(true);
            }
            else if (noticeObject.activeSelf && Time.unscaledTime >= noticeUntil)
                noticeObject.SetActive(false);
        }

        // The existing executive is authoritative. This compatibility bridge only
        // displays its explicit synchronous rejection; silence is NOT success.
        private void ObserveRecovery(string condition, string stackTrace, LogType type)
        {
            if (string.IsNullOrEmpty(activeRecoveryRoute) || condition == null) return;
            string prefix = "[Spark Command Recovery] Failed: " + activeRecoveryRoute + " | ";
            if (condition.StartsWith(prefix, StringComparison.Ordinal))
                recoveryFailure = LimitDisplay(condition.Substring(prefix.Length), 280);
        }

        private void AskNative(string route, string question)
        {
            var executive = GetComponent<SparkProExecutive>();
            if (!executive || !executive.isActiveAndEnabled)
            {
                Notice("Sorry, Spark's command service is unavailable. You can continue manually.");
                return;
            }
            if (route == "wire.draw" || route == "wire.suggest")
            {
                long preflightStart = System.Diagnostics.Stopwatch.GetTimestamp();
                var candidate = hub.GetNexusConstructionPlan(out string reason);
                Trace("PLAN_PREFLIGHT_MS " + ElapsedMs(preflightStart) + " " + route);
                if (!candidate)
                {
                    Notice("Sorry, " + (string.IsNullOrEmpty(reason) ? "No reviewed plan is available." : reason) + " You can continue manually.");
                    return;
                }
            }
            activeRecoveryRoute = route;
            recoveryFailure = null;
            Application.logMessageReceived += ObserveRecovery;
            try
            {
                if (!executive.TryAskPlayer(question))
                {
                    Notice("Spark Live is busy or unavailable. Continue playing and retry shortly.");
                    return;
                }
                Notice(string.IsNullOrEmpty(recoveryFailure)
                    ? "Request submitted. Check Spark's status for the result. You can continue using the workshop."
                    : "Sorry, " + recoveryFailure + " You can continue manually.");
            }
            finally
            {
                Application.logMessageReceived -= ObserveRecovery;
                activeRecoveryRoute = null;
                recoveryFailure = null;
            }
        }

        private static string ElapsedMs(long start) =>
            ((System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency)
                .ToString("F2", System.Globalization.CultureInfo.InvariantCulture);

        private bool TraceEnabled => traceMobileCommands && (Application.isMobilePlatform || Debug.isDebugBuild);
        private void Trace(string stage)
        {
            if (TraceEnabled)
                Debug.Log("[SparkAIRecovery] frame=" + Time.frameCount + " " + stage, this);
        }

        private void RequestRefresh() => refreshDirty = true;

        private void ClearQueuedCommand()
        {
            pendingCommand = null;
            pendingContextValid = null;
            pendingTitle = null;
        }

        private void OnSceneChanged(Scene previous, Scene next)
        {
            ClearQueuedCommand();
            ClearNotice();
            RequestRefresh();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) { ClearQueuedCommand(); ClearNotice(); }
        }

        // No native work, TMP rebuilds or state scans execute inside the pointer event.
        private void QueueCommand(string title, Action command)
        {
            if (!isActiveAndEnabled || !expanded) return;
            if (!hub || command == null)
            {
                Notice("Sorry, this function is unavailable. Continue manually.");
                return;
            }
            if (dispatching)
            {
                Notice("Spark is processing a request. Please try again in a moment.");
                return;
            }
            // The explicit Cancel button may supersede an undispatched command.
            if (pendingCommand != null && title != "CANCEL AI")
            {
                Trace("QUEUE_BUSY " + title);
                if (Time.unscaledTime >= lastBusyNotice)
                {
                    lastBusyNotice = Time.unscaledTime + 1f;
                    Notice("Spark is processing a request. You may continue or use CANCEL AI.");
                }
                return;
            }

            try
            {
            Trace("QUEUE_CONTEXT_BEGIN " + title);
            var owner = GetComponent<SparkProExecutive>();
            var manager = owner ? owner.ActiveLevelManager : null;
            var level = manager ? manager.ActiveLevel : null;
            var layout = manager && manager.LayoutLoader ? manager.LayoutLoader.ActiveLayout : null;
            int activeScene = SceneManager.GetActiveScene().handle;
            Trace("QUEUE_CONTEXT_END " + title);
            pendingContextValid = () =>
            {
                if (SceneManager.GetActiveScene().handle != activeScene || !hub) return false;
                var liveOwner = GetComponent<SparkProExecutive>();
                var liveManager = liveOwner ? liveOwner.ActiveLevelManager : null;
                var liveLevel = liveManager ? liveManager.ActiveLevel : null;
                var liveLayout = liveManager && liveManager.LayoutLoader ? liveManager.LayoutLoader.ActiveLayout : null;
                return ReferenceEquals(owner, liveOwner) && ReferenceEquals(manager, liveManager) &&
                    ReferenceEquals(level, liveLevel) && ReferenceEquals(layout, liveLayout);
            };
            pendingCommand = command;
            pendingTitle = title;
            queuedFrame = Time.frameCount;
            Trace("COMMAND_QUEUED " + title);
            }
            catch (Exception ex)
            {
                ClearQueuedCommand();
                Notice("Sorry, Spark could not prepare this request. Try again or continue manually.");
                Debug.LogError("[SparkAIRecovery] QUEUE_EXCEPTION " + title + " " + ex, this);
            }
        }

        private void LateUpdate()
        {
            TickNotice();
            if (pendingCommand != null && Time.frameCount > queuedFrame)
                DispatchQueuedCommand();

            if (refreshDirty && expanded && Time.frameCount >= refreshNotBeforeFrame &&
                Time.unscaledTime >= nextRefreshTime)
            {
                refreshDirty = false;
                nextRefreshTime = Time.unscaledTime + RefreshInterval;
                bool traced = traceNextRefresh;
                traceNextRefresh = false;
                if (traced) Trace("PANEL_REFRESH_BEGIN");
                try
                {
                    Refresh(traced);
                    if (traced) Trace("PANEL_REFRESH_END");
                }
                catch (Exception ex)
                {
                    Debug.LogError("[SparkAIRecovery] PANEL_REFRESH_EXCEPTION " + ex, this);
                    Notice("Sorry, Spark could not refresh its status. Gameplay can continue; use STATUS to retry.");
                }

            }

            if (heartbeatFrame >= 0 && Time.frameCount >= heartbeatFrame)
            {
                heartbeatFrame = -1;
                Trace("NEXT_FRAME_ALIVE");
            }
            if (heartbeatFinalFrame >= 0 && Time.frameCount >= heartbeatFinalFrame)
            {
                heartbeatFinalFrame = -1;
                Trace("15_FRAMES_ALIVE");
            }
        }

        private void DispatchQueuedCommand()
        {
            Action command = pendingCommand;
            Func<bool> stillCurrent = pendingContextValid;
            string title = pendingTitle;
            ClearQueuedCommand();
            dispatching = true;
            var tracedHub = hub;
            bool traced = TraceEnabled;
            bool traceEntered = false;
            try
            {
                Trace("DISPATCH_CONTEXT_BEGIN " + title);
                if (!hub || !expanded || stillCurrent == null || !stillCurrent())
                {
                    Trace("COMMAND_DROPPED_CONTEXT_CHANGED " + title);
                    Notice("Sorry, the level or workshop changed. Please try again in the current level.");
                    return;
                }
                Trace("DISPATCH_CONTEXT_END " + title);
                if (traced) { tracedHub.BeginUiCommandTrace(); traceEntered = true; }
                Trace("COMMAND_BEGIN " + title);
                long started = System.Diagnostics.Stopwatch.GetTimestamp();
                try { command(); }
                finally { Trace("COMMAND_DURATION_MS " + ElapsedMs(started) + " " + title); }
                Trace("COMMAND_END " + title);
            }
            catch (Exception ex)
            {
                // Never pretend a partially dispatched electrical action rolled back.
                Notice("Sorry, this action could not finish. Check Spark's native status; use CANCEL AI if necessary. Confirmed wiring is retained unless native tools report otherwise.");
                Debug.LogError("[SparkAIRecovery] COMMAND_EXCEPTION " + title + " " + ex +
                    "; inspect native state; use existing Cancel AI if needed.", this);
            }
            finally
            {
                dispatching = false;
                if (traceEntered && tracedHub)
                {
                    try { tracedHub.EndUiCommandTrace(); }
                    catch (Exception ex) { Debug.LogError("[SparkAIRecovery] TRACE_CLEANUP_EXCEPTION " + ex, this); }
                }
                RequestRefresh();
                traceNextRefresh = traced;
                refreshNotBeforeFrame = Time.frameCount + 1;
                nextRefreshTime = 0f;
                heartbeatFrame = Time.frameCount + 1;
                heartbeatFinalFrame = Time.frameCount + 15;
            }
        }

        private SparkEngineeringControlHub hub;
        private GameObject canvasObject;
        private GameObject panelObject;
        public GameObject GestureCardVisual => panelObject;
        public static event Action<SparkEngineeringControlPanel> GestureVisualReady;
        private TMP_Text stateText;
        private TMP_Text logText;
        private Button manualButton;
        private Button assistedButton;
        private Button autoButton;
        private TMP_Text toggleCaption;
        private Canvas overlayCanvas;
        private float lastScaleFactor;
        private static event Action MonitorCollapseRequested;

        public static void CollapseForMonitor() => MonitorCollapseRequested?.Invoke();
        private void CollapseForInspection() => SetExpanded(false);
        private RectTransform screenArea;
        private RectTransform workspaceTab, workspacePanel;
        private Rect lastSafeArea;
        private Vector2Int lastScreenSize;
        private readonly Color textColor = new Color(.85f, .95f, 1f, 1f);
        private readonly Color mutedColor = new Color(.53f, .70f, .80f, 1f);
        private readonly Color accentColor = new Color(.02f, .74f, .94f, 1f);
        private readonly Color panelColor = new Color(.025f, .065f, .10f, .96f);
        private bool expanded, boardWorkspace, expandedBeforeBoard;
        public bool IsExpanded => expanded;
        public event Action<bool> VisibilityChanged;

        public void SetExpanded(bool value)
        {
            if (expanded == value) return;
            expanded = value;
            if (panelObject) panelObject.SetActive(value);
            UpdateToggleCaption();
            if (value) RequestRefresh();
            else ClearQueuedCommand();
            VisibilityChanged?.Invoke(value);
        }

        public void SetBoardWorkspace(bool enabled)
        {
            if (boardWorkspace == enabled) return;
            boardWorkspace = enabled;
            if (enabled) expandedBeforeBoard = expanded;
            ApplyWorkspacePosition();
            SetExpanded(!enabled && expandedBeforeBoard);
        }

        private void UpdateToggleCaption()
        {
            if (toggleCaption && toggleCaption.text != "AD") toggleCaption.text = "AD";
        }

        private void ApplyWorkspacePosition()
        {
            // All sizing is in safe-area canvas units, not physical pixels.
            float scaleFactor = overlayCanvas ? Mathf.Max(.01f, overlayCanvas.scaleFactor) : 1f;
            Rect safe = Screen.safeArea;
            float width = safe.width / scaleFactor;
            float height = safe.height / scaleFactor;
            if (width <= 0 || height <= 0) return;
            float top = boardWorkspace ? 60f : 125f;
            // Avoid an off-screen drawer on short or narrow displays.
            top = Mathf.Min(top, Mathf.Max(0f, height - 70f));
            float fit = Mathf.Clamp01(Mathf.Min((width - 32f) / 404f, (height - top - 12f) / 505f));
            fit = Mathf.Max(.01f, fit);
            if (noticeRect)
            {
                float noticeScale = Mathf.Max(.01f, Mathf.Min(1f, (width - 24f) / 560f, (height - 32f) / 112f));
                noticeRect.localScale = new Vector3(noticeScale, noticeScale, 1f);
            }
            if (workspaceTab)
            {
                workspaceTab.anchoredPosition = new Vector2(16f, -top);
                workspaceTab.localScale = new Vector3(fit, fit, 1f);
            }
            if (workspacePanel)
            {
                ProjectSpark.AdaptiveUI.GesturePilot.SparkGestureWindow.NativeWillWrite(workspacePanel);
                workspacePanel.anchoredPosition = new Vector2(16f, -top - 50f * fit);
                workspacePanel.localScale = new Vector3(fit, fit, 1f);
            }
        }

        private void Awake()
        {
            hub = GetComponent<SparkEngineeringControlHub>();
            expanded = visibleAtStart && !Application.isMobilePlatform;
        }

        private void OnEnable()
        {
            if (!hub) hub = GetComponent<SparkEngineeringControlHub>();
            if (hub) hub.StateChanged += RequestRefresh;
            SceneManager.activeSceneChanged += OnSceneChanged;
            if (canvasObject) canvasObject.SetActive(true);
            RequestRefresh();
            Canvas.preWillRenderCanvases += ApplySafeArea;
            MonitorCollapseRequested += CollapseForInspection;
        }

        private void Start()
        {
            Build();
            RequestRefresh();
        }

        private void OnDisable()
        {
            if (hub) hub.StateChanged -= RequestRefresh;
            SceneManager.activeSceneChanged -= OnSceneChanged;
            ClearQueuedCommand();
            ClearNotice();
            if (canvasObject) canvasObject.SetActive(false);
            Canvas.preWillRenderCanvases -= ApplySafeArea;
            MonitorCollapseRequested -= CollapseForInspection;
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= ObserveRecovery;
            if (canvasObject) Destroy(canvasObject);
        }

        private static RectTransform Rect(GameObject owner, Transform parent,
            Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            owner.transform.SetParent(parent, false);
            RectTransform r = owner.GetComponent<RectTransform>();
            if (!r) r = owner.AddComponent<RectTransform>();
            r.anchorMin = min;
            r.anchorMax = max;
            r.pivot = pivot;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            return r;
        }

        private static GameObject UI(string name) => new GameObject(name, typeof(RectTransform));

        private TMP_Text Label(Transform parent, string name, string value, float size,
            Vector2 pos, Vector2 dimension, Color color, FontStyles style = FontStyles.Normal)
        {
            GameObject go = UI(name);
            Rect(go, parent, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), pos, dimension);
            TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
            t.text = value;
            t.fontSize = size;
            t.color = color;
            t.fontStyle = style;
            t.alignment = TextAlignmentOptions.TopLeft;
            t.textWrappingMode = TMPro.TextWrappingModes.Normal;
            t.raycastTarget = false;
            return t;
        }

        private Button MakeButton(Transform parent, string title, float x, float y, float width,
            Action command, bool secondary = false)
        {
            GameObject go = UI(title.Replace(" ", "") + "Button");
            Rect(go, parent, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(x, y), new Vector2(width, 33f));
            Image background = go.AddComponent<Image>();
            background.color = secondary ? new Color(.11f, .19f, .26f, .97f) :
                new Color(.04f, .34f, .44f, .98f);
            Button b = go.AddComponent<Button>();
            b.targetGraphic = background;
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f);
            colors.pressedColor = new Color(.65f, .80f, .90f, 1f);
            b.colors = colors;
            b.onClick.AddListener(() => QueueCommand(title, command));
            var caption = Label(go.transform, "Label", title, 13f,
                new Vector2(8f, -7f), new Vector2(width - 12, 25), textColor, FontStyles.Bold);
            caption.alignment = TextAlignmentOptions.Center;
            return b;
        }

        private void Build()
        {
            if (canvasObject || !hub) return;
            canvasObject = new GameObject("SparkEngineeringV14_Overlay", typeof(RectTransform),
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>();
            overlayCanvas = canvas;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 145;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
            canvasRect.anchorMin = Vector2.zero;
            canvasRect.anchorMax = Vector2.one;
            canvasRect.offsetMin = Vector2.zero;
            canvasRect.offsetMax = Vector2.zero;
            screenArea = Rect(UI("SafeArea"), canvasObject.transform, Vector2.zero, Vector2.one,
                new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            ApplySafeArea();

            GameObject toggle = UI("SparkEngineering_Toggle");
            workspaceTab = Rect(toggle, screenArea, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(16, -125), new Vector2(72, 44));
            Image toggleImage = toggle.AddComponent<Image>();
            toggleImage.color = new Color(.07f, .25f, .32f, .97f);
            Button tb = toggle.AddComponent<Button>();
            tb.targetGraphic = toggleImage;
            tb.onClick.AddListener(() => SetExpanded(!expanded));
            toggleCaption = Label(toggle.transform, "Label", "AD", 19f,
                new Vector2(6, -5), new Vector2(60, 34), textColor, FontStyles.Bold);
            toggleCaption.alignment = TextAlignmentOptions.Center;
            UpdateToggleCaption();

            panelObject = UI("SparkEngineering_ControlPanel");
            workspacePanel = Rect(panelObject, screenArea, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(0, 1), new Vector2(16, -167), new Vector2(404, 455));
            Image panelBackground = panelObject.AddComponent<Image>();
            panelBackground.color = panelColor;
            Label(panelObject.transform, "Header", "SUPER AI  •  AUTO DRAW", 19f,
                new Vector2(15, -13), new Vector2(370, 30), accentColor, FontStyles.Bold);
            Label(panelObject.transform, "ModeLabel", "OPERATING MODE", 12f,
                new Vector2(15, -51), new Vector2(370, 20), mutedColor);
            manualButton = MakeButton(panelObject.transform, "MANUAL", 14, -75, 120,
                () => Notice(hub.SelectMode(SparkEngineeringControlHub.OperatingMode.Manual)), true);
            assistedButton = MakeButton(panelObject.transform, "ASSISTED", 143, -75, 120,
                () => Notice(hub.SelectMode(SparkEngineeringControlHub.OperatingMode.Assisted)), true);
            autoButton = MakeButton(panelObject.transform, "AUTO AI", 272, -75, 118,
                () => Notice(hub.SelectMode(SparkEngineeringControlHub.OperatingMode.Auto)), true);
            stateText = Label(panelObject.transform, "RuntimeStatus", "Status", 13f,
                new Vector2(15, -118), new Vector2(374, 92), textColor);
            MakeButton(panelObject.transform, "PREVIEW", 14, -216, 120,
                () => Notice(hub.Preview()), true);
            MakeButton(panelObject.transform, "SUGGEST", 143, -216, 120,
                () => AskNative("wire.suggest", "spark suggest next wire"), true);
            MakeButton(panelObject.transform, "APPROVE ONE", 272, -216, 118,
                () => AskNative("wire.approve", "spark approve suggested wire"));
            MakeButton(panelObject.transform, "DRAW LEVEL", 14, -257, 120,
                () => AskNative("wire.draw", "draw current level"));
            MakeButton(panelObject.transform, "PAUSE", 143, -257, 120,
                () => Notice(hub.Pause()), true);
            MakeButton(panelObject.transform, "RESUME", 272, -257, 118,
                () => Notice(hub.Resume()), true);
            MakeButton(panelObject.transform, "CANCEL AI", 14, -298, 120,
                () => Notice(hub.CancelAutomation()), true);
            MakeButton(panelObject.transform, "EXPLAIN", 143, -298, 120,
                () => Notice(hub.ExplainConstruction()), true);
            MakeButton(panelObject.transform, "STATUS", 272, -298, 118,
                () => RequestRefresh(), true);
            Label(panelObject.transform, "LogCaption", "LAST VERIFIED ACTIONS / SAFETY LOG", 12f,
                new Vector2(15, -345), new Vector2(375, 18), accentColor);
            logText = Label(panelObject.transform, "ActionLog", "No actions yet", 12f,
                new Vector2(15, -371), new Vector2(374, 76), mutedColor);
            stateText.richText = false;
            logText.richText = false;
            stateText.overflowMode = TextOverflowModes.Truncate;
            logText.overflowMode = TextOverflowModes.Truncate;
            // Reuse one popup for the lifetime of the existing canvas.
            noticeObject = UI("SparkCommandNotice");
            noticeRect = Rect(noticeObject, screenArea, new Vector2(.5f, 0), new Vector2(.5f, 0),
                new Vector2(.5f, 0), new Vector2(0, 24), new Vector2(560, 112));
            var noticeBackground = noticeObject.AddComponent<Image>();
            noticeBackground.color = new Color(.025f, .09f, .13f, .96f);
            noticeBackground.raycastTarget = false;
            noticeText = Label(noticeObject.transform, "Message", "", 17f,
                new Vector2(14, -10), new Vector2(532, 92), textColor);
            noticeText.richText = false;
            noticeText.overflowMode = TextOverflowModes.Truncate;
            noticeObject.SetActive(false);
            ApplyWorkspacePosition();
            panelObject.SetActive(expanded);
            EnsureEventSystem();
            GestureVisualReady?.Invoke(this);
        }

        private void EnsureEventSystem()
        {
            if (EventSystem.current) return;
            GameObject go = new GameObject("SparkEngineering_UI_EventSystem");
            go.AddComponent<EventSystem>();
            Type module = Type.GetType(
                "UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (module != null && typeof(BaseInputModule).IsAssignableFrom(module))
                go.AddComponent(module);
            else
                go.AddComponent<StandaloneInputModule>();
            go.transform.SetParent(canvasObject.transform, false);
        }

        private void Refresh(bool traced)
        {
            if (!expanded || !hub || !stateText || !logText) return;
            if (traced) Trace("PANEL_STATUS_BEGIN");
            string status = LimitDisplay(hub.ConstructionStatus() +
                "\nSuggested: " + hub.PendingStep, 800);
            if (traced) Trace("PANEL_STATUS_END");
            if (traced) Trace("PANEL_TEXT_BEGIN");
            if (stateText.text != status) stateText.text = status;
            var history = hub.RecentMessages;
            logBuilder.Clear();
            for (int i = Math.Max(0, history.Count - 3); i < history.Count; i++)
            {
                if (logBuilder.Length > 0) logBuilder.Append('\n');
                logBuilder.Append("• ").Append(LimitDisplay(history[i], MaxLogEntryChars));
            }
            string log = logBuilder.Length == 0 ? "No engineering actions yet." : logBuilder.ToString();
            if (logText.text != log) logText.text = log;
            Highlight(manualButton, hub.Mode == SparkEngineeringControlHub.OperatingMode.Manual);
            Highlight(assistedButton, hub.Mode == SparkEngineeringControlHub.OperatingMode.Assisted);
            Highlight(autoButton, hub.Mode == SparkEngineeringControlHub.OperatingMode.Auto);
            if (traced) Trace("PANEL_TEXT_END");
        }

        private static string LimitDisplay(string value, int max)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            return value.Length > max ? value.Substring(0, max - 1) + "…" : value;
        }

        private void ApplySafeArea()
        {
            if (!screenArea || Screen.width <= 0 || Screen.height <= 0) return;
            var safe = Screen.safeArea;
            var size = new Vector2Int(Screen.width, Screen.height);
            float scaleFactor = overlayCanvas ? overlayCanvas.scaleFactor : 1f;
            if (lastScreenSize == size && lastSafeArea == safe && lastScaleFactor == scaleFactor) return;
            lastScaleFactor = scaleFactor;
            lastScreenSize = size;
            lastSafeArea = safe;
            screenArea.anchorMin = new Vector2(safe.xMin / size.x, safe.yMin / size.y);
            screenArea.anchorMax = new Vector2(safe.xMax / size.x, safe.yMax / size.y);
            ApplyWorkspacePosition();
        }

        private void Highlight(Button b, bool active)
        {
            if (!b) return;
            Image image = b.GetComponent<Image>();
            Color color = active ? accentColor : new Color(.11f, .19f, .26f, .97f);
            if (image && image.color != color) image.color = color;
        }
    }
}
