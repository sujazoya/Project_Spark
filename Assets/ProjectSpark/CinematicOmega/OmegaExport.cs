#if UNITY_EDITOR
using System;
using System.IO;
using System.Diagnostics;
using UnityEngine;
namespace ProjectSpark.CinematicOmega
{
    public static class OmegaExport
    {
        static Process active;
        public static void Start(string path,string python,string ffmpeg,bool manual)
        {
            if(active!=null)
            {
                if(!active.HasExited)throw new InvalidOperationException("An OMEGA export is already running.");
                active.Dispose();active=null;
            }
            var tool=Path.Combine(Path.GetDirectoryName(Application.dataPath),"CinematicOmegaTools","produce.py");
            if(!File.Exists(tool))throw new IOException("Media tool missing: install Tools folder");
            if(!File.Exists(Path.Combine(path,"plan.json")))throw new IOException("No plan.json");
            var info=new ProcessStartInfo{FileName=python,UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=path};
            info.ArgumentList.Add(tool);
            info.ArgumentList.Add("--run");
            info.ArgumentList.Add(path);
            info.ArgumentList.Add("--ffmpeg");
            info.ArgumentList.Add(ffmpeg);
            if(manual)info.ArgumentList.Add("--include-manual");
            active=Process.Start(info)??throw new IOException("Python process did not start");
        }
    }
}
#endif
