using System.Collections.Generic;
using UnityEngine;
namespace ProjectSpark.UniversalVFX
{
    [CreateAssetMenu(menuName="Project Spark/Universal VFX/Database")]
    public sealed class SparkVFXDatabase : ScriptableObject
    {
        public SparkVFXDefinition[] effects;
        public SparkVFXQuality[] qualities;
        public Material particleMaterial, wireMaterial;
        public SparkVFXDefinition Get(string id) { if(effects!=null) foreach(var e in effects) if(e && e.id==id) return e; return null; }
    }
}
