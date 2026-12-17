#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using ProjectSpark.AI;
using ProjectSpark.AI.Tutorial;
using UnityEditor;
using UnityEngine;
using Mode = ProjectSpark.SparkV5.Pro.SparkEngineeringControlHub.OperatingMode;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static partial class SparkSmartMasterVerification
    {
        private const string SessionFixture = "Editor/SparkSmartMasterVerification.RecoveredSession.cs";

        private static IEnumerable<Batch> RecoveredSessionBatches()
        {
            yield return new Batch("objective-evidence-and-hint", "Live authored objective evidence and staged guidance", Mode.Assisted, "read-only",
                "work.evidence work.hint", VerifyObjectiveEvidenceAndHint, SessionFixture, "SparkCortex.cs",
                Gameplay + "AI/Tutorial System/Runtime/SparkAIUnifiedAssistant.cs", Gameplay + "AI/Tutorial System/Runtime/SparkAIObjectiveReasoner.cs");
            yield return new Batch("speech-stop-and-mute", "Native speech interruption and capture admission state", Mode.Manual, "isolated",
                "session.stop session.mute", VerifyStopAndMute, SessionFixture, "SparkProExecutive.cs",
                "Assets/ProjectSpark/SparkV5/Pro/Runtime/SparkProVoiceInput.cs");
            yield return new Batch("optional-profile-reset", "Optional learner data cleanup and Cortex lesson reset", Mode.Manual, "isolated",
                "session.reset", VerifyOptionalReset, SessionFixture, "SparkProAcademy.cs", "SparkCortex.cs");
            yield return new Batch("absolute-live-blocker", "ABSOLUTE command admission against the live selection", Mode.Assisted, "preview",
                "absolute_check", VerifyAbsoluteLiveBlocker, SessionFixture, "SparkSuperAbilityDirector.Absolute.cs",
                "SparkSuperAbilityDirector.Motion.cs", "SparkTelescopicArms.cs");
            yield return new Batch("omega-reach-ownership", "OMEGA original-hand inspection reach and owned native withdrawal", Mode.Manual, "native",
                "reach retract", VerifyOmegaReachOwnership, SessionFixture, "SparkTelescopicArms.cs");
            yield return new Batch("online-teaching-fallback", "Authored teaching fallback with the online provider disabled", Mode.Manual, "read-only",
                "teach.online", VerifyOnlineTeachingFallback, SessionFixture, "SparkProCloudExplainer.cs");
        }

        private static Task VerifyOnlineTeachingFallback(Session session)
        {
            const string topic = "resistor";
            var provider = session.Executive.GetComponent<SparkProCloudExplainer>();
            var knowledge = Field<SparkAIKnowledge>(session.Executive, "knowledge");
            if (!provider || provider.Available || !knowledge || !knowledge.TryFindEntryForQuestion(topic, out var authored) || authored == null)
                throw new InvalidOperationException("This isolated fixture requires the saved online provider disabled and authored resistor knowledge.");
            session.Probe("teach.online", "the disabled provider falls back to the matching authored knowledge entry", reply =>
                (!provider.Available && Has(reply, "Online explanations disabled or unavailable") &&
                    Has(reply, authored.Definition + " " + authored.Explanation), reply), topic);
            return Task.CompletedTask;
        }

        private static Task VerifyAbsoluteLiveBlocker(Session session)
        {
            var arms = RequireOriginalArms(session);
            var selection = session.Executive.ActiveSelectionController;
            selection.ClearSelection();
            string denied = session.Send("omega.absolute_check", " motion right");
            if (selection.SelectedObject || !Has(denied, "No selected object") || !arms.AreOriginalArmsResting ||
                Field<bool>(session.Director, "MotionBusy"))
                throw new InvalidOperationException("ABSOLUTE did not report the live missing-selection blocker. " + denied);
            SelectFixtureResistor(session);
            session.Probe("omega.absolute_check", "the blocker changes when an authored selection becomes available, with no physical dispatch", reply =>
                (selection.SelectedObject && arms.AreOriginalArmsResting && Has(reply, "No current blocker returned") &&
                    !Field<bool>(session.Director, "MotionBusy"), reply), " motion right");
            return Task.CompletedTask;
        }

        private static async Task VerifyOmegaReachOwnership(Session session)
        {
            var arms = RequireOriginalArms(session);
            if (session.Executive.GetComponent<SparkNativeWireDirector>() is { } wire)
                arms.BindRetractionTable(wire.Workbench);
            SelectReachableTarget(session, arms);
            var target = session.Executive.ActiveSelectionController.SelectedObject.transform;
            var director = session.Director;
            const SparkTelescopicArms.ManipulatorSide hand = SparkTelescopicArms.ManipulatorSide.Right;
            if (!arms.TryGetInspectionPoint(target, hand, out var inspectionPoint))
                throw new InvalidOperationException("No clear original-hand inspection point exists for the authored fixture.");
            try
            {
                session.Probe("omega.reach", "OMEGA dispatch acquires the original right hand only", reply =>
                    (Field<bool>(director, "ownsArm") && arms.OwnsPose(hand) &&
                        !arms.OwnsPose(SparkTelescopicArms.ManipulatorSide.Left), reply));
                if (!await Until(() => arms.RightContactConfirmed, 14) || !arms.TryGetGripPosition(hand, out var grip) ||
                    Vector3.Distance(grip, inspectionPoint) > arms.ContactTolerance)
                    throw new InvalidOperationException("OMEGA did not reach the collision-screened inspection point. " + arms.LastError);
                session.Probe("omega.retract", "OMEGA releases its owned original hand and starts native retraction", reply =>
                    (!Field<bool>(director, "ownsArm") && !arms.RightContactConfirmed && Has(reply, "Retraction requested"), reply));
                if (!await Until(() => arms.AreOriginalArmsResting, 18))
                    throw new InvalidOperationException("OMEGA withdrawal remains physically blocked. " + arms.LastError);
            }
            finally
            {
                if (Field<bool>(director, "ownsArm")) session.Send("omega.retract");
                await Until(() => arms.AreOriginalArmsResting, 18);
            }
        }

        private static async Task VerifyObjectiveEvidenceAndHint(Session session)
        {
            await RequireCurrentEvaluation(session);
            var manager = session.Manager;
            var context = SparkAILevelContext.Capture(manager);
            var pending = context.NextTarget();
            if (pending == null) throw new InvalidOperationException("A live outstanding objective is required.");
            var pendingName = SparkAILevelContext.TargetName(pending);
            session.Probe("work.evidence", "matches the authoritative objective diagnostic and its outstanding authored objective", reply =>
                (Has(reply, pendingName) && reply.Trim() == SparkAIObjectiveReasoner.Diagnose(manager).Trim(), reply));
            session.Probe("work.hint", "grounds staged guidance in the live authored level and current evaluator counts", reply =>
                (Has(reply, manager.ActiveLevel.DisplayName) &&
                    Has(reply, manager.SatisfiedTargetCount + "/" + manager.ActiveTargetCount) && context.Status(pending) == false, reply));
        }

        private static Task VerifyStopAndMute(Session session)
        {
            var executive = session.Executive;
            var source = Field<AudioSource>(executive, "playbackSource");
            var microphone = executive.Microphone;
            if (!source || !microphone || source.isPlaying || microphone.ContinuousRequested)
                throw new InvalidOperationException("An idle bound playback and input provider is required.");
            var priorClip = source.clip;
            var priorGate = microphone.CanListen;
            var silent = AudioClip.Create("Isolated Editor playback", 48000, 1, 48000, false);
            try
            {
                source.clip = silent;
                source.Play();
                if (!source.isPlaying) throw new InvalidOperationException("The bound AudioSource did not start Editor playback.");
                int revision = executive.Cortex.Revision;
                session.Probe("session.stop", "interrupts active native AudioSource playback and invalidates the Cortex request", reply =>
                    (!source.isPlaying && !executive.PlaybackActive && executive.Cortex.Revision > revision, "AudioSource stopped."));
                microphone.CanListen = () => false;
                microphone.StartHandsFree();
                if (!microphone.ContinuousRequested || microphone.State != SparkVoiceInputState.Paused)
                    throw new InvalidOperationException("The input provider did not enter queued hands-free state.");
                session.Probe("session.mute", "clears the queued native hands-free request and disables capture", reply =>
                    (!microphone.ContinuousRequested && microphone.State == SparkVoiceInputState.Off, microphone.Status));
            }
            finally
            {
                microphone.Stop();
                microphone.CanListen = priorGate;
                source.Stop();
                source.clip = priorClip;
                UnityEngine.Object.Destroy(silent);
            }
            return Task.CompletedTask;
        }

        private static Task VerifyOptionalReset(Session session)
        {
            var executive = session.Executive;
            var academy = Field<SparkProAcademy>(executive, "academy");
            if (!academy) throw new InvalidOperationException("A bound Academy profile is required.");
            using var serialized = new SerializedObject(academy);
            var persist = serialized.FindProperty("persistProfile");
            bool savedPersistence = persist.boolValue;
            var profile = Field<object>(academy, "profile");
            var observations = Field<IList>(profile, "observations");
            var savedObservations = observations.Cast<object>().ToArray();
            var graded = academy.Report();
            persist.boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            try
            {
                academy.RecordLesson("circuit safety", "observation", true, false, "");
                session.Send("teach.lesson", "level 21");
                if (observations.Count == 0 || string.IsNullOrEmpty(executive.Cortex.ActiveLesson))
                    throw new InvalidOperationException("Optional observation and active lesson must exist before resetting.");
                int revision = executive.Cortex.Revision;
                session.Probe("session.reset", "clears optional observations and the active lesson while retaining graded practice", reply =>
                    (observations.Count == 0 && string.IsNullOrEmpty(executive.Cortex.ActiveLesson) &&
                        executive.Cortex.Revision > revision && academy.Report() == graded, reply));
            }
            finally
            {
                executive.Cortex.Reset(true);
                observations.Clear();
                foreach (var observation in savedObservations) observations.Add(observation);
                serialized.Update();
                persist.boolValue = savedPersistence;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            return Task.CompletedTask;
        }
    }
}
#endif
