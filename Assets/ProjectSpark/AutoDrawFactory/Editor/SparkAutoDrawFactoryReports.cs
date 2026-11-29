#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    internal static class SparkAutoDrawFactoryReports
    {
        private const string LedgerPath = "Reports/SuperAI_v21/Level_1_to_130_Coverage.csv";

        internal static void Write(IReadOnlyList<SparkAutoDrawFactoryBuilder.Assessment> results, int total, bool partial)
        {
            var historic = File.Exists(LedgerPath) ? new SparkAutoDrawCsv(LedgerPath) : null;
            var history = historic?.Rows.Where(row => int.TryParse(historic.Get(row, "LevelNumber"), out _))
                .ToDictionary(row => int.Parse(historic.Get(row, "LevelNumber")));

            var coverage = Sheet("Level", "AuthoredLayout", "SourceEvidence", "ImportedActionCount", "MissingActionCount",
                "BlockedActionCount", "NativeToolSupport", "PlanValidation", "FactoryApproval", "OriginalNativeApproval",
                "FactoryPlayMode", "FactoryObjectiveResult", "RetainedPlayMode", "RetainedObjectiveResult", "RemainingBlocker");
            var discovery = Sheet("Level", "Definition", "Layout", "DefinitionGUID", "LayoutGUID", "SourceFormat",
                "SourcePath", "SourceRevision", "ActionCount", "EngineeringRecordCount", "Selected", "AuthoredEvidence", "SourceIssue");
            var inventory = Sheet("Level", "Layout", "Path", "SourceFormat", "ActionRecords", "SourceRevision", "OriginalApproval",
                "Imported", "FactoryRevision");
            var incomplete = Sheet("Level", "Layout", "ActionID", "NativeTarget", "Evidence", "RequiredRecordOrAdapter");
            foreach (var result in results)
            {
                var level = result.candidate;
                var plan = SparkAutoDrawFactoryBuilder.GetPlan(level.level);
                string issue = Summary(result);
                if (level.level == 98 && Board98HasObstruction())
                    issue = "Native Play Mode stopped at W029. The Contacts collider blocked every validated pickup stance.";
                int blocked = result.steps.Count(step => !string.IsNullOrEmpty(step.blockedReason));
                string status = State(result, plan);
                string factoryApproval = plan && plan.IsApproved && status == "Approved" ? "Approved" :
                    plan && plan.HasRecordedReview ? "Requires revalidation" : "Unapproved";
                string originalApproval = result.sources.Any(source => source.nativeApproved) ? "Recorded native approval" : "None found";
                string priorPlay = "", priorObjective = "";
                if (history != null && history.TryGetValue(level.level, out var prior))
                {
                    priorPlay = historic.Get(prior, "PlayModeTestResult");
                    priorObjective = historic.Get(prior, "OfficialEvaluatorResult");
                }
                coverage.Add(Row(level.level, level.layout ? level.layout.name : "", result.selected?.path,
                    level.level == 20 ? result.selected?.steps.Count : result.steps.Count, "", blocked,
                    string.Join(" | ", result.steps.Select(step => step.nativeTool).Where(value => !string.IsNullOrEmpty(value)).Distinct()),
                    status, factoryApproval, originalApproval, KelvinPassed(result) ? "PlayModePassed" : "NOT_TESTED",
                    KelvinPassed(result) ? "6/6 under in-memory exact Factory review" : "NOT_VERIFIED",
                    priorPlay, priorObjective, issue.Length == 0 ? result.note : issue));
                if (result.sources.Count == 0)
                    discovery.Add(Row(level.level, level.sourcePath, level.layoutPath, level.definitionGuid,
                        level.layoutGuid, "", "", "", 0, 0, false, "", issue));
                foreach (var source in result.sources)
                {
                    bool selected = source == result.selected;
                    discovery.Add(Row(level.level, level.sourcePath, level.layoutPath, level.definitionGuid, level.layoutGuid,
                        source.format, source.path, source.revision, source.steps.Count, source.recordCount, selected, source.evidence, source.blocker));
                    if (source.steps.Count > 0)
                        inventory.Add(Row(level.level, source.layout, source.path, source.format, source.steps.Count, source.revision,
                            source.nativeApproved, selected && plan && plan.SourceRevision == result.revision && level.level != 20,
                            selected ? result.revision : ""));
                }
                if (level.level == 98 && Board98HasObstruction())
                    incomplete.Add(Row(level.level, level.layout.name, "W029", "Contacts", "Level_098_Board_PlayMode.txt", issue));
                var actionIssues = new HashSet<string>(StringComparer.Ordinal);
                foreach (var step in result.steps.Where(step => !string.IsNullOrEmpty(step.blockedReason)))
                {
                    incomplete.Add(Row(level.level, level.layout ? level.layout.name : "", step.id,
                        step.targetId ?? step.fromId, step.evidence, step.blockedReason));
                    actionIssues.Add(step.id + ": " + step.blockedReason);
                }
                foreach (string problem in result.issues.Distinct().Where(issue => !actionIssues.Contains(issue)))
                    incomplete.Add(Row(level.level, level.layout ? level.layout.name : "", "", "", result.selected?.path ?? level.sourcePath, problem));
            }

            string folder = SparkAutoDrawFactoryBuilder.ReportFolder;
            Directory.CreateDirectory(folder);
            string suffix = partial ? ".partial.csv" : ".csv";
            Save(folder + "/AutoDrawFactory_Coverage" + suffix, coverage);
            Save(folder + "/Source_Discovery" + suffix, discovery);
            Save(folder + "/Imported_Plan_Inventory" + suffix, inventory);
            Save(folder + "/Incomplete_Source_Requirements" + suffix, incomplete);
            if (!partial)
            {
                if (historic != null) UpdateLedger(historic, results);
                File.WriteAllLines(folder + "/Campaign_Counts.md", new[]
                {
                    "# Auto Draw Factory campaign counts", "",
                    $"Registered levels {total}",
                    $"Nonempty assessed procedures {results.Count(result => result.steps.Count > 0)}",
                    $"Nonempty Factory assets {results.Count(result => result.candidate.level != 20 && (SparkAutoDrawFactoryBuilder.GetPlan(result.candidate.level)?.Steps?.Count ?? 0) > 0)}",
                    $"Sources with legacy approvals {results.Count(result => result.sources.Any(source => source.nativeApproved))}",
                    $"Factory approvals {results.Count(result => State(result, SparkAutoDrawFactoryBuilder.GetPlan(result.candidate.level)) == "Approved")}",
                    "", "| Assessed Factory status | Levels |", "| --- | ---: |"
                }.Concat(results.GroupBy(result => State(result, SparkAutoDrawFactoryBuilder.GetPlan(result.candidate.level)))
                    .OrderBy(group => group.Key, StringComparer.Ordinal).Select(group => $"| {group.Key} | {group.Count()} |")));
            }
        }

        private static string Summary(SparkAutoDrawFactoryBuilder.Assessment result)
        {
            var issues = result.issues.Distinct().ToArray();
            string summary = string.Join(" | ", issues.Take(5));
            return issues.Length > 5 ? summary + $" | See requirements CSV for {issues.Length - 5} additional records." : summary;
        }

        internal static bool Board98HasObstruction()
        {
            string path = SparkAutoDrawFactoryBuilder.ReportFolder + "/Level_098_Board_PlayMode.txt";
            if (!File.Exists(path)) return false;
            string log = File.ReadAllText(path);
            return log.Contains("FAIL ", StringComparison.Ordinal) && log.Contains("Route W029", StringComparison.Ordinal) &&
                log.Contains("blocked by Contacts", StringComparison.Ordinal);
        }

        internal static bool KelvinPassed(SparkAutoDrawFactoryBuilder.Assessment result)
        {
            if (result.candidate.level != 37 || string.IsNullOrEmpty(result.revision)) return false;
            string path = SparkAutoDrawFactoryBuilder.ReportFolder + "/Level_037_Factory_PlayMode.txt";
            if (!File.Exists(path)) return false;
            string log = File.ReadAllText(path);
            return log.Contains("PASS Factory Level 37 exact revision " + result.revision + ".", StringComparison.Ordinal) &&
                log.Contains("PASS Verification complete.", StringComparison.Ordinal) &&
                log.Contains("Returned to Edit Mode.", StringComparison.Ordinal) &&
                !log.Contains("FAIL ", StringComparison.Ordinal);
        }

        private static string State(SparkAutoDrawFactoryBuilder.Assessment result, SparkAutoDrawPlan plan)
        {
            if (plan && plan.HasRecordedReview)
                return plan.IsApproved && plan.SourceRevision == result.revision && result.state == SparkAutoDrawPlanState.Draft
                    ? "Approved" : "Invalidated";
            return result.state == SparkAutoDrawPlanState.Draft ? "NeedsReview" : result.state.ToString();
        }

        private static void UpdateLedger(SparkAutoDrawCsv historic, IReadOnlyList<SparkAutoDrawFactoryBuilder.Assessment> results)
        {
            var indexed = results.ToDictionary(result => result.candidate.level);
            string[] columns = { "FactoryV23State", "FactoryV23Actions", "FactoryV23Source", "FactoryV23Revision", "FactoryV23Blocker" };
            var original = historic.Headers.TakeWhile(header => !columns.Contains(header)).ToArray();
            var data = Sheet(original.Concat(columns).ToArray());
            foreach (var row in historic.Rows)
            {
                var fields = original.Select(header => (object)historic.Get(row, header)).ToList();
                if (int.TryParse(historic.Get(row, "LevelNumber"), out int number) && indexed.TryGetValue(number, out var result) && number != 20)
                    fields.AddRange(new object[]
                    {
                        State(result, SparkAutoDrawFactoryBuilder.GetPlan(number)), result.steps.Count,
                        result.selected?.path, result.revision,
                        Summary(result)
                    });
                else fields.AddRange(new object[columns.Length]);
                data.Add(SparkAutoDrawCsv.Encode(fields));
            }
            Save(LedgerPath, data);
        }

        private static List<string> Sheet(params string[] headers) => new() { SparkAutoDrawCsv.Encode(headers) };
        private static string Row(params object[] fields) => SparkAutoDrawCsv.Encode(fields);

        private static void Save(string path, IEnumerable<string> data)
        {
            string text = string.Join("\n", data) + "\n";
            if (!File.Exists(path) || File.ReadAllText(path) != text)
                File.WriteAllText(path, text);
        }
    }
}
#endif
