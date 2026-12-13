#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.LowLevel;
using Unity.Profiling;
using ProjectSpark.Gameplay;
using ProjectSpark.GlobalServices.NativeProgression;
using Object = UnityEngine.Object;

namespace ProjectSpark.Stability.R61.Editor
{
    public sealed class SparkR61AutoChecker : EditorWindow
    {
        const int WarmSeconds = 30, CaptureSeconds = 60;
        const ulong GiB = 1073741824UL;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly string[] Labels = {"MainMenu_Idle", "Level21_Idle", "Level21_NativeSelectionProbe", "Level120_Idle", "Level120_NativeSelectionProbe"};
        static readonly int[] Catalog = {0,21,21,120,120};
        static readonly bool[] Probe = {false,false,true,false,true};
        static readonly string[] Names = {"Main Thread","Render Thread","GC Allocated In Frame","GC Used Memory","GC Reserved Memory","Total Used Memory","Total Reserved Memory","Draw Calls Count","SetPass Calls Count","Triangles Count","Vertices Count"};
        static readonly ProfilerCategory[] Categories = {ProfilerCategory.Internal,ProfilerCategory.Internal,ProfilerCategory.Memory,ProfilerCategory.Memory,ProfilerCategory.Memory,ProfilerCategory.Memory,ProfilerCategory.Memory,ProfilerCategory.Render,ProfilerCategory.Render,ProfilerCategory.Render,ProfilerCategory.Render};
        [StructLayout(LayoutKind.Sequential)] struct MemoryStatus
        {
            public uint length, load;
            public ulong totalPhys, availPhys, totalPageFile, availPageFile, totalVirtual, availVirtual, availExtendedVirtual;
        }
        [DllImport("kernel32.dll", SetLastError=true)] [return: MarshalAs(UnmanagedType.Bool)] static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
        sealed class Counter : IDisposable
        {
            public ProfilerRecorder recorder;
            public bool opened;
            public string state="NOT_STARTED", unit="";
            public void Open(int i) { try { recorder=ProfilerRecorder.StartNew(Categories[i],Names[i],1); opened=true; state=recorder.Valid?"AVAILABLE":"UNAVAILABLE"; if(recorder.Valid) unit=recorder.UnitType.ToString(); } catch(Exception e){state="UNAVAILABLE_"+e.GetType().Name;} }
            public long? Read(){return opened && recorder.Valid && recorder.Count>0 ? recorder.LastValue : (long?)null;}
            public void Dispose(){if(opened){opened=false;recorder.Dispose();}}
        }
        sealed class Result
        {
            public string label, levelId="", status="NOT_RUN", reason="";
            public int nativeIndex=-1, samples, probes, hits, startFrame, lastFrame;
            public int targetCount, probeSkipped, otherHits, discoveryCalls, eligibleColliders;
            public double seconds;
            public ulong minimumFree=ulong.MaxValue;
            public List<double>[] values;
            public Result(string l){label=l;values=new List<double>[Names.Length+1];for(int i=0;i<values.Length;i++)values[i]=new List<double>(64);}
        }
        static bool running, capturing, suite, ending;
        static string folder="", status="Idle", initialScene="", currentScene="", expectedId="";
        static int step, expectedIndex=-1, width,height,quality,lastFrame,errorCount,warningCount,frustumCount,quaternionCount;
        static int lastCatalog=-1;
        static double deadline, captureStart, nextSample, nextProbe, nextMemory;
        static double initialEnvironmentDeadline;
        static bool environmentLocked;
        // A temporary, Editor-only player-loop callback. Never replace the loop with defaults.
        sealed class BenchmarkFrameMarker { }
        static bool hookInstalled, hookRemoved;
        static int heartbeatFrame;
        static long loopTicks, advancingFrames;
        static double lastProgressAt;
        const double FrameStallSeconds=45, RecoveryGapSeconds=5;
        static bool backgroundSaved, originalBackground, recoveryPending;
        static int recoveryAttempts, hookRepairs;
        static double nextHeartbeatReport;
        static bool ContainsFrameHook(PlayerLoopSystem node)
        {
            if(node.type==typeof(BenchmarkFrameMarker))return true;
            var children=node.subSystemList;
            if(children!=null)foreach(var child in children)if(ContainsFrameHook(child))return true;
            return false;
        }
        static void HeartbeatReport(string evt)
        {
            var focused=EditorWindow.focusedWindow;
            File.AppendAllText(Path.Combine(folder,"Heartbeat.csv"),Q(DateTime.UtcNow.ToString("o"))+","+Q(evt)+","+step+","+Q(capturing?"CAPTURE":"WARMUP")+","+loopTicks+","+advancingFrames+","+heartbeatFrame+","+N(EditorApplication.timeSinceStartup-lastProgressAt)+","+Application.isFocused+","+Q(focused?focused.GetType().FullName:"")+","+Application.runInBackground+","+EditorApplication.isPaused+","+N(Time.timeScale)+","+ContainsFrameHook(PlayerLoop.GetCurrentPlayerLoop())+"\n");
        }
        static void FocusExistingGameView()
        {
            EditorWindow found=null;
            foreach(var w in Resources.FindObjectsOfTypeAll<EditorWindow>()){
                if(!w||w.GetType().FullName!="UnityEditor.GameView")continue;
                if(found){HeartbeatReport("MULTIPLE_GAME_VIEWS_NO_AUTO_FOCUS");return;}
                found=w;
            }
            if(found){found.Focus();HeartbeatReport("GAME_VIEW_FOCUS_REQUESTED");}
            else HeartbeatReport("GAME_VIEW_NOT_FOUND");
        }
        static void RestoreBackground()
        {
            if(!backgroundSaved)return;
            Application.runInBackground=originalBackground;
            backgroundSaved=false;
        }
        static Vector2Int MainViewSize()
        {
            Vector2 v=Handles.GetMainGameViewSize();
            if(!Finite(v.x)||!Finite(v.y)||v.x<1||v.y<1||v.x>32768||v.y>32768)
                throw new InvalidOperationException("Main Game View size unavailable");
            return new Vector2Int(Mathf.RoundToInt(v.x),Mathf.RoundToInt(v.y));
        }
        static bool AddFrameHook(ref PlayerLoopSystem node)
        {
            if(node.type==typeof(UnityEngine.PlayerLoop.Update)){
                var children=new List<PlayerLoopSystem>(node.subSystemList??Array.Empty<PlayerLoopSystem>());
                children.Add(new PlayerLoopSystem{type=typeof(BenchmarkFrameMarker),updateDelegate=OnGameFrame});
                node.subSystemList=children.ToArray();return true;
            }
            var list=node.subSystemList;if(list==null)return false;
            for(int i=0;i<list.Length;i++)if(AddFrameHook(ref list[i]))return true;
            return false;
        }
        static bool StripFrameHook(ref PlayerLoopSystem node)
        {
            var list=node.subSystemList;if(list==null)return false;
            bool changed=false;var kept=new List<PlayerLoopSystem>(list.Length);
            foreach(var original in list){var child=original;if(child.type==typeof(BenchmarkFrameMarker)){changed=true;continue;}
                if(StripFrameHook(ref child))changed=true;kept.Add(child);}
            if(changed)node.subSystemList=kept.ToArray();return changed;
        }
        static void InstallFrameHook()
        {
            var loop=PlayerLoop.GetCurrentPlayerLoop();StripFrameHook(ref loop);
            if(!AddFrameHook(ref loop))throw new InvalidOperationException("Unity Update player-loop phase unavailable");
            // Register cleanup before setting the loop, so failure paths also attempt removal.
            hookInstalled=true;hookRemoved=false;PlayerLoop.SetPlayerLoop(loop);
        }
        static void RemoveFrameHook()
        {
            if(!hookInstalled){hookRemoved=true;return;}
            var loop=PlayerLoop.GetCurrentPlayerLoop();if(StripFrameHook(ref loop))PlayerLoop.SetPlayerLoop(loop);
            hookInstalled=false;hookRemoved=true;
        }
        static void OnGameFrame()
        {
            if(!running||ending)return;
            loopTicks++;
            int frame=Time.frameCount;
            if(frame==heartbeatFrame)return;
            double now=EditorApplication.timeSinceStartup;
            double gap=now-lastProgressAt;
            heartbeatFrame=frame;advancingFrames++;lastProgressAt=now;
            try{
                if(gap>=RecoveryGapSeconds||recoveryPending){
                    HeartbeatReport("FRAME_RESUMED_AFTER_GAP_"+N(gap));
                    if(capturing){Finish("CAPTURE_FRAME_GAP: interrupted capture is not comparable");return;}
                    if(!recoveryPending&&++recoveryAttempts>2){Finish("WARMUP_RECOVERY_LIMIT");return;}
                    recoveryPending=false;deadline=now+WarmSeconds;
                    if(step==0&&!environmentLocked)initialEnvironmentDeadline=Math.Max(initialEnvironmentDeadline,now+WarmSeconds+5);
                    status="Frame heartbeat recovered; restarting warmup: "+results[step].label;
                }
                Tick();
            }catch(Exception e){Finish("FRAME_RECOVERY_FAILED_"+e.GetType().Name+": "+e.Message);}
        }
        static void Watchdog()
        {
            if(!running||ending)return;
            try{
                if(!EditorApplication.isPlaying||EditorApplication.isPaused||EditorApplication.isCompiling){Finish("PLAY_STOP_PAUSE_OR_COMPILE");return;}
                if(errorCount>0||frustumCount>0||quaternionCount>0){Finish("RUNTIME_ERROR_DETECTED");return;}
                double gap=EditorApplication.timeSinceStartup-lastProgressAt;
                if(gap>=RecoveryGapSeconds&&capturing){HeartbeatReport("CAPTURE_FRAME_STALL");Finish("CAPTURE_FRAME_STALL: no advancing game frame for 5s");return;}
                if(gap>=FrameStallSeconds){HeartbeatReport("WARMUP_STALL_TIMEOUT");Finish("GAME_FRAME_STALL: no advancing game frame for 45s; inspect Heartbeat.csv");return;}
                if(gap>=RecoveryGapSeconds&&!recoveryPending){
                    if(++recoveryAttempts>2){HeartbeatReport("RECOVERY_LIMIT");Finish("WARMUP_RECOVERY_LIMIT");return;}
                    recoveryPending=true;HeartbeatReport("WARMUP_STALL_DETECTED");
                    if(!ContainsFrameHook(PlayerLoop.GetCurrentPlayerLoop())){InstallFrameHook();hookRepairs++;HeartbeatReport("MISSING_HOOK_REINSTALLED");}
                    status="Waiting for real game frames. Keep Game View visible; warmup will restart on recovery.";
                }
                if(EditorApplication.timeSinceStartup>=nextHeartbeatReport){nextHeartbeatReport=EditorApplication.timeSinceStartup+5;HeartbeatReport("HEARTBEAT");}
                // Safety polling also runs if the player loop temporarily stops.
                double now=EditorApplication.timeSinceStartup;
                if(now>=nextMemory){nextMemory=now+1;if(!ReadMemory(out freeBytes)){Finish("MEMORY_UNAVAILABLE");return;}
                    if(step<results.Length)results[step].minimumFree=Math.Min(results[step].minimumFree,freeBytes);
                    if(freeBytes<3*GiB)Finish("LOW_PHYSICAL_RAM");}
            }catch(Exception e){Finish("WATCHDOG_FAILED_"+e.GetType().Name+": "+e.Message);}
        }
        static ulong freeBytes;
        static Counter[] counters;
        static StreamWriter samplesWriter;
        static Result[] results;
        static LevelGamePlayManager manager;
        static SparkNativeCampaignMap approved;
        static SparkSelectionController selector;
        static Camera probeCamera;
        static SparkLevelLayout probeLayout;
        sealed class ProbeTarget { public Collider collider; public SparkSelectable selectable; public Vector3 localPoint; }
        static readonly List<ProbeTarget> probeTargets=new List<ProbeTarget>(64);
        static int probeCursor;
        const int MaxDiscoveryCalls=512, MaxProbeTargets=64;
        static readonly Vector3[] AimOffsets={Vector3.zero,new Vector3(.3f,0,0),new Vector3(-.3f,0,0),new Vector3(0,.3f,0),new Vector3(0,-.3f,0),new Vector3(0,0,.3f),new Vector3(0,0,-.3f)};
        static int baselineIndex;
        static string baselineId="";
        bool acknowledge;
        [MenuItem("Project Spark/Stability/R6.1 Auto Checker")]
        static void OpenWindow(){var w=GetWindow<SparkR61AutoChecker>("Spark Auto Checker");w.minSize=new Vector2(460,300);}
        void OnGUI()
        {
            EditorGUILayout.LabelField("SPARK | R6.1.4 AUTOMATIC PERFORMANCE CHECKER",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("D3D11 only. Start in MainMenu Play Mode on a disposable local test profile with services blocked. Native level starts can trigger normal game save listeners. Use a separate Windows test account or backed-up disposable saves; a project copy alone does not isolate PlayerPrefs. No unlock or completion APIs are called.",MessageType.Info);
            using(new EditorGUI.DisabledScope(running)){
                acknowledge=EditorGUILayout.ToggleLeft("I am using an isolated test profile and production services are blocked",acknowledge);
                using(new EditorGUI.DisabledScope(!acknowledge||!EditorApplication.isPlaying||EditorApplication.isPaused||EditorApplication.isCompiling)){
                    if(GUILayout.Button("AUTO RUN — 5 workloads")) Begin(true);
                    if(GUILayout.Button("Observe current workload — no level starts")) Begin(false);
                }
            }
            EditorGUILayout.LabelField("Graphics",SystemInfo.graphicsDeviceType.ToString());
            EditorGUILayout.LabelField("Status",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(status,MessageType.None);
            try{var size=MainViewSize();EditorGUILayout.LabelField("Main Game View",size.x+" x "+size.y+" | Quality "+QualitySettings.GetQualityLevel());}
            catch{EditorGUILayout.LabelField("Main Game View","Unavailable");}
            if(running){EditorGUILayout.LabelField("Advancing game frames",advancingFrames.ToString(Inv));EditorGUILayout.LabelField("Warmup recovery attempts",recoveryAttempts.ToString(Inv));}
            if(running)EditorGUILayout.LabelField("Benchmark resolution",width+" x "+height+(environmentLocked?" (locked)":" (settling)"));
            if(running){EditorGUILayout.LabelField("Stage",(step+1)+" / "+results.Length+" — "+results[step].label);EditorGUILayout.LabelField("Free RAM (GiB)",(freeBytes/(double)GiB).ToString("F2",Inv));if(GUILayout.Button("STOP AND SAVE")) Finish("MANUAL_STOP");}
            if(!string.IsNullOrEmpty(folder)&&Directory.Exists(folder)&&GUILayout.Button("Open report folder"))EditorUtility.RevealInFinder(folder);
        }
        void OnInspectorUpdate(){if(running)Repaint();}
        static string Q(string v){return "\""+(v??"").Replace("\"","\"\"").Replace("\r"," ").Replace("\n"," ")+"\"";}
        static string N(double v){return v.ToString("F4",Inv);}
        static bool Finite(float v){return !float.IsNaN(v)&&!float.IsInfinity(v);}
        static bool ReadMemory(out ulong free){free=0;if(Application.platform!=RuntimePlatform.WindowsEditor)return false;var m=new MemoryStatus();m.length=(uint)Marshal.SizeOf(typeof(MemoryStatus));if(!GlobalMemoryStatusEx(ref m))return false;free=m.availPhys;return true;}
        static T UniqueActive<T>() where T:Behaviour
        {
            T found=null;foreach(var item in Object.FindObjectsByType<T>(FindObjectsSortMode.None)){if(!item.isActiveAndEnabled||!item.gameObject.scene.IsValid())continue;if(found)throw new InvalidOperationException("Multiple active "+typeof(T).Name+" objects");found=item;}if(!found)throw new InvalidOperationException("Missing active "+typeof(T).Name);return found;
        }
        static SparkNativeCampaignMap ResolveMap(LevelGamePlayManager m)
        {
            var actual=NativeProjectionRules.Capture(m,out string campaign);SparkNativeCampaignMap found=null;
            foreach(var guid in AssetDatabase.FindAssets("t:SparkNativeCampaignMap")){
                var candidate=AssetDatabase.LoadAssetAtPath<SparkNativeCampaignMap>(AssetDatabase.GUIDToAssetPath(guid));
                if(!candidate||string.IsNullOrEmpty(candidate.approvedFingerprint)||candidate.approvedFingerprint!=NativeProjectionRules.Fingerprint(candidate.campaignId,candidate.entries))continue;
                if(!NativeProjectionRules.Validate(candidate.campaignId,candidate.entries,campaign,actual,out _))continue;
                if(found)throw new InvalidOperationException("Multiple approved matching campaign maps");found=candidate;
            }
            if(!found)throw new InvalidOperationException("No approved campaign map matches the live campaign");return found;
        }
        static NativeLevelBinding Binding(int number){foreach(var b in approved.entries)if(b.catalogLevel==number)return b;throw new InvalidOperationException("Missing catalog level "+number);}
        static void Begin(bool all)
        {
            if(running||ending)return;
            try{
                if(!EditorApplication.isPlaying||EditorApplication.isPaused||EditorApplication.isCompiling)throw new InvalidOperationException("Enter unpaused Play Mode first");
                if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11)throw new InvalidOperationException("Launch using R5.2 Direct3D11 Safe Editor");
                if(!ReadMemory(out freeBytes)||freeBytes<4*GiB)throw new InvalidOperationException("At least 4 GiB available physical RAM required at start");
                suite=all;initialScene=SceneManager.GetActiveScene().path;
                if(all&&!string.Equals(SceneManager.GetActiveScene().name,"MainMenu",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Full suite must begin in MainMenu");
                var size=MainViewSize();width=size.x;height=size.y;quality=QualitySettings.GetQualityLevel();
                manager=null;approved=null;selector=null;probeCamera=null;probeLayout=null;probeTargets.Clear();probeCursor=0;baselineIndex=-1;baselineId="";
                if(all){manager=UniqueActive<LevelGamePlayManager>();approved=ResolveMap(manager);baselineIndex=manager.ActiveLevelIndex;baselineId=manager.ActiveLevel?manager.ActiveLevel.LevelId:"";}
                else { // Observation does not require a campaign manager.
                    var active=Object.FindObjectsByType<LevelGamePlayManager>(FindObjectsSortMode.None);if(active.Length==1&&active[0].isActiveAndEnabled){manager=active[0];baselineIndex=manager.ActiveLevelIndex;baselineId=manager.ActiveLevel?manager.ActiveLevel.LevelId:"";}
                }
                folder=Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath,"..")),"Reports","SparkStabilityR614",DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff",Inv)+"_"+Guid.NewGuid().ToString("N").Substring(0,8));
                Directory.CreateDirectory(folder);results=new Result[all?Labels.Length:1];for(int i=0;i<results.Length;i++)results[i]=new Result(all?Labels[i]:"Current_Observed");
                File.WriteAllLines(Path.Combine(folder,"Session.txt"),new[]{"Schema=Spark.R61.AutoChecker.v1.4","StartUtc="+DateTime.UtcNow.ToString("o"),"Mode="+(all?"AUTO_NATIVE_PROBE_SUITE":"OBSERVE_ONLY"),"Unity="+Application.unityVersion,"GraphicsAPI="+SystemInfo.graphicsDeviceType,"InitialScreen="+width+"x"+height,"Quality="+quality,"Scene="+initialScene,"Campaign="+(approved?approved.campaignId:""),"ApprovedMap="+(approved?approved.approvedFingerprint:""),"InitialNativeIndex="+baselineIndex,"InitialLevelId="+baselineId,"WarmupSeconds="+WarmSeconds,"CaptureSeconds="+CaptureSeconds,"Scope=PlayerLoop sampled Editor metrics; synthetic native selection probes, not full gameplay completion","ResolutionSource=Handles.GetMainGameViewSize","FrameClock=PlayerLoop.Update","ProbePolicy=ACTIVE_LAYOUT_PROJECTED_COLLIDERS_THEN_GRID_FALLBACK","ProbeDiscoveryExcludedFromCapture=true","FrameStallSeconds="+FrameStallSeconds,"RecoveryGapSeconds="+RecoveryGapSeconds,"TemporaryRunInBackground=true","GameViewFocusPolicy=REQUEST_EXISTING_SINGLE_VIEW_AT_START","SaveIsolation=USER_ATTESTED_NOT_VERIFIED","BuildPerformed=false"});
                File.WriteAllText(Path.Combine(folder,"Environment.csv"),"Utc,Stage,Phase,Event,ExpectedAPI,ActualAPI,ExpectedWidth,ExpectedHeight,ActualWidth,ActualHeight,ExpectedQuality,ActualQuality\n");
                File.WriteAllText(Path.Combine(folder,"ProbeDiscovery.csv"),"Workload,NativeIndex,LevelId,Event,EligibleColliders,DiscoveryCalls,VerifiedTargets,Collider,ScreenX,ScreenY\n");
                File.WriteAllText(Path.Combine(folder,"Heartbeat.csv"),"Utc,Event,StageIndex,Phase,PlayerLoopTicks,AdvancingFrames,LastFrame,SecondsSinceFrame,GameFocused,FocusedEditorWindow,RunInBackground,EditorPaused,TimeScale,HookPresent\n");
                cleanupOk=true;errorCount=warningCount=frustumCount=quaternionCount=0;step=0;lastCatalog=-1;capturing=false;running=true;nextMemory=0;
                environmentLocked=false;initialEnvironmentDeadline=EditorApplication.timeSinceStartup+120;
                loopTicks=advancingFrames=0;heartbeatFrame=Time.frameCount;lastProgressAt=EditorApplication.timeSinceStartup;hookInstalled=false;hookRemoved=false;
                EditorApplication.update+=Watchdog;EditorApplication.playModeStateChanged+=PlayState;AssemblyReloadEvents.beforeAssemblyReload+=Reload;EditorApplication.quitting+=Quit;Application.logMessageReceived+=Log;
                backgroundSaved=false;recoveryPending=false;recoveryAttempts=hookRepairs=0;nextHeartbeatReport=lastProgressAt+5;
                originalBackground=Application.runInBackground;backgroundSaved=true;Application.runInBackground=true;
                InstallFrameHook();Prepare();
                if(running){HeartbeatReport("START");FocusExistingGameView();}
            }catch(Exception e){if(running)Finish("START_FAILED_"+e.GetType().Name+": "+e.Message);else status="BLOCKED: "+e.Message;}
        }
        static bool IsProbe(){return suite&&Probe[step];}
        static void Prepare()
        {
            while(step<results.Length){
                var r=results[step];int cat=suite?Catalog[step]:-1;
                if(suite&&cat>0){
                    var b=Binding(cat);r.nativeIndex=b.nativeIndex;r.levelId=b.stableId;
                    if(!manager||!manager.isActiveAndEnabled)throw new InvalidOperationException("Level manager unavailable");
                    var definition=manager.GetLevel(b.nativeIndex);
                    if(!definition||definition.LevelId!=b.stableId||!manager.IsCampaignLevel(b.nativeIndex))throw new InvalidOperationException("Native level identity mismatch");
                    if(!manager.CanStartLevel(b.nativeIndex)){r.status="BLOCKED";r.reason="Native progression gate: locked or unavailable";step++;continue;}
                    if(lastCatalog!=cat){if(!manager.StartLevel(b.nativeIndex)){r.status="BLOCKED";r.reason="Native StartLevel rejected";Finish("NATIVE_START_REJECTED");return;}lastCatalog=cat;}
                    expectedIndex=b.nativeIndex;expectedId=b.stableId;
                }else{expectedIndex=manager?manager.ActiveLevelIndex:-1;expectedId=manager&&manager.ActiveLevel?manager.ActiveLevel.LevelId:"";r.nativeIndex=expectedIndex;r.levelId=expectedId;}
                currentScene=SceneManager.GetActiveScene().path;r.status="WARMUP";r.reason="";selector=null;probeCamera=null;probeLayout=null;probeTargets.Clear();probeCursor=0;capturing=false;
                recoveryPending=false;recoveryAttempts=0;deadline=EditorApplication.timeSinceStartup+WarmSeconds;status="Warmup: "+r.label;WriteSummary();return;
            }
            bool allComplete=true;foreach(var item in results)if(item.status!="CAPTURE_COMPLETE")allComplete=false;
            Finish(allComplete?"SUITE_FINISHED":"SUITE_FINISHED_WITH_INCOMPLETE_WORKLOADS");
        }
        static bool IdentityMatches(){if(SceneManager.GetActiveScene().path!=currentScene)return false;if(!manager)return expectedIndex<0;return manager.isActiveAndEnabled&&manager.ActiveLevelIndex==expectedIndex&&(manager.ActiveLevel?manager.ActiveLevel.LevelId:"")==expectedId;}
        static void RecordEnvironment(string evt)
        {
            var actual=MainViewSize();
            string label=results!=null&&step<results.Length?results[step].label:"NONE";
            File.AppendAllText(Path.Combine(folder,"Environment.csv"),Q(DateTime.UtcNow.ToString("o"))+","+Q(label)+","+Q(capturing?"CAPTURE":"WARMUP")+","+Q(evt)+",Direct3D11,"+Q(SystemInfo.graphicsDeviceType.ToString())+","+width+","+height+","+actual.x+","+actual.y+","+quality+","+QualitySettings.GetQualityLevel()+"\n");
        }
        static bool CheckEnvironment(double now)
        {
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11){RecordEnvironment("GRAPHICS_API_CHANGED");Finish("GRAPHICS_API_CHANGED: expected Direct3D11, actual "+SystemInfo.graphicsDeviceType);return false;}
            if(QualitySettings.GetQualityLevel()!=quality){RecordEnvironment("QUALITY_CHANGED");Finish("QUALITY_CHANGED: expected "+quality+", actual "+QualitySettings.GetQualityLevel());return false;}
            var size=MainViewSize();int w=size.x,h=size.y;
            if(!environmentLocked&&step==0&&!capturing&&now>=initialEnvironmentDeadline){RecordEnvironment("INITIAL_ENVIRONMENT_TIMEOUT");Finish("INITIAL_ENVIRONMENT_TIMEOUT: use a fixed Game View resolution");return false;}
            if(w==width&&h==height&&w>0&&h>0)return true;
            if(!environmentLocked&&step==0&&!capturing&&w>0&&h>0){
                RecordEnvironment("INITIAL_RESIZE_REWARM");width=w;height=h;deadline=now+WarmSeconds;
                status="Initial Game View resized to "+width+" x "+height+"; restarting 30s warmup.";return true;
            }
            RecordEnvironment("RESOLUTION_CHANGED");Finish("RESOLUTION_CHANGED: expected "+width+" x "+height+", actual "+w+" x "+h);return false;
        }
        static void StartCapture(double now)
        {
            if(!environmentLocked){RecordEnvironment("BENCHMARK_LOCKED");File.AppendAllText(Path.Combine(folder,"Session.txt"),"Screen="+width+"x"+height+"\nEnvironmentLockedUtc="+DateTime.UtcNow.ToString("o")+"\n");environmentLocked=true;}
            if(IsProbe()){
                selector=UniqueActive<SparkSelectionController>();probeCamera=selector.SelectionCamera;
                if(!probeCamera||!probeCamera.isActiveAndEnabled||probeCamera.targetTexture)throw new InvalidOperationException("No unambiguous active screen selection camera");
                DiscoverProbeTargets(results[step]);
                if(errorCount>0||frustumCount>0||quaternionCount>0){Finish("RUNTIME_ERROR_DURING_PROBE_DISCOVERY");return;}
                // Discovery is excluded from the measured 60 seconds.
                now=EditorApplication.timeSinceStartup;
            }
            var r=results[step];var dir=Path.Combine(folder,(step+1).ToString("00",Inv)+"_"+r.label);Directory.CreateDirectory(dir);
            counters=new Counter[Names.Length];for(int i=0;i<counters.Length;i++){counters[i]=new Counter();counters[i].Open(i);}
            using(var w=new StreamWriter(Path.Combine(dir,"CounterAvailability.csv"))){w.WriteLine("Counter,State,Unit");for(int i=0;i<counters.Length;i++)w.WriteLine(Q(Names[i])+","+Q(counters[i].state)+","+Q(counters[i].unit));}
            samplesWriter=new StreamWriter(Path.Combine(dir,"Samples.csv"));samplesWriter.Write("ElapsedSeconds,FrameCount,Scene,NativeIndex,LevelId,UnscaledDeltaSeconds,AvailableRAMBytes,ProbeCalls,ProbeHits");foreach(var n in Names)samplesWriter.Write(","+Q(n));samplesWriter.WriteLine();samplesWriter.Flush();
            r.startFrame=lastFrame=Time.frameCount;r.lastFrame=lastFrame;r.status="CAPTURING";captureStart=now;deadline=now+CaptureSeconds;nextSample=now+1;nextProbe=now;capturing=true;status="Capturing: "+r.label;
        }
        static bool IsCurrentLayout(SparkLevelLayout layout)
        {
            return layout&&manager&&manager.LayoutLoader&&manager.LayoutLoader.ActiveLayout==layout&&layout.LevelDefinition==manager.ActiveLevel&&layout.gameObject.activeInHierarchy;
        }
        static bool TryProject(Vector3 world,out Vector2 screen)
        {
            screen=default;
            if(!Finite(world.x)||!Finite(world.y)||!Finite(world.z))return false;
            Vector3 p=probeCamera.WorldToScreenPoint(world);
            Rect rect=probeCamera.pixelRect;
            if(!Finite(p.x)||!Finite(p.y)||!Finite(p.z)||p.z<=probeCamera.nearClipPlane||p.z>=probeCamera.farClipPlane||!Finite(rect.x)||!Finite(rect.y)||!Finite(rect.width)||!Finite(rect.height)||rect.width<=1||rect.height<=1)return false;
            screen=new Vector2(p.x,p.y);
            return rect.Contains(screen)&&p.x>=0&&p.y>=0&&p.x<width&&p.y<height;
        }
        static void DiscoveryRow(Result r,string evt,Collider c,Vector2 point)
        {
            File.AppendAllText(Path.Combine(folder,"ProbeDiscovery.csv"),Q(r.label)+","+r.nativeIndex+","+Q(r.levelId)+","+Q(evt)+","+r.eligibleColliders+","+r.discoveryCalls+","+probeTargets.Count+","+Q(c?c.name:"")+","+N(point.x)+","+N(point.y)+"\n");
        }
        static void DiscoverProbeTargets(Result r)
        {
            probeTargets.Clear();probeCursor=0;
            probeLayout=manager&&manager.LayoutLoader?manager.LayoutLoader.ActiveLayout:null;
            if(!IsCurrentLayout(probeLayout)){DiscoveryRow(r,"NO_VERIFIED_ACTIVE_LAYOUT",null,default);return;}
            var colliders=probeLayout.GetComponentsInChildren<Collider>(false);
            Array.Sort(colliders,(a,b)=>a.GetInstanceID().CompareTo(b.GetInstanceID()));
            foreach(var c in colliders){
                if(!c||!c.enabled||c.isTrigger||!c.gameObject.activeInHierarchy||c.GetComponentInParent<SparkLevelLayout>()!=probeLayout)continue;
                var selected=c.GetComponentInParent<SparkSelectable>();
                if(!selected||!selected.isActiveAndEnabled||selected.GetComponentInParent<SparkLevelLayout>()!=probeLayout)continue;
                r.eligibleColliders++;
                if(r.discoveryCalls>=MaxDiscoveryCalls||probeTargets.Count>=MaxProbeTargets)continue;
                Bounds bounds=c.bounds;
                foreach(var offset in AimOffsets){
                    if(r.discoveryCalls>=MaxDiscoveryCalls)break;
                    Vector3 world=bounds.center+Vector3.Scale(bounds.size,offset);
                    if(!TryProject(world,out Vector2 p))continue;
                    r.discoveryCalls++;
                    if(selector.TryGetSelectableUnderPointer(p,out var hitSelectable,out var hit)&&hitSelectable==selected&&hit.collider==c){
                        Vector3 local=c.transform.InverseTransformPoint(world);
                        if(!Finite(local.x)||!Finite(local.y)||!Finite(local.z))continue;
                        probeTargets.Add(new ProbeTarget{collider=c,selectable=selected,localPoint=local});
                        DiscoveryRow(r,"VERIFIED_TARGET",c,p);break;
                    }
                }
            }
            r.targetCount=probeTargets.Count;
            DiscoveryRow(r,r.targetCount>0?"TARGETS_READY":"NO_VERIFIED_TARGETS_GRID_FALLBACK",null,default);
        }
        static void RunProbe(Result r)
        {
            if(!selector||!selector.isActiveAndEnabled||!probeCamera||selector.SelectionCamera!=probeCamera||!probeCamera.isActiveAndEnabled||probeCamera.targetTexture)throw new InvalidOperationException("Selection camera changed");
            if(!IsCurrentLayout(probeLayout)){r.probeSkipped++;return;}
            Rect rect=probeCamera.pixelRect;if(!Finite(rect.x)||!Finite(rect.y)||!Finite(rect.width)||!Finite(rect.height)||rect.width<=1||rect.height<=1)throw new InvalidOperationException("Invalid camera viewport");
            Vector2 p=default;SparkSelectable expected=null;Collider expectedCollider=null;bool aimed=false;
            // Try cached verified collider targets first; do not mutate the selection or camera.
            for(int i=0;i<probeTargets.Count;i++){
                var t=probeTargets[probeCursor++%probeTargets.Count];
                if(!t.collider||!t.collider.enabled||!t.selectable||!t.selectable.isActiveAndEnabled||t.selectable.GetComponentInParent<SparkLevelLayout>()!=probeLayout)continue;
                if(!TryProject(t.collider.transform.TransformPoint(t.localPoint),out p))continue;
                expected=t.selectable;expectedCollider=t.collider;aimed=true;break;
            }
            if(!aimed){int n=probeCursor++%25;p=new Vector2(rect.x+rect.width*(0.15f+0.175f*(n%5)),rect.y+rect.height*(0.15f+0.175f*(n/5)));}
            if(!rect.Contains(p)||p.x<0||p.y<0||p.x>=width||p.y>=height){r.probeSkipped++;return;}
            r.probes++;
            if(selector.TryGetSelectableUnderPointer(p,out var selected,out var hit)){
                if(selected&&selected.isActiveAndEnabled&&selected.GetComponentInParent<SparkLevelLayout>()==probeLayout&&(!aimed||(selected==expected&&hit.collider==expectedCollider)))r.hits++;
                else r.otherHits++;
            }
        }
        static void Tick()
        {
            if(!running||ending)return;
            try{
                if(!EditorApplication.isPlaying||EditorApplication.isPaused||EditorApplication.isCompiling){Finish("PLAY_STOP_PAUSE_OR_COMPILE");return;}
                if(!CheckEnvironment(EditorApplication.timeSinceStartup))return;
                if(errorCount>0||frustumCount>0||quaternionCount>0){Finish("RUNTIME_ERROR_DETECTED");return;}
                if(!IdentityMatches()){Finish("SCENE_OR_LEVEL_CHANGED");return;}
                if(suite&&Catalog[step]>0&&(manager.IsCompleted||manager.IsFailed)){Finish("NATIVE_LEVEL_ENDED_UNEXPECTEDLY");return;}
                double now=EditorApplication.timeSinceStartup;var r=results[step];
                if(now>=nextMemory){nextMemory=now+1;if(!ReadMemory(out freeBytes)){Finish("MEMORY_UNAVAILABLE");return;}r.minimumFree=Math.Min(r.minimumFree,freeBytes);if(freeBytes<3*GiB){Finish("LOW_PHYSICAL_RAM");return;}}
                if(!capturing){if(now>=deadline)StartCapture(now);return;}
                if(now>=deadline){
                    r.seconds=now-captureStart;CloseCapture();
                    bool metricsOK=r.lastFrame>r.startFrame&&r.samples>=45&&r.values[0].Count>=45&&r.values[1].Count>=45&&r.values[3].Count>=45&&r.values[6].Count>=45;
                    bool probeOK=!IsProbe()||(r.probes>=300&&r.hits>0);
                    r.status=metricsOK&&probeOK?"CAPTURE_COMPLETE":"INSUFFICIENT_EVIDENCE";
                    r.reason=!metricsOK?"Insufficient frame/CPU/GC/used-memory samples":!probeOK?"Probe evidence insufficient: requires 300 measured calls and at least one verified active-layout hit; continuing independent workloads":"Capture requirements satisfied; not gameplay certification";
                    if(!metricsOK){WriteSummary();Finish("INSUFFICIENT_CAPTURE_EVIDENCE: "+r.label+" | samples="+r.samples);return;}
                    step++;WriteSummary();Prepare();return;
                }
                if(Time.frameCount==lastFrame)return;
                lastFrame=Time.frameCount;
                if(IsProbe()&&now>=nextProbe){nextProbe=now+0.1;RunProbe(r);}
                if(now<nextSample)return;nextSample=now+1;
                r.lastFrame=lastFrame;r.samples++;r.seconds=now-captureStart;
                float delta=Time.unscaledDeltaTime;if(Finite(delta)&&delta>=0)r.values[0].Add(delta*1000.0);
                samplesWriter.Write(N(r.seconds)+","+lastFrame+","+Q(currentScene)+","+expectedIndex+","+Q(expectedId)+","+(Finite(delta)?N(delta):"")+","+freeBytes.ToString(Inv)+","+r.probes+","+r.hits);
                for(int i=0;i<counters.Length;i++){long? v=counters[i].Read();samplesWriter.Write(","+(v.HasValue?v.Value.ToString(Inv):""));if(v.HasValue)r.values[i+1].Add(v.Value);}
                samplesWriter.WriteLine();samplesWriter.Flush();
            }catch(Exception e){Finish("CAPTURE_FAILED_"+e.GetType().Name+": "+e.Message);}
        }
        static void Log(string condition,string stack,LogType type){if(!running)return;if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)errorCount++;if(type==LogType.Warning)warningCount++;if(condition.IndexOf("Screen position out of view frustum",StringComparison.OrdinalIgnoreCase)>=0)frustumCount++;if(condition.IndexOf("CompareApproximately(SqrMagnitude(result)",StringComparison.Ordinal)>=0)quaternionCount++;}
        static void CloseCapture(){capturing=false;try{if(samplesWriter!=null)samplesWriter.Dispose();}finally{samplesWriter=null;if(counters!=null){foreach(var c in counters)if(c!=null)try{c.Dispose();}catch{cleanupOk=false;}counters=null;}}}
        static bool cleanupOk=true;
        static string Stat(List<double> v,double p){if(v.Count==0)return "";var a=v.ToArray();Array.Sort(a);int i=Math.Max(0,(int)Math.Ceiling(p*a.Length)-1);return N(a[i]);}
        static void WriteSummary(){if(results==null||string.IsNullOrEmpty(folder))return;using(var w=new StreamWriter(Path.Combine(folder,"Workloads.csv"))){w.WriteLine("Workload,NativeIndex,LevelId,Status,Reason,Samples,Seconds,ProbeCalls,ProbeHits,MinimumAvailableRAMBytes,StartFrame,LastFrame,VerifiedProbeTargets,DiscoveryCalls,EligibleColliders,SkippedProbes,OtherNativeHits");foreach(var r in results)w.WriteLine(Q(r.label)+","+r.nativeIndex+","+Q(r.levelId)+","+Q(r.status)+","+Q(r.reason)+","+r.samples+","+N(r.seconds)+","+r.probes+","+r.hits+","+(r.minimumFree==ulong.MaxValue?"":r.minimumFree.ToString(Inv))+","+r.startFrame+","+r.lastFrame+","+r.targetCount+","+r.discoveryCalls+","+r.eligibleColliders+","+r.probeSkipped+","+r.otherHits);}
            using(var w=new StreamWriter(Path.Combine(folder,"Statistics.csv"))){w.WriteLine("Workload,Metric,SampleCount,P50,P95,Max");foreach(var r in results)for(int i=0;i<r.values.Length;i++){var v=r.values[i];w.WriteLine(Q(r.label)+","+Q(i==0?"FrameDeltaMs":Names[i-1])+","+v.Count+","+Stat(v,.5)+","+Stat(v,.95)+","+Stat(v,1));}}}
        static void Finish(string reason)
        {
            if(!running||ending)return;ending=true;running=false;
            EditorApplication.update-=Watchdog;EditorApplication.playModeStateChanged-=PlayState;AssemblyReloadEvents.beforeAssemblyReload-=Reload;EditorApplication.quitting-=Quit;Application.logMessageReceived-=Log;
            try{CloseCapture();}catch{cleanupOk=false;}
            try{RemoveFrameHook();}catch{cleanupOk=false;hookRemoved=false;}
            try{RestoreBackground();}catch{cleanupOk=false;}
            try{
                if(step<results.Length&&(results[step].status=="CAPTURING"||results[step].status=="WARMUP")){results[step].status="INTERRUPTED";results[step].reason=reason;}
                WriteSummary();int complete=0;foreach(var r in results)if(r.status=="CAPTURE_COMPLETE")complete++;
                File.WriteAllLines(Path.Combine(folder,"Completion.txt"),new[]{"Reason="+reason,"CompletedCaptures="+complete,"RequestedCaptures="+results.Length,"CleanupOK="+cleanupOk,"RuntimeErrorMentions="+errorCount,"WarningMentions="+warningCount,"FrustumMentions="+frustumCount,"QuaternionAssertionMentions="+quaternionCount,"EndUtc="+DateTime.UtcNow.ToString("o"),"EnvironmentLocked="+environmentLocked,"PlayerLoopTicks="+loopTicks,"AdvancingGameFrames="+advancingFrames,"LastHeartbeatFrame="+heartbeatFrame,"FrameHookRemoved="+hookRemoved,"HookReinstalls="+hookRepairs,"RunInBackgroundRestored="+(!backgroundSaved),"FullGameplayCertification=false","FullProjectCompilationCertified=false","AndroidPerformanceCertified=false","BuildPerformed=false","SaveIsolationVerified=false"});
                status=reason+" | "+complete+"/"+results.Length+" captures";
            }catch(Exception e){status="Report failure: "+e.Message;}
            finally{selector=null;probeCamera=null;probeLayout=null;probeTargets.Clear();probeCursor=0;manager=null;approved=null;ending=false;}
        }
        static void PlayState(PlayModeStateChange s){if(s==PlayModeStateChange.ExitingPlayMode)Finish("PLAY_MODE_EXIT");}
        static void Reload(){Finish("ASSEMBLY_RELOAD");}
        static void Quit(){Finish("EDITOR_QUIT");}
    }
}
#endif
