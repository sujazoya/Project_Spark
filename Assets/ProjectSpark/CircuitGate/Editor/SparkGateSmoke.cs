using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.Shelf;
using ProjectSpark.Stability.Sentinel.Editor;
using ProjectSpark.Victory;
using Object=UnityEngine.Object;
using Boot=ProjectSpark.Bootstrap.Bootstrap;
namespace ProjectSpark.CircuitGate.Editor
{
    [InitializeOnLoad]
    internal static class SparkGateSmoke
    {
        const string Root="Reports/CircuitGateIntegration/";
        const string Key="CircuitGate.Smoke";
        const string QA="Spark Gate QA 7b0144";
        const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
        static SparkGateCoordinator gate;
        static LevelGamePlayManager m;
        static Boot boot;
        static int failures;
        static void Note(string line)=>File.AppendAllText(Root+"play.txt",DateTime.UtcNow.ToString("O")+" "+line+"\n");
        static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        static object Read(object o,string name)=>o.GetType().GetField(name,Flags).GetValue(o);
        static void Call(object o,string name,params object[] args)=>o.GetType().GetMethod(name,Flags).Invoke(o,args);
        static string Nav=>Read(boot,"navigation").ToString();
        static T One<T>() where T:Component=>Object.FindObjectsByType<T>(FindObjectsSortMode.None).Single();
        static SparkCircuitGate Overlay=>SparkCircuitGate.Instance;
        static SparkGateSmoke(){
            EditorApplication.delayCall+=Setup;
            EditorApplication.update+=Start;
            EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredEditMode)Restore();};
            EditorApplication.quitting+=Restore;
        }
        static void Restore(){
            if(!SessionState.GetBool(Key+".restore",false))return;
            SessionState.EraseBool(Key+".restore");SessionState.EraseBool(Key);
            if(PlayerSettings.productName==QA)PlayerSettings.productName="SPARK - Beyond the Circuit";
            if(PlayerSettings.companyName==SparkSentinelWindowsSave.Company)PlayerSettings.companyName="SARABIX Interactive";
            Note("Identity restored="+(Application.productName=="SPARK - Beyond the Circuit"&&Application.companyName=="SARABIX Interactive")+" original profile unchanged="+(SparkSentinelWindowsSave.HashOriginalProfile()==File.ReadAllText(Root+"before.digest")));
        }
        static void Setup(){
            if(EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists(Root+"play.request"))return;
            var requestPath = Root + "play.request";
            bool interactive = File.ReadAllText(requestPath).Trim() == "interactive";
            File.Move(requestPath,Root+"play."+DateTime.UtcNow.Ticks);
            try{
                var sc=SceneManager.GetActiveScene();
                Check(sc.name=="Bootstrap"&&SceneManager.sceneCount==1&&!sc.isDirty&&!EditorSceneManager.playModeStartScene,"Need clean Bootstrap");
                Check(sc.GetRootGameObjects().Count(o=>o.GetComponent<SparkCircuitGate>())==1,"Root count");
                Check(PlayerSettings.companyName=="SARABIX Interactive"&&PlayerSettings.productName=="SPARK - Beyond the Circuit","unexpected identity");
                SparkGateOmegaTools.ValidatePrefab();SparkGateOmegaTools.RunTests();
                File.WriteAllText(Root+"before.digest",SparkSentinelWindowsSave.HashOriginalProfile());
                SessionState.SetBool(Key+".restore",true);
                PlayerSettings.companyName=SparkSentinelWindowsSave.Company;
                PlayerSettings.productName=QA;
                Check(Application.productName==QA&&new DirectoryInfo(Application.persistentDataPath).Name==QA,"isolation");
                SparkSentinelWindowsSave.ValidateSaveNamespaces(QA,out bool files,out bool prefs);
                Check(files&&prefs,"isolation canary");
                Note("QA isolated "+Application.unityVersion+" "+EditorUserBuildSettings.activeBuildTarget);
                SessionState.SetBool(Key+".interactive",interactive);
                SessionState.SetBool(Key,true);
                EditorApplication.EnterPlaymode();
            }catch(Exception e){Note("SETUP "+e);Restore();}
        }
        static async Task Until(Func<bool> ready,int seconds=60){
            double deadline=EditorApplication.timeSinceStartup+seconds;
            while(!ready()){
                Check(EditorApplication.isPlaying&&EditorApplication.timeSinceStartup<deadline,"Timeout "+(gate?gate.Stage.ToString():"startup"));
                await Task.Delay(35);
            }
        }
        static async void Start(){
            if(!EditorApplication.isPlaying||!SessionState.GetBool(Key,false))return;
            SessionState.EraseBool(Key);
            bool interactive = SessionState.GetBool(Key+".interactive",false);
            SessionState.EraseBool(Key+".interactive");
            failures = 0;
            try
            {
                if (interactive) await RunInteractive();
                else await Run();
            }
            catch(Exception e){Note("ABORT "+e);failures++;}
            finally{Note("END failures="+failures);EditorApplication.ExitPlaymode();}
        }
        static async Task Route(string name,Action invoke,bool success=true){
            int before=gate.HistoryCount;
            invoke();
            Check(gate.IsBusy&&SparkCircuitGate.IsBlockingGameplayInput,name+" not captured");
            await Until(()=>!gate.IsBusy);
            var entry=gate.GetHistory(0);
            Note($"{name} {entry.Outcome} sec={entry.ElapsedSeconds:F3} reason={entry.Detail} size={Screen.width}x{Screen.height}");
            Check(entry.Outcome==(success?"Succeeded":"Recovered")&&gate.HistoryCount==before+1&&
                !SparkCircuitGate.IsBlockingGameplayInput&&One<SparkCircuitGate>()==Overlay,name+" result");
        }
        static async Task RunInteractive()
        {
            await Until(() => Object.FindFirstObjectByType<Boot>() && Overlay);
            boot = One<Boot>();
            gate = One<SparkGateCoordinator>();
            await Until(() => Nav == "Welcome");
            await Route("interactive enter", () => Call(boot,"Enter"));
            await Route("interactive resume", () => Call(boot,"ResumeLab"));
            Check(Nav == "Playing","interactive lab ready");
            const int captureSeconds = 180;
            ProjectSpark.RuntimeOmega.OmegaPerformanceProbe.Launch(false, captureSeconds);
            double finishAt = EditorApplication.timeSinceStartup + captureSeconds;
            Note("Interactive capture started. Use Game view to play the QA session.");
            await Until(() => EditorApplication.timeSinceStartup >= finishAt &&
                !ProjectSpark.RuntimeOmega.OmegaPerformanceProbe.Current, captureSeconds + 20);
            Note("Interactive capture window finished. Inspect V5 phase coverage before evaluating.");
        }

        static async Task Run(){
            Check(Application.productName==QA,"QA lost");
            await Until(()=>Object.FindFirstObjectByType<Boot>()&&Overlay);
            boot=One<Boot>();gate=One<SparkGateCoordinator>();
            await Until(()=>Nav=="Welcome");
            EditorApplication.ExecuteMenuItem("Project Spark/Adaptive Runtime/V3 - Workload Policy Self Test");
            EditorApplication.ExecuteMenuItem("Project Spark/Adaptive Runtime/V2B - Policy Self Test");
            await Route("preview success",()=>gate.PreviewCoordinated(false));
            await Route("preview failure",()=>gate.PreviewCoordinated(true),false);
            gate.PreviewCoordinated(false);
            await Until(()=>gate.Stage==GateTransaction.Stage.Loading);
            Check(gate.Cancel(gate.ActiveTicket),"cancel loading");
            await Until(()=>!gate.IsBusy);
            Check(gate.GetHistory(0).Outcome=="Recovered","loading cancel");
            Note("PASS simulated in-flight cancellation");
            await Route("early cancel",()=>{gate.PreviewCoordinated(false);Check(gate.Cancel(gate.ActiveTicket),"cancel");},false);
            await Route("enter + duplicate",()=>{Call(boot,"Enter");int t=gate.ActiveTicket;Call(boot,"Enter");Check(t==gate.ActiveTicket,"duplicate");});
            Check(Nav=="Hub"&&Time.timeScale==0,"paused hub");
            m=One<LevelGamePlayManager>();
            for(int i=0;i<6;i++)if(!m.LevelProgression.CanPlayLevel(i))m.LevelProgression.UnlockLevel(i);
            Note("QA-only unlocked through 6. active="+m.ActiveLevelIndex);
            await Route("hub to lab paused",()=>Call(boot,"ResumeLab"));
            Check(Nav=="Playing","lab ownership");
            ProjectSpark.RuntimeOmega.OmegaPerformanceProbe.Launch(false, 180);
            if (m.ActiveLevelIndex != 0)
                await Route("select Level 1 fixture", () => SparkGateRoute.Level(m, 0, "Opening Level 1", () => m.StartLevel(0)));
            Check(m.ActiveLevelIndex == 0, "Level 1 fixture not active");
            await Route("restart",m.RequestRestart);
            await Route("invalid index",()=>SparkGateRoute.Level(m,-1,"Invalid",()=>m.StartLevel(-1)),false);
            Check(SparkGateRoute.Loaded(m,m.ActiveLevelIndex),"source recovery");
            EditorApplication.ExecuteMenuItem("Project Spark/Adaptive Runtime/V2B - Request Covered Trim");
            try{await Victory();}catch(Exception e){Note("Victory failed "+e);failures++;}
            var campaign=One<ProjectSpark.UI.SparkCampaignPanel>();
            campaign.Open();
            await Until(()=>campaign.IsOpen);
            await Route("campaign open 3",()=>Call(campaign,"Launch",2));
            Check(m.ActiveLevelIndex==2&&!campaign.IsOpen,"campaign focus");
            await Route("3 to 4",m.OnNextLevelButtonClicked);
            Check(m.ActiveLevelIndex==3,"4 not active");
            await Route("4 to 5",m.OnNextLevelButtonClicked);
            Check(m.ActiveLevelIndex==4,"5 not active");
            SparkShelfItem stock=null;
            try{stock=await ConnectStock();}
            catch(Exception e){failures++;Note("STOCK "+e);}
            await Route("5 to 6",m.OnNextLevelButtonClicked);
            Check(m.ActiveLevelIndex==5,"6 not active");
            if(stock){
                Check(stock.IsInStorage&&stock.CurrentSlot.Occupant==stock&&!stock.IsMoving,"relocation");
                Note("PASS relocating stock remains registered and stored");
            }
            await Route("hub return",()=>Call(boot,"OpenHub"));
            Note($"Resume preflight {Nav} allowed={m.CanStartLevel(5)} progression={m.LevelProgression.CanPlayLevel(5)} active={m.ActiveLevelIndex} state={m.RuntimeState} input={((SparkGameplayController)Read(boot,"input")).isActiveAndEnabled}");
            await Route("resume",()=>Call(boot,"ResumeLab"));
            Check(Nav=="Playing"&&One<SparkGameplayController>().isActiveAndEnabled,"gameplay focus");
            var current=UnityEngine.EventSystems.EventSystem.current;
            Check(current&&current.currentInputModule is UnityEngine.InputSystem.UI.InputSystemUIInputModule,"UI input");
            Note("PASS gameplay and UI ownership after reveal");
            await Route("previous",m.OnPreviousLevelButtonClicked);
            await Route("next",m.OnNextLevelButtonClicked);
            bool wasEnabled = UnityEngine.Profiling.Profiler.enabled;
            bool wasBinary = UnityEngine.Profiling.Profiler.enableBinaryLog;
            string previousLog = UnityEngine.Profiling.Profiler.logFile;
            try
            {
                UnityEngine.Profiling.Profiler.logFile = Path.GetFullPath("Reports/SparkAdaptiveRuntimeV3V5Validation/ChapterAndReset/scene-reset.raw");
                UnityEngine.Profiling.Profiler.enableBinaryLog = true;
                UnityEngine.Profiling.Profiler.enabled = true;
                await Route("full scene reset",()=>Object.FindFirstObjectByType<SparkSceneReset>().ResetScene());
            }
            finally
            {
                UnityEngine.Profiling.Profiler.enabled = false;
                UnityEngine.Profiling.Profiler.enableBinaryLog = wasBinary;
                UnityEngine.Profiling.Profiler.logFile = previousLog;
                UnityEngine.Profiling.Profiler.enabled = wasEnabled;
            }
            Check(Nav=="Hub"&&One<LevelGamePlayManager>()!=m,"scene rebound");
            EditorApplication.ExecuteMenuItem("Project Spark/Adaptive Runtime/V2B - Capture Memory Report");
            EditorApplication.ExecuteMenuItem("Project Spark/Adaptive Runtime/V5 - Stop and Export Capture");
        }
        static async Task Victory(){
            var bindings=m.SceneBindings;
            Check(bindings.TryGetComponent("PowerSupply_01",out var component),"supply");
            var supply=(SparkPowerSupply)component;
            var use=new SparkInteractionContext(boot,supply,SparkInteractionType.Toggle,SparkToolType.Select,supply.transform.position,Vector3.up,default,supply.gameObject);
            Check(supply.SetOutput(false,use).Succeeded,"power off");
            var builder=Object.FindFirstObjectByType<AAAUI.VFX.SignalWireBuilder>();
            void Link(string a,string b){
                Check(bindings.TryGetTerminal(a,out var x)&&bindings.TryGetTerminal(b,out var y)&&builder.TryConnectTerminals(x,y),"wire "+a);
            }
            Link("Battery_positive","Register_Input");Link("Register_Output","LED_Anode");Link("LED_Cathode","Battery_negative");
            Check(supply.SetOutput(true,use).Succeeded&&m.ElectricalSolver.SolveNow(),"power on");
            await Until(()=>m.IsCompleted,10);
            var director=Object.FindFirstObjectByType<SparkVictoryDirector>();
            Check(director,"victory director");
            await Until(()=>(bool)Read(director,"visible"),8);
            director.Skip();
            await Route("victory continue",director.Continue);
            Check(m.ActiveLevelIndex==1,"next level");
        }
        static async Task<SparkShelfItem> ConnectStock(){
            var shelf=One<SparkObjectShelf>();
            var layout=m.LayoutLoader.ActiveLayout;
            var items=shelf.RegisteredItems.Where(i=>i&&!i.transform.IsChildOf(layout.transform)&&i.GetComponentInChildren<SparkResistor>(true)).ToArray();
            var slots=shelf.RegisteredSlots.Where(s=>s&&s.Kind==SparkShelfSlotKind.Workstation&&s.transform.IsChildOf(layout.transform)).ToArray();
            Note($"Level5 persistent resistors={items.Length} workstation slots={slots.Length}");
            var item=items.FirstOrDefault(i=>i.IsInStorage&&slots.Any(s=>s.CanAccept(i)));
            Check(item,"No eligible stock resistor");
            var slot=slots.First(s=>s.CanAccept(item));
            Check(shelf.MoveToSlot(item,slot),"move rejected");
            await Until(()=>!item.IsMoving&&item.CurrentSlot==slot,15);
            var part=item.GetComponentInChildren<SparkResistor>();
            var wire=Object.FindFirstObjectByType<AAAUI.VFX.SignalWireBuilder>();
            var other=layout.GetComponentsInChildren<SparkTerminal>().First(t=>t&&!t.transform.IsChildOf(item.transform)&&t.isActiveAndEnabled);
            Check(wire&&wire.TryConnectTerminals(part.TerminalA,other)&&m.CircuitSystem.HasConnectionBetween(part.TerminalA,other),"stock wire rejected");
            Note("PASS native connected resistor");
            return item;
        }
    }
}
