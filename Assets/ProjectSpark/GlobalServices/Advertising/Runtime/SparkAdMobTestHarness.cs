using UnityEngine;
#if SPARK_ADMOB_TEST && UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD
using GoogleMobileAds.Api;
#endif
namespace ProjectSpark.GlobalServices.Advertising
{
    // Dedicated isolated Android developer test scene only. No production IDs or reward grants.
    public sealed class SparkAdMobTestHarness:MonoBehaviour
    {
        public SparkAdSettings settings;
        public string Status {get;private set;}="Disabled";
        public static bool ProductionAllowed=>false;
#if SPARK_ADMOB_TEST && UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD
        static SparkAdMobTestHarness owner;
        bool loading, focused=true;
        int generation, requestedConsent;
        RewardedAd rewarded; InterstitialAd interstitial;
        readonly SparkAdSession session=new SparkAdSession();
        SparkAdFormat requested;
        bool Eligible=>isActiveAndEnabled && owner==this && Debug.isDebugBuild && Application.identifier==ProjectSpark.AbsoluteV13.SparkV13RemoteClient.StagingPackage &&
            !ProjectSpark.AbsoluteV13.SparkV13RemoteClient.Active &&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="SparkAdPreview" && UnityEngine.SceneManagement.SceneManager.sceneCount==1 &&
            settings!=null && settings.allowDeviceTestAds && settings.adultDeveloperTestApproved && focused && Application.internetReachability!=NetworkReachability.NotReachable;
        void OnEnable(){if(owner==null)owner=this;focused=Application.isFocused;}
        void OnApplicationFocus(bool value){focused=value;}
        bool ConsentReady => SparkPrivacyConsent.Active && SparkPrivacyConsent.Active.CanLoadSample;
        int ConsentVersion => SparkPrivacyConsent.Active ? SparkPrivacyConsent.Active.DecisionVersion : -1;
        bool Ready=>Eligible && ConsentReady && SparkPrivacyConsent.Active.SampleSdkReady;
        public void BeginConsent(){if(!Eligible||loading||session.InFlight)return;
            if(!ConsentReady){Status="Sample ads unavailable. Check Privacy Settings.";return;}
            SparkPrivacyConsent.Active.InitializeSampleSdk();
            Status=SparkPrivacyConsent.Active.SampleSdkReady ? "Sample SDK ready" : "Initializing sample SDK";}
        public void PrivacyOptions(){if(Eligible&&!session.InFlight&&SparkPrivacyConsent.Active)SparkPrivacyConsent.Active.OpenPrivacyOptions();}
        public void LoadRewarded(){Load(SparkAdFormat.Rewarded);}
        public void LoadInterstitial(){Load(SparkAdFormat.Interstitial);}
        void Load(SparkAdFormat format){if(!Ready||loading||session.InFlight||rewarded!=null||interstitial!=null)return;requested=format;requestedConsent=ConsentVersion;loading=true;int g=++generation;Status="Loading Google sample ad";
            if(format==SparkAdFormat.Rewarded)RewardedAd.Load("ca-app-pub-3940256099942544/5224354917",new AdRequest(),(ad,error)=>{if(this==null||g!=generation||!Ready||ConsentVersion!=requestedConsent){ad?.Destroy();if(this!=null&&g==generation)loading=false;return;}loading=false;if(error!=null||ad==null){ad?.Destroy();Status="Load failed";return;}rewarded=ad;Status="Rewarded sample ready";});
            else InterstitialAd.Load("ca-app-pub-3940256099942544/1033173712",new AdRequest(),(ad,error)=>{if(this==null||g!=generation||!Ready||ConsentVersion!=requestedConsent){ad?.Destroy();if(this!=null&&g==generation)loading=false;return;}loading=false;if(error!=null||ad==null){ad?.Destroy();Status="Load failed";return;}interstitial=ad;Status="Interstitial sample ready";});}
        public void ShowLoadedSample(){if(!Ready||ConsentVersion!=requestedConsent||loading||session.InFlight)return;
            if(requested==SparkAdFormat.Rewarded?(rewarded==null||!rewarded.CanShowAd()):(interstitial==null||!interstitial.CanShowAd()))return;
            // Context here is an explicitly requested developer simulation, NOT a gameplay binding.
            var x=new SparkAdInput{enabled=true,consent=true,audienceApproved=true,online=true,entitlementKnown=true,optIn=true,format=requested,context=requested==SparkAdFormat.Rewarded?SparkAdContext.Menu:SparkAdContext.LevelComplete};
            if(!session.TryReserve(x,Time.realtimeSinceStartupAsDouble)){Status="Test cap / cooldown";return;}
            try{if(requested==SparkAdFormat.Rewarded){rewarded.OnAdFullScreenContentClosed+=Finish;rewarded.OnAdFullScreenContentFailed+=_=>Finish();rewarded.Show(_=>{if(this!=null)Status="Sample reward callback; no grant";});}else{interstitial.OnAdFullScreenContentClosed+=Finish;interstitial.OnAdFullScreenContentFailed+=_=>Finish();interstitial.Show();}}catch(System.Exception){Finish();Status="Sample show failed";}}
        void Finish(){if(this==null)return;session.Finish();ClearLoaded();Status="Sample finished; no grant";}
        void ClearLoaded(){rewarded?.Destroy();rewarded=null;interstitial?.Destroy();interstitial=null;}
        void Update(){if((!ConsentReady||ConsentVersion!=requestedConsent)&&!session.InFlight&&(rewarded!=null||interstitial!=null))ClearLoaded();}
        void OnDisable(){generation++;loading=false;ClearLoaded();session.Finish();if(owner==this)owner=null;}
#else
        public void BeginConsent(){Status="Adapter not enabled; no requests";}
        public void PrivacyOptions(){BeginConsent();}
        public void LoadRewarded(){BeginConsent();}
        public void LoadInterstitial(){BeginConsent();}
        public void ShowLoadedSample(){BeginConsent();}
#endif
    }
}
