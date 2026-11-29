#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using ProjectSpark.Gameplay;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.SparkV5.Pro.Editor;
using UnityEditor;
using UnityEngine;
using NativeWireRecord = ProjectSpark.SparkV5.Pro.SparkNativeWiringPlan.WireStep;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    internal sealed class SparkAutoDrawSource
    {
        internal int level;
        internal string layout, path, revision, evidence, blocker, format;
        internal int priority, recordCount;
        internal bool nativeApproved;
        internal SparkNativeWiringPlan.RecordedDraft native;
        internal List<SparkAutoDrawStep> steps = new();

        internal void Append(SparkAutoDrawStep step)
        {
            if (steps.Count > 0) step.dependsOn = steps[steps.Count - 1].id;
            steps.Add(step);
        }

        internal SparkAutoDrawStep Step(string id, SparkAutoDrawActionKind kind, string record,
            string target = null, string verification = null) => new()
        {
            id = id, action = kind, targetId = target, evidence = path + record,
            verification = verification
        };

        internal void AddWires(IEnumerable<NativeWireRecord> wires, string field)
        {
            int i = 0;
            foreach (var wire in wires)
            {
                var step = Step($"wire-{++i:D3}", SparkAutoDrawActionKind.NativeWire, $"{field}[{i - 1}]");
                step.fromId = wire?.fromId;
                step.toId = wire?.toId;
                Append(step);
            }
        }
    }

    internal interface ISparkAutoDrawSourceImporter
    {
        IEnumerable<SparkAutoDrawSource> Read(SparkAutoDrawFactoryBuilder.LevelCandidate level);
    }

    internal sealed class SparkAutoDrawSourceDiscovery
    {
        internal const string DraftFolder = "Reports/SuperAI_v21/Drafts";
        internal const string CampaignEvidence = "Reports/SuperAI_v21/Evidence/ConstructionEvidence.json";
        private readonly ISparkAutoDrawSourceImporter[] importers;

        internal SparkAutoDrawSourceDiscovery()
        {
            importers = new ISparkAutoDrawSourceImporter[]
            {
                new SparkAutoDrawNativePlanImporter(), new SparkAutoDrawCampaignImporter(),
                new SparkAutoDrawJsonImporter(), new SparkAutoDrawBoardCsvImporter(),
                new SparkAutoDrawEngineeringCsvImporter(), new SparkAutoDrawBoardDataImporter(), new SparkAutoDrawBoardControllerImporter(), new SparkAutoDrawWorkshopImporter()
            };
        }

        internal List<SparkAutoDrawSource> Read(SparkAutoDrawFactoryBuilder.LevelCandidate level)
        {
            var records = new List<SparkAutoDrawSource>();
            foreach (var importer in importers)
            {
                try { records.AddRange(importer.Read(level)); }
                catch (Exception error) when (error is FormatException or IOException or Newtonsoft.Json.JsonException or ArgumentException)
                {
                    records.Add(new SparkAutoDrawSource
                    {
                        level = level.level, layout = level.layout.name, format = importer.GetType().Name,
                        blocker = "Could not read source records: " + error.Message
                    });
                }
            }
            foreach (var record in records)
                if (record.layout != level.layout.name)
                    record.blocker = $"Source layout '{record.layout}' differs from bound layout '{level.layout.name}'.";
            if (level.layout.SceneBindings)
            {
                using var binding = new SerializedObject(level.layout.SceneBindings);
                foreach (string field in new[] { "terminals", "components", "runtimeTerminalIds", "runtimeComponentIds", "outputs" })
                {
                    var property = binding.FindProperty(field);
                    if (property == null || !property.isArray) continue;
                    records.Add(new SparkAutoDrawSource
                    {
                        level = level.level, layout = level.layout.name, format = "Layout binding " + field,
                        path = level.layoutPath, evidence = level.layoutPath + "#SparkLevelSceneBindings." + field,
                        recordCount = property.arraySize
                    });
                }
            }
            records.Add(new SparkAutoDrawSource
            {
                level = level.level, layout = level.layout.name, format = "Official objectives",
                path = level.sourcePath, evidence = level.sourcePath + "#targets",
                recordCount = level.definition.TargetCount
            });
            return records.OrderByDescending(source => source.priority)
                .ThenBy(source => source.path, StringComparer.Ordinal).ToList();
        }

        internal static string SourcePath(string evidence)
        {
            if (string.IsNullOrWhiteSpace(evidence)) return "";
            int end = evidence.IndexOfAny(new[] { '#', '!' });
            return (end < 0 ? evidence : evidence.Substring(0, end)).Trim();
        }

        internal static SparkAutoDrawSource FromNative(SparkAutoDrawFactoryBuilder.LevelCandidate level,
            string path, string evidence, string revision, SparkNativeWiringPlan.RecordedDraft native,
            int priority, string format)
        {
            var source = new SparkAutoDrawSource
            {
                level = native.levelNumber, layout = native.layoutName, path = path,
                evidence = evidence, revision = revision, native = native, priority = priority, format = format
            };
            if (native.boardProcedure != SparkNativeWiringPlan.BoardProcedure.None)
            {
                SparkAutoDrawBoardCsvImporter.AddNativeBoard(level, source);
                return source;
            }

            var replacement = native.replacement;
            var controls = native.registrationControls ?? Array.Empty<SparkLevel48Registration.ConstructionControl>();
            if (replacement != null && replacement.resistanceOhms > 0)
            {
                source.Append(source.Step("isolate-supply", SparkAutoDrawActionKind.IsolatePower,
                    "#replacement.supplyId", replacement.supplyId, "Native supply output is off."));
                var install = source.Step("install-resistor", SparkAutoDrawActionKind.InstallResistor,
                    "#replacement", replacement.slotId, "The native shelf installs stock and publishes both terminal aliases.");
                install.parameters = JsonUtility.ToJson(replacement);
                source.Append(install);
            }
            if (controls.Length > 0)
                source.Append(source.Step("isolate-machine", SparkAutoDrawActionKind.IsolatePower,
                    "#registrationControls[0]", "SparkLevel48Registration.Isolate", "The native machine and bench outputs are off."));
            if (native.isolateSupplyBeforeWiring)
                source.Append(source.Step("isolate-reviewed-output", SparkAutoDrawActionKind.IsolatePower,
                    "#isolateSupplyBeforeWiring", native.completionSupplyId, "Read back the native virtual output as off."));
            source.AddWires(native.wires ?? Array.Empty<NativeWireRecord>(), "#wires");
            if (!string.IsNullOrWhiteSpace(native.completionSupplyId))
                source.Append(source.Step("activate-reviewed-output", SparkAutoDrawActionKind.ActivatePower,
                    "#completionSupplyId", native.completionSupplyId, "Verify native output and fresh official objectives."));
            if (replacement != null && replacement.resistanceOhms > 0)
            {
                source.Append(source.Step("close-switch", SparkAutoDrawActionKind.OperateSwitch,
                    "#replacement.switchId", replacement.switchId, "The original hand closes the authored switch."));
                source.Append(source.Step("enable-supply", SparkAutoDrawActionKind.ActivatePower,
                    "#replacement.supplyId", replacement.supplyId, "Native supply and solved objectives verify the power transition."));
            }
            for (int i = 1; i < controls.Length; i++)
                source.Append(source.Step("machine-" + i, SparkAutoDrawActionKind.OperateMachine,
                    $"#registrationControls[{i}]", "SparkLevel48Registration." + controls[i], "Native machine state verifies the control."));
            return source;
        }
    }

    internal sealed class SparkAutoDrawNativePlanImporter : ISparkAutoDrawSourceImporter
    {
        private readonly ILookup<int, SparkNativeWiringPlan> plans = AssetDatabase.FindAssets("t:SparkNativeWiringPlan")
            .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<SparkNativeWiringPlan>)
            .Where(plan => plan && AssetDatabase.IsMainAsset(plan)).ToLookup(plan => plan.LevelNumber);

        public IEnumerable<SparkAutoDrawSource> Read(SparkAutoDrawFactoryBuilder.LevelCandidate level)
        {
            foreach (var plan in plans[level.level])
            {
                var source = SparkAutoDrawSourceDiscovery.FromNative(level, AssetDatabase.GetAssetPath(plan),
                    plan.SchematicReference, plan.ReviewedRevision, new SparkNativeWiringPlan.RecordedDraft
                    {
                        levelNumber = plan.LevelNumber, layoutName = plan.LayoutName, wires = plan.Wires.ToArray(),
                        replacement = plan.Replacement, boardProcedure = plan.NativeBoardProcedure, kelvinProcedure = plan.KelvinProcedure,
                        completionSupplyId = plan.CompletionSupplyId, isolateSupplyBeforeWiring = plan.IsolateSupplyBeforeWiring,
                        workstationProcedure = plan.WorkstationProcedure,
                        registrationControls = plan.RegistrationControls.ToArray()
                    }, plan.IsApproved ? 100 : 65, "Native plan asset");
                source.nativeApproved = plan.IsApproved;
                if (!plan.ValidateStructure(out string issue)) source.blocker = issue;
                if (plan.IsApproved && (!plan.MatchesReviewedLayout(level.definition, level.layout, out issue) ||
                    !plan.ValidateStoredAuthoredRevision(out issue))) source.blocker = issue;
                yield return source;
            }
        }
    }

    internal sealed class SparkAutoDrawCampaignImporter : ISparkAutoDrawSourceImporter
    {
        private readonly Dictionary<int, JObject> retained = File.Exists(SparkAutoDrawSourceDiscovery.CampaignEvidence)
            ? JObject.Parse(File.ReadAllText(SparkAutoDrawSourceDiscovery.CampaignEvidence))["levels"].OfType<JObject>()
                .GroupBy(row => (int)row["level"]).Where(group => group.Count() == 1).ToDictionary(group => group.Key, group => group.Single())
            : new Dictionary<int, JObject>();

        public IEnumerable<SparkAutoDrawSource> Read(SparkAutoDrawFactoryBuilder.LevelCandidate level)
        {
            string liveIssue = level.bindingIssue;
            if (liveIssue == null && SparkUniversalConstructionEditor.TryReadMissionWires(level.definition, level.layout,
                out var wires, out string evidence, out liveIssue))
            {
                SparkUniversalConstructionEditor.TryReadReplacementAction(level.definition, level.layout, out var stock, out _);
                string commissioningSupply = level.level is 1 or 2 && level.definition.SourceCount == 1
                    ? level.definition.PowerSources[0].SourceName : null;
                yield return SparkAutoDrawSourceDiscovery.FromNative(level, SparkAutoDrawSourceDiscovery.SourcePath(evidence),
                    evidence, SparkNativeWiringPlan.AuthoredRevision(level.definition, level.layout, evidence),
                    new SparkNativeWiringPlan.RecordedDraft
                    {
                        levelNumber = level.level, layoutName = level.layout.name, wires = wires, replacement = stock,
                        completionSupplyId = commissioningSupply, isolateSupplyBeforeWiring = commissioningSupply != null
                    }, 50, "Live authored wiring table or netlist");
            }

            if (retained.TryGetValue(level.level, out var row))
            {
                string retainedEvidence = (string)row["evidence"];
                string revision = (string)row["revision"];
                var source = SparkAutoDrawSourceDiscovery.FromNative(level, SparkAutoDrawSourceDiscovery.CampaignEvidence,
                    retainedEvidence, revision, new SparkNativeWiringPlan.RecordedDraft
                    {
                        levelNumber = level.level, layoutName = (string)row["layout"],
                        wires = row["wires"]?.ToObject<NativeWireRecord[]>() ?? Array.Empty<NativeWireRecord>()
                    }, 40, "v21 campaign evidence");
                source.blocker = source.steps.Count == 0 ? liveIssue ?? (string)row["blocker"] :
                    (string.IsNullOrWhiteSpace(revision) ||
                     SparkNativeWiringPlan.AuthoredRevision(level.definition, level.layout, retainedEvidence) != revision
                        ? "Retained v21 revision differs from current authored sources." : null);
                yield return source;
            }

            var board = level.level switch
            {
                94 => SparkNativeWiringPlan.BoardProcedure.BoardFoundryCommissioning,
                95 => SparkNativeWiringPlan.BoardProcedure.PulseArchitectCommissioning,
                96 => SparkNativeWiringPlan.BoardProcedure.SensorMatrixCommissioning,
                97 => SparkNativeWiringPlan.BoardProcedure.VoltageGuardianCommissioning,
                98 => SparkNativeWiringPlan.BoardProcedure.TransientShieldCommissioning,
                99 => SparkNativeWiringPlan.BoardProcedure.SiliconBrainCommissioning,
                100 => SparkNativeWiringPlan.BoardProcedure.DigitalNexusCommissioning,
                _ => SparkNativeWiringPlan.BoardProcedure.None
            };
            if (board != SparkNativeWiringPlan.BoardProcedure.None)
            {
                bool valid = SparkUniversalConstructionEditor.TryReadBoardProcedure(level.definition, level.layout,
                    board, out string boardEvidence, out string error);
                var source = SparkAutoDrawSourceDiscovery.FromNative(level, valid
                    ? SparkAutoDrawSourceDiscovery.SourcePath(boardEvidence) : level.layoutPath, boardEvidence,
                    valid ? SparkNativeWiringPlan.AuthoredRevision(level.definition, level.layout, boardEvidence) : null,
                    new SparkNativeWiringPlan.RecordedDraft
                    {
                        levelNumber = level.level, layoutName = level.layout.name, boardProcedure = board
                    }, 95, "Live native board procedure");
                if (!valid) source.blocker = error;
                yield return source;
            }

            if (level.level is 21 or 25 && SparkWorkstationVerification.TryRead(level.definition, level.layout,
                out string workstationEvidence, out _))
            {
                string drawing = SparkNativeWiringPlan.WorkstationDrawingPath(level.level);
                var source = new SparkAutoDrawSource
                {
                    level = level.level, layout = level.layout.name, path = drawing, evidence = workstationEvidence,
                    priority = 95, format = "Live native workstation procedure",
                    native = new SparkNativeWiringPlan.RecordedDraft
                    {
                        levelNumber = level.level, layoutName = level.layout.name, workstationProcedure = true,
                        wires = SparkWorkstationConstruction.Wires(level.level)
                    }
                };
                source.Append(source.Step("isolate-supply", SparkAutoDrawActionKind.IsolatePower, "#supply", "PowerSupply_01",
                    "Native bench output is off."));
                foreach (var part in SparkWorkstationConstruction.Parts(level.level))
                {
                    bool resistor = part.Kind is SparkWorkstationConstruction.StockKind.ChargingResistor or SparkWorkstationConstruction.StockKind.LimitingResistor;
                    var step = source.Step("stock-" + part.ComponentId,
                        resistor ? SparkAutoDrawActionKind.InstallResistor : SparkAutoDrawActionKind.PlaceComponent,
                        "#stock", part.SlotId, "Verify the authored item and terminal owners. Install through the native shelf if the slot is empty.");
                    step.fromId = part.InputId;
                    step.toId = part.OutputId;
                    step.parameters = part.Kind.ToString();
                    source.Append(step);
                }
                source.AddWires(source.native.wires, "#wires");
                if (level.level == 25) source.Append(source.Step("isolate-secondary-switch", SparkAutoDrawActionKind.OperateSwitch,
                    "#switch", "Power_Switch_B", "The native secondary switch is open."));
                source.Append(source.Step("close-primary-switch", SparkAutoDrawActionKind.OperateSwitch,
                    "#switch", "Power_Switch", "The native primary switch is closed."));
                source.Append(source.Step("activate-supply", SparkAutoDrawActionKind.ActivatePower, "#supply", "PowerSupply_01",
                    "Native power on followed by fresh official electrical evaluation."));
                yield return source;
            }
        }
    }
}
#endif
