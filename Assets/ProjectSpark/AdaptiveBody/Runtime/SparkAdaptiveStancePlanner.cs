using UnityEngine;

namespace ProjectSpark.AdaptiveBody
{
    /// <summary>Calculates walk suggestions only. Existing Spark locomotion retains movement ownership.</summary>
    [DisallowMultipleComponent]
    public sealed class SparkAdaptiveStancePlanner : MonoBehaviour
    {
        [SerializeField] private LayerMask walkingObstacles = ~0;
        [SerializeField, Range(0.1f,1f)] private float agentRadius = .22f;
        [SerializeField, Range(.5f,2.5f)] private float agentHeight = 1.4f;
        [SerializeField, Range(4,24)] private int candidates = 12;
        [SerializeField, Range(.2f,2f)] private float searchRadius = .85f;
        [SerializeField] private Transform collisionOwner;
        private readonly Collider[] overlaps = new Collider[64];
        public string LastReason { get; private set; }
        public void SetOwner(Transform root) { collisionOwner = root; }
        public bool TryFindStance(Vector3 target, out Vector3 proposedPosition)
        {
            proposedPosition = transform.position;
            if (IsClear(proposedPosition)) { LastReason="Current stance clear"; return true; }
            float best=float.PositiveInfinity;
            bool found=false;
            for(int i=0;i<candidates;i++)
            {
                float angle=(Mathf.PI*2f*i)/candidates;
                Vector3 point=transform.position + new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*searchRadius;
                if (!IsClear(point)) continue;
                float score=(point-target).sqrMagnitude;
                if (score>=best) continue;
                best=score; proposedPosition=point; found=true;
            }
            LastReason=found?"Walk position suggested; navigation and collision authority must validate":"No feasible local stance";
            return found;
        }
        private bool IsClear(Vector3 pos)
        {
            float half=Mathf.Max(agentRadius,agentHeight*.5f-agentRadius);
            Vector3 a=pos+Vector3.up*agentRadius;
            Vector3 b=pos+Vector3.up*(agentRadius+half*2f);
            int n=Physics.OverlapCapsuleNonAlloc(a,b,agentRadius,overlaps,walkingObstacles,QueryTriggerInteraction.Ignore);
            if(n==overlaps.Length) return false;
            for(int i=0;i<n;i++)
            {
                Collider c=overlaps[i];
                if (!c) continue;
                if(collisionOwner && (c.transform==collisionOwner || c.transform.IsChildOf(collisionOwner))) continue;
                return false;
            }
            return true;
        }
    }
}
