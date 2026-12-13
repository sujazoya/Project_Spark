#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ProjectSpark.Stability.R62.Editor
{
    // Separate diagnostic capture. Never run concurrently with the R6.1.4 benchmark.
    public sealed class SparkR62HotspotCollector : EditorWindow
    {
        const ulong GiB=1073741824UL;
        const int MaxFrames=12, MaxNodesPerFrame=20000, MaxDepth=80;
        const double CaptureSeconds=8;
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        [StructLayout(LayoutKind.Sequential)] struct MemoryStatus
        { public uint length,load; public ulong totalPhys,availPhys,totalPageFile,availPageFile,totalVirtual,availVirtual,availExtendedVirtual; }
        [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] static extern bool GlobalMemoryStatusEx(ref MemoryStatus value);
        static bool active,ownsRecording;
        static double start,nextCheck,lastProgress;
        static int previousFrame,lastObserved,connection,quality,width,height,errors,warnings,profiledFrames,truncatedFrames;
        static ulong minimumRam;
        static string folder="",status="Idle",scene="",label="";
        static readonly Dictionary<string,Aggregate> totals=new Dictionary<string,Aggregate>(StringComparer.Ordinal);
        sealed class Aggregate { public string path; public double inclusiveBytes,selfMs,totalMs,calls,maxBytes,maxSelf; public int frames; }
        bool confirmed;
        int selected;
        static readonly string[] Workloads={"MainMenu_Idle","Level21_Idle","Level21_ManualInteraction","Level120_Idle","Level120_ManualInteraction","Other_CurrentWorkload"};
        [MenuItem("Project Spark/Stability/R6.2 Hotspot Intelligence")]
        static void Open(){GetWindow<SparkR62HotspotCollector>("Spark Hotspots").minSize=new Vector2(440,250);}
        void OnGUI()
        {
            EditorGUILayout.LabelField("SPARK | R6.2 CPU / GC HOTSPOT INTELLIGENCE",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Separate diagnostic run, not a baseline benchmark. Open Unity Profiler, select local Play Mode, enable CPU Usage, disable recording and Deep Profile. Stop R6.1.4 first. Keep current workload and Game View unchanged.",MessageType.Info);
            using(new EditorGUI.DisabledScope(active)){
                selected=EditorGUILayout.Popup("Current workload (manual label)",selected,Workloads);
                confirmed=EditorGUILayout.ToggleLeft("Local Play Mode target; no other checker running",confirmed);
                using(new EditorGUI.DisabledScope(!confirmed||!EditorApplication.isPlaying||EditorApplication.isPaused||EditorApplication.isCompiling))
                    if(GUILayout.Button("AUTO CAPTURE + EXPORT HOTSPOTS")) Begin(Workloads[selected]);
            }
            EditorGUILayout.HelpBox(status,MessageType.None);
            if(active&&GUILayout.Button("STOP AND SAVE DIAGNOSTICS")) Finish("MANUAL_STOP",false);
            if(folder!=""&&Directory.Exists(folder)&&GUILayout.Button("Open report folder"))EditorUtility.RevealInFinder(folder);
        }
        void OnInspectorUpdate(){if(active)Repaint();}
        static string Q(string s){return "\""+(s??"").Replace("\"","\"\"").Replace("\r"," ").Replace("\n"," ")+"\"";}
        static string N(double x){return x.ToString("F4",Inv);}
        static ulong Free(){if(Application.platform!=RuntimePlatform.WindowsEditor)throw new InvalidOperationException("Windows Editor required");var m=new MemoryStatus();m.length=(uint)Marshal.SizeOf(typeof(MemoryStatus));if(!GlobalMemoryStatusEx(ref m))throw new InvalidOperationException("RAM query failed");return m.availPhys;}
        static void Begin(string workload)
        {
            if(active)return;
            folder="";ownsRecording=false;
            try{
                if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11)throw new InvalidOperationException("Use R5.2 Direct3D11 launcher");
                if(ProfilerDriver.enabled)throw new InvalidOperationException("Stop existing Profiler recording first");
                if(ProfilerDriver.profileEditor||ProfilerDriver.deepProfiling)throw new InvalidOperationException("Select Play Mode; disable Deep Profile");
                if(!ProfilerDriver.IsAreaEnabled(ProfilerArea.CPU))throw new InvalidOperationException("Enable CPU Usage module");
                minimumRam=Free();if(minimumRam<5*GiB)throw new InvalidOperationException("At least 5 GiB available RAM required");
                var size=Handles.GetMainGameViewSize();width=Mathf.RoundToInt(size.x);height=Mathf.RoundToInt(size.y);
                if(width<1||height<1)throw new InvalidOperationException("Game View unavailable");
                quality=QualitySettings.GetQualityLevel();scene=SceneManager.GetActiveScene().path;label=workload;
                connection=ProfilerDriver.connectedProfiler;previousFrame=ProfilerDriver.lastFrameIndex;lastObserved=previousFrame;
                errors=warnings=profiledFrames=truncatedFrames=0;totals.Clear();
                folder=Path.Combine(Path.GetDirectoryName(Application.dataPath),"Reports","SparkStabilityR62",DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff",Inv)+"_"+Guid.NewGuid().ToString("N").Substring(0,8));
                Directory.CreateDirectory(folder);
                File.WriteAllLines(Path.Combine(folder,"Session.txt"),new[]{"Schema=Spark.R62.Hotspots.v1","StartUtc="+DateTime.UtcNow.ToString("o"),"WorkloadLabel="+label,"LabelAuthority=USER_SELECTED_NOT_NATIVE_IDENTITY_VERIFIED","Scene="+scene,"Unity="+Application.unityVersion,"GraphicsAPI="+SystemInfo.graphicsDeviceType,"Resolution="+width+"x"+height,"Quality="+quality,"ConnectionId="+connection,"ConnectionAuthority=USER_ATTESTED_LOCAL_PLAY_MODE","ProfilerBeforeFrame="+previousFrame,"CaptureSeconds="+CaptureSeconds,"Scope=Separate diagnostic main-thread hierarchy; retained frames only; not baseline timing","BuildPerformed=false"});
                start=lastProgress=EditorApplication.timeSinceStartup;nextCheck=start;active=true;
                EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=PlayChanged;AssemblyReloadEvents.beforeAssemblyReload+=Reload;EditorApplication.quitting+=Quit;Application.logMessageReceived+=OnLog;
                ownsRecording=true;ProfilerDriver.enabled=true;status="Recording current workload (8 seconds). Keep Game View visible.";
            }catch(Exception e){if(active)Finish("START_FAILED_"+e.GetType().Name,false);else status="Blocked: "+e.Message;}
        }
        static void OnLog(string message,string stack,LogType type){if(!active)return;if(type==LogType.Warning)warnings++;if(type==LogType.Error||type==LogType.Assert||type==LogType.Exception)errors++;}
        static void PlayChanged(PlayModeStateChange change){if(active&&change!=PlayModeStateChange.EnteredPlayMode)Finish("PLAY_MODE_CHANGED",false);}
        static void Reload(){if(active)Finish("ASSEMBLY_RELOAD",false);}
        static void Quit(){if(active)Finish("EDITOR_QUIT",false);}
        static void Tick()
        {
            if(!active)return;
            try{
                if(!EditorApplication.isPlaying||EditorApplication.isPaused||EditorApplication.isCompiling||errors>0){Finish("PLAY_PAUSE_COMPILE_OR_ERROR",false);return;}
                if(!ProfilerDriver.enabled||ProfilerDriver.connectedProfiler!=connection||ProfilerDriver.profileEditor||ProfilerDriver.deepProfiling||!ProfilerDriver.IsAreaEnabled(ProfilerArea.CPU)){Finish("PROFILER_CONFIGURATION_CHANGED",false);return;}
                double now=EditorApplication.timeSinceStartup;if(now<nextCheck)return;nextCheck=now+.25;
                var size=Handles.GetMainGameViewSize();if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11||Mathf.RoundToInt(size.x)!=width||Mathf.RoundToInt(size.y)!=height||QualitySettings.GetQualityLevel()!=quality||SceneManager.GetActiveScene().path!=scene){Finish("ENVIRONMENT_CHANGED",false);return;}
                minimumRam=Math.Min(minimumRam,Free());if(minimumRam<3*GiB){Finish("LOW_RAM",false);return;}
                int frame=ProfilerDriver.lastFrameIndex;if(frame<lastObserved){Finish("PROFILER_HISTORY_RESET",false);return;}
                if(frame>lastObserved){lastObserved=frame;lastProgress=now;}
                if(now-lastProgress>=5){Finish("PROFILER_FRAME_STALL",false);return;}
                if(now-start>=CaptureSeconds)Finish("CAPTURE_FINISHED",true);
            }catch(Exception e){Finish("CAPTURE_FAILED_"+e.GetType().Name,false);}
        }
        static void Finish(string reason,bool analyze)
        {
            if(!active)return;active=false;
            EditorApplication.update-=Tick;EditorApplication.playModeStateChanged-=PlayChanged;AssemblyReloadEvents.beforeAssemblyReload-=Reload;EditorApplication.quitting-=Quit;Application.logMessageReceived-=OnLog;
            bool cleanup=true;int first=-1,last=-1;
            try{if(ownsRecording){ProfilerDriver.enabled=false;cleanup=!ProfilerDriver.enabled;ownsRecording=false;}}
            catch{cleanup=false;}
            try{
                if(analyze&&cleanup){
                    first=Math.Max(previousFrame+1,ProfilerDriver.firstFrameIndex);last=Math.Min(lastObserved,ProfilerDriver.lastFrameIndex)-1;
                    if(first<0||last<first){reason="NO_NEW_RETAINED_FRAMES";}
                    else if(Free()<3*GiB){reason="LOW_RAM_BEFORE_ANALYSIS";}
                    else Export(first,last,ref reason);
                }
            }catch(Exception e){reason="ANALYSIS_FAILED_"+e.GetType().Name;}
            finally{
                bool reportWritten=true;try{File.WriteAllLines(Path.Combine(folder,"Completion.txt"),new[]{"Reason="+reason,"CleanupOK="+cleanup,"FirstRetainedFrame="+first,"LastEligibleFrame="+last,"ProfiledFrames="+profiledFrames,"TruncatedFrames="+truncatedFrames,"MinimumAvailableRAMBytes="+minimumRam,"RuntimeErrors="+errors,"WarningMentions="+warnings,"MainThreadOnly=true","FullGameplayCertification=false","AndroidPerformanceCertified=false","BuildPerformed=false"});}catch{status="Report write failed; inspect local folder";reportWritten=false;}
                if(reportWritten)status=reason+" | Exported frames: "+profiledFrames+" | Cleanup: "+cleanup;
            }
        }
        static void Export(int first,int last,ref string reason)
        {
            int count=Math.Min(MaxFrames,last-first+1);
            using(var rows=new StreamWriter(Path.Combine(folder,"Hierarchy.csv")))
            using(var frames=new StreamWriter(Path.Combine(folder,"Frames.csv"))){
                rows.WriteLine("ProfilerFrame,Thread,MarkerPath,InclusiveGCBytes,SelfTimeMs,InclusiveTimeMs,Calls");frames.WriteLine("ProfilerFrame,Status,Nodes,PlayerLoopRoots");
                for(int i=0;i<count;i++){
                    if(Free()<3*GiB){reason="LOW_RAM_DURING_ANALYSIS";break;}
                    int frame=first+(count==1?0:(int)((long)(last-first)*i/(count-1)));
                    int thread=-1;
                    for(int t=0;t<64;t++){using(var raw=ProfilerDriver.GetRawFrameDataView(frame,t)){if(!raw.valid)break;if(raw.threadName=="Main Thread"){thread=t;break;}}}
                    if(thread<0){frames.WriteLine(frame+",NO_MAIN_THREAD,0,0");continue;}
                    using(var data=ProfilerDriver.GetHierarchyFrameDataView(frame,thread,HierarchyFrameDataView.ViewModes.Default,HierarchyFrameDataView.columnDontSort,false)){
                        if(!data.valid){frames.WriteLine(frame+",INVALID_HIERARCHY,0,0");continue;}
                        var children=new List<int>();data.GetItemChildren(data.GetRootItemID(),children);
                        var local=new Dictionary<string,Aggregate>(StringComparer.Ordinal);int nodes=0,roots=0;bool truncated=false;
                        foreach(int child in children){if(data.GetItemName(child)!="PlayerLoop")continue;roots++;Walk(data,child,"",0,frame,rows,local,ref nodes,ref truncated);}
                        if(roots==0){frames.WriteLine(frame+",NO_PLAYERLOOP_ROOT,0,0");continue;}
                        if(truncated)truncatedFrames++;
                        foreach(var item in local){if(!totals.TryGetValue(item.Key,out var sum)){sum=new Aggregate{path=item.Key};totals.Add(item.Key,sum);}var v=item.Value;sum.frames++;sum.inclusiveBytes+=v.inclusiveBytes;sum.totalMs+=v.totalMs;sum.selfMs+=v.selfMs;sum.calls+=v.calls;sum.maxBytes=Math.Max(sum.maxBytes,v.inclusiveBytes);sum.maxSelf=Math.Max(sum.maxSelf,v.selfMs);}
                        profiledFrames++;frames.WriteLine(frame+","+(truncated?"TRUNCATED":"OK")+","+nodes+","+roots);
                    }
                }
            }
            var list=new List<Aggregate>(totals.Values);
            WriteRanking(list,"TopGC.csv",true);WriteRanking(list,"TopCPU.csv",false);
            if(reason=="CAPTURE_FINISHED"&&(profiledFrames<3||truncatedFrames>0))reason="INCOMPLETE_HIERARCHY_EVIDENCE";
        }
        static void Walk(HierarchyFrameDataView d,int id,string parent,int depth,int frame,StreamWriter rows,Dictionary<string,Aggregate> local,ref int nodes,ref bool truncated)
        {
            if(nodes>=MaxNodesPerFrame||depth>=MaxDepth){truncated=true;return;}nodes++;
            string path=parent.Length==0?d.GetItemName(id):parent+" / "+d.GetItemName(id);
            double gc=d.GetItemColumnDataAsDouble(id,HierarchyFrameDataView.columnGcMemory),self=d.GetItemColumnDataAsDouble(id,HierarchyFrameDataView.columnSelfTime),total=d.GetItemColumnDataAsDouble(id,HierarchyFrameDataView.columnTotalTime),calls=d.GetItemColumnDataAsDouble(id,HierarchyFrameDataView.columnCalls);
            rows.WriteLine(frame+",Main Thread,"+Q(path)+","+N(gc)+","+N(self)+","+N(total)+","+N(calls));
            if(!local.TryGetValue(path,out var a)){a=new Aggregate{path=path};local.Add(path,a);}a.inclusiveBytes+=gc;a.selfMs+=self;a.totalMs+=total;a.calls+=calls;
            var children=new List<int>();d.GetItemChildren(id,children);foreach(int child in children){if(nodes>=MaxNodesPerFrame){truncated=true;break;}Walk(d,child,path,depth+1,frame,rows,local,ref nodes,ref truncated);}
        }
        static void WriteRanking(List<Aggregate> list,string name,bool gc)
        {
            list.Sort((a,b)=>gc?b.inclusiveBytes.CompareTo(a.inclusiveBytes):b.selfMs.CompareTo(a.selfMs));
            using(var w=new StreamWriter(Path.Combine(folder,name))){w.WriteLine("MarkerPath,FramesPresent,AnalyzedFrames,InclusiveGCBytesAcrossFrames,MeanInclusiveGCBytesPerAnalyzedFrame,MaxInclusiveGCBytes,MeanSelfMsPerAnalyzedFrame,MaxSelfMs,MeanInclusiveMsPerAnalyzedFrame,CallsAcrossFrames");int n=0;foreach(var a in list){if((gc?a.inclusiveBytes:a.selfMs)<=0)continue;if(n++>=100)break;double denom=Math.Max(1,profiledFrames);w.WriteLine(Q(a.path)+","+a.frames+","+profiledFrames+","+N(a.inclusiveBytes)+","+N(a.inclusiveBytes/denom)+","+N(a.maxBytes)+","+N(a.selfMs/denom)+","+N(a.maxSelf)+","+N(a.totalMs/denom)+","+N(a.calls));}}
        }
    }
}
#endif
