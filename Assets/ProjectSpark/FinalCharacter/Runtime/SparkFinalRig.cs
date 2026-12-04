using System;
using UnityEngine;
using ProjectSpark.SparkV5.Pro;

namespace ProjectSpark.FinalCharacter
{
    // Visual compatibility rig: existing native action owners remain authoritative.
    [DisallowMultipleComponent, DefaultExecutionOrder(2000)]
    public sealed class SparkFinalRig : MonoBehaviour
    {
        [Serializable] public sealed class Joint
        {
            public Transform visual, driver;
            public Quaternion rest, driverRest;
            public Vector3 axis = Vector3.right;
            public int finger;
            public float driverGain = 1f;
            public float restBias;
            [Range(0, 100)] public float limit = 75;
            [Range(0, 1)] public float manualCurl;
            [Range(-1, 1)] public float manualSpread;
            [NonSerialized] public Vector3 spreadAxis;
            [NonSerialized] public float spreadLimit;
            public Quaternion ManualRotation(float curl)
            {
                var bend = Quaternion.AngleAxis(Mathf.Clamp01(curl) * limit, axis);
                return spreadLimit > 0f ? rest * Quaternion.AngleAxis(manualSpread * spreadLimit, spreadAxis) * bend : rest * bend;
            }
            public void Pose(bool manual, float dt, float nativeClosure = -1f)
            {
                if (!visual) return;
                float a = manual ? manualCurl * limit : driver ? Mathf.Clamp(restBias - driverGain * Mathf.DeltaAngle(0, (Quaternion.Inverse(driverRest)*driver.localRotation).eulerAngles.x), 0, limit) : restBias;
                if (!manual && nativeClosure >= 0) a = Mathf.Lerp(a, Mathf.Clamp01(nativeClosure) * limit * (finger == 0 ? .72f : .88f), .65f);
                var desired = manual ? ManualRotation(manualCurl) : rest * Quaternion.AngleAxis(a, axis);
                float smoothing = 1f - Mathf.Exp(-16f * dt);
                visual.localRotation = Quaternion.RotateTowards(visual.localRotation,
                    Quaternion.Slerp(visual.localRotation, desired, smoothing), 360f * dt);
            }
        }
        [Serializable] public sealed class Arm
        {
            public string side;
            public Transform shoulder, elbowDriver, wristDriver, hand, indexTip, thumbTip, legacyGrip, legacyIndex, legacyThumb;
            public Transform[] links;
            public Vector3[] linkRestScales;
            public Transform[] fingerTips;
            public Vector3 contactOffset;
            public bool alignNativeContact = true;
            [Range(2,64)] public int manualMinimumLinks = 2;
            public Joint[] joints;
            public Quaternion wristOffset;
            public Vector3 restWristLocal, manualPosition;
            public Vector3 manualEuler;
            public bool manual;
            public float pitch;
            [NonSerialized] public int activeLinks;
            [NonSerialized] public float endpointError, gripError, bendDegrees;
            [NonSerialized] public bool capacityExceeded;
            [NonSerialized] public Vector3 bend;
            [NonSerialized] public Vector3 manualVelocity;
            [NonSerialized] public bool wasManual, returningToDriver;
            [NonSerialized] public Vector3[] points;
            [NonSerialized] public SparkFinalChainSolver.Workspace solver;
            [NonSerialized] public bool clearanceBlocked;
            [NonSerialized] public SparkFinalChainSolver.Result latestSolve;
            [NonSerialized] public float apertureError, aperture, desiredAperture, maximumJointChange;
            [NonSerialized] public int topologyChanges;
            [NonSerialized] public float endpointJump, peakEndpointJump, peakLinkTurn;
            [NonSerialized] public int sampleFrame, blockedFrames;
            [NonSerialized] public bool sampleValid;
            [NonSerialized] public Vector3 previousShoulder;
            [NonSerialized] public Vector3 lastEndpoint;
            [NonSerialized] public bool sampledEndpoint;
        }
        public SparkProCharacter character;
        public SparkTelescopicArms nativeArms;
        public Transform visualRoot, body, headDriver;
        public Quaternion bodyOffset;
        public Vector3 bodyPositionOffset;
        public Renderer[] legacyRenderers;
        public Arm left, right;
        public SparkFinalFace face;
        [Min(.1f)] public float manualSpeed = 1.5f;
        [Min(.01f)] public float manualSmooth = .14f;
        public bool manualPreview;
        public bool enforceLegacySuppression = true;
        [Range(30,120)] public float maximumLinkBend = 85;
        public LayerMask obstructionLayers;
        [Range(.05f,.45f)] public float linkClearanceRatio=.20f;
        [Range(4,32)] public int solverIterations=16;
        [Range(0,1)] public float nativeGripFit=.65f;
        public bool fitNativeGrip=true;
        public bool checkOtherArm=true;
        public enum HandPose { Relaxed, Open, Pinch, Grasp, Point, Press, Hold, OK, Present, Stop }
        public string Status => $"L {left?.activeLinks} links / R {right?.activeLinks} links; visual contact errors L {left?.gripError:F3} R {right?.gripError:F3}";
        public Arm GetArm(bool isLeft) => isLeft ? left : right;
        public bool NativeOwnsArm(bool isLeft)=>nativeArms && nativeArms.OwnsPose(isLeft?SparkTelescopicArms.ManipulatorSide.Left:SparkTelescopicArms.ManipulatorSide.Right);
        void Awake()
        {
            if (!character) character = GetComponent<SparkProCharacter>();
            if (!nativeArms) nativeArms = GetComponent<SparkTelescopicArms>();
            BindContactAxes();
        }

        internal void BindContactAxes()
        {
            BindSpread(left);
            BindSpread(right);
        }

        private static void BindSpread(Arm arm)
        {
            if (arm?.joints == null || !arm.hand || !arm.indexTip || !arm.thumbTip) return;
            var normal = Vector3.Cross(arm.indexTip.position - arm.hand.position, arm.thumbTip.position - arm.hand.position).normalized;
            if (normal.sqrMagnitude < .5f) normal = arm.hand.up;
            if (arm.side == "L") normal = -normal;
            int seen = 0;
            foreach (var joint in arm.joints)
            {
                if (joint == null || !joint.visual) continue;
                int digit = 1 << joint.finger;
                if ((seen & digit) != 0) continue;
                seen |= digit;
                joint.spreadAxis = joint.visual.InverseTransformDirection(normal).normalized;
                joint.spreadLimit = joint.finger == 0 ? 24f : 13f;
            }
        }
        void LateUpdate() => Evaluate(Mathf.Clamp(Time.unscaledDeltaTime, 0, .05f));
        public void Evaluate(float dt)
        {
            if (!visualRoot || !character || left == null || right == null) return;
            // Preserve logical rig and colliders; only suppress its old rendering.
            if (enforceLegacySuppression && legacyRenderers != null) foreach (var r in legacyRenderers) if (r) r.forceRenderingOff = true;
            if (headDriver && body)
            {
                body.position = headDriver.TransformPoint(bodyPositionOffset);
                body.rotation = headDriver.rotation * bodyOffset;
            }
            Apply(left, dt); Apply(right, dt);
        }
        void Apply(Arm a, float dt)
        {
            a.sampleValid=false;
            if (!a.hand || !a.shoulder || !a.wristDriver || a.links == null || a.links.Length < 2 || a.pitch <= .0001f) return;
            var side = a.side == "L" ? SparkTelescopicArms.ManipulatorSide.Left : SparkTelescopicArms.ManipulatorSide.Right;
            bool nativeOwned = nativeArms && nativeArms.OwnsPose(side);
            bool manual = manualPreview && a.manual && !nativeOwned && (!character || !character.WarningActive);
            if (!manual && a.wasManual && !nativeOwned) a.returningToDriver = true;
            if (manual || nativeOwned) a.returningToDriver = false;
            a.wasManual = manual;
            bool blendMotion = manual || a.returningToDriver;
            float closure = nativeOwned ? nativeArms.VisualGripClosure(side) : -1f;
            if (a.joints != null) foreach (var j in a.joints) if (j != null) j.Pose(manual, dt, closure);
            a.apertureError=0; a.desiredAperture=0;
            if (fitNativeGrip && nativeOwned && !manual && a.indexTip && a.thumbTip)
            {
                nativeArms.SampleNativeGrip(out var legacyAperture,out var diameter,out _,out _,out _,out _,side);
                // Match the actual authoritative grip aperture, not merely the cable diameter.
                if (legacyAperture > .0001f && diameter > .0001f && closure > .02f)
                {
                    a.desiredAperture=legacyAperture;
                    SparkFinalGripFit.Apply(a,legacyAperture,nativeGripFit,dt);
                    a.apertureError=Mathf.Abs(Vector3.Distance(a.thumbTip.position,a.indexTip.position)-legacyAperture);
                }
            }
            if(a.indexTip&&a.thumbTip)a.aperture=Vector3.Distance(a.indexTip.position,a.thumbTip.position);
            Quaternion rotation = manual ? visualRoot.rotation * Quaternion.Euler(a.manualEuler) : a.wristDriver.rotation * a.wristOffset;
            a.hand.rotation = blendMotion ? Quaternion.RotateTowards(a.hand.rotation,
                Quaternion.Slerp(a.hand.rotation, rotation, 1f - Mathf.Exp(-12f * dt)), 240f * dt) : rotation;
            Vector3 target = manual ? visualRoot.TransformPoint(a.manualPosition) : a.wristDriver.position;
            // Match visible thumb/index midpoint to the existing grip anchor while a native action owns the pose.
            // This is a presentation correction; the native solver retains gameplay ownership.
            bool native = !manual && nativeOwned;
            Vector3 goalGrip = target;
            bool indexContact = false;
            if (native && a.alignNativeContact && nativeArms.TryGetGripPosition(side, out var g) && a.indexTip && a.thumbTip)
            {
                goalGrip = g;
                indexContact = a.legacyIndex && (g-a.legacyIndex.position).sqrMagnitude < .000001f;
                Vector3 contact = indexContact ? a.indexTip.position : Vector3.Lerp(a.thumbTip.position, a.indexTip.position, .55f);
                target = g - (contact - a.hand.position) - a.hand.TransformVector(a.contactOffset);
            }
            Vector3 origin = a.shoulder.position;
            float pitch = a.pitch * Mathf.Abs(visualRoot.lossyScale.x);
            float max = pitch * a.links.Length * .999f;
            Vector3 span = target - origin;
            a.capacityExceeded = span.magnitude > max;
            if (a.capacityExceeded) target = origin + span.normalized * max;
            a.hand.position = blendMotion ? Vector3.SmoothDamp(a.hand.position, target, ref a.manualVelocity, manualSmooth, manualSpeed, Mathf.Max(dt,.0001f)) : target;
            Vector3 pole = a.elbowDriver ? a.elbowDriver.position - origin : -visualRoot.up;
            Vector3 dir = a.hand.position-origin;
            Vector3 wanted = Vector3.ProjectOnPlane(pole, dir).normalized;
            if (wanted.sqrMagnitude < .01f) wanted = Vector3.ProjectOnPlane(-visualRoot.up, dir).normalized;
            if (wanted.sqrMagnitude < .01f) wanted = Vector3.ProjectOnPlane(visualRoot.right, dir).normalized;
            a.bend = a.bend.sqrMagnitude < .01f ? wanted : Vector3.Slerp(a.bend, wanted, 1-Mathf.Exp(-10*dt));
            SolveLinks(a, origin, a.hand.position, pitch, blendMotion);
            if (a.returningToDriver && !a.clearanceBlocked && Vector3.Distance(a.hand.position, target) < .003f &&
                Quaternion.Angle(a.hand.rotation, rotation) < 2f)
            {
                a.returningToDriver = false;
                a.manualVelocity = Vector3.zero;
            }
            a.gripError = native && a.indexTip && a.thumbTip ? Vector3.Distance(goalGrip, (indexContact ? a.indexTip.position : Vector3.Lerp(a.thumbTip.position, a.indexTip.position, .55f)) + a.hand.TransformVector(a.contactOffset)) : 0;
        }
        // Fixed-length chain: choose among collision-scored constrained multi-bend candidates.
        void SolveLinks(Arm a, Vector3 start, Vector3 end, float pitch, bool manual)
        {
            if(a.solver==null)a.solver=new SparkFinalChainSolver.Workspace(a.links.Length);
            float d=Vector3.Distance(start,end);
            int min=manual?Mathf.Clamp(a.manualMinimumLinks,2,a.links.Length):2;
            int needed=Mathf.Clamp(Mathf.CeilToInt(d/pitch+.12f),min,a.links.Length);
            int n=a.activeLinks<2?needed:a.activeLinks;
            if(needed>n)n=manual?Mathf.Min(needed,n+1):needed; // native target remains authoritative; manual chain deploys one link at a time
            else if(needed<n && d<(n-1)*pitch*.90f)n=Mathf.Max(needed,n-1);
            var other=a==left?right:left;
            SparkFinalChainSolver.Result TryLinks(int count) =>
                a.solver.Solve(start,end,a.bend,visualRoot.up,pitch,count,maximumLinkBend,
                    solverIterations,obstructionLayers,linkClearanceRatio,transform,
                    checkOtherArm&&other!=null?other.solver:null);
            var result=TryLinks(n);
            if (result.blocked && !manual)
            {
                // Try a tighter arc or an extra bend while retaining the same physical clearance and link size.
                if (n > min && d < (n - 1) * pitch * .995f) result = TryLinks(n - 1);
                if (result.blocked && n < a.links.Length) result = TryLinks(n + 1);
                // Near the shoulder, the shortest chain may be unable to fold within the joint limit.
                // Add fixed-size links to make a tighter-radius set of bends, with the original sweeps.
                for (int extra = 2; result.blocked && d < pitch * 3f && extra <= 3 && n + extra <= a.links.Length; extra++)
                    result = TryLinks(n + extra);
            }
            n=a.solver.Count;
            a.latestSolve=result;
            if(n!=a.activeLinks&&a.activeLinks>0)a.topologyChanges++;
            a.activeLinks=n; a.clearanceBlocked=result.blocked; a.endpointError=result.endpointError;
            a.bendDegrees=result.bend; a.maximumJointChange=0;
            Vector3 normal=result.normal;
            for(int i=0;i<a.links.Length;i++){
                var link=a.links[i];if(!link)continue;bool on=i<n;
                // Keep each deployed link anchored by its ordinal from the wrist. Any newly
                // activated or recycled pool item is the one at the shoulder-side entry.
                if(on){int segment=n-1-i;var from=a.solver.Best[segment];var to=a.solver.Best[segment+1];var tangent=(to-from).normalized;
                    var up=Vector3.ProjectOnPlane(normal,tangent);if(up.sqrMagnitude<.0001f)up=Vector3.ProjectOnPlane(visualRoot.up,tangent);if(up.sqrMagnitude<.0001f)up=Vector3.ProjectOnPlane(visualRoot.right,tangent);
                    var q=Quaternion.LookRotation(tangent,up);if(link.gameObject.activeSelf)a.maximumJointChange=Mathf.Max(a.maximumJointChange,Quaternion.Angle(link.rotation,q));
                    link.SetPositionAndRotation((from+to)*.5f,q);
                }
                if(link.gameObject.activeSelf!=on)link.gameObject.SetActive(on);
            }
            // Keep the visible wrist attached to the chain even if the constrained route cannot reach.
            // Native contact is then measured as a visual failure, never a fabricated success.
            a.hand.position=a.solver.Best[n];
            a.endpointJump=a.sampledEndpoint?Vector3.Distance(a.hand.position-a.lastEndpoint,start-a.previousShoulder):0;
            a.peakEndpointJump=Mathf.Max(a.peakEndpointJump,a.endpointJump);a.peakLinkTurn=Mathf.Max(a.peakLinkTurn,a.maximumJointChange);
            a.lastEndpoint=a.hand.position;a.previousShoulder=start;a.sampledEndpoint=true;
            a.sampleFrame=Time.frameCount;a.sampleValid=true;a.blockedFrames=result.blocked?a.blockedFrames+1:0;
        }
        public void PreviewPose(bool leftSide, HandPose pose)
        {
            var a=GetArm(leftSide); if(a?.joints==null)return;
            manualPreview=true; a.manual=true;
            foreach(var j in a.joints)
            {
                if(j==null)continue;
                float c=.08f;
                switch(pose){case HandPose.Open: case HandPose.Present: case HandPose.Stop:c=0;break;
                case HandPose.Pinch:c=j.finger<=1?.52f:.3f;break;
                case HandPose.Grasp:c=j.finger==0?.6f:.8f;break;
                case HandPose.Point:case HandPose.Press:c=j.finger==1?0:.72f;break;
                case HandPose.Hold:c=.55f;break;
                case HandPose.OK:c=j.finger<=1?.65f:.06f;break;}
                j.manualCurl=c;
                j.manualSpread = pose switch
                {
                    HandPose.Open or HandPose.Present or HandPose.Stop => ((j.finger - 2.3f) * .22f),
                    HandPose.Pinch or HandPose.OK when j.finger == 0 => .38f,
                    HandPose.Grasp when j.finger == 0 => .18f,
                    _ => 0f
                };
            }
        }
        public void ResetManual() { manualPreview=false; if(left!=null)left.manual=false; if(right!=null)right.manual=false; }
        public void SetManualTarget(bool isLeft,Vector3 position,Quaternion rotation)
        {
            var a=GetArm(isLeft);if(a==null||!visualRoot)return;
            manualPreview=true;a.manual=true;a.manualPosition=visualRoot.InverseTransformPoint(position);a.manualEuler=(Quaternion.Inverse(visualRoot.rotation)*rotation).eulerAngles;
        }
        public void SetCurl(bool isLeft,float curl) { var a=GetArm(isLeft); if(a?.joints==null)return; foreach(var j in a.joints)j.manualCurl=Mathf.Clamp01(curl); }
    }
}
