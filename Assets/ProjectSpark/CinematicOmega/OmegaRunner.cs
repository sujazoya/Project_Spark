#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace ProjectSpark.CinematicOmega
{
    [DefaultExecutionOrder(32000)]
    public sealed class OmegaRunner : MonoBehaviour
    {
        public static OmegaRunner Active {get;private set;}
        public string Status {get;private set;} = "Idle";
        public string RunPath {get;private set;}
        public int Done {get;private set;} public int Total {get;private set;}
        public bool Paused {get;private set;}
        bool stop, isolated, cleanupFailed, nativeJobActive, cameraProblem;
        OmegaNativeBridge bridge; OmegaDirector director = new OmegaDirector(); StreamWriter events;
        Camera manualCamera; Transform manualTarget;
        public static OmegaRunner Create()
        {
            if(Active) throw new InvalidOperationException("Production already running");
            var go = new GameObject("[Cinematic OMEGA - temporary]"); go.hideFlags = HideFlags.DontSave; DontDestroyOnLoad(go);
            Active=go.AddComponent<OmegaRunner>(); return Active;
        }
        public void StartProduction(OmegaPlan plan, OmegaNativeBridge native, bool manual, Camera cam=null, Transform target=null, string resumePath=null)
        {
            bridge=native; manualCamera=cam; manualTarget=target; plan.settings.Normalize();
            RunPath=resumePath ?? Path.Combine(OmegaIO.Root(plan.settings.outputRoot),plan.runId); Directory.CreateDirectory(RunPath);
            OmegaIO.CheckDisk(RunPath,plan.settings.minimumFreeGB);
            if(!manual && !bridge) throw new InvalidOperationException("A native adapter is required");
            OmegaIO.WriteJson(Path.Combine(RunPath,"plan.json"),plan); Total=plan.jobs.Length;
            StartCoroutine(Drive(Run(plan,manual)));
        }
        public void TogglePause() { Paused=!Paused; }
        public void StopSafely() { stop=true; Paused=false; }
        void LateUpdate() { if(!director.Tick()) cameraProblem=true; }
        IEnumerator Drive(IEnumerator routine)
        {
            try {
                while(true) {
                    bool moved=false; object value=null; Exception error=null;
                    try { moved=routine.MoveNext(); if(moved) value=routine.Current; } catch(Exception e) { error=e; }
                    if(error!=null) { Status="Fault: "+error.Message; Debug.LogException(error); break; }
                    if(!moved) break;
                    yield return value;
                }
            } finally { (routine as IDisposable)?.Dispose(); Cleanup(); if(Active==this) Active=null; Destroy(gameObject); }
        }
        IEnumerator Run(OmegaPlan plan,bool manual)
        {
            if(!manual) {
                if(!bridge.BeginIsolatedSession(out string why)) { Status="Blocked: "+why; File.WriteAllText(Path.Combine(RunPath,"BLOCKED.txt"),Status); yield break; }
                isolated=true;
            }
            foreach(var job in plan.jobs) {
                while(Paused && !stop) yield return null;
                if(stop||cleanupFailed) break;
                var dir=OmegaIO.JobDirectory(RunPath,job); Directory.CreateDirectory(dir);
                var resultPath=Path.Combine(dir,"result.json");
                if(File.Exists(resultPath)) { var previous=OmegaIO.ReadJson<OmegaResult>(resultPath); if(previous!=null && (previous.status=="Passed"||previous.status=="Captured")) { Done++; continue; } }
                // Every retry gets a distinct immutable attempt folder.
                var attempt=Path.Combine(dir,"attempt_"+OmegaIO.NewId()); Directory.CreateDirectory(attempt);
                var result=new OmegaResult{jobKey=job.Key,id=job.item.id,kind=job.item.kind,revision=job.item.revision,angle=job.angle.ToString(),startedUtc=DateTime.UtcNow.ToString("o"),status="Interrupted",manual=manual};
                OmegaIO.WriteJson(Path.Combine(attempt,"result.json"),result);
                Status=job.item.title+" / "+job.angle; cameraProblem=false;
                var it=Capture(job,plan.settings,manual,attempt,result);
                Exception failure=null;
                try {
                    while(true) {
                        bool next=false; object current=null;
                        try { next=it.MoveNext(); if(next) current=it.Current; } catch(Exception e) { failure=e; }
                        if(failure!=null||!next) break;
                        yield return current;
                    }
                } finally { (it as IDisposable)?.Dispose(); EndJob(); }
                if(failure!=null) { result.status="Failed"; result.reason=failure.Message; Debug.LogException(failure); }
                if(cleanupFailed) { result.status="Blocked"; result.reason="Native cancellation/idle confirmation failed; production halted."; }
                result.endedUtc=DateTime.UtcNow.ToString("o"); result.authentic=!manual && job.angle==OmegaAngle.Native && result.status=="Passed";
                OmegaIO.WriteJson(Path.Combine(attempt,"result.json"),result); OmegaIO.WriteJson(resultPath,result); Done++;
            }
            Status=cleanupFailed?"Halted: native operation not confirmed idle":stop?"Stopped":"Finished; inspect individual job results";
            File.WriteAllText(Path.Combine(RunPath,"session_status.txt"),Status);
            if(!manual && !stop && !cleanupFailed && plan.settings.autoExport) {
                Cleanup();
                if(!cleanupFailed) try { OmegaExport.Start(RunPath,plan.settings.pythonExe,plan.settings.ffmpegExe,false); } catch(Exception e) { File.WriteAllText(Path.Combine(RunPath,"export_launch_error.txt"),e.ToString()); Debug.LogException(e); }
            }
        }
        IEnumerator Capture(OmegaJob job,OmegaSettings settings,bool manual,string attempt,OmegaResult result)
        {
            OmegaIO.CheckDisk(attempt,settings.minimumFreeGB);
            var frames=Path.Combine(attempt,"frames"); var shots=Path.Combine(attempt,"screenshots"); Directory.CreateDirectory(frames); Directory.CreateDirectory(shots);
            using(var index=new StreamWriter(Path.Combine(attempt,"frames.jsonl"))) {
                events=new StreamWriter(Path.Combine(attempt,"moments.jsonl")); events.AutoFlush=true; OmegaMoments.Raised+=Mark;
                if(!manual) {
                    if(job.angle!=OmegaAngle.Native && !job.item.replayable) { result.status="Blocked";result.reason="Native replay not supported";yield break; }
                    nativeJobActive=true;
                    if(!bridge.StartNativeJob(job.item,job.angle!=OmegaAngle.Native,out string reason)) { result.status="Blocked";result.reason=reason;yield break; }
                }
                float began=Time.realtimeSinceStartup, startCapture=-1, nextFrame=0, lastDisk=began;
                bool cameraBound=false; string evidence=""; var final=OmegaState.Running; int count=0;
                var hashes=new HashSet<string>();
                while(!stop) {
                    float now=Time.realtimeSinceStartup;
                    if(now-began>= (manual?settings.manualSeconds:settings.maxSeconds) || count>=settings.maxFrames) { result.status=manual?"Captured":"Blocked";result.reason=manual?"Manual session; not verified gameplay":"Capture time/frame limit reached before native completion";break; }
                    if(now-lastDisk>2) { OmegaIO.CheckDisk(attempt,settings.minimumFreeGB);lastDisk=now; }
                    if(!manual) {
                        string why=""; if(!bridge || !bridge.IsCaptureSafe(out why)) { result.status="Blocked";result.reason=bridge?"Native safety gate: "+why:"Adapter destroyed";break; }
                        final=bridge.PollNativeJob(out evidence);
                        if(final==OmegaState.Blocked||final==OmegaState.Failed) { result.status=final.ToString();result.reason=evidence;break; }
                        if(!bridge.IsCaptureReady) { if(final==OmegaState.Passed) { result.status="Blocked";result.reason="Native operation ended before capture readiness";break; } yield return null;continue; }
                    }
                    if(!cameraBound) {
                        if(job.angle!=OmegaAngle.Native && !manual && !bridge.CanOverrideCamera) {result.status="Blocked";result.reason="Camera override not authorized by adapter";break;}
                        if(!director.Begin(manual?manualCamera:bridge.DirectorCamera,manual?manualTarget:bridge.DirectorTarget,job.angle,settings.collisionMask)) {result.status="Blocked";result.reason=director.LastProblem;break;}
                        cameraBound=true; startCapture=now;nextFrame=now;
                    }
                    if(cameraProblem) {result.status="Blocked";result.reason=director.LastProblem;break;}
                    if(now>=nextFrame || final==OmegaState.Passed) {
                        yield return new WaitForEndOfFrame();
                        if(stop) break;
                        if(cameraProblem) {result.status="Blocked";result.reason=director.LastProblem;break;}
                        var texture=ScreenCapture.CaptureScreenshotAsTexture();
                        try {
                            if(!texture) throw new IOException("Game View capture returned no image");
                            if(count>0 && (texture.width!=result.width||texture.height!=result.height)) throw new IOException("Game View resolution changed during capture");
                            result.width=texture.width;result.height=texture.height;
                            byte[] png=texture.EncodeToPNG(); if(png==null||png.Length==0) throw new IOException("Empty PNG");
                            string name="frame_"+count.ToString("D6")+".png"; File.WriteAllBytes(Path.Combine(frames,name),png);
                            var quality=Quality(texture); quality.file=name;quality.time=Time.realtimeSinceStartup-startCapture;
                            index.WriteLine(JsonUtility.ToJson(quality)); index.Flush();
                            if(quality.accepted && (count%settings.screenshotEvery==0 || final==OmegaState.Passed)) {
                                using(var sha=System.Security.Cryptography.SHA256.Create()) { if(hashes.Add(Convert.ToBase64String(sha.ComputeHash(png)))) { File.WriteAllBytes(Path.Combine(shots,name),png);result.acceptedScreenshots++; } }
                            }
                            count++;result.frames=count;result.duration=(float)quality.time;
                        } finally { if(texture) Destroy(texture); }
                        nextFrame=Time.realtimeSinceStartup+1f/settings.captureFps;
                    }
                    if(final==OmegaState.Passed) { result.evidence=evidence; result.status=string.IsNullOrWhiteSpace(evidence)?"Blocked":"Passed";result.reason=result.status=="Passed"?"":"Native completion lacks evidence";break; }
                    yield return null;
                }
                if(stop) {result.status="Interrupted";result.reason="User requested stop";}
                if(result.frames==0 && (result.status=="Passed"||result.status=="Captured")) {result.status="Blocked";result.reason="No recorded frames";}
            }
        }
        static OmegaFrame Quality(Texture2D t)
        {
            // Lightweight pixel statistics; not a semantic or artistic assessment.
            var pixels=t.GetPixels32(); int stride=Mathf.Max(1,pixels.Length/4096), n=0; double sum=0,sq=0,edge=0,prev=0;
            for(int i=0;i<pixels.Length;i+=stride) {var c=pixels[i];double y=(.2126*c.r+.7152*c.g+.0722*c.b)/255;sum+=y;sq+=y*y;if(n>0)edge+=Math.Abs(y-prev);prev=y;n++;}
            float mean=(float)(sum/n),variance=(float)Math.Max(0,sq/n-mean*mean),e=(float)(edge/Math.Max(1,n-1));
            return new OmegaFrame{mean=mean,variance=variance,edge=e,accepted=mean>.035f&&mean<.97f&&variance>.0008f};
        }
        [Serializable] sealed class Moment {public string name,evidence,utc; public float realtime;}
        void Mark(string name,string evidence) { if(events!=null) events.WriteLine(JsonUtility.ToJson(new Moment{name=name,evidence=evidence,utc=DateTime.UtcNow.ToString("o"),realtime=Time.realtimeSinceStartup})); }
        void EndJob()
        {
            OmegaMoments.Raised-=Mark; events?.Dispose();events=null; director.End();
            if(nativeJobActive) { nativeJobActive=false; try { if(!bridge || !bridge.CancelAndConfirmIdle(out string why)) {cleanupFailed=true;Debug.LogError("OMEGA: native idle not confirmed");} } catch(Exception e) {cleanupFailed=true;Debug.LogException(e);} }
        }
        void Cleanup() { EndJob(); if(isolated) {isolated=false; if(cleanupFailed) { Debug.LogError("OMEGA: isolated scope retained by adapter; inspect native state before restoring saves"); return; } try{if(bridge)bridge.EndIsolatedSession();else throw new InvalidOperationException("Isolation adapter destroyed");}catch(Exception e){cleanupFailed=true;Debug.LogException(e);if(!string.IsNullOrEmpty(RunPath))File.WriteAllText(Path.Combine(RunPath,"isolation_recovery_required.txt"),e.ToString());} } }
        void OnDestroy() { Cleanup(); if(Active==this) Active=null; }
    }
}
#endif
