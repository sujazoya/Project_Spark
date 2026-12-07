#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ProjectSpark.AutoDrawFactory;
using ProjectSpark.AutoDrawFactory.Editor;
using ProjectSpark.Gameplay;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static partial class SparkPlayerControlsVerification
    {
        private const string NativeOutcomeSource = Pro + "Editor/SparkPlayerControlsVerification.NativeOutcomes.cs";
        private static bool IsIsolatedConfirmation(string id) => id is "omega.phoenix_clear" or "omega.observe_clear" or
            "omega.genesis_clear" or "omega.fusion_phantom" or "omega.fusion_auto_survey" || ContinuationConsents.Contains(id);

        private static async Task<Func<string, Task<string>>> PrepareFusionOutcome(string action, SparkProExecutive spark,
            SparkSuperAbilityDirector director, LevelGamePlayManager manager, Func<string, Task<string>> send)
        {
            var target = spark.ActiveSelectionController.SelectedObject.transform;
            if (action is "phoenix" or "auto_recover") await send("omega.phoenix_selected");
            var previous = Observe<object>(director, "phoenixLast");
            var roster = Observe<IList>(director, "overlordRoster");
            bool Busy() => Observe<bool>(director, "FusionBusy");
            int solve = manager.ElectricalSolver.CompletedSolveRevision;
            int topology = manager.CircuitSystem.TopologyVersion;
            return async reply =>
            {
                try
                {
                    if (action is "phantom" or "auto_survey")
                    {
                        Require(Busy() && Observe<string>(director, "fusionName") == "PHANTOM", "FUSION did not acquire the survey child.");
                        await Wait(() => !Busy() && director.TitanStage == "FUSION COMPLETE", "FUSION survey and native diagnosis finish", 45f);
                        Require(roster.Count > 0 && Observe<IList>(director, "overlordEvidence").Count == roster.Count,
                            "FUSION did not collect one actual observation per surveyed target.");
                    }
                    if (action is "aegis" or "auto_safety")
                    {
                        Require(!Busy() && ReferenceEquals(previous, Observe<object>(director, "phoenixLast")) &&
                            Contains(reply, "AEGIS | Native warning: " + (spark.SuperAbilityWarning ? "ACTIVE" : "not reported")) &&
                            Contains(reply, "Native operation: " + (Observe<bool>(director, "NativeBusy") ? "busy" : "not reported busy")),
                            "AEGIS did not report current warning and ownership without disturbing the capture.");
                    }
                    else if (action is "prometheus" or "auto_design")
                    {
                        var design = Observe<SparkCreatorDesign.Design>(director, "creatorDesign");
                        var model = Observe<SparkTranscendenceModels.Model>(director, "transLast");
                        Require(!Busy() && design?.Kind == "divider" && Observe<int>(director, "creatorChoice") == 0 &&
                            model?.Command == design.Options[0].Command && CandidateMatches(design.Options[0]) &&
                            NearReading(model.A[0], design.Options[0].Actual), "FUSION did not verify and transfer the winning isolated divider.");
                    }
                    else
                    {
                        object record = Observe<object>(director, "phoenixLast");
                        Require(!Busy() && record != null && !ReferenceEquals(previous, record) &&
                            Observe<int>(record, "Solve") == solve && Observe<int>(record, "Topology") == topology &&
                            Observe<int>(record, "Numerical") > 0 && (action is "phantom" or "auto_survey" || Observe<Transform>(record, "Target") == target) &&
                            (action is not ("phoenix" or "auto_recover") || Contains(reply, "Before:") && Contains(reply, "After:")),
                            "FUSION did not store fresh native diagnostic evidence for its requested context.");
                    }
                }
                finally { if (Busy()) await send("omega.fusion_cancel"); }
                return $"FUSION {action} verified against the authored target, live evaluator or independently solved design.";
            };
        }

        private static async Task<Func<string, Task<string>>> PrepareGuidedLesson(string action,
            SparkProExecutive spark, Func<string, Task<string>> send)
        {
            var teacher = Observe<SparkProTeacher>(Observe<SparkCortex>(spark, "cortex"), "teacher");
            if (teacher.HasSession) await send("teach.lesson.stop");
            if (action != "lesson") await send("teach.lesson");
            if (action == "resume") await send("teach.lesson.pause");
            if (action == "next")
            {
                await send("teach.answer");
                await send("teach.answer");
            }
            object previous = Observe<object>(teacher, "active");
            return async _ =>
            {
                try
                {
                    var lesson = Observe<object>(teacher, "active");
                    bool valid = action == "stop" ? previous != null && !teacher.HasSession :
                        teacher.HasSession && lesson != null && Observe<bool>(lesson, "GuidedOnly") &&
                        (action == "lesson" ? previous == null : ReferenceEquals(previous, lesson)) &&
                        (action switch
                        {
                            "pause" => !teacher.AcceptsResponse && Observe<bool>(teacher, "paused"),
                            "answer" => Observe<object>(teacher, "step").ToString() == "Prediction",
                            "next" => Observe<object>(teacher, "step").ToString() == "Practice",
                            _ => teacher.AcceptsResponse && Observe<object>(teacher, "step").ToString() == "Baseline"
                        });
                    Require(valid, "The authored ungraded guide did not reach the expected lesson state.");
                }
                finally { if (teacher.HasSession) await send("teach.lesson.stop"); }
                return $"Level 21 guided lesson {action} verified in its existing teacher session.";
            };
        }

        private static async Task<Func<string, Task<string>>> PrepareNativeFlightOutcome(string action,
            SparkProExecutive spark, SparkSuperAbilityDirector director, Func<string, Task<string>> send)
        {
            var flight = spark.GetComponent<SparkV5FlightController>();
            var arms = spark.GetComponent<SparkTelescopicArms>();
            var target = spark.ActiveSelectionController.SelectedObject.transform;
            Require(flight && arms && arms.AreOriginalArmsResting && !flight.IsFlying, "Flight fixture requires a grounded original rig at rest.");
            Vector3 bookmark = default;
            try
            {
                if (action == "execute")
                {
                    await send("omega.warp_plan");
                    Require(Observe<object>(director, "warpPlan") is object prepared &&
                        Observe<Transform>(prepared, "Target") == target && !flight.IsFlying && !flight.WarpOwns,
                        "Reviewed WARP preview must bind the authored target before execution.");
                }
                if (action is "bookmark" or "return" or "hover" or "cancel" or "land")
                {
                    if (action == "return")
                    {
                        await Transition("flight.up", true);
                        bookmark = flight.transform.position;
                        await send("omega.warp_bookmark");
                    }
                    int previous = flight.WarpTicket;
                    await send("omega.warp_selected");
                    Require(flight.WarpTicket == previous + 1, "The player flight prerequisite did not acquire a native ticket.");
                    if (action is "hover" or "cancel")
                        Require(flight.WarpOwns && Observe<bool>(director, "WarpActive"), "A moving native ticket is required to test cancellation.");
                    else
                    {
                        await Arrive();
                        if (action == "land")
                            await Wait(() => !Observe<bool>(director, "WarpActive"), "native WARP arrival monitoring released", 5f);
                    }
                }
                int ticket = flight.WarpTicket;
                Vector3 position = flight.transform.position;
                float height = Observe<float>(director, "warpHeight");
                string last = Observe<string>(director, "warpLast");
                string flightStatus = flight.FlightStatus;
                string audit = flight.WarpAudit;
                return async reply =>
                {
                    try
                    {
                        switch (action)
                        {
                            case "height":
                                Require(Mathf.Approximately(Observe<float>(director, "warpHeight"), height) &&
                                    Contains(reply, "Height " + height.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " m") &&
                                    flight.WarpTicket == ticket && !flight.IsFlying && !flight.WarpOwns,
                                    "Destination-height readback differed from the actual native WARP setting.");
                                break;
                            case "status":
                                Require(!string.IsNullOrEmpty(last) && !string.IsNullOrEmpty(flightStatus) &&
                                    !string.IsNullOrEmpty(audit) && Contains(reply, last) &&
                                    Contains(reply, flightStatus) && Contains(reply, audit) &&
                                    flight.WarpTicket == ticket && !flight.IsFlying && !flight.WarpOwns,
                                    "WARP status did not reflect the native owner and ticket state.");
                                break;
                            case "plan":
                            case "preview":
                            case "portal":
                                object plan = Observe<object>(director, "warpPlan");
                                Require(plan != null && Observe<Transform>(plan, "Target") == target && flight.WarpTicket == ticket &&
                                    !flight.IsFlying && Contains(reply, "PREVIEW ONLY"), "WARP preview did not bind the authored selection without motion.");
                                if (action == "preview")
                                    Require(Observe<bool>(plan, "Alternate"), "Alternate route preview was not requested on the actual plan.");
                                if (action == "portal" || action == "preview")
                                {
                                    var visual = Observe<GameObject>(director, "warpVisual");
                                    Require(visual && visual.GetComponentsInChildren<LineRenderer>().Count(line => line.loop && line.positionCount == 48) == 4 &&
                                        visual.GetComponentsInChildren<Collider>().Length == 0, "WARP did not render four non-colliding portal rings.");
                                }
                                break;
                            case "bookmark":
                                object saved = Observe<object>(director, "warpBookmark");
                                Require(saved != null && Vector3.Distance(Observe<Vector3>(saved, "Destination"), position) < .015f &&
                                    flight.WarpTicket == ticket && flight.IsFlying && !flight.IsMoving, "The bookmark did not retain the observed hover pose.");
                                break;
                            case "cancel":
                            case "hover":
                                Require(flight.WarpTicket == ticket && !flight.WarpOwns && !flight.WarpCompleted(ticket) && flight.IsFlying && !flight.IsMoving,
                                    "Cancel did not stop the owned moving ticket and retain stable hover.");
                                await Wait(() => !Observe<bool>(director, "WarpActive") && arms.AreOriginalArmsResting,
                                    "WARP cancellation released its monitor and original hands", 5f);
                                break;
                            case "land":
                                await Wait(() => !flight.IsFlying && !flight.IsMoving && !flight.WarpOwns &&
                                    flight.LastOperationSucceeded && arms.AreOriginalArmsResting, "native WARP landing and hands at rest", 25f);
                                Require(flight.VisualPlume && flight.VisualPlume.enabled,
                                    "Continuous thrust was not visible after native landing.");
                                break;
                            default:
                                Require(flight.WarpTicket == ticket + 1, "The actual player route did not start one native flight ticket.");
                                await Arrive();
                                if (action == "return") Require(Vector3.Distance(bookmark, flight.transform.position) < .12f,
                                    "Flight did not return to the observed bookmark.");
                                break;
                        }
                    }
                    finally { await Land(); }
                    return $"Native WARP {action} verified on the authored component; flight ownership released and both hands at rest.";
                };
            }
            catch (InvalidOperationException) { await Land(); throw; }

            async Task Arrive()
            {
                int ticket = flight.WarpTicket;
                await Wait(() => !flight.WarpOwns, "bounded native WARP flight", 32f);
                Require(flight.WarpCompleted(ticket) && flight.IsFlying && !flight.IsMoving,
                    "The native flight did not verify arrival: " + flight.WarpAudit);
            }

            async Task Land()
            {
                if (flight.WarpOwns) await send("omega.warp_cancel");
                if (flight.IsFlying)
                {
                    await Wait(() => !flight.IsMoving, "native hover before recovery", 16f);
                    await Transition("flight.down", false);
                }
                await Wait(() => !flight.IsFlying && !flight.IsMoving && arms.AreOriginalArmsResting,
                    "grounded recovery and original hands at rest", 25f);
                await send("omega.warp_clear");
            }

            async Task Transition(string id, bool airborne)
            {
                // These player cards use Observe evidence, so they can accept input
                // without entering the Answered stage used by the setup delegate.
                try { await send(id); }
                catch (InvalidOperationException error) when (error.Message == "Setup did not complete through the player card: " + id) { }
                await Wait(() => flight.IsFlying == airborne && !flight.IsMoving && !flight.WarpOwns && flight.LastOperationSucceeded,
                    "verified native flight transition after " + id, 25f);
            }
        }

        private static void InspectAuthoredConstructionReviews(Action<string> log)
        {
            var campaign = SparkAutoDrawFactoryBuilder.Discover();
            var discovery = new SparkAutoDrawSourceDiscovery();
            const string levelOne = "Assets/Resources/SparkNativeWirePlans/Level_001_NativeWiring_Reviewed.asset";
            var approval = AssetDatabase.LoadAssetAtPath<SparkNativeWiringPlan>(levelOne);
            Require(approval, "Level 1's stored review asset was not found.");
            string original = DigestFile(levelOne);
            var first = campaign.Single(level => level.level == 1);
            string firstRevision = SparkNativeWiringPlan.AuthoredRevision(first.definition, first.layout, approval.SchematicReference);
            Require(!string.IsNullOrEmpty(firstRevision) && first.layout, "Level 1 current authored source could not be resolved.");
            bool current = approval.ValidateStoredAuthoredRevision(out string reason);
            log($"REVIEW | 1 | saved {approval.ReviewedRevision} | current {firstRevision} | stored review current={current} | {reason}");
            Require(DigestFile(levelOne) == original, "The inspection changed the stored Level 1 review.");
            foreach (var level in campaign.Where(item => item.level is 21 or 25))
            {
                var saved = SparkAutoDrawFactoryBuilder.GetPlan(level.level);
                var recipe = SparkAutoDrawFactoryBuilder.GetRecipe(level.level);
                Require(saved && recipe && recipe.layoutPrefab == level.prefab, "The saved draft and recipe do not bind the authored layout.");
                string savedPath = AssetDatabase.GetAssetPath(saved), recipePath = AssetDatabase.GetAssetPath(recipe);
                string planHash = DigestFile(savedPath), recipeHash = DigestFile(recipePath);
                var candidate = SparkAutoDrawFactoryBuilder.Assess(level, discovery);
                Require(candidate.state == SparkAutoDrawPlanState.Draft && candidate.native?.workstationProcedure == true,
                    "The authored Factory candidate is unavailable: " + string.Join(" | ", candidate.issues));
                log($"REVIEW | {level.level} | saved {saved.SourceRevision} | current {candidate.revision} | layout {candidate.layoutRevision} | engineering {SparkAutoDrawFactoryBuilder.EngineeringRevision(candidate)} | approved {saved.IsApproved} | saved/current steps {saved.Steps.Count}/{candidate.steps.Count}");
                foreach (var step in candidate.steps)
                    log($"STEP | {level.level} | {step.id} | {step.action} | {step.targetId} | {step.fromId} → {step.toId} | {step.dependsOn}");
                Require(DigestFile(savedPath) == planHash && DigestFile(recipePath) == recipeHash,
                    "The inspection changed a Factory draft or its authored recipe.");
            }
            string[] ports = campaign.Where(level => level.layout && level.layout.GetComponentsInChildren<SparkEngineeringDevicePort>(true).Length != 0)
                .Select(level => level.level.ToString()).ToArray();
            log("DEVICE PORTS | Authored campaign layouts | " + (ports.Length == 0 ? "none" : string.Join(", ", ports)));
            log("PASS Read-only candidate and device-port audit. Original production assets were preserved.");
        }
    }
}
#endif
