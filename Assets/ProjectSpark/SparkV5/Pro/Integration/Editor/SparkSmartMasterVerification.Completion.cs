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
        private const string CompletionFixture = "Editor/SparkSmartMasterVerification.Completion.cs";

        private static IEnumerable<Batch> CompletionBatches()
        {
            foreach (var batch in LiveReadoutBatches()) yield return batch;
            yield return new Batch("model-persistence", "GENESIS / INFINITY / TRANSCENDENCE local model storage", Mode.Manual, "isolated",
                "genesis_save genesis_load genesis_forget infinity_save infinity_library infinity_load infinity_clear trans_save trans_load trans_forget",
                VerifyModelPersistence, CompletionFixture);
            yield return new Batch("model-research", "TRANSCENDENCE quantitative research", Mode.Assisted, "isolated",
                "trans_design trans_research trans_mission", VerifyTransResearch, CompletionFixture);
            yield return new Batch("matrix-generator", "MATRIX comparison and GENERATOR import", Mode.Assisted, "visual",
                "matrix_plan matrix_holo matrix_cancel generator_matrix generator_status", VerifyMatrixGenerator,
                CompletionFixture, "SparkSuperAbilityDirector.Matrix.cs", GeneratorSource);
            yield return new Batch("prime-planner", "PRIME adaptive goals and dependencies", Mode.Assisted, "isolated",
                "prime_goal_diagnose prime_goal_experiment prime_add prime_remove prime_plan prime_status prime_recommend prime_history prime_forget",
                VerifyPrimePlanner, CompletionFixture, "SparkSuperAbilityDirector.Prime.cs");
            yield return new Batch("absolute-readback", "ABSOLUTE scheduler status and coordinated stop", Mode.Auto, "isolated",
                "absolute_status absolute_history absolute_recommend absolute_recover absolute_stop_all",
                VerifyAbsoluteReadback, CompletionFixture, AbsoluteSource, "SparkSuperAbilityDirector.Prime.cs");
            yield return new Batch("genesis-visualization", "GENESIS isolated circuit visualization", Mode.Auto, "visual",
                "genesis_holo genesis_multiverse genesis_demo", VerifyGenesisVisualizations, CompletionFixture);
        }

        private sealed class PreferenceScope : IDisposable
        {
            private readonly Dictionary<string, string> initial;
            internal PreferenceScope(params string[] keys) => initial = keys.ToDictionary(key => key,
                key => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null);

            public void Dispose()
            {
                foreach (var pair in initial)
                    if (pair.Value == null) PlayerPrefs.DeleteKey(pair.Key);
                    else PlayerPrefs.SetString(pair.Key, pair.Value);
                PlayerPrefs.Save();
            }
        }

        private static Task VerifyModelPersistence(Session session)
        {
            const string genesis = "ProjectSpark.TitanV10.Experiment";
            const string infinity = "ProjectSpark.TitanV11.ResearchLibrary";
            const string trans = "ProjectSpark.TitanV12.LastModel";
            using var preferences = new PreferenceScope(genesis, infinity, trans);
            PlayerPrefs.DeleteKey(infinity);
            var director = session.Director;
            session.Send("omega.genesis_divider", " 5 1000 1000");
            string divider = director.GenesisModelCommand;
            session.Probe("omega.genesis_save", "normalized current divider reaches the isolated experiment slot", reply =>
                (divider == "genesis divider 5 1000 1000" && PlayerPrefs.GetString(genesis) == divider, reply));
            session.Send("omega.genesis_parallel");
            session.Probe("omega.genesis_load", "persisted circuit reloads and yields 2.5 V, 2.5 mA", reply =>
                (director.GenesisModelCommand == divider && Has(reply, "output 2.5 V") && Has(reply, "source I 0.0025 A"), reply));
            session.Probe("omega.genesis_forget", "saved circuit removed while current in-memory experiment remains", reply =>
                (!PlayerPrefs.HasKey(genesis) && director.GenesisModelCommand == divider, reply));

            session.Send("omega.infinity_rc", " 5 1000 100 100");
            var baseline = Field<SparkInfinityModels.View>(director, "infinityLast");
            session.Probe("omega.infinity_save", "the actual RC transient parameters are recorded in the library", reply =>
                (baseline?.Kind == "rc" && PlayerPrefs.GetString(infinity) == baseline.Command, reply));
            session.Send("omega.infinity_save");
            session.Probe("omega.infinity_library", "duplicate save leaves one correctly ranked model without altering its samples", reply =>
                (PlayerPrefs.GetString(infinity) == baseline.Command && Has(reply, "1. " + baseline.Command) && !Has(reply, "2. ") &&
                    ReferenceEquals(baseline, Field<SparkInfinityModels.View>(director, "infinityLast")), reply));
            session.Send("omega.infinity_rl");
            session.Probe("omega.infinity_load", "load independently recalculates the original RC transient", reply =>
            {
                var loaded = Field<SparkInfinityModels.View>(director, "infinityLast");
                return (loaded?.Command == baseline.Command && !ReferenceEquals(loaded, baseline) &&
                    Near(loaded.V.Last(), 5 * (1 - Math.Exp(-1))), reply);
            });
            session.Probe("omega.infinity_clear", "library storage is removed while the restored model remains", reply =>
                (!PlayerPrefs.HasKey(infinity) && director.InfinityLastCommand == baseline.Command, reply));

            session.Send("omega.trans_dc", EqualDivider);
            var previous = Trans(session);
            session.Probe("omega.trans_save", "evaluated two-resistor divider round-trips through the local model slot", reply =>
                (previous?.Kind == "dc" && PlayerPrefs.GetString(trans) == previous.Command, reply));
            session.Send("omega.trans_ac");
            session.Probe("omega.trans_load", "an independent DC solve recreates the persisted divider", reply =>
                (Trans(session)?.Command == previous.Command && !ReferenceEquals(Trans(session), previous) && Near(Trans(session).A[0], 2.5), reply));
            session.Probe("omega.trans_forget", "the stored model is deleted and the active solve retained", reply =>
                (!PlayerPrefs.HasKey(trans) && Trans(session)?.Command == previous.Command, reply));
            return Task.CompletedTask;
        }

        private static async Task VerifyTransResearch(Session session)
        {
            session.Probe("omega.trans_design", "designed 1 kHz low-pass reaches half power and negative 45 degrees at cutoff", reply =>
            {
                var model = Trans(session);
                if (model?.Kind != "ac" || model.A.Length != 49) return (false, reply);
                var branches = model.Command.Split(' ');
                double resistance = double.Parse(branches.Single(term => term.StartsWith("r,", StringComparison.Ordinal)).Split(',')[3], CultureInfo.InvariantCulture);
                double capacitance = double.Parse(branches.Single(term => term.StartsWith("c,", StringComparison.Ordinal)).Split(',')[3], CultureInfo.InvariantCulture);
                double cutoff = 1 / (2 * Math.PI * resistance * capacitance * 1e-6);
                double ratio = Math.Pow(10, model.X[24]) / cutoff;
                return (Math.Abs(cutoff - 1000) < 50 && Near(model.A[24], -10 * Math.Log10(1 + ratio * ratio), .001) &&
                    Near(model.B[24], -Math.Atan(ratio) * 180 / Math.PI, .01), reply);
            }, " 1000");
            session.Send("omega.trans_dc", EqualDivider);
            var baseline = Trans(session);
            session.Probe("omega.trans_research", "the three first-resistor variants produce the independent equal-divider values", reply =>
                (ReferenceEquals(baseline, Trans(session)) && Has(reply, "3.33333") && Has(reply, "2.5") && Has(reply, "1.66667"), reply));
            await RequireCurrentEvaluation(session);
            session.Probe("omega.trans_mission", "mission context resolves the authored level and live evaluator totals without changing models", reply =>
                (ReferenceEquals(baseline, Trans(session)) && Has(reply, "Level " + session.Manager.ActiveLevel.LevelNumber) &&
                    Has(reply, "evaluator passed " + session.Manager.SatisfiedTargetCount), reply));
        }

        private static async Task VerifyMatrixGenerator(Session session)
        {
            var director = session.Director;
            var generator = new GeneratorFixture(session);
            Array Worlds() => Field<Array>(director, "matrixWorlds");
            try
            {
                session.Send("omega.matrix_clear");
                session.Send("omega.trans_dc", EqualDivider);
                session.Send("omega.matrix_import");
                session.Send("omega.matrix_fork");
                session.Send("omega.matrix_source", " 10");
                var worlds = Worlds().Cast<object>().ToArray();
                session.Probe("omega.matrix_plan", "planning keeps the two evaluated worlds and rendering owner intact", reply =>
                    (worlds.Count(item => item != null) == 2 && Worlds().Cast<object>().SequenceEqual(worlds) &&
                        !Field<GameObject>(director, "visual") && Has(reply, "holo"), reply));
                session.Probe("omega.matrix_holo", "comparison starts an owned visualization of both separate network solves", reply =>
                    (Field<Coroutine>(director, "effect") != null && Field<string>(director, "activeMode") == "matrix holo", reply));
                if (!await Until(() =>
                {
                    var visual = Field<GameObject>(director, "visual");
                    return visual && visual.name == "MATRIX isolated comparison" && visual.GetComponentsInChildren<LineRenderer>().Length >= 4;
                }, 5)) throw new InvalidOperationException("MATRIX did not project both model curves.");
                session.Probe("omega.matrix_cancel", "actual plot ownership released while evaluated worlds are retained", reply =>
                    (!Field<GameObject>(director, "visual") && Field<Coroutine>(director, "effect") == null &&
                        Worlds().Cast<object>().SequenceEqual(worlds), reply));
                var model = Field<SparkTranscendenceModels.Model>(Worlds().GetValue(1), "Model");
                session.Probe("omega.generator_matrix", "selected MATRIX model is imported as two validated generator branches", reply =>
                    (model != null && Near(model.A[0], 5) && generator.Branches?.Length == 2 &&
                        Field<string>(generator.Plan, "Command") == model.Command, reply));
                session.Send("omega.generator_auto");
                await generator.RequirePose(2);
                session.Probe("omega.generator_status", "status names the actual MATRIX projection and its two assembled visual pieces", reply =>
                    (generator.At(2) && Has(reply, "MATRIX world 2") && Has(reply, "GENERATOR ASSEMBLED") &&
                        Has(reply, model.Command), reply));
            }
            finally
            {
                generator.Clear();
                session.Send("omega.matrix_cancel");
                session.Send("omega.matrix_clear");
            }
        }

        private static async Task VerifyPrimePlanner(Session session)
        {
            SelectFixtureResistor(session);
            var director = session.Director;
            using var prefs = new PreferenceScope("ProjectSpark.TitanV28.Experience");
            director.KeepPrimeExperienceInSession = true;
            string[] Steps() => Field<IList>(Field<object>(director, "primePlan"), "Steps").Cast<object>().Select(step => step.ToString()).ToArray();
            IList History() => Field<IList>(Field<object>(director, "primeMemory"), "entries");
            try
            {
                session.Probe("omega.prime_goal_diagnose", "live selected target maps diagnosis to authoritative selected inspection", reply =>
                    (Steps().SequenceEqual(new[] { "Selected" }) && Has(reply, "[PENDING] Selected"), reply));
                session.Probe("omega.prime_goal_experiment", "experiment orders twin, variants and blueprint by dependencies", reply =>
                    (Steps().SequenceEqual(new[] { "Twin", "Variants", "Blueprint" }), reply));
                session.Send("omega.prime_clear");
                session.Send("omega.prime_add", " verify");
                if (Steps().Length != 0) throw new InvalidOperationException("Planner accepted verification without a design prerequisite.");
                session.Probe("omega.prime_add", "valid typed design appended to blank plan", reply =>
                    (Steps().SequenceEqual(new[] { "Design" }), reply), " design");
                session.Probe("omega.prime_remove", "removes exactly the last typed step", reply => (Steps().Length == 0, reply));
                session.Send("omega.prime_goal_diagnose");
                session.Probe("omega.prime_plan", "plan reports the real queued target inspection while still idle", reply =>
                    (Steps().SequenceEqual(new[] { "Selected" }) && Has(reply, "0/1") && !Field<bool>(director, "PrimeBusy"), reply));
                await RequireCurrentEvaluation(session);
                int startRevision = session.Manager.ElectricalSolver.CompletedSolveRevision;
                session.Send("omega.prime_run");
                if (!await Until(() => !Field<bool>(director, "PrimeBusy") && Field<string>(director, "primeOutcome") == "completed", 8))
                    throw new InvalidOperationException("Selected diagnosis did not complete a native-evidence read: " + session.Send("omega.prime_status"));
                var stageEvidence = Field<IList>(director, "primeEvidence").Cast<string>().Single();
                session.Probe("omega.prime_status", "diagnosis completes on the current authoritative solve revision", reply =>
                {
                    int revision = session.Manager.ElectricalSolver.CompletedSolveRevision;
                    return (Field<int>(director, "primeIndex") == 1 && Has(reply, "1/1") && Has(reply, "[DONE] Selected") &&
                        session.Manager.HasCurrentElectricalEvaluation && revision >= startRevision &&
                        Has(stageEvidence, $"Selected (native solve {revision})"), $"{reply}\n{stageEvidence}");
                });
                await RequireCurrentEvaluation(session);
                session.Probe("omega.prime_recommend", "selected context and real completed history select the current advisory route", reply =>
                    (History()?.Count > 0 && Has(reply, "Suggested goal: diagnose selected") && Has(reply, "Historical completed plans"), reply));
                session.Probe("omega.prime_history", "recorded completion includes the executed stage count", reply =>
                    (History().Cast<object>().Any(entry => Field<string>(entry, "outcome") == "completed" &&
                        Field<int>(entry, "completed") == 1) && Has(reply, "selected | completed 1/1"), reply));
                session.Probe("omega.prime_forget", "history only is cleared while current evidence is retained", reply =>
                    (History().Count == 0 && Field<int>(director, "primeIndex") == 1, reply));
            }
            finally
            {
                session.Send("omega.prime_cancel");
                session.Send("omega.prime_clear");
                director.KeepPrimeExperienceInSession = false;
            }
        }

        private static async Task VerifyAbsoluteReadback(Session session)
        {
            SelectFixtureResistor(session);
            var director = session.Director;
            var fixture = new AbsoluteFixture(session);
            director.KeepPrimeExperienceInSession = true;
            try
            {
                fixture.Add("2 demonstrate");
                session.Probe("omega.absolute_status", "status tracks exact queue count and native idle boundary", reply =>
                    (fixture.Queue.Count == 1 && !fixture.Busy && Has(reply, "Q 1") && Has(reply, "Native busy: False"), reply));
                session.Send("omega.absolute_next");
                if (!await fixture.Complete(1)) throw new InvalidOperationException("Readback fixture did not complete the typed demonstration.");
                session.Probe("omega.absolute_history", "history includes the exact executed PRIORITY 2 stage record", reply =>
                    (fixture.History.Any(item => Has(item, "Completed P2 demonstrate | 4 verified PRIME stages.")) &&
                        Has(reply, "Completed P2 demonstrate | 4 verified PRIME stages."), reply));
                await RequireCurrentEvaluation(session);
                session.Probe("omega.absolute_recommend", "recommendation delegates to selected-context PRIME with queue unchanged", reply =>
                    (fixture.Queue.Count == 0 && fixture.Done == 1 && Has(reply, "Suggested goal: diagnose selected"), reply));
                var arms = Field<SparkTelescopicArms>(director, "arms");
                session.Probe("omega.absolute_recover", "recovery reflects the original arm rest readback without moving it", reply =>
                    (arms && !arms.IsActive && Has(reply, "Original arms resting: " + arms.AreOriginalArmsResting) && !fixture.Busy, reply));
                fixture.Add("2 demonstrate");
                session.Send("omega.absolute_next");
                if (!await Until(() => fixture.Child >= 0 && fixture.Busy, 4))
                    throw new InvalidOperationException("No owned child to exercise coordinated stop.");
                session.Probe("omega.absolute_stop_all", "global OMEGA stop clears the active owned scheduler and disables automation", reply =>
                    (!fixture.Busy && fixture.Queue.Count == 0 && !Field<bool>(director, "automatic") &&
                        !Field<bool>(director, "assisted") && !Field<bool>(director, "PrimeBusy"), reply));
            }
            finally
            {
                fixture.Clean();
                director.KeepPrimeExperienceInSession = false;
            }
        }

        private static async Task VerifyGenesisVisualizations(Session session)
        {
            var director = session.Director;
            session.Send("omega.genesis_divider", " 5 1000 1000");
            var baseline = director.GenesisModelCommand;
            foreach (var (kind, panels) in new[] { ("holo", 1), ("multiverse", 3), ("demo", 1) })
            {
                try
                {
                    session.Probe("omega.genesis_" + kind, "projection owns the isolated model with its source parameters preserved", reply =>
                        (Field<string>(director, "activeMode") == "genesis " + kind && director.GenesisModelCommand == baseline, reply));
                    if (!await Until(() =>
                    {
                        var visual = Field<GameObject>(director, "visual");
                        return visual && visual.transform.childCount == panels && visual.GetComponentsInChildren<LineRenderer>().Length >= panels;
                    }, 5)) throw new InvalidOperationException("GENESIS did not render " + panels + " isolated circuit panel(s).");
                    if (kind == "demo" && !await Until(() => Field<string>(director, "stage") == "DEMO 2/3", 8))
                        throw new InvalidOperationException("GENESIS demonstration did not advance to its second voltage scenario.");
                }
                finally { session.Send("omega.cancel"); }
                if (Field<GameObject>(director, "visual") || director.GenesisModelCommand != baseline)
                    throw new InvalidOperationException("GENESIS projection did not release its visual owner and preserve the experiment.");
            }
        }
    }
}
#endif
