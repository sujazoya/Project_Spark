#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.Gameplay;
using UnityEditor;
using UnityEngine;
using Mode = ProjectSpark.SparkV5.Pro.SparkEngineeringControlHub.OperatingMode;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static partial class SparkSmartMasterVerification
    {
        private const string ApplicationFixture = "Editor/SparkSmartMasterVerification.Application.cs";

        private static IEnumerable<Batch> ApplicationBatches()
        {
            yield return new Batch("executive-mission", "Project Spark Mission Advisor and authored campaign", Mode.Manual, "read-only",
                "mission.status mission.export session.chapter session.catalog session.level work.power",
                VerifyExecutiveMission, ApplicationFixture, "SparkEngineeringMissionAdvisor.cs", "SparkProGameCatalog.cs");
            yield return new Batch("executive-session", "Spark Live coaching and Academy practice", Mode.Manual, "isolated",
                "session.coach.on session.coach.off teach.practice teach.practice.topic teach.practice.hint teach.practice.stop teach.report",
                VerifyExecutiveSession, ApplicationFixture, "SparkProAcademy.cs", "SparkCortex.cs");
            yield return new Batch("engineering-modes", "Engineering hub mode and narration controls", Mode.Manual, "isolated",
                "mode.assisted mode.auto mode.manual wire.narrate.on wire.narrate.off wire.engineering wire.status wire.reload",
                VerifyEngineeringModes, ApplicationFixture);
            yield return new Batch("engineering-authorization", "Engineering hub source and production review checks", Mode.Assisted, "preview",
                "wire.preview wire.preview.construction wire.explain wire.explain.next wire.explain.failure wire.failure",
                VerifyEngineeringAuthorization, ApplicationFixture);
            yield return new Batch("forge-authority", "FORGE mode ownership and recovery readback", Mode.Manual, "preview",
                "forge_assisted forge_auto_mode forge_manual forge_status forge_recover forge_clear",
                VerifyForgeAuthority, ApplicationFixture, "SparkSuperAbilityDirector.Forge.cs");
            yield return new Batch("context-readback", "Unified context and CHRONOS no-action preview", Mode.Assisted, "read-only",
                "context_status context_operations chronos_plan", VerifyContextReadback,
                ApplicationFixture, "SparkSuperAbilityDirector.Chronos.cs");
        }

        private static async Task VerifyExecutiveMission(Session session)
        {
            await RequireCurrentEvaluation(session);
            var advisor = session.Executive.GetComponent<SparkEngineeringMissionAdvisor>();
            var level = session.Manager.ActiveLevel;
            string marker = "Level " + level.LevelNumber + " | Layout: ";
            session.Probe("mission.status", "mission advisor evaluates the actual active layout and named objectives", reply =>
                (advisor && advisor.LastReport == reply && Has(reply, marker) && Has(reply, "Evaluator:") &&
                    level.Targets.Where(item => item != null).All(item => Has(reply, SparkAILevelContext.TargetName(item))), reply));
            string oldExport = advisor.LastExportPath;
            string outFile = null;
            try
            {
                session.Probe("mission.export", "the current mission report is actually written to a new local export", reply =>
                {
                    string folder = Path.GetFullPath(Path.Combine(Application.persistentDataPath, "SparkEngineeringAdvisor")) + Path.DirectorySeparatorChar;
                    if (string.IsNullOrEmpty(advisor.LastExportPath) || advisor.LastExportPath == oldExport ||
                        advisor.LastExportPath != reply || !Path.GetFullPath(reply).StartsWith(folder, StringComparison.OrdinalIgnoreCase))
                        return (false, reply);
                    outFile = reply;
                    return (File.Exists(outFile) && Has(File.ReadAllText(outFile), advisor.LastReport) && Has(advisor.LastReport, marker), reply);
                });
            }
            finally { if (outFile != null && File.Exists(outFile)) File.Delete(outFile); }
            var chapter = session.Manager.Campaign.FindChapter(level);
            session.Probe("session.chapter", "current chapter comes from the authored campaign and current level binding", reply =>
                (chapter != null && Has(reply, chapter.DisplayName) &&
                    reply.IndexOf("chapter " + chapter.ChapterNumber, StringComparison.OrdinalIgnoreCase) >= 0, reply));
            var catalog = Field<SparkProGameCatalog>(session.Executive, "catalog");
            session.Probe("session.catalog", "catalog response reflects actual authored rows and audit findings", reply =>
                (catalog && catalog.Count > 0 && Has(reply, catalog.Count + " authored levels") && Has(reply, catalog.gaps.Length + " audit findings"), reply));
            session.Probe("session.level", "level lookup returns the matching compiled title and objectives without changing the loaded level", reply =>
                (catalog && catalog.TryLevel(level.LevelNumber, out var row) && Has(reply, row.title) &&
                    row.objectives.All(objective => Has(reply, objective)) && session.Manager.ActiveLevel == level, reply), level.LevelNumber.ToString());

            var layout = session.Manager.LayoutLoader.ActiveLayout;
            var selection = session.Executive.ActiveSelectionController;
            var original = selection.SelectedObject;
            try
            {
                var supply = layout.GetComponentsInChildren<SparkPowerSupply>().FirstOrDefault(item => selection.SelectLayoutTarget(layout, item));
                if (!supply) throw new InvalidOperationException("No selectable native power supply in the authored layout.");
                float voltage = supply.OutputVoltage;
                float current = supply.CurrentLimit;
                bool output = supply.IsOutputActive;
                session.Probe("work.power", "asks the selected native supply for its actual set points and live output state", reply =>
                    (supply.IsOutputActive == output && supply.OutputVoltage == voltage && supply.CurrentLimit == current &&
                        Has(reply, supply.name) && Has(reply, voltage.ToString("G4") + " V") && Has(reply, current.ToString("G4") + " A") &&
                        Has(reply, "output is " + (output ? "on" : "off")), reply));
            }
            finally { if (original) selection.Select(original); }
        }

        private static Task VerifyExecutiveSession(Session session)
        {
            const string key = "ProjectSpark.Cortex.Proactive";
            bool hadCoaching = PlayerPrefs.HasKey(key);
            int saved = PlayerPrefs.GetInt(key, 0);
            bool wasEnabled = Field<bool>(session.Executive, "proactive");
            var academy = Field<SparkProAcademy>(session.Executive, "academy");
            if (!academy) throw new InvalidOperationException("No bound native Academy for practice verification.");
            using var serialized = new SerializedObject(academy);
            var persist = serialized.FindProperty("persistProfile");
            bool restorePersistence = persist.boolValue;
            persist.boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            try
            {
                foreach (bool enabled in new[] { true, false })
                    session.Probe("session.coach." + (enabled ? "on" : "off"), "coaching changes actual executive behavior and its own preference", reply =>
                        (Field<bool>(session.Executive, "proactive") == enabled && PlayerPrefs.GetInt(key) == (enabled ? 1 : 0), reply));
                session.Probe("teach.practice", "starts a real Academy problem with an active question and zero attempts", reply =>
                    (academy.IsPracticing && Field<int>(academy, "attempts") == 0 && Has(reply, Field<string>(academy, "question")), reply));
                session.Probe("teach.practice.topic", "topic-specific practice activates an Academy power exercise", reply =>
                    (academy.IsPracticing && Field<string>(academy, "concept") == "power" && Has(reply, "milliwatts"), reply), "power");
                session.Probe("teach.practice.hint", "applies assisted hint state to the same outstanding exercise", reply =>
                    (academy.IsPracticing && Field<int>(academy, "hints") == 1 && Field<bool>(academy, "hinted") &&
                        Field<int>(academy, "attempts") == 0, reply));
                session.Probe("teach.practice.stop", "stops active practice and clears its ungraded draft", reply =>
                    (!academy.IsPracticing && Field<object>(Field<object>(academy, "profile"), "practice") == null, reply));
                session.Probe("teach.report", "returns current Academy learning data with no active or newly graded exercise", reply =>
                    (!academy.IsPracticing && reply == academy.Report(), reply));
            }
            finally
            {
                academy.Cancel();
                session.Send(wasEnabled ? "session.coach.on" : "session.coach.off");
                if (hadCoaching) PlayerPrefs.SetInt(key, saved);
                else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
                serialized.Update();
                persist.boolValue = restorePersistence;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            return Task.CompletedTask;
        }

        private static Task VerifyEngineeringModes(Session session)
        {
            var hub = session.Director.GetComponent<SparkEngineeringControlHub>();
            bool previous = hub.SpokenActionNarration;
            try
            {
                foreach (var mode in new[] { Mode.Assisted, Mode.Auto, Mode.Manual })
                {
                    int ack = hub.ModeAcknowledgement;
                    session.Probe("mode." + mode.ToString().ToLowerInvariant(), "native mode changes and remains idle until the authorized entry point", reply =>
                        (hub.Mode == mode && hub.ModeAcknowledgement == ack + 1 && !hub.IsExecuting, reply));
                }
                foreach (bool enabled in new[] { true, false })
                    session.Probe("wire.narrate." + (enabled ? "on" : "off"), "actual engineering narration control changes", reply =>
                        (hub.SpokenActionNarration == enabled, reply));
                session.Probe("wire.engineering", "reports native tool ownership, real mode and execution phase", reply =>
                    (!hub.IsExecuting && reply == hub.Status() && Has(reply, "tool owner=Player"), reply));
                session.Probe("wire.status", "drawing status carries the currently loaded level and actual native job counts", reply =>
                    (reply == hub.ConstructionStatus() && Has(reply, "Level " + session.Manager.ActiveLevel.LevelNumber) &&
                        Has(reply, hub.CompletedSteps + "/" + hub.TotalSteps), reply));
                session.Probe("wire.reload", "approved-plan resource scan returns the exact asset roster while idle", reply =>
                {
                    var assets = Resources.LoadAll<SparkNativeWiringPlan>("SparkNativeWirePlans");
                    var loaded = Field<SparkNativeWiringPlan[]>(hub, "loadedPlans");
                    return (loaded != null && loaded.ToHashSet().SetEquals(assets) && !hub.IsExecuting && Has(reply, assets.Length + " assets found"), reply);
                });
            }
            finally { hub.SetSpokenNarration(previous); }
            return Task.CompletedTask;
        }

        private static async Task VerifyEngineeringAuthorization(Session session)
        {
            await RequireCurrentEvaluation(session);
            var hub = session.Director.GetComponent<SparkEngineeringControlHub>();
            var wire = Field<SparkNativeWireDirector>(hub, "director");
            foreach (var id in new[] { "wire.preview", "wire.preview.construction" })
                session.Probe(id, "the actual unapproved mission is previewed without producing a pending native start", reply =>
                    (!hub.IsExecuting && hub.PendingStep == "None" && (Has(reply, "REVIEW REQUIRED") || Has(reply, "review")) &&
                        !Has(reply, "APPROVED PRACTICE PLAN"), reply));
            session.Probe("wire.explain", "construction explanation reports the current native evaluator score and retained review gate", reply =>
                (!hub.IsExecuting && Has(reply, "Evaluator: " + session.Manager.SatisfiedTargetCount + "/" + session.Manager.ActiveLevel.TargetCount) &&
                    reply.IndexOf("review", StringComparison.OrdinalIgnoreCase) >= 0, reply));
            session.Probe("wire.explain.next", "reported next action matches the real pending review", reply =>
                (Has(reply, hub.ConstructionStatus()) && Has(reply, "Pending reviewed suggestion: " + hub.PendingStep), reply));
            session.Probe("wire.explain.failure", "construction failure readback reports the actual native tool's last status", reply =>
                (wire && Has(reply, hub.ConstructionStatus()) && Has(reply, wire.LastStatus), reply));
            session.Probe("wire.failure", "single wire failure explanation reflects the native director's readback", reply =>
                (wire && reply == wire.LastStatus && !hub.IsExecuting, reply));
        }

        private static async Task VerifyForgeAuthority(Session session)
        {
            var director = session.Director;
            var hub = director.GetComponent<SparkEngineeringControlHub>();
            var arms = Field<SparkTelescopicArms>(director, "arms");
            if (!arms || !await Until(() => arms.BindRig() && arms.AreOriginalArmsResting, 8))
            {
                var character = director.GetComponent<SparkProCharacter>();
                string anchors = character ? string.Join(", ", new[] { "Shoulder_R", "Elbow_R", "Wrist_R", "Shoulder_L", "Elbow_L", "Wrist_L" }
                    .Select(name =>
                    {
                        var joint = character.GetAnchor(name);
                        return name + "=" + (joint ? joint.parent ? joint.parent.name : "(root)" : "(absent)");
                    })) : "character missing";
                throw new InvalidOperationException("FORGE preflight could not bind both original arms at rest: " +
                    (arms ? arms.LastError + " | " + director.GetComponent<SparkV5FlightController>()?.FlightStatus + " | " + anchors : "missing arm controller"));
            }
            foreach (var (name, expected) in new[] { ("assisted", Mode.Assisted), ("auto_mode", Mode.Auto), ("manual", Mode.Manual) })
            {
                int acknowledgement = hub.ModeAcknowledgement;
                session.Probe("omega.forge_" + name, "FORGE delegates mode transition to the original engineering hub", reply =>
                    (hub.Mode == expected && hub.ModeAcknowledgement == acknowledgement + 1 && !hub.IsExecuting, reply));
            }
            session.Probe("omega.forge_status", "FORGE reads the actual native idle status and owner", reply =>
                (!Field<bool>(director, "ForgeWatching") && Has(reply, hub.Status()), reply));
            session.Probe("omega.forge_recover", "recovery readback reflects native rest and current construction status", reply =>
                (arms && arms.AreOriginalArmsResting && !arms.IsActive && Has(reply, "Original arms report rest") &&
                    Has(reply, hub.ConstructionStatus()), reply));
            session.Probe("omega.forge_clear", "clears only FORGE's runtime state with the native hub idle", reply =>
                (Field<object>(director, "forgeReview") == null && Field<object>(director, "forgeRun") == null &&
                    Field<Queue<string>>(director, "forgeHistory").Count == 0 && !hub.IsExecuting, reply));
        }

        private static async Task VerifyContextReadback(Session session)
        {
            await RequireCurrentEvaluation(session);
            SelectFixtureResistor(session);
            var director = session.Director;
            var hub = director.GetComponent<SparkEngineeringControlHub>();
            session.Probe("omega.context_status", "active layout, selected authored target and real official result agree", reply =>
                (Has(reply, session.Manager.ActiveLevel.DisplayName) &&
                    Has(reply, session.Executive.ActiveSelectionController.SelectedObject.name) &&
                    Has(reply, session.Manager.SatisfiedTargetCount + "/" + session.Manager.ActiveTargetCount), reply));
            session.Probe("omega.context_operations", "operation summary reflects the currently bound native mode and operation counter", reply =>
                (Has(reply, "Engineering: " + hub.Mode + " / " + hub.Phase) && Has(reply, "operation=" + hub.WiringOperationRevision) &&
                    Has(reply, "executing=" + hub.IsExecuting), reply));
            int frames = Field<System.Collections.IList>(director, "chronosFrames").Count;
            float timeScale = Time.timeScale;
            session.Probe("omega.chronos_plan", "timeline preview leaves actual frame history, local owner and global clock unchanged", reply =>
                (Field<System.Collections.IList>(director, "chronosFrames").Count == frames &&
                    !Field<bool>(director, "FieldBusy") && Time.timeScale == timeScale && Has(reply, "240 frames"), reply));
        }
    }
}
#endif
