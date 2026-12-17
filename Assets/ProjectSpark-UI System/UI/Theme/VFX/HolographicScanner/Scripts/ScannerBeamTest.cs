using UnityEngine;
using ProjectSpark.Gameplay;

namespace ProjectSpark.Scanner
{
    public sealed class ScannerBeamTest : MonoBehaviour
    {
        [SerializeField] private ScannerBeamController beam;

        private void Update()
        {
            if (!Debug.isDebugBuild) return;
            if (beam == null)
                return;

            if (SparkBenchPointer.KeyDown(KeyCode.Space))
                beam.Activate();

            if (SparkBenchPointer.KeyUp(KeyCode.Space))
                beam.Deactivate();
        }
    }
}