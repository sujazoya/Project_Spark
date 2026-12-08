// Project Spark Smart Build 3.0 - Unity 6.3, Editor only.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectSpark.SmartBuild
{
    public enum BuildMode { DevelopmentAPK, ReleaseAPK, ReleaseAAB }
    [Serializable] public sealed class Finding { public string severity, code, message, action, scope, asset, guid; }
    [Serializable] public sealed class BuildRecord
    {
        public string id, utc, mode, result, unity, version, output, fingerprint, sha256, diagnosis;
        public int auditProtocol;
        public string abilityEvidence, finalEvidence, abilityUtc, finalUtc;
        public int versionCode, errors, warnings;
        public string testSession;
        public List<SizeEntry> largeSourceAssets = new List<SizeEntry>();
        public List<SizeEntry> packedAssets = new List<SizeEntry>();
        public long bytes;
        public double seconds;
        public List<Finding> findings = new List<Finding>();
        public List<string> scenes = new List<string>();
        public List<string> steps = new List<string>();
        public List<string> messages = new List<string>();
        public bool HasWarnings { get { foreach (var f in findings) if (f.severity == "WARN") return true; return false; } }
        public bool HasErrors { get { foreach (var f in findings) if (f.severity == "BLOCK") return true; return false; } }
        public void Add(string severity, string code, string message, string action = "") { findings.Add(new Finding { severity = severity, code = code, message = message, action = action }); }
    }
    [Serializable] public sealed class LocalSettings
    {
        public BuildMode mode = BuildMode.DevelopmentAPK;
        public bool cleanBuild, strictWarnings, checkMissingScripts = true;
        public bool auditAllAssets = true, autoCacheRetry;
        public string abilityFingerprint = "", finalFingerprint = "";
        public string abilityEvidence = "", finalEvidence = "";
        public string abilityUtc = "", finalUtc = "";
    }
    [InitializeOnLoad] internal static class CompileWatch
    {
        private const string Prefix = "SparkSmartBuild.Compile.";
        static CompileWatch()
        {
            CompilationPipeline.compilationStarted += _ => { SessionState.SetInt(Prefix + "Errors", 0); SessionState.SetString(Prefix + "State", "Running"); };
            CompilationPipeline.assemblyCompilationFinished += (_, messages) => {
                int n = SessionState.GetInt(Prefix + "Errors", 0);
                foreach (var m in messages) if (m.type == CompilerMessageType.Error) n++;
                SessionState.SetInt(Prefix + "Errors", n);
            };
            CompilationPipeline.compilationFinished += _ => SessionState.SetString(Prefix + "State", Errors == 0 ? "Passed" : "Failed");
        }
        public static int Errors => SessionState.GetInt(Prefix + "Errors", 0);
        public static string State => SessionState.GetString(Prefix + "State", "Not observed");
    }
    public static class SmartBuild
    {
        public static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        public static string OutputRoot => Path.Combine(Root, "Builds", "SparkSmartBuild");
        public static string ReportRoot => Path.Combine(OutputRoot, "Reports");
        private static string SettingsPath => Path.Combine(Root, "Library", "SparkSmartBuild", "settings.json");
        private static string LockPath => Path.Combine(Root, "Library", "SparkSmartBuild", "active-build.json");
        internal static bool Building, AuditMissingScripts;
        private static string Id() => DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + "_" + Guid.NewGuid().ToString("N").Substring(0, 8);
        public static LocalSettings Load()
        {
            try { if (File.Exists(SettingsPath)) return JsonUtility.FromJson<LocalSettings>(File.ReadAllText(SettingsPath)) ?? new LocalSettings(); }
            catch (Exception ex) { Debug.LogWarning("[Spark Build] Cannot load local settings: " + ex.Message); }
            return new LocalSettings();
        }
        public static void Save(LocalSettings settings)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
            File.WriteAllText(SettingsPath, JsonUtility.ToJson(settings, true));
        }
        public static bool Busy => Building || BuildPipeline.isBuildingPlayer || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode;
        public static bool Interrupted => File.Exists(LockPath);
        [Serializable] private sealed class BuildLock { public string id; public bool bundle, export; }
        public static void RecoverInterrupted()
        {
            if (Busy) throw new InvalidOperationException("Editor is busy.");
            if (!Interrupted) return;
            var state = JsonUtility.FromJson<BuildLock>(File.ReadAllText(LockPath));
            if (state == null || string.IsNullOrEmpty(state.id)) throw new InvalidDataException("Invalid recovery journal. Inspect " + LockPath + " manually.");
            EditorUserBuildSettings.buildAppBundle = state.bundle;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = state.export;
            var recovery = NewRecord(BuildMode.DevelopmentAPK); recovery.result = "INTERRUPTED";
            recovery.Add("WARN", "RECOVERY", "Restored temporary build settings after interrupted run " + state.id, "Inspect the original run directory; partial artifacts are not certified.");
            WriteReport(recovery);
            File.Delete(LockPath);
        }
        public static bool PrepareAndroid()
        {
            if (Busy || Interrupted) return false;
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android)) return false;
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android) return true;
            return EditorUserBuildSettings.SwitchActiveBuildTargetAsync(BuildTargetGroup.Android, BuildTarget.Android);
        }
        private static BuildRecord NewRecord(BuildMode mode) => new BuildRecord {
            id = Id(), utc = DateTime.UtcNow.ToString("o"), mode = mode.ToString(), result = "PREFLIGHT", unity = Application.unityVersion,
            version = PlayerSettings.bundleVersion, versionCode = PlayerSettings.Android.bundleVersionCode
        };
        private static string Hex(byte[] bytes) => BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        public static string HashFile(string path) { using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create()) return Hex(sha.ComputeHash(stream)); }
        // All files under Assets, Packages and ProjectSettings are content-hashed.
        // This is a change detector, not a tamper-proof signing mechanism.
        public static string Fingerprint()
        {
            var sb = new StringBuilder(); sb.AppendLine(Application.unityVersion).AppendLine(EditorUserBuildSettings.activeBuildTarget.ToString());
            foreach (var dir in new[] { "Assets", "Packages", "ProjectSettings" })
            {
                string baseDir = Path.Combine(Root, dir);
                if (!Directory.Exists(baseDir)) continue;
                var files = Directory.GetFiles(baseDir, "*", SearchOption.AllDirectories); Array.Sort(files, StringComparer.Ordinal);
                foreach (string file in files)
                {
                    string relative = file.Substring(Root.Length + 1).Replace('\\', '/');
                    if (relative.EndsWith(".DS_Store", StringComparison.OrdinalIgnoreCase)) continue;
                    var info = new FileInfo(file);
                    sb.Append(relative).Append('|').Append(info.Length).Append('|');
                    sb.Append(HashFile(file));
                    sb.AppendLine();
                }
            }
            foreach (var scene in EditorBuildSettings.scenes) if (scene.enabled) sb.Append(scene.path).Append('|').AppendLine(AssetDatabase.GetAssetDependencyHash(scene.path).ToString());
            using (var sha = SHA256.Create()) return Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString())));
        }
        public static void Approve(LocalSettings settings, bool final, string evidence)
        {
            if (Busy || Interrupted || DirtyScenes() || EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android) throw new InvalidOperationException("Prepare Android, save scenes and wait for the Editor to become idle first.");
            if (string.IsNullOrWhiteSpace(evidence)) throw new InvalidOperationException("Enter a real report path or evidence reference.");
            string fingerprint = Fingerprint();
            if (final)
            {
                if (settings.abilityFingerprint != fingerprint) throw new InvalidOperationException("Ability approval is missing or stale. Approve it again for this source snapshot.");
                settings.finalFingerprint = fingerprint; settings.finalEvidence = evidence.Trim(); settings.finalUtc = DateTime.UtcNow.ToString("o");
            }
            else
            {
                settings.abilityFingerprint = fingerprint; settings.abilityEvidence = evidence.Trim(); settings.abilityUtc = DateTime.UtcNow.ToString("o");
                settings.finalFingerprint = settings.finalEvidence = settings.finalUtc = "";
            }
            Save(settings);
        }
        private static bool DirtyScenes() { for (int i = 0; i < SceneManager.sceneCount; i++) if (SceneManager.GetSceneAt(i).isDirty) return true; return false; }
        public static string ToolPath(string property, string bundledName)
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = a.GetType("UnityEditor.Android.AndroidExternalToolsSettings", false); if (t == null) continue;
                var p = t.GetProperty(property, BindingFlags.Public | BindingFlags.Static);
                if (p == null) break;
                try { var value = p.GetValue(null) as string; if (!string.IsNullOrWhiteSpace(value)) return value; } catch { }
                break;
            }
            return Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "AndroidPlayer", bundledName);
        }
        private static void CheckTool(BuildRecord r, string label, string property, string bundled, string marker)
        {
            string path = ToolPath(property, bundled);
            bool ok = Directory.Exists(path) && (string.IsNullOrEmpty(marker) || File.Exists(Path.Combine(path, marker)) || Directory.Exists(Path.Combine(path, marker)));
            if (!ok && label == "Gradle" && Directory.Exists(Path.Combine(path, "lib")))
                ok = Directory.EnumerateFiles(Path.Combine(path, "lib"), "gradle-launcher-*.jar").Any();
            r.Add(ok ? "PASS" : "WARN", "TOOL_" + label, label + ": " + path, ok ? "" : "Check Unity Hub Android modules and Preferences > External Tools. Path discovery is best-effort.");
        }
        public static BuildRecord Preflight(LocalSettings settings, bool includeGate = true, bool deep = true)
        {
            var r = NewRecord(settings.mode);
            if (Busy) r.Add("BLOCK", "BUSY", "Editor is compiling, importing, playing or building.", "Wait for the Editor to become idle.");
            if (Interrupted) r.Add("BLOCK", "INTERRUPTED", "An unfinished build journal exists.", "Use Recover interrupted build after checking the previous run.");
            if (DirtyScenes()) r.Add("BLOCK", "DIRTY_SCENE", "There are unsaved open scenes.", "Save the scenes explicitly before continuing.");
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android)) r.Add("BLOCK", "MODULE", "Android build support is not installed.", "Unity Hub > Installs > Add modules: Android Build Support, SDK/NDK and OpenJDK.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android) r.Add("BLOCK", "TARGET", "Android is not active.", "Use Prepare Android and wait for import/compile to finish.");
            if (BuildProfile.GetActiveBuildProfile() != null) r.Add("BLOCK", "CUSTOM_PROFILE", "A custom Unity Build Profile is active; overrides may differ from global settings.", "Select the base Android platform in File > Build Profiles. This tool uses its scene list and explicit build options.");
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in EditorBuildSettings.scenes)
            {
                if (!s.enabled) continue;
                if (!seen.Add(s.path)) r.Add("BLOCK", "SCENE_DUPLICATE", s.path);
                if (string.IsNullOrEmpty(s.path) || AssetDatabase.LoadAssetAtPath<SceneAsset>(s.path) == null) r.Add("BLOCK", "SCENE_MISSING", s.path, "Repair the build scene list.");
                else r.scenes.Add(s.path);
            }
            if (r.scenes.Count == 0) r.Add("BLOCK", "NO_SCENES", "No enabled build scenes.", "Configure the authoritative scene list in File > Build Profiles.");
            else
            {
                r.Add("PASS", "SCENES", r.scenes.Count + " enabled scenes; startup: " + r.scenes[0]);
                bool startsAtMainMenu = Path.GetFileNameWithoutExtension(r.scenes[0]).Equals("MainMenu", StringComparison.OrdinalIgnoreCase);
                bool usesBootstrap = Path.GetFileNameWithoutExtension(r.scenes[0]).Equals("Bootstrap", StringComparison.OrdinalIgnoreCase) &&
                    r.scenes.Count > 1 && Path.GetFileNameWithoutExtension(r.scenes[1]).Equals("MainMenu", StringComparison.OrdinalIgnoreCase);
                if (!startsAtMainMenu && !usesBootstrap)
                    r.Add("WARN", "STARTUP", "The enabled scene order uses a custom startup.", "Verify the startup and intended scene transition in Play Mode.");
            }
            if (CompileWatch.Errors > 0 || CompileWatch.State == "Failed" || CompileWatch.State == "Running") r.Add("BLOCK", "COMPILER", CompileWatch.Errors + " observed compilation errors.", "Repair Console errors and request recompilation.");
            else r.Add(CompileWatch.State == "Passed" ? "PASS" : "WARN", "COMPILER", "Compilation watch: " + CompileWatch.State, "Request script compilation for fresh evidence if needed.");
            CheckTool(r, "SDK", "sdkRootPath", "SDK", "platform-tools"); CheckTool(r, "JDK", "jdkRootPath", "OpenJDK", "bin");
            CheckTool(r, "NDK", "ndkRootPath", "NDK", "source.properties"); CheckTool(r, "Gradle", "gradlePath", "Tools/gradle", "bin");
            try { var drive = new DriveInfo(Path.GetPathRoot(Root)); long gb = drive.AvailableFreeSpace / (1024L * 1024 * 1024); r.Add(gb < 10 ? "BLOCK" : gb < 30 ? "WARN" : "PASS", "DISK", gb + " GiB free on project drive.", "Allow at least 30 GiB for large Android/IL2CPP builds; this is a heuristic."); } catch (Exception ex) { r.Add("WARN", "DISK_UNKNOWN", ex.Message); }
            int ram = SystemInfo.systemMemorySize; r.Add(ram > 0 && ram < 16384 ? "WARN" : "INFO", "RAM", ram + " MiB installed RAM.", "For Entities IL post-processing / IL2CPP OOM, close other apps and check Windows commit/pagefile capacity; no system settings changed.");
            if (string.IsNullOrWhiteSpace(PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android))) r.Add("BLOCK", "PACKAGE_ID", "Android package ID is empty.");
            if (settings.mode != BuildMode.DevelopmentAPK)
            {
                if (!PlayerSettings.Android.useCustomKeystore) r.Add("BLOCK", "SIGNING", "Release mode requires a custom keystore.", "Configure Unity Publishing Settings and enter credentials locally. Never put passwords in reports.");
                if (PlayerSettings.Android.useCustomKeystore && (string.IsNullOrWhiteSpace(PlayerSettings.Android.keystoreName) || string.IsNullOrWhiteSpace(PlayerSettings.Android.keyaliasName))) r.Add("BLOCK", "SIGNING_ALIAS", "Keystore path or alias is missing.");
                if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) != ScriptingImplementation.IL2CPP) r.Add("BLOCK", "BACKEND", "Release policy requires IL2CPP.", "Change Android Player Settings, then revalidate approvals.");
                if ((PlayerSettings.Android.targetArchitectures & AndroidArchitecture.ARM64) == 0) r.Add("BLOCK", "ARM64", "Release policy requires ARM64.", "Enable ARM64 in Android Player Settings.");
            }
            if (PlayerSettings.Android.bundleVersionCode < 1) r.Add("BLOCK", "VERSION", "Android version code must be positive.");
            if (settings.mode != BuildMode.ReleaseAAB && PlayerSettings.Android.buildApkPerCpuArchitecture) r.Add("BLOCK", "SPLIT_APK", "Split APK per architecture is enabled.", "Disable split APKs for this single-artifact pipeline.");
            ScanAssets(r);
            if (deep && !Busy && !DirtyScenes() && r.scenes.Count > 0) { try { SmartBuildAdvanced.Audit(r, includeGate || settings.auditAllAssets); } catch (Exception ex) { r.Add("BLOCK", "DEEP_AUDIT_FAILED", ex.Message); } }
            if (!Busy && !DirtyScenes())
            {
                try { r.fingerprint = Fingerprint(); } catch (Exception ex) { r.Add("BLOCK", "FINGERPRINT", ex.Message, "Check file access and wait for asset changes to settle."); }
            }
            if (includeGate)
            {
                r.abilityEvidence = settings.abilityEvidence; r.finalEvidence = settings.finalEvidence; r.abilityUtc = settings.abilityUtc; r.finalUtc = settings.finalUtc;
                if (string.IsNullOrEmpty(r.fingerprint) || settings.abilityFingerprint != r.fingerprint) r.Add("BLOCK", "GATE_ABILITIES", "Ability development approval is missing or stale.", "Record evidence after manual and automatic abilities are complete.");
                if (string.IsNullOrEmpty(r.fingerprint) || settings.finalFingerprint != r.fingerprint) r.Add("BLOCK", "GATE_FINAL", "Integration/finalization approval is missing or stale.", "Record actual finalization evidence after the ability stage.");
            }
            if (includeGate) SmartBuildAdvanced.CheckTests(r);
            return r;
        }
        private static void ScanAssets(BuildRecord r)
        {
            var native = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var notification = new List<string>();
            foreach (var p in AssetDatabase.GetAllAssetPaths())
            {
                if (!p.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) && !p.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase)) continue;
                string lower = p.ToLowerInvariant();
                if (lower.EndsWith("/notification.c")) notification.Add(p);
                if (lower.StartsWith("assets/streamingassets/") && lower.Contains("piper") && (lower.EndsWith(".exe") || lower.EndsWith(".dll") || lower.EndsWith(".bat"))) r.Add("BLOCK", "WINDOWS_PIPER", p, "Move Windows-only binaries out of Android StreamingAssets or use a documented platform-specific staging strategy. Do not delete voice assets blindly.");
                if (!(lower.EndsWith(".so") || lower.EndsWith(".aar"))) continue;
                var importer = AssetImporter.GetAtPath(p) as PluginImporter;
                if (importer == null || !importer.GetCompatibleWithPlatform(BuildTarget.Android)) continue;
                string key = Path.GetFileName(p);
                if (!native.TryGetValue(key, out var list)) native[key] = list = new List<string>(); list.Add(p);
            }
            foreach (var pair in native) if (pair.Value.Count > 1) r.Add("WARN", "NATIVE_DUPLICATE", pair.Key + ": " + string.Join("; ", pair.Value), "Different ABIs may be valid. Inspect plugin CPU settings and Gradle merge output; do not remove automatically.");
            if (notification.Count > 1) r.Add("WARN", "NOTIFICATION_DUPLICATE", string.Join("; ", notification), "Inspect platform compatibility; duplicate names alone do not prove a linker conflict.");
        }
        public static void WriteReport(BuildRecord r)
        {
            Directory.CreateDirectory(ReportRoot);
            string path = Path.Combine(ReportRoot, r.id + ".json"); File.WriteAllText(path, JsonUtility.ToJson(r, true));
            var sb = new StringBuilder(); sb.AppendLine("PROJECT SPARK / SMART BUILD").AppendLine(r.utc + " | " + r.mode + " | " + r.result).AppendLine("Unity " + r.unity + " | Version " + r.version + " (" + r.versionCode + ")").AppendLine("Fingerprint: " + r.fingerprint).AppendLine("Output: " + r.output).AppendLine("SHA256: " + r.sha256).AppendLine("Bytes: " + r.bytes + " | Seconds: " + r.seconds + " | Errors: " + r.errors + " | Warnings: " + r.warnings).AppendLine("Diagnosis: " + r.diagnosis);
            sb.AppendLine("Ability attestation: " + r.abilityUtc + " | " + r.abilityEvidence).AppendLine("Final attestation: " + r.finalUtc + " | " + r.finalEvidence);
            foreach (var f in r.findings) sb.AppendLine("[" + f.severity + "] " + f.code + ": " + f.message + " " + f.action);
            sb.AppendLine("\nSCENES"); foreach (var s in r.scenes) sb.AppendLine(s);
            sb.AppendLine("\nBUILD STEPS"); foreach (var s in r.steps) sb.AppendLine(s);
            sb.AppendLine("\nMESSAGES (local; may contain sensitive project paths)"); foreach (var s in r.messages) sb.AppendLine(s);
            sb.AppendLine("\nTEST SESSION: " + r.testSession);
            sb.AppendLine("\nLARGEST SOURCE FILES (bytes)"); foreach(var a in r.largeSourceAssets) sb.AppendLine(a.bytes + " | " + a.path);
            sb.AppendLine("\nPACKED ASSET ESTIMATES (bytes)"); foreach(var a in r.packedAssets) sb.AppendLine(a.bytes + " | " + a.path);
            File.WriteAllText(Path.ChangeExtension(path, ".txt"), sb.ToString());
        }
        public static BuildRecord Run(LocalSettings settings)
        {
            var r = Preflight(settings);
            if (r.HasErrors) { r.result = "BLOCKED"; WriteReport(r); return r; }
            if (settings.strictWarnings) foreach (var f in r.findings) if (f.severity == "WARN") { r.result = "BLOCKED_WARNINGS"; WriteReport(r); return r; }
            string runFolder = Path.Combine(OutputRoot, r.id); Directory.CreateDirectory(runFolder);
            string suffix = settings.mode == BuildMode.ReleaseAAB ? ".aab" : ".apk";
            r.output = Path.Combine(runFolder, "ProjectSpark_" + settings.mode + suffix);
            r.result = "RUNNING"; WriteReport(r);
            bool oldBundle = EditorUserBuildSettings.buildAppBundle, oldExport = EditorUserBuildSettings.exportAsGoogleAndroidProject;
            Directory.CreateDirectory(Path.GetDirectoryName(LockPath));
            File.WriteAllText(LockPath, JsonUtility.ToJson(new BuildLock { id = r.id, bundle = oldBundle, export = oldExport }));
            Building = true; AuditMissingScripts = settings.checkMissingScripts;
            try
            {
                EditorUserBuildSettings.buildAppBundle = settings.mode == BuildMode.ReleaseAAB;
                EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
                BuildOptions options = BuildOptions.DetailedBuildReport;
                if (settings.mode == BuildMode.DevelopmentAPK) options |= BuildOptions.Development;
                if (settings.cleanBuild) options |= BuildOptions.CleanBuildCache;
                if (settings.strictWarnings) options |= BuildOptions.StrictMode;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = r.scenes.ToArray(), target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, locationPathName = r.output, options = options });
                if (report == null) throw new InvalidOperationException("Unity returned no BuildReport.");
                var s = report.summary; r.result = s.result.ToString().ToUpperInvariant(); r.errors = (int)s.totalErrors; r.warnings = (int)s.totalWarnings; r.seconds = s.totalTime.TotalSeconds;
                try { SmartBuildAdvanced.CapturePacked(report, r); } catch (Exception ex) { r.Add("WARN", "PACKED_REPORT", ex.Message); }
                foreach (var step in report.steps)
                {
                    r.steps.Add(step.name + " | " + step.duration.TotalSeconds.ToString("F2") + "s");
                    foreach (var message in step.messages) if (message.type != LogType.Log && r.messages.Count < 2000) r.messages.Add("[" + message.type + "] " + message.content);
                }
                if (s.result == BuildResult.Succeeded && File.Exists(r.output) && new FileInfo(r.output).Length > 0) { r.bytes = new FileInfo(r.output).Length;
                    using (var stream = File.OpenRead(r.output)) using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                    {
                        string manifest = settings.mode == BuildMode.ReleaseAAB ? "base/manifest/AndroidManifest.xml" : "AndroidManifest.xml";
                        if (archive.GetEntry(manifest) == null) throw new InvalidDataException("Expected Android manifest is missing from output archive.");
                    }
                    r.sha256 = HashFile(r.output); }
                else if (s.result == BuildResult.Succeeded) { r.result = "ARTIFACT_MISSING"; r.Add("BLOCK", "ARTIFACT", "Unity reported success but expected single artifact is missing or empty.", "Check split APK configuration and output directory."); }
            }
            catch (Exception ex) { r.result = "FAILED"; r.messages.Add(ex.ToString()); }
            finally
            {
                try { EditorUserBuildSettings.buildAppBundle = oldBundle; EditorUserBuildSettings.exportAsGoogleAndroidProject = oldExport; File.Delete(LockPath); }
                catch (Exception ex) { r.result = "RECOVERY_REQUIRED"; r.messages.Add("Settings restore failed: " + ex.Message); }
                Building = false; AuditMissingScripts = false; EditorUtility.ClearProgressBar();
                r.diagnosis = Diagnose(string.Join("\n", r.messages)); WriteReport(r);
            }
            return r;
        }
        public static string Diagnose(string message)
        {
            string s = (message ?? "").ToLowerInvariant(); var actions = new List<string>();
            if (s.Contains("outofmemory") || s.Contains("out of memory") || s.Contains("could not reserve enough space")) actions.Add("MEMORY: inspect Editor/ILPP process memory and Windows commit/pagefile, close other heavy apps. Do not loop retries.");
            if (s.Contains("ilpostprocessor") || s.Contains("il post process")) actions.Add("ILPP: examine the first Entities/Burst/IL post-processor error; verify package compatibility and memory.");
            if (s.Contains("duplicate class") || s.Contains("multiple definition") || s.Contains("duplicate symbol") || s.Contains("already defined")) actions.Add("DUPLICATE: inspect Gradle dependency tree or native linker inputs and ABI settings; remove only confirmed duplicate dependencies.");
            if (s.Contains("keystore") || s.Contains("key alias") || s.Contains("signingconfig")) actions.Add("SIGNING: verify keystore, alias and local credentials; do not share passwords.");
            if (s.Contains("sdk") || s.Contains("ndk") || s.Contains("java_home") || s.Contains("gradle")) actions.Add("ANDROID TOOLS: inspect first concrete error and Unity External Tools settings, installed SDK platforms, NDK and JDK.");
            if (s.Contains("error cs") || s.Contains("compilation failed")) actions.Add("SOURCE: fix the first C# compiler error and recompile; do not edit code blindly.");
            if (s.Contains("missing script")) actions.Add("SCENE: repair missing script references in the named hierarchy.");
            if (s.Contains("cache") || s.Contains("bee") || s.Contains("artifact database")) actions.Add("CACHE: if the first error confirms a cache issue, try one explicit Clean Build. Do not delete Library wholesale.");
            return actions.Count == 0 ? "No known signature matched. Inspect the first error and Editor.log; success still requires device testing." : string.Join("\n", actions);
        }
        public static BuildRecord Latest()
        {
            if (!Directory.Exists(ReportRoot)) return null;
            var paths = Directory.GetFiles(ReportRoot, "*.json"); Array.Sort(paths, StringComparer.Ordinal);
            for (int i = paths.Length - 1; i >= 0; i--) { try { var r = JsonUtility.FromJson<BuildRecord>(File.ReadAllText(paths[i])); if (r != null) return r; } catch { } }
            return null;
        }
    }
    // Scans the actual processed build scene, including inactive children, only during this tool's builds.
    public sealed class BuildSceneAudit : IProcessSceneWithReport
    {
        public int callbackOrder => int.MaxValue - 100;
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (!SmartBuild.Building || !SmartBuild.AuditMissingScripts || report == null) return;
            foreach (var root in scene.GetRootGameObjects())
            {
                var stack = new Stack<Transform>(); stack.Push(root.transform);
                while (stack.Count > 0)
                {
                    var t = stack.Pop();
                    int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                    if (missing > 0) throw new BuildFailedException("Missing script(s): " + scene.path + " / " + t.name + " (" + missing + ")");
                    for (int i = 0; i < t.childCount; i++) stack.Push(t.GetChild(i));
                }
            }
        }
    }
}
