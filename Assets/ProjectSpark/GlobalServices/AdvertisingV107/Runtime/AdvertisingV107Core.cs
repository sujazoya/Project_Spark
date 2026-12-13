using System;
using ProjectSpark.GlobalServices.Advertising;
using ProjectSpark.GlobalServices.GuardianV105;
using ProjectSpark.GlobalServices.CommerceV106;
namespace ProjectSpark.GlobalServices.AdvertisingV107 {
    public enum Consent107 { Unknown, Updating, Ready, Denied, Failed, PrivacyOpen }
    public sealed class AdRequest107 {
        public SparkAdFormat format; public SparkAdContext context;
        public Consent107 consent; public bool approved, online, foreground, busy, entitlementKnown, adFree, optIn, reservedBanner, contextVerified;
    }
    // No actual rewards or monetization authorization in this layer.
    public sealed class AdSession107 {
        readonly SparkAdSession policy = new SparkAdSession();
        string ticket; SparkAdFormat activeFormat; bool callbackSeen;
        public int Interstitials=>policy.Interstitials; public int RewardAttempts=>policy.Rewards;
        public int RewardCallbacks{get;private set;} public int DuplicateCallbacks{get;private set;} public int InvalidCallbacks{get;private set;}
        public bool InFlight=>policy.InFlight; public string Ticket=>ticket;
        public static bool RealAdsAllowed=>false;
        public static bool RealRewardsAllowed=>false;
        public static bool StageGate(bool androidDev,bool approval,bool isolated,bool legacyDisabled,string package)=>androidDev&&approval&&isolated&&legacyDisabled&&package==ProjectSpark.AbsoluteV13.SparkV13RemoteClient.StagingPackage&&!GuardianV105Policy.RewardAllowed&&!CommerceV106Policy.GrantAllowed;
        static SparkAdInput Convert(AdRequest107 x)=>new SparkAdInput{enabled=x.approved,consent=x.consent==Consent107.Ready,audienceApproved=x.approved,online=x.online,busy=x.busy,entitlementKnown=x.entitlementKnown,adFree=x.adFree,optIn=x.optIn,bannerSpaceReserved=x.reservedBanner,format=x.format,context=x.context};
        public SparkAdDecision Evaluate(AdRequest107 x,double now){
            if(x==null||double.IsNaN(now)||double.IsInfinity(now)||now<0||!Enum.IsDefined(typeof(SparkAdFormat),x.format)||!Enum.IsDefined(typeof(SparkAdContext),x.context)||!Enum.IsDefined(typeof(Consent107),x.consent))return SparkAdDecision.Invalid;
            if(!x.foreground||!x.contextVerified)return SparkAdDecision.UnsafeContext;
            if(x.consent!=Consent107.Ready)return SparkAdDecision.Consent;
            if(x.adFree&&x.entitlementKnown)return SparkAdDecision.AdFree; // conservative: all formats suppressed
            return policy.Evaluate(Convert(x),now);
        }
        public string Begin(AdRequest107 x,double now){if(Evaluate(x,now)!=SparkAdDecision.Eligible||!policy.TryReserve(Convert(x),now))return null;ticket=Guid.NewGuid().ToString("N");activeFormat=x.format;callbackSeen=false;return ticket;}
        public string RewardCallback(string value){if(string.IsNullOrEmpty(value)||ticket!=value||!policy.InFlight||activeFormat!=SparkAdFormat.Rewarded){InvalidCallbacks++;return "INVALID_OR_STALE";}if(callbackSeen){DuplicateCallbacks++;return "DUPLICATE";}callbackSeen=true;RewardCallbacks++;return "DIAGNOSTIC_ONLY";}
        public bool End(string value){if(string.IsNullOrEmpty(value)||ticket!=value||!policy.InFlight)return false;policy.Finish();ticket=null;callbackSeen=false;return true;}
        public void Invalidate(){if(ticket!=null)End(ticket);}
    }
}
