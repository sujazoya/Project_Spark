#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using AAAUI.VFX;
using ProjectSpark.Gameplay;
using ProjectSpark.SparkV5.Pro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    internal static class SparkAutoDrawCampaignVerification
    {
        private const string Prefix = "v23.1-factory-";
        internal const string CampaignPrefix = "v28-campaign-";
        internal const string ReliabilityPrefix = "v31-campaign-";
        internal const string V32Prefix = "v32-campaign-";
        private const string Command = "hey Spark draw current level";
        internal const string Folder = "Reports/SuperAI_v23/v23.1";
        private static readonly int[] First = Enumerable.Range(30, 7).ToArray();
        private static readonly int[] Second = { 38, 39, 40, 41, 43, 44, 45, 46, 47, 49, 50 };
        private static readonly int[] Third = Enumerable.Range(51, 10).ToArray();

        internal static bool TryRequest(string request, out int[] levels)
        {
            levels = Array.Empty<int>();
            string campaignPrefix = request.StartsWith(V32Prefix, StringComparison.Ordinal) ? V32Prefix :
                request.StartsWith(ReliabilityPrefix, StringComparison.Ordinal) ? ReliabilityPrefix : CampaignPrefix;
            if (request.StartsWith(campaignPrefix, StringComparison.Ordinal))
            {
                var requested = request.Substring(campaignPrefix.Length).Split(',');
                if (requested.Length > 10 || requested.Any(item => !int.TryParse(item, out int number) ||
                    number < 1 || number > 130 || number == 20)) return false;
                var numbers = requested.Select(int.Parse).ToArray();
                int batch = (numbers[0] - 1) / 10;
                if (numbers.Distinct().Count() != numbers.Length || numbers.Any(number => (number - 1) / 10 != batch)) return false;
                levels = numbers;
                return true;
            }
            if (!request.StartsWith(Prefix, StringComparison.Ordinal)) return false;
            switch (request.Substring(Prefix.Length))
            {
                case "a": levels = First; break;
                case "b": levels = Second; break;
                case "c": levels = Third; break;
                case "all": levels = First.Concat(Second).Concat(Third).ToArray(); break;
                default:
                    var allowed = new HashSet<int>(First.Concat(Second).Concat(Third));
                    var requested = request.Substring(Prefix.Length).Split(',');
                    var retry = new List<int>();
                    foreach (string item in requested)
                    {
                        if (!int.TryParse(item, out int number) || !allowed.Contains(number) || retry.Contains(number))
                            return false;
                        retry.Add(number);
                    }
                    levels = retry.ToArray();
                    break;
            }
            return levels.Length > 0;
        }

        [Serializable]
        internal sealed class Result
        {
            public int level, expectedWires, registeredWires, airborneWires, verifiedActions, official, targetCount;
            public string layout, source, revision, outcome, stage, detail, evidence, approval, checkpoints, run;
        }

        internal static bool CanVerifyWiring(SparkAutoDrawFactoryBuilder.Assessment assessment, SparkAutoDrawPlan saved) =>
            assessment.candidate.level != 20 && assessment.state == SparkAutoDrawPlanState.Draft &&
            assessment.native != null && assessment.native.wires is { Length: > 0 } &&
            assessment.steps.All(step => step.action is SparkAutoDrawActionKind.NativeWire or SparkAutoDrawActionKind.VerifyObjective ||
                !string.IsNullOrEmpty(assessment.native.completionSupplyId) &&
                step.action is SparkAutoDrawActionKind.IsolatePower or SparkAutoDrawActionKind.ActivatePower) &&
            saved && !saved.HasRecordedReview && !saved.PayloadWasEdited && saved.SourceRevision == assessment.revision &&
            !assessment.sources.Any(source => source.nativeApproved);

        internal static async Task Verify(int[] levels, Action<string> batchLog, string folder = Folder, bool airborneSmoke = false)
        {
            var manager = Object.FindFirstObjectByType<LevelGamePlayManager>();
            var director = Object.FindObjectsByType<SparkNativeWireDirector>(FindObjectsSortMode.None).Single();
            var executive = director.GetComponent<SparkProExecutive>();
            var hub = director.GetComponent<SparkEngineeringControlHub>();
            var performer = director.GetComponent<SparkNativeWireCinematic>();
            var port = director.GetComponent<SparkAINativeSignalWirePort>();
            var seam = typeof(SparkAutoDrawRuntime).GetField("verificationPlan", BindingFlags.Static | BindingFlags.NonPublic);
            Require(manager && executive && hub && performer && port && seam != null,
                "The actual Spark Live, Engineer Control, original-hand and player Wire Tool bindings are required.");
            await Wait(() => executive.ActiveLevelManager == manager, "Spark Live level manager", 40);

            executive.SetSpeakAnswers(false);
            foreach (var rewards in Object.FindObjectsByType<SparkLevelRewardBridge>(FindObjectsSortMode.None))
                rewards.enabled = false;
            var options = new SerializedObject(manager);
            options.FindProperty("enforceProgressionAccess").boolValue = false;
            options.FindProperty("autoAdvanceOnCompletion").boolValue = false;
            options.ApplyModifiedPropertiesWithoutUndo();

            string key = null;
            if (manager.LevelProgression)
            {
                using var progression = new SerializedObject(manager.LevelProgression);
                key = progression.FindProperty("saveKey")?.stringValue;
                Require(!string.IsNullOrEmpty(key), "Campaign checkpoint key could not be resolved.");
                manager.LevelProgression.enabled = false;
            }
            var checkpoint = Checkpoint(key);
            string run = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmssfff'Z'");
            Directory.CreateDirectory(folder);
            var discovery = new SparkAutoDrawSourceDiscovery();
            // Resolve each exact authored prefab on request. The protected levels never enter this fixture.
            foreach (int number in levels)
            {
                string report = $"{folder}/Level_{number:D3}_{run}.txt";
                var result = new Result { level = number, run = run, evidence = report, outcome = "Blocked",
                    stage = "Preflight", approval = "Unapproved", checkpoints = "Pending" };
                void Log(string line) => File.AppendAllText(report, DateTimeOffset.Now.ToString("O") + " " + line + "\n");
                batchLog($"LEVEL {number} starting. Evidence {report}");
                try
                {
                    await VerifyLevel(number, manager, executive, hub, performer, port, seam, discovery, result, Log, airborneSmoke);
                }
                catch (Exception error)
                {
                    result.detail = error.Message;
                    Log("STOP " + result.stage + " | " + error);
                }
                finally
                {
                    if (hub.IsExecuting) hub.CancelAutomation();
                    seam.SetValue(null, null);
                    result.checkpoints = Checkpoint(key) == checkpoint ? "Campaign checkpoint unchanged" : "Campaign checkpoint changed";
                    if (result.checkpoints == "Campaign checkpoint changed")
                    {
                        result.outcome = "Blocked";
                        result.stage = "Checkpoint isolation";
                        result.detail = "The persistent campaign checkpoint changed during the fixture.";
                    }
                    Log($"{result.outcome} | {result.registeredWires}/{result.expectedWires} original-hand registrations | " +
                        $"{result.verifiedActions} verified controller actions | official {result.official}/{result.targetCount} | " +
                        result.stage + " | " + result.detail + " | " + result.checkpoints);
                    File.WriteAllText(Path.ChangeExtension(report, ".json"), JsonUtility.ToJson(result, true));
                    batchLog($"LEVEL {number} {result.outcome}. {result.registeredWires}/{result.expectedWires} native wires. " +
                        $"Official {result.official}/{result.targetCount}. {result.stage}. {result.detail}");
                }
                Require(result.checkpoints == "Campaign checkpoint unchanged", result.detail);
            }
        }

        private static async Task VerifyLevel(int number, LevelGamePlayManager manager, SparkProExecutive executive,
            SparkEngineeringControlHub hub, SparkNativeWireCinematic performer, SparkAINativeSignalWirePort port,
            FieldInfo seam, SparkAutoDrawSourceDiscovery discovery, Result result, Action<string> log, bool airborneSmoke)
        {
            int slot = manager.GetCampaignLevelIndices().Single(index => manager.GetLevel(index).LevelNumber == number);
            var definition = manager.GetLevel(slot);
            var prefab = manager.LayoutLoader.GetAuthoredPrefab(definition);
            Require(prefab && prefab.LevelDefinition == definition && prefab.SceneBindings, "Campaign authored layout is absent or ambiguous.");
            result.layout = prefab.name;
            result.targetCount = definition.TargetCount;
            string definitionPath = AssetDatabase.GetAssetPath(definition), layoutPath = AssetDatabase.GetAssetPath(prefab);
            var level = new SparkAutoDrawFactoryBuilder.LevelCandidate
            {
                level = number, definition = definition, layout = prefab, sourcePath = definitionPath, layoutPath = layoutPath,
                definitionGuid = AssetDatabase.AssetPathToGUID(definitionPath), layoutGuid = AssetDatabase.AssetPathToGUID(layoutPath)
            };
            var assessment = SparkAutoDrawFactoryBuilder.Assess(level, discovery);
            result.revision = assessment.revision;
            result.source = assessment.selected?.evidence;
            result.expectedWires = assessment.native?.wires?.Length ?? 0;
            var saved = SparkAutoDrawFactoryBuilder.GetPlan(number);
            Require(saved && !saved.HasRecordedReview && !assessment.sources.Any(source => source.nativeApproved),
                "This fixture requires a saved unapproved Factory draft and no production authorization.");
            Require(assessment.native != null && assessment.state == SparkAutoDrawPlanState.Draft,
                "Factory assessment blocked execution: " + string.Join(" | ", assessment.issues));
            Require(saved.SourceRevision == assessment.revision && !saved.PayloadWasEdited,
                "The saved draft differs from the authoritative procedure or current layout revision.");
            Require(CanVerifyWiring(assessment, saved), "This replay requires exact wire and supported commissioning actions. Other mixed actions need their own native fixture.");
            log($"PLAN {prefab.name} | {result.revision} | {result.source} | official goals {result.targetCount}");
            foreach (var step in assessment.steps)
                log($"DEPENDENCY {step.id} {step.action} {step.fromId} → {step.toId} {step.targetId} requires [{step.dependsOn}]");

            result.stage = "Load level";
            Require(manager.StartLevel(slot), "The campaign manager could not start the verified level.");
            SignalWireBuilder builder = null;
            string portProblem = null;
            bool NativeBindingsReady() => manager.ActiveLevel == definition && manager.LayoutLoader.ActiveLayout &&
                manager.LayoutLoader.ActiveSourcePrefab == prefab && manager.CircuitSystem &&
                port.TryFindPlayerBuilder(out builder, out portProblem) && builder.Circuit == manager.CircuitSystem;
            try { await Wait(NativeBindingsReady, "active layout, circuit and native Wire Tool", 35); }
            catch (InvalidOperationException error)
            {
                throw new InvalidOperationException(error.Message + $". Exact active definition={manager.ActiveLevel == definition}, " +
                    $"active layout={(bool)manager.LayoutLoader.ActiveLayout}, exact source={manager.LayoutLoader.ActiveSourcePrefab == prefab}, " +
                    $"circuit owner={builder && builder.Circuit == manager.CircuitSystem}, native port={portProblem ?? "available"}, " +
                    $"fresh evaluation={manager.HasCurrentElectricalEvaluation}.", error);
            }
            log("LIVE native player tool " + builder.name + ", initial electrical evaluation current=" + manager.HasCurrentElectricalEvaluation);

            result.stage = "Live bindings";
            var active = manager.LayoutLoader.ActiveLayout;
            SparkPowerSupply commissioningSupply = null;
            if (!string.IsNullOrEmpty(assessment.native.completionSupplyId))
            {
                Require(active.SceneBindings.TryGetComponent(assessment.native.completionSupplyId, out var supply) && supply is SparkPowerSupply,
                    "The live commissioning supply did not resolve.");
                commissioningSupply = (SparkPowerSupply)supply;
                log($"NATIVE DEVICE {assessment.native.completionSupplyId} initial output {(commissioningSupply.IsOutputActive ? "ON" : "OFF")}.");
            }
            var pairs = assessment.native.wires.Select(wire =>
            {
                Require(active.SceneBindings.TryResolveLivePair(active, wire.fromId, wire.toId,
                    out var from, out var to, out string issue), $"{wire.fromId} → {wire.toId}: {issue}");
                Require(!manager.CircuitSystem.HasConnectionBetween(from, to),
                    $"The reviewed pair {wire.fromId} → {wire.toId} already exists in the fresh fixture.");
                return (wire, from, to);
            }).ToArray();

            var plan = ScriptableObject.CreateInstance<SparkAutoDrawPlan>();
            var native = ScriptableObject.CreateInstance<SparkNativeWiringPlan>();
            var flight = performer.GetComponent<SparkV5FlightController>();
            var robo = airborneSmoke ? performer.GetComponentInChildren<ProjectSpark.FlyingRoboReplacement.SparkRobotVisualRig>() : null;
            var arms = performer.GetComponent<SparkTelescopicArms>();
            string contamination = null, activeAction = "";
            void Registered(SparkTerminal from, SparkTerminal to, SignalPath cable)
            {
                int index = result.registeredWires;
                if (index >= pairs.Length || !cable || !performer.IsPerforming ||
                    from != pairs[index].from || to != pairs[index].to ||
                    !manager.CircuitSystem.HasConnectionBetween(from, to))
                {
                    contamination ??= $"Unexpected registration at {hub.CurrentAction}";
                    return;
                }
                result.registeredWires++;
                if (commissioningSupply && commissioningSupply.IsOutputActive)
                    contamination ??= "The commissioning supply was energized during original-hand wiring.";
                bool airborne = flight && flight.IsFlying;
                if (airborne) result.airborneWires++;
                if (airborneSmoke && airborne && (!robo || !robo.RightContact || !arms ||
                    !arms.TryGetGripPosition(SparkTelescopicArms.ManipulatorSide.Right, out var nativeGrip) ||
                    Vector3.Distance(robo.RightContact.position, nativeGrip) > .065f))
                    contamination ??= "The Flying Robo grip did not match the original hand at airborne registration.";
                log($"WIRE {index + 1}/{pairs.Length} {pairs[index].wire.fromId} → {pairs[index].wire.toId} " +
                    $"via original hand and native circuit, {(airborne ? "airborne" : "grounded")}. Solver {manager.SatisfiedTargetCount}/{result.targetCount}.");
            }
            builder.TerminalWireConnected += Registered;
            try
            {
                native.LoadDraft(assessment.native);
                Require(native.TryApprove("Isolated campaign Play Mode fixture", result.source, out string reason) &&
                    native.ReviewAuthoredRevision(definition, prefab, out reason), reason);
                plan.EditorAssign(definition, prefab, assessment.revision, "temporary-campaign-verification", assessment.steps, assessment.state);
                plan.EditorApprove("Isolated campaign Play Mode fixture", native);
                seam.SetValue(null, plan);
                executive.Ask("spark auto mode");
                result.stage = "Spark Live dispatch";
                executive.Ask(Command);
                log("SPARK " + executive.LastAnswer);
                Require(hub.IsExecuting, executive.LastAnswer);
                result.stage = "Native construction";
                double deadline = Time.realtimeSinceStartupAsDouble + Math.Min(550, 50 + 20 * pairs.Length);
                bool pauseForSmoke = false;
                while (hub.IsExecuting && builder && Time.realtimeSinceStartupAsDouble < deadline)
                {
                    if (activeAction != hub.CurrentAction)
                    {
                        activeAction = hub.CurrentAction;
                        log("ACTION " + activeAction);
                    }
                    if (contamination != null || manager.ActiveLevel != definition) break;
                    if (airborneSmoke && result.airborneWires > 0)
                    {
                        if (!pauseForSmoke)
                        {
                            hub.Pause();
                            pauseForSmoke = true;
                        }
                        if (hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Paused)
                        {
                            Require(!builder.IsDrawing && !performer.IsPerforming &&
                                arms is { IsRightArmResting: true } &&
                                pairs.Take(result.registeredWires).All(pair => manager.CircuitSystem.HasConnectionBetween(pair.from, pair.to)),
                                "Airborne smoke did not reach a safe withdrawal and topology boundary.");
                            result.verifiedActions = hub.CompletedSteps;
                            result.stage = "Airborne native smoke";
                            result.outcome = "Airborne native smoke passed";
                            result.detail = "Native airborne registration and safe withdrawal confirmed. Full level completion was outside the focused smoke.";
                            hub.CancelAutomation();
                            log("PASS " + result.detail);
                            return;
                        }
                    }
                    await Task.Delay(33);
                }
                result.verifiedActions = hub.CompletedSteps;
                Require(!hub.IsExecuting, contamination ?? "Timed out at " + activeAction);
                Require(contamination == null, contamination);
                Require(hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Completed &&
                    result.registeredWires == result.expectedWires &&
                    pairs.All(pair => manager.CircuitSystem.HasConnectionBetween(pair.from, pair.to)),
                    activeAction + " | " + hub.LastMessage);

                result.stage = "Official evaluator";
                double settle = Time.realtimeSinceStartupAsDouble + 4;
                while (!manager.IsCompleted && !manager.IsFailed && Time.realtimeSinceStartupAsDouble < settle)
                    await Task.Delay(40);
                result.official = manager.SatisfiedTargetCount;
                Require(manager.HasCurrentElectricalEvaluation && manager.IsCompleted && result.official == result.targetCount,
                    hub.LastMessage + " | " + manager.ValidationResult.message);
                if (commissioningSupply)
                {
                    Require(commissioningSupply.IsOutputActive && result.verifiedActions == result.expectedWires +
                        (assessment.native.isolateSupplyBeforeWiring ? 2 : 1), "The reviewed device actions did not verify.");
                    log($"NATIVE DEVICE {assessment.native.completionSupplyId} final output ON and official evaluator {result.official}/{result.targetCount}.");
                }
                result.stage = "Complete";
                result.outcome = "Passed";
                result.detail = hub.LastMessage;
            }
            finally
            {
                if (manager.ActiveLevel == definition)
                {
                    result.official = manager.SatisfiedTargetCount;
                    if (commissioningSupply)
                        log($"NATIVE DEVICE {assessment.native.completionSupplyId} settled output {(commissioningSupply.IsOutputActive ? "ON" : "OFF")}. " +
                            $"Evaluator completed={manager.IsCompleted}, failed={manager.IsFailed}, reason={manager.LastFailureReason}.");
                }
                if (hub.IsExecuting) hub.CancelAutomation();
                builder.TerminalWireConnected -= Registered;
                seam.SetValue(null, null);
                Object.DestroyImmediate(plan);
                Object.DestroyImmediate(native);
            }
        }

        private static string Checkpoint(string key) =>
            key == null || !PlayerPrefs.HasKey(key) ? null : PlayerPrefs.GetString(key);

        private static async Task Wait(Func<bool> ready, string phase, int seconds)
        {
            double until = Time.realtimeSinceStartupAsDouble + seconds;
            while (!ready() && Time.realtimeSinceStartupAsDouble < until) await Task.Delay(40);
            Require(ready(), "Timed out waiting for " + phase);
        }

        private static void Require(bool passed, string message)
        {
            if (!passed) throw new InvalidOperationException(message);
        }
    }
}
#endif
