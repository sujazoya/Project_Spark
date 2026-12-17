using UnityEngine;
using ProjectSpark.Gameplay;

namespace ProjectSpark.Scanner
{
    public sealed class ScannerProcessTest
        : MonoBehaviour
    {
        [SerializeField]
        private ScannerProcessController controller;

        [SerializeField, Min(0.01f)]
        private float scanSpeed = 0.35f;

        private float scanProgress;

        private void Update()
        {
            if (!Debug.isDebugBuild) return;
            if (controller == null)
                return;

            // ---------------------------------------------------------
            // A = begin acquire
            // ---------------------------------------------------------

            if (SparkBenchPointer.KeyDown(
                    KeyCode.A))
            {
                controller.StartScanProcess();
            }

            // ---------------------------------------------------------
            // S = enter scan
            // ---------------------------------------------------------

            if (SparkBenchPointer.KeyDown(
                    KeyCode.S))
            {
                scanProgress = 0f;

                controller.BeginScan();
            }

            // ---------------------------------------------------------
            // Hold S = scan progress
            // ---------------------------------------------------------

            if (SparkBenchPointer.KeyHeld(KeyCode.S))
            {
                scanProgress +=
                    scanSpeed *
                    Time.deltaTime;

                scanProgress =
                    Mathf.Clamp01(
                        scanProgress);

                controller.SetScanProgress(
                    scanProgress);
            }

            // ---------------------------------------------------------
            // D = complete scan / analyze
            // ---------------------------------------------------------

            if (SparkBenchPointer.KeyDown(
                    KeyCode.D))
            {
                controller.CompleteScan();
            }

            // ---------------------------------------------------------
            // F = simulate analysis result: FAULT
            // ---------------------------------------------------------

            if (SparkBenchPointer.KeyDown(
                    KeyCode.F))
            {
                controller.CompleteAnalysis(
                    true);
            }

            // ---------------------------------------------------------
            // N = simulate analysis result: NORMAL
            // ---------------------------------------------------------

            if (SparkBenchPointer.KeyDown(
                    KeyCode.N))
            {
                controller.CompleteAnalysis(
                    false);
            }

            // ---------------------------------------------------------
            // R = result
            // ---------------------------------------------------------

            if (SparkBenchPointer.KeyDown(
                    KeyCode.R))
            {
                controller.ShowResult();
            }

            // ---------------------------------------------------------
            // X = reset
            // ---------------------------------------------------------

            if (SparkBenchPointer.KeyDown(
                    KeyCode.X))
            {
                controller.ResetVisualSystems();
            }
        }
    }
}