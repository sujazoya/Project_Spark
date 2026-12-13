using UnityEngine;
namespace ProjectSpark.GlobalServices.Identity
{
    [CreateAssetMenu(menuName="Project Spark/Identity Settings")]
    public sealed class SparkIdentitySettings : ScriptableObject
    {
        public bool enableStagingAndroid;
        public string expectedPackage = "";
        public string expectedFirebaseProject = "";
    }
    public static class SparkIdentityRules
    {
        public static bool CanUseCloud(bool approved, bool androidPlayer, bool staging, string expected, string actual, string project)
            => approved && androidPlayer && staging && !string.IsNullOrWhiteSpace(expected) && expected == actual &&
                expected != "com.sarabix.spark" && !expected.StartsWith("com.UnityTechnologies", System.StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(project) && project != "project-spark-e2eec";
        public static bool CanSignIn(string uid) => string.IsNullOrEmpty(uid);
        public static bool CanLink(string uid, bool anonymous) => !string.IsNullOrEmpty(uid) && anonymous;
        public static bool SameAccount(string before, string after) => !string.IsNullOrEmpty(before) && before == after;
        public static bool ValidGuest(string id) => id != null && id.StartsWith("local-", System.StringComparison.Ordinal) && System.Guid.TryParseExact(id.Substring(6), "N", out _);
    }
}
