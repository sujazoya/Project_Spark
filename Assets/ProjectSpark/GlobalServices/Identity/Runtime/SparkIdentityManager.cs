using System;
using System.Threading.Tasks;
using UnityEngine;
namespace ProjectSpark.GlobalServices.Identity
{
    // Independent of V1's editor-only mock lifecycle. Never authorizes purchases or scores.
    public sealed class SparkIdentityManager : MonoBehaviour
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
        public event Action Changed;
        private ISparkIdentityProvider provider;
        private bool alive;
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
        public Task<bool> InitializeCloudAsync() => Run("Initialize staging identity", async () => {
            if (provider != null) return;
            var config = Resources.Load<SparkIdentitySettings>("SparkIdentitySettings");
            var core = Resources.Load<SparkGlobalServicesSettings>("SparkGlobalServicesSettings");
            if (config == null || core == null || !SparkIdentityRules.CanUseCloud(config.enableStagingAndroid, !Application.isEditor && Application.platform == RuntimePlatform.Android, core.environment == SparkEnvironment.Staging && core.ModeFor(ServiceId.Identity) == ServiceMode.Live, config.expectedPackage, Application.identifier, config.expectedFirebaseProject))
                throw new IdentityRejected("Staging identity disabled or application identity mismatch.");
#if UNITY_ANDROID && (SPARK_IDENTITY_FIREBASE || SPARK_IDENTITY_FIREBASE_PGS)
            var candidate = new SparkFirebasePlayGamesProvider(core.ModeFor(ServiceId.PlayGames) == ServiceMode.Live);
            try { await candidate.InitializeAsync(config.expectedFirebaseProject); } catch { candidate.Dispose(); throw; }
            if (!alive) { candidate.Dispose(); return; }
            provider = candidate;
            provider.SessionChanged += Publish;
#else
            await Task.CompletedTask;
            throw new IdentityRejected("Firebase Authentication adapter not compiled.");
#endif
        });
        private ISparkIdentityProvider RequireProvider() => provider ?? throw new IdentityRejected("Initialize staging identity first.");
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
            p.SignOut(); return Task.CompletedTask;
        });
        public void RefreshView() => Publish();
        private void OnApplicationFocus(bool focused) { if (focused) Publish(); }
        private void OnDestroy() { alive = false; if (Instance == this) { Instance = null; if (provider != null) { provider.SessionChanged -= Publish; provider.Dispose(); provider = null; } } }
    }
    internal sealed class IdentityRejected : Exception { public IdentityRejected(string safeMessage) : base(safeMessage) {} }
    internal interface ISparkIdentityProvider : IDisposable
    {
        event Action SessionChanged;
        string Uid { get; } bool Anonymous { get; } bool PlayGamesAvailable { get; } bool PlatformSignedIn { get; }
        Task InitializeAsync(string expectedProject); Task ConnectPlatformAsync(); Task CreateAnonymousAsync(); Task SignInAsync(); Task LinkAsync(string expectedUid); void SignOut();
    }
}
