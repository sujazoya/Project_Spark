using UnityEngine;

namespace ProjectSpark.Gameplay.Shelf
{
    /// <summary>Optional desktop/mobile pointer adapter. Existing interaction systems can call shelf.Touch(item) directly.</summary>
    [DisallowMultipleComponent]
    public sealed class SparkShelfPointerInteractor : MonoBehaviour
    {
        [SerializeField] private SparkObjectShelf shelf;
        [SerializeField] private Camera interactionCamera;
        [SerializeField] private LayerMask itemLayers = ~0;
        [SerializeField, Min(0.1f)] private float maximumDistance = 25f;
        [SerializeField] private bool ignorePointerOverUI = true;

        private void Reset() { interactionCamera = Camera.main; }
        private void Awake() { if (interactionCamera == null) interactionCamera = Camera.main; }
        private void Update()
        {
            if (shelf == null || interactionCamera == null) return;
            if (SparkBenchPointer.Pressed && (!ignorePointerOverUI || !SparkBenchPointer.IsOverUI()))
                TryTouch(SparkBenchPointer.Position);
        }
        private void TryTouch(Vector2 screenPoint)
        {
            Ray ray = interactionCamera.ScreenPointToRay(screenPoint);
            if (!Physics.Raycast(ray, out RaycastHit hit, maximumDistance, itemLayers, QueryTriggerInteraction.Collide)) return;
            SparkShelfItem item = hit.collider.GetComponentInParent<SparkShelfItem>();
            if (item != null && !item.DigitalStorageHidden) shelf.Touch(item);
        }
    }
}
