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
            public void Pose(bool manual, bool relaxed, float dt, float nativeClosure = -1f, float idleCurl = 0f, bool naturalIdle = false)
            {
                if (!visual) return;
                float a = manual ? manualCurl * limit : driver ? Mathf.Clamp(restBias - driverGain * Mathf.DeltaAngle(0, (Quaternion.Inverse(driverRest)*driver.localRotation).eulerAngles.x), 0, limit) : restBias;
                if (!manual && nativeClosure >= 0) a = Mathf.Lerp(a, Mathf.Clamp01(nativeClosure) * limit * (finger == 0 ? .72f : .88f), .65f);
                if (relaxed) a = Mathf.Max(a, limit * (finger == 0 ? .08f : .055f + finger * .022f));
                if (!manual && nativeClosure < 0f && relaxed) a = Mathf.Clamp(a + idleCurl * limit * .19f, 0f, limit);
                if (naturalIdle && relaxed && !manual && nativeClosure < 0f)
                    a = Mathf.Clamp(limit * (finger == 0 ? .10f : .08f + .025f*finger) + idleCurl*limit*.14f, 0f, limit*.38f);
                var desired = manual ? ManualRotation(manualCurl) : rest * Quaternion.AngleAxis(a, axis);
                // Fingers and thumb have independent motion rates. Preserve the native grip's closure timing.
                float rate = nativeClosure >= 0f ? 16f : finger == 0 ? 11f : 16f - finger;
                float smoothing = 1f - Mathf.Exp(-rate * dt);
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
            [NonSerialized] internal bool sampleOwnedByNativeDriver;
            [NonSerialized] public Vector3 previousShoulder;
            [NonSerialized] public Vector3 lastEndpoint;
            [NonSerialized] public bool sampledEndpoint;
            [NonSerialized] public bool palmCalibrated;
            [NonSerialized] internal bool hasAuthoredSocket;
            [NonSerialized] internal Vector3 socketExit;
            [NonSerialized] internal Vector3 socketDirection;
            [NonSerialized] internal Vector3 palmAxisLocal;
            [NonSerialized] internal Vector3 idleOffsetLocal;
            [NonSerialized] internal bool idleOffsetReady;
            [NonSerialized] internal float nextIdleWarning, nextMotionReport;
            [NonSerialized] internal Pose hoverWrist;
            [NonSerialized] internal Vector3 hoverElbow, hoverShoulder;
            [NonSerialized] internal Quaternion[] displayedLinkRotations;
            [NonSerialized] public float maximumLinkSwing, maximumLinkTwist;
            [NonSerialized] public int continuingLinkSamples;
            // V5 evidence is keyed by the actual persistent wrist-side pool index.
            [NonSerialized] public float[] linkTurns, linkSwings, linkTwists;
            [NonSerialized] public bool[] linkContinued;
            [NonSerialized] public float sampleDeltaSeconds;
            [NonSerialized] public bool topologyChangedThisSample;
            [NonSerialized] public bool inspectionBridge, inspectionReturning, inspectionRestVerified;
            [NonSerialized] public int inspectionRejectedFrames;
            [NonSerialized] public float inspectionTargetGap, inspectionWristGap;
            [NonSerialized] public Vector3 inspectionRequested;
            [NonSerialized] public float v6RadialSpeed, v6StallSeconds;
            [NonSerialized] public bool v6Stalled;
            [NonSerialized] public int v6RejectedConsecutive;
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
        private static readonly float[] RightIndexPinch = { 10f, 19f, 13f };
        private static readonly float[] RightThumbPinch = { 29f, 29f, 17f };
        private Transform boundSocketModel;
        private SparkV5FlightController flight;
        private SparkNativeWireCinematic performer;
        private SparkSuperAbilityDirector inspectionDirector;
        [Header("Native mechanical continuity V5")]
        public bool nativeLinkContinuityV5 = true;
        [Tooltip("V5.1 bounded pose handoff for confirmed stand-off inspection only; native gripping and wiring keep V5.")]
        // Experimental until the original collar occlusion and the actual native replays are reviewed.
        public bool inspectionContinuityV51 = false;
        [Tooltip("Opt-in V6 predictive planning for confirmed inspections. Requires V5.1 and runtime collar-fit review.")]
        public bool inspectionPredictiveV6 = false;
        [Range(.5f,3f)] public float inspectionStallLimitV6=1.2f;
        internal bool V6InspectionActive => inspectionContinuityV51 && inspectionPredictiveV6;
        internal bool InspectionStalledV6(bool isLeft) => V6InspectionActive && GetArm(isLeft)!=null && GetArm(isLeft).v6Stalled;
        public bool parkInspectionSiblingV5 = true;
        [Range(60f,720f)] public float nativeLinkAxialSpeed = 240f;
        [Header("Living idle V2")]
        public bool livingIdleEnabled = true;
        [Range(.01f,.06f)] public float livingHoverAmplitude = .05f;
        [Range(0f,12f)] public float livingLookDegrees = 9f;
        [Range(0f,.04f)] public float livingHandTravel = .03f;
        [Range(2f,20f)] public float livingIdleGapMin = 6f;
        [Range(3f,30f)] public float livingIdleGapMax = 15f;
        private readonly System.Random livingRandom = new System.Random(Guid.NewGuid().GetHashCode());
        private readonly int[] livingHistory = { -1, -1, -1, -1 };
        private int livingCursor, livingProfile = -1;
        private float livingWait = 3f, livingElapsed, livingDuration, livingStrength, livingPeak, livingSign;
        private float livingYaw, livingLeft, livingRight, livingCurlL, livingCurlR, livingWristL, livingWristR;
        private static readonly string[] LivingNames = { "Look left", "Look right", "Left hand check", "Right hand check", "Both hands relax", "Room scan", "Left wrist adjustment", "Right wrist adjustment", "Staggered hand check", "Finger articulation", "Curious double glance", "Alternating hand balance" };
        public string LivingIdleStatus => showWasActive ? ExpressiveIdleStatus : livingProfile < 0 || livingProfile >= LivingNames.Length ? "Relaxed" : LivingNames[livingProfile];
        private float LivingRange(float lo, float hi) => lo + (hi-lo)*(float)livingRandom.NextDouble();
        private static float LivingEase(float x) { x = Mathf.Clamp01(x); return x*x*x*(x*(x*6f-15f)+10f); }
        private static float LivingPulse(float t, float peak) => t <= peak ? LivingEase(t/peak) : LivingEase((1f-t)/(1f-peak));
        private (Vector3 offset, float throttle) SampleLivingHover(double seconds, float height)
        {
            double t = seconds;
            // No position accumulation. Continuous low-frequency phase modulation.
            float rise = (float)(.76*Math.Sin(t*1.04719755+.24*Math.Sin(t*.119)) + .24*Math.Sin(t*.5872136));
            return (Vector3.up*(height*Mathf.Clamp(livingHoverAmplitude,.01f,.06f)*rise), .70f-.052f*rise);
        }
        private void TickLivingIdle(bool eligible, bool canLook, float dt)
        {
            livingYaw = livingLeft = livingRight = livingCurlL = livingCurlR = livingWristL = livingWristR = 0f;
            if (!eligible) { livingProfile = -1; livingWait = 3f; return; }
            if (livingProfile < 0)
            {
                livingWait -= dt;
                if (livingWait > 0f) return;
                int count = 0;
                for (int i=0;i<LivingNames.Length;i++) if (LivingEligible(i,canLook)) count++;
                if (count == 0) { livingWait = 2f; return; }
                int pick = livingRandom.Next(count);
                for (int i=0;i<LivingNames.Length;i++) if (LivingEligible(i,canLook) && pick-- == 0) { livingProfile=i; break; }
                livingHistory[livingCursor++ % livingHistory.Length] = livingProfile;
                livingDuration=LivingRange(2.4f,5.6f); livingElapsed=0f;
                livingStrength=LivingRange(.55f,1f); livingPeak=LivingRange(.35f,.65f); livingSign=livingRandom.Next(2)==0?-1f:1f;
            }
            if (!canLook && (livingProfile==0 || livingProfile==1 || livingProfile==5 || livingProfile==10)) { livingProfile=-1; livingWait=3f; return; }
            livingElapsed += dt;
            float t = Mathf.Clamp01(livingElapsed/livingDuration);
            float w=LivingPulse(t,livingPeak)*livingStrength;
            float second=LivingPulse(Mathf.Clamp01((t-.18f)/.82f),livingPeak)*livingStrength;
            switch(livingProfile)
            {
                case 0: livingYaw=-w; break;
                case 1: livingYaw=w; break;
                case 2: livingLeft=w; livingCurlL=w; livingWristL=.6f*w; break;
                case 3: livingRight=w; livingCurlR=w; livingWristR=-.6f*w; break;
                case 4: livingLeft=.4f*w; livingRight=.4f*w; livingCurlL=-w; livingCurlR=-w; break;
                case 5: livingYaw=livingSign*w*Mathf.Cos(t*Mathf.PI); break;
                case 6: livingWristL=livingSign*w; livingCurlL=.25f*w; break;
                case 7: livingWristR=livingSign*w; livingCurlR=.25f*w; break;
                case 8: livingLeft=w; livingRight=second; livingCurlL=w; livingCurlR=second; break;
                case 9: livingCurlL=w; livingCurlR=second; break;
                case 10: livingYaw=livingSign*w*Mathf.Cos(t*2f*Mathf.PI); break;
                case 11: livingLeft=w; livingRight=second; livingWristL=.5f*w; livingWristR=-.5f*second; break;
            }
            if (t>=1f) { livingProfile=-1; livingWait=LivingRange(Mathf.Max(2f,livingIdleGapMin),Mathf.Max(livingIdleGapMin,livingIdleGapMax)); }
        }
        private bool LivingEligible(int i, bool canLook)
        {
            if (!canLook && (i==0 || i==1 || i==5 || i==10)) return false;
            for(int j=0;j<livingHistory.Length;j++) if(livingHistory[j]==i) return false;
            return true;
        }
        // EXPRESSIVE_IDLE_V3: presentation only, no gameplay commands or root motion.
        [Header("Advanced hand motion V4")]
        [SerializeField] private bool advancedIdleHands = true;
        [SerializeField, Range(0f,30f)] private float idleWristTwist = 26f;
        [Header("Expressive idle V3 - Joker")]
        [SerializeField] private bool showcaseIdle = true;
        [SerializeField, Range(.03f,.10f)] private float showcaseHover = .085f;
        [SerializeField, Range(0f,.065f)] private float showcaseGroundLift = .045f;
        [SerializeField, Range(10f,40f)] private float showcaseYaw = 32f;
        [SerializeField, Range(.05f,.28f)] private float showcaseHandTravel = .22f;
        [SerializeField, Range(1f,8f)] private float showcaseGapMin = 1.5f;
        [SerializeField, Range(2f,12f)] private float showcaseGapMax = 5f;
        [SerializeField] private bool showcaseTrace = true;
        private float showOutL, showOutR, showFrontL, showFrontR, showEye = 1f;
        private float showGroundWeight;
        private float showNextTrace;
        private string showGate;
        private bool showEligiblePrevious;
        private readonly int[] showHistory = { -1,-1,-1,-1,-1,-1 };
        private int showCursor;
        private float showSide, showTempo, showAccent;
        private bool showcaseTour;
        internal int ShowcaseTourCompleted { get; private set; }
        internal static int ShowcaseLibrarySize => ShowcaseNames.Length;

        internal bool BeginShowcaseTour()
        {
            if (!Application.isPlaying || !livingIdleEnabled || !showcaseIdle || showcaseTour || NativeOwnsArm(true) || NativeOwnsArm(false))
                return false;
            ShowcaseTourCompleted = 0;
            showcaseTour = true;
            showEligiblePrevious = false;
            return true;
        }

        internal void EndShowcaseTour()
        {
            if (!showcaseTour) return;
            showcaseTour = false;
            livingProfile = -1;
            livingWait = 1.4f;
            showEligiblePrevious = false;
            ClearShowPose();
        }
        private static readonly string[] ShowcaseNames = {
            "Cheeky double take", "Friendly wave left", "Friendly wave right", "What can I say? shrug",
            "Invisible orchestra", "Jazz hands", "Curious peek", "Tiny victory dance",
            "Robot comedian bow", "Mechanical hand inspection", "Finger countdown", "Surprised recoil",
            "Air drumming", "Dramatic pause", "Showman presentation", "Playful wrist flourish" };
        public string ExpressiveIdleStatus => !string.IsNullOrEmpty(showGate) ? showGate :
            livingProfile < 0 ? "Relaxed" : ShowcaseNames[livingProfile];
        private static float ShowBeat(float t,float start,float end,float peak=.48f) =>
            t <= start || t >= end ? 0f : LivingPulse((t-start)/(end-start),peak);
        private void ClearShowPose()
        {
            livingYaw=livingLeft=livingRight=livingCurlL=livingCurlR=livingWristL=livingWristR=0f;
            showOutL=showOutR=showFrontL=showFrontR=0f; showEye=1f;
        }
        private bool ShowRecent(int profile)
        {
            for(int i=0;i<showHistory.Length;i++) if(showHistory[i]==profile) return true;
            return false;
        }
        private void TickShowcase(bool eligible,bool canLook,float dt)
        {
            ClearShowPose();
            if (!eligible) { livingProfile=-1; livingWait=1.4f; showEligiblePrevious=false; return; }
            if (!showEligiblePrevious) { livingProfile=-1; livingWait=showcaseTour ? .7f : LivingRange(.8f,1.8f); showEligiblePrevious=true; }
            if (livingProfile<0)
            {
                livingWait-=dt;
                if(livingWait>0f) return;
                if (showcaseTour)
                {
                    if (ShowcaseTourCompleted >= ShowcaseNames.Length) return;
                    livingProfile = ShowcaseTourCompleted;
                }
                else
                {
                    int count = 0;
                    for(int i=0;i<ShowcaseNames.Length;i++) if(!ShowRecent(i)) count++;
                    int pick=livingRandom.Next(count);
                    for(int i=0;i<ShowcaseNames.Length;i++) if(!ShowRecent(i) && pick--==0) { livingProfile=i; break; }
                    showHistory[showCursor]=livingProfile; showCursor=(showCursor+1)%showHistory.Length;
                }
                livingDuration=LivingRange(3.2f,6.4f); livingElapsed=0f;
                livingStrength=LivingRange(.72f,1f); livingPeak=LivingRange(.38f,.62f);
                showSide=livingRandom.Next(2)==0?-1f:1f; showTempo=LivingRange(.85f,1.15f); showAccent=LivingRange(.7f,1f);
                if(showcaseTrace) Debug.Log("[Spark Joker] Playing "+ShowcaseNames[livingProfile]+" for "+livingDuration.ToString("F2")+" s",this);
            }
            livingElapsed+=dt;
            float t=Mathf.Clamp01(livingElapsed/livingDuration);
            float s=livingStrength;
            float w=LivingPulse(t,livingPeak)*s;
            float a=ShowBeat(t,0f,.34f)*s;
            float b=ShowBeat(t,.18f,.78f,.48f)*s;
            float c=ShowBeat(t,.50f,1f,.55f)*s;
            float rhythm=Mathf.Sin(t*2f*Mathf.PI*2f*showTempo)*w;
            float reply=Mathf.Sin((t-.17f)*2f*Mathf.PI*2f*showTempo)*w;
            switch(livingProfile)
            {
                case 0: livingYaw=showSide*(.75f*a-.95f*b+.50f*c); showEye=1f+.26f*b-.17f*a; livingLeft=.18f*b; livingRight=.18f*c; break;
                case 1: livingLeft=w; showOutL=.65f*w; showFrontL=.40f*w; livingWristL=rhythm; livingCurlL=-.65f*w; livingYaw=-.32f*w; showEye=1f+.14f*w; break;
                case 2: livingRight=w; showOutR=.65f*w; showFrontR=.40f*w; livingWristR=-rhythm; livingCurlR=-.65f*w; livingYaw=.32f*w; showEye=1f+.14f*w; break;
                case 3: livingLeft=.78f*b; livingRight=.78f*b; showOutL=.62f*b; showOutR=.62f*b; livingWristL=.65f*b; livingWristR=-.65f*b; livingCurlL=-b; livingCurlR=-b; showEye=1f-.20f*b; break;
                case 4: livingLeft=.42f*w+.25f*rhythm; livingRight=.42f*w-.25f*reply; showFrontL=.40f*w; showFrontR=.40f*w; livingWristL=rhythm; livingWristR=reply; livingYaw=.35f*rhythm; break;
                case 5: livingLeft=.68f*b; livingRight=.68f*b; showOutL=.48f*b; showOutR=.48f*b; livingCurlL=-b+.20f*rhythm; livingCurlR=-b+.20f*reply; livingWristL=rhythm; livingWristR=-reply; showEye=1f+.17f*b; break;
                case 6: livingYaw=showSide*(.32f*a+w*.85f); showEye=1f-.24f*w+.25f*c; showFrontL=.28f*b; showFrontR=.28f*b; break;
                case 7: livingLeft=.50f*w+.30f*rhythm; livingRight=.50f*w-.30f*rhythm; showOutL=.30f*w; showOutR=.30f*w; livingCurlL=.60f*w; livingCurlR=.60f*w; livingYaw=.45f*rhythm; showEye=1f+.18f*w; break;
                case 8: livingYaw=showSide*.28f*b; livingLeft=.20f*a+.52f*c; livingRight=.20f*a+.52f*c; showFrontL=.65f*b; showFrontR=.65f*b; livingWristL=.50f*b; livingWristR=-.50f*b; showEye=1f-.32f*b; break;
                case 9: if(showSide<0f){livingLeft=.88f*w;showFrontL=.50f*w;livingWristL=rhythm;livingCurlL=.65f*rhythm;}else{livingRight=.88f*w;showFrontR=.50f*w;livingWristR=reply;livingCurlR=.65f*reply;} livingYaw=showSide*.45f*w; showEye=1f-.19f*b; break;
                case 10: livingLeft=.65f*w; showFrontL=.42f*w; livingCurlL=.80f*rhythm; livingWristL=.40f*w; livingYaw=-.18f*w; break;
                case 11: livingLeft=.90f*a; livingRight=.90f*a; showOutL=.65f*a; showOutR=.65f*a; livingCurlL=-a; livingCurlR=-a; livingYaw=showSide*.55f*a; showEye=1f+.38f*a-.15f*c; break;
                case 12: livingLeft=.48f*w+.34f*rhythm; livingRight=.48f*w+.34f*reply; showFrontL=.56f*w; showFrontR=.56f*w; livingCurlL=.55f*w; livingCurlR=.55f*w; livingYaw=.22f*rhythm; break;
                case 13: livingYaw=showSide*.40f*b; showEye=1f-.36f*b+.20f*c; livingLeft=.17f*c; livingRight=.55f*c; showOutR=.35f*c; break;
                case 14: if(showSide<0f){livingLeft=.83f*b;showOutL=.70f*b;showFrontL=.40f*b;livingWristL=.80f*b;livingCurlL=-b;}else{livingRight=.83f*b;showOutR=.70f*b;showFrontR=.40f*b;livingWristR=-.80f*b;livingCurlR=-b;} livingYaw=showSide*.50f*w; showEye=1f+.20f*c; break;
                case 15: livingLeft=.52f*a+.40f*c; livingRight=.64f*b; livingWristL=rhythm; livingWristR=-reply; showFrontL=.32f*w; showFrontR=.40f*b; livingCurlL=.45f*rhythm; livingCurlR=.45f*reply; break;
            }
            livingYaw=canLook?Mathf.Clamp(livingYaw*showAccent,-1f,1f):0f;
            if(t>=1f)
            {
                if (showcaseTour) ShowcaseTourCompleted++;
                ClearShowPose();
                livingProfile=-1;
                livingWait=showcaseTour ? .65f : LivingRange(Mathf.Min(showcaseGapMin,showcaseGapMax),Mathf.Max(showcaseGapMin,showcaseGapMax));
            }
        }
        private (Vector3 offset,float throttle) ShowcaseHover(double seconds,float height)
        {
            float rise=(float)(.72*Math.Sin(seconds*1.05+.32*Math.Sin(seconds*.137))+.28*Math.Sin(seconds*.619));
            return (Vector3.up*(height*Mathf.Clamp(showcaseHover,.03f,.10f)*rise), .70f-.065f*rise);
        }
        private bool showWasActive;
        private void TraceShowcase(string reason)
        {
            if (!Application.isPlaying) return;
            bool changed=showGate!=reason;
            showGate=reason;
            if (showcaseTrace && (changed || Time.unscaledTime>=showNextTrace))
            {
                showNextTrace=Time.unscaledTime+15f;
                Debug.Log("[Spark Joker] "+(string.IsNullOrEmpty(reason)?"Idle active: "+ExpressiveIdleStatus+"; calibrated turn="+(hasShellFrame && left.hasAuthoredSocket && right.hasAuthoredSocket)+"; sockets="+left.hasAuthoredSocket+"/"+right.hasAuthoredSocket:reason=="Character state or gesture active" && character?character.ShowcaseIdleBlockReason:reason),this);
            }
        }
        internal const float IdleHoverPeriod = 4.5f;
        internal const float IdleHoverAmplitude = .016f;
        private float shellHeight = .65f;
        private float hoverWeight;
        private Vector3 hoverOffset;
        private Vector3 exhaustOutlet;
        private bool hasShellExhaust;
        private Quaternion hoverFacing = Quaternion.identity;
        private Vector3 idleForward;
        private Vector3 visualPivot;
        // The visible shell's physical frame, not the imported FBX transform axes.
        private Quaternion shellFrameLocal = Quaternion.identity;
        private bool hasShellFrame;
        private float uprightWeight;
        private Quaternion restLevelCorrection = Quaternion.identity;
        private Vector3 restLevelPivot;
        private const float UprightBlendInRate = 3f;
        private const float UprightBlendOutRate = 5f;
        private Pose hoverBody;
        private float quietRestTime, restPoseWeight;
        private bool hasHoverRestPose;
        internal bool HasStableRestPose => restPoseWeight == 1f;
        internal Transform AuthoredNozzle { get; private set; }
        internal float IdleHoverLift => Vector3.Dot(hoverOffset, Vector3.up);
        internal float IdleModelHeight => shellHeight;
        internal Vector3 IdleHoverOffset => hoverOffset;

        internal static (Vector3 offset, float throttle) SampleIdle(double seconds, float height)
        {
            float phase = (float)(seconds % IdleHoverPeriod / IdleHoverPeriod) * (2f * Mathf.PI);
            float rise = Mathf.Sin(phase);
            return (Vector3.up * (height * IdleHoverAmplitude * rise), .70f - .052f * rise);
        }
        public enum HandPose { Relaxed, Open, Pinch, Grasp, Point, Press, Hold, OK, Present, Stop }
        public string Status => $"L {left?.activeLinks} links / R {right?.activeLinks} links; visual contact errors L {left?.gripError:F3} R {right?.gripError:F3}";
        public Arm GetArm(bool isLeft) => isLeft ? left : right;
        public Vector3 VisibleShoulder(Arm arm)
        {
            if (body && arm.hasAuthoredSocket) return body.TransformPoint(arm.socketExit);
            if (body && arm.shoulder.IsChildOf(body)) return arm.shoulder.position;
            return Vector3.Lerp(VisualDriverPoint(arm.shoulder.position, hoverOffset),
                RestDriverPoint(arm.hoverShoulder), restPoseWeight);
        }
        internal bool InspectionPresentationResting => (left==null || !left.inspectionBridge) && (right==null || !right.inspectionBridge);
        internal bool CanRefineInspection(bool isLeft, out float pitch)
        {
            var a=GetArm(isLeft);
            pitch=a!=null && visualRoot?a.pitch*Mathf.Abs(visualRoot.lossyScale.x):0f;
            return inspectionContinuityV51 && nativeLinkContinuityV5 && advancedIdleHands && isActiveAndEnabled &&
                body && hasShellFrame && a!=null && a.hasAuthoredSocket && a.alignNativeContact && a.indexTip && a.thumbTip &&
                pitch>.0001f && a.sampleValid && !a.clearanceBlocked && a.solver!=null && a.activeLinks>=2 &&
                Time.frameCount-a.sampleFrame<=1 && obstructionLayers.value!=0 && nativeArms && nativeArms.HasNativeCollisionConfiguration &&
                InspectionPresentationResting;
        }
        internal void BeginInspectionEvidence(bool isLeft)
        {
            var a=GetArm(isLeft);if(a!=null){a.inspectionRestVerified=false;a.v6Stalled=false;a.v6StallSeconds=0f;
                a.v6RadialSpeed=0f;a.v6RejectedConsecutive=0;}
        }
        internal bool InspectionRestVerified(bool isLeft)
        {
            var a=GetArm(isLeft);return a!=null && a.inspectionRestVerified && !a.inspectionBridge && a.sampleValid && !a.clearanceBlocked;
        }
        internal bool InspectionPoseReady(bool isLeft,float tolerance)
        {
            var a=GetArm(isLeft);
            return a!=null && a.inspectionBridge && !a.inspectionReturning && a.sampleValid && !a.clearanceBlocked &&
                !a.capacityExceeded && a.gripError<=tolerance && a.inspectionTargetGap<=tolerance && a.inspectionWristGap<2f;
        }
        // Only after the native hands are idle, on a failed visual recovery.
        // Return to the ordinary V5 rest path; the failed attempt stays failed.
        internal void AbandonInspectionPresentation()
        {
            if(!nativeArms || !nativeArms.AreOriginalArmsResting) return;
            if(left!=null){left.inspectionBridge=false;left.inspectionReturning=false;left.idleOffsetReady=false;}
            if(right!=null){right.inspectionBridge=false;right.inspectionReturning=false;right.idleOffsetReady=false;}
        }
        public bool NativeOwnsArm(bool isLeft)=>nativeArms && nativeArms.OwnsPose(isLeft?SparkTelescopicArms.ManipulatorSide.Left:SparkTelescopicArms.ManipulatorSide.Right);
        void Awake()
        {
            if (!character) character = GetComponent<SparkProCharacter>();
            if (!nativeArms) nativeArms = GetComponent<SparkTelescopicArms>();
            flight = GetComponent<SparkV5FlightController>();
            performer = GetComponent<SparkNativeWireCinematic>();
            inspectionDirector = GetComponent<SparkSuperAbilityDirector>();
            BindContactAxes();
        }

        internal void BindContactAxes()
        {
            if (left != null && !left.palmCalibrated) CalibratePalm(left);
            if (right != null && !right.palmCalibrated) CalibratePalm(right);
            BindFingerAxes(left);
            BindFingerAxes(right);
        }

        void Start()
        {
            BindFingerAxes(left);
            BindFingerAxes(right);
        }

        internal static bool CalibratePalm(Arm arm)
        {
            if (arm == null || !arm.hand || !arm.wristDriver || !arm.indexTip || !arm.thumbTip ||
                !arm.legacyIndex || !arm.legacyThumb ||
                !GripFrame(arm.hand.position, arm.indexTip.position, arm.thumbTip.position, out var visual) ||
                !GripFrame(arm.wristDriver.position, arm.legacyIndex.position, arm.legacyThumb.position, out var native)) return false;

            // Match both the reach axis and the thumb side. The imported palm and all of its
            // children keep their local transforms, and the native wrist supplies the sole world rotation.
            arm.wristOffset = Quaternion.Inverse(arm.wristDriver.rotation) * native *
                Quaternion.Inverse(visual) * arm.hand.rotation;
            arm.palmAxisLocal = arm.hand.InverseTransformDirection(visual * Vector3.forward).normalized;
            arm.palmCalibrated = true;
            return true;
        }

        private static bool GripFrame(Vector3 wrist, Vector3 index, Vector3 thumb, out Quaternion frame)
        {
            Vector3 forward = (index + thumb) * .5f - wrist;
            Vector3 palmNormal = Vector3.Cross(forward, thumb - index);
            if (forward.sqrMagnitude < .000001f || palmNormal.sqrMagnitude < .0000000001f)
            { frame = Quaternion.identity; return false; }
            frame = Quaternion.LookRotation(forward, palmNormal);
            return true;
        }

        private static void BindFingerAxes(Arm arm)
        {
            if (arm?.joints == null || !arm.hand || !arm.indexTip || !arm.thumbTip) return;
            // Measure from the imported rest pose even if an animation just wrote the joints.
            var currentRotations = new Quaternion[arm.joints.Length];
            for (int i = 0; i < arm.joints.Length; i++)
            {
                var joint = arm.joints[i];
                if (joint == null || !joint.visual) continue;
                currentRotations[i] = joint.visual.localRotation;
                joint.visual.localRotation = joint.rest;
            }
            OrientFingerFlexion(arm);
            BindSpread(arm);
            for (int i = 0; i < arm.joints.Length; i++)
            {
                var joint = arm.joints[i];
                if (joint != null && joint.visual) joint.visual.localRotation = currentRotations[i];
            }
        }

        private static void BindSpread(Arm arm)
        {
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
                // The reflected right-hand mesh reverses where positive splay moves the four fingers.
                Vector3 axis = arm.side == "R" && joint.finger > 0 ? -normal : normal;
                joint.spreadAxis = joint.visual.InverseTransformDirection(axis).normalized;
                joint.spreadLimit = joint.finger == 0 ? 24f : 13f;
            }
        }

        private static void OrientFingerFlexion(Arm arm)
        {
            if (arm.fingerTips == null || arm.fingerTips.Length != 4) return;
            var knuckles = new Transform[4];
            foreach (var joint in arm.joints)
            {
                if (joint != null && joint.visual && joint.finger >= 1 && joint.finger <= knuckles.Length)
                    knuckles[joint.finger - 1] ??= joint.visual;
            }
            foreach (var knuckle in knuckles) if (!knuckle) return;

            Vector3 center = (knuckles[0].position + knuckles[1].position + knuckles[2].position + knuckles[3].position) * .25f;
            Vector3 palmSide = Vector3.Cross(knuckles[3].position - knuckles[0].position, center - arm.hand.position).normalized;
            float thumbSide = Vector3.Dot(palmSide, arm.thumbTip.position - center);
            if (Mathf.Abs(thumbSide) < .0001f) return;
            if (thumbSide < 0f) palmSide = -palmSide;

            for (int i = 0; i < arm.joints.Length; i++)
            {
                var joint = arm.joints[i];
                if (joint == null || !joint.visual || joint.finger < 1 || joint.finger > knuckles.Length) continue;
                var following = i + 1 < arm.joints.Length ? arm.joints[i + 1] : null;
                var endpoint = following?.finger == joint.finger ? following.visual : arm.fingerTips[joint.finger - 1];
                if (!endpoint || !endpoint.IsChildOf(joint.visual)) continue;

                // Sample the actual child transform so mirrored scales participate in the direction check.
                Vector3 before = endpoint.position;
                joint.visual.localRotation = joint.rest * Quaternion.AngleAxis(5f, joint.axis);
                float closingMotion = Vector3.Dot(endpoint.position - before, palmSide);
                joint.visual.localRotation = joint.rest;
                if (closingMotion < 0f) joint.axis = -joint.axis;
            }
        }
        void LateUpdate() => Evaluate(Mathf.Clamp(Time.unscaledDeltaTime, 0, .05f));
        public void Evaluate(float dt)
        {
            if (!visualRoot || !character || left == null || right == null)
            { TraceShowcase("Missing final rig references"); return; }
            if (Application.isPlaying && body && boundSocketModel != body)
                BindAuthoredSockets();
            bool contact = NativeOwnsArm(true) || NativeOwnsArm(false);
            bool canUseSocketPose = Application.isPlaying && !manualPreview && !contact && flight &&
                !character.WarningActive && character.State != SparkState.Walking && (!performer || !performer.IsPerforming);
            bool resting = canUseSocketPose && !flight.IsMoving;
            bool quietRest = resting && character.HasRelaxedHands &&
                character.State is not SparkState.Observing;
            bool hovering = resting && flight.IsFlying;
            bool expressive = livingIdleEnabled && showcaseIdle;
            if (expressive != showWasActive)
            {
                ClearShowPose(); livingProfile=-1; livingWait=1.4f; showEligiblePrevious=false;
                showWasActive=expressive;
            }
            bool groundedShow = expressive && quietRest && !flight.IsFlying && character.LivingIdleAllowed && !left.inspectionBridge && !right.inspectionBridge && Time.timeScale>0f;
            var pose = flight && flight.IsFlying ? SampleIdle(Time.unscaledTimeAsDouble, shellHeight) :
                expressive ? ShowcaseHover(Time.unscaledTimeAsDouble, shellHeight) :
                livingIdleEnabled ? SampleLivingHover(Time.unscaledTimeAsDouble, shellHeight) : SampleIdle(Time.unscaledTimeAsDouble, shellHeight);
            hoverWeight = contact || manualPreview ? 0f :
                Mathf.Lerp(hoverWeight, hovering ? 1f : 0f, 1f - Mathf.Exp(-(hovering ? 5f : 13f) * dt));
            // Grounded visual buoyancy is upward-only; logical position, colliders and flight state remain untouched.
            showGroundWeight = contact || manualPreview || !resting ? 0f : Mathf.MoveTowards(showGroundWeight,groundedShow?1f:0f,dt*2f);
            float groundRise = .5f+.5f*(float)(.72*Math.Sin(Time.unscaledTimeAsDouble*1.05)+.28*Math.Sin(Time.unscaledTimeAsDouble*.619));
            hoverOffset = pose.offset * hoverWeight + Vector3.up*(shellHeight*Mathf.Clamp(showcaseGroundLift,0f,.065f)*groundRise*showGroundWeight);
            // Preserve logical rig and colliders; only suppress its old rendering.
            if (enforceLegacySuppression && legacyRenderers != null) foreach (var r in legacyRenderers) if (r) r.forceRenderingOff = true;
            if (headDriver && body)
            {
                body.position = headDriver.TransformPoint(bodyPositionOffset) + hoverOffset;
                body.rotation = headDriver.rotation * bodyOffset;
                // Listening, speaking and observation also need a level shell whenever
                // stationary. Do not level a native contact or manual preview pose.
                LevelHoverFacing(resting, quietRest, contact || manualPreview, dt);
                SettleRestPose(quietRest, contact || manualPreview, dt);
            }
            bool settledRest = HasStableRestPose;
            bool idleEligible = livingIdleEnabled && quietRest && (!hovering || showcaseTour) && settledRest && body && headDriver &&
                !left.returningToDriver && !right.returningToDriver && !left.wasManual && !right.wasManual &&
                !left.inspectionBridge && !right.inspectionBridge && character.LivingIdleAllowed && Time.timeScale > 0f &&
                (!advancedIdleHands || nativeArms && nativeArms.AreOriginalArmsResting && hasShellFrame && left.hasAuthoredSocket && right.hasAuthoredSocket);
            if (expressive)
            {
                string reason = !Application.isPlaying ? "Not in Play Mode" : manualPreview ? "Manual preview owns pose" :
                    contact ? "Native hand owns pose" : !flight ? "Flight controller missing" : flight.IsMoving ? "Flight moving" :
                    hovering && !showcaseTour ? "Stationary hover" :
                    character.WarningActive ? "Warning active" : performer && performer.IsPerforming ? "Native cinematic active" :
                    Time.timeScale<=0f ? "Paused" : !character.LivingIdleAllowed ? "Character state or gesture active" :
                    !quietRest ? "Rest not quiet" : !settledRest ? "Waiting for calibrated rest pose" : !idleEligible ? "Awaiting hand recovery or rig binding" : null;
                TraceShowcase(reason);
                TickShowcase(idleEligible, !hovering && hasShellFrame && left.hasAuthoredSocket && right.hasAuthoredSocket, dt);
            }
            else
            {
                showGate=null; showOutL=showOutR=showFrontL=showFrontR=0f; showEye=1f;
                TickLivingIdle(idleEligible, hovering && hasShellFrame && left.hasAuthoredSocket && right.hasAuthoredSocket, dt);
            }
            character.SetShowcaseEye(idleEligible && expressive ? showEye : 1f);
            if (idleEligible && livingYaw != 0f)
            {
                Quaternion yaw = Quaternion.AngleAxis(livingYaw * (expressive ? Mathf.Clamp(showcaseYaw,10f,40f) : livingLookDegrees), Vector3.up);
                body.rotation = yaw * body.rotation;
                restLevelCorrection = yaw * restLevelCorrection;
            }
            // Speech and transit keep the same socket-safe carry pose while the native hands are parked.
            // A native contact, warning, or manual pose immediately retains its existing ownership.
            bool safeRest = advancedIdleHands && canUseSocketPose &&
                nativeArms && nativeArms.AreOriginalArmsResting && hasShellFrame && left.hasAuthoredSocket && right.hasAuthoredSocket &&
                !left.returningToDriver && !right.returningToDriver && !left.wasManual && !right.wasManual &&
                character.PresentationGesture is not (SparkGesture.Point or SparkGesture.Press);
            // A single inspection hand must not force its idle sibling out of its
            // socket-safe pose. Restrict this to the existing stand-off inspection owner.
            bool parkInspection = parkInspectionSiblingV5 && advancedIdleHands && contact &&
                inspectionDirector && inspectionDirector.HasInspectionMotion && !manualPreview &&
                flight && !flight.IsFlying && !flight.IsMoving && !character.WarningActive &&
                character.State != SparkState.Walking && (!performer || !performer.IsPerforming) &&
                hasShellFrame && left.hasAuthoredSocket && right.hasAuthoredSocket;
            Apply(left, dt, settledRest, safeRest, parkInspection);
            Apply(right, dt, settledRest, safeRest, parkInspection);
            if (flight && Application.isPlaying)
                flight.UpdateVisualThrust(pose.throttle, dt, shellHeight,
                    hasShellExhaust ? body.TransformPoint(exhaustOutlet) : null);
        }

        internal bool TryGetVisibleBodyFrame(out Quaternion frame) => TryBodyFrame(body.rotation, out frame);

        private bool TryBodyFrame(Quaternion shellRotation, out Quaternion frame)
        {
            if (hasShellFrame)
            {
                frame = shellRotation * shellFrameLocal;
                return true;
            }
            // Preserve the previous visor-based fallback if the model lacks valid
            // physical landmarks. This fallback is not physical upright evidence.
            if (face && face.display && face.display.transform.IsChildOf(body))
            {
                frame = shellRotation * Quaternion.Inverse(body.rotation) * face.display.transform.rotation;
                return true;
            }
            frame = Quaternion.identity;
            return false;
        }

        private static Vector3 HorizontalHeading(Quaternion frame, Vector3 fallback)
        {
            Vector3 heading = Vector3.ProjectOnPlane(frame * Vector3.forward, Vector3.up);
            if (heading.sqrMagnitude < .0001f)
            {
                // A nearly vertical forward vector can still have a well-defined right axis.
                Vector3 right = Vector3.ProjectOnPlane(frame * Vector3.right, Vector3.up);
                heading = Vector3.Cross(right, Vector3.up);
            }
            if (heading.sqrMagnitude < .0001f)
                heading = Vector3.ProjectOnPlane(fallback, Vector3.up);
            return heading.sqrMagnitude < .0001f ? Vector3.forward : heading.normalized;
        }

        private static Quaternion UprightCorrection(Quaternion frame, Vector3 heading)
        {
            return Quaternion.LookRotation(heading, Vector3.up) * Quaternion.Inverse(frame);
        }

        private void LevelHoverFacing(bool stationary, bool quiet, bool nativePose, float dt)
        {
            // Correct the pose about its unlifted pivot. Hover lift is always world-up,
            // never rotated together with the driver's tilt.
            visualPivot = body.position - hoverOffset;
            if (nativePose || !Application.isPlaying)
            {
                idleForward = Vector3.zero;
                uprightWeight = 0f;
                hoverFacing = Quaternion.identity;
                return;
            }
            if (!TryBodyFrame(body.rotation, out var frame))
            {
                idleForward = Vector3.zero;
                uprightWeight = 0f;
                hoverFacing = Quaternion.identity;
                return;
            }
            if (stationary)
            {
                Vector3 heading = HorizontalHeading(frame, transform.forward);
                if (quiet)
                {
                    if (idleForward == Vector3.zero) idleForward = heading;
                    heading = idleForward;
                }
                else idleForward = Vector3.zero;
                // Smooth the correction weight, not the changing target quaternion.
                // At weight 1, pitch/roll are removed every frame, even if the head
                // driver is looking toward an object or playing a presentation gesture.
                uprightWeight = Mathf.MoveTowards(uprightWeight, 1f, UprightBlendInRate * dt);
                hoverFacing = Quaternion.Slerp(Quaternion.identity,
                    UprightCorrection(frame, heading), Mathf.SmoothStep(0f, 1f, uprightWeight));
            }
            else
            {
                idleForward = Vector3.zero;
                uprightWeight = Mathf.MoveTowards(uprightWeight, 0f, UprightBlendOutRate * dt);
                hoverFacing = uprightWeight == 0f ? Quaternion.identity :
                    Quaternion.Slerp(hoverFacing, Quaternion.identity, 1f - Mathf.Exp(-12f * dt));
            }
            body.rotation = hoverFacing * body.rotation;
        }

        private Vector3 VisualDriverPoint(Vector3 point, Vector3 lift) =>
            visualPivot + hoverFacing * (point - visualPivot) + lift;

        private Vector3 RestDriverPoint(Vector3 point) =>
            restLevelPivot + restLevelCorrection * (transform.TransformPoint(point) - restLevelPivot) + hoverOffset;

        private void SettleRestPose(bool quiet, bool nativePose, float dt)
        {
            quietRestTime = quiet ? quietRestTime + dt : 0f;
            if (quietRestTime >= .8f && !hasHoverRestPose && (uprightWeight >= 1f || !TryBodyFrame(body.rotation, out _)))
            {
                // Read the same original drivers used for gestures and contact. Once settled, the
                // shell and both arms share one resting pose plus one vertical displacement.
                hoverBody = ToRootPose(body.position - hoverOffset, body.rotation);
                Capture(left);
                Capture(right);
                hasHoverRestPose = true;
            }
            restPoseWeight = nativePose ? 0f : Mathf.MoveTowards(restPoseWeight,
                quiet && hasHoverRestPose ? 1f : 0f, 5f * dt);
            if (!quiet && restPoseWeight == 0f) hasHoverRestPose = false;
            restLevelCorrection = Quaternion.identity;
            restLevelPivot = transform.TransformPoint(hoverBody.position);
            if (restPoseWeight > 0f)
            {
                Quaternion cachedRotation = transform.rotation * hoverBody.rotation;
                // A root-relative cache can become tilted again if the flight root
                // retained pitch/roll. Relevel the cached shell and both arms as one
                // pose before blending. Never use it during native contact.
                if (TryBodyFrame(cachedRotation, out var cachedFrame))
                {
                    Vector3 heading = quiet && idleForward != Vector3.zero ? idleForward :
                        HorizontalHeading(cachedFrame, transform.forward);
                    restLevelCorrection = UprightCorrection(cachedFrame, heading);
                }
                body.SetPositionAndRotation(Vector3.Lerp(body.position, restLevelPivot +
                    hoverOffset, restPoseWeight), Quaternion.Slerp(body.rotation,
                    restLevelCorrection * cachedRotation, restPoseWeight));
            }

            void Capture(Arm arm)
            {
                if (!arm.wristDriver || !arm.shoulder) return;
                arm.hoverWrist = ToRootPose(VisualDriverPoint(arm.wristDriver.position, Vector3.zero),
                    hoverFacing * arm.wristDriver.rotation * arm.wristOffset);
                arm.hoverShoulder = transform.InverseTransformPoint(VisualDriverPoint(arm.shoulder.position, Vector3.zero));
                if (arm.elbowDriver)
                    arm.hoverElbow = transform.InverseTransformPoint(VisualDriverPoint(arm.elbowDriver.position, Vector3.zero));
            }

            Pose ToRootPose(Vector3 point, Quaternion rotation) =>
                new Pose(transform.InverseTransformPoint(point), Quaternion.Inverse(transform.rotation) * rotation);
        }

        private void BindAuthoredSockets()
        {
            boundSocketModel = body;
            var renderers = body.GetComponentsInChildren<MeshRenderer>(true);
            hasShellExhaust = false;
            MeshRenderer nozzle = null;
            MeshRenderer mainShell = null;
            hasShellFrame = false;
            uprightWeight = 0f;
            hoverFacing = Quaternion.identity;
            idleForward = Vector3.zero;
            hasHoverRestPose = false;
            quietRestTime = restPoseWeight = 0f;
            foreach (var renderer in renderers)
            {
                // Circle is the main shell in the accepted FBX and the visor projection source.
                if (renderer.name != "Circle") continue;
                mainShell = renderer;
                Bounds shell = renderer.bounds;
                shellHeight = Mathf.Max(.1f, shell.size.y);
                break;
            }
            foreach (var renderer in renderers)
                if (renderer.name == "Circle.001") { nozzle = renderer; break; }
            if (nozzle)
            {
                Bounds housing = nozzle.bounds;
                exhaustOutlet = body.InverseTransformPoint(new Vector3(housing.center.x,
                    housing.min.y + shellHeight * .007f, housing.center.z));
                hasShellExhaust = true;
            }
            AuthoredNozzle = nozzle ? nozzle.transform : null;
            BindShellFrame(renderers, mainShell, nozzle);
            Bind(left);
            Bind(right);

            void Bind(Arm arm)
            {
                arm.hasAuthoredSocket = false;
                MeshRenderer socket = null;
                string name = "Arm." + arm.side;
                foreach (var renderer in renderers)
                    if (renderer.name == name) { socket = renderer; break; }
                if (!socket || !socket.TryGetComponent<MeshFilter>(out var socketMesh) || !socketMesh.sharedMesh) return;

                var center = socket.transform.TransformPoint(socketMesh.sharedMesh.bounds.center);
                MeshRenderer first = null;
                MeshRenderer second = null;
                var firstCenter = Vector3.zero;
                var firstDistance = float.PositiveInfinity;
                var secondDistance = float.PositiveInfinity;
                foreach (var renderer in renderers)
                {
                    if (renderer == socket || !renderer.transform.IsChildOf(socket.transform) ||
                        !renderer.TryGetComponent<MeshFilter>(out var linkMesh) || !linkMesh.sharedMesh) continue;
                    var linkCenter = renderer.transform.TransformPoint(linkMesh.sharedMesh.bounds.center);
                    float distance = (linkCenter - center).sqrMagnitude;
                    if (distance < firstDistance)
                    {
                        second = first;
                        secondDistance = firstDistance;
                        first = renderer;
                        firstCenter = linkCenter;
                        firstDistance = distance;
                    }
                    else if (distance < secondDistance)
                    {
                        second = renderer;
                        secondDistance = distance;
                    }
                }
                if (!first || !second || firstDistance < .000001f) return;
                var axis = (firstCenter - center).normalized;
                float pitch = arm.pitch * Mathf.Abs(visualRoot.lossyScale.x);
                if (pitch <= 0f || Mathf.Abs(Mathf.Sqrt(firstDistance) - pitch) > pitch * .25f) return;

                // The accepted model already contains the two short rigid shoulder pieces.
                // Keep them seated in the shell and deploy moving links from the distal seam.
                arm.socketExit = body.InverseTransformPoint(firstCenter + axis * (pitch * .5f));
                arm.socketDirection = body.InverseTransformDirection(axis);
                arm.hasAuthoredSocket = true;
                socket.enabled = true;
                first.enabled = true;
            }
        }
        private void BindShellFrame(MeshRenderer[] renderers, MeshRenderer shell, MeshRenderer nozzle)
        {
            MeshRenderer socketL = null, socketR = null;
            foreach (var renderer in renderers)
            {
                if (!socketL && renderer.name == "Arm.L") socketL = renderer;
                else if (!socketR && renderer.name == "Arm.R") socketR = renderer;
            }
            // Mesh-local bounds centers, transformed into world space. World AABB
            // extents and imported pivot axes are not a reliable physical frame.
            if (TryMeshCenter(shell, out var shellCenter) && TryMeshCenter(nozzle, out var nozzleCenter) &&
                TryMeshCenter(socketL, out var centerL) && TryMeshCenter(socketR, out var centerR))
            {
                Vector3 span = centerR - centerL;
                Vector3 rise = shellCenter - nozzleCenter;
                if (span.sqrMagnitude > .000001f && rise.sqrMagnitude > .000001f)
                {
                    Vector3 rightAxis = span.normalized;
                    Vector3 upAxis = Vector3.ProjectOnPlane(rise, rightAxis);
                    if (upAxis.sqrMagnitude > rise.sqrMagnitude * .04f)
                    {
                        upAxis.Normalize();
                        Vector3 forward = Vector3.Cross(rightAxis, upAxis).normalized;
                        // Match the visor side, but do not assume its local up is upright.
                        Vector3 frontHint = face && face.display ?
                            face.display.transform.position - shellCenter : transform.forward;
                        if (Mathf.Abs(Vector3.Dot(frontHint.normalized, forward)) < .1f)
                            frontHint = face && face.display ? face.display.transform.forward : transform.forward;
                        if (Vector3.Dot(frontHint, forward) < 0f) forward = -forward;
                        shellFrameLocal = Quaternion.Inverse(body.rotation) * Quaternion.LookRotation(forward, upAxis);
                        hasShellFrame = true;
                    }
                }
            }
            if (!hasShellFrame)
                Debug.LogWarning("[Spark Upright] Shell/nozzle/shoulder landmarks unavailable or degenerate; using the legacy visor fallback. Physical upright is not certified.", this);
        }

        private static bool TryMeshCenter(MeshRenderer renderer, out Vector3 center)
        {
            center = Vector3.zero;
            if (!renderer || !renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) return false;
            center = renderer.transform.TransformPoint(filter.sharedMesh.bounds.center);
            return true;
        }

        // Both wrist targets use the actual rotating shell/socket frame, not a
        // world-space heading captured before a Joker yaw gesture.
        private Vector3 SafeIdleTarget(Arm a, Vector3 origin, float pitch, float dt, out Vector3 outward, out Vector3 pole, bool parked = false)
        {
            bool isLeft=a==left;
            Vector3 other=body.TransformPoint((isLeft?right:left).socketExit);
            outward=Vector3.ProjectOnPlane(origin-other,Vector3.up).normalized;
            Vector3 exit=body.TransformDirection(a.socketDirection).normalized;
            if(outward.sqrMagnitude<.5f)outward=Vector3.ProjectOnPlane(exit,Vector3.up).normalized;
            if(outward.sqrMagnitude<.5f)outward=(body.rotation*shellFrameLocal*Vector3.right)*(isLeft?-1f:1f);
            Vector3 heading=HorizontalHeading(body.rotation*shellFrameLocal,transform.forward);
            // Two rigid deployed links. Keep the proximal link close to the collar
            // direction, then curve the distal link down and away from the visor.
            float teachingLift = flight && !flight.IsMoving && Time.timeScale > 0f ? character.PresentationArmLift : 0f;
            float raise=Mathf.Clamp((isLeft?livingLeft:livingRight)+.70f*teachingLift,-.25f,1f);
            float open=Mathf.Clamp01(isLeft?showOutL:showOutR);
            float front=Mathf.Clamp((isLeft?showFrontL:showFrontR)+.30f*teachingLift,-.2f,.7f);
            if (parked) { raise = 0f; open = 0f; front = 0f; }
            Vector3 first=(exit+outward*.45f-Vector3.up*.30f).normalized;
            if(Vector3.Dot(first,outward)<.18f || Vector3.Dot(first,Vector3.up)>.15f)
                first=(outward*.85f-Vector3.up*.65f).normalized;
            Vector3 second=(outward*(.22f+open*.75f+Mathf.Max(0f,raise)*.55f)-Vector3.up*(1.15f-raise*.65f)+heading*(front*.50f)).normalized;
            second=Vector3.RotateTowards(first,second,Mathf.Max(10f,maximumLinkBend-12f)*Mathf.Deg2Rad,0f);
            Vector3 desired=(first+second)*pitch;
            Vector3 local=body.InverseTransformDirection(desired);
            if(!a.idleOffsetReady)
            {
                // Start from a valid stand-off instead of interpolating through the shell.
                Vector3 old=a.hand.position-origin;
                bool valid=Vector3.Dot(old,outward)>=pitch*.35f && Vector3.Dot(old,Vector3.up)<=0f && old.magnitude>=pitch*1.30f && old.magnitude<=pitch*1.995f;
                a.idleOffsetLocal=valid?body.InverseTransformDirection(old):local;
                a.idleOffsetReady=true;
            }
            a.idleOffsetLocal=Vector3.MoveTowards(a.idleOffsetLocal,local,pitch*2.5f*dt);
            pole=first;
            return origin+body.TransformDirection(a.idleOffsetLocal);
        }

        // Move the wrist around the collar, not through the legacy driver's deep home.
        // Use independent radial and angular progress. This is allowed only for
        // stand-off inspection; completion still requires matching the native anchor.
        private Vector3 InspectionTarget(Arm a, Vector3 origin, Vector3 requested, float pitch, float dt)
        {
            Vector3 current=a.hand.position-origin;
            if(a.sampledEndpoint) current=a.lastEndpoint-a.previousShoulder;
            Vector3 wanted=requested-origin;
            float minimum=2f*pitch*Mathf.Cos(Mathf.Clamp(maximumLinkBend,30f,120f)*.5f*Mathf.Deg2Rad)+pitch*.035f;
            Vector3 priorDirection=current.sqrMagnitude>1e-10f?current.normalized:body.TransformDirection(a.socketDirection).normalized;
            if(priorDirection.sqrMagnitude<.5f) priorDirection=-Vector3.up;
            float wantedRadius=Mathf.Max(minimum,wanted.magnitude);
            Vector3 direction=wanted.magnitude>=minimum?wanted.normalized:priorDirection;
            // Do not spin toward a deep, incompatible legacy home direction.
            if(wanted.magnitude<minimum) wantedRadius=Mathf.Max(minimum,Mathf.Min(current.magnitude,2f*pitch));
            float step=Mathf.Min(1.4f*dt,pitch*.24f);
            if(V6InspectionActive)
            {
                // Limit speed and acceleration based on remaining radial/heading error.
                // Feed actually accepted speed back after solving, not requested speed.
                float remaining=Vector3.Distance(current,direction*wantedRadius);
                float speed=Mathf.Min(1.4f,Mathf.Sqrt(2f*2.8f*remaining));
                a.v6RadialSpeed=Mathf.MoveTowards(a.v6RadialSpeed,speed,2.8f*dt);
                step=Mathf.Min(a.v6RadialSpeed*dt,pitch*.24f);
            }
            float radius=Mathf.MoveTowards(current.magnitude,wantedRadius,step);
            float angularStep=Mathf.Min(140f*Mathf.Deg2Rad*dt,step/Mathf.Max(radius,pitch));
            Vector3 heading=Vector3.RotateTowards(priorDirection,direction,angularStep,0f).normalized;
            if(wanted.magnitude>=minimum && Vector3.Distance(current,wanted)<=step &&
                Vector3.Angle(priorDirection,direction)<=angularStep*Mathf.Rad2Deg) return requested;
            return origin+heading*radius;
        }

        void Apply(Arm a, float dt, bool settledHover, bool safeRest, bool parkInspection)
        {
            a.sampleValid=false;
            if (!a.hand || !a.shoulder || !a.wristDriver || a.links == null || a.links.Length < 2 || a.pitch <= .0001f) return;
            var side = a.side == "L" ? SparkTelescopicArms.ManipulatorSide.Left : SparkTelescopicArms.ManipulatorSide.Right;
            bool nativeOwned = nativeArms && nativeArms.OwnsPose(side);
            a.sampleOwnedByNativeDriver = nativeOwned;
            Vector3 beforeHand=a.hand.position;
            Vector3 beforeShoulder=a.sampledEndpoint?a.previousShoulder:VisibleShoulder(a);
            Quaternion beforeRotation=a.hand.rotation;
            bool refined=inspectionContinuityV51 && nativeLinkContinuityV5 && nativeArms && nativeArms.IsSmoothInspection(side);
            bool safeBridge=Application.isPlaying && !manualPreview && body && hasShellFrame && a.hasAuthoredSocket &&
                flight && !flight.IsFlying && !flight.IsMoving && !character.WarningActive &&
                character.State!=SparkState.Walking && (!performer || !performer.IsPerforming);
            if(!safeBridge || !inspectionContinuityV51 || !nativeLinkContinuityV5 || nativeOwned && !refined)
                a.inspectionBridge=false;
            if(refined && safeBridge && !a.inspectionBridge)
            { a.inspectionBridge=true; a.inspectionRejectedFrames=0; a.inspectionTargetGap=0f; }
            bool bridge=a.inspectionBridge;
            a.inspectionReturning=bridge && (!nativeOwned || nativeArms.IsInspectionWithdrawing(side));
            bool manual = manualPreview && a.manual && !nativeOwned && (!character || !character.WarningActive);
            if (!manual && a.wasManual && !nativeOwned) a.returningToDriver = true;
            if (manual || nativeOwned) a.returningToDriver = false;
            a.wasManual = manual;
            bool parked = parkInspection && !nativeOwned && !manual && !a.returningToDriver;
            bool boundedIdle = (safeRest || parked) && !manual && !nativeOwned && !a.returningToDriver && !bridge;
            if(!boundedIdle && !a.inspectionReturning)a.idleOffsetReady=false;
            bool blendMotion = manual || a.returningToDriver;
            float closure = nativeOwned ? nativeArms.VisualGripClosure(side) : -1f;
            bool relaxed = !manual && !nativeOwned && character.HasRelaxedHands;
            float idleCurl = a == left ? livingCurlL : livingCurlR;
            if (a.joints != null) foreach (var j in a.joints) if (j != null)
            {
                float stagger = .76f + .06f * Mathf.Clamp(j.finger,0,4);
                j.Pose(manual, relaxed, dt, closure, nativeOwned || manual ? 0f : idleCurl * stagger * (showWasActive ? 2.1f : 1f), boundedIdle);
            }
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
            Vector3 origin = VisibleShoulder(a);
            Quaternion rotation = manual ? visualRoot.rotation * Quaternion.Euler(a.manualEuler) : hoverFacing * a.wristDriver.rotation * a.wristOffset;
            if (restPoseWeight > 0f)
                rotation = Quaternion.Slerp(rotation, restLevelCorrection * transform.rotation * a.hoverWrist.rotation, restPoseWeight);
            if (!boundedIdle && !manual && !nativeOwned && settledHover)
                rotation = Quaternion.AngleAxis((a == left ? livingWristL : livingWristR)*(showWasActive ? 38f : 10f), rotation * Vector3.forward) * rotation;
            if(bridge) a.hand.rotation=Quaternion.RotateTowards(beforeRotation,rotation,150f*(V6InspectionActive?Mathf.Min(dt,.05f):dt));
            else if(!boundedIdle) a.hand.rotation = blendMotion ? Quaternion.RotateTowards(a.hand.rotation,
                Quaternion.Slerp(a.hand.rotation, rotation, 1f - Mathf.Exp(-12f * dt)), 240f * dt) : rotation;
            Vector3 target = manual ? visualRoot.TransformPoint(a.manualPosition) :
                Vector3.Lerp(VisualDriverPoint(a.wristDriver.position, hoverOffset),
                    RestDriverPoint(a.hoverWrist.position), restPoseWeight);
            if (!boundedIdle && !manual && !nativeOwned && settledHover && (a.hasAuthoredSocket || (showWasActive && body && a.shoulder.IsChildOf(body))))
            {
                bool isLeft=a==left;
                if (showWasActive)
                {
                    Vector3 heading=idleForward.sqrMagnitude>.5f ? idleForward : HorizontalHeading(transform.rotation,transform.forward);
                    Vector3 outward=Vector3.Cross(Vector3.up,heading)*(isLeft?-1f:1f);
                    Vector3 gestureOffset=Vector3.up*(isLeft?livingLeft:livingRight)+outward*(isLeft?showOutL:showOutR)+heading*(isLeft?showFrontL:showFrontR);
                    target+=Vector3.ClampMagnitude(gestureOffset,1f)*shellHeight*Mathf.Clamp(showcaseHandTravel,.05f,.28f);
                }
                else target+=Vector3.up*(shellHeight*Mathf.Clamp(livingHandTravel,0f,.04f)*(isLeft?livingLeft:livingRight));
            }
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
            float pitch = a.pitch * Mathf.Abs(visualRoot.lossyScale.x);
            Vector3 idleOutward=Vector3.zero,idlePole=Vector3.zero;
            if(boundedIdle) target=SafeIdleTarget(a,origin,pitch,dt,out idleOutward,out idlePole,parked);
            Vector3 finalIdleOutward=Vector3.zero;
            // Follow the native collision-planned withdrawal while far from the
            // shoulder. Only the short-range handoff goes to the socket-safe rest.
            bool parkingBridge=a.inspectionReturning && (!nativeOwned || Vector3.Distance(target,origin)<=pitch*3.2f);
            if(parkingBridge)
            {
                target=SafeIdleTarget(a,origin,pitch,dt,out var recoveryOutward,out idlePole,true);
                // Apply the existing idle half-space only at the final approach;
                // earlier withdrawal remains a collision-checked native route.
                if(Vector3.Distance(beforeHand,target)<pitch*.35f) finalIdleOutward=recoveryOutward;
            }
            a.inspectionRequested=target;
            if(bridge) target=InspectionTarget(a,origin,target,pitch,V6InspectionActive?Mathf.Min(dt,.05f):dt);
            float max = pitch * a.links.Length * .999f;
            Vector3 span = target - origin;
            a.capacityExceeded = span.magnitude > max;
            if (a.capacityExceeded) target = origin + span.normalized * max;
            a.hand.position = blendMotion ? Vector3.SmoothDamp(a.hand.position, target, ref a.manualVelocity, manualSmooth, manualSpeed, Mathf.Max(dt,.0001f)) : target;
            Vector3 pole = a.elbowDriver ? Vector3.Lerp(VisualDriverPoint(a.elbowDriver.position, hoverOffset),
                RestDriverPoint(a.hoverElbow), restPoseWeight) - origin : -visualRoot.up;
            if(boundedIdle)pole=idlePole;
            Vector3 dir = a.hand.position-origin;
            Vector3 wanted = Vector3.ProjectOnPlane(pole, dir).normalized;
            if (wanted.sqrMagnitude < .01f) wanted = Vector3.ProjectOnPlane(-visualRoot.up, dir).normalized;
            if (wanted.sqrMagnitude < .01f) wanted = Vector3.ProjectOnPlane(visualRoot.right, dir).normalized;
            if (nativeLinkContinuityV5 && (nativeOwned || bridge))
            {
                // Elbow driver projections can cross a singularity. Preserve the
                // previous pole hemisphere; alternate solver routes are still tested.
                Vector3 prior = Vector3.ProjectOnPlane(a.bend, dir).normalized;
                if (prior.sqrMagnitude > .5f && wanted.sqrMagnitude > .5f)
                {
                    if (Vector3.Dot(prior, wanted) < 0f) wanted = -wanted;
                    a.bend = Vector3.Slerp(prior, wanted, 1f-Mathf.Exp(-10f*dt)).normalized;
                }
                else a.bend = wanted;
            }
            else a.bend = a.bend.sqrMagnitude < .01f ? wanted : Vector3.Slerp(a.bend, wanted, 1-Mathf.Exp(-10*dt));
            bool solved=SolveLinks(a, origin, a.hand.position, pitch, blendMotion, settledHover && livingLeft == 0f && livingRight == 0f && livingYaw == 0f && showOutL == 0f && showOutR == 0f && showFrontL == 0f && showFrontR == 0f, idleOutward, dt, bridge, finalIdleOutward);
            if(!solved)
            {
                a.hand.SetPositionAndRotation(beforeHand,beforeRotation);
                a.inspectionRejectedFrames++;
                if(bridge && V6InspectionActive)a.v6RejectedConsecutive++;
            }
            if(solved && (boundedIdle || parkingBridge) && a.solver!=null && a.solver.Count>=2)
            {
                Vector3 tangent=(a.solver.Best[a.solver.Count]-a.solver.Best[a.solver.Count-1]).normalized;
                if(a.palmAxisLocal.sqrMagnitude>.5f && tangent.sqrMagnitude>.5f)
                {
                    // Align the true imported palm axis, not an assumed FBX Z axis.
                    Quaternion aligned=Quaternion.FromToRotation(rotation*a.palmAxisLocal,tangent)*rotation;
                    float flourish=parkingBridge?0f:(a==left?livingWristL:livingWristR)*idleWristTwist;
                    aligned=Quaternion.AngleAxis(flourish,tangent)*aligned;
                    a.hand.rotation=Quaternion.RotateTowards(parkingBridge?beforeRotation:a.hand.rotation,aligned,160f*dt);
                    if(parkingBridge)a.inspectionWristGap=Quaternion.Angle(a.hand.rotation,aligned);
                }
                else
                {
                    a.hand.rotation=Quaternion.RotateTowards(parkingBridge?beforeRotation:a.hand.rotation,rotation,160f*dt);
                    if(parkingBridge)a.inspectionWristGap=Quaternion.Angle(a.hand.rotation,rotation);
                }
                if(a.clearanceBlocked && Time.unscaledTime>=a.nextIdleWarning)
                {
                    a.nextIdleWarning=Time.unscaledTime+5f;
                    Debug.LogWarning("[Spark Hand V4] "+a.side+" idle target constrained; endpoint error="+a.endpointError.ToString("F4")+"; boundary contacts="+a.latestSolve.idleBoundaryContacts,this);
                }
            }
            if (a.returningToDriver && !a.clearanceBlocked && Vector3.Distance(a.hand.position, target) < .003f &&
                Quaternion.Angle(a.hand.rotation, rotation) < 2f)
            {
                a.returningToDriver = false;
                a.manualVelocity = Vector3.zero;
            }
            if(bridge)
            {
                a.inspectionTargetGap=Vector3.Distance(a.hand.position,a.inspectionRequested);
                if(V6InspectionActive)
                {
                    float elapsed=Mathf.Min(dt,.05f);
                    // Compare actual wrist motion relative to shoulder, not body translation.
                    // A valid stationary hold near target is not a stall.
                    float moved=Vector3.Distance(a.hand.position-origin,beforeHand-beforeShoulder);
                    if(solved)a.v6RejectedConsecutive=0;
                    bool needsTravel=a.inspectionTargetGap>Mathf.Max(.006f,pitch*.10f);
                    bool progressing=solved && moved>Mathf.Max(.000025f,elapsed*.008f);
                    if(needsTravel && !progressing || !solved)
                        a.v6StallSeconds+=elapsed;
                    else a.v6StallSeconds=0f;
                    if(!solved)a.v6RadialSpeed=0f;
                    else a.v6RadialSpeed=Mathf.Min(a.v6RadialSpeed,moved/Mathf.Max(elapsed,.0001f));
                    a.v6Stalled=a.v6StallSeconds>=Mathf.Clamp(inspectionStallLimitV6,.5f,3f);
                }
                if(!parkingBridge)a.inspectionWristGap=Quaternion.Angle(a.hand.rotation,rotation);
                if(solved && a.inspectionReturning && !nativeOwned && a.activeLinks==2 &&
                    finalIdleOutward.sqrMagnitude>.5f && a.inspectionTargetGap<.002f && a.inspectionWristGap<2f && !a.clearanceBlocked)
                { a.inspectionBridge=false; a.inspectionReturning=false; a.inspectionRestVerified=true; }
            }
            a.gripError = native && a.indexTip && a.thumbTip ? Vector3.Distance(goalGrip, (indexContact ? a.indexTip.position : Vector3.Lerp(a.thumbTip.position, a.indexTip.position, .55f)) + a.hand.TransformVector(a.contactOffset)) : 0;
        }
        // Fixed-length chain: choose among collision-scored constrained multi-bend candidates.
        bool SolveLinks(Arm a, Vector3 start, Vector3 end, float pitch, bool manual, bool settledHover, Vector3 idleOutward, float dt, bool bridge, Vector3 finalIdleOutward)
        {
            if(a.solver==null)a.solver=new SparkFinalChainSolver.Workspace(a.links.Length);
            float d=Vector3.Distance(start,end);
            int min=manual?Mathf.Clamp(a.manualMinimumLinks,2,a.links.Length):2;
            int needed=Mathf.Clamp(Mathf.CeilToInt(d/pitch+.12f),min,a.links.Length);
            bool boundedIdle=idleOutward.sqrMagnitude>.5f;
            int n=a.activeLinks<2?needed:a.activeLinks;
            if(needed>n)n=manual?Mathf.Min(needed,n+1):needed; // native target remains authoritative; manual chain deploys one link at a time
            // Preserve a cleared resting chain instead of feeding the shorter bend back into every idle frame.
            else if(!settledHover && needed<n && d<(n-1)*pitch*.90f)n=Mathf.Max(needed,n-1);
            if(boundedIdle)n=2;
            var other=a==left?right:left;
            Vector3 exitDirection = a.hasAuthoredSocket && body ? body.TransformDirection(a.socketDirection) : Vector3.zero;
            SparkFinalChainSolver.Result TryLinks(int count) =>
                a.solver.Solve(start,end,a.bend,visualRoot.up,pitch,count,maximumLinkBend,
                    solverIterations,obstructionLayers,linkClearanceRatio,transform,
                    checkOtherArm&&other!=null?other.solver:null,exitDirection,settledHover,idleOutward,
                    nativeLinkContinuityV5 && a.sampleOwnedByNativeDriver, Mathf.Clamp(480f * dt, 2f, 20f));
            SparkFinalChainSolver.Result result;
            if(bridge)
            {
                float stepDt=V6InspectionActive?Mathf.Min(dt,.05f):dt;
                float swingCap=Mathf.Clamp(600f*stepDt,2f,30f);
                bool accepted=V6InspectionActive
                    ? a.solver.TryAdvancePredictive(start,end,a.inspectionRequested,a.bend,visualRoot.up,pitch,maximumLinkBend,
                        solverIterations,obstructionLayers,linkClearanceRatio,transform,checkOtherArm&&other!=null?other.solver:null,
                        exitDirection,finalIdleOutward,swingCap,stepDt,out result)
                    : a.solver.TryAdvanceInspection(start,end,a.bend,visualRoot.up,pitch,maximumLinkBend,
                        solverIterations,obstructionLayers,linkClearanceRatio,transform,checkOtherArm&&other!=null?other.solver:null,
                        exitDirection,finalIdleOutward,swingCap,dt,out result);
                if(!accepted)
                {
                    a.latestSolve=result; a.clearanceBlocked=true; a.sampleValid=false;
                    a.endpointError=Vector3.Distance(a.solver.Best[a.solver.Count],end);
                    a.blockedFrames++; return false;
                }
            }
            else result=TryLinks(n);
            if (!bridge && result.blocked && !manual && !boundedIdle)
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
            int previousCount = a.activeLinks;
            a.topologyChangedThisSample = n != previousCount && previousCount > 0;
            if(a.topologyChangedThisSample)a.topologyChanges++;
            a.sampleDeltaSeconds = dt;
            a.activeLinks=n; a.clearanceBlocked=result.blocked; a.endpointError=result.endpointError;
            a.bendDegrees=result.bend; a.maximumJointChange=0;
            // Apply invalidates the current sample before solving. The stored frame belongs to the last successful solve.
            bool followsPrevious = Application.isPlaying && (Time.frameCount - a.sampleFrame == 1 || bridge) && previousCount > 0 &&
                a.displayedLinkRotations?.Length == a.links.Length;
            if (a.displayedLinkRotations?.Length != a.links.Length)
                a.displayedLinkRotations = new Quaternion[a.links.Length];
            if (a.linkTurns?.Length != a.links.Length || a.linkSwings?.Length != a.links.Length ||
                a.linkTwists?.Length != a.links.Length || a.linkContinued?.Length != a.links.Length)
            {
                a.linkTurns = new float[a.links.Length]; a.linkSwings = new float[a.links.Length];
                a.linkTwists = new float[a.links.Length]; a.linkContinued = new bool[a.links.Length];
            }
            a.maximumLinkSwing = a.maximumLinkTwist = 0f;
            a.continuingLinkSamples = 0;
            Vector3 normal=result.normal;
            for(int i=0;i<a.links.Length;i++){
                a.linkContinued[i] = false; a.linkTurns[i] = a.linkSwings[i] = a.linkTwists[i] = 0f;
                var link=a.links[i];if(!link)continue;bool on=i<n;
                // Keep each deployed link anchored by its ordinal from the wrist. Any newly
                // activated or recycled pool item is the one at the shoulder-side entry.
                if(on){int segment=n-1-i;var from=a.solver.Best[segment];var to=a.solver.Best[segment+1];var tangent=(to-from).normalized;
                    var up=Vector3.ProjectOnPlane(normal,tangent);if(up.sqrMagnitude<.0001f)up=Vector3.ProjectOnPlane(visualRoot.up,tangent);if(up.sqrMagnitude<.0001f)up=Vector3.ProjectOnPlane(visualRoot.right,tangent);
                    Quaternion q = Quaternion.LookRotation(tangent, up);
                    if (followsPrevious && i < previousCount && link.gameObject.activeSelf)
                    {
                        Quaternion previous = a.displayedLinkRotations[i];
                        Vector3 previousTangent = previous * Vector3.forward;
                        // Parallel transport the link frame to the new tangent. Only axial roll is smoothed.
                        // The solved segment and native contact pose remain authoritative.
                        bool continuousNative = nativeLinkContinuityV5 && (a.sampleOwnedByNativeDriver || bridge);
                        Quaternion transport = continuousNative && Vector3.Dot(previousTangent, tangent) < -.99999f
                            ? Quaternion.AngleAxis(180f, previous * Vector3.up)
                            : Quaternion.FromToRotation(previousTangent, tangent);
                        Vector3 transportedUp = transport * (previous * Vector3.up);
                        if (continuousNative && Vector3.Dot(transportedUp, up) < 0f) up = -up;
                        float desiredTwist = Vector3.SignedAngle(transportedUp, up, tangent);
                        float axialRate = bridge ? Mathf.Clamp(nativeLinkAxialSpeed,60f,240f) : continuousNative ? Mathf.Clamp(nativeLinkAxialSpeed,60f,720f) : 720f;
                        float twist = Mathf.Clamp(desiredTwist, -axialRate * dt, axialRate * dt);
                        q = Quaternion.LookRotation(tangent, Quaternion.AngleAxis(twist, tangent) * transportedUp);
                        a.linkContinued[i] = true;
                        a.linkTurns[i] = Quaternion.Angle(previous, q);
                        a.linkSwings[i] = Vector3.Angle(previousTangent, tangent);
                        a.linkTwists[i] = Mathf.Abs(twist);
                        a.maximumJointChange = Mathf.Max(a.maximumJointChange, a.linkTurns[i]);
                        a.maximumLinkSwing = Mathf.Max(a.maximumLinkSwing, a.linkSwings[i]);
                        a.maximumLinkTwist = Mathf.Max(a.maximumLinkTwist, a.linkTwists[i]);
                        a.continuingLinkSamples++;
                    }
                    // The proximal feed link is translated, never scaled. Its hidden
                    // part remains behind the authored collar seam; Codex must verify occlusion.
                    Vector3 center=bridge && segment==0 && a.solver.FirstExposedLength<pitch-.000001f
                        ?to-tangent*pitch*.5f:(from+to)*.5f;
                    link.SetPositionAndRotation(center,q);
                    a.displayedLinkRotations[i] = q;
                }
                if(link.gameObject.activeSelf!=on)link.gameObject.SetActive(on);
            }
            // Keep the visible wrist attached to the chain even if the constrained route cannot reach.
            // Native contact is then measured as a visual failure, never a fabricated success.
            a.hand.position=a.solver.Best[n];
            a.endpointJump=a.sampledEndpoint?Vector3.Distance(a.hand.position-a.lastEndpoint,start-a.previousShoulder):0;
            a.peakEndpointJump=Mathf.Max(a.peakEndpointJump,a.endpointJump);a.peakLinkTurn=Mathf.Max(a.peakLinkTurn,a.maximumJointChange);
            a.lastEndpoint=a.hand.position;a.previousShoulder=start;a.sampledEndpoint=true;
            if(Application.isPlaying && (boundedIdle || a.sampleOwnedByNativeDriver) && Time.unscaledTime>=a.nextMotionReport)
            {
                a.nextMotionReport=Time.unscaledTime+10f;
                float collar=exitDirection.sqrMagnitude>.5f ? Vector3.Angle(exitDirection,a.solver.Best[1]-start) : -1f;
                Debug.Log("[Spark Hand V4] "+a.side+" "+(boundedIdle?"idle":"native")+" links="+n+" collarAngle="+collar.ToString("F1")+" bend="+result.bend.ToString("F1")+" endpoint="+result.endpointError.ToString("F4")+" blocked="+result.blocked+" boundary="+result.idleBoundaryContacts,this);
            }
            a.sampleFrame=Time.frameCount;a.sampleValid=true;a.blockedFrames=result.blocked?a.blockedFrames+1:0;
            return true;
        }
        public void PreviewPose(bool leftSide, HandPose pose)
        {
            var a=GetArm(leftSide); if(a?.joints==null)return;
            manualPreview=true; a.manual=true;
            int indexHinge = 0, thumbHinge = 0;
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
                if (!leftSide && pose == HandPose.Pinch && j.finger <= 1)
                {
                    // Match the original thumb to a lightly curled index without overfolding the tip.
                    var angles = j.finger == 0 ? RightThumbPinch : RightIndexPinch;
                    int hinge = j.finger == 0 ? thumbHinge++ : indexHinge++;
                    if (hinge < angles.Length && j.limit > 0f)
                    {
                        j.manualCurl = Mathf.Clamp01(angles[hinge] / j.limit);
                        j.manualSpread = 0f;
                    }
                }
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
