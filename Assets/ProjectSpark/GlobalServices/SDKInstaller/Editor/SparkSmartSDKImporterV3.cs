using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using ProjectSpark.GlobalServices.Identity.EditorTools;

namespace ProjectSpark.GlobalServices.SDKInstaller
{
    public static partial class SparkSmartSDKImporterV3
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

            if (File.Exists("Assets/GooglePlayGames/com.google.play.games/Runtime/Google.Play.Games.asmdef"))
            {
                VerifyPlayGames();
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
            Debug.Log("[Spark SDK] Unity reported import completion for " + name +
                      ". Verify SDK types after compilation.");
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
            var platform = SparkIdentityEditor.FindType("GooglePlayGames.PlayGamesPlatform");
            var status = SparkIdentityEditor.FindType("GooglePlayGames.BasicApi.SignInStatus");
            var setup = SparkIdentityEditor.FindType("GooglePlayGames.Editor.GPGSAndroidSetupUI");
            bool v2 = status != null && platform?.GetMethod("ManuallyAuthenticate",
                new[] { typeof(Action<>).MakeGenericType(status) }) != null &&
                platform.GetMethod("RequestServerSideAccess", new[] { typeof(bool), typeof(Action<string>) }) != null;
            const string path = "Assets/GooglePlayGames/com.google.play.games/package.json";
            var manifest = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            var package = manifest ? JsonUtility.FromJson<PackageVersion>(manifest.text) : null;
            Debug.Log($"[Spark SDK] Play Games package: {package?.version ?? "manifest unavailable"}; " +
                      $"runtime assembly: {platform?.Assembly.GetName().Name ?? "missing"}; " +
                      $"v2 API: {v2}; Android setup type: {setup != null}; " +
                      $"Firebase Auth: {SparkIdentityEditor.FirebasePresent}; " +
                      $"Firebase credential bridge: {SparkIdentityEditor.PlayGamesBridgePresent}.");
        }

        [MenuItem("Project Spark/Global Services/SDK Installer/Configure Android Adapter Compilation")]
        public static void ConfigureAndroidAdapters()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorApplication.isUpdating || EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                return;
            var target = NamedBuildTarget.Android;
            var prior = PlayerSettings.GetScriptingDefineSymbols(target);
            var symbols = prior.Split(';').Where(symbol => symbol.Length > 0).ToList();
            if (!SparkIdentityEditor.FirebasePresent)
            {
                Debug.LogWarning("[Spark SDK] Firebase Authentication assembly unavailable.");
                return;
            }
            if (!symbols.Contains(SparkIdentityEditor.FirebaseSymbol)) symbols.Add(SparkIdentityEditor.FirebaseSymbol);
            if (SparkIdentityEditor.PlayGamesPresent && SparkIdentityEditor.PlayGamesBridgePresent &&
                !symbols.Contains(SparkIdentityEditor.PlayGamesSymbol)) symbols.Add(SparkIdentityEditor.PlayGamesSymbol);
            var updated = string.Join(";", symbols);
            if (prior != updated) PlayerSettings.SetScriptingDefineSymbols(target, updated);
            Debug.Log("[Spark SDK] Android adapter compilation configured. Staging permission unchanged.");
        }

        [Serializable]
        private sealed class PackageVersion
        {
            public string version;
        }
    }
}
