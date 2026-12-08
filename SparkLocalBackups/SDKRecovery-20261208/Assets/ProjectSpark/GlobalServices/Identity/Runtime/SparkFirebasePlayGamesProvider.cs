#if UNITY_ANDROID && SPARK_IDENTITY_FIREBASE_PGS
using System;
using System.Threading.Tasks;
using System.Threading;
using Firebase;
using Firebase.Auth;
using GooglePlayGames;
using GooglePlayGames.BasicApi;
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
        public bool PlatformSignedIn => !disposed && PlayGamesPlatform.Instance.IsAuthenticated();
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
        public async Task ConnectPlatformAsync()
        {
            EnsureAlive(); if (PlatformSignedIn) return;
            var pending = new TaskCompletionSource<SignInStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
            PlayGamesPlatform.Instance.ManuallyAuthenticate(status => pending.TrySetResult(status));
            // No arbitrary timeout on sign-in operations: do not overlap SDK mutations.
            if (await pending.Task != SignInStatus.Success || !PlatformSignedIn) throw new IdentityRejected("Play Games authentication not completed.");
            EnsureAlive();
        }
        private async Task<Credential> CredentialAsync()
        {
            await ConnectPlatformAsync(); EnsureAlive();
            var pending = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            PlayGamesPlatform.Instance.RequestServerSideAccess(false, code => pending.TrySetResult(code));
            string code = await pending.Task; EnsureAlive();
            if (string.IsNullOrEmpty(code)) throw new IdentityRejected("Play Games authorization unavailable.");
            return PlayGamesAuthProvider.GetCredential(code);
        }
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
        public void Dispose() { disposed = true; if (auth != null) auth.StateChanged -= OnStateChanged; /* Do not dispose shared FirebaseAuth or sign out implicitly. */ }
    }
}
#endif
