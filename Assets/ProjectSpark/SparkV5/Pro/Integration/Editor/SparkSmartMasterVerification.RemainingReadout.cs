#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ProjectSpark.AI;
using ProjectSpark.Gameplay;
using UnityEngine;
using Mode = ProjectSpark.SparkV5.Pro.SparkEngineeringControlHub.OperatingMode;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static partial class SparkSmartMasterVerification
    {
        private const string RemainingReadout = "Editor/SparkSmartMasterVerification.RemainingReadout.cs";

        private static IEnumerable<Batch> RemainingReadoutBatches()
        {
            yield return new Batch("workbench-sources", "Live equipment and learner knowledge grounding", Mode.Manual, "read-only",
                "work.tool work.inventory teach.definition", VerifyWorkbenchSources,
                RemainingReadout, Gameplay + "AI/SparkAIWorld.cs");
            yield return new Batch("terminal-beacons", "Authored terminal polarity guidance", Mode.Assisted, "visual",
                "work.positive work.negative", VerifyTerminalBeacons, RemainingReadout,
                "SparkLabTeachingDirector.cs", "SparkLabBeaconVisual.cs", "SparkLabFocusIntent.cs");
            yield return new Batch("echo-playback", "OMEGA replay of recorded world poses", Mode.Manual, "visual",
                "echo", VerifyEcho, RemainingReadout);
            yield return new Batch("fusion-readback", "FUSION completed workflow state and history", Mode.Auto, "read-only",
                "fusion_status fusion_history", VerifyFusionReadback, RemainingReadout, FusionSource, CreatorSource);
        }

        private static Task VerifyWorkbenchSources(Session session)
        {
            var world = Field<object>(session.Executive, "world");
            var liveTools = UnityEngine.Object.FindObjectsByType<SparkGameplayController>(FindObjectsSortMode.None)
                .Single(gameplay => gameplay.isActiveAndEnabled).ToolController;
            var previous = liveTools.ActiveToolType;
            if (!liveTools.TrySetTool(SparkToolType.Inspect, out var reason))
                throw new InvalidOperationException("Could not activate the native inspection tool: " + reason);
            try
            {
                session.Probe("work.tool", "reports the independently switched native inspection tool from the current world snapshot", reply =>
                {
                    var player = Field<object>(Field<object>(world, "CurrentSnapshot"), "Player");
                    string tool = Field<string>(player, "ActiveTool");
                    return (liveTools.ActiveToolType == SparkToolType.Inspect && tool == liveTools.ActiveToolType.ToString() &&
                        reply == "Active tool: " + tool, reply);
                });
            }
            finally { liveTools.TrySetTool(previous, out _); }
            var economy = SparkEconomyService.Instance;
            if (!economy || !economy.Catalog) throw new InvalidOperationException("Bound player economy and inventory are unavailable.");
            session.Probe("work.inventory", "reflects the independently read counts from the actual purchased-component inventory", reply =>
            {
                var owned = economy.Catalog.Items.Where(item => item != null)
                    .Select(item => (item.displayName, count: economy.GetItemCount(item.id))).Where(item => item.count > 0).ToArray();
                return (owned.Length == 0 ? Has(reply, "no owned shop components") :
                    Has(reply, owned.Length + " item types") && owned.Take(12).All(item => Has(reply, item.count + " × " + item.displayName)), reply);
            });
            var knowledge = Field<SparkAIKnowledge>(session.Executive, "knowledge");
            session.Probe("teach.definition", "uses the currently bound curated component metadata", reply =>
                (knowledge && knowledge.TryFindEntryForQuestion("define resistor", out var entry) && entry != null &&
                    !string.IsNullOrWhiteSpace(entry.Definition) && Has(reply, entry.Title) && Has(reply, entry.Definition), reply), "resistor");
            return Task.CompletedTask;
        }

        private static Task VerifyTerminalBeacons(Session session)
        {
            SelectFixtureResistor(session);
            var layout = session.Manager.LayoutLoader.ActiveLayout;
            var selection = session.Executive.ActiveSelectionController;
            var prior = selection.SelectedObject;
            var owner = session.Executive.GetComponent<SparkLabTeachingDirector>();
            var character = session.Executive.GetComponent<SparkProCharacter>();
            if (!owner || !character) throw new InvalidOperationException("Native lab and character target display are required.");
            try
            {
                foreach (var polarity in new[] { SparkTerminalPolarity.Positive, SparkTerminalPolarity.Negative })
                {
                    var selected = layout.GetComponentsInChildren<SparkTerminal>().FirstOrDefault(item =>
                        item.Polarity == polarity && selection.SelectLayoutTarget(layout, item));
                    if (!selected) throw new InvalidOperationException("No bound authored terminal with polarity " + polarity + ".");
                    session.Probe("work." + polarity.ToString().ToLowerInvariant(), "inspection binds the actual selected terminal with authored polarity", reply =>
                    {
                        var marker = Field<SparkLabBeaconVisual>(owner, "visual");
                        return (Has(reply, selected.name) && (character.FocusTarget == selected.transform ||
                            marker && marker.IsShowing && Field<Transform>(marker, "primary") == selected.transform), reply);
                    });
                }
            }
            finally
            {
                owner.CancelInspection();
                if (prior) selection.Select(prior);
            }
            return Task.CompletedTask;
        }

        private static async Task VerifyEcho(Session session)
        {
            SelectFixtureResistor(session);
            var selection = session.Executive.ActiveSelectionController;
            var previous = selection.SelectedObject;
            var level = session.Manager.LayoutLoader.ActiveLayout;
            var history = Field<List<Vector3>>(session.Director, "history");
            try
            {
                session.Send("omega.scan");
                session.Send("omega.cancel");
                var second = level.GetComponentsInChildren<SparkElectronicObject>().FirstOrDefault(item =>
                    Vector3.Distance(item.transform.position, previous.transform.position) > .1f && selection.SelectLayoutTarget(level, item));
                if (!second) throw new InvalidOperationException("No other valid authored inspection target.");
                session.Send("omega.scan");
                session.Send("omega.cancel");
                session.Probe("omega.echo", "starts replay using two real retained inspection locations", reply =>
                    (history.Count >= 2 && history[^1] != history[^2] && Field<string>(session.Director, "activeMode") == "echo", reply));
                if (!await Until(() =>
                {
                    var visual = Field<GameObject>(session.Director, "visual");
                    var line = visual ? visual.GetComponentInChildren<LineRenderer>() : null;
                    return line && line.positionCount == history.Count && line.GetPosition(history.Count - 1) == history[^1] &&
                        line.GetPosition(history.Count - 2) == history[^2];
                }, 5)) throw new InvalidOperationException("Echo did not render the real sequence of retained positions.");
            }
            finally
            {
                session.Send("omega.cancel");
                if (previous) selection.Select(previous);
            }
        }

        private static Task VerifyFusionReadback(Session session)
        {
            var director = session.Director;
            session.Send("omega.fusion_prometheus");
            var model = Trans(session);
            string recorded = Field<string>(director, "fusionLast");
            session.Probe("omega.fusion_status", "live status reflects the completed executed design with its verified model", reply =>
                (model?.Kind == "dc" && Has(recorded, "COMPLETED: PROMETHEUS") && reply == recorded, reply));
            session.Probe("omega.fusion_history", "history retains the actual completed handoff with its independent numerical model", reply =>
                (Field<Queue<string>>(director, "fusionLog").Contains(recorded) && Has(reply, recorded) &&
                    ReferenceEquals(model, Trans(session)), reply));
            session.Send("omega.creator_clear");
            return Task.CompletedTask;
        }
    }
}
#endif
