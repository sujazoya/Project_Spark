using System;
using UnityEngine;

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

        public StartResult TryNavigate(string routeName, string status, ISparkGateOperation nativeOperation, out int ticket)
        {
            ticket=0;
            if (nativeOperation==null) return StartResult.InvalidOperation;
            if (IsBusy || (gate && gate.IsBusy)) return StartResult.Busy;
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
            if (!transaction.Accepts(ticket) || Stage!=GateTransaction.Stage.Loading || !gate.IsCovered(ticket)) return false;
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
            if (!transaction.Accepts(ticket) || !nativeViewUsable || Stage==GateTransaction.Stage.Revealing) return false;
            if (!gate.Fail(ticket,reason??"Native request failed")) return false;
            transaction.MarkReveal(ticket,true);outcome="Recovered";detail=reason;return true;
        }
        // Before native start, cancellation is always safe. Afterwards the native owner decides.
        public bool Cancel(int ticket)
        {
            if (!transaction.Accepts(ticket) || Stage==GateTransaction.Stage.Revealing) return false;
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
        }
        private void OnDisable()
        {
            if (IsBusy) Debug.LogWarning("[CircuitGate] Coordinator disabled with active transaction. Native owner must resolve before resuming.",this);
        }
        // Explicit recovery for exceptional overlay loss. Caller must restore a usable native view first.
        public bool ReleaseAfterOverlayLoss(int ticket,bool nativeViewUsable)
        {
            if (!transaction.Accepts(ticket) || !nativeViewUsable || (gate && gate.IsBusy)) return false;
            if (Stage!=GateTransaction.Stage.Revealing && !transaction.MarkReveal(ticket,true)) return false;
            outcome="Recovered after overlay loss";
            Finish(ticket);enabled=true;return true;
        }
    }
}
