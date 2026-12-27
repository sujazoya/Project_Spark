#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;
using Unity.Profiling;
using ProjectSpark.CircuitGate;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ProjectSpark.RuntimeOmega
{
    // Explicit Editor or one Android Development capture; does not alter gameplay objects.
    public sealed class OmegaPerformanceProbe : MonoBehaviour
    {
        public static OmegaPerformanceProbe Current { get; private set; }
        private const int MaxFrames = 60000;
        private readonly List<Frame> frames = new List<Frame>(MaxFrames);
        private readonly List<Memory> memory = new List<Memory>(310);
        private readonly List<string> markers = new List<string>(64);
        private readonly List<string> checks = new List<string>(16);
        private bool stress, recording, finished, stressDone;
        private float start, nextMemory, duration;
        private int errors, warnings;
        private string folder, schedulerStart, sceneStart, workloadStart;
        private ProfilerRecorder gcRecorder;
        private bool gcRecorderCreated;
        private enum FramePhase : byte { Gameplay, Gate, HubOrOther, Background, Synthetic }
        private FramePhase priorPhase;
        private string priorLevel="";
        private FramePhase PhaseNow()
        {
            if(stress)return FramePhase.Synthetic;
            if(!Application.isFocused)return FramePhase.Background;
            if(SparkCircuitGate.IsBlockingGameplayInput)return FramePhase.Gate;
            if(Time.timeScale>0 && ProjectSpark.Bootstrap.Bootstrap.IsPerformanceGameplayReady())return FramePhase.Gameplay;
            return FramePhase.HubOrOther;
        }
        private void ReleaseRecorder()
        {
            if(!gcRecorderCreated)return;
            gcRecorder.Dispose();gcRecorderCreated=false;
        }
        private Counts before;
        private static readonly CultureInfo CI = CultureInfo.InvariantCulture;
        private struct Frame { public float time, ms, target; public int frame, g0, g1, g2; public long gcBytes; public FramePhase phase; public string level; }
        private struct Memory { public float time, scale; public int cpuTier,gpuTier; public long allocated, reserved, mono, managed; }
        private struct Counts { public int objects, active, canvases, rects; }
        private static string F(double n) => n.ToString("0.000", CI);
        private static string Q(string s) => "\"" + (s ?? "").Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\"";
        public static void Launch(bool isolatedStress, float seconds)
        {
            if (!Application.isPlaying || Current) return;
            if (isolatedStress && (SceneManager.sceneCount != 1 || SceneManager.GetActiveScene().name != "OmegaLifecycleTest"))
            { Debug.LogWarning("[SparkRuntimeOmegaV7] Stress requires saved empty OmegaLifecycleTest scene."); return; }
            var go = new GameObject("[SPARK Runtime Omega V7 capture]");
            var probe = go.AddComponent<OmegaPerformanceProbe>();
            Current = probe;
            probe.stress = isolatedStress; probe.duration = Mathf.Clamp(seconds, 5, 300);
            DontDestroyOnLoad(go);
        }
        private IEnumerator Start()
        {
            Current = this;
            string reportRoot=Application.isEditor?Path.Combine(Application.dataPath,"../Reports/SparkAdaptiveRuntimeV5"):
                Path.Combine(Application.persistentDataPath,"Reports","SparkAdaptiveRuntimeV5");
            folder = Path.GetFullPath(Path.Combine(reportRoot, DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CI) + (stress ? "_stress" : "_gameplay")));
            bool folderReady=false;
            try {Directory.CreateDirectory(folder);folderReady=true;}
            catch(Exception ex){Debug.LogWarning("[Spark Adaptive V5] Report folder unavailable: "+ex.GetType().Name);}
            if(!folderReady){Destroy(gameObject);yield break;}
            sceneStart = SceneManager.GetActiveScene().name;
            schedulerStart = OmegaFrameScheduler.Snapshot();
            workloadStart=SparkCircuitGate.WorkloadSnapshot();
            // Editor-only expensive hierarchy enumeration; no global object walk on device startup.
            before = Application.isEditor?Count():default;
            Application.logMessageReceived += OnLog;
            // Exclude initial allocations and hierarchy enumeration from timed samples.
            for (int i=0; i<5; i++) yield return null;
            try {gcRecorder=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame",1);gcRecorderCreated=true;}
            catch(Exception ex){Debug.LogWarning("[Spark Adaptive V5] GC counter unavailable: "+ex.GetType().Name);}
            priorPhase=PhaseNow();priorLevel=ProjectSpark.Bootstrap.Bootstrap.ActivePerformanceLevel();
            start = Time.realtimeSinceStartup; nextMemory = 0; recording = true;
            Mark(stress ? "synthetic_begin" : "gameplay_begin");
            if (stress) yield return Stress();
        }
        private void OnLog(string message, string stack, LogType type)
        { if (!recording) return; if (type == LogType.Warning) warnings++; else if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++; }
        public void Mark(string text)
        { if (recording && markers.Count < 256) markers.Add(F(Time.realtimeSinceStartup-start)+","+Q(text)+","+Q(SceneManager.GetActiveScene().name)); }
        private void Update()
        {
            if (!recording || finished) return;
            float elapsed = Time.realtimeSinceStartup-start;
            if (frames.Count == MaxFrames || elapsed >= duration && (!stress || stressDone) || elapsed >= 300)
            { Finish("automatic_limit"); return; }
            float ms=Time.unscaledDeltaTime*1000f;
            if(ms>0 && !float.IsNaN(ms) && !float.IsInfinity(ms))
                frames.Add(new Frame {time=elapsed, ms=ms, target=(float)OmegaFrameScheduler.CurrentTargetFrameMs,
                    frame=Time.frameCount, g0=GC.CollectionCount(0), g1=GC.CollectionCount(1), g2=GC.CollectionCount(2),
                    gcBytes=gcRecorderCreated&&gcRecorder.Valid?gcRecorder.LastValue:-1,phase=priorPhase,level=priorLevel});
            // Delta belongs to the preceding interval; use the preceding observed phase.
            priorPhase=PhaseNow();
            priorLevel=ProjectSpark.Bootstrap.Bootstrap.ActivePerformanceLevel();
            if (elapsed >= nextMemory)
            {
                nextMemory = elapsed+1f;
                memory.Add(new Memory {time=elapsed, allocated=Profiler.GetTotalAllocatedMemoryLong(), reserved=Profiler.GetTotalReservedMemoryLong(), mono=Profiler.GetMonoUsedSizeLong(), managed=GC.GetTotalMemory(false),
                    scale=SparkCircuitGate.CurrentRenderScale,cpuTier=SparkCircuitGate.PresentationPressure,gpuTier=SparkCircuitGate.GpuPressure});
            }
        }
        private void Check(string name, bool ok) => checks.Add((ok ? "PASS " : "FAIL ")+name);
        private IEnumerator Stress()
        {
            // Scheduler saturation test. Work callbacks are bounded and have no gameplay side effects.
            int completed=0, steps=0, cancelled=0, rejected=0;
            int accepted=0;
            for (int i=0;i<OmegaFrameScheduler.Capacity;i++)
            {
                int count=0;
                if (OmegaFrameScheduler.TrySchedule(this,"v7-job-"+i,(OmegaPriority)(i%3),()=>{ steps++; if (++count<3) return false; completed++; return true; })) accepted++;
            }
            if (!OmegaFrameScheduler.TrySchedule(this,"v7-overflow",OmegaPriority.Normal,()=>true)) rejected++;
            // Cancel one known queued job and ensure its replacement is accepted.
            OmegaFrameScheduler.Cancel(this,"v7-job-0");
            bool replacement=OmegaFrameScheduler.TrySchedule(this,"v7-cancel-test",OmegaPriority.Normal,()=>{cancelled++;return true;});
            OmegaFrameScheduler.Cancel(this,"v7-cancel-test");
            float deadline=Time.realtimeSinceStartup+30;
            while(completed<accepted-1 && Time.realtimeSinceStartup<deadline) yield return null;
            Check("queue_capacity",accepted==OmegaFrameScheduler.Capacity && rejected==1 && replacement);
            Check("queue_drained",completed==OmegaFrameScheduler.Capacity-1 && steps==3*(OmegaFrameScheduler.Capacity-1));
            Check("cancelled_callback_never_executed",cancelled==0);
            OmegaFrameScheduler.CancelOwner(this);
            Mark("scheduler_stress_end");
            // Isolated synthetic pool; no Spark components, colliders, materials or asset references.
            var root=new GameObject("Omega V7 synthetic pool"); root.transform.SetParent(transform,false);
            var pool=new GameObject[32];
            for(int i=0;i<pool.Length;i++) { pool[i]=new GameObject("Reusable "+i);pool[i].transform.SetParent(root.transform,false);pool[i].SetActive(false); }
            int cycles=0;
            for(int c=0;c<180;c++)
            {
                for(int i=0;i<pool.Length;i++){pool[i].SetActive(true);pool[i].transform.localPosition=new Vector3(i,c%4,0);pool[i].SetActive(false);}
                cycles++;yield return null;
            }
            Check("synthetic_pool_stable",cycles==180 && root.transform.childCount==32);
            Destroy(root);yield return null;yield return null;
            Check("synthetic_pool_released",!root);
            stressDone=true;Mark("pool_stress_end");
            // Report when the requested minimum duration is reached (or on manual stop).
        }
        private static Counts Count()
        {
            var result=new Counts();
            foreach(var go in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if(!go || !go.scene.IsValid() || !go.scene.isLoaded)continue;
                result.objects++;if(go.activeInHierarchy)result.active++;
                if(go.TryGetComponent<Canvas>(out _))result.canvases++;
                if(go.transform is RectTransform)result.rects++;
            }
            return result;
        }
        private static double Percentile(float[] sorted,double p)
        { return sorted.Length==0?0:sorted[Math.Max(0,(int)Math.Ceiling(p*sorted.Length)-1)]; }
        public void Finish(string reason)
        {
            if(finished)return;
            finished=true; recording=false;
            StopAllCoroutines();OmegaFrameScheduler.CancelOwner(this);ReleaseRecorder();
            Application.logMessageReceived-=OnLog;
            if(string.IsNullOrEmpty(folder)){Destroy(gameObject);return;}
            try
            {
                var after=Application.isEditor?Count():default;
                var sorted=new float[frames.Count];double sum=0;int over16=0,over33=0,over50=0,over100=0;
                var gameplay=new List<float>(frames.Count);
                int gateFrames=0,missed=0,gcSamples=0;
                long gcTotal=0,gcPeak=0;
                var csv=new StringBuilder("elapsed_s,frame,frame_ms,gc0_total,gc1_total,gc2_total,phase,level,target_ms,gc_allocated_bytes\n");
                for(int i=0;i<frames.Count;i++)
                {
                    var f=frames[i];sorted[i]=f.ms;sum+=f.ms;
                    if(f.ms>16.667)over16++;if(f.ms>33.333)over33++;if(f.ms>50)over50++;if(f.ms>100)over100++;
                    if(f.phase==FramePhase.Gate)gateFrames++;
                    if(f.phase==FramePhase.Gameplay)
                    {
                        gameplay.Add(f.ms);if(f.ms>f.target*1.10f)missed++;
                        if(f.gcBytes>=0){gcSamples++;gcTotal+=f.gcBytes;gcPeak=Math.Max(gcPeak,f.gcBytes);}
                    }
                    csv.Append(F(f.time)).Append(',').Append(f.frame).Append(',').Append(F(f.ms)).Append(',')
                        .Append(f.g0).Append(',').Append(f.g1).Append(',').Append(f.g2).Append(',')
                        .Append(f.phase).Append(',').Append(Q(f.level)).Append(',').Append(F(f.target)).Append(',').Append(f.gcBytes).Append('\n');
                }
                var gameSorted=gameplay.ToArray();Array.Sort(gameSorted);
                Array.Sort(sorted);File.WriteAllText(Path.Combine(folder,"Frames.csv"),csv.ToString());
                csv.Clear().Append("elapsed_s,unity_allocated_bytes,unity_reserved_bytes,mono_used_bytes,gc_managed_bytes,render_scale,cpu_tier,gpu_tier\n");
                foreach(var m in memory)csv.Append(F(m.time)).Append(',').Append(m.allocated).Append(',').Append(m.reserved).Append(',').Append(m.mono).Append(',').Append(m.managed).Append(',').Append(F(m.scale)).Append(',').Append(m.cpuTier).Append(',').Append(m.gpuTier).Append('\n');
                File.WriteAllText(Path.Combine(folder,"Memory.csv"),csv.ToString());
                File.WriteAllText(Path.Combine(folder,"Markers.csv"),"elapsed_s,marker,active_scene\n"+string.Join("\n",markers));
                var b=new StringBuilder();
                void Line(string k,object v)=>b.Append(k).Append('=').Append(Convert.ToString(v,CI)).Append('\n');
                Line("mode",stress?"isolated_synthetic":"passive_gameplay");Line("stop_reason",reason);Line("unity",Application.unityVersion);Line("platform",Application.platform);Line("graphics_api",SystemInfo.graphicsDeviceType);Line("resolution",Screen.width+"x"+Screen.height);Line("target_frame_rate",Application.targetFrameRate);Line("vsync",QualitySettings.vSyncCount);Line("scene_start",sceneStart);Line("scene_end",SceneManager.GetActiveScene().name);Line("samples",frames.Count);Line("mean_ms",F(frames.Count==0?0:sum/frames.Count));Line("p50_ms",F(Percentile(sorted,.50)));Line("p95_ms",F(Percentile(sorted,.95)));Line("p99_ms",F(Percentile(sorted,.99)));Line("max_ms",F(Percentile(sorted,1)));Line("over_16_67ms",over16);Line("over_33_33ms",over33);Line("over_50ms",over50);Line("over_100ms",over100);Line("warnings",warnings);Line("errors",errors);
                Line("device_model",SystemInfo.deviceModel);
                Line("operating_system",SystemInfo.operatingSystem);
                Line("graphics_device",SystemInfo.graphicsDeviceName);
                Line("system_memory_mib",SystemInfo.systemMemorySize);
                Line("gameplay_samples",gameSorted.Length);
                Line("gate_samples",gateFrames);
                Line("gameplay_p50_ms",F(Percentile(gameSorted,.50)));
                Line("gameplay_p95_ms",F(Percentile(gameSorted,.95)));
                Line("gameplay_p99_ms",F(Percentile(gameSorted,.99)));
                Line("gameplay_budget_miss_pct",gameSorted.Length==0?"N/A":F(100.0*missed/gameSorted.Length));
                Line("gameplay_gc_samples",gcSamples);
                Line("gameplay_gc_mean_bytes",gcSamples==0?"N/A":F((double)gcTotal/gcSamples));
                Line("gameplay_gc_peak_bytes",gcSamples==0?"N/A":gcPeak.ToString(CI));
                Line("workload_before",workloadStart);
                Line("workload_after",SparkCircuitGate.WorkloadSnapshot());
                Line("scope_note","Frame phase is previous observed state; timings are Unity frame intervals, not GPU utilization or Android PSS.");
                long peakAllocated=0;foreach(var m in memory)peakAllocated=Math.Max(peakAllocated,m.allocated);
                Line("peak_unity_allocated_bytes",peakAllocated);
                var command=FindFirstObjectByType<ProjectSpark.GlobalServices.CommandCenter.SparkPlayerCommandCenter>(FindObjectsInactive.Include);
                if(command){Line("command_card_created",command.CardCreationCount);Line("command_card_reused",command.CardReuseCount);Line("command_card_retained",command.RetainedCardCount);}
                var wires=FindFirstObjectByType<ProjectSpark.UniversalVFX.Native.SparkVFXNativeWireRegistry>(FindObjectsInactive.Include);
                if(wires){Line("optional_wire_created",wires.OverlayCreated);Line("optional_wire_reused",wires.OverlayReused);Line("optional_wire_retained",wires.PooledOverlayCount);}
                Line("hierarchy_count_available",Application.isEditor);
                if(frames.Count>1){var a=frames[0];var z=frames[frames.Count-1];Line("gc0_delta",z.g0-a.g0);Line("gc1_delta",z.g1-a.g1);Line("gc2_delta",z.g2-a.g2);}
                if(memory.Count>1){var a=memory[0];var z=memory[memory.Count-1];Line("allocated_delta_bytes",z.allocated-a.allocated);Line("reserved_delta_bytes",z.reserved-a.reserved);Line("managed_delta_bytes",z.managed-a.managed);}
                Line("scene_objects_before",before.objects);Line("scene_objects_after",after.objects);Line("active_before",before.active);Line("active_after",after.active);Line("canvases_before",before.canvases);Line("canvases_after",after.canvases);Line("rects_before",before.rects);Line("rects_after",after.rects);Line("scheduler_before",schedulerStart);Line("scheduler_after",OmegaFrameScheduler.Snapshot());
                bool pass=stress&&stressDone&&checks.Count==5&&errors==0&&checks.TrueForAll(x=>x.StartsWith("PASS ",StringComparison.Ordinal));
                Line("status",stress?(pass?"SYNTHETIC_PASS":stressDone?"SYNTHETIC_FAIL":"INCOMPLETE"):
                    (gameSorted.Length>=300&&errors==0?"GAMEPLAY_CAPTURE_READY_FOR_COMPARISON":"GAMEPLAY_REVIEW_REQUIRED"));
                foreach(var check in checks)b.AppendLine(check);
                File.WriteAllText(Path.Combine(folder,"Summary.txt"),b.ToString());
                Debug.Log("[SparkRuntimeOmegaV7] "+(stress?(pass?"SYNTHETIC PASS": "SYNTHETIC NOT CERTIFIED"):"CAPTURE COMPLETE")+" "+folder);
            }
            catch(Exception e){Debug.LogException(e);}
            finally{Destroy(gameObject);}
        }
        private void OnDestroy()
        {
            Application.logMessageReceived-=OnLog;
            ReleaseRecorder();
            OmegaFrameScheduler.CancelOwner(this);
            if(Current==this)Current=null;
        }
    }
}
#endif
