using System;
using System.Collections.Generic;
using UnityEngine;
namespace ProjectSpark.GlobalServices.LiveControl {
 [Serializable] public sealed class SparkLiveNotice { public string id,title,body; public long startUtc,endUtc; }
 [Serializable] public sealed class SparkLiveEvent { public string id,title; public long startUtc,endUtc; }
 [Serializable] public sealed class SparkLiveContent { public string id,sha256; public long bytes; }
 [Serializable] public sealed class SparkLiveConfig {
  public int schema,revision,minVersion,recommendedVersion;
  public string package;
  public long issuedUtc,expiresUtc;
  public bool maintenance,hideStore,hideAds,hideRanks,hideTelemetry;
  public SparkLiveNotice[] notices; public SparkLiveEvent[] events; public SparkLiveContent[] content;
 }
 public static class SparkLivePolicy {
  public const string Package="com.sarabix.spark"; public const int MaxChars=32768; public const long MaxLifetime=604800;
  public static bool CoreGameplayAllowed=>true;
  public static bool CommerceAllowed=>false; public static bool AdvertisingAllowed=>false; public static bool CompetitiveAllowed=>false; public static bool TelemetryAllowed=>false; public static bool NativeUploadAllowed=>false; public static bool ContentDownloadAllowed=>false;
  public static long Now=>DateTimeOffset.UtcNow.ToUnixTimeSeconds();
  public static SparkLiveConfig Safe()=>new SparkLiveConfig{schema=1,package=Package,hideStore=true,hideAds=true,hideRanks=true,hideTelemetry=true,notices=Array.Empty<SparkLiveNotice>(),events=Array.Empty<SparkLiveEvent>(),content=Array.Empty<SparkLiveContent>()};
  static bool Id(string s){if(string.IsNullOrEmpty(s)||s.Length>64)return false;foreach(char c in s)if(!(c>='a'&&c<='z'||c>='0'&&c<='9'||c=='_'||c=='-'))return false;return true;}
  static bool Text(string s,int max){if(string.IsNullOrWhiteSpace(s)||s.Length>max)return false;foreach(char c in s)if(char.IsControl(c)||c=='<'||c=='>')return false;return true;}
  static bool Hash(string s){if(s==null||s.Length!=64)return false;foreach(char c in s)if(!(c>='a'&&c<='f'||c>='0'&&c<='9'))return false;return true;}
  static bool Schedule(long start,long end,SparkLiveConfig c)=>start>=c.issuedUtc&&end>start&&end<=c.expiresUtc;
  public static bool Active(long start,long end,long now)=>now>=start&&now<end;
  public static bool Validate(SparkLiveConfig c,long now,out string reason){
   reason="Invalid schema or package";if(c==null||c.schema!=1||c.package!=Package||c.revision<1)return false;
   reason="Invalid time or expired configuration";if(now<1||now>4102444800L||c.issuedUtc<1||c.issuedUtc>now||c.expiresUtc<=now||c.expiresUtc>4102444800L||c.expiresUtc-c.issuedUtc>MaxLifetime)return false;
   reason="Invalid version policy";if(c.minVersion<1||c.recommendedVersion<c.minVersion||c.recommendedVersion>2100000000)return false;
   reason="Missing or oversized arrays";if(c.notices==null||c.events==null||c.content==null||c.notices.Length>8||c.events.Length>8||c.content.Length>8)return false;
   var seen=new HashSet<string>(StringComparer.Ordinal);
   reason="Invalid or duplicate notice";foreach(var n in c.notices)if(n==null||!Id(n.id)||!seen.Add(n.id)||!Text(n.title,80)||!Text(n.body,240)||!Schedule(n.startUtc,n.endUtc,c))return false;
   seen.Clear();reason="Invalid or duplicate event";foreach(var n in c.events)if(n==null||!Id(n.id)||!seen.Add(n.id)||!Text(n.title,80)||!Schedule(n.startUtc,n.endUtc,c))return false;
   seen.Clear();reason="Invalid or duplicate content metadata";foreach(var n in c.content)if(n==null||!Id(n.id)||!seen.Add(n.id)||!Hash(n.sha256)||n.bytes<1||n.bytes>1073741824L)return false;
   reason="Validated";return true;
  }
  public static bool Parse(string json,long now,out SparkLiveConfig config,out string reason){config=null;reason="Invalid JSON size";if(string.IsNullOrWhiteSpace(json)||json.Length>MaxChars)return false;try{config=JsonUtility.FromJson<SparkLiveConfig>(json);}catch(Exception){reason="Invalid JSON";return false;}return Validate(config,now,out reason);}
  public static SparkLiveConfig Example(long now,int revision=1){return new SparkLiveConfig{schema=1,revision=revision,package=Package,issuedUtc=now,expiresUtc=now+86400,minVersion=1,recommendedVersion=2,hideAds=true,hideRanks=true,hideTelemetry=true,notices=new[]{new SparkLiveNotice{id="lab_notice",title="Engineering network",body="Local preview announcement. No remote connection.",startUtc=now,endUtc=now+3600}},events=new[]{new SparkLiveEvent{id="lab_event",title="Engineering practice event",startUtc=now,endUtc=now+7200}},content=Array.Empty<SparkLiveContent>()};}
  public static string VersionAdvice(SparkLiveConfig c,int build)=>build<c.minVersion?"Online compatibility advisory":build<c.recommendedVersion?"Update recommended":"Current version";
 }
 public sealed class SparkLiveSession {
  SparkLiveConfig active,previous,staged; int highest; public int Highest=>highest; public int StagedRevision=>staged==null?0:staged.revision; public string Decision{get;private set;}="Safe defaults";
  public SparkLiveConfig Effective(long now){return Copy(active!=null&&SparkLivePolicy.Validate(active,now,out _)?active:SparkLivePolicy.Safe());}
  static SparkLiveConfig Copy(SparkLiveConfig c)=>JsonUtility.FromJson<SparkLiveConfig>(JsonUtility.ToJson(c));
  public bool Stage(string json,long now){if(!SparkLivePolicy.Parse(json,now,out var c,out var reason)){staged=null;Decision=reason;return false;}if(c.revision<=highest){staged=null;Decision="Stale revision rejected";return false;}staged=c;Decision="Staged only";return true;}
  public bool Apply(long now,bool safeBoundary){if(!safeBoundary){Decision="Safe boundary required";return false;}if(staged==null){Decision="No staged configuration";return false;}if(staged.revision<=highest||!SparkLivePolicy.Validate(staged,now,out _)){staged=null;Decision="Staged configuration no longer valid";return false;}previous=active;active=staged;highest=active.revision;staged=null;Decision="Applied locally";return true;}
  public bool Rollback(long now,bool safeBoundary){if(!safeBoundary){Decision="Safe boundary required";return false;}if(previous==null||!SparkLivePolicy.Validate(previous,now,out _)){Decision="No valid previous configuration";return false;}active=previous;previous=null;staged=null;Decision="Local rollback; high-water revision retained";return true;}
  public void Reset(){active=null;previous=null;staged=null;Decision="Safe defaults; high-water revision retained";}
 }
}
