using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectSpark.SmartBuild
{
    public sealed class SparkSmartBuildWindow : EditorWindow
    {
        private LocalSettings settings;
        private BuildRecord record;
        private Vector2 scroll;
        private string evidence = "", status = "Idle", diagnostic = "";
        private bool showMessages;
        private int historyIndex;
        private string[] history = new string[0];
        private static readonly Color Cyan = new Color(.25f,.85f,.96f);
        private static readonly Color Green = new Color(.35f,.85f,.55f);
        private static readonly Color Amber = new Color(1f,.7f,.25f);
        private static readonly Color Red = new Color(1f,.35f,.38f);
        [MenuItem("Project Spark/Smart Build/Build Command Center", false, 1)]
        public static void Open() { var w = GetWindow<SparkSmartBuildWindow>("Spark Build"); w.minSize = new Vector2(610, 550); w.Show(); }
        private void OnEnable() { settings = SmartBuild.Load(); record = SmartBuild.Latest(); RefreshHistory(); }
        private void OnFocus() { settings = SmartBuild.Load(); }
        private void RefreshHistory()
        {
            history = Directory.Exists(SmartBuild.ReportRoot) ? Directory.GetFiles(SmartBuild.ReportRoot, "*.json") : new string[0];
            Array.Sort(history, StringComparer.Ordinal); Array.Reverse(history); if (history.Length > 30) Array.Resize(ref history, 30); historyIndex = 0;
        }
        private void Execute(Action action)
        {
            EditorApplication.delayCall += () => { try { action(); } catch (Exception ex) { status = ex.Message; Debug.LogError("[Spark Build] " + ex); } finally { if (this != null) { RefreshHistory(); Repaint(); } } };
        }
        private void Section(string title) { GUILayout.Space(10); var old = GUI.color; GUI.color = Cyan; EditorGUILayout.LabelField(title, EditorStyles.boldLabel); GUI.color = old; }
        private void ActionButton(string text, Action action, bool primary = false)
        {
            var old = GUI.backgroundColor; if (primary) GUI.backgroundColor = Cyan;
            if (GUILayout.Button(text, GUILayout.Height(primary ? 36 : 27))) Execute(action); GUI.backgroundColor = old;
        }
        private void OnGUI()
        {
            if (settings == null) settings = SmartBuild.Load();
            var header = GUILayoutUtility.GetRect(0, 76, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(header, new Color(.045f,.09f,.13f));
            var line = new Rect(header.x, header.yMax - 2, header.width, 2); EditorGUI.DrawRect(line, Cyan);
            var title = new GUIStyle(EditorStyles.boldLabel) { fontSize = 21, normal = { textColor = Color.white } };
            var sub = new GUIStyle(EditorStyles.label) { normal = { textColor = Cyan } };
            GUI.Label(new Rect(header.x+14,header.y+10,header.width-28,29), "SPARK  /  SMART BUILD", title);
            GUI.Label(new Rect(header.x+14,header.y+42,header.width-28,20), "ANDROID COMMAND CENTER  •  V3.0 RECOVERY  •  UNITY " + Application.unityVersion, sub);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Active target", EditorUserBuildSettings.activeBuildTarget.ToString());
            EditorGUILayout.LabelField("Compilation", CompileWatch.State + " / " + CompileWatch.Errors + " errors");
            EditorGUILayout.LabelField("Editor status", SmartBuild.Busy ? "BUSY" : SmartBuild.Interrupted ? "RECOVERY REQUIRED" : "IDLE");
            EditorGUILayout.HelpBox(status, MessageType.None);
            if (SmartBuild.Interrupted)
            {
                EditorGUILayout.HelpBox("Interrupted build detected. Restore temporary build settings before creating a new artifact.", MessageType.Warning);
                using (new EditorGUI.DisabledScope(SmartBuild.Busy)) ActionButton("Recover interrupted build", () => { SmartBuild.RecoverInterrupted(); status = "Recovery journal cleared; inspect previous partial artifacts."; record = SmartBuild.Latest(); });
            }
            using (new EditorGUI.DisabledScope(SmartBuild.Busy || SmartBuild.Interrupted))
            {
                Section("01  /  PREPARE ENVIRONMENT");
                EditorGUILayout.BeginHorizontal();
                ActionButton("Prepare Android", () => { status = SmartBuild.PrepareAndroid() ? "Android preparation requested. Wait for import and compilation." : "Unable to switch. Check Android modules and Editor state."; });
                ActionButton("Save open scenes", () => { status = EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo() ? "Scene save dialog completed; preflight will check remaining dirty scenes." : "Scene save cancelled."; });
                ActionButton("Recompile", () => { CompilationPipeline.RequestScriptCompilation(); status = "Compilation requested."; });
                EditorGUILayout.EndHorizontal();
                Section("02  /  BUILD CONFIGURATION");
                EditorGUI.BeginChangeCheck();
                settings.mode = (BuildMode)EditorGUILayout.EnumPopup("Pipeline", settings.mode);
                settings.cleanBuild = EditorGUILayout.ToggleLeft("Clean build cache (slower; for confirmed cache issues)", settings.cleanBuild);
                settings.strictWarnings = EditorGUILayout.ToggleLeft("Strict policy (block preflight warnings and enable Unity StrictMode)", settings.strictWarnings);
                settings.auditAllAssets = EditorGUILayout.ToggleLeft("Include all assets in investigation audits (always included for builds)", settings.auditAllAssets);
                settings.autoCacheRetry = EditorGUILayout.ToggleLeft("Allow one clean-cache retry for explicit corruption signatures", settings.autoCacheRetry);
                settings.checkMissingScripts = EditorGUILayout.ToggleLeft("Fail on missing scripts detected in processed build scenes", settings.checkMissingScripts);
                if (EditorGUI.EndChangeCheck()) SmartBuild.Save(settings);
                EditorGUILayout.LabelField("App version", PlayerSettings.bundleVersion + " / " + PlayerSettings.Android.bundleVersionCode);
                ActionButton("Apply supported configuration repairs (with backup)", () => {
                    if (!EditorUtility.DisplayDialog("Repair Android configuration", "Disable split APKs and, for release modes, set IL2CPP and enable ARM64? A snapshot of these settings is saved. Revalidate and recertify after changes.", "Apply", "Cancel")) return;
                    SmartBuildAdvanced.ApplyConfiguration(settings.mode != BuildMode.DevelopmentAPK); status = "Supported configuration repairs applied; recertify current source.";
                });
                ActionButton("Restore last configuration repair", () => {
                    if (!EditorUtility.DisplayDialog("Restore settings", "Restore the three previously saved Android settings? This may replace later manual changes to those settings.", "Restore", "Cancel")) return;
                    SmartBuildAdvanced.RestoreConfiguration(); status = "Restored saved Android settings.";
                });
                Section("03  /  READINESS GATES");
                if (settings.mode == SmartBuild.Internal)
                {
                    EditorGUILayout.HelpBox("Internal testing only. The original production gates remain separate. Review the current preflight findings below, including Level 1, certificate, tests and warnings. Never enter credentials here.",MessageType.Info);
                    if (record != null && record.mode == SmartBuild.Internal.ToString())
                    {
                        EditorGUILayout.SelectableLabel("Source " + record.fingerprint, GUILayout.Height(18));
                        EditorGUILayout.LabelField("Test receipt", string.IsNullOrEmpty(record.testSession) ? "Missing or stale" : record.testSession);
                        foreach (var f in record.findings)
                            if (f.code=="LEVEL1" || f.code=="UPLOAD_SHA256" || f.severity=="BLOCK") EditorGUILayout.HelpBox(f.message, f.severity=="BLOCK" ? MessageType.Warning : MessageType.Info);
                    }
                    ActionButton("Select Level 1 for Universal Auto Draw review",()=>Selection.activeObject=AssetDatabase.LoadMainAssetAtPath(SmartBuild.PlanPath));
                    for (int i=0;i<SmartBuild.Reviews.Length;i++)
                    {
                        int stage=i;
                        EditorGUILayout.LabelField(SmartBuild.Reviews[i],EditorStyles.wordWrappedLabel);
                        ActionButton("Review " + (i+1) + "  •  " + (string.IsNullOrEmpty(settings.internalDates[i]) ? "No record" : "Last recorded "+settings.internalDates[i]),()=>{
                            SmartBuild.ReviewInternal(settings,stage,record); status="Refresh preflight to verify current approvals.";
                        });
                    }
                }
                else
                {
                    EditorGUILayout.HelpBox("Approvals are local attestations, not automated gameplay certification. Both must match the current source snapshot. No player build is created by validation.", MessageType.Info);
                    EditorGUILayout.LabelField("Abilities", string.IsNullOrEmpty(settings.abilityFingerprint) ? "NOT APPROVED" : "Recorded " + settings.abilityUtc);
                    EditorGUILayout.LabelField("Finalization", string.IsNullOrEmpty(settings.finalFingerprint) ? "NOT APPROVED" : "Recorded " + settings.finalUtc);
                    evidence = EditorGUILayout.TextField("Report / evidence reference", evidence);
                    EditorGUILayout.BeginHorizontal();
                    ActionButton("Approve abilities", () => {
                        if (!EditorUtility.DisplayDialog("Readiness attestation", "Confirm that all intended manual and automatic abilities are complete and verified. The evidence reference will be recorded locally.", "Confirm", "Cancel")) return;
                        SmartBuild.Approve(settings, false, evidence); evidence = ""; status = "Ability approval recorded; finalization approval reset.";
                    });
                    ActionButton("Approve finalization", () => {
                        if (!EditorUtility.DisplayDialog("Finalization attestation", "Confirm that integration, finalization and required verification are complete for the current source. This does not run a player build.", "Confirm", "Cancel")) return;
                        SmartBuild.Approve(settings, true, evidence); evidence = ""; status = "Finalization approval recorded.";
                    });
                    ActionButton("Reset approvals", () => { settings.abilityFingerprint = settings.finalFingerprint = settings.abilityEvidence = settings.finalEvidence = settings.abilityUtc = settings.finalUtc = ""; SmartBuild.Save(settings); status = "Approvals cleared."; });
                    EditorGUILayout.EndHorizontal();
                }
                Section("04  /  VALIDATE & BUILD");
                EditorGUILayout.HelpBox("Both nonempty EditMode and PlayMode test runs are mandatory. Close Unity and use Tools/Run-Ultimate.ps1 -Action Certify. Source changes invalidate test evidence.", MessageType.Info);
                ActionButton("Deep scan without readiness gates — NO BUILD", () => { record = SmartBuild.Preflight(settings, false); record.result = record.HasErrors ? "AUDIT_BLOCKED" : "AUDIT_COMPLETE"; SmartBuild.WriteReport(record); status = record.result; });
                ActionButton("Run full preflight — NO BUILD", () => { record = SmartBuild.Preflight(settings); record.result = (record.HasErrors || (settings.strictWarnings && record.HasWarnings)) ? "PREFLIGHT_BLOCKED" : "PREFLIGHT_PASSED"; SmartBuild.WriteReport(record); status = record.result; }, true);
                ActionButton("Build selected Android pipeline", () => {
                    if (!EditorUtility.DisplayDialog("Start actual Android player build", "Run the selected pipeline after fresh validation? Output will be written into a new isolated folder. No upload or device installation occurs.", "Validate & Build", "Cancel")) return;
                    SmartBuild.Save(settings); status = "Build requested"; record = SmartBuildAdvanced.Run(settings); status = record.result;
                }, true);
            }
            Section("05  /  RESULTS & DIAGNOSTICS");
            EditorGUILayout.BeginHorizontal();
            ActionButton("Open output folder", () => { Directory.CreateDirectory(SmartBuild.OutputRoot); EditorUtility.RevealInFinder(SmartBuild.OutputRoot); });
            ActionButton("Open report folder", () => { Directory.CreateDirectory(SmartBuild.ReportRoot); EditorUtility.RevealInFinder(SmartBuild.ReportRoot); });
            ActionButton("Open Editor log", () => { if (File.Exists(Application.consoleLogPath)) EditorUtility.OpenWithDefaultApp(Application.consoleLogPath); else status = "Editor log not found."; });
            EditorGUILayout.EndHorizontal();
            if (history.Length > 0)
            {
                var labels = new string[history.Length]; for (int i = 0; i < labels.Length; i++) labels[i] = Path.GetFileNameWithoutExtension(history[i]);
                historyIndex = EditorGUILayout.Popup("Recent reports", Mathf.Clamp(historyIndex,0,history.Length-1), labels);
                ActionButton("Load selected report", () => { record = JsonUtility.FromJson<BuildRecord>(File.ReadAllText(history[historyIndex])); status = "Report loaded."; });
            }
            if (record != null)
            {
                EditorGUILayout.LabelField(record.result + "  |  " + record.mode, EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Scenes / errors / warnings", record.scenes.Count + " / " + record.errors + " / " + record.warnings);
                if (record.bytes > 0) EditorGUILayout.LabelField("Artifact", (record.bytes / 1048576d).ToString("F1") + " MiB  |  " + record.seconds.ToString("F1") + "s");
                if (!string.IsNullOrEmpty(record.output)) EditorGUILayout.SelectableLabel(record.output, EditorStyles.textField, GUILayout.Height(20));
                if (!string.IsNullOrEmpty(record.sha256)) EditorGUILayout.SelectableLabel(record.sha256, EditorStyles.textField, GUILayout.Height(20));
                foreach (var f in record.findings)
                {
                    var old = GUI.color; GUI.color = f.severity == "BLOCK" ? Red : f.severity == "WARN" ? Amber : f.severity == "PASS" ? Green : Cyan;
                    EditorGUILayout.LabelField(f.severity + "  /  " + f.code, EditorStyles.boldLabel); GUI.color = old;
                    EditorGUILayout.LabelField(f.message, EditorStyles.wordWrappedLabel); if (!string.IsNullOrEmpty(f.action)) EditorGUILayout.LabelField(f.action, EditorStyles.wordWrappedMiniLabel);
                    GUILayout.Space(4);
                }
                if (!string.IsNullOrEmpty(record.diagnosis)) EditorGUILayout.HelpBox(record.diagnosis, MessageType.Info);
                EditorGUILayout.LabelField("Test session", record.testSession ?? "None");
                foreach (var a in record.largeSourceAssets) EditorGUILayout.LabelField((a.bytes/1048576d).ToString("F1")+" MiB source | "+a.path, EditorStyles.wordWrappedMiniLabel);
                foreach (var a in record.packedAssets) EditorGUILayout.LabelField((a.bytes/1048576d).ToString("F1")+" MiB packed | "+a.path, EditorStyles.wordWrappedMiniLabel);
                showMessages = EditorGUILayout.Foldout(showMessages, "Build messages (first 2000 stored)");
                if (showMessages) foreach (var msg in record.messages) EditorGUILayout.LabelField(msg, EditorStyles.wordWrappedLabel);
            }
            Section("06  /  ASSET RECOVERY");
            EditorGUILayout.HelpBox("Close Unity and run Tools/Run-Ultimate.ps1 with Investigate to locate missing identities. Heal restores exact original prefab and metadata pairs from a trusted backup.", MessageType.Info);
            ActionButton("Open recovery reports", () =>
            {
                var directory = Path.Combine(SmartBuild.OutputRoot, "Recovery");
                Directory.CreateDirectory(directory);
                EditorUtility.RevealInFinder(directory);
            });
            Section("07  /  OFFLINE ERROR ANALYZER");
            EditorGUILayout.LabelField("Paste the first error or a log excerpt (no network requests).", EditorStyles.wordWrappedLabel);
            diagnostic = EditorGUILayout.TextArea(diagnostic, GUILayout.MinHeight(70));
            ActionButton("Analyze pasted error", () => { status = SmartBuild.Diagnose(diagnostic); });
            if (GUILayout.Button("Copy diagnostic result")) EditorGUIUtility.systemCopyBuffer = SmartBuild.Diagnose(diagnostic);
            EditorGUILayout.EndScrollView();
        }
        private void OnInspectorUpdate() { Repaint(); }
    }
}
