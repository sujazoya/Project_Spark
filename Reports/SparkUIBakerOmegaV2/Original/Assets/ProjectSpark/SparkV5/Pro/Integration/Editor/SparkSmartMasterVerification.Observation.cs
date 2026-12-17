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
        private const string Observation = "Editor/SparkSmartMasterVerification.Observation.cs";

        private static IEnumerable<Batch> ObservationBatches()
        {
            yield return new Batch("lab-demonstrations", "SparkLabDemonstrationDirector / SparkProLabCircuit", Mode.Manual, "teaching",
                "demo.diode demo.meter demo.switch demo.next demo.repeat demo.status demo.stop",
                VerifyDemonstrations, Observation, "SparkLabDemonstrationDirector.cs", "SparkLabDemoIntent.cs", "SparkProLabCircuit.cs");
            yield return new Batch("sentinel-monitor", "SENTINEL authored-layout surveillance", Mode.Auto, "read-only",
                "sentinel_baseline sentinel_threshold sentinel_interval sentinel_zone_add sentinel_zone_show sentinel_zone_clear sentinel_scan sentinel_auto sentinel_guard_on sentinel_guard_off sentinel_status sentinel_report sentinel_history sentinel_acknowledge sentinel_stop sentinel_clear",
                VerifySentinel, Observation, "SparkSuperAbilityDirector.Sentinel.cs");
            yield return new Batch("spectrum-evidence", "SPECTRUM authoritative electrical snapshot", Mode.Assisted, "read-only",
                "spectrum_capture spectrum_report spectrum_compare spectrum_thermal_setup spectrum_clear",
                VerifySpectrumEvidence, Observation, "SparkSuperAbilityDirector.Spectrum.cs");
            yield return new Batch("spectrum-geometry", "SPECTRUM mesh projection", Mode.Assisted, "visual",
                "spectrum_xray spectrum_layers spectrum_status spectrum_cancel",
                VerifySpectrumGeometry, Observation, "SparkSuperAbilityDirector.Spectrum.cs");
        }

        private static Task VerifyDemonstrations(Session session)
        {
            var demo = session.Executive.GetComponent<SparkLabDemonstrationDirector>();
            int Step() => Field<int>(demo, "nextStep");
            string Active() => Field<object>(demo, "active")?.ToString();
            var layout = session.Manager.LayoutLoader.ActiveLayout.transform;
            var switches = layout.GetComponentsInChildren<SparkSwitch>().ToDictionary(control => control, control => control.IsClosed);
            bool LiveSwitchesUnchanged() => switches.All(pair => pair.Key && pair.Key.IsClosed == pair.Value);
            try
            {
                foreach (var model in new[] { ("diode", "StartDiode"), ("meter", "StartMeter"), ("switch", "StartSwitch") })
                    session.Probe("demo." + model.Item1, "demonstrator owns the requested valid authored layout and resets the cursor", reply =>
                        (demo.HasDemonstration && Active() == model.Item2 && Step() == 0 &&
                         Field<Transform>(demo, "originalLayout") == layout, reply));
                session.Send("demo.next");
                session.Probe("demo.next", "advances the switch demonstration and reports isolated measurements while native switches stay unchanged", reply =>
                    (Step() == 2 && Active() == "StartSwitch" && LiveSwitchesUnchanged() && Has(reply, "switch open 0 mA") && Has(reply, "switch closed 5 mA"), reply));
                session.Probe("demo.repeat", "repeat reuses the actual isolated experiment and preserves the next step", reply =>
                    (Step() == 2 && LiveSwitchesUnchanged() && Has(reply, "switch closed 5 mA"), reply));
                session.Probe("demo.status", "readback describes the current native demonstrator state without advancing it", reply =>
                    (demo.HasDemonstration && Step() == 2 && reply == demo.Status, reply));
                session.Probe("demo.stop", "demonstrator releases its current layout and resets the step", reply =>
                    (!demo.HasDemonstration && Step() == 0 && !Field<Transform>(demo, "originalLayout") && LiveSwitchesUnchanged(), reply));
            }
            finally { if (demo && demo.HasDemonstration) session.Send("demo.stop"); }
            return Task.CompletedTask;
        }

        private static async Task VerifySentinel(Session session)
        {
            var director = session.Director;
            IDictionary Baseline() => Field<IDictionary>(director, "sentinelBaseline");
            IList Zones() => Field<IList>(director, "sentinelZones");
            Queue<string> History() => Field<Queue<string>>(director, "sentinelHistory");
            int Scans() => Field<int>(director, "sentinelScans");
            Coroutine Owner() => Field<Coroutine>(director, "sentinelRoutine");
            bool Guard() => Field<bool>(director, "sentinelGuard");
            var flight = session.Executive.GetComponent<SparkV5FlightController>();
            try
            {
                session.Probe("omega.sentinel_baseline", "baseline stores actual active models with native identity", reply =>
                {
                    int count = Baseline().Count;
                    var root = session.Manager.LayoutLoader.ActiveLayout.transform;
                    bool modelsValid = Baseline().Values.Cast<object>().All(value =>
                    {
                        var model = Field<Component>(value, "Model");
                        return model && model.transform.IsChildOf(root) &&
                            Vector3.Distance(Field<Vector3>(value, "Position"), root.InverseTransformPoint(model.transform.position)) < .0001f;
                    });
                    return (count > 1 && modelsValid, reply);
                });
                session.Probe("omega.sentinel_threshold", "configured distance and rotation thresholds are retained", reply =>
                    (Near(Field<float>(director, "sentinelDistance"), .03, .0001) && Field<float>(director, "sentinelAngle") == 20, reply), " 0.03 20");
                session.Probe("omega.sentinel_interval", "requested supported scan interval becomes active", reply =>
                    (Field<float>(director, "sentinelInterval") == 1.5f, reply), " 1.5");
                session.Probe("omega.sentinel_zone_add", "creates an observation zone at the selected native component", reply =>
                {
                    var selection = session.Executive.ActiveSelectionController.SelectedObject;
                    if (!selection || Zones().Count != 1) return (false, reply);
                    var root = session.Manager.LayoutLoader.ActiveLayout.transform;
                    var local = root.InverseTransformPoint(selection.transform.position);
                    return (Near(Field<float>(Zones()[0], "Radius"), .35, .0001) && Field<Vector3>(Zones()[0], "Center") == local, reply);
                }, " 0.35");
                session.Probe("omega.sentinel_zone_show", "hides the actual visible overlay but retains its zone", reply =>
                    (!Field<bool>(director, "sentinelShow") && Zones().Count == 1 && !Field<GameObject>(director, "sentinelOverlay"), reply));
                session.Probe("omega.sentinel_zone_clear", "clears observation zones and releases the overlay", reply =>
                    (Zones().Count == 0 && !Field<GameObject>(director, "sentinelOverlay"), reply));
                int scan = Scans();
                session.Probe("omega.sentinel_scan", "passive sweep samples authoritative authored-layout devices", reply =>
                    (Scans() == scan + 1 && Field<int>(director, "sentinelChecked") > 0 &&
                     Field<int>(director, "sentinelTopology") == session.Manager.CircuitSystem.TopologyVersion, reply));
                session.Probe("omega.sentinel_auto", "automatic nonflight sampling coroutine starts with guard disabled", reply =>
                    (Owner() != null && !Guard() && flight && !flight.IsFlying, reply));
                if (!await Until(() => Scans() > scan + 1, 8)) throw new InvalidOperationException("Automatic sentinel did not perform a passive sweep.");
                session.Probe("omega.sentinel_guard_on", "explicit opt-in enables the safety observer on the existing owner", reply =>
                    (Owner() != null && Guard(), reply));
                session.Probe("omega.sentinel_guard_off", "guard turns off without stopping automatic surveillance", reply =>
                    (Owner() != null && !Guard(), reply));
                session.Probe("omega.sentinel_status", "status reports the active nonflight owner and stored baseline", reply =>
                    (Owner() != null && !flight.IsFlying && Has(reply, "AUTO ACTIVE") && Has(reply, "baseline " + Baseline().Count), reply));
                session.Probe("omega.sentinel_report", "the current stored native sweep backs the report", reply =>
                    (Field<int>(director, "sentinelChecked") > 0 && Has(reply, "Sweep " + Scans()), reply));
                session.Probe("omega.sentinel_history", "session history reads actual recorded transitions", reply =>
                    (History().Count > 0 && History().All(entry => Has(reply, entry)), reply));
                session.Probe("omega.sentinel_acknowledge", "clears transition history while retaining observations and owner", reply =>
                    (History().Count == 0 && Baseline().Count > 0 && Owner() != null, reply));
                session.Probe("omega.sentinel_stop", "automatic coroutine, guard and overlay release ownership", reply =>
                    (Owner() == null && !Guard() && !Field<GameObject>(director, "sentinelOverlay") && !flight.IsFlying, reply));
                session.Probe("omega.sentinel_clear", "baseline, zones, history and counters are reset", reply =>
                    (Baseline().Count == 0 && Zones().Count == 0 && History().Count == 0 && Scans() == 0, reply));
            }
            finally { if (Owner() != null) session.Send("omega.sentinel_stop"); }
        }

        private static async Task VerifySpectrumEvidence(Session session)
        {
            var director = session.Director;
            var manager = session.Manager;
            object Snapshot() => Field<object>(director, "spectrumLast");
            if (!await Until(() => manager.HasCurrentElectricalEvaluation, 6))
                throw new InvalidOperationException("SPECTRUM requires current native electrical evidence.");
            session.Probe("omega.spectrum_capture", "retains actual authored-layout samples with the current solved topology", reply =>
            {
                var snapshot = Snapshot();
                var samples = Field<IList>(snapshot, "Samples");
                bool finite = samples != null && samples.Cast<object>().Any(sample => Field<bool>(sample, "Numbers") &&
                    !float.IsNaN(Field<float>(sample, "V")) && !float.IsInfinity(Field<float>(sample, "V")));
                return (snapshot != null && finite && Field<int>(snapshot, "Solve") == manager.ElectricalSolver.CompletedSolveRevision &&
                    Field<int>(snapshot, "Topology") == manager.CircuitSystem.TopologyVersion, reply);
            });
            var original = Snapshot();
            session.Probe("omega.spectrum_report", "prints the immutable snapshot captured for the active layout", reply =>
                (ReferenceEquals(original, Snapshot()) && Has(reply, Field<string>(original, "Text")), reply));
            session.Probe("omega.spectrum_compare", "same solve is rejected as independent evidence and snapshot stays intact", reply =>
                (ReferenceEquals(original, Snapshot()) && Has(reply, "No comparable independent solve"), reply));
            session.Probe("omega.spectrum_thermal_setup", "updates hypothetical inputs and invalidates stale snapshots", reply =>
                (Snapshot() == null && Field<float>(director, "spectrumAmbient") == 23 && Field<float>(director, "spectrumTheta") == 110, reply), " 23 110");
            session.Send("omega.spectrum_capture");
            if (Snapshot() == null) throw new InvalidOperationException("Cannot verify clearing without a committed snapshot.");
            session.Probe("omega.spectrum_clear", "stored measurement snapshot is released", reply => (Snapshot() == null, reply));
        }

        private static async Task VerifySpectrumGeometry(Session session)
        {
            var director = session.Director;
            var selected = session.Executive.ActiveSelectionController.SelectedObject;
            var sources = selected.GetComponentsInChildren<MeshRenderer>().ToDictionary(renderer => renderer, renderer => renderer.enabled);
            Coroutine Effect() => Field<Coroutine>(director, "effect");
            bool NativeUnchanged() => sources.All(pair => pair.Key && pair.Key.enabled == pair.Value);
            try
            {
                foreach (string mode in new[] { "xray", "layers" })
                {
                    session.Probe("omega.spectrum_" + mode, "requested read-only mode acquires its projection without changing authored meshes", reply =>
                        (Effect() != null && Field<string>(director, "activeMode") == "spectrum " + mode && NativeUnchanged(), reply));
                    if (!await Until(() => Field<GameObject>(director, "visual"), 5))
                        throw new InvalidOperationException("The requested SPECTRUM mesh projection was not created.");
                    if (mode == "xray") session.Send("omega.spectrum_cancel");
                }
                session.Probe("omega.spectrum_status", "reads the actual active layers coroutine stage", reply =>
                    (Effect() != null && Has(reply, Field<string>(director, "stage")), reply));
                session.Probe("omega.spectrum_cancel", "cancels the active projection and preserves source renderers", reply =>
                    (Effect() == null && !Field<GameObject>(director, "visual") && NativeUnchanged(), reply));
            }
            finally { if (Effect() != null) session.Send("omega.spectrum_cancel"); }
        }
    }
}
#endif
