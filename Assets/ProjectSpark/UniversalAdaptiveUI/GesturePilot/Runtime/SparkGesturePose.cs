using UnityEngine;

namespace ProjectSpark.AdaptiveUI.GesturePilot
{
    public static class SparkGesturePose
    {
        public static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        public static bool Finite(Vector2 v) => Finite(v.x) && Finite(v.y);
        public static bool Valid(Rect r) => Finite(r.min) && Finite(r.max) && r.width > .01f && r.height > .01f;

        public static Vector2 ClampCenter(Vector2 center, Vector2 halfExtent, Rect safe)
        {
            if (!Valid(safe)) return Vector2.zero;
            if (!Finite(center)) center = safe.center;
            if (!Finite(halfExtent)) return safe.center;
            halfExtent = Vector2.Max(Vector2.zero, halfExtent);
            return new Vector2(
                halfExtent.x * 2f >= safe.width ? safe.center.x : Mathf.Clamp(center.x, safe.xMin + halfExtent.x, safe.xMax - halfExtent.x),
                halfExtent.y * 2f >= safe.height ? safe.center.y : Mathf.Clamp(center.y, safe.yMin + halfExtent.y, safe.yMax - halfExtent.y));
        }

        public static float FitScale(Vector2 baseSize, Rect safe, float desired, float min, float max)
        {
            if (!Valid(safe) || !Finite(baseSize) || baseSize.x <= .01f || baseSize.y <= .01f) return 0f;
            if (!Finite(min) || !Finite(max) || min <= 0f || max < min) return 0f;
            float cap = Mathf.Min(max, Mathf.Min(safe.width / baseSize.x, safe.height / baseSize.y));
            if (!Finite(cap) || cap <= 0f) return 0f;
            return Mathf.Clamp(Finite(desired) ? desired : 1f, Mathf.Min(min, cap), cap);
        }

        public static float PinchScale(float initialScale, float initialDistance, float currentDistance)
        {
            if (!Finite(initialScale) || initialScale <= 0f) initialScale = 1f;
            if (!Finite(initialDistance) || !Finite(currentDistance) || initialDistance <= .01f || currentDistance < 0f) return initialScale;
            float result = initialScale * currentDistance / initialDistance;
            return Finite(result) ? result : initialScale;
        }

        public static Vector2 Normalize(Vector2 center, Rect safe)
        {
            if (!Valid(safe) || !Finite(center)) return new Vector2(.5f,.5f);
            return new Vector2(Mathf.Clamp01((center.x-safe.xMin)/safe.width),
                               Mathf.Clamp01((center.y-safe.yMin)/safe.height));
        }

        public static Vector2 Denormalize(Vector2 uv, Rect safe)
        {
            if (!Valid(safe)) return Vector2.zero;
            if (!Finite(uv)) uv = new Vector2(.5f,.5f);
            return safe.min + Vector2.Scale(safe.size, new Vector2(Mathf.Clamp01(uv.x),Mathf.Clamp01(uv.y)));
        }
    }
}
