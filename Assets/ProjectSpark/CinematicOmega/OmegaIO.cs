#if UNITY_EDITOR
using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Text;
using System.Runtime.InteropServices;
using UnityEngine;
namespace ProjectSpark.CinematicOmega
{
    public static class OmegaIO
    {
        public static string Safe(string s) { s = Regex.Replace(s ?? "unknown", "[^a-zA-Z0-9_-]", "_"); return s.Length > 100 ? s.Substring(0,100) : s; }
        public static string Hash(string s) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(s ?? ""))).Replace("-", "").Substring(0,16).ToLowerInvariant(); }
        public static string DefaultRoot => Environment.GetEnvironmentVariable("SPARK_OMEGA_OUTPUT_ROOT") ??
            Path.Combine(Directory.GetParent(Path.GetDirectoryName(Application.dataPath)).FullName, "Cinematic_OMEGA_Output");
        public static string Root(string path)
        {
            string p = Path.GetFullPath(string.IsNullOrWhiteSpace(path) ? DefaultRoot : path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string project = Path.GetFullPath(Path.GetDirectoryName(Application.dataPath)).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (p.Equals(project, StringComparison.OrdinalIgnoreCase) || p.StartsWith(project + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new IOException("Output must be outside the Unity project.");
            Directory.CreateDirectory(p); return p;
        }
        public static void WriteJson<T>(string path,T data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)); string tmp = path + ".tmp"; File.WriteAllText(tmp, JsonUtility.ToJson(data,true));
            if (File.Exists(path)) File.Replace(tmp,path,null); else File.Move(tmp,path);
        }
        public static T ReadJson<T>(string path) => JsonUtility.FromJson<T>(File.ReadAllText(path));
        public static string NewId() => DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + "_" + Guid.NewGuid().ToString("N").Substring(0,8);
        public static void CheckDisk(string path,int reserve)
        {
            var d = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(path))); if (d.AvailableFreeSpace < reserve * 1024L * 1024L * 1024L) throw new IOException("Free disk space below configured reserve.");
        }
        public static string Headroom(out double physical,out double commit)
        {
            physical=commit=0;
#if UNITY_EDITOR_WIN
            var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
            if(GlobalMemoryStatusEx(ref memory))
            {
                physical=memory.AvailablePhysical/1073741824d;
                commit=memory.AvailablePageFile/1073741824d;
            }
#endif
            var disk=new DriveInfo(Path.GetPathRoot(DefaultRoot));
            return $"Free · {physical:F1} GiB RAM · {commit:F1} GiB commit · {disk.AvailableFreeSpace/1073741824d:F0} GiB disk";
        }
        public static void CheckCaptureMemory(bool starting)
        {
#if UNITY_EDITOR_WIN
            var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
            if (!GlobalMemoryStatusEx(ref memory)) throw new IOException("Unable to verify recording memory headroom.");
            ulong minimum = (starting ? 4UL : 3UL) * 1024 * 1024 * 1024;
            if (memory.AvailablePhysical < minimum || memory.AvailablePageFile < minimum)
                throw new IOException("Insufficient free RAM or commit headroom for another capture.");
#endif
        }
#if UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)]
        struct MemoryStatus
        {
            public uint Length, Load;
            public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile,
                TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
        }
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
#endif
        public static string JobDirectory(string run, OmegaJob job)
        {
            string hash = Hash(job.item.kind + "|" + job.item.id + "|" + job.item.revision + "|" + job.angle);
            string jobs = Path.Combine(run, "jobs");
            string previous = Path.Combine(jobs, job.Key + "_" + hash);
            if (File.Exists(Path.Combine(previous, "result.json"))) return previous;
            // Recorder and Unity's managed file writer both need room for attempt and screenshot names.
            string compact = Path.Combine(jobs, job.angle + "_" + hash);
            return previous.Length <= 181 && !Directory.Exists(compact) ? previous : compact;
        }
    }
}
#endif
