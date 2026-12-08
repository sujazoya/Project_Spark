using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using UnityEngine;
using ProjectSpark.Gameplay;
using ProjectSpark.GlobalServices.NativeProgression;
using ProjectSpark.GlobalServices.PlayerUniverse;

namespace ProjectSpark.GlobalServices.CloudVault
{
    [Serializable] public sealed class VaultSnapshot
    {
        public int schema=1;
        public string scope="device-local-unclaimed", campaign="ProjectSparkAcademy", mapping, capturedUtc;
        public string[] completed=Array.Empty<string>();
    }
    [Serializable] public sealed class VaultEnvelope { public string payload, checksum; }
    public static class VaultRules
    {
        public const int Limit=65536;
        public static bool Hex(string s,int length) { if(s==null||s.Length!=length)return false; foreach(char c in s) if(!((c>='0'&&c<='9')||(c>='a'&&c<='f')))return false; return true; }
        public static bool Valid(VaultSnapshot v, SparkNativeCampaignMap map)
        {
            if(v==null||v.schema!=1||v.scope!="device-local-unclaimed"||v.campaign!="ProjectSparkAcademy"||!map||map.campaignId!=v.campaign||map.entries==null||map.entries.Length!=130||!Hex(v.mapping,64)||v.mapping!=map.approvedFingerprint||v.mapping!=NativeProjectionRules.Fingerprint(map.campaignId,map.entries)||v.completed==null||v.completed.Length>130||!DateTimeOffset.TryParseExact(v.capturedUtc,"O",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out _))return false;
            var allowed=new HashSet<string>(StringComparer.Ordinal);var slots=new HashSet<int>();var numbers=new HashSet<int>();
            foreach(var row in map.entries)if(row==null||string.IsNullOrEmpty(row.stableId)||row.stableId.Length>128||row.nativeIndex<0||!slots.Add(row.nativeIndex)||row.catalogLevel<1||row.catalogLevel>130||!numbers.Add(row.catalogLevel)||!allowed.Add(row.stableId))return false;
            var seen=new HashSet<string>(StringComparer.Ordinal);foreach(var s in v.completed)if(s==null||!allowed.Contains(s)||!seen.Add(s))return false;
            return true;
        }
        public static VaultSnapshot Capture(LevelGamePlayManager manager,SparkNativeCampaignMap map)
        {
            if(!Application.isPlaying||!manager||!map||!manager.LevelProgression)throw new InvalidOperationException("Play Mode, manager and approved map required");
            var p=manager.LevelProgression;
            if(p.LevelManager!=manager||p.LevelCount!=manager.LevelCount)throw new InvalidOperationException("Progression not initialized");
            var actual=NativeProjectionRules.Capture(manager,out string campaign);
            if(!NativeProjectionRules.Validate(map.campaignId,map.entries,campaign,actual,out string reason))throw new InvalidOperationException(reason);
            var done=new List<string>(); foreach(var row in map.entries)if(p.IsCompleted(row.nativeIndex))done.Add(row.stableId);done.Sort(StringComparer.Ordinal);
            var snapshot=new VaultSnapshot{mapping=map.approvedFingerprint,capturedUtc=DateTimeOffset.UtcNow.ToString("O"),completed=done.ToArray()};
            if(!Valid(snapshot,map))throw new InvalidOperationException("Mapping not approved or changed");return snapshot;
        }
        public static string Pack(string payload) { if(string.IsNullOrEmpty(payload)||payload.Length>Limit)throw new InvalidDataException("Payload size"); return JsonUtility.ToJson(new VaultEnvelope{payload=payload,checksum=UniverseRules.Hash(payload)}); }
        public static string Unpack(string json) { if(string.IsNullOrEmpty(json)||json.Length>Limit*2)throw new InvalidDataException("Envelope size");var e=JsonUtility.FromJson<VaultEnvelope>(json);if(e==null||string.IsNullOrEmpty(e.payload)||e.payload.Length>Limit||UniverseRules.Hash(e.payload)!=e.checksum)throw new InvalidDataException("Checksum mismatch");return e.payload; }
        public static string ReadBounded(string path) { if(new FileInfo(path).Length>Limit*8)throw new InvalidDataException("File too large");return File.ReadAllText(path); }
        public static void Atomic(string path,string text,bool replace)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try { File.WriteAllText(tmp,text,new UTF8Encoding(false)); if(replace&&File.Exists(path))File.Replace(tmp,path,path+".bak");else File.Move(tmp,path); }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
        public static string Archive(VaultSnapshot s,SparkNativeCampaignMap map,string root)
        {
            if(!Valid(s,map))throw new InvalidDataException("Invalid device snapshot");Directory.CreateDirectory(root);
            if(Directory.GetFiles(root,"native_*.json").Length>=20)throw new InvalidOperationException("20 snapshot limit; review/archive older files manually");
            string path=Path.Combine(root,"native_"+Guid.NewGuid().ToString("N")+".json");Atomic(path,Pack(JsonUtility.ToJson(s)),false);return path;
        }
        public static VaultSnapshot Preview(string path,SparkNativeCampaignMap map)
        { var s=JsonUtility.FromJson<VaultSnapshot>(Unpack(ReadBounded(path)));if(!Valid(s,map))throw new InvalidDataException("Invalid snapshot or changed map");return s; }
    }
    [Serializable] public sealed class VaultPending
    {
        public int schema=1, sample;
        public string owner, project, operation;
        public long expected;
    }
    public static class VaultQueue
    {
        public static bool Valid(VaultPending p,string uid,string project)=>p!=null&&p.schema==1&&UniverseRules.ValidOwner(uid)&&p.owner==uid&&!string.IsNullOrWhiteSpace(project)&&p.project==project&&VaultRules.Hex(p.operation,32)&&p.expected>=0&&p.expected<long.MaxValue&&p.sample>=0&&p.sample<=130;
        public static string PathFor(string root,string uid,string project)=>Path.Combine(root,UniverseRules.Hash(project+"\n"+uid)+".json");
        public static VaultPending Read(string root,string uid,string project)
        {string path=PathFor(root,uid,project);if(!File.Exists(path))return null;var p=JsonUtility.FromJson<VaultPending>(VaultRules.Unpack(VaultRules.ReadBounded(path)));if(!Valid(p,uid,project))throw new InvalidDataException("Queue owner/project mismatch");return p;}
        public static void Enqueue(string root,VaultPending p)
        {if(p==null||!Valid(p,p.owner,p.project))throw new InvalidDataException("Invalid queue");VaultRules.Atomic(PathFor(root,p.owner,p.project),VaultRules.Pack(JsonUtility.ToJson(p)),false);}
        public static void Clear(string root,VaultPending p)
        {if(p==null||!Valid(p,p.owner,p.project))throw new InvalidDataException("Invalid queue");var current=Read(root,p.owner,p.project);if(current==null||current.operation!=p.operation)throw new InvalidOperationException("Queue changed");File.Delete(PathFor(root,p.owner,p.project));}
        public static bool CanWrite(VaultPending p,long current)=>p!=null&&current>=0&&current<long.MaxValue&&p.expected==current;
        public static bool AlreadyApplied(VaultPending p,long current,string operation,int sample)=>p!=null&&p.expected<long.MaxValue&&current==p.expected+1&&operation==p.operation&&sample==p.sample;
    }
}
