using System.IO;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.GlobalServices.SDKInstaller
{
    public static class SparkSmartSDKImporterV3
    {
        private const string PackagePath =
            @"D:\SDK\GooglePlayGamesPlugin-2.3.0.unitypackage";

        [MenuItem("Project Spark/Global Services/SDK Installer/Import Google Play Games")]
        public static void ImportPlayGames()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                Debug.LogWarning("[Spark SDK] Editor is busy.");
                return;
            }

            if (!File.Exists(PackagePath))
            {
                Debug.LogError("[Spark SDK] Package not found.");
                return;
            }

            if (!EditorUtility.DisplayDialog(
                "Spark SDK Installer V3",
                "Import Google Play Games 2.3.0 without the package selection window?\n\nEnsure your project backup is ready.",
                "Import", "Cancel"))
                return;

            AssetDatabase.importPackageCompleted -= Completed;
            AssetDatabase.importPackageFailed -= Failed;
            AssetDatabase.importPackageCancelled -= Cancelled;

            AssetDatabase.importPackageCompleted += Completed;
            AssetDatabase.importPackageFailed += Failed;
            AssetDatabase.importPackageCancelled += Cancelled;

            Debug.Log("[Spark SDK] Starting non-interactive import.");

            AssetDatabase.ImportPackage(PackagePath, false);
        }

        private static void Completed(string name)
        {
            Debug.Log("[Spark SDK] Import completed: " + name);
        }

        private static void Failed(string name, string error)
        {
            Debug.LogError("[Spark SDK] Import failed: " + name + " | " + error);
        }

        private static void Cancelled(string name)
        {
            Debug.LogWarning("[Spark SDK] Import cancelled: " + name);
        }

        [MenuItem("Project Spark/Global Services/SDK Installer/Verify Google Play Games")]
        public static void VerifyPlayGames()
        {
            bool detected = false;

            foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.GetType(
                    "GooglePlayGames.PlayGamesPlatform", false) != null)
                {
                    detected = true;
                    break;
                }
            }

            if (detected)
                Debug.Log("[Spark SDK] PASS: PlayGamesPlatform type detected.");
            else
                Debug.LogError("[Spark SDK] FAIL: PlayGamesPlatform type not detected.");
        }
    }
}