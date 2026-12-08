using UnityEngine;
namespace ProjectSpark.GlobalServices.CloudVault
{
    [CreateAssetMenu(menuName="Project Spark/Cloud Vault Settings")]
    public sealed class SparkVaultSettings:ScriptableObject
    {
        public string expectedStagingProject="";
        public bool allowSyntheticStaging;
    }
}
