using System;
using UnityEngine;
using UnityEngine.Rendering;
using ProjectSpark.SparkV5.Pro;

namespace ProjectSpark.FlyingRoboReplacement
{
    /// <summary>Visual puppet only. Native Spark hands, tools and electrical verification stay authoritative.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(875)]
    public sealed class SparkRobotVisualRig : MonoBehaviour
    {
        [Header("Model pivots (assigned by prefab builder)")]
        [SerializeField] private Transform leftShoulder;
        [SerializeField] private Transform rightShoulder;
        [SerializeField] private Transform[] leftSegments = new Transform[9];
        [SerializeField] private Transform[] rightSegments = new Transform[9];
        [SerializeField] private Transform leftHand;
        [SerializeField] private Transform rightHand;
        [SerializeField] private Transform[] leftFingerRoots = new Transform[5];
        [SerializeField] private Transform[] rightFingerRoots = new Transform[5];
        [SerializeField] private Transform leftContact, rightContact;
        [SerializeField] private Renderer visor, thruster;
        [SerializeField] private Renderer[] exhaust;
        [SerializeField] private SparkProCharacter nativeCharacter;
        [SerializeField] private SparkTelescopicArms nativeArms;
        [SerializeField] private SparkV5FlightController nativeFlight;
        [SerializeField] private bool limitArmShadowsOnAndroid = true;

        [Header("Existing Spark native hand targets (optional)")]
        [SerializeField] private Transform nativeLeftHand;
        [SerializeField] private Transform nativeRightHand;
        [SerializeField] private bool followNativeHands = false;
        [SerializeField, Range(0.1f, 30f)] private float followSpeed = 12f;
        [SerializeField, Range(0f, 1f)] private float fingerCurl = 0f;
        [SerializeField] private bool animateHover = true;
        [SerializeField, Range(0f, 0.04f)] private float hoverAmplitude = 0.008f;
        [SerializeField, Range(0f, 4f)] private float hoverFrequency = 0.8f;

        private Vector3 basePosition;
        private Transform nativeLeftElbow, nativeRightElbow;
        private Transform nativeLeftShoulder, nativeRightShoulder;
        private Transform leftIndexTip, leftThumbTip, rightIndexTip, rightThumbTip;
        private static readonly int EyeOpening = Shader.PropertyToID("_EyeOpening");
        private static readonly int VoiceLevel = Shader.PropertyToID("_VoiceLevel");
        private static readonly int Listening = Shader.PropertyToID("_Listening");
        private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        private static readonly int Power = Shader.PropertyToID("_Power");
        private MaterialPropertyBlock presentation;
        private float exhaustPower;
        private Vector3[] lOriginalPositions, rOriginalPositions;
        private Quaternion[] lOriginalRotations, rOriginalRotations;
        private Quaternion[] lFingerRotations, rFingerRotations;
        private Vector3 lOriginalHand, rOriginalHand;
        private Quaternion lOriginalHandRot, rOriginalHandRot;
        private bool initialized;

        public bool HasNativeBindings => nativeLeftHand != null && nativeRightHand != null;
        public bool FollowsNativeHands => followNativeHands && HasNativeBindings;
        public Transform LeftVisualHand => leftHand;
        public Transform RightVisualHand => rightHand;
        internal Transform LeftContact => leftContact;
        internal Transform RightContact => rightContact;
        internal float VisorVoiceLevel
        {
            get
            {
                if (!visor || presentation == null) return 0f;
                visor.GetPropertyBlock(presentation);
                return presentation.GetFloat(VoiceLevel);
            }
        }
        internal float ExhaustPower => exhaustPower;
        internal bool HasCompleteModel => leftShoulder && rightShoulder && leftHand && rightHand && leftContact && rightContact &&
            Complete(leftSegments, 9) && Complete(rightSegments, 9) && Complete(leftFingerRoots, 5) && Complete(rightFingerRoots, 5) &&
            visor && thruster && exhaust is { Length: 2 } && Array.TrueForAll(exhaust, renderer => renderer);

        private static bool Complete(Transform[] items, int count) => items != null && items.Length == count && Array.TrueForAll(items, item => item);

        internal void ConfigurePresentation(Transform lContact, Transform rContact, Renderer display, Renderer emitter, Renderer[] plumes)
        {
            leftContact = lContact;
            rightContact = rContact;
            visor = display;
            thruster = emitter;
            exhaust = plumes;
        }

        internal void FitToNativeRig(SparkProCharacter character)
        {
            nativeCharacter = character;
            nativeArms = character.GetComponent<SparkTelescopicArms>();
            nativeFlight = character.GetComponent<SparkV5FlightController>();
            ResolveNativeAnchors();
            if (!HasCompleteModel || !nativeLeftShoulder || !nativeRightShoulder) return;
            var scale = Vector3.Distance(nativeLeftShoulder.position, nativeRightShoulder.position) /
                Vector3.Distance(leftShoulder.position, rightShoulder.position);
            transform.localScale *= scale;
            transform.position += (nativeLeftShoulder.position + nativeRightShoulder.position - leftShoulder.position - rightShoulder.position) * .5f;
            CaptureRestPose();
        }

        private void ResolveNativeAnchors()
        {
            if (!nativeCharacter) return;
            nativeLeftShoulder = nativeCharacter.ResolveOriginalAnchor("Shoulder_L");
            nativeRightShoulder = nativeCharacter.ResolveOriginalAnchor("Shoulder_R");
            nativeLeftElbow = nativeCharacter.ResolveOriginalAnchor("Elbow_L");
            nativeRightElbow = nativeCharacter.ResolveOriginalAnchor("Elbow_R");
        }

        public void ConfigureModel(Transform lShoulder, Transform rShoulder, Transform[] lSegments, Transform[] rSegments,
            Transform lHand, Transform rHand, Transform[] lFingers, Transform[] rFingers)
        {
            leftShoulder = lShoulder;
            rightShoulder = rShoulder;
            leftSegments = lSegments;
            rightSegments = rSegments;
            leftHand = lHand;
            rightHand = rHand;
            leftFingerRoots = lFingers;
            rightFingerRoots = rFingers;
            initialized = false;
        }

        public void BindNativeHands(Transform left, Transform right, bool enableFollow)
        {
            nativeLeftHand = left;
            nativeRightHand = right;
            followNativeHands = enableFollow && left != null && right != null;
        }

        public void SetFingerCurl(float curl) => fingerCurl = Mathf.Clamp01(curl);

        private void Awake()
        {
            if (Application.platform == RuntimePlatform.Android && limitArmShadowsOnAndroid)
                ApplyMobileArmShadowBudget();
            ResolveNativeAnchors();
            CaptureRestPose();
        }

        internal void ApplyMobileArmShadowBudget()
        {
            if (!leftShoulder || !rightShoulder) return;
            var leftArm = leftShoulder.parent;
            var rightArm = rightShoulder.parent;
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>(true))
                if (renderer.transform.IsChildOf(leftArm) || renderer.transform.IsChildOf(rightArm))
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void OnEnable() { if (!initialized) CaptureRestPose(); }

        private void CaptureRestPose()
        {
            if (leftHand == null || rightHand == null || leftSegments == null || rightSegments == null) return;
            basePosition = transform.localPosition;
            lOriginalPositions = CapturePositions(leftSegments);
            rOriginalPositions = CapturePositions(rightSegments);
            lOriginalRotations = CaptureModelRotations(leftSegments);
            rOriginalRotations = CaptureModelRotations(rightSegments);
            lFingerRotations = CaptureRotations(leftFingerRoots);
            rFingerRotations = CaptureRotations(rightFingerRoots);
            if (Complete(leftFingerRoots, 5))
            { leftIndexTip = leftFingerRoots[0].Find("L_Finger_1_Tip"); leftThumbTip = leftFingerRoots[4].Find("L_Thumb_Tip"); }
            if (Complete(rightFingerRoots, 5))
            { rightIndexTip = rightFingerRoots[0].Find("R_Finger_1_Tip"); rightThumbTip = rightFingerRoots[4].Find("R_Thumb_Tip"); }
            lOriginalHand = transform.InverseTransformPoint(leftHand.position);
            rOriginalHand = transform.InverseTransformPoint(rightHand.position);
            lOriginalHandRot = Quaternion.Inverse(transform.rotation) * leftHand.rotation;
            rOriginalHandRot = Quaternion.Inverse(transform.rotation) * rightHand.rotation;
            initialized = true;
        }

        private Vector3[] CapturePositions(Transform[] ts)
        {
            var v = new Vector3[ts != null ? ts.Length : 0];
            for (int i = 0; i < v.Length; ++i) if (ts[i] != null) v[i] = transform.InverseTransformPoint(ts[i].position);
            return v;
        }
        private Quaternion[] CaptureModelRotations(Transform[] ts)
        {
            var v = new Quaternion[ts != null ? ts.Length : 0];
            for (int i = 0; i < v.Length; ++i) v[i] = ts[i] != null ? Quaternion.Inverse(transform.rotation) * ts[i].rotation : Quaternion.identity;
            return v;
        }
        private static Quaternion[] CaptureRotations(Transform[] ts)
        {
            var v = new Quaternion[ts != null ? ts.Length : 0];
            for (int i = 0; i < v.Length; ++i) v[i] = ts[i] != null ? ts[i].localRotation : Quaternion.identity;
            return v;
        }

        private void LateUpdate()
        {
            if (!initialized) return;
            if (animateHover && !followNativeHands)
                transform.localPosition = basePosition + Vector3.up * (Mathf.Sin(Time.time * hoverFrequency * Mathf.PI * 2f) * hoverAmplitude);
            else transform.localPosition = basePosition;

            if (FollowsNativeHands)
            {
                FollowArm(SparkTelescopicArms.ManipulatorSide.Left, nativeLeftShoulder, nativeLeftElbow, leftShoulder, leftSegments,
                    leftHand, leftContact, nativeLeftHand, leftFingerRoots, lFingerRotations, lOriginalPositions, lOriginalRotations);
                FollowArm(SparkTelescopicArms.ManipulatorSide.Right, nativeRightShoulder, nativeRightElbow, rightShoulder, rightSegments,
                    rightHand, rightContact, nativeRightHand, rightFingerRoots, rFingerRotations, rOriginalPositions, rOriginalRotations);
            }
            else
            {
                UpdateFingers(leftFingerRoots, lFingerRotations, fingerCurl);
                UpdateFingers(rightFingerRoots, rFingerRotations, fingerCurl);
            }
            AnimatePresentation();
        }

        private void FollowArm(SparkTelescopicArms.ManipulatorSide side, Transform originalShoulder, Transform elbow, Transform shoulder,
            Transform[] segments, Transform hand, Transform contact, Transform wrist, Transform[] fingers, Quaternion[] fingerRest,
            Vector3[] restPositions, Quaternion[] restRotations)
        {
            if (!nativeArms || !originalShoulder || !elbow || !shoulder || !hand || !contact || !wrist) return;
            shoulder.position = originalShoulder.position;
            UpdateFingers(fingers, fingerRest, nativeArms.VisualGripClosure(side));
            hand.SetPositionAndRotation(wrist.position, wrist.rotation);
            bool left = side == SparkTelescopicArms.ManipulatorSide.Left;
            Transform index = left ? leftIndexTip : rightIndexTip, thumb = left ? leftThumbTip : rightThumbTip;
            if (index && thumb) contact.position = (index.position + thumb.position) * .5f;
            if (nativeArms.TryGetGripPosition(side, out var grip)) hand.position += grip - contact.position;
            Vector3 start = shoulder.position;
            Vector3 finish = hand.position;
            float smooth = 1f - Mathf.Exp(-Mathf.Max(0.1f, followSpeed) * Time.deltaTime);
            Vector3 p1 = Vector3.Lerp(start, elbow.position, .85f);
            Vector3 p2 = Vector3.Lerp(finish, elbow.position, .85f);
            int n = segments.Length;
            for (int i = 0; i < n; i++)
            {
                var bone = segments[i];
                if (bone == null) continue;
                float t = (i + 0.5f) / n;
                Vector3 pos = Bezier(start, p1, p2, finish, t);
                Vector3 tangent = Bezier(start, p1, p2, finish, Mathf.Min(1f, t + 0.015f)) -
                                  Bezier(start, p1, p2, finish, Mathf.Max(0f, t - 0.015f));
                Vector3 originalTangent = restPositions[Mathf.Min(n - 1, i + 1)] - restPositions[Mathf.Max(0, i - 1)];
                if (tangent.sqrMagnitude > 1e-8f && originalTangent.sqrMagnitude > 1e-8f)
                {
                    Quaternion rotation = Quaternion.FromToRotation(transform.TransformDirection(originalTangent), tangent) * transform.rotation * restRotations[i];
                    bone.rotation = Quaternion.Slerp(bone.rotation, rotation, smooth);
                }
                bone.position = Vector3.Lerp(bone.position, pos, smooth);
            }
        }

        private void AnimatePresentation()
        {
            if (!nativeCharacter || !visor || !thruster || exhaust == null) return;
            presentation ??= new MaterialPropertyBlock();
            visor.GetPropertyBlock(presentation);
            presentation.SetFloat(EyeOpening, nativeCharacter.VisualEyeOpening);
            presentation.SetFloat(VoiceLevel, nativeCharacter.VisualVoiceOpening);
            presentation.SetFloat(Listening, nativeCharacter.State == SparkState.Listening ? 1f : 0f);
            visor.SetPropertyBlock(presentation);

            exhaustPower = Mathf.MoveTowards(exhaustPower, nativeFlight && nativeFlight.IsFlying ? 1f : 0f, Time.deltaTime * 4f);
            thruster.GetPropertyBlock(presentation);
            presentation.SetColor(Emission, new Color(.035f, .62f, 1f) * Mathf.Lerp(.53f, 3.4f, exhaustPower));
            thruster.SetPropertyBlock(presentation);
            foreach (var plume in exhaust)
            {
                plume.enabled = exhaustPower > .005f;
                if (!plume.enabled) continue;
                plume.GetPropertyBlock(presentation);
                presentation.SetFloat(Power, exhaustPower);
                plume.SetPropertyBlock(presentation);
            }
        }

        private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            float u = 1f - t;
            return u*u*u*a + 3f*u*u*t*b + 3f*u*t*t*c + t*t*t*d;
        }
        private static void UpdateFingers(Transform[] fingers, Quaternion[] rest, float curl)
        {
            if (fingers == null || rest == null) return;
            for (int i = 0; i < fingers.Length && i < rest.Length; ++i)
                if (fingers[i] != null) fingers[i].localRotation = rest[i] * Quaternion.Euler(0, 0, curl * 34f);
        }

        public void RestoreRestPose()
        {
            if (!initialized) return;
            followNativeHands = false;
            transform.localPosition = basePosition;
            Restore(leftSegments, lOriginalPositions, lOriginalRotations);
            Restore(rightSegments, rOriginalPositions, rOriginalRotations);
            if (leftHand != null) leftHand.SetPositionAndRotation(transform.TransformPoint(lOriginalHand), transform.rotation * lOriginalHandRot);
            if (rightHand != null) rightHand.SetPositionAndRotation(transform.TransformPoint(rOriginalHand), transform.rotation * rOriginalHandRot);
            UpdateFingers(leftFingerRoots, lFingerRotations, 0);
            UpdateFingers(rightFingerRoots, rFingerRotations, 0);
        }
        private void Restore(Transform[] segments, Vector3[] positions, Quaternion[] rotations)
        {
            if (segments == null || positions == null || rotations == null) return;
            for (int i=0;i<segments.Length && i<positions.Length && i<rotations.Length;i++)
                if (segments[i] != null) segments[i].SetPositionAndRotation(transform.TransformPoint(positions[i]), transform.rotation * rotations[i]);
        }
    }
}
