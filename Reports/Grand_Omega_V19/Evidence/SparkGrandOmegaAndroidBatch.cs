using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

internal static class SparkGrandOmegaAndroidBatch
{
    public static void Build()
    {
        var log = Environment.GetEnvironmentVariable("SPARK_V19_ANDROID_BATCH_REPORT");
        var output = Environment.GetEnvironmentVariable("SPARK_V19_ANDROID_BATCH_APK");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            File.WriteAllText(log, "Started " + DateTimeOffset.Now.ToString("O") + "\n");
            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0 || !scenes[0].EndsWith("/Bootstrap.unity", StringComparison.Ordinal) ||
                PlayerSettings.Android.targetArchitectures != AndroidArchitecture.ARM64 ||
                PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) != ScriptingImplementation.IL2CPP ||
                PlayerSettings.Android.useCustomKeystore)
                throw new InvalidOperationException("Saved snapshot did not satisfy Bootstrap, ARM64, IL2CPP and debug signing requirements.");
            EditorUserBuildSettings.buildAppBundle = false;
            File.AppendAllText(log, $"Unity {Application.unityVersion}; ARM64; IL2CPP; {scenes.Length} enabled scenes.\n");
            var report = BuildPipeline.BuildPlayer(scenes, output, BuildTarget.Android,
                BuildOptions.Development | BuildOptions.CompressWithLz4);
            File.AppendAllText(log, $"{report.summary.result}; errors={report.summary.totalErrors}; warnings={report.summary.totalWarnings}; bytes={report.summary.totalSize}; elapsed={report.summary.totalTime}.\n{output}\n");
            foreach (var step in report.steps)
                foreach (var item in step.messages)
                    if (item.type is LogType.Error or LogType.Exception or LogType.Assert)
                        File.AppendAllText(log, step.name + ": " + item.content + "\n");
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(2);
        }
        catch (Exception error)
        {
            if (!string.IsNullOrEmpty(log)) File.AppendAllText(log, "FAILED: " + error + "\n");
            Debug.LogException(error);
            EditorApplication.Exit(2);
        }
    }
}
