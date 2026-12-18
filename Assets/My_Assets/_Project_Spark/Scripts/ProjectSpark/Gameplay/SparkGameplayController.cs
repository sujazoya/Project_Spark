using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ProjectSpark.Gameplay
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SparkToolController))]
    public sealed class SparkGameplayController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField]
        private Camera interactionCamera;

        [SerializeField]
        private SparkToolController toolController;

        [SerializeField]
        private EventSystem eventSystem;

        [Header("Targeting")]
        [SerializeField]
        private LayerMask interactionLayers = ~0;

        [SerializeField, Min(0.1f)]
        private float interactionDistance = 8f;

        [SerializeField]
        private QueryTriggerInteraction triggerInteraction =
            QueryTriggerInteraction.Ignore;

        [Header("Input")]
        [SerializeField]
        private InputActionReference primaryAction;

        [SerializeField]
        private InputActionReference cancelAction;

        [SerializeField]
        private InputActionReference pointerAction;

        [Header("UI")]
        [SerializeField]
        private bool blockWorldInputOverUI = true;

        public SparkTargetHit? CurrentTarget
        {
            get;
            private set;
        }

        public SparkInteractionSession ActiveSession
        {
            get;
            private set;
        }

        public bool HasActiveInteraction
        {
            get
            {
                return ActiveSession != null &&
                       ActiveSession.IsActive;
            }
        }

        public Camera InteractionCamera
        {
            get
            {
                return interactionCamera;
            }
        }

        public SparkToolController ToolController
        {
            get
            {
                return toolController;
            }
        }

        public Vector2 PointerPosition
        {
            get
            {
                return ReadPointerPosition();
            }
        }
        private bool pointerOverUI;
#if UNITY_EDITOR || (!(UNITY_ANDROID && !UNITY_EDITOR))
        // Reuse scratch state: only raycast when a Select Tool press is processed.
        private readonly System.Collections.Generic.List<RaycastResult> selectionUiHits = new();
        private PointerEventData selectionUiEvent;
        private EventSystem selectionUiOwner;
#endif
        

        public event Action<SparkTargetHit?> TargetChanged;

        public event Action<SparkResult> ResultProduced;

        private void Reset()
        {
            toolController =
                GetComponent<SparkToolController>();

            interactionCamera =
                Camera.main;

            eventSystem =
                EventSystem.current;
        }

        private void Awake()
        {
            if (toolController == null)
            {
                toolController =
                    GetComponent<SparkToolController>();
            }

            if (interactionCamera == null)
            {
                interactionCamera =
                    Camera.main;
            }

            if (eventSystem == null)
            {
                eventSystem =
                    EventSystem.current;
            }
        }

        private void OnEnable()
        {
            if (primaryAction != null)
            {
                primaryAction.action.started +=
                    OnPrimaryStarted;

                primaryAction.action.canceled +=
                    OnPrimaryCanceled;

                primaryAction.action.Enable();
            }

            if (cancelAction != null)
            {
                cancelAction.action.performed +=
                    OnCancelPerformed;

                cancelAction.action.Enable();
            }

            if (pointerAction != null)
            {
                pointerAction.action.Enable();
            }
        }

        private void OnDisable()
        {
            if (primaryAction != null)
            {
                primaryAction.action.started -=
                    OnPrimaryStarted;

                primaryAction.action.canceled -=
                    OnPrimaryCanceled;

                primaryAction.action.Disable();
            }

            if (cancelAction != null)
            {
                cancelAction.action.performed -=
                    OnCancelPerformed;

                cancelAction.action.Disable();
            }

            if (pointerAction != null)
            {
                pointerAction.action.Disable();
            }

            CancelActiveInteraction();

            SetCurrentTarget(null);
        }
private void Update()
{
    if (ProjectSpark.CircuitGate.SparkCircuitGate.IsBlockingGameplayInput) { if(HasActiveInteraction)CancelActiveInteraction(); SetCurrentTarget(null); return; }
    pointerOverUI = IsPointerOverUI();

#if UNITY_EDITOR
    if (SparkBenchPointer.Cancelled || !Application.isFocused ||
        (SparkBenchPointer.UsingTouch && pointerOverUI))
    {
        CancelActiveInteraction();
        SetCurrentTarget(null);
        return;
    }
    if (SparkBenchPointer.UsingTouch && !SparkBenchPointer.Held && !SparkBenchPointer.Released)
    {
        SetCurrentTarget(null);
        return;
    }
#elif UNITY_ANDROID && !UNITY_EDITOR
    if (SparkBenchPointer.Cancelled || !Application.isFocused || pointerOverUI)
    {
        CancelActiveInteraction();
        SetCurrentTarget(null);
        return;
    }
    if (!SparkBenchPointer.Held && !SparkBenchPointer.Released)
    {
        SetCurrentTarget(null);
        return;
    }
#endif
    RefreshTarget();

#if UNITY_EDITOR
    // The Editor polls the single arbitrated pointer. InputAction callbacks are disabled there.
    if (SparkBenchPointer.Pressed) BeginPrimaryInteraction();
    if (SparkBenchPointer.Released)
    {
        if (SparkBenchPointer.UsingTouch && pointerOverUI) CancelActiveInteraction();
        else EndPrimaryInteraction();
        return;
    }
#elif UNITY_ANDROID && !UNITY_EDITOR
    if (SparkBenchPointer.Pressed) BeginPrimaryInteraction();
    if (SparkBenchPointer.Released)
    {
        if (pointerOverUI) CancelActiveInteraction();
        else EndPrimaryInteraction();
        return;
    }
#endif
    if (ActiveSession == null)
    {
        return;
    }

    if (toolController == null)
    {
        return;
    }

    SparkTool activeTool =
        toolController.ActiveTool;

    if (activeTool == null)
    {
        return;
    }

    if (CurrentTarget.HasValue)
    {
        ActiveSession.UpdateHit(
            CurrentTarget.Value);
    }

    SparkTargetHit hit =
        ActiveSession.LastHit;

    Vector2 pointer =
        ReadPointerPosition();

    SparkInteractionContext interactionContext =
        CreateInteractionContext(
            in hit,
            ActiveSession.InteractionType);

    SparkToolContext context =
        new SparkToolContext(
            this,
            toolController,
            ActiveSession,
            in hit,
            pointer,
            interactionCamera,
            interactionContext);

    SparkResult result =
        activeTool.Tick(context);

    if (!result.Succeeded &&
        result.Code != SparkResultCode.Unavailable)
    {
        Publish(result);
    }
}
       private void RefreshTarget()
{
    if (interactionCamera == null)
    {
        return;
    }

    if (blockWorldInputOverUI &&
        pointerOverUI)
    {
        SetCurrentTarget(null);
        return;
    }

    if (!global::ProjectSpark.ScreenRaySafety.SparkSafeScreenRay.TryGetPointerRay(interactionCamera, out Ray ray))
    {
        SetCurrentTarget(null);
        return;
    }

    if (!Physics.Raycast(
            ray,
            out RaycastHit hit,
            interactionDistance,
            interactionLayers,
            triggerInteraction))
    {
        SetCurrentTarget(null);
        return;
    }

    SparkElectronicObject target =
        hit.collider.GetComponentInParent<
            SparkElectronicObject>();

    if (target == null ||
        !target.isActiveAndEnabled ||
        !target.InteractionsEnabled)
    {
        SetCurrentTarget(null);
        return;
    }

    SetCurrentTarget(
        new SparkTargetHit(
            target,
            hit.collider,
            hit.point,
            hit.normal,
            hit.distance));
}

        private void OnPrimaryStarted(
            InputAction.CallbackContext _)
        {
#if UNITY_EDITOR
            // Editor primary input is routed through Update.
#elif !(UNITY_ANDROID && !UNITY_EDITOR)
            BeginPrimaryInteraction();
#endif
        }

        private void BeginPrimaryInteraction()
        {
            if (ProjectSpark.CircuitGate.SparkCircuitGate.IsBlockingGameplayInput) return;
            if (blockWorldInputOverUI &&
                pointerOverUI)
            {
                return;
            }

            if (ActiveSession != null)
            {
                return;
            }

            if (toolController == null)
            {
                Publish(
                    SparkResult.Unavailable(
                        "SparkToolController is not configured."));

                return;
            }

            SparkTool tool =
                toolController.ActiveTool;

            if (tool == null)
            {
                Publish(
                    SparkResult.Unavailable(
                        "No active tool."));

                return;
            }

            // Selection owns its own selectable-layer raycast. It must not
            // require a SparkElectronicObject hit from the electrical pipeline.
            if (tool.ToolType == SparkToolType.Select)
            {
#if UNITY_EDITOR
                // InputAction.started can arrive before EventSystem/Update refreshes hover.
                // Prevent a UI click from reaching the world selection raycast.
                if (!SparkBenchPointer.UsingTouch && blockWorldInputOverUI && IsSelectionPressOverUI())
                {
                    Debug.Log("[Spark Selection] UI press blocked before world selection.");
                    return;
                }
#elif !(UNITY_ANDROID && !UNITY_EDITOR)
                // InputAction.started can arrive before EventSystem/Update refreshes hover.
                // Prevent a UI click from reaching the world selection raycast.
                if (blockWorldInputOverUI && IsSelectionPressOverUI())
                {
                    Debug.Log("[Spark Selection] UI press blocked before world selection.");
                    return;
                }
#endif
                var selection = tool.GetComponentInParent<SparkSelectionController>();
                if (selection == null) selection = FindFirstObjectByType<SparkSelectionController>();
                if (selection == null || !selection.isActiveAndEnabled)
                {
                    Publish(SparkResult.Unavailable("SparkSelectionController is missing or disabled."));
                    return;
                }
                bool selected = selection.TrySelect(ReadPointerPosition(), out string selectionReason);
                Publish(selected ? SparkResult.Success("Object selected.") : SparkResult.Rejected(selectionReason));
                return;
            }

            SparkTargetHit hit;
            if (tool is ProjectSpark.Tools.SparkWireTool wireTool && wireTool.UsesTerminalPicker)
            {
                if (!wireTool.TryResolveTerminalTarget(ReadPointerPosition(), out hit))
                {
                    Publish(SparkResult.Rejected(wireTool.UsesCustomTerminalPicker
                        ? "Start at a highlighted PCB pad." : "Start at an electrical terminal."));
                    return;
                }
            }
            else if (CurrentTarget.HasValue)
            {
                hit = CurrentTarget.Value;
            }
            else
            {
                Publish(SparkResult.Rejected("No interactive target under pointer."));
                return;
            }

            SparkInteractionType type =
                MapInteraction(
                    tool.ToolType);

            if (type == SparkInteractionType.None)
            {
                Publish(
                    SparkResult.Rejected(
                        "Active tool has no interaction type."));

                return;
            }

            SparkInteractionContext interactionContext =
    CreateInteractionContext(
        in hit,
        type);

        if (tool.ToolType != SparkToolType.Scan)
        {
            if (!hit.Target.CanInteract(
                    interactionContext,
                    out string reason))
            {
                Publish(
                    SparkResult.Rejected(reason));

                return;
            }
        }

            SparkInteractionSession session =
                new SparkInteractionSession(
                    type,
                    tool.ToolType,
                    hit.Target,
                    in hit);

            Vector2 pointer =
                ReadPointerPosition();

            SparkToolContext toolContext =
                new SparkToolContext(
                    this,
                    toolController,
                    session,
                    in hit,
                    pointer,
                    interactionCamera,
                    interactionContext);

            SparkResult result =
                tool.Begin(toolContext);

            Publish(result);

            if (result.Succeeded)
            {
                ActiveSession = session;
            }
        }

        private void OnPrimaryCanceled(
            InputAction.CallbackContext _)
        {
#if UNITY_EDITOR
            // Editor primary input is routed through Update.
#elif !(UNITY_ANDROID && !UNITY_EDITOR)
            EndPrimaryInteraction();
#endif
        }

        private void EndPrimaryInteraction()
        {
            if (ProjectSpark.CircuitGate.SparkCircuitGate.IsBlockingGameplayInput) { CancelActiveInteraction(); return; }
            if (ActiveSession == null)
            {
                return;
            }

            if (toolController == null)
            {
                ActiveSession = null;
                return;
            }

            SparkTool tool =
                toolController.ActiveTool;

            if (tool == null)
            {
                ActiveSession = null;
                return;
            }

            SparkInteractionSession session =
                ActiveSession;

            SparkTargetHit hit =
                session.LastHit;

            Vector2 pointer =
                ReadPointerPosition();

            SparkInteractionContext interactionContext =
                CreateInteractionContext(
                    in hit,
                    session.InteractionType);

            SparkToolContext context =
                new SparkToolContext(
                    this,
                    toolController,
                    session,
                    in hit,
                    pointer,
                    interactionCamera,
                    interactionContext);

            SparkResult result = session.ToolType == SparkToolType.Wire &&
                (!Application.isFocused || (blockWorldInputOverUI && IsPointerOverUI()))
                ? tool.Cancel(context)
                : tool.End(context);

            Publish(result);

            ActiveSession = null;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) CancelActiveInteraction();
        }

#if UNITY_EDITOR || (UNITY_ANDROID && !UNITY_EDITOR)
        private void OnApplicationPause(bool paused)
        {
            if (paused) CancelActiveInteraction();
        }
#endif

        private void OnCancelPerformed(
            InputAction.CallbackContext _)
        {
            CancelActiveInteraction();
        }

        private void CancelActiveInteraction()
        {
            if (ActiveSession == null)
            {
                return;
            }

            if (toolController == null)
            {
                ActiveSession = null;
                return;
            }

            SparkTool tool =
                toolController.ActiveTool;

            if (tool == null)
            {
                ActiveSession = null;
                return;
            }

            SparkInteractionSession session =
                ActiveSession;

            SparkTargetHit hit =
                session.LastHit;

            Vector2 pointer =
                ReadPointerPosition();

            SparkInteractionContext interactionContext =
                CreateInteractionContext(
                    in hit,
                    session.InteractionType);

            SparkToolContext context =
                new SparkToolContext(
                    this,
                    toolController,
                    session,
                    in hit,
                    pointer,
                    interactionCamera,
                    interactionContext);

            SparkResult result =
                tool.Cancel(context);

            Publish(result);

            ActiveSession = null;
        }

        public SparkInteractionContext
            CreateInteractionContext(
                in SparkTargetHit hit,
                SparkInteractionType type)
        {
            Vector2 pointer =
                ReadPointerPosition();

            return new SparkInteractionContext(
                this,
                hit.Target,
                type,
                toolController != null
                    ? toolController.ActiveToolType
                    : SparkToolType.Select,
                hit.Point,
                hit.Normal,
                pointer,
                hit.Collider != null
                    ? hit.Collider.gameObject
                    : null);
        }

        private void SetCurrentTarget(
            SparkTargetHit? next)
        {
            if (CurrentTarget.HasValue ==
                next.HasValue &&
                (!CurrentTarget.HasValue ||
                 CurrentTarget.Value.Target ==
                 next.Value.Target))
            {
                return;
            }

            if (CurrentTarget.HasValue)
            {
                if (CurrentTarget.Value.Target != null)
                {
                    CurrentTarget.Value.Target
                        .SetHovered(false);
                }
            }

            CurrentTarget = next;

            if (CurrentTarget.HasValue)
            {
                if (CurrentTarget.Value.Target != null)
                {
                    CurrentTarget.Value.Target
                        .SetHovered(true);
                }
            }

            TargetChanged?.Invoke(
                CurrentTarget);
        }

        private Vector2 ReadPointerPosition()
        {
#if UNITY_EDITOR
            return SparkBenchPointer.Position;
#elif UNITY_ANDROID && !UNITY_EDITOR
            return SparkBenchPointer.Position;
#else
            if (pointerAction != null)
            {
                return pointerAction.action
                    .ReadValue<Vector2>();
            }

            if (Pointer.current != null)
            {
                return Pointer.current.position
                    .ReadValue();
            }

            return new Vector2(
                Screen.width * 0.5f,
                Screen.height * 0.5f);
#endif
        }

#if UNITY_EDITOR || (!(UNITY_ANDROID && !UNITY_EDITOR))
        private bool IsSelectionPressOverUI()
        {
            if (ProjectSpark.UIManagement.SparkUIMonitorDashboard.IsConsoleVisible) return true;
            Vector2 point = ReadPointerPosition();
            if (interactionCamera != null &&
                interactionCamera.TryGetComponent<ProjectSpark.Cameras.SparkGameCameraRig>(out var rig) &&
                rig.IsPointerOverViewControls(point)) return true;
            var events = EventSystem.current;
            if (!events) events = eventSystem;
            if (!events || !events.isActiveAndEnabled) return false;
            if (selectionUiOwner != events || selectionUiEvent == null)
            {
                selectionUiOwner = events;
                selectionUiEvent = new PointerEventData(events);
            }
            selectionUiEvent.Reset();
            selectionUiEvent.position = point;
            selectionUiEvent.button = PointerEventData.InputButton.Left;
            selectionUiHits.Clear();
            try
            {
                events.RaycastAll(selectionUiEvent, selectionUiHits);
                for (int i = 0; i < selectionUiHits.Count; i++)
                    if (selectionUiHits[i].module is UnityEngine.UI.GraphicRaycaster)
                        return true;
                return false;
            }
            finally { selectionUiHits.Clear(); }
        }
#endif

        private bool IsPointerOverUI()
        {
            if (ProjectSpark.UIManagement.SparkUIMonitorDashboard.IsConsoleVisible) return true;
#if UNITY_EDITOR
            if (SparkBenchPointer.IsOverUI()) return true;
#elif UNITY_ANDROID && !UNITY_EDITOR
            if (SparkBenchPointer.IsOverUI()) return true;
#else
            if (eventSystem != null && eventSystem.IsPointerOverGameObject()) return true;
#endif
            return interactionCamera != null &&
                interactionCamera.TryGetComponent<ProjectSpark.Cameras.SparkGameCameraRig>(out var rig) &&
                rig.IsPointerOverViewControls(ReadPointerPosition());
        }

        private void Publish(
            SparkResult result)
        {
            ResultProduced?.Invoke(result);
        }

        private static SparkInteractionType
            MapInteraction(
                SparkToolType type)
        {
            switch (type)
            {
                case SparkToolType.Select:
                    return SparkInteractionType.Select;

                case SparkToolType.Inspect:
                    return SparkInteractionType.Inspect;

                case SparkToolType.Move:
                    return SparkInteractionType.Move;

                case SparkToolType.Rotate:
                    return SparkInteractionType.Rotate;

                case SparkToolType.Wire:
                    return SparkInteractionType.Connect;

                case SparkToolType.Measure:
                    return SparkInteractionType.Measure;

                case SparkToolType.Probe:
                    return SparkInteractionType.Probe;

                case SparkToolType.Scan:
                    return SparkInteractionType.Scan;

                default:
                    return SparkInteractionType.None;
            }
        }
    }
}
