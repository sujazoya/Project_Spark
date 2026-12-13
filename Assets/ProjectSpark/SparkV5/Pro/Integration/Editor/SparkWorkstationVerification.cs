using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using AAAUI.VFX;
using ProjectSpark.AutoDrawFactory;
using ProjectSpark.AutoDrawFactory.Editor;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.Shelf;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static class SparkWorkstationVerification
    {
        internal static bool TryRead(SparkLevelDefinition definition, SparkLevelLayout layout, out string evidence, out string problem)
        {
            evidence = null;
            problem = "The workstation procedure requires the campaign prefab, its stock sites and independent native controls.";
            if (!definition || definition.LevelNumber is not (21 or 25) || !layout || layout.LevelDefinition != definition ||
                !layout.SceneBindings || !layout.SceneBindings.Validate(out _)) return false;
            var bindings = layout.SceneBindings;
            int number = definition.LevelNumber;
            if (definition.SourceCount != 1 || definition.TargetCount != (number == 21 ? 3 : 5) ||
                !bindings.TryGetComponent("PowerSupply_01", out var source) || source is not SparkPowerSupply ||
                !Switch("Power_Switch", "SwitchInput", "SwitchOutput") ||
                number == 25 && !Switch("Power_Switch_B", "SwitchB_Input", "SwitchB_Output")) return false;
            var slots = layout.GetComponentsInChildren<SparkShelfSlot>(true);
            foreach (var part in SparkWorkstationConstruction.Parts(number))
            {
                var slot = slots.SingleOrDefault(candidate => candidate.SlotId == part.SlotId && candidate.Kind == SparkShelfSlotKind.Workstation);
                if (!slot || !slot.Anchor || !bindings.IsTerminalIdDeclared(part.InputId) || !bindings.IsTerminalIdDeclared(part.OutputId))
                { problem = "Missing legal workstation or declared terminal at " + part.SlotId + "."; return false; }
            }
            if (SparkWorkstationConstruction.Wires(number).Any(pair => !bindings.IsTerminalIdDeclared(pair.fromId) ||
                !bindings.IsTerminalIdDeclared(pair.toId))) return false;
            const string integration = "Assets/ProjectSpark/SparkV5/Pro/Integration/";
            string teaching = SparkNativeWiringPlan.WorkstationDrawingPath(number);
            if (!File.Exists(teaching)) return false;
            evidence = AssetDatabase.GetAssetPath(definition) + "#current objectives|" +
                teaching + "#authored circuit|" + integration + "SparkEngineeringControlHub.Workstation.cs#StartWorkstation|" +
                integration + "SparkNativeWireCinematic.cs#PlaceShelfPart|" + integration +
                "SparkEngineeringDeviceOperator.cs#TrySetReplacementSupply";
            problem = null;
            return true;

            bool Switch(string id, string inputId, string outputId) =>
                bindings.TryGetComponent(id, out var item) && item is SparkSwitch control &&
                bindings.TryGetTerminal(inputId, out var input) && input == control.InputTerminal &&
                bindings.TryGetTerminal(outputId, out var output) && output == control.OutputTerminal &&
                control.TryGetComponent<SwitchLeverController>(out var lever) && lever.Switch == control;
        }

        [MenuItem("Project Spark/Grand OMEGA V30.4/FORGE native replay Level 21")]
        private static void Forge21() => SparkGrandOmegaAbsoluteVerification.Enqueue("v304-forge21");

        [MenuItem("Project Spark/Grand OMEGA V30.4/FORGE native replay Level 25")]
        private static void Forge25() => SparkGrandOmegaAbsoluteVerification.Enqueue("v304-forge25");

        [MenuItem("Project Spark/Grand OMEGA V30.4/GENERATOR native replay Level 21")]
        private static void Generator21() => SparkGrandOmegaAbsoluteVerification.Enqueue("v304-generator21");

        [MenuItem("Project Spark/Grand OMEGA V30.4/GENERATOR native replay Level 25")]
        private static void Generator25() => SparkGrandOmegaAbsoluteVerification.Enqueue("v304-generator25");

        [MenuItem("Project Spark/Grand OMEGA V30.4/PRIME native replay Level 21")]
        private static void Prime21() => SparkGrandOmegaAbsoluteVerification.Enqueue("v304-prime21");

        [MenuItem("Project Spark/Grand OMEGA V30.4/PRIME native replay Level 25")]
        private static void Prime25() => SparkGrandOmegaAbsoluteVerification.Enqueue("v304-prime25");

        [MenuItem("Project Spark/Grand OMEGA V30.4/ABSOLUTE native replay Level 21")]
        private static void Absolute21() => SparkGrandOmegaAbsoluteVerification.Enqueue("v304-absolute21");
        [MenuItem("Project Spark/Grand OMEGA V30.4/ABSOLUTE native replay Level 25")]
        private static void Absolute25() => SparkGrandOmegaAbsoluteVerification.Enqueue("v304-absolute25");
        [MenuItem("Project Spark/Grand OMEGA V30.4/ABSOLUTE verify active cancellation Level 25")]
        private static void AbsoluteCancel25() => SparkGrandOmegaAbsoluteVerification.Enqueue("v304-absolute-cancel25");
        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Replay Exact Draft Level 25")]
        private static void ReplayFactory25() => SparkGrandOmegaAbsoluteVerification.Enqueue("master-blueprint25");
        internal static async Task Verify(int number, Action<string> log, bool forge = false, bool generator = false,
            bool prime = false, bool absolute = false, bool cancelAbsolute = false, bool factoryCandidate = false,
            bool nexusContinue = false, bool forgeControls = false, Func<Task> afterVerified = null, bool canonicalCommands = false,
            Func<Task> playerBuild = null)
        {
            Require(number == 21 || number == 25, "Only reviewed workstation fixtures 21 and 25 are permitted.");
            Require(!cancelAbsolute || number == 25 && forge && absolute, "Cancellation fixture requires Level 25 and ABSOLUTE.");
            Require(!(generator || prime || absolute) || forge, "GENERATOR verification requires native FORGE auditing.");
            Require(!factoryCandidate || !forge, "The exact Factory candidate uses direct reviewed Auto dispatch.");
            Require(!nexusContinue || factoryCandidate && number == 21, "NEXUS continuation requires the isolated Level 21 Factory candidate.");
            Require(!forgeControls || number == 21 && forge && !generator && !prime && !absolute,
                "FORGE control verification requires the original Level 21 owner.");
            Require(!canonicalCommands || number == 21 && forge && !generator && !prime && !absolute,
                "Canonical wire command verification requires isolated Level 21 and FORGE.");
            string command = absolute ? "spark ability absolute native approve" : prime ? "spark ability prime native approve" : generator ? "spark ability generator native approve" : forge ? "spark ability forge auto" : "hey Spark draw current level";
            string preview = absolute ? "spark ability absolute native plan" : prime ? "spark ability prime native plan" : generator ? "spark ability generator native plan" : "spark ability forge plan";
            string verification = absolute ? "spark ability absolute native status" : prime ? "spark ability prime native status" : generator ? "spark ability generator native status" : "spark ability forge verify";
            string missingReview = absolute ? "Preview the reviewed native ABSOLUTE workflow first" : prime ? "Preview the reviewed native PRIME workflow first" : generator ? "Preview the reviewed native GENERATOR blueprint first" : "Preview the reviewed native plan first";
            string ability = absolute ? "ABSOLUTE" : prime ? "PRIME" : generator ? "GENERATOR" : "FORGE";
            var manager = Object.FindFirstObjectByType<LevelGamePlayManager>();
            var director = Object.FindObjectsByType<SparkNativeWireDirector>(FindObjectsSortMode.None).Single();
            var executive = director.GetComponent<SparkProExecutive>();
            var hub = director.GetComponent<SparkEngineeringControlHub>();
            var performer = director.GetComponent<SparkNativeWireCinematic>();
            var arms = director.GetComponent<SparkTelescopicArms>();
            var flight = director.GetComponent<SparkV5FlightController>();
            var adaptive = director.GetComponent<ProjectSpark.AdaptiveBody.SparkAdaptiveBodyOrchestrator>();
            int bodyStarted = adaptive ? adaptive.NativeActionsStarted : 0;
            int bodyVerified = adaptive ? adaptive.NativeActionsVerified : 0;
            var port = director.GetComponent<SparkAINativeSignalWirePort>();
            var builder = new SerializedObject(port).FindProperty("playerBuilder").objectReferenceValue as SignalWireBuilder;
            var placement = Object.FindFirstObjectByType<SparkManualShelfPlacement>();
            var shelf = Object.FindFirstObjectByType<SparkObjectShelf>();
            Require(manager && executive && hub && performer && arms && flight && builder && placement && shelf,
                "Live Spark, original arm, player Wire Tool and native shelf are required.");
            await Wait(() => executive.ActiveLevelManager == manager, 45, "Spark Live manager");
            executive.SetSpeakAnswers(false);
            string checkpointKey = null;
            if (manager.LevelProgression)
            {
                using var progression = new SerializedObject(manager.LevelProgression);
                checkpointKey = progression.FindProperty("saveKey")?.stringValue;
                Require(!string.IsNullOrEmpty(checkpointKey), "Cannot isolate the campaign checkpoint.");
                manager.LevelProgression.enabled = false;
            }
            Require(!factoryCandidate || !string.IsNullOrEmpty(checkpointKey), "Factory replay requires a campaign checkpoint key.");
            string checkpoint = Checkpoint(checkpointKey);
            foreach (var rewards in Object.FindObjectsByType<SparkLevelRewardBridge>(FindObjectsSortMode.None))
                rewards.enabled = false;
            using var options = new SerializedObject(manager);
            options.FindProperty("enforceProgressionAccess").boolValue = false;
            options.FindProperty("autoAdvanceOnCompletion").boolValue = false;
            options.ApplyModifiedPropertiesWithoutUndo();
            int campaignIndex = manager.GetCampaignLevelIndices().Single(i => manager.GetLevel(i).LevelNumber == number);
            var definition = manager.GetLevel(campaignIndex);
            Require(manager.StartLevel(campaignIndex), "Could not load the authored workstation.");
            await Wait(() => manager.ActiveLevel == definition && manager.LayoutLoader.ActiveLayout && port.IsConfigured,
                35, "native workstation layout");
            var prefab = manager.LayoutLoader.ActiveSourcePrefab;
            var bindings = manager.LayoutLoader.ActiveBindings;
            Require(TryRead(definition, prefab, out string source, out string reason), reason);
            Require(bindings.TryGetComponent("PowerSupply_01", out var component) && component is SparkPowerSupply,
                "Missing live 5 V bench.");
            var supply = (SparkPowerSupply)component;
            SparkCapacitor capacitor = null;
            if (number == 21 && canonicalCommands)
            {
                await Wait(() => bindings.TryGetComponent("C_STORE_Component", out var transientComponent) &&
                    (capacitor = transientComponent as SparkCapacitor) && manager.HasCurrentElectricalEvaluation,
                    15, "authored charging capacitor registered to the native solver");
            }
            int chargeSteps = 0;
            float firstChargeVoltage = float.NaN, lastChargeVoltage = float.NaN;
            void ObserveCharging()
            {
                if (!capacitor || !supply.IsOutputActive) return;
                float volts = capacitor.ElectricalState.Voltage;
                if (!float.IsFinite(volts)) return;
                if (chargeSteps == 0) firstChargeVoltage = volts;
                else if (Mathf.Abs(lastChargeVoltage - volts) < .001f) return;
                chargeSteps++;
                lastChargeVoltage = volts;
            }
            var stock = SparkWorkstationConstruction.Parts(number);
            var stockSlots = stock.Select(part => manager.LayoutLoader.ActiveLayout.GetComponentsInChildren<SparkShelfSlot>()
                .Single(slot => slot.SlotId == part.SlotId)).ToArray();
            var pendingSlots = stockSlots.Where(slot => !slot.InstalledItem).ToArray();
            int initialStock = stockSlots.Length - pendingSlots.Length;
            for (int i = 0; i < stock.Count; i++)
            {
                var spec = stock[i];
                var target = stockSlots[i];
                var eligible = shelf.RegisteredItems.Where(item => item && item.IsInStorage && spec.Match(item)).ToArray();
                log($"Native stock {spec.SlotId}: {eligible.Length} matching stored items, " +
                    $"{eligible.Count(item => spec.Pickup(item))} original-hand surfaces. " +
                    $"Opening occupant {(target.Occupant ? target.Occupant.ItemId : "none")}, " +
                    $"installed {(target.InstalledItem ? target.InstalledItem.ItemId : "none")}.");
            }
            if (forge)
            {
                await Wait(() => manager.HasCurrentElectricalEvaluation && arms.AreOriginalArmsResting && !arms.IsActive &&
                    !flight.IsFlying && !flight.IsMoving, 35, "grounded original hands and current evaluator");
                executive.Ask("spark ability forge auto mode");
                Require(hub.Mode == SparkEngineeringControlHub.OperatingMode.Auto, executive.LastAnswer);
                int prior = hub.WiringOperationRevision;
                executive.Ask(command);
                Require(!hub.IsExecuting && hub.WiringOperationRevision == prior &&
                    executive.LastAnswer.Contains(missingReview, StringComparison.Ordinal),
                    "FORGE failed its no-review gate: " + executive.LastAnswer);
                log("PASS " + ability + " rejected execution before preview without a native operation revision change.");
            }
            else
            {
                executive.Ask("spark auto mode");
                executive.Ask(command);
                Require(!hub.IsExecuting && executive.LastAnswer.Contains("Construction blocked", StringComparison.Ordinal),
                    "An unapproved plan gained access to the workstation.");
                log($"PASS Production Auto rejected the unapproved Level {number} procedure.");
            }

            SparkAutoDrawFactoryBuilder.Assessment factory = null;
            SparkAutoDrawPlan savedFactory = null, temporaryFactory = null;
            string factoryPath = null, recipePath = null, factoryFileDigest = null, recipeFileDigest = null, engineeringRevision = null;
            if (factoryCandidate)
            {
                savedFactory = SparkAutoDrawFactoryBuilder.GetPlan(number);
                var recipe = SparkAutoDrawFactoryBuilder.GetRecipe(number);
                Require(savedFactory && recipe && !savedFactory.HasRecordedReview && !savedFactory.IsApproved &&
                    savedFactory.HasGeneratedPayload && !savedFactory.PayloadWasEdited && !EditorUtility.IsDirty(savedFactory) &&
                    !EditorUtility.IsDirty(recipe), $"Factory replay requires the untouched saved Level {number} draft and recipe.");
                factoryPath = AssetDatabase.GetAssetPath(savedFactory);
                recipePath = AssetDatabase.GetAssetPath(recipe);
                string recipeGuid = AssetDatabase.AssetPathToGUID(recipePath);
                Require(savedFactory.AuthoredSourceGuid == recipeGuid && recipe.layoutPrefab == prefab.gameObject,
                    "The saved Factory draft is not bound to the active campaign recipe and layout.");
                factoryFileDigest = FileDigest(factoryPath);
                recipeFileDigest = FileDigest(recipePath);
                string definitionPath = AssetDatabase.GetAssetPath(definition), layoutPath = AssetDatabase.GetAssetPath(prefab);
                var candidate = new SparkAutoDrawFactoryBuilder.LevelCandidate
                {
                    level = number, definition = definition, layout = prefab, sourcePath = definitionPath, layoutPath = layoutPath,
                    definitionGuid = AssetDatabase.AssetPathToGUID(definitionPath), layoutGuid = AssetDatabase.AssetPathToGUID(layoutPath)
                };
                factory = SparkAutoDrawFactoryBuilder.Assess(candidate, new SparkAutoDrawSourceDiscovery());
                Require(factory.state == SparkAutoDrawPlanState.Draft && factory.native?.workstationProcedure == true &&
                    !factory.sources.Any(item => item.nativeApproved),
                    "Factory workstation assessment cannot enter isolated replay. " + string.Join(" | ", factory.issues));
                engineeringRevision = SparkAutoDrawFactoryBuilder.EngineeringRevision(factory);
                Require(!string.IsNullOrEmpty(engineeringRevision), "Could not fingerprint the current Factory engineering inputs.");
                log($"Factory saved draft revision {savedFactory.SourceRevision}; state {savedFactory.State}; recorded review {savedFactory.HasRecordedReview}; approved {savedFactory.IsApproved}; edited payload {savedFactory.PayloadWasEdited}.");
                log($"Factory recipe {recipePath} ({recipeGuid}); saved plan SHA-256 {factoryFileDigest}; saved recipe SHA-256 {recipeFileDigest}.");
                log($"Factory current candidate revision {factory.revision}; bound layout {layoutPath} ({candidate.layoutGuid}); layout revision {factory.layoutRevision}; engineering revision {engineeringRevision}.");
                log($"Factory action digests: saved {SparkAutoDrawDigest.Actions(savedFactory.Steps)}; current {SparkAutoDrawDigest.Actions(factory.steps)}.");
                foreach (var step in factory.steps)
                    log($"Factory action {step.id} {step.action}; target {step.targetId}; pair {step.fromId} -> {step.toId}; dependencies {step.dependsOn}; evidence {step.evidence}.");
                string procedureDigest = ProcedureDigest(factory.steps);
                Require(factory.steps.Count == (number == 21 ? 12 : 16) && ProcedureDigest(savedFactory.Steps) == procedureDigest &&
                    ProcedureDigest(recipe.steps) == procedureDigest,
                    "The current Factory action graph differs from the saved draft or recipe beyond the layout revision.");
                log($"PASS Factory saved draft, recipe and current candidate have the same ordered actions and dependencies; procedure digest excluding layout revision {procedureDigest}.");
            }

            int placed = 0, wired = 0;
            bool unexpected = false, official = false;
            void Placed(SparkShelfItem item, SparkShelfSlot target)
            {
                if (placed >= pendingSlots.Length || target != pendingSlots[placed] || !performer.IsPerforming ||
                    flight.IsFlying || supply.IsOutputActive || !stock[Array.IndexOf(stockSlots, target)].Match(item))
                { unexpected = true; return; }
                placed++;
                log("Native original-hand stock placement " + target.SlotId + ".");
            }
            var pairs = SparkWorkstationConstruction.Wires(number);
            void Wired(SparkTerminal from, SparkTerminal to, SignalPath path)
            {
                if (wired >= pairs.Length || placed != pendingSlots.Length || !path || !performer.IsPerforming || flight.IsFlying ||
                    supply.IsOutputActive || !bindings.TryGetTerminal(pairs[wired].fromId, out var expectedFrom) ||
                    !bindings.TryGetTerminal(pairs[wired].toId, out var expectedTo) || from != expectedFrom || to != expectedTo)
                {
                    unexpected = true;
                    log($"REJECTED native wire event: from={(from ? from.name : "none")}; to={(to ? to.name : "none")}; " +
                        $"expectedIndex={wired}/{pairs.Length}; placed={placed}/{pendingSlots.Length}; path={path != null}; " +
                        $"performing={performer.IsPerforming}; airborne={flight.IsFlying}; supplyActive={supply.IsOutputActive}.");
                    return;
                }
                log("Native original-hand wire " + pairs[wired].fromId + " to " + pairs[wired].toId + " registered while isolated.");
                wired++;
            }
            void Completed(SparkLevelDefinition result)
            {
                official = result == definition && manager.SatisfiedTargetCount == definition.TargetCount && manager.HasCurrentElectricalEvaluation;
                if (official) log($"Official evaluator committed {manager.SatisfiedTargetCount}/{definition.TargetCount} at solve {manager.LastEvaluatedSolveRevision}.");
            }
            var temporary = ScriptableObject.CreateInstance<SparkNativeWiringPlan>();
            placement.ItemPlaced += Placed;
            builder.TerminalWireConnected += Wired;
            manager.LevelCompleted += Completed;
            if (capacitor) manager.ElectricalSolver.SolveCompleted += ObserveCharging;
            try
            {
                temporary.LoadDraft(factory?.native ?? new SparkNativeWiringPlan.RecordedDraft
                {
                    levelNumber = number, layoutName = prefab.name, wires = pairs, workstationProcedure = true
                });
                Require(temporary.TryApprove("Temporary Unity workstation verification", source, out reason), reason);
                Require(temporary.ReviewAuthoredRevision(definition, prefab, out reason), reason);
                if (factoryCandidate)
                {
                    Require(temporary.ReviewedRevision == factory.layoutRevision && !SparkAutoDrawRuntime.verificationPlan,
                        "Factory replay requires the exact current layout revision and an unused verification slot.");
                    temporaryFactory = ScriptableObject.CreateInstance<SparkAutoDrawPlan>();
                    temporaryFactory.name = $"Isolated Level {number} Factory verification";
                    temporaryFactory.EditorAssign(definition, prefab, factory.revision, savedFactory.AuthoredSourceGuid, factory.steps, factory.state);
                    temporaryFactory.EditorApprove("Temporary Unity workstation verification", temporary, engineeringRevision);
                    SparkAutoDrawRuntime.verificationPlan = temporaryFactory;
                    Require(hub.GetNexusConstructionPlan(out string authorityIssue) == temporary,
                        "Spark Live did not resolve the exact in-memory Factory candidate. " + authorityIssue);
                    log("PASS Spark Live resolved the current candidate through the Factory review gate in this isolated session.");
                }
                else
                {
                    var seam = typeof(SparkEngineeringControlHub).GetField("loadedPlans", BindingFlags.NonPublic | BindingFlags.Instance);
                    Require(seam != null, "The verification-only plan cache is unavailable.");
                    seam.SetValue(hub, new[] { temporary });
                }
                if (forgeControls)
                    await VerifyAssistedForge(executive, hub, manager, supply, () => wired, pairs, log);
                if (canonicalCommands)
                {
                    int prior = hub.WiringOperationRevision;
                    executive.Ask("spark start approved plan");
                    Require(hub.IsExecuting && hub.WiringOperationRevision == prior + 1,
                        "The canonical reviewed-plan command did not acquire the native hub: " + executive.LastAnswer);
                    log("PASS wire.approved | the canonical Live command started the exact revision-bound plan in the isolated review fixture.");
                    executive.Ask("spark pause drawing");
                    await Wait(() => hub.IsPaused && !supply.IsOutputActive, 35, "canonical drawing pause with isolated power");
                    int completed = hub.CompletedSteps;
                    Require(wired == 0 && arms.AreOriginalArmsResting, "The pause must occur before any wires are committed.");
                    log("PASS wire.pause | the active owner paused at the isolation boundary before a wire commit.");
                    executive.Ask("spark resume drawing");
                    Require(hub.IsExecuting && hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Running &&
                        hub.WiringOperationRevision == prior + 1 && hub.CompletedSteps == completed,
                        "Canonical resume did not reenter the same isolated operation: " + executive.LastAnswer);
                    log("PASS wire.resume | live resume returned the same native operation to Running at the same action count.");
                    executive.Ask("spark stop drawing");
                    await Wait(() => !hub.IsExecuting && !director.IsBusy && arms.AreOriginalArmsResting,
                        35, "canonical drawing cancellation and original-hand recovery");
                    Require(hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Cancelled && wired == 0 &&
                        !supply.IsOutputActive, "Canonical cancellation did not preserve the isolated, unwired bench: " + executive.LastAnswer);
                    log("PASS wire.cancel | canonical stop released native ownership with isolated power, original arms at rest and no wire commit.");
                }
                if (forge && playerBuild == null)
                {
                    int prior = hub.WiringOperationRevision;
                    executive.Ask(preview);
                    Require(executive.LastAnswer.Contains("reviewed wires", StringComparison.Ordinal), executive.LastAnswer);
                    executive.Ask("spark ability forge manual");
                    executive.Ask("spark ability forge auto mode");
                    executive.Ask(command);
                    Require(!hub.IsExecuting && hub.WiringOperationRevision == prior &&
                        (executive.LastAnswer.Contains(missingReview, StringComparison.Ordinal) ||
                        (generator || prime || absolute) && executive.LastAnswer.Contains("Review invalidated", StringComparison.Ordinal)),
                        ability + " accepted a stale preview: " + executive.LastAnswer);
                    log("PASS Mode change invalidated the " + ability + " review.");
                    executive.Ask(preview);
                    Require(executive.LastAnswer.Contains("reviewed wires", StringComparison.Ordinal), executive.LastAnswer);
                    Require(!hub.IsExecuting, "Preview unexpectedly executed a native operation.");
                    if (generator || prime || absolute)
                    {
                        executive.Ask(absolute ? "spark ability absolute native cancel" : prime ? "spark ability prime native cancel" : "spark ability generator native cancel");
                        executive.Ask(command);
                        Require(!hub.IsExecuting && hub.WiringOperationRevision == prior && executive.LastAnswer.Contains(missingReview, StringComparison.Ordinal),
                            "GENERATOR cancelled review was accepted: " + executive.LastAnswer);
                        log("PASS " + ability + " cancelled preview cannot authorize native operation.");
                        executive.Ask(preview);
                        Require(executive.LastAnswer.Contains("PREVIEW ONLY", StringComparison.Ordinal) && !hub.IsExecuting, executive.LastAnswer);
                        log($"PASS omega.{ability.ToLowerInvariant()}_native_cancel | cancelled review could not execute; the native owner remained idle.");
                    }
                    log($"PASS omega.{(ability == "FORGE" ? "forge_plan" : ability.ToLowerInvariant() + "_native_plan")} | reviewed native preview did not acquire the tool.");
                    log("PASS " + ability + " preview; explicitly launching reviewed native operation.");
                }
                if (forge) arms.ResetRetractionAudit();
                int wiresBeforeAuto = wired;
                bool[] beforeConnections = null;
                bool[] ReadReviewedConnections() => pairs.Select(pair =>
                {
                    Require(bindings.TryGetTerminal(pair.fromId, out var a), "Missing reviewed source: " + pair.fromId);
                    Require(bindings.TryGetTerminal(pair.toId, out var b), "Missing reviewed destination: " + pair.toId);
                    Require(a && b && manager.CircuitSystem, "Live connection evidence unavailable.");
                    return manager.CircuitSystem.HasConnectionBetween(a, b);
                }).ToArray();
                var cancellationLayout = manager.LayoutLoader.ActiveLayout;
                if (cancelAbsolute)
                {
                    Require(pendingSlots.Length == 0 && manager.CircuitSystem,
                        "Cancellation fixture requires the authored preinstalled Level 25 components.");
                    beforeConnections = ReadReviewedConnections();
                    Require(beforeConnections.All(present => !present), "Use the fresh unwired verification layout.");
                }
                if (playerBuild != null)
                    await playerBuild();
                else if (nexusContinue)
                    await VerifyNexusContinue(executive, hub, log);
                else
                    executive.Ask(command);
                Require(hub.IsExecuting, executive.LastAnswer);
                if (forgeControls)
                {
                    log("PASS omega.forge_auto | explicit reviewed Auto dispatch acquired the native hub.");
                    int operation = hub.WiringOperationRevision;
                    executive.Ask("spark ability forge pause");
                    await Wait(() => hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Paused,
                        40, "FORGE safe pause at the native action boundary");
                    int pausedCount = hub.CompletedSteps;
                    await Task.Delay(500);
                    Require(hub.IsExecuting && hub.WiringOperationRevision == operation && hub.CompletedSteps == pausedCount,
                        "FORGE pause did not retain ownership and hold the action count.");
                    log("PASS omega.forge_pause | native action count held at the safe boundary.");
                    executive.Ask("spark ability forge resume");
                    Require(hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Running &&
                        hub.WiringOperationRevision == operation, "FORGE did not resume the same native operation.");
                    log("PASS omega.forge_resume | the same reviewed operation resumed.");
                }
                if (cancelAbsolute)
                {
                    var coordinator = executive.GetComponent<SparkSuperAbilityDirector>();
                    Require(coordinator, "ABSOLUTE coordinator missing.");
                    await Wait(() => !hub.IsExecuting || wired != 0 ||
                        (director.IsBusy && performer.IsPerforming && arms.IsActive && !supply.IsOutputActive),
                        90, "active original-arm action before first wire commit");
                    Require(hub.IsExecuting && director.IsBusy && performer.IsPerforming && arms.IsActive &&
                        wired == 0 && !supply.IsOutputActive && beforeConnections.SequenceEqual(ReadReviewedConnections()),
                        "No verified pre-commit cancellation window; test did not exercise active construction.");
                    log($"Active cancellation window: stage={performer.Stage}; original arm active={arms.IsActive}; " +
                        $"wire events={wired}; supply active={supply.IsOutputActive}; topology={manager.CircuitSystem.TopologyVersion}.");
                    executive.Ask("spark ability absolute native cancel");
                    log("Cancellation response: " + executive.LastAnswer);
                    Require(executive.LastAnswer.Contains("cancellation requested", StringComparison.OrdinalIgnoreCase),
                        "ABSOLUTE did not acknowledge active cancellation.");
                    await Wait(() => !hub.IsExecuting && !director.IsBusy && !performer.IsPerforming &&
                        arms.AreOriginalArmsResting && !arms.IsActive && !flight.IsMoving,
                        35, "cancelled original-arm recovery");
                    int cancelledRevision = hub.WiringOperationRevision;
                    void CheckStopped()
                    {
                        Require(manager.ActiveLevel == definition && manager.LayoutLoader.ActiveLayout == cancellationLayout,
                            "Context changed during cancellation observation.");
                        Require(hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Cancelled && !hub.IsExecuting &&
                            !director.IsBusy && !performer.IsPerforming && arms.AreOriginalArmsResting && !arms.IsActive && !flight.IsMoving,
                            "Native cancellation did not remain physically settled.");
                        Require(hub.WiringOperationRevision == cancelledRevision && wired == 0 && placed == 0 && !unexpected &&
                            !official && !supply.IsOutputActive && beforeConnections.SequenceEqual(ReadReviewedConnections()),
                            "Unexpected construction, power or operation change after cancellation.");
                        Require(!coordinator.AbsoluteNativeAutomaticVerified, "Cancelled workflow falsely certified completion.");
                    }
                    var observation = System.Diagnostics.Stopwatch.StartNew();
                    while (observation.Elapsed.TotalSeconds < 2)
                    {
                        CheckStopped();
                        await Task.Delay(25);
                    }
                    CheckStopped();
                    executive.Ask(verification);
                    Require(executive.LastAnswer.Contains("cancellation requested", StringComparison.OrdinalIgnoreCase) &&
                        !executive.LastAnswer.Contains("AUDIT VERIFIED", StringComparison.OrdinalIgnoreCase),
                        "Cancelled status not retained: " + executive.LastAnswer);
                    log("Final status: " + executive.LastAnswer);
                    CheckStopped();
                    log($"Cancellation audit: wires={wired}; original arms resting={arms.AreOriginalArmsResting}; " +
                        $"flight moving={flight.IsMoving}; supply active={supply.IsOutputActive}; " +
                        $"topology={manager.CircuitSystem.TopologyVersion}; automatic audit verified={coordinator.AbsoluteNativeAutomaticVerified}.");
                    log("PASS ABSOLUTE cancelled during native original-arm action before first wire commit; no subsequent action during observation, reviewed connections unchanged, isolated power and physical rest verified.");
                    return;
                }
                await Wait(() => !hub.IsExecuting, 420, "complete original-hand workstation replay");
                if (adaptive)
                    log($"Adaptive Body observed {adaptive.NativeActionsStarted - bodyStarted} native actions and " +
                        $"verified {adaptive.NativeActionsVerified - bodyVerified} completions.");
                if (forge && number == 21)
                    log("Level 21 ground-route audit: " + (string.IsNullOrEmpty(performer.WorkstationGroundAudit)
                        ? "No ground route recorded for the last native wire." : performer.WorkstationGroundAudit));
                if (forge)
                    log($"Original-arm withdrawal audit: completed={arms.CompletedRightRetractions}; " +
                        $"tableSamples={arms.TableRetractionSamples}; unsafeSamples={arms.TableRetractionPenetrations}; " +
                        $"minClearance={arms.MinimumRetractionClearance:F4} m; resting={arms.IsRightArmResting}; " +
                        $"airborne={flight.IsFlying}; lastArmDiagnostic={arms.LastError}.");
                Require(hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Completed,
                    hub.LastMessage + $" Verified stock events {placed}/{pendingSlots.Length}, grounded wires {wired}/{pairs.Length}.");
                Require(!unexpected && official && placed == pendingSlots.Length && wired == pairs.Length && arms.IsRightArmResting,
                    "The native action audit did not agree with the official evaluator.");
                if (capacitor)
                {
                    Require(chargeSteps >= 3 && lastChargeVoltage > firstChargeVoltage + .25f &&
                            capacitor.ElectricalState.Voltage >= 4.75f,
                        "The capacitor did not demonstrably wake and charge across live solver steps.");
                    log($"PASS Level 21 transient woke on the wired and powered circuit: {chargeSteps} " +
                        $"changing native solves, {firstChargeVoltage:F3} V to {lastChargeVoltage:F3} V before completion.");
                }
                if (factoryCandidate)
                {
                    await Wait(() => arms.AreOriginalArmsResting && !arms.IsActive && !flight.IsFlying && !flight.IsMoving &&
                        (manager.HasCurrentElectricalEvaluation || hub.RefreshCompletedWorkstationReadback(temporary, manager)),
                        20, "Factory physical rest and current electrical evaluation");
                    // The native workstation combines activation and objective verification into one checked action.
                    int nativeSteps = factory.steps.Count - 1;
                    Require(hub.TotalSteps == nativeSteps && hub.CompletedSteps == nativeSteps && ReadReviewedConnections().All(present => present) &&
                        bindings.TryGetComponent("Power_Switch", out var powerSwitch) && powerSwitch is SparkSwitch control && control.IsClosed &&
                        (number == 21 || bindings.TryGetComponent("Power_Switch_B", out var secondary) && secondary is SparkSwitch other && !other.IsClosed) &&
                        supply.IsOutputActive && manager.IsCompleted && manager.SatisfiedTargetCount == definition.TargetCount,
                        "The exact Factory candidate lacks a verified native action, connection, switch, supply or official objective.");
                    log($"PASS Factory Level {number} exact current candidate revision {factory.revision}. {factory.steps.Count} authored actions; " +
                        $"{hub.CompletedSteps}/{hub.TotalSteps} native steps; switch closed; output active; official {manager.SatisfiedTargetCount}/{definition.TargetCount}; " +
                        $"evaluator revision {manager.LastEvaluatedSolveRevision}; solver revision {manager.ElectricalSolver.CompletedSolveRevision}.");
                }
                if (forge)
                {
                    if (number == 21)
                        Require(arms.CompletedRightRetractions >= pairs.Length - wiresBeforeAuto && arms.TableRetractionSamples > 0 &&
                            arms.TableRetractionPenetrations == 0,
                            "Level 21 original-arm withdrawal clearance audit did not pass.");
                    await Wait(() => arms.AreOriginalArmsResting && !arms.IsActive && !flight.IsFlying && !flight.IsMoving &&
                        (manager.HasCurrentElectricalEvaluation || number == 21 &&
                            hub.RefreshCompletedWorkstationReadback(temporary, manager)), 20, "FORGE physical rest and official evaluation");
                    log($"Final electrical readback: current={manager.HasCurrentElectricalEvaluation}; " +
                        $"evaluated={manager.LastEvaluatedSolveRevision}; solve={manager.ElectricalSolver.CompletedSolveRevision}; " +
                        $"objectives={manager.SatisfiedTargetCount}/{definition.TargetCount}.");
                    if (absolute)
                    {
                        var coordinator = executive.GetComponent<SparkSuperAbilityDirector>();
                        Require(coordinator, "Native ABSOLUTE coordinator missing.");
                        await Wait(() => coordinator.AbsoluteNativeAutomaticVerified, 25, "ABSOLUTE automatic independent audit before status request");
                        log("PASS automatic audit before status request: " + coordinator.AbsoluteNativeAutomaticEvidence);
                    }
                    if (playerBuild == null)
                    {
                        executive.Ask(verification);
                        Require(executive.LastAnswer.Contains("Native reviewed actions completed; original arms at rest.", StringComparison.Ordinal) &&
                            executive.LastAnswer.Contains("Official mission complete.", StringComparison.Ordinal),
                            "FORGE did not independently report native and official completion: " + executive.LastAnswer);
                        if (prime || absolute) Require(executive.LastAnswer.Contains("PRIME VERIFIED 3/3", StringComparison.Ordinal) && executive.LastAnswer.Contains($"live electrical connection audit {pairs.Length}/{pairs.Length}", StringComparison.Ordinal), "PRIME independent circuit audit failed: " + executive.LastAnswer);
                        log("PASS " + ability + " Live route verified: " + executive.LastAnswer);
                        log($"PASS omega.{(ability == "FORGE" ? "forge_verify" : ability.ToLowerInvariant() + "_native_status")} | current official objective and owner evidence.");
                        if (generator || prime || absolute)
                            log($"PASS omega.{ability.ToLowerInvariant()}_native_approve | reviewed dispatch completed the authored native recipe.");
                    }
                    if (canonicalCommands)
                    {
                        var coordinator = executive.GetComponent<SparkSuperAbilityDirector>();
                        await Wait(() => coordinator.ForgeRibbon == "FORGE IDLE", 20, "completed FORGE history record");
                        executive.Ask("spark ability forge history");
                        Require(executive.LastAnswer.Contains("Native reviewed operation dispatched", StringComparison.Ordinal) &&
                            executive.LastAnswer.Contains("Official mission complete.", StringComparison.Ordinal) &&
                            manager.SatisfiedTargetCount == definition.TargetCount && !hub.IsExecuting,
                            "FORGE history does not match completed native and official evidence: " + executive.LastAnswer);
                        log("PASS omega.forge_history | native dispatch and independent official completion are present in live history.");
                    }
                }
                log($"PASS Level {number} native workstation: {placed} original-hand placements, {initialStock} authored initial items, " +
                    $"{wired}/{pairs.Length} wires and official {definition.TargetCount}/{definition.TargetCount}. Review revision {temporary.ReviewedRevision}.");
                if (afterVerified != null)
                {
                    // Follow-up engineering actions have their own counters and acceptance checks.
                    builder.TerminalWireConnected -= Wired;
                    await afterVerified();
                }
            }
            finally
            {
                placement.ItemPlaced -= Placed;
                builder.TerminalWireConnected -= Wired;
                manager.LevelCompleted -= Completed;
                if (capacitor) manager.ElectricalSolver.SolveCompleted -= ObserveCharging;
                if (hub.IsExecuting) hub.CancelAutomation();
                if (temporaryFactory)
                {
                    SparkAutoDrawRuntime.verificationPlan = null;
                    Object.DestroyImmediate(temporaryFactory);
                }
                hub.Reload();
                Object.Destroy(temporary);
                bool preserved = Checkpoint(checkpointKey) == checkpoint;
                log(preserved ? "PASS Campaign checkpoint unchanged." : "FAIL Campaign checkpoint changed during workstation verification.");
                Require(preserved, "The workstation replay changed the persistent campaign checkpoint.");
                if (factoryCandidate)
                {
                    var recipe = SparkAutoDrawFactoryBuilder.GetRecipe(number);
                    Require(savedFactory && recipe && !savedFactory.HasRecordedReview && !savedFactory.IsApproved &&
                        !savedFactory.PayloadWasEdited && !EditorUtility.IsDirty(savedFactory) && !EditorUtility.IsDirty(recipe) &&
                        FileDigest(factoryPath) == factoryFileDigest && FileDigest(recipePath) == recipeFileDigest,
                        "A saved Factory plan or recipe changed during the isolated replay.");
                    log("PASS Saved Factory plan and recipe SHA-256 unchanged. Saved draft remains unapproved.");
                }
            }
        }


        private static async Task VerifyAssistedForge(SparkProExecutive executive, SparkEngineeringControlHub hub,
            LevelGamePlayManager manager, SparkPowerSupply supply,
            Func<int> wires, IReadOnlyList<SparkNativeWiringPlan.WireStep> pairs, Action<string> log)
        {
            if (supply.IsOutputActive)
            {
                executive.Ask("spark ability forge plan");
                Require(!hub.IsExecuting && executive.LastAnswer.Contains("reviewed wires 6", StringComparison.Ordinal), executive.LastAnswer);
                executive.Ask("spark ability forge auto");
                Require(hub.IsExecuting, executive.LastAnswer);
                executive.Ask("spark ability forge pause");
                await Wait(() => hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Paused && !supply.IsOutputActive,
                    30, "first native FORGE isolation boundary");
                Require(wires() == 0, "FORGE must isolate power before collecting the Assisted evidence.");
                executive.Ask("spark ability forge cancel");
                var arms = executive.GetComponent<SparkTelescopicArms>();
                Require(!hub.IsExecuting && hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Cancelled &&
                    arms.AreOriginalArmsResting && !supply.IsOutputActive && wires() == 0, executive.LastAnswer);
                log("PASS omega.forge_cancel | cancelled the actual paused owner with isolated power, zero new wires and original arms at rest.");
            }
            Require(!supply.IsOutputActive && wires() == 0, "Assisted verification requires the actual isolated, unwired bench.");
            executive.Ask("spark ability forge assisted");
            Require(hub.Mode == SparkEngineeringControlHub.OperatingMode.Assisted, executive.LastAnswer);
            foreach (var (id, phrase) in new[] { ("forge_inventory", "inventory"), ("forge_inspect", "inspect"), ("forge_repair_preview", "repair preview") })
            {
                executive.Ask("spark ability forge " + phrase);
                Require(!hub.IsExecuting && wires() == 0 &&
                    executive.LastAnswer.Contains(phrase == "inspect" ? "6 reviewed wires" : "reviewed wires 6", StringComparison.Ordinal),
                    executive.LastAnswer);
                log("PASS omega." + id + " | actual authored reviewed requirements and idle native owner.");
            }
            for (int i = 0; i < 2; i++)
            {
                var arms = executive.GetComponent<SparkTelescopicArms>();
                int withdrawals = arms.CompletedRightRetractions;
                int penetrations = arms.TableRetractionPenetrations;
                bool forge = i == 1;
                string expected = pairs[i].fromId + " -> " + pairs[i].toId;
                executive.Ask(forge ? "spark ability forge suggest" : "spark suggest next wire");
                Require(hub.PendingStep == expected && !hub.IsExecuting && wires() == i, executive.LastAnswer);
                log("PASS " + (forge ? "omega.forge_suggest" : "wire.suggest") + " | exact native pending pair " + expected);
                if (!forge)
                {
                    executive.Ask("spark show me where the source terminal is");
                    var character = executive.GetComponent<SparkProCharacter>();
                    Require(manager.LayoutLoader.ActiveBindings.TryGetTerminal(pairs[i].fromId, out var terminal) &&
                        character.FocusTarget == terminal.transform && !hub.IsExecuting, executive.LastAnswer);
                    log("PASS wire.source | native character points at the exact reviewed source terminal.");
                }
                int revision = hub.WiringOperationRevision;
                executive.Ask(forge ? "spark ability forge approve" : "spark approve suggested wire");
                Require(hub.IsExecuting && hub.WiringOperationRevision == revision + 1, executive.LastAnswer);
                await Wait(() => !hub.IsExecuting, 90, "one explicitly approved original-hand wire");
                await Wait(() => arms.AreOriginalArmsResting, 25, "approved wire safe original-hand rest");
                var bindings = manager.LayoutLoader.ActiveBindings;
                Require(hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Completed && wires() == i + 1 &&
                    bindings.TryGetTerminal(pairs[i].fromId, out var source) &&
                    bindings.TryGetTerminal(pairs[i].toId, out var target) &&
                    manager.CircuitSystem.HasConnectionBetween(source, target) && !supply.IsOutputActive,
                    "Exactly one reviewed native wire with isolated power is required.");
                Require(arms.CompletedRightRetractions > withdrawals && arms.TableRetractionPenetrations == penetrations,
                    "Assisted native withdrawal did not clear its collision audit.");
                log("PASS " + (forge ? "omega.forge_approve" : "wire.approve") + " | verified isolated native pair and original hand rest.");
                if (forge)
                    await Wait(() => executive.GetComponent<SparkSuperAbilityDirector>().ForgeRibbon == "FORGE IDLE",
                        20, "FORGE Assisted owner release");
            }
            executive.Ask("spark ability forge auto mode");
            Require(hub.Mode == SparkEngineeringControlHub.OperatingMode.Auto, executive.LastAnswer);
        }

        private static async Task VerifyNexusContinue(SparkProExecutive executive, SparkEngineeringControlHub hub, Action<string> log)
        {
            using var context = new SparkNexusContext(executive);
            var command = SparkNexusCatalog.Native().Single(entry => entry.Id == "wire.continue");
            var start = new SparkNexusWorkflow(executive, context);
            int original = hub.WiringOperationRevision;
            start.Start(command, "");
            Require(start.Stage == NexusStage.AwaitingApproval && !hub.IsExecuting && hub.WiringOperationRevision == original,
                "Continue must ask for approval before starting the reviewed plan. " + start.Detail);
            start.Confirm();
            Require(start.Stage == NexusStage.Running && hub.IsExecuting && hub.WiringOperationRevision == original + 1,
                "Continue did not start the reviewed plan with a new owner revision. " + start.Detail);
            log("PASS NEXUS Continue used explicit approval and started the exact reviewed native plan.");

            executive.Ask("spark pause drawing");
            await Wait(() => hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Paused, 35, "Pause at an official native action boundary");
            var resume = new SparkNexusWorkflow(executive, context);
            resume.Start(command, "");
            Require(resume.Stage == NexusStage.AwaitingApproval && hub.IsPaused, "Continue must keep the existing operation paused until confirmed. " + resume.Detail);
            resume.Confirm();
            Require(resume.Stage == NexusStage.Running && hub.IsExecuting && !hub.IsPaused && hub.WiringOperationRevision == original + 1,
                "Continue did not resume the same paused native owner. " + resume.Detail);
            log("PASS wire.continue | NEXUS required consent both before start and before resuming the same paused native owner.");
        }

        private static string ProcedureDigest(System.Collections.Generic.IEnumerable<SparkAutoDrawStep> steps) =>
            SparkAutoDrawDigest.Actions(steps.Select(step =>
            {
                var copy = JsonUtility.FromJson<SparkAutoDrawStep>(JsonUtility.ToJson(step));
                copy.layoutRevision = null;
                return copy;
            }));

        private static string FileDigest(string path)
        {
            using var stream = File.OpenRead(path);
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
        }

        private static string Checkpoint(string key) => key != null && PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;

        private static async Task Wait(Func<bool> ready, int seconds, string label)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (!ready())
            {
                if (clock.Elapsed.TotalSeconds > seconds) throw new TimeoutException(label);
                await Task.Delay(25);
            }
        }

        private static void Require(bool condition, string reason)
        {
            if (!condition) throw new InvalidOperationException(reason);
        }
    }
}
