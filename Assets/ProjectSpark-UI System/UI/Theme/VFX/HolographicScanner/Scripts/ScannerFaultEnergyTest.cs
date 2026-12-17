using UnityEngine;
using ProjectSpark.Gameplay;
using AAAUI.VFX;

namespace ProjectSpark.Scanner
{
    public sealed class ScannerFaultEnergyTest
        : MonoBehaviour
    {
        [SerializeField]
        private SignalPath_Manager pathManager;

        [SerializeField]
        private ScannerFaultEnergyController controller;

        [SerializeField, Range(0f, 1f)]
        private float faultPosition = 0.5f;

        [SerializeField, Range(0f, 1f)]
        private float severity = 1f;

        [SerializeField, Range(0f, 1f)]
        private float energy = 1f;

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

            if (SparkBenchPointer.KeyDown(KeyCode.LeftArrow))
            {
                selectedPath--;

                if (selectedPath < 0)
                    selectedPath =
                        paths.Length - 1;
            }

            if (SparkBenchPointer.KeyDown(KeyCode.RightArrow))
            {
                selectedPath++;

                if (selectedPath >= paths.Length)
                    selectedPath = 0;
            }

            // F = activate
            if (SparkBenchPointer.KeyDown(KeyCode.F))
            {
                controller.SetFaultEnergy(
                    paths[selectedPath],
                    true,
                    faultPosition,
                    severity,
                    energy);
            }

            // G = clear selected
            if (SparkBenchPointer.KeyDown(KeyCode.G))
            {
                controller.ClearFaultEnergy(
                    paths[selectedPath]);
            }

            // H = clear all
            if (SparkBenchPointer.KeyDown(KeyCode.H))
            {
                controller.ClearAll();
            }

            // Up = stronger
            if (SparkBenchPointer.KeyDown(KeyCode.UpArrow))
            {
                energy += 0.1f;
                energy = Mathf.Clamp01(energy);

                controller.SetFaultEnergy(
                    paths[selectedPath],
                    true,
                    faultPosition,
                    severity,
                    energy);
            }

            // Down = weaker
            if (SparkBenchPointer.KeyDown(KeyCode.DownArrow))
            {
                energy -= 0.1f;
                energy = Mathf.Clamp01(energy);

                controller.SetFaultEnergy(
                    paths[selectedPath],
                    true,
                    faultPosition,
                    severity,
                    energy);
            }
        }
    }
}