using UnityEngine;

namespace ProjectSpark.SparkV5.Pro
{
    // Each Resources asset links exactly one authored GameObject, never the full library.
    public sealed class SparkProTeachingModelLink : ScriptableObject
    {
        public const string ResourcePrefix = "SparkAdaptiveV1/Teaching/";
        [SerializeField] private GameObject model;
        public GameObject Model => model;
    }
}
