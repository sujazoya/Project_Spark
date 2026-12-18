using ProjectSpark.Cameras;
using ProjectSpark.Gameplay;
using UnityEngine;

namespace ProjectSpark.HolographicViewer
{
    /// <summary>
    /// Primary workshop view plus the real SparkSelectionController selection.
    /// No secondary raycast, marker GameObject, input listener or camera is created.
    /// The native camera rig retains sole ownership whenever OwnsCamera is true.
    /// </summary>
    public sealed class HolographicViewerCamera : MonoBehaviour
    {
        // Original serialized field names are retained so existing scenes/prefabs
        // keep their values when this script replaces the old script in place.
        [Header("Target")]
        [SerializeField] private Transform target;
        [Tooltip("The native controller that owns the real gameplay selection.")]
        [SerializeField] private SparkSelectionController selectionController;
        [Tooltip("Runtime display: automatically supplied by the selection controller.")]
        [SerializeField] private Transform selected;
        [Tooltip("Automatically focus on real selected objects. Disable for overview-only navigation.")]
        [SerializeField] private bool focusSelectedAutomatically = true;

        [Header("Distance")]
        [SerializeField] private float defaultDistance = 4f;
        [SerializeField] private float minDistance = 2.2f;
        [SerializeField] private float maxDistance = 7f;

        [Header("Zoom")]
        [SerializeField] private float wheelZoomSpeed = 0.0025f;
        [SerializeField] private float zoomSmoothTime = 0.12f;

        [Header("Pan")]
        [SerializeField] private float panLimit = 1.5f;

        [Header("Offset")]
        [SerializeField] private Vector3 defaultOffset = new Vector3(0f, 0.15f, 0f);

        [Header("Selected Object - Precision View")]
        [SerializeField, Min(0.001f)] private float selectedDefaultDistance = 1.5f;
        [SerializeField, Min(0.001f)] private float selectedMinDistance = 0.005f;
        [SerializeField, Min(0.001f)] private float selectedMaxDistance = 20f;
        [SerializeField, Min(0f)] private float selectedWheelZoomSpeed = 0.07f;
        [SerializeField, Range(0.01f, 0.8f)] private float selectedZoomStepFraction = 0.2f;
        [SerializeField, Min(0f)] private float selectedPanLimit = 1.5f;
        [SerializeField] private Vector3 selectedOffset = Vector3.zero;
        [SerializeField, Min(0.01f)] private float focusSmoothTime = 0.18f;

        private float targetDistance;
        private float currentDistance;
        private float distanceVelocity;
        private Vector3 targetOffset;

        private Transform activeTarget;
        private Transform suppressedSelection;
        private Transform manuallyFocusedSelection;
        private bool usingSelected;
        private bool centerInitialized;
        private bool rigWasOwner;
        private float primaryDistance;
        private Vector3 primaryOffset;
        private Vector3 currentCenter;
        private Vector3 centerVelocity;

        public Transform PrimaryTarget => target;
        public Transform SelectedTarget => selected;
        public Transform ActiveTarget => activeTarget;
        public bool IsSelectedView => usingSelected && IsLiveTarget(activeTarget);
        public bool IsNativeRigOwner => TryGetOwningRig(out _);

        private static bool IsFinite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool IsFinite(Vector3 value) =>
            IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);

        private bool IsLiveTarget(Transform value) =>
            value != null && value.gameObject.activeInHierarchy &&
            value != transform && !value.IsChildOf(transform);

        private static float Positive(float value, float fallback) =>
            IsFinite(value) && value > 0f ? value : fallback;

        private static Vector3 FiniteOrZero(Vector3 value) =>
            IsFinite(value) ? value : Vector3.zero;

        private float ClampDistance(float value, bool precision)
        {
            float min = Mathf.Max(0.001f, Positive(
                precision ? selectedMinDistance : minDistance, 0.005f));
            float max = Mathf.Max(min, Positive(
                precision ? selectedMaxDistance : maxDistance, min));
            return Mathf.Clamp(IsFinite(value) ? value : min, min, max);
        }

        private bool TryGetOwningRig(out SparkGameCameraRig rig)
        {
            return TryGetComponent(out rig) && rig.OwnsCamera;
        }

        private void Awake()
        {
            targetDistance = ClampDistance(defaultDistance, false);
            currentDistance = targetDistance;
            targetOffset = FiniteOrZero(defaultOffset);
            primaryDistance = targetDistance;
            primaryOffset = targetOffset;
            selected = null;
            activeTarget = target;
        }

        private void Start()
        {
            // Awake of the native selection controller has now had a chance to run.
            // An Inspector reference always takes priority over the fallback.
            if (selectionController == null)
                ResolveSelectionController();
        }

        private void OnEnable()
        {
            centerInitialized = false;
            centerVelocity = Vector3.zero;
            distanceVelocity = 0f;
        }

        /// <summary>
        /// Call from setup/level ownership code if a different native controller
        /// is installed. A correctly assigned Inspector reference is sufficient.
        /// </summary>
        public void SetSelectionController(SparkSelectionController controller)
        {
            selectionController = controller;
            suppressedSelection = null;
            manuallyFocusedSelection = null;
            RefreshTarget();
        }

        /// <summary>
        /// One-time setup fallback. Never search every frame, and never guess
        /// among several controllers with the same camera or several unrelated ones.
        /// </summary>
        public void ResolveSelectionController()
        {
            if (selectionController != null)
                return;

            var controllers = FindObjectsByType<SparkSelectionController>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var camera = GetComponent<Camera>();
            SparkSelectionController only = null;
            SparkSelectionController matching = null;
            int activeCount = 0;
            int matchingCount = 0;

            foreach (var controller in controllers)
            {
                if (controller == null || !controller.isActiveAndEnabled)
                    continue;
                only = controller;
                activeCount++;
                if (camera != null && controller.SelectionCamera == camera)
                {
                    matching = controller;
                    matchingCount++;
                }
            }

            if (matchingCount == 1)
                selectionController = matching;
            else if (activeCount == 1)
                selectionController = only;
        }

        private void RefreshSelection()
        {
            Transform next = null;
            if (selectionController != null && selectionController.isActiveAndEnabled)
            {
                var item = selectionController.SelectedObject;
                if (item != null && item.isActiveAndEnabled &&
                    selectionController.TryGetSelectedTransform(out var realTransform) &&
                    IsLiveTarget(realTransform))
                    next = realTransform;
            }

            if (!ReferenceEquals(selected, next))
            {
                // New object or selection cleared: release temporary overview hold.
                suppressedSelection = null;
                manuallyFocusedSelection = null;
                selected = next;
            }
        }

        private void RefreshTarget()
        {
            RefreshSelection();
            bool nextUsesSelected = IsLiveTarget(selected) &&
                (focusSelectedAutomatically || selected == manuallyFocusedSelection) &&
                selected != suppressedSelection;
            Transform nextTarget = nextUsesSelected ? selected : target;

            if (usingSelected == nextUsesSelected &&
                ReferenceEquals(activeTarget, nextTarget))
                return;

            if (!usingSelected && nextUsesSelected)
            {
                // Preserve the user's exact overview zoom and pan.
                primaryDistance = ClampDistance(targetDistance, false);
                primaryOffset = FiniteOrZero(targetOffset);
            }

            if (nextUsesSelected)
            {
                // A different real selection starts with its own precision view.
                targetDistance = ClampDistance(selectedDefaultDistance, true);
                targetOffset = FiniteOrZero(selectedOffset);
            }
            else if (usingSelected)
            {
                // Deselect/delete/disable restores the previous overview view.
                targetDistance = ClampDistance(primaryDistance, false);
                targetOffset = FiniteOrZero(primaryOffset);
            }

            activeTarget = nextTarget;
            usingSelected = nextUsesSelected;
            distanceVelocity = 0f;
            centerVelocity = Vector3.zero;
        }

        private void LateUpdate()
        {
            RefreshTarget();

            if (TryGetOwningRig(out _))
            {
                // The old implementation could still write the camera position
                // while the native rig owned it. Never compete with that rig.
                rigWasOwner = true;
                return;
            }

            if (!IsLiveTarget(activeTarget))
                return;

            if (rigWasOwner)
            {
                // Seed the transition from the actual pose when ownership returns.
                currentCenter = transform.position + transform.forward * currentDistance;
                centerInitialized = IsFinite(currentCenter);
                centerVelocity = Vector3.zero;
                distanceVelocity = 0f;
                rigWasOwner = false;
            }

            Vector3 desiredCenter = activeTarget.position + targetOffset;
            if (!IsFinite(desiredCenter))
                return;

            float dt = Time.deltaTime;
            if (!IsFinite(dt) || dt <= 0f)
                return;

            targetDistance = ClampDistance(targetDistance, usingSelected);
            currentDistance = Mathf.SmoothDamp(
                currentDistance, targetDistance, ref distanceVelocity,
                Positive(zoomSmoothTime, 0.12f), Mathf.Infinity, dt);

            if (!centerInitialized)
            {
                currentCenter = desiredCenter;
                centerInitialized = true;
            }
            else
            {
                currentCenter = Vector3.SmoothDamp(
                    currentCenter, desiredCenter, ref centerVelocity,
                    Positive(focusSmoothTime, 0.18f), Mathf.Infinity, dt);
            }

            Vector3 nextPosition = currentCenter - transform.forward * currentDistance;
            if (IsFinite(nextPosition))
                transform.position = nextPosition;
        }

        // Keep all original public input entry points for existing UnityEvents.
        public void Zoom(float wheelDelta)
        {
            if (!isActiveAndEnabled || TryGetOwningRig(out _) ||
                !IsFinite(wheelDelta)) return;

            RefreshTarget();
            if (usingSelected)
            {
                // Proportional zoom avoids overshooting tiny terminals at macro scale.
                if (!IsFinite(selectedWheelZoomSpeed)) return;
                float exponent = Mathf.Clamp(-wheelDelta *
                    Mathf.Max(0f, selectedWheelZoomSpeed), -1f, 1f);
                targetDistance = ClampDistance(targetDistance * Mathf.Exp(exponent), true);
            }
            else
            {
                if (!IsFinite(wheelZoomSpeed)) return;
                float nextDistance = targetDistance - wheelDelta * wheelZoomSpeed;
                if (IsFinite(nextDistance))
                    targetDistance = ClampDistance(nextDistance, false);
            }
        }

        public void ZoomIn()
        {
            if (TryGetOwningRig(out var rig))
            {
                rig.ZoomStep(1);
                return;
            }
            if (!isActiveAndEnabled) return;
            RefreshTarget();
            float fraction = Mathf.Clamp(Positive(selectedZoomStepFraction, 0.2f), 0.01f, 0.8f);
            targetDistance = ClampDistance(usingSelected
                ? targetDistance * (1f - fraction) : targetDistance - 0.5f, usingSelected);
        }

        public void ZoomOut()
        {
            if (TryGetOwningRig(out var rig))
            {
                rig.ZoomStep(-1);
                return;
            }
            if (!isActiveAndEnabled) return;
            RefreshTarget();
            float fraction = Mathf.Clamp(Positive(selectedZoomStepFraction, 0.2f), 0.01f, 0.8f);
            targetDistance = ClampDistance(usingSelected
                ? targetDistance / (1f - fraction) : targetDistance + 0.5f, usingSelected);
        }

        public void Pan(Vector2 delta)
        {
            if (!isActiveAndEnabled || TryGetOwningRig(out _) ||
                !IsFinite(delta.x) || !IsFinite(delta.y)) return;
            RefreshTarget();

            float limit = usingSelected ? selectedPanLimit : panLimit;
            if (!IsFinite(limit)) return;
            Vector3 baseOffset = FiniteOrZero(usingSelected ? selectedOffset : defaultOffset);
            float scale = usingSelected
                ? Mathf.Clamp(currentDistance / Positive(selectedDefaultDistance, 1.5f), 0.005f, 1f)
                : 1f;
            Vector3 movement = (transform.right * delta.x + transform.up * delta.y) * scale;
            Vector3 candidate = targetOffset - baseOffset + movement;
            if (!IsFinite(candidate) || !IsFinite(candidate.sqrMagnitude)) return;
            Vector3 nextOffset = baseOffset + Vector3.ClampMagnitude(candidate, Mathf.Max(0f, limit));
            if (IsFinite(nextOffset)) targetOffset = nextOffset;
        }

        /// <summary>Return to the saved overview without changing gameplay selection.</summary>
        public void FocusPrimary()
        {
            if (!isActiveAndEnabled) return;
            RefreshSelection();
            suppressedSelection = selected;
            manuallyFocusedSelection = null;
            RefreshTarget();
        }

        /// <summary>Explicit UI action to focus the actual currently selected object.</summary>
        public void FocusSelected()
        {
            if (!isActiveAndEnabled) return;
            RefreshSelection();
            manuallyFocusedSelection = selected;
            suppressedSelection = null;
            RefreshTarget();
        }

        public void ResetView()
        {
            if (TryGetOwningRig(out var rig))
            {
                rig.SelectView(0);
                return;
            }
            if (!isActiveAndEnabled) return;
            FocusPrimary();
            targetDistance = ClampDistance(defaultDistance, false);
            targetOffset = FiniteOrZero(defaultOffset);
            primaryDistance = targetDistance;
            primaryOffset = targetOffset;
        }

        public float GetDistance() => targetDistance;
    }
}
