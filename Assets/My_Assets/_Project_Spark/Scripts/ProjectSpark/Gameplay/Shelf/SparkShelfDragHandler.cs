
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.EventSystems;
using ProjectSpark.Gameplay.Shelf;

namespace ProjectSpark.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class SparkShelfDragHandler : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Camera targetCamera;
        [SerializeField] private SparkManualShelfPlacement manualPlacement;
        [SerializeField] private SparkObjectShelf objectShelf;
        [SerializeField] private SparkThrowSystem throwSystem;



        [Header("Drag Settings")]
        [SerializeField, Min(1f)]
        private float dragThresholdPixels = 10f;

        [SerializeField, Min(1f)]
        private float interactionDistance = 20f;

        [SerializeField]
        private LayerMask interactionLayers = ~0;

        [SerializeField, Min(10f)]
        private float storageDropRadiusPixels = 85f;

        [Header("Hologram")]
        [SerializeField]
        private Color previewColor =
            new Color(0f, 0.9f, 1f, 0.35f);

        [SerializeField]
        private float previewDepth = 4f;

        [Header("Debug")]
        [SerializeField]
        private bool logDragEvents = true;

        private SparkShelfItem pressedItem;
        private Vector2 pressPosition;

        private bool dragging;
        private bool suppressClick;

        private GameObject preview;
        // Visual-only pool. Never pool gameplay objects or electrical terminals here.
        private const int RetainedPreviewLimit = 32;
        private sealed class PreviewPart
        {
            public GameObject Object;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
        }
        private readonly List<PreviewPart> previewParts = new List<PreviewPart>(RetainedPreviewLimit);
        private readonly List<MeshFilter> sourceFilters = new List<MeshFilter>(RetainedPreviewLimit);
        private Material previewMaterial;
        private static readonly ProfilerMarker PreviewBuildMarker = new ProfilerMarker("Spark.RuntimeOmega.DragPreview.Build");
        private static readonly ProfilerMarker PreviewReleaseMarker = new ProfilerMarker("Spark.RuntimeOmega.DragPreview.Release");

        public bool IsDragging => dragging;

        // Called by SparkInteractionController each frame.
        public void Tick()
        {
            ResolveReferences();

            if (!SparkSelectedObjectActions.SelectToolEnabled ||
                (pressedItem != null && !SparkSelectedObjectActions.CanAct(pressedItem)))
            {
                CancelDrag();
                return;
            }

            if (SparkBenchPointer.Cancelled || SparkBenchPointer.KeyDown(KeyCode.Escape))
            {
                CancelDrag();
                return;
            }

            if (SparkBenchPointer.Pressed)
                BeginPress();

            if (SparkBenchPointer.Held)
                UpdateDrag();

            if (SparkBenchPointer.Released)
                EndPress();
        }

        // Called on mouse-down by the interaction controller.
        // Suppresses normal clicks on already-placed items.
        public bool ConsumeInteractionClick()
        {
            if (suppressClick)
            {
                suppressClick = false;
                return true;
            }

            return false;
        }

        private void ResolveReferences()
        {
            if (targetCamera == null)
                targetCamera = Camera.main;

            if (manualPlacement == null)
            {
                manualPlacement =
                    FindFirstObjectByType<
                        SparkManualShelfPlacement>();
            }

            if (objectShelf == null)
            {
                objectShelf =
                    FindFirstObjectByType<SparkObjectShelf>();
            }
            if (throwSystem == null)
            throwSystem = FindFirstObjectByType<SparkThrowSystem>();


        }

        private void BeginPress()
        {
            pressedItem = null;
            dragging = false;
            suppressClick = false;

            if (IsPointerOverUI())
                return;

            pressedItem = FindItemUnderPointer();

            if (pressedItem == null)
                return;

            if (!SparkSelectedObjectActions.CanAct(pressedItem))
            {
                pressedItem = null;
                return;
            }

            if (!pressedItem.AllowTouch ||
                pressedItem.IsMoving)
            {
                pressedItem = null;
                return;
            }

            pressPosition = SparkBenchPointer.Position;

            // Placed components are moved only by dragging.
            // Their first click must not return them.
            suppressClick = pressedItem.IsAtWorkbench;
        }

        private void UpdateDrag()
        {
            if (pressedItem == null)
                return;

            if (!dragging)
            {
                float distance = Vector2.Distance(
                    pressPosition,
                    SparkBenchPointer.Position);

                if (distance < dragThresholdPixels)
                    return;

                dragging = true;

                CreatePreview();

                if (logDragEvents)
                {
                    Debug.Log(
                        "[ShelfDrag] Started: " +
                        pressedItem.ItemId,
                        pressedItem);
                }
            }

            UpdatePreviewPosition();
        }

        private void EndPress()
        {
            if (!SparkSelectedObjectActions.CanAct(pressedItem) || IsPointerOverUI())
            {
                Cleanup();
                return;
            }
            if (pressedItem == null)
            {
                Cleanup();
                return;
            }

            if (!dragging)
            {
                Cleanup();
                return;
            }

            SparkShelfItem item = pressedItem;

            SparkRecycleBinTarget recycleBin = FindRecycleBinUnderPointer();
if (recycleBin != null)
{
    if (throwSystem != null)
        throwSystem.TryThrow(item, recycleBin);
    else
        Debug.LogWarning("[ShelfDrag] SparkThrowSystem missing.", this);
    Cleanup();
    return;
}


            // A placed item may be returned to its
            // original storage slot.
            if (item.IsAtWorkbench &&
                IsPointerNearStorage(item))
            {
                TryReturn(item);
                Cleanup();
                return;
            }

            // Check workstation drop destination.
            SparkShelfSlot destination =
                FindWorkstationUnderPointer();

            if (destination != null)
            {
                TryPlace(item, destination);
                Cleanup();
                return;
            }

            if (logDragEvents)
            {
                Debug.Log(
                    "[ShelfDrag] Drop cancelled: " +
                    item.ItemId,
                    item);
            }

            Cleanup();
        }
        private SparkRecycleBinTarget FindRecycleBinUnderPointer()
{
    // Uses the same sorted RaycastAll as ordinary workstation drops.
    foreach (RaycastHit hit in GetPointerHits())
    {
        if (hit.collider == null) continue;
        SparkRecycleBinTarget bin =
            hit.collider.GetComponentInParent<SparkRecycleBinTarget>();
        if (bin != null && bin.isActiveAndEnabled &&
            bin.gameObject.activeInHierarchy)
            return bin;
    }
    return null;
}


        private void TryPlace(
            SparkShelfItem item,
            SparkShelfSlot slot)
        {
            if (manualPlacement == null)
            {
                Debug.LogWarning(
                    "[ShelfDrag] Manual placement missing.",
                    this);
                return;
            }

            // Existing manual placement owns level
            // permissions and destination validation.
            if (manualPlacement.SelectedItem != item)
            {
                if (!manualPlacement.SelectItem(item))
                {
                    Debug.LogWarning(
                        "[ShelfDrag] Cannot select " +
                        item.ItemId,
                        item);
                    return;
                }
            }

            bool success =
                manualPlacement.TryPlaceAt(slot);

            if (logDragEvents)
            {
                Debug.Log(
                    "[ShelfDrag] Place " +
                    item.ItemId +
                    " -> " +
                    slot.SlotId +
                    " : " +
                    (success ? "ACCEPTED" : "REJECTED"),
                    item);
            }
        }

        private void TryReturn(SparkShelfItem item)
        {
            if (objectShelf == null)
                return;

            // Preserve electrical safety checks.
            bool success =
                objectShelf.TryReturnToShelf(item);

            if (success)
                manualPlacement?.CancelSelection();

            if (logDragEvents)
            {
                Debug.Log(
                    "[ShelfDrag] Return " +
                    item.ItemId +
                    " : " +
                    (success ? "ACCEPTED" : "REJECTED"),
                    item);
            }
        }

        private SparkShelfItem FindItemUnderPointer()
        {
            RaycastHit[] hits = GetPointerHits();

            foreach (RaycastHit hit in hits)
            {
                SparkShelfItem item =
                    hit.collider.GetComponentInParent<
                        SparkShelfItem>();

                if (item != null && !item.DigitalStorageHidden)
                    return item;
            }

            return null;
        }

        private SparkShelfSlot FindWorkstationUnderPointer()
        {
            RaycastHit[] hits = GetPointerHits();

            foreach (RaycastHit hit in hits)
            {
                SparkShelfSlotClickTarget clickTarget =
                    hit.collider.GetComponentInParent<
                        SparkShelfSlotClickTarget>();

                if (clickTarget == null)
                    continue;

                SparkShelfSlot slot = clickTarget.Slot;

                if (slot == null ||
                    slot.Kind !=
                        SparkShelfSlotKind.Workstation)
                {
                    continue;
                }

                return slot;
            }

            return null;
        }

        private RaycastHit[] GetPointerHits()
        {
            if (targetCamera == null)
                return new RaycastHit[0];

            Ray ray = targetCamera.ScreenPointToRay(
                SparkBenchPointer.Position);

            RaycastHit[] hits = Physics.RaycastAll(
                ray,
                interactionDistance,
                interactionLayers,
                QueryTriggerInteraction.Ignore);

            System.Array.Sort(
                hits,
                (a, b) =>
                    a.distance.CompareTo(b.distance));

            return hits;
        }

        private bool IsPointerNearStorage(
            SparkShelfItem item)
        {
            if (item == null ||
                targetCamera == null)
                return false;

            SparkShelfSlot storage =
                item.PreferredStorageSlot;

            if (storage == null)
                return false;

            Vector3 screenPoint =
                targetCamera.WorldToScreenPoint(
                    storage.Anchor.position);

            if (screenPoint.z <= 0f)
                return false;

            return Vector2.Distance(
                SparkBenchPointer.Position,
                new Vector2(
                    screenPoint.x,
                    screenPoint.y)) <=
                storageDropRadiusPixels;
        }

       
private void CreatePreview()
{
    if (pressedItem == null) return;
    using (PreviewBuildMarker.Auto())
    {
        ReleasePreview();
        if (previewMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            previewMaterial = new Material(shader);
            previewMaterial.name = "Spark Drag Hologram (runtime owned)";
            previewMaterial.color = new Color(0f, 0.85f, 1f, 0.25f);
        }
        if (preview == null)
        {
            preview = new GameObject("Spark_Drag_Hologram");
            preview.SetActive(false);
        }
        preview.transform.position = pressedItem.transform.position;
        preview.transform.rotation = pressedItem.transform.rotation;
        preview.transform.localScale = pressedItem.transform.lossyScale;
        int used = 0;
        try
        {
            pressedItem.GetComponentsInChildren<MeshFilter>(true, sourceFilters);
            foreach (MeshFilter sourceFilter in sourceFilters)
            {
                if (sourceFilter == null || sourceFilter.sharedMesh == null) continue;
                MeshRenderer sourceRenderer = sourceFilter.GetComponent<MeshRenderer>();
                if (sourceRenderer == null || !sourceRenderer.enabled) continue;
                PreviewPart part;
                if (used < previewParts.Count)
                {
                    part = previewParts[used];
                    if (part.Object == null || part.Filter == null || part.Renderer == null)
                    {
                        if (part.Object != null) Destroy(part.Object);
                        part = CreatePreviewPart();
                        previewParts[used] = part;
                    }
                }
                else
                {
                    part = CreatePreviewPart();
                    previewParts.Add(part);
                }
                used++;
                part.Object.name = sourceFilter.gameObject.name + "_Preview";
                Transform t = part.Object.transform;
                // Retain the existing preview transform convention and appearance.
                t.position = sourceFilter.transform.position;
                t.rotation = sourceFilter.transform.rotation;
                t.localScale = sourceFilter.transform.lossyScale;
                part.Filter.sharedMesh = sourceFilter.sharedMesh;
                part.Renderer.sharedMaterial = previewMaterial;
                part.Object.SetActive(true);
            }
            preview.SetActive(true);
        }
        catch
        {
            ReleasePreview();
            throw;
        }
        finally { sourceFilters.Clear(); }
    }
    if (logDragEvents)
        Debug.Log("[ShelfDrag] Created mesh hologram for " + pressedItem.ItemId, pressedItem);
}

private PreviewPart CreatePreviewPart()
{
    var go = new GameObject("Spark_Drag_Preview", typeof(MeshFilter), typeof(MeshRenderer));
    go.transform.SetParent(preview.transform, false);
    go.SetActive(false);
    return new PreviewPart { Object = go, Filter = go.GetComponent<MeshFilter>(), Renderer = go.GetComponent<MeshRenderer>() };
}

private void ReleasePreview()
{
    using (PreviewReleaseMarker.Auto())
    {
        if (preview != null && preview.activeSelf) preview.SetActive(false);
        for (int i = previewParts.Count - 1; i >= 0; i--)
        {
            PreviewPart part = previewParts[i];
            if (part.Filter != null) part.Filter.sharedMesh = null;
            if (part.Renderer != null) part.Renderer.sharedMaterial = null;
            if (part.Object != null) part.Object.SetActive(false);
            if (i >= RetainedPreviewLimit || part.Object == null || part.Filter == null || part.Renderer == null)
            {
                if (part.Object != null) Destroy(part.Object);
                previewParts.RemoveAt(i);
            }
        }
        sourceFilters.Clear();
    }
}

private void DisposePreview()
{
    ReleasePreview();
    // Root is not parented to the gameplay object; explicitly release ownership.
    // Destroy any surviving parts even if external code deleted the root.
    foreach (PreviewPart part in previewParts)
        if (part.Object != null && (preview == null || !part.Object.transform.IsChildOf(preview.transform)))
            Destroy(part.Object);
    previewParts.Clear();
    if (preview != null) Destroy(preview);
    preview = null;
    if (previewMaterial != null) Destroy(previewMaterial);
    previewMaterial = null;
}


        private void UpdatePreviewPosition()
        {
            if (!dragging || preview == null || !preview.activeSelf ||
                targetCamera == null)
                return;

            Ray ray = targetCamera.ScreenPointToRay(
                SparkBenchPointer.Position);

            Vector3 position =
                ray.GetPoint(previewDepth);

            // Keep the hologram close to the
            // workstation when a valid slot is hovered.
            SparkShelfSlot slot =
                FindWorkstationUnderPointer();

            if (slot != null)
            {
                position = slot.Anchor.position;
            }

            preview.transform.position = position;
        }

        private bool IsPointerOverUI()
        {
#if UNITY_EDITOR
            return SparkBenchPointer.IsOverUI();
#elif UNITY_ANDROID && !UNITY_EDITOR
            return SparkBenchPointer.IsOverUI();
#else
            return EventSystem.current != null &&
                   EventSystem.current
                       .IsPointerOverGameObject();
#endif
        }

        public void CancelDrag()
        {
            Cleanup();
        }

        private void Cleanup()
        {
            pressedItem = null;
            dragging = false;
            suppressClick = false;

            // CancelDrag may be invoked every frame by the input controller.
            // Do not walk the pool when it is already inactive.
            if (preview != null && preview.activeSelf) ReleasePreview();
        }

        private void OnDisable()
        {
            Cleanup();
            DisposePreview();
        }

        private void OnDestroy() => DisposePreview();
    }
}
