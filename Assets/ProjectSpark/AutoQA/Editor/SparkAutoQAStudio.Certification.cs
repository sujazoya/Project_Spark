using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ProjectSpark.Gameplay;
using ProjectSpark.Electrical;
using ProjectSpark.SparkV5.Pro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace ProjectSpark.AutoQA.Editor
{
    public sealed partial class SparkAutoQAStudio
    {
        [Serializable] sealed class Checkpoint
        {
            public Profile profile;
            public Step[] steps;
            public List<Result> results;
            public int level, index;
            public string scene, scope, status, updated, sceneDigest;
            public float targetResistanceOhms;
            public bool certification, speakAnswers;
        }

        [Serializable] sealed class RecordingEvidence
        {
            public string file, status, decoderMessage;
            public double wallSeconds, clipSeconds;
            public long bytes;
            public ulong frames;
            public uint width, height;
            public bool firstFrameDecoded, lastFrameDecoded;
        }

        private bool certification, dispatchPending;
        private Func<Button, bool, Task> inputReplay;
        private double captureStart, captureElapsed;
        private List<Step> retrySteps;
        private SparkEngineeringControlHub hub;
        private SparkSuperAbilityDirector abilities;
        private int topologyOnDispatch;
        private string motionOnDispatch;
        private int wiringOnDispatch;
        private SparkEngineeringControlHub.OperatingMode modeOnDispatch;
        private bool leftOwned, rightOwned, flightMoved;
        private float stepFramePeak;
        private string attemptScope;
        private Vector3 hoverOrigin;
        private Quaternion hoverFrame;
        private float hoverLow, hoverHigh;
        private readonly List<(Transform part, Vector3 position, Quaternion rotation)> hoverParts = new();

        static void AtomicWrite(string path, string content)
        {
            string temp = path + ".next";
            File.WriteAllText(temp, content);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        private static string Scope(LevelGamePlayManager manager)
        {
            if (!manager || !manager.ActiveLevel || !manager.LayoutLoader || !manager.LayoutLoader.ActiveSourcePrefab) return "";
            string definition = AssetDatabase.GetAssetPath(manager.ActiveLevel);
            string layout = AssetDatabase.GetAssetPath(manager.LayoutLoader.ActiveSourcePrefab);
            return definition + "|" + AssetDatabase.GetAssetDependencyHash(definition) + "|" +
                layout + "|" + AssetDatabase.GetAssetDependencyHash(layout);
        }

        private void OpenRun(string directory)
        {
            try
            {
                var saved = JsonUtility.FromJson<Report>(File.ReadAllText(Path.Combine(directory, "report.json")));
                if (saved == null || saved.results == null) throw new InvalidDataException("No result data was saved.");
                folder = directory;
                openedSavedRun = true;
                report = saved;
                recordingState = saved.recording;
                status = saved.status;
            }
            catch (Exception error) { status = "Saved run unavailable. " + error.Message; }
        }

        private void RetryCheckpoint()
        {
            try
            {
                var checkpoint = JsonUtility.FromJson<Checkpoint>(File.ReadAllText(Path.Combine(folder, "Progress_Checkpoint.json")));
                Bind();
                if (!executive || !rig || checkpoint.scene != rig.gameObject.scene.path ||
                    string.IsNullOrEmpty(checkpoint.scope) || checkpoint.scope != Scope(executive.ActiveLevelManager))
                {
                    status = "Load the same authored scene and level revision before retrying.";
                    return;
                }
                var attempted = checkpoint.results.ToDictionary(result => result.stepIndex, result => result);
                retrySteps = checkpoint.steps.Where((step, stepIndex) => step.enabled &&
                    (!attempted.TryGetValue(stepIndex, out var result) || result.result is "Blocked" or "Unverified" or "Timeout" or "Awaiting player confirmation" or
                        "Skipped" or "Interrupted" or "Running" or "Invalid samples" or "Errors observed")).ToList();
                if (retrySteps.Count == 0) { retrySteps = null; status = "No unresolved stages to retry."; return; }
                profile = checkpoint.profile;
                Begin();
            }
            catch (Exception error) { status = "Checkpoint unavailable. " + error.Message; }
        }

        private void RestoreQASelection()
        {
            var selection = executive ? executive.ActiveSelectionController : null;
            if (selection && qaSelection && selection.SelectedObject == qaSelection && ActiveLayoutTransform() == pinnedLayout)
                selection.ClearSelection();
            qaSelection = null;
        }

        private void DrawCertificationStatus()
        {
            var manager = executive ? executive.ActiveLevelManager : null;
            EditorGUILayout.LabelField("Level", manager && manager.ActiveLevel ? manager.ActiveLevel.LevelNumber.ToString() : "Unbound");
            var mode = executive ? executive.GetComponent<SparkEngineeringControlHub>() : null;
            EditorGUILayout.LabelField("Engineering mode", mode ? $"{mode.Mode} / player {mode.PlayerMode}" : "Unbound");
            if (rig && rig.nativeArms)
                EditorGUILayout.LabelField("Native hands", rig.nativeArms.AreOriginalArmsResting ? "Both at rest" : $"L {rig.NativeOwnsArm(true)} / R {rig.NativeOwnsArm(false)}");
            if (report != null)
                EditorGUILayout.LabelField("Outcomes", string.Join("   ", report.results.GroupBy(item => item.result)
                    .Select(group => group.Key + " " + group.Count())));
            if (running && index >= 0 && index < Steps.Count)
                EditorGUILayout.LabelField("Command", Steps[index].command, EditorStyles.wordWrappedLabel);
            if (EditorApplication.isPlaying)
                EditorGUILayout.LabelField("Frame time", $"{Time.unscaledDeltaTime * 1000f:F1} ms / stage peak {stepFramePeak:F1} ms");
        }

        private void StartOutcome()
        {
            hub = executive.GetComponent<SparkEngineeringControlHub>();
            abilities = executive.GetComponent<SparkSuperAbilityDirector>();
            var manager = executive.ActiveLevelManager;
            topologyOnDispatch = manager && manager.CircuitSystem ? manager.CircuitSystem.TopologyVersion : -1;
            modeOnDispatch = hub ? hub.PlayerMode : default;
            wiringOnDispatch = hub ? hub.WiringOperationRevision : -1;
            motionOnDispatch = Field(abilities, "motionLast") as string;
            leftOwned = rightOwned = flightMoved = false;
            stepFramePeak = 0f;
            hoverParts.Clear();
        }

        private async void CancelCertificationReview(SparkNexusWorkflow workflow, string commandId)
        {
            dispatchPending = true;
            Guid request = workflow.RequestId;
            try
            {
                var back = Field(Field(panel, "nexus"), "dismiss") as Button;
                if (!back || !back.isActiveAndEnabled || !back.interactable)
                    throw new InvalidOperationException("The native confirmation Back control is unavailable.");
                Event("qa_approval_gate", $"{commandId} {request}: {workflow.Detail}");
                await inputReplay(back, false);
                if (!running) return;
                ReadOutcome();
                var circuit = executive.ActiveLevelManager.CircuitSystem;
                if (workflow.RequestId != request || workflow.Stage != NexusStage.Cancelled ||
                    !hub || hub.IsExecuting || hub.Mode != modeOnDispatch || hub.PlayerMode != modeOnDispatch ||
                    hub.WiringOperationRevision != wiringOnDispatch || circuit.TopologyVersion != topologyOnDispatch ||
                    leftOwned || rightOwned || flightMoved || !rig.nativeArms || !rig.nativeArms.AreOriginalArmsResting)
                    throw new InvalidOperationException("Cancellation could not verify unchanged native state and player control. " + workflow.Detail);
                Event("qa_approval_cancelled", $"{commandId} {request}: {workflow.Detail}");
                EndStep("Blocked", "Execution requires player confirmation. Game View Back cancelled the request before dispatch and preserved player control.");
                Next();
            }
            catch (Exception error)
            {
                if (!running) return;
                Event("qa_approval_failure", error.Message);
                EndStep("Unverified", error.Message);
                Finish("Confirmation cancellation unverified. Inspect the pending request in Spark Live.");
            }
            finally { dispatchPending = false; }
        }

        private bool TryCancelCertificationReview(Step step)
        {
            if (!certification || inputReplay == null || step.kind != Kind.PlayerCommand ||
                WorkflowObject() is not SparkNexusWorkflow workflow || workflow.RequestId.ToString() == workflowBefore)
                return false;
            string expected = step.command switch
            {
                "spark ability motion left" => "omega.motion_left",
                "spark ability motion right" => "omega.motion_right",
                "spark ability motion dual" => "omega.motion_dual",
                _ => null
            };
            if (expected == null || workflow.LastCommandId != expected) return false;
            CancelCertificationReview(workflow, expected);
            return true;
        }

        private void ReadOutcome()
        {
            leftOwned |= rig.NativeOwnsArm(true);
            rightOwned |= rig.NativeOwnsArm(false);
            flightMoved |= flight && flight.IsMoving;
            stepFramePeak = Mathf.Max(stepFramePeak, Time.unscaledDeltaTime * 1000f);
        }

        private void SampleStationaryHover()
        {
            if (current.name != "Airborne idle" || !flight || !rig.TryGetVisibleBodyFrame(out var bodyFrame)) return;
            var body = rig.body;
            if (current.hoverSamples++ == 0)
            {
                hoverOrigin = body.position;
                hoverFrame = bodyFrame;
                hoverLow = hoverHigh = 0f;
                void AddPart(Transform part)
                {
                    if (part) hoverParts.Add((part, body.InverseTransformPoint(part.position), Quaternion.Inverse(bodyFrame) * part.rotation));
                }
                foreach (var arm in new[] { rig.left, rig.right })
                {
                    AddPart(arm.shoulder);
                    AddPart(arm.hand);
                    for (int i = 0; i < arm.activeLinks; i++) AddPart(arm.links[i]);
                    if (arm.joints != null)
                        foreach (var joint in arm.joints) if (joint != null) AddPart(joint.visual);
                    if (arm.fingerTips != null)
                        foreach (var tip in arm.fingerTips) AddPart(tip);
                }
                AddPart(flight.VisualPlume ? flight.VisualPlume.transform : null);
                current.hoverParts = hoverParts.Count;
            }
            var drift = body.position - hoverOrigin;
            hoverLow = Mathf.Min(hoverLow, drift.y);
            hoverHigh = Mathf.Max(hoverHigh, drift.y);
            current.hoverVerticalRange = hoverHigh - hoverLow;
            current.hoverHorizontalDrift = Mathf.Max(current.hoverHorizontalDrift, Vector3.ProjectOnPlane(drift, Vector3.up).magnitude);
            current.hoverOrientationDrift = Mathf.Max(current.hoverOrientationDrift, Quaternion.Angle(hoverFrame, bodyFrame));
            if (!flight.IsFlying || flight.IsMoving) current.hoverMotionSamples++;
            if (flight.VisualPlume && flight.VisualPlume.enabled && flight.VisualThrust > 0f) current.thrustSamples++;
            Quaternion inverse = Quaternion.Inverse(bodyFrame);
            foreach (var sample in hoverParts)
            {
                if (!sample.part || !sample.part.gameObject.activeInHierarchy)
                { current.hoverMissingParts++; continue; }
                current.hoverPartDrift = Mathf.Max(current.hoverPartDrift,
                    Vector3.Distance(sample.position, body.InverseTransformPoint(sample.part.position)));
                current.hoverPartTurn = Mathf.Max(current.hoverPartTurn,
                    Quaternion.Angle(sample.rotation, inverse * sample.part.rotation));
            }
        }

        private (string result, string note) VerifyCertificationOutcome(Step step)
        {
            if (string.IsNullOrEmpty(step.command))
            {
                if (step.name == "Airborne idle")
                {
                    string evidence = $"{current.hoverSamples} samples; thrust {current.thrustSamples}; {current.hoverParts} monitored parts. " +
                        $"Vertical range {current.hoverVerticalRange * 1000f:F1} mm; horizontal drift {current.hoverHorizontalDrift * 1000f:F2} mm; " +
                        $"body turn {current.hoverOrientationDrift:F2}°; relative part drift {current.hoverPartDrift * 1000f:F2} mm / {current.hoverPartTurn:F2}°.";
                    bool stable = current.hoverSamples > 60 && current.hoverMotionSamples == 0 &&
                        current.thrustSamples == current.hoverSamples && current.hoverMissingParts == 0 && current.hoverParts >= 20 &&
                        current.hoverVerticalRange > .004f && current.hoverHorizontalDrift <= .001f && current.hoverOrientationDrift <= .25f &&
                        current.hoverPartDrift <= .002f && current.hoverPartTurn <= 2f;
                    return (stable ? "Passed" : "Unverified", evidence);
                }
                return ("Review", "Motion and visual evidence collected for review.");
            }
            var manager = executive.ActiveLevelManager;
            if (guided && step.command == "draw current level")
                return manager && manager.HasCurrentElectricalEvaluation && manager.ActiveTargetCount > 0 &&
                    manager.SatisfiedTargetCount == manager.ActiveTargetCount && manager.CircuitSystem.TopologyVersion != topologyOnDispatch &&
                    hub && hub.WiringOperationRevision != wiringOnDispatch && hub.Mode == modeOnDispatch && hub.PlayerMode == modeOnDispatch &&
                    (leftOwned || rightOwned) && rig.nativeArms.AreOriginalArmsResting
                    ? ("Passed", $"Native original-hand construction and independent evaluator passed {manager.SatisfiedTargetCount}/{manager.ActiveTargetCount}.")
                    : ("Unverified", $"Native construction or official evaluator evidence incomplete. {manager?.SatisfiedTargetCount}/{manager?.ActiveTargetCount}.");
            if (!manager || manager.CircuitSystem.TopologyVersion != topologyOnDispatch ||
                !hub || hub.Mode != modeOnDispatch || hub.PlayerMode != modeOnDispatch)
                return ("Blocked", "Unexpected topology or engineering preference difference.");
            if (step.name == "Speech and return to idle")
                return current.voiceSamples > 0 && current.mouthRange > .15f && !executive.PlaybackActive &&
                    executive.CharacterState is SparkState.Idle or SparkState.Waiting
                    ? ("Passed", "Recorded speech opened the mouth and the character returned to idle eligibility.")
                    : ("Unverified", $"Observed {current.voiceSamples} playback samples, mouth range {current.mouthRange:F3}, final state {executive.CharacterState}.");
            if (step.name == "Grounded takeoff")
                return flight && flight.IsFlying && !flight.IsMoving && flight.LastOperationSucceeded
                    ? ("Passed", "Native takeoff settled.") : ("Unverified", "No successful stable native takeoff.");
            if (step.name == "Reject missing flight target")
                return !flightMoved && !executive.ActiveSelectionController.SelectedObject &&
                    response.IndexOf("Select an active level terminal or component", StringComparison.OrdinalIgnoreCase) >= 0
                    ? ("Passed", "Spark Live asked for an active target and left the flight controller idle.")
                    : ("Unverified", response);
            if (step.name == "Selected-object flight")
                return flight && flightMoved && flight.IsFlying && !flight.IsMoving && flight.LastOperationSucceeded &&
                    executive.ActiveSelectionController.SelectedObject == qaSelection
                    ? ("Passed", "Native observation flight arrived and the authored target remained selected. " + flight.LastApproachReport)
                    : ("Unverified", flight ? flight.FlightStatus : "Flight controller unavailable.");
            if (step.name is "Landing" or "Landing after observation")
            {
                if (!flight || flight.IsFlying || flight.IsMoving || !flight.LastOperationSucceeded ||
                    !rig.nativeArms || !rig.nativeArms.AreOriginalArmsResting)
                    return ("Unverified", "No successful stable native landing.");
                return current.leftJointSpikeSamples == 0 && current.rightJointSpikeSamples == 0
                    ? ("Passed", "Native landing settled, both original hands rested, and continuing links stayed within the rotation limit.")
                    : ("Review", "Native landing settled and both original hands rested. Inspect the logged visual link rotation step.");
            }
            if (step.command.StartsWith("spark ability motion ", StringComparison.Ordinal))
            {
                string outcome = Field(abilities, "motionLast") as string;
                bool seen = step.command.EndsWith(" left", StringComparison.Ordinal) ? leftOwned :
                    step.command.EndsWith(" right", StringComparison.Ordinal) ? rightOwned : leftOwned && rightOwned;
                return seen && !string.Equals(motionOnDispatch, outcome, StringComparison.Ordinal) &&
                    outcome?.StartsWith("VERIFIED POSE:", StringComparison.Ordinal) == true &&
                    rig.nativeArms && rig.nativeArms.AreOriginalArmsResting
                    ? ("Passed", outcome)
                    : ("Blocked", $"Native completion not verified. Owned left/right {leftOwned}/{rightOwned}. {outcome} {response}");
            }
            if (step.name == "Recovery readback")
                return answerCount > firstAnswer && response.IndexOf("Flight", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    flight && !flight.IsMoving && !flight.IsFlying
                    ? ("Passed", "A new player Send input returned the real grounded flight status.") : ("Unverified", "Fresh grounded readback not observed.");
            return ("Review", "A response and telemetry were captured.");
        }

        internal static async Task RunCertification(SparkProExecutive owner, Func<Button, bool, Task> click,
            Func<bool> checkpointsUnchanged, Action<string> log, bool landingRegression = false, bool guidedRun = false, bool personalityRun = false)
        {
            if (!owner || !owner.ActiveLevelManager || !owner.ActiveLevelManager.ActiveLevel || owner.ActiveLevelManager.ActiveLevel.LevelNumber != 21)
                throw new InvalidOperationException("The certification fixture needs authored Level 21.");
            var manager = owner.ActiveLevelManager;
            var layout = manager.LayoutLoader.ActiveLayout;
            var selection = owner.ActiveSelectionController;
            if (!selection || selection.SelectedObject || !checkpointsUnchanged())
                throw new InvalidOperationException("The isolated QA fixture requires empty selection and preserved progress.");

            // Exercise both supported types through the real gameplay selection owner.
            var parts = layout.GetComponentsInChildren<SparkResistor>(false);
            var arms = owner.GetComponent<SparkTelescopicArms>();
            var part = parts.FirstOrDefault(candidate => arms &&
                arms.TryGetInspectionPoint(candidate.transform, SparkTelescopicArms.ManipulatorSide.Left, out _) &&
                arms.TryGetInspectionPoint(candidate.transform, SparkTelescopicArms.ManipulatorSide.Right, out _));
            if (!part) throw new InvalidOperationException("No authored Level 21 resistor currently screens for both original hands.");
            var terminal = layout.GetComponentsInChildren<SparkTerminal>(false)
                .FirstOrDefault(candidate => layout.SceneBindings.TryGetTerminalId(candidate, out _));
            if (!terminal || !selection.SelectLayoutTarget(layout, terminal) || !selection.SelectedObject ||
                selection.SelectedObject.transform != terminal.transform)
                throw new InvalidOperationException("An authored terminal could not be selected.");
            log("PASS QA terminal selection bound " + terminal.name + " through the native controller.");
            selection.ClearSelection();
            if (!selection.SelectLayoutTarget(layout, part) || !selection.SelectedObject ||
                selection.SelectedObject.transform != part.transform)
                throw new InvalidOperationException("The authored resistor could not be selected.");
            log("PASS QA component selection bound " + part.name + " independently.");
            selection.ClearSelection();

            bool originalSpeech = owner.SpeakAnswers;
            var tool = CreateInstance<SparkAutoQAStudio>();
            try
            {
                tool.certification = true;
                tool.inputReplay = click;
                tool.Bind();
                owner.SetSpeakAnswers(true);
                tool.profile = new Profile { game = true, cinema = false, audio = true, rotate = false, sampleHz = 12f,
                    fps = 30, restoreTarget = true, targetName = part.name, targetLayout = layout.name,
                    targetKey = TargetKey(part, layout.transform) };
                if (guidedRun)
                {
                    tool.BeginGuided(GuidedSteps());
                    await tool.WaitUntilManualDecisionsFinish();
                    if (tool.report == null || tool.report.results.Count == 0)
                        throw new InvalidOperationException("Guided certification did not start. " + tool.status);
                    foreach (var row in tool.report.results) log($"QA {row.result} | {row.name} | {row.note}");
                    log("QA GUIDED | " + tool.folder);
                    if (!checkpointsUnchanged()) throw new InvalidOperationException("The player checkpoint changed.");
                    return;
                }
                if (personalityRun)
                {
                    tool.ConfigureTemporaryProfile(PersonalitySteps(), false);
                    tool.Begin();
                    await WaitFor(() => !tool.running, "complete grounded and airborne Joker library", 350f);
                    if (tool.report == null || tool.report.results.Count == 0)
                        throw new InvalidOperationException("Joker certification did not start. " + tool.status);
                    await tool.ValidateRecording();
                    foreach (var row in tool.report.results) log($"QA {row.result} | {row.name} | {row.note}");
                    AtomicWrite(Path.Combine(tool.ReportRoot, "Personality_Run.json"), JsonUtility.ToJson(new CertificationRuns { cinematic = tool.folder }, true));
                    log("QA PERSONALITY | " + tool.folder);
                    if (!checkpointsUnchanged()) throw new InvalidOperationException("The player checkpoint changed.");
                    return;
                }
                if (landingRegression)
                {
                    for (int repeat = 0; repeat < 2; repeat++)
                    {
                        tool.profile.steps.Add(S("Selected-object flight", Kind.PlayerCommand, View.Flight, 13, "spark fly to selected"));
                        tool.profile.steps.Add(S("Landing after observation", Kind.PlayerCommand, View.Full, 12, "spark land"));
                    }
                }
                else tool.profile.steps.AddRange(new[]
                {
                    S("Grounded idle", Kind.Observe, View.Full, 12),
                    S("Speech and return to idle", Kind.PlayerCommand, View.Face, 23, "teach me resistor"),
                    new Step { name = "Reject missing flight target", kind = Kind.PlayerCommand, view = View.Full,
                        seconds = 7, command = "spark fly to selected", expectMissingTarget = true },
                    new Step { name = "Recovery readback", kind = Kind.PlayerCommand, view = View.Full,
                        seconds = 8, command = "spark flight status", useNexusAsk = true, simulatedTouch = true },
                    S("Grounded takeoff", Kind.PlayerCommand, View.Full, 10, "spark take off"),
                    S("Airborne idle", Kind.Observe, View.Full, 30),
                    S("Landing", Kind.PlayerCommand, View.Full, 12, "spark land"),
                    S("Selected-object flight", Kind.PlayerCommand, View.Flight, 13, "spark fly to selected"),
                    S("Landing after observation", Kind.PlayerCommand, View.Full, 12, "spark land"),
                    S("Left native hand", Kind.PlayerCommand, View.Left, 17, "spark ability motion left"),
                    S("Right native hand", Kind.PlayerCommand, View.Right, 17, "spark ability motion right"),
                    S("Dual native hand", Kind.PlayerCommand, View.BothHands, 28, "spark ability motion dual"),
                });
                tool.Begin();
                await WaitFor(() => !tool.running, "primary player and rig sequence", 210f);
                var fullFolder = tool.folder;
                if (tool.report == null || tool.report.results.Count == 0)
                    throw new InvalidOperationException("QA sequence was blocked at startup. " + tool.status);
                await tool.ValidateRecording();
                var results = tool.report.results;
                foreach (var row in results) log($"QA {row.result} | {row.name} | {row.note}");
                log("QA PRIMARY | " + fullFolder);
                if (!checkpointsUnchanged() || selection.SelectedObject)
                    throw new InvalidOperationException("The isolated QA selection or saved checkpoint was not restored.");
                if (landingRegression)
                {
                    AtomicWrite(Path.Combine(tool.ReportRoot, "Landing_Continuity_Run.json"),
                        JsonUtility.ToJson(new CertificationRuns { player = fullFolder }, true));
                    return;
                }

                tool.profile = new Profile { game = false, cinema = true, audio = false, rotate = false, fps = 30 };
                tool.profile.quality = UnityEditor.Recorder.Encoder.CoreEncoderSettings.VideoEncodingQuality.High;
                tool.profile.steps.AddRange(new[]
                {
                    S("Cinematic orbit", Kind.Observe, View.Orbit, 12),
                    S("Left hand anatomy", Kind.Observe, View.Left, 4),
                    S("Right hand anatomy", Kind.Observe, View.Right, 4),
                    S("Shoulder connections", Kind.Observe, View.Shoulders, 4),
                    S("Facial animation", Kind.Observe, View.Face, 5),
                });
                tool.Begin();
                await WaitFor(() => !tool.running, "single cinematic recorder", 45f);
                await tool.ValidateRecording();
                log("QA CINEMATIC | " + tool.folder);
                AtomicWrite(Path.Combine(tool.ReportRoot, "Latest_Run.json"), JsonUtility.ToJson(new CertificationRuns
                {
                    player = fullFolder, cinematic = tool.folder
                }, true));
            }
            finally
            {
                tool.Finish("Certification fixture ended");
                owner.SetSpeakAnswers(originalSpeech);
                DestroyImmediate(tool);
            }
        }

        [Serializable] sealed class CertificationRuns { public string player, cinematic; }

        private async Task ValidateRecording()
        {
            var evidence = new RecordingEvidence { wallSeconds = captureElapsed };
            string output = Directory.GetFiles(folder, "*.mp4").SingleOrDefault();
            if (string.IsNullOrEmpty(output))
            {
                evidence.status = "No MP4 was recorded.";
                AtomicWrite(Path.Combine(folder, "Recording_Integrity.json"), JsonUtility.ToJson(evidence, true));
                return;
            }

            evidence.file = Path.GetFileName(output);
            evidence.bytes = new FileInfo(output).Length;
            var probe = new GameObject("Spark QA video playback probe") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var video = probe.AddComponent<VideoPlayer>();
                video.source = VideoSource.Url;
                video.url = output;
                video.playOnAwake = false;
                video.audioOutputMode = VideoAudioOutputMode.None;
                video.renderMode = VideoRenderMode.APIOnly;
                video.sendFrameReadyEvents = true;
                video.errorReceived += (_, message) => evidence.decoderMessage = message;
                video.frameReady += (_, frame) =>
                {
                    evidence.firstFrameDecoded |= frame >= 0 && frame < Math.Max(2d, video.frameRate);
                    evidence.lastFrameDecoded |= video.frameCount > 0 && frame >= (long)video.frameCount - 2;
                };
                video.Prepare();
                await WaitFor(() => video.isPrepared || evidence.decoderMessage != null, "Unity decoder preparation", 10f);
                if (!video.isPrepared) throw new InvalidOperationException(evidence.decoderMessage);
                evidence.clipSeconds = video.length;
                evidence.width = video.width;
                evidence.height = video.height;
                evidence.frames = video.frameCount;
                video.Play();
                await WaitFor(() => evidence.firstFrameDecoded, "first frame decoded", 8f);
                video.frame = Math.Max(0L, (long)video.frameCount - 2);
                await WaitFor(() => evidence.lastFrameDecoded, "last frame decoded", 8f);
                evidence.status = Math.Abs(evidence.clipSeconds - evidence.wallSeconds) <= Math.Max(1d, evidence.wallSeconds * .1)
                    ? "Decoded first and last frames. Duration within 10% or 1 second." : "Decoded both ends. Capture duration differs from wall time.";
            }
            catch (Exception error) { evidence.status = "Video integrity unverified. " + error.Message; }
            finally
            {
                UnityEngine.Object.Destroy(probe);
                AtomicWrite(Path.Combine(folder, "Recording_Integrity.json"), JsonUtility.ToJson(evidence, true));
            }
        }

        private static async Task WaitFor(Func<bool> predicate, string context, float seconds)
        {
            double end = EditorApplication.timeSinceStartup + seconds;
            while (!predicate())
            {
                if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup >= end)
                    throw new InvalidOperationException("Timed out waiting for " + context + ".");
                await Task.Delay(25);
            }
        }
    }
}
