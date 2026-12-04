using System.Collections;
using UnityEngine;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.Gameplay;

namespace ProjectSpark.FinalCharacter
{
    [DisallowMultipleComponent]
    public sealed class SparkFinalAnimationLab : MonoBehaviour
    {
        public SparkFinalRig rig;
        public SparkFinalContactFixture leftContact, rightContact;
        public SwitchLeverController isolatedLever;
        public Camera observationCamera;
        public Transform fullView, leftView, rightView, faceView;
        public bool showControls = true;
        [HideInInspector] public int presentationRevision;

        public string Status { get; private set; } = "Ready";
        public bool Running => sequence != null;
        public bool Paused { get; private set; }
        public bool ShowcaseCompleted { get; private set; }
        public bool LeverVerified { get; private set; }
        public bool LeverRunning => leverSequence != null;
        private Coroutine sequence;
        private Coroutine leverSequence;
        private bool greetingOwned;
        private Transform cameraTarget;
        private int nextView;
        private static readonly string[] Views = { "Full", "Left hand", "Right hand", "Face" };

        private void Awake() => View(0, true);
        private void OnDisable() => Stop();

        public void View(int index, bool immediate = false)
        {
            nextView = index;
            cameraTarget = index switch { 1 => leftView, 2 => rightView, 3 => faceView, _ => fullView };
            if (observationCamera) observationCamera.fieldOfView = index switch { 1 or 2 => 37f, 3 => 35f, _ => 37f };
            if (immediate && cameraTarget && observationCamera)
                observationCamera.transform.SetPositionAndRotation(cameraTarget.position, cameraTarget.rotation);
        }

        private void LateUpdate()
        {
            if (!observationCamera || !cameraTarget) return;
            float blend = 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime);
            var cameraTransform = observationCamera.transform;
            cameraTransform.SetPositionAndRotation(Vector3.Lerp(cameraTransform.position, cameraTarget.position, blend),
                Quaternion.Slerp(cameraTransform.rotation, cameraTarget.rotation, blend));
        }

        public bool Play()
        {
            if (!rig || !rig.character || rig.character.WarningActive || Running || LeverRunning ||
                leftContact && leftContact.Running || rightContact && rightContact.Running ||
                rig.NativeOwnsArm(false) || rig.NativeOwnsArm(true)) return false;
            ShowcaseCompleted = false;
            LeverVerified = false;
            sequence = StartCoroutine(Showcase());
            return true;
        }

        public void SetPaused(bool value)
        {
            Paused = value;
            if (leftContact) leftContact.Paused = value;
            if (rightContact) rightContact.Paused = value;
        }

        public void Stop()
        {
            if (sequence != null) StopCoroutine(sequence);
            sequence = null;
            if (leverSequence != null) StopCoroutine(leverSequence);
            leverSequence = null;
            if (leftContact) leftContact.Cancel();
            if (rightContact) rightContact.Cancel();
            SetPaused(false);
            if (rig)
            {
                if (greetingOwned && rig.character && !rig.NativeOwnsArm(false) && !rig.NativeOwnsArm(true))
                    rig.character.ClearGesture();
                rig.ResetManual();
                if (rig.face) rig.face.preview = false;
            }
            greetingOwned = false;
            if (!ShowcaseCompleted) Status = "Ready";
        }

        public bool StartContact(bool left)
        {
            if (Running || LeverRunning || !rig) return false;
            var fixture = left ? leftContact : rightContact;
            if (!fixture || !fixture.Begin()) return false;
            Status = left ? "Left hand contact fixture" : "Right hand contact fixture";
            View(left ? 1 : 2);
            return true;
        }

        public bool StartDualContact()
        {
            if (Running || LeverRunning || !leftContact || !rightContact || leftContact.left == rightContact.left ||
                leftContact.item == rightContact.item || leftContact.Running || rightContact.Running) return false;
            if (!leftContact.Begin()) return false;
            if (!rightContact.Begin())
            {
                leftContact.Cancel();
                return false;
            }
            View(0);
            Status = "Both original hands operating separate isolated contact fixtures";
            return true;
        }

        public bool TestLever()
        {
            if (Running || LeverRunning || leftContact && leftContact.Running || rightContact && rightContact.Running ||
                !CanOperateLever() || !isolatedLever.TryGetPressPoint(out var point)) return false;
            LeverVerified = false;
            leverSequence = StartCoroutine(OperateLever(point));
            return true;
        }

        private bool CanOperateLever() => rig && rig.character && !rig.character.WarningActive &&
            !rig.NativeOwnsArm(false) && isolatedLever && isolatedLever.Switch && isolatedLever.LeverTransform &&
            isolatedLever.transform.IsChildOf(transform);

        private IEnumerator OperateLever(Vector3 localContact)
        {
            View(2);
            Status = "Approaching the isolated Project Spark switch";
            var arm = rig.right;
            var restRotation = arm.hand.rotation;
            var initialState = isolatedLever.Switch.State;
            var initialRotation = isolatedLever.LeverTransform.localRotation;
            rig.PreviewPose(false, SparkFinalRig.HandPose.Press);
            yield return Wait(.3f);
            bool reached = false;
            float gap = float.PositiveInfinity;
            for (int phase = 0; phase < 2 && CanOperateLever(); phase++)
            {
                float budget = 9f, stable = 0f;
                reached = false;
                while (budget > 0f && CanOperateLever())
                {
                    if (!Paused)
                    {
                        Vector3 target = isolatedLever.LeverTransform.TransformPoint(localContact) +
                            rig.visualRoot.up * (phase == 0 ? arm.pitch * .7f : 0f);
                        var indexOffset = arm.hand.InverseTransformPoint(arm.indexTip.position);
                        rig.SetManualTarget(false, target - restRotation * Vector3.Scale(indexOffset, arm.hand.lossyScale), restRotation);
                        gap = Vector3.Distance(arm.indexTip.position, target);
                        stable = !arm.clearanceBlocked && !arm.capacityExceeded && gap <= .006f ?
                            stable + Time.unscaledDeltaTime : 0f;
                        if (stable > .14f) { reached = true; break; }
                        budget -= Time.unscaledDeltaTime;
                    }
                    yield return null;
                }
                if (!reached) break;
            }
            if (reached && CanOperateLever())
            {
                isolatedLever.Activate();
                yield return Wait(.55f);
                LeverVerified = CanOperateLever() && isolatedLever.Switch.State != initialState &&
                    Quaternion.Angle(initialRotation, isolatedLever.LeverTransform.localRotation) > 2f;
            }
            arm.manual = false;
            leverSequence = null;
            Status = LeverVerified ? $"Unpowered native switch toggled after verified index contact ({gap * 1000f:F1} mm)." :
                $"Switch operation stopped before verification. Finger gap {gap * 1000f:F1} mm.";
        }

        private IEnumerator Wait(float duration)
        {
            while (duration > 0f)
            {
                if (!Paused) duration -= Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private IEnumerator Showcase()
        {
            View(0);
            Status = "Idle";
            yield return Wait(.8f);
            Status = "Greeting";
            if (rig.character && !rig.character.WarningActive && !rig.NativeOwnsArm(false) && !rig.NativeOwnsArm(true))
            {
                rig.character.PlayGesture(SparkGesture.Wave, 1.2f);
                greetingOwned = true;
                yield return Wait(1.25f);
                greetingOwned = false;
            }
            foreach (bool left in new[] { true, false })
            {
                if (!rig || !rig.character || rig.character.WarningActive || rig.NativeOwnsArm(left))
                {
                    Stop();
                    Status = "Interrupted by native ownership or warning";
                    yield break;
                }
                Status = left ? "Left hand gesture and flexible reach" : "Right hand gesture and flexible reach";
                var arm = rig.GetArm(left);
                View(left ? 1 : 2);
                Vector3 root = arm.shoulder.position;
                Vector3 rest = rig.visualRoot.TransformPoint(arm.restWristLocal);
                Vector3 reach = (rest - root).normalized;
                Quaternion wrist = arm.wristDriver.rotation * arm.wristOffset;
                rig.SetManualTarget(left, rest, wrist);
                rig.PreviewPose(left, SparkFinalRig.HandPose.Present);
                yield return Wait(.85f);
                float pitch = arm.pitch * Mathf.Abs(rig.visualRoot.lossyScale.x);
                rig.SetManualTarget(left, rest + reach * pitch * 2f + rig.visualRoot.forward * pitch, wrist);
                rig.PreviewPose(left, SparkFinalRig.HandPose.Open);
                yield return Wait(1.2f);
                rig.SetManualTarget(left, rest + reach * pitch * 3f, Quaternion.AngleAxis(25f, reach) * wrist);
                rig.PreviewPose(left, SparkFinalRig.HandPose.Pinch);
                yield return Wait(1.2f);
                rig.SetManualTarget(left, rest, wrist);
                rig.PreviewPose(left, SparkFinalRig.HandPose.Relaxed);
                yield return Wait(1.1f);
                arm.manual = false;
            }
            foreach (var fixture in new[] { leftContact, rightContact })
            {
                if (!fixture) continue;
                Status = fixture.left ? "Left hand pickup and placement" : "Right hand pickup and placement";
                View(fixture.left ? 1 : 2);
                while (Paused) yield return null;
                if (!fixture.Begin()) continue;
                while (fixture.Running) yield return null;
                Status = fixture.Result;
                yield return Wait(.8f);
            }
            if (CanOperateLever() && isolatedLever.TryGetPressPoint(out var point))
            {
                LeverVerified = false;
                yield return OperateLever(point);
                yield return Wait(.8f);
            }
            if (rig.face)
            {
                View(3);
                Status = "Isolated face and viseme preview";
                rig.face.preview = true;
                foreach (var expression in new[] { SparkState.Listening, SparkState.Thinking, SparkState.Diagnosing, SparkState.Speaking })
                {
                    rig.face.previewState = expression;
                    if (expression == SparkState.Speaking)
                    {
                        rig.face.previewViseme = true;
                        foreach (var shape in new[] { SparkMouth.MBP, SparkMouth.Ah, SparkMouth.Oo, SparkMouth.Ee })
                        {
                            rig.face.mouthShape = shape;
                            yield return Wait(.35f);
                        }
                        rig.face.previewViseme = false;
                    }
                    else yield return Wait(.8f);
                }
            }
            ShowcaseCompleted = true;
            sequence = null;
            Stop();
            View(0);
            bool verifiedContact = leftContact && rightContact &&
                leftContact.State == SparkFinalContactFixture.Phase.Complete && rightContact.State == SparkFinalContactFixture.Phase.Complete;
            Status = verifiedContact && LeverVerified ? "Showcase ended. Both grips and the unpowered switch passed." :
                "Showcase ended. Inspect individual fixture results.";
        }

        private void OnGUI()
        {
            if (!showControls) return;
            GUILayout.BeginArea(new Rect(16, 16, 370, 260), GUI.skin.box);
            GUILayout.Label("Spark Animation Laboratory");
            GUILayout.Label(Status);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < Views.Length; i++)
                if (GUILayout.Toggle(nextView == i, Views[i], GUI.skin.button) && nextView != i) View(i);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Run showcase")) Play();
            if (GUILayout.Button(Paused ? "Resume" : "Pause")) SetPaused(!Paused);
            if (GUILayout.Button("Reset")) Stop();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Test left contact")) StartContact(true);
            if (GUILayout.Button("Test right contact")) StartContact(false);
            GUILayout.EndHorizontal();
            if (isolatedLever && GUILayout.Button("Test native switch")) TestLever();
            if (GUILayout.Button("Test both hands simultaneously")) StartDualContact();
            if (leftContact) GUILayout.Label($"Left {leftContact.State} · {leftContact.Result}");
            if (rightContact) GUILayout.Label($"Right {rightContact.State} · {rightContact.Result}");
            GUILayout.EndArea();
        }

    }
}
