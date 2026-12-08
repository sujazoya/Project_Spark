using System;
using UnityEngine;
using UnityEngine.Profiling;
using Unity.Profiling;
using ProjectSpark.Gameplay;
namespace ProjectSpark.GlobalServices.Health
{
    [DisallowMultipleComponent]
    public sealed class SparkHealthMonitor : MonoBehaviour
    {
        [Range(0.5f,5)] public float interval=1;
        [Range(30,120)] public int targetFps=60;
        public LevelGamePlayManager nativeManager;
        LevelGamePlayManager subscribed; int nativeSlot=-1;
        public bool readAndroidThermal=false;
        public bool captureCpuGpuTiming=false;
        readonly FrameTiming[] timing=new FrameTiming[1];
        readonly SparkHealthFrameWindow frames=new SparkHealthFrameWindow();
        readonly SparkHealthWorkWindow work=new SparkHealthWorkWindow();
        public SparkHealthArchive Archive {get;}=new SparkHealthArchive(120);
        public SparkHealthSample Latest {get;private set;}
        public bool HasSample => Archive.Count>0;
        public bool Paused {get;private set;}
        public int Published {get;private set;}
        public event Action SamplePublished;
        double start, next, thermalNext;int warning,error,exception,low,prevGc,thermal=-1;
        bool skipFrame, focused, appPaused, userPaused;
        ProfilerRecorder gc;
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject power;
#endif
        void OnEnable(){Archive.Clear();Latest=default;Published=0;focused=Application.isFocused;appPaused=userPaused=false;start=Time.realtimeSinceStartupAsDouble;thermalNext=0;thermal=-1;ResetWindow();
            subscribed=nativeManager;nativeSlot=-1;if(subscribed!=null){subscribed.LevelStarted+=NativeStarted;subscribed.LevelReset+=NativeStarted;subscribed.LevelCompleted+=NativeEnded;subscribed.LevelFailed+=NativeFailed;if(subscribed.IsPlaying&&subscribed.ActiveLevel!=null)nativeSlot=subscribed.ActiveLevelIndex;}
            Application.logMessageReceived+=Log;Application.lowMemory+=Low;
            try{gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame",1);}catch{gc=default;}
            RefreshPause();}
        void OnDisable(){if(!ReferenceEquals(subscribed,null)){subscribed.LevelStarted-=NativeStarted;subscribed.LevelReset-=NativeStarted;subscribed.LevelCompleted-=NativeEnded;subscribed.LevelFailed-=NativeFailed;subscribed=null;}Application.logMessageReceived-=Log;Application.lowMemory-=Low;if(gc.Valid)gc.Dispose();gc=default;
#if UNITY_ANDROID && !UNITY_EDITOR
            if(power!=null){power.Dispose();power=null;}
#endif
        }
        void NativeStarted(SparkLevelDefinition level){nativeSlot=subscribed!=null&&subscribed.ActiveLevel==level?subscribed.ActiveLevelIndex:-1;ResetWindow();}
        void NativeEnded(SparkLevelDefinition level){nativeSlot=-1;ResetWindow();}
        void NativeFailed(SparkLevelDefinition level,string reason)=>NativeEnded(level);
        int GCCount()=>GC.CollectionCount(0)+GC.CollectionCount(1)+GC.CollectionCount(2);
        void ResetWindow(){frames.Clear();work.Clear();warning=error=exception=low=0;prevGc=GCCount();next=Time.realtimeSinceStartupAsDouble+Mathf.Clamp(interval,.5f,5);skipFrame=true;}
        void RefreshPause(){bool p=userPaused||appPaused||!focused;if(Paused!=p){Paused=p;ResetWindow();}}
        void OnApplicationPause(bool paused){appPaused=paused;RefreshPause();}
        void OnApplicationFocus(bool focus){focused=focus;RefreshPause();}
        public void SetPaused(bool value){userPaused=value;RefreshPause();}
        public void ClearArchive(){Archive.Clear();Latest=default;Published=0;ResetWindow();}
        void Log(string message,string trace,LogType type){if(Paused)return;switch(type){case LogType.Warning:if(warning<int.MaxValue)warning++;break;case LogType.Error:case LogType.Assert:if(error<int.MaxValue)error++;break;case LogType.Exception:if(exception<int.MaxValue)exception++;break;}}
        void Low(){if(!Paused&&low<int.MaxValue)low++;}
        // Main-thread call only. Native callers must explicitly measure and submit durations.
        public bool RecordWork(SparkHealthWork kind,double milliseconds)=>isActiveAndEnabled&&!Paused&&work.Record(kind,milliseconds);
        void Update(){if(Paused)return;if(skipFrame){skipFrame=false;return;}frames.Record(Time.unscaledDeltaTime*1000f);if(captureCpuGpuTiming)FrameTimingManager.CaptureFrameTimings();double now=Time.realtimeSinceStartupAsDouble;if(now<next||frames.Count==0)return;
            var s=frames.Summarize();s.elapsed=now-start;s.nativeSlot=subscribed!=null&&subscribed.ActiveLevelIndex==nativeSlot&&subscribed.IsPlaying?nativeSlot:-1;s.unityAllocatedBytes=Profiler.GetTotalAllocatedMemoryLong();s.unityReservedBytes=Profiler.GetTotalReservedMemoryLong();s.managedBytes=GC.GetTotalMemory(false);s.gcFrameBytes=gc.Valid&&gc.Count>0?gc.LastValue:-1;s.gcCollections=Math.Max(0,GCCount()-prevGc);s.warnings=warning;s.errors=error;s.exceptions=exception;s.lowMemory=low;s.battery=SystemInfo.batteryLevel;
            if(now>=thermalNext){thermal=ReadThermal();thermalNext=now+5;}s.thermal=thermal;s.cpuFrameMs=s.gpuFrameMs=-1;if(captureCpuGpuTiming&&FrameTimingManager.GetLatestTimings(1,timing)>0){if(SparkHealthFrameWindow.ValidMs(timing[0].cpuFrameTime))s.cpuFrameMs=timing[0].cpuFrameTime;if(SparkHealthFrameWindow.ValidMs(timing[0].gpuFrameTime))s.gpuFrameMs=timing[0].gpuFrameTime;}
            s.solverCount=work.Count(SparkHealthWork.Solver);s.solverMeanMs=work.Mean(SparkHealthWork.Solver);s.aiCount=work.Count(SparkHealthWork.AI);s.aiMeanMs=work.Mean(SparkHealthWork.AI);s.loadCount=work.Count(SparkHealthWork.LevelLoad);s.loadMeanMs=work.Mean(SparkHealthWork.LevelLoad);
            Latest=s;Archive.Add(s);if(Published<int.MaxValue)Published++;ResetWindow();skipFrame=false;SamplePublished?.Invoke();}
        int ReadThermal(){
#if UNITY_ANDROID && !UNITY_EDITOR
            if(readAndroidThermal){try{if(power==null){using(var version=new AndroidJavaClass("android.os.Build$VERSION")){if(version.GetStatic<int>("SDK_INT")<29)return -1;}using(var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))using(var activity=unity.GetStatic<AndroidJavaObject>("currentActivity")){if(activity==null)return -1;power=activity.Call<AndroidJavaObject>("getSystemService","power");}}if(power!=null)return power.Call<int>("getCurrentThermalStatus");}catch{return -1;}}
#endif
            return -1;}
    }
}
