using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using ProjectSpark.GlobalServices.EditorTools;
using ProjectSpark.GlobalServices.Identity;
using ProjectSpark.GlobalServices.Identity.EditorTools;
using ProjectSpark.GlobalServices.PlatformPreparation;

namespace ProjectSpark.GlobalServices.SDKInstaller
{
    public static partial class SparkSmartSDKImporterV3
    {
        private const string GlobalRoot = "Assets/ProjectSpark/GlobalServices";
        private const string Evidence = "Reports/SparkGlobalServices/SDKRecovery/UnityEditorEvidence.txt";
        private const string Offline = "SparkSdkVerification.Offline";
        private const string GuestKey = "ProjectSpark.Identity.V2.LocalGuest.Editor";
        private const string SetupMenu = "Window/Google Play Games/Setup/Android setup...";
        private const string MainMenu = "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";

        [InitializeOnLoadMethod]
        private static void InitializeVerification()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += PollVerificationRequest;
        }

        private static double nextPoll;
        private static void PollVerificationRequest()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            const string path = "Logs/SparkSDKVerification.request";
            if (!File.Exists(path)) return;
            string action = File.ReadAllText(path).Trim();
            File.Delete(path);
            try
            {
                switch (action)
                {
                    case "compile-adapters": ConfigureAndroidAdapters(); break;
                    case "verify": VerifyInstalledServices(); break;
                    case "offline": VerifyOfflineGuest(); break;
                    case "resolve":
                        WriteEvidence("EDM Force Resolve dispatched=" +
                            EditorApplication.ExecuteMenuItem("Assets/External Dependency Manager/Android Resolver/Force Resolve"));
                        break;
                }
            }
            catch (Exception ex)
            {
                WriteEvidence($"{action}: {ex.GetType().Name}");
                Debug.LogWarning($"[Spark SDK] Verification step {action} reported {ex.GetType().Name}.");
            }
        }

        [MenuItem("Project Spark/Global Services/SDK Installer/Run Integration Verification")]
        public static void VerifyInstalledServices()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Evidence));
            File.WriteAllText(Evidence, $"Unity {Application.unityVersion} / {EditorUserBuildSettings.activeBuildTarget} / {DateTimeOffset.Now:O}\n");
            VerifyPlayGames();
            var provider = SparkIdentityEditor.FindType("ProjectSpark.GlobalServices.Identity.SparkFirebasePlayGamesProvider");
            var runtime = SparkIdentityEditor.FindType("GooglePlayGames.PlayGamesPlatform");
            var setup = SparkIdentityEditor.FindType("GooglePlayGames.Editor.GPGSAndroidSetupUI");
            var firebase = SparkIdentityEditor.FindType("Firebase.Auth.FirebaseAuth");
            var config = AssetDatabase.LoadAssetAtPath<SparkIdentitySettings>(GlobalRoot + "/Resources/SparkIdentitySettings.asset");
            WriteEvidence($"Assemblies: Firebase={firebase?.Assembly.GetName().Name}, PlayGames={runtime?.Assembly.GetName().Name}, Setup={setup?.Assembly.GetName().Name}");
            WriteEvidence($"Credential bridge={SparkIdentityEditor.PlayGamesBridgePresent}, Identity provider compiled={provider != null}, Play Games fields compiled={provider?.GetField("platform", BindingFlags.Instance | BindingFlags.NonPublic) != null}");
            WriteEvidence($"Android package={PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android)}, target={(int)PlayerSettings.Android.targetSdkVersion}, min={(int)PlayerSettings.Android.minSdkVersion}, architecture={PlayerSettings.Android.targetArchitectures}, backend={PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android)}");
            WriteEvidence($"Unity compiling={EditorApplication.isCompiling}, playing={EditorApplication.isPlaying}, saved MainMenu digest={MainMenuDigest()}");
            SparkServiceSelfTests.Run();
            var preparation = ScriptableObject.CreateInstance<SparkAndroidPlatformPreparation>();
            try
            {
                typeof(SparkAndroidPlatformPreparation).GetMethod("Tests", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(preparation, null);
            }
            finally { UnityEngine.Object.DestroyImmediate(preparation); }
            SparkIdentityEditor.Tests();
            SparkIdentityEditor.Audit(config);

            var prior = Resources.FindObjectsOfTypeAll<EditorWindow>();
            if (setup != null)
            {
                WriteEvidence("Android Setup menu execution=" + EditorApplication.ExecuteMenuItem(SetupMenu));
                var window = Resources.FindObjectsOfTypeAll<EditorWindow>().FirstOrDefault(setup.IsInstanceOfType);
                WriteEvidence("Actual Android Setup window=" + (window != null));
                if (window && !prior.Contains(window)) window.Close();
            }
            SparkIdentityEditor.Open();
            var identity = Resources.FindObjectsOfTypeAll<SparkIdentityEditor>().FirstOrDefault();
            WriteEvidence("Actual Identity Control Center window=" + (identity != null));
            if (identity && !prior.Contains(identity)) identity.Close();
        }

        [MenuItem("Project Spark/Global Services/SDK Installer/Verify Offline Guest in Play Mode")]
        public static void VerifyOfflineGuest()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != MainMenu || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isUpdating || EditorApplication.isCompiling)
            {
                WriteEvidence("Offline fixture did not start. It requires MainMenu open in idle Edit Mode.");
                return;
            }
            SessionState.SetBool(Offline, true);
            SessionState.SetString(Offline + ".previous", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) ?? "");
            SessionState.SetString(Offline + ".digest", MainMenuDigest());
            SessionState.SetBool(Offline + ".dirty", scene.isDirty);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenu);
            EditorApplication.EnterPlaymode();
        }

        private static async void OnPlayMode(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Offline, false)) return;
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(Offline + ".previous", ""));
                WriteEvidence("Saved MainMenu bytes unchanged=" + (MainMenuDigest() == SessionState.GetString(Offline + ".digest", "")));
                WriteEvidence("Open MainMenu preserved=" + (EditorSceneManager.GetActiveScene().path == MainMenu &&
                    EditorSceneManager.GetActiveScene().isDirty == SessionState.GetBool(Offline + ".dirty", false)));
                SessionState.EraseBool(Offline);
                return;
            }
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            bool hadKey = PlayerPrefs.HasKey(GuestKey);
            string previous = PlayerPrefs.GetString(GuestKey, "");
            try
            {
                var owner = SparkIdentityManager.GetOrCreate();
                bool offline = SparkIdentityRules.ValidGuest(owner.LocalGuestId) &&
                    owner == SparkIdentityManager.GetOrCreate() && PlayerPrefs.GetString(GuestKey, "") == owner.LocalGuestId;
                var guard = await owner.InitializeCloudAsync();
                WriteEvidence($"Play Mode local guest={offline}, Editor cloud guard={!guard && !owner.CloudReady && !owner.PlayGamesAvailable}, released operation={ !owner.Busy }");
            }
            catch (Exception ex) { WriteEvidence("Offline fixture failed: " + ex.GetType().Name); }
            finally
            {
                if (hadKey) PlayerPrefs.SetString(GuestKey, previous);
                else PlayerPrefs.DeleteKey(GuestKey);
                PlayerPrefs.Save();
                WriteEvidence("Isolated guest preference restored=" + (PlayerPrefs.HasKey(GuestKey) == hadKey &&
                    PlayerPrefs.GetString(GuestKey, "") == previous));
                EditorApplication.delayCall += EditorApplication.ExitPlaymode;
            }
        }

        private static string MainMenuDigest()
        {
            using var algorithm = SHA256.Create();
            using var file = File.OpenRead(MainMenu);
            return BitConverter.ToString(algorithm.ComputeHash(file)).Replace("-", "");
        }

        private static void WriteEvidence(string line)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Evidence));
            File.AppendAllText(Evidence, line + Environment.NewLine);
        }
    }
}
