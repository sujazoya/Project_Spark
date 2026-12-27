using System;
using UnityEngine;
using UnityEngine.Profiling;

namespace ProjectSpark.CircuitGate
{
    /// <summary>Adapter implemented by existing native navigation owner, not by this package.
    /// Begin and RequestCancel must run on the main thread. Do not return success until the actual destination is ready.
    /// On failure call ResolveFailure only after the source or fallback view is usable.</summary>
    public interface ISparkGateOperation
    {
        void Begin(SparkGateCoordinator coordinator, int ticket);
        bool CanRequestCancel { get; }
        void RequestCancel(int ticket);
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(SparkCircuitGate))]
    public sealed class SparkGateCoordinator : MonoBehaviour
    {
        public enum StartResult { Started, Busy, Unavailable, InvalidOperation }
        public struct Record
        {
            public int Ticket;
            public string Route, Outcome, Detail;
            public float ElapsedSeconds;
        }
        [SerializeField, Min(5)] private float watchdogSeconds=45;
        private readonly GateTransaction transaction=new GateTransaction();
        private readonly Record[] records=new Record[32];
        private int nextRecord, count, coveredAtFrame=-1;
        private SparkCircuitGate gate;
        private ISparkGateOperation operation;
        private string route, outcome, detail;
        private double started, loadStarted;

        // V2B: no Unity asset references are retained by the memory policy.
        private const int MaxMemoryHistory = 32;
        private const long MiB = 1048576L;
        private enum TrimReason { None, LowMemory, Growth, ReleaseCount, EditorRequest }
        private struct MemoryRecord
        {
            public int Ticket, Releases;
            public string Outcome;
            public TrimReason Reason;
            public long Before, After;
            public double DurationMs;
        }
        private readonly MemoryRecord[] memoryHistory = new MemoryRecord[MaxMemoryHistory];
        private int memoryHistoryCount, memoryHistoryNext, releasedLayouts;
        private bool memoryPressure;
        private bool editorTrimRequested;
        private long baselineAllocated;
        private double lastTrimAttempt = double.NegativeInfinity;
        private int maintenanceTicket, scheduledFrame, completedFrame = -1, releasedAtStart;
        private TrimReason maintenanceReason;
        private AsyncOperation trimOperation;
        private Func<bool> destinationReady, fallbackReady, maintenanceSafe;
        private string destinationStatus;
        private long memoryBefore;
        private double trimStarted;
        private bool pressureAtStart;
        private bool MemoryInFlight => trimOperation != null && !trimOperation.isDone;
        private bool MemoryPending => maintenanceTicket != 0;
        public bool IsBusy => transaction.Busy;
        public GateTransaction.Stage Stage => transaction.State;
        public int ActiveTicket => transaction.Ticket;
        public int HistoryCount => count;
        public Record GetHistory(int newestIndex)
        {
            if (newestIndex<0 || newestIndex>=count) throw new ArgumentOutOfRangeException(nameof(newestIndex));
            return records[(nextRecord-1-newestIndex+records.Length)%records.Length];
        }
        private void Awake() { gate=GetComponent<SparkCircuitGate>(); }
        private void OnEnable()
        {
            Application.lowMemory -= OnMemoryPressure;
            Application.lowMemory += OnMemoryPressure;
        }

        private void OnMemoryPressure() { memoryPressure = true; }

        // Called only after native destruction and release of the source-prefab field.
        // An ungated release can accrue debt; it can never start maintenance itself.
        internal static void NoteLayoutReleased()
        {
            if (!Application.isPlaying) return;
            var overlay = SparkCircuitGate.Instance;
            if (overlay && overlay.TryGetComponent<SparkGateCoordinator>(out var owner) &&
                owner.isActiveAndEnabled && owner.releasedLayouts < int.MaxValue)
                owner.releasedLayouts++;
        }

        private static TrimReason ChooseTrim(int releases, bool pressure, bool manual,
            double secondsSinceAttempt, long baseline, long allocated)
        {
            // Keep the initial scene/first layout load untouched.
            if (releases <= 0) return TrimReason.None;
            if (manual) return TrimReason.EditorRequest;
            if (pressure && secondsSinceAttempt >= 5) return TrimReason.LowMemory;
            if (secondsSinceAttempt < 15) return TrimReason.None;
            if (baseline > 0 && allocated > baseline && allocated - baseline >= 128L * MiB)
                return TrimReason.Growth;
            return releases >= 4 ? TrimReason.ReleaseCount : TrimReason.None;
        }

        private static bool Verify(Func<bool> check)
        {
            try { return check != null && check(); }
            catch (Exception ex) { Debug.LogException(ex); return false; }
        }

        // Only explicit native LEVEL routes call this after their existing readiness
        // checks. Other routes (initial scene, hub, preview, errors) retain Ready().
        internal bool ReadyAfterLayoutCleanup(int ticket, Func<bool> ready, Func<bool> fallback,
            Func<bool> safeToTrim, string status = "Laboratory ready")
        {
            if (!transaction.Accepts(ticket) || Stage != GateTransaction.Stage.Loading ||
                !gate || !gate.IsCovered(ticket) || MemoryPending || MemoryInFlight) return false;
            if (!Verify(ready))
            {
                SparkGateRoute.Failed(this, ticket, "Destination unavailable before memory maintenance", () => Verify(fallback));
                return false;
            }

            long nowAllocated = Profiler.GetTotalAllocatedMemoryLong();
            // Lowest positive observed allocator sample since the last sweep: avoid
            // treating falling memory during warm-up as a reason to trim.
            if (nowAllocated > 0 && (baselineAllocated <= 0 || nowAllocated < baselineAllocated))
                baselineAllocated = nowAllocated;

            var reason = ChooseTrim(releasedLayouts, memoryPressure, editorTrimRequested,
                Time.realtimeSinceStartupAsDouble - lastTrimAttempt, baselineAllocated, nowAllocated);
            if (reason == TrimReason.None || !Verify(safeToTrim))
            {
                // Unavailable profiler yields 0: release-count and low-memory policy still works.
                RecordMemory(ticket, reason, "skipped", releasedLayouts, nowAllocated, nowAllocated, 0);
                return ReadyNativeLevel(ticket, status);
            }

            maintenanceTicket = ticket;
            maintenanceReason = reason;
            scheduledFrame = Time.frameCount;
            completedFrame = -1;
            destinationReady = ready;
            fallbackReady = fallback;
            maintenanceSafe = safeToTrim;
            destinationStatus = status;
            // Deliberately remain Loading/Covered; do not call Complete here.
            gate.Report(ticket, "Optimizing laboratory memory");
            return true;
        }

        private void TickMemoryMaintenance()
        {
            if (!MemoryPending) return;
            int ticket = maintenanceTicket;
            if (!transaction.Accepts(ticket) || Stage != GateTransaction.Stage.Loading ||
                !gate || !gate.IsCovered(ticket))
            {
                // An engine unload cannot be cancelled. Keep the operation reference and
                // reject new navigation/recovery-release until it actually finishes.
                if (!MemoryInFlight) ClearMemoryRequest();
                return;
            }

            if (trimOperation == null)
            {
                // At least two frame boundaries after the native callback unwinds:
                // old GameObjects were destroyed with deferred destruction at end of frame.
                if (Time.frameCount - scheduledFrame < 2) return;
                if (!Verify(destinationReady)) { FinishMemoryMaintenance("destination_lost", false); return; }
                if (!Verify(maintenanceSafe))
                {
                    FinishMemoryMaintenance("deferred_busy_shelf_or_tool", false);
                    return;
                }
                releasedAtStart = releasedLayouts;
                memoryBefore = Profiler.GetTotalAllocatedMemoryLong();
                trimStarted = Time.realtimeSinceStartupAsDouble;
                lastTrimAttempt = trimStarted;
                pressureAtStart = memoryPressure;
                memoryPressure = false; // Any later OS warning is new debt.
                editorTrimRequested = false;
                try
                {
                    trimOperation = Resources.UnloadUnusedAssets();
                    if (trimOperation == null) FinishMemoryMaintenance("engine_rejected", false);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex, this);
                    FinishMemoryMaintenance("engine_exception", false);
                }
                return;
            }

            if (!trimOperation.isDone) return;
            if (completedFrame < 0) { completedFrame = Time.frameCount; return; }
            if (Time.frameCount == completedFrame) return;

            // One additional frame after completion; never reveal during the sweep.
            FinishMemoryMaintenance("completed", true);
        }

        private void FinishMemoryMaintenance(string result, bool completed)
        {
            int ticket = maintenanceTicket;
            bool attempted = trimStarted > 0 && releasedAtStart > 0;
            long after = Profiler.GetTotalAllocatedMemoryLong();
            long before = attempted ? memoryBefore : after;
            double elapsed = attempted ? (Time.realtimeSinceStartupAsDouble - trimStarted) * 1000.0 : 0;
            int countAtStart = attempted ? releasedAtStart : releasedLayouts;
            if (completed)
            {
                releasedLayouts = Math.Max(0, releasedLayouts - releasedAtStart);
                baselineAllocated = after;
            }
            else if (attempted && pressureAtStart) memoryPressure = true;

            RecordMemory(ticket, maintenanceReason, result, countAtStart, before, after, elapsed);
            if (attempted)
                Debug.Log("[Spark Adaptive V2B] " + result + " | ticket=" + ticket +
                    " | allocator bytes " + before + " -> " + after + " | ms=" + elapsed.ToString("F1"), this);

            var ready = destinationReady;
            var fallback = fallbackReady;
            string status = destinationStatus;
            ClearMemoryRequest();
            if (!transaction.Accepts(ticket) || Stage != GateTransaction.Stage.Loading) return;
            if (Verify(ready))
            {
                if (!ReadyNativeLevel(ticket, status)) RequireRecovery(ticket, "Gate readiness lost after memory maintenance");
            }
            else
                SparkGateRoute.Failed(this, ticket, "Destination unavailable after memory maintenance", () => Verify(fallback));
        }

        private bool ReadyNativeLevel(int ticket, string status)
        {
            if(!transaction.Accepts(ticket) || Stage!=GateTransaction.Stage.Loading ||
                !gate || !gate.IsCovered(ticket) || MemoryPending || MemoryInFlight) return false;
            // Graphics is optional: never make a validated level fail if the
            // renderer does not support live render-scale changes.
            try { gate.ApplyAdaptiveGpuAtLevelReady(ticket); }
            catch(Exception ex){Debug.LogWarning("[Spark Adaptive V3] GPU policy skipped: "+ex.GetType().Name,this);}
            return Ready(ticket,status);
        }

        private void ClearMemoryRequest()
        {
            maintenanceTicket = 0;
            trimOperation = null;
            completedFrame = -1;
            releasedAtStart = 0;
            trimStarted = 0;
            memoryBefore = 0;
            pressureAtStart = false;
            destinationReady = fallbackReady = maintenanceSafe = null;
            destinationStatus = null;
        }

        private void RecordMemory(int ticket, TrimReason reason, string outcome, int releases,
            long before, long after, double duration)
        {
            memoryHistory[memoryHistoryNext] = new MemoryRecord
            {
                Ticket = ticket, Reason = reason, Outcome = outcome, Releases = releases,
                Before = before, After = after, DurationMs = duration
            };
            memoryHistoryNext = (memoryHistoryNext + 1) % MaxMemoryHistory;
            memoryHistoryCount = Math.Min(memoryHistoryCount + 1, MaxMemoryHistory);
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Project Spark/Adaptive Runtime/V2B - Request Covered Trim")]
        private static void RequestEditorTrim()
        {
            var overlay = SparkCircuitGate.Instance;
            if (!Application.isPlaying || !overlay ||
                !overlay.TryGetComponent<SparkGateCoordinator>(out var owner) || !owner.isActiveAndEnabled)
            {
                Debug.LogWarning("[Spark Adaptive V2B] Enter Play Mode with the native Circuit Gate.");
                return;
            }
            owner.editorTrimRequested = true;
            Debug.Log("[Spark Adaptive V2B] Trim requested; perform a normal level replacement. No immediate sweep.");
        }

        [UnityEditor.MenuItem("Project Spark/Adaptive Runtime/V2B - Capture Memory Report")]
        private static void CaptureMemoryReport()
        {
            var overlay = SparkCircuitGate.Instance;
            if (!Application.isPlaying || !overlay ||
                !overlay.TryGetComponent<SparkGateCoordinator>(out var owner))
            {
                Debug.LogWarning("[Spark Adaptive V2B] Capture during Play Mode with the native Circuit Gate.");
                return;
            }
            var report = new System.Text.StringBuilder();
            report.AppendLine("SPARK Adaptive Runtime V2B | native covered memory maintenance");
            report.AppendLine("Unity: " + Application.unityVersion);
            report.AppendLine("Pending released layouts: " + owner.releasedLayouts);
            report.AppendLine("Memory warning pending: " + owner.memoryPressure);
            report.AppendLine("Gate busy: " + owner.IsBusy + " | Maintenance ticket: " + owner.maintenanceTicket);
            report.AppendLine("Unity allocator bytes, NOT device RSS/PSS. Negative reclaimed bytes are possible.");
            report.AppendLine("ticket,reason,outcome,released_layouts,before_bytes,after_bytes,delta_reclaimed_bytes,duration_ms");
            for (int i = 0; i < owner.memoryHistoryCount; i++)
            {
                int index = (owner.memoryHistoryNext - owner.memoryHistoryCount + i + MaxMemoryHistory) % MaxMemoryHistory;
                var entry = owner.memoryHistory[index];
                report.Append(entry.Ticket).Append(',').Append(entry.Reason).Append(',').Append(entry.Outcome).Append(',')
                    .Append(entry.Releases).Append(',').Append(entry.Before).Append(',').Append(entry.After).Append(',')
                    .Append(entry.Before - entry.After).Append(',')
                    .Append(entry.DurationMs.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)).AppendLine();
            }
            string folder = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath),
                "Reports", "SparkAdaptiveRuntimeV2B");
            System.IO.Directory.CreateDirectory(folder);
            string file = System.IO.Path.Combine(folder, "Memory_Report.txt");
            System.IO.File.WriteAllText(file, report.ToString());
            Debug.Log("[Spark Adaptive V2B] Memory report: " + file);
        }

        [UnityEditor.MenuItem("Project Spark/Adaptive Runtime/V2B - Policy Self Test")]
        private static void PolicySelfTest()
        {
            int passed = 0;
            int total = 0;
            void Check(bool result, string name)
            {
                total++;
                if (result) passed++;
                else Debug.LogError("[Spark Adaptive V2B] FAIL: " + name);
            }
            Check(ChooseTrim(0, true, true, 100, MiB, MiB) == TrimReason.None, "No initial-load sweep");
            Check(ChooseTrim(1, false, false, 100, MiB, MiB) == TrimReason.None, "Normal single release");
            Check(ChooseTrim(4, false, false, 14, MiB, MiB) == TrimReason.None, "Normal cooldown");
            Check(ChooseTrim(4, false, false, 15, MiB, 0) == TrimReason.ReleaseCount, "No-profiler fallback");
            Check(ChooseTrim(1, true, false, 4, MiB, MiB) == TrimReason.None, "Pressure cooldown");
            Check(ChooseTrim(1, true, false, 5, MiB, MiB) == TrimReason.LowMemory, "Pressure threshold");
            Check(ChooseTrim(1, false, false, 15, MiB, 129 * MiB) == TrimReason.Growth, "Growth threshold");
            Check(ChooseTrim(1, false, false, 15, MiB, 129 * MiB - 1) == TrimReason.None, "Below growth threshold");
            Check(ChooseTrim(1, false, true, 0, MiB, MiB) == TrimReason.EditorRequest, "Editor deferred request");
            Check(ChooseTrim(1, false, false, 100, 0, 0) == TrimReason.None, "Zero profiler sample ignored");
            Debug.Log("[Spark Adaptive V2B] Policy " + passed + "/" + total + " passed; not a Unity gameplay test.");
        }
#endif


        public StartResult TryNavigate(string routeName, string status, ISparkGateOperation nativeOperation, out int ticket)
        {
            ticket=0;
            if (nativeOperation==null) return StartResult.InvalidOperation;
            if (IsBusy || MemoryInFlight || (gate && gate.IsBusy)) return StartResult.Busy;
            if (!isActiveAndEnabled || !gate || !gate.TryBegin(status,out ticket)) return StartResult.Unavailable;
            if (!transaction.Begin(ticket)) { gate.Fail(ticket,"Coordinator rejected request"); ticket=0;return StartResult.Busy; }
            operation=nativeOperation;
            route=string.IsNullOrWhiteSpace(routeName)?"Navigation":routeName;
            outcome="Unknown";detail="";started=Time.realtimeSinceStartupAsDouble;coveredAtFrame=-1;
            return StartResult.Started;
        }

        public bool Report(int ticket,string status,float progress=-1)
        {
            if (!transaction.Accepts(ticket) || Stage!=GateTransaction.Stage.Loading) return false;
            return gate.Report(ticket,status,progress);
        }
        public bool Ready(int ticket,string status="Laboratory ready")
        {
            if (!transaction.Accepts(ticket) || Stage!=GateTransaction.Stage.Loading ||
                MemoryPending || MemoryInFlight || !gate.IsCovered(ticket)) return false;
            if (!gate.Complete(ticket,status)) return false;
            transaction.MarkReveal(ticket,true);
            outcome=transaction.CancelRequested?"Ready after cancel request":"Succeeded";
            return true;
        }
        // An unresolved error intentionally leaves the screen covered. Only the native owner can restore a usable view.
        public bool RequireRecovery(int ticket,string reason)
        {
            if (!transaction.RequireRecovery(ticket)) return false;
            detail=reason??"Native recovery required";
            gate.Report(ticket,"Recovering laboratory",-1);
            Debug.LogWarning("[CircuitGate] "+detail,this);
            return true;
        }
        public bool ResolveFailure(int ticket,string reason,bool nativeViewUsable)
        {
            if (!transaction.Accepts(ticket) || !nativeViewUsable ||
                Stage==GateTransaction.Stage.Revealing || MemoryInFlight) return false;
            if (MemoryPending) ClearMemoryRequest();
            if (!gate.Fail(ticket,reason??"Native request failed")) return false;
            transaction.MarkReveal(ticket,true);outcome="Recovered";detail=reason;return true;
        }
        // Before native start, cancellation is always safe. Afterwards the native owner decides.
        public bool Cancel(int ticket)
        {
            if (!transaction.Accepts(ticket) || Stage==GateTransaction.Stage.Revealing ||
                MemoryPending || MemoryInFlight) return false;
            if (Stage==GateTransaction.Stage.WaitingForCover)
            {
                transaction.RequestCancel(ticket);
                return ResolveFailure(ticket,"Cancelled before native load",true);
            }
            if (operation==null || transaction.CancelRequested) return false;
            try
            {
                if (!operation.CanRequestCancel || !transaction.RequestCancel(ticket)) return false;
                operation.RequestCancel(ticket);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e,this);
                if (Stage==GateTransaction.Stage.Loading) RequireRecovery(ticket,"Cancellation threw; native owner must recover");
                return false;
            }
        }

        private void Update()
        {
            if (!IsBusy) return;
            int id=ActiveTicket;
            // Scheduled work advances only inside the existing gate Update.
            TickMemoryMaintenance();
            if (Stage==GateTransaction.Stage.Revealing)
            {
                if (!gate || !gate.IsBusy) Finish(id);
                return;
            }
            if (!gate || !gate.IsBusy)
            {
                // No automatic scene change, no fabricated success. Keep ownership until the host repairs the lifecycle.
                Debug.LogError("[CircuitGate] Overlay lost while navigation owned. Restore native view before releasing coordinator.",this);
                outcome="Overlay lost";
                enabled=false;
                return;
            }
            if (Stage==GateTransaction.Stage.WaitingForCover && gate.IsCovered(id))
            {
                if (coveredAtFrame<0) { coveredAtFrame=Time.frameCount; return; }
                if (Time.frameCount==coveredAtFrame || !transaction.MarkStarted(id)) return;
                loadStarted=Time.realtimeSinceStartupAsDouble;
                try { operation.Begin(this,id); }
                catch (Exception e)
                {
                    Debug.LogException(e,this);
                    if (Stage==GateTransaction.Stage.Loading) RequireRecovery(id,"Native load threw; restore source/fallback then resolve");
                }
            }
#if UNITY_EDITOR
            if (Stage==GateTransaction.Stage.Loading && operation is PreviewOperation demo) demo.Tick();
#endif
            if (Stage==GateTransaction.Stage.Loading &&
                Time.realtimeSinceStartupAsDouble-loadStarted>=watchdogSeconds && transaction.MarkTimeout(id))
            {
                detail="Watchdog: native readiness not yet confirmed";
                gate.Report(id,"Still preparing laboratory",-1);
                Debug.LogWarning("[CircuitGate] "+detail,this);
                // Do not abort/reveal automatically. The owner can request cooperative cancellation.
            }
        }
#if UNITY_EDITOR
        public void PreviewCoordinated(bool fail)
        {
            TryNavigate("EDITOR PREVIEW","Preview · preparing",new PreviewOperation(fail),out _);
        }
        private sealed class PreviewOperation : ISparkGateOperation
        {
            private readonly bool fail;
            private SparkGateCoordinator owner;
            private int id;
            private double begin;
            public PreviewOperation(bool fail) { this.fail=fail; }
            public bool CanRequestCancel => true;
            public void Begin(SparkGateCoordinator coordinator,int ticket)
            { owner=coordinator;id=ticket;begin=Time.realtimeSinceStartupAsDouble; }
            public void RequestCancel(int ticket)
            { owner.ResolveFailure(ticket,"Simulated cancellation",true); }
            public void Tick()
            {
                float p=Mathf.Clamp01((float)(Time.realtimeSinceStartupAsDouble-begin)/2.3f);
                owner.Report(id,"Preview · simulated loading",p);
                if (p>=1)
                {
                    if (fail) owner.ResolveFailure(id,"Simulated failure; original view intact",true);
                    else owner.Ready(id,"Preview · ready");
                }
            }
        }
#endif
        private void Finish(int id)
        {
            if (!transaction.End(id)) return;
            records[nextRecord]=new Record{Ticket=id,Route=route,Outcome=outcome,Detail=detail,ElapsedSeconds=(float)(Time.realtimeSinceStartupAsDouble-started)};
            nextRecord=(nextRecord+1)%records.Length;count=Math.Min(count+1,records.Length);
            operation=null;
            if (!MemoryInFlight) ClearMemoryRequest();
        }
        private void OnDisable()
        {
            Application.lowMemory -= OnMemoryPressure;
            if (IsBusy) Debug.LogWarning("[CircuitGate] Coordinator disabled with active transaction. Native owner must resolve before resuming.",this);
        }
        // Explicit recovery for exceptional overlay loss. Caller must restore a usable native view first.
        public bool ReleaseAfterOverlayLoss(int ticket,bool nativeViewUsable)
        {
            if (!transaction.Accepts(ticket) || !nativeViewUsable || MemoryInFlight ||
                (gate && gate.IsBusy)) return false;
            if (MemoryPending) ClearMemoryRequest();
            if (Stage!=GateTransaction.Stage.Revealing && !transaction.MarkReveal(ticket,true)) return false;
            outcome="Recovered after overlay loss";
            Finish(ticket);enabled=true;return true;
        }
    }
}
