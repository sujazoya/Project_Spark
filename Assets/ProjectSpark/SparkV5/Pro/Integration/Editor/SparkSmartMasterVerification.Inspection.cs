#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Mode = ProjectSpark.SparkV5.Pro.SparkEngineeringControlHub.OperatingMode;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static partial class SparkSmartMasterVerification
    {
        private const string InspectionFixture = "Editor/SparkSmartMasterVerification.Inspection.cs";
        private const string FusionSource = "SparkSuperAbilityDirector.Fusion.cs";

        private static IEnumerable<Batch> InspectionBatches()
        {
            yield return new Batch("fusion-diagnostics", "FUSION native observation, recovery and isolated design", Mode.Assisted, "read-only",
                "fusion_plan fusion_apollo fusion_auto_diagnose fusion_phoenix fusion_auto_recover fusion_aegis fusion_auto_safety fusion_prometheus fusion_auto_design",
                VerifyFusionDiagnostics, InspectionFixture, FusionSource, CreatorSource, "SparkSuperAbilityDirector.Phoenix.cs");
            yield return new Batch("fusion-survey", "FUSION visual resource coordination and independent diagnosis", Mode.Auto, "visual",
                "fusion_phantom fusion_auto_survey", VerifyFusionSurvey, InspectionFixture, FusionSource, OverlordSource, "SparkSuperAbilityDirector.Phoenix.cs");
            yield return new Batch("omega-geometry", "OMEGA authored geometry visualization", Mode.Manual, "visual",
                "scan barrier swarm ascension blueprint combo deconstruct telekinesis_preview manifest_tool patrol",
                VerifyGeometry, InspectionFixture);
            yield return new Batch("omega-inspection-controls", "OMEGA automatic inspection, history and cancellation", Mode.Auto, "visual",
                "assisted auto_on auto_off plan investigate status cancel repeat report history electrical inspect_mission guardian memory_save memory memory_clear",
                VerifyInspectionControls, InspectionFixture, "SparkEngineeringMissionAdvisor.cs");
        }

        private static async Task VerifyFusionDiagnostics(Session session)
        {
            SelectFixtureResistor(session);
            var director = session.Director;
            var target = session.Executive.ActiveSelectionController.SelectedObject.transform;
            string Result() => Field<string>(director, "fusionLast");
            object Snapshot() => Field<object>(director, "phoenixLast");
            session.Probe("omega.fusion_plan", "adaptive preview selects the typed Apollo route without dispatch or capture", reply =>
                (!Field<bool>(director, "FusionBusy") && Has(reply, "PREVIEW ONLY / APOLLO") && !Field<GameObject>(director, "visual"), " " + reply), " auto diagnose");
            foreach (var (command, compare) in new[] { ("apollo", false), ("auto_diagnose", false), ("phoenix", true), ("auto_recover", true) })
            {
                await RequireCurrentEvaluation(session);
                var old = Snapshot();
                session.Probe("omega.fusion_" + command, "actual native diagnosis captures current evidence on the same authored target", reply =>
                {
                    var record = Snapshot();
                    return (record != null && !ReferenceEquals(old, record) && Field<Transform>(record, "Target") == target &&
                        Field<int>(record, "Numerical") > 0 && Field<int>(record, "Solve") == session.Manager.ElectricalSolver.CompletedSolveRevision &&
                        Has(Result(), "COMPLETED:") && (!compare || Has(reply, "Before:") && Has(reply, "After:")), reply);
                });
            }
            foreach (string action in new[] { "aegis", "auto_safety" })
            {
                var snapshot = Snapshot();
                session.Probe("omega.fusion_" + action, "reads actual warning and native ownership without modifying existing diagnostic evidence", reply =>
                    (ReferenceEquals(snapshot, Snapshot()) && !Field<bool>(director, "FusionBusy") &&
                        Has(reply, "AEGIS | Native warning: " + (session.Executive.SuperAbilityWarning ? "ACTIVE" : "not reported")) &&
                        Has(reply, "Native operation: " + (Field<bool>(director, "NativeBusy") ? "busy" : "not reported busy")), reply));
            }
            foreach (string action in new[] { "prometheus", "auto_design" })
                session.Probe("omega.fusion_" + action, "ranked design is independently solved before transfer to TRANS", reply =>
                {
                    var design = CreatorDesign(session);
                    var model = Trans(session);
                    return (CreatorRank(session) == 0 && design?.Kind == "divider" && model?.Command == design.Options[0].Command &&
                        Near(model.A[0], design.Options[0].Actual) && Has(Result(), "COMPLETED:"), reply);
                });
            session.Send("omega.creator_clear");
        }

        private static async Task VerifyFusionSurvey(Session session)
        {
            var director = session.Director;
            var survey = new OverlordFixture(session);
            foreach (string action in new[] { "phantom", "auto_survey" })
            {
                try
                {
                    session.Probe("omega.fusion_" + action, "FUSION schedules its real multi-agent visual survey child", reply =>
                        (Field<bool>(director, "FusionBusy") && Field<string>(director, "fusionName") == "PHANTOM", reply));
                    if (!await survey.WaitForFleet() || !await Until(() => !Field<bool>(director, "FusionBusy"), 40) ||
                        survey.Evidence.Count != survey.Targets.Count || survey.Targets.Count == 0 ||
                        Field<string>(director, "stage") != "FUSION COMPLETE" ||
                        Field<int>(Field<object>(director, "phoenixLast"), "Numerical") == 0)
                        throw new InvalidOperationException("Survey and independent diagnostic did not complete: " + Field<string>(director, "fusionLast"));
                }
                finally
                {
                    if (Field<bool>(director, "FusionBusy")) session.Send("omega.fusion_cancel");
                    await survey.Clean();
                }
            }
        }

        private static async Task VerifyGeometry(Session session)
        {
            SelectFixtureResistor(session);
            var director = session.Director;
            foreach (var (route, mode, quantum, minimumLines) in new[] {
                ("scan", "scan", false, 3), ("barrier", "barrier", false, 4), ("swarm", "swarm", false, 2),
                ("ascension", "ascension", false, 6), ("blueprint", "blueprint", false, 1), ("combo", "inspect combo", false, 3),
                ("deconstruct", "deconstruct", true, 1), ("telekinesis_preview", "telekinesis preview", true, 1),
                ("manifest_tool", "manifest tool", true, 2), ("patrol", "patrol", true, 2)
            })
            {
                var target = session.Executive.ActiveSelectionController.SelectedObject.transform;
                var origin = target.position;
                try
                {
                    session.Probe("omega." + route, "dispatch acquires the expected actual visualization owner", reply =>
                        (Field<Coroutine>(director, "effect") != null && Field<string>(director, "activeMode") == mode, reply));
                    if (!await Until(() =>
                    {
                        var drawing = Field<GameObject>(director, "visual");
                        return drawing && drawing.name == (quantum ? "Spark QUANTUM - " : "Spark OMEGA - ") + mode &&
                            drawing.GetComponentsInChildren<LineRenderer>().Count(line => line.positionCount > 1) >= minimumLines &&
                            drawing.GetComponentsInChildren<Collider>().All(collider => !collider.enabled) && target.position == origin;
                    }, 4)) throw new InvalidOperationException("Native scene did not render expected isolated geometry for " + mode + ".");
                }
                finally { session.Send("omega.cancel"); }
            }
        }

        private static async Task VerifyInspectionControls(Session session)
        {
            SelectFixtureResistor(session);
            var director = session.Director;
            var selected = session.Executive.ActiveSelectionController.SelectedObject.transform;
            string ActiveMode() => Field<string>(director, "activeMode");
            using var prefs = new PreferenceScope("ProjectSpark.TitanV7.Observation");
            try
            {
                session.Probe("omega.assisted", "enables assisted policy with no automatic owner", reply =>
                    (director.OmegaMode == "ASSISTED" && !Field<bool>(director, "automatic"), reply));
                session.Probe("omega.auto_on", "automatically stages the existing selected target for inspection", reply =>
                    (director.OmegaMode == "AUTO AI" && Field<Transform>(director, "pendingTarget") == selected, reply));
                session.Probe("omega.auto_off", "returns to manual policy and releases the staged selection", reply =>
                    (director.OmegaMode == "MANUAL" && Field<Coroutine>(director, "pending") == null, reply));
                session.Probe("omega.plan", "inspection plan binds the current selection to its actual renderer-based route", reply =>
                    (Has(reply, "Target: " + selected.name) && Has(reply, "proposed: ") && !Field<GameObject>(director, "visual"), reply));
                session.Probe("omega.investigate", "starts actual inspector for the selected component and owns its target", reply =>
                    (Field<bool>(director, "investigating") && Field<Transform>(director, "activeTarget") == selected, reply));
                session.Probe("omega.status", "status reflects the active inspection mode and live owner", reply =>
                    (Field<Coroutine>(director, "effect") != null && Has(reply, "Mode " + director.OmegaMode), reply));
                session.Probe("omega.cancel", "cancels active inspection and releases actual effects", reply =>
                    (Field<Coroutine>(director, "effect") == null && !Field<GameObject>(director, "visual"), reply));
                session.Send("omega.scan");
                if (!await Until(() => ActiveMode() == "" && Field<string>(director, "stage") == "COMPLETED", 18))
                    throw new InvalidOperationException("Selected scan did not complete and create repeat history.");
                session.Probe("omega.repeat", "replays the same completed scan and its previous authored target", reply =>
                    (ActiveMode() == "scan" && Field<Transform>(director, "activeTarget") == selected, reply));
                session.Send("omega.cancel");
                session.Probe("omega.report", "retains the actual completed geometry report independently of replay cancellation", reply =>
                    (Has(reply, "scan completed for " + selected.name) && Has(reply, "eligible renderers:"), reply));
                session.Probe("omega.history", "manual inspection and real completion persist in the current activity history", reply =>
                    (reply == director.CognitiveTimeline && Has(reply, "Completed scan"), reply));
                await RequireCurrentEvaluation(session);
                var resistor = SelectFixtureResistor(session);
                session.Probe("omega.electrical", "native solved telemetry agrees with selected resistor and solve revision", reply =>
                    (Has(reply, resistor.name) && Has(reply, "Solve revision " + session.Manager.ElectricalSolver.CompletedSolveRevision), reply));
                var advisor = session.Executive.GetComponent<SparkEngineeringMissionAdvisor>();
                session.Probe("omega.inspect_mission", "read-only native advisor binds the loaded mission", reply =>
                    (advisor && reply == advisor.LastReport && Has(reply, "Level " + session.Manager.ActiveLevel.LevelNumber + " | Layout:"), reply));
                session.Probe("omega.guardian", "readback matches the actual native warnings and idle visual owner", reply =>
                    (Has(reply, "warning: " + (session.Executive.SuperAbilityWarning ? "ACTIVE" : "not reported")) && Has(reply, "own visual: idle"), reply));
                session.Send("omega.manifest_tool");
                if (!await Until(() => Field<bool>(director, "quantumHasResult") && ActiveMode() == "" &&
                    Has(Field<string>(director, "quantumLast"), "Projected optical pointer"), 17))
                    throw new InvalidOperationException("Pointer observation did not actually complete before saving.");
                const string slot = "ProjectSpark.TitanV7.Observation";
                string observation = Field<string>(director, "quantumLast");
                session.Probe("omega.memory_save", "persisted evidence originates from a completed real projection", reply =>
                    (PlayerPrefs.GetString(slot) == observation && Has(observation, selected.name), reply));
                session.Probe("omega.memory", "readback shows the exact independently completed session and local historical record", reply =>
                    (Has(reply, "Current session: " + observation) && Has(reply, "Saved historical observation: " + PlayerPrefs.GetString(slot)), reply));
                session.Probe("omega.memory_clear", "clears only saved observation while preserving the current session result", reply =>
                    (!PlayerPrefs.HasKey(slot) && Field<string>(director, "quantumLast") == observation, reply));
            }
            finally
            {
                session.Send("omega.auto_off");
                session.Send("omega.cancel");
            }
        }
    }
}
#endif
