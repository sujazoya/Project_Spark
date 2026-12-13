using System;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ProjectSpark.GlobalServices.Identity;

namespace ProjectSpark.GlobalServices.NativeIdentity
{
    // Optional native UI adapter. Existing SparkIdentityManager remains the sole session owner.
    // No auto cloud sign-in, native save transfer, token persistence or production authority.
    [DisallowMultipleComponent]
    public sealed class SparkNativeIdentityPanel : MonoBehaviour
    {
        [SerializeField] TMP_Text status;
        [SerializeField] Button initialize, connect, createGuest, signIn, linkGuest, signOut, confirm, cancel;
        [SerializeField] Button achievements, leaderboards, requestAccountDeletion;
        [SerializeField] Button deleteStagingAccount;
        [SerializeField] Button submitVerifiedPlayGames;
        [SerializeField] Button verifyStagingCircuit;
        [SerializeField] Gameplay.LevelGamePlayManager stagingLevelManager;
        [SerializeField] TMP_InputField signedPlayGamesEvidence;
        [SerializeField] Button verifiedLocalProgress;
        [SerializeField] NativeProgressionV103.SparkProgressionV103Observer progressionEvidence;
        [SerializeField] GameObject confirmationPanel;
        [SerializeField] TMP_Text confirmationText;
        SparkIdentityManager manager;
        SparkIdentitySettings settings;
        SparkGlobalServicesSettings core;
        AbsoluteV13.SparkV13RemoteClient remote;
        bool running, pending;
        IdentityAction pendingAction;
        string pendingUid = "", lastUid = "", result = "", localResult = "";
        bool pendingAnonymous, lastAnonymous;
        int observerEpoch;
        public int ObserverEpoch => observerEpoch;
        public bool HasManager => manager != null;
        public static bool AdapterCompiled {
            get {
#if UNITY_ANDROID && (SPARK_IDENTITY_FIREBASE || SPARK_IDENTITY_FIREBASE_PGS)
                return true;
#else
                return false;
#endif
            }
        }
        public static bool PlayAdapterCompiled {
            get {
#if UNITY_ANDROID && (SPARK_IDENTITY_FIREBASE_PGS || (SPARK_IDENTITY_FIREBASE && SPARK_IDENTITY_PLAY_GAMES))
                return true;
#else
                return false;
#endif
            }
        }
        bool Gate => settings && core && SparkNativeIdentityPolicy.StagingAllowed(!Application.isEditor && Application.platform == RuntimePlatform.Android && Debug.isDebugBuild, AdapterCompiled, settings.enableStagingAndroid, core.environment == SparkEnvironment.Staging, core.ModeFor(ServiceId.Identity) == ServiceMode.Live, Application.identifier, settings.expectedPackage, settings.expectedFirebaseProject);
        bool PlatformEnabled => PlayAdapterCompiled && core && core.ModeFor(ServiceId.PlayGames) == ServiceMode.Live;
        bool Signed => manager && !string.IsNullOrEmpty(manager.CloudUid);
        void OnEnable()
        {
            if (!Application.isPlaying) return;
            settings = Resources.Load<SparkIdentitySettings>("SparkIdentitySettings");
            core = Resources.Load<SparkGlobalServicesSettings>("SparkGlobalServicesSettings");
            manager = SparkIdentityManager.GetOrCreate();
            lastUid = manager.CloudUid; lastAnonymous = manager.IsAnonymous;
            manager.Changed += Changed;
            Wire(true); ClearPending(); Render();
        }
        void OnDisable()
        {
            if (manager) manager.Changed -= Changed;
            BindRemote(null);
            Wire(false); ClearPending();
        }
        void LateUpdate()
        {
            var current = AbsoluteV13.SparkV13RemoteClient.Active;
            if (ReferenceEquals(remote, current)) return;
            BindRemote(current);
            Render();
        }
        void BindRemote(AbsoluteV13.SparkV13RemoteClient current)
        {
            if (!ReferenceEquals(remote, null)) remote.Changed -= Render;
            remote = current;
            if (remote) remote.Changed += Render;
        }
        void Wire(bool add)
        {
            Bind(initialize, Initialize, add); Bind(connect, Connect, add); Bind(createGuest, CreateGuest, add); Bind(signIn, SignIn, add);
            Bind(linkGuest, Link, add); Bind(signOut, SignOut, add); Bind(confirm, Confirm, add); Bind(cancel, Cancel, add);
            Bind(achievements, BrowseAchievements, add); Bind(leaderboards, BrowseLeaderboards, add);
            Bind(requestAccountDeletion, OpenAccountDeletion, add);
            Bind(deleteStagingAccount, AskStagingDeletion, add);
            Bind(submitVerifiedPlayGames, SubmitVerifiedPlayGames, add);
            Bind(verifyStagingCircuit, VerifyStagingCircuit, add);
            Bind(verifiedLocalProgress, ReadVerifiedLocalProgress, add);
        }
        static void Bind(Button button, UnityEngine.Events.UnityAction handler, bool add) { if (!button) return; if (add) button.onClick.AddListener(handler); else button.onClick.RemoveListener(handler); }
        void Changed()
        {
            if (!manager) return;
            if (lastUid != manager.CloudUid || lastAnonymous != manager.IsAnonymous) { observerEpoch++; lastUid = manager.CloudUid; lastAnonymous = manager.IsAnonymous; localResult = ""; ClearPending(); }
            if (manager.CloudReady) localResult = "";
            Render();
        }
        bool Allowed(IdentityAction action, bool confirmed) => manager && SparkNativeIdentityPolicy.Allows(action, Gate, running || manager.Busy, manager.CloudReady, Signed, manager.IsAnonymous, PlatformEnabled && manager.PlayGamesAvailable, manager.PlatformSignedIn, confirmed);
        static void Enable(Button b, bool state) { if (b) b.interactable = state; }
        void Render()
        {
            if (!manager) return;
            if (status) status.text = "SPARK // ACCOUNT\n" + (Signed ? (manager.IsAnonymous ? "Cloud guest" : "Game account") : "Offline guest") + "\nPlay Games: " + (manager.PlatformSignedIn ? "Connected" : "Not connected") + "\n" + (Gate ? "Staging only" : "Cloud operations locked") + "\nPending achievements: " + manager.PendingPlayGamesCount + "\n" + manager.Status + (string.IsNullOrEmpty(result) ? "" : "\n" + result) + "\nNo automatic progress transfer";
            if (status && !string.IsNullOrEmpty(localResult)) status.text += "\n" + localResult;
            Enable(initialize,!pending && Allowed(IdentityAction.Initialize,false)); Enable(connect,!pending && Allowed(IdentityAction.ConnectPlatform,false)); Enable(createGuest,!pending && Allowed(IdentityAction.CreateGuest,false)); Enable(signIn,!pending && Allowed(IdentityAction.SignIn,false));
            bool confirmationReady = confirmationPanel && confirm && cancel && confirmationText && confirmationPanel != gameObject && confirmationPanel.transform.IsChildOf(transform);
            Enable(linkGuest,!pending && confirmationReady && Allowed(IdentityAction.LinkGuest,true)); Enable(signOut,!pending && confirmationReady && Allowed(manager.IsAnonymous ? IdentityAction.ConfirmGuestSignOut : IdentityAction.SignOut,true));
            Enable(confirm,pending && Allowed(pendingAction,true)); Enable(cancel,pending);
            bool canBrowse = Gate && !pending && !running && !manager.Busy;
            Enable(achievements, canBrowse && manager.CanBrowseAchievements);
            Enable(leaderboards, canBrowse && manager.CanBrowseLeaderboards);
            Enable(requestAccountDeletion, !pending && !running && !manager.Busy);
            if (deleteStagingAccount) deleteStagingAccount.gameObject.SetActive(manager.CanDeleteStagingAccount);
            Enable(deleteStagingAccount, Gate && confirmationReady && !pending && !running && !manager.Busy);
            if (signedPlayGamesEvidence) signedPlayGamesEvidence.gameObject.SetActive(manager.CanSubmitPlayGamesEvidence);
            if (submitVerifiedPlayGames) submitVerifiedPlayGames.gameObject.SetActive(manager.CanSubmitPlayGamesEvidence);
            Enable(submitVerifiedPlayGames, Gate && signedPlayGamesEvidence && !pending && !running && !manager.Busy);
            bool circuitAvailable = Gate && stagingLevelManager && manager.CanVerifyStagingCircuit;
            if (verifyStagingCircuit) verifyStagingCircuit.gameObject.SetActive(circuitAvailable);
            Enable(verifyStagingCircuit, circuitAvailable && !pending && !running && !manager.Busy);
            Enable(verifiedLocalProgress, !pending && !running && !manager.Busy && !manager.CloudReady);
        }
        public void Initialize() { if (!pending) _ = Execute(IdentityAction.Initialize,false); }
        public void Connect() { if (!pending) _ = Execute(IdentityAction.ConnectPlatform,false); }
        public void CreateGuest() { if (!pending) _ = Execute(IdentityAction.CreateGuest,false); }
        public void SignIn() { if (!pending) _ = Execute(IdentityAction.SignIn,false); }
        public void Link() { Ask(IdentityAction.LinkGuest); }
        public void SignOut() { if (manager) Ask(manager.IsAnonymous ? IdentityAction.ConfirmGuestSignOut : IdentityAction.SignOut); }
        void AskStagingDeletion() { if (manager && manager.CanDeleteStagingAccount) Ask(IdentityAction.DeleteStagingAccount); }
        async void SubmitVerifiedPlayGames()
        {
            if (!Gate || pending || running || !manager || !manager.CanSubmitPlayGamesEvidence || !signedPlayGamesEvidence) return;
            var evidence = signedPlayGamesEvidence.text;
            if (await manager.SubmitPlayGamesEvidenceAsync(evidence) && this && signedPlayGamesEvidence &&
                signedPlayGamesEvidence.text == evidence)
                signedPlayGamesEvidence.text = "";
        }
        void VerifyStagingCircuit()
        {
            if (Gate && !pending && !running && manager && manager.CanVerifyStagingCircuit && stagingLevelManager)
                _ = manager.VerifyStagingCircuitAsync(stagingLevelManager);
        }
        void BrowseAchievements() { if (Gate && !pending && !running && manager) _ = manager.BrowseAchievementsAsync(); }
        void BrowseLeaderboards() { if (Gate && !pending && !running && manager) _ = manager.BrowseLeaderboardsAsync(); }
        void OpenAccountDeletion()
        {
            if (!pending && !running && manager && !manager.Busy)
                Application.OpenURL(Advertising.SparkPrivacyConsent.AccountDeletionUrl);
        }
        void ReadVerifiedLocalProgress()
        {
            if (pending || running || !manager || manager.Busy || manager.CloudReady) return;
            var observer = progressionEvidence ? progressionEvidence :
                FindFirstObjectByType<NativeProgressionV103.SparkProgressionV103Observer>();
            try
            {
                var ledger = observer ? observer.ReadLocalLedger() : null;
                localResult = ledger == null ? "Verified local progress unavailable in this scene." :
                    "Verified local levels: " + ledger.records.Count +
                    " • Local achievements: " + NativeProgressionV103.ProgressionV103Rules.Achievements(ledger).Length;
            }
            catch (Exception) { localResult = "Verified local progress could not be read."; }
            Render();
        }
        void Ask(IdentityAction action)
        {
            if (pending || !Allowed(action,true) || !confirmationPanel || confirmationPanel == gameObject || !confirmationPanel.transform.IsChildOf(transform) || !confirmationText || !confirm || !cancel) return;
            pending = true; pendingAction = action; pendingUid = manager.CloudUid; pendingAnonymous = manager.IsAnonymous;
            confirmationText.text = action == IdentityAction.LinkGuest ? "Link this cloud guest to Play Games? Local progress will NOT be migrated. A conflicting account will not be selected automatically." : action == IdentityAction.ConfirmGuestSignOut ? "Sign out of this anonymous cloud account? You may permanently lose access to its cloud data. Local saves are not deleted." : "Sign out of the game account? Play Games platform sign-in may remain active. Local saves are not deleted.";
            if (action == IdentityAction.DeleteStagingAccount)
                confirmationText.text = "Permanently delete this staging account and its cloud saves? This also removes its staging notification enrollment. Local game saves stay on this device.";
            confirmationPanel.SetActive(true); Render();
        }
        public void Confirm()
        {
            if (!pending || !manager) return;
            var action = pendingAction;
            bool same = SparkNativeIdentityPolicy.SameAccount(pendingUid,manager.CloudUid) && pendingAnonymous == manager.IsAnonymous;
            ClearPending(); if (same) _ = Execute(action,true); else { result = "Session changed; confirmation canceled."; Render(); }
        }
        public void Cancel() { ClearPending(); Render(); }
        void ClearPending() { pending = false; pendingUid = ""; if (confirmationPanel && confirmationPanel != gameObject && confirmationPanel.transform.IsChildOf(transform)) confirmationPanel.SetActive(false); }
        async Task Execute(IdentityAction action, bool confirmed)
        {
            if (!isActiveAndEnabled || !Allowed(action,confirmed)) return;
            var owner = manager; string before = owner.CloudUid; running = true; result = ""; Render();
            try {
                bool ok;
                switch(action) {
                    case IdentityAction.Initialize: ok = await owner.InitializeCloudAsync(); break;
                    case IdentityAction.ConnectPlatform: ok = await owner.ConnectPlatformAsync(); break;
                    case IdentityAction.CreateGuest: ok = await owner.CreateCloudGuestAsync(); break;
                    case IdentityAction.SignIn: ok = await owner.SignInWithPlayGamesAsync(); break;
                    case IdentityAction.LinkGuest: ok = await owner.LinkCloudGuestAsync(); break;
                    case IdentityAction.SignOut: ok = await owner.SignOutAsync(false); break;
                    case IdentityAction.ConfirmGuestSignOut: ok = await owner.SignOutAsync(true); break;
                    case IdentityAction.DeleteStagingAccount: ok = await owner.DeleteStagingAccountAsync(before); break;
                    default: return;
                }
                if (!this || !owner || owner != manager) return;
                if (action == IdentityAction.LinkGuest && ok && (!SparkNativeIdentityPolicy.SameAccount(before,owner.CloudUid) || owner.IsAnonymous)) result = "Link state requires review. No progress transfer.";
                else result = ok ? "Operation completed; inspect session." : "Operation rejected or failed; no automatic retry.";
            } catch (Exception) { if (this) result = "Operation failed; inspect current session."; }
            finally { if (this) { running = false; if (isActiveAndEnabled) Render(); } }
        }
    }
}
