using System;
using UnityEngine;
namespace ProjectSpark.GlobalServices.PlayerUniverse
{
    [CreateAssetMenu(menuName="Project Spark/Player Universe Settings")]
    public sealed class SparkUniverseSettings : ScriptableObject
    {
        public string expectedPackage = "com.sarabix.spark";
        public string expectedFirebaseProject = "";
        public bool allowStagingCloudSandbox;
        public bool allowStagingPlayGamesBrowse;
        [Serializable] public sealed class Mapping { public string internalId; public string playGamesId; }
        public Mapping[] achievements = Array.Empty<Mapping>();
        public Mapping[] leaderboards = Array.Empty<Mapping>();
    }
    public static class UniverseGate
    {
        public static bool Staging(SparkUniverseSettings settings)
        {
            var core = Resources.Load<SparkGlobalServicesSettings>("SparkGlobalServicesSettings");
            return settings != null && Application.isPlaying && !Application.isEditor && Application.platform == RuntimePlatform.Android && core != null && core.environment == SparkEnvironment.Staging && settings.expectedPackage == Application.identifier && Application.identifier == "com.sarabix.spark" && !string.IsNullOrWhiteSpace(settings.expectedFirebaseProject);
        }
        public static bool ServiceLive(ServiceId id)
        {
            var core = Resources.Load<SparkGlobalServicesSettings>("SparkGlobalServicesSettings");
            return core != null && core.ModeFor(id) == ServiceMode.Live;
        }
        // V4 server verification not yet connected. No client scoring submission.
        public static bool CompetitiveSubmissionAllowed => false;
    }
}
