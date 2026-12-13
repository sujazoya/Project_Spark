using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AAAUI.VFX;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.Circuit;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.Shelf;
using ProjectSpark.UIManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using Unity.Profiling;
using Object = UnityEngine.Object;
using BoardAction = ProjectSpark.Gameplay.SparkLevel100Process.ConstructionAction;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static class SparkFlightLevel20Verification
    {
        private const string Preview = "draw real wire from SwitchOutput to R_LTOP_Input";

        private static async Task VerifyReviewedCommissioning(int slot, LevelGamePlayManager manager, SparkProExecutive executive,
            SparkEngineeringControlHub hub, SparkAINativeSignalWirePort port, Action<string> log, bool verifyMatrix,
            bool verifyProductionCandidate, bool captureAuthorityReplay)
        {
            foreach (var reward in Object.FindObjectsByType<SparkLevelRewardBridge>(FindObjectsSortMode.None)) reward.enabled = false;
            using var progression = new SerializedObject(manager.LevelProgression);
            string key = progression.FindProperty("saveKey").stringValue;
            Require(!string.IsNullOrEmpty(key), "The campaign checkpoint key could not be resolved.");
            string Checkpoint() => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;
            string before = Checkpoint();
            Require(manager.StartLevel(slot), "The authored starter scene did not load.");
            await Wait(() => manager.ActiveLevel && manager.ActiveLevel.LevelNumber == 1 && port.IsConfigured &&
                manager.HasCurrentElectricalEvaluation, "authored starter level and native tools");
            var level = manager.ActiveLevel;
            var prefab = manager.LayoutLoader.ActiveSourcePrefab;
            Require(level.Description.Contains("Turn the supply on after wiring to light the LED.", StringComparison.Ordinal),
                "The authored instruction to activate power after wiring could not be verified.");
            Require(SparkUniversalConstructionEditor.TryReadMissionWires(level, prefab, out var wires, out string evidence, out string issue), issue);
            Require(port.TryFindPlayerBuilder(out var builder, out issue), issue);
            string supplyId = level.PowerSources.Single().SourceName;
            Require(manager.LayoutLoader.ActiveLayout.SceneBindings.TryGetComponent(supplyId, out var component) && component is SparkPowerSupply,
                "The authored supply does not resolve to the native controller.");
            var supply = (SparkPowerSupply)component;
            var arms = executive.GetComponent<SparkTelescopicArms>();
            Require(arms && arms.BindRig() && arms.AreOriginalArmsResting, "The starter's original arms are unavailable.");
            arms.ResetRetractionAudit();
            const string storedPath = "Assets/Resources/SparkNativeWirePlans/Level_001_NativeWiring_Reviewed.asset";
            byte[] storedBytes = verifyProductionCandidate ? File.ReadAllBytes(storedPath) : null;
            if (verifyProductionCandidate)
            {
                var stored = AssetDatabase.LoadAssetAtPath<SparkNativeWiringPlan>(storedPath);
                Require(stored && stored.HasRecordedApproval, "The recorded Level 1 approval could not be inspected.");
                log($"Saved Level 1 review | revision={stored.ReviewedRevision}; current={stored.ValidateStoredAuthoredRevision(out string reason)}; {reason}");
                Require(hub.GetNexusConstructionPlan(out string blocker) == null, "The stale native review unexpectedly resolved.");
                log("PASS Actual production plan resolver rejected the saved stale approval. " + blocker);
            }
            var cache = typeof(SparkEngineeringControlHub).GetField("loadedPlans", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Require(cache != null, "The native plan cache could not be isolated.");
            var old = cache.GetValue(hub);
            var trial = ScriptableObject.CreateInstance<SparkNativeWiringPlan>();
            int registrations = 0;
            bool wiredWhilePowered = false;
            void Observe(SparkTerminal from, SparkTerminal to, SignalPath path)
            {
                if (!path || !manager.CircuitSystem.HasConnectionBetween(from, to)) return;
                registrations++;
                wiredWhilePowered |= supply.IsOutputActive;
            }
            builder.TerminalWireConnected += Observe;
            try
            {
                trial.LoadDraft(new SparkNativeWiringPlan.RecordedDraft
                {
                    levelNumber = 1, layoutName = prefab.name, wires = wires,
                    completionSupplyId = supplyId, isolateSupplyBeforeWiring = true
                });
                Require(trial.TryApprove("Isolated v32 Play Mode review", evidence, out issue) &&
                    trial.ReviewAuthoredRevision(level, prefab, out issue), issue);
                if (verifyProductionCandidate)
                {
                    Require(trial.ValidateStoredAuthoredRevision(out issue), issue);
                    log($"Temporary candidate | revision={trial.ReviewedRevision}; source={evidence}; supply={supplyId}; " +
                        string.Join("; ", wires.Select(pair => pair.fromId + " -> " + pair.toId)));
                }
                cache.SetValue(hub, new[] { trial });
                log($"Isolated authored review for {supplyId}. Starting output {(supply.IsOutputActive ? "ON" : "OFF")}. No fixture device action.");
                executive.Ask("spark auto mode");
                executive.Ask("hey Spark draw current level");
                Require(hub.IsExecuting, executive.LastAnswer);
                await Wait(() => !hub.IsExecuting, "reviewed native commissioning", 165f);
                log($"Observed {registrations}/{wires.Length} native wires. Output {(supply.IsOutputActive ? "ON" : "OFF")}. Official {manager.SatisfiedTargetCount}/{manager.ActiveTargetCount}. " + hub.LastMessage);
                Require(hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Completed && hub.CompletedSteps == wires.Length + 2 &&
                    registrations == wires.Length && !wiredWhilePowered && supply.IsOutputActive && manager.HasCurrentElectricalEvaluation &&
                    manager.IsCompleted && manager.SatisfiedTargetCount == manager.ActiveTargetCount && !builder.IsDrawing && Checkpoint() == before,
                    "The native commissioning actions, evaluator or checkpoint did not verify. " + hub.LastMessage);
                Require(arms.AreOriginalArmsResting && arms.CompletedRightRetractions >= wires.Length &&
                        arms.TableRetractionSamples > 0 && arms.TableRetractionPenetrations == 0,
                    "The original hand did not complete all collision-checked withdrawals.");
                log($"PASS Original right hand retracted {arms.CompletedRightRetractions} times with " +
                    $"{arms.TableRetractionSamples} tabletop samples, zero penetrations and minimum clearance {arms.MinimumRetractionClearance:F4} m.");
                log("PASS Hub verified native isolation, original-hand wiring and native output activation. Official 1/1. Campaign checkpoint unchanged. Production review was not written.");
                if (captureAuthorityReplay)
                {
                    Require(ProjectSpark.GlobalServices.Identity.SparkIdentityManager.TryCaptureLevelOneReplay(manager, out var replay),
                        "The staging adapter could not read the completed native circuit.");
                    log("NATIVE LEVEL 1 REPLAY | " + replay.ToString(Newtonsoft.Json.Formatting.None));
                }
                if (verifyMatrix)
                {
                    int topology = manager.CircuitSystem.TopologyVersion;
                    executive.Ask("spark ability matrix capture");
                    log("MATRIX CAPTURE | " + executive.LastAnswer.Replace('\n', '/'));
                    executive.Ask("spark ability matrix report");
                    log("MATRIX REPORT | " + executive.LastAnswer.Replace('\n', '/'));
                    Require(executive.LastAnswer.Contains("piecewise-linear DC model", StringComparison.Ordinal) &&
                        manager.CircuitSystem.TopologyVersion == topology && Checkpoint() == before,
                        "Native MATRIX capture or isolation could not be verified.");
                }
                if (verifyProductionCandidate)
                {
                    Require(File.ReadAllBytes(storedPath).SequenceEqual(storedBytes), "The saved Level 1 review asset changed.");
                    log("PASS Saved Level 1 approval bytes unchanged. Human approval remains required for the candidate revision.");
                }
            }
            finally
            {
                builder.TerminalWireConnected -= Observe;
                if (hub.IsExecuting) hub.CancelAutomation();
                cache.SetValue(hub, old);
                Object.DestroyImmediate(trial);
            }
        }

        internal static async Task Verify(Action<string> log, string cableCase = "")
        {
            bool v19 = cableCase is "v19" or "v201-level20";
            VerifyCableGeometry(log);
            var director = Object.FindObjectsByType<SparkNativeWireDirector>(FindObjectsSortMode.None).Single();
            var manager = Object.FindFirstObjectByType<LevelGamePlayManager>();
            var executive = director.GetComponent<SparkProExecutive>();
            var character = director.GetComponent<SparkProCharacter>();
            var flight = director.GetComponent<SparkV5FlightController>();
            var auto = director.GetComponent<SparkNativeWireAutoEngineer>();
            var hub = director.GetComponent<SparkEngineeringControlHub>();
            var device = director.GetComponent<SparkEngineeringDeviceOperator>();
            var performer = director.GetComponent<SparkNativeWireCinematic>();
            var agent = director.GetComponent<NavMeshAgent>();
            var port = director.GetComponent<SparkAINativeSignalWirePort>();
            var builder = new SerializedObject(port).FindProperty("playerBuilder").objectReferenceValue as SignalWireBuilder;
            Require(manager && executive && character && flight && auto && hub && device && performer && agent && port && builder,
                "Real MainMenu components must be bound.");
            await Wait(() => executive.ActiveLevelManager == manager, "Spark Live level binding");
            executive.SetSpeakAnswers(false);
            if (manager.LevelProgression) manager.LevelProgression.enabled = false;
            var settings = new SerializedObject(manager);
            settings.FindProperty("enforceProgressionAccess").boolValue = false;
            settings.FindProperty("autoAdvanceOnCompletion").boolValue = false;
            settings.ApplyModifiedPropertiesWithoutUndo();
            int Slot(int number) => manager.GetCampaignLevelIndices().Single(index => manager.GetLevel(index).LevelNumber == number);
            if (cableCase is "v32-power1" or "v30-matrix-native" or "master-blueprint1" or "v132-replay1")
            {
                await VerifyReviewedCommissioning(Slot(1), manager, executive, hub, port, log,
                    verifyMatrix: cableCase is "v30-matrix-native" or "master-blueprint1",
                    verifyProductionCandidate: cableCase == "master-blueprint1", captureAuthorityReplay: cableCase == "v132-replay1");
                return;
            }
            if (cableCase is "v213-board100-auto" or "v213-board100-commissioning")
            {
                Require(manager.StartLevel(Slot(100)), "Native Level 100 did not load.");
                await VerifyDigitalNexusAuto(manager, executive, hub, performer, port, builder, log,
                    commissioning: cableCase == "v213-board100-commissioning");
                return;
            }
            if (cableCase == "v212-level29-backup")
            {
                Require(manager.StartLevel(Slot(29)), "Native Level 29 did not load.");
                await VerifyBackupRecipe(manager, executive, builder, log);
                return;
            }
            if (cableCase == "v23-level37-factory")
            {
                Require(manager.StartLevel(Slot(37)), "Native Level 37 did not load.");
                await ProjectSpark.AutoDrawFactory.Editor.SparkAutoDrawKelvinVerification.Verify(
                    manager, executive, hub, performer, builder, log);
                return;
            }
            if (cableCase == "v212-level37-kelvin")
            {
                Require(manager.StartLevel(Slot(37)), "Native Level 37 did not load.");
                await VerifyKelvinRecipe(manager, executive, builder, log);
                return;
            }
            if (cableCase is "v214-auto11" or "v212-auto12" or "v212-auto13" or "v212-auto14" or "v212-auto15")
            {
                int number = int.Parse(cableCase.Substring(cableCase.Length - 2), System.Globalization.CultureInfo.InvariantCulture);
                Require(manager.StartLevel(Slot(number)), $"Native Level {number} did not load.");
                await VerifyAutoReplacement(number, manager, executive, hub, director, builder, log);
                return;
            }
            if (cableCase is "v212-stock12" or "v212-stock-cancel12" or "v304-field12" or "v304-field-cancel12")
            {
                bool nativeField = cableCase.StartsWith("v304-field", StringComparison.Ordinal);
                string saveKey = null;
                if (nativeField)
                {
                    Require(manager.LevelProgression, "Native stock fixture needs a progression checkpoint to verify.");
                    using var progression = new SerializedObject(manager.LevelProgression);
                    saveKey = progression.FindProperty("saveKey")?.stringValue;
                    Require(!string.IsNullOrEmpty(saveKey), "Native stock fixture could not resolve the checkpoint key.");
                    foreach (var reward in Object.FindObjectsByType<SparkLevelRewardBridge>(FindObjectsSortMode.None)) reward.enabled = false;
                }
                string Checkpoint() => nativeField && PlayerPrefs.HasKey(saveKey) ? PlayerPrefs.GetString(saveKey) : null;
                string openingCheckpoint = Checkpoint();
                Require(manager.StartLevel(Slot(12)), "Native Level 12 did not load.");
                await VerifyPhysicalStockPlacement(12, manager, executive, director, performer, log,
                    cancelWhileHeld: cableCase is "v212-stock-cancel12" or "v304-field-cancel12", nativeField: nativeField);
                if (nativeField)
                {
                    Require(Checkpoint() == openingCheckpoint, "Native stock fixture changed the player checkpoint.");
                    log("PASS Native TELEKINETIC fixture preserved the campaign checkpoint.");
                }
                return;
            }
            bool physicalReplacement = cableCase is "v212-physical12" or "v212-physical13" or "v212-physical14" or "v212-physical15";
            if (physicalReplacement || cableCase is "v211-powered12" or "v211-powered13" or "v211-powered14" or "v211-powered15" or
                "v212-power-ready12" or "v212-power-ready13" or "v212-power-ready14" or "v212-power-ready15")
            {
                bool verifyPowerTopology = physicalReplacement || cableCase.StartsWith("v212-power-ready", StringComparison.Ordinal);
                int number = int.Parse(cableCase.Substring(cableCase.Length - 2),
                    System.Globalization.CultureInfo.InvariantCulture);
                Require(manager.StartLevel(Slot(number)), $"Native Level {number} did not load.");
                await Wait(() => SparkAILevelContext.Capture(manager).HasEvaluation && port.IsConfigured,
                    "active replacement level and native Wire Tool");
                if (verifyPowerTopology)
                {
                    var inventory = Object.FindFirstObjectByType<SparkLevelShelfController>();
                    await Wait(() => inventory && inventory.InventoryReady, "active replacement inventory");
                }
                await VerifyPoweredReplacement(number, manager, executive, hub, director, builder, log, verifyPowerTopology,
                    physicalReplacement ? performer : null);
                return;
            }
            if (cableCase == "v21-draft-dependencies")
            {
                foreach (var (number, ohms, alias, pairCount) in new[]
                    { (12, 220, "R2", 6), (13, 330, "R2", 6), (14, 330, "R_LIMIT", 6), (15, 330, "R1", 7) })
                {
                    Require(manager.StartLevel(Slot(number)), $"Native Level {number} did not load.");
                    await Wait(() => SparkAILevelContext.Capture(manager).HasEvaluation &&
                        manager.ActiveLevel.LevelNumber == number, "draft mission native evaluator");
                    var context = SparkAILevelContext.Capture(manager);
                    Require(SparkUniversalConstructionEditor.TryReadMissionWires(context.Definition,
                        manager.LayoutLoader.ActiveSourcePrefab, out var wires, out _, out string reason) &&
                        wires.Length == pairCount, reason ?? $"Expected {pairCount} ordered draft pairs.");
                    if (number is 14 or 15)
                    {
                        executive.Ask("spark preview construction");
                        Require(executive.LastAnswer.Contains($"{pairCount} authored connection candidates", StringComparison.Ordinal) &&
                            executive.LastAnswer.Contains(alias + "_Input", StringComparison.Ordinal) &&
                            !hub.IsExecuting && !builder.IsDrawing,
                            "Spark Live did not show the read-only draft preview. " + executive.LastAnswer);
                    }
                    executive.Ask("spark auto mode");
                    executive.Ask("hey Spark draw current level");
                    Require(!hub.IsExecuting && !director.IsBusy && !builder.IsDrawing &&
                        executive.LastAnswer.Contains("Construction blocked", StringComparison.Ordinal), executive.LastAnswer);
                    var draftBindings = context.Layout.SceneBindings;
                    Require(draftBindings.TryGetComponent("PowerSupply_01", out var powerPart) && powerPart is SparkPowerSupply,
                        "The authored replacement circuit needs its bound supply.");
                    var draftSupply = (SparkPowerSupply)powerPart;
                    var powerContext = new SparkInteractionContext(executive, draftSupply, SparkInteractionType.Toggle,
                        SparkToolType.Select, draftSupply.transform.position, Vector3.up, default, draftSupply.gameObject);
                    Require(draftSupply.SetOutput(false, powerContext).Succeeded && !draftSupply.IsOutputActive,
                        "The native supply could not isolate the component workstation.");
                    var slot = context.Layout.GetComponentsInChildren<SparkShelfSlot>(true)
                        .Single(candidate => candidate.SlotId == "Register_Slot_2" && candidate.Kind == SparkShelfSlotKind.Workstation);
                    var shelf = Object.FindFirstObjectByType<SparkObjectShelf>();
                    var resistor = await PlaceVerificationResistor(shelf, slot, context.Layout.transform, ohms);
                    await Wait(() => draftBindings.TryGetTerminal(alias + "_Input", out var a) &&
                        draftBindings.TryGetTerminal(alias + "_Output", out var b) && a.Owner == resistor && b.Owner == resistor,
                        "real workstation publishes both replacement resistor terminal IDs");
                    foreach (var step in wires)
                        Require(draftBindings.TryResolveLivePair(context.Layout, step.fromId, step.toId, out _, out _, out reason),
                            reason);
                    var placed = slot.InstalledItem;
                    Require(placed && shelf.TryReturnToShelf(placed), "The native shelf could not withdraw the installed resistor.");
                    Require(draftBindings.ResolveLiveTerminal(context.Layout, alias + "_Input", out _) !=
                        SparkLevelSceneBindings.TerminalResolution.Resolved,
                        "Moving the resistor away did not immediately invalidate its native binding.");
                    await Wait(() => !placed.IsMoving, "draft resistor returned to storage");
                    Require(!manager.IsCompleted && !director.IsBusy && !builder.IsDrawing,
                        "The draft dependency fixture completed a mission or created a preview.");
                    log($"PASS Level {number}: native shelf installed {ohms} ohms in {slot.SlotId}; all {pairCount} draft pairs resolve, removing the part revokes its binding, and Auto rejects the unapproved plan.");
                    if (number is 14 or 15)
                    {
                        resistor = await PlaceVerificationResistor(shelf, slot, context.Layout.transform, ohms);
                        await Wait(() => draftBindings.TryGetTerminal(alias + "_Input", out var input) && input.Owner == resistor,
                            "real workstation publishes the reinstalled resistor");
                        executive.Ask("spark manual mode");
                        var added = new List<ulong>();
                        var links = new List<SparkCircuitConnection>();
                        foreach (var step in wires)
                        {
                            Require(!draftSupply.IsOutputActive, "The supply became active during the player wiring fixture.");
                            Require(draftBindings.TryResolveLivePair(context.Layout, step.fromId, step.toId,
                                out var from, out var to, out reason), reason);
                            if (!manager.CircuitSystem.HasConnectionBetween(from, to))
                            {
                                Require(builder.BeginWire(from, WirePolarity.Positive) && builder.TryFinishTerminalWire(to),
                                    $"The native player Wire Tool rejected {step.fromId} → {step.toId}.");
                                manager.CircuitSystem.GetConnections(from, links);
                                added.Add(links.Single(link => link.Connects(from, to)).Id);
                            }
                            Require(manager.CircuitSystem.HasConnectionBetween(from, to),
                                $"The native circuit graph did not confirm {step.fromId} → {step.toId}.");
                        }
                        Require(!manager.IsCompleted, "The isolated topology fixture unexpectedly completed the level.");
                        log($"PASS Level {number}: all {pairCount} candidate connections verified in the native player circuit graph with power off.");
                        foreach (ulong connection in added)
                            Require(builder.RemoveConnectedWire(connection) && !manager.CircuitSystem.HasConnection(connection),
                                "The player Wire Tool could not remove a fixture connection.");
                        placed = slot.InstalledItem;
                        Require(placed && shelf.TryReturnToShelf(placed), "The native shelf could not return the test resistor.");
                        await Wait(() => !placed.IsMoving, "test resistor returned before changing levels");
                    }
                }
                return;
            }
            if (cableCase is "v212-board99-physical" or "v212-board99-physical-copper")
            {
                SparkLevel99Process board = null;
                try
                {
                    Require(manager.StartLevel(Slot(99)), "Native Level 99 did not load.");
                    await Wait(() => manager.ActiveLevel.LevelNumber == 99 && manager.LayoutLoader.ActiveLayout &&
                        manager.LayoutLoader.ActiveLayout.GetComponentInChildren<SparkLevel99Process>(), "live Level 99 board");
                    board = manager.LayoutLoader.ActiveLayout.GetComponentInChildren<SparkLevel99Process>();
                    await VerifyBoard99Copper(board, manager, executive, director, port, builder, log,
                        cableCase == "v212-board99-physical-copper");
                }
                finally
                {
                    if (board) board.enabled = false;
                }
                return;
            }
            if (cableCase is "v191-board100" or "v211-board100-native" or "v212-board100-physical" or
                "v212-board100-physical-batch" or "v212-board100-physical-copper")
            {
                int physicalRouteCount = cableCase switch
                {
                    "v212-board100-physical" => 1,
                    "v212-board100-physical-batch" => 4,
                    "v212-board100-physical-copper" => SparkLevel100Process.RouteCount + 1,
                    _ => 0
                };
                bool fullAssembly = cableCase == "v211-board100-native" || physicalRouteCount > 0;
                SparkLevel100Process board = null;
                try
                {
                    Require(manager.StartLevel(Slot(100)), "Native Level 100 did not load.");
                    await Wait(() => manager.ActiveLevel.LevelNumber == 100 &&
                        manager.LayoutLoader.ActiveLayout.GetComponentInChildren<SparkLevel100Process>(true),
                        "bound Level 100 board");
                    board = manager.LayoutLoader.ActiveLayout.GetComponentInChildren<SparkLevel100Process>(true);
                    Require(board.Stage == 0 && !board.Powered && board.parts.Length > 1 &&
                        board.parts[0].contact && !board.parts[0].contact.IsClosed,
                        "The test needs an empty, isolated native board.");
                    if (fullAssembly)
                    {
                        await Wait(() => board.IsConstructionReady, "initialized native board controls");
                        await VerifyBoardConstruction(board, manager, builder, log,
                            physicalRouteCount > 0 ? director : null, physicalRouteCount);
                        return;
                    }
                    int installed = board.Installed;
                    board.SelectFootprint(0);
                    board.SelectPart(1);
                    Require(!board.FitPart() && board.Installed == installed, "A wrong component was accepted.");
                    board.SelectPart(0);
                    Require(board.FitPart() && board.Solder(), "The native board rejected its authored part.");
                    Require(board.parts[0].contact.IsClosed && board.Installed == installed + 1,
                        "The native board did not register the soldered component.");
                    Require(!manager.IsCompleted, "A single board operation unexpectedly completed the level.");
                    log("PASS Level 100 board rejected the wrong part and registered the correctly fitted and soldered part.");

                    for (int i = 1; i < board.parts.Length; i++)
                    {
                        board.SelectFootprint(i);
                        board.SelectPart(i);
                        Require(board.FitPart() && board.Solder(), $"Native assembly stopped at {board.parts[i].label}.");
                    }
                    await Wait(() => board.Stage == 1 && manager.SatisfiedTargetCount >= 1, "native board assembly objective");
                    var route = board.routes.First(item => item.barrel);
                    Require(!board.TryPrepareConstructionRoute(route.id, false, out _, out _, out string reason) &&
                        reason.Contains("via", StringComparison.OrdinalIgnoreCase), "Copper was allowed before its via.");
                    Require(board.TryPrepareConstructionRoute(route.id, true, out _, out _, out reason), reason);
                    Require(board.Plated == 1 && route.barrel.IsConducting, "The native via is missing from board state.");
                    Require(board.TryPrepareConstructionRoute(route.id, false, out var from, out var to, out reason), reason);
                    Require(from == route.from && to == route.to, "Board port resolved a different route.");
                    // Board pads share the native board owner. This fixture
                    // exercises the board's guarded player path. The general AI
                    // cable port retains its same-component short protection.
                    Require(builder.BeginWire(from, WirePolarity.Positive), "The current player Wire Tool refused the board source.");
                    Require(!board.TryPrepareConstructionRoute(board.routes.Last().id, false, out _, out _, out reason) &&
                        reason.Contains("current player wire", StringComparison.OrdinalIgnoreCase),
                        "A second route changed ownership during active drawing.");
                    Require(builder.TryFinishTerminalWire(to), "The current player Wire Tool refused the board destination.");
                    await Wait(() => board.Routed == 1 && manager.CircuitSystem.HasConnectionBetween(from, to),
                        "native board copper readback");
                    Require(!manager.IsCompleted, "The fixture only completed the component placement objective.");
                    log($"PASS Level 100 placed and soldered {board.Installed} parts, verified the native assembly objective, " +
                        $"plated {route.viaId} and registered {route.id} through the native Wire Tool and board readback.");
                }
                finally
                {
                    if (builder.IsDrawing) builder.CancelWire();
                    // Flush this fixture's board checkpoint before restoring the player's previous value.
                    if (board) board.enabled = false;
                }
                return;
            }
            if (cableCase is "v19-starter" or "v19-level48" or "v20-level48" or "v20-level48-wire10" or
                "v201-level1" or "v201-level48" or "v211-level48-auto" or "v212-level48-safe")
            {
                bool safeRetraction = cableCase == "v212-level48-safe";
                bool autoMachine = cableCase == "v211-level48-auto" || safeRetraction;
                int mission = cableCase is "v19-starter" or "v201-level1" ? 1 : 48;
                Require(manager.StartLevel(Slot(mission)), $"Native Level {mission} did not start.");
                await Wait(() => executive.ActiveLevelManager == manager &&
                    SparkAILevelContext.Capture(manager).HasEvaluation && port.IsConfigured, "mission native evaluator");
                var starter = SparkAILevelContext.Capture(manager);
                var prefab = manager.LayoutLoader.ActiveSourcePrefab;
                Require(SparkUniversalConstructionEditor.TryReadMissionWires(starter.Definition, prefab,
                    out var wires, out string source, out string error), error);
                bool wire10Only = cableCase == "v20-level48-wire10";
                if (wire10Only)
                {
                    Require(wires.Length >= 10 && wires[9].fromId == "DRIVER_MOTOR_MINUS" &&
                        wires[9].toId == "PRINT_MOTOR_MINUS", "The wire-10 evidence changed.");
                    wires = new[] { wires[9] };
                    log("Isolated native wire-10 test from a fresh Level 48. The preceding nine wires are outside this fixture.");
                }
                bool testSavedPlan = cableCase == "v201-level1";
                var trial = testSavedPlan
                    ? Resources.LoadAll<SparkNativeWiringPlan>("SparkNativeWirePlans").Single(p => p.LevelNumber == 1 && p.IsApproved)
                    : ScriptableObject.CreateInstance<SparkNativeWiringPlan>();
                try
                {
                    if (testSavedPlan)
                    {
                        Require(trial.ValidateStoredAuthoredRevision(out error), error);
                        log("Using the saved Level 1 production review.");
                    }
                    else
                    {
                        if (autoMachine)
                        {
                            executive.Ask("spark auto mode");
                            executive.Ask("hey Spark draw current level");
                            Require(!hub.IsExecuting && executive.LastAnswer.Contains("Construction blocked", StringComparison.Ordinal),
                                "Production Auto Draw accepted Level 48 before temporary review.");
                            log("PASS Production Auto Draw rejected the unapproved Level 48 procedure.");
                        }
                        trial.LoadDraft(new SparkNativeWiringPlan.RecordedDraft
                        {
                            levelNumber = mission, layoutName = prefab.name, wires = wires,
                            registrationControls = autoMachine ? SparkLevel48Registration.ConstructionProcedure.ToArray() : null
                        });
                        Require(trial.TryApprove("In-memory verification fixture", source, out error), error);
                        Require(trial.ReviewAuthoredRevision(starter.Definition, prefab, out error), error);
                        var cache = typeof(SparkEngineeringControlHub).GetField("loadedPlans",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                        Require(cache != null, "The approved-plan cache is missing.");
                        cache.SetValue(hub, new[] { trial });
                    }
                    var registration = starter.Layout.GetComponentInChildren<SparkLevel48Registration>(true);
                    if (registration)
                        await Wait(() => registration.statusText &&
                            registration.CanBeginConstruction, "Level 48 native controller initialization");
                    var starterSupply = registration ? registration.source :
                        starter.Layout.GetComponentsInChildren<SparkPowerSupply>(true).Single();
                    var interaction = new SparkInteractionContext(executive, starterSupply, SparkInteractionType.Toggle,
                        SparkToolType.Select, starterSupply.transform.position, Vector3.up, default, starterSupply.gameObject);
                    if (!autoMachine && starterSupply.IsOutputActive)
                    {
                        if (registration) registration.MainPower();
                        else Require(starterSupply.SetOutput(false, interaction).Succeeded, "The starter supply did not turn off.");
                    }
                    var activeSupplies = starter.Layout.GetComponentsInChildren<SparkPowerSupply>(true)
                        .Where(supply => supply.IsOutputActive).Select(supply => supply.ObjectId).ToArray();
                    Require(autoMachine ? activeSupplies.Length > 0 : activeSupplies.Length == 0,
                        "Unexpected initial supply state for the chosen verification path: " +
                        string.Join(", ", activeSupplies));
                    executive.Ask("spark auto mode");
                    executive.Ask("hey Spark draw current level");
                    Require(hub.IsExecuting, executive.LastAnswer);
                    if (cableCase == "v201-level48" || autoMachine)
                    {
                        var seen = new System.Collections.Generic.HashSet<(int, SparkNativeWireCinematic.CableStage, bool)>();
                        int verified = 0;
                        int observedGoals = 0;
                        bool wireSevenGroundContact = false;
                        int isolationSteps = autoMachine ? 1 : 0;
                        var confirmedControls = new HashSet<string>(StringComparer.Ordinal);
                        void ObserveHub()
                        {
                            const string prefix = "Native registration confirmed ";
                            string status = hub.LastMessage;
                            if (status.StartsWith(prefix, StringComparison.Ordinal) && confirmedControls.Add(status))
                                log(status);
                        }
                        var originalArms = character.GetComponent<SparkTelescopicArms>();
                        var gripBridge = character.GetComponent<SparkTelescopicNativeWireBridge>();
                        if (safeRetraction) originalArms.ResetRetractionAudit();
                        hub.StateChanged += ObserveHub;
                        try { await Wait(() =>
                        {
                            int cableCount = Mathf.Clamp(hub.CompletedSteps - isolationSteps, 0, wires.Length);
                            while (verified < cableCount)
                            {
                                var previous = wires[verified++];
                                bool found = starter.Layout.SceneBindings.TryResolveLivePair(starter.Layout, previous.fromId,
                                    previous.toId, out var from, out var to, out _) &&
                                    manager.CircuitSystem.HasConnectionBetween(from, to);
                                Require(found, $"Wire {verified} had no authoritative topology evidence.");
                                log($"Wire {verified} {previous.fromId} → {previous.toId}: native registration verified. {director.LastStatus}");
                            }
                            int index = hub.CompletedSteps - isolationSteps;
                            if (index >= 0 && index < wires.Length && performer.IsPerforming &&
                                seen.Add((index, performer.Stage, flight.IsFlying)))
                            {
                                var step = wires[index];
                                bool cable = performer.TryMeasureHeldCable(out var connector, out float rest, out float route, out float extension);
                                var target = starter.Layout.SceneBindings.TryGetTerminal(step.toId, out var destination)
                                    ? destination.transform.position.ToString("F3") : "unresolved";
                                bool hand = originalArms.TrySampleRightContact(out var gripTarget, out var wrist, out var fingertip);
                                if (safeRetraction && index == 6 && !flight.IsFlying && agent.isOnNavMesh &&
                                    (performer.Stage is SparkNativeWireCinematic.CableStage.Attached or SparkNativeWireCinematic.CableStage.Release) &&
                                    hand && gripBridge.IsContactActive && destination &&
                                    Vector3.Distance(fingertip, destination.transform.position) <= originalArms.ContactTolerance)
                                    wireSevenGroundContact = true;
                                log($"Wire {index + 1} {step.fromId} → {step.toId}: {performer.Stage}; " +
                                    $"{(flight.IsFlying ? "flight" : agent.isActiveAndEnabled && agent.isOnNavMesh ? "ground" : "stationary")}; " +
                                    $"root {character.transform.position:F3}, facing {character.transform.rotation.eulerAngles:F1}, " +
                                    $"shoulder {character.GetAnchor("Shoulder_R").position:F3}, elbow {character.GetAnchor("Elbow_R").position:F3}, " +
                                    $"wrist {character.GetAnchor("Wrist_R").position:F3}, destination {target}, reach {originalArms.MaximumReach:F3} m" +
                                    (hand && gripBridge && gripBridge.IsContactActive
                                        ? $"; contact {gripBridge.ContactState}, goal {gripTarget:F4}, wrist {wrist:F4}, fingertip {fingertip:F4}, gap {Vector3.Distance(gripTarget, fingertip):F4} m"
                                        : "") +
                                    (cable ? $"; connector {connector:F4}, cable {route:F3}/{rest:F3} m, extension {extension:F3}" : "") +
                                    $"; native preview {builder.IsDrawing}, frame {Time.unscaledDeltaTime * 1000f:F1} ms.");
                            }
                            if (autoMachine && manager.SatisfiedTargetCount > observedGoals)
                            {
                                observedGoals = manager.SatisfiedTargetCount;
                                log($"PASS Level 48 official evaluator {observedGoals}/6 during AI device operation.");
                            }
                            return !hub.IsExecuting;
                        }, "complete Level 48 sequence", 540f); }
                        finally { hub.StateChanged -= ObserveHub; }
                        if (safeRetraction)
                        {
                            var table = director.Workbench;
                            Require(table && table.TryGetTabletop(out _), "The original physical tabletop is unavailable.");
                            log($"Retraction swept-envelope audit: {originalArms.CompletedRightRetractions} completed, " +
                                $"{originalArms.TableRetractionSamples} samples, {originalArms.TableRetractionPenetrations} penetrations, " +
                                $"minimum signed clearance {originalArms.MinimumRetractionClearance:F4} m.");
                        }
                        log("Final motion: " + flight.LastApproachReport);
                        Require(verified == wires.Length, $"Level 48 stopped after {verified}/{wires.Length}: {hub.LastMessage} {director.LastStatus}");
                        if (autoMachine)
                        {
                            Require(hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Completed &&
                                hub.CompletedSteps == hub.TotalSteps && confirmedControls.Count == trial.RegistrationControls.Count &&
                                manager.IsCompleted && manager.SatisfiedTargetCount == 6 && manager.HasCurrentElectricalEvaluation,
                                $"Reviewed autonomous procedure did not complete: {hub.LastMessage}");
                            log($"PASS Level 48 all {confirmedControls.Count} native control steps confirmed by the reviewed Auto plan.");
                            if (safeRetraction)
                            {
                                Require(originalArms.CompletedRightRetractions == wires.Length &&
                                    originalArms.TableRetractionSamples > 0 &&
                                    originalArms.TableRetractionPenetrations == 0 &&
                                    originalArms.MinimumRetractionClearance > 0f &&
                                    originalArms.IsRightArmResting && !gripBridge.IsContactActive && !builder.IsDrawing &&
                                    wireSevenGroundContact,
                                    "Clearance, rest, grip release or grounded original-hand wire 7 failed.");
                                log("PASS Level 48 wire 7 original-hand contact while grounded.");
                                log("PASS Level 48 safe original-hand retraction with zero table penetrations and native grip released.");
                            }
                        }
                    }
                    else if (mission == 48 && !wire10Only)
                    {
                        var step = wires[3];
                        Require(step.toId == "SENSOR_GND" &&
                            starter.Layout.SceneBindings.TryResolveLivePair(starter.Layout, step.fromId, step.toId,
                                out _, out _, out _), "The Level 48 regression must use the authored fourth wire.");
                        var sampledStages = new System.Collections.Generic.HashSet<SparkNativeWireCinematic.CableStage>();
                        var originalArms = character.GetComponent<SparkTelescopicArms>();
                        await Wait(() =>
                        {
                            if (hub.CurrentAction.StartsWith("4/", StringComparison.Ordinal) && performer.IsPerforming &&
                                sampledStages.Add(performer.Stage))
                            {
                                performer.TryMeasureNativeMotion(out var motion);
                                if (performer.TryMeasureHeldCable(out var grip, out float rest, out float route, out _))
                                    log($"Wire 4 {performer.Stage}: root {character.transform.position:F3}, " +
                                        $"NavMesh {agent.isOnNavMesh}, flight {flight.IsFlying}, " +
                                        $"shoulder {character.GetAnchor("Shoulder_R").position:F3}, " +
                                        $"elbow {character.GetAnchor("Elbow_R").position:F3}, wrist {character.GetAnchor("Wrist_R").position:F3}, " +
                                        $"index {character.GetAnchor("FingerTip0_R").position:F3}, cable end {grip:F3}, " +
                                        $"extension ratio {motion.ExtensionRatio:F3}, maximum reach {originalArms.MaximumReach:F3} m, " +
                                        $"cable {route:F3}/{rest:F3} m, cable contacts {motion.CableContacts}.");
                            }
                            return !hub.IsExecuting || hub.CompletedSteps >= 4;
                        }, "previously failing Level 48 wire 4", 180f);
                        Require(starter.Layout.SceneBindings.TryResolveLivePair(starter.Layout, step.fromId, step.toId,
                            out var sourcePin, out var sensorGround, out error) &&
                            manager.CircuitSystem.HasConnectionBetween(sourcePin, sensorGround),
                            $"Wire 4 regression at {step.toId}: {hub.LastMessage} {director.LastStatus}");
                        log($"PASS Targeted Level 48 wire 4. Native circuit registered {step.fromId} → {step.toId} at {sensorGround.transform.position:F3}.");
                    }
                    if (cableCase == "v20-level48")
                    {
                        Require(wires.Length >= 10, "Level 48 needs an authored wire 10.");
                        var step = wires[9];
                        Require(step.fromId == "DRIVER_MOTOR_MINUS" || step.toId == "DRIVER_MOTOR_MINUS",
                            "Wire 10 no longer references the recorded connector.");
                        await Wait(() => !hub.IsExecuting || hub.CompletedSteps >= 10, "the Level 48 wire 10", 280f);
                        log(hub.CompletedSteps < 9 ? "Earlier native failure before wire 10: " + director.LastStatus :
                            "Wire 10 native status: " + director.LastStatus);
                        log("Wire 10 flight diagnostics: " + flight.LastApproachReport);
                        Require(starter.Layout.SceneBindings.TryResolveLivePair(starter.Layout, step.fromId, step.toId,
                            out var sourcePin, out var destinationPin, out error) &&
                            manager.CircuitSystem.HasConnectionBetween(sourcePin, destinationPin),
                            $"Level 48 wire 10 {step.fromId} → {step.toId}: {hub.LastMessage} {director.LastStatus}");
                        log($"PASS Level 48 wire 10 {step.fromId} → {step.toId} registered in SparkCircuitSystem.");
                    }
                    await Wait(() => !hub.IsExecuting, $"Level {mission}'s physical cables", mission == 1 ? 100f : 420f);
                    if (wire10Only) log("Wire 10 native status: " + director.LastStatus + "\nFlight geometry: " + flight.LastApproachReport);
                    foreach (var step in wires)
                    {
                        Require(starter.Layout.SceneBindings.TryResolveLivePair(starter.Layout, step.fromId, step.toId,
                            out var a, out var b, out error), error);
                        Require(manager.CircuitSystem.HasConnectionBetween(a, b), hub.LastMessage + " " + director.LastStatus);
                    }
                    log($"PASS Level {mission} exact command registered {wires.Length}/{wires.Length} native wires.");
                    if (wire10Only) return;
                    if (mission == 1)
                    {
                        Require(starterSupply.SetOutput(true, interaction).Succeeded, "The starter supply did not turn on.");
                        await Wait(() => manager.IsFailed || manager.SatisfiedTargetCount == 1 && manager.IsCompleted,
                            "starter's official objective");
                        Require(manager.SatisfiedTargetCount == 1 && manager.IsCompleted,
                            $"Starter result {manager.SatisfiedTargetCount}/1, failure {manager.LastFailureReason}.");
                        log($"PASS Starter native wiring and evaluator 1/1. Review revision {trial.ReviewedRevision}.");
                    }
                    else
                    {
                        Require(registration, "The Level 48 registration controller is missing.");
                        if (!autoMachine) await VerifyRegistrationMission(registration, manager, log);
                        log(autoMachine
                            ? $"PASS Level 48 autonomous native wiring and machine operation at 6/6. Review revision {trial.ReviewedRevision}."
                            : $"PASS Level 48 native wiring and evaluator 6/6. Review revision {trial.ReviewedRevision}.");
                    }
                }
                finally
                {
                    hub.Reload();
                    if (!testSavedPlan) Object.Destroy(trial);
                }
                return;
            }
            Require(manager.StartLevel(Slot(20)), "Native Level 20 did not start.");
            await Wait(() => SparkAILevelContext.Capture(manager).HasEvaluation &&
                manager.ActiveLevel.LevelNumber == 20 && port.IsConfigured, "Level 20 with native evaluator");
            var level = SparkAILevelContext.Capture(manager);
            var circuit = manager.CircuitSystem;
            var bindings = level.Layout.SceneBindings;
            var supply = level.Layout.GetComponentsInChildren<SparkPowerSupply>().Single();
            var powerSwitch = level.Layout.GetComponentsInChildren<SparkSwitch>().Single();
            if (cableCase == "switch")
            {
                Require(!supply.IsOutputActive, "The test requires de-energized hardware.");
                executive.Ask("spark assisted mode");
                await VerifyStandingSwitch(executive, device, flight, agent, powerSwitch, log);
                return;
            }
            Require(bindings.ResolveLiveTerminal(level.Layout, "SwitchOutput", out _) ==
                SparkLevelSceneBindings.TerminalResolution.Resolved, "The fixed SwitchOutput binding must resolve.");
            Require(bindings.ResolveLiveTerminal(level.Layout, "R_LTOP_Input", out _) ==
                SparkLevelSceneBindings.TerminalResolution.RUNTIME_SLOT_UNPOPULATED,
                "The left-top resistor must require installation in its authored workstation.");
            Require(bindings.ResolveLiveTerminal(level.Layout, "not_a_level_20_terminal", out _) ==
                SparkLevelSceneBindings.TerminalResolution.ID_NOT_DECLARED, "Unknown IDs must fail closed.");
            executive.Ask("spark assisted mode");
            if (v19)
            {
                executive.Ask("hey Spark draw current level");
                Require(executive.LastAnswer.Contains("RUNTIME_SLOT_UNPOPULATED", StringComparison.Ordinal) &&
                    !director.IsBusy, executive.LastAnswer);
            }
            executive.Ask("Spark, inspect the next connection.");
            Require(executive.LastAnswer.Contains("RUNTIME_SLOT_UNPOPULATED: R_LTOP_Input", StringComparison.Ordinal),
                "Advisor must explain the missing workstation assignment before approval.");
            log("PASS Fixed terminal resolution, unknown ID rejection and explicit unpopulated workstation diagnosis.");
            await InstallBridgeResistors(level.Layout.transform, log);
            var plan = Resources.LoadAll<SparkNativeWiringPlan>("SparkNativeWirePlans")
                .Single(candidate => candidate.LevelNumber == 20 && candidate.IsApproved);
            Require(plan.IsApproved && plan.Wires.Count == 10, "Level 20's reviewed ten-wire plan is required.");
            await Wait(() => plan.Wires.All(step => bindings.TryGetTerminal(step.fromId, out _) &&
                bindings.TryGetTerminal(step.toId, out _)), "all reviewed terminal bindings after shelf placement");
            if (v19)
            {
                Require(plan.ValidateStoredAuthoredRevision(out string reason), reason);
                var tampered = Object.Instantiate(plan);
                try
                {
                    var state = new SerializedObject(tampered);
                    state.FindProperty("reviewedRevision").stringValue = "deliberate invalidation";
                    state.ApplyModifiedPropertiesWithoutUndo();
                    Require(!tampered.MatchesReviewedLayout(manager.ActiveLevel, manager.LayoutLoader.ActiveSourcePrefab, out _),
                        "An edited revision retained authorization.");
                }
                finally { Object.Destroy(tampered); }
                executive.Ask("spark draw this level");
                Require(hub.PendingStep == "SwitchOutput -> R_LTOP_Input" && !director.IsBusy, executive.LastAnswer);
                executive.Ask("spark stop drawing");
                Require(!hub.IsExecuting && hub.PendingStep == "None", "Universal stop left the Assisted proposal active.");
                log("PASS v19 runtime dependency, Assisted suggestion, revision invalidation and pending stop.");
            }
            var pairs = plan.Wires.Select(step =>
            {
                Require(bindings.TryResolveLivePair(level.Layout, step.fromId, step.toId, out var a, out var b, out string error),
                    $"Authored terminals invalid for {step.fromId} to {step.toId}. {error}");
                return (a, b);
            }).ToArray();
            var first = pairs[0];
            bool phase2 = cableCase == "phase2";
            var playerProfile = (builder.DrawingMode, builder.CableRouting, builder.TerminalInputStyle, builder.ExternalInputControl);
            bool diagnosticBaseline = cableCase == "cable-before";
            using var capture = cableCase.Length == 0 || v19 ? null : new SparkNativeCableVisualCapture(
                cableCase, builder, performer, flight, director, first.a, first.b, log);
            Require(!circuit.HasConnectionBetween(first.a, first.b), "The reported connection already exists.");
            var home = flight.transform.position;
            var shoulder = character.GetAnchor("Shoulder_R");
            log($"Live Level 20 start {home:F3}, shoulder {shoulder.position:F3}, " +
                $"SwitchOutput {first.a.transform.position:F3}, R_LTOP_Input {first.b.transform.position:F3}.");
            log($"V13.2 legacy volume required root world Y >= {home.y - .65f:F3}. " +
                $"Highest upright candidate Y was {first.a.transform.position.y + .25f - (shoulder.position.y - home.y):F3}.");

            // Exercise the original power owner through its normal API.
            void Power(bool on)
            {
                var interaction = new SparkInteractionContext(executive, supply, SparkInteractionType.Toggle,
                    SparkToolType.Select, supply.transform.position, Vector3.up, default, supply.gameObject);
                var result = supply.SetOutput(on, interaction);
                Require(result.Succeeded && supply.IsOutputActive == on, "Native virtual power control rejected the test.");
            }

            Power(false);
            Require(flight.RequestTakeoff(out string takeoff), takeoff);
            await Wait(() => flight.IsFlying && !flight.IsMoving && flight.LastOperationSucceeded, "manual takeoff");
            Require(flight.transform.position.y > home.y + .25f, "Manual flight did not climb and hover.");
            Require(flight.RequestLanding(out string landing), landing);
            await Wait(() => !flight.IsFlying, "manual landing");
            Require(Vector3.Distance(home, flight.transform.position) < .06f, "Manual landing missed the original home.");
            log("PASS Manual takeoff, hover and landing.");

            executive.Ask("spark manual mode");
            if (v19)
            {
                executive.Ask("hey Spark draw current level");
                Require(hub.Mode == SparkEngineeringControlHub.OperatingMode.Manual && !hub.IsExecuting &&
                    executive.LastAnswer.Contains("Manual mode", StringComparison.Ordinal), executive.LastAnswer);
                executive.Ask("spark drawing status");
                Require(executive.LastAnswer.Contains("Level 20", StringComparison.Ordinal), executive.LastAnswer);
            }
            executive.Ask(Preview);
            Require(!director.IsBusy && !builder.IsDrawing && !circuit.HasConnectionBetween(first.a, first.b),
                "Manual mode must leave the player in control.");
            executive.Ask("spark assisted mode");
            executive.Ask("spark propose device PowerSupply_01 on");
            Require(executive.LastAnswer.Contains("missing", StringComparison.OrdinalIgnoreCase) && !supply.IsOutputActive,
                "The device operator allowed an incomplete circuit to energize. " + executive.LastAnswer);
            Power(true);
            executive.Ask("Spark, suggest the next wire.");
            executive.Ask("Spark, show me where the source terminal is.");
            Require(executive.LastAnswer.Contains("reviewed source", StringComparison.OrdinalIgnoreCase) &&
                !director.IsBusy, executive.LastAnswer);
            executive.Ask("Spark, connect the approved wire.");
            Require(executive.LastAnswer.Contains("virtual power output OFF", StringComparison.OrdinalIgnoreCase) &&
                !director.IsBusy && !builder.IsDrawing, "Energized supply did not block wiring. " + executive.LastAnswer);
            Power(false);
            executive.SetExaminationMode(true);
            if (v19)
            {
                executive.Ask("spark auto draw");
                Require(!hub.IsExecuting && executive.LastAnswer.Contains("Independent exam", StringComparison.Ordinal),
                    executive.LastAnswer);
            }
            executive.Ask("spark suggest next wire");
            Require(executive.LastAnswer.Contains("Independent exam", StringComparison.OrdinalIgnoreCase) &&
                !director.IsBusy, "Exam mode did not block wiring.");
            var examinationReport = director.GetComponent<SparkEngineeringMissionAdvisor>().Inspect();
            Require(examinationReport.Contains("Reviewed instructions are hidden") &&
                !examinationReport.Contains("SwitchOutput -> R_LTOP_Input"), "The Advisor panel exposed practice steps in an exam.");
            executive.SetExaminationMode(false);
            executive.Ask("spark inspect mission");
            Require(executive.LastAnswer.Contains("Graph verification") && !circuit.HasConnectionBetween(first.a, first.b),
                "Mission Advisor did not inspect the authored guidance without changing the circuit.");
            log("PASS Manual ownership, incomplete-circuit guard, Mission Advisor readback, power and exam restrictions.");

            var obstruction = new GameObject("Flight verification obstacle");
            obstruction.transform.position = first.a.transform.position + Vector3.up * .6f;
            var blocker = obstruction.AddComponent<BoxCollider>();
            blocker.size = new Vector3(3f, 2.5f, 3f);
            Physics.SyncTransforms();
            await Begin(executive, director, hub);
            await Wait(() => !director.IsBusy, "blocked approach to fail", 45f);
            Require(!builder.IsDrawing && !circuit.HasConnectionBetween(first.a, first.b) &&
                director.LastStatus.Contains(obstruction.name), "Blocked action did not stop at the actual collider. " + director.LastStatus);
            Require(!blocker.bounds.Contains(flight.transform.position + Vector3.up * .5f),
                "The walking approach crossed the obstacle before flight planning.");
            log("PASS Obstructed source produced no cable. " + director.LastStatus);
            obstruction.SetActive(false);
            Object.Destroy(obstruction);

            int beforeFlight = flight.SuccessfulApproaches;
            await Begin(executive, director, hub);
            await Wait(() => builder.IsDrawing || !director.IsBusy, "active native preview before cancellation");
            Require(builder.IsDrawing && !flight.IsFlying, director.LastStatus);
            var cancelledPath = builder.CurrentPath;
            executive.Ask("cancel wire");
            Require(!director.IsBusy && !flight.IsMoving && !builder.IsDrawing &&
                !circuit.HasConnectionBetween(first.a, first.b), "Cancellation left an active flight or native cable.");
            await Wait(() => !cancelledPath, "cancelled cable was destroyed");
            Require(playerProfile == (builder.DrawingMode, builder.CableRouting, builder.TerminalInputStyle, builder.ExternalInputControl),
                "The cancelled wire failed to restore the player profile.");
            log("PASS Cancellation removed the native preview and left the circuit unchanged.");

            if (phase2)
            {
                async Task InterruptPreview(string name, Action change, Action restore, string reason)
                {
                    await Begin(executive, director, hub);
                    await Wait(() => builder.IsDrawing || !director.IsBusy, "Phase 2 preview for " + name);
                    Require(builder.IsDrawing, director.LastStatus);
                    var preview = builder.CurrentPath;
                    try
                    {
                        change();
                        Physics.SyncTransforms();
                        await Wait(() => !director.IsBusy && !hub.IsExecuting && !preview, "Phase 2 interruption " + name);
                        Require(!builder.IsDrawing && !port.IsWiring && !circuit.HasConnectionBetween(first.a, first.b) &&
                            playerProfile == (builder.DrawingMode, builder.CableRouting, builder.TerminalInputStyle, builder.ExternalInputControl),
                            "Interruption failed to restore the player tool or left an unapproved link.");
                        if (reason != null) Require(director.LastStatus.Contains(reason), director.LastStatus);
                    }
                    finally { restore(); Physics.SyncTransforms(); }
                    log("PASS Live preview interruption for " + name + ". " + director.LastStatus);
                }
                Vector3 sourcePosition = first.a.transform.position;
                Vector3 endPosition = first.b.transform.position;
                await InterruptPreview("source motion", () => first.a.transform.position += Vector3.up * .03f,
                    () => first.a.transform.position = sourcePosition, "source terminal moved");
                await InterruptPreview("destination motion", () => first.b.transform.position += Vector3.up * .03f,
                    () => first.b.transform.position = endPosition, "destination terminal moved");
                await InterruptPreview("destination inactive", () => first.b.gameObject.SetActive(false),
                    () => first.b.gameObject.SetActive(true), "destination terminal disappeared");
                Vector3 robotPosition = default;
                await InterruptPreview("unplanned Spark displacement", () =>
                {
                    robotPosition = flight.transform.position;
                    flight.transform.position += Vector3.forward * .30f;
                }, () => flight.transform.position = robotPosition, "position changed");
                await InterruptPreview("mode returned to Manual", () => executive.Ask("spark manual mode"),
                    () => executive.Ask("spark assisted mode"), null);
                await InterruptPreview("independent exam began", () => executive.SetExaminationMode(true),
                    () => executive.SetExaminationMode(false), null);
                await InterruptPreview("virtual supply energized", () => Power(true), () => Power(false), null);
                var performerSettings = new SerializedObject(performer);
                var length = performerSettings.FindProperty("cableRestLength");
                float usual = length.floatValue;
                length.floatValue = .15f;
                performerSettings.ApplyModifiedPropertiesWithoutUndo();
                try
                {
                    await Begin(executive, director, hub);
                    await Wait(() => !director.IsBusy && !hub.IsExecuting, "short lead rejection");
                    Require(!builder.IsDrawing && !port.IsWiring && !circuit.HasConnectionBetween(first.a, first.b) &&
                        (director.LastStatus.Contains("too short", StringComparison.OrdinalIgnoreCase) ||
                        director.LastStatus.Contains("shorter", StringComparison.OrdinalIgnoreCase)), director.LastStatus);
                }
                finally { length.floatValue = usual; performerSettings.ApplyModifiedPropertiesWithoutUndo(); }
                log("PASS Short physical lead rejected and native tool released.");

                var unboundContact = first.b.gameObject.AddComponent<SparkNativeConnectorContact>();
                try
                {
                    await Begin(executive, director, hub);
                    await Wait(() => !director.IsBusy && !hub.IsExecuting, "unverified alignment rejection");
                    Require(!builder.IsDrawing && !port.IsWiring && !circuit.HasConnectionBetween(first.a, first.b) &&
                        director.LastStatus.Contains("destination contact frame", StringComparison.OrdinalIgnoreCase),
                        director.LastStatus);
                }
                finally { Object.Destroy(unboundContact); }
                await Wait(() => !unboundContact, "test contact component removal");
                log("PASS A connector with an unbound mating frame was rejected before attachment.");
            }

            bool walked = false, flew = false, sawRoute = false;
            using (var movie = phase2 ? new SparkNativeCableVisualCapture.MotionRecording("native-wire") : null)
            {
                await Begin(executive, director, hub);
                await Wait(() =>
                {
                    walked |= agent.isActiveAndEnabled && agent.isOnNavMesh && agent.velocity.sqrMagnitude > .02f;
                    flew |= flight.IsFlying || flight.IsMoving;
                    sawRoute |= builder.IsDrawing && performer.IsPhysicalCable && performer.TryGetHeldCableGrip(out _);
                    return !director.IsBusy;
                }, "the grounded SwitchOutput to R_LTOP_Input wire", 65f);
                if (movie != null) await Task.Delay(160);
            }
            Require(!flew && flight.SuccessfulApproaches == beforeFlight, "The authored grounded fixture unexpectedly used flight.");
            Require(circuit.HasConnectionBetween(first.a, first.b), director.LastStatus);
            Require(sawRoute || diagnosticBaseline, "No physical native cable was sampled at a measured hand grip.");
            ulong wire = port.LastAIConnectionId;
            var registries = Object.FindObjectsByType<SparkWireRegistry>(FindObjectsSortMode.None);
            Require(wire != 0 && circuit.HasConnection(wire) && registries.Any(registry => registry.TryGetWire(wire, out _)),
                "The first player-drawn cable must exist in the visual registry and the native graph.");
            var record = registries.Select(registry => registry.TryGetWire(wire, out var item) ? item.Path : null)
                .Single(path => path);
            var points = record.Points;
            Require(points.Length >= (diagnosticBaseline ? 2 : 3) && Vector3.Distance(points[0], first.a.transform.position) < .001f &&
                Vector3.Distance(points[^1], first.b.transform.position) < .001f,
                "Native drag route must have exact endpoints and sampled interior points.");
            float referenceSpan = Vector3.Distance(points[0], points[^1]);
            float totalLength = Enumerable.Range(1, points.Length - 1).Sum(i => Vector3.Distance(points[i - 1], points[i]));
            Require(totalLength < referenceSpan * 1.8f,
                $"The native cable developed an oversized route: {totalLength:F3} over a {referenceSpan:F3} span.");
            Require(playerProfile == (builder.DrawingMode, builder.CableRouting, builder.TerminalInputStyle, builder.ExternalInputControl),
                "Native attachment failed to restore the player profile.");
            log($"PASS Authored Level 20 use of player draw, wire {wire}, walked during action {walked}, zero flight, {points.Length} points, length {totalLength:F3} for a {referenceSpan:F3} terminal span.");
            if (capture != null) await capture.IsolateRenderer(record, "authored-attached");
            executive.Ask("undo last AI wire");
            Require(!circuit.HasConnectionBetween(first.a, first.b), executive.LastAnswer);
            if (capture != null)
                await capture.ReplayHistoricalRoute(port, first.a, first.b, circuit, diagnosticBaseline);

            executive.Ask("spark auto mode");
            executive.Ask("preview approved wiring plan");
            log(executive.LastAnswer);
            executive.Ask(v19 ? "hey Spark draw current level" : "auto wire practice level");
            Require(executive.LastAnswer.Contains("10", StringComparison.Ordinal) &&
                executive.LastAnswer.Contains("AUTO started", StringComparison.OrdinalIgnoreCase), executive.LastAnswer);
            executive.Ask(v19 ? "spark pause drawing" : "spark pause automation");
            await Wait(() => hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Paused, "Auto pause");
            Require(!director.IsBusy && !builder.IsDrawing && !auto.IsExecuting, "Auto pause left an active wire owner.");
            executive.Ask(v19 ? "spark resume drawing" : "spark resume automation");
            int reported = 0;
            int carrySamples = 0, profilerSamples = 0;
            float carryGap = 0f;
            double mainThreadTotal = 0, gcTotal = 0;
            using var mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
            using var gcAllocated = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
            await Wait(() =>
            {
                int count = pairs.Count(pair => circuit.HasConnectionBetween(pair.a, pair.b));
                if (count != reported) { reported = count; log($"Reviewed plan: {count}/10 native links."); }
                if (performer.Stage == SparkNativeWireCinematic.CableStage.Carrying && builder.CurrentPath &&
                    builder.CurrentPath.HasPreview && performer.TryGetHeldCableGrip(out var heldGrip))
                {
                    if (agent.isActiveAndEnabled && agent.isOnNavMesh && agent.velocity.sqrMagnitude > .02f)
                    {
                        carrySamples++;
                        carryGap = Mathf.Max(carryGap, Vector3.Distance(heldGrip, builder.CurrentPath.PreviewPoint));
                    }
                    if (mainThread.Valid && gcAllocated.Valid && mainThread.Count > 0 && gcAllocated.Count > 0)
                    {
                        profilerSamples++;
                        mainThreadTotal += mainThread.LastValue;
                        gcTotal += gcAllocated.LastValue;
                    }
                }
                return !hub.IsExecuting;
            }, "all ten reviewed plan wires", 360f);
            Require(reported == 10 && !director.IsBusy && !auto.IsExecuting, hub.LastMessage + " " + director.LastStatus);
            log($"Authored plan walking carry samples: {carrySamples}; maximum grip/preview gap {carryGap:F4}.");
            if (profilerSamples > 0)
                log($"Editor carry counters: {profilerSamples} polls, mean main thread {mainThreadTotal / profilerSamples / 1000000d:F2} ms, " +
                    $"mean total frame GC allocation {gcTotal / profilerSamples:F0} bytes.");
            Require(!builder.IsDrawing && !Object.FindObjectsByType<SignalPath>(FindObjectsSortMode.None).Any(path => path.HasPreview),
                "A native preview survived the reviewed plan.");
            foreach (var pair in pairs)
            {
                var visual = Object.FindObjectsByType<SparkWireRegistry>(FindObjectsSortMode.None)
                    .SelectMany(registry => registry.Wires)
                    .Single(item => item != null && item.Path &&
                        (item.TerminalA == pair.a && item.TerminalB == pair.b ||
                         item.TerminalA == pair.b && item.TerminalB == pair.a));
                var nativeMesh = visual.Path.GetComponent<SignalPathMesh>();
                var route = nativeMesh.GetEffectiveRoutePoints();
                var metric = SparkNativeCableVisualCapture.Measure(route);
                Require(nativeMesh && nativeMesh.GeneratedMesh && !visual.Path.HasPreview && metric.invalid == 0 &&
                    metric.length < Vector3.Distance(route[0], route[^1]) * 1.8f,
                    $"Malformed native wire {pair.a.name} to {pair.b.name}.");
            }
            log(v19 ? "PASS Exact v19 command ran the reviewed plan and honored pause and resume."
                : "PASS v14 alone ran the reviewed plan and honored pause and resume.");
            executive.Ask("spark assisted mode");
            using (var movie = phase2 ? new SparkNativeCableVisualCapture.MotionRecording("standing-switch") : null)
                await VerifyStandingSwitch(executive, device, flight, agent, powerSwitch, log, phase2);
            await Wait(() => manager.HasCurrentElectricalEvaluation, "fresh native evaluator before energizing");
            await Operate(executive, device, "PowerSupply_01", true);
            await Wait(() => manager.SatisfiedTargetCount == 5 && manager.IsCompleted,
                "powered Level 20 evaluator at 5/5");
            log("PASS Reviewed 10-wire plan and native powered evaluator at 5/5.");

            await Operate(executive, device, "PowerSupply_01", false);
            Require(!supply.IsOutputActive && supply.State == SparkPowerSupplyState.Standby, "The native supply did not return to Standby.");
            log("PASS v16 authored switch and power operated through Spark Live with fresh electrical readback.");
            Require(manager.RestartLevel(), "Could not reload Level 20 before level-swap cancellation.");
            await Wait(() => SparkAILevelContext.Capture(manager).HasEvaluation &&
                SparkAILevelContext.Capture(manager).Layout != level.Layout, "fresh Level 20");
            var fresh = SparkAILevelContext.Capture(manager).Layout;
            await InstallBridgeResistors(fresh.transform, log);
            await Wait(() => fresh.SceneBindings.TryGetTerminal("R_LTOP_Input", out _), "reloaded resistor terminal");
            await Begin(executive, director, hub);
            await Wait(() => builder.IsDrawing || !director.IsBusy, "active native preview before changing levels");
            Require(builder.IsDrawing && !flight.IsFlying, director.LastStatus);
            Require(manager.StartLevel(Slot(21)), "Could not change to Level 21.");
            await Wait(() => !director.IsBusy, "level swap cancellation");
            Require(!flight.IsMoving && !builder.IsDrawing, "Level switch left active flight or a loose cable.");
            log("PASS Active level change cancelled the grounded wiring action.");

            Require(manager.StartLevel(Slot(20)), "Could not load Level 20 for the ground-first fixture.");
            await Wait(() => SparkAILevelContext.Capture(manager).HasEvaluation && manager.ActiveLevel.LevelNumber == 20,
                "ground-first layout");
            var walkingLayout = SparkAILevelContext.Capture(manager).Layout;
            await InstallBridgeResistors(walkingLayout.transform, log);
            await Wait(() => walkingLayout.SceneBindings.TryGetTerminal("R_LTOP_Input", out _), "ground-first terminal bindings");
            var arms = director.GetComponent<SparkTelescopicArms>();
            Require(arms, "Original telescopic arms are required for the controlled walking fixture.");
            float retractDeadline = Time.realtimeSinceStartup + 4f;
            while (!arms.IsRightArmResting && Time.realtimeSinceStartup < retractDeadline)
                await Task.Delay(35);
            Require(arms.IsRightArmResting, "Level 20 original arm recovery: " + arms.LastError);
            log("PASS Original arm returned to rest on the reloaded authored Level 20.");
            var tabletop = Object.FindFirstObjectByType<SparkWorkbenchNavigation>().GetComponent<BoxCollider>().bounds;
            walkingLayout.SceneBindings.TryGetTerminal("SwitchOutput", out var highA);
            walkingLayout.SceneBindings.TryGetTerminal("R_LTOP_Input", out var highB);
            // Isolated Play Mode ergonomics fixture. The authored Level 20 geometry
            // has already passed the native plan without changing its terminals.
            highA.transform.position = tabletop.center + new Vector3(3.8f, tabletop.extents.y + .96f, 2.7f);
            highB.transform.position = tabletop.center + new Vector3(6.2f, tabletop.extents.y + .96f, 2.7f);
            capture?.Track(highA, highB);
            foreach (var socket in new[] { highA, highB })
                foreach (var collider in socket.GetComponentsInChildren<Collider>())
                    collider.isTrigger = true;
            Physics.SyncTransforms();
            int flightsBeforeGroundTest = flight.SuccessfulApproaches;
            bool sawWalk = false, carriedCableWhileWalking = false;
            int gripSamples = 0;
            float largestGripGap = 0f;
            float originalReach = arms.MaximumReach;
            // The sockets are 2.4 units apart. Force two stances rather than
            // expecting the production planner to walk with both in reach.
            Require(arms.SetMaximumReach(1.15f), "Could not configure the controlled reach limit.");
            try
            {
                await Begin(executive, director, hub);
                await Wait(() =>
                {
                    bool walking = !flight.IsFlying && agent.isActiveAndEnabled && agent.isOnNavMesh && agent.velocity.sqrMagnitude > .02f;
                    sawWalk |= walking;
                    if (performer.Stage == SparkNativeWireCinematic.CableStage.Carrying &&
                        builder.CurrentPath && builder.CurrentPath.HasPreview && performer.TryGetHeldCableGrip(out var grip))
                    {
                        gripSamples++;
                        largestGripGap = Mathf.Max(largestGripGap, Vector3.Distance(grip, builder.CurrentPath.PreviewPoint));
                        carriedCableWhileWalking |= walking;
                    }
                    return !director.IsBusy;
                }, "forced walkable terminal heights", 100f);
            }
            finally { arms.SetMaximumReach(originalReach); }
            Require(sawWalk && carriedCableWhileWalking && flight.SuccessfulApproaches == flightsBeforeGroundTest &&
                gripSamples > 4 && largestGripGap < .015f &&
                manager.CircuitSystem.HasConnectionBetween(highA, highB),
                $"Walking={sawWalk}, carrying while walking={carriedCableWhileWalking}, samples={gripSamples}, gap={largestGripGap:F4}. " + director.LastStatus);
            log($"PASS Controlled reach-height fixture: Spark carried and inserted native cable on foot, zero flight approaches, {gripSamples} hand samples and maximum gap {largestGripGap:F4}.");

            var panels = new[] { "SparkEngineeringV14_Overlay", "SparkMissionAdvisorV15_Overlay", "SPARK_DeviceOperatorV16_Canvas" };
            int eventSystems = Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Count(item => item.isActiveAndEnabled);
            log($"Runtime UI has {eventSystems} active EventSystem(s) and {panels.Count(name => GameObject.Find(name))}/{panels.Length} engineering canvases.");
            Require(eventSystems == 1 && panels.All(name => GameObject.Find(name)), "Engineering canvases or shared player input are missing or duplicated.");
            Require(SparkUIManager.Instance && SparkUIManager.Instance.Open(SparkProLivePanel.PanelId), "Spark Live could not open through the shared UI manager.");
            executive.SetSpeakAnswers(true);
            executive.Ask("what level am I on?");
            Require(executive.LastAnswer.Contains("Level 20", StringComparison.OrdinalIgnoreCase), "Spark Live did not return the authoritative level text.");
            await Wait(() => executive.PlaybackActive && executive.CharacterState == SparkState.Speaking,
                "actual Spark Live voice playback", 25f);
            executive.Interrupt();
            Require(!executive.PlaybackActive, "Interrupted speech left an active player.");
            executive.SetSpeakAnswers(false);
            SparkUIManager.Instance.Close(SparkProLivePanel.PanelId);
            log("PASS MainMenu engineering canvases, one active EventSystem, Spark Live text, voice playback and interruption.");

            foreach (var chapter in manager.Campaign.Chapters.Where(item => item))
            {
                int index = chapter.Levels.Where(item => item).Select(manager.GetLevelIndex).First(candidate => candidate >= 0);
                var definition = manager.GetLevel(index);
                Require(manager.StartLevel(index), "Cannot load chapter " + chapter.ChapterNumber);
                await Wait(() => SparkAILevelContext.Capture(manager).HasEvaluation &&
                    manager.ActiveLevel == definition && manager.TargetResults.Count > 0, "chapter evaluator");
                log($"PASS Chapter {chapter.ChapterNumber} Level {definition.LevelNumber} loaded with {manager.TargetResults.Count} evaluator rows.");
                if (v19 && !hub.GetNexusConstructionPlan(out _))
                {
                    executive.Ask("spark auto mode");
                    executive.Ask("hey spark wire current level");
                    Require(!hub.IsExecuting && !director.IsBusy &&
                        executive.LastAnswer.Contains($"Level {definition.LevelNumber}", StringComparison.Ordinal) &&
                        executive.LastAnswer.Contains("Construction blocked", StringComparison.Ordinal), executive.LastAnswer);
                    log($"PASS Level {definition.LevelNumber} authority and missing-plan rejection.");
                }
            }
        }

        private static async Task VerifyRegistrationMission(SparkLevel48Registration mission,
            LevelGamePlayManager manager, Action<string> log)
        {
            async Task Gate(int number)
            {
                await Wait(() => manager.IsFailed || manager.SatisfiedTargetCount >= number,
                    $"Level 48 official objective {number}/6", 50f);
                Require(!manager.IsFailed, manager.LastFailureReason);
                log($"PASS Level 48 official evaluator {number}/6.");
            }

            mission.MainPower();
            await Gate(1);
            await Wait(() => mission.calibrateButton && mission.calibrateButton.interactable, "registration calibrate is available");
            mission.Calibrate();
            await Gate(2);
            var modeLabel = mission.manualButton.GetComponentInChildren<UnityEngine.UI.Text>();
            if (modeLabel.text.Contains("MANUAL", StringComparison.Ordinal)) mission.ToggleAuto();
            mission.Speed30();
            await Wait(() => mission.startButton && mission.startButton.interactable, "calibrated machine can start");
            mission.StartWeb();
            await Gate(3);
            mission.Speed60();
            await Gate(4);
            mission.TestGlare();
            await Gate(5);
            mission.ToggleCover();
            await Wait(() => mission.resetButton && mission.resetButton.interactable ||
                mission.statusText && mission.statusText.text.Contains("SAFE STOP", StringComparison.Ordinal),
                "missing registration mark stops the machine", 20f);
            mission.ToggleCover();
            await Wait(() => mission.resetButton && mission.resetButton.interactable, "safe reset becomes available");
            mission.ResetFault();
            await Wait(() => mission.startButton && mission.startButton.interactable, "recovered machine can start");
            mission.StartWeb();
            await Gate(6);
            Require(manager.IsCompleted, "The official evaluator did not report Level 48 completed.");
        }

        private static async Task VerifyDigitalNexusAuto(LevelGamePlayManager manager, SparkProExecutive executive,
            SparkEngineeringControlHub hub, SparkNativeWireCinematic performer, SparkAINativeSignalWirePort port,
            SignalWireBuilder builder, Action<string> log, bool commissioning)
        {
            const string command = "hey Spark draw current level";
            var layout = manager.LayoutLoader.ActiveLayout;
            var board = layout.GetComponentInChildren<SparkLevel100Process>();
            await Wait(() => board && board.IsConstructionReady && manager.HasCurrentElectricalEvaluation,
                "native Digital Nexus board and current evaluator");
            Require(board.Stage == 0 && board.Installed == 0 && !board.Powered,
                "The approved workflow must start on the empty isolated board.");
            executive.Ask("spark auto mode");
            executive.Ask(command);
            Require(!hub.IsExecuting && !builder.IsDrawing && board.Installed == 0 &&
                executive.LastAnswer.Contains("Construction blocked", StringComparison.Ordinal),
                "Unreviewed Level 100 construction acquired a tool.");
            log("PASS Unapproved production Level 100 board procedure was rejected before native action.");

            var plan = ScriptableObject.CreateInstance<SparkNativeWiringPlan>();
            var prefab = manager.LayoutLoader.ActiveSourcePrefab;
            var definition = manager.ActiveLevel;
            var procedure = commissioning ? SparkNativeWiringPlan.BoardProcedure.DigitalNexusCommissioning
                : SparkNativeWiringPlan.BoardProcedure.DigitalNexusIsolated;
            Require(SparkUniversalConstructionEditor.TryReadDigitalNexusProcedure(definition, prefab,
                out string source, out string authoringError, procedure), authoringError);
            var counts = new Dictionary<SparkTerminal, int>();
            bool foreignAttachment = false;
            float routeElapsed = 0f;
            var timer = new System.Diagnostics.Stopwatch();
            var arms = performer.GetComponent<SparkTelescopicArms>();
            var flight = performer.GetComponent<SparkV5FlightController>();
            Require(arms && flight, "No original-hand safety sampling or navigation owner.");
            int initialRetractions = arms.CompletedRightRetractions;
            int initialPenetrations = arms.TableRetractionPenetrations;
            int initialSamples = arms.TableRetractionSamples;
            bool observedOfficialCompletion = false;
            void ObserveCompletion(SparkLevelDefinition completed)
            {
                if (completed != definition || !manager.HasCurrentElectricalEvaluation ||
                    manager.SatisfiedTargetCount != 6) return;
                observedOfficialCompletion = true;
                log($"Official evaluator committed all 6 objectives at solved revision {manager.LastEvaluatedSolveRevision}.");
            }
            void Observe(SparkTerminal from, SparkTerminal to, SignalPath cable)
            {
                if (!from || !to || !cable || !performer.IsPerforming || !port.HasBoardRoute || board.Powered || flight.IsFlying)
                { foreignAttachment = true; return; }
                counts.TryGetValue(from, out int count);
                counts[from] = count + 1;
                routeElapsed = (float)timer.Elapsed.TotalSeconds;
                log($"Original-hand native registration: {from.name} → {to.name}.");
            }
            builder.TerminalWireConnected += Observe;
            manager.LevelCompleted += ObserveCompletion;
            try
            {
                plan.LoadDraft(new SparkNativeWiringPlan.RecordedDraft
                {
                    levelNumber = definition.LevelNumber, layoutName = prefab.name,
                    boardProcedure = procedure
                });
                Require(plan.TryApprove("In-memory isolated board verification", source, out string reason), reason);
                Require(plan.ReviewAuthoredRevision(definition, prefab, out reason), reason);
                var cache = typeof(SparkEngineeringControlHub).GetField("loadedPlans",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Require(cache != null, "The native plan cache is missing.");
                cache.SetValue(hub, new[] { plan });
                timer.Start();
                executive.Ask(command);
                Require(hub.IsExecuting, executive.LastAnswer);
                await Wait(() => counts.Count >= 1 || !hub.IsExecuting, "first original-hand copper registration", 100f);
                Require(hub.IsExecuting && counts.Count == 1, hub.LastMessage);
                hub.Pause();
                await Wait(() => hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Paused || !hub.IsExecuting,
                    "approved board pause after connector release");
                Require(hub.IsExecuting && !builder.IsDrawing && !performer.IsPerforming && !port.HasBoardRoute,
                    "Paused construction retained the arm or player Wire Tool.");
                Require(hub.Resume().Contains("Resumed", StringComparison.Ordinal), hub.LastMessage);
                log("PASS Board pause released the hand and tool before resuming the reviewed procedure.");
                int observed = 0;
                var measuredRepairs = new HashSet<int>();
                bool measuredInterruption = false;
                bool auditedRelease = false;
                void AuditRelease()
                {
                    if (auditedRelease) return;
                    int retractions = arms.CompletedRightRetractions - initialRetractions;
                    int samples = arms.TableRetractionSamples - initialSamples;
                    int penetrations = arms.TableRetractionPenetrations - initialPenetrations;
                    Require(retractions >= 93 && samples > 0 && penetrations == 0 && arms.IsRightArmResting,
                        $"Board withdrawal audit found {retractions} releases, {penetrations} penetrations across {samples} samples.");
                    log($"PASS 93 grounded original-hand connections by {routeElapsed:F1} seconds from the command. {retractions} complete retractions, {penetrations} tabletop penetrations across {samples} samples.");
                    auditedRelease = true;
                }
                await Wait(() =>
                {
                    if (board.Powered)
                    {
                        Require(!builder.IsDrawing && !port.HasBoardRoute && !performer.IsPerforming,
                            "Powered commissioning began before the native player tool and original hand released.");
                        AuditRelease();
                        measuredInterruption |= board.Stage == 5 && !board.JumperPresent && board.Inhibited &&
                            board.Running && board.Voltage(board.protectedFeed) < .25f;
                    }
                    if (manager.HasCurrentElectricalEvaluation && manager.SatisfiedTargetCount > observed)
                    {
                        observed = manager.SatisfiedTargetCount;
                        log($"Official evaluator {observed}/6. Rail {board.Voltage(board.vdd):F3} V. Native evidence: {board.Evidence}.");
                    }
                    if (board.Repaired > 0 && measuredRepairs.Add(board.Repaired))
                        log($"Native repair {board.Repaired} qualified in epoch {board.Epoch}. {board.Traffic}.");
                    return !hub.IsExecuting;
                }, "reviewed Digital Nexus construction", 1100f);
                Require(hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Completed &&
                    hub.CompletedSteps == (commissioning ? 257 : 253) && board.Installed == 70 && board.Plated == 20 && board.Routed == 92 &&
                    (commissioning ? observedOfficialCompletion : manager.HasCurrentElectricalEvaluation) &&
                    manager.SatisfiedTargetCount == (commissioning ? 6 : 2) &&
                    manager.IsCompleted == commissioning && !foreignAttachment &&
                    counts.Count == 93 && counts.Values.All(count => count == 1) && !builder.IsDrawing && !port.HasBoardRoute,
                    hub.LastMessage + $" Native registrations {counts.Count}.");
                foreach (var route in board.routes.Append(board.jumper))
                    Require(counts.ContainsKey(route.from) && manager.CircuitSystem.HasConnectionBetween(route.from, route.to),
                        "The native tool and board did not agree on " + route.id);
                AuditRelease();
                if (commissioning)
                {
                    Require(measuredRepairs.SetEquals(new[] { 1, 2, 3 }) && measuredInterruption &&
                        board.Powered && board.ProgramVerified && board.Running && board.DiagnosticsPassed == 3 &&
                        board.JumperPresent && !board.Inhibited && board.Voltage(board.protectedFeed) > 3f,
                        "The native electrical observations did not verify all commissioning stages.");
                    log($"PASS Level 100 approved test assembly and native commissioning: 93 original-hand connections and official 6/6. Review revision {plan.ReviewedRevision}.");
                    return;
                }
                Require(board.IsIsolatedConstructionVerified, "The native isolated assembly and continuity state were not verified.");

                int topology = manager.CircuitSystem.TopologyVersion;
                executive.Ask(command);
                Require(hub.IsExecuting, executive.LastAnswer);
                await Wait(() => !hub.IsExecuting, "native reconciliation of the already-built board");
                Require(hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Completed && hub.CompletedSteps == 253 &&
                    manager.CircuitSystem.TopologyVersion == topology && counts.Count == 93 && counts.Values.All(count => count == 1),
                    "Resuming the reviewed board rewrote native copper or failed reconciliation.");
                log("PASS Reconciled all 253 native actions on a second command without duplicate joints, vias or connections.");
                log($"PASS Level 100 approved test isolated procedure: 70 panel fits and solders, 20 panel vias, 92 original-hand copper routes and W093, official 2/6. Review revision {plan.ReviewedRevision}.");
            }
            finally
            {
                builder.TerminalWireConnected -= Observe;
                manager.LevelCompleted -= ObserveCompletion;
                if (hub.IsExecuting) hub.CancelAutomation();
                hub.Reload();
                Object.Destroy(plan);
            }
        }

        private static async Task VerifyAutoReplacement(int number, LevelGamePlayManager manager, SparkProExecutive executive,
            SparkEngineeringControlHub hub, SparkNativeWireDirector director, SignalWireBuilder builder, Action<string> log)
        {
            var inventory = Object.FindFirstObjectByType<SparkLevelShelfController>();
            await Wait(() => inventory && inventory.InventoryReady && SparkAILevelContext.Capture(manager).HasEvaluation,
                $"authored Level {number} stock, layout and evaluator");
            var context = SparkAILevelContext.Capture(manager);
            var prefab = manager.LayoutLoader.ActiveSourcePrefab;
            Require(SparkUniversalConstructionEditor.TryReadMissionWires(context.Definition, prefab,
                out var wires, out string evidence, out string reason), reason);
            Require(SparkUniversalConstructionEditor.TryReadReplacementAction(context.Definition, prefab, out var replacement, out reason), reason);
            var slot = context.Layout.GetComponentsInChildren<SparkShelfSlot>().Single(value => value.SlotId == replacement.slotId);
            var shelf = Object.FindFirstObjectByType<SparkObjectShelf>();
            Require(shelf && !slot.Occupant, "The independent replay requires unchanged stock and an empty workstation.");
            Require(context.Layout.SceneBindings.TryGetComponent(replacement.supplyId, out var source) && source is SparkPowerSupply, "Native source missing.");
            var supply = (SparkPowerSupply)source;
            var plan = ScriptableObject.CreateInstance<SparkNativeWiringPlan>();
            int placements = 0;
            bool isolatedWhileCarried = false;
            bool sawPowered = false;
            void OnPlaced(SparkShelfItem item, SparkShelfSlot destination)
            {
                if (destination == slot) placements++;
            }
            shelf.ItemPlaced += OnPlaced;
            try
            {
                executive.Ask("spark auto mode");
                executive.Ask("hey Spark draw current level");
                Require(!hub.IsExecuting && !builder.IsDrawing && !slot.Occupant &&
                    executive.LastAnswer.Contains("Construction blocked", StringComparison.Ordinal),
                    "Production accepted an unreviewed resistor procedure.");
                log($"PASS Production Auto rejected unapproved Level {number}.");
                plan.LoadDraft(new SparkNativeWiringPlan.RecordedDraft
                    { levelNumber = number, layoutName = prefab.name, wires = wires, replacement = replacement });
                Require(plan.TryApprove("In-memory single-command verification", evidence, out reason), reason);
                Require(plan.ReviewAuthoredRevision(context.Definition, prefab, out reason), reason);
                var cache = typeof(SparkEngineeringControlHub).GetField("loadedPlans",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Require(cache != null, "The reviewed practice-plan cache is missing.");
                cache.SetValue(hub, new[] { plan });
                executive.Ask("hey Spark draw current level");
                Require(hub.IsExecuting, executive.LastAnswer);
                await Wait(() =>
                {
                    if (slot.Occupant && slot.Occupant.IsMoving)
                        isolatedWhileCarried |= !supply.IsOutputActive && slot.InstalledItem == null && slot.Occupant.IsInStorage;
                    if (builder.IsDrawing) Require(!supply.IsOutputActive, "The supply energized during wire drawing.");
                    sawPowered |= supply.IsOutputActive && hub.CompletedSteps >= wires.Length + 3;
                    return !hub.IsExecuting;
                }, "single-command stock, original-hand wiring, switch and evaluator", 420f);
                Require(hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Completed &&
                    hub.CompletedSteps == wires.Length + 4 && placements == 1 && slot.InstalledItem &&
                    isolatedWhileCarried && sawPowered && !builder.IsDrawing && !director.IsBusy &&
                    manager.IsCompleted && manager.HasCurrentElectricalEvaluation &&
                    manager.SatisfiedTargetCount == context.Definition.TargetCount,
                    hub.LastMessage + $" Placement count {placements}, observed isolated stock carry {isolatedWhileCarried}, power {sawPowered}.");
                foreach (var wire in wires)
                    Require(context.Layout.SceneBindings.TryResolveLivePair(context.Layout, wire.fromId, wire.toId,
                        out var a, out var b, out reason) && manager.CircuitSystem.HasConnectionBetween(a, b), reason);
                log($"PASS Level {number} single-command physical stock placement, {wires.Length}/{wires.Length} native wires, original-hand switch and virtual supply reached official {manager.SatisfiedTargetCount}/{context.Definition.TargetCount}. Review revision {plan.ReviewedRevision}.");
            }
            finally
            {
                shelf.ItemPlaced -= OnPlaced;
                if (hub.IsExecuting) hub.CancelAutomation();
                hub.Reload();
                Object.Destroy(plan);
            }
        }

        private static async Task<SparkResistor> VerifyPhysicalStockPlacement(int number, LevelGamePlayManager manager, SparkProExecutive executive,
            SparkNativeWireDirector director, SparkNativeWireCinematic performer, Action<string> log, bool cancelWhileHeld = false, bool nativeField = false)
        {
            var inventory = Object.FindFirstObjectByType<SparkLevelShelfController>();
            await Wait(() => inventory && inventory.InventoryReady && SparkAILevelContext.Capture(manager).HasEvaluation,
                "authored Level 12 inventory and evaluator");
            var context = SparkAILevelContext.Capture(manager);
            var shelf = Object.FindFirstObjectByType<SparkObjectShelf>();
            var placement = Object.FindFirstObjectByType<SparkManualShelfPlacement>();
            Require(shelf && placement, "Missing native shelf or placement.");
            Require(context.Layout.SceneBindings.TryGetComponent("PowerSupply_01", out var boundPower) &&
                boundPower is SparkPowerSupply, "Missing native supply.");
            var supply = (SparkPowerSupply)boundPower;
            var powerUse = new SparkInteractionContext(executive, supply, SparkInteractionType.Toggle,
                SparkToolType.Select, supply.transform.position, Vector3.up, default, supply.gameObject);
            Require(supply.SetOutput(false, powerUse).Succeeded && !supply.IsOutputActive,
                "The pickup fixture needs an isolated virtual supply.");
            int ohms = number == 12 ? 220 : 330;
            string alias = number == 14 ? "R_LIMIT" : number == 15 ? "R1" : "R2";
            var item = shelf.RegisteredItems.FirstOrDefault(candidate => candidate && candidate.IsInStorage &&
                candidate.CanBeSelected && !candidate.transform.IsChildOf(context.Layout.transform) &&
                candidate.CurrentSlot == candidate.PreferredStorageSlot &&
                candidate.TryGetComponent<SparkResistor>(out var part) &&
                Mathf.Approximately(part.ResistanceOhms, ohms));
            Require(item, $"The native shelf has no active {ohms} ohm stock in its authored storage slot.");
            var source = item.CurrentSlot;
            var slot = context.Layout.GetComponentsInChildren<SparkShelfSlot>(true)
                .Single(candidate => candidate.SlotId == "Register_Slot_2" && candidate.Kind == SparkShelfSlotKind.Workstation);
            Require(!slot.Occupant && source.InstalledItem == item, "Need original stock and an empty authored slot.");
            var pickup = item.GetComponentsInChildren<MeshRenderer>()
                .SingleOrDefault(renderer => renderer.enabled && renderer.name == "Strip3");
            Require(pickup, "The stored resistor has no active authored grip band.");
            log($"Stock {item.ItemId} at {item.transform.position:F3}, grip {pickup.name} at {pickup.bounds.center:F3}, workstation {slot.Anchor.position:F3}.");
            bool authorized = true;
            bool Valid() => authorized && !supply.IsOutputActive && !executive.ExamMode && manager.LayoutLoader.ActiveLayout == context.Layout;
            int nativePlacements = 0;
            bool observedHeldStock = false;
            Vector3 originalPosition = item.transform.position;
            void OnPlaced(SparkShelfItem placed, SparkShelfSlot target)
            {
                if (placed == item && target == slot) nativePlacements++;
            }
            shelf.ItemPlaced += OnPlaced;
            try
            {
                var ability = executive.GetComponent<SparkSuperAbilityDirector>();
                if (nativeField)
                {
                    Require(ability, "Missing TELEKINETIC director.");
                    await Wait(() => manager.HasCurrentElectricalEvaluation, "isolated native evaluation before review");
                    executive.Ask("spark ability field native approve");
                    Require(!ability.NativeFieldActive && !performer.IsPerforming && !item.IsMoving, "Approval without review moved native stock.");
                    log("PASS Native TELEKINETIC requires review before approval.");
                    executive.Ask("spark ability field native plan");
                    Require(executive.LastAnswer.Contains("REVIEW READY") && !ability.NativeFieldActive && !item.IsMoving, executive.LastAnswer);
                    executive.Ask("spark ability field native cancel");
                    executive.Ask("spark ability field native approve");
                    Require(!ability.NativeFieldActive && !item.IsMoving, "Cleared review still authorized movement.");
                    log("PASS Cancelled review cannot authorize a native operation.");
                    executive.Ask("spark ability field native plan");
                    Require(executive.LastAnswer.Contains("REVIEW READY"), executive.LastAnswer);
                    executive.Ask("spark ability field native approve");
                    Require(ability.NativeFieldActive, executive.LastAnswer);
                    log("PASS Spark Live accepted the explicitly reviewed native stock transfer.");
                }
                else performer.StartCoroutine(performer.PlaceShelfPart(placement, item, slot, pickup,
                    director.Workbench, context.Layout.transform, Valid));
                bool sentCancel = false;
                await Wait(() =>
                {
                    observedHeldStock |= item.IsMoving && source.Occupant == item && slot.Occupant == item &&
                        !slot.InstalledItem && Vector3.Distance(originalPosition, item.transform.position) > .025f;
                    if (cancelWhileHeld && observedHeldStock && !sentCancel)
                    {
                        sentCancel = true;
                        if (nativeField) executive.Ask("spark ability field native cancel");
                        else authorized = false;
                    }
                    return nativeField ? !ability.NativeFieldActive : !performer.IsPerforming;
                }, "original-hand shelf transfer", nativeField ? 115f : 75f);
                if (nativeField)
                {
                    executive.Ask("spark ability field native status");
                    log("TELEKINETIC status: " + executive.LastAnswer);
                    Require(executive.LastAnswer.StartsWith(cancelWhileHeld ? "CANCELLED VERIFIED" : "INSTALLED VERIFIED", StringComparison.Ordinal), executive.LastAnswer);
                }
                if (cancelWhileHeld)
                {
                    var arms = performer.GetComponent<SparkTelescopicArms>();
                    await Wait(() => !item.IsMoving && arms.IsRightArmResting, "stock and arm recovery after cancellation");
                    Require(!performer.Succeeded && observedHeldStock && nativePlacements == 0 &&
                        !slot.Occupant && source.InstalledItem == item && !supply.IsOutputActive &&
                        Vector3.Distance(originalPosition, item.transform.position) < .001f &&
                        !context.Layout.SceneBindings.TryGetTerminal(alias + "_Input", out _),
                        "Cancelled stock transfer did not return custody or masked terminals.");
                    log("PASS Held-stock cancellation returned the resistor to storage, cleared the destination, and released the original arm.");
                    return null;
                }
                Require(performer.Succeeded && observedHeldStock && nativePlacements == 1 && !supply.IsOutputActive &&
                    slot.InstalledItem == item && source.Occupant != item && !manager.IsCompleted,
                    $"Placement stopped: {performer.LastError} Held stock observed={observedHeldStock}, native commits={nativePlacements}.");
                await Wait(() => context.Layout.SceneBindings.TryResolveLivePair(context.Layout, "SwitchOutput", alias + "_Input",
                    out _, out var input, out _) && input.Owner == item.GetComponent<SparkResistor>() &&
                    context.Layout.SceneBindings.TryGetTerminal(alias + "_Output", out var output) && output.Owner == input.Owner,
                    "real runtime aliases for the installed part");
                log($"PASS Level {number} original hand carried existing {ohms} Ω stock and installed it through the native shelf. Both live terminals belong to that part.");
                return item.GetComponent<SparkResistor>();
            }
            finally { shelf.ItemPlaced -= OnPlaced; }
        }

        private static async Task VerifyPoweredReplacement(int number, LevelGamePlayManager manager,
            SparkProExecutive executive, SparkEngineeringControlHub hub, SparkNativeWireDirector director,
            SignalWireBuilder builder, Action<string> log, bool verifyPowerTopology, SparkNativeWireCinematic physicalPlacement)
        {
            var context = SparkAILevelContext.Capture(manager);
            var prefab = manager.LayoutLoader.ActiveSourcePrefab;
            var bindings = context.Layout.SceneBindings;
            Require(SparkUniversalConstructionEditor.TryReadMissionWires(context.Definition, prefab,
                out var wires, out string evidence, out string reason), reason);
            Require(bindings.TryGetComponent("PowerSupply_01", out var supplyComponent) &&
                supplyComponent is SparkPowerSupply, "The authored replacement level has no bound power supply.");
            Require(bindings.TryGetComponent("Power_Switch", out var switchComponent) &&
                switchComponent is SparkSwitch, "The authored replacement level has no bound bench switch.");
            var supply = (SparkPowerSupply)supplyComponent;
            var powerSwitch = (SparkSwitch)switchComponent;
            SparkInteractionContext Use(SparkElectronicObject device) => new(executive, device,
                SparkInteractionType.Toggle, SparkToolType.Select, device.transform.position, Vector3.up,
                default, device.gameObject);
            var supplyUse = Use(supply);
            var switchUse = Use(powerSwitch);
            var isolated = supply.SetOutput(false, supplyUse);
            Require(isolated.Succeeded && !supply.IsOutputActive, "The native supply failed to isolate.");
            Require(!powerSwitch.IsClosed || powerSwitch.Toggle(switchUse).Succeeded && !powerSwitch.IsClosed,
                "The native switch failed to open before construction.");

            var slot = context.Layout.GetComponentsInChildren<SparkShelfSlot>(true)
                .Single(candidate => candidate.SlotId == "Register_Slot_2" && candidate.Kind == SparkShelfSlotKind.Workstation);
            var shelf = Object.FindFirstObjectByType<SparkObjectShelf>();
            string alias = number == 14 ? "R_LIMIT" : number == 15 ? "R1" : "R2";
            int ohms = number == 12 ? 220 : 330;
            var registeredStock = verifyPowerTopology ? shelf.RegisteredItems
                .Where(item => item && item.IsInStorage && item.CanBeSelected &&
                    item.TryGetComponent<SparkResistor>(out var part) && Mathf.Approximately(part.ResistanceOhms, ohms))
                .ToArray() : null;
            var device = verifyPowerTopology ? director.GetComponent<SparkEngineeringDeviceOperator>() : null;
            if (verifyPowerTopology)
                Require(device && registeredStock.Length > 0, "The replacement must come from registered stock.");
            var plan = ScriptableObject.CreateInstance<SparkNativeWiringPlan>();
            try
            {
                executive.Ask("spark auto mode");
                executive.Ask("hey Spark draw current level");
                Require(!hub.IsExecuting && !director.IsBusy, "Production permitted an unreviewed replacement plan.");
                var resistor = physicalPlacement
                    ? await VerifyPhysicalStockPlacement(number, manager, executive, director, physicalPlacement, log)
                    : await PlaceVerificationResistor(shelf, slot, context.Layout.transform, ohms);
                if (verifyPowerTopology)
                    Require(slot.InstalledItem && registeredStock.Contains(slot.InstalledItem) &&
                        !resistor.transform.IsChildOf(context.Layout.transform),
                        "The preflight fixture requires a real stock resistor outside the level hierarchy.");
                await Wait(() => bindings.TryResolveLivePair(context.Layout,
                    "SwitchOutput", alias + "_Input", out _, out var input, out _) && input.Owner == resistor,
                    "native shelf installed the authored resistor");
                log($"Native shelf installed {ohms} Ω in {slot.SlotId}. " +
                    (physicalPlacement ? "Spark carried the live stock with its original hand." : "Shelf movement used its normal player API."));

                plan.LoadDraft(new SparkNativeWiringPlan.RecordedDraft
                    { levelNumber = number, layoutName = prefab.name, wires = wires });
                Require(plan.TryApprove("In-memory physical construction fixture", evidence, out reason), reason);
                Require(plan.ReviewAuthoredRevision(context.Definition, prefab, out reason), reason);
                var cache = typeof(SparkEngineeringControlHub).GetField("loadedPlans",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Require(cache != null, "The reviewed practice-plan cache is missing.");
                cache.SetValue(hub, new[] { plan });
                if (verifyPowerTopology)
                {
                    Require(!device.WiringReadyForPowerOn(manager, context, out reason) &&
                        reason.Contains("missing", StringComparison.OrdinalIgnoreCase) && !supply.IsOutputActive, reason);
                    log("PASS The Device Operator rejected power before native construction links were installed.");
                }

                executive.Ask("hey Spark draw current level");
                Require(hub.IsExecuting, executive.LastAnswer);
                int count = 0;
                await Wait(() =>
                {
                    Require(!supply.IsOutputActive, "The source energized while physical wiring was active.");
                    while (count < hub.CompletedSteps)
                    {
                        var step = wires[count++];
                        Require(bindings.TryResolveLivePair(context.Layout, step.fromId, step.toId,
                            out var from, out var to, out _) && manager.CircuitSystem.HasConnectionBetween(from, to),
                            $"Native circuit did not confirm {step.fromId} → {step.toId}.");
                        log($"Physical cable {count}/{wires.Length}: {step.fromId} → {step.toId} registered.");
                    }
                    return !hub.IsExecuting;
                }, "all physical replacement wires", 350f);
                Require(count == wires.Length && hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Completed,
                    hub.LastMessage + " " + director.LastStatus);
                log($"PASS Level {number} {count}/{wires.Length} original-hand cables with native circuit registration.");

                await Wait(() => manager.HasCurrentElectricalEvaluation, "fresh isolated topology evaluation");
                Require(!manager.SourceShorted && !manager.TargetShorted && !manager.Overloaded &&
                    !builder.IsDrawing && !powerSwitch.IsClosed, "Native power preflight rejected the built circuit.");
                if (verifyPowerTopology)
                {
                    Require(device.WiringReadyForPowerOn(manager, context, out reason) && !supply.IsOutputActive, reason);
                    log("PASS Device Operator accepts the installed stock resistor via its native workstation bindings.");
                    var switchPort = powerSwitch.GetComponent<SparkEngineeringDevicePort>();
                    if (!switchPort) switchPort = powerSwitch.gameObject.AddComponent<SparkEngineeringDevicePort>();
                    switchPort.EditorInitializeSwitch(powerSwitch);
                    var supplyPort = supply.GetComponent<SparkEngineeringDevicePort>();
                    if (!supplyPort) supplyPort = supply.gameObject.AddComponent<SparkEngineeringDevicePort>();
                    supplyPort.EditorInitializePower(supply);
                    executive.Ask("spark assisted mode");
                    Require(switchPort.PhysicalLever, "The verification needs the authored Level 12 lever.");
                    await Operate(executive, device, switchPort.DeviceId, true);
                    Require(powerSwitch.IsClosed && !supply.IsOutputActive &&
                        director.GetComponent<SparkTelescopicArms>().IsRightArmResting,
                        "The original hand did not finish closing the isolated switch.");
                    await Wait(() => manager.HasCurrentElectricalEvaluation, "fresh solver after the physical press");
                    await Operate(executive, device, supplyPort.DeviceId, true);
                    Require(supply.IsOutputActive, "The Device Operator did not confirm native virtual power.");
                    log("PASS Temporary Assisted approval operated the original-hand switch and the native virtual supply.");
                }
                else
                {
                    Require(supply.SetOutput(true, supplyUse).Succeeded && supply.IsOutputActive,
                        "The fixture could not energize the isolated supply.");
                    Require(powerSwitch.Toggle(switchUse).Succeeded && powerSwitch.IsClosed,
                        "The fixture could not close the authored switch.");
                }
                await Wait(() => manager.HasCurrentElectricalEvaluation && (manager.IsCompleted || manager.IsFailed),
                    "fresh powered replacement objectives; current evaluator " +
                    manager.SatisfiedTargetCount + "/" + context.Definition.TargetCount, 12f);
                Require(manager.IsCompleted && manager.SatisfiedTargetCount == context.Definition.TargetCount,
                    $"Official evaluator {manager.SatisfiedTargetCount}/{context.Definition.TargetCount}. {manager.LastFailureReason}");
                log($"PASS Level {number} official evaluator {manager.SatisfiedTargetCount}/{context.Definition.TargetCount}. " +
                    (verifyPowerTopology ? "The fixture authorized Assisted native device operations after isolated original-hand wiring."
                        : "The fixture operated native power after isolated original-hand wiring."));
            }
            finally
            {
                if (hub.IsExecuting) hub.CancelAutomation();
                if (supply && supply.IsOutputActive) supply.SetOutput(false, supplyUse);
                hub.Reload();
                Object.Destroy(plan);
            }
        }

        private static async Task VerifyBackupRecipe(LevelGamePlayManager manager, SparkProExecutive executive,
            SignalWireBuilder builder, Action<string> log)
        {
            const string source = "Game-Creations/Level Creations/Level-29/Level29_Exact_Wiring.csv";
            await Wait(() => manager.ActiveLevel && manager.ActiveLevel.LevelNumber == 29 &&
                manager.LayoutLoader.ActiveLayout && manager.LayoutLoader.ActiveBindings, "active Level 29 layout");
            var layout = manager.LayoutLoader.ActiveLayout;
            var bindings = manager.LayoutLoader.ActiveBindings;
            var observer = layout.GetComponentsInChildren<SparkLevel29AutomaticBackup>().Single();
            var rows = File.ReadAllLines(source).Skip(1).Select(line => line.Split(',')).ToArray();
            Require(rows.Length == 11 && rows.All(row => row.Length == 3) && rows[0][0] == "F0" &&
                rows.Skip(1).Select(row => row[0]).SequenceEqual(Enumerable.Range(1, 10).Select(index => $"W{index}")),
                "The exact authored table no longer describes F0 and W1 through W10.");

            Require(bindings.TryGetComponent("Power_Switch", out var switchPart) && switchPart is SparkSwitch,
                "The main switch needs its authored binding.");
            var main = (SparkSwitch)switchPart;
            var use = new SparkInteractionContext(executive, main, SparkInteractionType.Toggle, SparkToolType.Select,
                main.transform.position, Vector3.up, default, main.gameObject);
            void SetMain(bool closed)
            {
                if (main.IsClosed != closed)
                    Require(main.Toggle(use).Succeeded && main.IsClosed == closed, "The native main switch did not change state.");
            }
            SetMain(false);
            executive.Ask("spark manual mode");
            foreach (string[] row in rows)
                await Wait(() => bindings.TryResolveLivePair(layout, row[1], row[2], out _, out _, out _),
                    $"live endpoints for {row[0]} {row[1]} → {row[2]}; {observer.Status}", 8f);
            log("PASS Level 29 resolved all authored terminal IDs against the live layout and workstation parts.");

            var connections = new List<SparkCircuitConnection>();
            foreach (string[] row in rows)
            {
                Require(bindings.TryResolveLivePair(layout, row[1], row[2], out var from, out var to, out string error), error);
                if (manager.CircuitSystem.HasConnectionBetween(from, to))
                {
                    log($"Existing native wire: {row[0]} {row[1]} → {row[2]}.");
                    continue;
                }
                if (row[0] == "F0")
                {
                    // Fixed conductors may use an installed wire component with separate contact edges.
                    manager.CircuitSystem.GetConnections(from, connections);
                    var opposite = new List<SparkCircuitConnection>();
                    manager.CircuitSystem.GetConnections(to, opposite);
                    bool fixedFeed = connections.Select(edge => edge.GetOther(from)).Any(contact =>
                        contact && contact.Owner is SparkSingleWire wire && wire.IsConducting &&
                        opposite.Any(link => link.GetOther(to) && link.GetOther(to).Owner == wire));
                    if (fixedFeed)
                    {
                        log("Existing native fixed conductor links the battery to MAIN.");
                        continue;
                    }
                    log("Level 29 authoring gap: fixed feed F0 is absent. The fixture will install its exact published pair with the player Wire Tool.");
                }
                Require(!main.IsClosed && builder.BeginWire(from, WirePolarity.Positive) &&
                    builder.TryFinishTerminalWire(to) && manager.CircuitSystem.HasConnectionBetween(from, to),
                    $"The isolated native Wire Tool rejected {row[0]} {row[1]} → {row[2]}.");
                log($"Native tool registered {row[0]} {row[1]} → {row[2]}.");
            }
            try
            {
                await Wait(() => observer.Stage == 1, "native observer accepts the isolated topology");
                log("PASS Level 29 native solver observer accepted the exact isolated topology.");
                SetMain(true);
                await Wait(() => observer.Stage == 2, "accepted capacitor charge", 45f);
                log("PASS Level 29 native observer qualified capacitor charge.");
                SetMain(false);
                await Wait(() => observer.Stage == 4, "accepted automatic isolation and sustained backup");
                log("PASS Level 29 native observer qualified isolation and sustained automatic backup.");
                SetMain(true);
                await Wait(() => observer.Stage == 6 && manager.HasCurrentElectricalEvaluation &&
                    manager.IsCompleted && manager.SatisfiedTargetCount == manager.ActiveLevel.TargetCount,
                    "native recharge and official evaluation", 45f);
                Require(manager.SatisfiedTargetCount == 6, "The authored backup lesson expects six official objectives.");
                log("PASS Level 29 native player-tool replay reached official 6/6 through charge, isolation, backup and recharge.");
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException($"Level 29 observer stage {observer.Stage}. {observer.Status}", exception);
            }
            finally { SetMain(false); }
        }

        private static async Task VerifyKelvinRecipe(LevelGamePlayManager manager, SparkProExecutive executive,
            SignalWireBuilder builder, Action<string> log)
        {
            const string source = "Game-Creations/Level Creations/Level-37/Level37_Kelvin_Test/Level37_Exact_Wiring.csv";
            await Wait(() => manager.ActiveLevel && manager.ActiveLevel.LevelNumber == 37 &&
                manager.LayoutLoader.ActiveLayout && manager.LayoutLoader.ActiveBindings, "active Level 37 layout");
            var layout = manager.LayoutLoader.ActiveLayout;
            var bindings = manager.LayoutLoader.ActiveBindings;
            var fixture = layout.GetComponentsInChildren<SparkLevel37KelvinTest>().Single();
            var supply = fixture.source;
            var rows = File.ReadAllLines(source).Skip(1).Select(line => line.Split(',')).ToArray();
            Require(supply && rows.Length == 7 && rows.All(row => row.Length == 3) &&
                rows.Select(row => row[0]).SequenceEqual(Enumerable.Range(1, 7).Select(index => $"W{index:D2}")),
                "Expected the native supply and published Level 37 fixture links.");
            executive.Ask("spark manual mode");
            var use = new SparkInteractionContext(executive, supply, SparkInteractionType.Toggle, SparkToolType.Select,
                supply.transform.position, Vector3.up, default, supply.gameObject);

            void Power(bool enabled)
            {
                if (supply.IsOutputActive != enabled)
                    Require(supply.SetOutput(enabled, use).Succeeded && supply.IsOutputActive == enabled,
                        "The native Kelvin bench supply did not confirm its output state.");
            }
            void Wire(string[] row)
            {
                Require(!supply.IsOutputActive, $"{row[0]} requires the isolated Kelvin bench supply.");
                Require(bindings.TryResolveLivePair(layout, row[1], row[2], out var from, out var to, out string error), error);
                if (!manager.CircuitSystem.HasConnectionBetween(from, to))
                    Require(builder.BeginWire(from, WirePolarity.Positive) && builder.TryFinishTerminalWire(to) &&
                        manager.CircuitSystem.HasConnectionBetween(from, to), $"Native Wire Tool rejected {row[0]}.");
                log($"Native Kelvin link {row[0]} {row[1]} → {row[2]}.");
            }
            bool Recorded(int gate) => bindings.TryGetComponent(SparkLevel37KelvinTest.Gates[gate], out var part) &&
                part == supply;

            try
            {
                Power(false);
                foreach (string[] row in rows.Take(5)) Wire(row);
                Power(true);
                await Wait(() => fixture.readLoop && fixture.readLoop.interactable, "native FORCE measurement");
                fixture.ReadLoop();
                await Wait(() => Recorded(0), "recorded two-wire loop result");
                Power(false);
                await Wait(() => manager.HasCurrentElectricalEvaluation && !fixture.readLoop.interactable,
                    "fresh isolated electrical state before SENSE");
                Require(Recorded(0) && !Recorded(1), "Isolation cleared the FORCE evidence or exposed an unmeasured SENSE gate.");
                foreach (string[] row in rows.Skip(5)) Wire(row);
                await Wait(() => manager.HasCurrentElectricalEvaluation, "fresh isolated SENSE topology");
                Require(Recorded(0) && !Recorded(1), "Adding the isolated SENSE links invalidated the FORCE reading.");
                log("PASS Level 37 retained the native FORCE reading through isolation and two exact SENSE connections.");

                Power(true);
                await Wait(() => fixture.readKelvin && fixture.readKelvin.interactable, "native Kelvin baseline");
                fixture.ReadKelvin();
                await Wait(() => Recorded(1) && fixture.loadCase.interactable, "verified baseline and first fault case");
                fixture.LoadCase();
                await Wait(() => fixture.diagnoseLead.interactable, "native lead fault readings");
                fixture.DiagnoseLead();
                await Wait(() => Recorded(2) && fixture.loadCase.interactable, "first native diagnosis");
                fixture.LoadCase();
                await Wait(() => fixture.diagnoseConnector.interactable, "native connector fault readings");
                fixture.DiagnoseConnector();
                await Wait(() => Recorded(3) && fixture.fitConnector.interactable, "second native diagnosis");
                fixture.FitConnector();
                await Wait(() => Recorded(4) && fixture.replaceLead.interactable, "verified connector repair");
                fixture.ReplaceLead();
                await Wait(() => Recorded(5) && manager.HasCurrentElectricalEvaluation && manager.IsCompleted &&
                    manager.SatisfiedTargetCount == 6, "restored fixture and six official objectives");
                log("PASS Level 37 native player-tool replay reached official 6/6 through the FORCE reading, isolated SENSE wiring, diagnoses and repair.");
            }
            finally { if (builder.IsDrawing) builder.CancelWire(); Power(false); }
        }

        private static async Task VerifyBoard99Copper(SparkLevel99Process board, LevelGamePlayManager manager,
            SparkProExecutive executive, SparkNativeWireDirector director, SparkAINativeSignalWirePort port,
            SignalWireBuilder builder, Action<string> log, bool allRoutes)
        {
            await Wait(() => builder.Circuit == manager.CircuitSystem, "native Level 99 Wire Tool");
            Require(board.Stage == 0 && !board.Powered && board.Installed == 0, "The replay needs an empty isolated board.");
            for (int index = 0; index < board.parts.Length; index++)
            {
                board.SelectFootprint(index);
                board.SelectPart(index);
                Require(board.FitPart() && board.Solder() && board.parts[index].contact.IsClosed,
                    "The native fixture could not fit and solder " + board.parts[index].label);
            }
            await Wait(() => board.Stage == 1 && manager.HasCurrentElectricalEvaluation &&
                manager.SatisfiedTargetCount == 1, "official Level 99 assembly objective");
            var copper = (ISparkBoardCopperRoute)board;
            Require(!copper.TryPreparePhysicalRoute(board.jumper.id, out _, out _, out _),
                "A protected jumper bypassed the isolated assembly prerequisites.");
            var firstViaRoute = board.routes.First(row => row.barrel);
            Require(!copper.TryPreparePhysicalRoute(firstViaRoute.id, out _, out _, out _),
                "The physical route bypassed its open via.");
            log($"Level 99 native fixture fitted and soldered {board.Installed} parts.");
            bool Authorized() => board && board.layout == manager.LayoutLoader.ActiveLayout && !board.Powered &&
                !executive.ExamMode && !manager.IsFailed;
            var performer = director.GetComponent<SparkNativeWireCinematic>();
            int routed = 0;
            var routeBatch = allRoutes ? board.routes.Append(board.jumper) : new[] { firstViaRoute };
            foreach (var route in routeBatch)
            {
                bool jumper = route == board.jumper;
                if (route.barrel && !route.barrel.IsConducting)
                {
                    board.SelectRoute(Array.IndexOf(board.routes, route));
                    Require(board.PlateVia() && route.barrel.IsConducting, "The native fixture could not plate " + route.viaId);
                    log($"Level 99 native fixture plated {route.viaId} for {route.id}.");
                }
                Require(copper.TryPreparePhysicalRoute(route.id, out var from, out var to, out string error) &&
                    from == route.from && to == route.to && !copper.OwnsPhysicalRoute(route.id, to, from, builder, false),
                    error ?? "The board accepted reversed endpoints.");
                bool sawNativePreview = false;
                int attached = 0;
                void Observe(SparkTerminal a, SparkTerminal b, SignalPath cable)
                {
                    if (a == from && b == to && cable) attached++;
                }
                builder.TerminalWireConnected += Observe;
                try
                {
                    performer.StartCoroutine(performer.RouteBoardCopper(copper, route.id, port, director.Workbench, Authorized));
                    await Wait(() =>
                    {
                        sawNativePreview |= builder.IsDrawing && performer.IsPhysicalCable && performer.TryGetHeldCableGrip(out _);
                        return !performer.IsPerforming;
                    }, $"original-hand Level 99 route {route.id}", 115f);
                    if (!jumper) routed++;
                    Require(performer.Succeeded && sawNativePreview && attached == 1 &&
                        manager.CircuitSystem.HasConnectionBetween(from, to) && board.Routed == routed &&
                        (!jumper || board.JumperPresent) && !port.HasBoardRoute && !builder.IsDrawing && !board.Powered,
                        $"{route.id}: {performer.LastError} Native preview {sawNativePreview}, attached {attached}, board confirms {board.Routed}.");
                    log($"PASS Level 99 {route.id} original-hand copper and retraction verified with native circuit and board readback.");
                }
                finally { builder.TerminalWireConnected -= Observe; }
            }
            if (allRoutes)
            {
                await Wait(() => board.Stage == 2 && board.Plated == SparkLevel99Process.ViaCount &&
                    manager.HasCurrentElectricalEvaluation && manager.SatisfiedTargetCount == 2,
                    "official Level 99 copper and jumper objective");
                log($"PASS Level 99 original-hand isolated copper {board.Routed}/82 and jumper {board.jumper.id}. " +
                    $"Native fixture plated {board.Plated}/18 vias. Official evaluator 2/6.");
            }
        }

        private static async Task VerifyBoardConstruction(SparkLevel100Process board, LevelGamePlayManager manager,
            SignalWireBuilder builder, Action<string> log, SparkNativeWireDirector physicalPilot, int physicalRouteCount)
        {
            bool Apply(BoardAction action, string target, string route, out SparkTerminal from,
                out SparkTerminal to, out string reason) =>
                board.TryExecuteConstructionAction(action, target, route, out from, out to, out reason);

            Require(!Apply(BoardAction.SolderPart, board.parts[0].label, null, out _, out _, out string error) &&
                error.Contains("fitted", StringComparison.Ordinal), "Unexpected result from solder before fitting: " + error);
            foreach (var part in board.parts)
            {
                Require(Apply(BoardAction.FitPart, part.label, null, out _, out _, out error) &&
                    !part.contact.IsClosed, $"{part.label} fit: {error}");
                Require(Apply(BoardAction.SolderPart, part.label, null, out _, out _, out error) &&
                    part.contact.IsClosed, $"{part.label} solder: {error}");
            }
            await Wait(() => board.Stage == 1 && manager.SatisfiedTargetCount == 1, "isolated board assembly objective");
            log($"PASS Level 100 native action executor fitted and soldered {board.Installed} parts by authored ID.");
            if (physicalPilot)
            {
                var firstRoute = board.routes.Single(value => value.id == "W001");
                var performer = physicalPilot.GetComponent<SparkNativeWireCinematic>();
                var port = physicalPilot.GetComponent<SparkAINativeSignalWirePort>();
                var executive = physicalPilot.GetComponent<SparkProExecutive>();
                Require(performer && port && executive, "The native board needs the original-hand performer and player Wire Tool.");
                Require(firstRoute.from.SharesElectricalOwnerWith(firstRoute.to) &&
                    !port.Begin(firstRoute.from, firstRoute.to, out error) && error.Contains("same component"),
                    "The ordinary cable guard did not reject the same-owner board route.");
                bool Valid() => board && board.layout == manager.LayoutLoader.ActiveLayout && !board.Powered &&
                    !executive.ExamMode && !manager.IsFailed;
                Require(!Apply(BoardAction.PrepareCopper, board.jumper.id, null, out _, out _, out error),
                    "The protected jumper was available before the physical copper batch.");
                for (int index = 0; index < physicalRouteCount; index++)
                {
                    bool jumper = index == board.routes.Length;
                    var route = jumper ? board.jumper : board.routes[index];
                    if (route.barrel && !route.barrel.IsConducting)
                    {
                        Require(Apply(BoardAction.PlateVia, route.viaId, route.id, out _, out _, out error) &&
                            route.barrel.IsConducting, error);
                        log($"Native fixture closed {route.viaId} before original-hand route {route.id}.");
                    }
                    bool sawNativePreview = false;
                    int attached = 0;
                    void Observe(SparkTerminal from, SparkTerminal to, SignalPath cable)
                    {
                        if (from == route.from && to == route.to && cable) attached++;
                    }
                    builder.TerminalWireConnected += Observe;
                    try
                    {
                        performer.StartCoroutine(performer.RouteBoardCopper(board, route.id, port, physicalPilot.Workbench, Valid));
                        await Wait(() =>
                        {
                            sawNativePreview |= builder.IsDrawing && performer.IsPhysicalCable &&
                                performer.TryGetHeldCableGrip(out _);
                            return !performer.IsPerforming;
                        }, $"original-hand native copper route {route.id}", 115f);
                        Require(performer.Succeeded && sawNativePreview && attached == 1 &&
                            manager.CircuitSystem.HasConnectionBetween(route.from, route.to) &&
                            (jumper ? board.JumperPresent && board.Routed == index : board.Routed == index + 1) &&
                            !port.IsWiring && !port.HasBoardRoute && !builder.IsDrawing && !board.Powered,
                            $"{route.id}: {performer.LastError} Native preview {sawNativePreview}, attached {attached}, board confirms {board.Routed}.");
                        log($"PASS Level 100 {route.id} used an exact isolated board route and the physical original hand. Native tool, graph and board readback agree.");
                    }
                    finally { builder.TerminalWireConnected -= Observe; }
                }
                if (physicalRouteCount == board.routes.Length + 1)
                {
                    await Wait(() => board.Stage == 2 && board.Plated == SparkLevel100Process.ViaCount &&
                        manager.SatisfiedTargetCount == 2 && manager.HasCurrentElectricalEvaluation,
                        "native evaluator for completed original-hand copper and protected jumper");
                    log($"PASS Level 100 original-hand copper completed {board.Routed}/92 routes and {board.jumper.id}. " +
                        $"Native fixture plate count {board.Plated}/20; isolated official evaluator 2/6.");
                }
                return;
            }

            Require(!Apply(BoardAction.PrepareCopper, board.jumper.id, null, out _, out _, out error),
                "The protected jumper was available before the board copper was ready.");
            var viaRoute = board.routes.First(route => route.barrel);
            Require(!Apply(BoardAction.PlateVia, "UNKNOWN_VIA", viaRoute.id, out _, out _, out error),
                "A mismatched via ID was accepted.");
            Require(!Apply(BoardAction.PrepareCopper, viaRoute.id, null, out _, out _, out error) &&
                error.Contains("via", StringComparison.OrdinalIgnoreCase), "Copper was available before its native via.");

            void VerifyCopper(SparkLevel100Process.Route route)
            {
                if (route.barrel)
                    Require(Apply(BoardAction.PlateVia, route.viaId, route.id, out _, out _, out error) &&
                        route.barrel.IsConducting, $"{route.id} via {route.viaId}: {error}");
                Require(Apply(BoardAction.PrepareCopper, route.id, null, out var from, out var to, out error) &&
                    from == route.from && to == route.to, $"{route.id} route ownership: {error}");
                Require(builder.BeginWire(from, WirePolarity.Positive), $"Player Wire Tool refused {route.id} source.");
                Require(!Apply(BoardAction.PrepareCopper, route.id, null, out _, out _, out error) &&
                    error.Contains("current player wire", StringComparison.OrdinalIgnoreCase),
                    $"{route.id} attempted to replace an active native cable.");
                Require(builder.TryFinishTerminalWire(to) && manager.CircuitSystem.HasConnectionBetween(from, to),
                    $"Player Wire Tool did not register {route.id}.");
                log($"Native board readback: {route.id}" + (route.barrel ? $" via {route.viaId} conducting." : "."));
            }

            foreach (var route in board.routes) VerifyCopper(route);
            VerifyCopper(board.jumper);
            await Wait(() => board.Stage == 2 && manager.SatisfiedTargetCount == 2 && manager.HasCurrentElectricalEvaluation,
                "native board copper and protected jumper objectives");
            Require(board.Plated == SparkLevel100Process.ViaCount && board.Routed == SparkLevel100Process.RouteCount &&
                board.JumperPresent && !board.Powered && !manager.IsCompleted, "The isolated board readback is incomplete.");
            log($"PASS Level 100 native isolated assembly: {board.Installed}/70 parts, {board.Plated}/20 vias, " +
                $"{board.Routed}/92 routes, {board.jumper.id}, official evaluator 2/6.");
        }

        private static async Task Begin(SparkProExecutive executive, SparkNativeWireDirector director, SparkEngineeringControlHub hub)
        {
            executive.Ask("spark suggest next wire");
            Require(executive.LastAnswer.Contains("SUGGESTION ONLY", StringComparison.OrdinalIgnoreCase) &&
                !director.IsBusy && !hub.IsExecuting, executive.LastAnswer);
            executive.Ask("spark approve suggested wire");
            Require(hub.IsExecuting, executive.LastAnswer);
            await Wait(() => director.IsBusy || !hub.IsExecuting, "v14 handoff to native Wire Tool");
            Require(director.IsBusy, hub.LastMessage);
        }

        private static async Task<SparkResistor> PlaceVerificationResistor(SparkObjectShelf shelf,
            SparkShelfSlot slot, Transform layout, int ohms)
        {
            Require(shelf, "The authored level needs a native component shelf.");
            bool Matches(SparkShelfItem item)
            {
                var resistor = item ? item.GetComponentInChildren<SparkResistor>() : null;
                return resistor && Mathf.Approximately(resistor.ResistanceOhms, ohms);
            }
            if (Matches(slot.InstalledItem)) return slot.InstalledItem.GetComponentInChildren<SparkResistor>();
            if (slot.Occupant)
            {
                var previous = slot.Occupant;
                Require(shelf.TryReturnToShelf(previous), $"Could not return {previous.name} through the native shelf.");
                await Wait(() => !previous.IsMoving && !slot.Occupant, "previous resistor returned to storage");
            }
            var item = shelf.RegisteredItems.FirstOrDefault(candidate => candidate && !candidate.IsAtWorkbench && Matches(candidate));
            if (!item)
            {
                string path = $"Assets/My_Assets/_Project_Spark/Prefabs/Electronic Components/Registers/Resistor_{ohms} Ω.prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Require(prefab, $"Missing authored {ohms} ohm inventory item.");
                item = Object.Instantiate(prefab, layout).GetComponent<SparkShelfItem>();
                shelf.RegisterLevelItems(layout);
            }
            Require(item && shelf.MoveToSlot(item, slot), $"Native shelf refused {ohms} ohms in {slot.SlotId}.");
            await Wait(() => !item.IsMoving && slot.InstalledItem == item, "native resistor placement completed");
            return item.GetComponentInChildren<SparkResistor>();
        }

        private static void VerifyCableGeometry(Action<string> log)
        {
            Vector3 source = Vector3.zero;
            Vector3 end = Vector3.right * 1.16f;
            var valid = new[] { source, Vector3.right * .58f + Vector3.down * .12f, end };
            Require(SparkAINativeSignalWirePort.TryValidateCableGeometry(valid, source, 1.30f, .025f,
                out float route, out float segment, out string reason), reason);
            float rise = Mathf.Sqrt(5.27f * 5.27f - .58f * .58f);
            var historicalLength = new[] { source, new Vector3(.58f, rise, 0f), end };
            Require(!SparkAINativeSignalWirePort.TryValidateCableGeometry(historicalLength, source, 12f, .025f,
                out float badRoute, out _, out _) && Mathf.Abs(badRoute - 10.54f) < .001f,
                "A 10.54-unit visual route escaped the native cable geometry guard.");
            Require(!SparkAINativeSignalWirePort.TryValidateCableGeometry(valid, source, .8f, .025f,
                out _, out _, out _), "An overstretched lead was accepted.");
            Require(!SparkAINativeSignalWirePort.TryValidateCableGeometry(valid, Vector3.up * .02f, 1.30f, .025f,
                out _, out _, out _), "A stale source position was accepted.");
            Require(!SparkAINativeSignalWirePort.TryValidateCableGeometry(
                new[] { source, Vector3.right, Vector3.right * .6f, end }, source, 2f, .025f,
                out _, out _, out _), "A backward cable segment was accepted.");
            log($"PASS Cable geometry contract. Normal {route:F3} over 1.160, peak segment {segment:F3}. " +
                $"Rejected synthetic {badRoute:F3} route, short lead, stale source and backward segment.");
        }

        private static async Task VerifyStandingSwitch(SparkProExecutive executive, SparkEngineeringDeviceOperator device,
            SparkV5FlightController flight, NavMeshAgent agent, SparkSwitch powerSwitch, Action<string> log, bool closeup = false)
        {
            var lever = powerSwitch.GetComponent<SwitchLeverController>();
            var arm = executive.GetComponent<SparkTelescopicArms>();
            Vector3 point = default;
            Require(lever && arm && lever.TryGetPressPoint(out point), "The physical switch press bindings are missing.");
            async Task VerifyPress(bool on)
            {
                bool previous = powerSwitch.IsClosed;
                Require(previous != on, "Expected an actual switch state change.");
                bool grounded = false;
                float gap = float.PositiveInfinity;
                Vector3 feet = default;
                void OnChanged()
                {
                    if (powerSwitch.IsClosed == previous || !float.IsPositiveInfinity(gap)) return;
                    grounded = !flight.IsFlying && agent.isOnNavMesh && !agent.hasPath &&
                        agent.velocity.sqrMagnitude < .0004f;
                    feet = flight.transform.position;
                    if (arm.TryGetGripPosition(SparkTelescopicArms.ManipulatorSide.Right, out var index))
                    {
                        gap = Vector3.Distance(index, lever.LeverTransform.TransformPoint(point));
                        if (closeup) SparkNativeCableVisualCapture.CaptureCloseup(on ? "switch-on" : "switch-off", flight.transform, index);
                    }
                }
                powerSwitch.VisualStateChanged += OnChanged;
                try { await Operate(executive, device, "Power_Switch", on); }
                finally { powerSwitch.VisualStateChanged -= OnChanged; }
                Require(grounded && powerSwitch.IsClosed == on && gap <= Mathf.Min(.005f, arm.ContactTolerance) && arm.IsRightArmResting &&
                    Vector3.Distance(feet, flight.transform.position) < .02f,
                    $"Switch press {on} failed standing, contact or release checks (grounded {grounded}, gap {gap:F4}, " +
                    $"arm resting {arm.IsRightArmResting}, drift {Vector3.Distance(feet, flight.transform.position):F4}).");
                log($"PASS Standing switch {(on ? "ON" : "OFF")}, root {feet:F3}, index gap {gap:F4} m, original arm retracted.");
            }
            if (!powerSwitch.IsClosed) await VerifyPress(true);
            await VerifyPress(false);
            await VerifyPress(true);
        }

        private static async Task Operate(SparkProExecutive executive, SparkEngineeringDeviceOperator device, string id, bool on)
        {
            executive.Ask($"spark propose device {id} {(on ? "on" : "off")}");
            Require(executive.LastAnswer.Contains("REVIEW ONLY", StringComparison.Ordinal), executive.LastAnswer);
            executive.Ask("spark approve device action");
            Require(device.IsBusy, executive.LastAnswer);
            await Wait(() => !device.IsBusy, "native device operation " + id, 100f);
            Require(device.LastStatus.StartsWith("VERIFIED", StringComparison.Ordinal), device.LastStatus);
        }

        internal static async Task InstallBridgeResistors(Transform layout, Action<string> log)
        {
            var shelf = Object.FindFirstObjectByType<SparkObjectShelf>();
            Require(shelf, "Level 20 requires the native resistor shelf.");
            var slots = layout.GetComponentsInChildren<SparkShelfSlot>()
                .Where(slot => slot.Kind == SparkShelfSlotKind.Workstation && slot.SlotId.StartsWith("Register_Slot_", StringComparison.Ordinal))
                .ToArray();
            Require(slots.Length == 4, $"Expected four authored resistor slots, found {slots.Length}.");
            foreach (var slot in slots)
            {
                int ohms = slot.SlotId.EndsWith("_TOP", StringComparison.Ordinal) ? 330 : 470;
                await PlaceVerificationResistor(shelf, slot, layout, ohms);
            }
            log("PASS Four authored bridge workstations populated via the native shelf with 330/470 ohm parts.");
        }

        private static async Task Wait(Func<bool> check, string description, float seconds = 35f)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!check())
            {
                Require(Time.realtimeSinceStartup < deadline, "Timed out waiting for " + description);
                await Task.Delay(35);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
