using System;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ProjectSpark.GlobalServices;
using ProjectSpark.GlobalServices.Identity;
using ProjectSpark.GlobalServices.Advertising;

namespace ProjectSpark.AbsoluteV13
{
    // Add only to the isolated staging scene. No automatic production bootstrap.
    [DisallowMultipleComponent]
    public sealed class SparkV13RemoteClient : MonoBehaviour
    {
        [Serializable] public sealed class Envelope { public string payload, signature; }
        [Serializable] public sealed class Policy { public int schema, revision, minVersion, recommendedVersion; public string package; public long issuedUtc, expiresUtc; public bool maintenance, hideStore, hideAds, hideRanks, hideTelemetry; public Notice[] notices; public EventInfo[] events; public ContentInfo[] content; }
        [Serializable] public sealed class Notice { public string id,title,body; public long startUtc,endUtc; }
        [Serializable] public sealed class EventInfo { public string id,title; public long startUtc,endUtc; }
        [Serializable] public sealed class ContentInfo { public string id,sha256; public long bytes; }
        [Serializable] public sealed class NotificationFeed { public int schema,revision; public string package; public long issuedUtc,expiresUtc; public bool enabled; public Campaign[] campaigns; }
        [Serializable] public sealed class Campaign { public string id,title,message,delivery; public bool enabled; public long startUtc,endUtc; public int maxVersionCode; public ActionButton[] buttons; }
        [Serializable] public sealed class ActionButton { public string text,action; }
        [Serializable] internal sealed class PlayGamesEvidence
        {
            public int schema;
            public string package,id,uid,playerId,targetId,kind;
            public long issuedUtc,expiresUtc,score;
        }
        [SerializeField] string policyUrl, notificationUrl, publicModulusBase64;
        [SerializeField] string playGamesPublicModulusBase64;
        [SerializeField] bool stagingEnabled;
        [SerializeField, Min(0)] int versionCodeOverride;
        [SerializeField, Range(30,600)] int pollSeconds=60;
        public Policy CurrentPolicy { get; private set; }
        SparkSignedAdRule[] advertising;
        internal SparkSignedAdRule AdRule(SparkAdFormat format) =>
            StagingAllowed && Active == this && !RestrictAds && !Maintenance && advertising != null
                ? advertising[(int)format] : null;
        public NotificationFeed CurrentNotifications { get; private set; }
        // Restriction-only view: unavailable or expired feed stays restrictive.
        public bool RestrictAds => CurrentPolicy==null||CurrentPolicy.expiresUtc<=Now||CurrentPolicy.hideAds;
        public bool RestrictStore => CurrentPolicy==null||CurrentPolicy.expiresUtc<=Now||CurrentPolicy.hideStore;
        public bool RestrictRanks => CurrentPolicy==null||CurrentPolicy.expiresUtc<=Now||CurrentPolicy.hideRanks;
        public bool RestrictTelemetry => CurrentPolicy==null||CurrentPolicy.expiresUtc<=Now||CurrentPolicy.hideTelemetry;
        public event Action Changed;
        public string Status { get; private set; }="Disabled";
        Coroutine loop; bool refresh;
        static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        public const string StagingPackage = SparkIdentityRules.StagingPackage;
        public static SparkV13RemoteClient Active { get; private set; }
        public static bool BlocksAds => Active && (Active.RestrictAds || Active.Maintenance);
        public static bool BlocksStore => Active && (Active.RestrictStore || Active.Maintenance);
        public static bool BlocksRanks => Active && Active.RestrictRanks;
        public static bool BlocksTelemetry => Active && Active.RestrictTelemetry;
        public bool Maintenance => CurrentPolicy != null && CurrentPolicy.expiresUtc > Now && CurrentPolicy.maintenance;
        public bool UpdateRecommended => CurrentPolicy != null && CurrentPolicy.expiresUtc > Now && VersionCode > 0 && VersionCode < CurrentPolicy.recommendedVersion;
        public static string StoreUrl => "https://play.google.com/store/apps/details?id=com.sarabix.spark";
        public bool StagingAllowed
        {
            get
            {
                if (!stagingEnabled) return false;
                if (Application.isEditor) return true;
                if (!Debug.isDebugBuild || Application.platform != RuntimePlatform.Android || Application.identifier != StagingPackage)
                    return false;
                var identity = Resources.Load<SparkIdentitySettings>("SparkIdentitySettings");
                var services = Resources.Load<SparkGlobalServicesSettings>("SparkGlobalServicesSettings");
                return identity && services && SparkIdentityRules.CanUseCloud(identity.enableStagingAndroid, true,
                    services.environment == SparkEnvironment.Staging, identity.expectedPackage, Application.identifier,
                    identity.expectedFirebaseProject);
            }
        }
        public int VersionCode {
            get {
#if UNITY_ANDROID && !UNITY_EDITOR
                try { using(var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer")) using(var activity=unity.GetStatic<AndroidJavaObject>("currentActivity")) using(var pm=activity.Call<AndroidJavaObject>("getPackageManager")) using(var info=pm.Call<AndroidJavaObject>("getPackageInfo",activity.Call<string>("getPackageName"),0)) return info.Get<int>("versionCode"); } catch { return 0; }
#else
                return versionCodeOverride;
#endif
            }
        }
        void OnEnable()
        {
            if (!StagingAllowed || Active && Active != this) return;
            Active = this;
            TryCached(false);
            TryCached(true);
            loop = StartCoroutine(Poll());
        }
        void OnDisable(){if(Active==this) Active=null;if(loop!=null)StopCoroutine(loop);loop=null;CurrentPolicy=null;CurrentNotifications=null;Changed?.Invoke();}
        void OnApplicationPause(bool paused){if(!paused)refresh=true;}
        void OnApplicationFocus(bool focused){if(focused)refresh=true;}
        public void Refresh(){refresh=true;}
        static bool Https(string url)=>Uri.TryCreate(url,UriKind.Absolute,out var u)&&u.Scheme=="https"&&string.IsNullOrEmpty(u.UserInfo)&&string.IsNullOrEmpty(u.Fragment);
        IEnumerator Poll(){while(StagingAllowed){refresh=false;yield return Fetch(policyUrl,false);yield return Fetch(notificationUrl,true);double until=Time.realtimeSinceStartupAsDouble+Mathf.Clamp(pollSeconds,30,600);while(!refresh&&Time.realtimeSinceStartupAsDouble<until){Expire();yield return new WaitForSecondsRealtime(1);}}}
        void Expire(){bool changed=false;if(CurrentPolicy!=null&&CurrentPolicy.expiresUtc<=Now){CurrentPolicy=null;changed=true;}if(CurrentNotifications!=null&&CurrentNotifications.expiresUtc<=Now){CurrentNotifications=null;changed=true;}if(changed)Changed?.Invoke();}
        IEnumerator Fetch(string url, bool notification)
        {
            Expire();
            if (!Https(url)) { Status = "HTTPS endpoint required"; yield break; }
            using (var request = UnityWebRequest.Get(url))
            {
                request.timeout = 10;
                request.redirectLimit = 0;
                request.SetRequestHeader("Cache-Control", "no-cache");
                var operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    if (request.downloadedBytes > 65536) { request.Abort(); Status = "Feed too large"; yield break; }
                    yield return null;
                }
                if (request.result != UnityWebRequest.Result.Success || request.downloadedBytes > 65536)
                { Status = "Offline. Retaining an unexpired signed feed if available."; yield break; }
                try
                {
                    if (ApplyEnvelope(request.downloadHandler.text, notification)) Changed?.Invoke();
                    Status = "Verified staging feed";
                }
                catch (Exception)
                {
                    Status = "Feed rejected. Retaining an unexpired signed feed if available.";
                }
            }
        }

        [Serializable] sealed class Receipt { public int revision; public string digest, envelope; }

        string ReceiptKey(bool notification)
        {
            using var sha = SHA256.Create();
            var key = Convert.ToBase64String(sha.ComputeHash(Convert.FromBase64String(publicModulusBase64)));
            return "SparkV13.Staging." + key + (notification ? ".notices" : ".policy");
        }

        void TryCached(bool notification)
        {
            try
            {
                string cached = ReadReceipt(notification)?.envelope;
                if (!string.IsNullOrEmpty(cached) && ApplyEnvelope(cached, notification)) Changed?.Invoke();
            }
            catch (Exception) { Status = "Cached feed unavailable or rejected"; }
        }

        Receipt ReadReceipt(bool notification)
        {
            string key = ReceiptKey(notification);
            string stored = PlayerPrefs.GetString(key + ".receipt", "");
            if (!string.IsNullOrEmpty(stored)) return JsonUtility.FromJson<Receipt>(stored);
            int previous = PlayerPrefs.GetInt(key, 0);
            return previous > 0 ? new Receipt { revision = previous, digest = PlayerPrefs.GetString(key + ".digest", "") } : null;
        }

        public bool ApplyEnvelope(string envelope, bool notification)
        {
            if (!StagingAllowed || Active != this) return false;
            string json = VerifiedPayload(envelope, notification ? "SPARK-NOTIFICATIONS-V13\n" : "SPARK-STAGING-V13\n", publicModulusBase64);
            var data = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
            var previous = ReadReceipt(notification);
            int revision;
            NotificationFeed notices = null;
            Policy policy = null;
            SparkSignedAdRule[] adRules = null;
            if (notification)
            {
                RequireFields(data, "schema revision package issuedUtc expiresUtc enabled campaigns", "enabled");
                notices = JsonUtility.FromJson<NotificationFeed>(json);
                Validate(notices);
                revision = notices.revision;
            }
            else
            {
                bool hasAds = data.ContainsKey("advertising");
                RequireFields(data, "schema revision package issuedUtc expiresUtc minVersion recommendedVersion maintenance hideStore hideAds hideRanks hideTelemetry notices events content" +
                    (hasAds ? " advertising" : ""), "maintenance hideStore hideAds hideRanks hideTelemetry");
                policy = JsonUtility.FromJson<Policy>(json);
                Validate(policy);
                if (hasAds)
                {
                    if (policy.package != StagingPackage) throw new FormatException("Advertising policy requires staging.");
                    adRules = SparkSignedAdRule.Read(data["advertising"]);
                }
                revision = policy.revision;
            }
            using var sha = SHA256.Create();
            string digest = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(json)));
            if (previous != null && (revision < previous.revision || revision == previous.revision && previous.digest != digest))
                throw new InvalidOperationException("Stale or conflicting revision.");
            if (previous != null && revision == previous.revision && (notification ? CurrentNotifications != null : CurrentPolicy != null)) return false;
            if (previous == null || string.IsNullOrEmpty(previous.envelope) || revision != previous.revision)
            {
                PlayerPrefs.SetString(ReceiptKey(notification) + ".receipt", JsonUtility.ToJson(new Receipt { revision = revision, digest = digest, envelope = envelope }));
                PlayerPrefs.Save();
            }
            if (notification) CurrentNotifications = notices;
            else { CurrentPolicy = policy; advertising = adRules; }
            return true;
        }

        static void RequireFields(JObject data, string names, string switches)
        {
            var fields = names.Split(' ');
            if (data.Count != fields.Length) throw new FormatException("Unexpected feed fields.");
            foreach (string name in fields) if (!data.ContainsKey(name)) throw new FormatException("Missing feed field.");
            foreach (string name in switches.Split(' '))
                if (data[name].Type != JTokenType.Boolean) throw new FormatException("Invalid feed switch.");
        }
        public static string VerifiedPayload(string raw,string prefix,string modulus){if(string.IsNullOrEmpty(raw)||raw.Length>65536)throw new FormatException();var e=JsonUtility.FromJson<Envelope>(raw);if(e==null||string.IsNullOrEmpty(e.payload)||e.payload.Length>50000||string.IsNullOrEmpty(e.signature)||e.signature.Length>1024)throw new FormatException();byte[] m=Convert.FromBase64String(modulus);if(m.Length<256||m.Length>512)throw new FormatException();using(var rsa=RSA.Create()){rsa.ImportParameters(new RSAParameters{Modulus=m,Exponent=new byte[]{1,0,1}});if(!rsa.VerifyData(Encoding.UTF8.GetBytes(prefix+e.payload),Convert.FromBase64String(e.signature),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))throw new CryptographicException();}return new UTF8Encoding(false,true).GetString(Convert.FromBase64String(e.payload));}
        internal bool HasPlayGamesAuthorityPin => !string.IsNullOrWhiteSpace(playGamesPublicModulusBase64) &&
            playGamesPublicModulusBase64 != publicModulusBase64;
        internal PlayGamesEvidence VerifyPlayGamesEvidence(string envelope)
        {
            if (!StagingAllowed || Active != this || CurrentPolicy == null || CurrentPolicy.expiresUtc <= Now || Maintenance ||
                !HasPlayGamesAuthorityPin || string.IsNullOrWhiteSpace(envelope) || envelope.Length > 8192)
                throw new InvalidOperationException("Current staging policy and signed gameplay evidence required.");
            string json = VerifiedPayload(envelope,"SPARK-PLAY-GAMES-V13\n",playGamesPublicModulusBase64);
            var fields = JObject.Parse(json,new JsonLoadSettings {DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error});
            if (fields.Count != 10) throw new FormatException("Invalid Play Games evidence fields.");
            foreach (string name in new[] { "package","id","uid","playerId","targetId","kind" })
                if (fields[name]?.Type != JTokenType.String) throw new FormatException("Invalid Play Games identity.");
            foreach (string name in new[] { "schema","issuedUtc","expiresUtc","score" })
                if (fields[name]?.Type != JTokenType.Integer) throw new FormatException("Invalid Play Games evidence value.");
            var receipt = fields.ToObject<PlayGamesEvidence>();
            Base(receipt.schema,receipt.package,1,receipt.issuedUtc,receipt.expiresUtc);
            bool Identifier(string value) => System.Text.RegularExpressions.Regex.IsMatch(value??"", @"\A[A-Za-z0-9_-]{1,128}\z");
            if (receipt.package != StagingPackage || !Id(receipt.id,64) || !Identifier(receipt.uid) ||
                !Identifier(receipt.playerId) || !Identifier(receipt.targetId) || receipt.targetId.Length < 8 ||
                !(receipt.kind == "ACHIEVEMENT" && receipt.score == 0 || receipt.kind == "LEADERBOARD" && receipt.score >= 0))
                throw new FormatException("Malformed Play Games evidence.");
            return receipt;
        }
        static void Base(int schema,string pkg,int rev,long issue,long expiry){if(schema!=1||pkg!=StagingPackage && (!Application.isEditor || pkg!="com.sarabix.spark")||rev<1||issue<1||issue>Now||expiry<=Now||expiry-issue>86400)throw new FormatException();}
        static bool Text(string s,int max){if(string.IsNullOrWhiteSpace(s)||s.Length>max||s.StartsWith("="))return false;foreach(char c in s)if(char.IsControl(c)||c=='<'||c=='>')return false;return true;}
        static bool Id(string s,int max)=>!string.IsNullOrEmpty(s)&&s.Length<=max&&System.Text.RegularExpressions.Regex.IsMatch(s,"^[a-z0-9_-]+$");
        static bool Schedule(long s,long e,long i,long x)=>s>=i&&e>s&&e<=x;
        static void Validate(Policy p){if(p==null)throw new FormatException();Base(p.schema,p.package,p.revision,p.issuedUtc,p.expiresUtc);if(p.minVersion<1||p.recommendedVersion<p.minVersion||p.recommendedVersion>2100000000||p.notices==null||p.events==null||p.content==null||p.notices.Length>8||p.events.Length>8||p.content.Length>8)throw new FormatException();var ids=new HashSet<string>();foreach(var n in p.notices)if(n==null||!Id(n.id,64)||!ids.Add(n.id)||!Text(n.title,80)||!Text(n.body,240)||!Schedule(n.startUtc,n.endUtc,p.issuedUtc,p.expiresUtc))throw new FormatException();ids.Clear();foreach(var n in p.events)if(n==null||!Id(n.id,64)||!ids.Add(n.id)||!Text(n.title,80)||!Schedule(n.startUtc,n.endUtc,p.issuedUtc,p.expiresUtc))throw new FormatException();ids.Clear();foreach(var n in p.content)if(n==null||!Id(n.id,64)||!ids.Add(n.id)||n.bytes<1||n.bytes>1073741824||!System.Text.RegularExpressions.Regex.IsMatch(n.sha256??"","^[a-f0-9]{64}$"))throw new FormatException();}
        public static void Validate(NotificationFeed p){if(p==null)throw new FormatException();Base(p.schema,p.package,p.revision,p.issuedUtc,p.expiresUtc);if(p.campaigns==null||p.campaigns.Length>8)throw new FormatException();var ids=new HashSet<string>();foreach(var n in p.campaigns){if(n==null||!Id(n.id,40)||!ids.Add(n.id)||!Text(n.title,80)||!Text(n.message,240)||!(n.delivery=="IN_APP"||n.delivery=="PUSH"||n.delivery=="BOTH")||!Schedule(n.startUtc,n.endUtc,p.issuedUtc,p.expiresUtc)||n.maxVersionCode<0||n.maxVersionCode>2100000000||n.buttons==null||n.buttons.Length>2)throw new FormatException();foreach(var b in n.buttons)if(b==null||!Text(b.text,24)||!AllowedAction(b.action,n.delivery))throw new FormatException();}}
        public static bool AllowedAction(string action, string delivery)
        {
            switch (action)
            {
                case "OPEN_GAME": case "UPDATE_APP": case "RATE_APP": case "DISMISS":
                case "YES": case "NO": case "LATER": return true;
                case "OPEN_EVENT": case "VIEW_ANNOUNCEMENT": return delivery == "IN_APP";
                default: return false;
            }
        }

        public bool Eligible(Campaign c)=>StagingAllowed&&CurrentNotifications!=null&&CurrentNotifications.enabled&&CurrentNotifications.expiresUtc>Now&&c!=null&&c.enabled&&Now>=c.startUtc&&Now<c.endUtc&&(c.maxVersionCode==0||(VersionCode>0&&VersionCode<=c.maxVersionCode));

        internal bool TryClaimInApp(Campaign campaign)
        {
            if (!Eligible(campaign) || campaign.delivery == "PUSH") return false;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (campaign.delivery == "BOTH")
            {
                try
                {
                    using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
                    using var bridge = new AndroidJavaClass("com.sarabix.spark.v13.SparkNotificationBridge");
                    return bridge.CallStatic<bool>("claimInApp", activity, campaign.id, CurrentNotifications.revision);
                }
                catch (Exception)
                {
                    // Push is unavailable without the bridge. The in-app presenter still handles the campaign.
                }
            }
#endif
            return true;
        }

        // Call from an explicit consent control; no automatic notification permission request.
        public void RequestNativePushPermission()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!StagingAllowed || Active != this) return;
            using var version = new AndroidJavaClass("android.os.Build$VERSION");
            const string permission = "android.permission.POST_NOTIFICATIONS";
            if (version.GetStatic<int>("SDK_INT") >= 33 && !UnityEngine.Android.Permission.HasUserAuthorizedPermission(permission))
                UnityEngine.Android.Permission.RequestUserPermission(permission);
#endif
        }

        public void EnableNativePush() => SetNativePushOptIn(true);
        public void DisableNativePush() => SetNativePushOptIn(false);

        public bool SetNativePushOptIn(bool enabled){
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!StagingAllowed || Active != this) return false;
            try
            {
                using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
                using var bridge = new AndroidJavaClass("com.sarabix.spark.v13.SparkNotificationBridge");
                return bridge.CallStatic<bool>("configure", activity, notificationUrl, publicModulusBase64, enabled);
            }
            catch (Exception) { return false; }
#else
            return false;
#endif
        }
        public bool DispatchNativePush(string campaignId){
#if UNITY_ANDROID && !UNITY_EDITOR
            if(!StagingAllowed || Active != this)return false;try{using(var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))using(var a=unity.GetStatic<AndroidJavaObject>("currentActivity"))using(var bridge=new AndroidJavaClass("com.sarabix.spark.v13.SparkNotificationBridge")){return bridge.CallStatic<bool>("enqueue",a,campaignId);}}catch{return false;}
#else
            return false;
#endif
        }
    }
}
