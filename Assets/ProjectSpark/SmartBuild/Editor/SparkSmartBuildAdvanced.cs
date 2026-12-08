using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectSpark.SmartBuild
{
    [Serializable] public sealed class SizeEntry { public string path; public long bytes; }
    [Serializable] public sealed class TestEvidence { public string fingerprint, utc, session, editSha, playSha; public int editPassed, playPassed; }
    public static class SmartBuildAdvanced
    {
        public static string EvidencePath => Path.Combine(SmartBuild.OutputRoot, "Certification", "tests.json");
        public static string SessionRoot => Path.Combine(SmartBuild.OutputRoot, "Certification", "Sessions");
        private static string SessionPath(string session)
        {
            if (!Guid.TryParseExact(session, "N", out _)) throw new ArgumentException("Invalid session ID");
            return Path.Combine(SessionRoot, session);
        }
        private static string Arg(string key)
        {
            var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, key);
            if (i < 0 || i + 1 >= args.Length) throw new ArgumentException("Missing " + key);
            return args[i+1];
        }
        private static void Batch(Action action)
        {
            int code = 1; try { action(); code = 0; } catch (Exception e) { Debug.LogError("[Spark V3] " + e); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
        public static void BeginTests() => Batch(() => {
            if (!Enum.TryParse<BuildMode>(Arg("-sparkMode"),true,out var mode) || !Enum.IsDefined(typeof(BuildMode),mode)) throw new ArgumentException("Invalid mode");
            BeginTestSession(Arg("-sparkSession"), mode);
        });
        public static void BeginTestSession(string session, BuildMode mode)
        {
            var dir = SessionPath(session);
            Directory.CreateDirectory(dir);
            var settings = SmartBuild.Load();
            settings.mode = mode;
            var r = SmartBuild.Preflight(settings, false, false); r.result = r.HasErrors ? "TEST_BASELINE_BLOCKED" : "TEST_BASELINE_READY"; SmartBuild.WriteReport(r);
            if (r.HasErrors || string.IsNullOrEmpty(r.fingerprint)) throw new InvalidOperationException("Environment not ready for test certification: " + r.id);
            var path = Path.Combine(dir,"source.txt"); if (File.Exists(path)) throw new IOException("Session already exists.");
            File.WriteAllText(path,r.fingerprint);
        }
        private static int Passed(string path)
        {
            var doc = new XmlDocument { XmlResolver = null };
            using (var reader = XmlReader.Create(path,new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null })) doc.Load(reader);
            var root = doc.DocumentElement;
            if (root == null || root.Name != "test-run" || root.GetAttribute("result") != "Passed") throw new InvalidDataException("Test run did not pass: " + path);
            if (!int.TryParse(root.GetAttribute("passed"),out int passed) || passed <= 0 || !int.TryParse(root.GetAttribute("failed"),out int failed) || failed != 0) throw new InvalidDataException("No passing tests or failures present: " + path);
            return passed;
        }
        public static void FinishTests() => Batch(() => FinishTestSession(Arg("-sparkSession")));
        public static void FinishTestSession(string session)
        {
            string dir = SessionPath(session);
            string before = File.ReadAllText(Path.Combine(dir,"source.txt")).Trim(), after = SmartBuild.Fingerprint();
            if (before != after) throw new InvalidOperationException("Project changed during tests. Run a new session.");
            string edit = Path.Combine(dir,"EditMode.xml"), play = Path.Combine(dir,"PlayMode.xml");
            var e = new TestEvidence { session = session, fingerprint = after, utc = DateTime.UtcNow.ToString("o"), editPassed = Passed(edit), playPassed = Passed(play), editSha = SmartBuild.HashFile(edit), playSha = SmartBuild.HashFile(play) };
            Directory.CreateDirectory(Path.GetDirectoryName(EvidencePath)); File.WriteAllText(EvidencePath,JsonUtility.ToJson(e,true));
            Debug.Log("[Spark V3] Certified test evidence: " + e.editPassed + " EditMode / " + e.playPassed + " PlayMode tests passed.");
        }
        public static void CheckTests(BuildRecord r)
        {
            try {
                var e = JsonUtility.FromJson<TestEvidence>(File.ReadAllText(EvidencePath));
                if (e == null || string.IsNullOrEmpty(r.fingerprint) || e.fingerprint != r.fingerprint) throw new InvalidDataException("Test evidence stale or missing.");
                string dir = SessionPath(e.session), edit = Path.Combine(dir,"EditMode.xml"), play = Path.Combine(dir,"PlayMode.xml");
                if (Passed(edit) != e.editPassed || Passed(play) != e.playPassed || SmartBuild.HashFile(edit) != e.editSha || SmartBuild.HashFile(play) != e.playSha) throw new InvalidDataException("Test evidence changed.");
                r.Add("PASS","TEST_EVIDENCE",e.editPassed + " EditMode / " + e.playPassed + " PlayMode passed; " + e.utc); r.testSession = e.session;
            } catch (Exception ex) { r.Add("BLOCK","TEST_EVIDENCE",ex.Message,"Close Unity and run Tools/Run-Ultimate.ps1 -Action Certify. Requires actual project tests in both modes."); }
        }
        private static void AddAssetFinding(BuildRecord report, string severity, string code, string asset,
            string scope, string detail, string action = null, string guid = null)
        {
            report.findings.Add(new Finding { severity = severity, code = code, asset = asset, scope = scope,
                message = asset + ": " + detail, action = action, guid = guid });
        }

        private static void ScanTree(GameObject root, string path, string scope, BuildRecord report)
        {
            int scripts = 0, instances = 0, references = 0;
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
            {
                var owner = node.gameObject;
                scripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(owner);
                if (PrefabUtility.GetPrefabInstanceStatus(owner) == PrefabInstanceStatus.MissingAsset &&
                    (!node.parent || PrefabUtility.GetPrefabInstanceStatus(node.parent.gameObject) != PrefabInstanceStatus.MissingAsset))
                    instances++;
                foreach (var component in owner.GetComponents<Component>())
                {
                    if (!component || component is Transform) continue;
                    using var data = new SerializedObject(component);
                    using var property = data.GetIterator();
                    while (property.Next(true))
                    {
                        if (property.propertyType == SerializedPropertyType.ObjectReference &&
                            !property.objectReferenceValue && property.objectReferenceInstanceIDValue != 0) references++;
                    }
                }
            }
            string severity = scope == "UNCLASSIFIED" ? "WARN" : "BLOCK";
            if (scripts > 0) AddAssetFinding(report, severity, "MISSING_SCRIPT", path, scope, scripts.ToString());
            if (instances > 0) AddAssetFinding(report, "BLOCK", "MISSING_PREFAB_INSTANCE", path, scope, instances.ToString());
            if (references > 0) AddAssetFinding(report, severity, "BROKEN_SERIALIZED_OBJECT", path, scope, references.ToString());
        }

        private static readonly Regex SourcePrefab = new(@"^\s*m_SourcePrefab: \{fileID: -?\d+, guid: ([0-9a-f]{32}), type: \d+\}",
            RegexOptions.CultureInvariant);

        private static bool ScanPrefabSources(string path, string scope, BuildRecord report, Dictionary<string, bool> known)
        {
            var missing = new HashSet<string>(StringComparer.Ordinal);
            using var source = new StreamReader(path);
            if (source.ReadLine() != "%YAML 1.1") return false;
            while (source.ReadLine() is { } line)
            {
                if (!line.Contains("m_SourcePrefab:")) continue;
                var match = SourcePrefab.Match(line);
                if (!match.Success) continue;
                string guid = match.Groups[1].Value;
                if (!known.TryGetValue(guid, out bool resolves))
                    known[guid] = resolves = !string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(guid));
                if (!resolves) missing.Add(guid);
            }
            foreach (var guid in missing.OrderBy(value => value, StringComparer.Ordinal))
                AddAssetFinding(report, "BLOCK", "MISSING_PREFAB_GUID", path, scope, "GUID " + guid,
                    "Restore the original asset and metadata or verify source identity and local IDs before remapping.", guid);
            return missing.Count > 0;
        }

        private static HashSet<string> RuntimeDependencies(BuildRecord record, string[] assets)
        {
            var roots = new HashSet<string>(record.scenes, StringComparer.Ordinal);
            foreach (var path in assets)
            {
                if (path.StartsWith("Assets/StreamingAssets/", StringComparison.Ordinal) ||
                    path.StartsWith("Assets/", StringComparison.Ordinal) &&
                    !AssetDatabase.IsValidFolder(path) && !string.IsNullOrEmpty(AssetDatabase.GetImplicitAssetBundleName(path)))
                    roots.Add(path);
                if (path.Contains("/Resources/", StringComparison.Ordinal) && !path.Contains("/Editor/", StringComparison.Ordinal) &&
                    !AssetDatabase.IsValidFolder(path)) roots.Add(path);
                if (!path.StartsWith("Assets/", StringComparison.Ordinal) || !path.EndsWith(".asset", StringComparison.Ordinal)) continue;
                var type = AssetDatabase.GetMainAssetTypeAtPath(path);
                if (type?.FullName != "UnityEditor.AddressableAssets.Settings.AddressableAssetGroup") continue;
                using var group = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(path));
                var entries = group.FindProperty("m_SerializeEntries");
                if (entries == null)
                {
                    record.Add("BLOCK", "ADDRESSABLE_AUDIT_UNAVAILABLE", path, "Addressables entry schema changed. Verify the group in Unity.");
                    continue;
                }
                for (int i = 0; i < entries.arraySize; i++)
                {
                    string guid = entries.GetArrayElementAtIndex(i).FindPropertyRelative("m_GUID")?.stringValue;
                    if (string.IsNullOrEmpty(guid)) continue;
                    string address = AssetDatabase.GUIDToAssetPath(guid);
                    if (string.IsNullOrEmpty(address)) record.Add("BLOCK", "ADDRESSABLE_MISSING_GUID", path + " | GUID " + guid);
                    else if (AssetDatabase.IsValidFolder(address))
                        roots.UnionWith(AssetDatabase.FindAssets("", new[] { address }).Select(AssetDatabase.GUIDToAssetPath));
                    else roots.Add(address);
                }
            }
            return new HashSet<string>(AssetDatabase.GetDependencies(roots.ToArray(), true), StringComparer.Ordinal);
        }

        public static void Audit(BuildRecord r, bool all, bool interactive = true)
        {
            string[] assets = AssetDatabase.GetAllAssetPaths();
            var reachable = RuntimeDependencies(r, assets);
            var sceneDependencies = new HashSet<string>(AssetDatabase.GetDependencies(r.scenes.ToArray(), true), StringComparer.Ordinal);
            var paths = new HashSet<string>(reachable, StringComparer.Ordinal);
            if (all) paths.UnionWith(assets.Where(path => path.StartsWith("Assets/", StringComparison.Ordinal)));
            var modelGuids = new Dictionary<string, bool>(StringComparer.Ordinal);
            var files = new List<SizeEntry>(); int textureCount=0,prefabCount=0,sceneCount=0,largeTextures=0,readable=0;
            var sorted = new List<string>(paths); sorted.Sort(StringComparer.Ordinal);
            try {
                for(int i=0;i<sorted.Count;i++) {
                    var p=sorted[i]; if(!p.StartsWith("Assets/",StringComparison.Ordinal)) continue;
                    string scope = r.scenes.Contains(p) ? "ENABLED_SCENE" : sceneDependencies.Contains(p) ? "SCENE_DEPENDENCY" :
                        reachable.Contains(p) ? "RUNTIME_CANDIDATE" : "UNCLASSIFIED";
                    if(interactive && !Application.isBatchMode && i%50==0 && EditorUtility.DisplayCancelableProgressBar("Spark V3 deep audit",p,(float)i/Math.Max(1,sorted.Count))) { r.Add("BLOCK","AUDIT_CANCELLED","Deep audit cancelled."); return; }
                    string full=Path.Combine(SmartBuild.Root,p); if(File.Exists(full)) files.Add(new SizeEntry{path=p,bytes=new FileInfo(full).Length});
                    if(AssetImporter.GetAtPath(p) is TextureImporter tex) { textureCount++; var android=tex.GetPlatformTextureSettings("Android"); int size=android.overridden?android.maxTextureSize:tex.maxTextureSize; if(size>2048) largeTextures++; if(tex.isReadable) readable++; }
                    if(p.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase)) {
                        prefabCount++;
                        ScanPrefabSources(p, scope, r, modelGuids);
                        var root=AssetDatabase.LoadAssetAtPath<GameObject>(p);
                        if(root==null) { AddAssetFinding(r, "BLOCK", "PREFAB_LOAD", p, scope, "Unity could not load the prefab."); continue; }
                        ScanTree(root, p, scope, r);
                    }
                    if(p.EndsWith(".unity",StringComparison.OrdinalIgnoreCase)) {
                        sceneCount++;
                        ScanPrefabSources(p, scope, r, modelGuids);
                        ScanScene(p, scope, r);
                    }
                }
                files.Sort((a,b)=>b.bytes.CompareTo(a.bytes)); if(files.Count>50) files.RemoveRange(50,files.Count-50); r.largeSourceAssets=files;
                r.Add("INFO","AUDIT_SCOPE",paths.Count+" asset paths; "+sceneCount+" scenes; "+prefabCount+" prefabs; "+textureCount+" texture importers.",
                    "Confirmed runtime roots: enabled scenes, Resources and Addressables. Other inspected assets have unconfirmed runtime reachability. Review those findings before discarding content.");
                r.Add("INFO","OPTIMIZATION",largeTextures+" textures with max size >2048; "+readable+" readable textures.","Review Android overrides and CPU readability needs. No automatic quality reduction. Source file sizes are not runtime memory or installed size.");
            } finally { if(interactive && !Application.isBatchMode) EditorUtility.ClearProgressBar(); }
        }

        private static void ScanScene(string path, string scope, BuildRecord report)
        {
            Scene preview = default;
            var errors = new HashSet<string>(StringComparer.Ordinal);
            void RecordLoadError(string message, string stack, LogType type)
            {
                if (type is LogType.Error or LogType.Exception or LogType.Assert ||
                    message.IndexOf("Missing Prefab", StringComparison.OrdinalIgnoreCase) >= 0)
                    errors.Add(message);
            }

            try
            {
                Application.logMessageReceived += RecordLoadError;
                try { preview = EditorSceneManager.OpenPreviewScene(path); }
                finally { Application.logMessageReceived -= RecordLoadError; }
                if (!preview.IsValid()) throw new IOException("Invalid preview scene");
                foreach (var root in preview.GetRootGameObjects()) ScanTree(root, path, scope, report);
            }
            catch (Exception error) { AddAssetFinding(report, "BLOCK", "SCENE_AUDIT_FAILED", path, scope, error.Message); }
            finally { if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview); }

            foreach (string error in errors.OrderBy(message => message, StringComparer.Ordinal))
                AddAssetFinding(report, "BLOCK", "SCENE_LOAD_ERROR", path, scope, error);
        }
        public static void CapturePacked(BuildReport report, BuildRecord r)
        {
            var sizes=new Dictionary<string,long>(StringComparer.Ordinal); foreach(var pack in report.packedAssets) foreach(var item in pack.contents) { string path=string.IsNullOrEmpty(item.sourceAssetPath)?"(internal)":item.sourceAssetPath; sizes.TryGetValue(path,out long old); sizes[path]=old+(long)item.packedSize; }
            foreach(var kv in sizes) r.packedAssets.Add(new SizeEntry{path=kv.Key,bytes=kv.Value}); r.packedAssets.Sort((a,b)=>b.bytes.CompareTo(a.bytes)); if(r.packedAssets.Count>50) r.packedAssets.RemoveRange(50,r.packedAssets.Count-50);
        }
        [Serializable] private sealed class RepairSnapshot { public bool split; public int backend, architectures; public string utc; }
        private static string RepairPath => Path.Combine(SmartBuild.OutputRoot,"Certification","last-settings-repair.json");
        public static void ApplyConfiguration(bool release)
        {
            if(SmartBuild.Busy || SmartBuild.Interrupted) throw new InvalidOperationException("Editor busy or recovery required.");
            var old=new RepairSnapshot { split=PlayerSettings.Android.buildApkPerCpuArchitecture, backend=(int)PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android), architectures=(int)PlayerSettings.Android.targetArchitectures, utc=DateTime.UtcNow.ToString("o") };
            Directory.CreateDirectory(Path.GetDirectoryName(RepairPath));
            if(File.Exists(RepairPath)) File.Copy(RepairPath,Path.Combine(Path.GetDirectoryName(RepairPath),"repair-"+Guid.NewGuid().ToString("N")+".json"));
            File.WriteAllText(RepairPath,JsonUtility.ToJson(old,true));
            try { PlayerSettings.Android.buildApkPerCpuArchitecture=false; if(release) { PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android,ScriptingImplementation.IL2CPP); PlayerSettings.Android.targetArchitectures |= AndroidArchitecture.ARM64; } AssetDatabase.SaveAssets(); }
            catch { RestoreConfiguration(); throw; }
        }
        public static void RestoreConfiguration()
        {
            if(SmartBuild.Busy || SmartBuild.Interrupted) throw new InvalidOperationException("Editor busy or recovery required.");
            var old=JsonUtility.FromJson<RepairSnapshot>(File.ReadAllText(RepairPath)); if(old==null || string.IsNullOrEmpty(old.utc)) throw new InvalidDataException("Invalid settings backup.");
            PlayerSettings.Android.buildApkPerCpuArchitecture=old.split;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android,(ScriptingImplementation)old.backend);
            PlayerSettings.Android.targetArchitectures=(AndroidArchitecture)old.architectures;
            AssetDatabase.SaveAssets();
        }
        public static bool CacheRetryEligible(BuildRecord r)
        {
            if(r.result!="FAILED" || SmartBuild.Interrupted) return false;
            string s=string.Join("\n",r.messages).ToLowerInvariant();
            if(s.Contains("out of memory")||s.Contains("outofmemory")||s.Contains("error cs")||s.Contains("duplicate")||s.Contains("keystore")||s.Contains("missing script")||s.Contains("signing")||s.Contains("no space")) return false;
            return s.Contains("corrupt cache")||s.Contains("cache is corrupted")||s.Contains("artifact database is corrupted")||s.Contains("cache checksum mismatch");
        }
        public static BuildRecord Run(LocalSettings settings)
        {
            var first=SmartBuild.Run(settings);
            if(!settings.autoCacheRetry || settings.cleanBuild || !CacheRetryEligible(first)) return first;
            bool old=settings.cleanBuild; try { settings.cleanBuild=true; var second=SmartBuild.Run(settings); second.Add("INFO","RETRY","One native clean-cache retry after "+first.id); SmartBuild.WriteReport(second); return second; } finally { settings.cleanBuild=old; }
        }
    }
}
