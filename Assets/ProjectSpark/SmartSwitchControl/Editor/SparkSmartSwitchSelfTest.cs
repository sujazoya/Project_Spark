#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.SmartSwitchControl.Editor
{
    public static class SparkSmartSwitchSelfTest
    {
        [MenuItem("Tools/Project Spark/Smart Switch/5. Run rule and placement self-tests")]
        public static void RunMenu()
        {
            int count = RunOrThrow();
            Debug.Log("[SmartSwitch] PASS " + count + " deterministic rule/placement assertions. Native play-mode checks still required.");
        }

        public static int RunOrThrow()
        {
            int passed = 0;
            void Check(bool condition, string label)
            {
                if (!condition) throw new InvalidOperationException("[SmartSwitch] FAIL: " + label);
                passed++;
            }
            for (int mask = 0; mask < 4; mask++)
                Check(SparkSmartSwitchRules.IsWired((mask & 1) != 0, (mask & 2) != 0) == (mask == 3),
                    "connection truth table " + mask);
            for (int mask = 0; mask < 16; mask++)
                Check(SparkSmartSwitchRules.IsInteractive((mask & 1) != 0, (mask & 2) != 0,
                    (mask & 4) != 0, (mask & 8) != 0) == (mask == 7), "authority truth table " + mask);
            Rect safe = new Rect(-200, -150, 400, 300);
            Vector2 size = new Vector2(100, 50);
            var occupied = new Rect[16];
            Check(SparkSmartSwitchRules.TryPlace(new Vector2(0, 0), size, safe, occupied, 0, 8, out var a),
                "central control placed");
            occupied[0] = new Rect(a - size * .5f, size);
            Check(SparkSmartSwitchRules.TryPlace(a, size, safe, occupied, 1, 8, out var b),
                "overlapping switch moved");
            Check(!occupied[0].Overlaps(new Rect(b - size * .5f, size)), "no switch overlap");
            Check(SparkSmartSwitchRules.TryPlace(new Vector2(1000, 1000), size, safe, occupied, 0, 8, out var c),
                "off-margin anchor clamped");
            var bounded = new Rect(c - size * .5f, size);
            Check(bounded.xMin >= safe.xMin && bounded.xMax <= safe.xMax &&
                bounded.yMin >= safe.yMin && bounded.yMax <= safe.yMax, "inside safe-area");
            Check(!SparkSmartSwitchRules.TryPlace(Vector2.zero, size, new Rect(0, 0, 20, 20),
                occupied, 0, 8, out _), "not enough space");
            occupied[0] = safe;
            Check(!SparkSmartSwitchRules.TryPlace(Vector2.zero, size, safe, occupied, 1, 8, out _),
                "filled screen does not overlap");
            Vector2 normalized = SparkSmartSwitchRules.NormalizePosition(new Vector2(100, -75), safe);
            Check((normalized - new Vector2(.75f, .25f)).sqrMagnitude < .0001f, "normalized position");
            Rect rotated = new Rect(-150, -200, 300, 400);
            Check((SparkSmartSwitchRules.PositionFromNormalized(normalized, rotated) -
                new Vector2(75, -100)).sqrMagnitude < .0001f, "position adapts to changed safe area");
            Check(SparkSmartSwitchRules.NormalizePosition(new Vector2(10000, -10000), safe) ==
                new Vector2(1, 0), "pinned position clamped");
            Check(Mathf.Approximately(SparkSmartSwitchRules.ClampUserScale(-1), .75f), "minimum user scale");
            Check(Mathf.Approximately(SparkSmartSwitchRules.ClampUserScale(2), 1.6f), "maximum user scale");
            Check(Mathf.Approximately(SparkSmartSwitchRules.ClampUserScale(1), 1f), "reset scale");
            return passed;
        }
    }
}
#endif
