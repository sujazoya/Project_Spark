using UnityEngine;

namespace ProjectSpark.HolographicViewer
{
    /// <summary>
    /// Controls rotation of the holographic object from mouse/touch drag input.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HolographicObjectController : MonoBehaviour
    {
        [Header("Target")]
        [SerializeField] private Transform rotationTarget;

        [Header("Rotation")]
        [SerializeField] private float rotationSensitivity = 0.25f;
        [SerializeField] private bool invertX = false;
        [SerializeField] private bool invertY = true;
        [SerializeField] private bool useWorldSpace = false;

        [Header("Limits")]
        [SerializeField] private bool clampVerticalRotation = false;
        [SerializeField] private float minVerticalAngle = -80f;
        [SerializeField] private float maxVerticalAngle = 80f;

        private bool dragging;

        private float yaw;
        private float pitch;

        private void Awake()
        {
            if (rotationTarget == null)
                rotationTarget = transform;

            ReadCurrentRotation();
        }

        private static bool IsFinite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);

        private void ReadCurrentRotation()
        {
            Vector3 euler = rotationTarget.localEulerAngles;

            yaw = IsFinite(euler.y) ? NormalizeAngle(euler.y) : 0f;
            pitch = IsFinite(euler.x) ? NormalizeAngle(euler.x) : 0f;
        }

        public void BeginDrag()
        {
            if (rotationTarget == null)
                rotationTarget = transform;

            ReadCurrentRotation();
            dragging = true;
        }

        public void EndDrag()
        {
            dragging = false;
        }

        public void RotateFromDrag(Vector2 delta)
        {
            if (rotationTarget == null)
                rotationTarget = transform;

            if (!IsFinite(delta.x) || !IsFinite(delta.y) ||
                !IsFinite(rotationSensitivity))
                return;

            if (!IsFinite(yaw) || !IsFinite(pitch))
                ReadCurrentRotation();

            float x = delta.x;
            float y = delta.y;

            if (invertX)
                x = -x;

            if (invertY)
                y = -y;

            float nextYaw = yaw + x * rotationSensitivity;
            float nextPitch = pitch + y * rotationSensitivity;
            if (!IsFinite(nextYaw) || !IsFinite(nextPitch))
                return;

            // Keep the accumulated angles bounded without changing orientation.
            yaw = NormalizeAngle(nextYaw);
            pitch = clampVerticalRotation ? nextPitch : NormalizeAngle(nextPitch);

            if (clampVerticalRotation && IsFinite(minVerticalAngle) &&
                IsFinite(maxVerticalAngle) && minVerticalAngle <= maxVerticalAngle)
            {
                pitch = Mathf.Clamp(
                    pitch,
                    minVerticalAngle,
                    maxVerticalAngle);
            }

            ApplyRotation();
        }

        private void ApplyRotation()
        {
            if (rotationTarget == null || !IsFinite(pitch) || !IsFinite(yaw))
                return;

            Quaternion rotation =
                Quaternion.Euler(
                    NormalizeAngle(pitch),
                    NormalizeAngle(yaw),
                    0f);

            if (useWorldSpace)
                rotationTarget.rotation = rotation;
            else
                rotationTarget.localRotation = rotation;
        }

        public void SetRotation(Vector3 eulerAngles)
        {
            if (rotationTarget == null)
                rotationTarget = transform;

            if (!IsFinite(eulerAngles.x) || !IsFinite(eulerAngles.y))
                return;

            yaw = NormalizeAngle(eulerAngles.y);
            pitch = NormalizeAngle(eulerAngles.x);

            if (clampVerticalRotation && IsFinite(minVerticalAngle) &&
                IsFinite(maxVerticalAngle) && minVerticalAngle <= maxVerticalAngle)
            {
                pitch = Mathf.Clamp(
                    pitch,
                    minVerticalAngle,
                    maxVerticalAngle);
            }

            ApplyRotation();
        }

        public void ResetRotation()
        {
            if (rotationTarget == null)
                rotationTarget = transform;

            yaw = 0f;
            pitch = 0f;

            ApplyRotation();
        }

        public bool IsDragging => dragging;

        private static float NormalizeAngle(float angle)
        {
            angle %= 360f;

            if (angle > 180f)
                angle -= 360f;

            if (angle < -180f)
                angle += 360f;

            return angle;
        }
    }
}