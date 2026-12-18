using System;
using UnityEngine;

namespace ProjectSpark.GlobalServices.Identity
{
    // Separate opt-in. Never treats authentication as authorization for other services.
    public static class SparkProductionLogin
    {
        public const string Package = "com.sarabix.spark";
        public const string FirebaseProject = "project-spark-e2eec";
        public const string FirebaseAppId = "1:477003972291:android:e58861c56e1d8c50056c76";
        public const string Define = "SPARK_IDENTITY_PRODUCTION_LOGIN";

        public static bool AdapterCompiled
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR && !DEVELOPMENT_BUILD && SPARK_IDENTITY_PRODUCTION_LOGIN && (SPARK_IDENTITY_FIREBASE_PGS || (SPARK_IDENTITY_FIREBASE && SPARK_IDENTITY_PLAY_GAMES))
                return true;
#else
                return false;
#endif
            }
        }

        public static bool Allows(bool approved, bool androidPlayer, bool debugBuild,
            bool adapterCompiled, string package, bool productionEnvironment, bool identityLive,
            bool playGamesLive, bool otherLive)
            => approved && androidPlayer && !debugBuild && adapterCompiled &&
               string.Equals(package, Package, StringComparison.Ordinal) &&
               productionEnvironment && identityLive && playGamesLive && !otherLive;

        public static bool MatchesRegistration(string project, string appId)
            => string.Equals(project, FirebaseProject, StringComparison.Ordinal) &&
               string.Equals(appId, FirebaseAppId, StringComparison.Ordinal);

        // Local sandbox services may remain Mock or Disabled. No other live service
        // is enabled or accepted by this authentication-only release profile.
        public static bool HasOtherLiveServices(SparkGlobalServicesSettings core)
        {
            if (!core || core.services == null) return true;
            foreach (var entry in core.services)
                if (entry != null && entry.mode == ServiceMode.Live &&
                    entry.id != ServiceId.Identity && entry.id != ServiceId.PlayGames)
                    return true;
            return false;
        }
        public static bool Allowed(SparkIdentitySettings config, SparkGlobalServicesSettings core)
        {
            return config && core && !config.enableStagingAndroid && ValidWebClient(config.productionWebClientId) &&
                Allows(config.enableProductionLogin,
                    !Application.isEditor && Application.platform == RuntimePlatform.Android,
                    Debug.isDebugBuild, AdapterCompiled, Application.identifier,
                    core.environment == SparkEnvironment.Production,
                    core.ModeFor(ServiceId.Identity) == ServiceMode.Live,
                    core.ModeFor(ServiceId.PlayGames) == ServiceMode.Live,
                    HasOtherLiveServices(core));
        }

        public static bool ValidWebClient(string value)
            => !string.IsNullOrEmpty(value) && value.Length <= 200 &&
               value.StartsWith("477003972291-", StringComparison.Ordinal) &&
               value.EndsWith(".apps.googleusercontent.com", StringComparison.Ordinal);

        public static bool MatchesApprovedWebClient(string value)
        {
            var config = Resources.Load<SparkIdentitySettings>("SparkIdentitySettings");
            return config && ValidWebClient(value) &&
                string.Equals(value, config.productionWebClientId, StringComparison.Ordinal);
        }

        public static bool AllowedNow()
            => Allowed(Resources.Load<SparkIdentitySettings>("SparkIdentitySettings"),
                Resources.Load<SparkGlobalServicesSettings>("SparkGlobalServicesSettings"));
    }
}
