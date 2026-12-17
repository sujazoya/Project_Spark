using UnityEngine;
namespace ProjectSpark.SparkV5.Pro
{
    public sealed class OmegaSettings:ScriptableObject
    {
        [Range(1,300)]public float retentionSeconds=30;
        [Range(1,6)]public int overscan=2;
        static OmegaSettings current;
        public static OmegaSettings Current {
            get {
                if(!current)current=Resources.Load<OmegaSettings>("OmegaSettings");
                if(!current)current=CreateInstance<OmegaSettings>();
                return current;
            }
        }
    }
}
