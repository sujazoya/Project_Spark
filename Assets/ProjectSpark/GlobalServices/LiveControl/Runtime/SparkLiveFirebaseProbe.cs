#if SPARK_LIVE_REMOTE_CONFIG && UNITY_ANDROID && DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Threading.Tasks;
using Firebase.RemoteConfig;
namespace ProjectSpark.GlobalServices.LiveControl {
 // Explicit diagnostic only. Caller owns Firebase readiness, privacy and main-thread context.
 public static class SparkLiveFirebaseProbe {
  public static async Task<string> ReadCandidateAsync(bool firebaseReady,bool privacyApproved){
   if(!firebaseReady||!privacyApproved)throw new InvalidOperationException("Firebase readiness and privacy approval required");
   var rc=FirebaseRemoteConfig.DefaultInstance;
   await rc.FetchAsync(TimeSpan.FromMinutes(15));
   if(rc.Info.LastFetchStatus!=LastFetchStatus.Success)throw new InvalidOperationException("Remote Config fetch unsuccessful");
   await rc.ActivateAsync(); // Activates Firebase template, not Spark gameplay or policy.
   string raw=rc.GetValue("spark_live_config_v1").StringValue;
   if(!SparkLivePolicy.Parse(raw,SparkLivePolicy.Now,out _,out var reason))throw new InvalidOperationException(reason);
   return raw; // No automatic staging or activation in the game.
  }
 }
}
#endif
