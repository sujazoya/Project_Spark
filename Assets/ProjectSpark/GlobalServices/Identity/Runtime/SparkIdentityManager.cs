using System;
using System.Threading.Tasks;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V13_ACCOUNT_DELETION
using System.Text;
using Firebase;
using Firebase.AppCheck;
using Firebase.Auth;
using UnityEngine.Networking;
#endif
namespace ProjectSpark.GlobalServices.Identity
{
    // Independent of V1's editor-only mock lifecycle. Never authorizes purchases or scores.
    public sealed partial class SparkIdentityManager : MonoBehaviour
    {
        public static SparkIdentityManager Instance { get; private set; }
        public bool Busy { get; private set; }
        public string Status { get; private set; } = "Offline identity";
        public string LocalGuestId { get; private set; }
        public bool CloudReady => provider != null;
        public bool PlayGamesAvailable => provider?.PlayGamesAvailable ?? false;
        public string CloudUid => provider?.Uid ?? "";
        public bool IsAnonymous => provider?.Anonymous ?? false;
        public bool PlatformSignedIn => provider?.PlatformSignedIn ?? false;
        public bool CanDeleteStagingAccount
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V13_ACCOUNT_DELETION
                var settings = Resources.Load<SparkGlobalServicesSettings>("SparkGlobalServicesSettings");
                return Debug.isDebugBuild && Application.identifier == AbsoluteV13.SparkV13RemoteClient.StagingPackage &&
                    settings && settings.environment == SparkEnvironment.Staging && settings.ModeFor(ServiceId.Identity) == ServiceMode.Live &&
                    provider != null && !provider.Anonymous && !string.IsNullOrEmpty(provider.Uid);
#else
                return false;
#endif
            }
        }
        public bool CanBrowseAchievements => CanBrowsePlayGames(ServiceId.Achievements);
        public bool CanBrowseLeaderboards => CanBrowsePlayGames(ServiceId.Leaderboards);
        public event Action Changed;
        private ISparkIdentityProvider provider;
        private bool alive;
        private bool productionSession;
        private string productionUid = "";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { Instance = null; }
        // Explicit creation only. No SDK start or scene modification on import.
        public static SparkIdentityManager GetOrCreate()
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Play Mode required");
            if (Instance != null) return Instance;
            return new GameObject("Spark Identity Runtime").AddComponent<SparkIdentityManager>();
        }
        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this; alive = true; DontDestroyOnLoad(gameObject);
            // Isolated namespace. Not a credential; never used as a server identity.
            string key = "ProjectSpark.Identity.V2.LocalGuest." + (Application.isEditor ? "Editor" : "Player");
            LocalGuestId = PlayerPrefs.GetString(key, "");
            if (!SparkIdentityRules.ValidGuest(LocalGuestId)) { LocalGuestId = "local-" + Guid.NewGuid().ToString("N"); PlayerPrefs.SetString(key, LocalGuestId); PlayerPrefs.Save(); }
        }
        private void Publish()
        {
            if (!alive || Changed == null) return;
            foreach (Action listener in Changed.GetInvocationList()) try { listener(); } catch (Exception) { Debug.LogWarning("Spark identity listener failed"); }
        }
        private async Task<bool> Run(string operation, Func<Task> action)
        {
            if (!alive || Busy) return false;
            Busy = true; Status = operation; Publish();
            try { await action(); if (!alive) return false; Status = "Completed: " + operation; return true; }
            catch (IdentityRejected ex) { if (alive) Status = ex.Message; return false; }
            catch (Exception) { if (alive) Status = "Operation failed. Account not automatically switched; inspect current session."; return false; }
            finally { Busy = false; Publish(); }
        }
        public Task<bool> InitializeCloudAsync()
        {
            if (SparkProductionLogin.AllowedNow()) return SignInProductionAsync();
            return InitializeStagingAsync();
        }
        public Task<bool> SignInProductionAsync() => Run("Connect Google Play Games account", async () =>
        {
#if UNITY_ANDROID && !UNITY_EDITOR && !DEVELOPMENT_BUILD && SPARK_IDENTITY_PRODUCTION_LOGIN && (SPARK_IDENTITY_FIREBASE_PGS || (SPARK_IDENTITY_FIREBASE && SPARK_IDENTITY_PLAY_GAMES))
            if (!SparkProductionLogin.AllowedNow())
                throw new IdentityRejected("Production login is not approved.");
            if (provider != null)
            {
                if (productionSession && !string.IsNullOrEmpty(CloudUid)) return;
                throw new IdentityRejected("Another identity session is active.");
            }
            var candidate = new SparkFirebasePlayGamesProvider(true, true);
            try
            {
                await candidate.InitializeAsync(SparkProductionLogin.FirebaseProject);
                if (!alive || !SparkProductionLogin.AllowedNow())
                    throw new IdentityRejected("Account connection interrupted.");
                // Explicit button press, never startup or background sign-in.
                // A previously authenticated Firebase session is restored without replacing its account.
                if (string.IsNullOrEmpty(candidate.Uid)) await candidate.SignInAsync();
                if (!alive || !SparkProductionLogin.AllowedNow() || !candidate.HasPlayGamesFirebaseSession)
                    throw new IdentityRejected("No valid Play Games Firebase session. Contact support if another account is already present.");
                provider = candidate;
                productionSession = true;
                productionUid = candidate.Uid;
                provider.SessionChanged += OnProductionSessionChanged;
                candidate = null;
            }
            finally { candidate?.Dispose(); }
#else
            await Task.CompletedTask;
            throw new IdentityRejected("Production login adapter is unavailable in this build.");
#endif
        });

        private void OnProductionSessionChanged()
        {
            if (!alive || !productionSession) return;
            if (!SparkIdentityRules.SameAccount(productionUid, CloudUid))
            {
                ReleaseProductionProvider();
                Status = "Account session changed. Reconnect explicitly.";
            }
            Publish();
        }

        private void ReleaseProductionProvider()
        {
            if (!productionSession) return;
            var current = provider;
            provider = null;
            productionSession = false;
            productionUid = "";
            if (current != null)
            {
                current.SessionChanged -= OnProductionSessionChanged;
                current.Dispose();
            }
        }

        private Task<bool> InitializeStagingAsync() => Run("Initialize staging identity", async () => {
            if (provider != null) return;
            var config = Resources.Load<SparkIdentitySettings>("SparkIdentitySettings");
            var core = Resources.Load<SparkGlobalServicesSettings>("SparkGlobalServicesSettings");
            bool developmentAndroid = !Application.isEditor && Application.platform == RuntimePlatform.Android && Debug.isDebugBuild;
            if (config == null || core == null || !SparkIdentityRules.CanUseCloud(config.enableStagingAndroid, developmentAndroid,
                core.environment == SparkEnvironment.Staging && core.ModeFor(ServiceId.Identity) == ServiceMode.Live,
                config.expectedPackage, Application.identifier, config.expectedFirebaseProject))
                throw new IdentityRejected("Staging identity disabled or application identity mismatch.");
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && (SPARK_IDENTITY_FIREBASE || SPARK_IDENTITY_FIREBASE_PGS)
            if (core.ModeFor(ServiceId.Integrity) == ServiceMode.Live)
            {
#if SPARK_V105_ATTEST
                if (!GuardianV105.SparkGuardianV105.StagingProviderPrepared)
                    throw new IdentityRejected("The staging Play Integrity provider did not start.");
#else
                throw new IdentityRejected("The staging Play Integrity adapter is unavailable.");
#endif
            }
            var candidate = new SparkFirebasePlayGamesProvider(core.ModeFor(ServiceId.PlayGames) == ServiceMode.Live);
            try { await candidate.InitializeAsync(config.expectedFirebaseProject); } catch { candidate.Dispose(); throw; }
            if (!alive) { candidate.Dispose(); return; }
            provider = candidate;
            provider.SessionChanged += OnProviderSessionChanged;
            await provider.ObservePlatformAsync();
            OnProviderSessionChanged();
#else
            await Task.CompletedTask;
            throw new IdentityRejected("Firebase Authentication adapter not compiled.");
#endif
        });
        private ISparkIdentityProvider RequireProvider() => provider ?? throw new IdentityRejected("Connect account services first.");
        private bool CanBrowsePlayGames(ServiceId service)
        {
            if (!PlatformSignedIn || Application.identifier != AbsoluteV13.SparkV13RemoteClient.StagingPackage) return false;
            if (service == ServiceId.Leaderboards && AbsoluteV13.SparkV13RemoteClient.BlocksRanks) return false;
            var settings = Resources.Load<SparkGlobalServicesSettings>("SparkGlobalServicesSettings");
            return settings && settings.environment == SparkEnvironment.Staging &&
                settings.ModeFor(ServiceId.PlayGames) == ServiceMode.Live && settings.ModeFor(service) == ServiceMode.Live;
        }

        public Task<bool> BrowseAchievementsAsync() => BrowsePlayGamesAsync(ServiceId.Achievements, "View Play Games achievements");
        public Task<bool> BrowseLeaderboardsAsync() => BrowsePlayGamesAsync(ServiceId.Leaderboards, "View Play Games leaderboards");
        private Task<bool> BrowsePlayGamesAsync(ServiceId service, string title) => Run(title, () =>
        {
            if (!CanBrowsePlayGames(service)) throw new IdentityRejected("Connect the approved staging Play Games account first.");
            return RequireProvider().BrowseProgressAsync(service == ServiceId.Leaderboards);
        });

        public Task<bool> ConnectPlatformAsync() => Run("Connect Play Games", () => RequireProvider().ConnectPlatformAsync());
        public Task<bool> CreateCloudGuestAsync() => Run("Create cloud guest", async () => {
            var p = RequireProvider(); if (!SparkIdentityRules.CanSignIn(p.Uid)) throw new IdentityRejected("An account is already active."); await p.CreateAnonymousAsync();
        });
        public Task<bool> SignInWithPlayGamesAsync() => Run("Sign in with Play Games credential", async () => {
            var p = RequireProvider(); if (!SparkIdentityRules.CanSignIn(p.Uid)) throw new IdentityRejected("Sign out or explicitly link the active guest first."); await p.SignInAsync();
        });
        public Task<bool> LinkCloudGuestAsync() => Run("Link current cloud guest", async () => {
            var p = RequireProvider(); string before = p.Uid;
            if (!SparkIdentityRules.CanLink(before,p.Anonymous)) throw new IdentityRejected("Only an active anonymous cloud account can be linked.");
            await p.LinkAsync(before);
            if (!SparkIdentityRules.SameAccount(before,p.Uid)) throw new IdentityRejected("Account changed unexpectedly. Do not migrate data.");
        });
        public Task<bool> SignOutAsync(bool confirmAnonymousLoss) => Run("Sign out of game account", () => {
            var p = RequireProvider(); if (p.Anonymous && !confirmAnonymousLoss) throw new IdentityRejected("Link your guest first or explicitly confirm potential loss of access.");
            p.SignOut();
            ReleaseProductionProvider();
            return Task.CompletedTask;
        });
        public Task<bool> DeleteStagingAccountAsync(string confirmedUid) => Run("Delete staging account and cloud data", async () =>
        {
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V13_ACCOUNT_DELETION
            const string project = "project-spark-v13-staging";
            if (!CanDeleteStagingAccount || !SparkIdentityRules.SameAccount(confirmedUid,CloudUid) ||
                FirebaseApp.DefaultInstance.Options.ProjectId != project)
                throw new IdentityRejected("The confirmed staging account is unavailable.");
            var before = FirebaseAuth.DefaultInstance.CurrentUser;
            if (before == null || before.IsAnonymous || before.UserId != confirmedUid)
                throw new IdentityRejected("Account changed. Confirm deletion again.");
            var authToken = await before.TokenAsync(true);
            var appToken = await FirebaseAppCheck.DefaultInstance.GetAppCheckTokenAsync(false);
            if (!alive || !SparkIdentityRules.SameAccount(confirmedUid,CloudUid))
                throw new IdentityRejected("Account changed. Confirm deletion again.");
            using var request = new UnityWebRequest("https://us-central1-project-spark-v13-staging.cloudfunctions.net/deleteStagingAccount", "POST");
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes("{\"data\":{\"confirmation\":\"DELETE\"}}"));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.timeout = 65;
            request.redirectLimit = 0;
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Authorization", "Bearer " + authToken);
            request.SetRequestHeader("X-Firebase-AppCheck", appToken.Token);
            var operation = request.SendWebRequest();
            while (!operation.isDone && alive) await Task.Yield();
            if (!alive) return;
            if (request.result != UnityWebRequest.Result.Success || request.downloadedBytes > 8192)
                throw new IdentityRejected("Deletion is unconfirmed. Sign in again and retry, or open the deletion support page.");
            var receipt = JsonUtility.FromJson<DeletionReceipt>(request.downloadHandler.text);
            if (receipt?.result?.status != "DELETED") throw new IdentityRejected("Deletion receipt missing. Use the deletion support page.");
            SparkPlayGamesPending.ClearForDeletion(confirmedUid);
            if (SparkIdentityRules.SameAccount(confirmedUid,CloudUid)) provider.SignOut();
#else
            await Task.CompletedTask;
            throw new IdentityRejected("Staging account deletion is unavailable.");
#endif
        });
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V13_ACCOUNT_DELETION
        [Serializable] sealed class DeletionReceipt { public DeletionResult result; }
        [Serializable] sealed class DeletionResult { public string status; }
#endif
        public void RefreshView() => Publish();
        private void OnApplicationFocus(bool focused) { if (focused) { if (productionSession) OnProductionSessionChanged(); else OnProviderSessionChanged(); } }
        private void OnDestroy() { alive = false; if (Instance == this) { Instance = null; ReleaseProductionProvider(); if (provider != null) { provider.SessionChanged -= OnProviderSessionChanged; provider.Dispose(); provider = null; } } }
    }
    internal sealed class IdentityRejected : Exception { public IdentityRejected(string safeMessage) : base(safeMessage) {} }
    internal interface ISparkIdentityProvider : IDisposable
    {
        event Action SessionChanged;
        string Uid { get; } string PlatformPlayerId { get; } bool Anonymous { get; } bool PlayGamesAvailable { get; } bool PlatformSignedIn { get; }
        Task InitializeAsync(string expectedProject); Task ConnectPlatformAsync(); Task CreateAnonymousAsync(); Task SignInAsync(); Task LinkAsync(string expectedUid); void SignOut();
        Task ObservePlatformAsync();
        Task BrowseProgressAsync(bool leaderboards);
        Task SubmitProgressAsync(AbsoluteV13.SparkV13RemoteClient.PlayGamesEvidence evidence);
    }
}
