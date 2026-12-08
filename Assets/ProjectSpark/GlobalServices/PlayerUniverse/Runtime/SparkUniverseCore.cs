using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace ProjectSpark.GlobalServices.PlayerUniverse
{
    [Serializable] public sealed class UniverseProgress
    {
        public int schema = 1;
        public string owner = "";
        public int revision;
        public List<int> completed = new List<int>();
    }
    [Serializable] public sealed class UniverseEnvelope
    {
        public string payload;
        public string sha256;
    }
    public sealed class UniverseAchievement
    {
        public readonly string Id, Name, Description;
        public readonly int Level, Count;
        public UniverseAchievement(string id, string name, string description, int level, int count)
        { Id = id; Name = name; Description = description; Level = level; Count = count; }
        public bool IsUnlocked(UniverseProgress p) => UniverseRules.Valid(p) && (Level == 0 ? p.completed.Count >= Count : p.completed.Contains(Level));
    }
    public static class UniverseRules
    {
        public const int MaxLevel = 130; // provisional campaign catalog, verify against installed metadata
        public const int MaxPayload = 32768;
        public static bool ValidOwner(string s) => !string.IsNullOrEmpty(s) && s.Length <= 128 && s.IndexOfAny(new[]{'/', '\\', '\r', '\n', '\0'}) < 0;
        public static bool Valid(UniverseProgress p)
        {
            if (p == null || p.schema != 1 || !ValidOwner(p.owner) || p.revision < 0 || p.completed == null || p.completed.Count > MaxLevel) return false;
            var seen = new HashSet<int>();
            foreach (int level in p.completed) if (level < 1 || level > MaxLevel || !seen.Add(level)) return false;
            return true;
        }
        public static bool AddCompletion(UniverseProgress p, int level)
        {
            if (!Valid(p) || level < 1 || level > MaxLevel || p.revision == int.MaxValue || p.completed.Contains(level)) return false;
            p.completed.Add(level); p.completed.Sort(); p.revision++; return true;
        }
        public static string Hash(string data)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(data))).Replace("-", "").ToLowerInvariant();
        }
        public static string Encode(UniverseProgress p)
        {
            if (!Valid(p)) throw new InvalidDataException("Invalid progression");
            string payload = JsonUtility.ToJson(p);
            if (payload.Length > MaxPayload) throw new InvalidDataException("Payload too large");
            return JsonUtility.ToJson(new UniverseEnvelope { payload = payload, sha256 = Hash(payload) });
        }
        public static UniverseProgress Decode(string json, string owner)
        {
            if (string.IsNullOrEmpty(json) || json.Length > MaxPayload * 2 || !ValidOwner(owner)) throw new InvalidDataException("Invalid envelope");
            var e = JsonUtility.FromJson<UniverseEnvelope>(json);
            if (e == null || string.IsNullOrEmpty(e.payload) || e.payload.Length > MaxPayload || Hash(e.payload) != e.sha256) throw new InvalidDataException("Checksum mismatch");
            var p = JsonUtility.FromJson<UniverseProgress>(e.payload);
            if (!Valid(p) || p.owner != owner) throw new InvalidDataException("Invalid schema or account mismatch");
            return p;
        }
        public static List<UniverseAchievement> Catalog()
        {
            var result = new List<UniverseAchievement>();
            for(int i=1;i<=MaxLevel;i++) result.Add(new UniverseAchievement("level_"+i.ToString("D3"), "Level "+i.ToString("D3"), "Complete level "+i+" (native binding pending)", i, 0));
            foreach(int n in new[]{1,5,10,25,50,75,100,130}) result.Add(new UniverseAchievement("milestone_"+n.ToString("D3"), "Engineer "+n, "Complete "+n+" distinct levels", 0, n));
            result.Add(new UniverseAchievement("motherboard_master_120", "Motherboard Master", "Complete Level 120; official certification binding pending", 120, 0));
            return result;
        }
        public static bool CanReplace(long expected, long actual) => expected >= 0 && expected == actual && actual < long.MaxValue;
    }
    // Isolated projection storage; never accesses native game save files. One writer on Unity main thread.
    public sealed class UniverseStore
    {
        readonly string file, owner;
        public UniverseStore(string root, string owner)
        {
            if (!UniverseRules.ValidOwner(owner)) throw new ArgumentException("Invalid owner");
            this.owner = owner; Directory.CreateDirectory(root); file = Path.Combine(root, UniverseRules.Hash(owner)+".json");
        }
        public UniverseProgress Load()
        {
            if (!File.Exists(file)) { if (File.Exists(file+".bak")) throw new InvalidDataException("Primary missing; explicit recovery required"); return new UniverseProgress { owner = owner }; }
            if (new FileInfo(file).Length > UniverseRules.MaxPayload * 8) throw new InvalidDataException("Oversize file");
            return UniverseRules.Decode(File.ReadAllText(file), owner);
        }
        public void Save(UniverseProgress p, int expectedRevision)
        {
            if (!UniverseRules.Valid(p) || p.owner != owner || expectedRevision == int.MaxValue || p.revision != expectedRevision+1 || Load().revision != expectedRevision) throw new InvalidOperationException("Stale revision or account mismatch");
            string tmp = file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try { File.WriteAllText(tmp, UniverseRules.Encode(p), new UTF8Encoding(false)); if (File.Exists(file)) File.Replace(tmp,file,file+".bak"); else File.Move(tmp,file); }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }
        public UniverseProgress ReadBackup() => UniverseRules.Decode(File.ReadAllText(file+".bak"), owner);
    }
}
