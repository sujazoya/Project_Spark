using System;

namespace ProjectSpark.CircuitGate
{
    // Pure C# ownership contract. All callers must dispatch on Unity's main thread.
    public sealed class GateTransaction
    {
        public enum Stage { Idle, WaitingForCover, Loading, AwaitingRecovery, Revealing }
        public Stage State { get; private set; }
        public int Ticket { get; private set; }
        public bool CancelRequested { get; private set; }
        public bool TimedOut { get; private set; }
        public bool Busy => State != Stage.Idle;
        public bool Accepts(int id) => Busy && id != 0 && id == Ticket;
        public bool Begin(int id)
        {
            if (Busy || id <= 0) return false;
            Ticket=id; State=Stage.WaitingForCover; CancelRequested=TimedOut=false; return true;
        }
        public bool MarkStarted(int id)
        {
            if (!Accepts(id) || State!=Stage.WaitingForCover || CancelRequested) return false;
            State=Stage.Loading; return true;
        }
        public bool RequestCancel(int id)
        {
            if (!Accepts(id) || State==Stage.Revealing || CancelRequested) return false;
            CancelRequested=true; return true;
        }
        public bool MarkTimeout(int id)
        {
            if (!Accepts(id) || State!=Stage.Loading || TimedOut) return false;
            TimedOut=true; return true;
        }
        public bool RequireRecovery(int id)
        {
            if (!Accepts(id) || State!=Stage.Loading) return false;
            State=Stage.AwaitingRecovery; return true;
        }
        // Only the native owner can attest that either the destination or recovered view is usable.
        public bool MarkReveal(int id, bool nativeViewUsable)
        {
            if (!Accepts(id) || !nativeViewUsable || State==Stage.Revealing) return false;
            State=Stage.Revealing; return true;
        }
        public bool End(int id)
        {
            if (!Accepts(id) || State!=Stage.Revealing) return false;
            State=Stage.Idle; Ticket=0; return true;
        }
    }
}
