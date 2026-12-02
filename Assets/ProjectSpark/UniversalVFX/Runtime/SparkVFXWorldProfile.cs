using UnityEngine;
namespace ProjectSpark.UniversalVFX
{
    [CreateAssetMenu(menuName="Project Spark/Universal VFX/World")]
    public sealed class SparkVFXWorldProfile : ScriptableObject
    {
        public SparkVFXQuality quality;
        [Range(0,2)] public float intensity=1;
        public Color tint=Color.white;
        public SparkVFXDefinition[] ambient;
    }
}
