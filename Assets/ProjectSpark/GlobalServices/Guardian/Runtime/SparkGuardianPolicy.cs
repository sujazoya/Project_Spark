using System;
namespace ProjectSpark.GlobalServices.Guardian
{
    public static class SparkGuardianPolicy
    {
        public const string Package = "com.sarabix.spark";
        public static bool ValidEndpoint(string value)
        {
            return Uri.TryCreate(value, UriKind.Absolute, out var u) && u.Scheme == "https" &&
                !u.IsLoopback && u.HostNameType == UriHostNameType.Dns && u.UserInfo.Length == 0 &&
                u.Query.Length == 0 && u.Fragment.Length == 0 && u.AbsolutePath == "/" && u.Port == 443;
        }
        public static bool CanDiagnose(bool enabled, bool android, bool staging, string package, string project, string uid, string endpoint, long number)
            => enabled && android && staging && package == Package && !string.IsNullOrWhiteSpace(project) &&
               !string.IsNullOrEmpty(uid) && ValidEndpoint(endpoint) && number > 0;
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
