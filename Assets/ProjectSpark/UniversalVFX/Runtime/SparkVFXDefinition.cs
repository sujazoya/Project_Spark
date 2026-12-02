using UnityEngine;
namespace ProjectSpark.UniversalVFX
{
    public enum SparkVFXShape { Ring, Scan, Burst, Smoke, Core, Grid, Field, Beam }
    [CreateAssetMenu(menuName="Project Spark/Universal VFX/Effect")]
    public sealed class SparkVFXDefinition : ScriptableObject
    {
        public string id, category;
        public SparkVFXShape shape;
        [ColorUsage(true,true)] public Color tint = Color.cyan;
        [Min(.02f)] public float radius=.3f, duration=1f;
        [Range(0,8)] public float emission=2f;
        [Range(0,1)] public float opacity=.8f;
        [Range(0,128)] public int particles=16;
        [Range(0,100)] public int priority=30;
        public bool loop;
        public Material material;
    }
}
