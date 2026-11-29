#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ProjectSpark.SparkV5.Pro;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    internal static class SparkAutoDrawCampaign
    {
        internal const string Folder = "Reports/SuperAI_v28";
        internal const string Replays = Folder + "/Evidence";
        internal const string ReliabilityFolder = "Reports/SuperAI_v31";
        internal const string ReliabilityReplays = ReliabilityFolder + "/Evidence";
        private const string Request = "Logs/SparkWorkbench/run.request";
        private const string RunningRequest = "Spark.AutoDraw.Campaign.RunningRequest";
        private const string RemainingBatches = "Spark.AutoDraw.Campaign.RemainingBatches";
        private const string PreviousCoverage = "Reports/SuperAI_v21/Level_1_to_130_Coverage.csv";

        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/COMPLETE CAMPAIGN")]
        internal static void CompleteCampaign() => StartBatches(int.MaxValue);

        internal static void StartBatches(int count)
        {
            SessionState.SetInt(RemainingBatches, count);
            Reconcile(startVerification: true);
        }

        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Pause Campaign After Current Batch")]
        private static void PauseBatches() => SessionState.SetInt(RemainingBatches, 0);

        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Export v28 Campaign Status")]
        internal static void Export() => Reconcile(startVerification: false);

        private static void Reconcile(bool startVerification)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || File.Exists(Request))
            {
                Debug.LogWarning("[Auto Draw Campaign] Verification or compilation is active. Wait for Edit Mode.");
                return;
            }

            var levels = SparkAutoDrawFactoryBuilder.Discover();
            if (!levels.Select(level => level.level).SequenceEqual(Enumerable.Range(1, 130)))
                throw new InvalidOperationException("Expected one authored campaign level for each number from 1 through 130.");
            var discovery = new SparkAutoDrawSourceDiscovery();
            var assessments = levels.Select(level => SparkAutoDrawFactoryBuilder.Assess(level, discovery)).ToArray();
            if (startVerification)
            {
                Directory.CreateDirectory(SparkAutoDrawFactoryBuilder.Recipes);
                Directory.CreateDirectory(SparkAutoDrawFactoryBuilder.Plans);
                AssetDatabase.Refresh();
                foreach (var assessment in assessments)
                    SparkAutoDrawFactoryBuilder.Persist(assessment);
                AssetDatabase.SaveAssets();
                SparkAutoDrawFactorySelfTest.Run(assessments);
            }

            var queue = WriteReports(assessments);
            if (startVerification) QueueNext(queue);
        }

        private static void QueueNext(List<(int level, int batch, string fixture)> queue)
        {
            int remaining = SessionState.GetInt(RemainingBatches, 0);
            if (remaining <= 0 || queue.Count == 0 || File.Exists(Request)) return;
            var first = queue[0];
            string request = first.fixture?.Replace("v28-", "v31-") ?? SparkAutoDrawCampaignVerification.ReliabilityPrefix +
                string.Join(",", queue.TakeWhile(item => item.fixture == null && item.batch == first.batch).Select(item => item.level));
            Directory.CreateDirectory(Path.GetDirectoryName(Request));
            using (var file = new FileStream(Request, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(file)) writer.Write(request);
            SessionState.SetString(RunningRequest, request);
            SessionState.SetInt(RemainingBatches, remaining - 1);
            Debug.Log("[Auto Draw Campaign] Queued isolated Play Mode verification " + request + ".");
        }

        internal static string FixtureReport(string request) =>
            $"{(request.StartsWith("v31-", StringComparison.Ordinal) ? ReliabilityReplays : Replays)}/{request}.txt";

        private static string LatestFixtureReport(string fixture)
        {
            string current = FixtureReport(fixture.Replace("v28-", "v31-"));
            if (File.Exists(current)) return current;
            return FixtureReport(fixture);
        }

        // Reassess only the completed fixture levels. The full scan runs when the campaign is requested.
        internal static void OnFixtureReturned(string request, string runReport)
        {
            bool continueCampaign = SessionState.GetString(RunningRequest, "") == request;
            if (continueCampaign) SessionState.EraseString(RunningRequest);
            if (!File.Exists(Path.Combine(Folder, "Campaign_Progress.csv")))
            {
                Export();
                return;
            }
            if (!SparkAutoDrawCampaignVerification.TryRequest(request, out int[] numbers))
            {
                if (!int.TryParse(request.Substring(request.Length - 2), out int number) || number == 20)
                    return;
                numbers = new[] { number };
            }
            var discovery = new SparkAutoDrawSourceDiscovery();
            var levels = SparkAutoDrawFactoryBuilder.Discover().Where(level => numbers.Contains(level.level));
            WriteReports(levels.Select(level => SparkAutoDrawFactoryBuilder.Assess(level, discovery)).ToArray(), merge: true);
            if (!continueCampaign || !File.Exists(runReport)) return;
            string log = File.ReadAllText(runReport);
            bool dedicated = !request.StartsWith(SparkAutoDrawCampaignVerification.ReliabilityPrefix, StringComparison.Ordinal);
            bool preserved = dedicated ? log.Contains("checkpoint unchanged", StringComparison.OrdinalIgnoreCase) ||
                log.Contains("checkpoint presence and digest unchanged", StringComparison.OrdinalIgnoreCase) :
                log.Contains("PASS Verification complete.", StringComparison.Ordinal);
            if (!preserved || !log.Contains("Returned to Edit Mode.", StringComparison.Ordinal)) return;
            var progress = new SparkAutoDrawCsv(Path.Combine(Folder, "Campaign_Progress.csv"));
            var pending = progress.Rows.Where(row => progress.Get(row, "QueueState") == "Queued")
                .Select(row => (level: int.Parse(progress.Get(row, "Level")), batch: progress.Get(row, "Batch")[0] - 'A',
                    fixture: string.IsNullOrEmpty(progress.Get(row, "Fixture")) ? null : progress.Get(row, "Fixture"))).ToList();
            // A stale or interrupted batch must not loop automatically against the same recorded revision.
            if (!pending.Any(item => numbers.Contains(item.level))) QueueNext(pending);
        }

        internal static bool RequiresDedicatedVerification(SparkAutoDrawFactoryBuilder.Assessment assessment) => ExactFixture(assessment) != null;

        internal static bool PassedDedicatedVerification(SparkAutoDrawFactoryBuilder.Assessment assessment)
        {
            string fixture = ExactFixture(assessment);
            string path = fixture == null ? null : LatestFixtureReport(fixture);
            return path != null && File.Exists(path) && PassedDedicatedVerification(assessment, File.ReadAllText(path));
        }

        private static bool PassedDedicatedVerification(SparkAutoDrawFactoryBuilder.Assessment assessment, string replay)
        {
            string revision = assessment.layoutRevision;
            return !string.IsNullOrEmpty(revision) && replay.Contains("Review revision " + revision + ".", StringComparison.Ordinal) &&
                HasPassingDedicatedRecord(assessment.candidate.level, replay);
        }

        private static bool HasPassingDedicatedRecord(int level, string replay) =>
                replay.Contains("PASS Verification complete.", StringComparison.Ordinal) &&
                replay.Contains("Returned to Edit Mode.", StringComparison.Ordinal) && !replay.Contains("FAIL ", StringComparison.Ordinal) &&
                (level is 21 or 25 ? replay.Contains("PASS Campaign checkpoint unchanged", StringComparison.Ordinal) :
                    replay.Contains("PASS Player board checkpoint presence and digest unchanged.", StringComparison.Ordinal));

        private static List<(int level, int batch, string fixture)> WriteReports(
            SparkAutoDrawFactoryBuilder.Assessment[] assessments, bool merge = false)
        {
            Directory.CreateDirectory(Replays);
            var history = new SparkAutoDrawCsv(PreviousCoverage);
            var historical = history.Rows.ToDictionary(row => int.Parse(history.Get(row, "LevelNumber")));
            var current = ReadReplays(Replays);
            foreach (var entry in ReadReplays(ReliabilityReplays))
                current[entry.Key] = entry.Value.Concat(current.GetValueOrDefault(entry.Key) ?? Array.Empty<SparkAutoDrawCampaignVerification.Result>()).ToArray();
            var earlier = ReadReplays(SparkAutoDrawCampaignVerification.Folder);
            var queue = new List<(int level, int batch, string fixture)>();
            var progress = new List<string> { Row("Level", "Batch", "QueueState", "Fixture", "SourceRevision", "CurrentEvidence", "Blocker") };
            var coverage = new List<string> { Row("Level", "Layout", "AuthoredSource", "SourceRevision", "ProcedureAsset", "Actions",
                "StructuralValidation", "BoundNativeTools", "ReviewRequired", "ProductionApproval", "CurrentPlayMode", "CurrentNativeConstruction",
                "CurrentOfficialObjectives", "CurrentEvidence", "CurrentProductionReady", "RetainedPlayMode", "RetainedOfficialObjectives", "RetainedEvidence") };
            var missing = new List<string> { Row("Level", "Layout", "Action", "Target", "Source", "RequiredInputOrAdapter") };
            foreach (var assessment in assessments)
            {
                var level = assessment.candidate;
                int number = level.level, batch = (number - 1) / 10;
                var saved = SparkAutoDrawFactoryBuilder.GetPlan(number);
                var old = historical[number];
                string retained = history.Get(old, "PlayModeTestResult"), retainedOfficial = history.Get(old, "OfficialEvaluatorResult"),
                    retainedEvidence = history.Get(old, "EvidencePath");
                string fixture = ExactFixture(assessment);
                bool exactDraft = saved && !saved.HasRecordedReview && !saved.PayloadWasEdited &&
                    saved.SourceRevision == assessment.revision && assessment.state == SparkAutoDrawPlanState.Draft &&
                    !assessment.sources.Any(source => source.nativeApproved);
                current.TryGetValue(number, out var attempts);
                var latest = attempts?.FirstOrDefault();
                var exact = attempts?.FirstOrDefault(result => !string.IsNullOrEmpty(assessment.revision) && result.revision == assessment.revision);
                string approval = saved && saved.TryGetExecution(level.definition, level.layout, out _, out _) ? "Current Factory approval" :
                    assessment.sources.Any(source => source.nativeApproved) ? "Recorded legacy approval" :
                    saved && saved.HasRecordedReview ? "Recorded approval requires revalidation" : "Unapproved";
                string state = number == 20 ? "Protected" : "Blocked";
                string problem = assessment.issues.FirstOrDefault() ?? "";
                string playMode = latest == null ? "No current replay" : exact == null ? "Earlier revision tested" : exact.outcome;
                string nativeResult = exact == null ? "" : $"{exact.registeredWires}/{exact.expectedWires} original-hand registrations";
                string official = exact is { targetCount: > 0 } ? $"{exact.official}/{exact.targetCount}" : "";
                string evidence = exact?.evidence ?? latest?.evidence ?? "";
                bool passed = exact?.outcome == "Passed";
                bool attempted = exact != null;
                string fixturePath = fixture == null ? null : LatestFixtureReport(fixture);
                if (fixturePath != null && File.Exists(fixturePath))
                {
                    evidence = fixturePath;
                    string replay = File.ReadAllText(evidence);
                    attempted = replay.Contains("Returned to Edit Mode.", StringComparison.Ordinal);
                    passed = PassedDedicatedVerification(assessment, replay);
                    bool previouslyPassed = !passed && HasPassingDedicatedRecord(number, replay);
                    playMode = passed ? "Passed" : attempted ? "Stopped" : "In progress or interrupted";
                    int registrations = replay.Split('\n').Count(line => line.StartsWith("Native original-hand route ", StringComparison.Ordinal));
                    if (registrations > 0) nativeResult = registrations + " original-hand route registrations";
                    if (passed)
                    {
                        nativeResult = "Verified by dedicated native fixture";
                        official = $"{level.definition.TargetCount}/{level.definition.TargetCount}";
                    }
                    else if (previouslyPassed)
                    {
                        playMode = "Earlier revision passed";
                        retained = "AUTONOMOUS_PLAY_MODE_PASSED";
                        retainedOfficial = $"{level.definition.TargetCount}/{level.definition.TargetCount} at the tested revision";
                        retainedEvidence = fixturePath;
                        attempted = false;
                        nativeResult = "";
                        problem = "Passing native replay retained. Exact revision verification is needed before production review.";
                    }
                    else problem = replay.Split('\n').LastOrDefault(line => line.StartsWith("FAIL ", StringComparison.Ordinal))?.Trim() ?? problem;
                }
                if (earlier.TryGetValue(number, out var prior) && prior.Length > 0 && retained != "PLAY_MODE_PASSED")
                {
                    retained = prior[0].outcome;
                    retainedOfficial = prior[0].targetCount > 0 ? $"{prior[0].official}/{prior[0].targetCount}" : "";
                    retainedEvidence = prior[0].evidence;
                }
                // Level 25 passed its dedicated workstation replay before the v28 importer was installed.
                if (number == 25 && File.Exists("Reports/SuperAI_v23/v23.2/Level_025_Stock_PlayMode.txt"))
                {
                    const string prior25 = "Reports/SuperAI_v23/v23.2/Level_025_Stock_PlayMode.txt";
                    string replay = File.ReadAllText(prior25);
                    if (replay.Contains("PASS Level 25 native workstation:", StringComparison.Ordinal) &&
                        replay.Contains("PASS Verification complete.", StringComparison.Ordinal) &&
                        replay.Contains("Returned to Edit Mode.", StringComparison.Ordinal) && !replay.Contains("FAIL ", StringComparison.Ordinal))
                    {
                        retained = "PLAY_MODE_PASSED";
                        retainedOfficial = "5/5";
                        retainedEvidence = prior25;
                    }
                }
                if (number != 20)
                {
                    string retainedEngineBlocker = history.Get(old, "RemainingBlocker");
                    if (assessment.state == SparkAutoDrawPlanState.MissingSource && !string.IsNullOrWhiteSpace(retainedEngineBlocker))
                        problem = retainedEngineBlocker;
                    var sameRevision = prior?.FirstOrDefault(previous => !string.IsNullOrEmpty(assessment.revision) &&
                        previous.revision == assessment.revision);
                    bool retainedNativePass = retained is "AUTONOMOUS_PLAY_MODE_PASSED" or "Passed" ||
                        retained == "PLAY_MODE_PASSED" && !retainedOfficial.Contains("acceptance fixture", StringComparison.OrdinalIgnoreCase);
                    if (passed) state = "Verified in isolated Play Mode";
                    else if (attempted) { state = "Attempted"; if (exact != null) problem = exact.detail; }
                    else if (retainedNativePass) state = "Prior pass retained";
                    else if (sameRevision?.outcome == "Blocked")
                    {
                        state = "Prior exact revision blocked";
                        problem = sameRevision.stage + " | " + sameRevision.detail;
                    }
                    else if (exactDraft && (fixture != null || SparkAutoDrawCampaignVerification.CanVerifyWiring(assessment, saved)))
                    {
                        state = "Queued";
                        queue.Add((number, batch, fixture));
                    }
                    else if (string.IsNullOrEmpty(problem)) problem = "Requires an exact draft and a compatible isolated native replay fixture.";
                }

                progress.Add(Row(number, (char)('A' + batch), state, fixture, assessment.revision, evidence, problem));
                coverage.Add(Row(number, level.layout ? level.layout.name : "", assessment.selected?.path, assessment.revision,
                    saved && saved.Steps.Count > 0 ? AssetDatabase.GetAssetPath(saved) : "", assessment.steps.Count,
                    assessment.state, string.Join(" | ", assessment.steps.Where(step => string.IsNullOrEmpty(step.blockedReason))
                        .Select(step => step.nativeTool).Distinct()), number != 20 && !approval.StartsWith("Current ", StringComparison.Ordinal),
                    approval, playMode, nativeResult, official, evidence, passed && approval == "Current Factory approval",
                    retained, retainedOfficial, retainedEvidence));
                if (number == 20) continue;
                foreach (var step in assessment.steps.Where(step => !string.IsNullOrEmpty(step.blockedReason)))
                    missing.Add(Row(number, level.layout ? level.layout.name : "", step.id, step.targetId, step.evidence, step.blockedReason));
                foreach (string issue in assessment.issues.Distinct())
                    if (!assessment.steps.Any(step => !string.IsNullOrEmpty(step.blockedReason) && issue == step.id + ": " + step.blockedReason))
                        missing.Add(Row(number, level.layout ? level.layout.name : "", "", "", assessment.selected?.path ?? level.sourcePath, issue));
                if (state is "Attempted" or "Prior exact revision blocked")
                    missing.Add(Row(number, level.layout ? level.layout.name : "", "", "", evidence.Length > 0 ? evidence : retainedEvidence, problem));
                if (assessment.state == SparkAutoDrawPlanState.MissingSource && !assessment.issues.Contains(problem))
                    missing.Add(Row(number, level.layout ? level.layout.name : "", "", "", retainedEvidence, problem));
            }

            var updated = merge ? assessments.Select(assessment => assessment.candidate.level).ToHashSet() : null;
            Save("Campaign_Progress.csv", progress, updated);
            Save("AutoDraw_Coverage.csv", coverage, updated);
            Save("Missing_Evidence.csv", missing, updated);
            Directory.CreateDirectory(ReliabilityFolder);
            var coverageFile = new SparkAutoDrawCsv(Path.Combine(Folder, "AutoDraw_Coverage.csv"));
            var progressFile = new SparkAutoDrawCsv(Path.Combine(Folder, "Campaign_Progress.csv"));
            var progressIndex = progressFile.Rows.ToDictionary(row => progressFile.Get(row, "Level"));
            WriteCsv(Path.Combine(ReliabilityFolder, "Level_1_to_130_Progress.csv"),
                new[] { SparkAutoDrawCsv.Encode(coverageFile.Headers.Concat(new[] { "Batch", "QueueState", "Blocker" })) }
                .Concat(coverageFile.Rows.Select(row =>
                {
                    var entry = progressIndex[coverageFile.Get(row, "Level")];
                    return SparkAutoDrawCsv.Encode(row.Concat(new[] { progressFile.Get(entry, "Batch"),
                        progressFile.Get(entry, "QueueState"), progressFile.Get(entry, "Blocker") }));
                })));
            if (!merge) Debug.Log($"[Auto Draw Campaign] Indexed {assessments.Length} layouts and {queue.Count} pending isolated replays.");
            return queue;
        }

        private static string ExactFixture(SparkAutoDrawFactoryBuilder.Assessment assessment) => assessment.native switch
        {
            { workstationProcedure: true } when assessment.candidate.level is 21 or 25 => $"v28-stock{assessment.candidate.level}",
            { boardProcedure: SparkNativeWiringPlan.BoardProcedure.SensorMatrixCommissioning or
                SparkNativeWiringPlan.BoardProcedure.VoltageGuardianCommissioning or
                SparkNativeWiringPlan.BoardProcedure.TransientShieldCommissioning } => $"v28-board{assessment.candidate.level}",
            _ => null
        };

        private static Dictionary<int, SparkAutoDrawCampaignVerification.Result[]> ReadReplays(string folder)
        {
            if (!Directory.Exists(folder)) return new();
            return Directory.EnumerateFiles(folder, "Level_*.json").OrderByDescending(path => File.GetLastWriteTimeUtc(path))
                .Select(path => JsonUtility.FromJson<SparkAutoDrawCampaignVerification.Result>(File.ReadAllText(path)))
                .Where(result => result != null && result.level > 0 && File.Exists(result.evidence))
                .GroupBy(result => result.level).ToDictionary(group => group.Key, group => group.ToArray());
        }

        private static string Row(params object[] values) => SparkAutoDrawCsv.Encode(values);

        private static void Save(string filename, List<string> lines, HashSet<int> updated)
        {
            string path = Path.Combine(Folder, filename);
            if (updated != null && File.Exists(path))
            {
                var previous = new SparkAutoDrawCsv(path);
                lines.AddRange(previous.Rows.Where(row => !updated.Contains(int.Parse(previous.Get(row, "Level"))))
                    .Select(row => SparkAutoDrawCsv.Encode(row)));
            }
            WriteCsv(path, lines.Take(1).Concat(lines.Skip(1).OrderBy(line =>
                int.Parse(line.AsSpan(1, line.IndexOf('"', 1) - 1)))));
        }

        private static void WriteCsv(string path, IEnumerable<string> lines)
        {
            string temporary = path + ".tmp";
            File.WriteAllLines(temporary, lines);
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }
    }
}
#endif
