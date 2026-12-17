using UnityEngine;
using ProjectSpark.Gameplay;

namespace ProjectSpark.Scanner
{
    public sealed class ScannerScanPlaneTest : MonoBehaviour
    {
        [SerializeField]
        private ScannerScanPlaneController controller;

        private void Update()
        {
            if (!Debug.isDebugBuild) return;
            if (controller == null)
                return;

            if (SparkBenchPointer.KeyDown(KeyCode.Space))
                controller.StartScan();

            if (SparkBenchPointer.KeyUp(KeyCode.Space))
                controller.StopScan();
        }
    }
}