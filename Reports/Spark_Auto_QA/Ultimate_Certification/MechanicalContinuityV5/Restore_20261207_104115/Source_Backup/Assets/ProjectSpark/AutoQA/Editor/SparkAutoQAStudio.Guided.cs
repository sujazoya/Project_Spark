using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ProjectSpark.FinalCharacter;
using ProjectSpark.SparkV5.Pro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProjectSpark.AutoQA.Editor
{
    public sealed partial class SparkAutoQAStudio
    {
        [Serializable]
        sealed class PlayerGate
        {
            public string request, command, stage, state, detail, target, run;
            public int level;
        }

        private static SparkAutoQAStudio activeGuided;
        private PlayerGate playerGate;
        private int requestedStage, comparisonIndex, cameraIndex;
        private string comparisonFolder;
        private bool guided, recordingApprovedStage;
        private string movieName;
        private bool runningShowcase;
        private int loggedPerformances;
        private StreamWriter guidedGeometry;
        private Report cachedComparison;

        private static Step[] PersonalitySteps() => new[]
        {
            S("Speech and return to idle", Kind.PlayerCommand, View.Face, 23, "teach me resistor"),
            S("Grounded Joker library after speech", Kind.JokerTour, View.Full, 130),
            S("Grounded takeoff", Kind.PlayerCommand, View.Full, 10, "spark take off"),
            S("Airborne Joker library", Kind.JokerTour, View.Full, 130),
            S("Landing", Kind.PlayerCommand, View.Full, 12, "spark land"),
        };

        private bool UpdateJokerTour(Step step, double now)
        {
            if (step.kind != Kind.JokerTour) return false;
            bool airborneStage = step.name.StartsWith("Airborne", StringComparison.Ordinal);
            if (!flight || flight.IsMoving || flight.IsFlying != airborneStage || flight.IsFlying && !flight.VisualPlume)
            {
                EndStep("Blocked", "The required grounded or airborne idle state was unavailable.");
                Next();
                return true;
            }
            if (!runningShowcase)
            {
                if (!rig.BeginShowcaseTour())
                {
                    EndStep("Blocked", "The original rig declined the Joker tour.");
                    Next();
                    return true;
                }
                runningShowcase = true;
                loggedPerformances = 0;
            }
            int completed = rig.ShowcaseTourCompleted;
            status = $"Joker library {completed}/{SparkFinalRig.ShowcaseLibrarySize} · {rig.ExpressiveIdleStatus}";
            if (completed != loggedPerformances)
            {
                loggedPerformances = completed;
                Event("joker_completion", $"{step.name}: {completed}/{SparkFinalRig.ShowcaseLibrarySize}");
                Persist();
            }
            if (completed != SparkFinalRig.ShowcaseLibrarySize && now - stepStart < step.seconds) return true;
            bool complete = completed == SparkFinalRig.ShowcaseLibrarySize;
            StopJokerTour();
            EndStep(complete ? "Passed" : "Timeout", $"{completed}/{SparkFinalRig.ShowcaseLibrarySize} actual runtime performances completed. Review visual timing and contact in the recording.");
            Next();
            return true;
        }

        private void StopJokerTour()
        {
            if (runningShowcase && rig) rig.EndShowcaseTour();
            runningShowcase = false;
        }

        private void SampleGuidedGeometry()
        {
            if (!guided || !recordingApprovedStage || !rig.nativeArms) return;
            if (guidedGeometry == null)
            {
                guidedGeometry = new StreamWriter(Path.Combine(folder, $"{LogicalStageIndex + 1:00}-native-geometry.csv"));
                guidedGeometry.WriteLine("Frame,Hand,LinkId,RootToPalmM,ConfiguredReachM,ShoulderExitDeg,LengthErrorM,GripGapM,NativeContact,ClearanceBlocked,SelfContacts,OtherArmContacts,WorldX,WorldY,WorldZ,SampleFrame,SampleDtSeconds,WristOrdinal,Continuing,TurnDeg,SwingDeg,TwistDeg,TopologyChanged,Candidate,HistorySwingDeg,HistoryLinks,RotationX,RotationY,RotationZ,RotationW,SampleValid,InspectionBridge,InspectionReturning,InspectionRejectedFrames,InspectionTargetGapM,InspectionWristGapDeg,InspectionVisualReady,ExpectedExposedLengthM,ExposedLengthErrorM,InsertedLengthM,FeedLengthM,RigidLocalScaleDelta,V6Enabled,V6PlanState,V6Attempts,V6SolveMs,V6ValidatedSwingDeg,V6StallSeconds,V6RejectedConsecutive,V6Stalled");
            }
            WriteArm(rig.left, true);
            WriteArm(rig.right, false);

            void WriteArm(SparkFinalRig.Arm arm, bool left)
            {
                if ((!rig.NativeOwnsArm(left) && !arm.inspectionBridge) || arm.solver == null) return;
                if(!arm.sampleValid && !arm.inspectionBridge) return;
                var points = arm.solver.Best;
                var shoulder = rig.VisibleShoulder(arm);
                float reach = Vector3.Distance(shoulder, arm.hand.position);
                float pitch = arm.pitch * Mathf.Abs(rig.visualRoot.lossyScale.x);
                float exit = arm.hasAuthoredSocket ? Vector3.Angle(rig.body.TransformDirection(arm.socketDirection), points[1] - points[0]) : -1f;
                for (int link = 0; link < arm.activeLinks; link++)
                {
                    var visual = arm.links[link];
                    if (!visual) continue;
                    int segment = arm.activeLinks - 1 - link;
                    float actualExposed=Vector3.Distance(points[segment],points[segment+1]);
                    // Legacy LengthErrorM remains the raw deviation from full pitch.
                    // A short exposed span is intentional only for the proximal feed.
                    float lengthError=Mathf.Abs(actualExposed-pitch);
                    float expectedExposed=segment==0 && arm.inspectionBridge?arm.solver.FirstExposedLength:pitch;
                    float exposedError=Mathf.Abs(actualExposed-expectedExposed);
                    float inserted=Mathf.Max(0f,pitch-expectedExposed);
                    // BuildArm stores the authored child mesh scale, not the pivot scale.
                    var authoredMesh=visual.GetComponentInChildren<MeshFilter>(true);
                    float scaleDelta=authoredMesh && arm.linkRestScales!=null && link<arm.linkRestScales.Length?
                        Vector3.Distance(authoredMesh.transform.localScale,arm.linkRestScales[link]):-1f;
                    bool contact = left ? rig.nativeArms.LeftContactConfirmed : rig.nativeArms.RightContactConfirmed;
                    bool continuing = arm.sampleValid && arm.linkContinued != null && link < arm.linkContinued.Length && arm.linkContinued[link];
                    float turn = continuing ? arm.linkTurns[link] : -1f;
                    float swing = continuing ? arm.linkSwings[link] : -1f;
                    float twist = continuing ? arm.linkTwists[link] : -1f;
                    var q = visual.rotation;
                    guidedGeometry.WriteLine(FormattableString.Invariant($"{Time.frameCount},{arm.side},{visual.GetInstanceID()},{reach:F6},{rig.nativeArms.MaximumReach:F6},{exit:F2},{lengthError:F6},{arm.gripError:F6},{contact},{arm.clearanceBlocked},{arm.latestSolve.selfContacts},{arm.latestSolve.otherArmContacts},{visual.position.x:F6},{visual.position.y:F6},{visual.position.z:F6},{arm.sampleFrame},{arm.sampleDeltaSeconds:F6},{link},{continuing},{turn:F3},{swing:F3},{twist:F3},{arm.topologyChangedThisSample},{arm.latestSolve.selectedCandidate},{arm.latestSolve.historySwingDegrees:F3},{arm.latestSolve.historyLinks},{q.x:F6},{q.y:F6},{q.z:F6},{q.w:F6},{arm.sampleValid},{arm.inspectionBridge},{arm.inspectionReturning},{arm.inspectionRejectedFrames},{arm.inspectionTargetGap:F6},{arm.inspectionWristGap:F3},{rig.InspectionPoseReady(left,rig.nativeArms.ContactTolerance)},{expectedExposed:F6},{exposedError:F6},{inserted:F6},{arm.solver.FeedLength:F6},{scaleDelta:F6},{rig.V6InspectionActive},{arm.solver.PredictiveState},{arm.solver.PredictiveAttempts},{arm.solver.PredictiveMilliseconds:F3},{arm.solver.PredictiveSwing:F3},{arm.v6StallSeconds:F3},{arm.v6RejectedConsecutive},{arm.v6Stalled}"));
                }
            }
        }

        private static Step[] GuidedSteps() => new[]
        {
            S("Left native hand", Kind.PlayerCommand, View.Left, 75, "spark ability motion left"),
            S("Right native hand", Kind.PlayerCommand, View.Right, 75, "spark ability motion right"),
            S("Dual native hand", Kind.PlayerCommand, View.BothHands, 145, "spark ability motion dual"),
            S("Reviewed Level 21 wiring", Kind.PlayerCommand, View.Extended, 300, "draw current level"),
        };

        private bool GuidedActionSettled(Step step)
        {
            if (!guided || playerGate?.state != "Player confirmed" || !rig.nativeArms.AreOriginalArmsResting) return false;
            if (step.command == "draw current level")
                return Workflow() == "Succeeded" && hub && !hub.IsExecuting;
            string outcome = Field(abilities, "motionLast") as string;
            return !string.Equals(motionOnDispatch, outcome, StringComparison.Ordinal) &&
                (outcome?.StartsWith("VERIFIED POSE:", StringComparison.Ordinal) == true ||
                 outcome?.StartsWith("NOT VERIFIED:", StringComparison.Ordinal) == true);
        }

        private bool HandleGuidedGate(Step step, double now)
        {
            if (!guided || step.kind != Kind.PlayerCommand || WorkflowObject() is not SparkNexusWorkflow workflow)
                return false;
            string request = workflow.RequestId.ToString();
            if (request == workflowBefore || workflow.RequestId == Guid.Empty) return false;
            if (request == expiredRequest)
            {
                status = "The expired request cannot be used. Return to Edit Mode and recover the saved checkpoint.";
                return true;
            }
            string expected = step.command switch
            {
                "spark ability motion left" => "omega.motion_left",
                "spark ability motion right" => "omega.motion_right",
                "spark ability motion dual" => "omega.motion_dual",
                "draw current level" => "wire.draw",
                _ => null
            };
            if (expected == null || workflow.LastCommandId != expected) return false;

            if (workflow.Stage == NexusStage.AwaitingApproval)
            {
                status = "Awaiting your decision in Spark Live. Select Confirm or Back in Game View.";
                if (playerGate?.request != request)
                {
                    playerGate = new PlayerGate { request = request, command = expected, stage = step.name,
                        detail = workflow.Detail, target = executive.ActiveSelectionController.SelectedObject?.name,
                        level = report.level, run = folder, state = "Awaiting player confirmation" };
                    current.result = playerGate.state;
                    RecordGuideGate(status);
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{LogicalStageIndex + 1:00}-player-confirmation.png"));
                    FocusGameView();
                    RecordConfirmationInput();
                }
                return true;
            }

            if (playerGate?.request != request || playerGate.state != "Awaiting player confirmation") return false;
            playerGate.state = workflow.Stage == NexusStage.Cancelled ? "Declined by player" :
                workflow.Stage is NexusStage.Failed or NexusStage.TimedOut ? "Rejected during revalidation" : "Player confirmed";
            current.result = "Running";
            RecordGuideGate(workflow.Detail);
            stepStart = now;
            if (playerGate.state == "Player confirmed")
            {
                recordingApprovedStage = true;
                movieName = $"{LogicalStageIndex + 1:00}-native-motion";
                try { StartRecording(); }
                catch (Exception error)
                {
                    ReleaseCapture();
                    recordingState = "Capture unavailable: " + error.Message;
                    Event("guided_capture_error", recordingState);
                }
            }
            return false;
        }

        private void RecordGuideGate(string detail)
        {
            playerGate.detail = detail;
            report.status = playerGate.state;
            string json = JsonUtility.ToJson(playerGate, true);
            AtomicWrite(Path.Combine(folder, $"{LogicalStageIndex + 1:00}-player-decision.json"), json);
            AtomicWrite(Path.Combine(ReportRoot, "Guided_Player_Gate.json"), json);
            Event("guided_player_gate", $"{playerGate.request} {playerGate.state} | {detail}");
            Persist();
        }

        private void RecordConfirmationInput()
        {
            if (Field(Field(panel, "nexus"), "approve") is not Button confirm || !confirm.isActiveAndEnabled) return;
            var system = EventSystem.current;
            if (!system) return;
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)confirm.transform;
            var canvas = confirm.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            var hits = new System.Collections.Generic.List<RaycastResult>();
            system.RaycastAll(new PointerEventData(system) { position = point }, hits);
            var top = hits.Count == 0 ? null : hits[0].gameObject;
            bool targetHit = top && top.transform.IsChildOf(rect);
            int virtualPointers = InputSystem.devices.Count(device => !device.native && device is Pointer);
            Event("guided_input_handoff", $"Confirm interactable={confirm.IsInteractable()}, raycast={targetHit}, top={top?.name}, virtual pointers={virtualPointers}");
            Persist();
        }

        private static void FocusGameView()
        {
            var type = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (type != null) EditorWindow.GetWindow(type).Focus();
        }

        private View GuidedFrame(Step step, double now)
        {
            if (!guided || !recordingApprovedStage || !autoFrame) return step.view;
            if (now - stepStart < 1.4) return step.view;
            if (rig.NativeOwnsArm(true) != rig.NativeOwnsArm(false))
            {
                bool left = rig.NativeOwnsArm(true);
                return ((int)((now - stepStart) / 2.2) % 2) == 0 ? (left ? View.Left : View.Right) : View.Extended;
            }
            return View.BothHands;
        }

        private void DrawGuidedControls()
        {
            if (activeGuided && activeGuided != this && activeGuided.running)
            {
                EditorGUILayout.HelpBox(activeGuided.status, MessageType.Info);
                if (GUILayout.Button("Open running certification")) activeGuided.Show();
                return;
            }
            if (running)
            {
                if (guided && playerGate?.state == "Awaiting player confirmation" && GUILayout.Button("Show native confirmation"))
                    FocusGameView();
                return;
            }
            var choices = GuidedSteps();
            requestedStage = EditorGUILayout.Popup("Native test", requestedStage, choices.Select(step => step.name).ToArray());
            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
            {
                if (GUILayout.Button("Run complete native certification")) BeginGuided(choices);
                if (GUILayout.Button("Run selected native test")) BeginGuided(new[] { choices[requestedStage] });
                if (GUILayout.Button("Record Joker library showcase"))
                {
                    ConfigureTemporaryProfile(PersonalitySteps(), false);
                    Begin();
                }
                cameraIndex = EditorGUILayout.Popup("Cinematic camera", cameraIndex, Enum.GetNames(typeof(View)));
                if (GUILayout.Button("Record selected camera"))
                {
                    ConfigureTemporaryProfile(new[] { S("Camera observation", Kind.Observe, (View)cameraIndex, 15f) }, false);
                    Begin();
                }
            }
        }

        private void DrawGuidedReports()
        {
            if (running || string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
            foreach (var clip in Directory.GetFiles(folder, "*.mp4"))
                if (GUILayout.Button("Play " + Path.GetFileName(clip))) EditorUtility.OpenWithDefaultApp(clip);
            foreach (string name in new[] { "Report.md", "telemetry.csv", "events.csv", "Progress_Checkpoint.json" })
            {
                string path = Path.Combine(folder, name);
                if (File.Exists(path) && GUILayout.Button("Open " + name)) EditorUtility.OpenWithDefaultApp(path);
            }
            var older = Directory.GetDirectories(ReportRoot).Where(path => path != folder && File.Exists(Path.Combine(path, "report.json")))
                .OrderByDescending(path => path, StringComparer.Ordinal).Take(20).ToArray();
            if (older.Length == 0 || report == null) return;
            comparisonIndex = EditorGUILayout.Popup("Compare run", Mathf.Clamp(comparisonIndex, 0, older.Length - 1),
                older.Select(Path.GetFileName).ToArray());
            if (GUILayout.Button("Show stage comparison"))
            {
                comparisonFolder = older[comparisonIndex];
                try { cachedComparison = JsonUtility.FromJson<Report>(File.ReadAllText(Path.Combine(comparisonFolder, "report.json"))); }
                catch (Exception exception) { cachedComparison = null; status = "Cannot load the comparison. " + exception.Message; }
            }
            if (cachedComparison?.results == null) return;
            EditorGUILayout.LabelField("Comparison run", Path.GetFileName(comparisonFolder));
            foreach (var row in report.results)
            {
                var previous = cachedComparison.results.FirstOrDefault(item => item.name == row.name);
                if (previous != null)
                    EditorGUILayout.LabelField(row.name, $"{previous.result} → {row.result} | link peak {Mathf.Max(previous.maxLeftJointChange, previous.maxRightJointChange):F1}° → {Mathf.Max(row.maxLeftJointChange, row.maxRightJointChange):F1}°");
            }
        }

        private void ConfigureTemporaryProfile(Step[] steps, bool guidedMode)
        {
            Bind();
            guided = guidedMode;
            observeOnly = false;
            retrySteps = null;
            certification = true;
            profile = new Profile { cinema = true, game = false, rotate = false, fps = 30, sampleHz = 20, guided = guidedMode,
                steps = steps.ToList(), restoreTarget = profile.restoreTarget, targetName = profile.targetName,
                targetKey = profile.targetKey, targetLayout = profile.targetLayout,
                quality = UnityEditor.Recorder.Encoder.CoreEncoderSettings.VideoEncodingQuality.High };
        }

        private void BeginGuided(Step[] steps)
        {
            ConfigureTemporaryProfile(steps, true);
            if (executive?.ActiveLevelManager?.ActiveLevel?.LevelNumber != 21)
            {
                status = "Load Level 21 in Play Mode before starting native certification.";
                return;
            }
            activeGuided = this;
            Begin();
        }

        private async Task WaitUntilManualDecisionsFinish()
        {
            while (EditorApplication.isPlaying && (running || Busy() || hub && hub.IsExecuting)) await Task.Delay(100);
        }
    }
}
