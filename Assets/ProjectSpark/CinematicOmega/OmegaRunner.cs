#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Stopwatch = System.Diagnostics.Stopwatch;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;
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
        public OmegaResult Current { get; private set; }
        bool stop, isolated, cleanupFailed, nativeJobActive, cameraProblem;
        OmegaNativeBridge bridge; OmegaDirector director = new OmegaDirector(); StreamWriter events;
        Camera manualCamera; Transform manualTarget;
        RecorderController recorder;
        RecorderControllerSettings recorderSettings;
        MovieRecorderSettings movie;
        bool momentPending, activeDirection, observing, audioFailure;
        void OnRecorderLog(string text,string trace,LogType severity)
        {
            if(text!=null && text.Contains("AudioRender.") && text.Contains("not recording")) audioFailure=true;
        }
        OmegaResult profileResult;
        public static OmegaRunner Create()
        {
            if(Active) throw new InvalidOperationException("Production already running");
            var go = new GameObject("[Cinematic OMEGA - temporary]"); go.hideFlags = HideFlags.DontSave; DontDestroyOnLoad(go);
            Active=go.AddComponent<OmegaRunner>(); return Active;
        }
        public void StartProduction(OmegaPlan plan, OmegaNativeBridge native, bool manual, Camera cam=null, Transform target=null, string resumePath=null)
        {
            if (Total != 0) throw new InvalidOperationException("This runner already owns a production queue.");
            try { StartQueue(plan,native,manual,cam,target,resumePath); }
            catch
            {
                if (Active == this) Active=null;
                Destroy(gameObject);
                throw;
            }
        }
        void StartQueue(OmegaPlan plan,OmegaNativeBridge native,bool manual,Camera cam,Transform target,string resumePath)
        {
            if (!OmegaNativeSafety.IsIsolated(out var why)) throw new InvalidOperationException(why);
            if (plan == null || plan.settings == null || plan.jobs == null || plan.jobs.Length == 0 ||
                string.IsNullOrEmpty(plan.runId) || plan.runId != OmegaIO.Safe(plan.runId))
                throw new ArgumentException("Invalid production plan.");
            bridge=native; manualCamera=cam; manualTarget=target; plan.settings.Normalize();
            RunPath=Path.Combine(OmegaIO.Root(plan.settings.outputRoot),plan.runId);
            if (resumePath != null && !string.Equals(Path.GetFullPath(resumePath), RunPath, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Resume path differs from the production plan.");
            OmegaIO.CheckCaptureMemory(true);
            if(!manual && !bridge) throw new InvalidOperationException("A native adapter is required");
            OmegaIO.CheckDisk(RunPath,plan.settings.minimumFreeGB);
            Directory.CreateDirectory(RunPath);
            OmegaIO.WriteJson(Path.Combine(RunPath,"plan.json"),plan); Total=plan.jobs.Length;
            StartCoroutine(Drive(Run(plan,manual)));
        }
        public void TogglePause() { Paused=!Paused; }
        public void StopSafely() { stop=true; Paused=false; }
        void LateUpdate()
        {
            if (!activeDirection && profileResult == null) return;
            if (observing && bridge) bridge.ObserveLiveGameplay();
            long began = Stopwatch.GetTimestamp();
            cameraProblem = !director.Tick();
            var result = profileResult;
            if (result == null) return;
            float ms = ElapsedMs(began);
            result.directorMeanMs += (ms - result.directorMeanMs) / ++result.directorSamples;
            result.directorPeakMs = Mathf.Max(result.directorPeakMs, ms);
        }
        static float ElapsedMs(long began) => (Stopwatch.GetTimestamp() - began) * (1000f / Stopwatch.Frequency);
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
                if (string.IsNullOrEmpty(job.item.blockedReason) && HasReusableCapture(dir, resultPath, job, plan.settings, manual)) { Done++; continue; }
                // Every retry gets a distinct immutable attempt folder.
                var attempt=Path.Combine(dir,"attempt_"+OmegaIO.NewId()); Directory.CreateDirectory(attempt);
                var result=new OmegaResult{jobKey=job.Key,id=job.item.id,kind=job.item.kind,revision=job.item.revision,angle=job.angle.ToString(),startedUtc=DateTime.UtcNow.ToString("o"),status="Interrupted",manual=manual};
                result.attemptFolder = Path.GetFileName(attempt);
                Current=result;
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
                    // Screenshots finish inside WaitForEndOfFrame. Recorder has its own
                    // queued end-of-frame sample. Drain that callback before StopRecording
                    // so it cannot repopulate the shared audio handler after disposal.
                    if (recorder!=null) yield return null;
                } finally { (it as IDisposable)?.Dispose(); EndCapture(); }
                if (nativeJobActive)
                {
                    float cancelDeadline = Time.realtimeSinceStartup + (job.item.kind=="measurement"?65:20);
                    while (!NativeIdle() && Time.realtimeSinceStartup < cancelDeadline) yield return null;
                    if (nativeJobActive) cleanupFailed = true;
                }
                if(audioFailure && result.requestedAudio && !stop)
                { result.status="Failed"; result.reason="Recorder lost its audio session. Resume to recover this take."; }
                if(failure!=null) { result.status="Failed"; result.reason=failure.Message; Debug.LogException(failure); }
                if(cleanupFailed) { result.status="Blocked"; result.reason="Native cancellation/idle confirmation failed; production halted."; }
                if (!string.IsNullOrEmpty(result.videoFile))
                {
                    string path = Path.Combine(attempt, result.videoFile);
                    if (File.Exists(path) && new FileInfo(path).Length > 0) result.captureBytes += new FileInfo(path).Length;
                    else if (result.status == "Passed" || result.status == "Captured")
                    { result.status = "Failed"; result.reason = "Unity Recorder produced no movie."; }
                }
                result.endedUtc=DateTime.UtcNow.ToString("o"); result.authentic=!manual && !plan.settings.cameraOnly &&
                    job.angle==OmegaAngle.Native && job.item.kind!="showcase" && result.status=="Passed";
                OmegaIO.WriteJson(Path.Combine(attempt,"result.json"),result); OmegaIO.WriteJson(resultPath,result); Done++;
                // Recorder.StopRecording destroys its frame hooks at end of frame, and the
                // previous Game View size and audio renderer must settle before the next job.
                if(!stop && !cleanupFailed && result.requestedAudio)
                {
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    yield return new WaitForSecondsRealtime(.55f);
                }
            }
            Status=cleanupFailed?"Halted: native operation not confirmed idle":stop?"Stopped":"Finished; inspect individual job results";
            File.WriteAllText(Path.Combine(RunPath,"session_status.txt"),Status);
            if(!manual && !stop && !cleanupFailed && plan.settings.autoExport) {
                Cleanup();
                if(!cleanupFailed) try { OmegaExport.Start(RunPath,plan.settings.pythonExe,plan.settings.ffmpegExe,false); } catch(Exception e) { File.WriteAllText(Path.Combine(RunPath,"export_launch_error.txt"),e.ToString()); Debug.LogException(e); }
            }
        }
        // A successful status alone is not proof that the recorded assets still exist.
        static bool HasReusableCapture(string dir, string resultPath, OmegaJob job, OmegaSettings settings, bool manual)
        {
            try
            {
                if (!File.Exists(resultPath)) return false;
                var previous = OmegaIO.ReadJson<OmegaResult>(resultPath);
                if (previous == null || previous.status != (manual ? "Captured" : "Passed") ||
                    previous.manual != manual || previous.id != job.item.id || previous.kind != job.item.kind ||
                    previous.revision != job.item.revision || previous.angle != job.angle.ToString() ||
                    previous.captureMode != settings.captureMode.ToString() ||
                    (!manual && string.IsNullOrWhiteSpace(previous.evidence))) return false;
                string rejected=Path.Combine(dir,"rejected_audio.json");
                if (File.Exists(rejected) && OmegaIO.ReadJson<OmegaResult>(rejected).startedUtc==previous.startedUtc)
                    return false;
                // Legacy attempts have no folder field. Match the exact original start timestamp.
                foreach (string attempt in Directory.GetDirectories(dir, "attempt_*"))
                {
                    if (!string.IsNullOrEmpty(previous.attemptFolder) &&
                        previous.attemptFolder != Path.GetFileName(attempt)) continue;
                    string record = Path.Combine(attempt, "result.json");
                    if (!File.Exists(record)) continue;
                    var saved = OmegaIO.ReadJson<OmegaResult>(record);
                    if (saved == null || saved.startedUtc != previous.startedUtc || saved.status != previous.status ||
                        saved.jobKey != previous.jobKey || saved.revision != previous.revision) continue;
                    if (settings.captureMode != OmegaCaptureMode.Screenshots)
                    {
                        if (previous.width != settings.videoHeight * 16 / 9 || previous.height != settings.videoHeight ||
                            previous.targetFps != settings.videoFps || previous.requestedAudio != settings.captureAudio ||
                            previous.renderedFrames <= 0 || previous.videoFile != "gameplay.mp4") continue;
                        string moviePath = Path.Combine(attempt, previous.videoFile);
                        if (!File.Exists(moviePath) || new FileInfo(moviePath).Length == 0) continue;
                    }
                    if (settings.captureMode != OmegaCaptureMode.Video)
                    {
                        string shots = Path.Combine(attempt, "screenshots");
                        if (!Directory.Exists(shots) || previous.acceptedScreenshots <= 0) continue;
                        int usable = 0;
                        foreach (string png in Directory.GetFiles(shots, "shot_*.png"))
                            if (new FileInfo(png).Length > 0) usable++;
                        if (usable < previous.acceptedScreenshots) continue;
                    }
                    return true;
                }
            }
            catch (Exception e) { Debug.LogWarning("OMEGA capture resume check: " + e.Message); }
            return false;
        }
        IEnumerator Capture(OmegaJob job,OmegaSettings settings,bool manual,string attempt,OmegaResult result)
        {
            OmegaIO.CheckDisk(attempt,settings.minimumFreeGB);
            OmegaIO.CheckCaptureMemory(true);
            if (!manual && !string.IsNullOrEmpty(job.item.blockedReason))
            { result.status = "Blocked"; result.reason = job.item.blockedReason; yield break; }
            bool screenshots = settings.captureMode != OmegaCaptureMode.Video;
            bool video = settings.captureMode != OmegaCaptureMode.Screenshots;
            string shots = Path.Combine(attempt, "screenshots");
            if (screenshots) Directory.CreateDirectory(shots);
            result.captureMode = settings.captureMode.ToString();
            momentPending = true;
            using(var index=new StreamWriter(Path.Combine(attempt,"frames.jsonl"))) {
                events=new StreamWriter(Path.Combine(attempt,"moments.jsonl")); events.AutoFlush=true; OmegaMoments.Raised+=Mark;
                if(!manual) {
                    if(job.angle!=OmegaAngle.Native && !job.item.replayable) { result.status="Blocked";result.reason="Native replay not supported";yield break; }
                    nativeJobActive=true;
                    if(!bridge.StartNativeJob(job.item,job.angle!=OmegaAngle.Native,out string reason)) { result.status="Blocked";result.reason=reason;yield break; }
                }
                float began=Time.realtimeSinceStartup, startCapture=-1, nextFrame=0, lastDisk=began;
                bool cameraBound=false; string evidence=""; var final=OmegaState.Running; int count=0;
                float invalidSince=-1;
                int startRender = Time.renderedFrameCount;
                var hashes=new HashSet<ulong>();
                while(!stop) {
                    float now=Time.realtimeSinceStartup;
                    if(now-began>= (manual?settings.manualSeconds:settings.maxSeconds) || count>=settings.maxFrames) { result.status=manual?"Captured":"Blocked";result.reason=manual?"Manual session; not verified gameplay":"Capture time/frame limit reached before native completion";break; }
                    if(now-lastDisk>2)
                    {
                        OmegaIO.CheckDisk(attempt,settings.minimumFreeGB);
                        OmegaIO.CheckCaptureMemory(false);
                        lastDisk=now;
                    }
                    if(!manual) {
                        string why=""; if(!bridge || !bridge.IsCaptureSafe(out why)) { result.status="Blocked";result.reason=bridge?"Native safety gate: "+why:"Adapter destroyed";break; }
                        final=bridge.PollNativeJob(out evidence);
                        if(final==OmegaState.Blocked||final==OmegaState.Failed) { result.status=final.ToString();result.reason=evidence;break; }
                        if(!bridge.IsCaptureReady) { if(final==OmegaState.Passed) { result.status="Blocked";result.reason="Native operation ended before capture readiness";break; } yield return null;continue; }
                    }
                    if(!cameraBound) {
                        if(job.angle!=OmegaAngle.Native && !manual && !bridge.CanOverrideCamera) {result.status="Blocked";result.reason="Camera override not authorized by adapter";break;}
                        Camera view=manual?(manualCamera?manualCamera:Camera.main):bridge.DirectorCamera;
                        Transform subject=manual?manualTarget:bridge.SubjectFor(job.angle);
                        if(!director.Begin(view,subject,job.angle,settings.collisionMask,settings.cleanPresentation && (manual || job.angle!=OmegaAngle.Native),16f/9f))
                        {result.status="Blocked";result.reason=director.LastProblem;break;}
                        cameraBound=true;
                        profileResult = result;
                        observing = manual && settings.followGameplay && job.angle != OmegaAngle.Native &&
                            bridge && bridge.BeginLiveObservation();
                        activeDirection = job.angle != OmegaAngle.Native && (!manual || observing);
                        // Allow the Game View and screen-space canvases to render the staged presentation.
                        yield return null;
                        continue;
                    }
                    if(cameraProblem || !director.ShotReady)
                    {
                        if(invalidSince<0)invalidSince=now;
                        if(now-invalidSince>2.5f)
                        {result.status="Blocked";result.reason=director.LastProblem??"Subject could not be framed within the retry window.";break;}
                        if(startCapture<0){yield return null;continue;}
                    }
                    else invalidSince=-1;
                    if(startCapture<0)
                    {
                        startCapture=now;

                        nextFrame=now;
                        startRender=Time.renderedFrameCount;
                        if(video)
                        {
                            StartMovie(settings,attempt,result);
                            startCapture=Time.realtimeSinceStartup;
                            now=startCapture;
                            Mark("recording_started",job.angle.ToString());
                        }
                        if(!manual)bridge.RecordingStarted();
                    }
                    result.duration = now - startCapture;
                    result.renderedFrames = Time.renderedFrameCount - startRender;
                    result.renderedFps = result.duration > 0 ? result.renderedFrames / result.duration : 0;
                    if(video && result.requestedAudio && audioFailure)throw new IOException("Recorder lost its audio session. Resume the failed take.");
                    if(video && !recorder.IsRecording()) throw new IOException("Unity Recorder stopped during capture.");
                    float shotInterval = Mathf.Max(1, (float)settings.screenshotEvery / settings.captureFps);
                    if(screenshots && !cameraProblem && director.ShotReady &&
                        ((momentPending && now>=nextFrame) || now>=nextFrame + shotInterval || final==OmegaState.Passed)) {
                        yield return new WaitForEndOfFrame();
                        if(stop) break;
                        if(cameraProblem || !director.ShotReady) continue;
                        long screenshotStarted = Stopwatch.GetTimestamp();
                        var texture=ScreenCapture.CaptureScreenshotAsTexture();
                        try {
                            if(!texture) throw new IOException("Game View capture returned no image");
                            if (!video) { result.width=texture.width;result.height=texture.height; }
                            string name="shot_"+count.ToString("D6")+".png";
                            var quality=Quality(texture, out ulong fingerprint);
                            quality.file=name;quality.time=Time.realtimeSinceStartup-startCapture;
                            quality.accepted &= texture.width>=720 && texture.height>=540 && hashes.Add(fingerprint);
                            if (quality.accepted)
                            {
                                byte[] png=texture.EncodeToPNG();
                                if(png==null||png.Length==0) throw new IOException("Empty PNG");
                                File.WriteAllBytes(Path.Combine(shots,name),png);
                                result.captureBytes += png.LongLength;
                                result.acceptedScreenshots++;
                            }
                            index.WriteLine(JsonUtility.ToJson(quality)); index.Flush();
                            count++;result.frames=count;
                        }
                        finally
                        {
                            if(texture) Destroy(texture);
                            result.screenshotSamples++;
                            result.screenshotPeakMs = Mathf.Max(result.screenshotPeakMs, ElapsedMs(screenshotStarted));
                        }
                        momentPending = false;
                        nextFrame=Time.realtimeSinceStartup+1f/settings.captureFps;
                    }
                    if(final==OmegaState.Passed && !cameraProblem && director.ShotReady) { result.evidence=evidence; result.status=string.IsNullOrWhiteSpace(evidence)?"Blocked":"Passed";result.reason=result.status=="Passed"?"":"Native completion lacks evidence";break; }
                    yield return null;
                }
                if(stop) {result.status="Interrupted";result.reason="User requested stop";}
                if((video ? result.renderedFrames == 0 : result.acceptedScreenshots == 0) &&
                    (result.status=="Passed"||result.status=="Captured")) {result.status="Blocked";result.reason="Capture contains no usable frames";}
            }
        }
        void StartMovie(OmegaSettings settings, string attempt, OmegaResult result)
        {
            if (settings.cameraOnly && !Camera.main) throw new InvalidOperationException("No Main Camera for camera-only capture.");
            result.width = settings.videoHeight * 16 / 9;
            result.height = settings.videoHeight;
            result.targetFps = settings.videoFps;
            result.requestedAudio = settings.captureAudio;
            recorderSettings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            recorderSettings.SetRecordModeToManual();
            recorderSettings.FrameRate = settings.videoFps;
            recorderSettings.FrameRatePlayback = FrameRatePlayback.Variable;
            recorderSettings.CapFrameRate = false;
            movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.Enabled = true;
            movie.CaptureAudio = settings.captureAudio;
            movie.OutputFile = Path.Combine(attempt, "gameplay");
            movie.EncoderSettings = new CoreEncoderSettings
            {
                Codec = CoreEncoderSettings.OutputCodec.MP4,
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
            };
            movie.ImageInputSettings = settings.cameraOnly
                ? new CameraInputSettings { Source = ImageSource.MainCamera, CaptureUI = false,
                    OutputWidth = result.width, OutputHeight = result.height }
                : new GameViewInputSettings { OutputWidth = result.width, OutputHeight = result.height };
            recorderSettings.AddRecorderSettings(movie);
            recorder = new RecorderController(recorderSettings);
            audioFailure=false;
            Application.logMessageReceived+=OnRecorderLog;
            recorder.PrepareRecording();
            if (!recorder.StartRecording()) throw new IOException("Unity Recorder rejected the configured capture.");
            result.videoFile = "gameplay.mp4";
        }
        static OmegaFrame Quality(Texture2D t, out ulong fingerprint)
        {
            // Sample the texture directly. Avoid a frame-sized managed GetPixels32 allocation.
            int n=0; double sum=0,sq=0,edge=0,prev=0;
            fingerprint=0;
            for(int y=0;y<8;y++)
                for(int x=0;x<9;x++)
                {
                    var c=t.GetPixelBilinear((x+.5f)/9,(y+.5f)/8);
                    double luma=.2126*c.r+.7152*c.g+.0722*c.b;
                    sum+=luma;sq+=luma*luma;n++;
                    if(x>0) { edge+=Math.Abs(luma-prev); if(luma>prev)fingerprint|=1UL<<(y*8+x-1); }
                    prev=luma;
                }
            float mean=(float)(sum/n),variance=(float)Math.Max(0,sq/n-mean*mean),e=(float)(edge/Math.Max(1,n-1));
            return new OmegaFrame{mean=mean,variance=variance,edge=e,accepted=mean>.035f&&mean<.97f&&variance>.0008f&&e>.012f};
        }
        [Serializable] sealed class Moment {public string name,evidence,utc,shot; public float realtime;}
        void Mark(string name,string evidence)
        {
            momentPending = true;
            string shot = null;
            if (activeDirection && bridge && bridge.TryGetFocus(out var mode,out var subject,out var details))
            {
                shot = director.TryCutTo(subject,mode,details??Array.Empty<Transform>()) ? mode.ToString() : "held_previous_shot";
            }
            if(events!=null) events.WriteLine(JsonUtility.ToJson(new Moment{name=name,evidence=evidence,shot=shot,utc=DateTime.UtcNow.ToString("o"),realtime=Time.realtimeSinceStartup}));
        }
        void EndCapture()
        {
            OmegaMoments.Raised-=Mark; events?.Dispose();events=null;activeDirection=false;cameraProblem=false;
            profileResult=null;
            try
            {
                try { if (observing && bridge) bridge.EndLiveObservation(); }
                finally { if (recorder != null && recorder.IsRecording()) recorder.StopRecording(); }
            }
            catch (Exception e) { cleanupFailed=true; Debug.LogException(e); }
            finally
            {
                observing=false;
                Application.logMessageReceived-=OnRecorderLog;
                recorder=null;
                if (movie) Destroy(movie);
                if (recorderSettings) Destroy(recorderSettings);
                movie=null;recorderSettings=null;
                director.End();
            }
        }
        bool NativeIdle()
        {
            if (!nativeJobActive) return true;
            if (!bridge || !bridge.CancelAndConfirmIdle(out _)) return false;
            nativeJobActive=false;
            return true;
        }
        void Cleanup() { EndCapture(); if(isolated) {isolated=false; try{if(bridge && NativeIdle() && !cleanupFailed)bridge.EndIsolatedSession();else throw new InvalidOperationException("Native cleanup or isolation ownership could not be verified");}catch(Exception e){cleanupFailed=true;Debug.LogException(e);if(!string.IsNullOrEmpty(RunPath))File.WriteAllText(Path.Combine(RunPath,"isolation_recovery_required.txt"),e.ToString());} } }
        void OnDestroy() { Cleanup(); if(Active==this) Active=null; }
    }
}
#endif
