using UnityEngine;
namespace ProjectSpark.UniversalVFX
{
    [CreateAssetMenu(menuName="Project Spark/Universal VFX/Quality")]
    public sealed class SparkVFXQuality : ScriptableObject
    {
        [Range(4,256)] public int maxEffects=32;
        [Range(0,4096)] public int maxParticles=256;
        [Range(0,1)] public float particleScale=.5f;
        [Min(1)] public float maxDistance=25;
        [Range(0,8)] public float emissionCap=3;
    }
}
