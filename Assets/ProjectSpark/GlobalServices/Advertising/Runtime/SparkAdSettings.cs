using UnityEngine;
namespace ProjectSpark.GlobalServices.Advertising
{
    public sealed class SparkAdSettings:ScriptableObject
    {
        [Tooltip("Only for the optional Android development test harness. Never enables production ads.")]
        public bool allowDeviceTestAds;
        [Tooltip("Confirm audience/age policy review for this adult developer test device. Not a player age check.")]
        public bool adultDeveloperTestApproved;
    }
}
