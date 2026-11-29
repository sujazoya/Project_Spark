#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using AAAUI.VFX;
using ProjectSpark.Gameplay;
using ProjectSpark.SparkV5.Pro;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    internal static class SparkAutoDrawKelvinVerification
    {
        internal static async Task Verify(LevelGamePlayManager manager, SparkProExecutive executive,
            SparkEngineeringControlHub hub, SparkNativeWireCinematic performer, SignalWireBuilder builder,
            Action<string> log)
        {
            const string command = "hey Spark draw current level";
            await Wait(() => manager.LayoutLoader.ActiveLayout && manager.HasCurrentElectricalEvaluation,
                "initialized Kelvin fixture");
            var fixture = manager.LayoutLoader.ActiveLayout.GetComponentsInChildren<SparkLevel37KelvinTest>().Single();
            var level = SparkAutoDrawFactoryBuilder.Discover().Single(candidate => candidate.level == 37);
            var result = SparkAutoDrawFactoryBuilder.Assess(level, new SparkAutoDrawSourceDiscovery());
            Require(result.state == SparkAutoDrawPlanState.Draft && result.native is { kelvinProcedure: true },
                "Current Factory Kelvin graph is not executable: " + string.Join(" | ", result.issues));
            var planAsset = SparkAutoDrawFactoryBuilder.GetPlan(37);
            Require(planAsset && !planAsset.HasRecordedReview, "The verification requires the unapproved persistent Factory draft.");

            executive.Ask("spark auto mode");
            executive.Ask(command);
            Require(!hub.IsExecuting && !builder.IsDrawing, "A persisted unapproved draft acquired the native tool.");
            log("PASS Factory denied the persisted unapproved Kelvin draft.");

            var plan = ScriptableObject.CreateInstance<SparkAutoDrawPlan>();
            var native = ScriptableObject.CreateInstance<SparkNativeWiringPlan>();
            var seam = typeof(SparkAutoDrawRuntime).GetField("verificationPlan", BindingFlags.Static | BindingFlags.NonPublic);
            Require(seam != null, "The Editor-only in-memory review seam is unavailable.");
            int registered = 0;
            bool suspicious = false;
            void Registered(SparkTerminal from, SparkTerminal to, SignalPath wire)
            {
                if (!wire || !performer.IsPerforming || fixture.source.IsOutputActive) suspicious = true;
                else registered++;
            }
            builder.TerminalWireConnected += Registered;
            try
            {
                native.LoadDraft(result.native);
                Require(native.TryApprove("Temporary Play Mode fixture", result.selected.evidence, out string problem) &&
                    native.ReviewAuthoredRevision(level.definition, level.layout, out problem), problem);
                plan.EditorAssign(level.definition, level.layout, result.revision, "verification-only", result.steps, result.state);
                plan.EditorApprove("Temporary Play Mode fixture", native);
                seam.SetValue(null, plan);

                executive.Ask("spark manual mode");
                executive.Ask(command);
                Require(!hub.IsExecuting, "Manual mode allowed autonomous dispatch.");
                executive.Ask("spark assisted mode");
                executive.Ask(command);
                Require(!hub.IsExecuting, "Assisted mode allowed autonomous mixed dispatch.");
                log("PASS The in-memory Factory review preserved Manual and Assisted ownership.");

                executive.Ask("spark auto mode");
                executive.Ask(command);
                Require(hub.IsExecuting, "Spark Live did not resolve the exact Factory review: " + executive.LastAnswer);
                hub.CancelAutomation();
                Require(!hub.IsExecuting && registered == 0 && !builder.IsDrawing, "Cancellation did not release the native tool.");
                log("PASS Cancelled the reviewed command before its first native action.");

                executive.Ask(command);
                Require(hub.IsExecuting, "A new command could not reconcile the interrupted setup.");
                hub.Pause();
                await Wait(() => hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Paused, "verified pause");
                Require(hub.CompletedSteps == 0 && !builder.IsDrawing, "Paused execution touched the native wiring tool.");
                hub.Resume();
                await Wait(() => !hub.IsExecuting, "reviewed native Kelvin completion", 240);
                Require(hub.Phase == SparkEngineeringControlHub.ExecutionPhase.Completed, hub.LastMessage);
                Require(registered == 7 && !suspicious && manager.IsCompleted &&
                    manager.HasCurrentElectricalEvaluation && manager.SatisfiedTargetCount == 6,
                    $"Native readback failed: {registered}/7 original-hand wires and {manager.SatisfiedTargetCount}/6 official.");
                log($"PASS Factory Level 37 exact revision {result.revision}. 7/7 original-hand wires and official 6/6.");
            }
            finally
            {
                if (hub.IsExecuting) hub.CancelAutomation();
                builder.TerminalWireConnected -= Registered;
                seam.SetValue(null, null);
                UnityEngine.Object.DestroyImmediate(plan);
                UnityEngine.Object.DestroyImmediate(native);
            }
        }

        private static async Task Wait(Func<bool> condition, string operation, int seconds = 35)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + seconds;
            while (!condition() && Time.realtimeSinceStartupAsDouble < deadline) await Task.Delay(30);
            Require(condition(), "Timed out waiting for " + operation + ".");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
#endif
