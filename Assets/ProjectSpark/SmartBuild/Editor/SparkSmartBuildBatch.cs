using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.SmartBuild
{
    public static class SparkSmartBuildBatch
    {
        [Serializable]
        private sealed class AuditRequest { public string session, mode; public bool strict; }

        private static string LiveAuditRequest => Path.Combine(SmartBuild.OutputRoot, "editor-audit.request.json");

        [InitializeOnLoadMethod]
        private static void WatchLiveAudit() => EditorApplication.update += PollLiveAudit;

        private static void PollLiveAudit()
        {
            if (Application.isBatchMode || SmartBuild.Busy || !File.Exists(LiveAuditRequest)) return;
            string requestText = File.ReadAllText(LiveAuditRequest);
            File.Delete(LiveAuditRequest);
            var request = JsonUtility.FromJson<AuditRequest>(requestText);
            if (request == null || !Guid.TryParseExact(request.session, "N", out _) ||
                !Enum.TryParse<BuildMode>(request.mode, out var mode) || !Enum.IsDefined(typeof(BuildMode), mode))
            {
                Debug.LogError("[Spark V3] Invalid live audit request.");
                return;
            }
            string session = Path.Combine(SmartBuildAdvanced.SessionRoot, request.session);
            if (!Directory.Exists(session)) return;
            var settings = SmartBuild.Load();
            settings.mode = mode;
            settings.strictWarnings = request.strict;
            var record = SmartBuild.Preflight(settings, includeGate: false, deep: false);
            try { SmartBuildAdvanced.Audit(record, all: true, interactive: false); }
            catch (Exception error) { record.Add("BLOCK", "DEEP_AUDIT_FAILED", error.ToString()); }
            PublishAudit(settings, record);
            string reply = Path.Combine(session, "EditorAudit.json");
            File.WriteAllText(reply + ".tmp", JsonUtility.ToJson(record, true));
            File.Move(reply + ".tmp", reply);
        }

        private static int PublishAudit(LocalSettings settings, BuildRecord record)
        {
            record.auditProtocol = 3;
            record.result = record.HasErrors || settings.strictWarnings && record.HasWarnings ? "PREFLIGHT_BLOCKED" : "PREFLIGHT_PASSED";
            SmartBuild.WriteReport(record);
            return record.result == "PREFLIGHT_PASSED" ? 0 : 2;
        }

        // Called by Unity -executeMethod. Validation is the default; building requires an explicit command.
        public static void Validate() { Execute(false); }
        public static void Audit() { Execute(false, false); }
        public static void Recover() { int code=1; try { SmartBuild.RecoverInterrupted(); code=0; } catch(Exception e) { Debug.LogError(e); } if(Application.isBatchMode) EditorApplication.Exit(code); }
        public static void Build() { Execute(true); }
        private static void Execute(bool build, bool gates = true)
        {
            int code = 1;
            try
            {
                Debug.Log("[Spark Smart Build] SUPERVISOR_PROTOCOL 3");
                var settings = SmartBuild.Load(); var args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "-sparkMode")
                    {
                        if (i + 1 >= args.Length || !Enum.TryParse<BuildMode>(args[++i], true, out var mode) || !Enum.IsDefined(typeof(BuildMode), mode)) throw new ArgumentException("Invalid -sparkMode.");
                        settings.mode = mode;
                    }
                    else if (args[i] == "-sparkClean") settings.cleanBuild = true;
                    else if (args[i] == "-sparkAllAssets") settings.auditAllAssets = true;
                    else if (args[i] == "-sparkStrict") settings.strictWarnings = true;
                    else if (args[i] == "-sparkAutoRetry") settings.autoCacheRetry = true;
                }
                BuildRecord record;
                if (build) { if (Array.IndexOf(args, "-sparkConfirmPlayerBuild") < 0) throw new InvalidOperationException("Missing explicit -sparkConfirmPlayerBuild."); record = SmartBuildAdvanced.Run(settings); code = record.result == "SUCCEEDED" ? 0 : 2; }
                else { record = SmartBuild.Preflight(settings, gates); code = PublishAudit(settings, record); }
                if (code != 0)
                    foreach (var group in record.findings.Where(item => item.severity is "BLOCK" or "WARN").GroupBy(item => (item.severity, item.code)))
                        Debug.Log($"[Spark Finding] {group.Key.severity} | {group.Key.code} | {group.Count()} findings. First: {group.First().message}");
                Debug.Log("[Spark Build] " + record.result + " | report " + record.id);
            }
            catch (Exception ex) { Debug.LogError("[Spark Build] " + ex); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}
