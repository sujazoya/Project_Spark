using UnityEngine;
using ProjectSpark.Gameplay;

namespace ProjectSpark.Scanner
{
    public sealed class ScannerReconstructionTest_2
        : MonoBehaviour
    {
        [SerializeField]
        private ScannerReconstructionController_2 controller;

        [SerializeField, Min(0.01f)]
        private float speed = 0.25f;

        private float progress;

        private void Update()
        {
            if (!Debug.isDebugBuild) return;
            if (controller == null)
                return;

            if (SparkBenchPointer.KeyDown(
                    KeyCode.C))
            {
                progress = 0f;

                controller
                    .StartReconstruction();
            }

            if (SparkBenchPointer.KeyHeld(
                    KeyCode.C))
            {
                progress +=
                    speed *
                    Time.deltaTime;

                progress =
                    Mathf.Clamp01(
                        progress);

                controller.SetProgress(
                    progress);
            }

            if (SparkBenchPointer.KeyDown(
                    KeyCode.X))
            {
                progress = 0f;

                controller
                    .StopReconstruction();
            }

            if (SparkBenchPointer.KeyDown(
                    KeyCode.Z))
            {
                progress = 1f;

                controller
                    .CompleteReconstruction();
            }
        }
    }
}