using UnityEngine;
using ProjectSpark.Gameplay;

namespace ProjectSpark.Scanner
{
    public sealed class ScannerCircuitTraceTest : MonoBehaviour
    {
        [SerializeField]
        private ScannerCircuitTraceController controller;

        [SerializeField, Min(0.01f)]
        private float speed = 0.4f;

        private float progress;

        private void Update()
        {
            if (!Debug.isDebugBuild) return;
            if (controller == null)
                return;

            // C = Start trace from 0
            if (SparkBenchPointer.KeyDown(KeyCode.C))
            {
                progress = 0f;

                controller.StartTrace();
            }

            // Hold C = animate 0 -> 1
            if (SparkBenchPointer.KeyHeld(KeyCode.C))
            {
                progress +=
                    speed *
                    Time.deltaTime;

                progress =
                    Mathf.Clamp01(progress);

                controller.SetProgress(
                    progress);
            }

            // X = stop/reset
            if (SparkBenchPointer.KeyDown(KeyCode.X))
            {
                progress = 0f;

                controller.StopTrace();
            }

            // Z = complete immediately
            if (SparkBenchPointer.KeyDown(KeyCode.Z))
            {
                progress = 1f;

                controller.CompleteTrace();
            }
        }
    }
}