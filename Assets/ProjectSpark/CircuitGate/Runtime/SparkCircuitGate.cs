using UnityEngine;
using UnityEngine.UI;

namespace ProjectSpark.CircuitGate
{
    // One persistent, editor-baked overlay. No game logic is replaced.
    [DisallowMultipleComponent]
    public sealed class SparkCircuitGate : MonoBehaviour
    {
        public static SparkCircuitGate Instance { get; private set; }
        public static bool IsBlockingGameplayInput => Instance != null && (Instance.IsBusy || (Instance.coordinator != null && Instance.coordinator.IsBusy));
        public enum Phase { Idle, Closing, Covered, Confirming, Opening }
        public Phase State { get; private set; }
        public bool IsBusy => State != Phase.Idle;
        public bool IsCovered(int request) => request != 0 && request == token && State == Phase.Covered;

        [SerializeField] private bool persistAcrossScenes = true;
        [SerializeField] private RawImage visual;
        [SerializeField] private RectTransform textFrame;
        [SerializeField] private CanvasGroup textGroup;
        [SerializeField] private Text statusText, percentText;
        [SerializeField] private Material gateMaterial;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip closeCue, readyCue, openCue;
        [SerializeField] private bool playSound;
        [SerializeField, Range(.1f, 1f)] private float closeSeconds = .42f, openSeconds = .45f;
        [SerializeField, Range(.05f, .8f)] private float confirmSeconds = .26f;
        [SerializeField] private bool reducedMotion;
        public enum QualityMode { Adaptive, High, Balanced, Low }
        [SerializeField] private QualityMode qualityMode=QualityMode.Adaptive;
        [SerializeField, Range(0,1)] private float soundVolume=.65f;
        [SerializeField] private AudioClip failureCue;
        private SparkGateCoordinator coordinator;
        private float tier=1, frameAverage=.0167f, qualityTimer;
        private Rect previousSafe;
        private int lastScreenWidth,lastScreenHeight;
        private static readonly int QualityId=Shader.PropertyToID("_Quality");
        private static readonly int SafeId=Shader.PropertyToID("_SafeRect");
        public float VisualQuality => tier;
        public void SetAudio(bool enabled,float volume)
        {
            playSound=enabled;soundVolume=Mathf.Clamp01(volume);
            if (!enabled && audioSource) audioSource.Stop();
        }
        public void SetReducedMotion(bool value) { reducedMotion=value; }
        public void SetQuality(QualityMode mode) { qualityMode=mode; }
        private Material material;
        private int token;
        private float phaseElapsed, clock, progress = -1, displayedProgress = -1, cover, confirm;
        private bool preview;
        private int percentShown = int.MinValue;
        private Vector2 previousSize;
        private static readonly int CoverageId = Shader.PropertyToID("_Coverage");
        private static readonly int ClockId = Shader.PropertyToID("_Clock");
        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int AspectId = Shader.PropertyToID("_Aspect");
        private static readonly int ConfirmId = Shader.PropertyToID("_Confirm");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() { Instance = null; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[CircuitGate] Duplicate ignored. Keep only one Bootstrap instance.", this);
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }
            if (!visual || !textFrame || !textGroup || !statusText || !percentText ||
                !gateMaterial || !gateMaterial.shader || !gateMaterial.shader.isSupported)
            {
                Debug.LogError("[CircuitGate] Missing/unsupported baked bindings. Gate disabled.", this);
                gameObject.SetActive(false);
                return;
            }
            Instance = this;
            coordinator=GetComponent<SparkGateCoordinator>();
            material = new Material(gateMaterial) { name = "Spark Circuit Gate (instance)" };
            visual.material = material;
            visual.gameObject.SetActive(false);
            if (persistAcrossScenes)
            {
                if (transform.parent == null) DontDestroyOnLoad(gameObject);
                else Debug.LogWarning("[CircuitGate] Persistence requires a scene root object.", this);
            }
        }

        // Navigation owner calls this BEFORE starting its existing loading operation.
        public bool TryBegin(string status, out int request)
        {
            request = 0;
            if (!isActiveAndEnabled || !material || Instance != this || IsBusy || (coordinator != null && coordinator.IsBusy)) return false;
            token = token == int.MaxValue ? 1 : token + 1;
            request = token;
            preview = false;
            progress = displayedProgress = -1;
            percentShown = int.MinValue;
            clock = cover = phaseElapsed = confirm = 0;
            frameAverage=.0167f;qualityTimer=0;
            tier=qualityMode==QualityMode.Low ? 0f : qualityMode==QualityMode.Balanced ? .5f : 1f;
            material.SetFloat(QualityId,tier);
            statusText.text = string.IsNullOrWhiteSpace(status) ? "Preparing laboratory" : status;
            percentText.text = "";
            textGroup.alpha = 0;
            visual.gameObject.SetActive(true);
            State = Phase.Closing;
            BlockNavigation();
            Layout();
            Render();
            Play(closeCue);
            return true;
        }

        public bool Report(int request, string status, float normalizedProgress = -1)
        {
            if (request == 0 || request != token || (State != Phase.Closing && State != Phase.Covered)) return false;
            if (!string.IsNullOrWhiteSpace(status)) statusText.text = status;
            progress = float.IsNaN(normalizedProgress) || float.IsInfinity(normalizedProgress) || normalizedProgress < 0
                ? -1 : Mathf.Min(.99f,Mathf.Clamp01(normalizedProgress));
            return true;
        }

        // Call only after the actual destination has confirmed readiness.
        public bool Complete(int request, string status = "Laboratory ready")
        {
            if (!IsCovered(request)) return false;
            statusText.text = status;
            progress = displayedProgress = 1;
            percentShown = 100;
            percentText.text = "100%";
            State = Phase.Confirming;
            phaseElapsed = 0;
            Play(readyCue);
            return true;
        }

        // Caller owns displaying its error / retry UI, and keeping or restoring the old scene.
        public bool Fail(int request, string reason)
        {
            if (request == 0 || request != token || !IsBusy || State == Phase.Opening) return false;
            Debug.LogWarning("[CircuitGate] Transition cancelled: " + reason, this);
            // If cancelled during close, reopen from current coverage, do not jump to full cover.
            openingStart = cover;
            State = Phase.Opening;
            phaseElapsed = 0;
            preview = false;
            confirm = 0;
            statusText.text = "Transition cancelled";
            Play(failureCue);
            return true;
        }

        // Visual-only Play Mode demonstration. Does not start/load a scene or level.
        public void Preview()
        {
            if (TryBegin("Preview · initializing laboratory", out _)) preview = true;
        }

        public void CancelPreview()
        {
            if (preview) Fail(token, "Visual preview cancelled");
        }

        private float openingStart = 1;
        private float closeDuration => reducedMotion ? .15f : Mathf.Max(.01f, closeSeconds);
        private float openDuration => reducedMotion ? .15f : Mathf.Max(.01f, openSeconds);
        private static float Ease(float v) => Mathf.SmoothStep(0,1,Mathf.Clamp01(v));

        private UnityEngine.EventSystems.EventSystem inputOwner;
        private bool restoreNavigation;
        private void BlockNavigation()
        {
            var current=UnityEngine.EventSystems.EventSystem.current;
            if(current==inputOwner)return;
            RestoreNavigation();
            inputOwner=current;
            if(!current)return;
            restoreNavigation=current.sendNavigationEvents;
            current.sendNavigationEvents=false;
        }
        private void RestoreNavigation()
        {
            if(inputOwner && restoreNavigation)inputOwner.sendNavigationEvents=true;
            inputOwner=null;
            restoreNavigation=false;
        }

        private void Update()
        {
            if (!IsBusy || !material) return;
            BlockNavigation();
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            phaseElapsed += dt;
            UpdateQuality(dt);
            if (!reducedMotion) clock = (clock + dt) % 10000f;
            switch (State)
            {
                case Phase.Closing:
                    cover = Ease(phaseElapsed / closeDuration);
                    if (phaseElapsed >= closeDuration) { cover = 1; State = Phase.Covered; phaseElapsed = 0; }
                    break;
                case Phase.Covered:
                    if (preview)
                    {
                        float p = Mathf.Clamp01(phaseElapsed / 3.5f);
                        Report(token, p < .33f ? "Preview · initializing laboratory" :
                            p < .7f ? "Preview · preparing workspace" : "Preview · synchronizing workbench", p);
                        if (p >= 1) Complete(token, "Preview · laboratory ready");
                    }
                    break;
                case Phase.Confirming:
                    confirm = reducedMotion ? 0 : Mathf.Clamp01(phaseElapsed / Mathf.Max(.01f, confirmSeconds));
                    if (phaseElapsed >= confirmSeconds || reducedMotion)
                    {
                        confirm = 0; State = Phase.Opening; phaseElapsed = 0; openingStart = 1; Play(openCue);
                    }
                    break;
                case Phase.Opening:
                    cover = openingStart * (1-Ease(phaseElapsed/openDuration));
                    if (phaseElapsed >= openDuration) { Clear(); return; }
                    break;
            }
            if (progress < 0) displayedProgress = -1;
            else displayedProgress = Mathf.MoveTowards(Mathf.Max(0, displayedProgress), progress, dt*1.7f);
            int pInt = displayedProgress < 0 ? -1 : Mathf.RoundToInt(displayedProgress*100);
            if (pInt != percentShown)
            {
                percentShown = pInt;
                percentText.text = pInt < 0 ? "" : pInt + "%";
            }
            Layout();
            Render();
        }

        private void Layout()
        {
            Vector2 size = visual.rectTransform.rect.size;
            int sw=Screen.width,sh=Screen.height;
            Rect safe=Screen.safeArea;
            if (size.x<1 || size.y<1 || sw<1 || sh<1) return;
            if (safe.width<=0 || safe.height<=0) safe=new Rect(0,0,sw,sh);
            if (size==previousSize && safe==previousSafe && sw==lastScreenWidth && sh==lastScreenHeight) return;
            previousSize=size;previousSafe=safe;lastScreenWidth=sw;lastScreenHeight=sh;
            Vector4 rect=new Vector4(safe.x/sw,safe.y/sh,safe.width/sw,safe.height/sh);
            material.SetVector(SafeId,rect);
            Vector2 content=new Vector2(size.x*rect.z,size.y*rect.w);
            material.SetFloat(AspectId,content.x/content.y);
            textFrame.anchoredPosition=new Vector2((rect.x+rect.z*.5f-.5f)*size.x,(rect.y+rect.w*.5f-.5f)*size.y);
            textFrame.localScale=Vector3.one*Mathf.Min(content.x/1280f,content.y/720f);
        }
        private void UpdateQuality(float dt)
        {
            if (qualityMode!=QualityMode.Adaptive)
            {
                tier=qualityMode==QualityMode.Low ? 0f : qualityMode==QualityMode.Balanced ? .5f : 1f;
                material.SetFloat(QualityId,tier);return;
            }
            // Only downgrade during one transition; no frame-to-frame oscillation.
            frameAverage=Mathf.Lerp(frameAverage,dt,.08f);qualityTimer+=dt;
            if (qualityTimer<.75f) return;
            qualityTimer=0;
            if (frameAverage>.040f && tier>0) tier=Mathf.Max(0,tier-.5f);
            material.SetFloat(QualityId,tier);
        }
        private void Render()
        {
            material.SetFloat(CoverageId,cover);
            material.SetFloat(ClockId,clock);
            material.SetFloat(ProgressId,displayedProgress);
            material.SetFloat(ConfirmId,confirm);
            // Do not let labels float above partially closed gates.
            textGroup.alpha = Mathf.InverseLerp(.91f,.998f,cover);
        }
        private void Play(AudioClip clip)
        {
            if (playSound && audioSource && clip) audioSource.PlayOneShot(clip,soundVolume);
        }
        private void Clear()
        {
            RestoreNavigation();
            State = Phase.Idle;
            preview = false;
            cover = confirm = 0;
            if (textGroup) textGroup.alpha = 0;
            if (audioSource) audioSource.Stop();
            if (visual) visual.gameObject.SetActive(false);
        }
        private void OnDisable()
        {
            if (Instance == this) Clear();
        }
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (material) Destroy(material);
        }
    }
}
