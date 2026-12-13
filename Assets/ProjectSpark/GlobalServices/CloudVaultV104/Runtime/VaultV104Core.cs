using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using ProjectSpark.GlobalServices.NativeProgressionV103;
using ProjectSpark.GlobalServices.PlayerUniverse;
namespace ProjectSpark.GlobalServices.CloudVaultV104
{
    [Serializable] public sealed class VaultSnapshot104
    {
        public int revision;
        public string operation = "";
        public int[] levels = Array.Empty<int>();
    }
    [Serializable] public sealed class VaultPending104
    {
        public VaultSnapshot104 basis, desired;
    }
    [Serializable] public sealed class VaultState104
    {
        public int schema=1, localRevision;
        public bool serverKnown,pendingKnown;
        public string project, owner;
        public VaultSnapshot104 server;
        public VaultPending104 pending;
    }
    [Serializable] public sealed class VaultEnvelope104 { public string payload, sha256; }
    public static class VaultPolicy104
    {
        public const int MaxRevision=1000000, MaxBytes=262144;
        public const string Scope="synthetic-staging-only", Collection="spark_v104_staging_vault";
        public static bool Project(string s) { if(string.IsNullOrEmpty(s)||s.Length<6||s.Length>30||s[0]<'a'||s[0]>'z'||s[s.Length-1]=='-')return false; foreach(char c in s)if(!(c>='a'&&c<='z'||c>='0'&&c<='9'||c=='-'))return false;return true; }
        public static bool Owner(string s) { if(string.IsNullOrEmpty(s)||s.Length>128||s=="."||s=="..")return false;foreach(char c in s)if(!(c>='a'&&c<='z'||c>='A'&&c<='Z'||c>='0'&&c<='9'||c=='_'||c=='-'))return false;return true; }
        public static bool Operation(string s) { if(s==null||s.Length!=32)return false;foreach(char c in s)if(!(c>='a'&&c<='f'||c>='0'&&c<='9'))return false;return true; }
        public static bool Levels(int[] a) { if(a==null||a.Length>130)return false;int last=0;foreach(int n in a){if(n<=last||n>130)return false;last=n;}return true; }
        public static bool Snapshot(VaultSnapshot104 s) => s!=null&&s.revision>=0&&s.revision<=MaxRevision&&Levels(s.levels)&&(s.revision==0?s.operation==""&&s.levels.Length==0:Operation(s.operation));
        public static bool Equal(VaultSnapshot104 a,VaultSnapshot104 b) { if(!Snapshot(a)||!Snapshot(b)||a.revision!=b.revision||a.operation!=b.operation||a.levels.Length!=b.levels.Length)return false;for(int i=0;i<a.levels.Length;i++)if(a.levels[i]!=b.levels[i])return false;return true; }
        public static bool Contains(int[] sup,int[] sub) { if(!Levels(sup)||!Levels(sub))return false;var h=new HashSet<int>(sup);foreach(int n in sub)if(!h.Contains(n))return false;return true; }
        public static int[] Union(int[] a,int[] b) { if(!Levels(a)||!Levels(b))throw new InvalidDataException("Invalid level set");var h=new SortedSet<int>(a);h.UnionWith(b);var result=new int[h.Count];h.CopyTo(result);return result; }
        public static bool Pending(VaultPending104 p)=>p!=null&&Snapshot(p.basis)&&Snapshot(p.desired)&&p.basis.revision<MaxRevision&&p.desired.revision==p.basis.revision+1&&p.desired.operation!=p.basis.operation&&Contains(p.desired.levels,p.basis.levels);
        public static bool State(VaultState104 s,string project,string owner)=>s!=null&&s.schema==1&&s.localRevision>=0&&s.localRevision<int.MaxValue&&Project(project)&&Owner(owner)&&s.project==project&&s.owner==owner&&(s.server==null||Snapshot(s.server))&&(s.pending==null||Pending(s.pending)&&s.server!=null&&s.server.revision>=s.pending.basis.revision&&Contains(s.server.levels,s.pending.basis.levels)&&(s.server.revision!=s.pending.basis.revision||Equal(s.server,s.pending.basis)));
        public static VaultPending104 Queue(VaultSnapshot104 basis,int[] selected,string op) { if(!Snapshot(basis)||basis.revision>=MaxRevision||!Levels(selected)||!Operation(op)||op==basis.operation)throw new InvalidDataException("Invalid queue request");return new VaultPending104{basis=basis,desired=new VaultSnapshot104{revision=basis.revision+1,operation=op,levels=Union(basis.levels,selected)}}; }
        public static string Decision(VaultPending104 p,VaultSnapshot104 remote) { if(!Pending(p)||!Snapshot(remote))return "INVALID";if(Equal(p.desired,remote))return "ALREADY_APPLIED";if(Equal(p.basis,remote))return "WRITE";return "CONFLICT"; }
        public static VaultPending104 Rebase(VaultPending104 p,VaultSnapshot104 remote,string op) { if(!Pending(p)||!Snapshot(remote)||remote.revision<=p.basis.revision||remote.operation==p.desired.operation||op==p.desired.operation||!Contains(remote.levels,p.basis.levels))throw new InvalidOperationException("Fresh advanced remote required");return Queue(remote,p.desired.levels,op); }
        public static bool Gate(bool androidDev,bool adapter,bool approved,bool staging,bool identityLive,bool cloudLive,bool matchingPackage,bool matchingProject,bool signed,bool anonymous,bool busy)=>androidDev&&adapter&&approved&&staging&&identityLive&&cloudLive&&matchingPackage&&matchingProject&&signed&&!anonymous&&!busy;
        public static string Pack(string payload) { if(string.IsNullOrEmpty(payload)||Encoding.UTF8.GetByteCount(payload)>MaxBytes/2)throw new InvalidDataException("Payload size");var text=JsonUtility.ToJson(new VaultEnvelope104{payload=payload,sha256=UniverseRules.Hash(payload)});if(Encoding.UTF8.GetByteCount(text)>MaxBytes)throw new InvalidDataException("Envelope size");return text; }
        public static string Unpack(string text) { if(string.IsNullOrEmpty(text)||Encoding.UTF8.GetByteCount(text)>MaxBytes)throw new InvalidDataException("Envelope size");var env=JsonUtility.FromJson<VaultEnvelope104>(text);if(env==null||string.IsNullOrEmpty(env.payload)||env.sha256!=UniverseRules.Hash(env.payload))throw new InvalidDataException("Checksum mismatch");return env.payload; }
        public static string Read(string path) { using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){if(f.Length>MaxBytes)throw new InvalidDataException("File too large");using(var sr=new StreamReader(f,Encoding.UTF8,true))return sr.ReadToEnd();} }
        public static void Atomic(string file,string text,bool exists) { string dir=Path.GetDirectoryName(file);Directory.CreateDirectory(dir);string tmp=Path.Combine(dir,Path.GetFileNameWithoutExtension(file)+"."+Guid.NewGuid().ToString("N").Substring(0,12)+".tmp");if(Path.DirectorySeparatorChar=='\\'&&(tmp.Length>=260||(file+".bak").Length>=260))throw new PathTooLongException("Vault path length");try{using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){var b=new UTF8Encoding(false).GetBytes(text);f.Write(b,0,b.Length);f.Flush(true);}if(exists)File.Replace(tmp,file,file+".bak");else File.Move(tmp,file);}finally{if(File.Exists(tmp))File.Delete(tmp);} }
    }
    public sealed class VaultStore104
    {
        readonly string root,project,owner,file,key;
        public VaultStore104(string root,string project,string owner) { if(!VaultPolicy104.Project(project)||!VaultPolicy104.Owner(owner))throw new ArgumentException("Account scope");this.root=Path.GetFullPath(root);this.project=project;this.owner=owner;key=UniverseRules.Hash("spark-v104:"+project+":"+owner);file=Path.Combine(this.root,key+".json"); }
        VaultState104 Decode(string path) { var s=JsonUtility.FromJson<VaultState104>(VaultPolicy104.Unpack(VaultPolicy104.Read(path)));if(s!=null){if(!s.serverKnown)s.server=null;if(!s.pendingKnown)s.pending=null;if(s.serverKnown&&s.server==null||s.pendingKnown&&s.pending==null)throw new InvalidDataException("Missing state value");}if(!VaultPolicy104.State(s,project,owner))throw new InvalidDataException("Account state invalid");return s; }
        VaultState104 ReadUnlocked() { if(File.Exists(file))return Decode(file);if(File.Exists(file+".bak")||Directory.GetFiles(root,key+".*.tmp").Length>0)throw new InvalidDataException("Recovery required; primary missing");return new VaultState104{project=project,owner=owner}; }
        FileStream Lock() { Directory.CreateDirectory(root);return new FileStream(Path.Combine(root,key+".lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None); }
        public VaultState104 Load(){using(Lock())return ReadUnlocked();}
        public VaultState104 BackupPreview(){using(Lock())return Decode(file+".bak");}
        public VaultState104 Update(int expected,Action<VaultState104> edit){using(Lock()){var s=ReadUnlocked();if(s.localRevision!=expected||expected>=int.MaxValue-1)throw new InvalidOperationException("Local revision changed");edit(s);s.serverKnown=s.server!=null;s.pendingKnown=s.pending!=null;s.localRevision=expected+1;if(!VaultPolicy104.State(s,project,owner))throw new InvalidDataException("Invalid next state");VaultPolicy104.Atomic(file,VaultPolicy104.Pack(JsonUtility.ToJson(s)),File.Exists(file));return s;}}
    }
    [Serializable] public sealed class GuestDraft104 { public int schema=1;public string authority="LOCAL_GUEST_UNCLAIMED", mapping,ledgerHash,ownerHash,ledgerPayload;public int[] levels; }
    public static class GuestArchive104
    {
        public static GuestDraft104 FromLedger(LedgerV103 ledger,string owner){if(!ProgressionV103Rules.Valid(ledger,owner,ProgressionV103Rules.MapHash)||ledger.records.Count==0)throw new InvalidDataException("No valid guest evidence");var levels=new List<int>();foreach(var row in ledger.records)levels.Add(row.catalogLevel);levels.Sort();return new GuestDraft104{mapping=ledger.mapping,ownerHash=owner,ledgerHash=UniverseRules.Hash(JsonUtility.ToJson(ledger)),ledgerPayload=JsonUtility.ToJson(ledger),levels=levels.ToArray()};}
        public static bool Valid(GuestDraft104 d){if(d==null||d.schema!=1||d.authority!="LOCAL_GUEST_UNCLAIMED"||d.mapping!=ProgressionV103Rules.MapHash||!ProgressionV103Rules.HashValid(d.ownerHash)||!ProgressionV103Rules.HashValid(d.ledgerHash)||!VaultPolicy104.Levels(d.levels)||d.levels.Length==0||string.IsNullOrEmpty(d.ledgerPayload)||UniverseRules.Hash(d.ledgerPayload)!=d.ledgerHash)return false;try{var l=JsonUtility.FromJson<LedgerV103>(d.ledgerPayload);if(!ProgressionV103Rules.Valid(l,d.ownerHash,d.mapping)||l.records.Count!=d.levels.Length)return false;var set=new HashSet<int>(d.levels);foreach(var row in l.records)if(!set.Contains(row.catalogLevel))return false;return true;}catch{return false;}}
        public static void Archive(string root,GuestDraft104 draft){if(!Valid(draft))throw new InvalidDataException("Draft invalid");Directory.CreateDirectory(root);string payload=JsonUtility.ToJson(draft);string file=Path.Combine(root,UniverseRules.Hash(payload)+".json");using(var gate=new FileStream(Path.Combine(root,"archive.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){if(File.Exists(file)){if(VaultPolicy104.Unpack(VaultPolicy104.Read(file))!=payload)throw new InvalidDataException("Archive conflict");return;}if(Directory.GetFiles(root,"*.json").Length>=100)throw new InvalidOperationException("Archive limit; review manually");VaultPolicy104.Atomic(file,VaultPolicy104.Pack(payload),false);}}
    }
}
