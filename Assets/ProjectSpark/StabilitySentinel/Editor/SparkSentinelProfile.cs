#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using ProjectSpark.Gameplay;
using ProjectSpark.GlobalServices.NativeProgression;
using ProjectSpark.GlobalServices.RemoteConfigV1091;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using static ProjectSpark.Stability.Sentinel.Editor.SparkSentinelWindowsSave;

namespace ProjectSpark.Stability.Sentinel.Editor
{
    [InitializeOnLoad]
    internal static class SparkSentinelProfile
    {
        const string MainMenu = "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";
        const string JournalName = "SparkSentinelSession.json";
        const string StateKey = "ProjectSpark.Sentinel.Isolated";
        const ulong GiB = 1024UL * 1024 * 1024;
        const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly string Root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        static readonly DirectoryInfo Parent = Directory.GetParent(Root);
        static string Product => Path.GetFileName(Root);
        static string Journal => Path.Combine(Root, JournalName);
        static string Evidence => Path.Combine(Root, "Reports", "Spark_Master_Certification");

        [Serializable]
        sealed class Session
        {
            public string job, phase, startedUtc, endedUtc, reportPath, checkerResult, note, evidenceLabel;
            public string ramWaitStartedUtc;
            public double availableRamGiB;
            public string originalBefore, originalAfter, mainMenuBefore, mainMenuAfter;
            public bool playerPrefsIsolated, persistentPathIsolated, originalDataUnchanged, buildPerformed;
            public bool editCleanupRequested, playCleanupRequested;
        }

        static Session session;
        static double nextPoll, deadline;
        static int startupFrame;
        static bool quitAfter;
        static Task nativeChecks;
        static bool StartedFromSupervisor => Environment.GetCommandLineArgs().Contains("-sparkSentinelSession");
        internal static bool Verified => StartedFromSupervisor && SessionState.GetBool(StateKey, false) &&
            IsSandbox && RemoteV1091Signed.GatesClosed;
        static bool IsSandbox => Application.platform == RuntimePlatform.WindowsEditor &&
            Parent?.Name == "SparkCertificationSandbox" && Product.StartsWith("Sentinel-", StringComparison.Ordinal) &&
            Guid.TryParseExact(Product.Substring("Sentinel-".Length), "N", out _) &&
            Application.companyName == Company && Application.productName == Product;

        [MenuItem("Project Spark/Stability/Verify Sentinel Save Guards")]
        internal static void VerifySaveGuards()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string before = HashOriginalProfile();
            const string expected = "sentinel";
            bool productionDenied = !IsSandbox && !Verified;
            bool checks = productionDenied && before == HashOriginalProfile() &&
                MatchesRegistryString(Encoding.UTF8.GetBytes(expected + "\0"), expected) &&
                !MatchesRegistryString(Encoding.UTF8.GetBytes("other\0"), expected);
            Directory.CreateDirectory(Evidence);
            File.WriteAllLines(Path.Combine(Evidence, "SaveGuardEditMode.txt"), new[]
            {
                $"Unity={Application.unityVersion}", $"ProductionProjectDenied={productionDenied}",
                $"OriginalProfileSHA256={before}", $"GuardChecksPassed={checks}",
                "Scope=Read-only guard tests and native string encoding checks. Clone write canaries require a sandbox session."
            });
        }

        internal static string LaunchFromDashboard()
        {
            if (IsSandbox || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorApplication.isUpdating || PrefabStageUtility.GetCurrentPrefabStage() != null)
                return "Use idle Edit Mode in the original project to launch a new verified test profile.";
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    return "Save or discard open scene edits in Unity before launching the isolated profile.";
            if (!EditorUtility.DisplayDialog("Run isolated Sentinel certification",
                "This closes the original Editor normally and starts a separate test project.",
                "Launch isolated profile", "Cancel")) return "Launch canceled.";
            var script = Path.Combine(Root, "Tools", "Invoke-SparkCertification.ps1");
            if (!File.Exists(script)) return "The Sentinel supervisor script is missing.";
            using var current = System.Diagnostics.Process.GetCurrentProcess();
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -NonInteractive -File \"{script}\" -Job sentinel -WarmCache -WaitForEditorPid {current.Id}",
                WorkingDirectory = Root,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden
            });
            EditorApplication.Exit(0);
            return "Waiting for the original Editor to close.";
        }

        static SparkSentinelProfile()
        {
            if (!StartedFromSupervisor) return;
            EditorApplication.update += Update;
            EditorApplication.playModeStateChanged += PlayModeChanged;
            EditorApplication.quitting += OnQuit;
        }

        static void Update()
        {
            if (EditorApplication.timeSinceStartup < nextPoll ||
                EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            nextPoll = EditorApplication.timeSinceStartup + 0.5;
            try
            {
                session ??= JsonUtility.FromJson<Session>(File.ReadAllText(Journal));
                switch (session.phase)
                {
                    case "READY":
                    case "WAITING_FOR_RAM":
                        if (session.job == "v132-native" && !EditorUtility.scriptCompilationFailed)
                        {
                            Require(IsSandbox && !EditorApplication.isPlayingOrWillChangePlaymode,
                                "Identity checks require isolated Edit Mode");
                            string result = Path.Combine(Root, "V13_2_Identity_Policy_Tests.json");
                            if (!File.Exists(result))
                                ProjectSpark.GlobalServices.NativeIdentity.EditorTools.SparkNativeIdentityWindow.RunPolicyTests(result, out _);
                        }
                        if (WaitForRam()) Start();
                        else nextPoll = EditorApplication.timeSinceStartup + 5;
                        break;
                    case "ENTERING":
                        Require(SessionState.GetBool(StateKey, false), "Previous Editor process interrupted the session");
                        if (EditorApplication.isPlaying) { startupFrame = Time.frameCount; Transition("BOOTING"); }
                        else if (!EditorApplication.isPlayingOrWillChangePlaymode)
                            throw new InvalidOperationException("Play Mode was not entered");
                        break;
                    case "BOOTING":
                        Require(Verified && EditorApplication.isPlaying, "Play Mode or the isolated profile was lost");
                        if (Time.frameCount >= startupFrame + 10)
                        {
                            ulong free = (ulong)Call(typeof(SparkSentinelR65), "Free");
                            Require(free >= 3 * GiB, "RAM fell below the Play Mode safety limit");
                            // Integrity checks and diagnostic setup run after this sample. Leave
                            // headroom for those operations before the checker's separate 5 GiB gate.
                            ulong startThreshold = session.job == "baseline" ? 4 * GiB : 5 * GiB;
                            if (session.job is "sentinel" or "hotspots") startThreshold += GiB / 2;
                            session.availableRamGiB = free / (double)GiB;
                            if (free >= startThreshold)
                                RunJob();
                            else
                            {
                                if (session.job != "baseline" && !session.playCleanupRequested)
                                {
                                    session.playCleanupRequested = true;
                                    Resources.UnloadUnusedAssets();
                                    Transition("BOOTING");
                                }
                                Require(DateTimeOffset.UtcNow - DateTimeOffset.Parse(session.startedUtc,
                                    System.Globalization.CultureInfo.InvariantCulture) < TimeSpan.FromMinutes(3),
                                    $"The game started but RAM did not reach {startThreshold / (double)GiB:0.0} GiB before the checker (last sample {session.availableRamGiB:0.000} GiB)");
                                nextPoll = EditorApplication.timeSinceStartup + 5;
                            }
                        }
                        break;
                    case "RUNNING": CheckJob(); break;
                    case "NATIVE":
                        Require(Verified && EditorApplication.isPlaying && nativeChecks != null,
                            "Native checks were interrupted");
                        if (nativeChecks.IsCompleted)
                        {
                            nativeChecks.GetAwaiter().GetResult();
                            if (IsNativeJob) session.checkerResult = "NATIVE_CHECKS_RECORDED";
                            Transition("EXITING");
                            deadline = 0;
                            EditorApplication.ExitPlaymode();
                        }
                        break;
                    case "EXITING":
                        if (!EditorApplication.isPlayingOrWillChangePlaymode) Complete();
                        break;
                }
                if (deadline > 0 && EditorApplication.timeSinceStartup > deadline)
                    throw new TimeoutException("Certification stage exceeded its deadline");
            }
            catch (Exception e) { Fail(e.GetBaseException().Message); }
        }

        static void Start()
        {
            Require(IsSandbox && File.Exists(Journal), "Launch requires its own project and test product");
            Require(IsNativeJob || IsDiagnosticJob || session.job is "baseline" or "sentinel", "Unknown certification job");
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorUtility.scriptCompilationFailed,
                "Idle Edit Mode and successful compilation required");
            ulong free = (ulong)Call(typeof(SparkSentinelR65), "Free");
            Require(free >= (session.job == "baseline" ? 4UL : 5UL) * 1073741824UL,
                "Insufficient physical RAM to enter certification Play Mode");
            Require(!ProfilerDriver.enabled && !ProfilerDriver.profileEditor && !ProfilerDriver.deepProfiling,
                "Stop Profiler recording and select Play Mode before starting");
            Require(RemoteV1091Signed.GatesClosed, "Production provider or commerce gate is open");
            session.originalBefore = HashOriginalProfile();
            session.mainMenuBefore = HashFile(Path.Combine(Root, MainMenu));
            ValidateSaveNamespaces(Product, out session.persistentPathIsolated, out session.playerPrefsIsolated);
            Require(session.originalBefore == HashOriginalProfile(), "Original data changed during profile preflight");
            quitAfter = Environment.GetCommandLineArgs().Contains("-sparkSentinelAutoExit");
            session.startedUtc = DateTime.UtcNow.ToString("O");
            SessionState.SetBool(StateKey, true);
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != MainMenu) EditorSceneManager.OpenScene(MainMenu);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenu);
            deadline = EditorApplication.timeSinceStartup + 180;
            Transition("ENTERING");
            EditorApplication.EnterPlaymode();
        }

        static bool WaitForRam()
        {
            Require(IsSandbox && !EditorApplication.isPlayingOrWillChangePlaymode,
                "RAM preflight requires idle Edit Mode in the disposable project");
            ulong threshold = (session.job == "baseline" ? 4UL : 5UL) * 1073741824UL;
            ulong free = (ulong)Call(typeof(SparkSentinelR65), "Free");
            session.availableRamGiB = free / 1073741824d;
            if (free >= threshold)
            {
                session.note = "";
                return true;
            }
            if (string.IsNullOrEmpty(session.ramWaitStartedUtc))
                session.ramWaitStartedUtc = DateTime.UtcNow.ToString("O");
            if (session.job != "baseline" && !session.editCleanupRequested)
            {
                session.editCleanupRequested = true;
                EditorUtility.UnloadUnusedAssetsImmediate();
            }
            session.note = FormattableString.Invariant(
                $"Waiting for {threshold / 1073741824UL} GiB before Play Mode; available {session.availableRamGiB:F2} GiB.");
            Transition("WAITING_FOR_RAM");
            var waitStarted = DateTimeOffset.Parse(session.ramWaitStartedUtc, System.Globalization.CultureInfo.InvariantCulture);
            if (DateTimeOffset.UtcNow - waitStarted >= TimeSpan.FromMinutes(3))
                throw new InvalidOperationException("Play Mode RAM did not recover within 3 minutes. " + session.note);
            return false;
        }

        static void PlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode) startupFrame = Time.frameCount;
            if (state == PlayModeStateChange.EnteredEditMode && IsSandbox &&
                session?.phase == "BLOCKED" && Environment.GetCommandLineArgs().Contains("-sparkSentinelAutoExit"))
                EditorApplication.delayCall += () => EditorApplication.Exit(2);
        }

        static Type Checker =>
            typeof(SparkSentinelR65).Assembly.GetType("ProjectSpark.Stability.R61.Editor.SparkR61AutoChecker", true);
        static object Call(Type type, string name, params object[] args) =>
            (type.GetMethod(name, Static) ?? throw new MissingMethodException(type.FullName, name)).Invoke(null, args);
        static string ReportOf(Type type) => (string)type.GetField("folder", Static)?.GetValue(null) ?? "";

        static void RunJob()
        {
            Require(Verified && !ProfilerDriver.enabled, "Isolated profile or profiler guard failed");
            Require(SceneManager.GetActiveScene().path == MainMenu, "Saved MainMenu is not active");
            var manager = Object.FindObjectsByType<LevelGamePlayManager>(FindObjectsSortMode.None)
                .SingleOrDefault(m => m.isActiveAndEnabled);
            if (!manager || !manager.ActiveLevel || !manager.LevelProgression)
                throw new InvalidOperationException("Native level and progression are unavailable");
            var map = (SparkNativeCampaignMap)Call(Checker, "ResolveMap", manager);
            WriteCampaign(manager, map);
            foreach (int level in new[] { 21, 120 })
            {
                var binding = map.entries.Single(entry => entry.catalogLevel == level);
                if (!manager.CanStartLevel(binding.nativeIndex))
                    manager.LevelProgression.UnlockLevel(binding.nativeIndex);
                Require(manager.CanStartLevel(binding.nativeIndex), $"Level {level} unavailable on temporary profile");
            }

            if (IsNativeJob)
            {
                session.reportPath = Path.Combine(Evidence, "Native_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff"));
                Directory.CreateDirectory(session.reportPath);
                File.WriteAllLines(Path.Combine(session.reportPath, "Environment.txt"), new[]
                {
                    "Unity=" + Application.unityVersion, "Graphics=" + SystemInfo.graphicsDeviceType,
                    "BatchMode=" + Application.isBatchMode, "Scope=Native state checks. Visual review requires Game View evidence."
                });
                StartNativeChecks();
                return;
            }

            // Separate clean R6.1.4 capture from the Sentinel fixture and Profiler pipeline.
            var runner = session.job == "baseline" ? Checker : typeof(SparkSentinelR65);
            string previousReport = ReportOf(runner);
            if (session.job == "baseline") Call(runner, "Begin", true);
            else Call(runner, "Begin", true, false, IsDiagnosticJob,
                session.job == "hotspot21" ? 21 : session.job == "hotspot120" ? 120 : 0);
            session.reportPath = ReportOf(runner);
            Require(!string.IsNullOrEmpty(session.reportPath) && session.reportPath != previousReport,
                "Existing checker did not start or produce a fresh report");
            deadline = EditorApplication.timeSinceStartup + 1500;
            Transition("RUNNING");
        }

        static void WriteCampaign(LevelGamePlayManager manager, SparkNativeCampaignMap map)
        {
            var rows = new List<string> { "CatalogLevel,NativeIndex,LevelId,StructuralStatus,NativeExecution" };
            foreach (var binding in map.entries.OrderBy(entry => entry.catalogLevel))
            {
                var definition = manager.GetLevel(binding.nativeIndex);
                bool ok = definition && definition.LevelId == binding.stableId &&
                    manager.IsCampaignLevel(binding.nativeIndex) && manager.LayoutLoader.GetAuthoredPrefab(definition);
                rows.Add($"{binding.catalogLevel},{binding.nativeIndex},{binding.stableId},{(ok ? "PASS" : "FAIL")},UNVERIFIED");
            }
            Directory.CreateDirectory(Evidence);
            File.WriteAllLines(Path.Combine(Evidence, "CampaignStructure.csv"), rows);
        }

        static void CheckJob()
        {
            Require(Verified && EditorApplication.isPlaying, "Isolated Play Mode ended before checker completion");
            string completion = Path.Combine(session.reportPath, "Completion.txt");
            if (!File.Exists(completion)) return;
            session.checkerResult = File.ReadLines(completion).FirstOrDefault(line =>
                line.StartsWith("Reason=", StringComparison.Ordinal))?.Substring("Reason=".Length);
            if (session.job == "sentinel" && session.checkerResult == "SUPPORTED_RUN_FINISHED")
            {
                StartNativeChecks();
                return;
            }
            Transition("EXITING");
            EditorApplication.ExitPlaymode();
        }

        static bool IsNativeJob => session?.job is "native" or "native-retry" or "mission-retry" or
            "fault-retry" or "ability-replay" or "campaign-retry" or "workstation21" or "workstation25" or "forge21" or "warp-replay" or
            "axis-forge-ui" or "axis-forge-ui-before" or "field12" or "field-cancel12" or "matrix" or "generator21" or
            "prime21" or "absolute21" or "factory21" or "device-replay" or "undo-replay" or "campaign-authorized" or "v132-native";

        static bool IsDiagnosticJob => session?.job is "hotspots" or "hotspot21" or "hotspot120";

        static void StartNativeChecks()
        {
            deadline = EditorApplication.timeSinceStartup + 1500;
            Transition("NATIVE");
            nativeChecks = SparkSentinelNativeChecks.Run(session.reportPath, () => Verified,
                () => (ulong)Call(typeof(SparkSentinelR65), "Free"), session.job);
        }

        static void Complete()
        {
            session.originalAfter = HashOriginalProfile();
            session.mainMenuAfter = HashFile(Path.Combine(Root, MainMenu));
            session.originalDataUnchanged = session.originalBefore == session.originalAfter;
            Require(session.originalDataUnchanged && session.mainMenuBefore == session.mainMenuAfter &&
                RemoteV1091Signed.GatesClosed, "Final integrity or provider gate failed");
            session.endedUtc = DateTime.UtcNow.ToString("O");
            deadline = 0;
            SessionState.EraseBool(StateKey);
            Transition("FINISHED");
            Export();
            if (quitAfter || Environment.GetCommandLineArgs().Contains("-sparkSentinelAutoExit"))
                EditorApplication.Exit(0);
        }

        static void Transition(string phase)
        {
            session.phase = phase;
            string temporary = Journal + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(session, true));
            if (File.Exists(Journal)) File.Replace(temporary, Journal, null);
            else File.Move(temporary, Journal);
        }

        static void Export()
        {
            string origin = Path.Combine(Parent.Parent.FullName, "Project_Spark");
            string reportRoot = Path.GetFullPath(Path.Combine(Root, "Reports")) + Path.DirectorySeparatorChar;
            string chosen = string.IsNullOrEmpty(session.reportPath) ? "" : Path.GetFullPath(session.reportPath);
            Require(File.Exists(Path.Combine(origin, "ProjectSettings", "ProjectVersion.txt")) &&
                (chosen.Length == 0 || chosen.StartsWith(reportRoot, StringComparison.OrdinalIgnoreCase)),
                "Unexpected report destination or checker output");
            string label = session.evidenceLabel;
            Require(string.IsNullOrEmpty(label) || System.Text.RegularExpressions.Regex.IsMatch(label, @"\A[a-z0-9-]+\z"),
                "Unexpected certification evidence label");
            string folderName = string.IsNullOrEmpty(label) ? session.job : session.job + "-" + label;
            string destination = Path.Combine(origin, "Reports", "Spark_Master_Certification", Product, folderName);
            Directory.CreateDirectory(destination);
            File.Copy(Journal, Path.Combine(destination, JournalName), true);
            string campaign = Path.Combine(Evidence, "CampaignStructure.csv");
            if (File.Exists(campaign)) File.Copy(campaign, Path.Combine(destination, "CampaignStructure.csv"), true);
            if (Directory.Exists(chosen))
            {
                foreach (var path in Directory.EnumerateFiles(chosen, "*", SearchOption.AllDirectories))
                {
                    string extension = Path.GetExtension(path);
                    if (extension is not (".csv" or ".txt" or ".png" or ".json" or ".md")) continue;
                    if (!path.StartsWith(chosen + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
                    string copy = Path.Combine(destination, "Checker", Path.GetRelativePath(chosen, path));
                    Directory.CreateDirectory(Path.GetDirectoryName(copy));
                    File.Copy(path, copy, true);
                }
            }
            string zip = destination + ".zip";
            if (!File.Exists(zip)) ZipFile.CreateFromDirectory(destination, zip);
        }

        static void Fail(string message)
        {
            deadline = 0;
            SessionState.EraseBool(StateKey);
            EditorApplication.update -= Update;
            if (IsSandbox && session != null)
            {
                session.note = message;
                session.endedUtc = DateTime.UtcNow.ToString("O");
                try
                {
                    if (!string.IsNullOrEmpty(session.originalBefore))
                    {
                        session.originalAfter = HashOriginalProfile();
                        session.originalDataUnchanged = session.originalBefore == session.originalAfter;
                    }
                    if (!string.IsNullOrEmpty(session.mainMenuBefore))
                        session.mainMenuAfter = HashFile(Path.Combine(Root, MainMenu));
                    Transition("BLOCKED");
                    Export();
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException)
                {
                    // The clone retains its local journal and any completed checker evidence.
                    if (session.phase != "BLOCKED") Transition("BLOCKED");
                }
                if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
                else if (!EditorApplication.isPlayingOrWillChangePlaymode &&
                    Environment.GetCommandLineArgs().Contains("-sparkSentinelAutoExit"))
                    EditorApplication.delayCall += () => EditorApplication.Exit(2);
            }
            Debug.LogWarning("[Sentinel isolated session] " + message);
        }

        static void OnQuit()
        {
            if (session != null && session.phase != "FINISHED" && session.phase != "BLOCKED")
                Fail("Editor closed before certification completed. Prepare a fresh profile to retry.");
        }
    }
}
#endif
