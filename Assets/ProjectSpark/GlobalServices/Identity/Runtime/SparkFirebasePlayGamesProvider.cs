#if UNITY_ANDROID && (SPARK_IDENTITY_FIREBASE || SPARK_IDENTITY_FIREBASE_PGS)
using System;
using System.Threading.Tasks;
using System.Threading;
using Firebase;
using Firebase.Auth;
#if SPARK_IDENTITY_PLAY_GAMES || SPARK_IDENTITY_FIREBASE_PGS
using GooglePlayGames;
using GooglePlayGames.BasicApi;
#endif
namespace ProjectSpark.GlobalServices.Identity
{
    // Compile only after official SDK import and API compatibility review.
    internal sealed class SparkFirebasePlayGamesProvider : ISparkIdentityProvider
    {
        private FirebaseAuth auth;
        private volatile bool disposed;
        private SynchronizationContext context;
        public event Action SessionChanged;
        public string Uid => auth?.CurrentUser?.UserId ?? "";
        public bool Anonymous => auth?.CurrentUser?.IsAnonymous ?? false;
#if SPARK_IDENTITY_PLAY_GAMES || SPARK_IDENTITY_FIREBASE_PGS
        private readonly bool allowPlayGames;
        private readonly TaskCompletionSource<bool> stopped = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private PlayGamesPlatform platform;
        public bool PlayGamesAvailable => !disposed && allowPlayGames;
        public bool PlatformSignedIn => PlayGamesAvailable && platform != null && platform.IsAuthenticated();
#else
        public bool PlayGamesAvailable => false;
        public bool PlatformSignedIn => false;
#endif
        public SparkFirebasePlayGamesProvider(bool allowPlayGames)
        {
#if SPARK_IDENTITY_PLAY_GAMES || SPARK_IDENTITY_FIREBASE_PGS
            var settings = allowPlayGames ? PlayGamesSettings.LoadInstance() : null;
            this.allowPlayGames = settings && !string.IsNullOrWhiteSpace(settings.AppId) &&
                !string.IsNullOrWhiteSpace(settings.WebClientId);
#endif
        }
        public async Task InitializeAsync(string expectedProject)
        {
            context = SynchronizationContext.Current;
            if (context == null) throw new IdentityRejected("Unity main-thread context required.");
            if (await FirebaseApp.CheckAndFixDependenciesAsync() != DependencyStatus.Available) throw new IdentityRejected("Firebase dependencies unavailable.");
            EnsureAlive();
            var app = FirebaseApp.DefaultInstance;
            if (!string.Equals(app.Options.ProjectId, expectedProject, StringComparison.Ordinal)) throw new IdentityRejected("Firebase project mismatch.");
            auth = FirebaseAuth.DefaultInstance;
            auth.StateChanged += OnStateChanged;
        }
        private void OnStateChanged(object sender, EventArgs e) { context.Post(_ => { if (!disposed) SessionChanged?.Invoke(); }, null); }
        private void EnsureAlive() { if (disposed) throw new IdentityRejected("Identity provider stopped."); }
#if SPARK_IDENTITY_PLAY_GAMES || SPARK_IDENTITY_FIREBASE_PGS
        private async Task<T> WhileAlive<T>(Task<T> pending)
        {
            await Task.WhenAny(pending, stopped.Task);
            EnsureAlive();
            return await pending;
        }
        public async Task ConnectPlatformAsync()
        {
            EnsureAlive();
            if (!PlayGamesAvailable) throw new IdentityRejected("Play Games is disabled or its staging setup is incomplete.");
            platform ??= PlayGamesPlatform.Instance;
            if (PlatformSignedIn) return;
            var pending = new TaskCompletionSource<SignInStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
            platform.ManuallyAuthenticate(status => pending.TrySetResult(status));
            // No arbitrary timeout on sign-in operations: do not overlap SDK mutations.
            if (await WhileAlive(pending.Task) != SignInStatus.Success || !PlatformSignedIn) throw new IdentityRejected("Play Games authentication not completed.");
        }
        private async Task<Credential> CredentialAsync()
        {
            await ConnectPlatformAsync(); EnsureAlive();
            var pending = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            platform.RequestServerSideAccess(false, code => pending.TrySetResult(code));
            string code = await WhileAlive(pending.Task);
            if (string.IsNullOrEmpty(code)) throw new IdentityRejected("Play Games authorization unavailable.");
            return PlayGamesAuthProvider.GetCredential(code);
        }
#else
        public Task ConnectPlatformAsync() => Task.FromException(new IdentityRejected("Play Games adapter not compiled."));
        private Task<Credential> CredentialAsync() => Task.FromException<Credential>(new IdentityRejected("Play Games adapter not compiled."));
#endif
        public async Task CreateAnonymousAsync() { EnsureAlive(); if (!string.IsNullOrEmpty(Uid)) throw new IdentityRejected("Account already active."); await auth.SignInAnonymouslyAsync(); }
        public async Task SignInAsync()
        {
            var credential = await CredentialAsync(); EnsureAlive();
            if (!string.IsNullOrEmpty(Uid)) throw new IdentityRejected("Account already active.");
            await auth.SignInWithCredentialAsync(credential);
        }
        public async Task LinkAsync(string expectedUid)
        {
            var credential = await CredentialAsync(); EnsureAlive();
            var user = auth.CurrentUser;
            if (user == null || user.UserId != expectedUid || !user.IsAnonymous) throw new IdentityRejected("Cloud guest changed; link canceled.");
            // On conflict never sign into the other account automatically.
            await user.LinkWithCredentialAsync(credential);
        }
        public void SignOut() { EnsureAlive(); auth.SignOut(); }
        public void Dispose()
        {
            disposed = true;
#if SPARK_IDENTITY_PLAY_GAMES || SPARK_IDENTITY_FIREBASE_PGS
            stopped.TrySetResult(true);
#endif
            if (auth != null) auth.StateChanged -= OnStateChanged;
        }
    }
}
#endif
