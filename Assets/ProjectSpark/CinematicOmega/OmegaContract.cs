#if UNITY_EDITOR
using System;
using UnityEngine;
namespace ProjectSpark.CinematicOmega
{
    public enum OmegaState { Running, Passed, Blocked, Failed }
    public enum OmegaAngle { Native, Wide, Left45, Right45, Top, Low, Orbit, Macro, Hero, OverShoulder, Hand, Instrument }
    public enum OmegaCaptureMode { VideoAndScreenshots, Video, Screenshots }
    [Serializable] public sealed class OmegaItem
    {
        public string id, title, kind, revision, blockedReason;
        public int levelNumber;
        public bool replayable;
    }
    [Serializable] public sealed class OmegaJob
    {
        public OmegaItem item; public OmegaAngle angle;
        public string Key => OmegaIO.Safe(item.kind + "_" + item.id + "_" + item.revision + "_" + angle);
    }
    [Serializable] public sealed class OmegaPlan { public string runId; public OmegaJob[] jobs; public OmegaSettings settings; }
    [Serializable] public sealed class OmegaSettings
    {
        public string outputRoot = "";
        public int captureFps = 12, maxSeconds = 300, maxFrames = 3600, screenshotEvery = 24;
        public int videoHeight = 720, videoFps = 24;
        public OmegaCaptureMode captureMode;
        public bool captureAudio = true, cameraOnly, cleanPresentation, followGameplay;
        public int minimumFreeGB = 15, maxJobs = 8000;
        public bool includeAI = true, allAngles = true, autoExport = true;
        public string pythonExe = "python", ffmpegExe = "ffmpeg";
        public float manualSeconds = 10;
        public int collisionMask = -1;
        public void Normalize()
        {
            captureFps = Mathf.Clamp(captureFps, 1, 12);
            maxSeconds = Mathf.Clamp(maxSeconds, 1, 1800);
            maxFrames = Mathf.Clamp(maxFrames, 1, 18000);
            screenshotEvery = Mathf.Clamp(screenshotEvery, 1, 900);
            minimumFreeGB = Mathf.Max(2, minimumFreeGB);
            maxJobs = Mathf.Clamp(maxJobs, 1, 10000);
            manualSeconds = Mathf.Clamp(manualSeconds, 1, maxSeconds);
            videoHeight = videoHeight == 1080 ? 1080 : 720;
            videoFps = videoFps == 30 ? 30 : 24;
        }
    }
    [Serializable] public sealed class OmegaResult
    {
        public string jobKey, id, kind, revision, angle, status, evidence, reason, startedUtc, endedUtc;
        public bool authentic, manual, requestedAudio;
        public string videoFile, captureMode, attemptFolder;
        public int frames, renderedFrames, targetFps, acceptedScreenshots, width, height;
        public long captureBytes;
        public float duration, renderedFps, directorMeanMs, directorPeakMs, screenshotPeakMs;
        public int directorSamples, screenshotSamples;
    }
    [Serializable] public sealed class OmegaFrame { public string file; public double time; public float mean, variance, edge; public bool accepted; }
    // Implement on a live adapter using actual game APIs. No production call is made until isolation is explicitly established.
    // All methods run on Unity main thread. Return false/Blocked when approval, exam, safety or save isolation is unavailable.
    public abstract class OmegaNativeBridge : MonoBehaviour
    {
        public abstract OmegaItem[] Discover();
        public abstract bool BeginIsolatedSession(out string reason);
        public abstract bool StartNativeJob(OmegaItem item, bool replay, out string reason);
        public abstract OmegaState PollNativeJob(out string evidence);
        public abstract bool CancelAndConfirmIdle(out string reason);
        public abstract void EndIsolatedSession();
        public virtual Camera DirectorCamera => null;
        public virtual Transform DirectorTarget => null;
        public virtual Transform SubjectFor(OmegaAngle angle) => DirectorTarget;
        public virtual bool TryGetFocus(out OmegaAngle angle, out Transform subject, out Transform[] details)
        { angle=OmegaAngle.Native;subject=null;details=null;return false; }
        public virtual void RecordingStarted() { }
        public virtual bool BeginLiveObservation() => false;
        public virtual void ObserveLiveGameplay() { }
        public virtual void EndLiveObservation() { }
        public virtual bool CanOverrideCamera => false;
        public abstract bool IsCaptureReady { get; }
        public abstract bool IsCaptureSafe(out string reason);
    }
    public static class OmegaMoments
    {
        public static event Action<string,string> Raised;
        // Optional call from native events, after authoritative action actually happened.
        public static void Mark(string eventName, string evidence) { Raised?.Invoke(eventName ?? "event", evidence ?? ""); }
    }
}
#endif
