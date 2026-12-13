using System;
namespace ProjectSpark.GlobalServices.NativeIdentity
{
    public enum IdentityAction { Initialize, ConnectPlatform, CreateGuest, SignIn, LinkGuest, SignOut, ConfirmGuestSignOut, DeleteStagingAccount }
    public static class SparkNativeIdentityPolicy
    {
        public static bool StagingAllowed(bool developmentAndroid, bool adapterCompiled, bool approved, bool staging, bool identityLive, string package, string expectedPackage, string expectedProject)
        {
            return developmentAndroid && adapterCompiled && approved && staging && identityLive &&
                package == AbsoluteV13.SparkV13RemoteClient.StagingPackage && package == expectedPackage &&
                expectedProject == "project-spark-v13-staging";
        }
        public static bool Allows(IdentityAction action, bool gate, bool busy, bool ready, bool signed, bool anonymous, bool platformEnabled, bool platformSigned, bool confirmed)
        {
            if (!gate || busy) return false;
            switch (action)
            {
                case IdentityAction.Initialize: return !ready;
                case IdentityAction.ConnectPlatform: return ready && platformEnabled && !platformSigned;
                case IdentityAction.CreateGuest: return ready && !signed;
                case IdentityAction.SignIn: return ready && !signed && platformEnabled;
                case IdentityAction.LinkGuest: return ready && signed && anonymous && platformEnabled && confirmed;
                case IdentityAction.SignOut: return ready && signed && !anonymous && confirmed;
                case IdentityAction.ConfirmGuestSignOut: return ready && signed && anonymous && confirmed;
                case IdentityAction.DeleteStagingAccount: return ready && signed && !anonymous && confirmed;
                default: return false;
            }
        }
        public static bool SameAccount(string before, string after) => !string.IsNullOrEmpty(before) && string.Equals(before, after, StringComparison.Ordinal);
    }
}
