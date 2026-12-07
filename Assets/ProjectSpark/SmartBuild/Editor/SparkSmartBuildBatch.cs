using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.SmartBuild
{
    public static class SparkSmartBuildBatch
    {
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
                var settings = SmartBuild.Load(); var args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "-sparkMode")
                    {
                        if (i + 1 >= args.Length || !Enum.TryParse<BuildMode>(args[++i], true, out var mode) || !Enum.IsDefined(typeof(BuildMode), mode)) throw new ArgumentException("Invalid -sparkMode.");
                        settings.mode = mode;
                    }
                    else if (args[i] == "-sparkClean") settings.cleanBuild = true;
                    else if (args[i] == "-sparkStrict") settings.strictWarnings = true;
                    else if (args[i] == "-sparkAutoRetry") settings.autoCacheRetry = true;
                }
                BuildRecord record;
                if (build) { if (Array.IndexOf(args, "-sparkConfirmPlayerBuild") < 0) throw new InvalidOperationException("Missing explicit -sparkConfirmPlayerBuild."); record = SmartBuildAdvanced.Run(settings); code = record.result == "SUCCEEDED" ? 0 : 2; }
                else { record = SmartBuild.Preflight(settings, gates); record.result = (record.HasErrors || (settings.strictWarnings && record.HasWarnings)) ? "PREFLIGHT_BLOCKED" : "PREFLIGHT_PASSED"; SmartBuild.WriteReport(record); code = record.result == "PREFLIGHT_PASSED" ? 0 : 2; }
                Debug.Log("[Spark Build] " + record.result + " | report " + record.id);
                if (code != 0)
                    foreach (var group in record.findings.Where(item => item.severity == "BLOCK").GroupBy(item => item.code))
                        Debug.LogWarning($"[Spark Build] BLOCK {group.Key} ({group.Count()}): {group.First().message}");
            }
            catch (Exception ex) { Debug.LogError("[Spark Build] " + ex); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}
