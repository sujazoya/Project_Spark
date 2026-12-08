using UnityEngine;

namespace ProjectSpark.Gameplay.Level01
{
    // The original Level 01 fixture rating is distinct from the source prefab's battery rating.
    // Only SparkBattery supplies voltage to the project solver.
    public sealed class BatteryController : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float voltage = 1.5f;
        [SerializeField] private SparkTerminal positive;
        [SerializeField] private SparkTerminal negative;

        public float Voltage => voltage;
        public SparkTerminal Positive => positive;
        public SparkTerminal Negative => negative;
    }
}
