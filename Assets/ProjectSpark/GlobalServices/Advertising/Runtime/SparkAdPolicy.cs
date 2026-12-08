using System;
namespace ProjectSpark.GlobalServices.Advertising
{
    public enum SparkAdFormat { Rewarded, Interstitial, Banner, AppOpen }
    public enum SparkAdContext { Unknown, Menu, LevelSelection, LevelComplete, Construction, Measurement, Teaching, RobotMotion, Warning }
    public enum SparkAdDecision { Eligible, Disabled, Consent, Audience, Offline, UnsafeContext, Busy, EntitlementUnknown, AdFree, OptIn, Cooldown, Cap, Invalid, Unsupported }
    [Serializable] public sealed class SparkAdInput
    {
        public bool enabled, consent, audienceApproved, online, busy, entitlementKnown, adFree, optIn, bannerSpaceReserved;
        public SparkAdContext context;
        public SparkAdFormat format;
    }
    public sealed class SparkAdSession
    {
        public const int InterstitialCap=3, RewardedCap=5;
        public const double InterstitialCooldown=180, RewardedCooldown=30;
        public int Interstitials {get;private set;}
        public int Rewards {get;private set;}
        double lastInterstitial=double.NegativeInfinity, lastReward=double.NegativeInfinity;
        public bool InFlight {get;private set;}
        public SparkAdDecision Evaluate(SparkAdInput x,double now)
        {
            if(x==null || double.IsNaN(now)||double.IsInfinity(now)||now<0 || !Enum.IsDefined(typeof(SparkAdFormat),x.format)||!Enum.IsDefined(typeof(SparkAdContext),x.context)) return SparkAdDecision.Invalid;
            if(!x.enabled) return SparkAdDecision.Disabled;
            if(!x.audienceApproved) return SparkAdDecision.Audience;
            if(!x.consent) return SparkAdDecision.Consent;
            if(!x.online) return SparkAdDecision.Offline;
            if(x.busy||InFlight) return SparkAdDecision.Busy;
            if(x.format==SparkAdFormat.AppOpen) return SparkAdDecision.Unsupported;
            if(x.context!=SparkAdContext.Menu && x.context!=SparkAdContext.LevelSelection && x.context!=SparkAdContext.LevelComplete) return SparkAdDecision.UnsafeContext;
            if(!x.entitlementKnown) return SparkAdDecision.EntitlementUnknown;
            if(x.adFree && x.format!=SparkAdFormat.Rewarded) return SparkAdDecision.AdFree;
            if(x.format==SparkAdFormat.Banner) return x.context==SparkAdContext.Menu && x.bannerSpaceReserved ? SparkAdDecision.Eligible:SparkAdDecision.UnsafeContext;
            if(x.format==SparkAdFormat.Interstitial){
                if(x.context!=SparkAdContext.LevelComplete) return SparkAdDecision.UnsafeContext;
                if(Interstitials>=InterstitialCap) return SparkAdDecision.Cap;
                if(now-lastInterstitial<InterstitialCooldown) return SparkAdDecision.Cooldown;
            }else{
                if(!x.optIn) return SparkAdDecision.OptIn;
                if(Rewards>=RewardedCap) return SparkAdDecision.Cap;
                if(now-lastReward<RewardedCooldown) return SparkAdDecision.Cooldown;
            }
            return SparkAdDecision.Eligible;
        }
        // Reserve at show attempt; failed attempts also consume budget conservatively.
        public bool TryReserve(SparkAdInput x,double now){
            if(Evaluate(x,now)!=SparkAdDecision.Eligible || x.format==SparkAdFormat.Banner) return false;
            InFlight=true;
            if(x.format==SparkAdFormat.Interstitial){Interstitials++;lastInterstitial=now;}
            else{Rewards++;lastReward=now;}
            return true;
        }
        public void Finish(){InFlight=false;}
        public static bool RealAdsAllowed=>false;
        public static bool RealRewardsAllowed=>false;
    }
}
