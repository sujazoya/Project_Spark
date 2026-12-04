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
        private const string DesignFixture = "Editor/SparkSmartMasterVerification.Design.cs";
        private const string CreatorSource = "SparkSuperAbilityDirector.Creator.cs";
        private const string GeneratorSource = "SparkSuperAbilityDirector.Generator.cs";

        private static IEnumerable<Batch> DesignBatches()
        {
            yield return new Batch("creator-design", "CREATOR isolated circuit design", Mode.Manual, "isolated",
                "creator_divider creator_led creator_lowpass creator_highpass creator_compare creator_pick1 creator_pick2 creator_pick3 creator_verify creator_report creator_inventory creator_transfer creator_save creator_clear creator_load creator_forget",
                VerifyCreator, DesignFixture, CreatorSource);
            yield return new Batch("creator-auto", "CREATOR ranked model search", Mode.Auto, "isolated", "creator_auto",
                VerifyCreatorAuto, DesignFixture, CreatorSource);
            yield return new Batch("generator-projection", "GENERATOR hologram assembly", Mode.Assisted, "visual",
                "generator_plan generator_capture generator_import generator_demo generator_manifest generator_pause generator_resume generator_next generator_back generator_assemble generator_disassemble generator_report generator_cancel generator_clear",
                VerifyGenerator, DesignFixture, CreatorSource, GeneratorSource);
            yield return new Batch("generator-auto", "GENERATOR automatic hologram assembly", Mode.Auto, "visual",
                "generator_auto", VerifyGeneratorAuto, DesignFixture, GeneratorSource);
        }

        private static SparkCreatorDesign.Design CreatorDesign(Session session) => Field<SparkCreatorDesign.Design>(session.Director, "creatorDesign");
        private static int CreatorRank(Session session) => Field<int>(session.Director, "creatorChoice");

        private static bool ValidCandidate(SparkCreatorDesign.Candidate candidate)
        {
            double expected;
            switch (candidate.Kind)
            {
                case "divider":
                    expected = 5 / (1 + candidate.R1 / candidate.R2 + candidate.R1 / 10000);
                    if (candidate.Current > .020 || candidate.Power > .125) return false;
                    break;
                case "led":
                    expected = 3000 / (candidate.R1 + 1);
                    if (candidate.Current > .020 || candidate.Power > .125) return false;
                    break;
                default:
                    string capacitor = candidate.Command.Split(' ').Single(term => term.StartsWith("c,", StringComparison.Ordinal));
                    double microfarads = double.Parse(capacitor.Split(',')[3], CultureInfo.InvariantCulture);
                    expected = 1 / (2 * Math.PI * candidate.R1 * microfarads * 1e-6);
                    break;
            }
            return Near(candidate.Actual, expected) && Near(candidate.Error, Math.Abs(expected - candidate.Target) / candidate.Target);
        }

        private static Task VerifyCreator(Session session)
        {
            const string storage = "ProjectSpark.TitanV17.Design";
            bool hadSaved = PlayerPrefs.HasKey(storage);
            string saved = PlayerPrefs.GetString(storage, "");
            try
            {
                foreach (string kind in new[] { "divider", "led", "lowpass", "highpass" })
                    session.Probe("omega.creator_" + kind, "ranked candidates independently satisfy the requested circuit formula", reply =>
                    {
                        var model = CreatorDesign(session);
                        return (model?.Kind == kind && model.Options.Count == 3 && model.Feasible >= 3 && CreatorRank(session) == -1 &&
                            model.Options.All(ValidCandidate) && model.Options[0].Error <= model.Options[1].Error &&
                            model.Options[1].Error <= model.Options[2].Error, reply);
                    });
                session.Send("omega.creator_divider");
                var design = CreatorDesign(session);
                var circuitModel = Field<SparkTranscendenceModels.Model>(session.Director, "transLast");
                session.Probe("omega.creator_compare", "comparison contains all current candidates and preserves the unselected state", reply =>
                    (ReferenceEquals(design, CreatorDesign(session)) && CreatorRank(session) == -1 &&
                        design.Options.All(option => Has(reply, option.Parts)), reply));
                for (int i = 0; i < 3; i++)
                {
                    int expected = i;
                    session.Probe("omega.creator_pick" + (i + 1), "selected rank names the corresponding evaluated candidate", reply =>
                        (ReferenceEquals(design, CreatorDesign(session)) && CreatorRank(session) == expected &&
                            Has(reply, design.Options[expected].Parts), reply));
                }
                var choice = design.Options[2];
                session.Probe("omega.creator_verify", "formula and independent isolated network solve agree for the selected candidate", reply =>
                    (ValidCandidate(choice) && Has(reply, "agreement PASS") && ReferenceEquals(circuitModel,
                        Field<SparkTranscendenceModels.Model>(session.Director, "transLast")), reply));
                session.Probe("omega.creator_report", "reported command belongs to the selected candidate", reply =>
                    (CreatorRank(session) == 2 && Has(reply, choice.Command), reply));
                var resistors = session.Manager.LayoutLoader.ActiveLayout.GetComponentsInChildren<SparkResistor>();
                int Count(double ohms) => resistors.Count(part => part.ElectricalEnabled && Near(part.ResistanceOhms, ohms));
                session.Probe("omega.creator_inventory", "ratings are counted from the loaded level's enabled resistors", reply =>
                    (Has(reply, $"R1 {Count(choice.R1)}; R2 {Count(choice.R2)}") && CreatorRank(session) == 2, reply));
                session.Probe("omega.creator_transfer", "selected candidate becomes the isolated TRANS model with independent voltage and current", reply =>
                {
                    var model = Field<SparkTranscendenceModels.Model>(session.Director, "transLast");
                    return (model?.Command == choice.Command && Near(model.A[0], choice.Actual) && Near(model.B[0], choice.Current), reply);
                });
                session.Probe("omega.creator_save", "exact request and selected rank stored in the dedicated design slot", _ =>
                    (PlayerPrefs.GetString(storage, "") == "3\n" + design.Request, design.Request));
                session.Probe("omega.creator_clear", "in-memory model cleared while the exact saved request remains", reply =>
                    (CreatorDesign(session) == null && CreatorRank(session) == -1 && PlayerPrefs.GetString(storage, "") == "3\n" + design.Request, reply));
                session.Probe("omega.creator_load", "saved rank restores and recalculates the same equivalent circuit", reply =>
                    (CreatorRank(session) == 2 && CreatorDesign(session)?.Options[2].Command == choice.Command, reply));
                session.Probe("omega.creator_forget", "dedicated slot deleted and current evaluated model retained", reply =>
                    (!PlayerPrefs.HasKey(storage) && CreatorRank(session) == 2 && CreatorDesign(session)?.Options[2].Command == choice.Command, reply));
            }
            finally
            {
                if (hadSaved) PlayerPrefs.SetString(storage, saved);
                else PlayerPrefs.DeleteKey(storage);
                PlayerPrefs.Save();
                session.Send("omega.creator_clear");
            }
            return Task.CompletedTask;
        }

        private static Task VerifyCreatorAuto(Session session)
        {
            try
            {
                session.Probe("omega.creator_auto", "top ranked viable circuit selected, recalculated and checked automatically", reply =>
                {
                    var evaluated = CreatorDesign(session);
                    return (CreatorRank(session) == 0 && evaluated?.Kind == "divider" && evaluated.Options.All(ValidCandidate) &&
                        evaluated.Options[0].Error <= evaluated.Options[1].Error && Has(reply, "verified against TRANSCENDENCE"), reply);
                });
            }
            finally { session.Send("omega.creator_clear"); }
            return Task.CompletedTask;
        }

        private sealed class GeneratorFixture
        {
            private readonly Session session;
            private SparkSuperAbilityDirector Director => session.Director;
            internal GeneratorFixture(Session session) => this.session = session;
            internal object Plan => Field<object>(Director, "generatorPlan");
            internal IList Parts => Field<IList>(Director, "generatorParts");
            internal GameObject Visual => Field<GameObject>(Director, "visual");
            internal float Phase => Field<float>(Director, "generatorPhase");
            internal int Goal => Field<int>(Director, "generatorGoal");
            internal bool Paused => Field<bool>(Director, "generatorPaused");
            internal Array Branches => Field<Array>(Plan, "Branches");
            internal bool At(int phase) => Visual && Parts.Count > 0 && Mathf.Abs(Phase - phase) < .001f &&
                Parts.Cast<object>().Select((item, i) =>
                    Vector3.Distance(Field<Transform>(item, "Node").localPosition, Field<Vector3>(item, "Home") +
                        (i < phase ? Vector3.zero : Field<Vector3>(item, "Offset"))) < .001f).All(result => result);

            internal async Task RequirePose(int phase)
            {
                if (!await Until(() => At(phase), 8))
                    throw new InvalidOperationException($"GENERATOR goal {phase} did not reach the visual pose. Phase {Phase:F2}, goal {Goal}.");
            }

            internal void Clear()
            {
                session.Send("omega.generator_cancel");
                session.Send("omega.generator_clear");
            }
        }

        private static async Task VerifyGenerator(Session session)
        {
            var generator = new GeneratorFixture(session);
            var source = session.Executive.ActiveSelectionController.SelectedObject;
            var sourcePosition = source.transform.position;
            var priorBlueprint = generator.Plan;
            try
            {
                session.Probe("omega.generator_plan", "preview preserves the prior blueprint and creates no projection", reply =>
                    (ReferenceEquals(generator.Plan, priorBlueprint) && !generator.Visual && generator.Parts.Count == 0 &&
                        Has(reply, "holographic only"), reply));
                session.Probe("omega.generator_capture", "snapshot holds actual static mesh assets for the selected authored component", reply =>
                {
                    var pieces = Field<Array>(generator.Plan, "Pieces");
                    var sourceMeshes = source.GetComponentsInChildren<MeshFilter>().Select(part => part.sharedMesh).ToHashSet();
                    return (Field<Transform>(generator.Plan, "Source") == source.transform && pieces.Length > 0 &&
                        pieces.Cast<object>().All(piece => sourceMeshes.Contains(Field<Mesh>(piece, "Mesh"))) && !generator.Visual, reply);
                });
                session.Send("omega.creator_auto");
                session.Send("omega.creator_transfer");
                var trans = Field<SparkTranscendenceModels.Model>(session.Director, "transLast");
                session.Probe("omega.generator_import", "imported current TRANS divider retains all three validated branches", reply =>
                    (trans != null && Field<string>(generator.Plan, "Command") == trans.Command && generator.Branches.Length == 3 && !generator.Visual, reply));
                session.Probe("omega.generator_demo", "demonstration is a two-resistor isolated divider blueprint", reply =>
                    (generator.Branches.Length == 2 && generator.Branches.Cast<object>().All(branch => Field<string>(branch, "Kind") == "r"), reply));
                session.Probe("omega.generator_manifest", "starts the exploded visual projection for the existing blueprint", reply =>
                    (generator.Goal == 0 && Field<Coroutine>(session.Director, "effect") != null, reply));
                await generator.RequirePose(0);
                if (generator.Parts.Count != 2 || generator.Visual.GetComponentsInChildren<Collider>().Length != 0)
                    throw new InvalidOperationException("Manifest did not create exactly two nonphysical branch transforms.");
                session.Probe("omega.generator_pause", "pause holds the actual projection pose", reply => (generator.Paused && generator.At(0), reply));
                session.Probe("omega.generator_resume", "existing projection resumes with the same plan and pieces", reply =>
                    (!generator.Paused && generator.At(0) && generator.Parts.Count == 2, reply));
                foreach (var (command, phase) in new[] { ("next", 1), ("back", 0), ("assemble", 2), ("disassemble", 0) })
                {
                    session.Probe("omega.generator_" + command, "current projection accepts the exact requested phase", reply =>
                        (generator.Goal == phase && source.transform.position == sourcePosition, reply));
                    await generator.RequirePose(phase);
                }
                session.Probe("omega.generator_report", "report is bound to the live projection's actual phase and branch count", reply =>
                    (generator.At(0) && Has(reply, "Phase 0.00/2") && Has(reply, Field<string>(generator.Plan, "Command")), reply));
                session.Probe("omega.generator_cancel", "projection ownership and visual pieces are released while blueprint is retained", reply =>
                    (!generator.Visual && generator.Parts.Count == 0 && generator.Plan != null, reply));
                session.Probe("omega.generator_clear", "blueprint memory clears after projection cancellation", reply =>
                    (generator.Plan == null && !generator.Visual && source.transform.position == sourcePosition, reply));
            }
            finally
            {
                generator.Clear();
                session.Send("omega.creator_clear");
            }
        }

        private static async Task VerifyGeneratorAuto(Session session)
        {
            var generator = new GeneratorFixture(session);
            try
            {
                session.Send("omega.generator_demo");
                session.Probe("omega.generator_auto", "automatic projection requests the full authored visual phase", reply =>
                    (generator.Goal == 2 && Field<Coroutine>(session.Director, "effect") != null, reply));
                await generator.RequirePose(2);
                if (generator.Visual.GetComponentsInChildren<Collider>().Length != 0)
                    throw new InvalidOperationException("Automatic projection created physical colliders.");
            }
            finally { generator.Clear(); }
        }
    }
}
#endif
