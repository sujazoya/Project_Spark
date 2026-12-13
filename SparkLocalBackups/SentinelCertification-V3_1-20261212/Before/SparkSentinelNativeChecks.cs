#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AAAUI.VFX;
using ProjectSpark.Circuit;
using ProjectSpark.Gameplay;
using ProjectSpark.Measurement;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.SparkV5.Pro.Editor;
using UnityEditor;
using UnityEngine;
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
