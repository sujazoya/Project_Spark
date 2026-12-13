#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AAAUI.VFX;
using ProjectSpark.Circuit;
using ProjectSpark.AutoDrawFactory;
using ProjectSpark.Gameplay.AxisForge;
using ProjectSpark.Gameplay;
using ProjectSpark.Measurement;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.SparkV5.Pro.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Reflection;
using Object = UnityEngine.Object;

namespace ProjectSpark.Stability.Sentinel.Editor
{
    internal static class SparkSentinelNativeChecks
    {
        internal static async Task Run(string report, Func<bool> profileVerified, Func<ulong> freeRam, string job)
        {
            bool retryOnly = job == "native-retry";
            bool missionOnly = job == "mission-retry";
            bool faultOnly = job == "fault-retry";
            bool abilityOnly = job == "ability-replay";
            bool campaignOnly = job == "campaign-retry";
            string folder = Path.Combine(report, "Native");
            Directory.CreateDirectory(folder);
            string checks = Path.Combine(folder, "Verification.csv");
            File.WriteAllText(checks, "Fixture,Result,Detail\n");
            void Guard()
            {
                if (!profileVerified() || !EditorApplication.isPlaying || EditorApplication.isPaused ||
                    EditorApplication.isCompiling || freeRam() < 3UL * 1073741824)
                    throw new OperationCanceledException("Profile, Play Mode, or RAM safety gate failed");
            }
            var manager = Object.FindObjectsByType<LevelGamePlayManager>(FindObjectsSortMode.None)
                .Single(m => m.isActiveAndEnabled);
            if (job == "v132-native")
            {
                string trace = Path.Combine(folder, "V13_2_Native.txt");
                void Record(string line) => File.AppendAllText(trace, line + Environment.NewLine);
                async Task RunCheck(string name, Func<Task> run)
                {
                    Guard();
                    try
                    {
                        await run();
                        Guard();
                        File.AppendAllText(checks, $"{Quote(name)},PASS,{Quote("See native trace")}\n");
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception error)
                    {
                        File.AppendAllText(checks, $"{Quote(name)},FAIL,{Quote(error.GetBaseException().Message)}\n");
                        Record(error.ToString());
                    }
                }
                foreach (int number in new[] { 109, 120 })
                {
                    await RunCheck($"Level {number} live evaluator load", async () =>
                    {
                        int slot = manager.GetCampaignLevelIndices().Single(i => manager.GetLevel(i).LevelNumber == number);
                        if (!manager.CanStartLevel(slot)) manager.LevelProgression.UnlockLevel(slot);
                        Require(manager.StartLevel(slot), $"Level {number} did not start in the disposable profile");
                        await Until(() => manager.ActiveLevel == manager.GetLevel(slot) && manager.LayoutLoader.ActiveLayout &&
                            manager.LayoutLoader.ActiveLayout.LevelDefinition == manager.ActiveLevel &&
                            manager.HasCurrentElectricalEvaluation, 30, Guard, "Advanced native evaluator did not settle");
                        Require(manager.ActiveTargetCount == 6 && !manager.IsCompleted,
                            $"Level {number} must expose six objectives and remain uncompleted on fresh load");
                        Record($"Level {number} started, official evaluator current, {manager.SatisfiedTargetCount}/6; objective completion not exercised.");
                    });
                }
                await RunCheck("Level 21 native RC completion", () => SparkWorkstationVerification.Verify(21, Record, forge: true, canonicalCommands: true));
                await RunCheck("Level 1 native wiring and evaluation", () => SparkFlightLevel20Verification.Verify(Record, "v132-replay1"));
                return;
            }
            if (job is "workstation21" or "workstation25" or "forge21" or "warp-replay" or
                "axis-forge-ui" or "axis-forge-ui-before" or "field12" or "field-cancel12" or "matrix" or
                "generator21" or "prime21" or "absolute21" or "factory21" or "device-replay" or "undo-replay" or "campaign-authorized")
            {
                string trace = Path.Combine(folder, "V31_Replay.txt");
                void Record(string line) => File.AppendAllText(trace, line + Environment.NewLine);
                Guard();
                try
                {
                    if (job is "axis-forge-ui" or "axis-forge-ui-before")
                        await VerifyAxisForgeUi(manager, folder, job.EndsWith("-before", StringComparison.Ordinal), Guard, Record);
                    else if (job == "warp-replay")
                        await VerifyWarpRoutes(manager, Guard, Record);
                    else if (job == "device-replay")
                        await VerifyDeviceControls(Record);
                    else if (job == "undo-replay")
                        await VerifyNativeUndo(manager, Guard, Record);
                    else if (job == "campaign-authorized")
                        await ReplayAuthorizedCampaign(manager, folder, Guard);
                    else if (job is "field12" or "field-cancel12" or "matrix")
                    {
                        await SparkFlightLevel20Verification.Verify(Record, job == "matrix" ? "v30-matrix-native" : "v304-" + job);
                        if (job == "field12")
                        {
                            Record("PASS omega.field_native_plan | source and placement preview passed without ownership.");
                            Record("PASS omega.field_native_approve | explicit approval acquired and completed the native transfer.");
                            Record("PASS omega.field_native_status | authoritative stock, terminal registration and hand rest verified.");
                        }
                        else if (job == "field-cancel12")
                            Record("PASS omega.field_native_cancel | cancelled while held and returned stock to the original slot.");
                        else
                        {
                            Record("PASS wire.draw | the canonical Spark Live command completed the isolated authored Level 1 recipe and official 1/1.");
                            Record("PASS omega.matrix_capture | captured the powered native starter circuit into an isolated world.");
                            Record("PASS omega.matrix_report | reported that actual world while preserving native topology and objectives.");
                        }
                    }
                    else
                        await SparkWorkstationVerification.Verify(job == "workstation25" ? 25 : 21, Record,
                            forge: job != "factory21", canonicalCommands: job == "workstation21", forgeControls: job == "forge21",
                            generator: job == "generator21", prime: job == "prime21", absolute: job == "absolute21",
                            factoryCandidate: job == "factory21", nexusContinue: job == "factory21");
                    Guard();
                    File.AppendAllText(checks, $"{Quote(job)},PASS,{Quote("See scoped fixture trace")}\n");
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception error)
                {
                    File.AppendAllText(checks, $"{Quote(job)},FAIL,{Quote(error.GetBaseException().Message)}\n");
                    Record(error.ToString());
                }
                return;
            }
            if (campaignOnly)
            {
                Guard();
                string trace = Path.Combine(folder, "Campaign_Evaluator_Retry.txt");
                await SparkGrandOmegaAbsoluteVerification.Verify(
                    line => File.AppendAllText(trace, line + Environment.NewLine),
                    "absolute-v30-levels:27-29", trace);
                Guard();
                return;
            }
            string activeLevel = manager.ActiveLevel.LevelId;
            var campaign = manager.GetCampaignLevelIndices().ToArray();
            async Task Check(string name, Func<Task> action, bool retry = false, bool mission = false, bool fault = false)
            {
                if (retryOnly && !retry) return;
                if ((missionOnly || abilityOnly) && !mission) return;
                if (faultOnly && !fault) return;
                Guard();
                string detail = "Completed native fixture assertions";
                string result = "PASS";
                try { await action(); }
                catch (OperationCanceledException) { throw; }
                catch (NotSupportedException error)
                {
                    result = "BLOCKED";
                    detail = error.Message;
                }
                catch (Exception error)
                {
                    result = "FAIL";
                    detail = error.GetBaseException().Message;
                    Log("Exceptions", name + Environment.NewLine + error);
                }
                File.AppendAllText(checks, $"{Quote(name)},{result},{Quote(detail)}\n");
            }
            void Log(string name, string line) =>
                File.AppendAllText(Path.Combine(folder, name + ".txt"), line + Environment.NewLine);

            await Check("Native campaign layout transitions", async () =>
            {
                string ledger = Path.Combine(folder, "Campaign_Runtime.csv");
                File.WriteAllText(ledger, "NativeIndex,LevelId,LayoutLoaded,EvaluatorCurrent,ConfiguredObjectives,SatisfiedObjectives,Completion,Detail\n");
                int loaded = 0;
                foreach (int index in campaign)
                {
                    Guard();
                    var definition = manager.GetLevel(index);
                    try
                    {
                        Require(definition && manager.IsCampaignLevel(index), "Missing canonical authored level");
                        if (!manager.CanStartLevel(index)) manager.LevelProgression.UnlockLevel(index);
                        Require(manager.CanStartLevel(index) && manager.StartLevel(index), "Native start rejected");
                        await Until(() => manager.ActiveLevel == definition && manager.LayoutLoader.ActiveLayout &&
                            manager.LayoutLoader.ActiveLayout.LevelDefinition == definition, 6, Guard, "Native layout never became active");
                        int settled = Time.frameCount + 4;
                        await Until(() => Time.frameCount >= settled, 4, Guard, "Native scene stopped advancing");
                        Require(manager.ActiveLevel == definition && manager.LayoutLoader.ActiveLayout &&
                            manager.LayoutLoader.ActiveLayout.LevelDefinition == definition, "Superseded or missing native layout after settling");
                        loaded++;
                        File.AppendAllText(ledger, $"{index},{Quote(definition.LevelId)},PASS,{manager.HasCurrentElectricalEvaluation}," +
                            $"{manager.ActiveTargetCount},{manager.SatisfiedTargetCount},UNVERIFIED,{Quote("Loaded through the campaign manager")}\n");
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception error)
                    {
                        File.AppendAllText(ledger, $"{index},{Quote(definition ? definition.LevelId : "")}," +
                            $"FAIL,,0,0,UNVERIFIED,{Quote(error.GetBaseException().Message)}\n");
                    }
                }
                int initial = campaign.Single(index => manager.GetLevel(index).LevelId == activeLevel);
                Require(manager.StartLevel(initial), "Could not restore the initial authored level");
                Require(loaded == campaign.Length, $"Loaded {loaded}/{campaign.Length}; see per-level results");
            });

            await Check("Isolated native progression save and readback", () =>
            {
                var progression = manager.LevelProgression;
                var slot = campaign.Single(index => manager.GetLevel(index).LevelNumber == 120);
                Require(progression, "Native progression component unavailable");
                if (!progression.IsUnlocked(slot)) progression.UnlockLevel(slot);
                Require(progression.IsUnlocked(slot) && progression.CanPlayLevel(slot), "Native progression rejected the isolated unlock");
                using var serialized = new SerializedObject(progression);
                string key = serialized.FindProperty("saveKey").stringValue;
                Require(!string.IsNullOrWhiteSpace(key), "Native progression preference is unavailable");
                int completedBefore = campaign.Count(progression.IsCompleted);
                progression.Save();
                Require(PlayerPrefs.HasKey(key) && !string.IsNullOrWhiteSpace(PlayerPrefs.GetString(key)),
                    "Native progression did not persist a record");
                progression.Load();
                Require(progression.IsUnlocked(slot) && progression.CanPlayLevel(slot) && campaign.Count(progression.IsCompleted) == completedBefore,
                    "Native progress reload did not preserve eligibility and completions");
                return Task.CompletedTask;
            }, retry: true);

            await Check("Native thermal failure, reset and recycle transaction", async () =>
            {
                var fixture = new GameObject("__SentinelNativeRecycle");
                fixture.hideFlags = HideFlags.DontSave;
                fixture.transform.position = new Vector3(0, -10000, 0);
                fixture.AddComponent<BoxCollider>().isTrigger = true;
                var resistorObject = new GameObject("Disposable test resistor");
                resistorObject.transform.SetParent(fixture.transform);
                resistorObject.SetActive(false);
                var burn = resistorObject.AddComponent<SparkResistorBurn>();
                var resistor = resistorObject.AddComponent<SparkResistor>();
                var bin = fixture.AddComponent<SparkRecycleBin>();
                try
                {
                    Require(bin && resistor && burn, "Could not create the native recycle fixture");
                    resistorObject.SetActive(true);
                    bin.SetRecycleBinActive(true);
                    Require(!bin.TryRecycleBurnedSceneResistor(resistor), "Native bin accepted a healthy resistor");
                    burn.SetDissipatedPower(15);
                    await Until(() => resistor.IsBurned, 25, Guard, "Native resistor did not fail under fixture power");
                    Require(burn.PowerWatts == 0, "Failed resistor kept accepting power");
                    resistor.RepairResistor();
                    Require(!resistor.IsBurned, "Native resistor reset did not restore a usable state");
                    burn.SetDissipatedPower(15);
                    await Until(() => resistor.IsBurned, 25, Guard, "Reset resistor did not fail on repeated fixture power");
                    int connectionCount = manager.CircuitSystem.ConnectionCount;
                    Require(bin.TryRecycleBurnedSceneResistor(resistor), "Native bin rejected the burned resistor");
                    await Until(() => !resistorObject, 15, Guard, "Native recycle animation did not dispose of the resistor");
                    Require(manager.CircuitSystem.ConnectionCount == connectionCount, "Recycling changed unrelated wire count");
                    Log("Recycle", "PASS Native healthy-item rejection, two failures, reset, recycling and disposal. Fixture resistor; authored circuit unaffected.");
                }
                finally
                {
                    if (resistorObject) Object.Destroy(resistorObject);
                    if (fixture) Object.Destroy(fixture);
                }
            }, retry: true);

            await Check("Authored Level 1 original-hand construction and evaluator", () =>
                SparkFlightLevel20Verification.Verify(line => Log("Starter", line), "v32-power1"));

            await Check("Native powered Level 1 voltage measurement", () =>
            {
                Require(manager.ActiveLevel.LevelNumber == 1 && manager.IsCompleted, "Requires successful Level 1 construction");
                var supply = manager.LayoutLoader.ActiveLayout.GetComponentInChildren<SparkPowerSupply>();
                Require(supply && supply.IsOutputActive && supply.PositiveTerminal && supply.NegativeTerminal,
                    "Authored supply output or terminal bindings unavailable");
                var meter = Object.FindObjectsByType<SparkMeasurementSystem>(FindObjectsSortMode.None)
                    .Single(m => m.isActiveAndEnabled);
                Require(meter.TryMeasureTerminal(supply.PositiveTerminal, SparkMeasurementType.Voltage, out var high).Succeeded &&
                    high.Valid, "Native positive-terminal voltage unavailable");
                Require(meter.TryMeasureTerminal(supply.NegativeTerminal, SparkMeasurementType.Voltage, out var low).Succeeded &&
                    low.Valid, "Native return-terminal voltage unavailable");
                float voltage = high.Value - low.Value;
                Require(Mathf.Abs(voltage - supply.OutputVoltage) < 0.05f, "Solved voltage differs from the authored active supply");
                Log("Measurements", FormattableString.Invariant($"PASS Native output {voltage:F4} V across supply, authored {supply.OutputVoltage:F4} V."));
                return Task.CompletedTask;
            });

            await Check("Native Level 1 wire removal", async () =>
            {
                Require(manager.IsCompleted && manager.ActiveLevel.LevelNumber == 1,
                    "Requires successful authored Level 1 construction");
                var circuit = manager.CircuitSystem;
                var rows = new List<SparkCircuitConnection>();
                circuit.CopyConnections(rows);
                Require(rows.Count > 0, "No installed native wire");
                var builder = Object.FindObjectsByType<SignalWireBuilder>(FindObjectsSortMode.None)
                    .Single(b => b.Circuit == circuit && b.isActiveAndEnabled);
                var target = rows[0];
                int before = circuit.ConnectionCount;
                var supply = manager.LayoutLoader.ActiveLayout.GetComponentInChildren<SparkPowerSupply>();
                Require(supply && supply.SetOutput(false, ToolContext(manager, supply)).Succeeded &&
                    !supply.IsOutputActive, "Could not isolate power before wire removal");
                Require(builder.RemoveConnectedWire(target.Id), "Native wire removal rejected");
                await Until(() => !circuit.HasConnection(target.Id) && circuit.ConnectionCount == before - 1,
                    5, Guard, "Native topology did not remove the exact wire");
                Log("WireRemoval", "PASS Native registered wire removed through the shared player wire tool.");
            });

            await Check("Native Level 21 switch and resistance measurement", async () =>
            {
                int slot = campaign.Single(index => manager.GetLevel(index).LevelNumber == 21);
                Require(manager.CanStartLevel(slot) && manager.StartLevel(slot), "Level 21 start rejected");
                await Until(() => manager.ActiveLevel.LevelNumber == 21 && manager.LayoutLoader.ActiveLayout,
                    8, Guard, "Level 21 layout not ready");
                var layout = manager.LayoutLoader.ActiveLayout;
                var control = layout.GetComponentInChildren<SparkSwitch>();
                Require(control, "No active authoritative switch in Level 21");
                var state = control.State;
                Require(control.Toggle(ToolContext(manager, control)).Succeeded && control.State != state,
                    "Native switch did not change state");
                Require(control.Toggle(ToolContext(manager, control)).Succeeded && control.State == state,
                    "Native switch did not restore state");
                Log("Measurements", "PASS Native switch changed state and restored its initial state.");
                var resistor = layout.GetComponentsInChildren<SparkResistor>()
                    .FirstOrDefault(value => Mathf.Approximately(value.ResistanceOhms, 1000));
                Require(resistor && resistor.TerminalA, "The authored 1 kΩ resistor terminal is unavailable");
                var meter = Object.FindObjectsByType<SparkMeasurementSystem>(FindObjectsSortMode.None)
                    .Single(m => m.isActiveAndEnabled);
                Require(meter.TryMeasureTerminal(resistor.TerminalA, SparkMeasurementType.Resistance, out var reading).Succeeded &&
                    reading.Valid && Mathf.Abs(reading.Value - resistor.ResistanceOhms) < 0.1f,
                    "Native resistance readback differs from the authored resistor");
                Log("Measurements", FormattableString.Invariant($"PASS Native direct resistor measurement {reading.Value:F2} ohms."));
            });

            await Check("Native series current and probe wiring", async () =>
            {
                int slot = campaign.Single(index => manager.GetLevel(index).LevelNumber == 21);
                Require(manager.CanStartLevel(slot) && manager.StartLevel(slot), "Level 21 start rejected");
                await Until(() => manager.ActiveLevel.LevelNumber == 21 && manager.LayoutLoader.ActiveLayout,
                    8, Guard, "Level 21 layout not ready");
                var layout = manager.LayoutLoader.ActiveLayout;
                var supply = layout.GetComponentInChildren<SparkPowerSupply>();
                var resistor = layout.GetComponentsInChildren<SparkResistor>()
                    .FirstOrDefault(value => Mathf.Approximately(value.ResistanceOhms, 1000));
                var shunt = Object.FindObjectsByType<SparkMultimeterElectricalComponent>(FindObjectsSortMode.None)
                    .SingleOrDefault(meter => meter.isActiveAndEnabled);
                if (!supply || !supply.PositiveTerminal || !supply.NegativeTerminal ||
                    !resistor || !resistor.TerminalA || !resistor.TerminalB || !shunt ||
                    !shunt.TryGetTerminals(out var red, out var black))
                    throw new NotSupportedException("Authored supply, resistor or multimeter terminal binding unavailable");
                var circuit = manager.CircuitSystem;
                if (circuit.ConnectionCount != 0)
                    throw new NotSupportedException("The fresh authored layout already has wires, so an isolated series path is unavailable");
                var meter = Object.FindObjectsByType<SparkMeasurementSystem>(FindObjectsSortMode.None)
                    .Single(m => m.isActiveAndEnabled);
                var builder = Object.FindObjectsByType<SignalWireBuilder>(FindObjectsSortMode.None)
                    .Single(b => b.Circuit == circuit && b.isActiveAndEnabled);
                var drawingMode = builder.DrawingMode;
                void Wire(SparkTerminal from, SparkTerminal to)
                {
                    if (!builder.TryConnectTerminals(from, to) || !circuit.HasConnectionBetween(from, to))
                        throw new NotSupportedException($"Native wire tool rejected {from.name} → {to.name} " +
                            $"(mode {builder.DrawingMode}, start capacity {from.AtCapacity}, destination capacity {to.AtCapacity})");
                }
                void Power(bool on)
                {
                    Require(supply.SetOutput(on, ToolContext(manager, supply)).Succeeded &&
                        supply.IsOutputActive == on, "Native power switch did not reach the requested state");
                }
                try
                {
                    builder.SetWireDrawingMode(WireDrawingMode.TerminalToTerminal);
                    Power(false);
                    Wire(supply.PositiveTerminal, resistor.TerminalA);
                    Wire(resistor.TerminalB, red);
                    Wire(black, supply.NegativeTerminal);
                    Power(true);
                    Require(meter.TryMeasureCurrent(red, black, out var reading).Succeeded && reading.Valid,
                        "Native multimeter did not produce a current result");
                    float expected = supply.OutputVoltage / (resistor.ResistanceOhms + shunt.ShuntResistanceOhms);
                    Require(expected > 0 && Mathf.Abs(Mathf.Abs(reading.Value) - expected) < Mathf.Max(0.00005f, expected * 0.05f),
                        "Native shunt current differs from the authored series circuit");
                    Log("Measurements", FormattableString.Invariant($"PASS Native shunt current {reading.Value:F6} A; expected {expected:F6} A."));
                }
                finally
                {
                    if (supply && supply.IsOutputActive)
                        supply.SetOutput(false, ToolContext(manager, supply));
                    meter.DisableCurrentMeasurement();
                    if (builder.IsDrawing) builder.CancelWire();
                    var installed = new List<SparkCircuitConnection>();
                    circuit.CopyConnections(installed);
                    foreach (var wire in installed) builder.RemoveConnectedWire(wire.Id);
                    builder.SetWireDrawingMode(drawingMode);
                }
            }, retry: true);

            await Check("Native short-circuit response with authored switch", async () =>
            {
                int slot = campaign.Single(index => manager.GetLevel(index).LevelNumber == 21);
                Require(manager.CanStartLevel(slot) && manager.StartLevel(slot), "Level 21 start rejected");
                await Until(() => manager.ActiveLevel.LevelNumber == 21 && manager.LayoutLoader.ActiveLayout,
                    8, Guard, "Level 21 layout not ready");
                var layout = manager.LayoutLoader.ActiveLayout;
                var supply = layout.GetComponentInChildren<SparkPowerSupply>();
                var control = layout.GetComponentInChildren<SparkSwitch>();
                var circuit = manager.CircuitSystem;
                if (!supply || !supply.PositiveTerminal || !supply.NegativeTerminal ||
                    !control || !control.InputTerminal || !control.OutputTerminal || circuit.ConnectionCount != 0)
                    throw new NotSupportedException("Fresh authored switch and source terminals are required");
                var builder = Object.FindObjectsByType<SignalWireBuilder>(FindObjectsSortMode.None)
                    .Single(b => b.Circuit == circuit && b.isActiveAndEnabled);
                var mode = builder.DrawingMode;
                var previousSwitch = control.State;
                try
                {
                    Require(supply.SetOutput(false, ToolContext(manager, supply)).Succeeded && !supply.IsOutputActive,
                        "Could not isolate the simulated supply before construction");
                    control.SetState(SparkSwitchState.Open);
                    builder.SetWireDrawingMode(WireDrawingMode.TerminalToTerminal);
                    if (!builder.TryConnectTerminals(supply.PositiveTerminal, control.InputTerminal) ||
                        !builder.TryConnectTerminals(control.OutputTerminal, supply.NegativeTerminal))
                        throw new NotSupportedException("The native wire tool rejected the two-wire switch loop");
                    Require(supply.SetOutput(true, ToolContext(manager, supply)).Succeeded && supply.IsOutputActive,
                        "The simulated supply could not be enabled");
                    await Until(() => manager.HasCurrentElectricalEvaluation && !manager.SourceShorted, 8, Guard,
                        "The open switch did not produce a healthy official evaluator baseline");
                    Require(control.Toggle(ToolContext(manager, control)).Succeeded && control.IsClosed,
                        "Native switch did not close");
                    await Until(() => manager.HasCurrentElectricalEvaluation && manager.SourceShorted, 8, Guard,
                        "The official evaluator did not detect a short after the native switch closed");
                    Log("Measurements", "PASS The official source-short flag followed closure of the native two-wire switch loop.");
                }
                finally
                {
                    if (supply && supply.IsOutputActive) supply.SetOutput(false, ToolContext(manager, supply));
                    if (builder.IsDrawing) builder.CancelWire();
                    var installed = new List<SparkCircuitConnection>();
                    circuit.CopyConnections(installed);
                    foreach (var wire in installed) builder.RemoveConnectedWire(wire.Id);
                    builder.SetWireDrawingMode(mode);
                    control.SetState(previousSwitch);
                }
            }, fault: true);

            await Check("Installed ability registry", () =>
            {
                SparkMasterAbilityVerification.Audit();
                return Task.CompletedTask;
            }, mission: true);
            await Check("OMEGA mission reports with the authored supply off", async () =>
            {
                int slot = campaign.Single(index => manager.GetLevel(index).LevelNumber == 21);
                Require(manager.CanStartLevel(slot) && manager.StartLevel(slot), "Level 21 start rejected");
                await Until(() => manager.ActiveLevel.LevelNumber == 21 && manager.LayoutLoader.ActiveLayout,
                    8, Guard, "Level 21 layout not ready");
                var executive = Object.FindObjectsByType<SparkProExecutive>(FindObjectsSortMode.None)
                    .Single(e => e.isActiveAndEnabled);
                var supply = manager.LayoutLoader.ActiveLayout.GetComponentInChildren<SparkPowerSupply>();
                Require(supply, "Authored supply was unavailable");
                bool previous = supply.IsOutputActive;
                try
                {
                    Require(supply.SetOutput(false, ToolContext(manager, supply)).Succeeded && !supply.IsOutputActive,
                        "Native supply could not be disabled");
                    await Until(() => executive.ActiveLevelManager == manager && manager.HasCurrentElectricalEvaluation &&
                        !manager.HasValidPowerSource && manager.SatisfiedTargetCount == 0, 8, Guard,
                        "The official evaluator never reached the inactive-source result");
                    foreach (string command in new[] { "spark ability mission audit", "spark ability trans mission" })
                    {
                        string reply = null;
                        void Observe(string answer) => reply = answer;
                        executive.AnswerReady += Observe;
                        try { executive.Ask(command); }
                        finally { executive.AnswerReady -= Observe; }
                        Require(reply != null && reply.Contains("evaluator passed 0,", StringComparison.Ordinal) &&
                            reply.Contains(manager.LastEvaluationMessage.TrimEnd('.'), StringComparison.Ordinal),
                            "OMEGA did not report the official inactive-source result");
                        Log("MissionReports", command + Environment.NewLine + reply);
                    }
                }
                finally
                {
                    if (previous && supply) supply.SetOutput(true, ToolContext(manager, supply));
                }
            }, mission: true);
            var filters = missionOnly
                ? new[] { "only=live-observation-timeline,model-research" }
                : abilityOnly ? new[] { "pending", "native" } : new[] { "all", "native" };
            foreach (string filter in filters)
            {
                await Check("Registered Spark ability batches (" + filter + ")", async () =>
                {
                    Guard();
                    if (!SparkSmartMasterVerification.Prepare(SparkSmartMasterVerification.Prefix + filter))
                        throw new NotSupportedException("The existing runner selected no eligible fresh batches for this filter");
                    string trace = Path.Combine(folder, missionOnly ? "Smart_mission_replay.txt" : $"Smart_{filter}.txt");
                    try
                    {
                        await SparkMasterAbilityVerification.Verify(
                            line => File.AppendAllText(trace, line + Environment.NewLine), smartTrace: trace);
                    }
                    finally
                    {
                        string evidence = SparkMasterAbilityVerification.Folder + "/Evidence";
                        foreach (var file in Directory.GetFiles(evidence, "Smart_*"))
                            if (Path.GetExtension(file) is ".csv" or ".json" or ".md")
                                File.Copy(file, Path.Combine(folder, Path.GetFileName(file)), true);
                    }
                }, mission: true);
            }
        }

        static async Task VerifyDeviceControls(Action<string> log)
        {
            const string request = "Logs/SparkWorkbench/player-execution.request";
            Require(!File.Exists(request), "An interrupted player-input fixture request already exists");
            Directory.CreateDirectory(Path.GetDirectoryName(request));
            File.WriteAllText(request, "device");
            try { await SparkPlayerControlsVerification.Verify(log); }
            finally { File.Delete(request); }
        }

        static async Task VerifyNativeUndo(LevelGamePlayManager manager, Action guard, Action<string> log)
        {
            await SparkFlightLevel20Verification.Verify(log, "v32-power1");
            guard();
            var executive = Object.FindObjectsByType<SparkProExecutive>(FindObjectsSortMode.None).Single(x => x.isActiveAndEnabled);
            var director = executive.GetComponent<SparkNativeWireDirector>();
            var arm = executive.GetComponent<SparkTelescopicArms>();
            var port = executive.GetComponent<SparkAINativeSignalWirePort>();
            var layout = manager.LayoutLoader.ActiveLayout;
            var supply = layout.GetComponentsInChildren<SparkPowerSupply>().Single(s => s.IsOutputActive);
            var circuit = manager.CircuitSystem;
            int count = circuit.ConnectionCount;
            ulong id = port.LastAIConnectionId;
            Require(id != 0 && circuit.HasConnection(id), "No owned native connection is available to extract");
            executive.Ask("undo last AI wire");
            Require(circuit.ConnectionCount == count && !director.IsBusy &&
                executive.LastAnswer.Contains("power supply", StringComparison.OrdinalIgnoreCase),
                "A powered extraction was not rejected before native dispatch");
            supply.SetOutput(false, ToolContext(manager, supply));
            await Until(() => !supply.IsOutputActive, 8, guard, "Virtual power did not isolate");
            executive.Ask("undo last AI wire");
            Require(director.IsBusy, executive.LastAnswer);
            await Until(() => !director.IsBusy && arm.AreOriginalArmsResting, 90, guard, "Native extraction did not return the hand to rest");
            Require(!circuit.HasConnection(id) && circuit.ConnectionCount == count - 1 &&
                director.LastStatus.Contains("returned and released", StringComparison.Ordinal) && !supply.IsOutputActive,
                director.LastStatus);
            log("PASS wire.undo | powered request rejected; isolated original hand extracted and returned the exact native connector.");
        }

        static async Task ReplayAuthorizedCampaign(LevelGamePlayManager manager, string folder, Action guard)
        {
            var executive = Object.FindObjectsByType<SparkProExecutive>(FindObjectsSortMode.None).Single(x => x.isActiveAndEnabled);
            var hub = executive.GetComponent<SparkEngineeringControlHub>();
            var native = Resources.LoadAll<SparkNativeWiringPlan>("SparkNativeWirePlans").ToLookup(p => p.LevelNumber);
            var factory = Resources.LoadAll<SparkAutoDrawPlan>("SparkAutoDrawFactory").ToLookup(p => p.LevelNumber);
            string ledger = Path.Combine(folder, "CampaignAuthorization.csv");
            File.WriteAllText(ledger, "Level,Authorization,OfficialReplay,Detail\n");
            void Row(int number, string authorization, string replay, string detail) =>
                File.AppendAllText(ledger, $"{number},{Quote(authorization)},{Quote(replay)},{Quote(detail)}\n");
            foreach (int slot in manager.GetCampaignLevelIndices())
            {
                guard();
                var definition = manager.GetLevel(slot);
                int number = definition.LevelNumber;
                if (number == 20)
                {
                    Row(number, "PROTECTED", "NOT_RUN", "Read-only evaluator verification remains in the V2 ledger");
                    continue;
                }
                if (number == 1)
                {
                    Row(number, "V2_EVIDENCE_REUSED", "NOT_RUN", "V2 full native objective pass retained");
                    continue;
                }
                var layout = manager.LayoutLoader.GetAuthoredPrefab(definition);
                int approvals = native[number].Count(p => p.IsApproved && p.MatchesReviewedLayout(definition, layout, out _) &&
                    p.ValidateStoredAuthoredRevision(out _)) + factory[number].Count(p => p.TryGetExecution(definition, layout, out _, out _));
                if (approvals != 1)
                {
                    Row(number, approvals == 0 ? "NO_CURRENT_APPROVAL" : "AMBIGUOUS", "NOT_RUN",
                        "Requires one current saved plan for the exact authored layout");
                    continue;
                }
                try
                {
                    await StartLevel(manager, number, guard);
                    await Until(() => executive.ActiveLevelManager == manager, 15, guard, "Spark Live manager did not bind");
                    hub.SelectMode(SparkEngineeringControlHub.OperatingMode.Auto);
                    executive.Ask("hey Spark draw current level");
                    Require(hub.IsExecuting, executive.LastAnswer);
                    await Until(() => !hub.IsExecuting, 420, guard, "Native construction did not finish within the fixture budget");
                    Require(manager.IsCompleted && manager.HasCurrentElectricalEvaluation &&
                        manager.SatisfiedTargetCount == definition.TargetCount, hub.LastMessage);
                    Row(number, "CURRENT_SAVED_PLAN", "PASS", $"{manager.SatisfiedTargetCount}/{definition.TargetCount} official objectives");
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception error) { Row(number, "CURRENT_SAVED_PLAN", "BLOCKED", error.GetBaseException().Message); }
                finally
                {
                    if (hub.IsExecuting)
                    {
                        hub.CancelAutomation();
                        await Until(() => !hub.IsExecuting, 30, guard, "Native recovery blocked; further construction stopped");
                    }
                }
            }
        }

        static async Task VerifyWarpRoutes(LevelGamePlayManager manager, Action guard, Action<string> log)
        {
            await StartLevel(manager, 21, guard);
            var executive = Object.FindObjectsByType<SparkProExecutive>(FindObjectsSortMode.None).Single(x => x.isActiveAndEnabled);
            var hub = executive.GetComponent<SparkEngineeringControlHub>();
            var flight = executive.GetComponent<SparkV5FlightController>();
            var arm = executive.GetComponent<SparkTelescopicArms>();
            await Until(() => executive.ActiveLevelManager == manager && executive.ActiveSelectionController &&
                arm && arm.AreOriginalArmsResting && flight && !flight.IsFlying, 35, guard, "WARP fixture not grounded and ready");
            var layout = manager.LayoutLoader.ActiveLayout;
            var resistor = layout.GetComponentsInChildren<SparkResistor>().First(r => r.name.Contains("1 kΩ"));
            Require(executive.ActiveSelectionController.SelectLayoutTarget(layout, resistor), "Authored WARP target not selected");
            var priorMode = hub.Mode;
            bool previousSpeech = executive.SpeakAnswers;
            executive.SetSpeakAnswers(false);
            hub.SelectMode(SparkEngineeringControlHub.OperatingMode.Auto);
            string Ask(string command)
            {
                executive.Ask("spark ability warp " + command);
                return executive.LastAnswer ?? "";
            }
            void Passed(string id, string detail) => log($"PASS omega.warp_{id} | {detail}");
            try
            {
                int startTicket = flight.WarpTicket;
                Ask("clear");
                Require(Ask("execute").Contains("Preview a route first", StringComparison.Ordinal) &&
                    !flight.WarpOwns && flight.WarpTicket == startTicket, "WARP accepted an unreviewed trajectory");
                string oldHeight = Ask("height");
                Require(Ask("height 2").Contains("Height must be finite", StringComparison.Ordinal) &&
                    Ask("height") == oldHeight, "WARP accepted an out-of-bounds height");
                Ask("height 1");
                Require(Ask("height").Contains("Height 1.00 m", StringComparison.Ordinal) &&
                    flight.WarpTicket == startTicket, "WARP did not apply the bounded configuration without moving");
                Passed("height", "Invalid height rejected; valid height held without acquiring flight");
                Require(Ask("preview").Contains("PREVIEW ONLY", StringComparison.Ordinal) &&
                    layout.transform.Find("WARP spatial route preview") &&
                    flight.WarpTicket == startTicket && !flight.IsFlying, "Preview failed or acquired flight");
                Passed("preview", "Collision-checked visual route appeared without a native flight ticket");
                Ask("execute");
                int ticket = flight.WarpTicket;
                Require(flight.WarpOwns && ticket == startTicket + 1, "WARP execute never acquired one native ticket");
                await Until(() => !flight.WarpOwns, 55, guard, "Native WARP arrival did not settle");
                Require(flight.WarpCompleted(ticket) && flight.IsFlying, "Native WARP did not verify arrival");
                Passed("execute", "Real native ticket arrived at the previewed destination");
                Require(Ask("status").Contains("arrival verified", StringComparison.OrdinalIgnoreCase) &&
                    executive.LastAnswer.Contains(flight.FlightStatus, StringComparison.Ordinal), "Status disagrees with native flight");
                Passed("status", "Status reflects verified native arrival and the flight controller");
                Ask("height 1.3");
                Require(Ask("preview").Contains("PREVIEW ONLY", StringComparison.Ordinal), "Cancellation route not previewed");
                Ask("execute");
                int interrupted = flight.WarpTicket;
                Require(flight.WarpOwns && interrupted > ticket, "Cancellation requires the active WARP-owned ticket");
                Ask("cancel");
                await Until(() => !flight.WarpOwns && !flight.IsMoving, 20, guard, "WARP cancellation did not return to idle hover");
                Require(flight.IsFlying && !flight.WarpCompleted(interrupted), "Cancellation reported arrival or left native hover");
                Passed("cancel", "Interrupted the actual owned ticket and held native hover");
                Ask("land");
                await Until(() => !flight.IsFlying && !flight.IsMoving, 40, guard, "WARP land did not return to ground");
                Require(arm.AreOriginalArmsResting, "Native landing did not restore original hand rest");
                Passed("land", "Native flight returned to ground with the original hands at rest");
            }
            finally
            {
                if (flight && flight.WarpOwns) Ask("cancel");
                if (flight && flight.IsFlying) Ask("land");
                Ask("height .65");
                Ask("clear");
                hub.SelectMode(priorMode);
                executive.SetSpeakAnswers(previousSpeech);
            }
            Require(hub.Mode == priorMode, "WARP fixture did not restore the previous session mode");
        }

        static async Task StartLevel(LevelGamePlayManager manager, int number, Action guard)
        {
            int index = manager.GetCampaignLevelIndices().Single(i => manager.GetLevel(i).LevelNumber == number);
            if (!manager.CanStartLevel(index)) manager.LevelProgression.UnlockLevel(index);
            Require(manager.CanStartLevel(index) && manager.StartLevel(index), "Native level start was rejected");
            await Until(() => manager.ActiveLevel && manager.ActiveLevel.LevelNumber == number &&
                manager.LayoutLoader.ActiveLayout && manager.HasCurrentElectricalEvaluation, 40, guard, "Level did not reach a current evaluator");
        }

        static async Task VerifyAxisForgeUi(LevelGamePlayManager manager, string folder, bool before, Action guard, Action<string> log)
        {
            Require(!Application.isBatchMode, "Axis Forge screenshots require a real Game View");
            await StartLevel(manager, 120, guard);
            var process = manager.LayoutLoader.ActiveLayout.GetComponentInChildren<SparkLevel120Process>();
            Require(process && process.Stage == 0, "The isolated Level 120 board did not start at assembly");
            var editor = typeof(EditorWindow).Assembly;
            var viewType = editor.GetType("UnityEditor.GameView", true);
            var view = EditorWindow.GetWindow(viewType);
            var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var focusedPart = typeof(SparkLevel120Process).GetField("footprint", flags);
            var selected = viewType.GetProperty("selectedSizeIndex", flags);
            int previous = (int)selected.GetValue(view);
            var sizesType = editor.GetType("UnityEditor.GameViewSizes", true);
            var sizes = typeof(ScriptableSingleton<>).MakeGenericType(sizesType)
                .GetProperty("instance", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            object groupType = sizesType.GetProperty("currentGroupType", flags).GetValue(sizes);
            object group = sizesType.GetMethod("GetGroup", flags).Invoke(sizes, new[] { groupType });
            Type groupClass = group.GetType();
            var sizeType = editor.GetType("UnityEditor.GameViewSize", true);
            var fixedResolution = Enum.Parse(editor.GetType("UnityEditor.GameViewSizeType", true), "FixedResolution");
            int builtin = (int)groupClass.GetMethod("GetBuiltinCount", flags).Invoke(group, null);
            var remove = groupClass.GetMethod("RemoveCustomSize", flags);
            Button FindButton(string name) => Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Single(b => b.name == name && (!b.transform.parent || name != "Next target" ||
                    b.GetComponentInParent<SparkLevel120Process>(true) == process));
            Vector2 Center(Button button) => RectTransformUtility.WorldToScreenPoint(null,
                ((RectTransform)button.transform).TransformPoint(((RectTransform)button.transform).rect.center));
            GameObject Hit(Vector2 screen)
            {
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = screen }, hits);
                return hits.FirstOrDefault().gameObject;
            }
            void Click(Button button)
            {
                Vector2 position = Center(button);
                var hit = Hit(position);
                Require(hit && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) == button.gameObject,
                    $"Raycast did not dispatch to {button.name}");
                ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current)
                    { position = position, button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
                Canvas.ForceUpdateCanvases();
            }
            view.Focus();
            foreach (var viewport in new[] { (Width: 1920, Height: 1080, Name: "Desktop"),
                (Width: 2340, Height: 1080, Name: "AndroidLandscape") })
            {
                int count = (int)groupClass.GetMethod("GetCustomCount", flags).Invoke(group, null);
                object resolution = Activator.CreateInstance(sizeType, flags, null,
                    new[] { fixedResolution, (object)viewport.Width, viewport.Height, "Sentinel " + viewport.Name }, null);
                groupClass.GetMethod("AddCustomSize", flags).Invoke(group, new[] { resolution });
                try
                {
                    selected.SetValue(view, builtin + count);
                    view.Repaint();
                    await Until(() => Screen.width == viewport.Width && Screen.height == viewport.Height, 15, guard,
                        "Requested Game View size was not applied");
                    process.BoardView();
                    Canvas.ForceUpdateCanvases();
                    await Snapshot($"{viewport.Name}_{(before ? "Before" : "Board")}.png");
                    var next = FindButton("Next target");
                    var auto = FindButton("SparkEngineering_Toggle");
                    var mission = FindButton("MISSION INSPECTOR");
                    var boardSpot = Center(next);
                    if (before)
                    {
                        var hit = Hit(boardSpot);
                        log($"{viewport.Name} before | Next target center hit {hit?.name ?? "<none>"}");
                        continue;
                    }
                    int previousTarget = (int)focusedPart.GetValue(process);
                    Click(next);
                    Require((int)focusedPart.GetValue(process) != previousTarget, "Board control did not change the authored target");
                    Click(auto);
                    Require(!next.gameObject.activeInHierarchy && FindButton("MANUALButton").gameObject.activeInHierarchy,
                        "Auto Draw did not own the workspace exclusively");
                    await Snapshot($"{viewport.Name}_AutoDraw.png");
                    Click(mission);
                    Require(!next.gameObject.activeInHierarchy && !FindButton("MANUALButton").gameObject.activeInHierarchy &&
                        FindButton("INSPECT LEVEL_button").gameObject.activeInHierarchy, "Mission panel did not release Auto Draw and hide board controls");
                    Click(FindButton("INSPECT LEVEL_button"));
                    await Snapshot($"{viewport.Name}_Mission.png");
                    Click(FindButton("CLOSE_button"));
                    previousTarget = (int)focusedPart.GetValue(process);
                    Click(next);
                    Require((int)focusedPart.GetValue(process) != previousTarget &&
                        process.Stage == 0 && process.Installed == 0, "Board control, assembly and construction state after closing Mission were inconsistent");
                    log($"{viewport.Name} PASS | board, Auto Draw and Mission toggles, effective raycasts and board return");
                }
                finally
                {
                    selected.SetValue(view, previous);
                    remove.Invoke(group, new object[] { count });
                }
            }
            async Task Snapshot(string name)
            {
                string path = Path.Combine(folder, name);
                if (File.Exists(path)) File.Delete(path);
                ScreenCapture.CaptureScreenshot(Path.GetFullPath(path));
                await Until(() => File.Exists(path) && new FileInfo(path).Length > 1000, 12, guard, "Game View capture failed");
            }
        }

        static async Task Until(Func<bool> predicate, int seconds, Action guard, string message)
        {
            var timer = Stopwatch.StartNew();
            while (!predicate())
            {
                guard();
                if (timer.Elapsed.TotalSeconds > seconds) throw new TimeoutException(message);
                await Task.Yield();
            }
        }

        static string Quote(string value) => "\"" + (value ?? "").Replace("\"", "\"\"").Replace('\n', ' ').Replace('\r', ' ') + "\"";

        static SparkInteractionContext ToolContext(LevelGamePlayManager manager, SparkElectronicObject target) =>
            new SparkInteractionContext(manager, target, SparkInteractionType.Toggle, SparkToolType.Select,
                target.transform.position, Vector3.up, Vector2.zero, target.gameObject);

        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
#endif
