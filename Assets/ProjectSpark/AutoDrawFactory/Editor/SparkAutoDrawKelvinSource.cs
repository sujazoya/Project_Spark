#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using ProjectSpark.Gameplay;
using ProjectSpark.SparkV5.Pro;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    internal static class SparkAutoDrawKelvinSource
    {
        private const string Fixture = "SparkLevel37KelvinTest";
        private const string WiringTable =
            "Game-Creations/Level Creations/Level-37/Level37_Kelvin_Test/Level37_Exact_Wiring.csv";
        private const string Hub = "Assets/ProjectSpark/SparkV5/Pro/Integration/SparkEngineeringControlHub.Kelvin.cs";
        private const string DeviceOperator = "Assets/ProjectSpark/SparkV5/Pro/Integration/SparkEngineeringDeviceOperator.cs";

        internal static void Bind(SparkAutoDrawFactoryBuilder.LevelCandidate level, SparkAutoDrawSource source)
        {
            var steps = source.steps;
            var fixtures = level.layout.GetComponentsInChildren<SparkLevel37KelvinTest>(true);
            var fixture = fixtures.Length == 1 ? fixtures[0] : null;
            if (source.layout != level.layout.name || !fixture || fixture.layout != level.layout ||
                !fixture.source || !fixture.source.transform.IsChildOf(level.layout.transform) ||
                SparkLevel37KelvinTest.Gates.Any(id => !level.layout.SceneBindings.IsComponentIdDeclared(id)) ||
                level.definition.TargetCount != SparkLevel37KelvinTest.Gates.Length)
            {
                source.blocker = "The bound Level 37 layout lacks its exact Kelvin fixture, supply or official gate IDs.";
                return;
            }

            string[] ids =
            {
                "isolate-force", "W01", "W02", "W03", "W04", "W05", "power-force", "read-force",
                "isolate-sense", "W06", "W07", "restore-supply", "read-kelvin", "load-lead-case",
                "diagnose-lead", "load-connector-case", "diagnose-connector", "repair-connector", "restore-lead", "evaluate"
            };
            if (!steps.Select(step => step.id).SequenceEqual(ids) ||
                steps.Where((step, index) => step.dependsOn != (index == 0 ? "" : ids[index - 1])).Any())
            {
                source.blocker = "The published Kelvin draft is missing the exact FORCE, SENSE, diagnostic and repair order.";
                return;
            }

            var controls = new[]
            {
                (7, "ReadLoop", fixture.readLoop, SparkAutoDrawActionKind.KelvinForce),
                (12, "ReadKelvin", fixture.readKelvin, SparkAutoDrawActionKind.KelvinSense),
                (13, "LoadCase", fixture.loadCase, SparkAutoDrawActionKind.OperateDevice),
                (14, "DiagnoseLead", fixture.diagnoseLead, SparkAutoDrawActionKind.DiagnoseFault),
                (15, "LoadCase", fixture.loadCase, SparkAutoDrawActionKind.OperateDevice),
                (16, "DiagnoseConnector", fixture.diagnoseConnector, SparkAutoDrawActionKind.DiagnoseFault),
                (17, "FitConnector", fixture.fitConnector, SparkAutoDrawActionKind.OperateDevice),
                (18, "ReplaceLead", fixture.replaceLead, SparkAutoDrawActionKind.OperateDevice)
            };
            if (controls.Any(control => !control.Item3 || !control.Item3.transform.IsChildOf(level.layout.transform) ||
                    steps[control.Item1].action != control.Item4 ||
                    steps[control.Item1].targetId != Fixture + "." + control.Item2) ||
                new[] { (0, false), (6, true), (8, false), (11, true) }.Any(power =>
                    steps[power.Item1].targetId != Fixture + ".source" ||
                    steps[power.Item1].action != (power.Item2 ? SparkAutoDrawActionKind.ActivatePower : SparkAutoDrawActionKind.IsolatePower)))
            {
                source.blocker = "Kelvin JSON controls or supply commands differ from the native fixture bindings.";
                return;
            }

            var objective = JObject.Parse(steps[19].parameters);
            if (steps[19].action != SparkAutoDrawActionKind.VerifyObjective || (int?)objective["level"] != level.level ||
                (int?)objective["objectives"] != level.definition.TargetCount)
            {
                source.blocker = "The Kelvin JSON evaluator record differs from the active definition.";
                return;
            }

            if (!File.Exists(WiringTable))
            {
                source.blocker = "Missing published Kelvin wiring table: " + WiringTable;
                return;
            }
            var table = new SparkAutoDrawCsv(WiringTable);
            var wires = steps.Where(step => step.action == SparkAutoDrawActionKind.NativeWire).ToArray();
            if (table.Rows.Count != 7 || wires.Length != 7 || table.Rows.Where((row, i) =>
                    row.Length != 3 || row[0] != wires[i].id || row[1] != wires[i].fromId || row[2] != wires[i].toId).Any())
            {
                source.blocker = "The Kelvin JSON pairs differ from the published seven-row wiring table: " + WiringTable;
                return;
            }
            foreach (var step in wires)
                step.evidence += "|" + WiringTable + "#" + step.id;
            source.evidence += "|" + Hub + "#ExecuteKelvin|" + DeviceOperator + "#TrySetKelvinSupply";
            source.native = new SparkNativeWiringPlan.RecordedDraft
            {
                levelNumber = level.level, layoutName = level.layout.name, kelvinProcedure = true,
                wires = wires.Select(step => new SparkNativeWiringPlan.WireStep { fromId = step.fromId, toId = step.toId }).ToArray()
            };
        }
    }
}
#endif
