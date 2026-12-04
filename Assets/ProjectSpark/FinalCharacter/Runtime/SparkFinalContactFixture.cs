using UnityEngine;
namespace ProjectSpark.FinalCharacter
{
    [DefaultExecutionOrder(2020)] [DisallowMultipleComponent]
    public sealed class SparkFinalContactFixture:MonoBehaviour
    {
        public SparkFinalRig rig;public Rigidbody item;public Transform destination;public bool left;
        [Min(.002f)]public float tolerance=.008f;[Min(.01f)]public float lift=.1f;[Min(2)]public float timeout=15;
        public enum Phase{Idle,Prepare,Approach,Close,Lift,Carry,Rotate,Place,Release,Withdraw,Complete,Failed}
        public Phase State{get;private set;} public string Result{get;private set;}="Not run";
        public bool Running => active;
        public bool IsHolding => active && held;
        public bool Paused { get; set; }
        public SparkFinalSurfaceGrip.Sample Contact{get;private set;}
        static readonly System.Collections.Generic.Dictionary<SparkFinalRig, (int hands, bool priorPreview)> Leases = new();
        SparkFinalRig leasedRig;SparkFinalRig.Arm arm;Collider shape;Vector3 initial,offset,goal;Quaternion gripRot,offsetRot;float elapsed,stable;bool held,active,wasKinematic,oldManual;Vector3 oldPosition,oldEuler;Vector2[] jointControls;
        int handLease;
        Vector3 Mid=>Vector3.Lerp(arm.thumbTip.position,arm.indexTip.position,.5f);
        public bool Begin(){if(!Application.isPlaying||active||!rig||!item||!destination||item.transform.parent!=transform||!destination.IsChildOf(transform)||!rig.character||rig.character.WarningActive||rig.NativeOwnsArm(left))return false;
            arm=rig.GetArm(left);shape=item.GetComponent<Collider>();if(arm==null||!arm.hand||!arm.indexTip||!arm.thumbTip||arm.joints==null||!shape||!shape.enabled||shape.isTrigger)return false;
            int hand = left ? 1 : 2;
            if (!Leases.TryGetValue(rig, out var lease)) lease = (0, rig.manualPreview);
            if ((lease.hands & hand) != 0) return false;
            Leases[rig] = (lease.hands | hand, lease.priorPreview);
            leasedRig = rig;
            handLease = hand;
            initial=item.position;gripRot=arm.hand.rotation;wasKinematic=item.isKinematic;item.isKinematic=true;oldManual=arm.manual;oldPosition=arm.manualPosition;oldEuler=arm.manualEuler;
            if (jointControls == null || jointControls.Length != arm.joints.Length) jointControls = new Vector2[arm.joints.Length];
            for (int i=0;i<jointControls.Length;i++) jointControls[i]=new Vector2(arm.joints[i].manualCurl,arm.joints[i].manualSpread);
            active=true;held=false;Contact=default;rig.PreviewPose(left,SparkFinalRig.HandPose.Open);Set(Phase.Prepare);Result="Running contact fixture";return true;}
        void Set(Phase p){State=p;elapsed=stable=0;}
        void Aim(Vector3 p,Quaternion q){goal=p;var local=arm.hand.InverseTransformPoint(Mid);rig.SetManualTarget(left,p-q*Vector3.Scale(local,arm.hand.lossyScale),q);}
        bool At()=>Vector3.Distance(Mid,goal)<=tolerance&&!arm.clearanceBlocked&&!arm.capacityExceeded;
        void LateUpdate(){if(!active)return;if(!rig||!item||!destination||!rig.character||rig.character.WarningActive||rig.NativeOwnsArm(left)){End(false,"Interrupted");return;}if(Paused)return;elapsed+=Time.unscaledDeltaTime;if(elapsed>timeout){End(false,"Timeout: "+State);return;}
            Vector3 up=rig.visualRoot.up;
            if(held){Vector3 p=Mid+arm.hand.rotation*offset;Quaternion q=arm.hand.rotation*offsetRot;Vector3 delta=p-item.position;if(delta.sqrMagnitude>1e-10f&&item.SweepTest(delta.normalized,out var hit,delta.magnitude,QueryTriggerInteraction.Ignore)){End(false,"Held object path blocked by "+hit.collider.name);return;}item.position=p;item.rotation=q;Physics.SyncTransforms();}
            switch(State){
            case Phase.Prepare:Aim(initial+up*lift,gripRot);if(At())Set(Phase.Approach);break;
            case Phase.Approach:Aim(initial,gripRot);if(At()){rig.PreviewPose(left,SparkFinalRig.HandPose.Pinch);Set(Phase.Close);}break;
            case Phase.Close:Aim(initial,gripRot);SparkFinalSurfaceGrip.FitManual(arm,shape);Contact=SparkFinalSurfaceGrip.Measure(arm,shape,tolerance);stable=Contact.valid&&At()?stable+Time.unscaledDeltaTime:0;if(stable>.18f){offset=Quaternion.Inverse(arm.hand.rotation)*(item.position-Mid);offsetRot=Quaternion.Inverse(arm.hand.rotation)*item.rotation;held=true;Set(Phase.Lift);}break;
            case Phase.Lift:Aim(initial+up*lift-gripRot*offset,gripRot);if(At())Set(Phase.Carry);break;
            case Phase.Carry:Aim(destination.position+up*lift-gripRot*offset,gripRot);if(At())Set(Phase.Rotate);break;
            case Phase.Rotate:var q=destination.rotation*Quaternion.Inverse(offsetRot);Aim(destination.position+up*lift-q*offset,q);if(At()&&Quaternion.Angle(arm.hand.rotation,q)<3)Set(Phase.Place);break;
            case Phase.Place:var r=destination.rotation*Quaternion.Inverse(offsetRot);Aim(destination.position-r*offset,r);if(At()&&Vector3.Distance(item.position,destination.position)<tolerance&&Quaternion.Angle(item.rotation,destination.rotation)<3){held=false;rig.PreviewPose(left,SparkFinalRig.HandPose.Open);Set(Phase.Release);}break;
            case Phase.Release:if(elapsed>.4f)Set(Phase.Withdraw);break;
            case Phase.Withdraw:Aim(destination.position+up*lift,arm.hand.rotation);if(At())End(true,"Measured opposing contacts and placement passed; visual review required");break;
            }
        }
        public void Cancel()=>End(false,"Cancelled");void OnDisable()=>Cancel();
        void End(bool ok, string reason)
        {
            if (!active) return;
            held = false;
            active = false;
            if (!ReferenceEquals(leasedRig, null) && Leases.TryGetValue(leasedRig, out var lease))
            {
                int remaining = lease.hands & ~handLease;
                if (remaining != 0) Leases[leasedRig] = (remaining, lease.priorPreview);
                else
                {
                    Leases.Remove(leasedRig);
                    if (leasedRig) leasedRig.manualPreview = lease.priorPreview;
                }
            }
            leasedRig = null;
            if (item) item.isKinematic = wasKinematic;
            if (rig && arm != null)
            {
                arm.manual = oldManual;
                arm.manualPosition = oldPosition;
                arm.manualEuler = oldEuler;
                for (int i = 0; i < jointControls.Length; i++)
                {
                    arm.joints[i].manualCurl = jointControls[i].x;
                    arm.joints[i].manualSpread = jointControls[i].y;
                }
            }
            State = ok ? Phase.Complete : Phase.Failed;
            Result = reason;
            Debug.Log("[Spark Contact QA] " + reason, this);
        }
    }
}
