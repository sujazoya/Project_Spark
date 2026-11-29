#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ProjectSpark.Gameplay;
using ProjectSpark.SparkV5.Pro;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    internal sealed class SparkAutoDrawBoardCsvImporter : ISparkAutoDrawSourceImporter
    {
        private readonly List<(string path, SparkAutoDrawCsv data)> files = new();

        internal SparkAutoDrawBoardCsvImporter()
        {
            string folder = SparkAutoDrawSourceDiscovery.DraftFolder;
            if (!Directory.Exists(folder)) return;
            foreach (string filename in Directory.EnumerateFiles(folder, "*.csv").OrderBy(path => path, StringComparer.Ordinal))
            {
                string path = filename.Replace('\\', '/');
                var csv = new SparkAutoDrawCsv(path);
                if (csv.Has("Order", "Action", "TargetId", "RequiresAction", "Source", "NativeReadback")) files.Add((path, csv));
            }
        }

        public IEnumerable<SparkAutoDrawSource> Read(SparkAutoDrawFactoryBuilder.LevelCandidate level)
        {
            string directory = Path.GetDirectoryName(level.layoutPath).Replace('\\', '/') + "/";
            foreach (var (path, data) in files)
            {
                var records = data.Rows.Select((row, index) => (row, index))
                    .Where(record => data.Has("Level")
                        ? int.TryParse(data.Get(record.row, "Level"), out int number) && number == level.level
                        : SparkAutoDrawSourceDiscovery.SourcePath(data.Get(record.row, "Source")).StartsWith(directory, StringComparison.Ordinal))
                    .ToList();
                if (records.Count == 0) continue;
                var source = new SparkAutoDrawSource
                {
                    level = level.level, layout = level.layout.name, path = path, format = "v21 board source sequence CSV",
                    priority = 80, blocker = "A native autonomous board adapter and powered commissioning review are still required."
                };
                var refs = new HashSet<string>(StringComparer.Ordinal);
                foreach (var (row, index) in records)
                {
                    string reference = data.Get(row, "Source");
                    string asset = SparkAutoDrawSourceDiscovery.SourcePath(reference);
                    refs.Add(reference);
                    string id = data.Get(row, "Order");
                    string dependency = data.Get(row, "RequiresAction");
                    string route = data.Get(row, "RouteId");
                    var step = source.Step("board-" + id, BoardKind(data.Get(row, "Action")), $"#record={index + 2}",
                        data.Get(row, "TargetId"), data.Get(row, "NativeReadback"));
                    step.evidence += "|" + reference;
                    step.parameters = route;
                    step.dependsOn = string.IsNullOrWhiteSpace(dependency) ? "" : "board-" + dependency;
                    if (!int.TryParse(id, out int order) || order < 1 ||
                        !asset.StartsWith(directory, StringComparison.Ordinal) || !File.Exists(asset))
                        step.blockedReason = "Record lacks a numbered action or a source inside the campaign-bound board layout: " + reference;
                    source.steps.Add(step);
                }
                source.evidence = string.Join("|", refs.OrderBy(value => value, StringComparer.Ordinal));
                yield return source;
            }
        }

        internal static SparkAutoDrawActionKind BoardKind(string name) => name switch
        {
            "FitPart" => SparkAutoDrawActionKind.FitBoardPart,
            "SolderPart" => SparkAutoDrawActionKind.SolderBoardPart,
            "PlateVia" => SparkAutoDrawActionKind.PlateVia,
            "RouteCopper" or "PrepareCopper" => SparkAutoDrawActionKind.RouteCopper,
            "WireJumper" or "InstallJumper" => SparkAutoDrawActionKind.InstallJumper,
            "Inspect" or "InspectPart" or "InspectPad" or "InspectMount" => SparkAutoDrawActionKind.Inspect,
            _ => SparkAutoDrawActionKind.Unsupported
        };

        internal static void AddNativeBoard(SparkAutoDrawFactoryBuilder.LevelCandidate level, SparkAutoDrawSource source)
        {
            string[] labels = SparkAutoDrawRuntime.DescribeBoard(level.layout, source.native.boardProcedure);
            if (labels.Length == 0)
            {
                source.blocker = "A unique native board controller with serialized assembly data is required.";
                return;
            }
            for (int i = 0; i < labels.Length; i++)
            {
                string[] parts = labels[i].Split(new[] { '|' }, 3);
                var step = source.Step($"board-{i + 1:D3}", (SparkAutoDrawActionKind)int.Parse(parts[0]),
                    $"#nativeBoardAction={i + 1}", parts[1], parts[2]);
                source.Append(step);
            }
        }
    }

    internal sealed class SparkAutoDrawEngineeringCsvImporter : ISparkAutoDrawSourceImporter
    {
        private const string DirectoryPath = "Assets/ProjectSpark/AutoDrawFactory/AuthoringCSV";

        public IEnumerable<SparkAutoDrawSource> Read(SparkAutoDrawFactoryBuilder.LevelCandidate level)
        {
            if (!Directory.Exists(DirectoryPath)) yield break;
            foreach (string filename in Directory.EnumerateFiles(DirectoryPath, "*.csv").OrderBy(path => path, StringComparer.Ordinal))
            {
                string path = filename.Replace('\\', '/');
                var csv = new SparkAutoDrawCsv(path);
                if (!csv.Has("level", "layout", "definitionGuid", "layoutGuid", "id", "action", "evidence"))
                    continue;
                var source = new SparkAutoDrawSource
                {
                    level = level.level, layout = level.layout.name, path = path, evidence = path,
                    format = "Explicit Factory engineering CSV", priority = 110
                };
                for (int i = 0; i < csv.Rows.Count; i++)
                {
                    var row = csv.Rows[i];
                    if (!int.TryParse(csv.Get(row, "level"), out int number) || number != level.level) continue;
                    if (csv.Get(row, "layout") != level.layout.name ||
                        csv.Get(row, "definitionGuid") != level.definitionGuid || csv.Get(row, "layoutGuid") != level.layoutGuid)
                        source.blocker = "CSV row does not match the bound definition, layout GUID and layout name.";
                    if (!Enum.TryParse(csv.Get(row, "action"), true, out SparkAutoDrawActionKind kind) ||
                        !Enum.IsDefined(typeof(SparkAutoDrawActionKind), kind))
                        kind = SparkAutoDrawActionKind.Unsupported;
                    var step = source.Step(csv.Get(row, "id"), kind, $"#record={i + 2}", csv.Get(row, "targetId"),
                        csv.Get(row, "verification"));
                    step.fromId = csv.Get(row, "fromId");
                    step.toId = csv.Get(row, "toId");
                    step.dependsOn = csv.Get(row, "dependsOn");
                    string reference = csv.Get(row, "evidence");
                    if (!File.Exists(SparkAutoDrawSourceDiscovery.SourcePath(reference)))
                        step.blockedReason = "Authored CSV reference is missing: " + reference;
                    step.evidence += "|" + reference;
                    source.steps.Add(step);
                }
                if (source.steps.Count > 0) yield return source;
            }
        }
    }
}
#endif
