using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
namespace ProjectSpark.GlobalServices.Advertising
{
    public enum SparkAdFormat { Rewarded, Interstitial, Banner, AppOpen, RewardedInterstitial }
    public enum SparkAdContext { Unknown, Menu, LevelSelection, LevelComplete, Construction, Measurement, Teaching, RobotMotion, Warning }
    public enum SparkAdDecision { Eligible, Disabled, Consent, Audience, Offline, UnsafeContext, Busy, EntitlementUnknown, AdFree, OptIn, Cooldown, Cap, Invalid, Unsupported }
    [Serializable] public sealed class SparkSignedAdRule
    {
        public string format, productionId, testId, placement;
        public bool enabled;
        public int cooldownSeconds, sessionLimit, retryDelaySeconds, retryLimit, rewardAmount;

        static readonly string[] FormatIds = { "rewarded", "interstitial", "banner", "app_open", "rewarded_interstitial" };
        static readonly string[] DemoUnits = { "5224354917", "1033173712", "6300978111", "9257395921", "5354046379" };
        static readonly string[] Placements = { "MENU", "LEVEL_COMPLETE", "MENU", "FOREGROUND_RESUME", "LEVEL_COMPLETE" };
        static readonly string[] Integers = { "cooldownSeconds", "sessionLimit", "retryDelaySeconds", "retryLimit", "rewardAmount" };
        static readonly string[] Strings = { "format", "productionId", "testId", "placement" };
        internal const string DemoPublisher = "ca-app-pub-3940256099942544/";

        internal static SparkSignedAdRule LabDefaults(SparkAdFormat format)
        {
            int index = (int)format;
            return new SparkSignedAdRule
            {
                format = FormatIds[index], enabled = true, productionId = "", testId = DemoPublisher + DemoUnits[index],
                placement = Placements[index], cooldownSeconds = 30, sessionLimit = 3,
                retryDelaySeconds = 30, retryLimit = 1
            };
        }

        internal static SparkSignedAdRule[] Read(JToken token)
        {
            if (!(token is JArray rules) || rules.Count != FormatIds.Length)
                throw new FormatException("Advertising policy requires five formats.");
            var seen = new HashSet<int>();
            var result = new SparkSignedAdRule[FormatIds.Length];
            foreach (var entry in rules)
            {
                if (!(entry is JObject row) || row.Count != 10 || row["enabled"]?.Type != JTokenType.Boolean)
                    throw new FormatException("Invalid advertising rule.");
                foreach (string key in Integers)
                    if (row[key]?.Type != JTokenType.Integer) throw new FormatException("Invalid advertising integer.");
                foreach (string key in Strings)
                    if (row[key]?.Type != JTokenType.String) throw new FormatException("Invalid advertising field.");
                var rule = row.ToObject<SparkSignedAdRule>();
                int index = Array.IndexOf(FormatIds, rule.format);
                if (index < 0 || !seen.Add(index)) throw new FormatException("Unknown or duplicate ad format.");
                var format = (SparkAdFormat)index;
                bool reward = format == SparkAdFormat.Rewarded || format == SparkAdFormat.RewardedInterstitial;
                int minimum = format == SparkAdFormat.Interstitial ? 180 : 30;
                if (rule.placement != Placements[index] || rule.testId != DemoPublisher + DemoUnits[index] ||
                    (rule.productionId.Length != 0 && !Regex.IsMatch(rule.productionId, @"\Aca-app-pub-6886582379508972/[0-9]{10}\z")) ||
                    rule.cooldownSeconds < minimum || rule.cooldownSeconds > 86400 ||
                    rule.sessionLimit < 1 || rule.sessionLimit > (reward ? 5 : 3) ||
                    rule.retryDelaySeconds < 15 || rule.retryDelaySeconds > 3600 ||
                    rule.retryLimit < 0 || rule.retryLimit > 3 || rule.rewardAmount < 0 || rule.rewardAmount > (reward ? 100 : 0))
                    throw new FormatException("Advertising rule exceeds native limits.");
                result[index] = rule;
            }
            return result;
        }
    }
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
            if(!x.enabled || ProjectSpark.AbsoluteV13.SparkV13RemoteClient.BlocksAds) return SparkAdDecision.Disabled;
            if(!x.audienceApproved) return SparkAdDecision.Audience;
            if(!x.consent) return SparkAdDecision.Consent;
            if(!x.online) return SparkAdDecision.Offline;
            if(x.busy||InFlight) return SparkAdDecision.Busy;
            if(x.format==SparkAdFormat.AppOpen) return SparkAdDecision.Unsupported;
            if(x.context!=SparkAdContext.Menu && x.context!=SparkAdContext.LevelSelection && x.context!=SparkAdContext.LevelComplete) return SparkAdDecision.UnsafeContext;
            if(!x.entitlementKnown) return SparkAdDecision.EntitlementUnknown;
            bool optionalReward = x.format == SparkAdFormat.Rewarded || x.format == SparkAdFormat.RewardedInterstitial;
            if(x.adFree && !optionalReward) return SparkAdDecision.AdFree;
            if(x.format==SparkAdFormat.Banner) return x.context==SparkAdContext.Menu && x.bannerSpaceReserved ? SparkAdDecision.Eligible:SparkAdDecision.UnsafeContext;
            if(x.format==SparkAdFormat.Interstitial){
                if(x.context!=SparkAdContext.LevelComplete) return SparkAdDecision.UnsafeContext;
                if(Interstitials>=InterstitialCap) return SparkAdDecision.Cap;
                if(now-lastInterstitial<InterstitialCooldown) return SparkAdDecision.Cooldown;
            }else{
                if(x.format==SparkAdFormat.RewardedInterstitial && x.context!=SparkAdContext.LevelComplete) return SparkAdDecision.UnsafeContext;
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
