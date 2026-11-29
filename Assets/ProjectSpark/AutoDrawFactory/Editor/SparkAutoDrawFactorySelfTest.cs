#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    internal static class SparkAutoDrawFactorySelfTest
    {
        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Run Editor Safety Self-Test")]
        internal static void Run()
        {
            var levels = SparkAutoDrawFactoryBuilder.Discover();
            var reader = new SparkAutoDrawSourceDiscovery();
            Run(levels.Where(level => level.level <= 130).Select(level => SparkAutoDrawFactoryBuilder.Assess(level, reader)).ToArray());
        }

        internal static void Run(SparkAutoDrawFactoryBuilder.Assessment[] assessments)
        {
            Require(assessments.Select(assessment => assessment.candidate.level).SequenceEqual(Enumerable.Range(1, 130)),
                "Campaign registration contains Levels 1–130.");
            Require(assessments.All(assessment => assessment.candidate.layout &&
                assessment.candidate.layout.LevelDefinition == assessment.candidate.definition),
                "Every campaign entry resolves its authored layout and definition.");
            var lev20 = assessments.Single(item => item.candidate.level == 20);
            Require(lev20.sources.Any(source => source.nativeApproved) && lev20.steps.Count == 0, "Level 20 is indexed read-only.");
            Require(assessments.Single(item => item.candidate.level == 18).candidate.layout &&
                SparkAutoDrawFactoryBuilder.GetRecipe(18), "Level 18's original recipe ScriptableObject resolves.");
            Require(assessments.Where(item => item.candidate.level is >= 12 and <= 15).All(item =>
                item.steps.Any(step => step.action == SparkAutoDrawActionKind.InstallResistor) &&
                item.steps.Any(step => step.action == SparkAutoDrawActionKind.ActivatePower)), "Resistor JSON imports pick/place and power.");
            Require(assessments.Single(item => item.candidate.level == 29).steps.Any(step => step.id == "verify-fixed-feed" ||
                step.action == SparkAutoDrawActionKind.Inspect), "Level 29 fixed feed and readback survive import.");
            Require(assessments.Single(item => item.candidate.level == 37).steps.Any(step => step.action == SparkAutoDrawActionKind.KelvinSense),
                "Kelvin phase survives import.");
            Require(assessments.Single(item => item.candidate.level == 103).sources.Any(source =>
                source.format.Contains("sequence CSV") && source.steps.Count > 0), "Board CSV records carry exact level ownership.");
            Require(assessments.SelectMany(item => item.steps).Count(step => step.action == SparkAutoDrawActionKind.NativeWire) > 100,
                "Authored wiring returned nonempty normalized records.");
            Require(assessments.All(item => !SparkAutoDrawFactoryBuilder.GetPlan(item.candidate.level) ||
                !SparkAutoDrawFactoryBuilder.GetPlan(item.candidate.level).IsApproved ||
                SparkAutoDrawFactoryBuilder.GetPlan(item.candidate.level).HasRecordedReview),
                "Generated assets require an explicit recorded review.");
            var step = new SparkAutoDrawStep { id = "wire", fromId = "a", toId = "b" };
            string initial = SparkAutoDrawDigest.Actions(new[] { step });
            step.toId = "c";
            Require(initial != SparkAutoDrawDigest.Actions(new[] { step }), "Changing an endpoint changes the graph digest.");
            Require(!SparkAutoDrawCampaignVerification.TryRequest("v28-campaign-20", out _) &&
                !SparkAutoDrawCampaignVerification.TryRequest("v28-campaign-30,31", out _) &&
                !SparkAutoDrawCampaignVerification.TryRequest("v28-campaign-51,51", out _) &&
                SparkAutoDrawCampaignVerification.TryRequest("v28-campaign-51,52", out var batch) && batch.Length == 2,
                "Campaign requests exclude the protected level, reject duplicate levels and stay within one batch.");
            Require(!SparkAutoDrawCampaignVerification.TryRequest("v31-campaign-20", out _) &&
                SparkAutoDrawCampaignVerification.TryRequest("v31-campaign-51,52", out var resumedBatch) && resumedBatch.Length == 2,
                "v31 continuation uses the same protected-level and chapter guards.");

            string record = "[Auto Draw Factory] Editor safety self-test passed. " + DateTime.UtcNow.ToString("O");
            Debug.Log(record);
            Directory.CreateDirectory(SparkAutoDrawFactoryBuilder.ReportFolder);
            File.WriteAllText(SparkAutoDrawFactoryBuilder.ReportFolder + "/Editor_Self_Test.log", record + "\n");
        }

        private static void Require(bool passed, string message)
        {
            if (!passed) throw new InvalidOperationException("[Auto Draw Factory] " + message);
        }
    }
}
#endif
