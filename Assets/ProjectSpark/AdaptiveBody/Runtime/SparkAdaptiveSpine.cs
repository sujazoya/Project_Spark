using UnityEngine;

namespace ProjectSpark.AdaptiveBody
{
    /// <summary>
    /// Optional additive animation-friendly torso lean on the ORIGINAL spine and chest.
    /// Disabled by default until confirmed with Spark's original rig.
    /// Native arm actions can lock the spine, avoiding double IK ownership.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(810)]
    public sealed class SparkAdaptiveSpine : MonoBehaviour
    {
        [SerializeField] private SparkAdaptiveBodyRig rig;
        [SerializeField] private bool enableFlexibility = false;
        [SerializeField, Range(0, 20)] private float maxLeanDegrees = 12f;
        [SerializeField, Range(0.1f, 15f)] private float smoothing = 5f;
        [SerializeField] private Transform lookTarget;
        [SerializeField] private bool lockWhileNativeArmActive = true;
        [SerializeField] private SparkAdaptiveBodyController controller;
        private ProjectSpark.SparkV5.Pro.SparkProCharacter character;
        private float smoothedLean;
        private bool applied;
        private Quaternion lastSpineRotation;
        public void SetTarget(Transform target) { lookTarget = target; }
        public void SetEnabled(bool value) { enableFlexibility = value; if (!value) Restore(); }
        private void Awake()
        {
            if (!rig) rig = GetComponent<SparkAdaptiveBodyRig>();
            if (!controller) controller = GetComponent<SparkAdaptiveBodyController>();
            character = GetComponent<ProjectSpark.SparkV5.Pro.SparkProCharacter>();
        }
        private void LateUpdate()
        {
            if (!rig || !rig.HasBody || !enableFlexibility ||
                (character && (character.WarningActive || character.State == ProjectSpark.SparkV5.Pro.SparkState.Walking)) ||
                (controller && controller.NativeArmsAvailable && !controller.NativeArms.AreOriginalArmsResting) ||
                (controller && controller.Mode == SparkAdaptiveBodyController.BodyMode.EmergencyStop) ||
                (lockWhileNativeArmActive && controller &&
                  (controller.Mode == SparkAdaptiveBodyController.BodyMode.Precision ||
                   controller.Mode == SparkAdaptiveBodyController.BodyMode.ExtendedReach)))
            { Restore(); smoothedLean = 0; return; }
            Transform spine = rig.Spine;
            if (!spine) return;
            // Undo ONLY our previous additive rotation if the animation system has not replaced it.
            Restore();
            float desired = 0f;
            var focus = lookTarget ? lookTarget : character ? character.FocusTarget : null;
            if (focus)
            {
                Vector3 localTarget = transform.InverseTransformPoint(focus.position) - transform.InverseTransformPoint(spine.position);
                desired = Mathf.Clamp(Mathf.Atan2(localTarget.x, Mathf.Max(0.1f,localTarget.y)) * Mathf.Rad2Deg,
                    -maxLeanDegrees, maxLeanDegrees);
            }
            smoothedLean = Mathf.Lerp(smoothedLean,desired,1f-Mathf.Exp(-smoothing*Time.deltaTime));
            lastSpineRotation = spine.localRotation;
            spine.localRotation = lastSpineRotation * Quaternion.Euler(0f,0f,-smoothedLean);
            applied = true;
        }
        private void Restore()
        {
            if (!applied || !rig || !rig.Spine) { applied=false; return; }
            // Never overwrite a fresh Animator pose on the next frame.
            Quaternion expected = lastSpineRotation * Quaternion.Euler(0,0,-smoothedLean);
            if (Quaternion.Angle(rig.Spine.localRotation,expected) < 0.1f)
                rig.Spine.localRotation = lastSpineRotation;
            applied = false;
        }
        private void OnDisable() { Restore(); }
    }
}
