using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ProjectSpark.Gameplay;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using ProjectSpark.FinalCharacter;
using ProjectSpark.SparkV5.Pro;
using Object = UnityEngine.Object;

namespace ProjectSpark.AutoQA.Editor
{
    // Editor-only observer. No source patches, no automatic approval, no rig overrides.
    public sealed partial class SparkAutoQAStudio : EditorWindow
    {
        enum Kind { Observe, PlayerCommand, LabShowcase, ManualCheckpoint, JokerTour }
        enum View { Full, Left, Right, Face, Front, Rear, LeftSide, RightSide, BothHands, Mouth, Shoulders, Wrist, Extended, Orbit, Flight }
        [Serializable] sealed class Step { public bool enabled=true, expectMissingTarget, useNexusAsk, simulatedTouch; public string name="New test"; public Kind kind; public View view; public string command=""; public float seconds=15; }
        [Serializable] sealed class Profile { public List<Step> steps=new List<Step>(); public bool game=true, cinema=false, audio=false, rotate=true; public string targetKey=""; public int fps=24, width=1280; public float sampleHz=10; public CoreEncoderSettings.VideoEncodingQuality quality=CoreEncoderSettings.VideoEncodingQuality.Medium; public bool restoreTarget, guided; public string targetName="", targetLayout=""; }
        [Serializable] sealed class Result { public string name, result, note, evidenceRun; public int stepIndex; public int samples, invalid, errors, voiceSamples, leftJointSpikeSamples, rightJointSpikeSamples; public float maxLeftJointChange, maxRightJointChange; public float bodyTravel, leftTravel, rightTravel, mouthRange, maxLeftError, maxRightError, maxLeftBend, maxRightBend;
            public int hoverSamples, hoverParts, hoverMissingParts, hoverMotionSamples, thrustSamples;
            public float hoverVerticalRange, hoverHorizontalDrift, hoverOrientationDrift, hoverPartDrift, hoverPartTurn;
        }
        [Serializable] sealed class Report { public string started, finished, scene, status, startup, recording; public int enabledSteps; public int level; public double elapsed; public List<Result> results=new List<Result>(); }
        const string Pref="ProjectSpark.AutoQA.Profile.1";
        static readonly BindingFlags Fields=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        Profile profile; Report report; Result current;
        SparkFinalRig rig; SparkProExecutive executive; SparkProLivePanel panel; SparkFinalAnimationLab lab; SparkV5FlightController flight; SparkNativeWireCinematic wire;
        Camera source, shot; RenderTexture target; RecorderController recorder; RecorderControllerSettings settings; readonly List<MovieRecorderSettings> movies=new List<MovieRecorderSettings>();
        StreamWriter telemetry, events; string folder="", status="Open a gameplay level and enter Play Mode.", response=""; int index=-1, tab, answerCount, firstAnswer; double start, stepStart, nextSample, pauseStart; bool running, paused, manualDone, labStarted, everVoice, havePose, closing; float mouthMin,mouthMax; Vector3 lastBody,lastL,lastR; Vector2 scroll; View activeView; bool autoFrame=true; string workflowBefore=""; Renderer[] framingRenderers; float cameraAzimuth=0;
        double nextRefresh, nextPersist; bool captureStarted; string startup="Not checked", recordingState="Not started";
        bool observeOnly, selectionWaiting; List<Step> runSteps; double nextTargetAttempt; Component pinnedTarget; Transform pinnedLayout; SparkSelectable qaSelection;
        const double SelectionWaitSeconds=120;
        List<Step> Steps => runSteps ?? profile.steps;
        string ReportRoot => comparisonEvidenceRoot ?? RecoveryRoot;
        sealed class Check { public string name, detail; public bool ok, required; }
        static void Add(List<Check> list,string name,bool ok,string detail,bool required=true){list.Add(new Check{name=name,ok=ok,detail=detail,required=required});}
        bool HasCommands => !observeOnly && (retrySteps ?? profile.steps).Exists(s=>s.enabled&&s.kind==Kind.PlayerCommand);
        // Match the native motion director's active-layout selection predicate.
        bool HasMotionSelection(out string detail){
            var selection=executive?executive.ActiveSelectionController:null;
            var manager=executive?executive.ActiveLevelManager:null;
            var loader=manager?manager.LayoutLoader:null;
            var layout=loader?loader.ActiveLayout:null;
            var selected=selection?selection.SelectedObject:null;
            if(!layout){detail="No active layout";return false;}
            if(!selected){detail="No selected object; select an active workbench component";return false;}
            if(!selected.gameObject.activeInHierarchy||!selected.transform.IsChildOf(layout.transform)){detail="Selection outside active layout: "+selected.name;return false;}
            detail=selected.name;return true;
        }
        bool NeedsTarget => !observeOnly && profile.steps.Exists(x=>x.enabled&&NeedsMotionSelection(x));
        Transform ActiveLayoutTransform(){
            var manager=executive?executive.ActiveLevelManager:null;
            var loader=manager?manager.LayoutLoader:null;
            var layout=loader?loader.ActiveLayout:null;
            return layout?layout.transform:null;
        }
        static string TargetKey(Component target, Transform layout)
        {
            var indices = new Stack<int>();
            for (var node = target.transform; node != layout; node = node.parent) indices.Push(node.GetSiblingIndex());
            return target.GetType().FullName + ":" + string.Join("/", indices);
        }

        static Component[] Targets(Transform layout) => layout.GetComponentsInChildren<SparkElectronicObject>(false)
            .Cast<Component>().Concat(layout.GetComponentsInChildren<SparkTerminal>(false))
            .Where(item => item && item.gameObject.activeInHierarchy && item.transform != layout).ToArray();

        Component ResolvePinned(out string detail)
        {
            var layout = ActiveLayoutTransform();
            if (!layout || layout.name != profile.targetLayout)
            {
                detail = "Choose a QA component or terminal from this active layout.";
                return null;
            }
            var matches = Targets(layout).Where(item => !string.IsNullOrEmpty(profile.targetKey)
                ? TargetKey(item, layout) == profile.targetKey : item.name == profile.targetName).ToArray();
            detail = matches.Length == 1 ? "QA target: " + matches[0].name : "Choose a unique active-layout target.";
            return matches.Length == 1 ? matches[0] : null;
        }

        void TargetControls()
        {
            profile.restoreTarget = EditorGUILayout.ToggleLeft("Restore explicitly chosen QA target if selection is empty", profile.restoreTarget);
            if (!profile.restoreTarget) return;
            var layout = ActiveLayoutTransform();
            if (!layout) return;
            var items = Targets(layout).OrderBy(item => item is SparkTerminal).ThenBy(item => item.name, StringComparer.Ordinal).ToArray();
            var labels = new[] { "Choose a component or terminal" }.Concat(items.Select(item =>
                (item is SparkTerminal ? "Terminal / " : "Component / ") + item.transform.parent.name + " / " + item.name)).ToArray();
            int previous = profile.targetLayout == layout.name
                ? Array.FindIndex(items, item => TargetKey(item, layout) == profile.targetKey) + 1 : 0;
            int next = EditorGUILayout.Popup("QA target", previous, labels);
            if (next != previous)
            {
                profile.targetLayout = layout.name;
                profile.targetName = next == 0 ? "" : items[next - 1].name;
                profile.targetKey = next == 0 ? "" : TargetKey(items[next - 1], layout);
                Save();
            }
            ResolvePinned(out var detail);
            EditorGUILayout.HelpBox(detail, MessageType.Info);
        }

        bool TargetReady(out string detail)
        {
            if (!profile.restoreTarget) return HasMotionSelection(out detail);
            var layout = executive && executive.ActiveLevelManager && executive.ActiveLevelManager.LayoutLoader
                ? executive.ActiveLevelManager.LayoutLoader.ActiveLayout : null;
            var selection = executive ? executive.ActiveSelectionController : null;
            if (!selection || !pinnedTarget || !pinnedLayout || !layout || layout.transform != pinnedLayout ||
                !pinnedTarget.gameObject.activeInHierarchy || !pinnedTarget.transform.IsChildOf(pinnedLayout))
            {
                detail = "The configured target or its active layout changed.";
                return false;
            }
            if (selection.SelectedObject)
            {
                if (selection.SelectedObject.transform == pinnedTarget.transform) return HasMotionSelection(out detail);
                detail = "The player selected a different object.";
                return false;
            }
            if (Busy() || executive.ExamMode || rig && rig.character && rig.character.WarningActive ||
                EditorApplication.timeSinceStartup < nextTargetAttempt)
            {
                detail = "The authoritative selection is waiting for the safety or ownership gate.";
                return false;
            }
            nextTargetAttempt = EditorApplication.timeSinceStartup + 1;
            if (selection.SelectLayoutTarget(layout, pinnedTarget) && selection.SelectedObject &&
                selection.SelectedObject.transform == pinnedTarget.transform)
            {
                qaSelection = selection.SelectedObject;
                Event("qa_target_restore", pinnedTarget.name);
                return HasMotionSelection(out detail);
            }
            detail = "The native selection controller rejected the configured target.";
            return false;
        }
        static bool NeedsMotionSelection(Step s){if(s.kind!=Kind.PlayerCommand || s.expectMissingTarget)return false;var c=(s.command??"").Trim().TrimEnd('.', '!', '?').ToLowerInvariant();return c=="spark fly to selected"||c=="spark fly to selected component"||c=="spark ability motion left"||c=="spark ability motion right"||c=="spark ability motion dual"||c=="spark ability motion auto"||c=="spark ability motion plan";}
        List<Check> Readiness(){var list=new List<Check>();
            Add(list,"Play Mode",EditorApplication.isPlaying&&!EditorApplication.isPaused,EditorApplication.isPlaying?(EditorApplication.isPaused?"Resume Unity Play Mode":"Running"):"Enter Play Mode");
            bool complete=rig&&rig.gameObject.activeInHierarchy&&rig.character&&rig.body&&rig.visualRoot&&rig.left!=null&&rig.right!=null&&rig.left.hand&&rig.right.hand&&rig.left.shoulder&&rig.right.shoulder&&rig.face;
            Add(list,"Final character rig",complete,complete?rig.name:"Missing or inactive rig, body, shoulders, hands or face");
            Add(list,"Executive",executive,executive?executive.name:"Not bound");
            Add(list,"Spark Live binding",panel&&ReferenceEquals(Field(panel,"executive"),executive),panel?panel.name:"No unique scene panel for this executive",HasCommands);
            Add(list,"Spark Live visibility",panel&&panel.Visible,panel&&panel.Visible?"Open":"Closed; click Open Spark Live below",HasCommands);
            var input=Field(panel,"input") as TMP_InputField;
            Add(list,"Player chat input",input&&input.isActiveAndEnabled&&input.interactable&&string.IsNullOrWhiteSpace(input.text),input&&input.isActiveAndEnabled&&input.interactable?(string.IsNullOrWhiteSpace(input.text)?"Available":"Unsent text; submit or clear manually"):"Open Ask Spark / Chat tab",HasCommands);
            bool selected=HasMotionSelection(out var selectionDetail);
            if(NeedsTarget){
                if(profile.restoreTarget){var candidate=ResolvePinned(out var pinnedDetail);var controller=executive?executive.ActiveSelectionController:null;bool conflict=controller&&controller.SelectedObject&&candidate&&controller.SelectedObject.transform!=candidate.transform;Add(list,"Hand-test target",candidate&&controller&&!conflict,conflict?"Clear different selection or choose it as QA target.":pinnedDetail);}
                else Add(list,"Hand-test target",selected,selectionDetail);
            }else Add(list,"Motion target (not required)",selected,selectionDetail,false);
            Add(list,"Single video recorder",!(profile.game&&profile.cinema),"Choose Game View or Cinematic per pass.");
            Add(list,"Native operations",executive&&!Busy(),executive?(Busy()?"Busy: speech, flight, wiring, arms or workflow":"Idle / no active operation"):"Executive unavailable");
            Add(list,"Safety gate",executive&&!executive.ExamMode&&rig&&rig.character&&!rig.character.WarningActive,"Exam or warning must be inactive");
            Add(list,"Scene camera",source&&source.isActiveAndEnabled,source?source.name:"No active camera",profile.cinema);
            Add(list,"Profile",observeOnly||profile.steps.Exists(s=>s.enabled),observeOnly?"Observe-only: no commands":profile.steps.Count+" configured steps");
            bool valid=observeOnly||!profile.steps.Exists(s=>s.enabled&&(!Fin(s.seconds)||s.seconds<1||s.seconds>3600||s.kind==Kind.PlayerCommand&&string.IsNullOrWhiteSpace(s.command)));
            Add(list,"Step validation",valid,valid?"Durations and commands valid":"Invalid duration or empty command");
            Add(list,"Capture settings",(profile.width==1280||profile.width==1920)&&(profile.fps==24||profile.fps==30||profile.fps==60)&&Fin(profile.sampleHz)&&profile.sampleHz>=2&&profile.sampleHz<=30,"720p/1080p; 24/30/60 FPS; 2–30 Hz");
            Add(list,"Voice output",executive&&executive.SpeakAnswers,"Speech must be enabled in Spark Live for lip-sync evidence",false);
            Add(list,"Audio recording",profile.game&&profile.audio,"Enable Game View audio for spoken evidence",false);
            return list;
        }
        static string Describe(List<Check> checks){var sb=new StringBuilder();foreach(var c in checks)sb.AppendLine((c.ok?"READY":c.required?"BLOCKED":"OPTIONAL")+" | "+c.name+" | "+c.detail);return sb.ToString();}
        void OpenPlayerPanel(){if(!EditorApplication.isPlaying||!executive||executive.ExamMode||rig&&rig.character&&rig.character.WarningActive||Busy()){status="Cannot open player UI during a native operation or outside Play Mode.";return;}try{if(!panel)Bind();if(!panel||!ReferenceEquals(Field(panel,"executive"),executive))throw new InvalidOperationException("No unique Spark Live panel detected for this executive.");if(!panel.Visible){var manager=Field(panel,"manager") as Component;if(!manager)throw new InvalidOperationException("Panel manager unavailable.");Button launcher=null;foreach(var b in manager.GetComponentsInChildren<Button>(false)){if(b.name!="Open Spark Live"||!b.isActiveAndEnabled||!b.interactable)continue;if(launcher)throw new InvalidOperationException("Multiple Spark Live launchers; open manually.");launcher=b;}if(!launcher)throw new InvalidOperationException("Launcher unavailable; open in Game View.");launcher.onClick.Invoke();}var chat=Field(panel,"chatTab") as Button;if(panel.Visible&&chat&&chat.isActiveAndEnabled&&chat.interactable)chat.onClick.Invoke();status=panel.Visible?"Spark Live opened. Check readiness below.":"Panel did not open; inspect UI manager and Console.";}catch(Exception e){status="Open panel: "+e.Message;}Repaint();}
        void Dashboard(){DrawCertificationStatus();var checks=Readiness();int ready=0,required=0;foreach(var c in checks)if(c.required){required++;if(c.ok)ready++;}EditorGUILayout.BeginVertical(EditorStyles.helpBox);var h=new GUIStyle(EditorStyles.boldLabel){fontSize=15};EditorGUILayout.LabelField(running?(paused?"PAUSED • capture continues":"LIVE AUDIT IN PROGRESS"):ready==required?"READY TO CAPTURE":"PREFLIGHT • ACTION REQUIRED",h);if(!running){var r=GUILayoutUtility.GetRect(10,22);EditorGUI.ProgressBar(r,required==0?0:(float)ready/required,$"Readiness {ready}/{required}");}EditorGUILayout.LabelField("Recorder",recordingState,EditorStyles.wordWrappedLabel);EditorGUILayout.LabelField("Session",string.IsNullOrEmpty(folder)?"No attempt yet":Path.GetFileName(folder));if(!string.IsNullOrEmpty(folder)&&Directory.Exists(folder)&&GUILayout.Button("Open current evidence folder"))EditorUtility.RevealInFinder(folder);EditorGUILayout.LabelField("Live state",executive?executive.CharacterState.ToString():"Unbound");EditorGUILayout.LabelField("Workflow / flight",Workflow()+" / "+(flight?flight.FlightStatus:"Unbound"),EditorStyles.wordWrappedLabel);EditorGUILayout.LabelField("Idle performance",rig?rig.LivingIdleStatus:"Unbound",EditorStyles.wordWrappedLabel);HasMotionSelection(out var selectionDetail);EditorGUILayout.LabelField("Motion target",selectionDetail,EditorStyles.wordWrappedLabel);if(running&&selectionWaiting)EditorGUILayout.HelpBox("WAITING FOR SELECTION — click a component in Game View. The test resumes only after a valid active-layout target is present. No command has been sent.",MessageType.Warning);if(running){double elapsed=EditorApplication.timeSinceStartup-start;EditorGUILayout.LabelField("Elapsed / answers",$"{elapsed:F1}s / {answerCount}");int total=0,done=0;foreach(var s in Steps)if(s.enabled)total++;for(int i=0;i<Math.Min(index,Steps.Count);i++)if(Steps[i].enabled)done++;EditorGUI.ProgressBar(GUILayoutUtility.GetRect(10,20),total==0?0:(float)done/total,$"Sequence {done}/{total} completed");if(current!=null){EditorGUILayout.LabelField("Current stage",current.name,EditorStyles.wordWrappedLabel);EditorGUILayout.LabelField("Samples / errors",$"{current.samples} / {current.errors}");EditorGUILayout.LabelField("Mouth range / voice samples",$"{current.mouthRange:F3} / {current.voiceSamples}");EditorGUILayout.LabelField("Hand travel L / R",$"{current.leftTravel:F3} / {current.rightTravel:F3} m");}}EditorGUILayout.EndVertical();}
        void ReadinessUI(){foreach(var c in Readiness()){EditorGUILayout.BeginHorizontal();var color=GUI.contentColor;GUI.contentColor=c.ok?new Color(.4f,.85f,.65f):c.required?new Color(1,.55f,.4f):new Color(.95f,.8f,.4f);GUILayout.Label(c.ok?"READY":c.required?"BLOCKED":"OPTIONAL",EditorStyles.boldLabel,GUILayout.Width(80));GUI.contentColor=color;EditorGUILayout.LabelField(c.name+" — "+c.detail,EditorStyles.wordWrappedLabel);EditorGUILayout.EndHorizontal();}}
        void Persist()
        {
            if (report == null || !Directory.Exists(folder)) return;
            report.recording = recordingState;
            report.startup = startup;
            report.elapsed = EditorApplication.timeSinceStartup - start;
            AtomicWrite(Path.Combine(folder, "report.json"), JsonUtility.ToJson(report, true));
            AtomicWrite(Path.Combine(folder, "Progress_Checkpoint.json"), JsonUtility.ToJson(new Checkpoint
            {
                profile = profile, results = report.results, steps = recoveryPlan ?? Steps.ToArray(), level = report.level, index = LogicalStageIndex,
                scope = attemptScope, sceneDigest = sceneDigest, certification = certification, speakAnswers = executive && executive.SpeakAnswers,
                targetResistanceOhms = pinnedTarget && pinnedTarget is SparkResistor resistor ? resistor.ResistanceOhms : 0f,
                scene = report.scene, status = report.status, updated = DateTimeOffset.Now.ToString("o")
            }, true));
            telemetry?.Flush();
            events?.Flush();
            guidedGeometry?.Flush();
            PersistRecoveryLink();
        }
        void NewAttempt(){startup="Preflight not completed";report=null;folder="";folder=Path.Combine(ReportRoot,DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,6));Directory.CreateDirectory(folder);report=new Report{started=DateTime.Now.ToString("o"),scene=rig?rig.gameObject.scene.path:"Unbound",status="Preflight",level=executive&&executive.ActiveLevelManager&&executive.ActiveLevelManager.ActiveLevel?executive.ActiveLevelManager.ActiveLevel.LevelNumber:0};current=null;index=-1;openedSavedRun=false;attemptScope=Scope(executive ? executive.ActiveLevelManager : null);sceneDigest=SceneHash(report.scene);LoadPriorOutcomes();recordingState="Not started";captureStarted=false;captureElapsed=0;start=EditorApplication.timeSinceStartup;File.WriteAllText(Path.Combine(folder,"profile.json"),JsonUtility.ToJson(profile,true));}
        void Block(string reason){status=reason;recordingState="Not started";report.status=reason;report.finished=DateTime.Now.ToString("o");Persist();File.WriteAllText(Path.Combine(folder,"Report.md"),"# Startup blocked\n\n"+reason+"\n\n"+startup);runSteps=null;Repaint();}

        [MenuItem("Project Spark/QA Studio/Animation and Gameplay Audit")]
        public static void Open(){var w=GetWindow<SparkAutoQAStudio>();w.titleContent=new GUIContent("Spark QA Studio");w.minSize=new Vector2(620,480);w.Show();}
        void OnEnable(){profile=Load();EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=PlayChanged;AssemblyReloadEvents.beforeAssemblyReload+=BeforeReload;}
        void OnDisable(){Finish("Window closed");EditorApplication.update-=Tick;EditorApplication.playModeStateChanged-=PlayChanged;AssemblyReloadEvents.beforeAssemblyReload-=BeforeReload;}
        void BeforeReload(){Finish("Assembly reload");}
        void PlayChanged(PlayModeStateChange s){if(s==PlayModeStateChange.ExitingPlayMode)Finish("Play Mode ended");if(s==PlayModeStateChange.EnteredPlayMode){Bind();status="Play Mode entered. Detect again after level loads.";Repaint();}}
        static Step S(string name,Kind k,View v,float sec,string command="")=>new Step{name=name,kind=k,view=v,seconds=sec,command=command};
        static Profile Default(){var p=new Profile();p.steps.AddRange(new[]{S("Natural idle / Joker variety",Kind.Observe,View.Full,60),S("Takeoff",Kind.PlayerCommand,View.Full,25,"spark take off"),S("Airborne idle",Kind.Observe,View.Full,45),S("Hover command",Kind.PlayerCommand,View.Full,20,"spark hover"),S("Landing",Kind.PlayerCommand,View.Full,25,"spark land"),S("Left hand native cycle",Kind.PlayerCommand,View.Left,45,"spark ability motion left"),S("Right hand native cycle",Kind.PlayerCommand,View.Right,45,"spark ability motion right"),S("Dual hand native cycle",Kind.PlayerCommand,View.Full,60,"spark ability motion dual"),S("Retract hands",Kind.PlayerCommand,View.Full,20,"spark retract arms"),S("Command recovery / status",Kind.PlayerCommand,View.Full,15,"spark flight status"),S("Speech and lip synchronization",Kind.PlayerCommand,View.Face,30,"teach me resistor"),new Step{enabled=false,name="Wiring / selected object / UI manual checkpoint",kind=Kind.ManualCheckpoint,view=View.Full,seconds=180},new Step{enabled=false,name="Isolated animation lab (not normal gameplay)",kind=Kind.LabShowcase,view=View.Full,seconds=120}});return p;}
        static Profile Load(){try{var raw=EditorPrefs.GetString(Pref,"");if(raw.Length>0){var p=JsonUtility.FromJson<Profile>(raw);if(p!=null&&p.steps!=null)return p;}}catch{}return Default();}
        void Save(){if(!certification) EditorPrefs.SetString(Pref,JsonUtility.ToJson(profile));}
        static T FindUnique<T>() where T:Component {var all=Object.FindObjectsByType<T>(FindObjectsSortMode.None);T found=null;foreach(var t in all){if(!t.gameObject.activeInHierarchy)continue;if(found)return null;found=t;}return found;}
        void Bind(){executive=null;flight=null;wire=null;rig=FindUnique<SparkFinalRig>();if(rig&&rig.character){executive=rig.character.GetComponent<SparkProExecutive>();flight=rig.character.GetComponent<SparkV5FlightController>();wire=rig.character.GetComponent<SparkNativeWireCinematic>();}if(!executive)executive=FindUnique<SparkProExecutive>();if(!flight)flight=FindUnique<SparkV5FlightController>();if(!wire)wire=FindUnique<SparkNativeWireCinematic>();panel=null;foreach(var candidate in Object.FindObjectsByType<SparkProLivePanel>(FindObjectsInactive.Include,FindObjectsSortMode.None)){if(!candidate.gameObject.scene.IsValid()||!candidate.gameObject.scene.isLoaded||!executive||!ReferenceEquals(Field(candidate,"executive"),executive))continue;if(panel){panel=null;break;}panel=candidate;}lab=FindUnique<SparkFinalAnimationLab>();source=Camera.main;}
        void OnGUI(){if(profile==null)profile=Load();EditorGUILayout.Space();EditorGUILayout.LabelField("SPARK  /  ANIMATION QA STUDIO",EditorStyles.boldLabel);EditorGUILayout.HelpBox(status,running?MessageType.Info:MessageType.None);tab=GUILayout.Toolbar(tab,new[]{"Control center","Test sequence","Live telemetry","Reports"});if(!running){observeOnly=EditorGUILayout.ToggleLeft("Observation only (120s, no commands)",observeOnly);EditorGUILayout.BeginHorizontal();if(GUILayout.Button("Detect",GUILayout.Height(28))){Bind();status="Detection complete. See readiness.";}if(GUILayout.Button("Open Spark Live",GUILayout.Height(28)))OpenPlayerPanel();if(GUILayout.Button("START AUDIT",GUILayout.Height(28)))Begin();EditorGUILayout.EndHorizontal();}else{EditorGUILayout.BeginHorizontal();if(GUILayout.Button(paused?"Resume":"Pause",GUILayout.Height(28)))TogglePause();if(GUILayout.Button("STOP / SAVE",GUILayout.Height(28)))Finish("Stopped by operator");EditorGUILayout.EndHorizontal();}scroll=EditorGUILayout.BeginScrollView(scroll);Dashboard();
            if (tab == 0) { DrawGuidedControls(); DrawRecoveryControls(); }
            if (tab == 3) DrawGuidedReports();
            if(tab==0){using(new EditorGUI.DisabledScope(running)){ReadinessUI();TargetControls();rig=(SparkFinalRig)EditorGUILayout.ObjectField("Final rig",rig,typeof(SparkFinalRig),true);executive=(SparkProExecutive)EditorGUILayout.ObjectField("Live executive",executive,typeof(SparkProExecutive),true);panel=(SparkProLivePanel)EditorGUILayout.ObjectField("Spark Live panel",panel,typeof(SparkProLivePanel),true);source=(Camera)EditorGUILayout.ObjectField("Scene camera",source,typeof(Camera),true);lab=(SparkFinalAnimationLab)EditorGUILayout.ObjectField("Optional isolated lab",lab,typeof(SparkFinalAnimationLab),true);int capture=EditorGUILayout.Popup("Video capture",profile.game?1:profile.cinema?2:0,new[]{"Telemetry only","Game View + UI","Cinematic"});profile.game=capture==1;profile.cinema=capture==2;profile.audio=EditorGUILayout.Toggle("Game View audio (optional)",profile.audio);profile.rotate=EditorGUILayout.Toggle("Cycle camera views in idle",profile.rotate);profile.width=EditorGUILayout.IntPopup("Capture resolution",profile.width,new[]{"720p","1080p"},new[]{1280,1920});profile.fps=EditorGUILayout.IntPopup("Capture FPS",profile.fps,new[]{"24","30","60"},new[]{24,30,60});profile.quality=(CoreEncoderSettings.VideoEncodingQuality)EditorGUILayout.EnumPopup("Video quality",profile.quality);profile.sampleHz=EditorGUILayout.Slider("Telemetry samples/sec",profile.sampleHz,2,30);if(GUILayout.Button("Save settings"))Save();if(!EditorApplication.isPlaying&&GUILayout.Button("Enter Play Mode"))EditorApplication.EnterPlaymode();if(GUILayout.Button("Open reports root")){Directory.CreateDirectory(ReportRoot);EditorUtility.RevealInFinder(ReportRoot);}}
            if(running){EditorGUILayout.BeginHorizontal();if(GUILayout.Button(paused?"Resume scheduling":"Pause scheduling"))TogglePause();if(GUILayout.Button("Stop audit / save evidence"))Finish("Stopped by operator");using(new EditorGUI.DisabledScope(Busy() || dispatchPending)){if(GUILayout.Button("Skip stage")){EndStep("Skipped","Operator skipped this stage.");Next();}}EditorGUILayout.EndHorizontal();if(current!=null&&Steps[index].kind==Kind.ManualCheckpoint&&GUILayout.Button("Mark manual checkpoint complete"))manualDone=true;}}
            else if(tab==1){using(new EditorGUI.DisabledScope(running)){for(int i=0;i<profile.steps.Count;i++){var s=profile.steps[i];EditorGUILayout.BeginVertical(EditorStyles.helpBox);EditorGUILayout.BeginHorizontal();s.enabled=EditorGUILayout.Toggle(s.enabled,GUILayout.Width(20));s.name=EditorGUILayout.TextField(s.name);if(GUILayout.Button("↑",GUILayout.Width(28))&&i>0){(profile.steps[i-1],profile.steps[i])=(profile.steps[i],profile.steps[i-1]);EditorGUILayout.EndHorizontal();EditorGUILayout.EndVertical();break;}if(GUILayout.Button("×",GUILayout.Width(28))){profile.steps.RemoveAt(i);EditorGUILayout.EndHorizontal();EditorGUILayout.EndVertical();break;}EditorGUILayout.EndHorizontal();s.kind=(Kind)EditorGUILayout.EnumPopup("Mode",s.kind);s.view=(View)EditorGUILayout.EnumPopup("Camera",s.view);s.seconds=EditorGUILayout.FloatField("Duration / timeout (s)",s.seconds);if(s.kind==Kind.PlayerCommand)s.command=EditorGUILayout.TextField("Spark Live command",s.command);EditorGUILayout.EndVertical();}if(GUILayout.Button("Add step"))profile.steps.Add(new Step());if(GUILayout.Button("Save reusable profile"))Save();if(GUILayout.Button("Export profile JSON")){var path=EditorUtility.SaveFilePanel("Save profile","","SparkQAProfile","json");if(path.Length>0)File.WriteAllText(path,JsonUtility.ToJson(profile,true));}if(GUILayout.Button("Import profile JSON")){var path=EditorUtility.OpenFilePanel("Load profile","","json");if(path.Length>0)try{var p=JsonUtility.FromJson<Profile>(File.ReadAllText(path));if(p==null||p.steps==null)throw new InvalidDataException("Missing steps");profile=p;Save();}catch(Exception e){status=e.Message;}}if(GUILayout.Button("Restore defaults"))profile=Default();}}
            else if(tab==2){EditorGUILayout.LabelField("Rig",rig?rig.Status:"Not bound");EditorGUILayout.LabelField("Idle",rig?rig.LivingIdleStatus:"—");EditorGUILayout.LabelField("Flight",flight?flight.FlightStatus:"—");EditorGUILayout.LabelField("Face",rig&&rig.face?$"{rig.face.RenderedActivity} / mouth {rig.face.RenderedMouthOpening:F3}":"—");EditorGUILayout.LabelField("Speech",executive?$"Busy {executive.IsProcessing} / playback {executive.PlaybackActive}":"—");EditorGUILayout.LabelField("NEXUS",Workflow());EditorGUILayout.LabelField("Native wiring",wire?wire.Stage.ToString():"—");EditorGUILayout.LabelField("Last answer",response,EditorStyles.wordWrappedLabel);autoFrame=EditorGUILayout.Toggle("Automatic framing",autoFrame);activeView=(View)EditorGUILayout.EnumPopup("Manual camera view",activeView);if(current!=null){EditorGUILayout.LabelField("Samples / invalid / errors",$"{current.samples} / {current.invalid} / {current.errors}");EditorGUILayout.LabelField("Left / right hand path (m)",$"{current.leftTravel:F3} / {current.rightTravel:F3}");EditorGUILayout.LabelField("Mouth opening range",current.mouthRange.ToString("F3"));}cameraAzimuth=EditorGUILayout.Slider("Camera azimuth",cameraAzimuth,-180,180);if(target)GUILayout.Label(target,GUILayout.Width(480),GUILayout.Height(270));}
            else {if(report!=null){EditorGUILayout.LabelField(report.status??"Running"); if(!running&&GUILayout.Button("Retry unresolved stages from checkpoint")) RetryCheckpoint();foreach(var r in report.results)EditorGUILayout.HelpBox(r.name+" | "+r.result+"\n"+r.note,MessageType.None);}EditorGUILayout.SelectableLabel(folder??"",GUILayout.Height(36));if(Directory.Exists(folder)&&GUILayout.Button("Open report folder"))EditorUtility.RevealInFinder(folder);var history=ReportRoot;if(Directory.Exists(history)){EditorGUILayout.LabelField("Previous runs",EditorStyles.boldLabel);var dirs=Directory.GetDirectories(history);Array.Sort(dirs,StringComparer.Ordinal);for(int i=dirs.Length-1;i>=Math.Max(0,dirs.Length-20);i--)if(!running && File.Exists(Path.Combine(dirs[i],"report.json")) && GUILayout.Button(Path.GetFileName(dirs[i])))OpenRun(dirs[i]);}}
            EditorGUILayout.EndScrollView();if(running&&current!=null){if(!running||current==null)return;var elapsed=EditorApplication.timeSinceStartup-stepStart;var fraction=Mathf.Clamp01((float)(elapsed/Math.Max(1,Steps[index].seconds)));var rect=GUILayoutUtility.GetRect(10,20);EditorGUI.ProgressBar(rect,fraction,$"Step {index+1}/{Steps.Count}: {current.name}");}}
        static object Field(object obj,string name)=>obj==null||obj is Object o&&!o?null:obj.GetType().GetField(name,Fields)?.GetValue(obj);
        static object Prop(object obj,string name)=>obj==null||obj is Object o&&!o?null:obj.GetType().GetProperty(name,Fields)?.GetValue(obj);
        object WorkflowObject(){var nexus=Field(panel,"nexus");return Field(nexus,"workflow");}
        string Workflow()=>Prop(WorkflowObject(),"Stage")?.ToString()??"Unavailable";
        bool Busy()=>executive&&(executive.IsProcessing||executive.PlaybackActive)||flight&&flight.IsMoving||wire&&wire.IsPerforming||rig&&(rig.NativeOwnsArm(true)||rig.NativeOwnsArm(false))||Prop(WorkflowObject(),"Busy") is bool b&&b;
        void Begin(){if(running)return;try{guided=profile.guided;if(EditorApplication.isPlaying&&!rig)Bind();NewAttempt();if(HasCommands&&executive&&!executive.ExamMode&&rig&&rig.character&&!rig.character.WarningActive&&!Busy()){var chatInput=Field(panel,"input") as TMP_InputField;if(!panel||!panel.Visible||!chatInput||!chatInput.isActiveAndEnabled)OpenPlayerPanel();}var checks=Readiness();startup=Describe(checks)+"\nLast UI status: "+status;File.WriteAllText(Path.Combine(folder,"startup.txt"),startup);Persist();if(checks.Exists(c=>c.required&&!c.ok)){Block("Startup blocked: "+checks.Find(c=>c.required&&!c.ok).name+". See readiness and startup.txt.");return;}pinnedTarget=profile.restoreTarget&&NeedsTarget?ResolvePinned(out _):null;pinnedLayout=ActiveLayoutTransform();nextTargetAttempt=0;runSteps=observeOnly?new List<Step>{S("Observation-only idle / face / hands",Kind.Observe,View.Full,120)}:retrySteps??JsonUtility.FromJson<Profile>(JsonUtility.ToJson(profile)).steps;retrySteps=null;report.enabledSteps=runSteps.FindAll(x=>x.enabled).Count;report.status="Starting";framingRenderers=rig.visualRoot.GetComponentsInChildren<Renderer>(true);Save();var effective=JsonUtility.FromJson<Profile>(JsonUtility.ToJson(profile));effective.steps=runSteps;File.WriteAllText(Path.Combine(folder,"executed_steps.json"),JsonUtility.ToJson(effective,true));telemetry=new StreamWriter(Path.Combine(folder,"telemetry.csv"));telemetry.WriteLine("time,frame,step,idle,character,face,mouth,playback,workflow,flight,wire,leftLinks,rightLinks,leftGripError,rightGripError,leftBend,rightBend,leftBlocked,rightBlocked,leftCapacity,rightCapacity,leftSampleValid,rightSampleValid,bodyX,bodyY,bodyZ,leftX,leftY,leftZ,rightX,rightY,rightZ,leftWristAngle,rightWristAngle,frameMs,leftJointDelta,rightJointDelta,leftSwing,rightSwing,leftTwist,rightTwist,leftContinuing,rightContinuing,leftTopology,rightTopology,leftSelfContacts,rightSelfContacts,leftOtherArmContacts,rightOtherArmContacts,leftIdleBoundaryContacts,rightIdleBoundaryContacts");events=new StreamWriter(Path.Combine(folder,"events.csv"));events.WriteLine("time,type,message,unityFrame");running=true;paused=false;index=-1;answerCount=0;current=null;start=EditorApplication.timeSinceStartup;executive.AnswerReady+=Answer;Application.logMessageReceived+=Log;StartRecording();report.status="Running";nextPersist=EditorApplication.timeSinceStartup+3;Persist();Next();}catch(Exception e){status="Start failed: "+e.Message;if(!captureStarted)recordingState="Start failed";try{if(Directory.Exists(folder))File.AppendAllText(Path.Combine(folder,"startup.txt"),"\n"+e);}catch{}if(running||settings||events!=null||telemetry!=null)Finish(status);else if(report!=null&&Directory.Exists(folder)){try{Block(status);}catch(Exception saveError){status+=" | Report write failed: "+saveError.Message;}}}}
        void StartRecording(){if(guided && !recordingApprovedStage){recordingState="Starts after native confirmation";return;}if(profile.game&&profile.cinema)throw new InvalidOperationException("Choose one video capture per pass.");if(!profile.game&&!profile.cinema){recordingState="Telemetry only (video disabled)";return;}recordingState="Preparing Recorder";settings=CreateInstance<RecorderControllerSettings>();settings.SetRecordModeToManual();settings.FrameRate=profile.fps;settings.FrameRatePlayback=FrameRatePlayback.Variable;settings.CapFrameRate=false;int w=profile.width,h=w*9/16;if(profile.game)AddMovie(movieName ?? "gameview",new GameViewInputSettings{OutputWidth=w,OutputHeight=h},profile.audio);if(profile.cinema){target=new RenderTexture(w,h,24){name="Spark QA capture"};target.Create();var go=new GameObject("Spark QA temporary camera"){hideFlags=HideFlags.DontSave};shot=go.AddComponent<Camera>();shot.CopyFrom(source);shot.targetTexture=target;shot.depth=source.depth-1;shot.enabled=true;Frame(View.Full,true);AddMovie(movieName ?? "cinematic",new RenderTextureInputSettings{RenderTexture=target},false);}recorder=new RecorderController(settings);recorder.PrepareRecording();if(!recorder.StartRecording())throw new InvalidOperationException("Recorder refused to start; inspect Console.");captureStarted=true;captureStart=EditorApplication.timeSinceStartup;recordingState="Recorder start accepted: "+(profile.game?"Game View ":"")+(profile.cinema?"Cinematic":"");Event("recorder",recordingState);}
        void AddMovie(string name,ImageInputSettings input,bool audio){var m=CreateInstance<MovieRecorderSettings>();movies.Add(m);m.name=name;m.Enabled=true;m.CaptureAudio=audio;m.OutputFile=Path.Combine(folder,name);m.EncoderSettings=new CoreEncoderSettings{Codec=CoreEncoderSettings.OutputCodec.MP4,EncodingQuality=profile.quality};m.ImageInputSettings=input;settings.AddRecorderSettings(m);}
        void Frame(View view, bool snap = false)
        {
            if (!shot || !rig || !rig.body) return;
            Vector3 up = Vector3.up, forward = rig.visualRoot.forward, right = rig.visualRoot.right;
            Bounds bounds = new Bounds(rig.body.position, Vector3.zero);
            switch (view)
            {
                case View.Left:
                case View.Right:
                case View.BothHands:
                case View.Extended:
                case View.Wrist:
                case View.Shoulders:
                    var arm = view == View.Right ? rig.right : rig.left;
                    bounds = ArmBounds(arm, view);
                    if (view is View.BothHands or View.Extended or View.Shoulders) bounds.Encapsulate(ArmBounds(rig.right, view));
                    forward = (forward + right * (view == View.Left ? -.7f : .7f)).normalized;
                    break;
                case View.Face:
                case View.Mouth:
                    if (rig.face.display) bounds = rig.face.display.bounds;
                    if (view == View.Mouth)
                        bounds = new Bounds(bounds.center - up * bounds.extents.y * .4f, bounds.size * .55f);
                    break;
                default:
                    foreach (var renderer in framingRenderers ?? Array.Empty<Renderer>())
                        if (renderer && renderer.enabled && renderer.gameObject.activeInHierarchy &&
                            renderer.bounds.size.sqrMagnitude < 10000f && (renderer.transform.IsChildOf(rig.body) ||
                            renderer.transform.IsChildOf(rig.left.hand) || renderer.transform.IsChildOf(rig.right.hand)))
                            bounds.Encapsulate(renderer.bounds);
                    bounds.Encapsulate(ArmBounds(rig.left, View.Full));
                    bounds.Encapsulate(ArmBounds(rig.right, View.Full));
                    forward = view switch
                    {
                        View.Rear => -forward, View.LeftSide => -right, View.RightSide => right,
                        View.Front => forward, _ => (forward + right * .35f).normalized
                    };
                    break;
            }
            bounds.Expand(view is View.Face or View.Mouth ? .035f : .14f);
            float angle = cameraAzimuth + (view == View.Orbit ? (float)(EditorApplication.timeSinceStartup - stepStart) * 12f : 0f);
            forward = Quaternion.AngleAxis(angle, up) * forward;
            float fov = view is View.Full or View.Flight or View.Orbit ? 45f : 38f;
            float halfAngle = fov * .5f * Mathf.Deg2Rad;
            float distance = Mathf.Max(.13f, bounds.extents.magnitude / Mathf.Sin(halfAngle)) * 1.05f;
            Vector3 position = bounds.center + (forward + up * .12f).normalized * distance;
            Quaternion rotation = Quaternion.LookRotation(bounds.center - position, up);
            shot.fieldOfView = fov;
            shot.orthographic = false;
            shot.nearClipPlane = .007f;
            shot.farClipPlane = Mathf.Max(source ? source.farClipPlane : 100, distance * 5);
            shot.transform.SetPositionAndRotation(position, rotation);
        }

        static Bounds ArmBounds(SparkFinalRig.Arm arm, View view)
        {
            Vector3 seed = view == View.Shoulders ? arm.shoulder.position : arm.hand.position;
            var bounds = new Bounds(seed, Vector3.zero);
            if (view != View.Shoulders)
                foreach (var renderer in arm.hand.GetComponentsInChildren<Renderer>(false))
                    if (renderer && renderer.enabled) bounds.Encapsulate(renderer.bounds);
            if (view != View.Wrist) bounds.Encapsulate(arm.shoulder.position);
            if (view is View.Full or View.Extended or View.Left or View.Right or View.BothHands)
                for (int i = 0; i < arm.activeLinks && i < arm.links.Length; i++)
                {
                    var link = arm.links[i];
                    if (link && link.gameObject.activeInHierarchy)
                        foreach (var renderer in link.GetComponentsInChildren<Renderer>(false))
                            if (renderer.enabled) bounds.Encapsulate(renderer.bounds);
                }
            return bounds;
        }
        void Next(){StopJokerTour();if(recordingApprovedStage){ReleaseCapture();recordingApprovedStage=false;movieName=null;}playerGate=null;while(++index<Steps.Count&&!Steps[index].enabled){}if(index>=Steps.Count){Finish("Sequence completed; review evidence");return;}var s=Steps[index];current=new Result{name=s.name,result="Running",stepIndex=LogicalStageIndex,evidenceRun=Path.GetFileName(folder)};report.results.Add(current);stepStart=EditorApplication.timeSinceStartup;StartOutcome();nextSample=0;firstAnswer=answerCount;workflowBefore=Prop(WorkflowObject(),"RequestId")?.ToString()??"";response="";selectionWaiting=false;manualDone=false;labStarted=false;everVoice=false;havePose=false;mouthMin=float.PositiveInfinity;mouthMax=float.NegativeInfinity;activeView=s.view;status="Running: "+s.name;report.status=status;Event("step",s.name);Persist();if(s.kind==Kind.PlayerCommand){selectionWaiting=true;status="Waiting for safe dispatch: "+s.name;}else if(s.kind==Kind.LabShowcase){if(!lab||lab.rig!=rig||!lab.Play()){EndStep("Skipped","Isolated lab unavailable or refused start.");Next();return;}labStarted=true;}else if(s.kind==Kind.ManualCheckpoint)status="Manual checkpoint: perform normal UI operations and mark complete.";}
        async void SubmitStep(Step step)
        {
            if (NeedsMotionSelection(step) && !TargetReady(out var detail))
            {
                selectionWaiting = true;
                status = "Waiting for motion target: " + detail;
                return;
            }
            selectionWaiting = false;
            StartOutcome();
            status = "Running: " + step.name;
            try
            {
                dispatchPending = true;
                if (Busy()) throw new InvalidOperationException("An existing native owner is busy.");
                if (step.expectMissingTarget && executive.ActiveSelectionController.SelectedObject)
                    throw new InvalidOperationException("The missing-target check requires an empty player selection.");

                var input = Field(panel, "input") as TMP_InputField;
                var send = Field(panel, "send") as Button;
                if (!panel || !panel.Visible) OpenPlayerPanel();
                if (step.useNexusAsk && inputReplay != null)
                {
                    var nexus = Field(panel, "nexus") as SparkNexusPanel;
                    if (!nexus) throw new InvalidOperationException("The production Actions panel is unavailable.");
                    if (!nexus.Visible) await inputReplay(Field(panel, "nexusTab") as Button, step.simulatedTouch);
                    var ask = nexus.GetComponentsInChildren<Button>(false).SingleOrDefault(button => button.name == "Ask");
                    if (!ask || !ask.interactable) throw new InvalidOperationException("The production Ask control is unavailable.");
                    await inputReplay(ask, step.simulatedTouch);
                    Event("gameview_ask", step.simulatedTouch ? "Simulated touch" : "Mouse");
                    input = Field(nexus, "input") as TMP_InputField;
                    send = Field(nexus, "run") as Button;
                }
                else if (panel && (!input || !input.isActiveAndEnabled))
                {
                    if (inputReplay != null) await inputReplay(Field(panel, "chatTab") as Button, step.simulatedTouch);
                    else OpenPlayerPanel();
                }
                if (!running) return;
                if (!panel || !panel.Visible || !input || !input.isActiveAndEnabled || !input.interactable ||
                    !string.IsNullOrWhiteSpace(input.text) || !ReferenceEquals(ActiveLayoutTransform(), pinnedLayout))
                    throw new InvalidOperationException("Spark Live input or authored context changed. Existing player text was preserved.");
                if (NeedsMotionSelection(step) && !TargetReady(out var afterOpen))
                {
                    selectionWaiting = true;
                    status = "Waiting for motion target: " + afterOpen;
                    Event("selection_wait", afterOpen);
                    return;
                }

                workflowBefore = Prop(WorkflowObject(), "RequestId")?.ToString() ?? "";
                firstAnswer = answerCount;
                stepStart = EditorApplication.timeSinceStartup;
                input.SetTextWithoutNotify(step.command);
                if (inputReplay != null)
                {
                    for (int attempt = 0; ; attempt++)
                    {
                        if (!send || !send.isActiveAndEnabled || !send.interactable)
                            throw new InvalidOperationException("The production Send control is unavailable.");
                        await inputReplay(send, step.simulatedTouch);
                        if (!running || !input || string.IsNullOrEmpty(input.text) || answerCount != firstAnswer ||
                            (Prop(WorkflowObject(), "RequestId")?.ToString() ?? "") != workflowBefore) break;
                        // A missed pointer release leaves the fixture text intact. Retry only before receipt.
                        if (attempt >= 2 || input.text != step.command || !panel.Visible || Busy() ||
                            !ReferenceEquals(ActiveLayoutTransform(), pinnedLayout))
                            throw new InvalidOperationException("Spark Live did not consume the Send input. The draft remains available.");
                        Event("gameview_send_retry", step.command);
                    }
                }
                else panel.SubmitText();
                Event(inputReplay == null ? "panel_submit" : step.simulatedTouch ? "gameview_touch_send" : "gameview_send", step.command);
            }
            catch (Exception error)
            {
                if (!running) return;
                EndStep("Blocked", "Player input dispatch failed. " + error.Message);
                Finish("Input dispatch failed");
            }
            finally { dispatchPending = false; }
        }
        void TogglePause(){paused=!paused;if(paused)pauseStart=EditorApplication.timeSinceStartup;else stepStart+=EditorApplication.timeSinceStartup-pauseStart;Event("pause",paused?"Scheduling paused; native actions continue":"Resumed");}
        void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now >= nextRefresh) { nextRefresh = now + .35; Repaint(); }
            if (!running || dispatchPending) return;
            try
            {
                if (EditorApplication.isPaused) { Finish("Unity Play Mode paused; partial evidence saved"); return; }
                if (now >= nextPersist)
                {
                    nextPersist = now + 3;
                    if (captureStarted && recorder != null)
                    {
                        var method = recorder.GetType().GetMethod("IsRecording", Type.EmptyTypes);
                        if (method != null && method.ReturnType == typeof(bool))
                        {
                            if (!(bool)method.Invoke(recorder, null))
                            {
                                recordingState = "Recorder stopped unexpectedly";
                                Finish("Recorder stopped unexpectedly; inspect partial evidence");
                                return;
                            }
                            recordingState = "Recording active (Recorder status)";
                        }
                    }
                    Persist();
                }

                if (!EditorApplication.isPlaying || !rig || !executive) { Finish("Scene/rig unavailable"); return; }
                if (executive.ExamMode || rig.character && rig.character.WarningActive)
                {
                    Finish("Safety stop: exam or warning active");
                    return;
                }

                if (!ReferenceEquals(ActiveLayoutTransform(), pinnedLayout))
                {
                    Finish("Active layout changed. Partial evidence saved against the starting revision.");
                    return;
                }

                var step = Steps[index];
                if (selectionWaiting)
                {
                    Frame(View.Full);
                    if (paused) return;
                    bool busy = Busy();
                    string detail = busy ? "A native owner is still busy." : "Active layout and native state are ready.";
                    if (!busy && (!NeedsMotionSelection(step) || TargetReady(out detail)))
                    {
                        Event("selection_ready", detail);
                        SubmitStep(step);
                        return;
                    }
                    status = "Waiting for safe dispatch. " + detail;
                    if (now - stepStart >= Math.Min(SelectionWaitSeconds, Math.Max(12, step.seconds)))
                    {
                        EndStep("Blocked", detail);
                        Next();
                    }
                    return;
                }

                if (HandleGuidedGate(step, now)) return;
                ReadOutcome();
                if (autoFrame)
                    activeView = profile.rotate && step.kind == Kind.Observe ? (View)((int)((now - stepStart) / 12) % 4) : GuidedFrame(step, now);
                Frame(activeView);
                if (now >= nextSample) { Sample(now); nextSample = now + 1 / Math.Max(2, profile.sampleHz); Repaint(); }
                if (paused) return;

                if (UpdateJokerTour(step, now)) return;
                double elapsed = now - stepStart;
                string workflow = Workflow();
                bool newWorkflow = (Prop(WorkflowObject(), "RequestId")?.ToString() ?? "") != workflowBefore;
                if (workflow == "AwaitingApproval")
                {
                    status = "Waiting for real Spark Live approval.";
                    if (!guided && TryCancelCertificationReview(step)) return;
                    if (!guided && elapsed >= step.seconds)
                    {
                        EndStep("Blocked", "Approval not received before timeout.");
                        Finish("Approval pending; use normal UI to cancel or approve");
                    }
                    return;
                }
                if (step.kind == Kind.ManualCheckpoint && manualDone)
                {
                    EndStep("Review", "Operator marked checkpoint; inspect recording.");
                    Next();
                    return;
                }
                if (step.kind == Kind.LabShowcase && labStarted && lab && !lab.Running)
                {
                    EndStep(lab.ShowcaseCompleted ? "Review" : "Interrupted", lab.Status);
                    Next();
                    return;
                }
                if (step.kind == Kind.PlayerCommand && newWorkflow && workflow is "Failed" or "Cancelled" or "TimedOut" or "Unknown")
                {
                    var reason = Prop(WorkflowObject(), "Detail")?.ToString();
                    EndStep(playerGate?.state == "Declined by player" ? "Declined" : "Blocked", workflow + ": " + (string.IsNullOrWhiteSpace(reason) ? response : reason));
                    Next();
                    return;
                }
                bool nativeSettled = GuidedActionSettled(step);
                if (elapsed < step.seconds && !nativeSettled) return;
                if (!nativeSettled && Busy())
                {
                    EndStep("Timeout", "Native operation still active; no further commands submitted.");
                    Finish("Operation still active; use normal Spark Live controls");
                    return;
                }
                if (step.kind == Kind.PlayerCommand && answerCount == firstAnswer && !(newWorkflow && workflow is "Succeeded" or "Answered"))
                {
                    EndStep("Unverified", "No new answer observed.");
                    Next();
                    return;
                }
                if (certification && step.kind is Kind.Observe or Kind.PlayerCommand)
                {
                    var outcome = VerifyCertificationOutcome(step);
                    if (nativeSettled) Event("guided_native_result", outcome.result + " | " + outcome.note);
                    EndStep(outcome.result, outcome.note);
                }
                else
                {
                    EndStep(step.kind is Kind.ManualCheckpoint or Kind.LabShowcase ? "Timeout" : "Review",
                        "Evidence collected; inspect video and metrics. " + (step.kind == Kind.PlayerCommand ? response : ""));
                }
                Next();
            }
            catch (Exception error)
            {
                Event("exception", error.ToString());
                Finish("Audit error: " + error.Message);
            }
        }
        static bool Fin(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);static bool Fin(Vector3 v)=>Fin(v.x)&&Fin(v.y)&&Fin(v.z);
        static string Q(string s)=>"\""+(s??"").Replace("\"","\"\"")+"\"";static string F(float v)=>v.ToString("R",CultureInfo.InvariantCulture);static string V(Vector3 p)=>F(p.x)+","+F(p.y)+","+F(p.z);
        void Sample(double now){if(current==null)return;SampleGuidedGeometry();if(certification)SampleStationaryHover();var l=rig.left;var r=rig.right;var b=rig.body.position;var lp=l.hand.position;var rp=r.hand.position;float m=rig.face.RenderedMouthOpening;current.samples++;if(Fin(l.maximumJointChange)&&Fin(r.maximumJointChange)){current.maxLeftJointChange=Mathf.Max(current.maxLeftJointChange,l.maximumJointChange);current.maxRightJointChange=Mathf.Max(current.maxRightJointChange,r.maximumJointChange);if(l.maximumJointChange>45)current.leftJointSpikeSamples++;if(r.maximumJointChange>45)current.rightJointSpikeSamples++;}if(!Fin(b)||!Fin(lp)||!Fin(rp)||!Fin(m)||!Fin(l.gripError)||!Fin(r.gripError)||!Fin(l.bendDegrees)||!Fin(r.bendDegrees))current.invalid++;else{if(havePose){current.bodyTravel+=Vector3.Distance(b,lastBody);current.leftTravel+=Vector3.Distance(lp,lastL);current.rightTravel+=Vector3.Distance(rp,lastR);}lastBody=b;lastL=lp;lastR=rp;havePose=true;mouthMin=Mathf.Min(mouthMin,m);mouthMax=Mathf.Max(mouthMax,m);current.mouthRange=mouthMax-mouthMin;current.maxLeftError=Mathf.Max(current.maxLeftError,Mathf.Abs(l.gripError));current.maxRightError=Mathf.Max(current.maxRightError,Mathf.Abs(r.gripError));current.maxLeftBend=Mathf.Max(current.maxLeftBend,l.bendDegrees);current.maxRightBend=Mathf.Max(current.maxRightBend,r.bendDegrees);}if(executive.PlaybackActive){everVoice=true;current.voiceSamples++;}var fields=new[]{(now-start).ToString("F3",CultureInfo.InvariantCulture),Time.frameCount.ToString(),Q(current.name),Q(rig.LivingIdleStatus),Q(executive.CharacterState.ToString()),Q(rig.face.RenderedActivity.ToString()),F(m),executive.PlaybackActive.ToString(),Q(Workflow()),Q(flight?flight.FlightStatus:""),Q(wire?wire.Stage.ToString():""),l.activeLinks.ToString(),r.activeLinks.ToString(),F(l.gripError),F(r.gripError),F(l.bendDegrees),F(r.bendDegrees),l.clearanceBlocked.ToString(),r.clearanceBlocked.ToString(),l.capacityExceeded.ToString(),r.capacityExceeded.ToString(),l.sampleValid.ToString(),r.sampleValid.ToString(),V(b),V(lp),V(rp),F(Quaternion.Angle(Quaternion.identity,l.hand.rotation)),F(Quaternion.Angle(Quaternion.identity,r.hand.rotation)),F(Time.unscaledDeltaTime*1000),F(l.maximumJointChange),F(r.maximumJointChange),F(l.maximumLinkSwing),F(r.maximumLinkSwing),F(l.maximumLinkTwist),F(r.maximumLinkTwist),l.continuingLinkSamples.ToString(),r.continuingLinkSamples.ToString(),l.topologyChanges.ToString(),r.topologyChanges.ToString(),l.latestSolve.selfContacts.ToString(),r.latestSolve.selfContacts.ToString(),l.latestSolve.otherArmContacts.ToString(),r.latestSolve.otherArmContacts.ToString(),l.latestSolve.idleBoundaryContacts.ToString(),r.latestSolve.idleBoundaryContacts.ToString()};telemetry.WriteLine(string.Join(",",fields));}
        void EndStep(string result,string note){if(current==null)return;if(current.invalid>0)result="Invalid samples";else if(current.errors>0&&result is "Passed" or "Review")result="Errors observed";current.result=result;current.note=note+(everVoice?" | Actual playback observed.":" | No speech playback sampled.")+($" | Joint-change proxy max L/R {current.maxLeftJointChange:F1}/{current.maxRightJointChange:F1} deg; samples >45 deg L/R {current.leftJointSpikeSamples}/{current.rightJointSpikeSamples}. Continuing link IDs are tracked from the wrist. Inspect swing, twist and deployment separately.");Event("result",current.name+": "+current.result);current=null;}
        void Answer(string s){answerCount++;response=s;Event("answer",s);}
        void Log(string s,string trace,LogType type){if(!running)return;if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert){if(current!=null)current.errors++;Event(type.ToString(),s+"\n"+trace);}else if(type==LogType.Warning||s.Contains("[Spark Joker]"))Event(type.ToString(),s);}
        void Event(string type,string message){events?.WriteLine((EditorApplication.timeSinceStartup-start).ToString("F3",CultureInfo.InvariantCulture)+","+Q(type)+","+Q(message)+","+Time.frameCount.ToString(CultureInfo.InvariantCulture));}
        string ReleaseCapture()
        {
            guidedGeometry?.Dispose();
            guidedGeometry = null;
            string error = null;
            try
            {
                recorder?.StopRecording();
                if (captureStarted)
                {
                    captureElapsed = EditorApplication.timeSinceStartup - captureStart;
                    recordingState = "Stopped; inspect MP4 files";
                }
            }
            catch (Exception exception) { error = exception.Message; recordingState = "Recorder stop failed: " + error; }
            captureStarted = false;
            recorder = null;
            foreach (var movie in movies) if (movie) DestroyImmediate(movie);
            movies.Clear();
            if (settings) DestroyImmediate(settings);
            settings = null;
            if (shot) { shot.targetTexture = null; DestroyImmediate(shot.gameObject); }
            shot = null;
            if (target) { target.Release(); DestroyImmediate(target); }
            target = null;
            return error;
        }

        void Finish(string reason){if(closing||!running&&settings==null&&events==null&&telemetry==null)return;closing=true;running=false;paused=false;selectionWaiting=false;StopJokerTour();Application.logMessageReceived-=Log;if(executive)executive.AnswerReady-=Answer;try{RecordInterruptedGate(reason);if(current!=null){try{if(labStarted&&lab&&lab.Running)lab.Stop();EndStep("Interrupted",reason);}catch(Exception e){reason+=" | Stage cleanup: "+e.Message;current=null;}}string captureError=ReleaseCapture();if(!string.IsNullOrEmpty(captureError))reason+=" | Recorder stop: "+captureError;telemetry?.Dispose();events?.Dispose();telemetry=null;events=null;if(report!=null&&Directory.Exists(folder)){report.finished=DateTime.Now.ToString("o");report.status=reason;Persist();var sb=new StringBuilder("# Spark QA evidence report\n\n"+reason+"\n\nRecorder: "+recordingState+"\n\nThis is an observation report, not visual certification. Review all video files.\n\n");foreach(var r in report.results)sb.AppendLine($"- {r.name}: {r.result}; samples {r.samples}, invalid {r.invalid}, errors {r.errors}, voice samples {r.voiceSamples}, mouth range {r.mouthRange:F3}, hand paths L/R {r.leftTravel:F3}/{r.rightTravel:F3} m. {r.note}");foreach(var file in Directory.GetFiles(folder,"*.mp4"))sb.AppendLine("- MP4: "+Path.GetFileName(file)+" ("+new FileInfo(file).Length+" bytes; playback not verified)");if((profile.game||profile.cinema)&&Directory.GetFiles(folder,"*.mp4").Length==0)sb.AppendLine("- WARNING: no MP4 found; inspect Recorder console.");File.WriteAllText(Path.Combine(folder,"Report.md"),sb.ToString());}status=reason+". Report: "+folder;}catch(Exception e){status="Cleanup/report error: "+e.Message;}finally{if(!guided||!Busy())RestoreQASelection();if(activeGuided==this)activeGuided=null;recordingApprovedStage=false;movieName=null;runSteps=null;recoveryPlan=null;recoveryIndexes=null;recoveredFrom=null;expiredRequest=null;closing=false;Repaint();}}
    }
}
