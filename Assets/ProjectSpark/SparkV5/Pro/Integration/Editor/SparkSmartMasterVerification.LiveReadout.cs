#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using ProjectSpark.Gameplay;
using UnityEngine;
using Mode = ProjectSpark.SparkV5.Pro.SparkEngineeringControlHub.OperatingMode;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static partial class SparkSmartMasterVerification
    {
        private const string LiveFixture = "Editor/SparkSmartMasterVerification.LiveReadout.cs";
        private const string SpectrumRuntime = "SparkSuperAbilityDirector.Spectrum.cs";
        private const string SentinelRuntime = "SparkSuperAbilityDirector.Sentinel.cs";

        private static IEnumerable<Batch> LiveReadoutBatches()
        {
            yield return new Batch("live-observation-timeline", "OMEGA historical native observation", Mode.Assisted, "read-only",
                "observe_capture observe_compare observe_timeline genesis_graph genesis_audit predict_resistor mission_audit observe_watch observe_clear",
                VerifyLiveTimeline, LiveFixture);
            yield return new Batch("spectrum-native-overlays", "SPECTRUM native numerical projections", Mode.Manual, "visual",
                "spectrum_plan spectrum_dna spectrum_voltage spectrum_current spectrum_power spectrum_thermal",
                VerifySpectrumOverlays, LiveFixture, SpectrumRuntime);
            yield return new Batch("spectrum-native-sweep", "SPECTRUM automatic native projection", Mode.Auto, "visual",
                "spectrum_auto spectrum_survey", VerifySpectrumSweep, LiveFixture, SpectrumRuntime);
            yield return new Batch("sentinel-readback", "SENTINEL passive selected readback and patrol", Mode.Auto, "read-only",
                "sentinel_plan sentinel_selected sentinel_patrol", VerifySentinelReadback, LiveFixture, SentinelRuntime);
        }

        private static SparkResistor SelectFixtureResistor(Session session)
        {
            var selection = session.Executive.ActiveSelectionController;
            var selected = selection.SelectedObject;
            var resistor = selected ? selected.GetComponentInParent<SparkResistor>() : null;
            var layout = session.Manager.LayoutLoader.ActiveLayout;
            if (!resistor || !resistor.transform.IsChildOf(layout.transform))
            {
                resistor = layout.GetComponentsInChildren<SparkResistor>().FirstOrDefault(item =>
                    item.ElectricalEnabled && Mathf.Approximately(item.ResistanceOhms, 1000f) &&
                    selection.SelectLayoutTarget(layout, item));
            }
            if (!resistor || !resistor.ElectricalEnabled)
                throw new InvalidOperationException("The authored Level 21 resistor fixture cannot be selected.");
            return resistor;
        }

        private static async Task RequireCurrentEvaluation(Session session)
        {
            if (!await Until(() => session.Manager.HasCurrentElectricalEvaluation, 8))
                throw new InvalidOperationException("The authoritative evaluator did not publish a current solve.");
        }

        private static async Task VerifyLiveTimeline(Session session)
        {
            var director = session.Director;
            await RequireCurrentEvaluation(session);
            var resistor = SelectFixtureResistor(session);
            var target = session.Executive.ActiveSelectionController.SelectedObject.transform;
            var samples = Field<IList>(director, "observations");
            session.Send("omega.observe_clear");
            try
            {
                var actual = resistor.ElectricalState;
                session.Probe("omega.observe_capture", "stores the selected native resistor's solved fields and topology", reply =>
                {
                    object sample = samples.Count == 1 ? samples[0] : null;
                    return (sample != null && Field<Transform>(sample, "Target") == target &&
                        Field<SparkResistor>(sample, "Electrical") == resistor && Field<bool>(sample, "HasNumbers") &&
                        Near(Field<float>(sample, "Voltage"), actual.Voltage) && Near(Field<float>(sample, "Current"), actual.Current) &&
                        Near(Field<float>(sample, "Power"), actual.Power) &&
                        Field<int>(sample, "Topology") == session.Manager.CircuitSystem.TopologyVersion, reply);
                });
                session.Send("omega.observe_capture");
                session.Probe("omega.observe_compare", "same-solve samples are explicitly identified and numerical differences match the two snapshots", reply =>
                    (samples.Count == 2 && Field<int>(samples[0], "Solve") == Field<int>(samples[1], "Solve") &&
                        Has(reply, "Same solve revision") && Has(reply, "V 0 V | I 0 A | P 0 W"), reply));
                session.Probe("omega.observe_timeline", "historical timeline matches both ordered native observations", reply =>
                    (samples.Count == 2 && reply.Split('\n').Length == 3 && Has(reply, target.name + " | topology " +
                        session.Manager.CircuitSystem.TopologyVersion), reply));
                session.Probe("omega.genesis_graph", "historical graph uses the voltage, current and power captured for this exact resistor", reply =>
                    (samples.Count == 2 && Has(reply, "Voltage V:") && Has(reply, "Current A:") && Has(reply, "Power W:") &&
                        Has(reply, FormattableString.Invariant($"min {actual.Voltage:G5}, max {actual.Voltage:G5}")), reply));
                session.Probe("omega.genesis_audit", "live resistor audit agrees with the configured rating and solved reading", reply =>
                    (samples.Count == 3 && Has(reply, FormattableString.Invariant($"Rated R={resistor.ResistanceOhms:G5} ohm")) &&
                        Has(reply, FormattableString.Invariant($"native |I|={Math.Abs(actual.Current):G5} A")), reply));
                session.Probe("omega.predict_resistor", "hypothetical 5 V calculation uses the real resistor rating without a gameplay change", reply =>
                    (samples.Count == 3 && Has(reply, FormattableString.Invariant($"I=V/R={5 / resistor.ResistanceOhms:G5} A")) &&
                        Has(reply, FormattableString.Invariant($"P=V*I={25 / resistor.ResistanceOhms:G5} W")), reply));
                session.Probe("omega.mission_audit", "live context matches the current official mission count and topology", reply =>
                    (Has(reply, "Level " + session.Manager.ActiveLevel.LevelNumber) &&
                        Has(reply, "evaluator passed " + session.Manager.SatisfiedTargetCount) &&
                        Has(reply, "Topology " + session.Manager.CircuitSystem.TopologyVersion), reply));
                session.Probe("omega.observe_watch", "watch owns a live coroutine with the authored target anchored", reply =>
                    (director.OmniscienceWatching && Field<Transform>(director, "activeTarget") == target, reply));
                if (!await Until(() => samples.Count >= 5, 5))
                    throw new InvalidOperationException("Live watch did not acquire two additional samples.");
                session.Send("omega.cancel");
                session.Probe("omega.observe_clear", "cancellation releases the watcher and explicit clear removes its retained history", reply =>
                    (!director.OmniscienceWatching && samples.Count == 0 && Field<object>(director, "observationManager") == null, reply));
            }
            finally
            {
                if (director.OmniscienceWatching) session.Send("omega.cancel");
                session.Send("omega.observe_clear");
            }
        }

        private static async Task VerifySpectrumOverlays(Session session)
        {
            var director = session.Director;
            await RequireCurrentEvaluation(session);
            var resistor = SelectFixtureResistor(session);
            session.Probe("omega.spectrum_plan", "planning reports supported layers without mutating the prior captured evidence", reply =>
                (!Field<bool>(director, "SpectrumActive") && Has(reply, "voltage/current/power/thermal"), reply));
            session.Probe("omega.spectrum_dna", "native graph report matches the current official solve and never starts a projection", reply =>
                (!Field<bool>(director, "SpectrumActive") && Has(reply, "native two-terminal graph") &&
                    Has(reply, "revision " + session.Manager.LastEvaluatedSolveRevision + ".") && Has(reply, "Parallel pairs:"), reply));

            foreach (string mode in new[] { "voltage", "current", "power", "thermal" })
            {
                try
                {
                    await RequireCurrentEvaluation(session);
                    var electrical = resistor.ElectricalState;
                    session.Probe("omega.spectrum_" + mode, "active projection is pinned to a native numeric sample of the actual resistor", reply =>
                    {
                        var captured = Field<object>(director, "spectrumLast");
                        var sample = Field<IList>(captured, "Samples")?.Cast<object>().FirstOrDefault(item =>
                            Field<SparkElectricalComponent>(item, "Component") == resistor);
                        return (Field<bool>(director, "SpectrumActive") && sample != null && Field<bool>(sample, "Numbers") &&
                            Near(Field<float>(sample, "V"), electrical.Voltage) && Near(Field<float>(sample, "I"), electrical.Current) &&
                            Near(Field<float>(sample, "P"), electrical.Power) && (mode != "thermal" || Field<bool>(sample, "Thermal")), reply);
                    });
                    if (!await Until(() => HasSpectrumOverlay(director, mode), 4))
                        throw new InvalidOperationException("Numerical overlay created no rendered native evidence for " + mode + ".");
                }
                finally { session.Send("omega.spectrum_cancel"); }
            }
        }

        private static bool HasSpectrumOverlay(SparkSuperAbilityDirector director, string mode)
        {
            var visual = Field<GameObject>(director, "visual");
            return visual && visual.name == "SPECTRUM / " + mode && visual.GetComponentsInChildren<LineRenderer>().Any(line => line.positionCount > 1);
        }

        private static async Task VerifySpectrumSweep(Session session)
        {
            var director = session.Director;
            await RequireCurrentEvaluation(session);
            var resistor = SelectFixtureResistor(session);
            foreach (string operation in new[] { "auto", "survey" })
            {
                try
                {
                    await RequireCurrentEvaluation(session);
                    session.Probe("omega.spectrum_" + operation, "sweep owns an actual grounded native snapshot at the current circuit revision", reply =>
                    {
                        var snapshot = Field<object>(director, "spectrumLast");
                        return (Field<bool>(director, "SpectrumActive") && snapshot != null &&
                            Field<int>(snapshot, "Topology") == session.Manager.CircuitSystem.TopologyVersion &&
                            Field<bool>(snapshot, "All") == (operation == "survey") &&
                            Field<Transform>(snapshot, "Selection") == session.Executive.ActiveSelectionController.SelectedObject.transform &&
                            Field<IList>(snapshot, "Samples").Count > 0, reply);
                    });
                    if (!await Until(() => HasSpectrumOverlay(director, "voltage"), 4))
                        throw new InvalidOperationException("The automatic " + operation + " produced no voltage overlay.");
                    if (!await Until(() => HasSpectrumOverlay(director, "current"), 7))
                        throw new InvalidOperationException("Automatic SPECTRUM " + operation + " stopped before the current phase: " +
                            Field<string>(director, "status"));
                    if (!await Until(() => !Field<bool>(director, "SpectrumActive"), 15) ||
                        Field<string>(director, "stage") != "COMPLETED" || !resistor)
                        throw new InvalidOperationException("Automatic SPECTRUM did not finish all four numerical phases.");
                }
                finally { session.Send("omega.spectrum_cancel"); }
            }
        }

        private static async Task VerifySentinelReadback(Session session)
        {
            var director = session.Director;
            await RequireCurrentEvaluation(session);
            var target = SelectFixtureResistor(session);
            var solved = target.ElectricalState;
            session.Send("omega.sentinel_clear");
            try
            {
                session.Probe("omega.sentinel_plan", "passive patrol preview keeps the actual native owner and baseline idle", reply =>
                    (!Field<bool>(director, "SentinelRunning") && Has(reply, "every 1–5 s"), reply));
                session.Probe("omega.sentinel_selected", "reports the selected native resistor's measured fields from the current official revision", reply =>
                    (Has(reply, FormattableString.Invariant($"{target.name}: {solved.Voltage:G6} V, {solved.Current:G6} A, {solved.Power:G6} W")) &&
                        Has(reply, "solve " + session.Manager.LastEvaluatedSolveRevision), reply));
                session.Probe("omega.sentinel_patrol", "passive automatic patrol starts with a genuine baseline", reply =>
                    (Field<bool>(director, "SentinelRunning") && Field<IDictionary>(director, "sentinelBaseline").Count > 0, reply));
                if (!await Until(() => Field<int>(director, "sentinelScans") > 0, 5) ||
                    !Field<bool>(director, "SentinelRunning"))
                    throw new InvalidOperationException("Patrol stopped before an authored result was available.");
            }
            finally
            {
                session.Send("omega.sentinel_stop");
                session.Send("omega.sentinel_clear");
            }
        }
    }
}
#endif
