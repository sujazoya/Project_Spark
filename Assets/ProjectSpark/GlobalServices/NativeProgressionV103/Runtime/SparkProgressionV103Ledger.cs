using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ProjectSpark.GlobalServices.PlayerUniverse;
using UnityEngine;

namespace ProjectSpark.GlobalServices.NativeProgressionV103
{
    [Serializable] public sealed class CompletionV103
    {
        public int catalogLevel, nativeIndex, topology, solveRevision, evaluatorRevision, targetCount, satisfiedCount;
        public string stableId, attemptId;
    }
    [Serializable] public sealed class LedgerV103
    {
        public int schema = 1, revision;
        public string owner, mapping;
        public List<CompletionV103> records = new List<CompletionV103>();
    }
    [Serializable] public sealed class LedgerEnvelopeV103 { public string payload, sha256; }
    public static class ProgressionV103Rules
    {
        public const string MapHash = "efb152028db672555b2e379e46d054381b72e9dba9eea74b221b0ea984518eb5";
        public const int MaxBytes = 262144;
        static readonly string[] ExpectedIds = new string[] { "LEVEL_01", "LEVEL_02", "LEVEL_03", "level_04", "level_05", "level_06", "level_07", "level_08", "level_09", "level_10", "level_11", "level_12", "level_13", "level_14", "level_15", "level_16", "level_17", "level_18", "level_19", "level_20", "level_21", "level_22", "level_23", "level_24", "level_25", "level_26", "level_27", "level_28", "level_29", "level_30", "level_31", "level_32", "level_33", "level_34", "level_35", "level_36", "level_37", "level_38", "level_39", "level_40", "level_41", "level_42", "level_43", "level_44", "level_45", "level_46", "level_47", "level_48", "level_49", "level_50", "level_51", "level_52", "level_53", "level_54", "level_55", "level_56", "level_57", "level_58", "level_59", "level_60", "level_61", "level_62", "level_63", "level_64", "level_65", "level_66", "level_67", "level_68", "level_69", "level_70", "level_71", "level_72", "level_73", "level_74", "level_75", "level_76", "level_77", "level_78", "level_79", "level_80", "level_81", "level_82", "level_83", "level_84", "level_85", "level_86", "level_87", "level_88", "level_89", "level_90", "level_91", "level_92", "level_93", "level_94", "level_95", "level_96", "level_97", "level_98", "level_99", "level_100", "level_101_hidden_layers", "level_102_signal_phantom", "level_103_power_core", "level_104_memory_matrix", "level_105", "level_106", "level_107", "level_108", "level_109", "level_110", "level_111", "level_112", "level_113", "level_114", "level_115", "level_116", "level_117", "level_118", "level_119", "level_120", "level_121", "level_122", "level_123", "level_124", "level_125", "level_126", "level_127", "level_128", "level_129", "level_130" };
        public static string ExpectedId(int n) => n>=1 && n<=130 ? ExpectedIds[n-1] : "";
        public static bool HashValid(string s) { if (s == null || s.Length != 64) return false; foreach(char c in s) if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false; return true; }
        public static string GuestOwner(string guest, bool cloudReady, bool busy, string uid)
        {
            if (cloudReady || busy || !string.IsNullOrEmpty(uid) || guest == null || !guest.StartsWith("local-", StringComparison.Ordinal) || !Guid.TryParseExact(guest.Substring(6), "N", out _)) return "";
            return UniverseRules.Hash("spark-v103:local-guest:" + guest);
        }
        public static bool EvidenceValid(CompletionV103 e) => e != null && e.catalogLevel >= 1 && e.catalogLevel <= 130 && e.nativeIndex == e.catalogLevel-1 && e.stableId == ExpectedId(e.catalogLevel) && Guid.TryParseExact(e.attemptId,"N",out _) && e.topology >= 0 && e.solveRevision >= 0 && e.solveRevision == e.evaluatorRevision && e.targetCount > 0 && e.satisfiedCount == e.targetCount;
        public static bool MayRecord(bool hook, bool observedStart, bool sameSession, bool mapping, bool currentEvaluation, bool solverReady, bool nativeComplete, bool fault, bool targetProof) => hook && observedStart && sameSession && mapping && currentEvaluation && solverReady && nativeComplete && !fault && targetProof;
        public static bool Valid(LedgerV103 l, string owner, string map)
        {
            if(l == null || l.schema != 1 || !HashValid(owner) || l.owner != owner || map != MapHash || l.mapping != map || l.records == null || l.records.Count > 130 || l.revision != l.records.Count) return false;
            var levels = new HashSet<int>(); var slots = new HashSet<int>(); var ids = new HashSet<string>(StringComparer.Ordinal); var attempts = new HashSet<string>(StringComparer.Ordinal);
            foreach(var e in l.records) if(!EvidenceValid(e) || !levels.Add(e.catalogLevel) || !slots.Add(e.nativeIndex) || !ids.Add(e.stableId) || !attempts.Add(e.attemptId)) return false;
            return true;
        }
        public static bool Add(LedgerV103 l, CompletionV103 e, string owner, string map)
        {
            if(!Valid(l,owner,map) || !EvidenceValid(e) || l.records.Count >= 130) return false;
            foreach(var prior in l.records) if(prior.catalogLevel==e.catalogLevel || prior.nativeIndex==e.nativeIndex || prior.stableId==e.stableId || prior.attemptId==e.attemptId) return false;
            l.records.Add(e); l.revision++; return true;
        }
        public static string[] Achievements(LedgerV103 l)
        {
            var levels = new List<int>(); foreach(var e in l.records) levels.Add(e.catalogLevel);
            return ProjectSpark.GlobalServices.NativeProgression.NativeProjectionRules.LocalAchievements(levels);
        }
    }
    public sealed class ProgressionV103Store
    {
        readonly string root, owner, map, key, compactName, legacyName;
        public string LastStage { get; private set; } = "Not started";
        public int LastPathLength { get; private set; }
        public static string CompactFileName(string owner, string map) => UniverseRules.Hash("spark-v103-ledger:"+owner+":"+map)+".json";
        public ProgressionV103Store(string root,string owner,string map)
        {
            if(!ProgressionV103Rules.HashValid(owner) || map!=ProgressionV103Rules.MapHash || string.IsNullOrWhiteSpace(root)) throw new ArgumentException("Invalid local scope");
            this.root=Path.GetFullPath(root); this.owner=owner; this.map=map;
            compactName=CompactFileName(owner,map); key=Path.GetFileNameWithoutExtension(compactName); legacyName=owner+"-"+map+".json";
        }
        void Stage(string name,string path)
        {
            LastStage=name; LastPathLength=path.Length;
            // Stay below the traditional Windows MAX_PATH limit, including the terminating NUL.
            if(Path.DirectorySeparatorChar=='\\' && path.Length>=260) throw new PathTooLongException("Ledger path exceeds compatibility limit");
        }
        string ResolvePrimary(out bool exists)
        {
            exists=false; Stage("enumerate ledger directory",root);
            string[] paths;
            try { paths=Directory.GetFiles(root); }
            catch(DirectoryNotFoundException) { return Path.Combine(root,compactName); }
            bool compact=false,legacy=false,recovery=false;
            foreach(string p in paths)
            {
                string n=Path.GetFileName(p);
                if(string.Equals(n,compactName,StringComparison.OrdinalIgnoreCase)) compact=true;
                else if(string.Equals(n,legacyName,StringComparison.OrdinalIgnoreCase)) legacy=true;
                else if(n.StartsWith(legacyName+".bak.",StringComparison.OrdinalIgnoreCase) || n.StartsWith(key+".bak.",StringComparison.OrdinalIgnoreCase) || n.StartsWith(legacyName+".",StringComparison.OrdinalIgnoreCase) && n.EndsWith(".tmp",StringComparison.OrdinalIgnoreCase) || n.StartsWith(key+".",StringComparison.OrdinalIgnoreCase) && n.EndsWith(".tmp",StringComparison.OrdinalIgnoreCase)) recovery=true;
            }
            if(compact && legacy) throw new InvalidDataException("Two ledger primaries; manual recovery required");
            if(!compact && !legacy && recovery) throw new InvalidDataException("Primary missing; review recovery files");
            exists=legacy||compact; return Path.Combine(root,legacy?legacyName:compactName);
        }
        LedgerV103 LoadFile(string file,bool exists)
        {
            Stage("read primary",file);
            if(!exists) return new LedgerV103{owner=owner,mapping=map};
            if(new FileInfo(file).Length>ProgressionV103Rules.MaxBytes) throw new InvalidDataException("Ledger oversized");
            var envelope=JsonUtility.FromJson<LedgerEnvelopeV103>(File.ReadAllText(file));
            if(envelope==null || string.IsNullOrEmpty(envelope.payload) || UniverseRules.Hash(envelope.payload)!=envelope.sha256) throw new InvalidDataException("Ledger checksum mismatch");
            var l=JsonUtility.FromJson<LedgerV103>(envelope.payload);
            if(!ProgressionV103Rules.Valid(l,owner,map)) throw new InvalidDataException("Ledger scope or content invalid");
            return l;
        }
        public LedgerV103 Load() { string file=ResolvePrimary(out bool exists); return LoadFile(file,exists); }
        public bool Append(CompletionV103 e)
        {
            Stage("create ledger directory",root); Directory.CreateDirectory(root);
            string lockPath=Path.Combine(root,key+".lock"); Stage("acquire ledger lock",lockPath);
            using(var gate=new FileStream(lockPath,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
            {
                string file=ResolvePrimary(out bool exists); var l=LoadFile(file,exists); if(!ProgressionV103Rules.Add(l,e,owner,map)) return false;
                string payload=JsonUtility.ToJson(l), encoded=JsonUtility.ToJson(new LedgerEnvelopeV103{payload=payload,sha256=UniverseRules.Hash(payload)});
                if(Encoding.UTF8.GetByteCount(encoded)>ProgressionV103Rules.MaxBytes) throw new InvalidDataException("Ledger oversized");
                string suffix=Guid.NewGuid().ToString("N"), tmp=Path.Combine(root,key+"."+suffix+".tmp"), backup=Path.Combine(root,key+".bak."+suffix);
                Stage("prepare temporary file",tmp); Stage("prepare backup file",backup);
                try
                {
                    Stage("write temporary file",tmp); File.WriteAllText(tmp,encoded,new UTF8Encoding(false));
                    Stage("commit primary",file); if(exists) File.Replace(tmp,file,backup); else File.Move(tmp,file);
                }
                finally { if(File.Exists(tmp)) File.Delete(tmp); }
                LastStage="committed"; return true;
            }
        }
    }
}
