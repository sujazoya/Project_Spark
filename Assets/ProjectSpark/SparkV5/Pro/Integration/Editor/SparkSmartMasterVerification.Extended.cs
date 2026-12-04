#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using Mode = ProjectSpark.SparkV5.Pro.SparkEngineeringControlHub.OperatingMode;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static partial class SparkSmartMasterVerification
    {
        private const string Extended = "Editor/SparkSmartMasterVerification.Extended.cs";

        private static IEnumerable<Batch> AdditionalBatches()
        {
            foreach (var batch in WorkspaceBatches()) yield return batch;
            foreach (var batch in ObservationBatches()) yield return batch;
            foreach (var batch in DesignBatches()) yield return batch;
            foreach (var batch in CoordinationBatches()) yield return batch;
            foreach (var batch in CompletionBatches()) yield return batch;
            foreach (var batch in ApplicationBatches()) yield return batch;
            foreach (var batch in InspectionBatches()) yield return batch;
            foreach (var batch in WorkbenchBatches()) yield return batch;
            foreach (var batch in RemainingReadoutBatches()) yield return batch;
            foreach (var batch in RecoveredBodyBatches()) yield return batch;
            foreach (var batch in RecoveredSessionBatches()) yield return batch;
            yield return new Batch("infinity-models", "SparkInfinityModels", Mode.Manual, "isolated",
                "infinity_rc infinity_rcdecay infinity_rl infinity_rldecay infinity_diode infinity_led infinity_bjt infinity_research infinity_network",
                VerifyInfinityModels, Extended);
            yield return new Batch("genesis-network", "SparkSuperAbilityDirector.GENESIS", Mode.Manual, "isolated",
                "genesis_series genesis_parallel genesis_bridge genesis_design genesis_sweep genesis_history genesis_clear",
                VerifyGenesisNetworks, Extended);
            yield return new Batch("titan-sequence", "SparkSuperAbilityDirector.TITAN", Mode.Assisted, "visual",
                "queue_scan queue_swarm queue_investigate queue_status queue_run queue_clear", VerifyTitanQueue, Extended);
            yield return new Batch("teacher-session", "SparkCortex / SparkProTeacher / SparkProHologram", Mode.Manual, "teaching",
                "teach.lesson teach.lesson.pause teach.lesson.resume teach.answer teach.lesson.next teach.lesson.stop teach.model teach.model.close",
                VerifyTeacherSession, Extended, "SparkCortex.cs", "SparkProTeacher.cs", "Assets/ProjectSpark/SparkV5/Pro/Runtime/SparkProHologram.cs");
            yield return new Batch("recovery-ownership", "Unified Supervisor / existing native review owners", Mode.Assisted, "preview",
                "workflow_construct workflow_status workflow_next recovery_status recovery_inspect recovery_construct",
                VerifyRecoveryOwnership, Extended, "SparkSuperAbilityDirector.Supervisor.cs", "SparkSuperAbilityDirector.Warp.cs");
        }

        private static Task VerifyInfinityModels(Session session)
        {
            SparkInfinityModels.View Current() => Field<SparkInfinityModels.View>(session.Director, "infinityLast");
            double decay = Math.Exp(-1);
            var cases = new (string id, string inputs, double voltage, double current)[]
            {
                ("rc", "5 1000 100 100", 5 * (1 - decay), .005 * decay),
                ("rcdecay", "5 1000 100 100", 5 * decay, -.005 * decay),
                ("rl", "5 100 100 1", 5 * decay, .05 * (1 - decay)),
                ("rldecay", "5 100 100 1", -5 * decay, .05 * decay),
                ("diode", "5 330 .7 1", .7 + 4.3 / 331, 4.3 / 331),
                ("led", "5 330 2 1", 2 + 3.0 / 331, 3.0 / 331),
                ("bjt", "5 1000 10000 100 5", .2, .0048),
            };
            foreach (var test in cases)
                session.Probe("omega.infinity_" + test.id, "analytic final voltage, current and series-resistor power", reply =>
                {
                    var view = Current();
                    if (view?.Kind != test.id || view.X.Length != 121) return (false, reply);
                    double voltage = view.V.Last(), current = view.I.Last(), power = view.P.Last();
                    return (Near(voltage, test.voltage) && Near(current, test.current) && Near(power, current * current * view.Parameters[1]),
                        FormattableString.Invariant($"{voltage:G9} V, {current:G9} A, {power:G9} W"));
                }, " " + test.inputs);

            var baseline = Current();
            session.Probe("omega.infinity_research", "three independently checked BJT load variations preserve the baseline", reply =>
            {
                var voltage = Regex.Matches(reply, @"end ([\d.]+) V").Cast<Match>()
                    .Select(match => double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)).ToArray();
                return (ReferenceEquals(Current(), baseline) && voltage.Length == 3 && voltage.All(value => Near(value, .2)), reply);
            });
            session.Probe("omega.infinity_network", "native parser creates a closed isolated three-node divider", reply =>
            {
                var model = Current();
                return (model?.Kind == "network" && model.X.SequenceEqual(new[] { 0.0, 1.0, 2.0 }) && Near(model.V[2], 2.9375), model?.Detail ?? reply);
            }, " 5 1,2,330 2,0,470");
            var network = Current();
            session.Send("omega.infinity_network", " 5 2,3,200");
            if (!ReferenceEquals(network, Current())) throw new InvalidOperationException("A floating subnet replaced the valid model.");
            return Task.CompletedTask;
        }

        private static Task VerifyGenesisNetworks(Session session)
        {
            var director = session.Director;
            if (!string.IsNullOrEmpty(director.GenesisModelCommand)) session.Send("omega.genesis_clear");
            var cases = new (string id, string inputs, double output, double current)[]
            {
                ("series", "5 1000 1000", 2.5, .0025),
                ("parallel", "5 1000 1000", 5, .01),
                ("bridge", "5 1000 3000 1000 1000", 1.25, .00375),
            };
            foreach (var test in cases)
                session.Probe("omega.genesis_" + test.id, "isolated solve matches independently computed voltage, current and power", reply =>
                {
                    string current = director.GenesisModelCommand;
                    bool solved = director.GenesisPreview(current, out var view, out _);
                    return (current == "genesis " + test.id + " " + test.inputs && solved && Near(view.Output, test.output) &&
                        Near(view.Current, test.current) && Near(view.Power, 5 * test.current), solved ? view.Detail : reply);
                }, " " + test.inputs);
            session.Probe("omega.genesis_design", "preferred-value resistor selection meets the 5 V to 2.5 V request", reply =>
            {
                bool solved = director.GenesisPreview(director.GenesisModelCommand, out var view, out _);
                return (solved && view.Kind == "divider" && view.Parameters[1] == view.Parameters[2] && Near(view.Output, 2.5), director.GenesisModelCommand);
            }, " 5 2.5");
            string design = director.GenesisModelCommand;
            var journal = Field<Queue<string>>(director, "genesisJournal");
            session.Probe("omega.genesis_sweep", "six analytical voltage sweep rows without replacing the current model", reply =>
            {
                var columns = Regex.Matches(reply, @"(?m)^([\d.]+) V \| ([\d.]+) V \|").Cast<Match>().ToArray();
                bool expected = columns.Length == 6 && columns.Select((match, i) =>
                    Near(double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), i) &&
                    Near(double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture), i / 2.0)).All(value => value);
                return (expected && director.GenesisModelCommand == design, reply);
            });
            session.Probe("omega.genesis_history", "actual numerical history retains its four workspace results", reply =>
                (journal.Count == 4 && journal.All(entry => Has(reply, entry)), $"{journal.Count} matching isolated summaries"));
            session.Probe("omega.genesis_clear", "session history and current model both cleared", _ =>
                (journal.Count == 0 && string.IsNullOrEmpty(director.GenesisModelCommand), $"history {journal.Count}"));
            return Task.CompletedTask;
        }

        private static async Task<bool> Until(Func<bool> predicate, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!predicate() && Time.realtimeSinceStartup < deadline) await Task.Delay(25);
            return predicate();
        }

        private static async Task VerifyTitanQueue(Session session)
        {
            var director = session.Director;
            var jobs = Field<Queue<string>>(director, "jobs");
            Coroutine Runner() => Field<Coroutine>(director, "queueRunner");
            Coroutine Effect() => Field<Coroutine>(director, "effect");
            try
            {
                foreach (var entry in new[] { "scan", "swarm", "investigate" })
                {
                    int before = jobs.Count;
                    session.Probe("omega.queue_" + entry, "one distinct inspection added to the real queue", reply =>
                        (jobs.Count == before + 1 && jobs.Distinct().Count() == jobs.Count, string.Join(", ", jobs) + " " + reply));
                }
                var queued = jobs.ToArray();
                session.Probe("omega.queue_status", "queue status preserves order and reports every stored job", reply =>
                    (jobs.SequenceEqual(queued) && Has(reply, string.Join(" > ", queued)), string.Join(" > ", queued)));
                session.Probe("omega.queue_run", "real inspection coroutine acquired the queue", reply =>
                    (Runner() != null && Field<int>(director, "queueTotal") == queued.Length, reply));
                if (!await Until(() => Field<GameObject>(director, "visual") != null && Effect() != null, 8))
                    throw new InvalidOperationException("TITAN did not create an active inspection projection.");
                session.Probe("omega.queue_clear", "active visual and pending jobs are cancelled", _ =>
                    (Runner() == null && Effect() == null && jobs.Count == 0, $"remaining {jobs.Count}; visual running={Effect() != null}"));
            }
            finally { if (Runner() != null || jobs.Count > 0) session.Send("omega.queue_clear"); }
        }

        private static Task VerifyTeacherSession(Session session)
        {
            var cortex = Field<SparkCortex>(session.Executive, "cortex");
            var teacher = Field<SparkProTeacher>(cortex, "teacher");
            var hologram = session.Executive.Hologram;
            object Lesson() => Field<object>(teacher, "active");
            string Step() => Field<object>(teacher, "step")?.ToString();
            try
            {
                session.Probe("teach.lesson", "authored ungraded Level 21 guide opens at its baseline", _ =>
                    (teacher.HasSession && Field<bool>(Lesson(), "GuidedOnly") && Step() == "Baseline", teacher.Active), "level 21");
                var lesson = Lesson();
                session.Probe("teach.lesson.pause", "same lesson pauses at the baseline", _ =>
                    (ReferenceEquals(Lesson(), lesson) && !teacher.AcceptsResponse && Field<bool>(teacher, "paused"), teacher.Active));
                session.Probe("teach.lesson.resume", "same lesson resumes its existing baseline without recording a grade", _ =>
                    (ReferenceEquals(Lesson(), lesson) && teacher.AcceptsResponse && Step() == "Baseline", teacher.Active));
                session.Probe("teach.answer", "ungraded answer advances the same guide exactly one step", _ =>
                    (ReferenceEquals(Lesson(), lesson) && Step() == "Prediction", teacher.Active), "the capacitor stores charge");
                session.Send("teach.answer", "the voltage will change when the switch is closed");
                session.Probe("teach.lesson.next", "discussion advances to the same guide's practice stage", _ =>
                    (ReferenceEquals(Lesson(), lesson) && Step() == "Practice", teacher.Active));
                session.Probe("teach.lesson.stop", "teacher session closes", reply => (!teacher.HasSession, reply));
                session.Probe("teach.model", "authored resistor projection creates visible mesh renderers", reply =>
                {
                    var visual = Field<Transform>(hologram, "displayed");
                    return (hologram && hologram.CurrentId == "resistor" && visual && visual.GetComponentsInChildren<MeshRenderer>().Length > 0, reply);
                }, "resistor");
                session.Probe("teach.model.close", "hologram clears its model and projection ownership", _ =>
                    (hologram && hologram.CurrentId.Length == 0 && !Field<Transform>(hologram, "displayed"), "projection cleared"));
            }
            finally
            {
                if (teacher.HasSession) teacher.Cancel();
                if (hologram && hologram.CurrentId.Length > 0) session.Send("teach.model.close");
            }
            return Task.CompletedTask;
        }

        private static async Task VerifyRecoveryOwnership(Session session)
        {
            var director = session.Director;
            var flight = session.Executive.GetComponent<SparkV5FlightController>();
            var arms = session.Executive.GetComponent<SparkTelescopicArms>();
            object Workflow() => Field<object>(director, "intelligenceWorkflow");
            if (!await Until(() => arms.BindRig() && arms.AreOriginalArmsResting && session.Manager.HasCurrentElectricalEvaluation, 9))
                throw new InvalidOperationException("Recovery fixture needs resting original hands and fresh gameplay data.");
            try
            {
                session.Probe("omega.workflow_construct", "authored construction intent creates a scoped plan without execution", reply =>
                    (Field<string>(Workflow(), "Goal") == "construct", reply));
                var plan = Workflow();
                session.Probe("omega.workflow_status", "same authored plan and stage remain current", reply =>
                    (ReferenceEquals(Workflow(), plan) && Field<object>(plan, "Diagnosis") == null && Has(reply, "CONSTRUCT"), reply));
                session.Probe("omega.workflow_next", "next stage stores a new authoritative PHOENIX diagnostic on that plan", reply =>
                    (ReferenceEquals(Workflow(), plan) && Field<object>(plan, "Diagnosis") != null, reply));
                session.Send("omega.workflow_clear");
                session.Send("omega.warp_preview");
                var review = Field<object>(director, "warpPlan");
                int ticket = flight.WarpTicket;
                if (review == null) throw new InvalidOperationException("Native WARP review is unavailable for the ownership fixture.");
                foreach (var command in new[] { "status", "inspect", "construct" })
                    session.Probe("omega.recovery_" + command, "pending native review takes priority and is preserved without movement", reply =>
                        (Has(reply, "NATIVE_REVIEW_PENDING") && ReferenceEquals(review, Field<object>(director, "warpPlan")) &&
                            flight.WarpTicket == ticket && !flight.IsFlying && Workflow() == null, reply));
                session.Send("omega.warp_clear");
                var released = session.Send("omega.recovery_inspect");
                if (Has(released, "NATIVE_REVIEW_PENDING") || Field<object>(director, "warpPlan") != null || Workflow() != null)
                    throw new InvalidOperationException("Recovery still reported a review after its owner cleared it.");
                string policy = session.Send("omega.recovery_self_test");
                if (!Has(policy, "16384/16384")) throw new InvalidOperationException(policy);
            }
            finally
            {
                session.Send("omega.warp_clear");
                session.Send("omega.workflow_clear");
            }
        }
    }
}
#endif
