#if UNITY_EDITOR
using UnityEngine;
namespace ProjectSpark.CinematicOmega
{
    public sealed class OmegaDirector
    {
        Camera camera; Transform target; Vector3 localPosition; Quaternion localRotation; float fieldOfView, ortho; bool active;
        OmegaAngle angle; int mask; float began; public string LastProblem {get;private set;}
        public bool Begin(Camera cam, Transform subject, OmegaAngle mode, int collisionMask)
        {
            End(); LastProblem = ""; if(mode == OmegaAngle.Native) return true;
            if (!cam || !subject || !cam.isActiveAndEnabled) { LastProblem = "No active camera/subject"; return false; }
            camera = cam; target = subject; angle = mode; mask = collisionMask; began = Time.realtimeSinceStartup;
            localPosition = cam.transform.localPosition; localRotation = cam.transform.localRotation; fieldOfView = cam.fieldOfView; ortho = cam.orthographicSize; active = true; return true;
        }
        public bool Tick()
        {
            if(!active) return true;
            if(!camera || !target) { LastProblem = "Camera/target destroyed"; return false; }
            // Use bounds of the selected subject, not global scene bounds. Re-evaluate target motion.
            var p = target.position; float radius = 0.5f;
            // Only the target's direct renderer; complex rigs can supply a dedicated focus anchor.
            var r = target.GetComponent<Renderer>(); if (r) { p = r.bounds.center; radius = Mathf.Max(.12f,r.bounds.extents.magnitude); }
            float yaw = 0, pitch = 30, dist = 4f;
            switch(angle) {
                case OmegaAngle.Wide: yaw=25; pitch=25;dist=6;break;
                case OmegaAngle.Left45: yaw=-45;break;
                case OmegaAngle.Right45: yaw=45;break;
                case OmegaAngle.Top: pitch=85;dist=4;break;
                case OmegaAngle.Low: pitch=8;dist=4;break;
                case OmegaAngle.Orbit: yaw=(Time.realtimeSinceStartup-began)*15;pitch=24;break;
                case OmegaAngle.Macro: pitch=22;dist=2.4f;break;
                case OmegaAngle.Hero: yaw=15;pitch=12;dist=3.5f;break;
            }
            var offset = Quaternion.Euler(pitch,yaw,0) * Vector3.back * Mathf.Max(.5f,radius*dist);
            var pos = p + offset;
            // Cast from candidate toward the subject; ignore the subject hierarchy but reject real obstructions.
            var hits = Physics.RaycastAll(pos,(p-pos).normalized,offset.magnitude,mask,QueryTriggerInteraction.Ignore);
            foreach(var hit in hits) if(hit.transform && hit.transform != target && !hit.transform.IsChildOf(target) && !target.IsChildOf(hit.transform)) { LastProblem="Camera path occluded by "+hit.transform.name; return false; }
            camera.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(p-pos,Vector3.up));
            camera.fieldOfView = angle == OmegaAngle.Macro ? 35 : 50;
            if(camera.orthographic) camera.orthographicSize = Mathf.Max(.2f,radius*(angle==OmegaAngle.Wide?2.5f:1.3f));
            LastProblem=""; return true;
        }
        public void End()
        {
            if(active && camera) { camera.transform.localPosition=localPosition; camera.transform.localRotation=localRotation; camera.fieldOfView=fieldOfView; camera.orthographicSize=ortho; }
            active=false; camera=null; target=null;
        }
    }
}
#endif
