using UnityEngine;
#if SPARK_ADMOB_TEST && UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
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
        bool consentReady, initializing, initialized, loading, privacyBusy, focused=true;
        int generation;
        RewardedAd rewarded; InterstitialAd interstitial;
        readonly SparkAdSession session=new SparkAdSession();
        SparkAdFormat requested;
        bool Eligible=>isActiveAndEnabled && owner==this && Debug.isDebugBuild && Application.identifier=="com.sarabix.spark" && settings!=null && settings.allowDeviceTestAds && settings.adultDeveloperTestApproved && focused && Application.internetReachability!=NetworkReachability.NotReachable;
        void OnEnable(){if(owner==null)owner=this;focused=Application.isFocused;}
        void OnApplicationFocus(bool value){focused=value;}
        bool Ready=>Eligible && initialized && consentReady && !privacyBusy && ConsentInformation.CanRequestAds();
        public void BeginConsent(){if(!Eligible||privacyBusy||initializing||loading||session.InFlight)return;privacyBusy=true;consentReady=false;ClearLoaded();int g=++generation;
            MobileAds.RaiseAdEventsOnUnityMainThread=true;
            ConsentInformation.Update(new ConsentRequestParameters(),error=>{
                if(this==null||g!=generation)return;
                if(error!=null){privacyBusy=false;Status="Consent update failed";return;}
                ConsentForm.LoadAndShowConsentFormIfRequired(formError=>{if(this==null||g!=generation)return;privacyBusy=false;consentReady=formError==null&&ConsentInformation.CanRequestAds();if(!consentReady){Status="Consent unavailable";return;}InitializeOnce();});});}
        void InitializeOnce(){if(!Eligible)return;if(initialized){Status="Test SDK ready";return;}if(initializing)return;initializing=true;MobileAds.Initialize(_=>{if(this==null)return;initializing=false;initialized=true;Status="Test SDK ready";});}
        public void PrivacyOptions(){if(!Eligible||privacyBusy||loading||session.InFlight)return;if(ConsentInformation.PrivacyOptionsRequirementStatus!=PrivacyOptionsRequirementStatus.Required){Status="Privacy options not required by UMP";return;}privacyBusy=true;consentReady=false;ClearLoaded();int g=++generation;ConsentForm.ShowPrivacyOptionsForm(error=>{if(this==null||g!=generation)return;privacyBusy=false;consentReady=error==null&&ConsentInformation.CanRequestAds();Status=consentReady?"Privacy updated":"Privacy unavailable";if(consentReady)InitializeOnce();});}
        public void LoadRewarded(){Load(SparkAdFormat.Rewarded);}
        public void LoadInterstitial(){Load(SparkAdFormat.Interstitial);}
        void Load(SparkAdFormat format){if(!Ready||loading||session.InFlight)return;ClearLoaded();requested=format;loading=true;int g=++generation;Status="Loading Google sample ad";
            if(format==SparkAdFormat.Rewarded)RewardedAd.Load("ca-app-pub-3940256099942544/5224354917",new AdRequest(),(ad,error)=>{if(this==null||g!=generation||!Ready){ad?.Destroy();if(this!=null&&g==generation)loading=false;return;}loading=false;if(error!=null||ad==null){ad?.Destroy();Status="Load failed";return;}rewarded=ad;Status="Rewarded sample ready";});
            else InterstitialAd.Load("ca-app-pub-3940256099942544/1033173712",new AdRequest(),(ad,error)=>{if(this==null||g!=generation||!Ready){ad?.Destroy();if(this!=null&&g==generation)loading=false;return;}loading=false;if(error!=null||ad==null){ad?.Destroy();Status="Load failed";return;}interstitial=ad;Status="Interstitial sample ready";});}
        public void ShowLoadedSample(){if(!Ready||loading||session.InFlight)return;
            if(requested==SparkAdFormat.Rewarded?(rewarded==null||!rewarded.CanShowAd()):(interstitial==null||!interstitial.CanShowAd()))return;
            // Context here is an explicitly requested developer simulation, NOT a gameplay binding.
            var x=new SparkAdInput{enabled=true,consent=true,audienceApproved=true,online=true,entitlementKnown=true,optIn=true,format=requested,context=requested==SparkAdFormat.Rewarded?SparkAdContext.Menu:SparkAdContext.LevelComplete};
            if(!session.TryReserve(x,Time.realtimeSinceStartupAsDouble)){Status="Test cap / cooldown";return;}
            try{if(requested==SparkAdFormat.Rewarded){rewarded.OnAdFullScreenContentClosed+=Finish;rewarded.OnAdFullScreenContentFailed+=_=>Finish();rewarded.Show(_=>{if(this!=null)Status="Sample reward callback; no grant";});}else{interstitial.OnAdFullScreenContentClosed+=Finish;interstitial.OnAdFullScreenContentFailed+=_=>Finish();interstitial.Show();}}catch(System.Exception){Finish();Status="Sample show failed";}}
        void Finish(){if(this==null)return;session.Finish();ClearLoaded();Status="Sample finished; no grant";}
        void ClearLoaded(){rewarded?.Destroy();rewarded=null;interstitial?.Destroy();interstitial=null;}
        void OnDisable(){generation++;consentReady=false;privacyBusy=false;loading=false;ClearLoaded();session.Finish();if(owner==this)owner=null;}
#else
        public void BeginConsent(){Status="Adapter not enabled; no requests";}
        public void PrivacyOptions(){BeginConsent();}
        public void LoadRewarded(){BeginConsent();}
        public void LoadInterstitial(){BeginConsent();}
        public void ShowLoadedSample(){BeginConsent();}
#endif
    }
}
