using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using AAAUI.VFX;
using ProjectSpark.AutoDrawFactory;
using ProjectSpark.AutoDrawFactory.Editor;
using ProjectSpark.Gameplay;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Procedure = ProjectSpark.SparkV5.Pro.SparkNativeWiringPlan.BoardProcedure;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static class SparkPanelBoardVerification
    {
        internal static async Task Verify(int number, Action<string> log, bool adaptiveReplay = false, bool reliabilityReplay = false,
            bool verifyStationaryBoardHover = false)
        {
            const string command = "hey Spark draw current level";
            var manager = Object.FindFirstObjectByType<LevelGamePlayManager>();
            var director = Object.FindObjectsByType<SparkNativeWireDirector>(FindObjectsSortMode.None).Single();
            var executive = director.GetComponent<SparkProExecutive>();
            var hub = director.GetComponent<SparkEngineeringControlHub>();
            var performer = director.GetComponent<SparkNativeWireCinematic>();
            var port = director.GetComponent<SparkAINativeSignalWirePort>();
            var arms = director.GetComponent<SparkTelescopicArms>();
            var flight = director.GetComponent<SparkV5FlightController>();
            var adaptive = director.GetComponent<ProjectSpark.AdaptiveBody.SparkAdaptiveBodyOrchestrator>();
            int initialBodyActions = adaptive ? adaptive.NativeActionsStarted : 0;
            Require(manager && executive && hub && performer && port && arms && flight, "The real game wiring stack is missing.");
            var builder = new SerializedObject(port).FindProperty("playerBuilder").objectReferenceValue as SignalWireBuilder;
            Require(builder, "The player's Wire Tool is missing.");
            await Wait(() => executive.ActiveLevelManager == manager, 45, "Spark Live session");
            executive.SetSpeakAnswers(false);
            if (manager.LevelProgression) manager.LevelProgression.enabled = false;
            var options = new SerializedObject(manager);
            options.FindProperty("enforceProgressionAccess").boolValue = false;
            options.FindProperty("autoAdvanceOnCompletion").boolValue = false;
            options.ApplyModifiedPropertiesWithoutUndo();
            int slot = manager.GetCampaignLevelIndices().Single(i => manager.GetLevel(i).LevelNumber == number);
            Require(manager.StartLevel(slot), $"The authored Level {number} could not load.");
            var layout = manager.LayoutLoader.ActiveLayout;
            var silicon = layout.GetComponentInChildren<SparkLevel99Process>();
            var shield = layout.GetComponentInChildren<SparkLevel98Process>();
            var pulse = layout.GetComponentInChildren<SparkLevel95Process>();
            var foundry = layout.GetComponentInChildren<SparkLevel94Process>();
            var matrix = layout.GetComponentInChildren<SparkLevel103Process>();
            var guardian = layout.GetComponentInChildren<SparkLevel104Process>();
            ISparkPanelBoardProcedure board = number switch
            {
                94 => foundry,
                95 => pulse,
                96 => matrix,
                97 => guardian,
                98 => shield,
                _ => silicon
            };
            await Wait(() => board != null && board.CanStart && manager.HasCurrentElectricalEvaluation,
                40, "isolated native board");
            var coordinator = director.GetComponent<ProjectSpark.UnifiedEngineering.SparkUnifiedEngineeringCoordinator>();
            var factoryRuntime = director.GetComponent<SparkAutoDrawRuntime>();
            if (reliabilityReplay)
            {
                Require(coordinator && factoryRuntime && adaptive && director.GetComponent<ProjectSpark.AutoDrawAdvanced.SparkAutoDrawAdvancedControl>() &&
                    director.GetComponent<ProjectSpark.AdaptiveBody.SparkAdaptiveBodyRig>() is { IsBound: true } && port.IsConfigured &&
                    executive.ActiveLevelManager == manager && manager.LayoutLoader.ActiveSourcePrefab,
                    "The authored MainMenu character is missing a live execution binding.");
                coordinator.RequestAssisted();
                Require(hub.Mode == SparkEngineeringControlHub.OperatingMode.Assisted && !factoryRuntime.IsExecuting, coordinator.LastMessage);
                coordinator.RequestAuto();
                Require(hub.Mode == SparkEngineeringControlHub.OperatingMode.Auto && !factoryRuntime.IsExecuting, coordinator.LastMessage);
                string refusal = coordinator.StartReviewedAuto();
                Require(!hub.IsExecuting && refusal.Contains("Construction blocked", StringComparison.Ordinal), refusal);
                log("PASS MainMenu unified control, advanced control and Factory facade use the live Hub, original rig and native player tool. Both modes selected and unapproved dispatch refused.");
            }
            (int Stage, int Installed, bool Powered, int Repaired, string Evidence) State() => silicon
                ? (silicon.Stage, silicon.Installed, silicon.Powered, silicon.Repaired, silicon.Evidence)
                : shield ? (shield.Stage, shield.Installed, shield.Powered, shield.Repaired, shield.Evidence)
                : pulse ? pulse.AutoVerificationState : foundry ? foundry.AutoVerificationState
                : matrix ? matrix.AutoVerificationState : guardian.AutoVerificationState;
            bool ProtectedDrop() => silicon
                ? silicon.Stage == 5 && !silicon.JumperPresent && silicon.Inhibited && silicon.Running &&
                    silicon.Voltage(silicon.protectedFeed) < .25f
                : shield ? shield.Stage == 5 && !shield.JumperPresent && shield.Inhibited && shield.LoadCurrent < .025f &&
                    shield.Voltage(shield.standby) > 11f && shield.Voltage(shield.mainRail) > 4.8f
                : pulse ? pulse.AutoProtectedDrop : foundry ? foundry.AutoProtectedDrop
                : matrix ? matrix.AutoProtectedDrop : guardian.AutoProtectedDrop;
            bool BoardComplete() => silicon
                ? silicon.Stage == 6 && silicon.Installed == 62 && silicon.Plated == 18 && silicon.Routed == 82 &&
                    silicon.JumperPresent && silicon.ProgramVerified && silicon.DiagnosticsPassed == 5 &&
                    silicon.Voltage(silicon.protectedFeed) > 3f && !silicon.Inhibited
                : shield ? shield.Stage == 6 && shield.Installed == 56 && shield.Plated == 16 && shield.Routed == 74 &&
                    shield.JumperPresent && shield.SenseValid && shield.Calibrated && !shield.Busy && !shield.Inhibited &&
                    shield.LoadCurrent > .4f && shield.GetComponentsInChildren<SparkResistor>().All(resistor => !resistor.IsBurned)
                : pulse ? pulse.AutoBoardComplete : foundry ? foundry.AutoBoardComplete
                : matrix ? matrix.AutoBoardComplete : guardian.AutoBoardComplete;

            var opening = State();
            Require(opening.Stage == 0 && opening.Installed == 0 && !opening.Powered, "The procedure must start on the empty isolated board.");
            if (matrix)
            {
                if (adaptiveReplay && director.Workbench && director.Workbench.TryGetTabletop(out var table))
                {
                    log("Live source prefab " + AssetDatabase.GetAssetPath(manager.LayoutLoader.ActiveSourcePrefab));
                    var backPad = layout.GetComponentsInChildren<SparkTerminal>().Single(terminal => terminal.name == "V05.Bottom");
                    Vector3 world = backPad.transform.position;
                    Vector3 local = table.transform.InverseTransformPoint(world) - table.center;
                    float clearance = (local.y - table.size.y * .5f) * table.transform.TransformVector(Vector3.up).magnitude;
                    log($"W010 back pad {world:F3}; signed height from the solid tabletop {clearance:F4} m. " +
                        $"Table collider enabled: {table.enabled}, trigger: {table.isTrigger}.");
                }
                var proxy = matrix.parts.Single(part => part.target.TargetId == "D1").target.GetComponent<BoxCollider>();
                await Task.Delay(250);
                Physics.SyncTransforms();
                var ray = new Ray(proxy.bounds.center + Vector3.up * (proxy.bounds.extents.y + .15f), Vector3.down);
                int layer = 1 << proxy.gameObject.layer;
                bool picked = Physics.RaycastAll(ray, .5f, layer, QueryTriggerInteraction.UseGlobal).Any(hit => hit.collider == proxy);
                if (!proxy.isTrigger || !picked)
                {
                    bool explicitPick = Physics.RaycastAll(ray, .5f, layer, QueryTriggerInteraction.Collide).Any(hit => hit.collider == proxy);
                    throw new InvalidOperationException($"D1 pointer picking unavailable. Trigger {proxy.isTrigger}, " +
                        $"enabled {proxy.enabled}, active {proxy.gameObject.activeInHierarchy}, global trigger queries {Physics.queriesHitTriggers}, " +
                        $"explicit pick {explicitPick}, bounds {proxy.bounds}. Authored prefab {AssetDatabase.GetAssetPath(manager.LayoutLoader.ActiveSourcePrefab)}.");
                }
                Require(!Physics.RaycastAll(ray, .5f, layer, QueryTriggerInteraction.Ignore).Any(hit => hit.collider == proxy),
                    "The non-rendering D1 picking proxy still obstructs the original hand.");
                log("PASS D1 repair target accepts native picking and is excluded from physical sweeps.");
            }
            executive.Ask("spark auto mode");
            executive.Ask(command);
            Require(!hub.IsExecuting && !builder.IsDrawing && State().Installed == 0 &&
                executive.LastAnswer.Contains("Construction blocked", StringComparison.Ordinal),
                "An unreviewed plan gained access to the board.");
            log($"PASS Production Auto rejected unreviewed Level {number} before the first native action.");

            var definition = manager.ActiveLevel;
            var prefab = manager.LayoutLoader.ActiveSourcePrefab;
            var procedure = silicon ? Procedure.SiliconBrainCommissioning
                : shield ? Procedure.TransientShieldCommissioning
                : pulse ? Procedure.PulseArchitectCommissioning
                : foundry ? Procedure.BoardFoundryCommissioning
                : matrix ? Procedure.SensorMatrixCommissioning : Procedure.VoltageGuardianCommissioning;
            Require(SparkUniversalConstructionEditor.TryReadBoardProcedure(definition, prefab, procedure,
                out string source, out string reason), reason);
            var expected = silicon
                ? silicon.routes.Append(silicon.jumper).ToDictionary(route => (route.from, route.to), route => route.id)
                : shield ? shield.routes.Append(shield.jumper).ToDictionary(route => (route.from, route.to), route => route.id)
                : guardian ? guardian.AutoSegments().ToDictionary(segment => (segment.from, segment.to), segment => segment.id)
                : SplitConnections(pulse
                    ? pulse.routes.Select(item => (item.from, item.to, item.viaTop, item.viaBottom, item.via != null))
                    : foundry ? foundry.routes.Select(item => (item.from, item.to, item.viaTop, item.viaBottom, item.via != null))
                    : matrix.routes.Select(item => (item.from, item.to, item.viaTop, item.viaBottom, item.via != null)));
            string poweredJumper = pulse ? "W049" : foundry ? "W035" : matrix ? "W059" : guardian ? "W067" : null;
            Dictionary<(SparkTerminal from, SparkTerminal to), string> SplitConnections(
                IEnumerable<(SparkTerminal from, SparkTerminal to, SparkTerminal front, SparkTerminal back, bool via)> routes)
            {
                var pairs = new Dictionary<(SparkTerminal, SparkTerminal), string>();
                int index = 0;
                foreach (var item in routes)
                {
                    string id = $"W{++index:D3}";
                    if (!item.via) pairs.Add((item.from, item.to), id);
                    else
                    {
                        pairs.Add((item.from, item.front), id + " front");
                        pairs.Add((item.back, item.to), id + " back");
                    }
                }
                return pairs;
            }
            var registered = new HashSet<string>(StringComparer.Ordinal);
            var repairs = new HashSet<int>();
            bool unexpected = false, powerBeforeRelease = false, sawProtectedDrop = false, official = false;
            bool restoredPoweredJumper = false;
            int starts = arms.CompletedRightRetractions;
            int samples = arms.TableRetractionSamples;
            int penetrations = arms.TableRetractionPenetrations;
            var watch = new System.Diagnostics.Stopwatch();
            double copperSeconds = 0;
            void Attached(SparkTerminal from, SparkTerminal to, SignalPath path)
            {
                bool grounded = !flight.IsFlying;
                if (!path || !performer.IsPerforming || !port.HasBoardRoute ||
                    !expected.TryGetValue((from, to), out string route))
                { unexpected = true; return; }
                if (!grounded && !(adaptiveReplay && matrix))
                {
                    bool stationaryContact = verifyStationaryBoardHover && number == 98 && route == "W050" && !flight.IsMoving &&
                        manager.CircuitSystem.HasConnectionBetween(from, to) &&
                        arms.TrySampleRightContact(out _, out _, out var fingertip) &&
                        Vector3.Distance(fingertip, to.transform.position) <= arms.ContactTolerance;
                    if (!stationaryContact) { unexpected = true; return; }
                }
                if (State().Powered)
                {
                    if (route != poweredJumper || !sawProtectedDrop || restoredPoweredJumper || !registered.Contains(route))
                    { unexpected = true; return; }
                    restoredPoweredJumper = true;
                    log($"Native original-hand route {route} restored with the powered output inhibited.");
                    return;
                }
                if (!registered.Add(route)) { unexpected = true; return; }
                copperSeconds = watch.Elapsed.TotalSeconds;
                log("Native original-hand route " + route + (grounded ? " registered and grounded." : " registered in a checked hover."));
                if (adaptiveReplay && (route.StartsWith("W010", StringComparison.Ordinal) && number == 96 || route == "W034" && number == 98) &&
                    performer.TryMeasureNativeMotion(out var motion))
                    log($"{route} grip error {motion.HandPositionError:F4} m, extension ratio {motion.ExtensionRatio:F3}, " +
                        $"cable path {motion.PathLength:F3} m, stretch {motion.CableStretch:P2} at registration.");
            }
            void Completed(SparkLevelDefinition level)
            {
                official = level == definition && manager.HasCurrentElectricalEvaluation && manager.SatisfiedTargetCount == 6;
                if (official) log($"Official evaluator committed 6/6 at solved revision {manager.LastEvaluatedSolveRevision}.");
            }

            var plan = ScriptableObject.CreateInstance<SparkNativeWiringPlan>();
            SparkAutoDrawPlan factoryPlan = null;
            FieldInfo factoryFixture = null;
            void Motion(string message, string trace, LogType type)
            {
                if (message.StartsWith("[Spark board motion]", StringComparison.Ordinal)) log(message);
                if (adaptiveReplay && (message.StartsWith("[Spark Engineering v14] Route W010 back with the original hand verified.", StringComparison.Ordinal) ||
                    message.StartsWith("[Spark Engineering v14] Route W034 with the original hand verified.", StringComparison.Ordinal)))
                    log($"{message} Right arm at rest: {arms.IsRightArmResting}.");
            }
            Application.logMessageReceived += Motion;
            builder.TerminalWireConnected += Attached;
            manager.LevelCompleted += Completed;
            try
            {
                plan.LoadDraft(new SparkNativeWiringPlan.RecordedDraft
                {
                    levelNumber = number, layoutName = prefab.name, boardProcedure = procedure
                });
                Require(plan.TryApprove("Temporary Unity verification", source, out reason), reason);
                Require(plan.ReviewAuthoredRevision(definition, prefab, out reason), reason);
                if (adaptiveReplay && number == 98)
                {
                    string layoutPath = AssetDatabase.GetAssetPath(prefab);
                    string definitionPath = AssetDatabase.GetAssetPath(definition);
                    var candidate = new SparkAutoDrawFactoryBuilder.LevelCandidate
                    {
                        level = number, definition = definition, layout = prefab,
                        sourcePath = definitionPath, layoutPath = layoutPath,
                        definitionGuid = AssetDatabase.AssetPathToGUID(definitionPath),
                        layoutGuid = AssetDatabase.AssetPathToGUID(layoutPath)
                    };
                    var assessment = SparkAutoDrawFactoryBuilder.Assess(candidate, new SparkAutoDrawSourceDiscovery());
                    Require(assessment.state == SparkAutoDrawPlanState.Draft && assessment.native?.boardProcedure == procedure,
                        "The Factory could not resolve the current board action bindings. " + string.Join(" | ", assessment.issues));
                    factoryPlan = ScriptableObject.CreateInstance<SparkAutoDrawPlan>();
                    factoryPlan.EditorAssign(definition, prefab, assessment.revision, candidate.layoutGuid, assessment.steps, assessment.state);
                    factoryPlan.EditorApprove("Temporary Unity verification", plan);
                    factoryFixture = typeof(SparkAutoDrawRuntime).GetField("verificationPlan", BindingFlags.Static | BindingFlags.NonPublic);
                    Require(factoryFixture != null, "The in-memory Factory review fixture is unavailable.");
                    factoryFixture.SetValue(null, factoryPlan);
                    log($"Factory fixture reviewed {assessment.steps.Count} authored actions at revision {assessment.revision}. No production review was written.");
                }
                else
                {
                    var cache = typeof(SparkEngineeringControlHub).GetField("loadedPlans", BindingFlags.Instance | BindingFlags.NonPublic);
                    Require(cache != null, "The in-memory review fixture could not access the native plan cache.");
                    cache.SetValue(hub, new[] { plan });
                }
                watch.Start();
                executive.Ask(command);
                Require(hub.IsExecuting, executive.LastAnswer);
                if (reliabilityReplay)
                    Require(factoryRuntime.IsExecuting && coordinator.Status == ProjectSpark.UnifiedEngineering.SparkUnifiedEngineeringCoordinator.RunStatus.Executing,
                        "Voice and the Unity facades disagree about the single active executor.");
                if (adaptiveReplay && number == 96)
                {
                    await Wait(() => builder.IsDrawing || !hub.IsExecuting, 120, "the first uncommitted native cable");
                    Require(builder.IsDrawing && registered.Count == 0, "The cancellation fixture missed the uncommitted cable. " + hub.LastMessage);
                    executive.Ask("Hey Spark, stop.");
                    Require(!hub.IsExecuting && !builder.IsDrawing && !port.HasBoardRoute && registered.Count == 0,
                        "Spark Live stop did not release uncommitted native custody.");
                    executive.Ask(command);
                    Require(!hub.IsExecuting && executive.LastAnswer.Contains("emergency stop", StringComparison.OrdinalIgnoreCase),
                        "An emergency latch admitted a new construction run.");
                    await Wait(() => arms.AreOriginalArmsResting, 15, "original arms recovering after Spark Live stop");
                    executive.Ask("Hey Spark, return to idle.");
                    executive.Ask(command);
                    Require(hub.IsExecuting, executive.LastAnswer);
                    log("PASS Spark Live stop released the unfinished native cable, blocked restart while latched, and returned to idle after original-arm recovery.");
                    await Wait(() => builder.IsDrawing || !hub.IsExecuting, 120, "native cable before pause");
                    Require(builder.IsDrawing, "The pause fixture did not observe native tool custody.");
                    executive.Ask("Spark pause drawing");
                    await Wait(() => hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Paused || !hub.IsExecuting,
                        75, "the next safe native action boundary");
                    Require(hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Paused && !builder.IsDrawing &&
                        !port.HasBoardRoute && arms.IsRightArmResting && registered.Count == 1,
                        "Pause did not wait for a verified attachment and original-arm withdrawal.");
                    if (reliabilityReplay)
                        Require(coordinator.Status == ProjectSpark.UnifiedEngineering.SparkUnifiedEngineeringCoordinator.RunStatus.Paused,
                            "Coordinator did not report the authoritative paused boundary.");
                    executive.Ask("Spark resume drawing");
                    Require(hub.IsExecuting && !hub.IsPaused, executive.LastAnswer);
                    log("PASS Pause waited for verified attachment and withdrawal, released native custody, and resumed after revalidation.");
                }
                await Wait(() =>
                {
                    var state = State();
                    if (state.Powered)
                    {
                        if (poweredJumper == null || !sawProtectedDrop)
                            powerBeforeRelease |= performer.IsPerforming || builder.IsDrawing || port.HasBoardRoute ||
                                registered.Count != expected.Count || !arms.IsRightArmResting;
                        sawProtectedDrop |= ProtectedDrop();
                    }
                    if (state.Repaired > 0 && repairs.Add(state.Repaired))
                        log($"Native repair {state.Repaired}, {state.Evidence.Replace("\n", " | ")}.");
                    return !hub.IsExecuting;
                }, 1200, "the full original-hand assembly and native commissioning");
                if (adaptive)
                    log($"Adaptive Body observed {adaptive.NativeActionsStarted - initialBodyActions} native actions. " +
                        $"Final body state {adaptive.CurrentState}.");
                if (adaptiveReplay)
                    log($"Native retraction audit: {arms.CompletedRightRetractions - starts} completed, " +
                        $"{arms.TableRetractionSamples - samples} tabletop samples, {arms.TableRetractionPenetrations - penetrations} penetrations, " +
                        $"minimum clearance {arms.MinimumRetractionClearance:F4} m. Right arm at rest: {arms.IsRightArmResting}.");
                Require(hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Completed, hub.LastMessage);
                Require(!unexpected && !powerBeforeRelease && (poweredJumper == null || restoredPoweredJumper) && registered.Count == expected.Count &&
                    expected.Keys.All(pair => manager.CircuitSystem.HasConnectionBetween(pair.from, pair.to)),
                    $"The final wiring did not verify ({registered.Count} authored attachments).");
                int attachments = expected.Count + (poweredJumper != null ? 1 : 0);
                Require(arms.CompletedRightRetractions - starts >= attachments && arms.TableRetractionSamples > samples &&
                    arms.TableRetractionPenetrations == penetrations && arms.IsRightArmResting,
                    "The original hand did not retract cleanly for all native connections.");
                log($"PASS Copper completed at {copperSeconds:F1}s with {arms.CompletedRightRetractions - starts} withdrawals and zero tabletop penetrations across {arms.TableRetractionSamples - samples} samples.");
                Require(official && manager.IsCompleted && BoardComplete() &&
                    repairs.SetEquals(new[] { 1, 2, 3 }) && sawProtectedDrop,
                    "The native board or official objective state did not verify completion.");
                log(SparkUniversalConstructionEditor.PanelBoardReplayResult(number, attachments, 6, plan.ReviewedRevision));
            }
            finally
            {
                Application.logMessageReceived -= Motion;
                builder.TerminalWireConnected -= Attached;
                manager.LevelCompleted -= Completed;
                if (hub.IsExecuting) hub.CancelAutomation();
                hub.Reload();
                factoryFixture?.SetValue(null, null);
                if (factoryPlan) Object.Destroy(factoryPlan);
                Object.Destroy(plan);
            }
        }

        private static async Task Wait(Func<bool> ready, int seconds, string label)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (!ready())
            {
                if (watch.Elapsed.TotalSeconds >= seconds) throw new TimeoutException(label);
                await Task.Delay(25);
            }
        }

        private static void Require(bool value, string failure)
        {
            if (!value) throw new InvalidOperationException(failure);
        }
    }
}
