using UnityEngine;
using ProjectSpark.Gameplay;

namespace ProjectSpark.Scanner
{
    public sealed class ScannerReconstructionTest : MonoBehaviour
    {
        [SerializeField]
        private ScannerReconstructionController controller;

        private void Update()
        {
            if (!Debug.isDebugBuild) return;
            if (controller == null)
                return;

            if (SparkBenchPointer.KeyDown(KeyCode.R))
                controller.StartReconstruction();

            if (SparkBenchPointer.KeyDown(KeyCode.T))
                controller.CompleteReconstruction();

            if (SparkBenchPointer.KeyDown(KeyCode.Y))
                controller.ResetReconstruction();
        }
    }
}