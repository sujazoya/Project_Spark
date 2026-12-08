#if UNITY_EDITOR
using System;
using System.IO;
using System.Diagnostics;
using UnityEngine;
namespace ProjectSpark.CinematicOmega
{
    public static class OmegaExport
    {
        static string Quote(string s) { if(string.IsNullOrWhiteSpace(s)||s.Contains("\"")||s.EndsWith("\\"))throw new ArgumentException("Invalid argument path");return "\""+s+"\""; }
        public static void Start(string path,string python,string ffmpeg,bool manual)
        {
            var tool=Path.Combine(Path.GetDirectoryName(Application.dataPath),"CinematicOmegaTools","produce.py");
            if(!File.Exists(tool))throw new IOException("Media tool missing: install Tools folder");
            if(!File.Exists(Path.Combine(path,"plan.json")))throw new IOException("No plan.json");
            var info=new ProcessStartInfo{FileName=python,Arguments=Quote(tool)+" --run "+Quote(path)+" --ffmpeg "+Quote(ffmpeg)+(manual?" --include-manual":""),UseShellExecute=false,WorkingDirectory=path};
            using(var process=Process.Start(info)) { if(process==null)throw new IOException("Python process did not start"); }
        }
    }
}
#endif
