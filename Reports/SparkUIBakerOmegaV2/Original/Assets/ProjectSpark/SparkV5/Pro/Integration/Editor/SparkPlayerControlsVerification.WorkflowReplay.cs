#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ProjectSpark.Electrical;
using ProjectSpark.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using Mode = ProjectSpark.SparkV5.Pro.SparkEngineeringControlHub.OperatingMode;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static partial class SparkPlayerControlsVerification
    {
        private const string WorkflowReplaySource = Pro + "Editor/SparkPlayerControlsVerification.WorkflowReplay.cs";

        private static async Task<Func<string, Task<string>>> PrepareNumericalEdit(string family, string id,
            SparkSuperAbilityDirector director, Func<string, Task<string>> send)
        {
            if (family == "electrical-timeline")
            {
                object timeline = Observe<object>(director, "chronosLab");
                if (Observe<int>(timeline, "Count") == 0) await send("omega.chronos_lab_demo");
                return reply =>
                {
                    Require(Observe<int>(timeline, "Count") == 0 && Observe<object>(timeline, "Current") == null,
                        "The isolated electrical timeline remained after confirmation.");
                    return Task.FromResult("The populated electrical timeline cleared after input confirmation.");
                };
            }
            if (family == "transcendence")
            {
                await send("omega.trans_dc");
                var baseline = Observe<SparkTranscendenceModels.Model>(director, "transLast");
                return reply =>
                {
                    bool open = id.EndsWith("_open", StringComparison.Ordinal);
                    // The production DC card uses a 5 V, 330 ohm, 0.7 V + 1 ohm diode model.
                    // The Smart fixture instead explicitly supplied an equal-resistor divider.
                    double resistance = open ? 1e8 : .01;
                    double originalCurrent = 4.3 / 331;
                    double faultCurrent = 4.3 / (resistance + 1);
                    Require(IsDefaultDiodeModel(baseline, 5, 330) &&
                        ReferenceEquals(Observe<SparkTranscendenceModels.Model>(director, "transLast"), baseline) &&
                        Contains(reply, open ? "open" : "short") && !Contains(reply, "Fault syntax") &&
                        FaultReadbackMatches(reply, "Output voltage (V)", .7 + originalCurrent, .7 + faultCurrent) &&
                        FaultReadbackMatches(reply, "Source current (A)", originalCurrent, faultCurrent),
                        "The isolated fault did not match the analytic diode model or preserve the original experiment.");
                    return Task.FromResult("Isolated TRANS fault compared against independent diode-circuit calculations; original model preserved.");
                };
            }
            await send("omega.matrix_clear");
            await send("omega.trans_dc");
            await send("omega.matrix_import");
            await send("omega.matrix_fork");
            var worlds = Observe<Array>(director, "matrixWorlds");
            var reference = Observe<SparkTranscendenceModels.Model>(worlds.GetValue(0), "Model");
            return async reply =>
            {
                try
                {
                    var edited = Observe<SparkTranscendenceModels.Model>(worlds.GetValue(1), "Model");
                    Require(IsDefaultDiodeModel(reference, 5, 330) &&
                        ReferenceEquals(Observe<SparkTranscendenceModels.Model>(worlds.GetValue(0), "Model"), reference) &&
                        !ReferenceEquals(edited, reference) && Observe<int>(director, "matrixSelected") == 1 &&
                        IsDefaultDiodeModel(edited, id == "omega.matrix_source" ? 10 : 5,
                            id == "omega.matrix_source" ? 330 : 2000),
                        "The independently calculated variant did not match the entered source or resistance, or reference changed.");
                }
                finally { await send("omega.matrix_clear"); }
                return "Independent MATRIX world updated; original production diode model retained its voltage and current.";
            };
        }

        private static bool IsDefaultDiodeModel(SparkTranscendenceModels.Model model, double source, double resistance)
        {
            if (model?.Kind != "dc" || model.A == null || model.B == null || model.A.Length == 0 || model.B.Length == 0)
                return false;
            double current = (source - .7) / (resistance + 1);
            return NearReading(model.A[0], .7 + current) && NearReading(model.B[0], current);
        }

        private static bool FaultReadbackMatches(string reply, string label, double before, double after)
        {
            // Read the two displayed values independently of formatting or exponent notation.
            var match = Regex.Match(reply ?? "", Regex.Escape(label) +
                @":\s*([-+0-9.eE]+)\s*->\s*([-+0-9.eE]+)", RegexOptions.CultureInvariant);
            return match.Success &&
                double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double actualBefore) &&
                double.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double actualAfter) &&
                RoundedReadback(actualBefore, before) && RoundedReadback(actualAfter, after);
        }

        private static bool RoundedReadback(double actual, double expected) =>
            Math.Abs(actual - expected) <= Math.Max(1e-12, Math.Abs(expected) * 5e-6);

        private static async Task<Func<string, Task<string>>> PrepareModelStorage(string id,
            SparkSuperAbilityDirector director, Func<string, Task<string>> send)
        {
            string[] parts = id["omega.".Length..].Split('_');
            string model = parts[0], action = parts[1];
            string key = ResearchKeys[model];
            bool had = PlayerPrefs.HasKey(key);
            string saved = PlayerPrefs.GetString(key, "");
            string prefix = "omega." + model + "_";
            var arrange = model switch
            {
                "genesis" => "omega.genesis_divider", "trans" => "omega.trans_dc",
                "creator" => "omega.creator_divider", _ => "omega.infinity_rc"
            };
            var replace = model switch
            {
                "genesis" => "omega.genesis_parallel", "trans" => "omega.trans_ac",
                "creator" => "omega.creator_lowpass", _ => "omega.infinity_rl"
            };
            PlayerPrefs.DeleteKey(key);
            await send(arrange);
            if (model == "creator") await send("omega.creator_pick1");
            string before = ModelCommand();
            if (action is "load" or "forget" or "library" || action == "clear" && (model is "infinity" or "creator"))
                await send(prefix + "save");
            if (action == "load") await send(replace);
            return reply =>
            {
                try
                {
                    string current = ModelCommand();
                    string stored = PlayerPrefs.GetString(key, "");
                    string expected = model == "creator" ? "1\n" + before : before;
                    bool valid = !string.IsNullOrEmpty(before) && (action switch
                    {
                        "save" => stored == expected && current == before,
                        "load" => stored == expected && current == before && ModelValue(reply),
                        "library" => stored == expected && Contains(reply, "1. " + before) && current == before,
                        "forget" => !PlayerPrefs.HasKey(key) && current == before,
                        _ => model == "creator" ? string.IsNullOrEmpty(current) && Observe<int>(director, "creatorChoice") == -1 && stored == expected : !PlayerPrefs.HasKey(key) && current == before
                    });
                    Require(valid, "The native model, calculated result or local storage did not match the requested action.");
                }
                finally
                {
                    if (had) PlayerPrefs.SetString(key, saved);
                    else PlayerPrefs.DeleteKey(key);
                    PlayerPrefs.Save();
                }
                return Task.FromResult("Local isolated model storage and readback verified. Saved player data restored.");
            };

            string ModelCommand() => model switch
            {
                "genesis" => director.GenesisModelCommand,
                "infinity" => director.InfinityLastCommand,
                "trans" => director.TransLastCommand,
                _ => Observe<SparkCreatorDesign.Design>(director, "creatorDesign")?.Request
            };

            bool ModelValue(string reply) => model switch
            {
                "genesis" => Contains(reply, "output 2.9375 V") && Contains(reply, "source I 0.00625 A") &&
                    director.GenesisPreview(director.GenesisModelCommand, out var divider, out _) &&
                    divider.Kind == "divider" && NearReading(divider.Output, 5 * 470d / 800) &&
                    NearReading(divider.Current, 5d / 800) && NearReading(divider.Power, 25d / 800),
                "infinity" => Observe<SparkInfinityModels.View>(director, "infinityLast") is { } rc &&
                    rc.Kind == "rc" && NearReading(rc.V.Last(), 5 * (1 - Math.Exp(-5))) &&
                    NearReading(rc.I.Last(), .005 * Math.Exp(-5)) &&
                    NearReading(rc.P.Last(), 1000 * Math.Pow(.005 * Math.Exp(-5), 2)),
                "trans" => IsDefaultDiodeModel(Observe<SparkTranscendenceModels.Model>(director, "transLast"), 5, 330),
                _ => Observe<int>(director, "creatorChoice") == 0 &&
                    CandidateMatches(Observe<SparkCreatorDesign.Design>(director, "creatorDesign").Options[0])
            };
        }

        private static async Task<Func<string, Task<string>>> PrepareAbsoluteReplay(string action,
            SparkSuperAbilityDirector director, Func<string, Task<string>> send)
        {
            var queue = Observe<IList>(director, "absoluteJobs");
            var history = Observe<Queue<string>>(director, "absoluteHistory");
            bool Busy() => Observe<Coroutine>(director, "absoluteRoutine") != null;
            int Child() => Observe<int>(director, "absoluteChild");
            bool Paused() => Observe<bool>(director, "absolutePaused");
            bool previousKeep = director.KeepPrimeExperienceInSession;
            director.KeepPrimeExperienceInSession = true;
            try
            {
                await send("omega.absolute_cancel");
                await send(action == "run" ? "omega.absolute_automatic" : "omega.absolute_assisted");
                if (action != "add") await send("omega.absolute_add");
                if (action == "run")
                {
                    // The production scheduler rejects duplicate goals. Stage the second
                    // typed goal through the same visible player parameter control.
                    await send("omega.absolute_forget");
                    Require(history.Count == 0, "Automatic test session history did not clear.");
                    const string addId = "omega.absolute_add";
                    bool hadInput = ContinuationInputs.TryGetValue(addId, out string originalInput);
                    try
                    {
                        ContinuationInputs[addId] = "3 design lowpass 1000";
                        await send(addId);
                    }
                    finally
                    {
                        if (hadInput) ContinuationInputs[addId] = originalInput;
                        else ContinuationInputs.Remove(addId);
                    }
                    Require(queue.Count == 2 &&
                        queue.Cast<object>().Any(job => Observe<int>(job, "Priority") == 1 &&
                            Observe<string>(job, "Goal") == "demonstrate") &&
                        queue.Cast<object>().Any(job => Observe<int>(job, "Priority") == 3 &&
                            Observe<string>(job, "Goal") == "design lowpass 1000"),
                        "Two distinct typed goals did not reach the actual ABSOLUTE queue.");
                }
                if (action is "pause" or "resume" or "cancel")
                {
                    await send("omega.absolute_next");
                    await Wait(() => Busy() && Child() >= 0, "ABSOLUTE acquired its typed PRIME child");
                }
                if (action == "resume") await send("omega.absolute_pause");
                int child = Child();
                return async reply =>
                {
                    try
                    {
                        bool valid = action switch
                        {
                            "add" => queue.Count == 1 && Observe<string>(queue[0], "Goal") == "demonstrate",
                            "plan" => queue.Count == 1 && Contains(reply, "P1 | demonstrate") && !Busy(),
                            "remove" or "clear" => queue.Count == 0 && !Busy(),
                            "pause" => Busy() && Paused() && Observe<bool>(director, "primePaused") && child == Child(),
                            "resume" => Busy() && !Paused() && !Observe<bool>(director, "primePaused") && child == Child(),
                            "cancel" => !Busy() && Child() < 0 && queue.Count == 0 && Observe<string>(director, "primeOutcome") == "cancelled",
                            _ => Busy() && Observe<int>(director, "absoluteTotal") == (action == "run" ? 2 : 1)
                        };
                        Require(valid, "The ABSOLUTE plan or owned PRIME child did not reach the requested state.");
                        if (action == "pause")
                        {
                            int step = Observe<int>(director, "primeIndex");
                            await Task.Delay(450);
                            Require(Observe<int>(director, "primeIndex") == step, "The paused native child advanced.");
                        }
                        if (action is "run" or "next" or "resume")
                        {
                            int count = action == "run" ? 2 : 1;
                            await Wait(() => !Busy() && Observe<int>(director, "absoluteDone") == count,
                                "typed scheduler goals completed", 32f);
                            if (action == "run")
                            {
                                string[] completed = history.Where(entry => entry.StartsWith("Completed P", StringComparison.Ordinal)).ToArray();
                                Require(queue.Count == 0 && Child() < 0 && !Observe<bool>(director, "PrimeBusy") &&
                                    completed.Length == 2 &&
                                    completed[0].StartsWith("Completed P3 design lowpass 1000 |", StringComparison.Ordinal) &&
                                    completed[1].StartsWith("Completed P1 demonstrate |", StringComparison.Ordinal),
                                    "Automatic scheduler did not complete both distinct goals in priority order and release its child.");
                            }
                            else
                                Require(history.Any(entry => Contains(entry, "Completed P1 demonstrate")), "Scheduler did not retain completed child evidence.");
                        }
                    }
                    finally
                    {
                        try { if (Busy() || action == "run" && queue.Count > 0) await send("omega.absolute_cancel"); }
                        finally { director.KeepPrimeExperienceInSession = previousKeep; }
                    }
                    return "ABSOLUTE scheduler, child state and control recovery verified.";
                };
            }
            catch
            {
                try { if (Busy() || queue.Count > 0) await send("omega.absolute_cancel"); }
                finally { director.KeepPrimeExperienceInSession = previousKeep; }
                throw;
            }
        }

        private static async Task<Func<string, Task<string>>> PrepareTypedPlan(string id,
            SparkSuperAbilityDirector director, Func<string, Task<string>> send)
        {
            await send("omega.prime_cancel");
            await send("omega.prime_clear");
            if (id == "omega.prime_forget")
            {
                director.KeepPrimeExperienceInSession = true;
                await send("omega.prime_goal_demonstrate");
                await send("omega.prime_start");
                await send("omega.prime_cancel");
                Require(Observe<IList>(Observe<object>(director, "primeMemory"), "entries").Count > 0,
                    "No real PRIME history to forget.");
            }
            return reply =>
            {
                try
                {
                    var steps = Observe<IList>(Observe<object>(director, "primePlan"), "Steps").Cast<object>().Select(value => value.ToString()).ToArray();
                    bool valid = id switch
                    {
                        "omega.prime_add" => steps.SequenceEqual(new[] { "Design" }),
                        "omega.prime_goal" => steps.Length == 4,
                        _ => Observe<IList>(Observe<object>(director, "primeMemory"), "entries").Count == 0
                    };
                    Require(valid && !Observe<bool>(director, "PrimeBusy"), "The typed plan or history did not match the requested outcome.");
                    return Task.FromResult("PRIME verified the actual typed steps or removed real session history.");
                }
                finally { director.KeepPrimeExperienceInSession = false; }
            };
        }

        private static async Task<Func<string, Task<string>>> PrepareFleetReplay(string action,
            SparkSuperAbilityDirector director, Transform target, Func<string, Task<string>> send)
        {
            var targets = Observe<IList>(director, "overlordRoster");
            var evidence = Observe<IList>(director, "overlordEvidence");
            bool Busy() => Observe<bool>(director, "OverlordActive");
            if (Busy())
            {
                await send("omega.overlord_recall");
                await Wait(() => !Busy(), "previous fleet returned to dock", 35f);
            }
            if (targets.Count > 0 || evidence.Count > 0) await send("omega.overlord_clear");
            if (action != "auto") await send("omega.overlord_add");
            if (action is "recall" or "report" or "clear")
            {
                await send("omega.overlord_run");
                await Wait(() => Busy() && Observe<GameObject>(director, "visual"), "visual fleet deployed");
                if (action != "recall") await Wait(() => !Busy(), "visual fleet collected evidence and docked", 35f);
            }
            Vector3 pose = target.position;
            return async reply =>
            {
                try
                {
                    if (action == "clear")
                        Require(targets.Count == 0 && evidence.Count == 0, "Fleet cleanup retained assignments or evidence.");
                    else if (action == "report")
                        Require(evidence.Count == 1 && Contains((string)evidence[0], target.name) && Contains(reply, (string)evidence[0]),
                            "Fleet report did not include the verified authored target.");
                    else
                    {
                        Require(Busy() && (action == "auto" ? targets.Count > 1 : targets.Count == 1 && targets.Contains(target)),
                            "Fleet did not take ownership of the requested assignments.");
                        int assignments = targets.Count;
                        await Wait(() => !Busy() && !Observe<GameObject>(director, "visual"), "visual fleet recovery", 38f);
                        Require(action == "recall" ? Contains(Observe<string>(director, "overlordLast"), "visual recall") :
                            evidence.Count == assignments && director.TitanStage == "COMPLETED", "Fleet did not complete or recall all assignments.");
                    }
                    Require(target.position == pose, "Visual fleet displaced the authored target.");
                }
                finally
                {
                    if (Busy())
                    {
                        await send("omega.overlord_recall");
                        await Wait(() => !Busy(), "visual fleet released after cancellation", 35f);
                    }
                    if (targets.Count > 0 || evidence.Count > 0) await send("omega.overlord_clear");
                }
                return "Actual visual fleet ownership, observations and recovery verified.";
            };
        }

        private static async Task VerifyIsolatedDevicePort(SparkProExecutive spark, LevelGamePlayManager manager,
            SparkEngineeringControlHub hub, SparkNexusPanel panel, SparkNexusWorkflow workflow, Func<Button, bool, Task> click,
            Func<string, Task> open, Action<string> fill, Func<bool> checkpoint, Action<string> log)
        {
            var layout = manager.LayoutLoader.ActiveLayout;
            var control = layout.GetComponentsInChildren<SparkSwitch>().Single(item => item.name == "Power_Switch");
            var device = spark.GetComponent<SparkEngineeringDeviceOperator>();
            var arms = spark.GetComponent<SparkTelescopicArms>();
            var supply = layout.GetComponentsInChildren<SparkPowerSupply>().Single();
            Require(!control.IsClosed && !supply.IsOutputActive && device && arms && arms.AreOriginalArmsResting &&
                !layout.GetComponentsInChildren<SparkEngineeringDevicePort>(true).Any(),
                "Isolated device fixture requires the existing isolated Level 21 switch, original rig and no authored port.");
            int topology = manager.CircuitSystem.TopologyVersion;
            var preference = hub.PlayerMode;
            var port = control.gameObject.AddComponent<SparkEngineeringDevicePort>();
            port.hideFlags = HideFlags.DontSave;
            port.EditorInitializeSwitch(control);
            log("ISOLATED DEVICE | Temporary Play Mode port on the authored Level 21 switch. Level 20 was never loaded.");
            try
            {
                int openingRevision = device.OperationRevision;
                await Submit("device.on", port.DeviceId);
                Require(workflow.Stage == NexusStage.Succeeded && hub.PlayerMode == preference &&
                    device.OperationRevision == openingRevision && !control.IsClosed && device.HasPendingProposal,
                    "The command-scoped Assisted proposal changed the native switch or player mode before consent.");
                log("PASS DEVICE FIXTURE | device.on | Scoped proposal returned player mode and did not operate the switch.");
                await Submit("device.cancel");
                Require(workflow.Stage == NexusStage.Cancelled && !device.HasPendingProposal && !control.IsClosed &&
                    device.OperationRevision == openingRevision, "Proposal cancellation dispatched a native operation.");
                log("PASS DEVICE FIXTURE | device.cancel | Cancelled pending native proposal without dispatch.");
                await Operate(true);
                await Operate(false);
                Require(!control.IsClosed && !supply.IsOutputActive && checkpoint() && manager.CircuitSystem.TopologyVersion == topology &&
                    !hub.IsExecuting && hub.Mode == preference && hub.PlayerMode == preference && arms.AreOriginalArmsResting,
                    "Native device replay left a circuit, preference or tool ownership change.");
                log("PASS isolated native device-port replay and cleanup. Production levels remain unchanged.");
            }
            finally
            {
                if (device.IsBusy || device.HasPendingProposal) await Submit("device.cancel");
                UnityEngine.Object.Destroy(port);
            }

            async Task Submit(string id, string value = null)
            {
                await open(id);
                if (value != null) fill(value);
                var send = Find<Button>("Send", panel.transform);
                Require(send && send.interactable, "Production device action unavailable: " + id);
                await click(send, true);
                Require(workflow.LastCommandId == id, "The player card did not route to " + id);
            }

            async Task Operate(bool on)
            {
                await Submit(on ? "device.on" : "device.off", port.DeviceId);
                int prior = device.OperationRevision, solved = manager.ElectricalSolver.CompletedSolveRevision;
                Require(workflow.Stage == NexusStage.Succeeded && device.HasPendingProposal && control.IsClosed != on,
                    "The switch moved during proposal or the actual port was unavailable.");
                await Submit("device.approve");
                Require(workflow.Stage == NexusStage.AwaitingApproval && device.OperationRevision == prior &&
                    control.IsClosed != on, "The approval card operated the device before explicit confirmation.");
                await click(Find<Button>("Confirm", panel.transform), true);
                await Wait(() => !device.IsBusy && arms.AreOriginalArmsResting, "native switch and original arm recovered", 50f);
                Require(device.OperationRevision == prior + 1 && device.VerifiedOperationRevision == prior + 1 &&
                    control.IsClosed == on && manager.ElectricalSolver.CompletedSolveRevision > solved &&
                    !supply.IsOutputActive && hub.PlayerMode == preference && hub.Mode == preference, "Native switch readback, solver verification or mode recovery failed: " + device.LastStatus);
                log("PASS DEVICE FIXTURE | " + (on ? "device.on" : "device.off") + " + device.approve | " + device.LastStatus);
            }
        }
    }
}
#endif
