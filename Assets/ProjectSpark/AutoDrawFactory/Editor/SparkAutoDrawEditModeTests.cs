#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using ProjectSpark.SparkV5.Pro;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    public sealed class SparkAutoDrawEditModeTests
    {
        [Test]
        public void FinalNativeDrawingAlgorithms()
        {
            Assert.That(ProjectSpark.UI.VisualTeaching.SparkSchematicRenderer.TestSeriesLayoutV8(),Does.StartWith("PASS"));
            Assert.That(ProjectSpark.UI.VisualTeaching.SparkSchematicRenderer.TestPrecisionV9(),Does.StartWith("PASS"));
            Assert.That(ProjectSpark.UI.VisualTeaching.SparkSchematicRenderer.TestTopologyV10(),Does.StartWith("PASS"));
            Assert.That(ProjectSpark.UI.VisualTeaching.SparkSchematicRenderer.TestNetEquivalenceFinal(),Does.StartWith("PASS"));
        }

        [MenuItem("Tools/Project Spark/Visual Teaching/FINAL - Export 130-level source readiness")]
        public static void ExportFinalReadiness()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)
            {Debug.LogWarning("Stop Play Mode and wait for compilation before readiness audit.");return;}
            var definitions=AssetDatabase.FindAssets("t:SparkLevelDefinition").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<ProjectSpark.Gameplay.SparkLevelDefinition>).Where(a=>a).ToArray();
            var drawings=AssetDatabase.FindAssets("t:SparkLevelDrawingAsset").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<ProjectSpark.UI.VisualTeaching.SparkLevelDrawingAsset>).Where(a=>a).ToArray();
            var plans=AssetDatabase.FindAssets("t:SparkAutoDrawPlan").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<SparkAutoDrawPlan>).Where(a=>a).ToArray();
            var native=AssetDatabase.FindAssets("t:SparkNativeWiringPlan").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<SparkNativeWiringPlan>).Where(a=>a).ToArray();
            var rows=new System.Collections.Generic.List<string>{"Level,DefinitionAssets,DrawingAssets,ValidDrawingAssets,FactoryAssets,FactoryState,FactoryRecordedApproved,NativePlanAssets,NativeRecordedApproved,Runtime"};
            for(int level=1;level<=130;level++)
            {
                var key="level_"+level;
                var d=drawings.Where(a=>ProjectSpark.UI.VisualTeaching.SparkDrawCurrentLevel.TeachingRegistryKey(a.levelId)==key).ToArray();
                var f=plans.Where(a=>a.LevelNumber==level).ToArray();
                var n=native.Where(a=>a.LevelNumber==level).ToArray();
                string state=f.Length==1?f[0].State.ToString():f.Length==0?"Missing":"Ambiguous";
                rows.Add(SparkAutoDrawCsv.Encode(new object[]{level,definitions.Count(a=>a.LevelNumber==level),d.Length,
                    d.Count(a=>a.PageCount>0),f.Length,state,f.Count(a=>a.IsApproved),n.Length,n.Count(a=>a.IsApproved),"NOT RUN"}));
            }
            string folder="Reports/SparkV12_AAA_FINAL";Directory.CreateDirectory(folder);
            string report=Path.Combine(folder,"SourceReadiness_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss")+".csv");
            File.WriteAllLines(report,rows);
            Debug.Log("FINAL source inventory exported: "+report+". Asset presence/recorded approval is not runtime certification.");
        }

        [Test]
        public void BaselineDefineOrderIsCanonical()
        {
            const string prefix = "  scriptingDefineSymbols:\n    Android: ";
            Assert.AreEqual(SmartBuild.SmartBuild.CanonicalSettings(prefix+"A;B;C"),
                SmartBuild.SmartBuild.CanonicalSettings(prefix+"B;C;A"));
        }
        [Test]
        public void BaselineRestoresOnlyPendingSentisWrite()
        {
            const string yaml = "  scriptingDefineSymbols:\n    Android: A;B";
            const string sentis = ";SENTIS_ANALYTICS_ENABLED";
            var pending = SmartBuild.SmartBuild.CanonicalSettings(yaml,"B;A"+sentis);
            Assert.AreEqual(SmartBuild.SmartBuild.CanonicalSettings(yaml+sentis),pending);
            Assert.AreNotEqual(SmartBuild.SmartBuild.CanonicalSettings(yaml,"A;B"),pending);
            Assert.Throws<InvalidDataException>(()=>SmartBuild.SmartBuild.CanonicalSettings(yaml,"A;B;OTHER"));
            Assert.Throws<InvalidDataException>(()=>SmartBuild.SmartBuild.CanonicalSettings(yaml+sentis,"A;B"));
        }
        [Test]
        public void BaselineMeaningfulChangesInvalidate()
        {
            const string yaml = "  scriptingDefineSymbols:\n    Android: A;B\n  bundleVersion: 0.1.0\n";
            foreach (string modified in new[]{yaml.Replace("A;B","A;C"),yaml.Replace("0.1.0","0.1.1"),yaml+"  flag: 1"})
                Assert.AreNotEqual(SmartBuild.SmartBuild.CanonicalSettings(yaml),SmartBuild.SmartBuild.CanonicalSettings(modified));
            Assert.IsTrue(SmartBuild.SmartBuild.Bundle(SmartBuild.SmartBuild.Internal));
            Assert.AreNotEqual(SmartBuild.BuildMode.ReleaseAAB,SmartBuild.SmartBuild.Internal);
        }

        [Test]
        public void CitedCsvRoundTripsQuotedDependencyAndReadback()
        {
            string path = Path.Combine("Library", "SparkAutoDrawCsv_" + Guid.NewGuid().ToString("N") + ".csv");
            try
            {
                File.WriteAllLines(path, new[]
                {
                    SparkAutoDrawCsv.Encode(new object[] { "Level", "Required", "Readback" }),
                    SparkAutoDrawCsv.Encode(new object[] { 37, "W01,W02", "Native \"FORCE\"\nreadback" })
                });
                var csv = new SparkAutoDrawCsv(path);
                Assert.That(csv.Has("Level", "Required", "Readback"));
                var row = csv.Rows[0];
                Assert.That(csv.Get(row, "Required"), Is.EqualTo("W01,W02"));
                Assert.That(csv.Get(row, "Readback"), Is.EqualTo("Native \"FORCE\"\nreadback"));
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        [Test]
        public void GraphDigestIncludesDependenciesBindingsAndReadback()
        {
            var step = new SparkAutoDrawStep { id = "W2", fromId = "A", toId = "B", dependsOn = "W1", verification = "circuit" };
            var steps = new[] { step };
            string initial = SparkAutoDrawDigest.Actions(steps);
            step.dependsOn = "";
            string reordered = SparkAutoDrawDigest.Actions(steps);
            Assert.That(reordered, Is.Not.EqualTo(initial));
            step.toId = "C";
            string rebound = SparkAutoDrawDigest.Actions(steps);
            Assert.That(rebound, Is.Not.EqualTo(reordered));
            step.verification = "objective";
            Assert.That(SparkAutoDrawDigest.Actions(steps), Is.Not.EqualTo(rebound));
        }

        [Test]
        public void EmptyDraftCannotBeApproved()
        {
            var plan = ScriptableObject.CreateInstance<SparkAutoDrawPlan>();
            try
            {
                Assert.Throws<InvalidOperationException>(() => plan.EditorApprove("Unity test", null));
                Assert.That(plan.IsApproved, Is.False);
                Assert.That(plan.HasRecordedReview, Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(plan); }
        }

        [Test]
        public void StaleFactoryRevisionKeepsRecordedApprovalButCannotExecute()
        {
            var discovery = new SparkAutoDrawSourceDiscovery();
            var source = SparkAutoDrawFactoryBuilder.Discover().Where(candidate => candidate.level is >= 30 and <= 36)
                .Select(candidate => SparkAutoDrawFactoryBuilder.Assess(candidate, discovery))
                .First(result => result.state == SparkAutoDrawPlanState.Draft && result.native != null);
            var level = source.candidate;
            var native = ScriptableObject.CreateInstance<SparkNativeWiringPlan>();
            var plan = ScriptableObject.CreateInstance<SparkAutoDrawPlan>();
            try
            {
                native.LoadDraft(source.native);
                Assert.That(native.TryApprove("Unity test", source.selected.evidence, out string issue), Is.True, issue);
                Assert.That(native.ReviewAuthoredRevision(level.definition, level.layout, out issue), Is.True, issue);
                plan.EditorAssign(level.definition, level.layout, source.revision, "in-memory Unity test", source.steps, source.state);
                plan.EditorApprove("Unity test", native);
                Assert.That(plan.IsApproved, Is.True);
                plan.EditorMarkStale();
                Assert.That(plan.IsApproved, Is.False);
                Assert.That(plan.State, Is.EqualTo(SparkAutoDrawPlanState.Invalidated));
                Assert.That(plan.ReviewedRevision, Is.EqualTo(source.revision));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(plan);
                UnityEngine.Object.DestroyImmediate(native);
            }
        }

        [Test]
        public void BoardControllerRecordsWithoutAnAuthorizedAdapterRemainBlocked()
        {
            var level = SparkAutoDrawFactoryBuilder.Discover().Single(candidate => candidate.level == 106);
            var source = SparkAutoDrawFactoryBuilder.Assess(level, new SparkAutoDrawSourceDiscovery());
            Assert.That(source.steps.Any(step => step.action == SparkAutoDrawActionKind.FitBoardPart));
            Assert.That(source.steps.Any(step => step.action == SparkAutoDrawActionKind.PlateVia));
            Assert.That(source.steps.Any(step => step.action == SparkAutoDrawActionKind.InstallJumper));
            Assert.That(source.state, Is.EqualTo(SparkAutoDrawPlanState.Blocked));
            Assert.That(source.native, Is.Null);
        }

        [Test]
        public void NativePlanRejectsDuplicatePairWithReversedEndpoints()
        {
            var native = ScriptableObject.CreateInstance<SparkNativeWiringPlan>();
            try
            {
                native.LoadDraft(new SparkNativeWiringPlan.RecordedDraft
                {
                    levelNumber = 37, layoutName = "ExactFixture",
                    wires = new[]
                    {
                        new SparkNativeWiringPlan.WireStep { fromId = "A", toId = "B" },
                        new SparkNativeWiringPlan.WireStep { fromId = "B", toId = "A" }
                    }
                });
                Assert.That(native.ValidateStructure(out string issue), Is.False);
                Assert.That(issue, Does.Contain("Duplicate wire"));
            }
            finally { UnityEngine.Object.DestroyImmediate(native); }
        }

        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Run Edit Mode Tests %#&t")]
        public static void RunEditMode()
        {
            Directory.CreateDirectory(SparkAutoDrawFactoryBuilder.ReportFolder);
            var runner = ScriptableObject.CreateInstance<TestRunnerApi>();
            var report = new WriteReport();
            try
            {
                runner.RegisterCallbacks(report);
                runner.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode })
                    { runSynchronously = true });
            }
            finally
            {
                runner.UnregisterCallbacks(report);
                UnityEngine.Object.DestroyImmediate(runner);
            }
        }

        [Test]
        public void EngineeringFingerprintPreservesMaterialsButTracksBindings()
        {
            const string layout = "--- !u!23 &10\nm_Renderer:\n  m_Materials:\n  - {fileID: 7}\n  m_Enabled: 1\n" +
                "--- !u!114 &20\nMonoBehaviour:\n  terminalId: BAT_PLUS\n  resistance: 150\n" +
                "--- !u!65 &30\nBoxCollider:\n  m_Size: {x: 1, y: 1, z: 1}\n";
            string current = SparkEngineeringSourceRevision.CanonicalText(layout, true);
            Assert.That(SparkEngineeringSourceRevision.CanonicalText(layout.Replace("fileID: 7", "fileID: 8").Replace("\n", "\r\n"), true), Is.EqualTo(current));
            Assert.That(SparkEngineeringSourceRevision.CanonicalText(layout.Replace("BAT_PLUS", "BAT_MINUS"), true), Is.Not.EqualTo(current));
            Assert.That(SparkEngineeringSourceRevision.CanonicalText(layout.Replace("150", "330"), true), Is.Not.EqualTo(current));
            Assert.That(SparkEngineeringSourceRevision.CanonicalText(layout.Replace("z: 1", "z: 2"), true), Is.Not.EqualTo(current));
        }

        [Test]
        public void ScreenRayRejectsInvalidCoordinatesBeforeCameraProjection()
        {
            var target = new GameObject("Isolated screen ray camera");
            try
            {
                var camera = target.AddComponent<Camera>();
                camera.pixelRect = new Rect(12, 18, 128, 96);
                Assert.That(ProjectSpark.ScreenRaySafety.SparkSafeScreenRay.TryCreate(camera, camera.pixelRect.center, out _), Is.True);
                Assert.That(ProjectSpark.ScreenRaySafety.SparkSafeScreenRay.TryCreate(camera, new Vector2(float.PositiveInfinity, 20), out _), Is.False);
                Assert.That(ProjectSpark.ScreenRaySafety.SparkSafeScreenRay.TryCreate(camera, new Vector2(20, float.NaN), out _), Is.False);
                Assert.That(ProjectSpark.ScreenRaySafety.SparkSafeScreenRay.TryCreate(camera, camera.pixelRect.max + Vector2.one, out _), Is.False);
                camera.enabled = false;
                Assert.That(ProjectSpark.ScreenRaySafety.SparkSafeScreenRay.TryCreate(camera, camera.pixelRect.center, out _), Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(target); }
        }

        private sealed class WriteReport : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }
            public void RunFinished(ITestResultAdaptor result)
            {
                string path = Path.GetFullPath(SparkAutoDrawFactoryBuilder.ReportFolder + "/EditModeResults.xml");
                TestRunnerApi.SaveResultToFile(result, path);
            }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }
        }

        internal static void VerifyInOpenEditor(string outputFolder)
        {
            var fixture = new SparkAutoDrawEditModeTests();
            Action[] assertions = { fixture.CitedCsvRoundTripsQuotedDependencyAndReadback,
                fixture.GraphDigestIncludesDependenciesBindingsAndReadback, fixture.EmptyDraftCannotBeApproved,
                fixture.StaleFactoryRevisionKeepsRecordedApprovalButCannotExecute,
                fixture.BoardControllerRecordsWithoutAnAuthorizedAdapterRemainBlocked,
                fixture.NativePlanRejectsDuplicatePairWithReversedEndpoints, fixture.EngineeringFingerprintPreservesMaterialsButTracksBindings,
                fixture.ScreenRayRejectsInvalidCoordinatesBeforeCameraProjection };
            Directory.CreateDirectory(outputFolder);
            var records = new System.Collections.Generic.List<string> { "Unity Edit Mode | " + DateTime.UtcNow.ToString("O") };
            int passed = 0;
            foreach (var assertion in assertions)
            {
                try { assertion(); passed++; records.Add("PASS " + assertion.Method.Name); }
                catch (Exception error) { records.Add("FAIL " + assertion.Method.Name + " | " + error); }
            }
            records.Add($"{passed}/{assertions.Length} Factory Edit Mode assertions passed.");
            File.WriteAllLines(Path.Combine(outputFolder, "EditModeAssertions.txt"), records);
        }
    }
}
#endif
