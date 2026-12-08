using UnityEngine;
namespace ProjectSpark.GlobalServices.Guardian
{
    [CreateAssetMenu(menuName="Project Spark/Guardian V4 Settings")]
    public sealed class SparkGuardianSettings : ScriptableObject
    {
        public bool enableStagingDiagnostic;
        public string expectedFirebaseProject = "";
        public string backendOrigin = "";
        public long cloudProjectNumber;
    }
}
