using System;
using System.IO;
using System.Linq;
using ProjectSpark.Gameplay;
using UnityEditor;
using UnityEngine;
using Procedure = ProjectSpark.SparkV5.Pro.SparkNativeWiringPlan.BoardProcedure;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal sealed partial class SparkUniversalConstructionEditor
    {
        internal static bool TryReadBoardProcedure(SparkLevelDefinition definition, SparkLevelLayout layout,
            Procedure procedure, out string evidence, out string error)
        {
            if (procedure == Procedure.VoltageGuardianCommissioning)
                return TryReadVoltageGuardian(definition, layout, out evidence, out error);
            if (procedure == Procedure.SensorMatrixCommissioning)
                return TryReadSensorMatrix(definition, layout, out evidence, out error);
            if (procedure == Procedure.BoardFoundryCommissioning)
                return TryReadBoardFoundry(definition, layout, out evidence, out error);
            if (procedure == Procedure.PulseArchitectCommissioning)
                return TryReadPulseArchitect(definition, layout, out evidence, out error);
            if (procedure == Procedure.TransientShieldCommissioning)
                return TryReadTransientShield(definition, layout, out evidence, out error);
            if (procedure != Procedure.SiliconBrainCommissioning)
                return TryReadDigitalNexusProcedure(definition, layout, out evidence, out error, procedure);
            evidence = null;
            error = "The Silicon Brain procedure requires its exact authored board, footprints, pads and split vias.";
            if (!definition || definition.LevelNumber != 99 || !layout || layout.LevelDefinition != definition ||
                !layout.SceneBindings || !layout.SceneBindings.Validate(out _)) return false;
            var boards = layout.GetComponentsInChildren<SparkLevel99Process>(true);
            if (boards.Length != 1) return false;
            var board = boards[0];
            if (board.layout != layout || !board.bench ||
                board.parts?.Length != SparkLevel99Process.PartCount || board.routes?.Length != SparkLevel99Process.RouteCount ||
                board.parts.Any(part => part == null || string.IsNullOrWhiteSpace(part.label) ||
                    !part.footprint || !part.model || !part.contact || !part.footprint.IsChildOf(layout.transform) ||
                    !part.model.transform.IsChildOf(layout.transform) || !part.contact.transform.IsChildOf(layout.transform)) ||
                board.parts.Select(part => part.label).Distinct(StringComparer.Ordinal).Count() != board.parts.Length)
                return false;
            var routes = board.routes.Append(board.jumper).ToArray();
            if (routes.Any(route => route == null || !route.from || !route.to || route.from == route.to ||
                !route.from.transform.IsChildOf(layout.transform) || !route.to.transform.IsChildOf(layout.transform) ||
                route.layer is < 1 or > 4 || route.barrel && (string.IsNullOrWhiteSpace(route.viaId) ||
                    !route.barrel.transform.IsChildOf(layout.transform) || route.exitLayer is < 1 or > 4 ||
                    route.exitLayer == route.layer)) ||
                !routes.Select(route => route.id).SequenceEqual(Enumerable.Range(1, routes.Length)
                    .Select(index => $"W{index:D3}")) ||
                routes.Where(route => route.barrel).Select(route => route.viaId).Distinct(StringComparer.Ordinal).Count() != SparkLevel99Process.ViaCount ||
                routes.Select(route => (route.from, route.to)).Distinct().Count() != routes.Length) return false;

            string process = AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(board));
            if (string.IsNullOrEmpty(process)) return false;
            string folder = process.Substring(0, process.LastIndexOf('/') + 1);
            const string integration = "Assets/ProjectSpark/SparkV5/Pro/Integration/";
            evidence = process + "#TryPreparePhysicalRoute|" + folder + "SparkLevel99AutoProcedure.cs#Assembly|" +
                folder + "SparkLevel99Controller.cs#TogglePower|" + folder + "SparkLevel99Firmware.cs#VerifyReadback|" +
                folder + "SparkLevel99Controls.cs#BuildControls|" + integration + "SparkPanelBoardProcedure.cs#Panel|" +
                integration + "SparkEngineeringControlHub.PanelBoards.cs#RunPanelBoard|" +
                integration + "SparkNativeWireCinematic.cs#RouteBoardCopper|" +
                integration + "SparkTelescopicArms.cs#ApplyPoseNow";
            error = null;
            return true;
        }

        private static bool TryReadTransientShield(SparkLevelDefinition definition, SparkLevelLayout layout,
            out string evidence, out string error)
        {
            evidence = null;
            error = "The Transient Shield procedure requires its exact authored board, calibrated load bench and route bindings.";
            if (!definition || definition.LevelNumber != 98 || !layout || layout.LevelDefinition != definition ||
                !layout.SceneBindings || !layout.SceneBindings.Validate(out _)) return false;
            var boards = layout.GetComponentsInChildren<SparkLevel98Process>(true);
            if (boards.Length != 1) return false;
            var board = boards[0];
            if (board.layout != layout || !board.bench || !board.profile ||
                board.parts?.Length != SparkLevel98Process.PartCount || board.routes?.Length != SparkLevel98Process.RouteCount ||
                board.parts.Any(part => part == null || string.IsNullOrWhiteSpace(part.label) || !part.model ||
                    !part.footprint || !part.contact || !part.model.transform.IsChildOf(layout.transform) ||
                    !part.footprint.IsChildOf(layout.transform) || !part.contact.transform.IsChildOf(layout.transform)) ||
                board.parts.Select(part => part.label).Distinct(StringComparer.Ordinal).Count() != board.parts.Length)
                return false;
            var routes = board.routes.Append(board.jumper).ToArray();
            if (routes.Any(route => route == null || !route.from || !route.to || route.from == route.to ||
                !route.from.transform.IsChildOf(layout.transform) || !route.to.transform.IsChildOf(layout.transform) ||
                route.layer is < 1 or > 4 || route.barrel && (string.IsNullOrWhiteSpace(route.viaId) ||
                    !route.barrel.transform.IsChildOf(layout.transform) || route.exitLayer is < 1 or > 4 ||
                    route.exitLayer == route.layer)) ||
                !routes.Select(route => route.id).SequenceEqual(Enumerable.Range(1, routes.Length)
                    .Select(index => $"W{index:D3}")) ||
                routes.Where(route => route.barrel).Select(route => route.viaId).Distinct(StringComparer.Ordinal).Count() != SparkLevel98Process.ViaCount ||
                routes.Select(route => (route.from, route.to)).Distinct().Count() != routes.Length) return false;
            string process = AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(board));
            string profile = AssetDatabase.GetAssetPath(board.profile);
            if (string.IsNullOrEmpty(process) || string.IsNullOrEmpty(profile)) return false;
            string folder = process.Substring(0, process.LastIndexOf('/') + 1);
            const string integration = "Assets/ProjectSpark/SparkV5/Pro/Integration/";
            evidence = process + "#MayConnect|" + profile + "#load calibration|" +
                folder + "SparkLevel98AutoProcedure.cs#Assembly|" + folder + "SparkLevel98Bench.cs#TogglePower|" +
                folder + "SparkLevel98Controls.cs#BuildControls|" + integration + "SparkPanelBoardProcedure.cs#Panel|" +
                integration + "SparkEngineeringControlHub.PanelBoards.cs#RunPanelBoard|" +
                integration + "SparkNativeWireCinematic.cs#RouteBoardCopper|" +
                integration + "SparkTelescopicArms.cs#ApplyPoseNow";
            error = null;
            return true;
        }

        private static bool TryReadPulseArchitect(SparkLevelDefinition definition, SparkLevelLayout layout,
            out string evidence, out string error)
        {
            evidence = null;
            error = "Pulse Architect needs unique authored part references and two real pad segments for each split via.";
            if (!definition || definition.LevelNumber != 95 || !layout || layout.LevelDefinition != definition ||
                !layout.SceneBindings || !layout.SceneBindings.Validate(out _)) return false;
            var boards = layout.GetComponentsInChildren<SparkLevel95Process>(true);
            if (boards.Length != 1) return false;
            var board = boards[0];
            bool Pad(SparkTerminal pin) => pin && pin.transform.IsChildOf(layout.transform);
            if (board.layout != layout || !board.supply || !board.regulator ||
                board.parts?.Length != 35 || board.references?.Length != 35 || board.values?.Length != 35 ||
                board.parts.Any(part => !part || !part.transform.IsChildOf(layout.transform)) ||
                board.references.Any(string.IsNullOrWhiteSpace) ||
                board.references.Distinct(StringComparer.Ordinal).Count() != 35 ||
                board.routes?.Length != 49 || board.routes.Any(route => route == null || !Pad(route.from) ||
                    !Pad(route.to) || route.from == route.to || route.via &&
                    (!Pad(route.viaTop) || !Pad(route.viaBottom) || route.viaTop == route.viaBottom ||
                     route.from == route.viaTop || route.viaBottom == route.to || string.IsNullOrWhiteSpace(route.viaName))) ||
                board.routes.Where(route => route.via).Select(route => route.viaName).Distinct(StringComparer.Ordinal).Count() != 10 ||
                board.routes[48].via) return false;
            string process = AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(board));
            if (string.IsNullOrEmpty(process)) return false;
            string folder = process.Substring(0, process.LastIndexOf('/') + 1);
            const string integration = "Assets/ProjectSpark/SparkV5/Pro/Integration/";
            evidence = process + "#PendingPads|" + folder + "SparkLevel95AutoProcedure.cs#Assembly|" +
                folder + "SparkLevel95Timing.cs#UpdateCapture|" + folder + "SparkLevel95Console.cs#BuildConsole|" +
                integration + "SparkPanelBoardProcedure.cs#Panel|" + integration +
                "SparkEngineeringControlHub.PanelBoards.cs#RunPanelBoard|" +
                integration + "SparkNativeWireCinematic.cs#RouteBoardCopper|" +
                integration + "SparkTelescopicArms.cs#ApplyPoseNow";
            error = null;
            return true;
        }

        private static bool TryReadBoardFoundry(SparkLevelDefinition definition, SparkLevelLayout layout,
            out string evidence, out string error)
        {
            evidence = null;
            error = "Board Foundry needs its authored service bench, 27 part positions, 35 routes and six split vias.";
            if (!definition || definition.LevelNumber != 94 || !layout || layout.LevelDefinition != definition ||
                !layout.SceneBindings || !layout.SceneBindings.Validate(out _)) return false;
            var boards = layout.GetComponentsInChildren<SparkLevel94Process>(true);
            if (boards.Length != 1) return false;
            var board = boards[0];
            bool Pad(SparkTerminal pin) => pin && pin.transform.IsChildOf(layout.transform);
            if (board.layout != layout || !board.supply || !board.regulator || !board.feedback || !board.loadGate ||
                board.parts?.Length != 27 || board.references?.Length != board.parts.Length || board.values?.Length != board.parts.Length ||
                board.parts.Any(part => !part || !part.transform.IsChildOf(layout.transform)) ||
                board.references.Any(string.IsNullOrWhiteSpace) ||
                board.references.Distinct(StringComparer.Ordinal).Count() != board.parts.Length ||
                board.routes?.Length != 35 || board.routes.Any(route => route == null || !Pad(route.from) ||
                    !Pad(route.to) || route.from == route.to || route.via &&
                    (!Pad(route.viaTop) || !Pad(route.viaBottom) || route.viaTop == route.viaBottom ||
                     route.from == route.viaTop || route.viaBottom == route.to || string.IsNullOrWhiteSpace(route.viaName))) ||
                board.routes.Where(route => route.via).Select(route => route.viaName).Distinct(StringComparer.Ordinal).Count() != 6 ||
                board.routes[34].via || !board.routes[29].via) return false;
            string process = AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(board));
            if (string.IsNullOrEmpty(process)) return false;
            string folder = process.Substring(0, process.LastIndexOf('/') + 1);
            const string integration = "Assets/ProjectSpark/SparkV5/Pro/Integration/";
            evidence = process + "#PendingPads|" + folder + "SparkLevel94AutoProcedure.cs#Assembly|" +
                folder + "SparkLevel94Console.cs#BuildConsole|" + integration + "SparkPanelBoardProcedure.cs#Panel|" +
                integration + "SparkEngineeringControlHub.PanelBoards.cs#RunPanelBoard|" +
                integration + "SparkNativeWireCinematic.cs#RouteBoardCopper|" +
                integration + "SparkTelescopicArms.cs#ApplyPoseNow";
            error = null;
            return true;
        }

        private static bool TryReadSensorMatrix(SparkLevelDefinition definition, SparkLevelLayout layout,
            out string evidence, out string error)
        {
            evidence = null;
            error = "Sensor Matrix requires the exact authored training design, native parts, solder contacts, and split copper pads.";
            if (!definition || definition.LevelNumber != 96 || !layout || layout.LevelDefinition != definition ||
                !layout.SceneBindings || !layout.SceneBindings.Validate(out _)) return false;
            var boards = layout.GetComponentsInChildren<SparkLevel103Process>(true);
            if (boards.Length != 1) return false;
            var board = boards[0];
            bool Owned(Component value) => value && value.transform.IsChildOf(layout.transform);
            if (board.layout != layout || !board.design || !board.design.IsResolved(out _) ||
                !Owned(board.supply) || !Owned(board.workstation) ||
                board.parts?.Length != 44 || board.routes?.Length != 59 ||
                board.parts.Any(part => part == null || !part.art || !part.art.transform.IsChildOf(layout.transform) ||
                    !Owned(part.target) || part.target.GetComponent<BoxCollider>() is not { isTrigger: true } ||
                    part.joints == null || part.joints.Any(joint => !Owned(joint))) ||
                board.parts.Sum(part => part.joints.Length) != 187 ||
                !board.parts.Select(part => part.target.TargetId).SequenceEqual(board.design.parts.Select(part => part.reference)) ||
                board.routes.Any(route => route == null || !Owned(route.from) || !Owned(route.to) || route.from == route.to ||
                    route.via && (!Owned(route.via) || !Owned(route.viaTop) || !Owned(route.viaBottom) ||
                        route.viaTop == route.viaBottom || route.from == route.viaTop || route.viaBottom == route.to)) ||
                !board.design.routes.Select(route => route.id).SequenceEqual(Enumerable.Range(1, 59).Select(index => $"W{index:D3}")) ||
                board.routes.Count(route => route.via) != 12 || board.routes[58].via ||
                board.routes.Where((route, index) => (bool)route.via != !string.IsNullOrEmpty(board.design.routes[index].via)).Any())
                return false;
            string process = AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(board));
            string design = AssetDatabase.GetAssetPath(board.design);
            const string authoredDesign = "Assets/My_Assets/_Project_Spark/Prefabs/Levels/Level_96_Layout/Level96/Data/SMX4_Educational_Design.asset";
            if (string.IsNullOrEmpty(process) || design != authoredDesign) return false;
            string folder = process.Substring(0, process.LastIndexOf('/') + 1);
            const string integration = "Assets/ProjectSpark/SparkV5/Pro/Integration/";
            evidence = process + "#Pending|" + design + "#SMX4-EDU-1|" +
                folder + "SparkLevel96AutoProcedure.cs#Assembly|" + folder + "SparkLevel103Acquisition.cs#UpdateRun|" +
                folder + "Simulation/SparkSensorMatrixAcquisition.cs#CaptureStandard|" +
                integration + "SparkPanelBoardProcedure.cs#Panel|" + integration + "SparkEngineeringControlHub.PanelBoards.cs#RunPanelBoard|" +
                integration + "SparkNativeWireCinematic.cs#RouteBoardCopper|" +
                integration + "SparkTelescopicArms.cs#ApplyPoseNow";
            error = null;
            return true;
        }

        private static bool TryReadVoltageGuardian(SparkLevelDefinition definition, SparkLevelLayout layout,
            out string evidence, out string error)
        {
            evidence = null;
            error = "Voltage Guardian needs its resolved VGR5 design, 50 stock identities, 14 vias and exact authored routes.";
            if (!definition || definition.LevelNumber != 97 || !layout || layout.LevelDefinition != definition ||
                !layout.SceneBindings || !layout.SceneBindings.Validate(out _)) return false;
            var owners = layout.GetComponentsInChildren<SparkLevel104Process>(true);
            if (owners.Length != 1) return false;
            var board = owners[0];
            bool Owned(Component component) => component && component.transform.IsChildOf(layout.transform);
            if (board.layout != layout || !Owned(board.supply) || !Owned(board.workstation) ||
                !board.design || !board.design.IsResolved(out _) || !board.design.drcVerified ||
                board.parts?.Length != 50 || board.vias?.Length != 14 || board.routes?.Length != 67 ||
                board.parts.Any(part => part == null || !Owned(part.target) || !part.art ||
                    !part.art.transform.IsChildOf(layout.transform) || part.joints == null ||
                    part.joints.Any(joint => !Owned(joint))) ||
                !board.parts.Select(part => part.target.TargetId).SequenceEqual(board.design.parts.Select(part => part.reference)) ||
                board.vias.Any(via => via == null || !Owned(via.top) || !Owned(via.bottom) || !Owned(via.barrel)) ||
                board.routes.Any(route => route?.segments == null || route.segments.Length == 0 ||
                    route.vias == null || route.vias.Any(via => via < 0 || via >= board.vias.Length) ||
                    route.segments.Any(segment => segment == null || !Owned(segment.from) || !Owned(segment.to) ||
                        !Owned(segment.line) || segment.from == segment.to || segment.layer is < 1 or > 4)) ||
                board.routes.Sum(route => route.segments.Length) != 81 || board.routes[66].segments.Length != 1 ||
                board.routes[66].vias.Length != 0 ||
                !board.design.routes.Select(route => route.id).SequenceEqual(Enumerable.Range(1, 67).Select(n => $"W{n:D3}")))
                return false;
            string process = AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(board));
            const string design = "Assets/My_Assets/_Project_Spark/Prefabs/Levels/Level_97_Layout/Level97/Data/VGR5_Educational_Design.asset";
            if (string.IsNullOrEmpty(process) || AssetDatabase.GetAssetPath(board.design) != design) return false;
            string folder = process.Substring(0, process.LastIndexOf('/') + 1);
            const string integration = "Assets/ProjectSpark/SparkV5/Pro/Integration/";
            evidence = process + "#Pending|" + design + "#VGR5-EDU-1|" +
                folder + "SparkLevel97AutoProcedure.cs#Assembly|" + folder + "Simulation/SparkVoltageGuardianPlant.cs#Advance|" +
                integration + "SparkPanelBoardProcedure.cs#Panel|" + integration + "SparkEngineeringControlHub.PanelBoards.cs#RunPanelBoard|" +
                integration + "SparkNativeWireCinematic.cs#RouteBoardCopper|" + integration + "SparkTelescopicArms.cs#ApplyPoseNow";
            error = null;
            return true;
        }

        [MenuItem(Menu + "Approve Selected Panel Board Procedure")]
        private static void ApprovePanelBoardProcedure()
        {
            if (Selection.activeObject is not SparkNativeWiringPlan plan ||
                plan.NativeBoardProcedure is not (Procedure.SiliconBrainCommissioning or Procedure.TransientShieldCommissioning
                    or Procedure.PulseArchitectCommissioning or Procedure.BoardFoundryCommissioning
                    or Procedure.SensorMatrixCommissioning or Procedure.VoltageGuardianCommissioning)) return;
            WithCampaign(manager =>
            {
                if (!TryFindLevel(manager, plan.LevelNumber, out var definition, out var layout) || layout.name != plan.LayoutName) return;
                if (string.IsNullOrWhiteSpace(plan.Reviewer) || !plan.ValidateStructure(out _) ||
                    Plans().Any(item => item != plan && item.IsApproved && item.LevelNumber == plan.LevelNumber))
                { Debug.LogWarning("Enter the accountable reviewer and resolve any other approved plan for this level."); return; }
                if (!TryReadBoardProcedure(definition, layout, plan.NativeBoardProcedure, out string source, out string problem))
                { Debug.LogWarning(problem); return; }
                string revision = SparkNativeWiringPlan.AuthoredRevision(definition, layout, source);
                int routes = plan.LevelNumber switch { 99 => 83, 98 => 75, 97 => 82, 96 => 72, 95 => 60, _ => 42 };
                string path = plan.LevelNumber is >= 96 and <= 98 &&
                    File.Exists($"Reports/SuperAI_v23/v23.2/Level_{plan.LevelNumber:D3}_Board_PlayMode.txt")
                    ? $"Reports/SuperAI_v23/v23.2/Level_{plan.LevelNumber:D3}_Board_PlayMode.txt"
                    : Path.Combine(AuditV21Evidence, $"v214-board{plan.LevelNumber}-auto.txt");
                string replay = File.Exists(path) ? File.ReadAllText(path) : "";
                if (string.IsNullOrEmpty(revision) || !replay.Contains(PanelBoardReplayResult(plan.LevelNumber, routes, 6, revision), StringComparison.Ordinal) ||
                    !replay.Contains("PASS Verification complete.", StringComparison.Ordinal) ||
                    !replay.Contains("PASS Player board checkpoint presence and digest unchanged.", StringComparison.Ordinal) ||
                    !replay.Contains("Returned to Edit Mode.", StringComparison.Ordinal) ||
                    replay.Contains("FAIL ", StringComparison.Ordinal))
                { Debug.LogWarning("The exact authored revision needs a full passing board replay."); return; }
                if (!EditorUtility.DisplayDialog("Approve reviewed board procedure",
                    $"Reviewer {plan.Reviewer}\nAll six native objectives\nEvidence {path}\nRevision {revision}",
                    "Approve reviewed procedure", "Cancel")) return;
                Undo.RecordObject(plan, "Approve reviewed board procedure");
                if (!plan.TryApprove(plan.Reviewer, source, out problem) ||
                    !plan.ReviewAuthoredRevision(definition, layout, out problem))
                { Debug.LogWarning(problem); return; }
                EditorUtility.SetDirty(plan);
                AssetDatabase.SaveAssetIfDirty(plan);
            });
        }

        internal static string PanelBoardReplayResult(int level, int routes, int objectives, string revision) =>
            $"PASS Level {level} single-command board procedure with {routes} original-hand connections and official {objectives}/6. Review revision {revision}.";
    }
}
