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
            // Unfiltered candidate measurements. Existing contact and clearance gates are unchanged.
            public float historySwingDegrees, historyMeanChord;
            public int historyLinks, selectedCandidate;
            public bool usedWristHistory;
        }
        public sealed class Workspace
        {
            public readonly Vector3[] Best;
            readonly Vector3[] trial, previous, inspectionSaved, inspectionWinner, inspectionCandidate;
            readonly float[] inspectionLengths=new float[6];
            
            readonly Collider[] overlaps=new Collider[64];
            int count, previousCount;
            Vector3 previousNormal;
            float previousPitch;
            public int Count=>count;
            // Physical meshes keep the original pitch. Only the proximal exposed span can be shorter.
            public float FirstExposedLength { get; private set; }
            public float FeedLength { get; private set; }
            public Workspace(int capacity){Best=new Vector3[capacity+1];trial=new Vector3[capacity+1];previous=new Vector3[capacity+1];inspectionSaved=new Vector3[capacity+1];inspectionWinner=new Vector3[capacity+1];inspectionCandidate=new Vector3[capacity+1];}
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
            // V5: pool item i is always the i-th segment counted from the wrist.
            // Keep these exact identities in the seed and objective, including deployment.
            void SeedWristHistory(Vector3 start, Vector3 end, int n, bool wristOnly)
            {
                Vector3 endDelta = end - previous[previousCount];
                Vector3 startDelta = start - previous[0];
                int first = Mathf.Max(1, n - previousCount);
                for (int i = first; i <= n; i++)
                {
                    int old = previousCount - (n - i);
                    Vector3 delta = wristOnly ? endDelta : Vector3.Lerp(startDelta, endDelta, i / (float)n);
                    trial[i] = previous[old] + delta;
                }
                for (int i = 1; i < first; i++) trial[i] = Vector3.Lerp(start, trial[first], i / (float)first);
                trial[0] = start; trial[n] = end;
            }

            // Deploy/recycle near the shoulder, not along the whole visible chain.
            // Retain a distal run of rigid links and fit a short proximal arc to its join.
            // The usual endpoint, bend, self/other-arm and physics checks still decide validity.
            bool SeedProximalArc(Vector3 start, Vector3 end, Vector3 preferred, float pitch,
                int n, int prefix, float maxBend, out Vector3 normal)
            {
                normal = Vector3.zero;
                if (prefix < 2 || prefix >= n || n - prefix > previousCount) return false;
                Vector3 delta = end - previous[previousCount];
                int oldJoin = previousCount - (n - prefix);
                Vector3 join = previous[oldJoin] + delta;
                Vector3 span = join - start;
                float distance = span.magnitude;
                if (distance < pitch * .01f || distance > prefix * pitch) return false;
                Vector3 dir = span / distance;
                Vector3 distal = Unit(previous[oldJoin + 1] - previous[oldJoin], dir);
                // The last proximal tangent points toward the first retained distal tangent.
                Vector3 pole = Vector3.ProjectOnPlane(-distal, dir);
                if (pole.sqrMagnitude < .000001f) pole = Vector3.ProjectOnPlane(preferred, dir);
                if (pole.sqrMagnitude < .000001f) pole = Vector3.ProjectOnPlane(Vector3.up, dir);
                if (pole.sqrMagnitude < .000001f) pole = Vector3.ProjectOnPlane(Vector3.right, dir);
                pole.Normalize();
                float step = ArcStep(distance, pitch, prefix);
                if (step * Mathf.Rad2Deg > maxBend + BendToleranceDegrees) return false;
                trial[0] = start;
                for (int i = 0; i < prefix; i++)
                {
                    float a = (prefix - 1 - 2 * i) * step * .5f;
                    trial[i + 1] = trial[i] + (dir * Mathf.Cos(a) + pole * Mathf.Sin(a)) * pitch;
                }
                // Check numerical join accuracy before appending the unchanged distal run.
                if ((trial[prefix] - join).sqrMagnitude > pitch * pitch * .00000001f) return false;
                for (int i = prefix + 1; i <= n; i++) trial[i] = previous[oldJoin + i - prefix] + delta;
                normal = Vector3.Cross(dir, pole).normalized;
                return true;
            }

            public Result Solve(Vector3 start,Vector3 end,Vector3 preferred,Vector3 up,float pitch,int n,float maxBend,int iterations,LayerMask mask,float radiusRatio,Transform ignore,Workspace other,Vector3 shoulderExitDirection=default,bool preserveIdleBend=false,Vector3 idleOutward=default,bool preferWristContinuity=false,float preferredSwingDegrees=8f, bool commitHistory=true, float continuityCapDegrees=180f, Vector3? collarStart=null)
            {
                // Leaving the experimental feed path must not reuse a partially exposed
                // first segment as an ordinary full-length history seed.
                if(commitHistory && previousCount>=2 && FirstExposedLength>0f && FirstExposedLength<pitch-.000001f)
                    previousCount=0;
                n=Mathf.Clamp(n,2,Best.Length-1);count=n;var dir=Unit(end-start,Vector3.forward);var pole=Vector3.ProjectOnPlane(preferred,dir);if(pole.sqrMagnitude<1e-8f)pole=Vector3.ProjectOnPlane(up,dir);if(pole.sqrMagnitude<1e-8f)pole=Vector3.ProjectOnPlane(Vector3.right,dir);if(pole.sqrMagnitude<1e-8f)pole=Vector3.ProjectOnPlane(Vector3.forward,dir);pole.Normalize();
                float step=ArcStep(Vector3.Distance(start,end),pitch,n),bestScore=float.PositiveInfinity;Result result=new Result{blocked=true, endpointError=float.PositiveInfinity, trialError=float.PositiveInfinity};float r=pitch*radiusRatio;
                bool boundedIdle=idleOutward.sqrMagnitude>.5f;
                Vector3 idleUp=Vector3.up;
                Vector3 idleOrigin=collarStart.HasValue?collarStart.Value:start;
                if(boundedIdle)idleOutward.Normalize();
                // The shell is ignored by external physics queries. Use a conservative
                // socket-side half-space and height ceiling for cosmetic idle only.
                bool IdleOutside(Vector3 point) => !boundedIdle ||
                    (Vector3.Dot(point-idleOrigin,idleOutward)>=-pitch*.015f && Vector3.Dot(point-idleOrigin,idleUp)<=pitch*.20f);
                bool IdleDeparture(Vector3 point) => !boundedIdle || shoulderExitDirection.sqrMagnitude<.5f ||
                    Vector3.Dot((collarStart.HasValue?start-idleOrigin:point-start).normalized,shoulderExitDirection)>=.20f;
                bool IdleEndpoint(Vector3 point) => !boundedIdle || Vector3.Dot(point-idleOrigin,idleOutward)>=pitch*.32f;
                Vector3 restTranslation = start - previous[0];
                bool translatedRest = preserveIdleBend && previousCount == n &&
                    (end - previous[n] - restTranslation).sqrMagnitude < 0.0000000025f;
                // Keep the prior implementation for idle, manual and uncalibrated history.
                bool wristHistory = preferWristContinuity && (!boundedIdle || !commitHistory) && previousCount >= 2 &&
                    Mathf.Abs(previousPitch - pitch) <= Mathf.Max(.000001f, pitch * .00001f);
                bool analyticTwo = !commitHistory && wristHistory && n == 2;
                int candidates = (wristHistory ? 19 : boundedIdle ? 16 : 13) + (analyticTwo ? 1 : 0);
                // Original arc seeds remain available; V5 adds two history seeds and four
                // proximal-only joins. No temporal smoothing of the solved endpoint.
                for(int order=0;order<candidates;order++){
                    bool exactTwo = analyticTwo && order == 0;
                    int slot = order - (analyticTwo ? 1 : 0);
                    int candidate = exactTwo ? 19 : wristHistory ? (slot == 0 ? 0 : slot <= 4 ? slot + 14 :
                        slot == 5 ? 14 : slot == 6 ? 13 : slot - 6) : slot;
                    float angle=candidate==0 || exactTwo?0:((candidate+1)/2)*45*(candidate%2==1?1:-1);
                    var p=Quaternion.AngleAxis(angle,dir)*pole;
                    // The two-link circle has a closed-form closest distal tangent.
                    // Avoid quantizing its bend plane to a 45-degree candidate grid.
                    if (exactTwo)
                    {
                        var optimal = Vector3.ProjectOnPlane(previous[previousCount-1]-previous[previousCount], dir);
                        if (optimal.sqrMagnitude > 1e-10f) p=optimal.normalized;
                    }
                    var normal=Vector3.Cross(dir,p).normalized;
                    trial[0]=start;
                    for(int i=0;i<n;i++){float a=(n-1-2*i)*step*.5f;trial[i+1]=trial[i]+(dir*Mathf.Cos(a)+p*Mathf.Sin(a))*pitch;}
                    bool safeSeed = boundedIdle && !wristHistory && candidate>=13;
                    bool proximalSeed = wristHistory && candidate >= 15 && !exactTwo;
                    bool wristSeed = wristHistory && !translatedRest && (candidate == 0 || candidate == 14);
                    bool legacyHistorySeed = previousCount >= 2 && (candidate == 0 || wristHistory && candidate == 13);
                    if (proximalSeed)
                    {
                        int prefix = Mathf.Max(2, n - previousCount + 1) + candidate - 15;
                        if (!SeedProximalArc(start, end, preferred, pitch, n, prefix, maxBend, out normal)) continue;
                    }
                    else if (wristSeed)
                    {
                        SeedWristHistory(start, end, n, candidate == 14);
                        if (previousNormal.sqrMagnitude > .5f) normal = previousNormal;
                    }
                    else if (safeSeed)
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
                    else if(legacyHistorySeed){
                        // Resample the prior path when link count changes; endpoint-relative correction preserves its bend history.
                        for(int i=1;i<n;i++){float t=i/(float)n;float old=t*previousCount;int j=Mathf.Min(previousCount-1,Mathf.FloorToInt(old));trial[i]=Vector3.Lerp(previous[j],previous[j+1],old-j)+Vector3.Lerp(start-previous[0],end-previous[previousCount],t);}
                    }
                    else if(candidate>=9 && !exactTwo){for(int i=1;i<n;i++)trial[i]+=normal*(Mathf.Sin(i*Mathf.PI*2/n)*pitch*1.5f);}
                    // FABRIK with hard per-joint turn restriction on the forward pass. Ends are measured, never faked.
                    if(!safeSeed && !proximalSeed && !exactTwo && !(candidate == 0 && translatedRest) &&
                        (legacyHistorySeed||wristSeed||candidate>=9||step*Mathf.Rad2Deg>maxBend)){
                        for(int k=0;k<iterations;k++){
                            trial[n]=end;for(int i=n-1;i>=0;i--)trial[i]=trial[i+1]+Unit(trial[i]-trial[i+1],-dir)*pitch;
                            trial[0]=start;for(int i=0;i<n;i++){var t=Unit(trial[i+1]-trial[i],dir);if(i>0){var prev=Unit(trial[i]-trial[i-1],dir);t=Vector3.RotateTowards(prev,t,maxBend*Mathf.Deg2Rad,0);}trial[i+1]=trial[i]+t*pitch;}
                            if((trial[n]-end).sqrMagnitude<1e-10f)break;
                        }
                    }
                    float error=Vector3.Distance(trial[n],end),bend=0,continuity=0;
                    float minTangentDot = 1f, chordSum = 0f;
                    int matchedLinks = 0;
                    int collisions=0,self=0,otherArm=0,idleBoundary=0;
                    Collider obstacle=null;
                    for(int i=0;i<n;i++){
                        if(i>0)bend=Mathf.Max(bend,Vector3.Angle(trial[i]-trial[i-1],trial[i+1]-trial[i]));
                        if(Obstructed(trial[i],trial[i+1],r,mask,ignore,out var collider)){collisions++;if(!obstacle)obstacle=collider;}
                        for(int j=0;j<i-2;j++)if(SegmentDistance(trial[i],trial[i+1],trial[j],trial[j+1])<r*2)self++;
                        if(other!=null&&i>0)for(int j=1;j<other.count;j++)if(SegmentDistance(trial[i],trial[i+1],other.Best[j],other.Best[j+1])<r*2)otherArm++;
                        if(wristHistory)
                        {
                            int old = previousCount - n + i;
                            if (old >= 0 && old < previousCount)
                            {
                                Vector3 before = Unit(previous[old + 1] - previous[old], dir);
                                Vector3 after = Unit(trial[i + 1] - trial[i], dir);
                                float dot = Mathf.Clamp(Vector3.Dot(before, after), -1f, 1f);
                                minTangentDot = Mathf.Min(minTangentDot, dot);
                                chordSum += 1f - dot;
                                Vector3 prior = (previous[old] + previous[old + 1]) * .5f +
                                    Vector3.Lerp(start - previous[0], end - previous[previousCount], (i + .5f) / n);
                                continuity += ((trial[i] + trial[i + 1]) * .5f - prior).sqrMagnitude / (pitch * pitch);
                                matchedLinks++;
                            }
                        }
                        else if(previousCount>=2){float old=i/(float)n*previousCount;int j=Mathf.Min(previousCount-1,Mathf.FloorToInt(old));Vector3 prior=Vector3.Lerp(previous[j],previous[j+1],old-j)+Vector3.Lerp(start-previous[0],end-previous[previousCount],i/(float)n);continuity+=(trial[i]-prior).sqrMagnitude/(pitch*pitch);}
                    }
                    if(collarStart.HasValue)
                    {
                        // The exposed first segment slides on the collar axis. Its
                        // rigid mesh extends one pitch backwards from the distal end.
                        Vector3 collarAxis=(start-collarStart.Value).normalized;
                        bend=Mathf.Max(bend,Vector3.Angle(collarAxis,trial[1]-start));
                        if(Obstructed(start-collarAxis*pitch,start,r,mask,ignore,out var feedObstacle))
                        { collisions++; if(!obstacle) obstacle=feedObstacle; }
                        for(int j=2;j<n;j++)
                            if(SegmentDistance(collarStart.Value,start,trial[j],trial[j+1])<r*2f)self++;
                        if(other!=null)for(int j=1;j<other.count;j++)
                            if(SegmentDistance(collarStart.Value,start,other.Best[j],other.Best[j+1])<r*2f)otherArm++;
                        if(boundedIdle && !IdleOutside(start))idleBoundary++;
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
                    float swing = matchedLinks > 0 ? Mathf.Acos(minTangentDot) * Mathf.Rad2Deg : 0f;
                    float meanChord = matchedLinks > 0 ? chordSum / matchedLinks : 0f;
                    // A preview may reject a discontinuous route, not merely penalize it.
                    // Do not publish that route or modify the persistent history.
                    if (!commitHistory && (!wristHistory || matchedLinks == 0 || swing > continuityCapDegrees)) continue;
                    if (wristHistory && matchedLinks > 0)
                    {
                        // Penalize the largest real continuing-link swing, not just the
                        // average point motion. Clear routes always outrank blocked routes.
                        float swingRatio = swing / 180f;
                        score += 180f * swingRatio * swingRatio + 35f * meanChord +
                            2f * Mathf.Min(10f, continuity / matchedLinks);
                        // Do not let an arbitrary plane-normal sign reverse axial roll.
                        if (previousNormal.sqrMagnitude > .5f && Vector3.Dot(normal, previousNormal) < 0f) normal = -normal;
                    }
                    // Never prefer an unsafe idle trial over a clear stand-off pose
                    // merely because it is nearer the requested cosmetic endpoint.
                    if(boundedIdle && collisions>0)score+=100000000f;
                    if (!wristHistory ? score < bestScore :
                        (score < bestScore && (float.IsPositiveInfinity(bestScore) || !blocked || result.blocked)) ||
                        (!blocked && result.blocked))
                    {
                        bestScore=score;System.Array.Copy(trial,Best,n+1);
                        result=new Result{blocked=blocked,endpointError=error,trialError=error,bend=bend,normal=normal,obstacle=obstacle,selfContacts=self,otherArmContacts=otherArm,idleBoundaryContacts=idleBoundary,trialLinks=n,targetDistance=Vector3.Distance(start,end),
                            historySwingDegrees=swing,historyMeanChord=meanChord,historyLinks=matchedLinks,selectedCandidate=candidate,usedWristHistory=wristHistory};
                    }
                    // Keep the same fold across small facing and target changes. The history
                    // seed still passes the current contact, bend and socket-clearance checks.
                    if (commitHistory && candidate == 0 && boundedIdle && previousCount == n && !blocked) break;
                    // Fast path when the history/preferred route is already feasible.
                    if (!wristHistory && candidate==0&&!blocked&&error<.0005f&&(departure<.01f||!boundedIdle&&preserveIdleBend&&previousCount==n))break;
                    // Feasibility alone is not a native-animation fast path. Require a
                    // small measured continuing-link swing before skipping alternatives.
                    if (wristHistory && !blocked && error < .0005f && result.selectedCandidate == candidate &&
                        swing <= Mathf.Clamp(preferredSwingDegrees, 2f, 20f) &&
                        (previousCount == n && candidate == 0 || proximalSeed && departure < .08f)) break;
                }
                if (!result.blocked && commitHistory)
                {
                    System.Array.Copy(Best,previous,n+1);
                    previousCount=n;
                    previousPitch=pitch;
                    previousNormal=result.normal;
                    FirstExposedLength=pitch; FeedLength=n*pitch;
                }
                else if (result.blocked && commitHistory && previousCount >= 2)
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
                if(commitHistory){FirstExposedLength=pitch;FeedLength=count*pitch;}
                return result;
            }

            // Conservative external sweep of each physical link, including the part
            // inserted into the collar. Intermediate capsule inflation bounds the
            // sampled endpoint translation and a small rotation arc. This is not
            // a rendered-mesh self-intersection or collar-occlusion certificate.
            private bool InspectionSweepClear(int oldCount,int newCount,float pitch,float newExposure,
                Vector3 start,Vector3 exit,LayerMask mask,float radiusRatio,Transform ignore)
            {
                if(mask.value==0)return true;
                float radius=pitch*radiusRatio;
                for(int id=0;id<Mathf.Max(oldCount,newCount);id++)
                {
                    int oi=oldCount-1-id,ni=newCount-1-id;
                    Vector3 a,b,c,d;
                    if(oi>=0)
                    {
                        a=inspectionSaved[oi];b=inspectionSaved[oi+1];
                        if(oi==0 && FirstExposedLength<pitch-.000001f)a=b-Unit(b-a,exit)*pitch;
                    }
                    else{b=inspectionSaved[0];a=b-exit*pitch;}
                    if(ni>=0)
                    {
                        c=inspectionCandidate[ni];d=inspectionCandidate[ni+1];
                        if(ni==0 && newExposure<pitch-.000001f)c=d-Unit(d-c,exit)*pitch;
                    }
                    else{d=start;c=d-exit*pitch;}
                    float travel=Mathf.Max(Vector3.Distance(a,c),Vector3.Distance(b,d));
                    float turn=Vector3.Angle(b-a,d-c)*Mathf.Deg2Rad;
                    float margin=travel*.125f+pitch*.5f*(1f-Mathf.Cos(turn*.5f));
                    // Include the destination and three intermediate poses. No
                    // sweep is skipped merely because a link is newly exposed.
                    for(int sample=1;sample<=4;sample++)
                    {
                        float t=sample*.25f;
                        if(Obstructed(Vector3.Lerp(a,c,t),Vector3.Lerp(b,d,t),radius+margin,mask,ignore,out _))return false;
                    }
                }
                return true;
            }


            // V6: bounded, allocation-free after first use, receding-horizon planning.
            // No preview writes the live chain. Future physics is a static-world estimate.
            Workspace predictivePrimary, predictiveAlternative, predictiveFuture;
            public int PredictiveAttempts { get; private set; }
            // 0=not attempted, 1=local only, 2=next step feasible, 3=next step blocked,
            // 4=no admissible current step. These are not motion certification results.
            public int PredictiveState { get; private set; }
            public float PredictiveMilliseconds { get; private set; }
            public float PredictiveSwing { get; private set; }
            void CopyPoseTo(Workspace dst)
            {
                dst.count=count; dst.previousCount=previousCount; dst.previousPitch=previousPitch;
                dst.previousNormal=previousNormal; dst.FirstExposedLength=FirstExposedLength; dst.FeedLength=FeedLength;
                System.Array.Copy(Best,dst.Best,count+1);
                System.Array.Copy(previous,dst.previous,previousCount+1);
            }
            // Exposed geometry only. Inserted rigid mesh still needs collar fit review.
            void SegmentAt(int id, Workspace next, float t, out Vector3 a, out Vector3 b)
            {
                int i=count-1-id, j=next.count-1-id;
                Vector3 x=i>=0?Best[i]:Best[0], y=i>=0?Best[i+1]:Best[0];
                Vector3 u=j>=0?next.Best[j]:next.Best[0], v=j>=0?next.Best[j+1]:next.Best[0];
                a=Vector3.Lerp(x,u,t); b=Vector3.Lerp(y,v,t);
            }
            bool V6TransitionClear(Workspace next, Workspace other, float pitch, float radiusRatio,
                float bendLimit, float swingCap, out float peak)
            {
                peak=0f;
                if(next.count<2 || Mathf.Abs(next.count-count)>1) return false;
                for(int i=0;i<next.count;i++)
                {
                    Vector3 d=next.Best[i+1]-next.Best[i];
                    float expected=i==0?next.FirstExposedLength:pitch;
                    if(float.IsNaN(d.sqrMagnitude)||float.IsInfinity(d.sqrMagnitude)||
                        expected<=0f || Mathf.Abs(d.magnitude-expected)>.001f) return false;
                    if(i>0 && Vector3.Angle(next.Best[i]-next.Best[i-1],d)>bendLimit+BendToleranceDegrees) return false;
                    int old=count-next.count+i;
                    if(old>=0 && old<count)peak=Mathf.Max(peak,Vector3.Angle(Best[old+1]-Best[old],d));
                }
                if(peak>swingCap+BendToleranceDegrees)return false;
                // Sample swept exposed chains. Existing V5.1 external capsule sweeps
                // still run on every candidate. Adjacent/collar joints are excluded.
                // This is sampled centerline clearance, not surface collision proof.
                float separation=2f*pitch*radiusRatio;
                int total=Mathf.Max(count,next.count);
                for(int k=1;k<=4;k++)
                {
                    float t=k*.25f;
                    for(int id=0;id<total;id++)
                    {
                        SegmentAt(id,next,t,out var a,out var b);
                        if((a-b).sqrMagnitude<1e-10f)continue;
                        for(int j=id+3;j<total;j++)
                        {
                            SegmentAt(j,next,t,out var c,out var d);
                            if((c-d).sqrMagnitude>1e-10f && SegmentDistance(a,b,c,d)<separation)return false;
                        }
                        if(other!=null && id<total-1)
                            for(int j=1;j<other.count;j++)
                                if(SegmentDistance(a,b,other.Best[j],other.Best[j+1])<separation)return false;
                    }
                }
                return true;
            }
            public bool TryAdvancePredictive(Vector3 start,Vector3 requested,Vector3 goal,Vector3 preferred,
                Vector3 up,float pitch,float maxBend,int iterations,LayerMask mask,float radiusRatio,
                Transform ignore,Workspace other,Vector3 exit,Vector3 finalIdleOutward,float swingCap,float dt,
                out Result result)
            {
                result=new Result{blocked=true,endpointError=float.PositiveInfinity};
                PredictiveAttempts=0;PredictiveState=4;PredictiveSwing=0f;
                long began=System.Diagnostics.Stopwatch.GetTimestamp();
                try
                {
                    if(count<2 || dt<=0f || dt>.051f || pitch<=.0001f)return false;
                    if(predictivePrimary==null)
                    {
                        predictivePrimary=new Workspace(Best.Length-1);
                        predictiveAlternative=new Workspace(Best.Length-1);
                        predictiveFuture=new Workspace(Best.Length-1);
                    }
                    bool Advance(Workspace w,Vector3 target,float feedBias,out Result r)
                    {
                        PredictiveAttempts++;
                        return w.TryAdvanceInspection(start,target,preferred,up,pitch,maxBend,iterations,mask,
                            radiusRatio,ignore,other,exit,finalIdleOutward,swingCap,dt,out r,feedBias);
                    }
                    CopyPoseTo(predictivePrimary);
                    bool ok=Advance(predictivePrimary,requested,0f,out var first);
                    float firstSwing=0f;
                    ok=ok && V6TransitionClear(predictivePrimary,other,pitch,radiusRatio,maxBend,swingCap,out firstSwing);
                    Workspace chosen=ok?predictivePrimary:null;
                    Result chosenResult=first;float chosenSwing=firstSwing;
                    // Look ahead only near count boundaries, a bend limit, or a rejected current step.
                    // The next request is limited to a single small forward increment.
                    float frac=FeedLength/pitch-Mathf.Floor(FeedLength/pitch);
                    bool critical=!ok || predictivePrimary.count!=count || frac<.12f || frac>.88f || firstSwing>swingCap*.72f;
                    Vector3 future=Vector3.MoveTowards(requested,goal,Mathf.Min(1.4f*dt,pitch*.20f));
                    float minimum=2f*pitch*Mathf.Cos(Mathf.Clamp(maxBend,30f,120f)*.5f*Mathf.Deg2Rad);
                    bool forecast=critical && (future-requested).sqrMagnitude>1e-8f &&
                        Vector3.Distance(start,future)>=minimum;
                    bool Predict(Workspace current)
                    {
                        current.CopyPoseTo(predictiveFuture);
                        return Advance(predictiveFuture,future,0f,out _) &&
                            current.V6TransitionClear(predictiveFuture,other,pitch,radiusRatio,maxBend,swingCap,out _);
                    }
                    bool predicted=ok && forecast && Predict(predictivePrimary);
                    if(!ok || forecast && !predicted)
                    {
                        // Give the feed a different slack target, but never relax swing or clearance.
                        CopyPoseTo(predictiveAlternative);
                        float bias=Vector3.Distance(start,goal)>Vector3.Distance(start,Best[count])? .32f : -.12f;
                        Vector3 alternate=Vector3.Lerp(Best[count]+start-Best[0],requested,.72f);
                        if(Advance(predictiveAlternative,alternate,bias,out var second) &&
                            V6TransitionClear(predictiveAlternative,other,pitch,radiusRatio,maxBend,swingCap,out var swing))
                        {
                            bool alternateFuture=forecast && Predict(predictiveAlternative);
                            if(chosen==null || alternateFuture && !predicted)
                            {chosen=predictiveAlternative;chosenResult=second;chosenSwing=swing;predicted=alternateFuture;}
                        }
                    }
                    if(chosen==null)return false;
                    // Commit exactly the evaluated current pose, never the future pose.
                    chosen.CopyPoseTo(this);result=chosenResult;
                    PredictiveSwing=chosenSwing;PredictiveState=!forecast?1:predicted?2:3;
                    return true;
                }
                finally {PredictiveMilliseconds=(float)((System.Diagnostics.Stopwatch.GetTimestamp()-began)*1000.0/System.Diagnostics.Stopwatch.Frequency);}
            }

            // V5.1 collar feed: persistent wrist-side identities, continuous exposed
            // length, and atomic candidate selection. Only the inspected hand uses this.
            // A partial proximal link is a full rigid mesh inserted into the collar.
            public bool TryAdvanceInspection(Vector3 start, Vector3 requested, Vector3 preferred,
                Vector3 up, float pitch, float maxBend, int iterations, LayerMask mask,
                float radiusRatio, Transform ignore, Workspace other, Vector3 exit,
                Vector3 finalIdleOutward, float swingCap, float dt, out Result result, float feedBias=0f)
            {
                result=new Result{blocked=true,endpointError=float.PositiveInfinity};
                int oldCount=count;
                if(oldCount<2 || previousCount!=oldCount || exit.sqrMagnitude<.5f ||
                    Mathf.Abs(previousPitch-pitch)>Mathf.Max(.000001f,pitch*.00001f))return false;
                exit.Normalize();
                System.Array.Copy(Best,inspectionSaved,oldCount+1);
                Vector3 priorEnd=inspectionSaved[oldCount]+start-inspectionSaved[0];
                int capacity=Best.Length-1;
                float previousFeed=Mathf.Clamp(FeedLength,2f*pitch,capacity*pitch);
                float feedStep=Mathf.Min(pitch*.30f,2.2f*Mathf.Max(0f,dt));
                if(feedStep<=0f)return false;
                // Try smaller endpoint moves if the requested one cannot be solved.
                for(int attempt=0;attempt<3;attempt++)
                {
                    float fraction=attempt==0?1f:attempt==1?.5f:.25f;
                    Vector3 end=Vector3.Lerp(priorEnd,requested,fraction);
                    float distance=Vector3.Distance(start,end);
                    // Small slack avoids operating exactly at the straight-arm singularity.
                    float wanted=Mathf.Clamp(distance+pitch*Mathf.Clamp(.18f+feedBias,.04f,.50f),2f*pitch,capacity*pitch);
                    if(finalIdleOutward.sqrMagnitude>.5f)wanted=2f*pitch;
                    float toward=Mathf.MoveTowards(previousFeed,wanted,feedStep);
                    float score=float.PositiveInfinity, chosenExposure=0f, chosenFeed=0f;
                    int chosen=0;
                    Result chosenResult=default;
                    // Continuous length candidates, not abrupt whole-link count changes.
                    for(int clear=0;clear<inspectionLengths.Length;clear++)inspectionLengths[clear]=float.NegativeInfinity;
                    for(int choice=0;choice<6;choice++)
                    {
                        float proposed=choice==0?toward:choice==1?previousFeed:choice==2?previousFeed+feedStep:
                            choice==3?previousFeed-feedStep:choice==4?Mathf.Lerp(previousFeed,toward,.5f):
                            Mathf.MoveTowards(previousFeed,Mathf.Round(previousFeed/pitch)*pitch,feedStep);
                        proposed=Mathf.Clamp(proposed,2f*pitch,capacity*pitch);
                        // Snap a sub-millimetre boundary to its exact integer representation.
                        float nearest=Mathf.Round(proposed/pitch)*pitch;
                        if(Mathf.Abs(proposed-nearest)<pitch*.001f)proposed=nearest;
                        if(Mathf.Abs(proposed-previousFeed)>feedStep+pitch*.0011f)continue;
                        bool duplicate=false;
                        for(int earlier=0;earlier<choice;earlier++)
                            if(Mathf.Abs(proposed-inspectionLengths[earlier])<pitch*.0001f){duplicate=true;break;}
                        inspectionLengths[choice]=proposed;
                        if(duplicate)continue;
                        int full=Mathf.Clamp(Mathf.FloorToInt(proposed/pitch+.00001f),2,capacity);
                        float partial=Mathf.Max(0f,proposed-full*pitch);
                        if(partial<pitch*.0005f)partial=0f;
                        bool feeding=partial>0f;
                        int total=full+(feeding?1:0);
                        if(total>capacity || Mathf.Abs(total-oldCount)>1)continue;
                        Vector3 distalStart=start+(feeding?exit*partial:Vector3.zero);
                        if(Vector3.Distance(distalStart,end)>full*pitch+.000001f)continue;
                        // The added first link may itself be a continuing physical ID.
                        float prefixSwing=0f;
                        int oldPrefix=previousCount-total;
                        bool prefixContinues=feeding && oldPrefix>=0 && oldPrefix<previousCount;
                        if(prefixContinues)
                        {
                            prefixSwing=Vector3.Angle(previous[oldPrefix+1]-previous[oldPrefix],exit);
                            if(prefixSwing>swingCap)continue;
                        }
                        var test=Solve(distalStart,end,preferred,up,pitch,full,maxBend,iterations,mask,
                            radiusRatio,ignore,other,exit,false,finalIdleOutward,true,
                            Mathf.Min(8f,swingCap),false,swingCap,feeding?(Vector3?)start:null);
                        if(test.blocked || test.historyLinks<1 || test.endpointError>.002f)continue;
                        if(prefixContinues)
                        {
                            test.historySwingDegrees=Mathf.Max(test.historySwingDegrees,prefixSwing);
                            test.historyMeanChord=(test.historyMeanChord*test.historyLinks+1f-Mathf.Cos(prefixSwing*Mathf.Deg2Rad))/(test.historyLinks+1);
                            test.historyLinks++;
                        }
                        float cost=test.historySwingDegrees+28f*Mathf.Abs(proposed-wanted)/pitch+
                            3f*Mathf.Abs(proposed-previousFeed)/pitch+test.historyMeanChord*5f;
                        if(cost<score)
                        {
                            float exposure=feeding?partial:pitch;
                            if(feeding)
                            {
                                inspectionCandidate[0]=start;
                                System.Array.Copy(Best,0,inspectionCandidate,1,full+1);
                            }
                            else System.Array.Copy(Best,inspectionCandidate,total+1);
                            if(!InspectionSweepClear(oldCount,total,pitch,exposure,start,exit,mask,radiusRatio,ignore))continue;
                            score=cost; chosen=total; chosenResult=test;
                            chosenExposure=exposure;chosenFeed=full*pitch+partial;
                            System.Array.Copy(inspectionCandidate,inspectionWinner,total+1);
                        }
                        if(choice==0 && chosen>0 && test.historySwingDegrees<=Mathf.Min(8f,swingCap))break;
                    }
                    if(chosen>0)
                    {
                        count=chosen;previousCount=chosen;previousPitch=pitch;previousNormal=chosenResult.normal;
                        FirstExposedLength=chosenExposure;FeedLength=chosenFeed;
                        System.Array.Copy(inspectionWinner,Best,chosen+1);
                        System.Array.Copy(inspectionWinner,previous,chosen+1);
                        result=chosenResult;result.trialLinks=chosen;
                        return true;
                    }
                }
                // Keep the displayed geometry. No failed preview contaminates history.
                // This is not a fresh clearance pass if the world has changed.
                count=oldCount;System.Array.Copy(inspectionSaved,Best,oldCount+1);
                return false;
            }
        }
    }
}
