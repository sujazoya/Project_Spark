using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor.SceneManagement;
using ProjectSpark.Gameplay;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.AI.Tutorial;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace ProjectSpark.CinematicOmega.Editor
{
    public sealed class OmegaWindow : EditorWindow
    {
        const string Pref="ProjectSpark.CinematicOmega.Settings.v1";
        OmegaSettings settings; OmegaNativeBridge bridge; Camera camera; Transform target; OmegaAngle manualAngle;
        Vector2 scroll; string message="Choose a mode and press Start. Capture uses an offline project with a separate save folder.";
        string resumePath=""; string python="python", ffmpeg="ffmpeg"; bool manualExport;
        GUIStyle hero;
        [MenuItem("Project Spark/Cinematic OMEGA/Open Command Center")]
        public static void Open() { var w=GetWindow<OmegaWindow>("Cinematic OMEGA");w.minSize=new Vector2(510,650); }
        void OnEnable() { current=EditorPrefs.GetString(Pref+".last","");RefreshStatus(); settings=new OmegaSettings();if(EditorPrefs.HasKey(Pref))JsonUtility.FromJsonOverwrite(EditorPrefs.GetString(Pref),settings);settings.Normalize();if(string.IsNullOrWhiteSpace(settings.outputRoot))settings.outputRoot=OmegaIO.DefaultRoot;python=EditorPrefs.GetString(Pref+".python","python");ffmpeg=EditorPrefs.GetString(Pref+".ffmpeg","ffmpeg"); }
        void OnDisable() { Save(); }
        void Save() { if(settings!=null) EditorPrefs.SetString(Pref,JsonUtility.ToJson(settings));EditorPrefs.SetString(Pref+".python",python);EditorPrefs.SetString(Pref+".ffmpeg",ffmpeg); }
        void OnInspectorUpdate() { RefreshStatus();Repaint(); }
        void OnGUI()
        {
            if(hero==null)hero=new GUIStyle(EditorStyles.boldLabel){fontSize=22,normal={textColor=new Color(.35f,.87f,1)}};
            GUILayout.Space(10);EditorGUILayout.LabelField("CINEMATIC OMEGA",hero,GUILayout.Height(32));EditorGUILayout.LabelField("SARABIX INTERACTIVE  /  PRODUCTION COMMAND CENTER",EditorStyles.miniBoldLabel);
            var run=OmegaRunner.Active;EditorGUILayout.HelpBox(run?run.Status:message,MessageType.Info);
            if(!Clone)
            {
                scroll=EditorGUILayout.BeginScrollView(scroll);
                Dashboard();
                EditorGUILayout.EndScrollView();
                return;
            }
            if(run) {
                var r=EditorGUILayout.GetControlRect();EditorGUI.ProgressBar(r,run.Total==0?0:(float)run.Done/run.Total,run.Done+" / "+run.Total+" jobs");
                var take = run.Current;
                if (take != null) EditorGUILayout.LabelField($"{take.angle}   ·   {take.duration:F1}s   ·   {take.renderedFps:F1} rendered FPS   ·   {take.acceptedScreenshots} screenshots");
                if (take != null) EditorGUILayout.LabelField($"{take.targetFps} FPS target   ·   {take.captureBytes / 1048576f:F1} MiB finalized");
                EditorGUILayout.LabelField(run.RunPath,EditorStyles.wordWrappedMiniLabel);
                using(new EditorGUILayout.HorizontalScope()){if(GUILayout.Button(run.Paused?"Resume queue":"Pause after current job"))run.TogglePause();if(GUILayout.Button("SAFE STOP"))run.StopSafely();}
            }
            scroll=EditorGUILayout.BeginScrollView(scroll);
            using(new EditorGUI.DisabledScope(run)) {
                GUILayout.Space(8);Header("01  /  CAPTURE PROFILE");
                using(new EditorGUILayout.HorizontalScope()){settings.outputRoot=EditorGUILayout.TextField("Output root",settings.outputRoot);if(GUILayout.Button("Browse",GUILayout.Width(65))){var p=EditorUtility.OpenFolderPanel("External production folder",settings.outputRoot,"");if(!string.IsNullOrEmpty(p))settings.outputRoot=p;}}
                settings.captureMode=(OmegaCaptureMode)EditorGUILayout.EnumPopup("Outputs",settings.captureMode);
                settings.videoHeight=EditorGUILayout.IntPopup("Video resolution",settings.videoHeight,new[]{"720p","1080p"},new[]{720,1080});
                settings.videoFps=EditorGUILayout.IntPopup("Video FPS target",settings.videoFps,new[]{"24","30"},new[]{24,30});
                settings.captureAudio=EditorGUILayout.Toggle("Include game audio mix",settings.captureAudio);
                settings.cameraOnly=EditorGUILayout.Toggle("Camera-only video",settings.cameraOnly);
                settings.cleanPresentation=EditorGUILayout.Toggle("Clean cinematic presentation",settings.cleanPresentation);
                settings.followGameplay=EditorGUILayout.Toggle("Follow live gameplay events",settings.followGameplay);
                settings.maxSeconds=EditorGUILayout.IntField("Job timeout (s)",settings.maxSeconds);settings.maxFrames=EditorGUILayout.IntField("Maximum screenshot samples",settings.maxFrames);settings.screenshotEvery=EditorGUILayout.IntField("Screenshot interval (samples)",settings.screenshotEvery);settings.minimumFreeGB=EditorGUILayout.IntField("Disk reserve (GB)",settings.minimumFreeGB);settings.maxJobs=EditorGUILayout.IntField("Maximum jobs",settings.maxJobs);
                EditorGUILayout.HelpBox("Start at 720p. Unity Recorder captures video and the optional game audio mix. Screenshots keep the native Game View. Review rendered pacing and audio before using exports.",MessageType.None);
                Header("02  /  NATIVE AUTOPILOT & AI");
                bridge=(OmegaNativeBridge)EditorGUILayout.ObjectField("Native bridge",bridge,typeof(OmegaNativeBridge),true);
                if(GUILayout.Button("Connect isolated V3 adapter"))Guard(()=>{bridge=Bind();message="Adapter connected: "+bridge.name;});
                settings.includeAI=EditorGUILayout.Toggle("Include AI abilities",settings.includeAI);settings.allAngles=EditorGUILayout.Toggle("Replay camera library",settings.allAngles);settings.autoExport=EditorGUILayout.Toggle("Auto export after full run",settings.autoExport);
                using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying||!bridge)) {
                    if(GUILayout.Button("AUDIT NATIVE DISCOVERY"))Guard(()=>{var jobs=BuildJobs();int blocked=Array.FindAll(jobs,j=>!string.IsNullOrEmpty(j.item.blockedReason)).Length;message=$"Discovered {jobs.Length} unique jobs, {blocked} blocked at discovery. Eligible jobs still need runtime verification.";});
                    if(GUILayout.Button("START FULL AUTO PRODUCTION",GUILayout.Height(36)))Guard(()=>{var plan=new OmegaPlan{runId=OmegaIO.NewId(),settings=Copy(),jobs=BuildJobs()};StartCaptureProduction(plan,false);});
                    if(GUILayout.Button("Resume existing automatic session"))Guard(()=>{resumePath=EditorUtility.OpenFolderPanel("Select run folder containing plan.json",settings.outputRoot,"");if(string.IsNullOrWhiteSpace(resumePath))return;var plan=OmegaIO.ReadJson<OmegaPlan>(Path.Combine(resumePath,"plan.json"));if(plan==null||plan.jobs==null||plan.jobs.Length==0||plan.settings==null)throw new IOException("Invalid plan");if(!Path.GetFullPath(resumePath).Equals(Path.GetFullPath(Path.Combine(OmegaIO.Root(plan.settings.outputRoot),plan.runId)),StringComparison.OrdinalIgnoreCase))throw new IOException("Run directory does not match its validated plan");if(Array.Exists(plan.jobs,j=>j.item.kind=="manual"))throw new IOException("Manual sessions are not auto-resumable");var current=BuildJobs();var known=new HashSet<string>();foreach(var j in current)known.Add(j.item.kind+"|"+j.item.id+"|"+j.item.revision+"|"+j.angle);foreach(var j in plan.jobs)if(!known.Contains(j.item.kind+"|"+j.item.id+"|"+j.item.revision+"|"+j.angle))throw new InvalidOperationException("Current discovery/revision/options differ from original plan");StartCaptureProduction(plan,false,resumePath);});
                }
                if(!bridge)EditorGUILayout.HelpBox("Full auto requires the real Project Spark adapter. Manual capture is independent. No guessed gameplay calls.",MessageType.Warning);
                Header("03  /  MANUAL DIRECTOR");
                manualAngle=(OmegaAngle)EditorGUILayout.EnumPopup("Camera angle",manualAngle);camera=(Camera)EditorGUILayout.ObjectField("Camera",camera,typeof(Camera),true);target=(Transform)EditorGUILayout.ObjectField("Subject",target,typeof(Transform),true);settings.manualSeconds=EditorGUILayout.Slider("Duration (s)",settings.manualSeconds,1,120);
                using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying)){if(GUILayout.Button("CAPTURE CURRENT GAMEPLAY",GUILayout.Height(32)))Guard(()=>{if(manualAngle!=OmegaAngle.Native&&(!camera||!target))throw new InvalidOperationException("Assign camera and subject for directed shots");var item=new OmegaItem{id=SceneManager.GetActiveScene().name,title="Manual live gameplay",kind="manual",revision="unverified"};StartCaptureProduction(new OmegaPlan{runId=OmegaIO.NewId(),settings=Copy(),jobs=new[]{new OmegaJob{item=item,angle=manualAngle}}},true);});}
                Header("04  /  MEDIA FACTORY");
                python=EditorGUILayout.TextField("Python executable",python);ffmpeg=EditorGUILayout.TextField("FFmpeg executable",ffmpeg);manualExport=EditorGUILayout.Toggle("Include manual footage (review)",manualExport);
                if(GUILayout.Button("Encode & curate selected run"))Guard(()=>{var p=EditorUtility.OpenFolderPanel("Select completed run",settings.outputRoot,"");if(string.IsNullOrWhiteSpace(p))return;LaunchExport(p);});
                if(GUILayout.Button("Open output library"))Guard(()=>EditorUtility.RevealInFinder(OmegaIO.Root(settings.outputRoot)));
                Header("05  /  INTEGRATION AUDIT");
                if(GUILayout.Button("Inspect loaded project types"))Guard(AuditTypes);
                if(GUILayout.Button("Save preferences")){settings.Normalize();Save();message="Saved.";}
            }
            EditorGUILayout.EndScrollView();
        }
        const string MenuScene="Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";
        const string WorkerKey=Pref+".worker";
        enum Production { Selected, Range, Campaign, SparkAI, Character, MultiAngle, Screenshots, Store, Ads, Marketing }
        static readonly string[] Choices={"Auto play selected level","Auto play selected level range","Full campaign production",
            "Spark AI showcase","Character showcase","Multi-angle cinematic recording","Screenshot factory",
            "Play Console assets","Ads, reels & trailers","Full auto marketing production"};
        [Serializable] sealed class Request
        {
            public string action;
            public Production mode;
            public int first=1,last=1,quality;
            public OmegaSettings settings;
        }
        Request choice=new Request{mode=Production.Marketing};
        string current,stage,resources;
        bool advanced;
        static string Worker=>Environment.GetEnvironmentVariable("SPARK_OMEGA_JOB");
        static bool Clone=>Environment.GetEnvironmentVariable("SPARK_OMEGA_ISOLATED")=="YES";
        static string FileAt(string root,string file)=>Path.Combine(root,file);
        static bool Exists(string root,string file)=>!string.IsNullOrEmpty(root)&&File.Exists(FileAt(root,file));
        bool Busy=>Exists(current,"request.json")&&!Exists(current,"done.txt")&&OwnsLock();
        bool OwnsLock()
        {
            try
            {
                string path=Path.Combine(OmegaIO.DefaultRoot,"command.lock");
                if (!File.Exists(path)) return false;
                using(var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None)) return false;
            }
            catch(IOException){return true;}
        }
        void RefreshStatus()
        {
            if(Clone)return;
            try
            {
                resources=OmegaIO.Headroom(out _,out _);
                if(!Exists(current,"request.json"))return;
                string file=Exists(current,"done.txt")?"done.txt":"stage.txt";
                if(Exists(current,file)) stage=File.ReadAllText(FileAt(current,file));
                if(file!="done.txt"&&!Busy && DateTime.UtcNow-File.GetLastWriteTimeUtc(FileAt(current,"request.json"))>TimeSpan.FromSeconds(12))
                    stage="Launch interrupted. Inspect Unity.log or retry the saved queue.";
            }catch(IOException){}
        }
        void Dashboard()
        {
            bool busy=Busy;
            EditorGUILayout.LabelField(resources??"Checking resource headroom…",EditorStyles.wordWrappedMiniLabel);
            if(!string.IsNullOrEmpty(stage))EditorGUILayout.HelpBox(stage,MessageType.Info);
            using(new EditorGUI.DisabledScope(busy))
            {
                Header("01    PRODUCTION");
                choice.mode=(Production)EditorGUILayout.Popup("Mode",(int)choice.mode,Choices);
                if(choice.mode!=Production.Campaign)
                    choice.first=EditorGUILayout.IntSlider(choice.mode==Production.Range?"First level":"Level",choice.first,1,130);
                if(choice.mode==Production.Range)choice.last=EditorGUILayout.IntSlider("Last level",Math.Max(choice.first,choice.last),choice.first,130);
                choice.quality=EditorGUILayout.Popup("Quality",choice.quality,new[]{"Safe   /   720p · 24 fps","HD Production   /   1080p · 30 fps target","AAA Cinematic   /   Adaptive"});
                string info=choice.mode==Production.Marketing?"Selected level, Spark, teaching and a separate Level 21 physical measurement. Includes automatic promotional edits.":
                    choice.mode==Production.Campaign || choice.mode==Production.Range?"Reviewed construction only, plus the supported Level 21 measurement. Unsupported levels stay blocked.":
                    "Only available workflows run. Unapproved wiring stays blocked. Level 20 is protected.";
                EditorGUILayout.HelpBox(info,MessageType.None);
                if(GUILayout.Button("START  /  "+Choices[(int)choice.mode].ToUpperInvariant(),GUILayout.Height(40)))Guard(()=>Dispatch("Start"));
                if(GUILayout.Button("CHECK PRODUCTION READINESS",GUILayout.Height(27)))Guard(()=>Dispatch("Audit"));
                if(GUILayout.Button("PREPARE PRODUCTION ENVIRONMENT",GUILayout.Height(27)))Guard(()=>Dispatch("Prepare"));
                if(GUILayout.Button("Resume or recover previous capture…",GUILayout.Height(25)))Guard(()=>{
                    var folder=EditorUtility.OpenFolderPanel("Select Auto_… folder containing request.json",OmegaIO.DefaultRoot,"");
                    if(!string.IsNullOrEmpty(folder))Dispatch("Start",folder);
                });
            }
            if(busy && stage!=null && stage.StartsWith("Encoding"))
                EditorGUILayout.HelpBox("Capture has finished. Checking exported media before opening the folder.",MessageType.None);
            else if(busy)
            {
                using(new EditorGUILayout.HorizontalScope())
                {
                    bool paused=Exists(current,"pause");
                    if(GUILayout.Button(paused?"RESUME":"PAUSE AFTER TAKE",GUILayout.Height(30))) Guard(()=>{
                        if(paused)File.Delete(FileAt(current,"pause"));else File.WriteAllText(FileAt(current,"pause"),"pause");
                    });
                    if(GUILayout.Button("SAFE STOP",GUILayout.Height(30)))Guard(()=>File.WriteAllText(FileAt(current,"stop"),"stop"));
                }
            }
            if(GUILayout.Button("OPEN OUTPUT LIBRARY",GUILayout.Height(27)))EditorUtility.RevealInFinder(OmegaIO.Root(OmegaIO.DefaultRoot));
            if(Exists(current,"catalog.txt")&&GUILayout.Button("View native workflows and approval blockers"))
                EditorUtility.OpenWithDefaultApp(FileAt(current,"catalog.txt"));
            if(Exists(current,"results.txt")&&GUILayout.Button("View capture evidence and failures"))
                EditorUtility.OpenWithDefaultApp(FileAt(current,"results.txt"));
            advanced=EditorGUILayout.Foldout(advanced,"Media tools and source audit",true);
            if(advanced){
                python=EditorGUILayout.TextField("Python executable",python);
                ffmpeg=EditorGUILayout.TextField("FFmpeg executable",ffmpeg);
                if(GUILayout.Button("Inspect loaded project types"))Guard(AuditTypes);
                if(GUILayout.Button("Encode a selected run"))Guard(()=>{var path=EditorUtility.OpenFolderPanel("Select take folder",OmegaIO.DefaultRoot,"");if(path!="")LaunchExport(path);});
            }
        }
        // Same entry point for unattended Editor invocations and the Command Center Start button.
        public static void StartFromCommandCenter()
        {
            var window=GetWindow<OmegaWindow>("Cinematic OMEGA");
            var args=Environment.GetCommandLineArgs();
            string Value(string key) { int i=Array.IndexOf(args,key);return i>=0&&i+1<args.Length?args[i+1]:null; }
            if(Value("-omegaMode") is string mode)window.choice.mode=(Production)Enum.Parse(typeof(Production),mode);
            if(Value("-omegaLevel") is string number)window.choice.first=int.Parse(number);
            window.Dispatch("Start",Value("-omegaResume"));
        }
        void Dispatch(string action,string resume=null)
        {
            if(Clone || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Use the source Editor in idle Edit Mode after import and compilation.");
            if(OwnsLock())throw new InvalidOperationException("A production session already owns the sandbox.");
            for(int i=0;i<SceneManager.sceneCount;i++)if(SceneManager.GetSceneAt(i).isDirty)
                throw new InvalidOperationException("Save your intended scene changes first. No scene was saved automatically.");
            if(PrefabStageUtility.GetCurrentPrefabStage()!=null || Resources.FindObjectsOfTypeAll<ScriptableObject>().Any(o=>o&&EditorUtility.IsPersistent(o)&&EditorUtility.IsDirty(o)&&AssetDatabase.GetAssetPath(o).StartsWith("Assets/")))
                throw new InvalidOperationException("Close Prefab Mode and save pending project asset edits before synchronization.");
            string script=Path.Combine(OmegaNativeSafety.ProjectRoot,"CinematicOmegaTools","Start-IsolatedProduction.ps1");
            if(!File.Exists(MenuScene)||!File.Exists(script)||!File.Exists(Path.Combine(Path.GetDirectoryName(script),"produce.py"))||EditorUtility.scriptCompilationFailed)
                throw new IOException("Check MainMenu, the production tools and Unity compilation.");
            string library=OmegaIO.Root(OmegaIO.DefaultRoot);
            OmegaIO.CheckDisk(library,15);
            string path=Path.GetFullPath(resume??Path.Combine(library,"Auto_"+OmegaIO.NewId()));
            if(!string.Equals(Path.GetDirectoryName(path),library,StringComparison.OrdinalIgnoreCase)||
                !System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(path),@"^Auto_[0-9_]+[a-f0-9]{8}$"))throw new IOException("Select a production Auto_ folder directly inside the output library.");
            var request=new Request{action=action,mode=choice.mode,first=choice.first,last=choice.mode==Production.Range?choice.last:choice.first,quality=choice.quality,settings=Copy()};
            if(resume!=null)
            {
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Use the real production folder.");
                request=OmegaIO.ReadJson<Request>(FileAt(path,"request.json"));
                if(request.action!="Start")throw new IOException("Only a previous production capture can resume.");
                request.settings.pythonExe=python;request.settings.ffmpegExe=ffmpeg;
                string history=Directory.CreateDirectory(Path.Combine(path,"previous_"+OmegaIO.NewId())).FullName;
                foreach(string f in new[]{"stage.txt","done.txt","Unity.log","request.json","captured.txt","results.txt","error.txt","media.ready","pause","stop","catalog.txt","encode.log"})
                    if(Exists(path,f))File.Move(FileAt(path,f),FileAt(history,f));
            }
            else
            {
                request.settings.autoExport=false; // the launcher encodes after the isolated Editor releases RAM
                request.settings.cameraOnly=false;request.settings.captureAudio=true;
                request.settings.cleanPresentation=true;request.settings.followGameplay=true;
                request.settings.captureMode=request.mode==Production.Screenshots?OmegaCaptureMode.Screenshots:OmegaCaptureMode.VideoAndScreenshots;
                request.settings.maxSeconds=300;request.settings.maxFrames=3600;request.settings.screenshotEvery=24;
                request.settings.minimumFreeGB=Math.Max(15,request.settings.minimumFreeGB);
            }
            request.settings.outputRoot=path;
            OmegaIO.WriteJson(FileAt(path,"request.json"),request);
            var info=new System.Diagnostics.ProcessStartInfo("powershell.exe",
                "-NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File \""+script+"\" -Request \""+path+"\""+(action=="Prepare"?" -PrepareOnly":""))
                {UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=OmegaNativeSafety.ProjectRoot};
            using(var launched=System.Diagnostics.Process.Start(info))if(launched==null)throw new IOException("Unable to start isolated production.");
            EditorPrefs.SetString(Pref+".last",current=path);
            stage="Checking production requirements…";message="Job folder: "+current;
            Debug.Log("Cinematic OMEGA Command Center: "+current);
        }
        internal static OmegaNativeBridge[] LiveAdapters() =>
            Resources.FindObjectsOfTypeAll<OmegaNativeBridge>()
                .Where(x=>x&&x.isActiveAndEnabled&&x.gameObject.scene.IsValid()&&!EditorUtility.IsPersistent(x)).ToArray();
        internal static OmegaSparkV3Bridge Bind()
        {
            if(!OmegaNativeSafety.IsIsolated(out var why))throw new InvalidOperationException(why);
            if(OmegaNativeSafety.IndependentWorkActive())throw new InvalidOperationException("Independent assessment in progress.");
            var manager=OmegaNativeSafety.Unique<LevelGamePlayManager>();
            if(!OmegaNativeSafety.Ready(manager))throw new InvalidOperationException("Wait for the level layout, bindings, circuit and solver.");
            var existing=LiveAdapters();
            if(existing.Length==1 && existing[0] is OmegaSparkV3Bridge current)return current;
            if(existing.Length>0)throw new InvalidOperationException("Conflicting adapters: "+string.Join(", ",existing.Select(x=>x.GetType().Name+" on "+x.name))+". Restart isolated Play Mode.");
            var go=new GameObject("[OMEGA V3 Native - temporary]"){hideFlags=HideFlags.DontSave};
            DontDestroyOnLoad(go);
            return go.AddComponent<OmegaSparkV3Bridge>();
        }
        static void Stage(string line)=>File.WriteAllText(Path.Combine(Worker,"stage.txt"),line);
        public static void RunIsolated()
        {
            if(!Clone||!Exists(Worker,"request.json")||!string.Equals(OmegaNativeSafety.ProjectRoot,Environment.GetEnvironmentVariable("SPARK_OMEGA_PROJECT"),StringComparison.OrdinalIgnoreCase)
                ||!Application.productName.EndsWith("-OMEGA-SANDBOX",StringComparison.Ordinal)||Application.companyName!="Project Spark Cinematic QA")
                throw new InvalidOperationException("Start production in the source Command Center to prepare the isolated Editor.");
            try
            {
                Stage("Loading saved MainMenu in the offline clone");
                EditorSceneManager.OpenScene(MenuScene);
                GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
                SessionState.SetBool(WorkerKey,true);
                Hook();
                EditorApplication.isPlaying=true;
            }
            catch(Exception e){File.WriteAllText(FileAt(Worker,"error.txt"),e.Message);EditorApplication.Exit(1);}
        }
        [InitializeOnLoadMethod] static void Hook()
        {
            if(!Clone||!SessionState.GetBool(WorkerKey,false))return;
            EditorApplication.playModeStateChanged-=State;
            EditorApplication.playModeStateChanged+=State;
        }
        static void State(PlayModeStateChange change)
        {
            if(change==PlayModeStateChange.EnteredPlayMode)Produce();
            if(change==PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(WorkerKey);
                EditorApplication.Exit(Exists(Worker,"captured.txt")?0:1);
            }
        }
        static async Task WaitUntil(Func<bool> condition,string what)
        {
            double deadline=EditorApplication.timeSinceStartup+45;
            while(!condition())
            {
                if(Exists(Worker,"stop"))throw new OperationCanceledException();
                if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException("Timed out waiting for "+what);
                await Task.Delay(120);
            }
        }
        static OmegaJob[] SelectJobs(Request request,OmegaItem[] items)
        {
            var jobs=new List<OmegaJob>();
            void Add(OmegaItem item,params OmegaAngle[] shots)
            {
                foreach(var shot in shots)jobs.Add(new OmegaJob{item=item,angle=shot});
            }
            var mode=request.mode;
            bool full=mode==Production.Marketing;
            bool visuals=mode is Production.Character or Production.MultiAngle or Production.Screenshots or Production.Ads || full;
            foreach(var item in items.OrderBy(x=>x.levelNumber))
            {
                if(item.levelNumber<request.first||item.levelNumber>request.last)
                {
                    if(!(full&&item.kind=="measurement"&&item.levelNumber==21))continue;
                }
                switch(item.kind)
                {
                    case "level":
                        if(mode is Production.Character or Production.SparkAI)break;
                        Add(item,OmegaAngle.Native);
                        if(visuals&&item.replayable)Add(item,OmegaAngle.Wide);
                        break;
                    case "showcase":
                        if(visuals)
                        {
                            Add(item,OmegaAngle.Hero,OmegaAngle.Macro,OmegaAngle.Orbit);
                            if(mode!=Production.Character)Add(item,OmegaAngle.Top,OmegaAngle.Wide);
                        }
                        else if(mode==Production.Selected)Add(item,OmegaAngle.Hero);
                        break;
                    case "measurement":
                        if(mode is not (Production.Character or Production.SparkAI))
                            Add(item,mode==Production.Store?OmegaAngle.Native:OmegaAngle.Wide);
                        break;
                    case "ai":
                        if(mode is Production.SparkAI or Production.Selected or Production.Store || full || mode==Production.Ads)
                        {
                            if(mode==Production.SparkAI||item.id.EndsWith("_question_1")||item.id.EndsWith("_question_4"))
                                Add(item,item.replayable&&mode!=Production.Store?OmegaAngle.Hero:OmegaAngle.Native);
                        }
                        break;
                }
            }
            return jobs.ToArray();
        }
        static async void Produce()
        {
            string output=Worker;
            try
            {
                if(!OmegaNativeSafety.IsIsolated(out var why))throw new InvalidOperationException(why);
                var request=OmegaIO.ReadJson<Request>(FileAt(output,"request.json"));
                if(request.mode==Production.Campaign){request.first=1;request.last=130;}
                if(request.first<1||request.last>130||request.first>request.last||request.first==20&&request.last==20)
                    throw new InvalidOperationException("Choose a supported level between 1 and 130. Level 20 is protected.");
                Stage("Waiting for level progression and gameplay services");
                LevelGamePlayManager manager=null;
                await WaitUntil(()=> (manager=UnityEngine.Object.FindObjectsByType<LevelGamePlayManager>(FindObjectsSortMode.None)
                    .FirstOrDefault(x=>x.isActiveAndEnabled)) && manager.LevelProgression!=null,"the campaign manager");
                int? slot=manager.GetCampaignLevelIndices().Where(i=>manager.GetLevel(i) is { } level &&
                    level.LevelNumber>=request.first && level.LevelNumber<=request.last && level.LevelNumber!=20 && manager.CanStartLevel(i))
                    .Select(i=>(int?)i).FirstOrDefault();
                if(!slot.HasValue||!manager.StartLevel(slot.Value))throw new InvalidOperationException("The selected range has no startable native level in the isolated profile.");
                await WaitUntil(()=>OmegaNativeSafety.Ready(manager)&&manager.HasCurrentElectricalEvaluation&&Camera.main,"the camera and official electrical evaluation");
                await WaitUntil(()=>UnityEngine.Object.FindObjectsByType<ProjectSpark.FinalCharacter.SparkFinalRig>(FindObjectsSortMode.None)
                    .Any(x=>x.isActiveAndEnabled&&x.face&&x.face.display),"the original Spark character");
                var bridge=Bind();
                var adapters=LiveAdapters();
                if(adapters.Length!=1||adapters[0]!=bridge)throw new InvalidOperationException("Adapter ownership failed after binding: "+adapters.Length+" active.");
                bridge.FirstLevel=request.first;bridge.LastLevel=request.last;bridge.IncludeShowcases=true;
                bridge.EnableDirectedAngles=true;bridge.EnableQuestions=true;
                if(request.mode==Production.Marketing){bridge.FirstLevel=Math.Min(21,request.first);bridge.LastLevel=Math.Max(21,request.last);}
                Stage("V3 connected · validating level revisions and existing approvals");
                if(!bridge.BeginIsolatedSession(out why))throw new InvalidOperationException(why);
                bridge.EndIsolatedSession();
                var items=bridge.Discover();
                var jobs=SelectJobs(request,items);
                File.WriteAllLines(FileAt(output,"catalog.txt"),items.Select(x=>$"L{x.levelNumber} | {x.kind} | {x.id} | {x.title} | {x.revision} | {x.blockedReason??"candidate, execution required"}"));
                int blocked=jobs.Count(j=>!string.IsNullOrEmpty(j.item.blockedReason));
                if(jobs.Length==0)throw new InvalidOperationException("No supported workflow in this selection. See catalog.txt.");
                if(request.action=="Audit")
                {
                    File.WriteAllText(FileAt(output,"captured.txt"),$"V3 connected · {jobs.Length} selected · {blocked} blocked at discovery · See catalog for revisions. No capture requested.");
                    return;
                }
                var unload=Resources.UnloadUnusedAssets();
                await WaitUntil(()=>unload.isDone,"release of unused assets");
                var profile=request.settings;
                profile.outputRoot=output;profile.autoExport=false;
                string ram=OmegaIO.Headroom(out double free,out double commit);
                bool hd=request.quality!=0 && free>=7 && commit>=9;
                string quality=hd?"1080p / 30 target":request.quality==0?"720p / 24 target":"Reduced to 720p / 24 to retain RAM and commit headroom";
                profile.videoHeight=hd?1080:720;profile.videoFps=hd?30:24;
                profile.Normalize();
                if(jobs.Length>profile.maxJobs)throw new InvalidOperationException("Selected queue exceeds the configured job limit.");
                var plan=new OmegaPlan{settings=profile,runId="take",jobs=jobs};
                string path=Path.Combine(output,plan.runId);
                if(File.Exists(Path.Combine(path,"plan.json")))
                {
                    var previous=OmegaIO.ReadJson<OmegaPlan>(Path.Combine(path,"plan.json"));
                    if(!previous.jobs.Select(j=>j.Key).SequenceEqual(jobs.Select(j=>j.Key)))
                        throw new InvalidOperationException("A level, plan or workflow revision changed. Start a fresh production.");
                    if(previous.settings.videoHeight==720){profile.videoHeight=720;profile.videoFps=24;quality="Resuming 720p / 24";}
                    else if(!hd)throw new IOException("Insufficient headroom to resume HD. Use a fresh Safe session.");
                }
                // A failed cleanup marker remains evidence for its Play Mode session.
                // Only retire it after the new isolated session passes native idle checks.
                if(Exists(path,"isolation_recovery_required.txt"))
                {
                    if(!bridge.RecoveryIdle())
                        throw new InvalidOperationException("Original hands, probes or Engineering Control have not returned to idle.");
                    File.Move(FileAt(path,"isolation_recovery_required.txt"),FileAt(output,"previous_cleanup_"+OmegaIO.NewId()+".txt"));
                }
                foreach(var prior in new[]{"session_status.txt","BLOCKED.txt"})
                    if(Exists(path,prior))File.Move(FileAt(path,prior),FileAt(output,"previous_"+OmegaIO.NewId()+"_"+prior));
                var lines=new List<string>{why,"Adapter: one V3 | "+Application.persistentDataPath,quality+" | "+ram};
                var owner=UnityEngine.Object.FindFirstObjectByType<SparkSuperAbilityDirector>();
                var draw=SparkNexusCatalog.Native().FirstOrDefault(x=>x.Id=="wire.draw"&&!x.DeveloperOnly);
                if(draw!=null)lines.Add("NEXUS: "+draw.Id+" / "+draw.ExecutionMode+" / "+draw.Approval);
                if(owner && owner.isActiveAndEnabled)
                {
                    lines.Add("OMEGA: "+owner.OmegaMode+" / "+owner.TitanStage);
                    var whyChronos=owner.OmegaBlocker("chronos record");
                    lines.Add("CHRONOS: "+(string.IsNullOrEmpty(whyChronos)?"Local field available. No time controls applied.":whyChronos));
                }
                string evidence=FileAt(output,"results.txt");
                File.WriteAllLines(evidence,lines);
                if(Exists(output,"stop"))throw new OperationCanceledException();
                var run=OmegaRunner.Create();
                run.StartProduction(plan,bridge,false);
                bool stopping=false;
                while(OmegaRunner.Active)
                {
                    if(Exists(output,"stop")){stopping=true;run.StopSafely();}
                    if(!stopping && run.Paused!=Exists(output,"pause"))run.TogglePause();
                    var take=run.Current;
                    string status=stopping?"Recovering":run.Paused?"Pause queued / paused":run.Status;
                    Stage($"V3 connected · L{manager.ActiveLevel?.LevelNumber} · {run.Done}/{run.Total} · {blocked} blocked at discovery\n{status} · {take?.angle} · {take?.duration:F1}s · {take?.renderedFps:F1} fps · {take?.acceptedScreenshots} stills\n{quality} · {OmegaIO.Headroom(out _,out _)}");
                    await Task.Delay(400);
                }
                if(Exists(path,"BLOCKED.txt"))throw new IOException(File.ReadAllText(FileAt(path,"BLOCKED.txt")));
                if(!Exists(path,"session_status.txt")||Exists(path,"isolation_recovery_required.txt"))
                    throw new IOException("Capture halted. See the session status and Unity.log.");
                int passed=0,failed=0,other=0;
                foreach(var job in jobs)
                {
                    string dir=OmegaIO.JobDirectory(path,job);
                    if(!Exists(dir,"result.json"))continue;
                    var r=OmegaIO.ReadJson<OmegaResult>(FileAt(dir,"result.json"));
                    if(r.status=="Passed")passed++;else if(r.status=="Blocked")failed++;else other++;
                    lines.Add($"L{job.item.levelNumber} | {job.item.kind} | {r.angle} | {r.status} | {r.evidence} {r.reason} | {r.renderedFps:F1} fps | {r.acceptedScreenshots} stills");
                }
                File.WriteAllLines(evidence,lines);
                string summary=File.ReadAllText(FileAt(path,"session_status.txt"))+$" · {passed} captured · {failed} blocked · {other} failed/interrupted · {jobs.Length-passed-failed-other} pending · {quality}";
                if(passed>0&&!stopping)File.WriteAllText(FileAt(output,"media.ready"),"ready");
                File.WriteAllText(FileAt(output,"captured.txt"),summary);
            }
            catch(OperationCanceledException){File.WriteAllText(FileAt(output,"captured.txt"),"Stopped before recording.");}
            catch(Exception e){File.WriteAllText(FileAt(output,"error.txt"),e.Message);Debug.LogException(e);}
            finally
            {
                if(OmegaRunner.Active)OmegaRunner.Active.StopSafely();
                while(OmegaRunner.Active)await Task.Delay(150);
                EditorApplication.isPlaying=false;
            }
        }
        void Header(string s){GUILayout.Space(10);EditorGUILayout.LabelField(s,EditorStyles.boldLabel);}
        void Guard(Action a){try{a();}catch(Exception e){message=e.Message;Debug.LogWarning("Cinematic OMEGA: "+message);}}
        OmegaSettings Copy(){settings.Normalize();settings.pythonExe=python;settings.ffmpegExe=ffmpeg;Save();return JsonUtility.FromJson<OmegaSettings>(JsonUtility.ToJson(settings));}
        OmegaJob[] BuildJobs()
        {
            if(!bridge)throw new InvalidOperationException("Bind native adapter");var items=bridge.Discover();if(items==null||items.Length==0)throw new InvalidOperationException("Adapter discovered no native items");settings.Normalize();var keys=new HashSet<string>();var list=new List<OmegaJob>();
            foreach (var item in items)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.id) || string.IsNullOrWhiteSpace(item.revision) ||
                    (item.kind != "level" && item.kind != "ai"))
                    throw new InvalidOperationException("Invalid native item (kind/id/revision required)");
                if (item.kind == "ai" && !settings.includeAI) continue;
                if (!keys.Add(item.kind + "|" + item.id)) throw new InvalidOperationException("Duplicate native item: " + item.id);
                list.Add(new OmegaJob { item = item, angle = OmegaAngle.Native });
                if (settings.allAngles && item.replayable)
                {
                    if (item.kind == "ai") list.Add(new OmegaJob { item = item, angle = OmegaAngle.Hero });
                    else foreach (OmegaAngle angle in Enum.GetValues(typeof(OmegaAngle)))
                        if (angle is not (OmegaAngle.Native or OmegaAngle.Hand or OmegaAngle.Instrument))
                            list.Add(new OmegaJob { item = item, angle = angle });
                }
                if (list.Count > settings.maxJobs)
                    throw new InvalidOperationException("Job count exceeds limit; use a smaller scope in the adapter or increase maximum jobs.");
            }
            if(list.Count==0)throw new InvalidOperationException("No jobs selected");return list.ToArray();
        }
        void StartCaptureProduction(OmegaPlan plan,bool manual,string resume=null){OmegaRunner.Create().StartProduction(plan,bridge,manual,camera,target,resume);message="Production started. Focus Game View.";}
        void LaunchExport(string path){OmegaExport.Start(path,python,ffmpeg,manualExport);message="Export process launched. See Marketing_Export/report.json when finished; inspect status before use.";}
        void AuditTypes()
        {
            string[] names={"SparkLevelSelector","LevelGamePlayManager","SparkCircuitSystem","SparkSelectionController","SparkSuperAbilityDirector"};
            var lines=new List<string>{"Presence and command discovery. Execution requires a supported native capture job."};
            var components = TypeCache.GetTypesDerivedFrom<MonoBehaviour>();
            foreach(string name in names)
                lines.Add(name+": "+string.Join(", ",components
                    .Where(type=>type.Name==name).Select(type=>type.FullName).DefaultIfEmpty("Not found")));
            lines.Add(typeof(SparkAILevelContext).FullName);
            var commands=SparkNexusCatalog.Native().Where(c=>!c.DeveloperOnly).OrderBy(c=>c.Id).ToArray();
            lines.Add($"NEXUS player routes: {commands.Length}");
            foreach(var command in commands)lines.Add($"{command.Id} | {command.ExecutionMode} | {command.Approval}");
            lines.Add($"OMEGA command phrases declared: {SparkSuperAbilityDirector.Commands.Distinct(StringComparer.Ordinal).Count()}");
            if(bridge && EditorApplication.isPlaying)
                foreach(var job in BuildJobs())
                    lines.Add($"{job.item.levelNumber} | {job.item.kind} | {job.item.title} | {job.angle} | {job.item.blockedReason ?? "capture candidate"}");
            string root=OmegaIO.Root(settings.outputRoot);
            string report=Path.Combine(root,"integration_audit_"+OmegaIO.NewId()+".txt");
            File.WriteAllLines(report,lines);
            message="Audit written: "+report;
        }
    }
}
