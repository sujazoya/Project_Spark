using UnityEngine;

namespace ProjectSpark.AdaptiveBody
{
    /// <summary>Non-mutating preflight; does not bypass authoring, wiring, or body physics.</summary>
    public sealed class SparkBodyMotionPlanner : MonoBehaviour
    {
        [SerializeField] private LayerMask obstacleMask = ~0;
        [SerializeField, Range(0.005f, 0.12f)] private float forearmRadius = 0.025f;
        [SerializeField, Range(0.005f, 0.12f)] private float wristRadius = 0.035f;
        [SerializeField, Range(2, 20)] private int pathSamples = 8;
        [SerializeField, Range(0.02f, 0.5f)] private float liftHeight = 0.18f;
        [SerializeField, Range(2, 24)] private int candidateCount = 12;
        [SerializeField] private Transform collisionOwnerRoot;
        private readonly RaycastHit[] hits = new RaycastHit[64];
        public string LastReason { get; private set; } = "No path checked";

        public void SetCollisionOwner(Transform root) { collisionOwnerRoot = root; }

        private bool Blocked(Vector3 a, Vector3 b, float radius, Transform intendedTarget)
        {
            float distance = Vector3.Distance(a, b);
            int count;
            if (distance < 0.00001f)
                count = Physics.OverlapSphereNonAlloc(a, radius, overlapColliders, obstacleMask, QueryTriggerInteraction.Ignore);
            else
                count = Physics.SphereCastNonAlloc(a, radius, (b-a)/distance, hits, distance, obstacleMask, QueryTriggerInteraction.Ignore);
            if (count == hits.Length) return true;
            if (distance < 0.00001f)
            {
                for (int i=0;i<count;i++) if (IsBlocking(overlapColliders[i], intendedTarget)) return true;
            }
            else
            {
                for (int i=0;i<count;i++) if (IsBlocking(hits[i].collider, intendedTarget)) return true;
            }
            return false;
        }
        private readonly Collider[] overlapColliders = new Collider[64];
        private bool IsBlocking(Collider collider, Transform intendedTarget)
        {
            if (!collider) return false;
            Transform other = collider.transform;
            if (collisionOwnerRoot && (other == collisionOwnerRoot || other.IsChildOf(collisionOwnerRoot))) return false;
            // Never globally ignore the target's colliders. Contacts must be validated.
            return true;
        }

        private bool CheckSweptHand(Vector3 from, Vector3 to, Vector3 elbowOffset,
            Transform target)
        {
            for (int i=0;i<pathSamples;i++)
            {
                float t0 = (float)i/pathSamples, t1 = (float)(i+1)/pathSamples;
                Vector3 a = Vector3.Lerp(from, to, t0);
                Vector3 b = Vector3.Lerp(from, to, t1);
                if (Blocked(a,b,wristRadius,target)) return false;
                // Forearm volume conservatively approximated from a tracked elbow.
                if (Blocked(a + elbowOffset, b + elbowOffset, forearmRadius, target)) return false;
            }
            return true;
        }

        /// <summary>Checks candidate waypoint chains for both entry AND exit; no motion performed.</summary>
        public bool TryPlanFullCycle(Vector3 home, Vector3 contact, Vector3 elbow,
            Transform target, out Vector3 approachWaypoint, out Vector3 retreatWaypoint)
        {
            approachWaypoint = retreatWaypoint = home;
            Vector3 elbowOffset = (elbow - home) * 0.35f;
            if (CheckSweptHand(home,contact,elbowOffset,target) &&
                CheckSweptHand(contact,home,elbowOffset,target))
            { LastReason = "Direct approach and withdrawal clear"; return true; }
            for (int i=0; i<candidateCount; i++)
            {
                float angle = i * Mathf.PI * 2f / candidateCount;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 waypoint = contact + Vector3.up*liftHeight + radial*(liftHeight*0.65f);
                if (CheckSweptHand(home,waypoint,elbowOffset,target) &&
                    CheckSweptHand(waypoint,contact,elbowOffset,target) &&
                    CheckSweptHand(contact,waypoint,elbowOffset,target) &&
                    CheckSweptHand(waypoint,home,elbowOffset,target))
                { approachWaypoint = retreatWaypoint = waypoint; LastReason = "Bounded approach and withdrawal path clear"; return true; }
            }
            LastReason = "No collision-free full-cycle hand path; do not execute";
            return false;
        }

        /// <summary>A wire can never be made longer by stretching the character.</summary>
        public bool CheckLeadSpan(Vector3 first, Vector3 second, float nativeMaximumSpan,
            float routingAllowance, out float requiredSpan)
        {
            requiredSpan = Vector3.Distance(first, second) + Mathf.Max(0f,routingAllowance);
            if (!float.IsFinite(requiredSpan) || !float.IsFinite(nativeMaximumSpan) || nativeMaximumSpan <= 0f ||
                requiredSpan > nativeMaximumSpan + 0.0001f)
            { LastReason = "Actual wire span exceeds authored extension limit"; return false; }
            LastReason = "Wire span within authored limit"; return true;
        }
    }
}
