#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V13_PLAY_GAMES_SUBMISSIONS && SPARK_V13_PLAY_GAMES_AUTHORITY && (SPARK_IDENTITY_FIREBASE_PGS || (SPARK_IDENTITY_FIREBASE && SPARK_IDENTITY_PLAY_GAMES))
#define SPARK_STAGING_GAMEPLAY_AUTHORITY
#endif
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using ProjectSpark.Circuit;
using ProjectSpark.Gameplay;
using UnityEngine;
using ProjectSpark.AbsoluteV13;
#if SPARK_STAGING_GAMEPLAY_AUTHORITY
using System.Text;
using Firebase;
using Firebase.AppCheck;
using Firebase.Auth;
using UnityEngine.Networking;
#endif

namespace ProjectSpark.GlobalServices.Identity
{
    public sealed partial class SparkIdentityManager
    {
        public static bool TryCaptureLevelOneReplay(LevelGamePlayManager manager, out JArray actions)
        {
            actions = null;
            if (!manager || !manager.ActiveLevel || manager.ActiveLevel.LevelId != "LEVEL_01" ||
                !manager.IsCompleted || !manager.HasCurrentElectricalEvaluation || manager.SatisfiedTargetCount != 1 ||
                manager.ActiveTargetCount != 1 || manager.SourceShorted || manager.TargetShorted || manager.WrongConnection ||
                manager.Overloaded || !manager.SceneBindings || !manager.CircuitSystem ||
                !manager.SceneBindings.TryGetComponent("PowerSupply_01", out var component) ||
                !(component is SparkPowerSupply supply) || !supply.IsOutputActive)
                return false;

            var connections = new List<SparkCircuitConnection>(3);
            if (manager.CircuitSystem.CopyConnections(connections) != 3) return false;
            var captured = new JArray();
            foreach (var wire in connections)
            {
                if (wire.Kind != SparkConnectionKind.Wire ||
                    !manager.SceneBindings.TryGetTerminalId(wire.A, out string from) ||
                    !manager.SceneBindings.TryGetTerminalId(wire.B, out string to)) return false;
                captured.Add(new JObject { ["op"] = "connect", ["from"] = from, ["to"] = to });
            }
            captured.Add(new JObject { ["op"] = "energize" });
            actions = captured;
            return true;
        }

        public bool CanVerifyStagingCircuit
        {
            get
            {
#if SPARK_STAGING_GAMEPLAY_AUTHORITY
                var source = SparkV13RemoteClient.Active;
                return CanSubmitPlayGamesEvidence && CurrentFeed(source) && source.HasPlayGamesAuthorityPin;
#else
                return false;
#endif
            }
        }

        public int PendingPlayGamesCount
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V13_PLAY_GAMES_SUBMISSIONS
                return queue != null && !string.IsNullOrEmpty(CloudUid) && queueOwner == CloudUid ? queue.Count : 0;
#else
                return 0;
#endif
            }
        }

        public bool CanSubmitPlayGamesEvidence
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V13_PLAY_GAMES_SUBMISSIONS
                return Debug.isDebugBuild && Application.identifier == SparkV13RemoteClient.StagingPackage &&
                    CloudReady && !IsAnonymous && !string.IsNullOrEmpty(CloudUid) &&
                    SparkPlayGamesResourceMap.Load() != null && CanBrowseAchievements;
#else
                return false;
#endif
            }
        }

        private void OnProviderSessionChanged()
        {
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V13_PLAY_GAMES_SUBMISSIONS
            if (alive && !IsAnonymous && !string.IsNullOrEmpty(CloudUid))
                SchedulePlayGames(GetQueue(CloudUid));
            else
            {
                CancelInvoke(nameof(DrainPlayGames));
                queueOwner = null;
                queue = null;
            }
#endif
            Publish();
        }

#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V13_PLAY_GAMES_SUBMISSIONS
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartApprovedStagingIdentity()
        {
            if (Application.identifier != SparkV13RemoteClient.StagingPackage || !Debug.isDebugBuild) return;
            var config = Resources.Load<SparkIdentitySettings>("SparkIdentitySettings");
            var core = Resources.Load<SparkGlobalServicesSettings>("SparkGlobalServicesSettings");
            if (config && config.enableStagingAndroid && config.expectedPackage == Application.identifier &&
                config.expectedFirebaseProject == "project-spark-v13-staging" && core &&
                core.environment == SparkEnvironment.Staging && core.ModeFor(ServiceId.Identity) == ServiceMode.Live)
                _ = GetOrCreate().InitializeCloudAsync();
        }

        SparkPlayGamesPending queue;
        string queueOwner;

        SparkPlayGamesPending GetQueue(string uid)
        {
            if (queue == null || queueOwner != uid)
            {
                queue = new SparkPlayGamesPending(uid);
                queueOwner = uid;
            }
            return queue;
        }

        static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        static bool CurrentFeed(SparkV13RemoteClient source) =>
            source && source.StagingAllowed && source.CurrentPolicy != null &&
            source.CurrentPolicy.expiresUtc > Now && !source.Maintenance;

        SparkV13RemoteClient.PlayGamesEvidence ValidatePlayGames(string envelope, SparkV13RemoteClient source)
        {
            SparkV13RemoteClient.PlayGamesEvidence evidence;
            try { evidence = source.VerifyPlayGamesEvidence(envelope); }
            catch (Exception) { throw new IdentityRejected("The signed gameplay receipt is invalid or expired."); }
            if (evidence.kind != "ACHIEVEMENT")
                throw new IdentityRejected("Leaderboard score authority is awaiting approval.");
            if (evidence.uid != CloudUid || !SparkPlayGamesResourceMap.Load().IsAchievementTarget(evidence.targetId))
                throw new IdentityRejected("This achievement is outside the signed-in account or verified resource map.");
            return evidence;
        }

        void SchedulePlayGames(SparkPlayGamesPending pending)
        {
            if (pending.Count > 0 && !IsInvoking(nameof(DrainPlayGames)))
                Invoke(nameof(DrainPlayGames), 8f);
        }

        async void DrainPlayGames()
        {
            if (!alive || string.IsNullOrEmpty(CloudUid) || IsAnonymous) return;
            var pending = GetQueue(CloudUid);
            var entry = pending.Next(Now);
            var source = SparkV13RemoteClient.Active;
            if (entry != null && !Busy && CanSubmitPlayGamesEvidence && CurrentFeed(source) &&
                Application.internetReachability != NetworkReachability.NotReachable)
            {
                await Run("Sync approved Play Games achievement", async () =>
                {
                    SparkV13RemoteClient.PlayGamesEvidence evidence;
                    try
                    {
                        evidence = ValidatePlayGames(entry.envelope, source);
                        if (evidence.id != entry.id) throw new IdentityRejected("Pending receipt identity mismatch.");
                    }
                    catch (IdentityRejected) { pending.Remove(entry); throw; }
                    if (RequireProvider().PlatformPlayerId != evidence.playerId)
                    {
                        pending.Retry(entry, Now);
                        throw new IdentityRejected("Switch back to the connected Play Games account to sync this receipt.");
                    }
                    try
                    {
                        if (!pending.HasConfirmation(entry.id, evidence.targetId, evidence.playerId))
                            await RequireProvider().SubmitProgressAsync(evidence);
                        if (alive && CloudUid == evidence.uid) pending.Confirm(entry, evidence.targetId, evidence.playerId);
                    }
                    catch (Exception)
                    {
                        pending.Retry(entry, Now);
                        throw new IdentityRejected("Google has not confirmed the achievement. Kept for retry.");
                    }
                });
            }
            if (alive && pending == queue) SchedulePlayGames(pending);
        }
#endif

#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V13_PLAY_GAMES_SUBMISSIONS
        void QueueAchievementReceipt(string envelope, string requestedTarget = null)
        {
            if (!CanSubmitPlayGamesEvidence) throw new IdentityRejected("Approved staging Play Games sign-in is required.");
            var source = SparkV13RemoteClient.Active;
            if (!CurrentFeed(source)) throw new IdentityRejected("A current signed staging policy is required.");
            var evidence = ValidatePlayGames(envelope, source);
            if (requestedTarget != null && evidence.targetId != requestedTarget)
                throw new IdentityRejected("The receipt did not match the requested achievement.");
            if (RequireProvider().PlatformPlayerId != evidence.playerId)
                throw new IdentityRejected("The receipt belongs to a different Play Games account.");
            var pending = GetQueue(evidence.uid);
            if (pending.NeedsRecovery)
            {
                pending.Recover();
                queue = null;
                pending = GetQueue(evidence.uid);
            }
            if (!pending.HasConfirmation(evidence.id, evidence.targetId, evidence.playerId))
                pending.Enqueue(evidence.id, envelope);
            SchedulePlayGames(pending);
        }
#endif

        public Task<bool> SubmitPlayGamesEvidenceAsync(string envelope) => Run("Queue signed Play Games achievement", async () =>
        {
            await Task.CompletedTask;
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V13_PLAY_GAMES_SUBMISSIONS
            QueueAchievementReceipt(envelope);
#else
            throw new IdentityRejected("Signed Play Games submissions are unavailable.");
#endif
        });

        public Task<bool> VerifyStagingCircuitAsync(LevelGamePlayManager levelManager) => Run("Verify staging circuit", async () =>
        {
#if SPARK_STAGING_GAMEPLAY_AUTHORITY
            const string project = "project-spark-v13-staging";
            const string key = "level_001";
            var source = SparkV13RemoteClient.Active;
            if (!CanVerifyStagingCircuit || FirebaseApp.DefaultInstance.Options.ProjectId != project ||
                !SparkPlayGamesResourceMap.Load().TryGetAchievement(key, out var requestedTarget))
                throw new IdentityRejected("Trusted staging verification is unavailable for this achievement.");
            if (!TryCaptureLevelOneReplay(levelManager, out JArray actions))
                throw new IdentityRejected("Complete the native Level 1 starter circuit first.");
            var circuit = levelManager.CircuitSystem;
            int topology = circuit.TopologyVersion;
            int solve = levelManager.LastEvaluatedSolveRevision;
            var user = FirebaseAuth.DefaultInstance.CurrentUser;
            string owner = CloudUid;
            string player = RequireProvider().PlatformPlayerId;
            if (user == null || user.IsAnonymous || user.UserId != owner || string.IsNullOrEmpty(player))
                throw new IdentityRejected("The signed-in Play Games account changed.");
            string authToken = await user.TokenAsync(false);
            var appToken = await FirebaseAppCheck.DefaultInstance.GetAppCheckTokenAsync(false);
            void CheckContext()
            {
                if (!alive || owner != CloudUid || player != RequireProvider().PlatformPlayerId ||
                    source != SparkV13RemoteClient.Active || !CurrentFeed(source) || !levelManager ||
                    levelManager.CircuitSystem != circuit || !circuit || circuit.TopologyVersion != topology ||
                    levelManager.LastEvaluatedSolveRevision != solve || !levelManager.HasCurrentElectricalEvaluation)
                    throw new IdentityRejected("The account, staging policy or native circuit changed. Verify again.");
            }

            CheckContext();
            if (!(RequireProvider() is SparkFirebasePlayGamesProvider playGames))
                throw new IdentityRejected("Play Games authority is unavailable for this provider.");
            string code = await playGames.RequestAuthorityCodeAsync();
            var binding = await CallPlayGamesAuthority("bindStagingPlayGamesPlayer", new JObject
                { ["code"] = code }, authToken, appToken.Token, CheckContext);
            if ((string)binding["status"] != "BOUND" || (string)binding["playerId"] != player)
                throw new IdentityRejected("Google Play Games did not verify the signed-in player.");

            var target = new JObject { ["resourceKey"] = key };
            var ticket = await CallPlayGamesAuthority("recordStagingPlayGamesReplay", target, authToken, appToken.Token, CheckContext);
            string attempt = (string)ticket["attemptId"];
            if ((string)ticket["status"] != "STARTED" || (string)ticket["resource"] != key || string.IsNullOrEmpty(attempt))
                throw new IdentityRejected("The staging evaluator did not start a Level 1 replay.");
            var result = await CallPlayGamesAuthority("recordStagingPlayGamesReplay", new JObject
                { ["attemptId"] = attempt, ["actions"] = actions }, authToken, appToken.Token, CheckContext);
            if ((string)result["status"] != "VERIFIED") throw new IdentityRejected("The evaluator did not verify this circuit.");
            var receipt = await CallPlayGamesAuthority("getStagingPlayGamesReceipt", target, authToken, appToken.Token, CheckContext);
            QueueAchievementReceipt(receipt.ToString(Newtonsoft.Json.Formatting.None), requestedTarget);
#else
            await Task.CompletedTask;
            throw new IdentityRejected("Trusted staging verification is unavailable.");
#endif
        });

#if SPARK_STAGING_GAMEPLAY_AUTHORITY
        async Task<JObject> CallPlayGamesAuthority(string route, JObject data, string authToken, string appToken, Action checkContext)
        {
            checkContext();
            using var request = new UnityWebRequest("https://us-central1-project-spark-v13-staging.cloudfunctions.net/" + route, "POST");
            var body = new JObject { ["data"] = data };
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body.ToString(Newtonsoft.Json.Formatting.None)));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.timeout = 20;
            request.redirectLimit = 0;
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Authorization", "Bearer " + authToken);
            request.SetRequestHeader("X-Firebase-AppCheck", appToken);
            var operation = request.SendWebRequest();
            while (!operation.isDone && alive && request.downloadedBytes <= 8192) await Task.Yield();
            checkContext();
            if (request.result != UnityWebRequest.Result.Success || request.downloadedBytes > 8192)
                throw new IdentityRejected("Staging verification failed. Check sign-in and evaluator approval.");
            return JObject.Parse(request.downloadHandler.text)["result"] as JObject ??
                throw new IdentityRejected("Invalid authority reply.");
        }
#endif
    }
}
