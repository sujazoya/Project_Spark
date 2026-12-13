using UnityEngine;
using ProjectSpark.GlobalServices.Advertising;
#if SPARK_V107_AD_TEST && !SPARK_ADMOB_TEST && UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD
using GoogleMobileAds.Api;
#endif
namespace ProjectSpark.GlobalServices.AdvertisingV107 {
    // Only attach in dedicated, otherwise empty developer scene SparkAdsV107Test.
    // Never attach to MainMenu or production gameplay. No auto initialization.
    public sealed class SparkAdsV107Probe:MonoBehaviour {
        public bool explicitAdultDeveloperApproval, isolatedSceneApproved, sampleAppIdReviewed;
        public string Status{get;private set;}="Disabled / no requests";
        public static bool AdapterCompiled {
            get {
#if SPARK_V107_AD_TEST && !SPARK_ADMOB_TEST && UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD
                return true;
#else
                return false;
#endif
            }
        }
#if SPARK_V107_AD_TEST && !SPARK_ADMOB_TEST && UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD
        static SparkAdsV107Probe owner;
        bool busy, focused, loadedRewarded; int generation, requestedConsent;
        RewardedAd rewarded; InterstitialAd interstitial;
        readonly AdSession107 session=new AdSession107();
        bool Eligible=>this!=null&&isActiveAndEnabled&&owner==this&&focused&&sampleAppIdReviewed&&
            !ProjectSpark.AbsoluteV13.SparkV13RemoteClient.Active&&UnityEngine.SceneManagement.SceneManager.sceneCount==1&&UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="SparkAdsV107Test"&&AdSession107.StageGate(Debug.isDebugBuild,explicitAdultDeveloperApproval,isolatedSceneApproved,true,Application.identifier)&&Application.internetReachability!=NetworkReachability.NotReachable;
        bool ConsentReady=>SparkPrivacyConsent.Active&&SparkPrivacyConsent.Active.CanLoadSample;
        int ConsentVersion=>SparkPrivacyConsent.Active?SparkPrivacyConsent.Active.DecisionVersion:-1;
        bool Ready=>Eligible&&ConsentReady&&SparkPrivacyConsent.Active.SampleSdkReady&&!busy;
        void OnEnable(){if(owner==null)owner=this;focused=Application.isFocused;}
        void OnApplicationFocus(bool value){focused=value;}
        void Clear(){rewarded?.Destroy();rewarded=null;interstitial?.Destroy();interstitial=null;}
        bool Current(int g)=>this!=null&&isActiveAndEnabled&&owner==this&&g==generation;
        public void BeginConsent(){if(!Eligible||busy||session.InFlight||!ConsentReady)return;
            SparkPrivacyConsent.Active.InitializeSampleSdk();Status=SparkPrivacyConsent.Active.SampleSdkReady?"Sample SDK ready":"Initializing sample SDK";}
        public void PrivacyOptions(){if(Eligible&&!session.InFlight&&SparkPrivacyConsent.Active)SparkPrivacyConsent.Active.OpenPrivacyOptions();}
        public void LoadRewarded(){Load(true);}
        public void LoadInterstitial(){Load(false);}
        void Load(bool reward){if(!Ready||session.InFlight||rewarded!=null||interstitial!=null)return;busy=true;loadedRewarded=reward;requestedConsent=ConsentVersion;int g=++generation;
            if(reward)RewardedAd.Load("ca-app-pub-3940256099942544/5224354917",new AdRequest(),(ad,e)=>{if(!Current(g)){ad?.Destroy();return;}busy=false;if(e!=null||ad==null||!Ready||ConsentVersion!=requestedConsent){ad?.Destroy();Status="Sample load blocked";return;}rewarded=ad;Status="Rewarded sample ready";});
            else InterstitialAd.Load("ca-app-pub-3940256099942544/1033173712",new AdRequest(),(ad,e)=>{if(!Current(g)){ad?.Destroy();return;}busy=false;if(e!=null||ad==null||!Ready||ConsentVersion!=requestedConsent){ad?.Destroy();Status="Sample load blocked";return;}interstitial=ad;Status="Interstitial sample ready";});}
        public void ShowLoadedSample(){if(!Ready||ConsentVersion!=requestedConsent||session.InFlight)return;if(loadedRewarded?(rewarded==null||!rewarded.CanShowAd()):(interstitial==null||!interstitial.CanShowAd()))return;
            var x=new AdRequest107{format=loadedRewarded?SparkAdFormat.Rewarded:SparkAdFormat.Interstitial,context=loadedRewarded?SparkAdContext.Menu:SparkAdContext.LevelComplete,contextVerified=true,approved=true,consent=Consent107.Ready,online=true,foreground=true,entitlementKnown=true,optIn=true};
            // Synthetic context and entitlement: never represents a real player's game or subscription.
            string t=session.Begin(x,Time.realtimeSinceStartupAsDouble);if(t==null){Status="Cap / cooldown / policy blocked";return;}
            try{if(loadedRewarded){rewarded.OnAdFullScreenContentClosed+=()=>Finish(t);rewarded.OnAdFullScreenContentFailed+=_=>Finish(t);rewarded.Show(_=>{if(this!=null)Status=session.RewardCallback(t)+" / no grant";});}else{interstitial.OnAdFullScreenContentClosed+=()=>Finish(t);interstitial.OnAdFullScreenContentFailed+=_=>Finish(t);interstitial.Show();}}catch(System.Exception){Finish(t);Status="Sample show failed";}}
        void Finish(string t){if(this==null||!session.End(t))return;Clear();Status="Sample finished / no grant";}
        void Update(){if((!ConsentReady||ConsentVersion!=requestedConsent)&&!session.InFlight&&(rewarded!=null||interstitial!=null))Clear();}
        void OnDisable(){generation++;busy=false;session.Invalidate();Clear();if(owner==this)owner=null;}
#else
        public void BeginConsent(){Status="Adapter disabled / no requests";}
        public void PrivacyOptions(){BeginConsent();} public void LoadRewarded(){BeginConsent();} public void LoadInterstitial(){BeginConsent();} public void ShowLoadedSample(){BeginConsent();}
#endif
    }
}
