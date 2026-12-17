using UnityEngine;
namespace ProjectSpark.Gameplay
{
    // One independently loaded link; no global prefab cache.
    public sealed class SparkMemoryLayoutLink : ScriptableObject
    {
        [SerializeField] private SparkLevelLayout prefab;
        public SparkLevelLayout Prefab => prefab;
    }
}
