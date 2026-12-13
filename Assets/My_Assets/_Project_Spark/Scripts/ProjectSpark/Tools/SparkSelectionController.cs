using System;
using ProjectSpark.ScreenRaySafety;
using UnityEngine;

namespace ProjectSpark.Gameplay
{
    /// <summary>
    /// Owns the currently selected Project Spark object.
    ///
    /// This component is the single source of truth for selection.
    ///
    /// Responsibilities:
    /// - Raycast the scene for selectable objects.
    /// - Select an object under the pointer.
    /// - Clear selection when empty space is clicked.
    /// - Deselect the previous object automatically.
    /// - Maintain the current SparkSelectable.
    /// - Notify listeners when selection changes.
    ///
    /// This component does NOT:
    /// - Move objects.
    /// - Rotate objects.
    /// - Orbit the camera.
    /// - Control tools.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SparkSelectionController : MonoBehaviour
    {
        // ============================================================
        // SELECTION
        // ============================================================

        [Header("Selection")]

        [Tooltip("Camera used for selection raycasts.")]
        [SerializeField]
        private Camera selectionCamera;

        [Tooltip("Layers that can contain selectable objects.")]
        [SerializeField]
        private LayerMask selectableLayers = ~0;

        [Tooltip("Maximum distance of the selection ray.")]
        [SerializeField]
        [Min(0.01f)]
        private float selectionDistance = 1000f;


        // ============================================================
        // OPTIONS
        // ============================================================

        [Header("Options")]

        [Tooltip(
            "If enabled, clicking empty space clears the current selection.")]
        [SerializeField]
        private bool clearSelectionOnEmptyClick = true;

        [Tooltip(
            "If enabled, clicking the currently selected object keeps " +
            "the selection without firing SelectionChanged.")]
        [SerializeField]
        private bool keepCurrentSelectionOnRepeatClick = true;


        // ============================================================
        // RUNTIME
        // ============================================================

        private SparkSelectable selectedObject;

#if UNITY_EDITOR
        // Editor-only, opt-in diagnostic. No runtime selection policy is changed.
        private const string TraceKey = "ProjectSpark.V30544.SelectionTrace";
        private const string TraceMenu = "Project Spark/Grand OMEGA V30.5/Toggle selection clear trace";
        [UnityEditor.MenuItem(TraceMenu)]
        private static void ToggleSelectionTrace()
        {
            bool enabled = !UnityEditor.SessionState.GetBool(TraceKey, false);
            UnityEditor.SessionState.SetBool(TraceKey, enabled);
            UnityEditor.Menu.SetChecked(TraceMenu, enabled);
            Debug.Log("[Spark Selection Trace] " + (enabled ? "ENABLED" : "DISABLED"));
        }
        [UnityEditor.MenuItem(TraceMenu, true)]
        private static bool ValidateSelectionTraceMenu()
        {
            UnityEditor.Menu.SetChecked(TraceMenu, UnityEditor.SessionState.GetBool(TraceKey, false));
            return true;
        }
        private void TraceSelection(string reason, bool stack = false)
        {
            if (!Application.isPlaying || !UnityEditor.SessionState.GetBool(TraceKey, false)) return;
            var current = selectedObject;
            var es = UnityEngine.EventSystems.EventSystem.current;
            var focused = es ? es.currentSelectedGameObject : null;
            Debug.Log("[Spark Selection Trace] frame=" + Time.frameCount +
                "; time=" + Time.unscaledTime.ToString("F3") +
                "; controller=" + name + "#" + GetInstanceID() +
                "; selection=" + (current ? current.name + "#" + current.GetInstanceID() : "none") +
                "; UI focus=" + (focused ? focused.name : "none") +
                "; " + reason + (stack ? "\n" + StackTraceUtility.ExtractStackTrace() : ""), this);
        }
#endif


        // ============================================================
        // PUBLIC STATE
        // ============================================================

        /// <summary>
        /// Currently selected Project Spark object.
        /// </summary>
        public SparkSelectable SelectedObject
        {
            get
            {
                return selectedObject;
            }
        }


        /// <summary>
        /// Returns true when an object is currently selected.
        /// </summary>
        public bool HasSelection
        {
            get
            {
                return selectedObject != null;
            }
        }


        /// <summary>
        /// Camera currently used for selection.
        /// </summary>
        public Camera SelectionCamera
        {
            get
            {
                return selectionCamera;
            }
        }


        // ============================================================
        // EVENTS
        // ============================================================

        /// <summary>
        /// Fired when the selected object changes.
        ///
        /// Parameters:
        /// previous selection, new selection
        /// </summary>
        public event Action<SparkSelectable, SparkSelectable>
            SelectionChanged;


        // ============================================================
        // UNITY
        // ============================================================

        private void Awake()
        {
            ResolveCamera();
        }

        private void OnDisable()
        {
            ClearSelection();
        }

        internal static void RegisterLayoutTargets(SparkLevelLayout layout)
        {
            if (!layout || !layout.gameObject.activeInHierarchy) return;

            foreach (var item in layout.GetComponentsInChildren<SparkElectronicObject>(true))
            {
                if (!item || item.GetComponentInParent<SparkLevelLayout>(true) != layout ||
                    item.GetComponentInChildren<SparkSelectable>(true)) continue;
                item.gameObject.AddComponent<SparkSelectable>();
            }
        }

        public bool SelectLayoutTarget(SparkLevelLayout layout, Component target)
        {
            if (!isActiveAndEnabled || !layout || !target || !target.gameObject.activeInHierarchy ||
                target.GetComponentInParent<SparkLevelLayout>() != layout) return false;

            if (target is SparkTerminal terminal)
            {
                bool owned = terminal.Owner && terminal.Owner.GetComponentInParent<SparkLevelLayout>() == layout;
                if (!owned && !(layout.SceneBindings && layout.SceneBindings.TryGetTerminalId(terminal, out _))) return false;
            }
            else if (!(target is SparkElectronicObject)) return false;

            var selectable = target.GetComponent<SparkSelectable>();
            if (!selectable) selectable = target.gameObject.AddComponent<SparkSelectable>();
            if (!selectable.isActiveAndEnabled) return false;
            Select(selectable);
            return true;
        }


        // ============================================================
        // CAMERA
        // ============================================================

        /// <summary>
        /// Resolves the selection camera if one was not assigned.
        /// </summary>
        private void ResolveCamera()
        {
            if (selectionCamera != null)
            {
                return;
            }

            selectionCamera =
                Camera.main;
        }


        /// <summary>
        /// Assigns the camera used by the selection system.
        /// </summary>
        public void SetSelectionCamera(
            Camera camera)
        {
            selectionCamera =
                camera;
        }


        // ============================================================
        // POINTER SELECTION
        // ============================================================

        /// <summary>
        /// Attempts to select the Project Spark object under
        /// the supplied screen position.
        ///
        /// Clicking empty space can optionally clear selection.
        /// </summary>
        public bool TrySelect(
            Vector2 screenPosition,
            out string reason)
        {
            reason = null;

            ResolveCamera();

            if (selectionCamera == null)
            {
                reason =
                    "Selection camera is not configured.";

                return false;
            }

            if (selectionDistance <= 0f)
            {
                reason =
                    "Selection distance must be greater than zero.";

                return false;
            }


            // --------------------------------------------------------
            // Create pointer ray
            // --------------------------------------------------------

            if (!SparkSafeScreenRay.TryCreate(selectionCamera, screenPosition, out Ray ray))
            {
                reason = "Pointer is outside the active selection camera viewport or invalid.";
                return false;
            }


            // --------------------------------------------------------
            // Raycast
            // --------------------------------------------------------

            if (!Physics.Raycast(
                    ray,
                    out RaycastHit hit,
                    selectionDistance,
                    selectableLayers,
                    QueryTriggerInteraction.Ignore))
            {
                if (clearSelectionOnEmptyClick)
                {
#if UNITY_EDITOR
                    if (selectedObject) TraceSelection("TrySelect empty world ray; screen=" + screenPosition);
#endif
                    ClearSelection();
                }

                reason =
                    "No selectable object.";

                return false;
            }


            // --------------------------------------------------------
            // Find selectable parent
            // --------------------------------------------------------

            SparkSelectable selectable =
                hit.collider.GetComponentInParent<
                    SparkSelectable>();


            // --------------------------------------------------------
            // Non-selectable collider
            // --------------------------------------------------------

            if (selectable == null)
            {
                if (clearSelectionOnEmptyClick)
                {
#if UNITY_EDITOR
                    if (selectedObject) TraceSelection("TrySelect non-selectable hit=" + hit.collider.name + "; screen=" + screenPosition);
#endif
                    ClearSelection();
                }

                reason =
                    "Hit object is not selectable.";

                return false;
            }


            // --------------------------------------------------------
            // Select
            // --------------------------------------------------------

            Select(
                selectable);

            return true;
        }


        // ============================================================
        // DIRECT SELECTION
        // ============================================================

        /// <summary>
        /// Makes the supplied SparkSelectable the active selection.
        ///
        /// The previous selection is automatically deselected.
        /// </summary>
        public void Select(
            SparkSelectable selectable)
        {
            if (selectable == null)
            {
                ClearSelection();
                return;
            }


            // --------------------------------------------------------
            // Same object
            // --------------------------------------------------------

            if (selectedObject == selectable)
            {
                if (!keepCurrentSelectionOnRepeatClick)
                {
                    SelectionChanged?.Invoke(
                        selectedObject,
                        selectedObject);
                }

                return;
            }


            // --------------------------------------------------------
            // Previous object
            // --------------------------------------------------------

            SparkSelectable previous =
                selectedObject;

            if (previous != null)
            {
                previous.Disabled -= ClearDisabledSelection;
                previous.SetSelected(false);
            }


            // --------------------------------------------------------
            // New object
            // --------------------------------------------------------

            selectedObject =
                selectable;

            selectedObject.SetSelected(true);
            selectedObject.Disabled += ClearDisabledSelection;
#if UNITY_EDITOR
            TraceSelection("Selected; previous=" + (previous ? previous.name : "none"));
#endif


            // --------------------------------------------------------
            // Notify
            // --------------------------------------------------------

            SelectionChanged?.Invoke(
                previous,
                selectedObject);
        }


        // ============================================================
        // CLEAR
        // ============================================================

        /// <summary>
        /// Clears the current selection.
        /// </summary>
        public void ClearSelection()
        {
            if (selectedObject == null)
            {
                return;
            }

#if UNITY_EDITOR
            TraceSelection("CLEAR invoked; caller stack follows", true);
#endif
            SparkSelectable previous =
                selectedObject;

            selectedObject =
                null;

            previous.Disabled -= ClearDisabledSelection;
            previous.SetSelected(false);

            SelectionChanged?.Invoke(
                previous,
                null);
        }

        private void ClearDisabledSelection(SparkSelectable item)
        {
            if (ReferenceEquals(item, selectedObject)) ClearSelection();
        }


        // ============================================================
        // VALIDATION
        // ============================================================

        /// <summary>
        /// Ensures the current selection is still valid.
        ///
        /// Useful when an electronic component is destroyed,
        /// disabled or removed from the scene.
        /// </summary>
        public void ValidateSelection()
        {
            if (selectedObject == null)
            {
                return;
            }

            if (!selectedObject.isActiveAndEnabled)
            {
                ClearSelection();
            }
        }


        /// <summary>
        /// Returns the selected object's transform when available.
        /// </summary>
        public bool TryGetSelectedTransform(
            out Transform target)
        {
            target = null;

            if (selectedObject == null)
            {
                return false;
            }

            target =
                selectedObject.transform;

            return target != null;
        }


        // ============================================================
        // HIT TEST
        // ============================================================

        /// <summary>
        /// Performs a selection raycast without changing selection.
        ///
        /// Useful for tools that need to inspect what is under
        /// the pointer without taking ownership of selection.
        /// </summary>
        public bool TryGetSelectableUnderPointer(
            Vector2 screenPosition,
            out SparkSelectable selectable,
            out RaycastHit hit)
        {
            selectable = null;
            hit = default;

            ResolveCamera();

            if (selectionCamera == null)
            {
                return false;
            }

            if (float.IsNaN(screenPosition.x) || float.IsInfinity(screenPosition.x) ||
                float.IsNaN(screenPosition.y) || float.IsInfinity(screenPosition.y) ||
                !SparkSafeScreenRay.TryCreate(selectionCamera, screenPosition, out Ray ray))
                return false;

            if (!Physics.Raycast(
                    ray,
                    out hit,
                    selectionDistance,
                    selectableLayers,
                    QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            selectable =
                hit.collider.GetComponentInParent<
                    SparkSelectable>();

            return selectable != null;
        }


        // ============================================================
        // EDITOR VALIDATION
        // ============================================================

        private void OnValidate()
        {
            if (selectionDistance < 0.01f)
            {
                selectionDistance =
                    0.01f;
            }
        }
    }
}
