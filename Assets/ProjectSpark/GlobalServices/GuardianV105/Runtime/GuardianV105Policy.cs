using System;
namespace ProjectSpark.GlobalServices.GuardianV105
{
    public static class GuardianV105Policy
    {
        public const string Package = "com.sarabix.spark";
        public const string StagingPackage = Identity.SparkIdentityRules.StagingPackage;
        internal const string StagingFirebaseProject = Identity.SparkIdentityRules.StagingProject;
        public static bool ValidEndpoint(string value)
        {
            return Uri.TryCreate(value, UriKind.Absolute, out var u) && u.Scheme == "https" &&
                !u.IsLoopback && u.HostNameType == UriHostNameType.Dns && u.UserInfo.Length == 0 &&
                u.Query.Length == 0 && u.Fragment.Length == 0 && u.AbsolutePath == "/" && u.Port == 443;
        }
        public static bool Gate(bool enabled, bool android, bool staging, string package, string project, string production, string uid, string endpoint, long number)
            => Identity.SparkIdentityRules.CanUseCloud(enabled, android, staging, StagingPackage, package, project) && DistinctProjects(project,production) &&
               !string.IsNullOrEmpty(uid) && uid.Length<=128 && ValidEndpoint(endpoint) && number > 0;
        public static bool DistinctProjects(string staging,string production) => Project(staging) && Project(production) && staging!=production;
        static bool Project(string s) => s!=null && System.Text.RegularExpressions.Regex.IsMatch(s, @"\A[a-z][a-z0-9-]{4,28}[a-z0-9]\z");
        public static bool CloudRestoreAllowed => false;
        public static bool RewardAllowed => false;
        public static bool CompetitiveAllowed => false;
        public static bool NativeUploadAllowed => false;
        public static bool CommerceAllowed => false;
        public static bool OfflineLearningAllowed => true;
        public static bool ValidChallenge(string id, string hash, long expiry, long now)
            => ValidDigest(id) && ValidDigest(hash) && expiry > now && expiry - now <= 180000;
        private static bool ValidDigest(string s)
        {
            if (s == null || s.Length != 43) return false;
            foreach (char c in s) if (!((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-')) return false;
            return true;
        }
    }
}
