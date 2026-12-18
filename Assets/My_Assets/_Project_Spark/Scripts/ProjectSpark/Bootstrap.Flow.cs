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
        enum Navigation { Preparing, Welcome, Loading, Binding, Hub, Playing, Failed }
        Navigation navigation;
        double bootStarted, loadStarted;
        bool returning, switchingLevel;
        double returnStarted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetNavigation()
        {
            owner = null;
            handledBack = -1;
        }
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
        // The UI manager owns Back once the laboratory is bound.
        // Consume it exactly once while this overlay owns the navigation stack.
        static int handledBack = -1;
        internal static void ConsumeBack() => handledBack = Time.frameCount;
        internal static bool HandleHubBack()
        {
            if (ProjectSpark.CircuitGate.SparkCircuitGate.IsBlockingGameplayInput) return true;
            if (handledBack == Time.frameCount) return true;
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
            bootStarted = Time.realtimeSinceStartupAsDouble;
            SparkLoadTrace.Write("BOOTSTRAP_STARTED", bootStarted);
            SceneManager.sceneLoaded += SceneActivated;
            DontDestroyOnLoad(gameObject);
            if (!EventSystem.current)
                temporaryInput = new GameObject("Startup controls",typeof(EventSystem),typeof(InputSystemUIInputModule));
            CreateScreen();
            Application.lowMemory+=AcademyLowMemory;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (SparkPrivacyConsent.Active) SparkPrivacyConsent.Active.Changed += ConsentChanged;
#endif
            StartCoroutine(Prepare());
        }

        IEnumerator Prepare()
        {
            navigation = Navigation.Preparing;
            Begin(Page.Startup);
            PresentIntro("Checking laboratory", 0);
            yield return null;
            if (SceneUtility.GetBuildIndexByScenePath(MainMenuPath) < 0)
            { Fail("scene_not_in_build", "MainMenu is missing from this installation.", RetryPreparation); yield break; }
            PresentIntro("Opening local profile", .25f);
            yield return null;
            try
            {
                identity = SparkIdentityManager.GetOrCreate();
                if (!identity || !SparkIdentityRules.ValidGuest(identity.LocalGuestId))
                    throw new InvalidOperationException("Local identity unavailable.");
                identity.Changed -= RefreshSession;
                identity.Changed += RefreshSession;
                var config = Resources.Load<SparkIdentitySettings>("SparkIdentitySettings");
                var services = Resources.Load<SparkGlobalServicesSettings>("SparkGlobalServicesSettings");
                identityAllowed = SparkProductionLogin.Allowed(config, services) ||
                    (config && services && SparkNativeIdentityPolicy.StagingAllowed(
                    !Application.isEditor && Application.platform == RuntimePlatform.Android && Debug.isDebugBuild,
                    SparkNativeIdentityPanel.AdapterCompiled, config.enableStagingAndroid,
                    services.environment == SparkEnvironment.Staging, services.ModeFor(ServiceId.Identity) == ServiceMode.Live,
                    Application.identifier, config.expectedPackage, config.expectedFirebaseProject));
                ApplyPreferences();
            }
            catch (Exception ex)
            {
                Fail("local_profile_" + ex.GetType().Name, "Could not open local storage. Check free space.", RetryPreparation);
                yield break;
            }
            // Local play requires a valid device profile. Cloud identity and achievement
            // metadata are optional and never gate the offline campaign.
            SparkLoadTrace.Write("SERVICES_INITIALIZED", bootStarted, -1, "local_profile");
            PresentIntro("Checking achievement resources", .5f);
            yield return null;
            try { resources = SparkPlayGamesResourceMap.Load(); }
            catch (Exception ex)
            {
                resources = null;
                Debug.LogWarning("[SparkLoad] Optional achievement map unavailable: " + ex.GetType().Name);
            }
            PresentIntro("Local profile ready", 1);
            yield return new WaitForSecondsRealtime(.72f);
            navigation = Navigation.Welcome;
            Welcome();
        }

        void RetryPreparation()
        {
            if (navigation == Navigation.Failed) StartCoroutine(Prepare());
        }

        void ConsentChanged() { if (page==Page.Privacy) Privacy(); }
        void RefreshSession() => refresh = true;
        void OnApplicationFocus(bool focused) { if (focused) refresh = true; }
        void OnApplicationPause(bool paused) { if (!paused) refresh = true; }
        void Update()
        {
            if (owner != this || !screen) return;
            if (screenSize.x != Screen.width || screenSize.y != Screen.height || safeArea != Screen.safeArea) Fit();
            if (!panels && !SparkUIMonitorDashboard.IsConsoleVisible &&
                SparkBenchPointer.BackPressed) HandleHubBack();
            AcademyTick();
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
            else if (page == Page.Campaign) AcademyRefreshState();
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
        void Enter() => GateEnter();
        void EnterNative()
        {
            if (navigation != Navigation.Welcome && navigation != Navigation.Failed) return;
            if (Maintenance) { Error("The laboratory is undergoing maintenance.", Welcome); return; }
            loadStarted = Time.realtimeSinceStartupAsDouble;
            navigation = Navigation.Loading;
            Begin(Page.Loading);
            PresentIntro("Loading laboratory", 0);
            StartCoroutine(Load());
        }

        IEnumerator Load()
        {
            yield return null;
            int index = SceneUtility.GetBuildIndexByScenePath(MainMenuPath);
            if (index < 0 || !Application.CanStreamedLevelBeLoaded(index))
            {
                Fail("main_menu_unavailable", "MainMenu cannot be loaded. Check the installed build.", Enter);
                yield break;
            }
            if (SceneManager.GetActiveScene().buildIndex != index)
            {
                AsyncOperation operation;
                try
                {
                    IsolationTrace("MAIN_REQUEST_BEFORE");
                    operation = SceneManager.LoadSceneAsync(index, LoadSceneMode.Single);
                    IsolationTrace("MAIN_REQUEST_RETURNED", operation);
                }
                catch (Exception ex)
                {
                    Fail("scene_request_" + ex.GetType().Name, "The laboratory could not start loading.", Enter);
                    yield break;
                }
                if (operation == null)
                {
                    Fail("scene_request_rejected", "Unity could not open MainMenu.", Enter);
                    yield break;
                }
                // A single-scene load cannot be cancelled. Do not enqueue another load
                // on resume or timeout. Keep the startup controls until activation.
                bool slow = false;
                double isolationNext = 0;
                while (!operation.isDone)
                {
                    bar.anchorMax = new Vector2(operation.progress, 1);
                    if(sceneGate)sceneGate.Report(sceneTicket,"Loading laboratory",operation.progress);
                    IsolationPoll("MAIN_PROGRESS", operation, ref isolationNext);
                    if (!slow && Time.realtimeSinceStartupAsDouble - loadStarted > 45)
                    {
                        slow = true;
                        stage.text = "Still loading the laboratoryâ€¦";
                        SparkLoadTrace.Write("SCENE_LOAD_SLOW", loadStarted);
                    }
                    yield return null;
                }
                IsolationTrace("MAIN_OPERATION_DONE", operation);
            }
            if (SceneManager.GetActiveScene().buildIndex != index)
            {
                Fail("activation_interrupted", "MainMenu did not activate. Retry loading.", Enter);
                yield break;
            }
            IsolationTrace("MAIN_ACTIVE_CONFIRMED");
            yield return WaitForLaboratory();
        }

        void SceneActivated(Scene scene, LoadSceneMode mode)
        {
            IsolationTrace("SCENE_EVENT_" + scene.name + "_" + mode);
            if (mode != LoadSceneMode.Single || scene.path != MainMenuPath) return;
            if (temporaryInput) temporaryInput.SetActive(false);
            // A full scene reset replaces all scene-owned managers, but keeps this shell.
            if (navigation == Navigation.Loading || navigation == Navigation.Binding) return;
            if (navigation != Navigation.Playing && navigation != Navigation.Hub) return;
            ReleasePause();
            registered = false;
            levels = null;
            progress = null;
            panels = null;
            chapter = offset = 0;
            AcademyDiscard();
            academyMissing.Clear();
            cover.gameObject.SetActive(true);
            launcher.gameObject.SetActive(false);
            Begin(Page.Loading);
            PresentIntro("Reopening laboratory", 1);
            loadStarted = Time.realtimeSinceStartupAsDouble;
            StartCoroutine(WaitForLaboratory());
        }

        string MissingDependency()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != MainMenuPath) return "MainMenu";
            if (!levels) levels = FindFirstObjectByType<LevelGamePlayManager>();
            if (!levels || levels.gameObject.scene != scene || !levels.isActiveAndEnabled) return "level_manager";
            if (!levels.Campaign || !levels.LayoutLoader || !levels.CircuitSystem || !levels.ElectricalSolver)
                return "campaign_or_solver";
            progress = levels.LevelProgression;
            if (!progress || !progress.Ready || progress.LevelManager != levels) return "progression";
            panels = SparkUIManager.Instance;
            if (!panels || !panels.isActiveAndEnabled || panels.gameObject.scene != scene) return "panel_manager";
            var events = EventSystem.current;
            if (!events || events.gameObject.scene != scene || !(events.currentInputModule is InputSystemUIInputModule))
                return "scene_input";
            if (!input) input = FindFirstObjectByType<SparkGameplayController>();
            if (!input || !input.isActiveAndEnabled) return "gameplay_input";
            if (Working) return "active_operation";
            return null;
        }

        IEnumerator WaitForLaboratory()
        {
            navigation = Navigation.Binding;
            if(sceneGate)sceneGate.Report(sceneTicket,"Binding laboratory");
            IsolationTrace("BIND_WAIT_BEGIN");
            if (temporaryInput) Destroy(temporaryInput);
            temporaryInput = null;
            // Wait for Start and the UI module's first EventSystem update, then check
            // actual scene dependencies on an unscaled clock.
            yield return null;
            double deadline = Time.realtimeSinceStartupAsDouble + 30;
            engineering = FindFirstObjectByType<SparkEngineeringControlHub>();
            string missing;
            var interval = new WaitForSecondsRealtime(.1f);
            double isolationNext = 0;
            while ((missing = MissingDependency()) != null)
            {
                IsolationPoll("BIND_MISSING_" + missing, null, ref isolationNext);
                if (Time.realtimeSinceStartupAsDouble >= deadline || missing == "MainMenu")
                {
                    Fail("waiting_for_" + missing, "Laboratory unavailable. Check " + missing + " and retry.", RetryBinding);
                    yield break;
                }
                yield return interval;
            }
            IsolationTrace("BIND_READY");
            try { Bind(); IsolationTrace("BIND_RETURNED_" + navigation); }
            catch (Exception ex)
            {
                Fail("binding_" + ex.GetType().Name, "The player hub could not finish opening.", RetryBinding);
            }
        }

        void Fail(string reason, string message, Action retry)
        {
            SparkLoadTrace.Write("LEVEL_LOAD_FAILED", navigation == Navigation.Preparing ? bootStarted : loadStarted, -1, reason);
            navigation = Navigation.Failed;
            if (!EventSystem.current)
                temporaryInput = new GameObject("Startup controls", typeof(EventSystem), typeof(InputSystemUIInputModule));
            cover.gameObject.SetActive(true);
            launcher.gameObject.SetActive(false);
            Error(message, retry);
            if(sceneGate){
                if(ErrorReady())sceneGate.ResolveFailure(sceneTicket,message,true);
                else sceneGate.RequireRecovery(sceneTicket,reason);
                sceneGate=null;
            }
        }

        void RetryBinding()
        {
            if (navigation != Navigation.Failed) return;
            if (SceneManager.GetActiveScene().path != MainMenuPath) { Enter(); return; }
            loadStarted = Time.realtimeSinceStartupAsDouble;
            Begin(Page.Loading);
            PresentIntro("Checking laboratory", 1);
            if (levels && levels.LevelProgression && !levels.LevelProgression.Ready)
                levels.LevelProgression.EnsureInitialized();
            StartCoroutine(WaitForLaboratory());
        }

        void Bind()
        {
            voice = FindFirstObjectByType<ProjectSpark.AI.SparkAIVoiceController>();
            if (voice)
            {
                originalVoice=voice.VoiceEnabled;
                voice.SetVoiceEnabled(PlayerPrefs.GetInt(Pref+"TutorialVoice",originalVoice?1:0)==1);
            }
            AcademyDiscard();
            academyMissing.Clear();
            campaign.Clear(); chapters.Clear();
            foreach (var i in levels.GetCampaignLevelIndices())
            {
                var section = levels.Campaign.FindChapter(levels.GetLevel(i));
                if (!section) continue;
                if (!chapters.Contains(section)) chapters.Add(section);
                campaign.Add(i);
            }
            if (campaign.Count == 0) { Fail("empty_campaign", "No playable chapters were found.", RetryBinding); return; }
            progress.ProgressChanged -= RefreshSession;
            progress.ProgressChanged += RefreshSession;
            if (!registered)
                registered = panels.RegisterNative(HubId, "Player hub", SparkUILayer.Modal, "", true,
                    visible => { if (visible) ShowHome(); else if (ownsPause) Leave(); },
                    () => ownsPause) != null;
            if (!registered || !panels.Open(HubId) || !ownsPause || page != Page.Home)
            {
                Fail("hub_registration", "The player hub could not take input focus.", RetryBinding);
                return;
            }
            SparkLoadTrace.Write("BOOTSTRAP_COMPLETED", bootStarted);
            IsolationTrace("HUB_READY");
            if(sceneGate){
                if(HubReady())sceneGate.Ready(sceneTicket,"Hub ready");
                else sceneGate.RequireRecovery(sceneTicket,"Hub ownership lost");
                sceneGate=null;
            }
        }

        void OpenHub()
        {
            if (!panels || ownsPause || returning || navigation != Navigation.Playing) return;
            if (Working) { StartCoroutine(WaitForTool()); return; }
            GateHub();
        }
        void OpenHubNative()
        {
            returning = true;
            returnStarted = Time.realtimeSinceStartupAsDouble;
            SparkLoadTrace.Write("RETURN_STARTED", returnStarted, levels.ActiveLevelIndex);
            try
            {
                if (panels.Open(HubId) && ownsPause && page == Page.Home)
                    SparkLoadTrace.Write("RETURN_COMPLETED", returnStarted, levels.ActiveLevelIndex);
                else Fail("return_to_hub", "The player hub could not open.", RetryBinding);
            }
            finally { returning = false; }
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
            navigation = Navigation.Hub;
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
            AcademySuspend();
            ReleasePause();
            navigation = Navigation.Playing;
            page = Page.Lab;
            cover.gameObject.SetActive(false);
            launcher.gameObject.SetActive(true);
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        }
        bool Loaded(int index) => levels.ActiveLevelIndex==index && levels.LayoutLoader &&
            levels.LayoutLoader.HasActiveLayout && levels.LayoutLoader.ActiveLayout.gameObject.activeInHierarchy &&
            levels.SceneBindings && levels.SceneBindings == levels.LayoutLoader.ActiveBindings &&
            levels.LayoutLoader.ActiveLayout.LevelDefinition==levels.GetLevel(index) &&
            (levels.IsPlaying || levels.IsCompleted || levels.RuntimeState == LevelGamePlayManager.LevelRuntimeState.Failed);
        void ResumeLab()
        {
            if(levels && Loaded(levels.ActiveLevelIndex)&&navigation==Navigation.Hub)
                GatePick(levels.ActiveLevelIndex);
            else ResumeLabNative();
        }
        void ResumeLabNative()
        {
            if (Maintenance || !levels || !levels.ActiveLevel || !Loaded(levels.ActiveLevelIndex) || !CanPlay(levels.ActiveLevelIndex))
            { Error("Select an available level to enter the lab.", Campaign); return; }
            if (!panels || !registered || !panels.Close(HubId) || page != Page.Lab)
                Fail("release_hub", "The workbench could not take input focus.", RetryBinding);
        }
        bool CanPlay(int index) => !Maintenance && levels.CanStartLevel(index) && progress.CanPlayLevel(index);
        void Pick(int index)
        {
            if (navigation != Navigation.Hub || switchingLevel) return;
            if (!CanPlay(index) || Working) { Error("This level is unavailable. Finish any active operation first.", Campaign); return; }
            if (Loaded(index)) { ResumeLab(); return; }
            void Change()
            {
                if (switchingLevel || navigation != Navigation.Hub) return;
                GatePick(index);
            }
            if (Loaded(levels.ActiveLevelIndex) && !levels.IsCompleted)
                Confirm("Change level?", "The current workbench will close. Unfinished edits may be lost.", "Change level", Change, Campaign);
            else Change();
        }
        void Native(string id)
        {
            if (!panels || !panels.Find(id) || (id == "shop" && SparkV13RemoteClient.BlocksStore)) { Home(); return; }
            ResumeLabNative();
            if (page == Page.Lab) panels.Open(id);
        }
        void OnDestroy()
        {
            if (owner != this) return;
            SceneManager.sceneLoaded -= SceneActivated;
            Application.lowMemory-=AcademyLowMemory;
            AcademyDiscard();
            academyRequests.Clear();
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
