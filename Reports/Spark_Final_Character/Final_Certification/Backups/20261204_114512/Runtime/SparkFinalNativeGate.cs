using UnityEngine;
namespace ProjectSpark.FinalCharacter
{
    [DisallowMultipleComponent]
    public sealed class SparkFinalNativeGate : MonoBehaviour
    {
        public bool enforce;
        [Min(.001f)] public float contactTolerance=.012f;
        [Min(.0005f)] public float chainTolerance=.002f;
        public string LastDecision {get;private set;}="Not evaluated";
        public int Accepted {get;private set;}
        public int Rejected {get;private set;}
        public static bool BeforeWireCommit(Component owner,Transform socket,bool pointer,out string reason)
        {
            reason=null;if(!owner)return true;var gate=owner.GetComponent<SparkFinalNativeGate>();
            if(!gate||!gate.enforce)return true;
            if(pointer){gate.LastDecision="Reviewed pointer path; native policy retained";return true;}
            bool pass=gate.EvaluateSocket(socket,out reason);gate.LastDecision=pass?"Visible hand contact accepted":reason;
            if(pass)gate.Accepted++;else {gate.Rejected++;var signals=gate.GetComponent<SparkFinalFaceSignals>();if(signals)signals.Publish(gate,SparkFinalFaceSignals.Signal.Blocked,80,2f);Debug.LogWarning("[Spark Final gate] "+reason,gate);}return pass;
        }
        public bool EvaluateSocket(Transform socket,out string reason)
        {
            reason="Final rig or socket unavailable";var rig=GetComponent<SparkFinalRig>();if(!rig||!rig.isActiveAndEnabled||!socket)return false;
            if(!rig.character||rig.character.WarningActive){reason="Warning or character unavailable";return false;}
            if(rig.obstructionLayers.value==0){reason="No obstruction mask configured";return false;}
            var arm=rig.right;if(arm==null||!arm.hand||!arm.indexTip||!arm.thumbTip){reason="Right contact rig unavailable";return false;}
            arm.sampleValid=false;rig.Evaluate(0f); // native pose sampled immediately; do not advance interpolation
            if(!arm.sampleValid||arm.sampleFrame!=Time.frameCount||arm.clearanceBlocked||arm.capacityExceeded||arm.endpointError>chainTolerance){reason="Visible chain route failed before commit";return false;}
            float gap=Vector3.Distance(Vector3.Lerp(arm.thumbTip.position,arm.indexTip.position,.55f)+arm.hand.TransformVector(arm.contactOffset),socket.position);
            if(float.IsNaN(gap)||gap>contactTolerance){reason="Visible grip/socket gap "+gap.ToString("F4")+" exceeds tolerance";return false;}
            reason=null;return true;
        }
    }
}
