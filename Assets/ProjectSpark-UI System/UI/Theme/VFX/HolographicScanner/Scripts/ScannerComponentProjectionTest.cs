using UnityEngine;
using ProjectSpark.Gameplay;

namespace ProjectSpark.Scanner
{
    public sealed class ScannerComponentProjectionTest
        : MonoBehaviour
    {
        [SerializeField]
        private ScannerComponentTarget target;

        [SerializeField, Min(0.01f)]
        private float projectionSpeed = 0.5f;

        private float projectionProgress;

        private void Update()
        {
            if (!Debug.isDebugBuild) return;
            if (target == null)
                return;

            // -------------------------------------------------------------
            // P = start / animate projection
            // -------------------------------------------------------------

            if (SparkBenchPointer.KeyDown(KeyCode.P))
            {
                projectionProgress = 0f;

                target.SetIdentified(true);
                target.SetProjectionVisible(true);
                target.SetProjectionProgress(0f);
            }

            if (SparkBenchPointer.KeyHeld(KeyCode.P))
            {
                projectionProgress +=
                    projectionSpeed *
                    Time.deltaTime;

                projectionProgress =
                    Mathf.Clamp01(
                        projectionProgress);

                target.SetProjectionProgress(
                    projectionProgress);
            }

            // -------------------------------------------------------------
            // O = disable projection
            // -------------------------------------------------------------

            if (SparkBenchPointer.KeyDown(KeyCode.O))
            {
                projectionProgress = 0f;

                target.SetProjectionProgress(0f);
                target.SetProjectionVisible(false);
            }

            // -------------------------------------------------------------
            // I = complete projection
            // -------------------------------------------------------------

            if (SparkBenchPointer.KeyDown(KeyCode.I))
            {
                projectionProgress = 1f;

                target.SetProjectionVisible(true);
                target.SetProjectionProgress(1f);
            }
        }
    }
}