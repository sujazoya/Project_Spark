using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectSpark.GlobalServices.Advertising;
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V11_AD_TEST
using GoogleMobileAds.Api;
#endif
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V11_PUSH_TEST
using Firebase;
using Firebase.Messaging;
#endif
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V11_LOCAL_NOTIFICATIONS
using Unity.Notifications.Android;
#endif
namespace ProjectSpark.GlobalServices.AbsoluteV11 {
    // Explicitly opened standalone lab only. V13 staging uses signed policy and official demo units.
    public sealed class SparkV11DeviceLab : MonoBehaviour {
        public const string LabScene="SparkAbsoluteV11Lab", LabPackage="com.sarabix.spark.v11lab";
        public bool reviewedStagingConfiguration;
        bool approved;
        string adStatus="Not started", pushStatus="Not started", localStatus="Not started";
        Vector2 scroll;
        bool Gate => isActiveAndEnabled && reviewedStagingConfiguration && approved && Debug.isDebugBuild && Application.platform==RuntimePlatform.Android && IsLabPackage(Application.identifier) && SceneManager.GetActiveScene().name==LabScene && SceneManager.sceneCount==1;
        public static bool IsLabPackage(string package) => package==LabPackage || package==ProjectSpark.AbsoluteV13.SparkV13RemoteClient.StagingPackage;
        void OnGUI(){
            if(SceneManager.GetActiveScene().name!=LabScene)return;
            float scale=Mathf.Max(1f,Screen.width/540f); GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            float w=Screen.width/scale,h=Screen.height/scale;
            GUILayout.BeginArea(new Rect(12,12,w-24,h-90));scroll=GUILayout.BeginScrollView(scroll);
            GUILayout.Label("SPARK ABSOLUTE V11 / ISOLATED DEVICE LAB");
            GUILayout.Label("TEST ONLY • no real rewards • no production data");
            approved=GUILayout.Toggle(approved,"Adult developer: authorize staging tests");
            GUILayout.Label(Gate?"Staging gate ready":"Blocked: Android development lab + reviewed configuration required");
            GUI.enabled=Gate&&Application.isFocused;
            GUILayout.Label("ADVERTISING: "+adStatus);
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V11_AD_TEST
            if(GUILayout.Button("Initialize sample ads")) BeginAds();
            if(GUILayout.Button("Load sample banner")) LoadBanner();
            if(GUILayout.Button("Remove banner")) ClearBanner();
            if(GUILayout.Button("Load sample interstitial")) LoadFull(false);
            if(GUILayout.Button("Load sample rewarded video")) LoadFull(true);
            if(GUILayout.Button("Load sample rewarded interstitial")) LoadRewardedInterstitial();
            if(GUILayout.Button("Load sample App Open ad")) LoadAppOpen();
            if (appOpen != null && !showing && GUILayout.Button("Arm one App Open test on return"))
                ArmAppOpen();
            if (!showing && (interstitial != null || rewarded != null || appOpen != null) && GUILayout.Button("Discard loaded sample")) ClearFull();
            if (rewardedInterstitial != null)
            {
                GUILayout.Label("Optional rewarded interstitial sample. The lab grants no rewards.");
                if (GUILayout.Button("Skip optional sample")) ClearFull();
            }
            if(GUILayout.Button("Show loaded sample")) ShowFull();
#else
            GUILayout.Label("Ad adapter not compiled");
#endif
            GUILayout.Label("NOTIFICATION: "+localStatus);
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V11_LOCAL_NOTIFICATIONS
            if(GUILayout.Button("Request notification permission")) RequestPermission();
            if(GUILayout.Button("Schedule test in 30 seconds")) Schedule();
            if(GUILayout.Button("Cancel this lab notification")) CancelLocal();
#else
            GUILayout.Label("Local notification adapter not compiled");
#endif
            GUILayout.Label("PUSH: "+pushStatus);
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V11_PUSH_TEST
            if(GUILayout.Button("Register this staging device for FCM")) StartPush();
            if(!string.IsNullOrEmpty(token)&&GUILayout.Button("Copy private test token locally")) {GUIUtility.systemCopyBuffer=token;pushStatus="Token copied locally; do not share or export";}
            if(GUILayout.Button("Stop receiving / delete test token")) StopPush();
#else
            GUILayout.Label("Firebase Messaging adapter not compiled");
#endif
            GUI.enabled=true;GUILayout.EndScrollView();GUILayout.EndArea();
        }
        void Update(){
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V11_PUSH_TEST
            if(subscribed&&messageCount!=reportedCount){reportedCount=messageCount;pushStatus="FCM received: "+reportedCount+" (payload not logged)";}
#endif
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V11_AD_TEST
            if(!showing&&HasLoadedAd&&(!Gate||AdsRestricted||!ConsentReady||!CurrentDecision))ClearAds();
            if (appOpenArmed && appOpenReturned && Application.isFocused) ShowArmedAppOpen();
#endif
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V11_LOCAL_NOTIFICATIONS
            if(permission!=null&&permission.Status!=PermissionStatus.RequestPending){localStatus="Permission: "+permission.Status; permission=null;}
#endif
        }
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V11_AD_TEST
        bool busy,showing; int generation,shown,requestedConsent; float lastFull=-1000f; BannerView banner; InterstitialAd interstitial; RewardedAd rewarded; RewardedInterstitialAd rewardedInterstitial;
        AppOpenAd appOpen;
        double appOpenExpires;
        bool appOpenArmed, appOpenPaused, appOpenReturned;
        sealed class FormatBudget
        {
            public int shown, failures;
            public double last = double.NegativeInfinity, nextAttempt;
        }
        readonly FormatBudget[] budgets = {new FormatBudget(),new FormatBudget(),new FormatBudget(),new FormatBudget(),new FormatBudget()};
        SparkAdFormat requestedFormat;
        SparkSignedAdRule requestedRule;
        ProjectSpark.AbsoluteV13.SparkV13RemoteClient requestedSource;
        ProjectSpark.AbsoluteV13.SparkV13RemoteClient.Policy requestedPolicy;
        bool AdsRestricted => ProjectSpark.AbsoluteV13.SparkV13RemoteClient.BlocksAds;
        bool ConsentReady => SparkPrivacyConsent.Active && SparkPrivacyConsent.Active.CanLoadSample;
        bool HasLoadedAd => banner != null || interstitial != null || rewarded != null || rewardedInterstitial != null || appOpen != null;
        int ConsentVersion => SparkPrivacyConsent.Active ? SparkPrivacyConsent.Active.DecisionVersion : -1;
        bool CurrentDecision => ConsentVersion == requestedConsent &&
            ReferenceEquals(requestedSource, ProjectSpark.AbsoluteV13.SparkV13RemoteClient.Active) &&
            (!requestedSource || ReferenceEquals(requestedPolicy, requestedSource.CurrentPolicy) &&
                ReferenceEquals(requestedRule, requestedSource.AdRule(requestedFormat)));
        FormatBudget Budget => budgets[(int)requestedFormat];
        bool Ready=>Gate&&!AdsRestricted&&Application.isFocused&&Application.internetReachability!=NetworkReachability.NotReachable&&ConsentReady&&SparkPrivacyConsent.Active.SampleSdkReady&&!busy&&!showing;
        bool Current(int g)=>this!=null&&isActiveAndEnabled&&g==generation;
        bool PrepareLoad(SparkAdFormat format)
        {
            if (!Ready || HasLoadedAd) return false;
            var source = ProjectSpark.AbsoluteV13.SparkV13RemoteClient.Active;
            if (Application.identifier != LabPackage && !source)
            {
                adStatus = "The V13 lab requires a verified signed advertising policy.";
                return false;
            }
            var rule = source ? source.AdRule(format) : SparkSignedAdRule.LabDefaults(format);
            var budget = budgets[(int)format];
            double now = Time.realtimeSinceStartupAsDouble;
            if (rule == null || !rule.enabled || budget.shown >= rule.sessionLimit ||
                now - budget.last < rule.cooldownSeconds || now < budget.nextAttempt || budget.failures > rule.retryLimit)
            {
                adStatus = "Sample blocked by format settings, session cap or retry limits.";
                return false;
            }
            requestedSource = source;
            requestedPolicy = source ? source.CurrentPolicy : null;
            requestedConsent = ConsentVersion;
            requestedFormat = format;
            requestedRule = rule;
            return true;
        }
        void LoadFailed()
        {
            busy = false;
            Budget.failures++;
            Budget.nextAttempt = Time.realtimeSinceStartupAsDouble + requestedRule.retryDelaySeconds;
            adStatus = "Sample load failed. Retry is limited for this format.";
        }
        void RecordPresentation()
        {
            Budget.shown++;
            Budget.last = Time.realtimeSinceStartupAsDouble;
        }
        void BeginAds(){if(!Gate||AdsRestricted||busy||showing||!ConsentReady||
            (Application.identifier!=LabPackage&&!ProjectSpark.AbsoluteV13.SparkV13RemoteClient.Active)){
            adStatus="Sample ads unavailable. Check Privacy Settings and staging restrictions.";return;
        }SparkPrivacyConsent.Active.InitializeSampleSdk();adStatus=SparkPrivacyConsent.Active.SampleSdkReady?"Sample SDK ready":"Initializing sample SDK";}
        void ClearBanner()
        {
            if (banner == null) return;
            banner.Destroy();
            banner = null;
            busy = false;
        }
        void ClearFull()
        {
            interstitial?.Destroy(); interstitial=null;
            rewarded?.Destroy(); rewarded=null;
            rewardedInterstitial?.Destroy(); rewardedInterstitial=null;
            appOpen?.Destroy(); appOpen=null;
            appOpenArmed=appOpenPaused=appOpenReturned=false;
        }
        void ClearAds(){ClearBanner();ClearFull();}
        void LoadBanner()
        {
            if (!PrepareLoad(SparkAdFormat.Banner)) return;
            busy = true;
            try
            {
                banner = new BannerView(requestedRule.testId, AdSize.Banner, AdPosition.Bottom);
                var owned = banner;
                banner.Hide();
                adStatus = "Sample banner requested";
                banner.OnBannerAdLoaded += () =>
                {
                    if (!this || banner != owned) return;
                    if (!busy) { ClearBanner(); return; }
                    busy = false;
                    if (!Ready || !CurrentDecision) { ClearBanner(); return; }
                    Budget.failures = 0;
                    RecordPresentation();
                    banner.Show();
                    adStatus = "Sample banner loaded";
                };
                banner.OnBannerAdLoadFailed += _ => { if (this && banner == owned) { ClearBanner(); LoadFailed(); } };
                banner.LoadAd(new AdRequest());
            }
            catch (Exception) { ClearBanner(); LoadFailed(); }
        }
        void LoadFull(bool reward)
        {
            if (!PrepareLoad(reward ? SparkAdFormat.Rewarded : SparkAdFormat.Interstitial)) return;
            busy = true;
            int request = ++generation;
            adStatus = "Sample full-screen requested";
            try
            {
                if (reward)
                    RewardedAd.Load(requestedRule.testId, new AdRequest(), (ad, error) =>
                    {
                        if (!AcceptLoad(request, ad != null && error == null)) { ad?.Destroy(); return; }
                        rewarded = ad;
                        adStatus = "Sample rewarded ready";
                    });
                else
                    InterstitialAd.Load(requestedRule.testId, new AdRequest(), (ad, error) =>
                    {
                        if (!AcceptLoad(request, ad != null && error == null)) { ad?.Destroy(); return; }
                        interstitial = ad;
                        adStatus = "Sample interstitial ready";
                    });
            }
            catch (Exception) { LoadFailed(); }
        }
        bool AcceptLoad(int request, bool succeeded)
        {
            if (!Current(request)) return false;
            busy = false;
            if (!Ready || !CurrentDecision) return false;
            if (!succeeded) { LoadFailed(); return false; }
            Budget.failures = 0;
            return true;
        }
        void LoadRewardedInterstitial()
        {
            if (!PrepareLoad(SparkAdFormat.RewardedInterstitial)) return;
            busy = true;
            int request = ++generation;
            adStatus = "Sample rewarded interstitial requested";
            try { RewardedInterstitialAd.Load(requestedRule.testId, new AdRequest(), (ad, error) =>
            {
                if (!AcceptLoad(request, ad != null && error == null)) { ad?.Destroy(); return; }
                rewardedInterstitial = ad;
                adStatus = "Sample rewarded interstitial ready";
            }); }
            catch (Exception) { LoadFailed(); }
        }

        void LoadAppOpen()
        {
            if (!PrepareLoad(SparkAdFormat.AppOpen)) return;
            busy = true;
            int request = ++generation;
            adStatus = "Sample App Open requested";
            try
            {
                AppOpenAd.Load(requestedRule.testId, new AdRequest(), (ad, error) =>
                {
                    if (!AcceptLoad(request, ad != null && error == null)) { ad?.Destroy(); return; }
                    appOpen = ad;
                    appOpenExpires = Time.realtimeSinceStartupAsDouble + TimeSpan.FromHours(4).TotalSeconds;
                    adStatus = "Sample App Open ready";
                });
            }
            catch (Exception)
            {
                LoadFailed();
            }
        }

        bool CanShowFull => Ready && CurrentDecision &&
            shown < 3 && Time.realtimeSinceStartup - lastFull >= 30f;

        void ArmAppOpen()
        {
            if (!CanShowFull || appOpen == null) return;
            if (Time.realtimeSinceStartupAsDouble >= appOpenExpires || !appOpen.CanShowAd())
            {
                ClearFull();
                adStatus = "Sample App Open expired. Load another sample.";
                return;
            }
            appOpenArmed = true;
            appOpenPaused = appOpenReturned = false;
            adStatus = "App Open armed. Background the lab and return.";
        }

        void OnApplicationPause(bool paused)
        {
            if (!appOpenArmed) return;
            if (paused) appOpenPaused = true;
            else if (appOpenPaused) appOpenReturned = true;
        }

        void ShowArmedAppOpen()
        {
            appOpenArmed = appOpenPaused = appOpenReturned = false;
            if (!CanShowFull || appOpen == null || !appOpen.CanShowAd() ||
                Time.realtimeSinceStartupAsDouble >= appOpenExpires)
            {
                ClearFull();
                adStatus = "Sample App Open skipped";
                return;
            }
            BeginFullPresentation();
            appOpen.OnAdFullScreenContentClosed += FinishFull;
            appOpen.OnAdFullScreenContentFailed += _ => FinishFull();
            try { appOpen.Show(); }
            catch (Exception) { FinishFull(); adStatus = "Sample App Open show failed"; }
        }

        void BeginFullPresentation()
        {
            showing = true;
            shown++;
            lastFull = Time.realtimeSinceStartup;
            RecordPresentation();
        }

        void ShowFull()
        {
            if (!CanShowFull) return;
            if (!(rewarded?.CanShowAd() ?? false) && !(rewardedInterstitial?.CanShowAd() ?? false) &&
                !(interstitial?.CanShowAd() ?? false)) return;
            BeginFullPresentation();
            try
            {
                if (rewarded != null)
                {
                    rewarded.OnAdFullScreenContentClosed += FinishFull;
                    rewarded.OnAdFullScreenContentFailed += _ => FinishFull();
                    rewarded.Show(ObserveSampleReward);
                }
                else if (rewardedInterstitial != null)
                {
                    rewardedInterstitial.OnAdFullScreenContentClosed += FinishFull;
                    rewardedInterstitial.OnAdFullScreenContentFailed += _ => FinishFull();
                    rewardedInterstitial.Show(ObserveSampleReward);
                }
                else
                {
                    interstitial.OnAdFullScreenContentClosed += FinishFull;
                    interstitial.OnAdFullScreenContentFailed += _ => FinishFull();
                    interstitial.Show();
                }
            }
            catch (Exception) { FinishFull(); adStatus = "Sample show failed"; }
        }
        void ObserveSampleReward(Reward _) { if (this != null) adStatus = "Sample reward callback. Configured preview amount: " + requestedRule.rewardAmount + ". No grant."; }
        void FinishFull(){if(this==null)return;showing=false;ClearFull();adStatus="Sample ended; no reward grant";}
#endif
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V11_LOCAL_NOTIFICATIONS
        PermissionRequest permission;
        const int LocalId=110052; const string Channel="spark_v11_lab";
        void RequestPermission(){if(Gate&&permission==null)permission=new PermissionRequest();}
        bool NotificationAllowed(){using(var version=new AndroidJavaClass("android.os.Build$VERSION")){return version.GetStatic<int>("SDK_INT")<33||UnityEngine.Android.Permission.HasUserAuthorizedPermission("android.permission.POST_NOTIFICATIONS");}}
        void Schedule(){if(!Gate)return;if(!NotificationAllowed()){localStatus="Permission required";return;}AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel{Id=Channel,Name="Spark staging lab",Importance=Importance.Default,Description="Developer-only notification tests"});CancelLocal();AndroidNotificationCenter.SendNotificationWithExplicitID(new AndroidNotification{Title="SPARK staging test",Text="Local notification test only",FireTime=DateTime.Now.AddSeconds(30)},Channel,LocalId);localStatus="Scheduled; observe Android delivery (not yet verified)";}
        void CancelLocal(){AndroidNotificationCenter.CancelNotification(LocalId);localStatus="Lab notification canceled";}
#endif
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V11_PUSH_TEST
        string token;bool pushBusy;volatile bool subscribed;int messageCount,reportedCount,pushGeneration;
        async void StartPush(){if(!Gate||pushBusy||subscribed)return;pushBusy=true;int g=++pushGeneration;pushStatus="Checking Firebase staging dependencies";try{var dep=await FirebaseApp.CheckAndFixDependenciesAsync();if(this==null||!Gate||g!=pushGeneration)return;if(dep!=DependencyStatus.Available){pushStatus="Firebase dependencies unavailable";return;}FirebaseMessaging.TokenRegistrationOnInitEnabled=true;FirebaseMessaging.TokenReceived+=OnToken;FirebaseMessaging.MessageReceived+=OnMessage;subscribed=true;var issued=await FirebaseMessaging.GetTokenAsync();if(this==null||g!=pushGeneration)return;token=issued;pushStatus=string.IsNullOrEmpty(token)?"No token":"Private test token ready; send from Firebase console";}catch(Exception){if(this!=null){DetachPush();pushStatus="FCM setup failed; inspect local SDK configuration";}}finally{if(this!=null)pushBusy=false;}}
        void OnToken(object sender,TokenReceivedEventArgs e){if(subscribed)token=e.Token;}
        void OnMessage(object sender,MessageReceivedEventArgs e){if(subscribed)System.Threading.Interlocked.Increment(ref messageCount);}
        void DetachPush(){if(subscribed){FirebaseMessaging.TokenReceived-=OnToken;FirebaseMessaging.MessageReceived-=OnMessage;subscribed=false;}token=null;}
        async void StopPush(){if(!Gate||pushBusy)return;pushBusy=true;pushGeneration++;DetachPush();try{FirebaseMessaging.TokenRegistrationOnInitEnabled=false;await FirebaseMessaging.DeleteTokenAsync();if(this!=null)pushStatus="Token deletion completed";}catch(Exception){if(this!=null)pushStatus="Token deletion failed; retry explicitly";}finally{if(this!=null)pushBusy=false;}}
#endif
        void OnDisable(){
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V11_AD_TEST
            generation++;ClearAds();busy=false;showing=false;
#endif
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && SPARK_V11_PUSH_TEST
            pushGeneration++;DetachPush(); // Explicit Stop is required to delete token and turn off registration.
#endif
        }
    }
}
