using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System;
using System.Threading.Tasks;
namespace ProjectSpark.GlobalServices.Identity
{
    // Optional native uGUI binding. Place on an account panel, assign existing buttons and TMP label.
    public sealed class SparkIdentityPanel : MonoBehaviour
    {
        [SerializeField] private TMP_Text status;
        [SerializeField] private Button initialize, platform, cloudGuest, signIn, linkGuest, signOut;
        // Assign this only to a separate button behind a confirmation dialog about anonymous-account loss.
        [SerializeField] private Button confirmedAnonymousSignOut;
        private SparkIdentityManager manager;
        private void OnEnable()
        {
            if (!Application.isPlaying) return;
            manager = SparkIdentityManager.GetOrCreate(); manager.Changed += Render;
            if (initialize) initialize.onClick.AddListener(Initialize);
            if (platform) platform.onClick.AddListener(Connect);
            if (cloudGuest) cloudGuest.onClick.AddListener(CreateGuest);
            if (signIn) signIn.onClick.AddListener(SignIn);
            if (linkGuest) linkGuest.onClick.AddListener(Link);
            if (signOut) signOut.onClick.AddListener(SignOut);
            if (confirmedAnonymousSignOut) confirmedAnonymousSignOut.onClick.AddListener(ConfirmAnonymousSignOut);
            Render();
        }
        private void OnDisable()
        {
            if (manager) manager.Changed -= Render;
            if (initialize) initialize.onClick.RemoveListener(Initialize);
            if (platform) platform.onClick.RemoveListener(Connect);
            if (cloudGuest) cloudGuest.onClick.RemoveListener(CreateGuest);
            if (signIn) signIn.onClick.RemoveListener(SignIn);
            if (linkGuest) linkGuest.onClick.RemoveListener(Link);
            if (signOut) signOut.onClick.RemoveListener(SignOut);
            if (confirmedAnonymousSignOut) confirmedAnonymousSignOut.onClick.RemoveListener(ConfirmAnonymousSignOut);
        }
        private async void Execute(Func<Task<bool>> operation) { try { await operation(); } catch (Exception) { Debug.LogWarning("Spark account UI operation failed"); } if (this && isActiveAndEnabled) Render(); }
        public void Initialize() => Execute(manager.InitializeCloudAsync);
        public void Connect() => Execute(manager.ConnectPlatformAsync);
        public void CreateGuest() => Execute(manager.CreateCloudGuestAsync);
        public void SignIn() => Execute(manager.SignInWithPlayGamesAsync);
        public void Link() => Execute(manager.LinkCloudGuestAsync);
        public void SignOut() => Execute(() => manager.SignOutAsync(false));
        public void ConfirmAnonymousSignOut() => Execute(() => manager.SignOutAsync(true));
        private static void Enable(Button button, bool value) { if (button) button.interactable = value; }
        public void Render()
        {
            if (!manager) return;
            bool idle = !manager.Busy, cloud = manager.CloudReady, signed = !string.IsNullOrEmpty(manager.CloudUid), anon = manager.IsAnonymous;
            if (status) status.text = "SPARK IDENTITY\n" + (signed ? (anon ? "Cloud guest" : "Cloud account") : "Offline guest") + "\nPlay Games: " + (manager.PlatformSignedIn ? "Connected" : "Not connected") + "\n" + manager.Status;
            bool playGames = manager.PlayGamesAvailable;
            Enable(initialize,idle && !cloud); Enable(platform,idle && playGames && !manager.PlatformSignedIn);
            Enable(cloudGuest,idle && cloud && !signed); Enable(signIn,idle && playGames && !signed); Enable(linkGuest,idle && playGames && signed && anon);
            Enable(signOut,idle && cloud && signed && !anon); Enable(confirmedAnonymousSignOut,idle && cloud && signed && anon);
        }
    }
}
