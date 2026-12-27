using System;
using System.Collections;
using ProjectSpark.Gameplay;
using ProjectSpark.SparkV5.Pro;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ProjectSpark.UI.VisualTeaching
{
    [DisallowMultipleComponent]
    public sealed class SparkVisualTeachingManager : MonoBehaviour
    {
        [Header("Renderers")]
        [SerializeField] private SparkWorldAnnotationRenderer worldRenderer;
        [SerializeField] private SparkSchematicRenderer schematicRenderer;
        [SerializeField] private GameObject worldOverlay;
        [SerializeField] private CanvasGroup whiteboardGroup;
        [SerializeField] private GameObject launcher;

        [Header("User Interface")]
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text goalText;
        [SerializeField] private TMP_Text stepText;
        [SerializeField] private TMP_Text instructionText;
        [SerializeField] private TMP_Text hintText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Image progressFill;
        [SerializeField] private TMP_Text pauseButtonText;

        [Header("Lesson")]
        [SerializeField] private SparkVisualLesson initialLesson;
        [SerializeField] private bool openOnStart;
        [SerializeField] private bool playLessonOnStart;
        [SerializeField] private SparkTeachingView initialView = SparkTeachingView.Both;
        [SerializeField, Range(.25f, 3f)] private float playbackSpeed = 1f;
        [Header("Callbacks")]
        public UnityEvent onLessonFinished;
        public UnityEvent onVerifiedAction;

        public event Action<int, int> StepChanged;
        public SparkTeachingView View { get; private set; }
        public bool Paused { get; private set; }
        public bool PanelOpen { get; private set; }
        public RectTransform GestureVisual => whiteboardGroup ? whiteboardGroup.transform as RectTransform : null;
        public bool GestureNativeReady => PanelOpen && View!=SparkTeachingView.WorldOnly && isActiveAndEnabled;
        public int CurrentStepIndex => currentStepIndex;
        public int StepCount => steps != null ? steps.Length : 0;

        private SparkTeachingStep[] steps = Array.Empty<SparkTeachingStep>();
        private int currentStepIndex = -1;
        private bool verifiedCurrentStep;
        private Coroutine playback;
        private string goal;
        private string lessonTitle;
        private string drawingInstruction;
        internal SparkDrawCurrentLevel LevelDrawing { get; private set; }
        private int drawingPage;
        private int drawingPageCount;
        private bool followActiveLevel;
        private float nextLevelCheck;
        private bool unavailablePresentation;

        // Read-only diagnostics for the Editor verification menu.
        public string ActiveDrawingSource => LevelDrawing ? LevelDrawing.PresentationSource : "None";
        public bool HasRenderedSchematic => schematicRenderer && schematicRenderer.HasRenderedContent;
        internal bool NativeRendererReady => schematicRenderer && schematicRenderer.IsConfigured;
        internal bool NativeWorldReady => worldRenderer && worldOverlay;
        internal bool CanAutoStartLevel => isActiveAndEnabled && !LevelDrawing && !unavailablePresentation &&
            string.IsNullOrEmpty(lessonTitle) && HasActiveGameplay();

        internal void SetLevelDrawing(SparkDrawCurrentLevel drawing, int page = 0, int count = 0)
        {
            followActiveLevel = false;
            unavailablePresentation = false;
            LevelDrawing = drawing;
            if (drawing)
            {
                steps = Array.Empty<SparkTeachingStep>();
                currentStepIndex = -1;
                verifiedCurrentStep = false;
            }
            drawingPage = page;
            drawingPageCount = count;
            UpdateUI();
        }

        private SparkEngineeringWorldV6 engineeringWorld;
        private SparkEngineeringVisualV6 activeEngineeringPage;
        private float nextTeachingSample;
        private string referenceStatus;
        private string lastSampleText;
        public int EngineeringWorldGuideCount => engineeringWorld ? engineeringWorld.ActiveGuideCount : 0;
        public int EngineeringIdleGuideCount=>engineeringWorld?engineeringWorld.IdleGuideCount:0;
        public int EngineeringLeasedGuideCount=>engineeringWorld?engineeringWorld.LeasedGuideCount:0;
        internal void AnimateDrawing() { if (schematicRenderer) schematicRenderer.StartNativeReveal(); }
        internal void SetEngineeringPage(SparkEngineeringVisualV6 page)
        {
            if(!LevelDrawing || !LevelDrawing.AuthorizationStillValid || page==null)return;
            activeEngineeringPage=page;nextTeachingSample=0f;lastSampleText=null;
            if(hintText)hintText.text=LevelDrawing.PresentationSource=="LiveNativeV10"?
                "LIVE • actual registry pairs. BOTH shows native markers; LEVEL DRAW returns to reference.":
                "Reference only • tap a completed symbol or net to isolate its guide.";
            if(View!=SparkTeachingView.WhiteboardOnly)
            {
                if(!engineeringWorld)engineeringWorld=gameObject.AddComponent<SparkEngineeringWorldV6>();
                engineeringWorld.SetPage(page);
            }
        }
        private void ClearEngineeringWorld(){activeEngineeringPage=null;lastSampleText=null;if(engineeringWorld)engineeringWorld.Clear();}
        private void RefreshTeachingSample()
        {
            if(activeEngineeringPage==null||!PanelOpen||View==SparkTeachingView.WorldOnly||!LevelDrawing)return;
            var pin=activeEngineeringPage.samplePin;
            if(!pin){if(statusText&&lastSampleText!=null)statusText.text=referenceStatus;lastSampleText=null;return;}
            bool authorized=LevelDrawing.AuthorizationStillValid&&LevelDrawing.NativeLayoutStillCurrent;
            if(!authorized){if(statusText&&statusText.text!="Native reference unavailable.")statusText.text="Native reference unavailable.";lastSampleText=null;return;}
            // Remove stale samples immediately on loss of solver evidence; numerical reads are 4 Hz PC / 2 Hz Android.
            if(!LevelDrawing.TeachingPinReadyV12(pin))
            {
                if(statusText&&(lastSampleText!=null||statusText.text=="Native reference unavailable."))statusText.text=referenceStatus;
                lastSampleText=null;return;
            }
            if(Time.unscaledTime<nextTeachingSample)return;
            nextTeachingSample=Time.unscaledTime+(Application.isMobilePlatform ? .5f : .25f);
            if(!LevelDrawing.TryReadTeachingPin(pin,out float volts,out float amps))
            {
                if(statusText)statusText.text=referenceStatus;
                lastSampleText=null;return;
            }
            string value="PIN "+SparkLevelDrawingAsset.Clip(pin.name,19)+"  •  "+volts.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)+" V / "+amps.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture)+" A";
            if(value==lastSampleText)return;
            lastSampleText=value;
            if(statusText)statusText.text=referenceStatus+"\n"+value;
        }

        private void Awake()
        {
            SetView(initialView);
            SetPanelOpen(openOnStart);
            if (whiteboardGroup)
                foreach (var button in whiteboardGroup.GetComponentsInChildren<Button>(true))
                    for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                        if (button.onClick.GetPersistentTarget(i) == this && button.onClick.GetPersistentMethodName(i) == nameof(PlayDemoLesson))
                        {
                            foreach (var label in button.GetComponentsInChildren<TMP_Text>(true))
                                if (label.text == "DEMO") label.text = "LEVEL DRAW";
                            break;
                        }
        }

        private void Start()
        {
            if (playLessonOnStart && currentStepIndex < 0 && !LevelDrawing)
            {
                if (!ShowActiveLevel())
                {
                    if (initialLesson != null) { StartLesson(initialLesson); followActiveLevel = true; }
                    else PlayIllustrativeDemoLesson();
                }
            }
            else UpdateUI();
        }

        private void OnDisable()
        {
            ClearEngineeringWorld();
            if (playback != null) { StopCoroutine(playback); playback = null; }
        }

        public void SetPanelOpen(bool isOpen)
        {
            PanelOpen = isOpen;
            if(schematicRenderer)schematicRenderer.SetPresentationVisible(isOpen && View!=SparkTeachingView.WorldOnly);
            if(engineeringWorld && (!isOpen || View == SparkTeachingView.WhiteboardOnly))engineeringWorld.Hide();
            if (whiteboardGroup != null)
            {
                bool visible = isOpen && View != SparkTeachingView.WorldOnly;
                whiteboardGroup.alpha = visible ? 1f : 0f;
                whiteboardGroup.interactable = visible;
                whiteboardGroup.blocksRaycasts = visible;
            }
            if (worldOverlay != null)
                worldOverlay.SetActive(isOpen && View != SparkTeachingView.WhiteboardOnly);
            if (launcher != null) launcher.SetActive(!isOpen || View == SparkTeachingView.WorldOnly);
        }

        public void OpenPanel() => SetPanelOpen(true);
        // Reopens whiteboard even if the previous view was world-only.
        public void OpenTeachingBoard()
        {
            if (LevelDrawing)
            {
                if (!LevelDrawing.AuthorizationStillValid)
                {
                    if (!ShowActiveLevel()) ShowLevelUnavailable("Waiting for the active level.", true);
                    return;
                }
                if (View == SparkTeachingView.WorldOnly) LevelDrawing.SwitchView(SparkTeachingView.WhiteboardOnly);
                if(LevelDrawing)LevelDrawing.RefreshLiveOnOpenV12();
                SetPanelOpen(true);
                return;
            }
            if ((followActiveLevel || unavailablePresentation || string.IsNullOrEmpty(lessonTitle) ||
                 lessonTitle == "BASIC LED CIRCUIT — DEMO") && ShowActiveLevel()) return;
            SetView(SparkTeachingView.Both);
            SetPanelOpen(true);
        }
        public void ClosePanel() => SetPanelOpen(false);
        public void TogglePanel() { if (PanelOpen) ClosePanel(); else OpenTeachingBoard(); }

        public void SetView(SparkTeachingView mode)
        {
            View = mode;
            SetPanelOpen(PanelOpen);
        }

        public void ViewBoth() => SwitchView(SparkTeachingView.Both);
        public void ViewWhiteboard() => SwitchView(SparkTeachingView.WhiteboardOnly);
        public void ViewWorld() => SwitchView(SparkTeachingView.WorldOnly);

        private void SwitchView(SparkTeachingView view)
        {
            if (!LevelDrawing) SetView(view);
            else if (!LevelDrawing.SwitchView(view) && LevelDrawing) SetStatus("No physical teaching target is available for the current objective.");
        }

        public void StartLesson(SparkVisualLesson lesson)
        {
            if (lesson == null || lesson.steps == null || lesson.steps.Length == 0)
            {
                SetStatus("No lesson steps assigned.");
                return;
            }
            initialLesson = lesson;
            lessonTitle = lesson.title;
            goal = lesson.goal;
            steps = lesson.steps;
            currentStepIndex = -1;
            LoadStep(0);
            OpenPanel();
        }

        public void NextStep()
        {
            if (LevelDrawing)
            {
                if (drawingPage + 1 < drawingPageCount) LevelDrawing.NextPage();
                return;
            }
            if (steps == null || steps.Length == 0) return;
            if (currentStepIndex >= 0 && currentStepIndex < steps.Length)
            {
                string required = steps[currentStepIndex].requiredVerifiedActionId;
                if (!string.IsNullOrWhiteSpace(required) && !verifiedCurrentStep)
                {
                    SetStatus("Complete the highlighted circuit task first.");
                    return;
                }
            }
            if (currentStepIndex + 1 >= steps.Length)
            {
                SetStatus("Lesson complete.");
                onLessonFinished?.Invoke();
                return;
            }
            LoadStep(currentStepIndex + 1);
        }

        public void PreviousStep()
        {
            if (LevelDrawing)
            {
                if (drawingPage > 0) LevelDrawing.PreviousPage();
                return;
            }
            if (currentStepIndex > 0) LoadStep(currentStepIndex - 1);
        }

        public void ReplayStep()
        {
            if (unavailablePresentation || (followActiveLevel && HasActiveGameplay())) { ShowActiveLevel(); return; }
            if (LevelDrawing)
            {
                LevelDrawing.ReplayDrawing();
                return;
            }
            if (currentStepIndex >= 0 && currentStepIndex < steps.Length)
                LoadStep(currentStepIndex);
        }

        public void ResetLesson()
        {
            if (LevelDrawing) { LevelDrawing.ShowOverview(); return; }
            if (steps != null && steps.Length > 0) LoadStep(0);
        }

        // Call ONLY after your trusted gameplay/diagnostic controller confirms
        // the action. Do not expose this method to raw unvalidated AI output.
        public bool ReportVerifiedAction(string actionId)
        {
            if (steps == null || currentStepIndex < 0 || currentStepIndex >= steps.Length) return false;
            SparkTeachingStep step = steps[currentStepIndex];
            if (string.IsNullOrWhiteSpace(step.requiredVerifiedActionId) ||
                !string.Equals(step.requiredVerifiedActionId, actionId, StringComparison.Ordinal)) return false;
            if (verifiedCurrentStep) return true;
            verifiedCurrentStep = true;
            SetStatus("Task verified. Great work!");
            onVerifiedAction?.Invoke();
            if (step.advanceWhenVerified) NextStep();
            return true;
        }

        public void Pause() { Paused = true; UpdateUI(); }
        public void Resume() { Paused = false; UpdateUI(); }
        public void TogglePause() { Paused = !Paused; UpdateUI(); }
        public void SetPlaybackSpeed(float speed) { playbackSpeed = Mathf.Clamp(speed, .25f, 3f); }

        public void ClearAnnotations()
        {
            ClearEngineeringWorld();
            StopPlayback();
            if (worldRenderer != null) worldRenderer.ClearAll();
        }

        public void ClearEverything()
        {
            SetLevelDrawing(null);
            steps = Array.Empty<SparkTeachingStep>();
            currentStepIndex = -1;
            lessonTitle = goal = drawingInstruction = null;
            verifiedCurrentStep = false;
            ClearAnnotations();
            if (schematicRenderer != null) schematicRenderer.Clear();
            SetStatus("Teaching visuals cleared.");
            UpdateUI();
        }

        // Temporary live wait is not a new lesson and must not clear controller ownership.
        internal bool HoldLiveDrawingV12(SparkDrawCurrentLevel drawing)
        {
            if(!drawing || !drawing.AuthorizationStillValid)return false;
            try
            {
                bool wasPaused=Paused;
                ClearAnnotations();
                Paused=wasPaused;
                if(schematicRenderer)schematicRenderer.Clear();
                SetLevelDrawing(drawing,0,0);
                lessonTitle="LIVE PLAYER WIRING";
                goal="Waiting for current circuit evaluation.";
                drawingInstruction="You may continue wiring. The live view updates when native evidence is current.";
                SetStatus("Updating native circuit — no stale measurements displayed.");
                SetView(SparkTeachingView.WhiteboardOnly);
                UpdateUI();
                return true;
            }
            catch(Exception error)
            {
                Debug.LogException(error,this);ClosePanel();return false;
            }
        }

        internal void ClearLevelPresentation()
        {
            ClearEverything();
            steps = Array.Empty<SparkTeachingStep>();
            currentStepIndex = -1;
            lessonTitle = null;
            goal = null;
            UpdateUI();
            ClosePanel();
        }

        public bool PresentPlanJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json) || json.Length > 65536)
            { SetStatus("Invalid drawing plan size."); return false; }
            try { return PresentValidatedPlan(JsonUtility.FromJson<SparkVisualTeachingPlan>(json)); }
            catch (Exception ex)
            {
                Debug.LogWarning("[Spark Teaching] Could not parse teaching plan: " + ex.Message, this);
                SetStatus("Teaching plan could not be read.");
                return false;
            }
        }

        public bool PresentValidatedPlan(SparkVisualTeachingPlan plan)
        {
            if (!SparkTeachingValidator.Validate(plan, out string error))
            {
                Debug.LogWarning("[Spark Teaching] Rejected visual plan: " + error, this);
                SetStatus("Drawing request rejected: " + error);
                return false;
            }
            ClearEngineeringWorld();
            followActiveLevel = false;
            unavailablePresentation = false;
            LevelDrawing = null;
            StopPlayback();
            if (worldRenderer != null) worldRenderer.ClearAll();
            if (plan.schematic != null && !schematicRenderer)
            {
                SetStatus("Whiteboard renderer is not assigned.");
                return false;
            }
            if (schematicRenderer != null) schematicRenderer.Display(plan.schematic);
            lessonTitle = plan.title ?? "AI explanation";
            goal = plan.schematic?.engineering!=null ? plan.schematic.caption : plan.explanation ?? "";
            drawingInstruction = plan.instruction;
            steps = Array.Empty<SparkTeachingStep>();
            currentStepIndex = -1;
            SetStatus(plan.status ?? "Illustrative explanation. Check actual circuit measurements in diagnostics.");
            UpdateUI();
            playback = StartCoroutine(PlayAnnotations(plan.annotations));
            SetView(SparkTeachingView.Both);
            OpenPanel();
            return true;
        }

        private void LoadStep(int index)
        {
            ClearEngineeringWorld();
            if (steps == null || index < 0 || index >= steps.Length) return;
            StopPlayback();
            if (worldRenderer != null) worldRenderer.ClearAll();
            followActiveLevel = false;
            unavailablePresentation = false;
            LevelDrawing = null;
            currentStepIndex = index;
            verifiedCurrentStep = false;
            SparkTeachingStep step = steps[index];
            if (schematicRenderer != null) schematicRenderer.Display(step.schematic);
            SetStatus(string.IsNullOrWhiteSpace(step.requiredVerifiedActionId)
                ? "Follow the guided explanation." : "Awaiting verified gameplay action.");
            UpdateUI();
            StepChanged?.Invoke(index + 1, steps.Length);
            playback = StartCoroutine(PlayAnnotations(step.annotations));
        }

        private void StopPlayback()
        {
            if (playback != null) { StopCoroutine(playback); playback = null; }
            Paused = false;
        }

        private IEnumerator PlayAnnotations(SparkVisualCommand[] commands)
        {
            if (commands == null) yield break;
            foreach (SparkVisualCommand c in commands)
            {
                if (!SparkTeachingValidator.Validate(c, out string reason))
                {
                    Debug.LogWarning("[Spark Teaching] Skipping invalid command: " + reason, this);
                    continue;
                }
                if (c.shape == SparkVisualShape.Clear)
                {
                    if (worldRenderer != null) worldRenderer.ClearAll();
                    continue;
                }
                if (c.shape == SparkVisualShape.Wait)
                {
                    yield return Delay(c.holdSeconds);
                    continue;
                }
                if (worldRenderer == null) continue;
                SparkWorldAnnotationRenderer.Annotation item = worldRenderer.Add(c);
                if (item == null) continue;
                if (c.drawSeconds <= 0f) worldRenderer.SetProgress(item, 1f);
                else
                {
                    float t = 0;
                    while (t < c.drawSeconds)
                    {
                        if (!Paused) t += Time.unscaledDeltaTime * playbackSpeed;
                        worldRenderer.SetProgress(item, Mathf.Clamp01(t / c.drawSeconds));
                        yield return null;
                    }
                    worldRenderer.SetProgress(item, 1f);
                }
                if (c.holdSeconds > 0f) yield return Delay(c.holdSeconds);
                if (!c.persistent) worldRenderer.Remove(item);
            }
            playback = null;
        }

        private IEnumerator Delay(float seconds)
        {
            float elapsed = 0;
            while (elapsed < seconds)
            {
                if (!Paused) elapsed += Time.unscaledDeltaTime * playbackSpeed;
                yield return null;
            }
        }

        private void SetStatus(string message)
        {
            referenceStatus=message;lastSampleText=null;
            if (statusText != null) statusText.text = message;
        }

        private void UpdateUI()
        {
            if (titleText != null) titleText.text = string.IsNullOrEmpty(lessonTitle) ? "SPARK AI VISUAL TEACHER" : lessonTitle;
            if (goalText != null) goalText.text = string.IsNullOrEmpty(goal) ? "Circuit explanation" : goal;
            bool valid = steps != null && currentStepIndex >= 0 && currentStepIndex < steps.Length;
            if (stepText != null) stepText.text = valid ? $"STEP {currentStepIndex + 1} / {steps.Length}" :
                LevelDrawing && drawingPageCount > 1 ? $"PAGE {drawingPage + 1} / {drawingPageCount}" : "VISUAL TEACHING";
            if (instructionText != null) instructionText.text = valid ? steps[currentStepIndex].instruction :
                LevelDrawing ? drawingInstruction ?? "" : goal;
            if (hintText != null) hintText.text = valid ? steps[currentStepIndex].hint :
                LevelDrawing && LevelDrawing.PresentationSource.StartsWith("Live",StringComparison.Ordinal) ? "LIVE registry — not an approved solution. LEVEL DRAW returns to reference." :
                LevelDrawing ? "Reference only — verify using the native controls." : "AI drawings are illustrative until verified by the circuit simulator.";
            if (progressFill != null) progressFill.fillAmount = valid ? (float)(currentStepIndex + 1) / steps.Length :
                LevelDrawing && drawingPageCount > 0 ? Mathf.Clamp01((float)(drawingPage + 1) / drawingPageCount) : 0f;
            if (pauseButtonText != null) pauseButtonText.text = Paused ? "RESUME" : "PAUSE";
        }

        // Existing serialized DEMO/LEVEL DRAW buttons call this public method.
        // Preserve UnityEvent binding; route through the authored native controller first.
        public void PlayDemoLesson()
        {
            if (!ShowActiveLevel())
                ShowLevelUnavailable("Waiting for the active level. LEVEL DRAW will use its registered drawing.", true);
        }

        internal static bool HasActiveGameplay()
        {
            foreach (var manager in FindObjectsByType<LevelGamePlayManager>(FindObjectsSortMode.None))
                if (manager.isActiveAndEnabled && (manager.ActiveLevel ||
                    (manager.LayoutLoader && manager.LayoutLoader.ActiveLayout))) return true;
            return false;
        }

        internal static bool TryGetLevelOwner(LevelGamePlayManager expected, out SparkProExecutive owner,
            out string reason, out bool retry)
        {
            owner = null; retry = false; reason = "";
            foreach (var candidate in FindObjectsByType<SparkProExecutive>(FindObjectsSortMode.None))
            {
                if (!candidate.isActiveAndEnabled || !candidate.ActiveLevelManager ||
                    !candidate.ActiveLevelManager.ActiveLevel) continue;
                if (owner) { owner = null; reason = "Active teaching context is ambiguous. Continue manually."; return false; }
                owner = candidate;
            }
            if (!owner)
            {
                reason = "Waiting for the native teaching context."; retry = true; return false;
            }
            if (expected && owner.ActiveLevelManager != expected)
            { reason = "Teaching manager does not match the active native level."; return false; }
            if (owner.ExamMode)
            { reason = "Independent examination: teaching guidance is unavailable."; return false; }
            return true;
        }

        internal void SetDrawingStatus(string message) => SetStatus(message);
        internal void ResetDrawingView() { if (schematicRenderer) schematicRenderer.ResetView(); }

        internal void ShowLevelUnavailable(string message, bool retry, bool open = true)
        {
            try { ClearEverything(); }
            catch (Exception error)
            {
                Debug.LogException(error, this);
                // Never reopen a potentially stale drawing if renderer cleanup failed.
                SetPanelOpen(false);
                return;
            }
            lessonTitle = "ACTIVE LEVEL | Teaching Whiteboard";
            goal = message;
            unavailablePresentation = true;
            followActiveLevel = retry;
            nextLevelCheck = Time.unscaledTime + .5f;
            SetStatus(message);
            SetView(SparkTeachingView.WhiteboardOnly);
            SetPanelOpen(open);
            UpdateUI();
        }

        public bool ShowActiveLevel()
        {
            // A demo may be used only when gameplay has no active level/layout.
            if (!HasActiveGameplay()) return false;
            if (!TryGetLevelOwner(null, out SparkProExecutive owner, out string reason, out bool retry))
            {
                ShowLevelUnavailable(reason, retry);
                return true;
            }
            SparkDrawCurrentLevel selected = null;
            foreach (var controller in FindObjectsByType<SparkDrawCurrentLevel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!controller.Matches(this, owner.ActiveLevelManager)) continue;
                if (selected)
                {
                    ShowLevelUnavailable("Multiple matching level drawing controllers. Open the correct native scene; no drawing selected.", false);
                    return true;
                }
                selected = controller;
            }
            if (!selected)
            {
                ShowLevelUnavailable("Native level drawing controller is not bound to this Whiteboard. Continue manually; check the V6 audit.", false);
                return true;
            }
            selected.TryShowActiveLevel();
            // Even if the native context is temporarily unavailable, never fall through to a generic demo.
            return true;
        }

        private void Update()
        {
            bool ready=PanelOpen&&LevelDrawing&&LevelDrawing.isActiveAndEnabled&&LevelDrawing.AuthorizationStillValid&&LevelDrawing.NativeLayoutStillCurrent;
            if(ready&&!Paused&&schematicRenderer)schematicRenderer.AdvanceNativeReveal(Time.unscaledDeltaTime*playbackSpeed);
            float reveal=schematicRenderer?schematicRenderer.NativeRevealProgress:1f;
            if(engineeringWorld)engineeringWorld.Tick(reveal,ready&&View!=SparkTeachingView.WhiteboardOnly,schematicRenderer?schematicRenderer.FocusedGroup:0);
            RefreshTeachingSample();
            if(activeEngineeringPage!=null&&PanelOpen&&progressFill&&schematicRenderer&&Mathf.Abs(progressFill.fillAmount-reveal)>.001f)
                progressFill.fillAmount=reveal;
            // This is also checked by the native controller; retain the guard if that component is disabled.
            if (LevelDrawing && (!LevelDrawing.isActiveAndEnabled || !LevelDrawing.AuthorizationStillValid))
            {
                ShowLevelUnavailable("Native teaching permission or context ended. Reopen when guidance is available.", false, PanelOpen);
                return;
            }
            if (Time.unscaledTime < nextLevelCheck) return;
            nextLevelCheck = Time.unscaledTime + .25f;
            if ((followActiveLevel || lessonTitle == "BASIC LED CIRCUIT — DEMO") && PanelOpen && HasActiveGameplay()) ShowActiveLevel();
        }

        // Explicit illustrative demonstration, only outside an active gameplay context.
        public void PlayIllustrativeDemoLesson()
        {
            if (HasActiveGameplay()) { ShowActiveLevel(); return; }
            SparkSchematicData diagram = new SparkSchematicData {
                caption = "DEMO (illustrative) • 9V → 220Ω → LED",
                parts = new [] {
                    new SparkSchematicPart {id="battery", kind=SparkSchematicKind.Battery, label="9V", position=new Vector2(.16f,.65f)},
                    new SparkSchematicPart {id="resistor", kind=SparkSchematicKind.Resistor, label="220Ω", position=new Vector2(.49f,.65f)},
                    new SparkSchematicPart {id="led", kind=SparkSchematicKind.LED, label="LED", position=new Vector2(.79f,.65f)}
                },
                wires = new [] {
                    new SparkSchematicWire { points=new [] {new Vector2(.23f,.65f),new Vector2(.40f,.65f)} },
                    new SparkSchematicWire { points=new [] {new Vector2(.56f,.65f),new Vector2(.71f,.65f)} },
                    new SparkSchematicWire { points=new [] {new Vector2(.87f,.65f),new Vector2(.94f,.65f),new Vector2(.94f,.33f),new Vector2(.09f,.33f),new Vector2(.09f,.65f)} }
                }
            };
            var step1 = new SparkTeachingStep {
                title="Identify parts", instruction="Identify the battery, resistor and LED on the schematic.",
                hint="This is an example drawing, not a live measurement.", schematic=diagram,
                annotations=new [] { new SparkVisualCommand {shape=SparkVisualShape.Label,
                    from=new SparkVisualPoint {normalized=new Vector2(.5f,.84f)},
                    text="First identify the source and load.", persistent=true} }
            };
            var step2 = new SparkTeachingStep {
                title="Follow the route", instruction="Trace the series connection from source through resistor to LED.",
                hint="The resistor limits current; check actual polarity in the scene.", schematic=diagram,
                annotations=new [] {
                    new SparkVisualCommand {shape=SparkVisualShape.Arrow,
                        from=new SparkVisualPoint {normalized=new Vector2(.28f,.72f)},
                        to=new SparkVisualPoint {normalized=new Vector2(.50f,.72f)}, color=Color.yellow},
                    new SparkVisualCommand {shape=SparkVisualShape.Arrow,
                        from=new SparkVisualPoint {normalized=new Vector2(.51f,.72f)},
                        to=new SparkVisualPoint {normalized=new Vector2(.75f,.72f)}, color=Color.yellow}
                }
            };
            var step3 = new SparkTeachingStep {
                title="Inspect connections", instruction="Use the game's circuit diagnostics to verify wiring and LED polarity.",
                hint="A diagram is not proof that the real scene is correctly connected.", schematic=diagram,
                annotations=new [] {new SparkVisualCommand {shape=SparkVisualShape.Label,
                    from=new SparkVisualPoint {normalized=new Vector2(.5f,.84f)},
                    text="Verify before energizing the circuit.", color=Color.yellow}}
            };
            lessonTitle = "BASIC LED CIRCUIT — DEMO";
            goal = "Learn the circuit one step at a time";
            steps = new [] {step1, step2, step3};
            LoadStep(0);
            followActiveLevel = true;
            ViewBoth();
            OpenPanel();
        }
    }
}
