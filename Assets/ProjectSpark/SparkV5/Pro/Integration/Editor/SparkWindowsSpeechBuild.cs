using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal sealed class SparkWindowsSpeechBuild : IPostprocessBuildWithReport
    {
        public int callbackOrder => 100;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.StandaloneWindows64 &&
                report.summary.platform != BuildTarget.StandaloneWindows) return;
            string executable = report.summary.outputPath;
            string streaming = Path.Combine(Path.GetDirectoryName(executable),
                Path.GetFileNameWithoutExtension(executable) + "_Data", "StreamingAssets");
            if (Directory.Exists(PiperSource)) StagePiper(PiperSource, Path.Combine(streaming, "Piper"));
            string source = Environment.GetEnvironmentVariable("SPARK_WINDOWS_SPEECH_PACKAGE");
            if (!string.IsNullOrWhiteSpace(source)) Stage(source, Path.Combine(streaming, "SparkSpeech"));
        }

        internal static string PiperSource => Path.Combine(Path.GetDirectoryName(UnityEngine.Application.dataPath),
            "PlatformAssets", "Windows", "Piper");

        internal static void StagePiper(string source, string target)
        {
            if (!File.Exists(Path.Combine(source, "piper.exe")) ||
                !File.Exists(Path.Combine(source, "voices", "en_US-ryan-medium.onnx")) ||
                !Directory.Exists(Path.Combine(source, "espeak-ng-data")))
                throw new BuildFailedException("The Windows Piper runtime or voice is incomplete.");
            Copy(source, target, omitUnityMetadata: true);
        }

        internal static void Stage(string source, string target)
        {
            if (!File.Exists(Path.Combine(source, "spark-stt.exe")) ||
                !File.Exists(Path.Combine(source, "model", "am", "final.mdl")))
                throw new BuildFailedException("The configured Spark Windows speech package is incomplete.");
            Copy(source, target);
        }

        private static void Copy(string source, string target, bool omitUnityMetadata = false)
        {
            Directory.CreateDirectory(target);
            foreach (string file in Directory.EnumerateFiles(source))
                if (!omitUnityMetadata || !file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                    File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
            foreach (string directory in Directory.EnumerateDirectories(source))
                Copy(directory, Path.Combine(target, Path.GetFileName(directory)), omitUnityMetadata);
        }
    }
}
