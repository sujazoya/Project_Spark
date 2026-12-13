using UnityEngine;

namespace ProjectSpark.HolographicViewer
{
    public sealed class HolographicViewerCamera : MonoBehaviour
    {
        [Header("Target")]
        [SerializeField] private Transform target;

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
        [SerializeField] private Vector3 defaultOffset =
            new Vector3(0f, 0.15f, 0f);

        private float targetDistance;
        private float currentDistance;
        private float distanceVelocity;

        private Vector3 targetOffset;

        private static bool IsFinite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool IsFinite(Vector3 value) =>
            IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);

        private void Awake()
        {
            targetDistance =
                Mathf.Clamp(
                    defaultDistance,
                    minDistance,
                    maxDistance
                );

            currentDistance =
                targetDistance;

            targetOffset =
                defaultOffset;
        }

        private void LateUpdate()
        {
            UpdateDistance();
            UpdatePosition();
        }

        private void UpdateDistance()
        {
            currentDistance =
                Mathf.SmoothDamp(
                    currentDistance,
                    targetDistance,
                    ref distanceVelocity,
                    zoomSmoothTime
                );
        }

        private void UpdatePosition()
        {
            if (target == null)
                return;

            Vector3 center =
                target.position + targetOffset;

            Vector3 nextPosition = center - transform.forward * currentDistance;
            if (IsFinite(nextPosition))
                transform.position = nextPosition;
        }

        public void Zoom(float wheelDelta)
        {
            if (!isActiveAndEnabled) return;
            if (!IsFinite(wheelDelta) || !IsFinite(wheelZoomSpeed)) return;
            float nextDistance = targetDistance - wheelDelta * wheelZoomSpeed;
            if (!IsFinite(nextDistance)) return;
            targetDistance = nextDistance;

            targetDistance =
                Mathf.Clamp(
                    targetDistance,
                    minDistance,
                    maxDistance
                );
        }

        public void ZoomIn()
        {
            if (TryGetComponent<ProjectSpark.Cameras.SparkGameCameraRig>(out var rig)&&rig.OwnsCamera)
            {
                rig.ZoomStep(1);
                return;
            }
            if (!isActiveAndEnabled) return;
            targetDistance -= 0.5f;

            targetDistance =
                Mathf.Clamp(
                    targetDistance,
                    minDistance,
                    maxDistance
                );
        }

        public void ZoomOut()
        {
            if (TryGetComponent<ProjectSpark.Cameras.SparkGameCameraRig>(out var rig)&&rig.OwnsCamera)
            {
                rig.ZoomStep(-1);
                return;
            }
            if (!isActiveAndEnabled) return;
            targetDistance += 0.5f;

            targetDistance =
                Mathf.Clamp(
                    targetDistance,
                    minDistance,
                    maxDistance
                );
        }

        public void Pan(Vector2 delta)
        {
            if (!isActiveAndEnabled) return;
            if (!IsFinite(delta.x) || !IsFinite(delta.y) || !IsFinite(panLimit)) return;
            Vector3 movement = transform.right * delta.x + transform.up * delta.y;
            Vector3 candidate = targetOffset - defaultOffset + movement;
            if (!IsFinite(candidate) || !IsFinite(candidate.sqrMagnitude)) return;
            Vector3 nextOffset = defaultOffset + Vector3.ClampMagnitude(
                candidate, Mathf.Max(0f, panLimit));
            if (IsFinite(nextOffset)) targetOffset = nextOffset;
        }

        public void ResetView()
        {
            if (TryGetComponent<ProjectSpark.Cameras.SparkGameCameraRig>(out var rig)&&rig.OwnsCamera)
            {
                rig.SelectView(0);
                return;
            }
            targetDistance =
                Mathf.Clamp(
                    defaultDistance,
                    minDistance,
                    maxDistance
                );

            targetOffset =
                defaultOffset;
        }

        public float GetDistance()
        {
            return targetDistance;
        }
    }
}

