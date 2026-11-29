#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    internal sealed class SparkAutoDrawBoardDataImporter : ISparkAutoDrawSourceImporter
    {
        public IEnumerable<SparkAutoDrawSource> Read(SparkAutoDrawFactoryBuilder.LevelCandidate level)
        {
            string directory = Path.GetDirectoryName(level.layoutPath);
            if (!Directory.Exists(directory)) yield break;
            foreach (string filename in Directory.EnumerateFiles(directory, "*.csv", SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.Ordinal))
            {
                string path = filename.Replace('\\', '/');
                using var input = File.OpenText(path);
                string[] fields = (input.ReadLine() ?? "").Trim().Split(',').Select(field => field.Trim().Trim('"')).ToArray();
                var (category, idField) = Identify(fields);
                if (category == null) continue;
                var record = new SparkAutoDrawSource
                {
                    level = level.level, layout = level.layout.name, path = path, evidence = path,
                    format = category, priority = 10
                };
                try
                {
                    var csv = new SparkAutoDrawCsv(path);
                    record.recordCount = csv.Rows.Count;
                    var ids = csv.Rows.Select(row => csv.Get(row, idField)).ToArray();
                    if (ids.Any(string.IsNullOrWhiteSpace) || ids.Distinct(StringComparer.Ordinal).Count() != ids.Length)
                        record.blocker = "Engineering records lack unique component, route or via identifiers.";
                    else
                        record.blocker = "Engineering table indexed. An exact native binding and authorized sequence are required for execution.";
                }
                catch (FormatException error) { record.blocker = error.Message; }
                yield return record;
            }
        }

        private static (string category, string id) Identify(string[] fields)
        {
            var keys = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
            if (keys.Contains("task") && keys.Contains("training_net")) return ("PCB training routes", "task");
            if (keys.Contains("route_id") && keys.Contains("net_id")) return ("PCB copper route plan", "route_id");
            if (keys.Contains("id") && keys.Contains("source_pad") && keys.Contains("net_id")) return ("PCB netlist and copper route plan", "id");
            if (keys.Contains("via_id") && keys.Contains("net_id")) return ("PCB via plan", "via_id");
            if (keys.Contains("id") && keys.Contains("net_id") && keys.Contains("start_layer") && keys.Contains("end_layer"))
                return ("PCB via plan", "id");
            if (keys.Contains("ref") && keys.Contains("installed_at_start") && (keys.Contains("x_m") || keys.Contains("x_mm")))
                return ("PCB component placements", "ref");
            if (keys.Contains("id") && keys.Contains("installed_at_start") && keys.Contains("asset_ref"))
                return ("PCB component placements", "id");
            if (keys.Contains("ref") && keys.Contains("kind") && (keys.Contains("description") || keys.Contains("role")))
                return ("PCB bill of materials", "ref");
            if (keys.Contains("asset_id") && keys.Contains("installable") && keys.Contains("kind"))
                return ("PCB component inventory and placement", keys.Contains("ref") ? "ref" : "asset_id");
            return (null, null);
        }
    }
}
#endif
