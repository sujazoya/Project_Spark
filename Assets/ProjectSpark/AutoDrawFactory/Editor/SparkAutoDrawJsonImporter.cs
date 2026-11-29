#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ProjectSpark.SparkV5.Pro;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    internal sealed class SparkAutoDrawJsonImporter : ISparkAutoDrawSourceImporter
    {
        private readonly Dictionary<int, List<(string path, JObject row)>> documents = new();

        internal SparkAutoDrawJsonImporter()
        {
            string folder = SparkAutoDrawSourceDiscovery.DraftFolder;
            if (!Directory.Exists(folder)) return;
            foreach (string filename in Directory.EnumerateFiles(folder, "*.json").OrderBy(path => path, StringComparer.Ordinal))
            {
                string path = filename.Replace('\\', '/');
                var document = JObject.Parse(File.ReadAllText(path));
                if ((int?)document["schemaVersion"] != 1) throw new FormatException(path + " has an unsupported schema version.");
                foreach (var row in document["levels"]?.OfType<JObject>() ?? new[] { document })
                {
                    int level = (int?)row["levelNumber"] ?? (int?)row["level"] ?? 0;
                    if (level <= 0) throw new FormatException(path + " does not identify the level.");
                    if (!documents.TryGetValue(level, out var records)) documents[level] = records = new();
                    records.Add((path, row));
                }
            }
        }

        public IEnumerable<SparkAutoDrawSource> Read(SparkAutoDrawFactoryBuilder.LevelCandidate level)
        {
            if (!documents.TryGetValue(level.level, out var records)) yield break;
            foreach (var (path, row) in records)
            {
                string layout = (string)(row["layoutName"] ?? row["layout"]);
                string evidence = ReadEvidence(row);
                string revision = (string)(row["reviewRevision"] ?? row["layoutRevision"]);
                SparkAutoDrawSource source;
                if (row["levelNumber"] != null)
                {
                    var native = row.ToObject<SparkNativeWiringPlan.RecordedDraft>();
                    int priority = native.boardProcedure == SparkNativeWiringPlan.BoardProcedure.DigitalNexusIsolated ? 72 : 90;
                    source = SparkAutoDrawSourceDiscovery.FromNative(level, path, evidence, revision, native, priority, "v21 typed native draft JSON");
                }
                else
                {
                    source = new SparkAutoDrawSource
                    {
                        level = level.level, layout = layout, path = path, evidence = evidence, revision = revision,
                        format = "v21 action draft JSON", priority = row["actions"] != null && level.level is 14 or 15 ? 75 : 85
                    };
                    if (row["actions"] is JArray actions)
                        ReadActions(source, actions);
                    else
                        ReadPhases(source, row);
                    source.blocker = (string)(row["promotionBlocker"] ?? row["remainingValidation"]);
                    if (level.level == 37 && row["actions"] != null) SparkAutoDrawKelvinSource.Bind(level, source);
                }

                if (row["authoredLayout"] != null && (string)row["authoredLayout"] != level.layoutPath ||
                    row["authoredDefinition"] != null && (string)row["authoredDefinition"] != level.sourcePath ||
                    row["officialTargetCount"] != null && (int?)row["officialTargetCount"] != level.definition.TargetCount)
                    source.blocker = "Draft prefab, definition or official objective count differs from the campaign binding.";
                yield return source;
            }
        }

        private static string ReadEvidence(JObject record)
        {
            JToken evidence = record["evidence"] ?? record["authoredEvidence"] ?? record["authoredSources"] ??
                record["schematicReference"] ?? record["sourceGuide"] ?? record["playModeEvidence"];
            return evidence switch
            {
                JObject hashedFiles => string.Join("|", hashedFiles.Properties().Select(property => property.Name)
                    .OrderBy(path => path, StringComparer.Ordinal)),
                JArray array => string.Join("|", array.Values<string>()),
                JValue scalar => (string)scalar,
                _ => null
            };
        }

        private static void ReadActions(SparkAutoDrawSource source, JArray actions)
        {
            for (int i = 0; i < actions.Count; i++)
            {
                var row = (JObject)actions[i];
                var target = row["target"] as JObject ?? new JObject();
                string kind = (string)row["kind"];
                var action = Kind(kind, target);
                string operation = (string)target["operation"];
                string owner = (string)target["controller"];
                string targetId = (string)(target["slot"] ?? target["slotId"] ?? target["target"] ??
                    target["switch"] ?? target["binding"] ?? target["componentId"] ?? target["gate"] ?? target["observer"]);
                if (targetId == null && owner != null) targetId = owner + "." + operation;
                var step = source.Step((string)row["id"], action, $"#actions[{i}]", targetId,
                    (string)(row["verify"] ?? row["requiredReadback"]));
                step.fromId = (string)(target["fromId"] ?? target["from"]);
                step.toId = (string)(target["toId"] ?? target["to"]);
                step.dependsOn = string.Join(",", row["dependsOn"]?.Values<string>() ?? Array.Empty<string>());
                step.parameters = target.ToString(Formatting.None);
                step.nativeTool = (string)row["nativeTool"];
                step.safety = (string)row["safety"];
                step.failureDiagnostics = (string)row["recover"];
                source.steps.Add(step);
            }
        }

        private static void ReadPhases(SparkAutoDrawSource source, JObject row)
        {
            var stock = row["requiredStockVerification"] ?? row["workstations"];
            if (stock is JArray stockRows)
                for (int i = 0; i < stockRows.Count; i++)
                {
                    var item = stockRows[i];
                    var step = source.Step($"stock-{i + 1}", SparkAutoDrawActionKind.PlaceComponent,
                        $"#stockRequirements[{i}]", (string)(item["slotId"] ?? item["slot"]),
                        "Native workstation and installed component must both match the authored requirement.");
                    step.parameters = item.ToString(Formatting.None);
                    source.Append(step);
                }

            var wires = row["wires"] ?? row["initialWiring"];
            if (wires != null)
            {
                string field = row["wires"] != null ? "#wires" : "#initialWiring";
                source.AddWires(wires.ToObject<SparkNativeWiringPlan.WireStep[]>(), field);
            }

            if (row["authoredSequence"] is JArray phases)
                for (int i = 0; i < phases.Count; i++)
                    source.Append(source.Step($"phase-{i + 1}", SparkAutoDrawActionKind.OperateSwitch,
                        $"#authoredSequence[{i}]", (string)row["selector"]?["id"], (string)phases[i]));
            if (row["nativeSequence"] is JArray nativePhases)
                for (int i = 0; i < nativePhases.Count; i++)
                {
                    var phase = nativePhases[i];
                    var step = source.Step($"phase-{i + 1}", SparkAutoDrawActionKind.OperateMachine,
                        $"#nativeSequence[{i}]", (string)phase["phase"], (string)phase["requires"]);
                    step.parameters = phase.ToString(Formatting.None);
                    if ((string)phase["phase"] == "input fault" && row["crossedPairs"] != null)
                        step.parameters = new JObject { ["phase"] = phase.DeepClone(), ["crossedPairs"] = row["crossedPairs"].DeepClone() }.ToString(Formatting.None);
                    source.Append(step);
                }
        }

        private static SparkAutoDrawActionKind Kind(string value, JObject target) => value switch
        {
            "NativeWire" or "ConnectNativeWire" => SparkAutoDrawActionKind.NativeWire,
            "PlaceComponent" or "InstallComponent" or "ValidateInstalledComponent" => SparkAutoDrawActionKind.PlaceComponent,
            "ConfigurePowerSupply" or "PowerControl" => (bool?)target["outputActive"] == true
                ? SparkAutoDrawActionKind.ActivatePower : SparkAutoDrawActionKind.IsolatePower,
            "SwitchOperation" => SparkAutoDrawActionKind.OperateSwitch,
            "VerifyFixedFeed" => SparkAutoDrawActionKind.Inspect,
            "NativeKelvinControl" => (string)target["operation"] switch
            {
                "ReadLoop" => SparkAutoDrawActionKind.KelvinForce,
                "ReadKelvin" => SparkAutoDrawActionKind.KelvinSense,
                "DiagnoseLead" or "DiagnoseConnector" => SparkAutoDrawActionKind.DiagnoseFault,
                _ => SparkAutoDrawActionKind.OperateDevice
            },
            "ElectricalValidation" => SparkAutoDrawActionKind.Inspect,
            "VerifyObjective" or "ObjectiveVerification" => SparkAutoDrawActionKind.VerifyObjective,
            _ => SparkAutoDrawActionKind.Unsupported
        };
    }
}
#endif
