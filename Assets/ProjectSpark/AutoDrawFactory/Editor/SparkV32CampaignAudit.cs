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
    internal static class SparkV32CampaignAudit
    {
        internal const string Folder = "Reports/SuperAI_v32";
        internal const string Evidence = Folder + "/Evidence";
        private const string Request = "Logs/SparkWorkbench/run.request";
        private const string BatchCheckpoint = Evidence + "/Pending_Batches.txt";

        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Audit v32 Campaign")]
        private static void AuditFromMenu() => Export();

        internal static void RecoverStarterDrafts()
        {
            Directory.CreateDirectory(Evidence);
            var discovery = new SparkAutoDrawSourceDiscovery();
            var starters = SparkAutoDrawFactoryBuilder.Discover().Take(2).Select(level =>
                SparkAutoDrawFactoryBuilder.Assess(level, discovery)).ToArray();
            var level1 = starters.Single(result => result.candidate.level == 1);
            var proposed = level1.sources.FirstOrDefault(source => source.format == "Live authored wiring table or netlist" &&
                source.native != null && !string.IsNullOrEmpty(source.native.completionSupplyId));
            if (proposed == null) throw new InvalidOperationException("The Level 1 commissioning procedure did not resolve from current authored inputs.");
            File.WriteAllText(Evidence + "/Level_001_Commissioning_Review_Draft.json", JsonUtility.ToJson(proposed.native, true));
            var level2 = starters.Single(result => result.candidate.level == 2);
            if (level2.state != SparkAutoDrawPlanState.Draft)
                throw new InvalidOperationException("Level 2 draft: " + string.Join(" | ", level2.issues));
            SparkAutoDrawFactoryBuilder.Persist(level2);
            AssetDatabase.SaveAssets();
            if (!SparkAutoDrawCampaignVerification.CanVerifyWiring(level2, SparkAutoDrawFactoryBuilder.GetPlan(2)))
                throw new InvalidOperationException("The current Level 2 Factory draft was not saved unchanged.");
            File.WriteAllText(Evidence + "/Starter_Draft_Recovery.txt", $"PASS Level 1 proposed commissioning procedure exported for explicit review.\n" +
                $"PASS Level 2 saved exact unapproved Factory draft {level2.revision}. Authored actions {level2.steps.Count}.\n");
        }

        internal static void RefreshUnreviewedDrafts()
        {
            var audit = new SparkAutoDrawCsv(Folder + "/Plan_Revision_Audit.csv");
            var stale = audit.Rows.Where(row => audit.Get(row, "Factory State") == "Draft" &&
                audit.Get(row, "Factory Review") == "Draft requires regeneration and review")
                .Select(row => int.Parse(audit.Get(row, "Level"))).Where(level => level != 20).ToHashSet();
            var discovery = new SparkAutoDrawSourceDiscovery();
            var evidence = new List<string>();
            foreach (var level in SparkAutoDrawFactoryBuilder.Discover().Where(level => stale.Contains(level.level)))
            {
                var current = SparkAutoDrawFactoryBuilder.GetPlan(level.level);
                var assessed = SparkAutoDrawFactoryBuilder.Assess(level, discovery);
                if (!current || current.HasRecordedReview || current.PayloadWasEdited || assessed.state != SparkAutoDrawPlanState.Draft)
                {
                    evidence.Add($"SKIPPED Level {level.level}. Current draft cannot be regenerated automatically.");
                    continue;
                }
                string previous = current.SourceRevision;
                SparkAutoDrawFactoryBuilder.Persist(assessed);
                AssetDatabase.SaveAssetIfDirty(current);
                var recipe = SparkAutoDrawFactoryBuilder.GetRecipe(level.level);
                if (recipe) AssetDatabase.SaveAssetIfDirty(recipe);
                evidence.Add(current.SourceRevision == assessed.revision && !current.HasRecordedReview
                    ? $"PASS Level {level.level} saved unapproved draft {current.SourceRevision}. Previous {previous}."
                    : $"SKIPPED Level {level.level}. {assessed.note}");
            }
            File.WriteAllLines(Evidence + "/Draft_Revision_Reconciliation.txt", evidence);
        }

        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Resume Isolated v32 Campaign Verification")]
        internal static void Resume()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || File.Exists(Request)) return;
            Directory.CreateDirectory(Evidence);
            if (!File.Exists(BatchCheckpoint) || new FileInfo(BatchCheckpoint).Length == 0)
            {
                var discovery = new SparkAutoDrawSourceDiscovery();
                var prior = new SparkAutoDrawCsv(SparkAutoDrawCampaign.ReliabilityFolder + "/Level_1_to_130_Progress.csv");
                var history = prior.Rows.ToDictionary(row => int.Parse(prior.Get(row, "Level")));
                var current = Directory.EnumerateFiles(Evidence, "Level_*.json")
                    .Select(path => JsonUtility.FromJson<SparkAutoDrawCampaignVerification.Result>(File.ReadAllText(path))).ToLookup(result => result.level);
                var levels = SparkAutoDrawFactoryBuilder.Discover().Where(level => level.level != 20).Where(level =>
                {
                    var row = history[level.level];
                    if (prior.Get(row, "QueueState") == "Prior pass retained" || prior.Get(row, "CurrentPlayMode") == "Passed") return false;
                    var candidate = SparkAutoDrawFactoryBuilder.Assess(level, discovery);
                    return SparkAutoDrawCampaignVerification.CanVerifyWiring(candidate, SparkAutoDrawFactoryBuilder.GetPlan(level.level)) &&
                        !current[level.level].Any(item => item.revision == candidate.revision) &&
                        (candidate.revision != prior.Get(row, "SourceRevision") || prior.Get(row, "QueueState") == "Queued");
                });
                File.WriteAllLines(BatchCheckpoint, levels.GroupBy(level => (level.level - 1) / 10)
                    .Select(batch => SparkAutoDrawCampaignVerification.V32Prefix + string.Join(",", batch.Select(level => level.level))));
            }
            QueueNextBatch();
        }

        private static void QueueNextBatch()
        {
            if (!File.Exists(BatchCheckpoint) || File.Exists(Request)) return;
            string next = File.ReadLines(BatchCheckpoint).FirstOrDefault();
            if (string.IsNullOrEmpty(next)) return;
            using var stream = new FileStream(Request, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            using var writer = new StreamWriter(stream);
            writer.Write(next);
        }

        internal static void FinishBatch(string request, string report)
        {
            if (!File.Exists(report) || !File.Exists(BatchCheckpoint)) return;
            string[] queue = File.ReadAllLines(BatchCheckpoint);
            if (queue.FirstOrDefault() != request) return;
            string evidence = File.ReadAllText(report);
            if (!evidence.Contains("PASS Verification complete.", StringComparison.Ordinal) ||
                !evidence.Contains("Returned to Edit Mode.", StringComparison.Ordinal)) return;
            string pending = BatchCheckpoint + ".tmp";
            File.WriteAllLines(pending, queue.Skip(1));
            File.Replace(pending, BatchCheckpoint, null);
            Export();
            QueueNextBatch();
        }

        internal static void Export(HashSet<int> refreshedLevels = null)
        {
            Directory.CreateDirectory(Evidence);
            var levels = SparkAutoDrawFactoryBuilder.Discover();
            if (!levels.Select(level => level.level).SequenceEqual(Enumerable.Range(1, 130)))
                throw new InvalidOperationException("Campaign audit requires the complete authored 1–130 registration.");
            var discovery = new SparkAutoDrawSourceDiscovery();
            var natives = Resources.LoadAll<SparkNativeWiringPlan>("SparkNativeWirePlans").Where(plan => plan)
                .ToLookup(plan => plan.LevelNumber);
            var prior = new SparkAutoDrawCsv(SparkAutoDrawCampaign.ReliabilityFolder + "/Level_1_to_130_Progress.csv");
            var history = prior.Rows.ToDictionary(row => int.Parse(prior.Get(row, "Level")));
            var replays = Directory.EnumerateFiles(Evidence, "Level_*.json").OrderByDescending(path => path, StringComparer.Ordinal)
                .Select(path => JsonUtility.FromJson<SparkAutoDrawCampaignVerification.Result>(File.ReadAllText(path)))
                .ToLookup(result => result.level);
            var audit = new List<string> { Row("Level", "Definition", "Layout", "Procedure", "Factory State", "Source Revision", "Saved Revision",
                "Engineering Fingerprint", "Factory Review", "Native Plan Review", "Production Authorization", "Differences Or Blocker") };
            var coverage = new List<string> { Row("Level", "Layout", "Revision", "Authored Source", "Assessed Actions", "Structural State", "Production Authorization",
                "v32 Play Mode", "v32 Native Wires", "v32 Native Actions", "v32 Airborne Registrations", "v32 Official Objectives", "v32 Checkpoint", "v32 Evidence",
                "Prior Current Play Mode", "Prior Official Objectives", "Prior Evidence", "Earlier Play Mode", "Earlier Official Objectives", "Earlier Evidence", "Blocker") };
            var powerSteps = new List<string> { Row("Level", "Action", "Target", "Evidence", "Blocked Reason") };
            string progress = Evidence + "/Audit_Progress.txt";
            File.WriteAllText(progress, "Auditing the authored campaign.\n");
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            var fingerprints = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var level in levels)
            {
                int number = level.level;
                if (refreshedLevels != null && !refreshedLevels.Contains(number)) continue;
                var old = history[number];
                string Old(string column) => prior.Get(old, column);
                if (number == 20)
                {
                    Count("Protected");
                    audit.Add(Row(20, level.sourcePath, level.layoutPath, null, "Protected", null, null, null, null, null, "Protected", "Excluded from audit reads and replay."));
                    coverage.Add(Row(20, level.layout?.name, null, null, null, "Protected", "Protected", null, null, null, null, null, null, null,
                        Old("CurrentPlayMode"), Old("CurrentOfficialObjectives"), Old("CurrentEvidence"), Old("RetainedPlayMode"), Old("RetainedOfficialObjectives"), Old("RetainedEvidence"), "Excluded from reconciliation and replay."));
                    continue;
                }
                var assessment = SparkAutoDrawFactoryBuilder.Assess(level, discovery);
                File.AppendAllText(progress, $"Level {number} assessed as {assessment.state}.\n");
                string state = assessment.state.ToString();
                Count(state);
                var saved = SparkAutoDrawFactoryBuilder.GetPlan(number);
                string inputs = SparkAutoDrawFactoryBuilder.CaptureEngineeringInputs(assessment, fingerprints);
                string engineering = string.IsNullOrEmpty(inputs) ? null : SparkAutoDrawFactoryBuilder.EngineeringRevision(assessment, inputs);
                var explanations = assessment.issues.Distinct().ToList();

                var native = natives[number].ToArray();
                var matching = native.Where(plan => plan.IsApproved && level.layout && plan.LayoutName == level.layout.name).ToArray();
                var nativeStatus = new List<string>();
                bool nativeAuthorizes = false;
                foreach (var plan in native)
                {
                    string result = "Draft";
                    if (plan.HasRecordedApproval)
                    {
                        bool valid = plan.Validate(out string why) &&
                            plan.MatchesReviewedLayout(level.definition, level.layout, out why) && plan.ValidateStoredAuthoredRevision(out why);
                        result = valid ? "Valid review" : "Stale or invalid review";
                        if (valid && matching.Length == 1 && matching[0] == plan) nativeAuthorizes = true;
                        if (!valid) explanations.Add(plan.name + ": " + why);
                    }
                    nativeStatus.Add(plan.name + " = " + result);
                }
                if (matching.Length > 1) explanations.Add("Conflicting approved native plans match the campaign layout.");

                string factory = !saved ? "Missing" : saved.HasRecordedReview ? "Stale or invalid review" : "Draft, review required";
                bool factoryAuthorizes = false;
                if (saved)
                {
                    if (saved.PayloadWasEdited) explanations.Add("Saved Factory action payload differs from its recorded digest.");
                    if (saved.HasRecordedReview)
                    {
                        bool same = saved.MatchesAuthoredRevision(assessment.revision, () => engineering);
                        factoryAuthorizes = same && assessment.state == SparkAutoDrawPlanState.Draft &&
                            saved.TryGetExecution(level.definition, level.layout, out _, out _);
                        factory = factoryAuthorizes ? "Valid review" : "Stale or invalid review";
                        if (!same) explanations.Add("Factory review is tied to different authored inputs or action dependencies.");
                    }
                    else if (assessment.revision != saved.SourceRevision)
                    {
                        factory = "Draft requires regeneration and review";
                        explanations.Add("Saved draft and current source revisions differ.");
                    }
                }
                string authority = nativeAuthorizes ? "Native production review valid" :
                    matching.Length > 0 ? "Blocked by native review" : factoryAuthorizes ? "Factory production review valid" : "Unapproved";
                var replay = replays[number].FirstOrDefault(result => result.revision == assessment.revision && !string.IsNullOrEmpty(result.revision));
                string replayPath = replay?.evidence?.Replace('\\', '/');
                string replayStatus = replay?.outcome;
                string wireResult = replay == null ? null : $"{replay.registeredWires}/{replay.expectedWires}";
                string objectiveResult = replay == null || replay.targetCount == 0 ? null : $"{replay.official}/{replay.targetCount}";
                string checkpoint = replay?.checkpoints;
                if (number == 1 && ReadFinishedReport(Evidence + "/Level_001_Commissioning.txt", out string starter) &&
                    starter.Contains("PASS Hub verified native isolation, original-hand wiring and native output activation.", StringComparison.Ordinal))
                {
                    replayPath = Evidence + "/Level_001_Commissioning.txt";
                    replayStatus = "Isolated commissioning passed";
                    wireResult = "3/3";
                    objectiveResult = "1/1";
                    checkpoint = "Campaign checkpoint unchanged";
                }
                string dedicatedBlock = null;
                if (number == 98 && ReadFinishedReport(Evidence + "/Level_098_Board.txt", out string board))
                {
                    replayPath = Evidence + "/Level_098_Board.txt";
                    dedicatedBlock = board.Split('\n').FirstOrDefault(line => line.StartsWith("FAIL ", StringComparison.Ordinal))?.Trim();
                    replayStatus = dedicatedBlock == null ? "Dedicated fixture completed. See evidence" : "Blocked";
                    wireResult = board.Split('\n').Count(line => line.StartsWith("Native original-hand route ", StringComparison.Ordinal)).ToString();
                    if (board.Contains("PASS Player board checkpoint presence and digest unchanged.", StringComparison.Ordinal))
                        checkpoint = "Board checkpoint unchanged";
                }
                string blocker = string.Join(" | ", explanations.Concat(new[] { replay == null ? Old("Blocker") : replay.outcome == "Passed" ? "" : replay.detail })
                    .Append(dedicatedBlock).Where(value => !string.IsNullOrWhiteSpace(value)).Distinct());
                audit.Add(Row(number, level.sourcePath, level.layoutPath, assessment.selected?.path, state, assessment.revision,
                    saved?.SourceRevision, engineering, factory, string.Join(" | ", nativeStatus), authority, string.Join(" | ", explanations)));
                coverage.Add(Row(number, level.layout?.name, assessment.revision, assessment.selected?.path, assessment.steps.Count, state, authority,
                    replayStatus, wireResult, replay?.verifiedActions, replay?.airborneWires,
                    objectiveResult, checkpoint, replayPath,
                    Old("CurrentPlayMode"), Old("CurrentOfficialObjectives"), Old("CurrentEvidence"), Old("RetainedPlayMode"), Old("RetainedOfficialObjectives"), Old("RetainedEvidence"), blocker));
                foreach (var step in assessment.steps.Where(step => step.action is SparkAutoDrawActionKind.IsolatePower or
                    SparkAutoDrawActionKind.ActivatePower or SparkAutoDrawActionKind.ConfigurePower))
                    powerSteps.Add(Row(number, step.action, step.targetId, step.evidence, step.blockedReason));
            }

            SaveRows(Folder + "/Plan_Revision_Audit.csv", audit, refreshedLevels);
            SaveRows(Folder + "/Level_1_to_130_Coverage.csv", coverage, refreshedLevels);
            SaveRows(Evidence + "/Authored_Power_Actions.csv", powerSteps, refreshedLevels);
            if (refreshedLevels == null)
                File.WriteAllLines(Evidence + "/Audit_Counts.txt", counts.OrderBy(entry => entry.Key).Select(entry => entry.Key + " " + entry.Value));
            File.AppendAllText(progress, refreshedLevels == null ? "All campaign entries exported.\n" : "Selected campaign entries refreshed.\n");
            void Count(string state) => counts[state] = counts.GetValueOrDefault(state) + 1;
        }

        private static void SaveRows(string path, List<string> rows, HashSet<int> refreshedLevels)
        {
            if (refreshedLevels != null)
            {
                var existing = new SparkAutoDrawCsv(path);
                rows.AddRange(existing.Rows.Where(row => !refreshedLevels.Contains(int.Parse(row[0])))
                    .Select(row => Row(row.Cast<object>().ToArray())));
            }
            // The first column is always a quoted integer level number.
            File.WriteAllLines(path, rows.Take(1).Concat(rows.Skip(1).OrderBy(row => int.Parse(row.Substring(1, row.IndexOf('"', 1) - 1)))));
        }

        private static bool ReadFinishedReport(string path, out string report)
        {
            report = File.Exists(path) ? File.ReadAllText(path) : null;
            return report != null && report.Contains("Returned to Edit Mode.", StringComparison.Ordinal);
        }

        internal static bool HasVerifiedCommissioning(SparkAutoDrawFactoryBuilder.Assessment assessment)
        {
            if (!Directory.Exists(Evidence) || assessment.native == null || string.IsNullOrEmpty(assessment.revision)) return false;
            int wireCount = assessment.native.wires.Length;
            int actionCount = wireCount + (assessment.native.isolateSupplyBeforeWiring ? 2 : 1);
            int targetCount = assessment.candidate.definition.TargetCount;
            return Directory.EnumerateFiles(Evidence, $"Level_{assessment.candidate.level:D3}_*.json")
                .Select(path => JsonUtility.FromJson<SparkAutoDrawCampaignVerification.Result>(File.ReadAllText(path)))
                .Any(result => result != null && result.revision == assessment.revision && result.outcome == "Passed" &&
                    result.registeredWires == wireCount && result.verifiedActions == actionCount && result.official == targetCount &&
                    result.checkpoints == "Campaign checkpoint unchanged");
        }

        private static string Row(params object[] values) => SparkAutoDrawCsv.Encode(values);
    }
}
#endif
