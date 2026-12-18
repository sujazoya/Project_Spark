#if UNITY_ANDROID && (SPARK_IDENTITY_FIREBASE || SPARK_IDENTITY_FIREBASE_PGS)
using System;
using System.Threading.Tasks;
using System.Threading;
using Firebase;
using Firebase.Auth;
using UnityEngine;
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
        private readonly bool productionLogin;
        private SynchronizationContext context;
        public event Action SessionChanged;
        public string Uid => auth?.CurrentUser?.UserId ?? "";
        public bool Anonymous => auth?.CurrentUser?.IsAnonymous ?? false;
#if SPARK_IDENTITY_PLAY_GAMES || SPARK_IDENTITY_FIREBASE_PGS
        private readonly bool allowPlayGames;
        private readonly bool canExchangeServerCode;
        private readonly TaskCompletionSource<bool> stopped = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private PlayGamesPlatform platform;
        public bool PlayGamesAvailable => !disposed && allowPlayGames;
        public bool PlatformSignedIn => PlayGamesAvailable && platform != null && platform.IsAuthenticated();
        public string PlatformPlayerId => PlatformSignedIn ? platform.GetUserId() : "";
#else
        public bool PlayGamesAvailable => false;
        public bool PlatformSignedIn => false;
        public string PlatformPlayerId => "";
#endif
        public SparkFirebasePlayGamesProvider(bool allowPlayGames, bool productionLogin = false)
        {
            this.productionLogin = productionLogin;
#if SPARK_IDENTITY_PLAY_GAMES || SPARK_IDENTITY_FIREBASE_PGS
            var settings = allowPlayGames ? PlayGamesSettings.LoadInstance() : null;
            canExchangeServerCode = settings && settings.AppId == SparkPlayGamesResourceMap.AppId &&
                SparkPlayGamesResourceMap.Load() != null &&
                (settings.WebClientId ?? "").StartsWith(settings.AppId + "-", StringComparison.Ordinal) &&
                settings.WebClientId.EndsWith(".apps.googleusercontent.com", StringComparison.Ordinal);
            if (productionLogin && canExchangeServerCode)
                canExchangeServerCode = SparkProductionLogin.MatchesApprovedWebClient(settings.WebClientId);
            this.allowPlayGames = canExchangeServerCode;
#endif
        }
        public async Task InitializeAsync(string expectedProject)
        {
            context = SynchronizationContext.Current;
            if (context == null) throw new IdentityRejected("Unity main-thread context required.");
            if (await FirebaseApp.CheckAndFixDependenciesAsync() != DependencyStatus.Available) throw new IdentityRejected("Firebase dependencies unavailable.");
            EnsureAlive();
            var app = FirebaseApp.DefaultInstance;
            bool registrationMatches = productionLogin
                ? SparkProductionLogin.AllowedNow() && SparkProductionLogin.MatchesRegistration(app.Options.ProjectId, app.Options.AppId)
                : app.Options.ProjectId == SparkIdentityRules.StagingProject && app.Options.AppId == SparkIdentityRules.StagingAppId;
            if (!string.Equals(app.Options.ProjectId, expectedProject, StringComparison.Ordinal) || !registrationMatches)
                throw new IdentityRejected("Firebase project or Android app registration does not match.");
            if (productionLogin && !PlayGamesAvailable)
                throw new IdentityRejected("The reviewed Play Games configuration is incomplete.");
            auth = FirebaseAuth.DefaultInstance;
            auth.StateChanged += OnStateChanged;
        }
        private void OnStateChanged(object sender, EventArgs e) { context.Post(_ => { if (!disposed) SessionChanged?.Invoke(); }, null); }
        private void EnsureAlive() { if (disposed) throw new IdentityRejected("Identity provider stopped."); }
        internal bool HasPlayGamesFirebaseSession
        {
            get
            {
#if SPARK_IDENTITY_PLAY_GAMES || SPARK_IDENTITY_FIREBASE_PGS
                var user = auth?.CurrentUser;
                if (user == null || user.IsAnonymous || user.ProviderData == null) return false;
                foreach (var info in user.ProviderData)
                    if (info != null && info.ProviderId == PlayGamesAuthProvider.ProviderId) return true;
#endif
                return false;
            }
        }
#if SPARK_IDENTITY_PLAY_GAMES || SPARK_IDENTITY_FIREBASE_PGS
        private async Task<T> WhileAlive<T>(Task<T> pending)
        {
            if (productionLogin)
            {
                using (var timeout = new CancellationTokenSource())
                {
                    var delay = Task.Delay(TimeSpan.FromSeconds(90), timeout.Token);
                    var completed = await Task.WhenAny(pending, stopped.Task, delay);
                    timeout.Cancel();
                    if (completed == delay)
                        throw new IdentityRejected("Play Games timed out. Retry when the connection is stable.");
                }
            }
            else await Task.WhenAny(pending, stopped.Task);
            EnsureAlive();
            return await pending;
        }
        public Task ObservePlatformAsync() => PlayGamesAvailable ? AuthenticatePlatformAsync(false) : Task.CompletedTask;
        public Task ConnectPlatformAsync() => AuthenticatePlatformAsync(true);
        async Task AuthenticatePlatformAsync(bool interactive)
        {
            EnsureAlive();
            if (!PlayGamesAvailable) throw new IdentityRejected("Play Games is disabled or its setup is incomplete.");
            platform ??= PlayGamesPlatform.Instance;
            if (PlatformSignedIn) return;
            var pending = new TaskCompletionSource<SignInStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
            void Completed(SignInStatus status) => pending.TrySetResult(status);
            if (interactive) platform.ManuallyAuthenticate(Completed);
            else platform.Authenticate(Completed);
            var result = await WhileAlive(pending.Task);
            SessionChanged?.Invoke();
            if (!interactive || result == SignInStatus.Success && PlatformSignedIn) return;
            if (result == SignInStatus.Canceled)
                throw new IdentityRejected("Play Games sign-in was canceled. Offline play is available.");
            throw new IdentityRejected("Play Games could not sign in. Check the connection and retry.");
        }
        public async Task BrowseProgressAsync(bool leaderboards)
        {
            EnsureAlive();
            if (!PlatformSignedIn) throw new IdentityRejected("Play Games disconnected.");
            var pending = new TaskCompletionSource<UIStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
            void Completed(UIStatus status) => pending.TrySetResult(status);
            if (leaderboards) platform.ShowLeaderboardUI(null, LeaderboardTimeSpan.AllTime, Completed);
            else platform.ShowAchievementsUI(Completed);
            var result = await WhileAlive(pending.Task);
            if (result != UIStatus.Valid && result != UIStatus.UserClosedUI)
                throw new IdentityRejected("Play Games could not open this screen. Check the staging setup and connection.");
        }
        public async Task SubmitProgressAsync(AbsoluteV13.SparkV13RemoteClient.PlayGamesEvidence evidence)
        {
            EnsureAlive();
            if (productionLogin) throw new IdentityRejected("Production score and achievement submission is not authorized.");
            bool SamePlayer() => PlatformSignedIn && !Anonymous && Uid == evidence.uid && platform.GetUserId() == evidence.playerId;
            if (!SamePlayer()) throw new IdentityRejected("Sign in with the Play Games account named by the signed evidence.");
            if (evidence.kind != "ACHIEVEMENT")
                throw new IdentityRejected("Leaderboard scoring is awaiting approval.");
            var pending = new UnlockConfirmation();
            using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
            using var games = new AndroidJavaClass("com.google.android.gms.games.PlayGames");
            using var client = games.CallStatic<AndroidJavaObject>("getAchievementsClient", activity);
            using var request = client.Call<AndroidJavaObject>("unlockImmediate", evidence.targetId);
            using var listener = request.Call<AndroidJavaObject>("addOnCompleteListener", pending);
            if (!await WhileAlive(pending.Result.Task) || !SamePlayer())
                throw new IdentityRejected("Play Games did not confirm submission. Reconnect and retry the same signed evidence.");
        }
        sealed class UnlockConfirmation : AndroidJavaProxy
        {
            internal readonly TaskCompletionSource<bool> Result =
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            internal UnlockConfirmation() : base("com.google.android.gms.tasks.OnCompleteListener") { }

            [UnityEngine.Scripting.Preserve]
            public void onComplete(AndroidJavaObject task)
            {
                try { Result.TrySetResult(task != null && task.Call<bool>("isSuccessful")); }
                catch (Exception) { Result.TrySetResult(false); }
                finally { task?.Dispose(); }
            }
        }
        public async Task<string> RequestAuthorityCodeAsync()
        {
            if (!canExchangeServerCode) throw new IdentityRejected("The reviewed Play Games web client is missing.");
            await ConnectPlatformAsync(); EnsureAlive();
            var initiatingPlayer = PlatformPlayerId;
            if (string.IsNullOrEmpty(initiatingPlayer)) throw new IdentityRejected("Play Games player identity is unavailable.");
            var pending = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            platform.RequestServerSideAccess(false, code => pending.TrySetResult(code));
            string code = await WhileAlive(pending.Task);
            if (string.IsNullOrEmpty(code) || initiatingPlayer != PlatformPlayerId)
                throw new IdentityRejected("Play Games authorization was interrupted. Confirm the current player and retry.");
            return code;
        }
        private async Task<Credential> CredentialAsync() => PlayGamesAuthProvider.GetCredential(await RequestAuthorityCodeAsync());
#else
        public Task ConnectPlatformAsync() => Task.FromException(new IdentityRejected("Play Games adapter not compiled."));
        public Task ObservePlatformAsync() => Task.CompletedTask;
        public Task<string> RequestAuthorityCodeAsync() => Task.FromException<string>(new IdentityRejected("Play Games adapter not compiled."));
        public Task BrowseProgressAsync(bool leaderboards) => Task.FromException(new IdentityRejected("Play Games adapter not compiled."));
        public Task SubmitProgressAsync(AbsoluteV13.SparkV13RemoteClient.PlayGamesEvidence evidence) => Task.FromException(new IdentityRejected("Play Games adapter not compiled."));
        private Task<Credential> CredentialAsync() => Task.FromException<Credential>(new IdentityRejected("Play Games adapter not compiled."));
#endif
        public async Task CreateAnonymousAsync() { EnsureAlive(); if (productionLogin) throw new IdentityRejected("Production cloud guests are not authorized."); if (!string.IsNullOrEmpty(Uid)) throw new IdentityRejected("Account already active."); await auth.SignInAnonymouslyAsync(); }
        public async Task SignInAsync()
        {
            var credential = await CredentialAsync(); EnsureAlive();
            if (!string.IsNullOrEmpty(Uid)) throw new IdentityRejected("Account already active.");
            await auth.SignInWithCredentialAsync(credential);
        }
        public async Task LinkAsync(string expectedUid)
        {
            if (productionLogin) throw new IdentityRejected("Production guest linking requires a separate data review.");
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
