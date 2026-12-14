using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using ProjectSpark.Gameplay;
using ProjectSpark.GlobalServices;
using ProjectSpark.GlobalServices.Advertising;
using ProjectSpark.GlobalServices.Identity;
using ProjectSpark.GlobalServices.NativeIdentity;
using ProjectSpark.AbsoluteV13;
using ProjectSpark.UIManagement;
using ProjectSpark.SparkV5.Pro;

namespace ProjectSpark.Bootstrap
{
    public sealed partial class Bootstrap
    {
        enum Page { Startup, Welcome, Loading, Home, Campaign, Profile, Awards, Settings, Privacy, Account, Confirm, Error, Lab }
        [SerializeField] Texture2D brand;
        static Bootstrap owner;
        Page page;
        SparkIdentityManager identity;
        SparkPlayGamesResourceMap resources;
        SparkUIManager panels;
        LevelGamePlayManager levels;
        SparkLevelProgression progress;
        SparkGameplayController input;
        SparkEngineeringControlHub engineering;
        GameObject temporaryInput;
        AsyncOperation loading;
        bool identityAllowed, refresh, ownsPause, registered;
        float previousScale, nextSignal;
        const string HubId = "spark.player.home";
        int completed, total, chapter;
        readonly List<int> campaign = new List<int>();
        readonly List<SparkChapterDefinition> chapters = new List<SparkChapterDefinition>();
        NetworkReachability network;
        bool Offline => Application.internetReachability == NetworkReachability.NotReachable;
        bool Maintenance => SparkV13RemoteClient.Active && SparkV13RemoteClient.Active.Maintenance;
        bool Working => (input && input.HasActiveInteraction) || (engineering && engineering.IsExecuting);
        public static bool PrivacyVisible => owner && owner.page == Page.Privacy && !owner.Working;
        // With both input backends enabled, the existing manager reads Escape first.
        // Consume it exactly once while this overlay owns the navigation stack.
        static int handledBack = -1;
        internal static bool HandleHubBack()
        {
            if (!owner) return false;
            if (owner.page==Page.Lab && (!owner.panels || owner.panels.IsModalOpen || owner.Working || owner.panels.FocusedId!="None"))
            { handledBack=Time.frameCount; return false; }
            handledBack=Time.frameCount;
            owner.Back();
            return true;
        }
        void StartPlayer()
        {
            if (owner && owner != this) { Destroy(gameObject); return; }
            owner = this;
            DontDestroyOnLoad(gameObject);
            if (!EventSystem.current)
                temporaryInput = new GameObject("Startup controls",typeof(EventSystem),typeof(InputSystemUIInputModule));
            CreateScreen();
#if UNITY_ANDROID && !UNITY_EDITOR
            if (SparkPrivacyConsent.Active) SparkPrivacyConsent.Active.Changed += ConsentChanged;
#endif
            StartCoroutine(Prepare());
        }

        IEnumerator Prepare()
        {
            Begin(Page.Startup);
            PresentIntro("Checking laboratory", 0);
            yield return null;
            if (SceneUtility.GetBuildIndexByScenePath(MainMenuPath) < 0)
            { Error("The laboratory is missing from this installation.", () => StartCoroutine(Prepare())); yield break; }
            PresentIntro("Opening local profile", .25f);
            yield return null;
            try
            {
                identity = SparkIdentityManager.GetOrCreate();
                identity.Changed -= RefreshSession;
                identity.Changed += RefreshSession;
                var config = Resources.Load<SparkIdentitySettings>("SparkIdentitySettings");
                var services = Resources.Load<SparkGlobalServicesSettings>("SparkGlobalServicesSettings");
                identityAllowed = config && services && SparkNativeIdentityPolicy.StagingAllowed(
                    !Application.isEditor && Application.platform == RuntimePlatform.Android && Debug.isDebugBuild,
                    SparkNativeIdentityPanel.AdapterCompiled, config.enableStagingAndroid,
                    services.environment == SparkEnvironment.Staging, services.ModeFor(ServiceId.Identity) == ServiceMode.Live,
                    Application.identifier, config.expectedPackage, config.expectedFirebaseProject);
                ApplyPreferences();
            }
            catch (Exception ex) { Debug.LogException(ex); Error("Could not open local storage. Check free space.", () => StartCoroutine(Prepare())); yield break; }
            PresentIntro("Checking achievement resources", .5f);
            yield return null;
            resources = SparkPlayGamesResourceMap.Load();
            PresentIntro("Local profile ready", 1);
            yield return new WaitForSecondsRealtime(.72f);
            Welcome();
        }

        void ConsentChanged() { if (page==Page.Privacy) Privacy(); }
        void RefreshSession() => refresh = true;
        void OnApplicationFocus(bool focused) { if (focused) refresh = true; }
        void OnApplicationPause(bool paused) { if (!paused) refresh = true; }
        void Update()
        {
            if (owner != this || !screen) return;
            if (screenSize.x != Screen.width || screenSize.y != Screen.height || safeArea != Screen.safeArea) Fit();
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame &&
                handledBack!=Time.frameCount && !SparkUIMonitorDashboard.IsConsoleVisible) Back();
            if (page == Page.Lab) return;
            if (Time.unscaledTime >= nextSignal)
            {
                nextSignal = Time.unscaledTime + 1;
                if (network != Application.internetReachability) { network = Application.internetReachability; UpdateSignal(); if (page==Page.Account) refresh=true; }
            }
            if (!refresh) return;
            refresh = false;
            if (page == Page.Welcome) Welcome();
            else if (page == Page.Account) Account();
            else if (page == Page.Profile) Profile();
            else if (page == Page.Home) Home();
        }
        void Back()
        {
            if (page == Page.Lab)
            {
                if (panels && !panels.IsModalOpen && !Working) OpenHub();
            }
            else if (page == Page.Home) ResumeLab();
            else if (page == Page.Confirm) cancel?.Invoke();
            else if (page == Page.Privacy || page == Page.Account || page == Page.Settings || page == Page.Campaign || page == Page.Profile || page == Page.Awards)
                Return();
        }
        void Return() { if (levels) Home(); else Welcome(); }
        void Enter()
        {
            if (loading != null || levels) return;
            if (Maintenance) { Error("The laboratory is undergoing maintenance.", Welcome); return; }
            Begin(Page.Loading);
            PresentIntro("Loading laboratory", 0);
            StartCoroutine(Load());
        }
        IEnumerator Load()
        {
            yield return null;
            try { loading = SceneManager.LoadSceneAsync(MainMenuPath, LoadSceneMode.Single); }
            catch (Exception ex) { Debug.LogException(ex); }
            if (loading == null) { Error("The laboratory could not be loaded.", Enter); yield break; }
            float start = Time.realtimeSinceStartup;
            // Scene activation is not cancellable. Keep one outstanding load and retire the boot input first.
            if (temporaryInput) temporaryInput.SetActive(false);
            while (!loading.isDone)
            {
                bar.anchorMax = new Vector2(loading.progress, 1);
                if (Time.realtimeSinceStartup-start > 45)
                    stage.text = "Still loading. If this persists, restart SPARK.";
                yield return null;
            }
            loading = null;
            if (temporaryInput) Destroy(temporaryInput);
            yield return null;
            yield return null;
            Bind();
        }

        void Bind()
        {
            levels = FindFirstObjectByType<LevelGamePlayManager>();
            panels = SparkUIManager.Instance;
            progress = levels ? levels.LevelProgression : null;
            if (!levels || !progress || !levels.Campaign || !panels || !EventSystem.current)
            { Error("The laboratory is still initializing. Check the session again.", Bind); return; }
            voice = FindFirstObjectByType<ProjectSpark.AI.SparkAIVoiceController>();
            if (voice)
            {
                originalVoice=voice.VoiceEnabled;
                voice.SetVoiceEnabled(PlayerPrefs.GetInt(Pref+"TutorialVoice",originalVoice?1:0)==1);
            }
            input = FindFirstObjectByType<SparkGameplayController>();
            engineering = FindFirstObjectByType<SparkEngineeringControlHub>();
            campaign.Clear(); chapters.Clear();
            foreach (var i in levels.GetCampaignLevelIndices())
            {
                var section = levels.Campaign.FindChapter(levels.GetLevel(i));
                if (!section) continue;
                if (!chapters.Contains(section)) chapters.Add(section);
                campaign.Add(i);
            }
            if (campaign.Count == 0) { Error("No playable chapters were found.", Bind); return; }
            progress.ProgressChanged -= RefreshSession;
            progress.ProgressChanged += RefreshSession;
            registered = panels.RegisterNative(HubId, "Player hub", SparkUILayer.Modal, "", true,
                visible => { if (visible) ShowHome(); else if (page != Page.Lab) Leave(); },
                () => ownsPause) != null;
            if (!registered) { Error("The player hub could not take input focus.", Bind); return; }
            OpenHub();
        }
        void OpenHub()
        {
            if (!panels || ownsPause) return;
            if (Working) { StartCoroutine(WaitForTool()); return; }
            panels.Open(HubId);
        }
        IEnumerator WaitForTool()
        {
            var label = launcher.GetComponentInChildren<TMP_Text>();
            label.text = "Busy";
            yield return new WaitForSecondsRealtime(1);
            if (label) label.text = "Hub";
        }
        void ShowHome()
        {
            if (!ownsPause) { previousScale = Time.timeScale; ownsPause = true; Time.timeScale = 0; }
            launcher.gameObject.SetActive(false);
            cover.gameObject.SetActive(true);
            Home();
        }
        void ReleasePause()
        {
            if (!ownsPause) return;
            ownsPause = false;
            if (Time.timeScale == 0) Time.timeScale = previousScale;
        }
        void Leave()
        {
            ReleasePause();
            page = Page.Lab;
            cover.gameObject.SetActive(false);
            launcher.gameObject.SetActive(true);
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        }
        bool Loaded(int index) => levels.ActiveLevelIndex==index && levels.LayoutLoader &&
            levels.LayoutLoader.HasActiveLayout && levels.LayoutLoader.ActiveLayout.LevelDefinition==levels.GetLevel(index);
        void ResumeLab()
        {
            if (Maintenance || !levels || !levels.ActiveLevel || !Loaded(levels.ActiveLevelIndex) || !CanPlay(levels.ActiveLevelIndex))
            { Error("Select an available level to enter the lab.", Campaign); return; }
            if (panels && registered) panels.Close(HubId);
        }
        bool CanPlay(int index) => !Maintenance && levels.CanStartLevel(index) && progress.CanPlayLevel(index);
        void Pick(int index)
        {
            if (!CanPlay(index) || Working) { Error("This level is unavailable. Finish any active operation first.", Campaign); return; }
            if (Loaded(index)) { ResumeLab(); return; }
            void Change()
            {
                if (!Working && CanPlay(index) && progress.StartLevel(index)) ResumeLab();
                else Error("Level unavailable. Your saved progress is unchanged.", Campaign);
            }
            if (levels.ActiveLevel && !levels.IsCompleted)
                Confirm("Change level?", "The current workbench will close. Unfinished edits may be lost.", "Change level", Change, Campaign);
            else Change();
        }
        void Native(string id)
        {
            if (!panels || !panels.Find(id) || (id == "shop" && SparkV13RemoteClient.BlocksStore)) { Home(); return; }
            ResumeLab();
            if (page == Page.Lab) panels.Open(id);
        }
        void OnDestroy()
        {
            if (owner != this) return;
            owner = null;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (SparkPrivacyConsent.Active) SparkPrivacyConsent.Active.Changed -= ConsentChanged;
#endif
            if (identity) identity.Changed -= RefreshSession;
            if (progress) progress.ProgressChanged -= RefreshSession;
            if (registered && panels) panels.Unregister(HubId);
            ReleasePause();
            if (shade) Destroy(shade);
        }
    }
}
