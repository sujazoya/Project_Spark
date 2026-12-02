using UnityEngine;
namespace ProjectSpark.UniversalVFX {
    /// <summary>Generated once by the Editor. No scene or prefab references required.</summary>
    public sealed class SparkVFXAutoSettings : ScriptableObject {
        public bool enabledByDefault=true, fallbackWireFlow=true, faultIndicators=true, burnFallback=true, screenFeedback=true, voiceFeedback=true;
        [Range(.5f,5f)] public float discoveryInterval=1.5f;
        public SparkVFXDatabase database;
        public Material smokeFlipbook, fireFlipbook, sparkStreak, inspectionMaterial;
    }
}
