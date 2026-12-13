using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        Vector2 scroll; string message="Enter Play Mode and load a level for manual capture, or bind a native adapter for full auto.";
        string resumePath=""; string python="python", ffmpeg="ffmpeg"; bool manualExport;
        GUIStyle hero;
        [MenuItem("Project Spark/Cinematic OMEGA/Open Command Center")]
        public static void Open() { var w=GetWindow<OmegaWindow>("Cinematic OMEGA");w.minSize=new Vector2(510,650); }
        void OnEnable() { settings=new OmegaSettings();if(EditorPrefs.HasKey(Pref))JsonUtility.FromJsonOverwrite(EditorPrefs.GetString(Pref),settings);settings.Normalize();if(string.IsNullOrWhiteSpace(settings.outputRoot))settings.outputRoot=OmegaIO.DefaultRoot;python=EditorPrefs.GetString(Pref+".python","python");ffmpeg=EditorPrefs.GetString(Pref+".ffmpeg","ffmpeg"); }
        void OnDisable() { Save(); }
        void Save() { if(settings!=null) EditorPrefs.SetString(Pref,JsonUtility.ToJson(settings));EditorPrefs.SetString(Pref+".python",python);EditorPrefs.SetString(Pref+".ffmpeg",ffmpeg); }
        void OnInspectorUpdate() { if(OmegaRunner.Active)Repaint(); }
        void OnGUI()
        {
            if(hero==null)hero=new GUIStyle(EditorStyles.boldLabel){fontSize=22,normal={textColor=new Color(.35f,.87f,1)}};
            GUILayout.Space(10);EditorGUILayout.LabelField("CINEMATIC OMEGA",hero);EditorGUILayout.LabelField("SARABIX INTERACTIVE  /  PRODUCTION COMMAND CENTER",EditorStyles.miniBoldLabel);
            var run=OmegaRunner.Active;EditorGUILayout.HelpBox(run?run.Status:message,MessageType.Info);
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
                settings.maxSeconds=EditorGUILayout.IntField("Job timeout (s)",settings.maxSeconds);settings.maxFrames=EditorGUILayout.IntField("Maximum screenshot samples",settings.maxFrames);settings.screenshotEvery=EditorGUILayout.IntField("Screenshot interval (samples)",settings.screenshotEvery);settings.minimumFreeGB=EditorGUILayout.IntField("Disk reserve (GB)",settings.minimumFreeGB);settings.maxJobs=EditorGUILayout.IntField("Maximum jobs",settings.maxJobs);
                EditorGUILayout.HelpBox("Start at 720p. Unity Recorder captures video and the optional game audio mix. Screenshots keep the native Game View. Review rendered pacing and audio before using exports.",MessageType.None);
                Header("02  /  NATIVE AUTOPILOT & AI");
                bridge=(OmegaNativeBridge)EditorGUILayout.ObjectField("Native bridge",bridge,typeof(OmegaNativeBridge),true);
                if(GUILayout.Button("Discover live adapter"))Guard(()=>{var found=UnityEngine.Object.FindObjectsByType<OmegaNativeBridge>(FindObjectsInactive.Exclude,FindObjectsSortMode.None);if(found.Length!=1)throw new InvalidOperationException("Expected one active native adapter; found "+found.Length);bridge=found[0];message="Adapter bound: "+bridge.name;});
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
        void Header(string s){GUILayout.Space(10);EditorGUILayout.LabelField(s,EditorStyles.boldLabel);}
        void Guard(Action a){try{a();}catch(Exception e){message=e.Message;Debug.LogException(e);}}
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
                        if (angle != OmegaAngle.Native) list.Add(new OmegaJob { item = item, angle = angle });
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
