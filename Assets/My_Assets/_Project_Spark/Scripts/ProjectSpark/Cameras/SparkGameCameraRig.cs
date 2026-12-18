using System;
using System.Collections.Generic;
using UnityEngine.InputSystem.Controls;
using AAAUI.VFX;
using ProjectSpark.Gameplay;
using ProjectSpark.HolographicViewer;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ProjectSpark.Cameras
{
    [RequireComponent(typeof(Camera),typeof(CinemachineBrain))]
    [DefaultExecutionOrder(9500)]
    public sealed class SparkGameCameraRig : MonoBehaviour
    {
        [SerializeField] private CinemachineCamera[] views;
        [SerializeField] private Transform room;
        [SerializeField] private HolographicViewerCamera legacyViewer;
        private Camera output;
#if UNITY_EDITOR || (UNITY_ANDROID && !UNITY_EDITOR)
        private int cameraTouchA, cameraTouchB;
        private Vector2 cameraTouchCenter, cameraTouchSpan;
        private Vector2Int cameraTouchViewport;
#endif
        private CinemachineBrain brain;
        private SparkLevelLayoutLoader loader;
        private Vector3 initialPosition;
        private Quaternion initialRotation;
        private bool initialOrthographic;
        private float initialFov,initialNear,initialFar,initialSize;
        private int activeIndex;
        private bool ownsCamera,legacyWasEnabled,sharedOverride;
        private SparkLevelLayout overrideLayout;
        private RectTransform wallDisplay;
        private CinemachineCamera wallCamera;
        private WallViewState wallState;
        // Wall inspection is independent of the normal orbit/drag camera.
        private const float WallBaseFov = 42f, WallFitMargin = 1.26f, WallMaxZoom = 3f;
        private float wallZoom = 1f, wallZoomGoal = 1f;
        private Vector2 wallPan, wallPanGoal;
        private int wallFingerA = -1, wallFingerB = -1;
        private bool wallFingerAAllowed, wallFingerBAllowed, wallPairReady, wallTouchBlocked, wallMousePan;
        private Vector2 wallLastCenter, wallLastMouse;
        private float wallLastSpan;
        private Vector2Int wallInputViewport;
        private EventSystem wallEvents;
        private PointerEventData wallPointer;
        private readonly List<RaycastResult> wallHits = new();
        private const OutputChannels WallChannel = OutputChannels.Channel10;
        private OutputChannels levelChannel;
        private CinemachineBrain.UpdateMethods levelUpdate;
        private CinemachineBrain.BrainUpdateMethods levelBlendUpdate;
        private CinemachineBlendDefinition levelBlend;
        private CinemachineBrain.LensModeOverrideSettings levelLens;
        private bool levelBrainEnabled, levelIgnoreTimeScale;

        private bool HasSharedViews => views != null && views.Length == ViewNames.Length &&
            System.Array.TrueForAll(views, view => view != null);
        private bool UsesAnotherChannel => brain && brain.enabled && brain.ChannelMask != OutputChannels.Channel14;
        private float yaw,pitch,distance;
        private Vector2 pan,goalPan,lastPointer;
        private float goalYaw,goalPitch,goalDistance;
        // Independent precision-view motion: overview zoom/pan/orbit are retained unchanged.
        private Transform precisionTarget;
        private Vector3 precisionDirection;
        private float precisionYaw, precisionPitch, precisionDistance;
        private float precisionGoalYaw, precisionGoalPitch, precisionGoalDistance;
        private Vector2 precisionPan, precisionGoalPan;
        private bool returningFromPrecision;

        public bool IsPrecisionView => ownsCamera && !wallCamera && precisionTarget &&
            precisionTarget.gameObject.activeInHierarchy;
        public float PrecisionDistance => precisionDistance;
        private enum Drag{None,Orbit,Pan}
        private Drag drag;

        private static readonly string[] ViewNames={"Play Station","Worktop","Detail","Shelf","Showcase"};
        private const float ViewHudWidth=650f;
        private const float ViewHudHeight=76f;
        private static readonly Vector3[] RoomEyes={
            new(0,2.85f,5.70f),new(0,4.65f,4.10f),new(0,2.72f,2.90f),
            new(-.35f,2.55f,2.55f),new(-5.90f,3.70f,5.75f)
        };
        private static readonly Vector3[] RoomTargets={
            new(0,1.48f,.30f),new(0,1.34f,.25f),new(.0f,1.44f,.52f),
            new(0,2.05f,-2.10f),new(.38f,1.62f,-.55f)
        };
        private static readonly float[] FieldsOfView={53,55,39,43,59};
        public bool OwnsCamera=>ownsCamera;
        public int SelectedView=>activeIndex;
        public RectTransform ActiveWallDisplay => wallDisplay;
        public SparkLevelLayout ActiveLayout => loader ? loader.ActiveLayout : null;
        public bool ViewControlsVisible { get; set; } = true;
        public event Action WallDisplayChanged;

        private struct WallViewState
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public bool Orthographic, BrainEnabled, IgnoreTimeScale, LegacyEnabled;
            public float FieldOfView, Size, Near, Far;
            public OutputChannels Channel;
            public CinemachineBrain.UpdateMethods Update;
            public CinemachineBrain.BrainUpdateMethods BlendUpdate;
            public CinemachineBlendDefinition Blend;
            public CinemachineBrain.LensModeOverrideSettings Lens;
        }

        private void Awake()
        {
            output=GetComponent<Camera>();
            brain=GetComponent<CinemachineBrain>();
            initialPosition=transform.position;initialRotation=transform.rotation;
            initialOrthographic=output.orthographic;initialFov=output.fieldOfView;
            initialNear=output.nearClipPlane;initialFar=output.farClipPlane;initialSize=output.orthographicSize;
            if(!legacyViewer)legacyViewer=GetComponent<HolographicViewerCamera>();
            legacyWasEnabled=legacyViewer&&legacyViewer.enabled;
            if(legacyViewer)legacyViewer.BindNativeOwner(this);
            loader=FindFirstObjectByType<SparkLevelLayoutLoader>();
            if (loader)
            {
                loader.LayoutLoaded += OnLayoutLoaded;
                loader.LayoutUnloaded += OnLayoutUnloaded;
            }
        }

        private bool HasLegacyLevelCamera()
        {
            var layout=loader?loader.ActiveLayout:null;
            return layout && (layout.TryGetComponent<SparkEquipmentWorkbenchView>(out _) ||
                layout.TryGetComponent<SparkLevel84ArenaView>(out _) ||
                layout.TryGetComponent<SparkLevel85ArenaView>(out _) ||
                layout.TryGetComponent<SparkLevel86ArenaView>(out _));
        }

        private bool DedicatedCameraActive() =>
            sharedOverride || HasLegacyLevelCamera() || UsesAnotherChannel;

        private void LateUpdate()
        {
            if (wallCamera) { UpdateWallMotion(); return; }
            if(sharedOverride&&loader&&loader.ActiveLayout!=overrideLayout)
            {
                sharedOverride=false;
                overrideLayout=null;
            }
            if (!sharedOverride && DedicatedCameraActive())
            {
                ReleaseCamera();
                return;
            }
            if(!ownsCamera)
            {
                if (!HasSharedViews) return;
                TakeCamera();
            }
            // Keep the Inspector selection link current even when a different feature
            // temporarily disabled the legacy observer. Do not move during wire drawing.
            Transform selected=legacyViewer?legacyViewer.ReadRigSelection():null;
            if(SignalWireBuilder.AnyWireDrawing)return;
            // Consult modal/input state only when the focus target actually changes.
            if(!ReferenceEquals(precisionTarget,selected))
            {
                bool blocked=ProjectSpark.CircuitGate.SparkCircuitGate.IsBlockingGameplayInput ||
                    ProjectSpark.UIManagement.SparkUIMonitorDashboard.IsConsoleVisible ||
                    (ProjectSpark.UIManagement.SparkUIManager.Instance &&
                     ProjectSpark.UIManagement.SparkUIManager.Instance.IsGameplayInputBlocked);
                if(!blocked)UpdatePrecisionTarget(selected);
            }
            float dt=Mathf.Min(Time.unscaledDeltaTime,.045f);
            float blend=1-Mathf.Exp(-17*dt);
            yaw=Mathf.Lerp(yaw,goalYaw,blend);
            pitch=Mathf.Lerp(pitch,goalPitch,blend);
            distance=Mathf.Lerp(distance,goalDistance,blend);
            pan=Vector2.Lerp(pan,goalPan,blend);
            if(IsPrecisionView)ApplyPrecision(blend);
            else
            {
                if(precisionTarget || !ReferenceEquals(precisionTarget,null))ClearPrecision(true);
                Apply(activeIndex,yaw,pitch,distance,pan,returningFromPrecision?blend:1f);
            }
            brain.ManualUpdate(Time.frameCount,dt);
        }

        private void TakeCamera()
        {
            ownsCamera=true;
            legacyWasEnabled=legacyViewer&&legacyViewer.enabled;
            if(legacyViewer)
            {
                legacyViewer.BindNativeOwner(this);
                // Enabled as a read-only selection observer, not a second camera driver.
                legacyViewer.enabled=true;
            }
            brain.ChannelMask=OutputChannels.Channel14;
            brain.UpdateMethod=CinemachineBrain.UpdateMethods.ManualUpdate;
            brain.BlendUpdateMethod=CinemachineBrain.BrainUpdateMethods.LateUpdate;
            brain.IgnoreTimeScale=true;
            brain.DefaultBlend=new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Custom,.52f)
                {CustomCurve=AnimationCurve.EaseInOut(0,0,1,1)};
            brain.LensModeOverride=new CinemachineBrain.LensModeOverrideSettings
                {Enabled=true,DefaultMode=LensSettings.OverrideModes.Perspective};
            for(int i=0;i<views.Length;i++)
            {
                views[i].OutputChannel=OutputChannels.Channel14;
                views[i].Priority=i==activeIndex?100:10;
                Apply(i,0,0,1,Vector2.zero);
            }
            ResetMotion();
            brain.enabled=true;
            brain.ResetState();
        }

        private void ReleaseCamera()
        {
            if(!ownsCamera)return;
            ownsCamera=false;drag=Drag.None;
            ClearPrecision(false);
            if (UsesAnotherChannel)
            {
                // A dedicated Cinemachine channel must retain exclusive ownership.
                if(legacyViewer)legacyViewer.enabled=false;
                return;
            }
            if (HasLegacyLevelCamera())
            {
                brain.enabled = false;
                if (legacyViewer) legacyViewer.enabled = false;
                return;
            }
            if(brain)brain.enabled=false;
            if(legacyViewer)legacyViewer.enabled=legacyWasEnabled;
            transform.SetPositionAndRotation(initialPosition,initialRotation);
            output.orthographic=initialOrthographic;output.orthographicSize=initialSize;
            output.fieldOfView=initialFov;output.nearClipPlane=initialNear;output.farClipPlane=initialFar;
        }

        public void SelectView(int index)
        {
            if (SignalWireBuilder.AnyWireDrawing || !HasSharedViews || index < 0 || index >= views.Length) return;
            EndWallView(true);
            if(!ownsCamera)
            {
                if (!DedicatedCameraActive()) return;
                levelBrainEnabled = brain.enabled;
                levelChannel = brain.ChannelMask;
                levelUpdate = brain.UpdateMethod;
                levelBlendUpdate = brain.BlendUpdateMethod;
                levelBlend = brain.DefaultBlend;
                levelLens = brain.LensModeOverride;
                levelIgnoreTimeScale = brain.IgnoreTimeScale;
                sharedOverride=true;
                overrideLayout=loader?loader.ActiveLayout:null;
                TakeCamera();
            }
            // Choosing a room preset is an explicit return to overview, without deselecting.
            if(legacyViewer)legacyViewer.FocusPrimary();
            ClearPrecision(false);
            views[activeIndex].Priority=10;
            activeIndex=index;
            ResetMotion();
            Apply(activeIndex,0,0,1,Vector2.zero);
            views[activeIndex].Priority=100;
            views[activeIndex].Prioritize();
        }

        public void FocusWallDisplay(RectTransform display, CinemachineCamera view)
        {
            if (!display || !view || !output || !brain || SignalWireBuilder.AnyWireDrawing || wallCamera == view) return;
            if (!wallCamera)
            {
                wallState = new WallViewState
                {
                    Position = transform.position, Rotation = transform.rotation,
                    Orthographic = output.orthographic, Size = output.orthographicSize,
                    FieldOfView = output.fieldOfView, Near = output.nearClipPlane, Far = output.farClipPlane,
                    BrainEnabled = brain.enabled, IgnoreTimeScale = brain.IgnoreTimeScale,
                    LegacyEnabled = legacyViewer && legacyViewer.enabled, Channel = brain.ChannelMask,
                    Update = brain.UpdateMethod, BlendUpdate = brain.BlendUpdateMethod,
                    Blend = brain.DefaultBlend, Lens = brain.LensModeOverride
                };
                if (legacyViewer) legacyViewer.enabled = false;
                brain.ChannelMask = WallChannel;
                brain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;
                brain.BlendUpdateMethod = CinemachineBrain.BrainUpdateMethods.LateUpdate;
                brain.IgnoreTimeScale = true;
                brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, .35f);
                brain.LensModeOverride = new CinemachineBrain.LensModeOverrideSettings
                    { Enabled = true, DefaultMode = LensSettings.OverrideModes.Perspective };
            }
            else
            {
                wallCamera.enabled = false;
            }
            wallDisplay = display;
            wallCamera = view;
            wallCamera.OutputChannel = WallChannel;
            wallCamera.Priority = 100;
            ResetWallInspectionState();
            RefreshWallFraming();
            wallCamera.enabled = true;
            wallCamera.Prioritize();
            brain.enabled = true;
            drag = Drag.None;
            WallDisplayChanged?.Invoke();
        }

        public void LeaveWallDisplay(Transform display)
        {
            if (wallDisplay == display && !SignalWireBuilder.AnyWireDrawing) EndWallView(true);
        }

        public void RefreshWallFraming()
        {
            if (!wallDisplay || !wallCamera || !output) return;
            wallPanGoal = ClampWallPan(wallPanGoal, wallZoomGoal);
            wallPan = ClampWallPan(wallPan, wallZoom);
            ApplyWallInspection();
        }

        private void WallDimensions(out float width, out float height, out float fitHeight, out float aspect)
        {
            var bounds = wallDisplay.rect.size;
            height = Mathf.Max(.001f, bounds.y * Mathf.Abs(wallDisplay.lossyScale.y));
            width = Mathf.Max(.001f, bounds.x * Mathf.Abs(wallDisplay.lossyScale.x));
            aspect = Mathf.Max(.1f, output.aspect);
            fitHeight = Mathf.Max(height, width / aspect) * WallFitMargin;
        }

        private Vector2 ClampWallPan(Vector2 value, float zoom)
        {
            if (!wallDisplay || !output) return Vector2.zero;
            WallDimensions(out float w, out float h, out float fit, out float aspect);
            float visible = fit / Mathf.Clamp(zoom, 1f, WallMaxZoom);
            float x = Mathf.Max(0f, (w - visible * aspect) * .5f);
            float y = Mathf.Max(0f, (h - visible) * .5f);
            return new Vector2(Mathf.Clamp(value.x, -x, x), Mathf.Clamp(value.y, -y, y));
        }

        private void ApplyWallInspection()
        {
            if (!wallDisplay || !wallCamera || !output) return;
            WallDimensions(out _, out _, out float fit, out _);
            float tangent = Mathf.Tan(WallBaseFov * .5f * Mathf.Deg2Rad);
            float distanceToScreen = fit * .5f / tangent;
            Vector3 forward = wallDisplay.forward;
            Vector3 center = wallDisplay.TransformPoint(wallDisplay.rect.center);
            Vector3 offset = wallDisplay.right * wallPan.x + wallDisplay.up * wallPan.y;
            wallCamera.transform.SetPositionAndRotation(center + offset - forward * distanceToScreen,
                Quaternion.LookRotation(forward, wallDisplay.up));
            var lens = LensSettings.Default;
            lens.ModeOverride = LensSettings.OverrideModes.Perspective;
            lens.FieldOfView = 2f * Mathf.Atan(tangent / wallZoom) * Mathf.Rad2Deg;
            lens.NearClipPlane = .12f;
            lens.FarClipPlane = wallState.Far;
            wallCamera.Lens = lens;
        }

        private bool CanAdjustWall => isActiveAndEnabled && wallCamera && wallDisplay && output &&
            Application.isFocused && !SignalWireBuilder.AnyWireDrawing;

        private static bool WallFinite(Vector2 v) => !float.IsNaN(v.x) && !float.IsInfinity(v.x) &&
            !float.IsNaN(v.y) && !float.IsInfinity(v.y);

        public void ZoomWallStep(float steps)
        {
            if (!CanAdjustWall || float.IsNaN(steps) || float.IsInfinity(steps)) return;
            SetWallZoom(wallZoomGoal * Mathf.Exp(.18f * Mathf.Clamp(steps, -4f, 4f)));
        }

        public void FitWallMonitor()
        {
            if (!CanAdjustWall) return;
            wallPanGoal = Vector2.zero;
            SetWallZoom(WallFitMargin);
        }

        public void ResetWallZoom()
        {
            if (!CanAdjustWall) return;
            wallPanGoal = Vector2.zero;
            SetWallZoom(1f);
        }

        private void SetWallZoom(float zoom)
        {
            wallZoomGoal = Mathf.Clamp(zoom, 1f, WallMaxZoom);
            wallPanGoal = ClampWallPan(wallPanGoal, wallZoomGoal);
        }

        // Also used by the dedicated UI drag pad; delta is in physical screen pixels.
        public void PanWallPixels(Vector2 delta)
        {
            if (!CanAdjustWall || !WallFinite(delta)) return;
            WallDimensions(out _, out _, out float fit, out float aspect);
            float visible = fit / wallZoomGoal;
            float px = Mathf.Max(1f, output.pixelWidth), py = Mathf.Max(1f, output.pixelHeight);
            wallPanGoal = ClampWallPan(wallPanGoal - new Vector2(delta.x * visible * aspect / px,
                delta.y * visible / py), wallZoomGoal);
        }

        private void UpdateWallMotion()
        {
            if (!CanAdjustWall) return;
            if (wallZoom == wallZoomGoal && wallPan == wallPanGoal) return;
            float blend = 1f - Mathf.Exp(-17f * Mathf.Min(Time.unscaledDeltaTime, .05f));
            wallZoom = Mathf.Lerp(wallZoom, wallZoomGoal, blend);
            if (Mathf.Abs(wallZoom - wallZoomGoal) < .0005f) wallZoom = wallZoomGoal;
            wallPan = ClampWallPan(Vector2.Lerp(wallPan, wallPanGoal, blend), wallZoom);
            if ((wallPan - wallPanGoal).sqrMagnitude < .0000001f && wallZoom == wallZoomGoal)
                wallPan = wallPanGoal;
            ApplyWallInspection();
        }

        private void ResetWallInspectionState()
        {
            wallZoom = wallZoomGoal = 1f;
            wallPan = wallPanGoal = Vector2.zero;
            ResetWallGesture();
        }

        private void ResetWallGesture()
        {
            wallFingerA = wallFingerB = -1;
            wallFingerAAllowed = wallFingerBAllowed = wallPairReady = wallMousePan = false;
            wallTouchBlocked = false;
            wallLastSpan = 0f;
        }

        // Direct gestures start only on an unobstructed, non-interactive graphic of this monitor.
        // Buttons, scroll views, text fields and modal overlays keep their normal input ownership.
        private bool WallGestureAllowed(Vector2 screenPoint)
        {
            if (!CanAdjustWall || !WallFinite(screenPoint) ||
                !RectTransformUtility.RectangleContainsScreenPoint(wallDisplay, screenPoint, output)) return false;
            var events = EventSystem.current;
            if (!events) return false;
            if (wallEvents != events || wallPointer == null)
            {
                wallEvents = events;
                wallPointer = new PointerEventData(events);
            }
            wallPointer.Reset();
            wallPointer.position = screenPoint;
            events.RaycastAll(wallPointer, wallHits);
            bool allowed = false;
            if (wallHits.Count > 0)
            {
                var hit = wallHits[0];
                var go = hit.gameObject;
                allowed = go && hit.module is UnityEngine.UI.GraphicRaycaster &&
                    (go.transform == wallDisplay || go.transform.IsChildOf(wallDisplay)) &&
                    !ExecuteEvents.GetEventHandler<IPointerClickHandler>(go) &&
                    !ExecuteEvents.GetEventHandler<IPointerDownHandler>(go) &&
                    !ExecuteEvents.GetEventHandler<IPointerUpHandler>(go) &&
                    !ExecuteEvents.GetEventHandler<IDragHandler>(go) &&
                    !ExecuteEvents.GetEventHandler<IScrollHandler>(go) &&
                    !go.GetComponentInParent<UnityEngine.UI.Selectable>();
            }
            wallHits.Clear();
            return allowed;
        }

        private void UpdateWallInput()
        {
            if (ProjectSpark.CircuitGate.SparkCircuitGate.IsBlockingGameplayInput || !CanAdjustWall) { ResetWallGesture(); return; }
            var viewport = new Vector2Int(Screen.width, Screen.height);
            if (viewport != wallInputViewport)
            {
                ResetWallGesture();
                wallInputViewport = viewport;
            }
            var touchscreen = Touchscreen.current;
            TouchControl a = null, b = null;
            int count = 0;
            if (touchscreen != null)
            {
                var touches = touchscreen.touches;
                for (int i = 0; i < touches.Count; i++)
                {
                    var touch = touches[i];
                    if (!touch.press.isPressed) continue;
                    if (count == 0) a = touch;
                    else if (count == 1) b = touch;
                    count++;
                }
            }
            if (count > 0)
            {
                wallMousePan = false;
                if (count > 2) { wallTouchBlocked = true; wallPairReady = false; return; }
                if (wallTouchBlocked) return;
                int idA = a.touchId.ReadValue(), idB = b == null ? -1 : b.touchId.ReadValue();
                Vector2 pA = a.position.ReadValue(), pB = b == null ? Vector2.zero : b.position.ReadValue();
                bool allowA = idA == wallFingerA ? wallFingerAAllowed : idA == wallFingerB ? wallFingerBAllowed :
                    a.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Began && WallGestureAllowed(pA);
                bool allowB = b != null && (idB == wallFingerB ? wallFingerBAllowed : idB == wallFingerA ? wallFingerAAllowed :
                    b.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Began && WallGestureAllowed(pB));
                bool samePair = wallPairReady && idA == wallFingerA && idB == wallFingerB;
                wallFingerA = idA; wallFingerB = idB;
                wallFingerAAllowed = allowA; wallFingerBAllowed = allowB;
                if (count != 2 || !allowA || !allowB)
                {
                    wallPairReady = false;
                    if (count == 2) wallTouchBlocked = true;
                    return;
                }
                Vector2 center = (pA + pB) * .5f;
                float span = Vector2.Distance(pA, pB);
                if (samePair && span > 12f && wallLastSpan > 12f)
                {
                    SetWallZoom(wallZoomGoal * Mathf.Clamp(span / wallLastSpan, .8f, 1.25f));
                    PanWallPixels(center - wallLastCenter);
                }
                wallPairReady = true;
                wallLastCenter = center;
                wallLastSpan = span;
                return;
            }
            wallFingerA = wallFingerB = -1;
            wallFingerAAllowed = wallFingerBAllowed = wallPairReady = wallTouchBlocked = false;
            var mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 p = mouse.position.ReadValue();
            if (!mouse.middleButton.isPressed) wallMousePan = false;
            if (mouse.middleButton.wasPressedThisFrame) wallMousePan = WallGestureAllowed(p);
            if (wallMousePan && !mouse.middleButton.wasPressedThisFrame) PanWallPixels(p - wallLastMouse);
            wallLastMouse = p;
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > .001f && WallGestureAllowed(p))
                ZoomWallStep(Mathf.Clamp(Mathf.Abs(scroll) > 8f ? scroll / 120f : scroll, -3f, 3f));
        }

        private void OnLayoutLoaded(SparkLevelLayout layout)
        {
            EndWallView(false);
            ClearPrecision(false);
        }
        private void OnLayoutUnloaded()
        {
            EndWallView(false);
            ClearPrecision(false);
        }

        private void EndWallView(bool restorePose)
        {
            if (!wallCamera) return;
            wallCamera.enabled = false;
            wallCamera = null;
            wallDisplay = null;
            ResetWallInspectionState();
            wallHits.Clear();
            if (brain && brain.ChannelMask == WallChannel)
            {
                brain.ChannelMask = wallState.Channel;
                brain.UpdateMethod = wallState.Update;
                brain.BlendUpdateMethod = wallState.BlendUpdate;
                brain.DefaultBlend = wallState.Blend;
                brain.LensModeOverride = wallState.Lens;
                brain.IgnoreTimeScale = wallState.IgnoreTimeScale;
                brain.enabled = wallState.BrainEnabled;
                if (brain.enabled) brain.ResetState();
                if (restorePose)
                {
                    if (legacyViewer) legacyViewer.enabled = wallState.LegacyEnabled;
                    transform.SetPositionAndRotation(wallState.Position, wallState.Rotation);
                    output.orthographic = wallState.Orthographic;
                    output.orthographicSize = wallState.Size;
                    output.fieldOfView = wallState.FieldOfView;
                    output.nearClipPlane = wallState.Near;
                    output.farClipPlane = wallState.Far;
                }
            }
            if(legacyViewer && ownsCamera && brain && brain.ChannelMask==OutputChannels.Channel14)
                legacyViewer.enabled=true;
            WallDisplayChanged?.Invoke();
        }

        public void ZoomStep(float steps)
        {
            if (wallCamera) { ZoomWallStep(steps); return; }
            if(!ownsCamera||SignalWireBuilder.AnyWireDrawing||float.IsNaN(steps)||float.IsInfinity(steps))return;
            if(IsPrecisionView && legacyViewer)
                precisionGoalDistance=Mathf.Clamp(precisionGoalDistance*Mathf.Pow(1f-legacyViewer.NativeZoomFraction,
                    Mathf.Clamp(steps,-8f,8f)),legacyViewer.NativeMinDistance,legacyViewer.NativeMaxDistance);
            else
                goalDistance=Mathf.Clamp(goalDistance*Mathf.Exp(-.14f*steps),.52f,1.4f);
        }

        private void ResetMotion()
        {
            yaw=pitch=goalYaw=goalPitch=0;
            distance=goalDistance=1;
            pan=goalPan=Vector2.zero;
            drag=Drag.None;
        }

        private void Update()
        {
            if (wallCamera) { UpdateWallInput(); return; }
            if(!ownsCamera&& !DedicatedCameraActive())return;
            if(ownsCamera&&brain.ChannelMask!=OutputChannels.Channel14)return;
            if (ProjectSpark.CircuitGate.SparkCircuitGate.IsBlockingGameplayInput || !Application.isFocused || SignalWireBuilder.AnyWireDrawing || ProjectSpark.UIManagement.SparkUIMonitorDashboard.IsConsoleVisible)
            {
#if UNITY_EDITOR || (UNITY_ANDROID && !UNITY_EDITOR)
                cameraTouchA = cameraTouchB = 0;
#endif
                drag=Drag.None;goalYaw=yaw;goalPitch=pitch;goalDistance=distance;goalPan=pan;
                precisionGoalYaw=precisionYaw;precisionGoalPitch=precisionPitch;
                precisionGoalDistance=precisionDistance;precisionGoalPan=precisionPan;
                return;
            }
            var keyboard=Keyboard.current;
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            bool textEntryFocused = selected &&
                (selected.GetComponentInParent<UnityEngine.UI.InputField>() || selected.GetComponentInParent<TMPro.TMP_InputField>());
            if(keyboard!=null&&!textEntryFocused)
            {
                if(keyboard.digit1Key.wasPressedThisFrame||keyboard.numpad1Key.wasPressedThisFrame)SelectView(0);
                if(keyboard.digit2Key.wasPressedThisFrame||keyboard.numpad2Key.wasPressedThisFrame)SelectView(1);
                if(keyboard.digit3Key.wasPressedThisFrame||keyboard.numpad3Key.wasPressedThisFrame)SelectView(2);
                if(keyboard.digit4Key.wasPressedThisFrame||keyboard.numpad4Key.wasPressedThisFrame)SelectView(3);
                if(keyboard.digit5Key.wasPressedThisFrame||keyboard.numpad5Key.wasPressedThisFrame)SelectView(4);
            }
#if UNITY_EDITOR
            if (SparkBenchPointer.UsingTouch)
            {
                drag = Drag.None;
                UpdateTouchCamera();
                return;
            }
            cameraTouchA = cameraTouchB = 0;
            if (!SparkBenchPointer.MouseInputAllowed) { drag = Drag.None; return; }
            var mouse=Mouse.current;
            if(mouse==null)return;
            bool overUI=SparkBenchPointer.IsOverUI();
            Vector2 pointer=mouse.position.ReadValue();
            if (IsPointerOverViewControls(pointer))
                overUI=true;
            if(drag==Drag.Orbit&&!mouse.rightButton.isPressed||drag==Drag.Pan&&!mouse.middleButton.isPressed)
                drag=Drag.None;
            if(drag==Drag.None&&!overUI&&(mouse.rightButton.wasPressedThisFrame||mouse.middleButton.wasPressedThisFrame))
            {
                drag=mouse.rightButton.wasPressedThisFrame?Drag.Orbit:Drag.Pan;
                lastPointer=pointer;
            }
            Vector2 delta=pointer-lastPointer;
            lastPointer=pointer;
            if(drag==Drag.Orbit)
            {
                OrbitStep(delta.x*.17f*SparkBenchPointer.EditorOrbitSensitivity,
                    -delta.y*.15f*SparkBenchPointer.EditorOrbitSensitivity);
            }
            else if(drag==Drag.Pan)
                PanStep(delta,SparkBenchPointer.EditorPanSensitivity);
            if(!overUI)
            {
                float raw=mouse.scroll.ReadValue().y;
                ZoomStep(Mathf.Clamp(Mathf.Abs(raw)>8?raw/120:raw,-3,3)*SparkBenchPointer.EditorZoomSensitivity);
            }
#elif UNITY_ANDROID && !UNITY_EDITOR
            UpdateTouchCamera();
#else
            var mouse=Mouse.current;
            if(mouse==null)return;
            bool overUI=EventSystem.current!=null&&EventSystem.current.IsPointerOverGameObject();
            Vector2 pointer=mouse.position.ReadValue();
            if (IsPointerOverViewControls(pointer))
                overUI=true;
            if(drag==Drag.Orbit&&!mouse.rightButton.isPressed||drag==Drag.Pan&&!mouse.middleButton.isPressed)
                drag=Drag.None;
            if(drag==Drag.None&&!overUI&&(mouse.rightButton.wasPressedThisFrame||mouse.middleButton.wasPressedThisFrame))
            {
                drag=mouse.rightButton.wasPressedThisFrame?Drag.Orbit:Drag.Pan;
                lastPointer=pointer;
            }
            Vector2 delta=pointer-lastPointer;
            lastPointer=pointer;
            if(drag==Drag.Orbit)
            {
                OrbitStep(delta.x*.17f,-delta.y*.15f);
            }
            else if(drag==Drag.Pan)
                PanStep(delta,1f);
            if(!overUI)
            {
                float raw=mouse.scroll.ReadValue().y;
                ZoomStep(Mathf.Clamp(Mathf.Abs(raw)>8?raw/120:raw,-3,3));
            }
#endif
        }

#if UNITY_EDITOR
        private void UpdateTouchCamera()
        {
            if (!SparkBenchPointer.TryGetCameraPair(out int firstId, out int secondId, out var first, out var second) ||
                IsPointerOverViewControls(first) || IsPointerOverViewControls(second))
            {
                cameraTouchA = cameraTouchB = 0;
                return;
            }
            Vector2 center = (first + second) * .5f;
            Vector2 span = second - first;
            var viewport = new Vector2Int(Screen.width, Screen.height);
            if (cameraTouchA == firstId && cameraTouchB == secondId && cameraTouchViewport == viewport)
            {
                float scale = 720f / Mathf.Max(1, Mathf.Min(viewport.x, viewport.y));
                Vector2 delta = (center - cameraTouchCenter) * scale;
                PanStep(delta,SparkBenchPointer.EditorPanSensitivity);
                if (span.sqrMagnitude > 64f && cameraTouchSpan.sqrMagnitude > 64f)
                {
                    ZoomStep(Mathf.Clamp(Mathf.Log(span.magnitude / cameraTouchSpan.magnitude) * 9f * SparkBenchPointer.EditorZoomSensitivity, -2f, 2f));
                    OrbitStep(Vector2.SignedAngle(cameraTouchSpan,span)*SparkBenchPointer.EditorOrbitSensitivity,0f);
                }
            }
            cameraTouchA = firstId;
            cameraTouchB = secondId;
            cameraTouchViewport = viewport;
            cameraTouchCenter = center;
            cameraTouchSpan = span;
        }
#elif UNITY_ANDROID && !UNITY_EDITOR
        private void UpdateTouchCamera()
        {
            if (!SparkBenchPointer.TryGetCameraPair(out int firstId, out int secondId, out var first, out var second) ||
                IsPointerOverViewControls(first) || IsPointerOverViewControls(second))
            {
                cameraTouchA = cameraTouchB = 0;
                return;
            }
            Vector2 center = (first + second) * .5f;
            Vector2 span = second - first;
            var viewport = new Vector2Int(Screen.width, Screen.height);
            if (cameraTouchA == firstId && cameraTouchB == secondId && cameraTouchViewport == viewport)
            {
                float scale = 720f / Mathf.Max(1, Mathf.Min(viewport.x, viewport.y));
                Vector2 delta = (center - cameraTouchCenter) * scale;
                PanStep(delta,1f);
                if (span.sqrMagnitude > 64f && cameraTouchSpan.sqrMagnitude > 64f)
                {
                    ZoomStep(Mathf.Clamp(Mathf.Log(span.magnitude / cameraTouchSpan.magnitude) * 9f, -2f, 2f));
                    OrbitStep(Vector2.SignedAngle(cameraTouchSpan,span),0f);
                }
            }
            cameraTouchA = firstId;
            cameraTouchB = secondId;
            cameraTouchViewport = viewport;
            cameraTouchCenter = center;
            cameraTouchSpan = span;
        }
#endif

        private void UpdatePrecisionTarget(Transform next)
        {
            if(ReferenceEquals(precisionTarget,next))return;
            if(!next)
            {
                ClearPrecision(true);
                return;
            }
            // The currently active Cinemachine view remains the same; no new camera.
            precisionTarget=next;
            precisionDirection=-views[activeIndex].transform.forward;
            if(precisionDirection.sqrMagnitude<.0001f)precisionDirection=Vector3.forward;
            precisionYaw=precisionPitch=precisionGoalYaw=precisionGoalPitch=0f;
            precisionDistance=precisionGoalDistance=legacyViewer.NativeFocusDistance;
            precisionPan=precisionGoalPan=Vector2.zero;
            returningFromPrecision=false;
            drag=Drag.None;
        }

        private void ClearPrecision(bool smoothReturn)
        {
            bool hadTarget=!ReferenceEquals(precisionTarget,null);
            precisionTarget=null;
            returningFromPrecision=smoothReturn&&(hadTarget||returningFromPrecision);
            if(hadTarget)drag=Drag.None;
        }

        private void OrbitStep(float x,float y)
        {
            if(IsPrecisionView)
            {
                precisionGoalYaw=Mathf.Clamp(precisionGoalYaw+x,-95f,95f);
                precisionGoalPitch=Mathf.Clamp(precisionGoalPitch+y,-40f,55f);
            }
            else
            {
                goalYaw=Mathf.Clamp(goalYaw+x,-95f,95f);
                goalPitch=Mathf.Clamp(goalPitch+y,-20f,40f);
            }
        }

        private void PanStep(Vector2 delta,float sensitivity)
        {
            if(IsPrecisionView && legacyViewer)
                precisionGoalPan=Vector2.ClampMagnitude(precisionGoalPan-delta*(.0038f*
                    precisionDistance*sensitivity),legacyViewer.NativePanLimit);
            else
                goalPan=Vector2.ClampMagnitude(goalPan-delta*(.0038f*distance*sensitivity),2.15f);
        }

        private void ApplyPrecision(float blend)
        {
            if(!legacyViewer||!IsPrecisionView)return;
            precisionYaw=Mathf.Lerp(precisionYaw,precisionGoalYaw,blend);
            precisionPitch=Mathf.Lerp(precisionPitch,precisionGoalPitch,blend);
            precisionDistance=Mathf.Lerp(precisionDistance,precisionGoalDistance,blend);
            precisionDistance=Mathf.Clamp(precisionDistance,legacyViewer.NativeMinDistance,legacyViewer.NativeMaxDistance);
            precisionPan=Vector2.Lerp(precisionPan,precisionGoalPan,blend);
            Vector3 arm=(Quaternion.Euler(precisionPitch,precisionYaw,0)*precisionDirection).normalized;
            Vector3 up=Mathf.Abs(Vector3.Dot(arm,Vector3.up))>.999f?Vector3.forward:Vector3.up;
            Quaternion heading=Quaternion.LookRotation(-arm,up);
            Vector3 aim=precisionTarget.position+legacyViewer.NativeFocusOffset+
                heading*new Vector3(precisionPan.x,precisionPan.y,0);
            Vector3 eye=aim+arm*precisionDistance;
            if(float.IsNaN(eye.sqrMagnitude)||float.IsInfinity(eye.sqrMagnitude))return;
            var camera=views[activeIndex];
            camera.transform.SetPositionAndRotation(Vector3.Lerp(camera.transform.position,eye,blend),
                Quaternion.Slerp(camera.transform.rotation,heading,blend));
            var lens=LensSettings.Default;
            lens.ModeOverride=LensSettings.OverrideModes.Perspective;
            lens.FieldOfView=FieldsOfView[activeIndex];
            lens.NearClipPlane=Mathf.Clamp(precisionDistance*.05f,.001f,.12f);
            lens.FarClipPlane=Mathf.Max(initialFar,lens.NearClipPlane+1f);
            camera.Lens=lens;
        }

        private void Apply(int index,float orbitYaw,float orbitPitch,float scale,Vector2 offset,float poseBlend=1f)
        {
            Vector3 eye=RoomEyes[index], aim=RoomTargets[index];
            var arm=Quaternion.Euler(orbitPitch,orbitYaw,0)*(eye-aim)*scale;
            var heading=Quaternion.LookRotation(-arm);
            aim+=heading*new Vector3(offset.x,offset.y,0);
            eye=aim+arm;
            if(room)
            {
                eye.x=Mathf.Clamp(eye.x,-8.1f,8.1f);
                eye.y=Mathf.Clamp(eye.y,1.65f,5.2f);
                eye.z=Mathf.Clamp(eye.z,-6.1f,6.15f);
                eye=room.TransformPoint(eye);
                aim=room.TransformPoint(aim);
            }
            else
            {
                // Legacy scenes use the installed camera as their local reference.
                eye=initialPosition+initialRotation*(eye-RoomEyes[0]);
                aim=initialPosition+initialRotation*(aim-RoomEyes[0]+Vector3.up*1.37f);
            }
            var camera=views[index];
            Quaternion rotation=Quaternion.LookRotation(aim-eye);
            if(poseBlend<1f)
            {
                camera.transform.SetPositionAndRotation(Vector3.Lerp(camera.transform.position,eye,poseBlend),
                    Quaternion.Slerp(camera.transform.rotation,rotation,poseBlend));
                if(Vector3.Distance(camera.transform.position,eye)<.003f &&
                    Quaternion.Angle(camera.transform.rotation,rotation)<.2f)
                {
                    camera.transform.SetPositionAndRotation(eye,rotation);
                    returningFromPrecision=false;
                }
            }
            else camera.transform.SetPositionAndRotation(eye,rotation);
            var lens=LensSettings.Default;
            lens.ModeOverride=LensSettings.OverrideModes.Perspective;
            lens.FieldOfView=FieldsOfView[index];
            lens.NearClipPlane=.12f;
            lens.FarClipPlane=initialFar;
            camera.Lens=lens;
        }

        private void OnGUI()
        {
            if (wallCamera || !isActiveAndEnabled || !ViewControlsVisible || ProjectSpark.UIManagement.SparkUIMonitorDashboard.IsConsoleVisible) return;
            int previousDepth=GUI.depth;
            bool previousEnabled=GUI.enabled;
            GUI.depth=-100;
            GUILayout.BeginArea(ViewHudRect,GUI.skin.box);
            GUILayout.BeginHorizontal();
            bool dedicated=DedicatedCameraActive();
            bool available=HasSharedViews && !SignalWireBuilder.AnyWireDrawing && (dedicated || ownsCamera);
            GUI.enabled=available;
            GUILayout.Label(dedicated&&!sharedOverride?"SHARED VIEWS · 1–5":"CAMERA · 1–5",GUILayout.Width(142),GUILayout.Height(34));
            for(int i=0;i<ViewNames.Length;i++)
            {
                var previous=GUI.backgroundColor;
                if(i==activeIndex&&available)GUI.backgroundColor=new Color(.18f,.78f,.88f);
                if(GUILayout.Button($"{i+1}  {ViewNames[i]}",GUILayout.Height(34)))SelectView(i);
                GUI.backgroundColor=previous;
            }
            GUI.enabled=true;
            GUILayout.EndHorizontal();
            if(sharedOverride)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Shared view active. Return to this level's camera:",GUILayout.Width(390));
                GUI.enabled = available;
                if(GUILayout.Button("LEVEL VIEW",GUILayout.Height(20)))ReturnToLevelView();
                GUILayout.EndHorizontal();
            }
            else if(dedicated)
                GUILayout.Label("Click a view or press 1–5. Use LEVEL VIEW to hand control back.");
            GUILayout.EndArea();
            GUI.enabled=previousEnabled;
            GUI.depth=previousDepth;
        }

        private Rect ViewHudRect
        {
            get
            {
#if UNITY_EDITOR
                Rect safe = Screen.safeArea;
                float width = Mathf.Min(ViewHudWidth, safe.width);
                return new Rect(safe.center.x - width * .5f, Screen.height - safe.yMax + 78f,
                    width, ViewHudHeight);
#elif UNITY_ANDROID && !UNITY_EDITOR
                Rect safe = Screen.safeArea;
                float width = Mathf.Min(ViewHudWidth, safe.width);
                return new Rect(safe.center.x - width * .5f, Screen.height - safe.yMax + 78f,
                    width, ViewHudHeight);
#else
                return new Rect((Screen.width - ViewHudWidth) * .5f, 78, ViewHudWidth, ViewHudHeight);
#endif
            }
        }

        public bool IsPointerOverViewControls(Vector2 screenPoint) =>
            !wallCamera && isActiveAndEnabled && ViewControlsVisible && HasSharedViews &&
            ViewHudRect.Contains(new Vector2(screenPoint.x, Screen.height - screenPoint.y));

        public void ReturnToLevelView()
        {
            if (wallCamera && !SignalWireBuilder.AnyWireDrawing)
            {
                EndWallView(true);
                return;
            }
            if (!sharedOverride || SignalWireBuilder.AnyWireDrawing) return;
            RestoreLevelCamera();
        }

        private void RestoreLevelCamera()
        {
            sharedOverride = false;
            overrideLayout = null;
            ownsCamera = false;
            drag = Drag.None;
            ClearPrecision(false);
            // Match the original dedicated-level policy; never enable legacy motion
            // while the dedicated level camera is being restored.
            if(legacyViewer)legacyViewer.enabled=false;
            brain.ChannelMask = levelChannel;
            brain.UpdateMethod = levelUpdate;
            brain.BlendUpdateMethod = levelBlendUpdate;
            brain.DefaultBlend = levelBlend;
            brain.LensModeOverride = levelLens;
            brain.IgnoreTimeScale = levelIgnoreTimeScale;
            brain.enabled = levelBrainEnabled;
            if (brain.enabled) brain.ResetState();
        }

        private void OnDisable()
        {
            EndWallView(true);
            if (sharedOverride && loader && loader.ActiveLayout == overrideLayout)
                RestoreLevelCamera();
            else
            {
                sharedOverride = false;
                overrideLayout = null;
                ReleaseCamera();
            }
        }

        private void OnDestroy()
        {
            if (!loader) return;
            loader.LayoutLoaded -= OnLayoutLoaded;
            loader.LayoutUnloaded -= OnLayoutUnloaded;
        }
    }
}
