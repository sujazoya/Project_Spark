#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Mode = ProjectSpark.SparkV5.Pro.SparkEngineeringControlHub.OperatingMode;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static partial class SparkSmartMasterVerification
    {
        private static readonly Batch[] Batches =
        {
            new("diagnosis", "SparkSuperAbilityDirector.PHOENIX", Mode.Assisted, "preview",
                "phoenix_selected phoenix_report phoenix_history phoenix_plan phoenix_verify phoenix_auto phoenix_graph phoenix_repair phoenix_clear",
                VerifyPhoenix, "SparkSuperAbilityDirector.Phoenix.cs", "SparkNativeWiringPlan.cs"),
            new("electrical-timeline", "SparkSuperAbilityDirector.GENESIS / CHRONOS", Mode.Manual, "isolated",
                "genesis_divider chronos_lab_capture chronos_lab_double chronos_lab_half chronos_lab_off chronos_lab_undo chronos_lab_redo chronos_lab_baseline chronos_lab_resistor_double chronos_lab_compare chronos_lab_status chronos_lab_clear chronos_lab_demo",
                VerifyChronos, "SparkSuperAbilityDirector.Chronos.cs"),
            new("transcendence", "SparkTranscendenceModels", Mode.Manual, "isolated",
                "trans_dc trans_ac trans_step trans_report trans_fault_short trans_fault_open",
                VerifyTranscendence),
            new("matrix", "SparkSuperAbilityDirector.MATRIX", Mode.Manual, "isolated",
                "matrix_import matrix_fork matrix_source matrix_pick_1 matrix_resistor matrix_solve matrix_compare matrix_auto matrix_pick_3 matrix_pick_2 matrix_transfer matrix_clear matrix_demo",
                VerifyMatrix, "SparkSuperAbilityDirector.Matrix.cs"),
            new("prime-manual", "SparkSuperAbilityDirector.PRIME", Mode.Manual, "isolated",
                "prime_goal_design_lowpass_1000 prime_start prime_next prime_export prime_reconstruct prime_report prime_clear",
                VerifyPrimeManual, "SparkSuperAbilityDirector.Prime.cs", "SparkSuperAbilityDirector.Creator.cs", "SparkSuperAbilityDirector.Generator.cs"),
            new("prime-auto", "SparkSuperAbilityDirector.PRIME", Mode.Auto, "isolated",
                "prime_goal_demonstrate prime_run prime_pause prime_resume prime_cancel",
                VerifyPrimeAuto, "SparkSuperAbilityDirector.Prime.cs", "SparkSuperAbilityDirector.Creator.cs", "SparkSuperAbilityDirector.Matrix.cs"),
            new("authoritative-readback", "LevelGamePlayManager / SparkSuperAbilityDirector", Mode.Manual, "read-only",
                "context_objectives context_readiness context_selection", VerifyReadback),
            new("desktop-selection", "SparkGameplayController / SparkSelectionController", Mode.Manual, "read-only",
                "", session => SparkSelectionCameraRayVerification.VerifyDesktopEvents(session.Executive.ActiveSelectionController, session.Log),
                "Editor/SparkSelectionCameraRayVerification.cs", Gameplay + "Gameplay/SparkGameplayController.cs",
                Gameplay + "Tools/SparkSelectionController.cs", Gameplay + "Gameplay/SparkBenchPointer.cs",
                "Assets/ProjectSpark/ScreenRaySafety/SparkSafeScreenRay.cs",
                "Assets/My_Assets/_Project_Spark/ElectronicSimulation/Input/SparkInputActions.inputactions"),
            new("atlas-cancellation", "SparkSuperAbilityDirector.Fusion / native original arm", Mode.Assisted, "native",
                "fusion_atlas fusion_status fusion_cancel fusion_history", VerifyAtlasCancellation,
                "SparkSuperAbilityDirector.Fusion.cs", "SparkSuperAbilityDirector.Motion.cs", "SparkTelescopicArms.cs", "SparkV5FlightController.cs"),
        };

        private static T Field<T>(object owner, string name) => Session.Inspect<T>(owner, name);
        private static bool Near(double actual, double expected, double tolerance = 1e-8) => Math.Abs(actual - expected) <= tolerance;
        private static bool Has(string answer, string content) => answer.Contains(content, StringComparison.Ordinal);

        private static Task VerifyPhoenix(Session session)
        {
            object Snapshot() => Field<object>(session.Director, "phoenixLast");
            void Probe(string id, string expected, Func<string, (bool, string)> check) => session.Probe("omega.phoenix_" + id, expected, check);
            var selected = session.Executive.ActiveSelectionController.SelectedObject;
            int current = session.Manager.ElectricalSolver.CompletedSolveRevision;
            Probe("selected", "committed selected component and current solver revision", _ =>
            {
                var snapshot = Snapshot();
                bool selectedMatches = selected && Field<Transform>(snapshot, "Target") == selected.transform;
                int numerical = Field<int>(snapshot, "Numerical");
                int solve = Field<int>(snapshot, "Solve");
                return (selectedMatches && numerical == 1 && current == solve, $"selected={selectedMatches}, numerical={numerical}, solve={solve}");
            });
            var initial = Snapshot();
            Probe("report", "same captured snapshot plus scoped solver revision", reply =>
                (ReferenceEquals(Snapshot(), initial) && Has(reply, "solve " + current), "snapshot retained; " + reply.Split('\n')[0]));
            Probe("history", "one retained capture with the native revision", reply =>
            {
                int count = ((IList)Field<object>(session.Director, "phoenixHistory")).Count;
                return (count == 1 && Has(reply, "solve " + current), "retained=" + count);
            });
            Probe("plan", "recommended investigation from the same capture", reply =>
                (ReferenceEquals(Snapshot(), initial) && Has(reply, "recommended investigation"), reply.Split('\n')[0]));
            Probe("verify", "independent capture with same source revision and target", reply =>
                (!ReferenceEquals(Snapshot(), initial) && Field<int>(Snapshot(), "Solve") == current &&
                 Field<Transform>(Snapshot(), "Target") == selected.transform && Has(reply, "no independent solve"), "new snapshot at existing solve revision"));
            Probe("auto", "full layout inventory captured without selecting a different component", _ =>
            {
                int count = Field<int>(Snapshot(), "Checked");
                return (count > 1 && !Field<Transform>(Snapshot(), "Target") && session.Executive.ActiveSelectionController.SelectedObject == selected, "checked=" + count);
            });
            Probe("graph", "graph-only capture distinguished missing production review", _ =>
                (Field<bool>(Snapshot(), "GraphOnly") && !Field<bool>(Snapshot(), "ReviewAvailable") && Field<int>(Snapshot(), "Checked") == 0,
                    Field<string>(Snapshot(), "PlanNote")));
            var graph = Snapshot();
            Probe("repair", "unapproved graph prevented a repair proposal", reply =>
                (ReferenceEquals(Snapshot(), graph) && Has(reply, "reviewed wire comparison"), reply));
            Probe("clear", "session diagnostic and history discarded", _ =>
                (Snapshot() == null && ((IList)Field<object>(session.Director, "phoenixHistory")).Count == 0, "capture and history cleared"));
            return Task.CompletedTask;
        }

        private static Task VerifyChronos(Session session)
        {
            object Timeline() => Field<object>(session.Director, "chronosLab");
            void ProbeFrame(string id, int cursor, int count, double volts, double amps)
            {
                session.Probe("omega.chronos_lab_" + id, FormattableString.Invariant($"cursor {cursor}/{count}, {volts:G6} V, {amps:G6} A"), _ =>
                {
                    var timeline = Timeline();
                    var frame = Field<object>(timeline, "Current");
                    int position = Field<int>(timeline, "Cursor"), frames = Field<int>(timeline, "Count");
                    double voltage = Field<double>(frame, "Output"), current = Field<double>(frame, "Current");
                    return (frame != null && position == cursor && frames == count && Near(voltage, volts) && Near(current, amps),
                        FormattableString.Invariant($"cursor {position}/{frames}, {voltage:G7} V, {current:G7} A"));
                });
            }
            session.Probe("omega.genesis_divider", "isolated equal divider stored, output 2.5 V", reply =>
                (session.Director.GenesisModelCommand == "genesis divider 5 1000 1000" && Has(reply, "output 2.5 V"), session.Director.GenesisModelCommand), " 5 1000 1000");
            ProbeFrame("capture", 0, 1, 2.5, .0025);
            ProbeFrame("double", 1, 2, 5, .005);
            ProbeFrame("half", 2, 3, 2.5, .0025);
            ProbeFrame("off", 3, 4, 0, 0);
            ProbeFrame("undo", 2, 4, 2.5, .0025);
            ProbeFrame("redo", 3, 4, 0, 0);
            ProbeFrame("baseline", 0, 4, 2.5, .0025);
            ProbeFrame("resistor_double", 1, 2, 5.0 / 3, 5.0 / 3000);
            var frame = Field<object>(Timeline(), "Current");
            session.Probe("omega.chronos_lab_compare", "read-only delta from verified baseline", reply =>
                (ReferenceEquals(frame, Field<object>(Timeline(), "Current")) && Has(reply, "Vout -0.83333333 V"), reply));
            session.Probe("omega.chronos_lab_status", "current branch readback, cursor unchanged", reply =>
                (ReferenceEquals(frame, Field<object>(Timeline(), "Current")) && Has(reply, "frame 2/2"), reply));
            session.Probe("omega.chronos_lab_clear", "empty timeline with no current frame", _ =>
                (Field<int>(Timeline(), "Count") == 0 && Field<object>(Timeline(), "Current") == null, "frame count=" + Field<int>(Timeline(), "Count")));
            ProbeFrame("demo", 0, 1, 2.5, .0025);
            session.Send("omega.chronos_lab_clear");
            return Task.CompletedTask;
        }

        private const string EqualDivider = " 5 2 r,1,2,1000 r,2,0,1000";
        private static SparkTranscendenceModels.Model Trans(Session session) => Field<SparkTranscendenceModels.Model>(session.Director, "transLast");
        private static Task VerifyTranscendence(Session session)
        {
            void Model(string id, string expected, string suffix, Func<SparkTranscendenceModels.Model, bool> check) =>
                session.Probe("omega.trans_" + id, expected, reply =>
                {
                    var model = Trans(session);
                    return (model != null && check(model), model?.Summary.Replace('\n', ' ') ?? reply);
                }, suffix);
            Model("dc", "analytic 2.5 V divider and 2.5 mA source current", EqualDivider,
                m => m.Kind == "dc" && Near(m.A[0], 2.5) && Near(m.B[0], .0025));
            Model("ac", "RC attenuation and phase at 1 kHz", " 1 10 1000 2 r,1,2,1000 c,2,0,1",
                m => m.Kind == "ac" && m.A.Length == 49 && Near(m.A.Last(), -10 * Math.Log10(1 + Math.Pow(2 * Math.PI, 2))) &&
                    Near(m.B.Last(), -Math.Atan(2 * Math.PI) * 180 / Math.PI));
            Model("step", "RC charge rises monotonically over 121 physical model samples", " 5 10 2 r,1,2,1000 c,2,0,1",
                m => m.Kind == "step" && m.A.Length == 121 && m.A.Zip(m.A.Skip(1), (a, b) => a < b).All(x => x) && Near(m.A.Last(), 5 * (1 - Math.Exp(-10)), .00015));
            var step = Trans(session);
            session.Probe("omega.trans_report", "same step model with conservation readback", reply =>
                (ReferenceEquals(step, Trans(session)) && Has(reply, "power residual checks passed"), reply.Split('\n')[0]));
            session.Send("omega.trans_dc", EqualDivider);
            var baseline = Trans(session);
            session.Probe("omega.trans_fault_short", "isolated short comparison preserves the installed baseline", reply =>
                (ReferenceEquals(baseline, Trans(session)) && Has(reply, "5") && Has(reply, "short"), reply));
            session.Probe("omega.trans_fault_open", "isolated open comparison preserves the installed baseline", reply =>
                (ReferenceEquals(baseline, Trans(session)) && Has(reply, "open") && Has(reply, "2.5"), reply));
            return Task.CompletedTask;
        }

        private static Task VerifyMatrix(Session session)
        {
            Array Worlds() => Field<Array>(session.Director, "matrixWorlds");
            int Selected() => Field<int>(session.Director, "matrixSelected");
            SparkTranscendenceModels.Model Model(int i) => Field<SparkTranscendenceModels.Model>(Worlds().GetValue(i), "Model");
            void World(string id, int i, double value, string suffix = "") => session.Probe("omega.matrix_" + id,
                FormattableString.Invariant($"world {i + 1} output {value:G7} V"), reply =>
                {
                    var model = Model(i);
                    return (Selected() == i && model != null && Near(model.A[0], value), model?.Summary.Replace('\n', ' ') ?? reply);
                }, suffix);
            session.Send("omega.matrix_clear");
            session.Send("omega.trans_dc", EqualDivider);
            World("import", 0, 2.5);
            World("fork", 1, 2.5);
            World("source", 1, 5, " 10");
            World("pick_1", 0, 2.5);
            World("resistor", 0, 5.0 / 3, " 1 2000");
            World("solve", 0, 5.0 / 3);
            session.Probe("omega.matrix_compare", "independent worlds retain aligned comparison axes", reply =>
                (Near(Model(0).A[0], 5.0 / 3) && Near(Model(1).A[0], 5) && Has(reply, "Aligned output/sample axis"), reply));
            session.Probe("omega.matrix_auto", "three independent resistor variants", _ =>
                (Selected() == 1 && Near(Model(0).A[0], 2.5) && Near(Model(1).A[0], 5.0 / 3) && Near(Model(2).A[0], 1),
                    string.Join(", ", Enumerable.Range(0, 3).Select(i => Model(i)?.A[0]))));
            World("pick_3", 2, 1);
            World("pick_2", 1, 5.0 / 3);
            session.Probe("omega.matrix_transfer", "independent copy remains analytically correct", _ =>
                (Trans(session) != null && !ReferenceEquals(Trans(session), Model(1)) && Near(Trans(session).A[0], 5.0 / 3), session.Director.TransLastCommand));
            session.Probe("omega.matrix_clear", "all candidate worlds cleared", _ =>
                (Worlds().Cast<object>().All(world => world == null) && Selected() == 0, "cleared world count=" + Worlds().Cast<object>().Count(world => world == null)));
            session.Probe("omega.matrix_demo", "isolated RC demonstration loaded", _ =>
                (Model(0)?.Kind == "ac" && Model(0).A.Length == 49, Model(0)?.Command ?? "no model"));
            session.Send("omega.matrix_clear");
            return Task.CompletedTask;
        }

        private static Task VerifyPrimeManual(Session session)
        {
            var director = session.Director;
            director.KeepPrimeExperienceInSession = true;
            int Index() => Field<int>(director, "primeIndex");
            try
            {
                session.Probe("omega.prime_goal_design_lowpass_1000", "three typed design, verification and blueprint steps", _ =>
                    (((IList)Field<object>(Field<object>(director, "primePlan"), "Steps")).Count == 3 && Index() == 0, director.PrimeRibbon));
                session.Probe("omega.prime_start", "manual plan started, first step awaiting advance", _ =>
                    (Field<bool>(director, "primeStarted") && !Field<bool>(director, "primeAuto") && Index() == 0, director.PrimeRibbon));
                session.Probe("omega.prime_next", "first manual advance created a design candidate", _ =>
                    (Index() == 1 && Field<object>(director, "primeDesign") != null, director.PrimeRibbon));
                session.Send("omega.prime_next");
                session.Send("omega.prime_next");
                var model = Field<SparkTranscendenceModels.Model>(director, "primeModel");
                session.Probe("omega.prime_export", "verified AC model independently exported to TRANS", reply =>
                    (Index() == 3 && model?.Kind == "ac" && Trans(session)?.Command == model.Command && !ReferenceEquals(model, Trans(session)), reply));
                session.Probe("omega.prime_reconstruct", "verified isolated model imported to GENERATOR without manifestation", reply =>
                    (Index() == 3 && Field<Array>(director, "primeBlueprint")?.Length > 0 && Has(reply, "Blueprint transferred"), reply));
                session.Probe("omega.prime_report", "completed three-stage analytical result", reply =>
                    (Index() == 3 && Field<string>(director, "primeOutcome") == "completed" && Has(reply, "Blueprint branches:"), reply));
                session.Probe("omega.prime_clear", "completed PRIME draft and evidence reset", _ =>
                    (Index() == 0 && Field<object>(director, "primeModel") == null, director.PrimeRibbon));
            }
            finally { session.Send("omega.prime_cancel"); director.KeepPrimeExperienceInSession = false; }
            return Task.CompletedTask;
        }

        private static async Task VerifyPrimeAuto(Session session)
        {
            var director = session.Director;
            director.KeepPrimeExperienceInSession = true;
            int Index() => Field<int>(director, "primeIndex");
            try
            {
                session.Probe("omega.prime_goal_demonstrate", "simulation plan ready with four typed steps", _ =>
                    (((IList)Field<object>(Field<object>(director, "primePlan"), "Steps")).Count == 4, "four-stage demonstration goal"));
                session.Probe("omega.prime_run", "automatic coroutine owns isolated sequence", _ =>
                    (Field<bool>(director, "primeStarted") && Field<bool>(director, "primeAuto"), director.PrimeRibbon));
                session.Probe("omega.prime_pause", "active routed plan pauses immediately", _ =>
                    (Field<bool>(director, "primePaused"), director.PrimeRibbon));
                int pausedIndex = Index();
                await Task.Delay(500);
                if (Index() != pausedIndex) throw new InvalidOperationException("Paused plan advanced after the pause command.");
                session.Probe("omega.prime_resume", "same coroutine unpaused", _ =>
                    (!Field<bool>(director, "primePaused") && Field<bool>(director, "primeStarted") && Index() == pausedIndex, director.PrimeRibbon));
                float deadline = Time.realtimeSinceStartup + 4;
                while (Index() == pausedIndex && Time.realtimeSinceStartup < deadline) await Task.Delay(25);
                if (Index() == pausedIndex) throw new InvalidOperationException("Resumed plan did not advance a real typed step.");
                session.Probe("omega.prime_cancel", "owned coroutine stopped with cancellation history", _ =>
                    (!Field<bool>(director, "primeStarted") && Field<string>(director, "primeOutcome") == "cancelled", director.PrimeRibbon));
            }
            finally { session.Send("omega.prime_cancel"); director.KeepPrimeExperienceInSession = false; }
        }

        private static async Task VerifyReadback(Session session)
        {
            var manager = session.Manager;
            if (!manager.HasCurrentElectricalEvaluation)
            {
                string unavailable = session.Send("omega.context_objectives");
                if (!Has(unavailable, "Current results unavailable"))
                    throw new InvalidOperationException("The objective readback exposed a result while the evaluator was stale.");
                session.Log("PASS Stale objective readback withheld cached results while awaiting the official evaluator.");
            }
            float deadline = Time.realtimeSinceStartup + 6f;
            while (!manager.HasCurrentElectricalEvaluation && Time.realtimeSinceStartup < deadline) await Task.Delay(20);
            if (!manager.HasCurrentElectricalEvaluation)
                throw new InvalidOperationException("A current native evaluation did not arrive before the readback fixture deadline.");
            session.Probe("omega.context_objectives", "objective counts from matching official evaluator", reply =>
                (manager.HasCurrentElectricalEvaluation && Has(reply, $"Official current result: {manager.SatisfiedTargetCount}/{manager.ActiveTargetCount}"), reply));
            session.Probe("omega.context_readiness", "current clean solver and matching evaluator revision", reply =>
                (manager.HasCurrentElectricalEvaluation && !manager.ElectricalSolver.IsDirty && Has(reply, "Evidence: CURRENT"), reply));
            var selected = session.Executive.ActiveSelectionController.SelectedObject;
            session.Probe("omega.context_selection", "same active selection and native rating", reply =>
                (selected && selected == session.Executive.ActiveSelectionController.SelectedObject && Has(reply, selected.name) && Has(reply, "Ω"), reply));
        }

        private static async Task VerifyAtlasCancellation(Session session)
        {
            var arms = session.Executive.GetComponent<SparkTelescopicArms>();
            var flight = session.Executive.GetComponent<SparkV5FlightController>();
            var director = session.Director;
            if (!arms || !flight || !arms.BindRig() || !arms.AreOriginalArmsResting || flight.IsFlying)
                throw new InvalidOperationException("Native original arm or grounded movement precondition unavailable.");
            async Task<bool> Wait(Func<bool> condition, float seconds)
            {
                float deadline = Time.realtimeSinceStartup + seconds;
                while (!condition() && Time.realtimeSinceStartup < deadline) await Task.Delay(25);
                return condition();
            }
            try
            {
                session.Probe("omega.fusion_atlas", "isolated ATLAS route owns a native child sequence", reply =>
                    (Field<Coroutine>(director, "fusionRoutine") != null, reply));
                if (!await Wait(() => arms.IsActive || Field<Coroutine>(director, "fusionRoutine") == null, 23) || !arms.IsActive)
                    throw new InvalidOperationException("ATLAS never reached a native original-hand motion window. " + session.Send("omega.fusion_status"));
                session.Probe("omega.fusion_status", "parent owns its active child and reports native operation", reply =>
                    (arms.IsActive && Has(reply, "ATLAS") && Has(reply, "ORIGINAL HAND"), reply));
                session.Probe("omega.fusion_cancel", "parent cancels its current native child", reply =>
                    (Field<Coroutine>(director, "fusionRoutine") == null && Has(reply, "CANCELLED:"), reply));
                if (!await Wait(() => arms.AreOriginalArmsResting && !arms.IsActive && !flight.IsFlying, 25))
                    throw new InvalidOperationException("Original hands did not verify rest after native cancellation. " + arms.LastError);
                session.Probe("omega.fusion_history", "cancellation retained and both original arms at verified rest", reply =>
                    (arms.AreOriginalArmsResting && Has(reply, "CANCELLED:"), reply));
            }
            finally { if (Field<Coroutine>(director, "fusionRoutine") != null) session.Send("omega.fusion_cancel"); }
        }
    }
}
#endif
