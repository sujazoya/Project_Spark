using UnityEngine;
using ProjectSpark.SparkV5.Pro;

namespace ProjectSpark.FlyingRoboReplacement
{
    /// <summary>
    /// Read-only diagnostics. Does not move the body, take tool ownership,
    /// change permission, change flight state or create circuit connections.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SparkFlyingRoboReadiness : MonoBehaviour
    {
        [SerializeField] private SparkV5FlightController flight;
        [SerializeField] private SparkNativeWireDirector wireDirector;
        [SerializeField] private SparkNativeWireCinematic cinematic;
        [SerializeField] private SparkProCharacter character;
        [SerializeField] private SparkTelescopicNativeWireBridge originalHandBridge;
        [SerializeField] private SparkRobotVisualRig visual;
        [SerializeField] private Transform originalLeftWrist;
        [SerializeField] private Transform originalRightWrist;
        public bool StructurallyReady => flight && wireDirector && cinematic && character && originalHandBridge &&
                                           visual && originalLeftWrist && originalRightWrist &&
                                           originalLeftWrist != originalRightWrist && visual.HasNativeBindings;
        public string Diagnostic => "Flying Robo: staged=" + StructurallyReady +
                "; original flight=" + (flight ? flight.FlightStatus : "MISSING") +
                "; visual follows hands=" + (visual && visual.FollowsNativeHands) +
                "; native wire controller=" + (wireDirector != null) +
                "; native cinematic=" + (cinematic != null);
        public void Configure(SparkV5FlightController f, SparkNativeWireDirector d,
            SparkNativeWireCinematic c, SparkProCharacter p,
            SparkTelescopicNativeWireBridge b, SparkRobotVisualRig v, Transform l, Transform r)
        { flight=f; wireDirector=d; cinematic=c; character=p; originalHandBridge=b;
          visual=v; originalLeftWrist=l; originalRightWrist=r; }
        [ContextMenu("Log Flying Robo Readiness")]
        public void LogReadiness() => Debug.Log("[Flying Robo v4] " + Diagnostic,this);
    }
}
