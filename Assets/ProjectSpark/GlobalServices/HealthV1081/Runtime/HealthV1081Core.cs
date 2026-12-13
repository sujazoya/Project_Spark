#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using UnityEngine;
namespace ProjectSpark.GlobalServices.HealthV1081
{
    public enum Kind { LevelStart, LevelReset, LevelFailed, EvaluatorVerified, NexusSucceeded, NexusFailed, NexusCancelled, NexusTimedOut, NexusAnswered, NexusUnknown, ServiceState }
    [Serializable] public struct NativeRecord { public long sequence; public int seconds, level, durationMs, service, state; public Kind kind; }
    [Serializable] public sealed class NativeSnapshot { public NativeRecord[] entries; public long accepted, overwritten, rejected; }
    public sealed class NativeRing
    {
        readonly NativeRecord[] ring = new NativeRecord[512]; int head, count, lastTime; long seq, rejected;
        public static bool Valid(NativeRecord r)
        {
            if (r.seconds < 0 || r.durationMs < 0 || r.durationMs > 3600000) return false;
            switch (r.kind)
            {
                case Kind.LevelStart: case Kind.LevelReset: case Kind.LevelFailed: case Kind.EvaluatorVerified:
                    return r.level >= 1 && r.level <= 130 && r.service == 0 && r.state == 0;
                case Kind.NexusSucceeded: case Kind.NexusFailed: case Kind.NexusCancelled: case Kind.NexusTimedOut: case Kind.NexusAnswered: case Kind.NexusUnknown:
                    return r.level == 0 && r.service == 0 && r.state == 0;
                case Kind.ServiceState: return r.level == 0 && r.durationMs == 0 && r.service >= 0 && r.service < 24 && r.state >= 0 && r.state <= 7;
                default: return false;
            }
        }
        public bool Add(NativeRecord r)
        {
            if (!Valid(r) || r.seconds < lastTime) { rejected++; return false; }
            lastTime = r.seconds; r.sequence = ++seq; ring[head] = r; head = (head + 1) % ring.Length; if(count < ring.Length) count++; return true;
        }
        public NativeSnapshot Capture()
        {
            var data = new NativeRecord[count]; for(int i=0;i<count;i++) data[i]=ring[(head-count+ring.Length+i)%ring.Length];
            return new NativeSnapshot { entries=data, accepted=seq, overwritten=seq-count, rejected=rejected };
        }
    }
    [Serializable] public sealed class FrameSummary { public int count, stutters, excluded; public float meanMs, p50Ms, p95Ms, p99Ms, maxMs, fps; }
    public sealed class FrameWindow
    {
        readonly float[] frames = new float[2048]; int head,count,excluded;
        public void Exclude() { if(excluded<int.MaxValue) excluded++; }
        public void Add(float milliseconds)
        {
            if(float.IsNaN(milliseconds)||float.IsInfinity(milliseconds)||milliseconds<=0) { Exclude(); return; }
            frames[head]=milliseconds; head=(head+1)%frames.Length; if(count<frames.Length) count++;
        }
        public FrameSummary Capture()
        {
            var s=new FrameSummary { count=count, excluded=excluded }; if(count==0)return s;
            var ordered=new float[count]; double sum=0; for(int i=0;i<count;i++){float v=frames[i];ordered[i]=v;sum+=v;if(v>=50)s.stutters++;}
            Array.Sort(ordered); s.meanMs=(float)(sum/count);s.fps=1000/s.meanMs;s.p50Ms=Percentile(ordered,.5);s.p95Ms=Percentile(ordered,.95);s.p99Ms=Percentile(ordered,.99);s.maxMs=ordered[count-1];return s;
        }
        static float Percentile(float[] values,double p)=>values[Math.Max(0,(int)Math.Ceiling(values.Length*p)-1)];
    }
    [Serializable] public sealed class JournalEnvelope { public string schema="spark.health.journal.v1081", sha256, payload; }
    public static class LocalJournal
    {
        public const int MaxBytes=1048576;
        public static string Hash(string payload) { using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(payload))).Replace("-","").ToLowerInvariant(); }
        public static string Encode(string payload)
        {
            if(string.IsNullOrEmpty(payload)||Encoding.UTF8.GetByteCount(payload)>MaxBytes/2)throw new InvalidDataException("Payload bounds");
            return JsonUtility.ToJson(new JournalEnvelope {payload=payload,sha256=Hash(payload)});
        }
        public static bool TryDecode(string text,out string payload)
        {
            payload=null; if(string.IsNullOrEmpty(text)||Encoding.UTF8.GetByteCount(text)>MaxBytes)return false;
            try { var e=JsonUtility.FromJson<JournalEnvelope>(text);if(e==null||e.schema!="spark.health.journal.v1081"||string.IsNullOrEmpty(e.payload)||e.sha256!=Hash(e.payload))return false;payload=e.payload;return true; }catch{return false;}
        }
        // No account data, no cloud queue. Only the current and previous diagnostic snapshots.
        public static void Save(string path,string payload)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";string backup=path+".bak";
            try { var encoded=Encode(payload);if(Encoding.UTF8.GetByteCount(encoded)>MaxBytes)throw new InvalidDataException("Journal bounds");File.WriteAllText(tmp,encoded,new UTF8Encoding(false));if(File.Exists(path)){ if(Read(path,out _))File.Replace(tmp,path,backup);else { File.Delete(path);File.Move(tmp,path); } }else File.Move(tmp,path); }
            finally { if(File.Exists(tmp))File.Delete(tmp); }
        }
        static bool Read(string path,out string payload){payload=null;try{return File.Exists(path)&&new FileInfo(path).Length<=MaxBytes&&TryDecode(File.ReadAllText(path),out payload);}catch{return false;}}
        public static bool Recover(string path,out string payload,out bool backup){backup=false;if(Read(path,out payload))return true;backup=Read(path+".bak",out payload);return backup;}
    }
}
#endif
