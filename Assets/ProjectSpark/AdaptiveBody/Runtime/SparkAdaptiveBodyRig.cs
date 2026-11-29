using UnityEngine;
using ProjectSpark.SparkV5.Pro;

namespace ProjectSpark.AdaptiveBody
{
    /// <summary>Only references original rig transforms. No instantiated arms, hands or skeleton copies.</summary>
    [DisallowMultipleComponent]
    public sealed class SparkAdaptiveBodyRig : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [Header("Original right arm")]
        [SerializeField] private Transform rightShoulder, rightElbow, rightWrist, rightHand;
        [Header("Original left arm")]
        [SerializeField] private Transform leftShoulder, leftElbow, leftWrist, leftHand;
        [Header("Original body")]
        [SerializeField] private Transform hips, spine, chest, head;
        public Transform RightShoulder => rightShoulder;
        public Transform RightElbow => rightElbow;
        public Transform RightWrist => rightWrist;
        public Transform RightHand => rightHand ? rightHand : rightWrist;
        public Transform LeftShoulder => leftShoulder;
        public Transform LeftElbow => leftElbow;
        public Transform LeftWrist => leftWrist;
        public Transform LeftHand => leftHand ? leftHand : leftWrist;
        public Transform Spine => spine;
        public Transform Chest => chest;
        public Transform Head => head;
        public Transform Hips => hips;
        public bool HasRightChain => OwnsChain(rightShoulder, rightElbow, rightWrist);
        public bool HasLeftChain => OwnsChain(leftShoulder, leftElbow, leftWrist);
        public bool HasBody => spine && chest;
        public bool IsBound => HasRightChain && HasLeftChain;

        private bool OwnsChain(Transform shoulder, Transform elbow, Transform wrist) =>
            shoulder && elbow && wrist && shoulder.IsChildOf(transform) && elbow.IsChildOf(shoulder) && wrist.IsChildOf(elbow);

        internal bool BindSparkCharacter(SparkProCharacter character, bool preserveAssigned = true)
        {
            if (!character) return false;
            bool changed = false;
            void Fill(ref Transform field, string name)
            {
                if (field && preserveAssigned) return;
                var original = character.ResolveOriginalAnchor(name);
                if (!original || original == field) return;
                field = original;
                changed = true;
            }
            Fill(ref rightShoulder, "Shoulder_R");
            Fill(ref rightElbow, "Elbow_R");
            Fill(ref rightWrist, "Wrist_R");
            Fill(ref rightHand, "Wrist_R");
            Fill(ref leftShoulder, "Shoulder_L");
            Fill(ref leftElbow, "Elbow_L");
            Fill(ref leftWrist, "Wrist_L");
            Fill(ref leftHand, "Wrist_L");
            Fill(ref hips, "Hip_R");
            Fill(ref spine, "Body");
            Fill(ref chest, "Body");
            Fill(ref head, "Head");
            return changed;
        }

        public void BindHumanoidIfAvailable()
        {
            if (!animator) animator = GetComponentInChildren<Animator>(true);
            if (!animator || !animator.isHuman) return;
            if (!rightShoulder) rightShoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (!rightElbow) rightElbow = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            if (!rightWrist) rightWrist = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (!rightHand) rightHand = rightWrist;
            if (!leftShoulder) leftShoulder = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            if (!leftElbow) leftElbow = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            if (!leftWrist) leftWrist = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            if (!leftHand) leftHand = leftWrist;
            if (!hips) hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (!spine) spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            if (!chest) chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (!head) head = animator.GetBoneTransform(HumanBodyBones.Head);
        }

        /// <summary>Explicit original-transform binding for nonhumanoid Spark V5 armatures.</summary>
        public void ConfigureOriginalRig(Transform rShoulder, Transform rElbow, Transform rWrist,
            Transform lShoulder, Transform lElbow, Transform lWrist, Transform bodySpine = null,
            Transform bodyChest = null)
        {
            rightShoulder = rShoulder; rightElbow = rElbow; rightWrist = rWrist;
            leftShoulder = lShoulder; leftElbow = lElbow; leftWrist = lWrist;
            rightHand = rWrist;
            leftHand = lWrist;
            if (bodySpine) spine = bodySpine;
            if (bodyChest) chest = bodyChest;
        }

        public string Describe()
        {
            return "Right=" + HasRightChain + ", Left=" + HasLeftChain +
                   ", Spine=" + HasBody + ", original-hand-only=" + (RightHand != null && LeftHand != null);
        }

        private void Reset() { BindHumanoidIfAvailable(); }
    }
}
