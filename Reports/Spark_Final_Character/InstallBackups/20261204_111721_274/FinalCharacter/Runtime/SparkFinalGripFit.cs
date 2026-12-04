using UnityEngine;
namespace ProjectSpark.FinalCharacter
{
    // Coordinate-descent aperture matching using the real articulated thumb/index geometry.
    // It adjusts presentation only; it cannot authorize gameplay acquisition or contact.
    public static class SparkFinalGripFit
    {
        public static void Apply(SparkFinalRig.Arm arm,float target,float blend,float dt)
        {
            if(arm.joints==null||!arm.thumbTip||!arm.indexTip)return;
            float Cost()=>Mathf.Abs(Vector3.Distance(arm.thumbTip.position,arm.indexTip.position)-target);
            for(int pass=0;pass<2;pass++)foreach(var j in arm.joints){
                if(j==null||!j.visual||j.finger>1)continue;
                var original=j.visual.localRotation;float best=Cost();var chosen=original;
                float current=Quaternion.Angle(j.rest,original);
                float step=Mathf.Min(10f,Mathf.Max(0,dt)*240f)*Mathf.Clamp01(blend)/(pass+1);
                for(int sign=-1;sign<=1;sign+=2){float curl=Mathf.Clamp(current+sign*step,0,j.limit);j.visual.localRotation=j.rest*Quaternion.AngleAxis(curl,j.axis);float cost=Cost();if(cost<best){best=cost;chosen=j.visual.localRotation;}}
                j.visual.localRotation=chosen;
            }
        }
    }
}
