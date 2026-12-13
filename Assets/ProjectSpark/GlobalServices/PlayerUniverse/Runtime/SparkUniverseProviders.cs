using System;
using System.Threading.Tasks;
using UnityEngine;
using ProjectSpark.GlobalServices.Identity;
#if UNITY_ANDROID && SPARK_UNIVERSE_FIRESTORE
using Firebase;
using Firebase.Auth;
using Firebase.Firestore;
using System.Collections.Generic;
#endif
#if UNITY_ANDROID && SPARK_UNIVERSE_PGS
using GooglePlayGames;
#endif
namespace ProjectSpark.GlobalServices.PlayerUniverse
{
    public sealed class UniverseCloudSnapshot
    {
        public long Revision {get; private set;}
        public string Envelope {get; private set;}
        public UniverseCloudSnapshot(long revision,string envelope) { Revision=revision; Envelope=envelope; }
    }
    // Explicit staging-only test document. No automatic upload, native save access, restore or guest migration.
    public sealed class SparkUniverseCloud
    {
        bool busy;
        public bool Busy => busy;
#if UNITY_ANDROID && SPARK_UNIVERSE_FIRESTORE
        static string Require(SparkUniverseSettings s)
        {
            if (!UniverseGate.Staging(s) || !s.allowStagingCloudSandbox || !UniverseGate.ServiceLive(ServiceId.CloudSave) || !UniverseGate.ServiceLive(ServiceId.Identity)) throw new InvalidOperationException("Staging sandbox disabled");
            var id = SparkIdentityManager.Instance;
            var auth = FirebaseAuth.DefaultInstance.CurrentUser;
            if (id == null || id.Busy || !id.CloudReady || auth == null || !UniverseRules.ValidOwner(auth.UserId) || id.CloudUid != auth.UserId || FirebaseApp.DefaultInstance.Options.ProjectId != s.expectedFirebaseProject) throw new InvalidOperationException("Authenticated staging identity required");
            return auth.UserId;
        }
        static DocumentReference Doc(string uid) => FirebaseFirestore.DefaultInstance.Collection("spark_v3_staging_saves").Document(uid);
        static UniverseCloudSnapshot Read(DocumentSnapshot snap, string uid)
        {
            if (!snap.Exists) return new UniverseCloudSnapshot(0,null);
            long revision = snap.GetValue<long>("revision"); string envelope = snap.GetValue<string>("envelope");
            if (revision <= 0 || snap.GetValue<string>("owner") != uid || snap.GetValue<long>("schema") != 1) throw new InvalidOperationException("Invalid remote metadata");
            UniverseRules.Decode(envelope,uid);
            return new UniverseCloudSnapshot(revision,envelope);
        }
#endif
        public async Task<UniverseCloudSnapshot> DownloadPreviewAsync(SparkUniverseSettings settings)
        {
            if (busy) throw new InvalidOperationException("Sync busy"); busy=true;
            try {
#if UNITY_ANDROID && SPARK_UNIVERSE_FIRESTORE
                string uid = Require(settings); var snap = await Doc(uid).GetSnapshotAsync(Source.Server);
                if (Require(settings) != uid) throw new InvalidOperationException("Account changed; discard result");
                return Read(snap,uid);
#else
                await Task.CompletedTask; throw new InvalidOperationException("Firestore staging adapter not compiled");
#endif
            } finally {busy=false;}
        }
        // Caller must explicitly review current remote revision; compare-and-swap prevents stale writes.
        // Only the isolated staging document is affected, not any native or production save.
        public async Task<long> UploadReviewedSandboxAsync(SparkUniverseSettings settings, UniverseProgress progress, long expectedRemoteRevision)
        {
            if (busy) throw new InvalidOperationException("Sync busy"); busy=true;
            try {
#if UNITY_ANDROID && SPARK_UNIVERSE_FIRESTORE
                string uid = Require(settings); if (progress == null || progress.owner != uid) throw new InvalidOperationException("Owner mismatch");
                string envelope = UniverseRules.Encode(progress); var doc = Doc(uid);
                long written = await FirebaseFirestore.DefaultInstance.RunTransactionAsync<long>(async tx => {
                    var old = Read(await tx.GetSnapshotAsync(doc),uid);
                    if (!UniverseRules.CanReplace(expectedRemoteRevision,old.Revision)) throw new InvalidOperationException("Remote revision conflict; review again");
                    long next = old.Revision+1;
                    tx.Set(doc,new Dictionary<string,object>{{"owner",uid},{"schema",1L},{"revision",next},{"envelope",envelope}});
                    return next;
                });
                if (Require(settings) != uid) throw new InvalidOperationException("Account changed after request; reconcile remote revision on next login");
                return written;
#else
                await Task.CompletedTask; throw new InvalidOperationException("Firestore staging adapter not compiled");
#endif
            } finally {busy=false;}
        }
    }
    public static class SparkUniversePlayGames
    {
        public static bool CanBrowse(SparkUniverseSettings s)
        {
#if UNITY_ANDROID && SPARK_UNIVERSE_PGS
            var identity = SparkIdentityManager.Instance;
            return UniverseGate.Staging(s) && s.allowStagingPlayGamesBrowse && UniverseGate.ServiceLive(ServiceId.PlayGames) && identity != null && !identity.Busy && identity.PlatformSignedIn && PlayGamesPlatform.Instance.IsAuthenticated();
#else
            return false;
#endif
        }
        public static bool ShowAchievements(SparkUniverseSettings s)
        {
#if UNITY_ANDROID && SPARK_UNIVERSE_PGS
            if(CanBrowse(s)){PlayGamesPlatform.Instance.ShowAchievementsUI();return true;}
#endif
            return false;
        }
        public static bool ShowLeaderboards(SparkUniverseSettings s)
        {
            if (ProjectSpark.AbsoluteV13.SparkV13RemoteClient.BlocksRanks) return false;
#if UNITY_ANDROID && SPARK_UNIVERSE_PGS
            if(CanBrowse(s)){PlayGamesPlatform.Instance.ShowLeaderboardUI();return true;}
#endif
            return false;
        }
        // Intentionally no unlock or score network submission until native evidence and account binding are verified.
    }
}
