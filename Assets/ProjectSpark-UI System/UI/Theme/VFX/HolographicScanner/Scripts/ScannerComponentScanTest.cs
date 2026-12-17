using UnityEngine;
using ProjectSpark.Gameplay;

namespace ProjectSpark.Scanner
{
    public sealed class ScannerComponentScanTest : MonoBehaviour
    {
        [SerializeField]
        private ScannerComponentScanController controller;

        [SerializeField, Min(0.01f)]
        private float speed = 0.25f;

        private float progress;

        private void Update()
        {
            if (!Debug.isDebugBuild) return;
            if (controller == null)
                return;

            if (SparkBenchPointer.KeyDown(KeyCode.V))
            {
                progress = 0f;
            }

            if (SparkBenchPointer.KeyHeld(KeyCode.V))
            {
                progress += speed * Time.deltaTime;
                progress = Mathf.Clamp01(progress);

                controller.SetProgress(progress);
            }

            if (SparkBenchPointer.KeyDown(KeyCode.B))
            {
                progress = 0f;
                controller.ResetScan();
            }

            if (SparkBenchPointer.KeyDown(KeyCode.N))
            {
                progress = 1f;
                controller.CompleteScan();
            }
        }
    }
}