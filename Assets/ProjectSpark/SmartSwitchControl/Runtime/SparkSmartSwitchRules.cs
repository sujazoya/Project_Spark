using UnityEngine;

namespace ProjectSpark.SmartSwitchControl
{
    public static class SparkSmartSwitchRules
    {
        // A switch being open does not make the attached wires invalid.
        public static bool IsWired(bool inputConnected, bool outputConnected) =>
            inputConnected && outputConnected;

        public static bool IsInteractive(bool wired, bool active, bool stateAllowed, bool inputBlocked) =>
            wired && active && stateAllowed && !inputBlocked;

        public static float ClampUserScale(float scale) => Mathf.Clamp(scale, .75f, 1.6f);

        public static Vector2 NormalizePosition(Vector2 position, Rect safe) => new Vector2(
            Mathf.Clamp01((position.x - safe.xMin) / Mathf.Max(.001f, safe.width)),
            Mathf.Clamp01((position.y - safe.yMin) / Mathf.Max(.001f, safe.height)));

        public static Vector2 PositionFromNormalized(Vector2 position, Rect safe) => new Vector2(
            Mathf.Lerp(safe.xMin, safe.xMax, Mathf.Clamp01(position.x)),
            Mathf.Lerp(safe.yMin, safe.yMax, Mathf.Clamp01(position.y)));

        /// <summary>Find free clamped bounds near the projected object; never overlap another switch control.</summary>
        public static bool TryPlace(Vector2 anchor, Vector2 size, Rect safe,
            Rect[] occupied, int count, float gap, out Vector2 result)
        {
            result = default;
            if (size.x <= 0 || size.y <= 0 || safe.width < size.x || safe.height < size.y)
                return false;
            Vector2 half = size * .5f;
            // Primary above the object, then further up/down and to either side.
            for (int k = 0; k < 13; k++)
            {
                int dx = 0, dy = 0;
                if (k > 0)
                {
                    int ring = (k - 1) / 4 + 1;
                    switch ((k - 1) % 4)
                    {
                        case 0: dy = ring; break;
                        case 1: dy = -ring; break;
                        case 2: dx = ring; break;
                        default: dx = -ring; break;
                    }
                }
                Vector2 p = anchor + new Vector2(dx * (size.x + gap), dy * (size.y + gap));
                p.x = Mathf.Clamp(p.x, safe.xMin + half.x, safe.xMax - half.x);
                p.y = Mathf.Clamp(p.y, safe.yMin + half.y, safe.yMax - half.y);
                Rect rect = new Rect(p - half, size);
                bool collision = false;
                for (int n = 0; n < count; n++)
                {
                    Rect other = occupied[n];
                    other.xMin -= gap; other.xMax += gap;
                    other.yMin -= gap; other.yMax += gap;
                    if (rect.Overlaps(other)) { collision = true; break; }
                }
                if (!collision) { result = p; return true; }
            }
            return false;
        }
    }
}
