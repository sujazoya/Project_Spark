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
        public bool SharedRunning => sharedSequence != null;
        public bool SharedBothHolding { get; private set; }
        public bool SharedPassed { get; private set; }
        public Transform SharedItem => sharedItem ? sharedItem.transform : null;
        private Coroutine sequence;
        private Coroutine leverSequence;
        private Coroutine sharedSequence;
        private Rigidbody sharedItem;
        private SparkSmartMove sharedMotion;
        private Transform sharedFocus, priorSharedFocus;
        private GameObject sharedStation;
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
            if (!rig || !rig.character || rig.character.WarningActive || Running || LeverRunning || SharedRunning ||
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
            if (SharedRunning)
            {
                StopCoroutine(sharedSequence);
                FinishShared(false, "Shared transfer cancelled");
            }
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
            if (Running || LeverRunning || SharedRunning || !rig) return false;
            var fixture = left ? leftContact : rightContact;
            if (!fixture || !fixture.Begin()) return false;
            Status = left ? "Left hand contact fixture" : "Right hand contact fixture";
            View(left ? 1 : 2);
            return true;
        }

        public bool StartDualContact()
        {
            if (Running || LeverRunning || SharedRunning || !leftContact || !rightContact || leftContact.left == rightContact.left ||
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

        public bool StartSharedContact()
        {
            if (Running || LeverRunning || SharedRunning || !rig || !rig.character || rig.manualPreview || rig.character.WarningActive ||
                rig.NativeOwnsArm(true) || rig.NativeOwnsArm(false) || !leftContact || !rightContact ||
                leftContact.Running || rightContact.Running || !leftContact.item || !rightContact.item) return false;

            if (sharedStation) Destroy(sharedStation);
            SharedPassed = SharedBothHolding = false;
            Vector3 up = rig.visualRoot.up;
            Vector3 front = rig.face.display.transform.forward;
            Vector3 left = leftContact.item.position + up * .105f + front * .055f;
            Vector3 right = rightContact.item.position + up * .105f + front * .055f;
            sharedStation = new GameObject("Shared contact station");
            sharedStation.transform.SetParent(transform, false);
            var module = new GameObject("Shared insulated training module");
            module.transform.SetParent(sharedStation.transform, false);
            module.transform.SetPositionAndRotation((left + right) * .5f, Quaternion.LookRotation(front, up));
            float span = Vector3.Distance(left, right);
            var barBounds = new Vector3(span, .035f, .065f);
            module.AddComponent<BoxCollider>().size = barBounds;
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = "Insulated crossbar";
            bar.transform.SetParent(module.transform, false);
            bar.transform.localScale = barBounds;
            Destroy(bar.GetComponent<Collider>());
            bar.GetComponent<Renderer>().sharedMaterial = leftContact.item.GetComponent<Renderer>().sharedMaterial;
            foreach (float side in new[] { -.042f, .042f })
            {
                var foot = GameObject.CreatePrimitive(PrimitiveType.Cube);
                foot.name = "Docking foot";
                foot.transform.SetParent(module.transform, false);
                foot.transform.localPosition = new Vector3(side, -.025f, 0f);
                foot.transform.localScale = new Vector3(.028f, .014f, .048f);
                foot.GetComponent<Renderer>().sharedMaterial = bar.GetComponent<Renderer>().sharedMaterial;
            }
            sharedItem = module.AddComponent<Rigidbody>();
            sharedItem.isKinematic = true;
            sharedItem.useGravity = false;
            sharedItem.interpolation = RigidbodyInterpolation.Interpolate;
            sharedMotion = module.AddComponent<SparkSmartMove>();
            var handles = new[] { AddHandle(leftContact.item.transform, left), AddHandle(rightContact.item.transform, right) };
            Vector3 landing = sharedItem.position + front * .23f + up * .045f;
            AddStand("Pickup support", sharedItem.position);
            AddStand("Placement support", landing);
            if (!sharedMotion.TryAcquireHandMotion(this))
            {
                Destroy(sharedStation);
                return false;
            }
            View(0);
            priorSharedFocus = rig.character.FocusTarget;
            sharedFocus = module.transform;
            rig.character.FocusOn(sharedFocus);
            sharedSequence = StartCoroutine(TransferShared(handles, landing));
            return true;

            Collider AddHandle(Transform authored, Vector3 position)
            {
                var handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
                handle.name = "Original-hand grip surface";
                handle.transform.SetPositionAndRotation(position, authored.rotation);
                handle.transform.localScale = authored.lossyScale;
                handle.transform.SetParent(module.transform, true);
                handle.GetComponent<Renderer>().sharedMaterial = authored.GetComponent<Renderer>().sharedMaterial;
                return handle.GetComponent<Collider>();
            }

            void AddStand(string name, Vector3 position)
            {
                const float height = .07f;
                var stand = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stand.name = name;
                stand.transform.SetParent(sharedStation.transform, false);
                stand.transform.SetPositionAndRotation(position - up * (.034f + height * .5f), module.transform.rotation);
                stand.transform.localScale = new Vector3(.15f, height, .12f);
                stand.GetComponent<Renderer>().sharedMaterial = transform.Find("Right loading stand") is Transform loading &&
                    loading.TryGetComponent(out Renderer surface)
                    ? surface.sharedMaterial : bar.GetComponent<Renderer>().sharedMaterial;
            }
        }

        private IEnumerator TransferShared(Collider[] handles, Vector3 destination)
        {
            var arms = new[] { rig.left, rig.right };
            Vector3 up = rig.visualRoot.up;
            Vector3 start = sharedItem.position;
            Quaternion startRotation = sharedItem.rotation;
            var rotations = new[] { arms[0].hand.rotation, arms[1].hand.rotation };
            var wristPositions = new Vector3[2];
            var wristRotations = new Quaternion[2];
            Quaternion endRotation = Quaternion.AngleAxis(12f, up) * startRotation;
            const float fitTolerance = .011f;
            float stable = 0f, elapsed = 0f;
            float physicsStep = -1f;
            int stage = 0, carryLeg = 0;
            var waypoints = new[] { start + up * .08f, destination + up * .08f, destination };
            rig.PreviewPose(true, SparkFinalRig.HandPose.Open);
            rig.PreviewPose(false, SparkFinalRig.HandPose.Open);
            yield return Wait(.22f);
            while (sharedItem && rig && rig.character && !rig.character.WarningActive &&
                   !rig.NativeOwnsArm(true) && !rig.NativeOwnsArm(false))
            {
                yield return null;
                if (Paused) continue;
                float step = Mathf.Min(Time.unscaledDeltaTime, .05f);
                elapsed += step;
                if (elapsed > (stage == 3 ? 22f : 12f))
                {
                    FinishShared(false, $"Shared transfer timed out at {Status}, leg {carryLeg + 1}, " +
                        $"module {sharedItem.position:F3}. {ContactDetails(0)}; {ContactDetails(1)}");
                    yield break;
                }
                for (int i = 0; i < arms.Length; i++)
                {
                    var arm = arms[i];
                    Vector3 offset = Quaternion.Inverse(arm.hand.rotation) * (Mid(arm) - arm.hand.position);
                    Vector3 goal = handles[i].bounds.center;
                    Quaternion wrist = rotations[i];
                    if (stage is 0 or 5) goal += up * .07f;
                    if (stage == 4 && i == 0) goal += up * .06f;
                    if (stage >= 3) wrist = sharedItem.rotation * Quaternion.Inverse(startRotation) * wrist;
                    // In custody, maintain each hand's actual contact frame on the single rigidbody.
                    if (stage == 3 || stage == 4 && i == 1)
                        rig.SetManualTarget(i == 0, sharedItem.position + sharedItem.rotation * wristPositions[i],
                            sharedItem.rotation * wristRotations[i]);
                    else rig.SetManualTarget(i == 0, goal - wrist * offset, wrist);
                    if (stage is 2 or 3 || stage == 4 && i == 1)
                        SparkFinalSurfaceGrip.FitManual(arm, handles[i], step: .02f, surfaceClearance: .003f);
                }

                bool bothAligned = InPlace(0) && InPlace(1);
                bool leftContact = stage >= 2 && SparkFinalSurfaceGrip.Measure(arms[0], handles[0], fitTolerance).valid;
                bool rightContact = stage >= 2 && SparkFinalSurfaceGrip.Measure(arms[1], handles[1], fitTolerance).valid;
                SharedBothHolding = stage is 2 or 3 && leftContact && rightContact;
                switch (stage)
                {
                    case 0:
                        Status = "Preparing both grips";
                        if (InPlace(0, .07f) && InPlace(1, .07f)) Next();
                        break;
                    case 1:
                        Status = "Aligning both hands to one module";
                        if (bothAligned)
                        {
                            rig.PreviewPose(true, SparkFinalRig.HandPose.Pinch);
                            rig.PreviewPose(false, SparkFinalRig.HandPose.Pinch);
                            Next();
                        }
                        break;
                    case 2:
                        Status = "Verifying both opposing grips";
                        stable = SharedBothHolding && bothAligned ? stable + step : 0f;
                        if (stable > .18f)
                        {
                            Quaternion inverse = Quaternion.Inverse(sharedItem.rotation);
                            for (int i = 0; i < arms.Length; i++)
                            {
                                wristPositions[i] = inverse * (arms[i].hand.position - sharedItem.position);
                                wristRotations[i] = inverse * arms[i].hand.rotation;
                                foreach (var joint in arms[i].joints)
                                {
                                    if (joint.limit <= 0f) continue;
                                    Quaternion opened = joint.ManualRotation(0f);
                                    joint.manualCurl = Mathf.Clamp01(Quaternion.Angle(opened, joint.visual.localRotation) / joint.limit);
                                }
                            }
                            Next();
                        }
                        break;
                    case 3:
                        Status = "Both hands moving and rotating one module";
                        if (!SharedBothHolding || arms[0].clearanceBlocked || arms[1].clearanceBlocked ||
                            physicsStep == Time.fixedTime) break;
                        physicsStep = Time.fixedTime;
                        Vector3 waypoint = waypoints[carryLeg];
                        Quaternion waypointRotation = carryLeg == 0 ? startRotation : endRotation;
                        Vector3 next = Vector3.MoveTowards(sharedItem.position, waypoint, .045f * Time.fixedDeltaTime);
                        Quaternion turn = Quaternion.RotateTowards(sharedItem.rotation, waypointRotation, 5f * Time.fixedDeltaTime);
                        if (!sharedMotion.MoveWithHand(this, next, turn, null, out var obstruction))
                        {
                            FinishShared(false, $"Shared transfer blocked by {(obstruction ? obstruction.name : "native movement")} " +
                                $"on leg {carryLeg + 1} at {sharedItem.position:F3}");
                            yield break;
                        }
                        if (Vector3.Distance(sharedItem.position, waypoint) <= .004f && Quaternion.Angle(sharedItem.rotation, waypointRotation) < 1.2f)
                        {
                            if (carryLeg + 1 < waypoints.Length) carryLeg++;
                            else
                            {
                                rig.PreviewPose(true, SparkFinalRig.HandPose.Open);
                                Next();
                            }
                        }
                        break;
                    case 4:
                        Status = "Right hand supports the module during left release";
                        stable = rightContact && !leftContact ? stable + step : 0f;
                        if (stable > .25f)
                        {
                            rig.PreviewPose(false, SparkFinalRig.HandPose.Open);
                            Next();
                        }
                        break;
                    case 5:
                        Status = "Both hands withdrawing from the placed module";
                        if (InPlace(0, .07f) && InPlace(1, .07f))
                        {
                            FinishShared(true, "Two hands moved one module and released it in order");
                            yield break;
                        }
                        break;
                }
            }
            FinishShared(false, "Shared transfer interrupted by the native character state");

            bool InPlace(int i, float verticalOffset = 0f) => !arms[i].clearanceBlocked && !arms[i].capacityExceeded &&
                Vector3.Distance(Mid(arms[i]), handles[i].bounds.center + up * verticalOffset) <= fitTolerance;
            string ContactDetails(int i)
            {
                var contact = SparkFinalSurfaceGrip.Measure(arms[i], handles[i], fitTolerance);
                return $"{arms[i].side} gaps {contact.indexGap:F3}/{contact.thumbGap:F3}, " +
                    $"penetration {contact.indexPenetration:F3}/{contact.thumbPenetration:F3}, opposed {contact.opposed}, " +
                    $"clearance blocked {arms[i].clearanceBlocked}";
            }
            static Vector3 Mid(SparkFinalRig.Arm arm) => Vector3.Lerp(arm.indexTip.position, arm.thumbTip.position, .5f);
            void Next() { stage++; elapsed = stable = 0f; }
        }

        private void FinishShared(bool passed, string reason)
        {
            if (sharedMotion)
            {
                if (sharedItem) sharedMotion.MoveWithHand(this, sharedItem.position, sharedItem.rotation, null, out _);
                sharedMotion.ReleaseHandMotion(this);
            }
            if (rig)
            {
                rig.ResetManual();
                if (rig.character && rig.character.FocusTarget == sharedFocus) rig.character.FocusOn(priorSharedFocus);
            }
            sharedSequence = null;
            SharedBothHolding = false;
            SharedPassed = passed;
            Status = reason;
        }

        public bool TestLever()
        {
            if (Running || LeverRunning || SharedRunning || leftContact && leftContact.Running || rightContact && rightContact.Running ||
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
            GUILayout.BeginArea(new Rect(16, 16, 370, 286), GUI.skin.box);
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
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Separate objects")) StartDualContact();
            if (GUILayout.Button("Shared module")) StartSharedContact();
            GUILayout.EndHorizontal();
            if (leftContact) GUILayout.Label($"Left {leftContact.State} · {leftContact.Result}");
            if (rightContact) GUILayout.Label($"Right {rightContact.State} · {rightContact.Result}");
            GUILayout.EndArea();
        }

    }
}
