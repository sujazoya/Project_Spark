#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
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
