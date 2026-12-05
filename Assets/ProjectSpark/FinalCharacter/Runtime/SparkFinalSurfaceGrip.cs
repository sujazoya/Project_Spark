using UnityEngine;
namespace ProjectSpark.FinalCharacter
{
    public static class SparkFinalSurfaceGrip
    {
        public struct Sample
        {
            public float thumbGap, indexGap, aperture, thumbPenetration, indexPenetration;
            public bool opposed, valid;
        }

        private static bool SurfaceOnRay(Collider shape, Vector3 direction, out Vector3 point)
        {
            var bounds = shape.bounds;
            float span = bounds.extents.magnitude * 2f + .002f;
            bool hit = shape.Raycast(new Ray(bounds.center + direction * span, -direction), out var result, 2f * span);
            point = result.point;
            return hit;
        }
        public static Sample Measure(SparkFinalRig.Arm arm,Collider shape,float tolerance)
        {
            if(arm==null||!arm.thumbTip||!arm.indexTip||!shape||!shape.enabled)return default;
            Vector3 thumb = arm.thumbTip.position, index = arm.indexTip.position, center = shape.bounds.center;
            Vector3 u = (thumb - center).normalized, v = (index - center).normalized;
            bool opposed = u.sqrMagnitude > .5f && v.sqrMagnitude > .5f && Vector3.Dot(u, v) < -.25f;
            bool thumbHit = SurfaceOnRay(shape, u, out Vector3 thumbSurface);
            bool indexHit = SurfaceOnRay(shape, v, out Vector3 indexSurface);
            float thumbDepth = thumbHit ? Vector3.Dot(thumbSurface - thumb, u) : float.PositiveInfinity;
            float indexDepth = indexHit ? Vector3.Dot(indexSurface - index, v) : float.PositiveInfinity;
            float thumbGap = Mathf.Abs(thumbDepth), indexGap = Mathf.Abs(indexDepth);
            float skin = Mathf.Min(.0008f, tolerance * .2f);
            return new Sample
            {
                thumbGap = thumbGap, indexGap = indexGap, aperture = Vector3.Distance(thumb, index),
                thumbPenetration = Mathf.Max(0, thumbDepth), indexPenetration = Mathf.Max(0, indexDepth),
                opposed = opposed, valid = opposed && thumbGap <= tolerance && indexGap <= tolerance &&
                    thumbDepth <= skin && indexDepth <= skin,
            };
        }
        public static void FitManual(SparkFinalRig.Arm arm,Collider shape,float step=.035f,float surfaceClearance=0f)
        {
            if(arm==null||arm.joints==null||!shape||!arm.thumbTip||!arm.indexTip)return;
            Vector3 direction = (arm.indexTip.position - arm.thumbTip.position).normalized;
            if (direction.sqrMagnitude < .5f || !SurfaceOnRay(shape, direction, out var indexGoal) ||
                !SurfaceOnRay(shape, -direction, out var thumbGoal)) return;
            indexGoal += direction * surfaceClearance;
            thumbGoal -= direction * surfaceClearance;
            // A surface target still penalizes points inside the collider, where ClosestPoint returned zero.
            float Cost() => (arm.thumbTip.position - thumbGoal).sqrMagnitude + (arm.indexTip.position - indexGoal).sqrMagnitude;
            foreach(var j in arm.joints){if(j==null||!j.visual||j.finger>1)continue;var old=j.visual.localRotation;float chosen=j.manualCurl,best=Cost();for(int sign=-1;sign<=1;sign+=2){float c=Mathf.Clamp01(j.manualCurl+sign*step);j.visual.localRotation=j.ManualRotation(c);float cost=Cost();if(cost<best){chosen=c;best=cost;}}j.visual.localRotation=old;j.manualCurl=chosen;}
        }
    }
}
