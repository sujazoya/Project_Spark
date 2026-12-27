using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace ProjectSpark.RuntimeOmega
{
    public enum OmegaPriority { Interactive = 0, Normal = 1, Background = 2 }
    public enum OmegaWorkScope { OwnerScene = 0, ActiveScene = 1 }

    /// <summary>Main-thread cooperative work queue. Never use for physics, solver, input or authoritative state.</summary>
    [DefaultExecutionOrder(10000)]
    public sealed class OmegaFrameScheduler : MonoBehaviour
    {
        public const int Capacity = 256;
        public const int MaxStepsPerFrame = 8;
        public const double BudgetMs = 1.25;
        private static OmegaFrameScheduler instance;
        private static bool quitting;
        private static bool adaptiveEnabled = true;
        private AdaptiveBudget adaptive;
        private int lastObservedFrame = -1;
        private long normalFrames, reducedFrames, constrainedFrames, adaptiveOverBudgetFrames;
        private double lastBudgetMs = BudgetMs;
        private int lastStepLimit = MaxStepsPerFrame;
        // Previous-frame pressure is a signal, not a diagnosis. No per-frame heap allocations.
        private struct AdaptiveBudget
        {
            internal int Level;
            private int pressureStreak, recoveryStreak;
            internal double Milliseconds => Level == 2 ? 0.40 : Level == 1 ? 0.75 : BudgetMs;
            internal int Steps => Level == 2 ? 2 : Level == 1 ? 4 : MaxStepsPerFrame;
            internal void Observe(double frameMs, double targetMs)
            {
                if (double.IsNaN(frameMs) || double.IsInfinity(frameMs) || frameMs <= 0 ||
                    double.IsNaN(targetMs) || double.IsInfinity(targetMs) || targetMs <= 0) return;
                if (frameMs >= targetMs * 2.0)
                {
                    Level = 2; pressureStreak = recoveryStreak = 0; return;
                }
                if (frameMs > targetMs * 1.10)
                {
                    recoveryStreak = 0;
                    if (++pressureStreak >= 3)
                    { Level = Math.Min(2, Level + 1); pressureStreak = 0; }
                }
                else if (frameMs <= targetMs * 1.05)
                {
                    pressureStreak = 0;
                    if (Level > 0 && ++recoveryStreak >= 12)
                    { Level--; recoveryStreak = 0; }
                    else if (Level == 0) recoveryStreak = 0;
                }
                else { pressureStreak = recoveryStreak = 0; }
            }
        }
        private static double TargetFrameMs(int targetRate)
        {
            // Unspecified (-1/0) uses a conservative 60 FPS hint, not inferred display refresh.
            int rate = targetRate > 0 ? Math.Max(15, Math.Min(120, targetRate)) : 60;
            return 1000d / rate;
        }
        // Bootstrap owns player FPS settings. Use the actual capped cadence rather
        // than mistaking an intentional Android 30 FPS cap for overload.
        private static int cadenceRequested=int.MinValue,cadenceVsync=-1;
        private static double cadenceNext,cadenceRefresh;
        public static double CurrentTargetFrameMs
        {
            get
            {
                int requested=Application.targetFrameRate;
                int vsync=QualitySettings.vSyncCount;
                double now=Time.realtimeSinceStartupAsDouble;
                if(requested!=cadenceRequested || vsync!=cadenceVsync || now>=cadenceNext)
                {
                    cadenceRequested=requested;cadenceVsync=vsync;cadenceNext=now+1;
                    cadenceRefresh=Screen.currentResolution.refreshRateRatio.value;
                }
                double refresh=cadenceRefresh;
                bool valid=refresh>=15 && refresh<=360 && !double.IsNaN(refresh);
                if(Application.isMobilePlatform)
                {
                    double cap=requested>0?Math.Max(15,Math.Min(120,requested)):30;
                    if(valid) cap=refresh/Math.Max(1,Math.Ceiling(refresh/cap-0.001));
                    return 1000d/Math.Max(15,cap);
                }
                if(!Application.isEditor && valid && vsync>0)
                    return 1000d/Math.Max(15,refresh/vsync);
                return TargetFrameMs(requested);
            }
        }
        // The safe V2B gate must not start a global sweep during outstanding
        // asynchronous presentation loading or a queued native UI bind.
        internal static bool HasPendingPresentationWork =>
            prefabs.Count != 0 || (instance && instance.pending.Count != 0);

        public static bool AdaptiveSchedulingEnabled => adaptiveEnabled;
        // Main thread only. Session-local A/B switch; never writes player preferences.
        public static void SetAdaptiveSchedulingEnabled(bool enabled)
        {
            if (adaptiveEnabled == enabled) return;
            adaptiveEnabled = enabled;
            if (instance) { instance.adaptive = default; instance.lastObservedFrame = -1; }
        }
        private static readonly int[] Order = {0,0,1,0,1,2};
        private readonly LinkedList<Job>[] queues = {new LinkedList<Job>(),new LinkedList<Job>(),new LinkedList<Job>()};
        private readonly Dictionary<(int,string),Job> pending = new Dictionary<(int,string),Job>();
        private readonly List<Job> scratch = new List<Job>(Capacity);
        private int cursor;
        private int generation;
        private long accepted, coalesced, rejected, completed, cancelled, failed, steps, overBudgetFrames;
        private int highWater;
        private double maxStepMs, lastDrainMs;
        private sealed class Job
        {
            internal Behaviour owner;
            internal (int,string) key;
            internal int scene, lane, readyFrame;
            internal int activeScene;
            internal OmegaWorkScope scope;
            internal Func<bool> step;
            internal LinkedListNode<Job> node;
            internal bool cancelled, executing, rerun;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics(){prefabs.Clear();instance=null;quitting=false;adaptiveEnabled=true;cadenceRequested=int.MinValue;cadenceVsync=-1;cadenceNext=0;cadenceRefresh=0;}
        private static OmegaFrameScheduler GetOrCreate()
        {
            if(quitting || !Application.isPlaying)return null;
            if(instance)return instance;
            var go=new GameObject("[SPARK Runtime OMEGA V3]");
            DontDestroyOnLoad(go);
            instance=go.AddComponent<OmegaFrameScheduler>();
            return instance;
        }
        private void Awake()
        {
            if(instance && instance!=this){Destroy(gameObject);return;}
            instance=this;
            SceneManager.sceneUnloaded+=SceneUnloaded;
            SceneManager.activeSceneChanged+=ActiveSceneChanged;
            enabled=false;
        }
        // Call only on Unity's main thread. true means accepted or already queued, not executed.
        // The callback must return true when complete; false yields until a later frame.
        public static bool TrySchedule(Behaviour owner,string key,OmegaPriority priority,Func<bool> step)
            => TrySchedule(owner,key,priority,step,OmegaWorkScope.OwnerScene);
        // Opt in for presentation work tied to the current active scene, including persistent owners.
        public static bool TrySchedule(Behaviour owner,string key,OmegaPriority priority,Func<bool> step,OmegaWorkScope scope)
        {
            if(scope!=OmegaWorkScope.OwnerScene && scope!=OmegaWorkScope.ActiveScene)return false;
            if(!owner || !owner.isActiveAndEnabled || string.IsNullOrEmpty(key) || step==null)return false;
            int lane=(int)priority;
            if(lane<0 || lane>2)return false;
            var host=GetOrCreate();
            if(!host)return false;
            var id=(owner.GetInstanceID(),key);
            if(host.pending.TryGetValue(id,out var existing))
            {
                if(existing.owner==owner && !existing.cancelled && existing.scope==scope && Valid(existing))
                {if(existing.executing)existing.rerun=true;host.coalesced++;return true;}
                // Do not silently coalesce different scope contracts.
                if(existing.owner==owner && !existing.cancelled && existing.scope!=scope){host.rejected++;return false;}
                host.Remove(existing);host.cancelled++;
            }
            if(host.pending.Count>=Capacity){host.rejected++;return false;}
            var job=new Job{owner=owner,key=id,scene=owner.gameObject.scene.handle,activeScene=SceneManager.GetActiveScene().handle,scope=scope,lane=lane,readyFrame=Time.frameCount+1,step=step};
            host.pending.Add(id,job);host.Append(job);host.accepted++;
            host.highWater=Math.Max(host.highWater,host.pending.Count);host.enabled=true;
            return true;
        }
        public static void Cancel(Behaviour owner,string key)
        {
            if(!instance || !owner || string.IsNullOrEmpty(key))return;
            if(instance.pending.TryGetValue((owner.GetInstanceID(),key),out var job) && job.owner==owner)
            {instance.Remove(job);instance.cancelled++;}
        }
        public static void CancelOwner(Behaviour owner)
        {
            if(!instance || !owner)return;
            var host=instance;host.scratch.Clear();
            foreach(var job in host.pending.Values)if(job.owner==owner)host.scratch.Add(job);
            foreach(var job in host.scratch){host.Remove(job);host.cancelled++;}
            host.scratch.Clear();
        }
        private void Append(Job job){job.node ??= new LinkedListNode<Job>(job); queues[job.lane].AddLast(job.node);}
        private void Remove(Job job)
        {
            job.cancelled=true;
            if(job.node?.List!=null){queues[job.lane].Remove(job.node);job.node=null;}
            if(pending.TryGetValue(job.key,out var current)&&ReferenceEquals(current,job))pending.Remove(job.key);
        }
        private void SceneUnloaded(Scene scene)
        {
            scratch.Clear();foreach(var job in pending.Values)if(job.scene==scene.handle)scratch.Add(job);
            foreach(var job in scratch){Remove(job);cancelled++;}scratch.Clear();
        }
        private void ActiveSceneChanged(Scene previous,Scene next)
        {
            scratch.Clear();
            foreach(var job in pending.Values)
                if(job.scope==OmegaWorkScope.ActiveScene && job.activeScene!=next.handle)scratch.Add(job);
            foreach(var job in scratch){Remove(job);cancelled++;}scratch.Clear();
            if(pending.Count==0)enabled=false;
        }
        private static bool Valid(Job job)=>job.owner && job.owner.isActiveAndEnabled &&
            job.owner.gameObject.scene.handle==job.scene &&
            (job.scope!=OmegaWorkScope.ActiveScene || job.activeScene==SceneManager.GetActiveScene().handle);
        private Job Next(int frame)
        {
            for(int attempt=0;attempt<Order.Length;attempt++)
            {
                int lane=Order[cursor];cursor=(cursor+1)%Order.Length;
                var node=queues[lane].First;
                if(node==null || node.Value.readyFrame>frame)continue;
                var job=node.Value;queues[lane].RemoveFirst();return job;
            }
            return null;
        }
        private static double Elapsed(long start)=>(Stopwatch.GetTimestamp()-start)*1000d/Stopwatch.Frequency;
        private void LateUpdate()
        {
            if(pending.Count==0){enabled=false;return;}
            long start=Stopwatch.GetTimestamp();int frame=Time.frameCount;
            // A long idle interval starts a new pressure observation window.
            if(lastObservedFrame < 0 || frame-lastObservedFrame > 60) adaptive=default;
            lastObservedFrame=frame;
            if(adaptiveEnabled) adaptive.Observe(Time.unscaledDeltaTime*1000d, CurrentTargetFrameMs);
            else adaptive=default;
            // Integrate the existing gate's long-window pressure, but never starve
            // interactive work or alter authoritative solver/input/physics.
            int pressure=adaptiveEnabled?Math.Max(adaptive.Level,ProjectSpark.CircuitGate.SparkCircuitGate.PresentationPressure):0;
            double budget=pressure==2 ? 0.40 : pressure==1 ? 0.75 : BudgetMs;
            int stepLimit=pressure==2?2:pressure==1?4:MaxStepsPerFrame;
            lastBudgetMs=budget; lastStepLimit=stepLimit;
            if(pressure==2) constrainedFrames++; else if(pressure==1) reducedFrames++; else normalFrames++;
            for(int i=0;i<stepLimit;i++)
            {
                // Keep at least one opportunity per active frame, even under pressure.
                if(i>0 && Elapsed(start)>=budget)break;
                var job=Next(frame);if(job==null)break;
                if(!Valid(job)){Remove(job);cancelled++;continue;}
                int before=generation;
                bool done=true;long stepStart=Stopwatch.GetTimestamp();
                try{job.executing=true;job.rerun=false;steps++;done=job.step();}
                catch(Exception e){failed++;Remove(job);Debug.LogException(e,job.owner);continue;}
                finally{job.executing=false;maxStepMs=Math.Max(maxStepMs,Elapsed(stepStart));}
                if(before!=generation || job.cancelled)continue;
                if(done && !job.rerun){Remove(job);completed++;}
                else if(!Valid(job)){Remove(job);cancelled++;}
                else{job.readyFrame=frame+1;Append(job);}
            }
            lastDrainMs=Elapsed(start);if(lastDrainMs>BudgetMs)overBudgetFrames++;
            if(lastDrainMs>budget)adaptiveOverBudgetFrames++;
            if(pending.Count==0)enabled=false;
        }
        // Only outstanding requests for the four baked UI resources are shared.
        private static readonly Dictionary<string,ResourceRequest> prefabs = new();
        internal static ResourceRequest RequestView(string path)
        {
            if (prefabs.TryGetValue(path,out var pendingRequest) && !pendingRequest.isDone)
                return pendingRequest;
            var request = Resources.LoadAsync<GameObject>(path);
            prefabs[path] = request;
            request.completed += _ => {
                if (prefabs.TryGetValue(path,out var current) && ReferenceEquals(request,current))
                    prefabs.Remove(path);
            };
            return request;
        }

        private int lastViewFrame = -1;
        // One outstanding coroutine per loader, including while under backpressure.
        internal static System.Collections.IEnumerator BindView(Behaviour owner,string key,Func<bool> wanted,Action bind)
        {
            bool finished = false;
            bool Step()
            {
                if (!wanted()) return true;
                if (instance.lastViewFrame == Time.frameCount) return false;
                instance.lastViewFrame = Time.frameCount;
                finished = true;
                bind();
                return true;
            }
            while (owner && owner.isActiveAndEnabled && wanted() && !quitting)
            {
                if (TrySchedule(owner,key,OmegaPriority.Interactive,Step))
                {
                    var id = (owner.GetInstanceID(),key);
                    while (!finished && instance && instance.pending.ContainsKey(id))
                        yield return null;
                    yield break;
                }
                yield return null;
            }
        }

        public static string Snapshot()
        {
            if(!instance)return "[SparkRuntimeOmegaV3] scheduler not instantiated";
            var h=instance;
            return $"[SparkRuntimeOmegaV3] pending={h.pending.Count} accepted={h.accepted} coalesced={h.coalesced} rejected={h.rejected} completed={h.completed} cancelled={h.cancelled} failed={h.failed} steps={h.steps} highWater={h.highWater} overBudgetFrames={h.overBudgetFrames} maxStepMs={h.maxStepMs:F3} lastDrainMs={h.lastDrainMs:F3} adaptiveEnabled={adaptiveEnabled} pressureLevel={h.adaptive.Level} budgetMs={h.lastBudgetMs:F2} stepLimit={h.lastStepLimit} normalFrames={h.normalFrames} reducedFrames={h.reducedFrames} constrainedFrames={h.constrainedFrames} adaptiveOverBudgetFrames={h.adaptiveOverBudgetFrames}";
        }
#if UNITY_EDITOR
        // Deterministic policy test: no timing-dependent sleeps, gameplay, or scene mutation.
        public static string RunAdaptivePolicySelfTest()
        {
            void Require(bool condition, string name)
            { if (!condition) throw new InvalidOperationException("OMEGA V8 policy: " + name); }
            var p = new AdaptiveBudget(); double target = TargetFrameMs(60);
            Require(p.Level==0 && p.Steps==8 && p.Milliseconds==1.25, "normal");
            p.Observe(19,target); p.Observe(19,target);
            Require(p.Level==0, "transient pressure");
            p.Observe(19,target);
            Require(p.Level==1 && p.Steps==4 && p.Milliseconds==0.75, "reduced");
            for(int i=0;i<3;i++) p.Observe(19,target);
            Require(p.Level==2 && p.Steps==2 && p.Milliseconds==0.40, "constrained");
            for(int i=0;i<11;i++) p.Observe(16.67,target);
            Require(p.Level==2, "recovery hysteresis");
            p.Observe(16.67,target); Require(p.Level==1,"partial recovery");
            for(int i=0;i<12;i++) p.Observe(16.67,target);
            Require(p.Level==0,"full recovery");
            p.Observe(1000,target); Require(p.Level==2,"severe pressure");
            p.Observe(double.NaN,target); p.Observe(double.PositiveInfinity,target); p.Observe(-1,target);
            Require(p.Level==2,"invalid sample rejection");
            p=default; double slowTarget=TargetFrameMs(30);
            for(int i=0;i<20;i++) p.Observe(33.4,slowTarget);
            Require(p.Level==0 && Math.Abs(TargetFrameMs(-1)-target)<0.001,"30 FPS and fallback target");
            p.Observe(75,slowTarget); Require(p.Level==2,"30 FPS pressure");
            for(int i=0;i<24;i++) p.Observe(33.4,slowTarget);
            Require(p.Level==0,"30 FPS recovery");
            return "normal, transient, reduced, constrained, recovery, severe, invalid samples, target rate";
        }
#endif
        private void OnApplicationQuit(){quitting=true;}
        private void OnDestroy()
        {
            SceneManager.sceneUnloaded-=SceneUnloaded;
            SceneManager.activeSceneChanged-=ActiveSceneChanged;
            generation++;pending.Clear();foreach(var q in queues)q.Clear();scratch.Clear();
            if(instance==this)instance=null;
        }
    }
}
