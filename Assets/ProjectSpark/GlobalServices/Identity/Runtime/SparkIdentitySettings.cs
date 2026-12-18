using UnityEngine;
namespace ProjectSpark.GlobalServices.Identity
{
    [CreateAssetMenu(menuName="Project Spark/Identity Settings")]
    public sealed class SparkIdentitySettings : ScriptableObject
    {
        public bool enableStagingAndroid;
        [Tooltip("Explicitly reviewed production login only. Does not authorize cloud saves or scores.")]
        public bool enableProductionLogin;
        public string productionWebClientId = "";
        public string expectedPackage = "";
        public string expectedFirebaseProject = "";
    }
    public static class SparkIdentityRules
    {
        internal const string StagingPackage = "com.sarabix.spark.staging";
        internal const string StagingProject = "project-spark-v13-staging";
        internal const string StagingAppId = "1:69959913859:android:b34070d172d14c3b6826b6";

        public static bool CanUseCloud(bool approved, bool developmentAndroid, bool staging, string expected, string actual, string project)
            => approved && developmentAndroid && staging && MatchesStagingTarget(expected, actual, project);

        internal static bool MatchesStagingTarget(string expected, string actual, string project)
            => expected == StagingPackage && actual == StagingPackage && project == StagingProject;
        public static bool CanSignIn(string uid) => string.IsNullOrEmpty(uid);
        public static bool CanLink(string uid, bool anonymous) => !string.IsNullOrEmpty(uid) && anonymous;
        public static bool SameAccount(string before, string after) => !string.IsNullOrEmpty(before) && before == after;
        public static bool ValidGuest(string id) => id != null && id.StartsWith("local-", System.StringComparison.Ordinal) && System.Guid.TryParseExact(id.Substring(6), "N", out _);
    }
}
