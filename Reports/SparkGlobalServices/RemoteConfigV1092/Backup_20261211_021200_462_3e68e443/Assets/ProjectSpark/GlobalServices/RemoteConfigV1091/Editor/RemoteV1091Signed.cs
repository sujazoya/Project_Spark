using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ProjectSpark.GlobalServices.RemoteConfigV109;
using ProjectSpark.GlobalServices.GuardianV105;
namespace ProjectSpark.GlobalServices.RemoteConfigV1091
{
    // Offline verification only. No key provisioning, network, SDK initialization or game authority.
    public static class RemoteV1091Signed
    {
        public const int MaxBytes=8192;
        public const long MaxLifetime=86400;
        public static bool GatesClosed => !RemoteV109State.LiveDeliveryAllowed && !GuardianV105Policy.CommerceAllowed && !GuardianV105Policy.RewardAllowed && !GuardianV105Policy.NativeUploadAllowed && !GuardianV105Policy.CloudRestoreAllowed && !GuardianV105Policy.CompetitiveAllowed;
        public sealed class Candidate
        {
            public readonly RemoteV109Config Config; public readonly long Issued,Expires;
            internal Candidate(RemoteV109Config config,long issued,long expires){Config=config;Issued=issued;Expires=expires;}
            public bool Current(long now)=>now>=Issued&&now<Expires;
        }
        public static string Fingerprint(byte[] modulus){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(modulus)).Replace("-","").ToLowerInvariant();}
        static bool B64(string s,int max,out byte[] bytes){bytes=null;if(string.IsNullOrEmpty(s)||s.Length>max*2)return false;try{bytes=Convert.FromBase64String(s);return bytes.Length<=max&&Convert.ToBase64String(bytes)==s;}catch(FormatException){return false;}}
        static bool Number(string s,out long n)=>long.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out n)&&n>=0&&n.ToString(CultureInfo.InvariantCulture)==s;
        // Exactly six signed lines followed by signature, no CR, no alternate spellings.
        public static string Message(string project,long issued,long expires,string payload64)=>"spark.remote.signed.v1091\npackage="+GuardianV105Policy.Package+"\nenvironment=development\nproject="+project+"\nissued="+issued.ToString(CultureInfo.InvariantCulture)+"\nexpires="+expires.ToString(CultureInfo.InvariantCulture)+"\npayload="+payload64+"\n";
        public static bool Verify(string raw,string modulus64,string pin,string project,string production,long now,int watermark,out Candidate candidate,out string reason)
        {
            candidate=null;reason="Invalid trust or envelope";
            if(!GatesClosed||!GuardianV105Policy.DistinctProjects(project,production)||!B64(modulus64,512,out var mod)||mod.Length<256||mod[0]<128||(mod[mod.Length-1]&1)==0||Fingerprint(mod)!=pin)return false;
            if(string.IsNullOrEmpty(raw)||raw.Length>MaxBytes||now<0||watermark<0)return false;
            foreach(char ch in raw)if(ch!='\n'&&(ch<32||ch>126))return false;
            var l=raw.Split('\n');if(l.Length!=9||l[8]!=""||l[0]!="spark.remote.signed.v1091"||l[1]!="package="+GuardianV105Policy.Package||l[2]!="environment=development"||l[3]!="project="+project||!l[4].StartsWith("issued=",StringComparison.Ordinal)||!l[5].StartsWith("expires=",StringComparison.Ordinal)||!l[6].StartsWith("payload=",StringComparison.Ordinal)||!l[7].StartsWith("signature=",StringComparison.Ordinal))return false;
            if(!Number(l[4].Substring(7),out long issued)||!Number(l[5].Substring(8),out long expires)||issued>now||expires<=now||expires-issued>MaxLifetime){reason="Expired or invalid validity window";return false;}
            string p=l[6].Substring(8);if(!B64(p,2048,out var payload)||!B64(l[7].Substring(10),512,out var sig)||sig.Length!=mod.Length)return false;
            try{
                using(var rsa=RSA.Create()){
                    rsa.ImportParameters(new RSAParameters{Modulus=mod,Exponent=new byte[]{1,0,1}});
                    if(!rsa.VerifyData(Encoding.ASCII.GetBytes(Message(project,issued,expires,p)),sig,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1)){reason="Signature rejected";return false;}
                }
                string text=new UTF8Encoding(false,true).GetString(payload);
                if(!RemoteV109Config.TryParse(text,out var cfg,out reason))return false;
                if(cfg.Revision<=watermark){reason="Stale signed candidate";return false;}
                candidate=new Candidate(cfg,issued,expires);reason="Signed development candidate verified; not activated";return true;
            }catch(Exception ex) when(ex is CryptographicException||ex is ArgumentException||ex is NotSupportedException){reason="Verification unavailable or invalid";return false;}
        }
    }
}
