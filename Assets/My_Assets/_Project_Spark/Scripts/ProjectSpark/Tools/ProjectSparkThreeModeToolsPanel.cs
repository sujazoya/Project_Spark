using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ProjectSpark.UI
{
    [DisallowMultipleComponent]
    public sealed class ProjectSparkThreeModeToolsPanel : MonoBehaviour
    {
        public enum DisplayMode { Hidden = 0, Icons = 1, Complete = 2 }

        [Header("Generated UI")]
        [SerializeField] private RectTransform drawer;
        [SerializeField] private Button modeButton;
        [SerializeField] private TMP_Text modeArrow;
        [SerializeField] private GameObject expandedHeader;
        [SerializeField] private GameObject expandedFooter;
        [SerializeField] private Button[] toolButtons = new Button[9];
        [SerializeField] private TMP_Text[] toolNames = new TMP_Text[9];
        [SerializeField] private TMP_Text[] shortcutLabels = new TMP_Text[9];
        [SerializeField] private Image[] toolBackgrounds = new Image[9];
        [SerializeField] private TMP_Text selectedToolText;

        [Header("Three Modes")]
        [SerializeField] private DisplayMode startMode = DisplayMode.Icons;
        [SerializeField, Min(48f)] private float iconsWidth = 94f;
        [SerializeField, Min(180f)] private float completeWidth = 324f;
        [SerializeField, Min(0.05f)] private float animationSeconds = 0.32f;
        [SerializeField, Min(0f)] private float rightInset = 14f;
        [SerializeField] private bool autoCollapseToIconsOnToolClick = false;

        [Header("Optional Keyboard Shortcuts")]
        [SerializeField] private bool enableKeyboardShortcuts = false;
        [SerializeField] private bool ignoreShortcutsWhenTyping = true;

        [Header("Tool Selection")]
        [SerializeField, Range(0, 8)] private int initialSelectedTool = 0;
        [SerializeField] private Color normalColor = new Color(.055f, .19f, .31f, 1f);
        [SerializeField] private Color selectedColor = new Color(.045f, .48f, .66f, 1f);

        [Header("Tool Actions — Assign Existing Gameplay Methods")]
        [SerializeField] private UnityEvent onSelect = new UnityEvent();
        [SerializeField] private UnityEvent onInspect = new UnityEvent();
        [SerializeField] private UnityEvent onMove = new UnityEvent();
        [SerializeField] private UnityEvent onRotate = new UnityEvent();
        [SerializeField] private UnityEvent onWire = new UnityEvent();
        [SerializeField] private UnityEvent onMeasure = new UnityEvent();
        [SerializeField] private UnityEvent onScan = new UnityEvent();
        [SerializeField] private UnityEvent onScreenControl = new UnityEvent();
        [SerializeField] private UnityEvent onResetScene = new UnityEvent();

        public DisplayMode CurrentMode { get; private set; }
        public RectTransform GestureVisual => drawer;
        public bool GestureNativeReady => CurrentMode!=DisplayMode.Hidden && motion==null && isActiveAndEnabled;
        public int SelectedTool { get; private set; }
        public event Action<DisplayMode> ModeChanged;
        public event Action<int> ToolSelected;

        private Coroutine motion;
        [SerializeField] private RectTransform content;
        [SerializeField] private ScrollRect scroll;
        private readonly System.Collections.Generic.Dictionary<string, Button> panels = new();
        private readonly System.Collections.Generic.Dictionary<string, Func<bool>> states = new();
        private readonly System.Collections.Generic.List<TMP_Text> panelLabels = new();
        private float nextRefresh;

        public void EnsureLayout()
        {
            if (content || !drawer) return;
            var viewport = new GameObject("UnifiedViewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            var v = (RectTransform)viewport.transform;
            v.SetParent(drawer, false);
            v.anchorMin = Vector2.zero; v.anchorMax = Vector2.one;
            v.offsetMin = new Vector2(6, 8); v.offsetMax = new Vector2(-6, -8);
            viewport.GetComponent<Image>().color = new Color(0,0,0,.01f);
            scroll = viewport.GetComponent<ScrollRect>();
            content = new GameObject("UnifiedRows", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
            content.SetParent(v,false); content.anchorMin = new Vector2(0,1); content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f,1); content.sizeDelta = Vector2.zero; content.anchoredPosition = Vector2.zero;
            var layout = content.GetComponent<VerticalLayoutGroup>(); layout.spacing = 4; layout.childControlHeight = true; layout.childControlWidth = true; layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = v; scroll.content = content; scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped;
            foreach (var button in toolButtons) if (button) { button.transform.SetParent(content,false); var e = button.GetComponent<LayoutElement>() ?? button.gameObject.AddComponent<LayoutElement>(); e.preferredHeight = 48; }
            if (expandedHeader) expandedHeader.SetActive(false);
            if (expandedFooter) expandedFooter.SetActive(false);
            if (modeButton) modeButton.transform.SetAsLastSibling();
        }

        internal void AddPanelShortcut(string label, Action activate, UnityEngine.Object owner, Func<bool> visible = null)
        {
            EnsureLayout(); if (!content || panels.ContainsKey(label)) return;
            var existing = content.Find(label);
            if (existing) { BindRow(label, existing.GetComponent<Button>(), activate, owner, visible); return; }
            var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(content,false); go.GetComponent<LayoutElement>().preferredHeight = 48;
            var image = go.GetComponent<Image>(); image.color = normalColor;
            var button = go.GetComponent<Button>(); button.targetGraphic = image;
            
            string glyph = label switch { "Wire Manager" => "WM", "Fault Inspector" => "FI", "Shop Quick Access" => "SH", "Teaching Whiteboard" => "WB", "Tutorial" => "TU", "Objectives" => "OB", "Spark Live" => "SL", _ => "SM" };
            MakeLabel(go.transform, glyph, 0, 56, false);
            var text = MakeLabel(go.transform, label, 62, 0, true); panelLabels.Add(text);
            text.gameObject.SetActive(CurrentMode == DisplayMode.Complete);
            BindRow(label,button,activate,owner,visible);
        }
        private void BindRow(string label, Button button, Action activate, UnityEngine.Object owner, Func<bool> visible)
        {
            if (!button) return;
            button.onClick.AddListener(() => { if (owner) activate?.Invoke(); });
            button.interactable = owner != null;
            panels.Add(label,button); states.Add(label,visible);
            var texts = button.GetComponentsInChildren<TMP_Text>(true);
            if (texts.Length > 1 && !panelLabels.Contains(texts[1])) panelLabels.Add(texts[1]);
        }
        public void BakeRows()
        {
            EnsureLayout();
            foreach (var name in new[] { "Wire Manager", "Fault Inspector", "Shop Quick Access", "Teaching Whiteboard", "Tutorial", "Objectives", "Spark Live", "Spark Mission" })
                if (!content.Find(name)) AddPanelShortcut(name, null, null);
            panels.Clear(); states.Clear();
        }
        private TMP_Text MakeLabel(Transform parent,string value,float left,float width,bool stretch)
        {
            var text = new GameObject("Label",typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.transform.SetParent(parent,false); var r=text.rectTransform;
            r.anchorMin=Vector2.zero; r.anchorMax=new Vector2(stretch?1:0,1); r.offsetMin=new Vector2(left,0); r.offsetMax=new Vector2(stretch?-6:left+width,0);
            text.font=selectedToolText?selectedToolText.font:TMP_Settings.defaultFontAsset; text.text=value; text.fontSize=18; text.enableAutoSizing=true; text.fontSizeMin=12; text.fontSizeMax=18; text.alignment=stretch?TextAlignmentOptions.MidlineLeft:TextAlignmentOptions.Center; text.raycastTarget=false; return text;
        }
        private void LateUpdate()
        {
            if (CurrentMode == DisplayMode.Hidden || Time.unscaledTime < nextRefresh) return; nextRefresh=Time.unscaledTime+.15f;
            foreach(var pair in panels) if(pair.Value && states[pair.Key]!=null) { var color = states[pair.Key]() ? new Color(.08f,.42f,.32f,1f) : normalColor; if (pair.Value.targetGraphic.color != color) pair.Value.targetGraphic.color=color; }
        }

        private int direction = 1;
        private bool initialized;
        private readonly UnityAction[] clickActions = new UnityAction[9];

        private static readonly string[] Names = {
            "Select", "Inspect", "Move", "Rotate", "Wire",
            "Measure", "Scan", "Screen Control", "Reset Scene"
        };

        private void Awake()
        {
            if (drawer == null) drawer = transform as RectTransform;
            if (modeButton != null) modeButton.onClick.AddListener(NextMode);
            for (int i = 0; i < 9; i++)
            {
                int index = i;
                clickActions[i] = () => ActivateTool(index);
                if (toolButtons != null && i < toolButtons.Length && toolButtons[i] != null)
                    toolButtons[i].onClick.AddListener(clickActions[i]);
            }
            SelectedTool = Mathf.Clamp(initialSelectedTool, 0, 8);
        }

        private void Start()
        {
            EnsureLayout();
            Canvas.ForceUpdateCanvases();
            initialized = true;
            SetModeImmediate(startMode == DisplayMode.Hidden ? DisplayMode.Icons : startMode);
            UpdateSelectedVisuals();
        }

        private void OnDisable()
        {
            if (motion != null) { StopCoroutine(motion); motion = null; }
            if (initialized) SetModeImmediate(CurrentMode);
        }

        private void OnDestroy()
        {
            if (modeButton != null) modeButton.onClick.RemoveListener(NextMode);
            for (int i = 0; i < 9; i++)
                if (clickActions[i] != null && toolButtons != null && i < toolButtons.Length && toolButtons[i] != null)
                    toolButtons[i].onClick.RemoveListener(clickActions[i]);
        }

        // SparkToolController owns keyboard actions. This panel handles button clicks.

        // Single tab cycles: Hidden -> Icons -> Complete -> Icons -> Hidden.
        public void NextMode()
        {
            int next = (int)CurrentMode + direction;
            if (next >= 2) { next = 2; direction = -1; }
            else if (next <= 0) { next = 0; direction = 1; }
            ChangeMode((DisplayMode)next);
        }

        public void ShowIcons() => ChangeMode(DisplayMode.Icons);
        public void ShowComplete() => ChangeMode(DisplayMode.Complete);

        internal void ShowQuickAccess()
        {
            ShowIcons();
        }
        public void HideDrawer() => ChangeMode(DisplayMode.Hidden);
        public void CycleMode() => NextMode();

        public void ChangeMode(DisplayMode mode)
        {
            if (drawer == null) return;
            ProjectSpark.AdaptiveUI.GesturePilot.SparkGestureWindow.NativeWillWrite(drawer);
            mode = (DisplayMode)Mathf.Clamp((int)mode, 0, 2);
            CurrentMode = mode;
            if (mode == DisplayMode.Hidden) direction = 1;
            else if (mode == DisplayMode.Complete) direction = -1;

            if (motion != null) { StopCoroutine(motion); motion = null; }
            // Keep labels visible throughout expansion, hiding them only at the end of collapse.
            if (mode == DisplayMode.Complete) SetExpandedElements(true);
            UpdateArrow();
            ModeChanged?.Invoke(mode);
            if (!isActiveAndEnabled || !initialized) SetModeImmediate(mode);
            else motion = StartCoroutine(AnimateTo(mode));
        }

        public void SetModeImmediate(DisplayMode mode)
        {
            if (drawer == null) return;
            ProjectSpark.AdaptiveUI.GesturePilot.SparkGestureWindow.NativeWillWrite(drawer);
            if (motion != null) { StopCoroutine(motion); motion = null; }
            CurrentMode = mode;
            if (mode == DisplayMode.Hidden) direction = 1;
            if (mode == DisplayMode.Complete) direction = -1;
            SetDrawerWidth(mode == DisplayMode.Complete ? completeWidth : iconsWidth);
            SetDrawerX(TargetX(mode));
            SetExpandedElements(mode == DisplayMode.Complete);
            UpdateArrow();
        }

        private float TargetX(DisplayMode mode) =>
            mode == DisplayMode.Hidden ? iconsWidth : -rightInset;

        private IEnumerator AnimateTo(DisplayMode target)
        {
            float fromWidth = drawer.rect.width;
            float toWidth = target == DisplayMode.Complete ? completeWidth : iconsWidth;
            float fromX = drawer.anchoredPosition.x;
            float toX = TargetX(target);
            float elapsed = 0f;
            while (elapsed < animationSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / animationSeconds);
                t = t * t * (3f - 2f * t);
                SetDrawerWidth(Mathf.Lerp(fromWidth, toWidth, t));
                SetDrawerX(Mathf.Lerp(fromX, toX, t));
                yield return null;
            }
            SetDrawerWidth(toWidth);
            SetDrawerX(toX);
            SetExpandedElements(target == DisplayMode.Complete);
            motion = null;
        }

        private void SetDrawerWidth(float value)
        {
            var rect = drawer.sizeDelta;
            rect.x = value;
            drawer.sizeDelta = rect;
        }

        private void SetDrawerX(float value)
        {
            var point = drawer.anchoredPosition;
            point.x = value;
            drawer.anchoredPosition = point;
        }

        private void SetExpandedElements(bool expanded)
        {
            foreach (var label in panelLabels) if (label) label.gameObject.SetActive(expanded);
            if (expandedHeader != null) expandedHeader.SetActive(false);
            if (expandedFooter != null) expandedFooter.SetActive(false);
            for (int i = 0; i < 9; i++)
            {
                if (toolNames != null && i < toolNames.Length && toolNames[i] != null)
                    toolNames[i].gameObject.SetActive(expanded);
                if (shortcutLabels != null && i < shortcutLabels.Length && shortcutLabels[i] != null)
                    shortcutLabels[i].gameObject.SetActive(expanded);
            }
        }

        private void UpdateArrow()
        {
            if (modeArrow != null) modeArrow.text = direction > 0 ? "<" : ">";
        }

        public void ActivateTool(int index)
        {
            if (index < 0 || index > 8) return;
            SelectedTool = index;
            UpdateSelectedVisuals();
            ToolSelected?.Invoke(index);
            switch (index)
            {
                case 0: onSelect?.Invoke(); break;
                case 1: onInspect?.Invoke(); break;
                case 2: onMove?.Invoke(); break;
                case 3: onRotate?.Invoke(); break;
                case 4: onWire?.Invoke(); break;
                case 5: onMeasure?.Invoke(); break;
                case 6: onScan?.Invoke(); break;
                case 7: onScreenControl?.Invoke(); break;
                case 8: onResetScene?.Invoke(); break;
            }
            if (autoCollapseToIconsOnToolClick && CurrentMode == DisplayMode.Complete)
                ShowIcons();
        }

        public void SelectToolVisualOnly(int index)
        {
            if (index < 0 || index > 8) return;
            SelectedTool = index;
            UpdateSelectedVisuals();
        }

        private void UpdateSelectedVisuals()
        {
            for (int i = 0; i < 9; i++)
                if (toolBackgrounds != null && i < toolBackgrounds.Length && toolBackgrounds[i] != null)
                    toolBackgrounds[i].color = i == SelectedTool ? selectedColor : normalColor;
            if (selectedToolText != null) selectedToolText.text = "ACTIVE: " + Names[SelectedTool].ToUpperInvariant();
        }
    }
}
