using System;
using System.Globalization;
using System.IO;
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
        // Exactly seven signed lines followed by signature, no CR, no alternate spellings.
        public static string Message(string project,long issued,long expires,string payload64)=>"spark.remote.signed.v1091\npackage="+GuardianV105Policy.Package+"\nenvironment=development\nproject="+project+"\nissued="+issued.ToString(CultureInfo.InvariantCulture)+"\nexpires="+expires.ToString(CultureInfo.InvariantCulture)+"\npayload="+payload64+"\n";
        public static bool Verify(string raw,string modulus64,string pin,string project,string production,long now,int watermark,out Candidate candidate,out string reason)
        {
            candidate=null;reason="Production gate closed requirement failed";
            if(!GatesClosed)return false;
            reason="Invalid or identical project IDs";if(!GuardianV105Policy.DistinctProjects(project,production))return false;
            reason="Invalid public modulus (2048-4096 bits required)";
            if(!B64(modulus64,512,out var mod)||mod.Length<256||mod[0]<128||(mod[mod.Length-1]&1)==0)return false;
            reason="Public key pin mismatch";if(Fingerprint(mod)!=pin)return false;
            reason="Invalid envelope structure";
            if(string.IsNullOrEmpty(raw)||raw.Length>MaxBytes||now<0||watermark<0)return false;
            foreach(char ch in raw)if(ch!='\n'&&(ch<32||ch>126))return false;
            var l=raw.Split('\n');if(l.Length!=9||l[8]!=""||l[0]!="spark.remote.signed.v1091"||l[1]!="package="+GuardianV105Policy.Package||l[2]!="environment=development"||l[3]!="project="+project||!l[4].StartsWith("issued=",StringComparison.Ordinal)||!l[5].StartsWith("expires=",StringComparison.Ordinal)||!l[6].StartsWith("payload=",StringComparison.Ordinal)||!l[7].StartsWith("signature=",StringComparison.Ordinal))return false;
            if(!Number(l[4].Substring(7),out long issued)||!Number(l[5].Substring(8),out long expires)||issued>now||expires<=now||expires-issued>MaxLifetime){reason="Expired or invalid validity window";return false;}
            reason="Invalid payload or signature encoding";string p=l[6].Substring(8);if(!B64(p,2048,out var payload)||!B64(l[7].Substring(10),512,out var sig)||sig.Length!=mod.Length)return false;
            try{
                using(var rsa=new RSACryptoServiceProvider(mod.Length*8)){
                    rsa.PersistKeyInCsp=false;
                    rsa.ImportParameters(new RSAParameters{Modulus=mod,Exponent=new byte[]{1,0,1}});
                    if(!rsa.VerifyData(Encoding.ASCII.GetBytes(Message(project,issued,expires,p)), "2.16.840.1.101.3.4.2.1", sig)){reason="Signature rejected";return false;}
                }
                string text=new UTF8Encoding(false,true).GetString(payload);
                if(!RemoteV109Config.TryParse(text,out var cfg,out reason))return false;
                if(cfg.Revision<=watermark){reason="Stale signed candidate";return false;}
                candidate=new Candidate(cfg,issued,expires);reason="Signed development candidate verified; not activated";return true;
            }catch(Exception ex) when(ex is CryptographicException||ex is ArgumentException||ex is NotSupportedException){reason="Verification unavailable or invalid: "+ex.GetType().Name;return false;}
        }
    }

    // Local monotonic journal. Hash chain detects corruption, not hostile disk rewriting.
    internal static class RemoteV1093Ledger
    {
        const string Header="spark.remote.signed.ledger.v1093\n";
        const int MaxBytes=1048576;
        internal static string Digest(string text){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","").ToLowerInvariant();}
        static bool Decode(string raw,out int high,out string tail){
            high=0;tail=Digest(Header);
            if(raw==null||raw.Length>MaxBytes||!raw.StartsWith(Header,StringComparison.Ordinal)||!raw.EndsWith("\n",StringComparison.Ordinal))return false;
            var lines=raw.Substring(Header.Length).Split('\n');
            for(int i=0;i<lines.Length-1;i++){
                var p=lines[i].Split('|');
                if(p.Length!=3||!int.TryParse(p[0],NumberStyles.None,CultureInfo.InvariantCulture,out int rev)||rev<=high||rev>1000000000||rev.ToString(CultureInfo.InvariantCulture)!=p[0]||p[1].Length!=64)return false;
                foreach(char ch in p[1])if(!(ch>='0'&&ch<='9'||ch>='a'&&ch<='f'))return false;
                string expected=Digest(tail+"|"+p[0]+"|"+p[1]);if(p[2]!=expected)return false;
                high=rev;tail=expected;
            }
            return true;
        }
        static string ReadStream(FileStream fs){if(fs.Length>MaxBytes)throw new InvalidDataException("Ledger size limit");fs.Position=0;using(var reader=new StreamReader(fs,new UTF8Encoding(false,true),false,4096,true))return reader.ReadToEnd();}
        internal static bool Read(string path,out int high,out string status){
            high=0;status="UNAVAILABLE";
            try{
                if(!File.Exists(path)){status="UNINITIALIZED";return true;}
                using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                    if(!Decode(ReadStream(fs),out high,out _)){high=0;status="INVALID_READ_ONLY";return false;}
                }
                status="VALID";return true;
            }catch(Exception e){high=0;status="READ_DENIED_"+e.GetType().Name;return false;}
        }
        internal static bool Commit(string path,int rev,string envelopeHash,out string status){
            status="DENIED";
            if(rev<1||rev>1000000000||envelopeHash==null||envelopeHash.Length!=64)return false;
            foreach(char c in envelopeHash)if(!(c>='0'&&c<='9'||c>='a'&&c<='f'))return false;
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                bool created=false;FileStream fs;
                try{fs=new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None);created=true;}
                catch(IOException){fs=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None);}
                using(fs){
                    if(created){var header=Encoding.UTF8.GetBytes(Header);fs.Write(header,0,header.Length);fs.Flush(true);}
                    if(!Decode(ReadStream(fs),out int high,out string tail)){status="INVALID_READ_ONLY";return false;}
                    if(rev<=high){status="STALE_REVISION";return false;}
                    string r=rev.ToString(CultureInfo.InvariantCulture);string line=r+"|"+envelopeHash+"|"+Digest(tail+"|"+r+"|"+envelopeHash)+"\n";
                    var bytes=Encoding.UTF8.GetBytes(line);if(fs.Length+bytes.Length>MaxBytes){status="CAPACITY_READ_ONLY";return false;}
                    fs.Position=fs.Length;fs.Write(bytes,0,bytes.Length);fs.Flush(true);
                    if(!Decode(ReadStream(fs),out int saved,out _)||saved!=rev){status="COMMIT_UNVERIFIED";return false;}
                }
                status="COMMITTED";return true;
            }catch(Exception e){status="WRITE_DENIED_"+e.GetType().Name;return false;}
        }
    }
}
