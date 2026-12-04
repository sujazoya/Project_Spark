using UnityEngine;
namespace ProjectSpark.FinalCharacter
{
    public static class SparkFinalSurfaceGrip
    {
        public struct Sample {public float thumbGap,indexGap,aperture;public bool opposed,valid;}
        public static Sample Measure(SparkFinalRig.Arm arm,Collider shape,float tolerance)
        {
            if(arm==null||!arm.thumbTip||!arm.indexTip||!shape||!shape.enabled)return default;
            Vector3 a=arm.thumbTip.position,b=arm.indexTip.position,sa=shape.ClosestPoint(a),sb=shape.ClosestPoint(b);
            Vector3 u=sa-shape.bounds.center,v=sb-shape.bounds.center;
            float ga=Vector3.Distance(a,sa),gb=Vector3.Distance(b,sb);bool opposed=u.sqrMagnitude>1e-10f&&v.sqrMagnitude>1e-10f&&Vector3.Dot(u.normalized,v.normalized)<-.25f;
            // ClosestPoint is zero for an interior point; reject deep insertion using a ray from outside.
            bool Surface(Vector3 p,Vector3 d){if(d.sqrMagnitude<1e-10f)return false;d.Normalize();float span=shape.bounds.extents.magnitude*2+tolerance;return shape.Raycast(new Ray(p+d*span,-d),out var hit,span*2)&&Vector3.Distance(hit.point,p)<=tolerance;}
            bool ok=opposed&&ga<=tolerance&&gb<=tolerance&&Surface(a,u)&&Surface(b,v);
            return new Sample{thumbGap=ga,indexGap=gb,aperture=Vector3.Distance(a,b),opposed=opposed,valid=ok};
        }
        public static void FitManual(SparkFinalRig.Arm arm,Collider shape,float step=.035f)
        {
            if(arm==null||arm.joints==null||!shape||!arm.thumbTip||!arm.indexTip)return;
            float Cost(){var a=arm.thumbTip.position;var b=arm.indexTip.position;return (a-shape.ClosestPoint(a)).sqrMagnitude+(b-shape.ClosestPoint(b)).sqrMagnitude;}
            foreach(var j in arm.joints){if(j==null||!j.visual||j.finger>1)continue;var old=j.visual.localRotation;float chosen=j.manualCurl,best=Cost();for(int sign=-1;sign<=1;sign+=2){float c=Mathf.Clamp01(j.manualCurl+sign*step);j.visual.localRotation=j.rest*Quaternion.AngleAxis(c*j.limit,j.axis);float cost=Cost();if(cost<best){chosen=c;best=cost;}}j.visual.localRotation=old;j.manualCurl=chosen;}
        }
    }
}
