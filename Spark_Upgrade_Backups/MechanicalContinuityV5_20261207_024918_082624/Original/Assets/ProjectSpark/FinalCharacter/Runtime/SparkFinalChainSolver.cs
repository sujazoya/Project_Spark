using UnityEngine;
namespace ProjectSpark.FinalCharacter
{
    // Presentation solver: never writes gameplay objects or native ownership.
    public static class SparkFinalChainSolver
    {
        public const float BendToleranceDegrees = 0.1f;

        public struct Result
        {
            public bool blocked;
            public float endpointError, trialError, bend;
            public Vector3 normal;
            public Collider obstacle;
            public int selfContacts, otherArmContacts, trialLinks, idleBoundaryContacts;
            public float targetDistance;
        }
        public sealed class Workspace
        {
            public readonly Vector3[] Best;
            readonly Vector3[] trial, previous;
            
            readonly Collider[] overlaps=new Collider[64];
            int count, previousCount;
            Vector3 previousNormal;
            public int Count=>count;
            public Workspace(int capacity){Best=new Vector3[capacity+1];trial=new Vector3[capacity+1];previous=new Vector3[capacity+1];}
            static Vector3 Unit(Vector3 v,Vector3 fallback)=>v.sqrMagnitude>1e-12f?v.normalized:fallback;
            static float ArcStep(float d,float pitch,int n){float lo=0,hi=2*Mathf.PI/n-.00001f;for(int i=0;i<25;i++){float q=(lo+hi)*.5f;float chord=pitch*Mathf.Sin(n*q*.5f)/Mathf.Sin(q*.5f);if(chord>d)lo=q;else hi=q;}return(lo+hi)*.5f;}
            public static float SegmentDistance(Vector3 p,Vector3 q,Vector3 r,Vector3 t){
                Vector3 u=q-p,v=t-r,w=p-r;float a=Vector3.Dot(u,u),e=Vector3.Dot(v,v),f=Vector3.Dot(v,w),s=0,h=0;
                if(a<=1e-12f&&e<=1e-12f)return w.magnitude;
                if(a<=1e-12f)h=Mathf.Clamp01(f/e);
                else {float c=Vector3.Dot(u,w);if(e<=1e-12f)s=Mathf.Clamp01(-c/a);else {float b=Vector3.Dot(u,v),den=a*e-b*b;if(den>1e-12f*a*e)s=Mathf.Clamp01((b*f-c*e)/den);h=(b*s+f)/e;if(h<0){h=0;s=Mathf.Clamp01(-c/a);}else if(h>1){h=1;s=Mathf.Clamp01((b-c)/a);}}}
                return (p+u*s-r-v*h).magnitude;
            }
            bool Obstructed(Vector3 a,Vector3 b,float r,LayerMask mask,Transform ignore, out Collider obstacle){
                obstacle = null;
                if(mask.value==0)return false;
                int n=Physics.OverlapCapsuleNonAlloc(a,b,r,overlaps,mask,QueryTriggerInteraction.Ignore);
                if(n==overlaps.Length)return true;
                for(int i=0;i<n;i++){var c=overlaps[i];if(c&&(!ignore||!c.transform.IsChildOf(ignore))){obstacle=c;return true;}}return false;
            }
            public Result Solve(Vector3 start,Vector3 end,Vector3 preferred,Vector3 up,float pitch,int n,float maxBend,int iterations,LayerMask mask,float radiusRatio,Transform ignore,Workspace other,Vector3 shoulderExitDirection=default,bool preserveIdleBend=false,Vector3 idleOutward=default)
            {
                n=Mathf.Clamp(n,2,Best.Length-1);count=n;var dir=Unit(end-start,Vector3.forward);var pole=Vector3.ProjectOnPlane(preferred,dir);if(pole.sqrMagnitude<1e-8f)pole=Vector3.ProjectOnPlane(up,dir);if(pole.sqrMagnitude<1e-8f)pole=Vector3.ProjectOnPlane(Vector3.right,dir);if(pole.sqrMagnitude<1e-8f)pole=Vector3.ProjectOnPlane(Vector3.forward,dir);pole.Normalize();
                float step=ArcStep(Vector3.Distance(start,end),pitch,n),bestScore=float.PositiveInfinity;Result result=default;float r=pitch*radiusRatio;
                bool boundedIdle=idleOutward.sqrMagnitude>.5f;
                Vector3 idleUp=Vector3.up;
                if(boundedIdle)idleOutward.Normalize();
                // The shell is ignored by external physics queries. Use a conservative
                // socket-side half-space and height ceiling for cosmetic idle only.
                bool IdleOutside(Vector3 point) => !boundedIdle ||
                    (Vector3.Dot(point-start,idleOutward)>=-pitch*.015f && Vector3.Dot(point-start,idleUp)<=pitch*.20f);
                bool IdleDeparture(Vector3 point) => !boundedIdle || shoulderExitDirection.sqrMagnitude<.5f ||
                    Vector3.Dot((point-start).normalized,shoulderExitDirection)>=.20f;
                bool IdleEndpoint(Vector3 point) => !boundedIdle || Vector3.Dot(point-start,idleOutward)>=pitch*.32f;
                Vector3 restTranslation = start - previous[0];
                bool translatedRest = preserveIdleBend && previousCount == n &&
                    (end - previous[n] - restTranslation).sqrMagnitude < 0.0000000025f;
                // Stable prior-chain seed plus rotated arcs and alternating multi-bend seeds.
                for(int candidate=0;candidate<(boundedIdle?16:13);candidate++){
                    float angle=candidate==0?0:((candidate+1)/2)*45*(candidate%2==1?1:-1);
                    var p=Quaternion.AngleAxis(angle,dir)*pole;var normal=Vector3.Cross(dir,p).normalized;
                    trial[0]=start;
                    for(int i=0;i<n;i++){float a=(n-1-2*i)*step*.5f;trial[i+1]=trial[i]+(dir*Mathf.Cos(a)+p*Mathf.Sin(a))*pitch;}
                    bool safeSeed = boundedIdle && candidate>=13;
                    if (safeSeed)
                    {
                        // Last-resort outward/downward straight or gently curved chain.
                        // It may miss the cosmetic target, but it remains fixed-length.
                        Vector3 ray=(idleOutward*(candidate==13?.80f:1.25f)-idleUp*(candidate==15?.25f:1f)).normalized;
                        Vector3 first=shoulderExitDirection.sqrMagnitude>.5f ?
                            Vector3.RotateTowards(shoulderExitDirection,ray,Mathf.Min(maxBend,60f)*Mathf.Deg2Rad,0f) : ray;
                        for(int i=0;i<n;i++)trial[i+1]=trial[i]+Vector3.RotateTowards(first,ray,i*Mathf.Min(maxBend,50f)*Mathf.Deg2Rad,0f)*pitch;
                        normal=Vector3.Cross(first,ray).normalized;
                    }
                    else if (candidate == 0 && translatedRest)
                    {
                        // The complete chain shares the body's translation. Recheck this
                        // exact pose for collisions before considering another fold.
                        normal = previousNormal;
                        for (int i = 1; i <= n; i++) trial[i] = previous[i] + restTranslation;
                    }
                    else if(candidate==0&&previousCount>=2){
                        // Resample the prior path when link count changes; endpoint-relative correction preserves its bend history.
                        for(int i=1;i<n;i++){float t=i/(float)n;float old=t*previousCount;int j=Mathf.Min(previousCount-1,Mathf.FloorToInt(old));trial[i]=Vector3.Lerp(previous[j],previous[j+1],old-j)+Vector3.Lerp(start-previous[0],end-previous[previousCount],t);}
                    }
                    else if(candidate>=9){for(int i=1;i<n;i++)trial[i]+=normal*(Mathf.Sin(i*Mathf.PI*2/n)*pitch*1.5f);}
                    // FABRIK with hard per-joint turn restriction on the forward pass. Ends are measured, never faked.
                    if(!safeSeed && !(candidate == 0 && translatedRest) &&
                        ((candidate==0&&previousCount>=2)||candidate>=9||step*Mathf.Rad2Deg>maxBend)){
                        for(int k=0;k<iterations;k++){
                            trial[n]=end;for(int i=n-1;i>=0;i--)trial[i]=trial[i+1]+Unit(trial[i]-trial[i+1],-dir)*pitch;
                            trial[0]=start;for(int i=0;i<n;i++){var t=Unit(trial[i+1]-trial[i],dir);if(i>0){var prev=Unit(trial[i]-trial[i-1],dir);t=Vector3.RotateTowards(prev,t,maxBend*Mathf.Deg2Rad,0);}trial[i+1]=trial[i]+t*pitch;}
                            if((trial[n]-end).sqrMagnitude<1e-10f)break;
                        }
                    }
                    float error=Vector3.Distance(trial[n],end),bend=0,continuity=0;
                    int collisions=0,self=0,otherArm=0,idleBoundary=0;
                    Collider obstacle=null;
                    for(int i=0;i<n;i++){
                        if(i>0)bend=Mathf.Max(bend,Vector3.Angle(trial[i]-trial[i-1],trial[i+1]-trial[i]));
                        if(Obstructed(trial[i],trial[i+1],r,mask,ignore,out var collider)){collisions++;if(!obstacle)obstacle=collider;}
                        for(int j=0;j<i-2;j++)if(SegmentDistance(trial[i],trial[i+1],trial[j],trial[j+1])<r*2)self++;
                        if(other!=null&&i>0)for(int j=1;j<other.count;j++)if(SegmentDistance(trial[i],trial[i+1],other.Best[j],other.Best[j+1])<r*2)otherArm++;
                        if(previousCount>=2){float old=i/(float)n*previousCount;int j=Mathf.Min(previousCount-1,Mathf.FloorToInt(old));Vector3 prior=Vector3.Lerp(previous[j],previous[j+1],old-j)+Vector3.Lerp(start-previous[0],end-previous[previousCount],i/(float)n);continuity+=(trial[i]-prior).sqrMagnitude/(pitch*pitch);}
                    }
                    if(boundedIdle)
                    {
                        if(!IdleDeparture(trial[1]))idleBoundary++;
                        for(int i=1;i<=n;i++)if(!IdleOutside(trial[i]))idleBoundary++;
                        if(!IdleEndpoint(trial[n]))idleBoundary++;
                    }
                    collisions+=self+otherArm+idleBoundary;
                    bool blocked=collisions>0||bend>maxBend+BendToleranceDegrees||error>.002f;
                    // Favor departure along the authored collar. Keep native target accuracy
                    // and external collision clearance ahead of the visual preference.
                    float departure = shoulderExitDirection == Vector3.zero ? 0f :
                        Mathf.Max(0f, .70f - Vector3.Dot((trial[1] - start) / pitch, shoulderExitDirection));
                    float score=(blocked?1000000:0)+collisions*10000+error/pitch*1000+Mathf.Max(0,bend-maxBend)*100+continuity*.15f+Mathf.Abs(angle)*.005f+departure*(boundedIdle?32f:12f);
                    // Never prefer an unsafe idle trial over a clear stand-off pose
                    // merely because it is nearer the requested cosmetic endpoint.
                    if(boundedIdle && collisions>0)score+=100000000f;
                    if(score<bestScore){bestScore=score;System.Array.Copy(trial,Best,n+1);result=new Result{blocked=blocked,endpointError=error,trialError=error,bend=bend,normal=normal,obstacle=obstacle,selfContacts=self,otherArmContacts=otherArm,idleBoundaryContacts=idleBoundary,trialLinks=n,targetDistance=Vector3.Distance(start,end)};}
                    // Keep the same fold across small facing and target changes. The history
                    // seed still passes the current contact, bend and socket-clearance checks.
                    if (candidate == 0 && boundedIdle && previousCount == n && !blocked) break;
                    // Fast path when the history/preferred route is already feasible.
                    if(candidate==0&&!blocked&&error<.0005f&&(departure<.01f||!boundedIdle&&preserveIdleBend&&previousCount==n))break;
                }
                if (!result.blocked)
                {
                    System.Array.Copy(Best,previous,n+1);
                    previousCount=n;
                    previousNormal=result.normal;
                }
                else if (previousCount >= 2)
                {
                    // Reject an obstructed trial without pushing the displayed wrist through it.
                    Vector3 delta = start - previous[0];
                    bool safe = true;
                    float bend = 0;
                    for (int i = 0; i < previousCount && safe; i++)
                    {
                        Vector3 a = previous[i] + delta, b = previous[i + 1] + delta;
                        safe = !Obstructed(a, b, r, mask, ignore, out _) && IdleOutside(b) && (i!=0 || IdleDeparture(b)) && (i!=previousCount-1 || IdleEndpoint(b));
                        if (i > 0) bend = Mathf.Max(bend, Vector3.Angle(previous[i] - previous[i - 1], b - a));
                        if (i > 0 && other != null)
                            for (int j = 1; j < other.count && safe; j++)
                                safe = SegmentDistance(a, b, other.Best[j], other.Best[j + 1]) >= r * 2;
                    }
                    if (safe)
                    {
                        count = previousCount;
                        for (int i = 0; i <= count; i++) Best[i] = previous[i] + delta;
                        result.normal = previousNormal;
                        result.bend = bend;
                        result.endpointError = Vector3.Distance(Best[count], end);
                        if(boundedIdle)result.idleBoundaryContacts=0;
                    }
                }
                return result;
            }
        }
    }
}
