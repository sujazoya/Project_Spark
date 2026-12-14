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
    public enum BuildMode { DevelopmentAPK, ReleaseAPK, ReleaseAAB, GOOGLE_PLAY_BASELINE_INTERNAL }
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
        public string[] internalReviews = new string[3], internalDates = new string[3];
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
            try
            {
                if (File.Exists(SettingsPath))
                {
                    var saved = JsonUtility.FromJson<LocalSettings>(File.ReadAllText(SettingsPath)) ?? new LocalSettings();
                    if (saved.internalReviews?.Length != Reviews.Length || saved.internalDates?.Length != Reviews.Length)
                    {
                        saved.internalReviews = new string[Reviews.Length];
                        saved.internalDates = new string[Reviews.Length];
                    }
                    return saved;
                }
            }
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
        [Serializable] private sealed class BuildLock
        {
            public string id;
            public bool bundle, export, restoreSymbols;
            public int symbolLevel, symbolFormat;
        }
        private static void RestoreSettings(BuildLock state)
        {
            EditorUserBuildSettings.buildAppBundle = state.bundle;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = state.export;
#if UNITY_ANDROID
            if (state.restoreSymbols)
            {
                UnityEditor.Android.UserBuildSettings.DebugSymbols.level = (Unity.Android.Types.DebugSymbolLevel)state.symbolLevel;
                UnityEditor.Android.UserBuildSettings.DebugSymbols.format = (Unity.Android.Types.DebugSymbolFormat)state.symbolFormat;
            }
#endif
        }
        public static void RecoverInterrupted()
        {
            if (Busy) throw new InvalidOperationException("Editor is busy.");
            if (!Interrupted) return;
            var state = JsonUtility.FromJson<BuildLock>(File.ReadAllText(LockPath));
            if (state == null || string.IsNullOrEmpty(state.id)) throw new InvalidDataException("Invalid recovery journal. Inspect " + LockPath + " manually.");
            RestoreSettings(state);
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
        public const BuildMode Internal = BuildMode.GOOGLE_PLAY_BASELINE_INTERNAL;
        public static bool Bundle(BuildMode mode) => mode == Internal || mode == BuildMode.ReleaseAAB;
        internal static string Digest(string value)
        {
            using var sha = SHA256.Create();
            return Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(value)));
        }
        // Only reorder the set of symbols. Never drop a define or normalize arbitrary YAML.
        public static string CanonicalSettings(string input, string effectiveAndroid = null)
        {
            string[] lines = input.Split('\n');
            bool defines = false;
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].TrimEnd('\r') == "  scriptingDefineSymbols:") { defines = true; continue; }
                if (!defines) continue;
                if (!lines[i].StartsWith("    ", StringComparison.Ordinal)) { defines = false; continue; }
                int prefix = lines[i].IndexOf(": ", StringComparison.Ordinal);
                if (prefix < 4) continue;
                string value = lines[i].Substring(prefix + 2).TrimEnd('\r');
                if (!System.Text.RegularExpressions.Regex.IsMatch(value, @"^[a-zA-Z0-9_;]+$")) continue;
                var list = value.Split(';');
                Array.Sort(list, StringComparer.Ordinal);
                // The Unity test host disables Inference Editor analytics. On the next
                // clean launch AnalyticsDefineManager restores this flag in memory
                // before saving it at exit. Match ONLY this one proven write lag.
                if (effectiveAndroid != null && lines[i].StartsWith("    Android: ", StringComparison.Ordinal))
                {
                    var active = effectiveAndroid.Split(';').OrderBy(x=>x,StringComparer.Ordinal).ToArray();
                    if (!list.SequenceEqual(active))
                    {
                        const string editorFlag = "SENTIS_ANALYTICS_ENABLED";
                        if (list.Contains(editorFlag) || active.Count(x=>x==editorFlag)!=1 ||
                            !list.SequenceEqual(active.Where(x=>x!=editorFlag)))
                            throw new InvalidDataException("Unsettled Android defines. Save the project and certify again.");
                        list = active;
                    }
                }
                lines[i] = lines[i].Substring(0, prefix + 2) + string.Join(";", list) + (lines[i].EndsWith("\r") ? "\r" : "");
            }
            return string.Join("\n", lines);
        }

        public static string Fingerprint(BuildMode mode = BuildMode.ReleaseAAB, string manifest = null)
        {
            if (Busy || DirtyScenes()) throw new InvalidOperationException("Wait for clean, idle Editor state.");
            string root = Root;
            var rows = new List<string> { Application.unityVersion, EditorUserBuildSettings.activeBuildTarget.ToString() };
            string active = null;
            if (mode == Internal)
            {
                active = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android);
                rows.Add(Internal + "|AAB|non-development|IL2CPP|ARM64|LZ4HC|FullZip|" + EditorUserBuildSettings.androidBuildSubtarget);
                rows.Add(string.Join(";", active.Split(';').OrderBy(x => x, StringComparer.Ordinal)));
            }
            foreach (var dir in new[] { "Assets", "Packages", "ProjectSettings" })
            {
                var files = Directory.GetFiles(Path.Combine(root,dir), "*", SearchOption.AllDirectories);
                Array.Sort(files, StringComparer.Ordinal);
                var result = new string[files.Length];
                System.Threading.Tasks.Parallel.For(0, files.Length,
                    new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, i => {
                        string relative = files[i].Substring(root.Length + 1).Replace('\\', '/');
                        if (relative == "ProjectSettings/ProjectSettings.asset")
                        {
                            var raw = File.ReadAllText(files[i], new UTF8Encoding(false,true));
                            var text = CanonicalSettings(raw, active);
                            if (manifest != null)
                                File.WriteAllText(manifest + ".settings", Digest(raw) + " raw\n" + Digest(text) + " effective\n");
                            result[i] = relative + "|" + Encoding.UTF8.GetByteCount(text) + "|" + Digest(text);
                        }
                        else result[i] = relative + "|" + new FileInfo(files[i]).Length + "|" + HashFile(files[i]);
                    });
                rows.AddRange(result);
            }
            foreach (var scene in EditorBuildSettings.scenes.Where(x=>x.enabled))
                rows.Add("scene:" + scene.path + "|" + AssetDatabase.GetAssetDependencyHash(scene.path));
            if (manifest != null) File.WriteAllLines(manifest, rows);
            if (mode == Internal && active != PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android))
                throw new InvalidOperationException("Android defines changed during snapshot.");
            return Digest(string.Join("\n", rows) + "\n");
        }

        internal const string PlanPath = "Assets/Resources/SparkNativeWirePlans/Level_001_NativeWiring_Reviewed.asset";
        internal static string Revision(out string previous, out string issue, string report = null)
        {
            var plan = AssetDatabase.LoadMainAssetAtPath(PlanPath);
            if (!plan) throw new InvalidDataException("Missing native Level 1 plan.");
            var serialized = new SerializedObject(plan);
            var level = serialized.FindProperty("reviewedDefinition").objectReferenceValue;
            var layout = serialized.FindProperty("reviewedLayout").objectReferenceValue;
            previous = serialized.FindProperty("reviewedRevision").stringValue;
            string reference = serialized.FindProperty("schematicReference").stringValue;
            var type = plan.GetType();
            string revision = (string)type.GetMethod("AuthoredRevision").Invoke(null,new object[]{level,layout,reference});
            var args = new object[]{null};
            bool valid = (bool)type.GetMethod("ValidateStoredAuthoredRevision").Invoke(plan,args);
            issue = valid && !string.IsNullOrEmpty(revision) ? "" : args[0] as string ?? "Invalid authored revision.";
            if (report != null)
            {
                var paths = AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(layout)).Where(x=>x.EndsWith(".prefab")).OrderBy(x=>x, StringComparer.Ordinal);
                File.WriteAllLines(report,new[]{previous,revision,valid.ToString(),issue,AssetDatabase.GetAssetPath(level)}.Concat(paths));
            }
            return revision;
        }

        internal static readonly string[] Reviews = {
            "Upload signing • I verified custody and the Play upload certificate or first-use status.",
            "Ability scope • Local guest gameplay only. No online scoring, real ads, unverified automation or Motherboard Master certification.",
            "Finalization • I reviewed the restrictions, warnings and test evidence. Internal testing only. No upload or publication."
        };

        static string UploadCertificate()
        {
            string file = PlayerSettings.Android.keystoreName;
            string alias = PlayerSettings.Android.keyaliasName;
            string protectedDir = Path.GetFullPath(Path.Combine(Root, "..", "Signing_Private"));
            if (string.IsNullOrEmpty(file) || !Path.IsPathRooted(file) ||
                !string.Equals(Path.GetDirectoryName(Path.GetFullPath(file)), protectedDir, StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(file) || (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0 ||
                !System.Text.RegularExpressions.Regex.IsMatch(alias ?? "", @"^[a-zA-Z0-9_.-]+$"))
                throw new InvalidOperationException("Select an approved external upload key directly under Signing_Private. Retired keys are ineligible.");
            var password = PlayerSettings.Android.keystorePass;
            if (string.IsNullOrEmpty(password) || password != PlayerSettings.Android.keyaliasPass || password.Contains("\n") || password.Contains("\r"))
                throw new InvalidOperationException("Unlock the approved single-password PKCS12 store privately in Android Publishing Settings.");
            string tool = Path.Combine(EditorApplication.applicationContentsPath,"PlaybackEngines/AndroidPlayer/OpenJDK/bin/keytool.exe");
            byte[] RunTool(string operation)
            {
                var start = new System.Diagnostics.ProcessStartInfo(tool, operation + " -storetype PKCS12 -keystore \"" + file + "\" -alias " + alias)
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
                    RedirectStandardError = true, RedirectStandardOutput = true
                };
                using var process = System.Diagnostics.Process.Start(start);
                process.BeginErrorReadLine();
                using var bytes = new MemoryStream();
                var copy = process.StandardOutput.BaseStream.CopyToAsync(bytes);
                using (var stdin = process.StandardInput) stdin.WriteLine(password);
                if (!process.WaitForExit(15000) || process.ExitCode != 0 || !copy.Wait(2000) || bytes.Length == 0)
                    throw new InvalidOperationException("Private key authentication failed. Check store, alias and local credentials.");
                return bytes.ToArray();
            }
            using var sha = SHA256.Create();
            string cert = Hex(sha.ComputeHash(RunTool("-exportcert")));
            if (cert == "620ab3d82e2db31d56ca13aae0d1c52ed10d96dafc3892dd1816c9f47cfa73db" ||
                cert == "edc340f41920bc5833015cdf174725c1f75993de9f2845907db76d26cb725a93")
                throw new InvalidOperationException("Retired or distribution certificate. Use a distinct approved upload key.");
            RunTool("-certreq"); // Demonstrate private-key access without writing a CSR or passing a password in argv.
            return cert;
        }

        internal static void InternalChecks(LocalSettings settings, BuildRecord r, bool requireApproval)
        {
            try
            {
                if (r.mode != Internal.ToString() || r.scenes.Count != 2 || !r.scenes[0].EndsWith("/Bootstrap.unity") || !r.scenes[1].EndsWith("/MainMenu.unity") ||
                    PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android) != "com.sarabix.spark" ||
                    PlayerSettings.Android.targetArchitectures != AndroidArchitecture.ARM64 ||
                    (int)PlayerSettings.Android.minSdkVersion != 25 || (int)PlayerSettings.Android.targetSdkVersion < 36 ||
                    PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.Android) != ManagedStrippingLevel.Low ||
                    r.version != "0.1.0" || r.versionCode != 1 || !settings.checkMissingScripts ||
                    EditorUserBuildSettings.androidBuildSubtarget != MobileTextureSubtarget.ETC2 && EditorUserBuildSettings.androidBuildSubtarget != MobileTextureSubtarget.Generic)
                    r.Add("BLOCK","BASELINE_CONFIG","Check 0.1.0 (1), scene order, package, API 25/36+, ARM64, Low stripping, Generic or ETC2 and script checks.");
                const string services = "Assets/ProjectSpark/GlobalServices/";
                var firebase = File.ReadAllText("Assets/google-services.json");
                var global = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(services+"Resources/SparkGlobalServicesSettings.asset"));
                var identity = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(services+"Resources/SparkIdentitySettings.asset"));
                var ads = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(services+"Advertising/Generated/SparkAdSettings.asset"));
                var list = global.FindProperty("services");
                if (!System.Text.RegularExpressions.Regex.IsMatch(firebase, @"""project_id""\s*:\s*""project-spark-e2eec""") ||
                    !System.Text.RegularExpressions.Regex.IsMatch(firebase, @"""package_name""\s*:\s*""com\.sarabix\.spark""") ||
                    firebase.Contains("project-spark-v13-staging") || firebase.Contains("com.sarabix.spark.staging") ||
                    identity.FindProperty("enableStagingAndroid").boolValue ||
                    identity.FindProperty("expectedPackage").stringValue != "com.sarabix.spark" ||
                    identity.FindProperty("expectedFirebaseProject").stringValue != "project-spark-e2eec" ||
                    ads.FindProperty("allowDeviceTestAds").boolValue || global.FindProperty("environment").intValue != 0 ||
                    list.arraySize == 0 || Enumerable.Range(0,list.arraySize).Any(i=>list.GetArrayElementAtIndex(i).FindPropertyRelative("mode").intValue is not (0 or 1)))
                    r.Add("BLOCK","SERVICE_LOCK","Require production identity, no staging switch, no live services or device ads.");
                string rev = Revision(out var previous,out var reason);
                r.Add(reason.Length==0 ? "INFO":requireApproval ? "BLOCK":"WARN","LEVEL1",previous+" → "+rev+" "+reason);
                if (!requireApproval) return;
                string cert = UploadCertificate();
                r.Add("INFO","UPLOAD_SHA256",cert);
                string scope = ReviewScope(r,cert,rev);
                for (int i=0;i<Reviews.Length;i++)
                    if (settings.internalReviews == null || i>=settings.internalReviews.Length || settings.internalReviews[i] != Digest(scope + Reviews[i]))
                        r.Add("BLOCK","INTERNAL_REVIEW",Reviews[i]);
            }
            catch (Exception ex) { r.Add("BLOCK","INTERNAL_GATE",ex.Message); }
        }
        static string ReviewScope(BuildRecord r, string cert, string rev) =>
            Internal + "|" + r.fingerprint + "|" + r.testSession + "|" + cert + "|" + rev;
        internal static void ReviewInternal(LocalSettings settings, int index, BuildRecord shown)
        {
            if (Application.isBatchMode || settings.mode != Internal || shown == null || shown.mode != Internal.ToString())
                throw new InvalidOperationException("Run the internal preflight first.");
            var current = Preflight(settings, true, true);
            if (current.fingerprint != shown.fingerprint || current.testSession != shown.testSession ||
                current.findings.Any(f=>f.severity=="BLOCK" && f.code!="INTERNAL_REVIEW") || string.IsNullOrEmpty(current.testSession))
                throw new InvalidOperationException("Resolve non-approval blockers and refresh preflight first.");
            var cert = current.findings.Single(x=>x.code=="UPLOAD_SHA256").message;
            var rev = Revision(out _,out var error);
            string scope = ReviewScope(current,cert,rev);
            if (error.Length!=0 || Enumerable.Range(0,index).Any(i=>settings.internalReviews[i]!=Digest(scope+Reviews[i])))
                throw new InvalidOperationException("Review the current revision in order.");
            if (!EditorUtility.DisplayDialog("Internal test approval", Reviews[index]+"\n\nSource "+current.fingerprint+"\nLevel 1 "+rev+"\nTests "+current.testSession+"\nUpload SHA-256 "+cert,"Approve this scope","Cancel")) return;
            settings.internalReviews[index] = Digest(scope + Reviews[index]);
            settings.internalDates[index] = DateTime.UtcNow.ToString("o");
            for (int n=index+1;n<Reviews.Length;n++) settings.internalReviews[n]=settings.internalDates[n]="";
            Save(settings);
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
        internal static bool DirtyScenes() { for (int i = 0; i < SceneManager.sceneCount; i++) if (SceneManager.GetSceneAt(i).isDirty) return true; return false; }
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
        public static BuildRecord Preflight(LocalSettings settings, bool includeGate = true, bool deep = true, string manifest = null)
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
            if (!Bundle(settings.mode) && PlayerSettings.Android.buildApkPerCpuArchitecture) r.Add("BLOCK", "SPLIT_APK", "Split APK per architecture is enabled.", "Disable split APKs for this single-artifact pipeline.");
            ScanAssets(r);
            if (deep && !Busy && !DirtyScenes() && r.scenes.Count > 0) { try { SmartBuildAdvanced.Audit(r, includeGate || settings.auditAllAssets); } catch (Exception ex) { r.Add("BLOCK", "DEEP_AUDIT_FAILED", ex.Message); } }
            if (!Busy && !DirtyScenes())
            {
                try { r.fingerprint = Fingerprint(settings.mode, manifest); } catch (Exception ex) { r.Add("BLOCK", "FINGERPRINT", ex.Message, "Check file access and wait for asset changes to settle."); }
            }
            if (includeGate && settings.mode != Internal)
            {
                r.abilityEvidence = settings.abilityEvidence; r.finalEvidence = settings.finalEvidence; r.abilityUtc = settings.abilityUtc; r.finalUtc = settings.finalUtc;
                if (string.IsNullOrEmpty(r.fingerprint) || settings.abilityFingerprint != r.fingerprint) r.Add("BLOCK", "GATE_ABILITIES", "Ability development approval is missing or stale.", "Record evidence after manual and automatic abilities are complete.");
                if (string.IsNullOrEmpty(r.fingerprint) || settings.finalFingerprint != r.fingerprint) r.Add("BLOCK", "GATE_FINAL", "Integration/finalization approval is missing or stale.", "Record actual finalization evidence after the ability stage.");
            }
            if (includeGate) SmartBuildAdvanced.CheckTests(r);
            if (includeGate && settings.mode == Internal) InternalChecks(settings, r, true);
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
            string suffix = Bundle(settings.mode) ? ".aab" : ".apk";
            r.output = Path.Combine(runFolder, "ProjectSpark_" + settings.mode + suffix);
            r.result = "RUNNING"; WriteReport(r);
            bool oldBundle = EditorUserBuildSettings.buildAppBundle, oldExport = EditorUserBuildSettings.exportAsGoogleAndroidProject;
            Directory.CreateDirectory(Path.GetDirectoryName(LockPath));
            var previous = new BuildLock { id = r.id, bundle = oldBundle, export = oldExport };
#if UNITY_ANDROID
            previous.restoreSymbols = Bundle(settings.mode);
            previous.symbolLevel = (int)UnityEditor.Android.UserBuildSettings.DebugSymbols.level;
            previous.symbolFormat = (int)UnityEditor.Android.UserBuildSettings.DebugSymbols.format;
#endif
            File.WriteAllText(LockPath, JsonUtility.ToJson(previous));
            Building = true; AuditMissingScripts = settings.checkMissingScripts;
            try
            {
                EditorUserBuildSettings.buildAppBundle = Bundle(settings.mode);
                EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
                BuildOptions options = BuildOptions.DetailedBuildReport;
                if (Bundle(settings.mode))
                {
                    options |= BuildOptions.CompressWithLz4HC;
#if UNITY_ANDROID
                    UnityEditor.Android.UserBuildSettings.DebugSymbols.level = Unity.Android.Types.DebugSymbolLevel.Full;
                    UnityEditor.Android.UserBuildSettings.DebugSymbols.format = Unity.Android.Types.DebugSymbolFormat.Zip;
#endif
                }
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
                        string manifest = Bundle(settings.mode) ? "base/manifest/AndroidManifest.xml" : "AndroidManifest.xml";
                        if (archive.GetEntry(manifest) == null) throw new InvalidDataException("Expected Android manifest is missing from output archive.");
                    }
                    r.sha256 = HashFile(r.output); }
                else if (s.result == BuildResult.Succeeded) { r.result = "ARTIFACT_MISSING"; r.Add("BLOCK", "ARTIFACT", "Unity reported success but expected single artifact is missing or empty.", "Check split APK configuration and output directory."); }
            }
            catch (Exception ex) { r.result = "FAILED"; r.messages.Add(ex.ToString()); }
            finally
            {
                try { RestoreSettings(previous); File.Delete(LockPath); }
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
