using UnityEngine;
using ProjectSpark.Gameplay;

namespace ProjectSpark.Scanner
{
    public sealed class ScannerStateTransitionTest
        : MonoBehaviour
    {
        [SerializeField]
        private ScannerStateTransitionController controller;

        // Number keys belong to tool selection during gameplay.
        [SerializeField] private bool enableTestShortcuts;

        private void Update()
        {
            if (!Debug.isDebugBuild || !enableTestShortcuts) return;
            if (controller == null)
                return;

            if (SparkBenchPointer.KeyDown(KeyCode.Alpha1))
            {
                controller.TransitionTo(
                    ScannerState.Acquire);
            }

            if (SparkBenchPointer.KeyDown(KeyCode.Alpha2))
            {
                controller.TransitionTo(
                    ScannerState.Scan);
            }

            if (SparkBenchPointer.KeyDown(KeyCode.Alpha3))
            {
                controller.TransitionTo(
                    ScannerState.Analyze);
            }

            if (SparkBenchPointer.KeyDown(KeyCode.Alpha4))
            {
                controller.TransitionTo(
                    ScannerState.Result);
            }
        }
    }
}