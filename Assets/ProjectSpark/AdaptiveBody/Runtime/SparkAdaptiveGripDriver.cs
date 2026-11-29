using UnityEngine;

namespace ProjectSpark.AdaptiveBody
{
    /// <summary>
    /// Optional original-finger pose blending. Explicit original finger joints only;
    /// disabled by default to avoid interfering with existing native grip animations.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(920)]
    public sealed class SparkAdaptiveGripDriver : MonoBehaviour
    {
        public enum Grip { Release, Wire, Component, Precision }
        [System.Serializable] public sealed class Finger
        {
            public Transform originalJoint;
            [Range(-90f,90f)] public float closedDegrees = 42f;
            [HideInInspector] public Quaternion applied;
            [System.NonSerialized] public Quaternion posed;
            [HideInInspector] public bool wasApplied;
        }
        [SerializeField] private Finger[] leftFingers = new Finger[0];
        [SerializeField] private Finger[] rightFingers = new Finger[0];
        [SerializeField] private bool enableProceduralGrip;
        [SerializeField, Range(1f,30f)] private float response = 9f;
        [SerializeField] private SparkAdaptiveBodyOrchestrator orchestrator;
        private ProjectSpark.SparkV5.Pro.SparkTelescopicArms nativeArms;
        private float leftWeight, rightWeight;
        private float leftGoal, rightGoal;
        public bool Enabled => enableProceduralGrip;
        private void Awake()
        {
            if (!orchestrator) orchestrator = GetComponent<SparkAdaptiveBodyOrchestrator>();
            nativeArms = GetComponent<ProjectSpark.SparkV5.Pro.SparkTelescopicArms>();
        }
        public void SetGrip(bool rightHand, Grip grip, bool nativeControllerOwnsGrip)
        {
            if (nativeControllerOwnsGrip || !enableProceduralGrip) return;
            float amount = grip == Grip.Release ? 0f : (grip == Grip.Precision ? .42f : grip == Grip.Wire ? .65f : 1f);
            if (rightHand) rightGoal=amount; else leftGoal=amount;
        }
        private void LateUpdate()
        {
            if (!enableProceduralGrip || nativeArms && nativeArms.IsActive || orchestrator &&
                orchestrator.CurrentState is SparkAdaptiveBodyOrchestrator.State.NativeExecuting or SparkAdaptiveBodyOrchestrator.State.Recovering)
            { Restore(leftFingers); Restore(rightFingers); leftWeight=rightWeight=0; return; }
            float k=1f-Mathf.Exp(-response*Time.deltaTime);
            leftWeight=Mathf.Lerp(leftWeight,leftGoal,k);
            rightWeight=Mathf.Lerp(rightWeight,rightGoal,k);
            Pose(leftFingers,leftWeight);
            Pose(rightFingers,rightWeight);
        }
        private static void Restore(Finger[] fingers)
        {
            if (fingers == null) return;
            for (int i=0;i<fingers.Length;i++)
            {
                Finger f=fingers[i];
                if (f == null || !f.originalJoint || !f.wasApplied) continue;
                if (Quaternion.Angle(f.originalJoint.localRotation, f.posed) < .1f)
                    f.originalJoint.localRotation = f.originalJoint.localRotation * Quaternion.Inverse(f.applied);
                f.wasApplied=false;
            }
        }
        private static void Pose(Finger[] fingers,float weight)
        {
            Restore(fingers);
            if (fingers == null) return;
            for (int i=0;i<fingers.Length;i++)
            {
                Finger f=fingers[i];
                if (f == null || !f.originalJoint) continue;
                f.applied=Quaternion.AngleAxis(f.closedDegrees*weight,Vector3.right);
                f.posed = f.originalJoint.localRotation * f.applied;
                f.originalJoint.localRotation = f.posed;
                f.wasApplied=true;
            }
        }
        private void OnDisable() { Restore(leftFingers); Restore(rightFingers); }
    }
}
