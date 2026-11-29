using UnityEngine;

namespace ProjectSpark.AutoDrawFactory
{
    /// <summary>
    /// Extend the Factory with the EXISTING game's authoritative native tools.
    /// Implement this in an adapter on Spark's GameObject, never in a fake evaluator.
    /// Returning true means the adapter accepted real native operation ownership, not success.
    /// VerifyCommitted must independently inspect the real tool/board/electrical state.
    /// </summary>
    public interface ISparkAutoDrawNativeActionAdapter
    {
        bool Supports(SparkAutoDrawActionKind kind);
        bool TryBegin(SparkAutoDrawStep action, Transform activeLayout, out string reason);
        bool IsExecuting { get; }
        bool VerifyCommitted(SparkAutoDrawStep action, Transform activeLayout, out string reason);
        void CancelUncommitted();
    }
}
