using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using ProjectSpark.GlobalServices.Commerce;
using ProjectSpark.GlobalServices.GuardianV105;

namespace ProjectSpark.GlobalServices.CommerceV106 {
    [Serializable] public sealed class DemoOrder106 {
        public string token, product, state;
        public long revision, expiry;
    }
    [Serializable] public sealed class DemoJournal106 {
        public string scope; public long revision;
        public List<DemoOrder106> orders = new List<DemoOrder106>();
    }
    public static class CommerceV106Policy {
        public const string Package = "com.sarabix.spark";
        public static bool PurchaseAllowed => false;
        public static bool GrantAllowed => false;
        public static bool AcknowledgeAllowed => false;
        public static bool RestoreRealAllowed => false;
        public static bool ReadGate(bool androidDevelopment, bool explicitApproval, bool isolatedStore, bool identityReady, bool legacyDisabled, string package) => androidDevelopment && explicitApproval && isolatedStore && identityReady && legacyDisabled && package == Package && !GuardianV105Policy.CommerceAllowed;
        public static bool Identifier(string s) => s != null && System.Text.RegularExpressions.Regex.IsMatch(s, @"\A[a-zA-Z0-9_-]{1,100}\z");
        public static CommerceProduct Product(string id) { foreach(var p in SparkCommercePolicy.Defaults()) if(p.id==id) return p; return null; }
        public static string Hash(string s) { using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", "").ToLowerInvariant(); }
        public static string Scope(string project,string account) { if(!Identifier(project)||!Identifier(account)) throw new ArgumentException("Invalid synthetic owner"); return Hash("V106_SYNTHETIC\n"+project+"\n"+account); }
        public static bool ValidOrder(DemoOrder106 o) {
            if(o==null || !Identifier(o.token) || !o.token.StartsWith("demo_",StringComparison.Ordinal) || o.revision<1 || o.revision>1000000000) return false;
            var p=Product(o.product); if(p==null) return false;
            if(o.state!="pending" && o.state!="active" && o.state!="grace" && o.state!="cancelled" && o.state!="expired" && o.state!="revoked") return false;
            if(p.kind==CommerceKind.Permanent) return o.expiry==0 && (o.state=="pending" || o.state=="active" || o.state=="revoked");
            return o.expiry>=0 && o.expiry<=253402300799L && ((o.state=="pending" || o.state=="revoked") || o.expiry>0);
        }
        public static bool ValidJournal(DemoJournal106 j,string scope) {
            if(j==null || scope==null || scope.Length!=64 || j.scope!=scope || j.revision<0 || j.revision>1000000000 || j.orders==null || j.orders.Count>256 || (j.revision==0)!=(j.orders.Count==0) || j.orders.Count>j.revision) return false;
            var seen=new HashSet<string>(StringComparer.Ordinal); foreach(var o in j.orders) if(!ValidOrder(o)||!seen.Add(o.token))return false; return true;
        }
        public static string Apply(DemoJournal106 j,string scope,DemoOrder106 o) {
            if(!ValidJournal(j,scope)||!ValidOrder(o))return "INVALID";
            for(int i=0;i<j.orders.Count;i++) {var old=j.orders[i]; if(old.token!=o.token)continue;
                if(old.product!=o.product)return "PRODUCT_CONFLICT";
                if(o.revision<old.revision)return "STALE";
                if(o.revision==old.revision)return JsonUtility.ToJson(old)==JsonUtility.ToJson(o)?"DUPLICATE":"REVISION_CONFLICT";
                if(old.state=="revoked" && o.state!="revoked")return "REVOKED_TERMINAL";
                if(j.revision>=1000000000)return "CAPACITY";
                j.orders[i]=JsonUtility.FromJson<DemoOrder106>(JsonUtility.ToJson(o));j.revision++;return "UPDATED";
            }
            if(j.orders.Count>=256||j.revision>=1000000000)return "CAPACITY";
            j.orders.Add(JsonUtility.FromJson<DemoOrder106>(JsonUtility.ToJson(o)));j.revision++;return "ADDED";
        }
        public static bool PreviewAccess(DemoOrder106 o,long now) {
            if(!ValidOrder(o)||now<0)return false; var p=Product(o.product);
            if(p.kind==CommerceKind.Permanent)return o.state=="active";
            return o.expiry>now && (o.state=="active"||o.state=="grace"||o.state=="cancelled");
        }
        public static string[] PreviewEntitlements(DemoJournal106 j,string scope,long now) {
            if(!ValidJournal(j,scope))return new string[0]; var set=new SortedSet<string>(StringComparer.Ordinal);
            foreach(var o in j.orders) if(PreviewAccess(o,now))set.Add(Product(o.product).entitlement);
            var result=new string[set.Count];set.CopyTo(result);return result;
        }
    }
    // Synthetic orders only. No purchase receipts, tokens, Firebase UIDs, or actual entitlements.
    public sealed class DemoStore106 {
        readonly string scope,path; const int Limit=262144;
        [Serializable] sealed class Envelope { public string payload,sha256; }
        public DemoStore106(string root,string project,string account){scope=CommerceV106Policy.Scope(project,account); Directory.CreateDirectory(root);path=Path.Combine(root,scope+".json");}
        public string Scope=>scope;
        public string FilePath=>path;
        DemoJournal106 Read(string file) {
            if(new FileInfo(file).Length>Limit)throw new InvalidDataException("Oversize journal");
            var e=JsonUtility.FromJson<Envelope>(File.ReadAllText(file));if(e==null||e.payload==null||CommerceV106Policy.Hash(e.payload)!=e.sha256)throw new InvalidDataException("Checksum mismatch");
            var j=JsonUtility.FromJson<DemoJournal106>(e.payload);if(!CommerceV106Policy.ValidJournal(j,scope))throw new InvalidDataException("Scope or structure mismatch");return j;
        }
        DemoJournal106 LoadCore(){if(File.Exists(path))return Read(path);if(File.Exists(path+".bak"))throw new InvalidDataException("Primary missing; inspect backup");return new DemoJournal106{scope=scope};}
        FileStream Lock()=>new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        public DemoJournal106 Load(){using(Lock())return LoadCore();}
        public DemoJournal106 InspectBackup(){using(Lock())return Read(path+".bak");}
        public string Append(long expected,DemoOrder106 order) {
            using(Lock()) {var j=LoadCore();if(j.revision!=expected)return "LOCAL_REVISION_CONFLICT";string result=CommerceV106Policy.Apply(j,scope,order);if(result!="ADDED"&&result!="UPDATED")return result;
                string payload=JsonUtility.ToJson(j), tmp=Path.Combine(Path.GetDirectoryName(path),"t_"+Guid.NewGuid().ToString("N"));
                try {var data=Encoding.UTF8.GetBytes(JsonUtility.ToJson(new Envelope{payload=payload,sha256=CommerceV106Policy.Hash(payload)}));if(data.Length>Limit)throw new InvalidDataException("Oversize journal");
                    using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(data,0,data.Length);f.Flush(true);}
                    if(File.Exists(path))File.Replace(tmp,path,path+".bak");else File.Move(tmp,path);
                } finally {if(File.Exists(tmp))File.Delete(tmp);}return result;
            }
        }
    }
}
