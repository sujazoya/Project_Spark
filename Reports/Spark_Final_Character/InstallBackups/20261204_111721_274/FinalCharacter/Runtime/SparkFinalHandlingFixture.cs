using System;
using UnityEngine;
namespace ProjectSpark.FinalCharacter
{
    // An isolated, opt-in visual QA fixture. Never attach this to a live game component.
    [DefaultExecutionOrder(1990)]
    public sealed class SparkFinalHandlingFixture:MonoBehaviour
    {
        public SparkFinalRig rig;
        public Transform testObject, destination;
        public bool left;
        [Min(.01f)] public float approachClearance=.08f;
        [Min(.001f)] public float contactTolerance=.012f;
        [Min(1f)] public float stageTimeout=12;
        public enum Phase { Idle, Prepare, Approach, Close, Lift, Transport, Rotate, Place, Release, Withdraw, Complete, Failed }
        public Phase State {get;private set;}
        public string Result {get;private set;}="Not run";
        SparkFinalRig.Arm arm; Quaternion initialRotation, gripRotation, heldOffsetRotation;
        Vector3 initialPosition, heldOffset, lastTarget; float elapsed; bool held, captured;
        bool previousManual, previousPreview; Vector3 previousTarget, previousEuler; float[] previousCurls;
        public bool Begin(){
            if(!Application.isPlaying||!rig||!testObject||!destination||!testObject.IsChildOf(transform)||!destination.IsChildOf(transform)||rig.NativeOwnsArm(left)||!rig.character||rig.character.WarningActive||State!=Phase.Idle)return false;
            arm=rig.GetArm(left);if(arm==null||!arm.hand||!arm.thumbTip||!arm.indexTip||arm.joints==null)return false;
            initialPosition=testObject.position;initialRotation=testObject.rotation;gripRotation=arm.hand.rotation;
            previousManual=arm.manual;previousPreview=rig.manualPreview;previousTarget=arm.manualPosition;previousEuler=arm.manualEuler;previousCurls=new float[arm.joints.Length];for(int i=0;i<previousCurls.Length;i++)previousCurls[i]=arm.joints[i].manualCurl;
            captured=true;rig.PreviewPose(left,SparkFinalRig.HandPose.Open);Set(Phase.Prepare);Result="Running isolated manipulation";return true;
        }
        Vector3 Grip()=>Vector3.Lerp(arm.thumbTip.position,arm.indexTip.position,.55f);
        void Set(Phase state){State=state;elapsed=0;}
        void Aim(Vector3 point,Quaternion rotation){Vector3 local=arm.hand.InverseTransformPoint(Grip());Vector3 offset=rotation*Vector3.Scale(local,arm.hand.lossyScale);lastTarget=point;rig.SetManualTarget(left,point-offset,rotation);}
        bool At(Vector3 point)=>Vector3.Distance(Grip(),point)<=contactTolerance&&!arm.clearanceBlocked&&!arm.capacityExceeded;
        void LateUpdate(){
            if(!captured)return;
            if(!rig||!testObject||!destination||rig.NativeOwnsArm(left)||!rig.character||rig.character.WarningActive){Finish(false,"Interrupted");return;}
            elapsed+=Time.unscaledDeltaTime;if(elapsed>stageTimeout){Finish(false,"Timeout at "+State);return;}
            var up=rig.visualRoot.up;
            if(held){testObject.SetPositionAndRotation(Grip()+arm.hand.rotation*heldOffset,arm.hand.rotation*heldOffsetRotation);}
            switch(State){
                case Phase.Prepare:Aim(initialPosition+up*approachClearance,gripRotation);if(At(lastTarget))Set(Phase.Approach);break;
                case Phase.Approach:Aim(initialPosition,gripRotation);if(At(lastTarget)){rig.PreviewPose(left,SparkFinalRig.HandPose.Pinch);Set(Phase.Close);}break;
                case Phase.Close:Aim(initialPosition,gripRotation);if(elapsed>.5f&&At(lastTarget)){heldOffset=Quaternion.Inverse(arm.hand.rotation)*(testObject.position-Grip());heldOffsetRotation=Quaternion.Inverse(arm.hand.rotation)*testObject.rotation;held=true;Set(Phase.Lift);}break;
                case Phase.Lift:Aim(initialPosition+up*approachClearance,gripRotation);if(At(lastTarget))Set(Phase.Transport);break;
                case Phase.Transport:Aim(destination.position+up*approachClearance,gripRotation);if(At(lastTarget))Set(Phase.Rotate);break;
                case Phase.Rotate:var rot=destination.rotation*Quaternion.Inverse(heldOffsetRotation);Aim(destination.position+up*approachClearance-rot*heldOffset,rot);if(At(lastTarget)&&Quaternion.Angle(arm.hand.rotation,rot)<3)Set(Phase.Place);break;
                case Phase.Place:var final=destination.rotation*Quaternion.Inverse(heldOffsetRotation);Aim(destination.position-final*heldOffset,final);if(At(lastTarget)&&Vector3.Distance(testObject.position,destination.position)<contactTolerance&&Quaternion.Angle(testObject.rotation,destination.rotation)<4){held=false;rig.PreviewPose(left,SparkFinalRig.HandPose.Open);Set(Phase.Release);}break;
                case Phase.Release:if(elapsed>.4f)Set(Phase.Withdraw);break;
                case Phase.Withdraw:Aim(destination.position+up*approachClearance,arm.hand.rotation);if(At(lastTarget))Finish(true,"Fixture path complete; review physical finger contact visually.");break;
            }
        }
        public void Cancel(){if(captured)Finish(false,"Cancelled");}
        void OnDisable(){Cancel();}
        void Finish(bool ok,string reason){
            held=false;if(!ok&&testObject)testObject.SetPositionAndRotation(initialPosition,initialRotation); // fixture reset, not gameplay teleport
            if(rig&&arm!=null){rig.manualPreview=previousPreview;arm.manual=previousManual;arm.manualPosition=previousTarget;arm.manualEuler=previousEuler;for(int i=0;i<previousCurls.Length;i++)arm.joints[i].manualCurl=previousCurls[i];}
            captured=false;State=ok?Phase.Complete:Phase.Failed;Result=reason;Debug.Log("[Spark fixture] "+reason,this);
        }
    }
}
