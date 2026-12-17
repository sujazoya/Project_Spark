using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Profiling;
using UnityEngine.UI;
using System.IO;
using System.Linq;
using ProjectSpark.UIManagement;
using ProjectSpark.SparkV5.Pro;
using System;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class OmegaRegression
{
    public const string Root="Reports/SparkUIBakerOmegaV2/";
    const string Key="Spark.OmegaV2.Run";
    static string phase;
    static int step, cycles;
    static double since, start;
    static float opened;
    static string progress;
    static SparkUIManager ui;
    static OmegaRegression(){EditorApplication.update+=Tick;}
    static double Now=>EditorApplication.timeSinceStartup;
    static void Log(string s)=>File.AppendAllText(Root+phase+".txt",s+"\n");
    static T[] All<T>() where T:Object=>Object.FindObjectsByType<T>(FindObjectsInactive.Include,FindObjectsSortMode.None);
    static void Measure(string label)
    {
        var cs=All<Canvas>();
        var missing=All<GameObject>().Where(x=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(x)>0).Select(x=>x.scene.name+"/"+x.name).ToArray();
        File.WriteAllLines(Root+phase+label+".missing",missing);
        Log(label+" missingOwners="+missing.Length+" shopCards="+All<RectTransform>().Count(t=>t.name.StartsWith("ShopItem_")));
        int active=cs.Count(c=>c.isActiveAndEnabled);
        Log($"{label} elapsed={Now-start:F3} resolution={Screen.width}x{Screen.height} canvas={cs.Length} active={active} inactive={cs.Length-active} rect={All<RectTransform>().Length} graphics={All<Graphic>().Length} buttons={All<Button>().Length} objects={All<GameObject>().Length} live={All<SparkProLivePanel>().Length} allocated={Profiler.GetTotalAllocatedMemoryLong()} reserved={Profiler.GetTotalReservedMemoryLong()} managed={Profiler.GetMonoUsedSizeLong()} frameMs={Time.unscaledDeltaTime*1000:F2}");
        File.WriteAllLines(Root+phase+label+".csv",cs.Select(c=>$"{c.name},{c.isActiveAndEnabled},{c.GetComponentsInChildren<RectTransform>(true).Length},{c.GetComponentsInChildren<Graphic>(true).Length},{c.GetComponentsInChildren<Button>(true).Length}"));
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(Root+phase+label+".png"));
    }
    public static void Run(string name){
        if(EditorApplication.isPlayingOrWillChangePlaymode||SceneManager.GetActiveScene().name!="Bootstrap"||SceneManager.GetActiveScene().isDirty) throw new InvalidOperationException("Open clean Bootstrap first");
        SessionState.SetString(Key,name);
        EditorApplication.EnterPlaymode();
    }
    static void Next(){step++;since=Now;}
    static void Finish(string result){
        Log(result+" progressionUnchanged="+(progress==PlayerPrefs.GetString("ProjectSpark.LevelProgress","")));
        SessionState.EraseString(Key);phase=null;step=cycles=0;EditorApplication.ExitPlaymode();
    }
    static void Tick(){
        if(!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&File.Exists(Root+"regression.request")){
            File.Move(Root+"regression.request",Root+"run."+DateTime.UtcNow.Ticks);
            OmegaBaker.Verify();
            Run("run"+DateTime.Now.ToString("yyyyMMddHHmmss"));return;
        }
        if(!EditorApplication.isPlaying){
            if(!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&File.Exists(Root+"baseline.request")){
                File.Move(Root+"baseline.request",Root+"baseline.started");Run("before");
            }
            return;
        }
        if(!EditorApplication.isPlayingOrWillChangePlaymode)return;
        phase=SessionState.GetString(Key,"");if(phase=="")return;
        try{
            if(step==0){start=Now;progress=PlayerPrefs.GetString("ProjectSpark.LevelProgress","");Next();return;}
            if(Now-since>120){Finish("TIMEOUT "+step);return;}
            if(step==1&&Now-since>3){
                var boot=All<MonoBehaviour>().FirstOrDefault(x=>x&&x.GetType().Name=="Bootstrap");
                if(!boot||boot.GetType().GetField("navigation",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)?.GetValue(boot)?.ToString()!="Welcome")return;
                Measure("Boot");Next();
            }
            else if(step==2&&Now-since>1){
                var b=All<MonoBehaviour>().FirstOrDefault(x=>x&&x.GetType().Name=="Bootstrap");
                if(!b)throw new Exception("Bootstrap absent");
                b.SendMessage("Enter",SendMessageOptions.RequireReceiver);Next();
            }
            else if(step==3&&SceneManager.GetActiveScene().name=="MainMenu"){
                Log("sceneActivatedSeconds="+(Now-since));Next();
            }
            else if(step==4&&Now-since>5){
                ui=SparkUIManager.Instance;Measure("Menu");Next();
            }
            else if(step==5&&Now-since>1){if(cycles==0)All<MonoBehaviour>().First(x=>x&&x.GetType().Name=="Bootstrap").SendMessage("ResumeLab");opened=Time.realtimeSinceStartup;if(!ui.Open(SparkProLivePanel.PanelId))throw new Exception("open rejected");Next();}
            else if(step==6){
                var p=All<SparkProLivePanel>();if(p.Length>1)throw new Exception("duplicate Live");
                if(p.Length==1&&p[0].Visible){Log("firstVisibleMs="+((Time.realtimeSinceStartup-opened)*1000));Next();}
            }
            else if(step==7&&Now-since>1){if(cycles==0)Measure("Live");Next();}
            else if(step==8&&Now-since>1){ui.Close(SparkProLivePanel.PanelId);Next();}
            else if(step==9&&Now-since>1){
                if(All<SparkProLivePanel>().Any(x=>x.Visible))throw new Exception("close failed");
                if(++cycles<3){step=5;since=Now;return;}
                Measure("Closed");Next();
            }
            else if(step==10&&Now-since>1){
                var owner=Object.FindFirstObjectByType<OmegaLiveLoader>();
                if(!owner)throw new Exception("Missing loader");
                owner.Pressure();Next();
            }
            else if(step==11&&Now-since>1){
                Measure("Evicted");if(All<SparkProLivePanel>().Length!=0)throw new Exception("Not released");
                ui.Open(SparkProLivePanel.PanelId);Next();
            }
            else if(step==12&&Now-since>1&&All<SparkProLivePanel>().Any(x=>x.Visible)){
                var live=All<SparkProLivePanel>().Single();
                live.SendMessage("SelectNexus",true,SendMessageOptions.RequireReceiver);Next();
            }
            else if(step==13&&Now-since>1){
                Measure("Nexus");Log("Nexus instances="+All<SparkNexusPanel>().Length);Next();
            }
            else if(step==14&&Now-since>1){ui.Close(SparkProLivePanel.PanelId);Next();}
            else if(step==15&&Now-since>1){
                if(!ui.Open("Campaign")||!ui.Close("Campaign"))throw new Exception("Campaign cancellation rejected");
                Next();
            }
            else if(step==16&&Now-since>1){
                if(All<ProjectSpark.UI.SparkCampaignPanel>().Any(x=>x.IsOpen))throw new Exception("Cancelled Campaign opened");
                if(!ui.Open("Campaign"))throw new Exception("Campaign retry rejected");
                step=160;since=Now;
            }
            else if(step==160&&Now-since>2&&All<ProjectSpark.UI.SparkCampaignPanel>().Any(x=>x.IsOpen)){
                step=16;
                Measure("Campaign");Log("Campaign visible="+All<ProjectSpark.UI.SparkCampaignPanel>().Any(x=>x.IsOpen));
                Log("Monitor instances="+All<OmegaMonitorView>().Length);Next();
            }
            else if(step==17&&Now-since>1){
                ui.Close("Campaign");
                All<ProjectSpark.UI.SparkCampaignPanel>().Single().ReleaseHiddenView();
                step=170;since=Now;
            }
            else if(step==170&&Now-since>1){
                if(All<ProjectSpark.UI.OmegaCampaignView>().Length!=0)throw new Exception("Campaign was retained");
                if(!ui.Open("Campaign"))throw new Exception("Campaign reopen rejected");
                step=171;since=Now;
            }
            else if(step==171&&Now-since>2&&All<ProjectSpark.UI.SparkCampaignPanel>().Any(x=>x.IsOpen)){
                if(All<ProjectSpark.UI.OmegaCampaignView>().Length!=1)throw new Exception("Campaign duplicate or missing");
                Measure("CampaignAgain");step=172;since=Now;
            }
            else if(step==172&&Now-since>1){
                ui.Close("Campaign");Log("Campaign cancel, release and reopen passed");step=18;since=Now;
            }
            else if(step==18&&Now-since>1){
                var wall=All<OmegaWallView>().Single();wall.master.onClick.Invoke();Next();
            }
            else if(step==19&&Now-since>2){Measure("Master");Next();}
            else if(step==20&&Now-since>1){All<OmegaWallView>().Single().monitor.onClick.Invoke();Next();}
            else if(step==21&&Now-since>2){Measure("Workshop");Next();}
            else if(step==22&&Now-since>1){All<OmegaWallView>().Single().monitor.onClick.Invoke();Next();}
            else if(step>=23&&step<47&&Now-since>1){
                string id=new[]{"shop","inventory","voltage","learning","whiteboard","wires","shop","inventory"}[(step-23)/3];
                switch((step-23)%3){
                    case 0:
                        if(!ui.Open(id))throw new Exception(id+" rejected");
                        break;
                    case 1:
                        if(!ui.Find(id)||!ui.Find(id).IsVisible)throw new Exception(id+" hidden");
                        Measure(id+(step>41?"Again":""));break;
                    case 2:ui.Close(id);break;
                }
                Next();
            }
            else if(step==47&&Now-since>1){Measure("Returned");Next();}
            else if(step==48&&Now-since>1){Finish("completed 3 cycles and reopen");OmegaControlCenter.Compare();}
        }catch(Exception e){Finish(e.ToString());}
    }
}
