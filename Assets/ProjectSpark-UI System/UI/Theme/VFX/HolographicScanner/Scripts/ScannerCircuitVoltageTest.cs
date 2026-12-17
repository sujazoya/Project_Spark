using UnityEngine;
using ProjectSpark.Gameplay;
using AAAUI.VFX;
namespace ProjectSpark.Scanner
{
    public sealed class ScannerCircuitVoltageTest
        : MonoBehaviour
    {
        [SerializeField]
        private SignalPath_Manager pathManager;

        [SerializeField]
        private ScannerCircuitVoltageController controller;

        [SerializeField]
        private float testVoltage = 12f;

        private int selectedPath;

        private void Update()
        {
            if (!Debug.isDebugBuild) return;
            if (pathManager == null ||
                controller == null)
            {
                return;
            }

            SignalPath[] paths =
                pathManager.Paths;

            if (paths == null ||
                paths.Length == 0)
            {
                return;
            }

            selectedPath =
                Mathf.Clamp(
                    selectedPath,
                    0,
                    paths.Length - 1);

            if (SparkBenchPointer.KeyDown(
                    KeyCode.LeftArrow))
            {
                selectedPath--;

                if (selectedPath < 0)
                    selectedPath =
                        paths.Length - 1;
            }

            if (SparkBenchPointer.KeyDown(
                    KeyCode.RightArrow))
            {
                selectedPath++;

                if (selectedPath >= paths.Length)
                    selectedPath = 0;
            }

            // ---------------------------------------------------------
            // V = apply test voltage
            // ---------------------------------------------------------

            if (SparkBenchPointer.KeyDown(
                    KeyCode.V))
            {
                controller.SetVoltage(
                    paths[selectedPath],
                    testVoltage);
            }

            // ---------------------------------------------------------
            // B = clear selected path
            // ---------------------------------------------------------

            if (SparkBenchPointer.KeyDown(
                    KeyCode.B))
            {
                controller.ClearVoltage(
                    paths[selectedPath]);
            }

            // ---------------------------------------------------------
            // N = double test voltage
            // ---------------------------------------------------------

            if (SparkBenchPointer.KeyDown(
                    KeyCode.N))
            {
                testVoltage *= 2f;

                if (testVoltage > 24f)
                    testVoltage = 3f;

                controller.SetVoltage(
                    paths[selectedPath],
                    testVoltage);
            }

            // ---------------------------------------------------------
            // M = clear all
            // ---------------------------------------------------------

            if (SparkBenchPointer.KeyDown(
                    KeyCode.M))
            {
                controller.ClearAllVoltage();
            }
        }
    }
}