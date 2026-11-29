using UnityEngine;
using ProjectSpark.Gameplay;

namespace ProjectSpark.ScreenRaySafety
{
    /// <summary>
    /// Guards screen raycasts against invalid input. This does not create synthetic
    /// pointer coordinates or bypass native tool authorization/physics.
    /// </summary>
    public static class SparkSafeScreenRay
    {
        public static bool TryCreate(Camera camera, Vector2 screenPosition, out Ray ray)
        {
            ray = default;
            if (camera == null || !camera.isActiveAndEnabled)
                return false;

            if (!IsFinite(screenPosition))
                return false;

            Rect pixelRect = camera.pixelRect;
            if (!IsFinite(pixelRect.min) || !IsFinite(pixelRect.max) ||
                pixelRect.width <= 0f || pixelRect.height <= 0f ||
                !pixelRect.Contains(screenPosition))
                return false;

            ray = camera.ScreenPointToRay(screenPosition);
            return true;
        }

        /// <summary>Read the active pointer without invoking a disabled legacy input backend.</summary>
        public static bool TryGetPointerRay(Camera camera, out Ray ray)
        {
            ray = default;
            return SparkBenchPointer.TryGetPosition(out var position) && TryCreate(camera, position, out ray);
        }

        internal static bool IsFinite(Vector2 point) =>
            !float.IsNaN(point.x) && !float.IsInfinity(point.x) &&
            !float.IsNaN(point.y) && !float.IsInfinity(point.y);
    }
}
