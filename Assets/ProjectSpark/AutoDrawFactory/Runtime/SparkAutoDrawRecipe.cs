using System.Collections.Generic;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory
{
    [CreateAssetMenu(fileName = "SparkAutoDrawRecipe", menuName = "Project Spark/SUPER AI/Auto Draw Authoring Recipe")]
    public sealed class SparkAutoDrawRecipe : ScriptableObject
    {
        [Min(1)] public int levelNumber;
        [Tooltip("Exact level layout root/prefab name as seen by the gameplay loader. Can be assigned via the Factory dashboard.")]
        public string layoutName;
        [Tooltip("Optional actual layout prefab, used to validate authored terminal IDs in the Unity Editor.")]
        public GameObject layoutPrefab;
        [Tooltip("Authored level definition or recipe reference, not merely a path guessed from a level number.")]
        public string authoringEvidence;
        public List<SparkAutoDrawStep> steps = new List<SparkAutoDrawStep>();
        [SerializeField, HideInInspector] public string generatedDigest;
    }
}
