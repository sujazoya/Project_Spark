using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Profiling;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.Shelf;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.UIManagement;
using ProjectSpark.FinalCharacter.Editor;
using ProjectSpark.GlobalServices.NativeProgression;
using ProjectSpark.RuntimeOmega;
using AAAUI.VFX;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class V10WorkingCheck
{
    const string Root="Reports/SparkRuntimeOmegaV10/Certification/WorkingProject/";
    const string Key="V10WorkingCheck.Active";
    const string Pref="ProjectSpark.LevelProgress";
    static bool running;
    static int failed;
    static double Clock=>EditorApplication.timeSinceStartup;
    static void Log(string s)=>File.AppendAllText(Root+"events.txt",DateTime.UtcNow.ToString("O")+" "+s+"\n");
    static void Check(bool ok,string s){if(!ok)throw new Exception(s);}
    static void Test(string name,Action a){try{a();Log("PASS "+name);}catch(Exception e){failed++;Log("FAIL "+name+" "+e);}}
    static T One<T>() where T:Component=>Object.FindObjectsByType<T>(FindObjectsSortMode.None).Single();
    const string NormalCompany="SARABIX Interactive", NormalName="SPARK - Beyond the Circuit";
    const string Company="Project Spark Sentinel QA", Product="V10-Working-0ae549cf772d";
    static V10WorkingCheck(){
        EditorApplication.update+=Tick;
        EditorApplication.playModeStateChanged+=state=>{
            if(state==PlayModeStateChange.EnteredEditMode)Restore();
        };
        EditorApplication.quitting+=Restore;
        EditorApplication.delayCall+=Start;
    }
    static void Restore(){
        if(!SessionState.GetBool(Key+".restore",false))return;
        SessionState.EraseBool(Key+".restore");SessionState.EraseBool(Key);
        if(PlayerSettings.productName==Product)PlayerSettings.productName=NormalName;
        if(PlayerSettings.companyName==Company)PlayerSettings.companyName=NormalCompany;
        Log("Restored="+(Application.companyName==NormalCompany&&Application.productName==NormalName)+" production digest unchanged="+
            (File.ReadAllText(Root+"production.before")==ProjectSpark.Stability.Sentinel.Editor.SparkSentinelWindowsSave.HashOriginalProfile()));
    }
    static void Start(){
        if(EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists(Root+"run.request"))return;
        File.Move(Root+"run.request",Root+"started."+DateTime.UtcNow.Ticks);
        try{
            var scene=SceneManager.GetActiveScene();
            Check(Application.dataPath.Replace('\\','/')=="D:/Debug_Project/Project_Spark/Assets","project");
            Check(!EditorSceneManager.playModeStartScene&&SceneManager.sceneCount==1&&!scene.isDirty&&scene.path=="Assets/My_Assets/_Project_Spark/Scenes/Boot/Bootstrap.unity","clean Bootstrap required");
            Check(PlayerSettings.companyName==NormalCompany&&PlayerSettings.productName==NormalName,"identity");
            File.WriteAllText(Root+"production.before",ProjectSpark.Stability.Sentinel.Editor.SparkSentinelWindowsSave.HashOriginalProfile());
            SessionState.SetBool(Key+".restore",true);
            PlayerSettings.companyName=Company;
            PlayerSettings.productName=Product;
            Log("Unity "+Application.unityVersion+" "+SystemInfo.graphicsDeviceType+" target="+EditorUserBuildSettings.activeBuildTarget);
            Check(Application.companyName==Company&&Application.productName==Product,"application identity");
            Check(new DirectoryInfo(Application.persistentDataPath).Name==Product,"persistent path");
            Check(!PlayerPrefs.HasKey(Pref)&&!PlayerPrefs.HasKey("ProjectSpark.Economy.v1"),"prefs already exist");
            ProjectSpark.Stability.Sentinel.Editor.SparkSentinelWindowsSave.ValidateSaveNamespaces(Product,out var files,out var prefs);
            Check(files&&prefs,"canary");
            Log("PASS QA file and PlayerPrefs isolation");
            SessionState.SetBool(Key,true);
            EditorApplication.EnterPlaymode();
        }catch(Exception e){Log("Setup failed "+e);Restore();}
    }
    static async void Tick(){
        if(!SessionState.GetBool(Key,false)||running||!EditorApplication.isPlaying)return;
        running=true;
        SessionState.EraseBool(Key);
        try{Check(Application.productName==Product&&Application.companyName==Company,"isolation in Play Mode");await Exercise();}
        catch(Exception e){failed++;Log("ABORT "+e);}
        finally{Log("END failures="+failed); EditorApplication.ExitPlaymode();}
    }
    static async Task Until(Func<bool> ok,int limit=90){
        double start=Clock;
        while(!ok()){Check(Clock-start<limit,"Timeout");await Task.Delay(50);}
    }
    [Serializable] public class Entry{public bool unlocked,completed;public int completionCount;}
    [Serializable] public class Data{public int version=1;public Entry[] levels;}
    static void Projection(LevelGamePlayManager m){
        var map=AssetDatabase.LoadAssetAtPath<SparkNativeCampaignMap>("Assets/ProjectSpark/GlobalServices/NativeProgression/Configuration/SparkNativeCampaignMap.asset");
        var rows=NativeProjectionRules.Capture(m,out var campaign);
        Check(NativeProjectionRules.Validate(map.campaignId,map.entries,campaign,rows,out var reason),reason);
        Check(map.approvedFingerprint==NativeProjectionRules.Fingerprint(campaign,rows),"fingerprint");
        Check(!m.IsCampaignLevel(130)&&!m.CanStartLevel(130)&&m.GetLevel(130)==m.GetLevel(112),"duplicate");
        for(int i=1;i<=130;i++){
            var earned=NativeProjectionRules.LocalAchievements(Enumerable.Range(1,i).Concat(new[]{i,0,131}));
            Check(earned.Length==i+new[]{1,5,10,25,50,75,100,130}.Count(v=>i>=v)&&earned.Contains("level_"+i.ToString("D3"))&&!earned.Contains("motherboard_master_120"),"achievement "+i);
        }
    }
    static void RoundTrip(SparkLevelProgression p,int n){
        var fixture=new Data{levels=Enumerable.Range(0,n).Select(i=>new Entry{unlocked=true,completed=i<130,completionCount=i<130?i+1:0}).ToArray()};
        PlayerPrefs.SetString(Pref,JsonUtility.ToJson(fixture));
        p.Load();p.Save();
        var saved=JsonUtility.FromJson<Data>(PlayerPrefs.GetString(Pref));
        Check(saved.version==1&&saved.levels.Length==131,"schema");
        for(int i=0;i<130;i++){
            var e=saved.levels[i];
            Check(e.unlocked&&e.completed&&e.completionCount==i+1&&p.GetCompletionCount(i)==i+1,"slot "+i);
        }
        Check(!p.CanPlayLevel(130),"duplicate unlocked");
    }
    static Dictionary<string,string> Snapshot(){
        PlayerPrefs.Save();
        var result=new Dictionary<string,string>();
        using var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Unity\UnityEditor\"+Application.companyName+"\\"+Application.productName);
        Check(key!=null,"QA registry missing");
        using var hash=System.Security.Cryptography.SHA256.Create();
        foreach(var name in key.GetValueNames()){
            var v=key.GetValue(name);
            var data=v as byte[]??System.Text.Encoding.UTF8.GetBytes(Convert.ToString(v,System.Globalization.CultureInfo.InvariantCulture));
            result["pref/"+name]=Convert.ToBase64String(hash.ComputeHash(data));
        }
        var path=Application.persistentDataPath;
        if(Directory.Exists(path))foreach(var file in Directory.GetFiles(path,"*",SearchOption.AllDirectories))
            {
            var rel=Path.GetRelativePath(path,file).Replace('\\','/');
            if(rel.StartsWith("ProjectSparkVoice/")&&(rel.EndsWith(".wav")||rel.Contains(".wav.")))continue;
            result["file/"+rel]=ProjectSpark.Stability.Sentinel.Editor.SparkSentinelWindowsSave.HashFile(file);
            }
        return result;
    }
    static async Task Exercise(){
        MonoBehaviour boot=null;
        await Until(()=>{boot=Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).FirstOrDefault(x=>x&&x.GetType().Name=="Bootstrap");return boot&&boot.GetType().GetField("navigation",BindingFlags.NonPublic|BindingFlags.Instance)?.GetValue(boot)?.ToString()=="Welcome";});
        boot.SendMessage("Enter");
        await Until(()=>SceneManager.GetActiveScene().name=="MainMenu"&&Object.FindFirstObjectByType<LevelGamePlayManager>());
        await Task.Delay(4000);
        boot.SendMessage("ResumeLab");
        await Task.Delay(1200);
        var m=One<LevelGamePlayManager>();
        Log("Missing scene components="+Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None).Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)));
        var p=m.LevelProgression;
        Log("Bootstrap MainMenu active="+m.ActiveLevelIndex+" levels="+m.LevelCount);
        Check(p&&new SerializedObject(p).FindProperty("saveKey").stringValue==Pref,"progression key");
        Test("campaign and local achievements",()=>Projection(m));
        p.Save();
        string fresh=PlayerPrefs.GetString(Pref);
        
        PlayerPrefs.SetString(Pref,fresh);p.Load();
        if(!m.CanStartLevel(20))p.UnlockLevel(20);
        if(m.ActiveLevelIndex!=0)Check(m.StartLevel(0),"start L1");
        await Task.Delay(1500);
        p.Save();string baseline=PlayerPrefs.GetString(Pref);
        File.WriteAllText(Root+"qa-baseline.json",baseline);
        var svc=SparkEconomyService.Instance;
        Test("QA inventory purchase",()=>{
            var item=svc.Catalog.Items.Where(x=>x!=null&&x.prefab&&x.sellForCoins&&x.coinPrice>0).OrderBy(x=>x.coinPrice).First();
            if(svc.Coins<item.coinPrice)Check(svc.TryGrantRecycleCoins(item.coinPrice),"seed funds");
            int count=svc.GetItemCount(item.id),coins=svc.Coins;
            Check(svc.TryPurchase(item.id,false,out _)&&svc.GetItemCount(item.id)==count+1&&svc.Coins==coins-item.coinPrice,"purchase");
        });
        string econKey=svc?new SerializedObject(svc).FindProperty("saveKey").stringValue:"ProjectSpark.Economy.v1";
        var economy=PlayerPrefs.GetString(econKey);
        File.WriteAllText(Root+"economy-check.txt",econKey+"\n"+Convert.ToBase64String(System.Security.Cryptography.SHA256.Create().ComputeHash(System.Text.Encoding.UTF8.GetBytes(economy))));
        var initial=Snapshot();
        Log("QA save entries="+initial.Count+" economy present="+(economy.Length>0));
        var ex=Object.FindFirstObjectByType<SparkProExecutive>();
        Log("Executive count="+Object.FindObjectsByType<SparkProExecutive>(FindObjectsSortMode.None).Length);
        for(int i=0;i<1;i++){
            Test("guided LED "+i,()=>Demo(m,ex));
            await Task.Delay(400);
        }
        try{await Stress(m);}catch(Exception e){failed++;Log("stress failure "+e);}
        Test("L21 permitted",()=>Check(m.CanStartLevel(20)&&m.StartLevel(20),"start 21"));
        await Task.Delay(2000);
        Log("slot "+m.ActiveLevelIndex+" state="+m.RuntimeState);
        Test("L21 loaded",()=>Check(m.ActiveLevelIndex==20&&m.LayoutLoader.ActiveLayout,"L21"));
        for(int i=0;i<1;i++){
            try{await SparkCooperativeHandVerification.Run(ex,Root,Log);Log("PASS cooperative "+i);}
            catch(Exception e){failed++;Log("FAIL cooperative "+i+" "+e);break;}
            await Task.Delay(500);
        }
        Test("return",()=>Check(m.StartLevel(0),"return"));
        await Task.Delay(1500);
        Log("return slot "+m.ActiveLevelIndex+" state="+m.RuntimeState);
        Test("save preservation",()=>{
            Check(PlayerPrefs.GetString(Pref)==baseline,"pref changed");
            p.Save();Check(PlayerPrefs.GetString(Pref)==baseline,"runtime progression changed");
            p.Load();p.Save();Check(PlayerPrefs.GetString(Pref)==baseline,"reload changed");
        });
        Test("economy",()=>Check(economy.Length>0&&economy==PlayerPrefs.GetString(econKey),"economy"));
        Test("save digest",()=>{
            var end=Snapshot();
            var changed=initial.Keys.Union(end.Keys).Where(k=>!initial.ContainsKey(k)||!end.ContainsKey(k)||initial[k]!=end[k]).ToArray();
            Log($"QA entries before={initial.Count} after={end.Count} changedPrefs={changed.Count(k=>k.StartsWith("pref/"))} changedFiles={changed.Count(k=>k.StartsWith("file/"))}");
            foreach(string k in changed)Log("Changed store "+(k.StartsWith("pref/")?k.Split('_')[0]:Path.GetExtension(k)));
            foreach(string k in changed){
                if(k.StartsWith("pref/ProjectSpark.TrainingAnalytics.Observations.v1_h"))continue;
                if(k.EndsWith("study_sessions_v1.json")||k.EndsWith("study_sessions_v1.json.bak"))continue;
                throw new Exception("unexplained store change "+(k.StartsWith("pref/")?"pref":Path.GetExtension(k)));
            }
        });
        Test("production digest",()=>Check(File.ReadAllText(Root+"production.before")==ProjectSpark.Stability.Sentinel.Editor.SparkSentinelWindowsSave.HashOriginalProfile(),"production changed"));
        Log(OmegaFrameScheduler.Snapshot());
    }
    static void Demo(LevelGamePlayManager m,SparkProExecutive ex){
        var layout=m.LayoutLoader.ActiveLayout;
        var led=layout.GetComponentInChildren<SparkLED>();
        Check(led&&ex.ActiveSelectionController.SelectLayoutTarget(layout,led),"LED selection");
        var d=ex.GetComponent<SparkLabDemonstrationDirector>();
        string Say(string cmd){Check(SparkLabDemonstrationDirector.TryHandleFrom(ex,cmd,out var answer),"command "+cmd);return answer;}
        var before=m.CircuitSystem.TopologyVersion;
        Say("start led demo");
        Check(d.HasDemonstration,"start");
        Say("next demo");Say("cancel demo");Check(!d.HasDemonstration,"cancel");
        Say("start led demo");
        for(int i=0;i<10&&d.HasDemonstration;i++){
            var answer=Say("next demo");
            Log(answer.Split('\n')[0].Substring(0,Math.Min(52,answer.Split('\n')[0].Length)));
            if(i==0)Say("repeat demo");
            if(answer.Contains("remains pending")){Say("cancel demo");throw new Exception("pending step "+i);}
        }
        Check(!d.HasDemonstration&&before==m.CircuitSystem.TopologyVersion,"finish/topology");
        ex.ActiveSelectionController.ClearSelection();
    }
    static async Task Stress(LevelGamePlayManager m){
        var frames=new List<float>(64000);
        int last=-1;
        void Sample(){
            if(Time.frameCount!=last){frames.Add(Time.unscaledDeltaTime*1000);last=Time.frameCount;}
        }
        EditorApplication.update+=Sample;
        var root=new GameObject("QA lifetime fixture");
        var drag=root.AddComponent<SparkShelfDragHandler>();
        var item=GameObject.CreatePrimitive(PrimitiveType.Cube);
        item.transform.SetParent(root.transform);
        var shelf=item.AddComponent<SparkShelfItem>();
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var t=drag.GetType();
        var pressed=t.GetField("pressedItem",flags);
        var create=t.GetMethod("CreatePreview",flags);
        var preview=t.GetField("preview",flags);
        GameObject first=null;
        var ui=SparkUIManager.Instance;
        var b=Object.FindFirstObjectByType<SignalWireBuilder>();
        var reg=Object.FindFirstObjectByType<SparkWireRegistry>();
        var layout=m.LayoutLoader;
        bool wired=layout.ActiveBindings.TryResolveLivePair(layout.ActiveLayout,"Battery_negative","LED_Cathode",out var a,out var z,out _);
        var panels=new[]{"Campaign","shop","inventory","wires",SparkProLivePanel.PanelId};
        var old=new List<GameObject>(32);
        double start=Clock;
        int wires=0,spawns=0,opens=0,dupes=0,previews=0;
        int Count<T>() where T:Component=>Object.FindObjectsByType<T>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length;
        void Record(int pass){
            Log($"sample pass={pass} sec={Clock-start:F2} alloc={Profiler.GetTotalAllocatedMemoryLong()} reserved={Profiler.GetTotalReservedMemoryLong()} mono={Profiler.GetMonoUsedSizeLong()} gc={GC.CollectionCount(0)} objects={Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length} live={Count<SparkProLivePanel>()} campaign={Count<ProjectSpark.UI.SparkCampaignPanel>()} managers={Count<LevelGamePlayManager>()} exec={Count<SparkProExecutive>()}");
        }
        try{
            Record(0);
            for(int i=0;i<15;i++){
                foreach(var obj in old)Check(!obj,"stale fixture");
                old.Clear();
                for(int k=0;k<12;k++){
                    var go=new GameObject("QA spawn");go.transform.SetParent(root.transform);
                    var component=go.AddComponent<BoxCollider>();component.enabled=false;
                    Object.Destroy(component);Object.Destroy(go);old.Add(go);spawns++;
                    pressed.SetValue(drag,shelf);create.Invoke(drag,null);
                    var value=(GameObject)preview.GetValue(drag);
                    if(previews==0)first=value;
                    Check(value&&first==value,"drag duplicate");
                    drag.CancelDrag();drag.CancelDrag();Check(!value.activeSelf,"preview survived");previews++;
                }
                if(i%5==0&&wired&&reg&&b&&m.CircuitSystem.ConnectionCount==0){
                    Check(b.TryConnectTerminals(a,z),"connect");reg.RefreshNow();
                    Check(reg.Count==1&&reg.RemoveWire(reg.Wires[0].WireId)&&!m.CircuitSystem.HasConnectionBetween(a,z),"remove");
                    wires++;
                }
                string id=panels[i%panels.Length];
                double click=Clock;
                Check(ui.Open(id),"open "+id);
                await Until(()=>ui.Find(id)&&ui.Find(id).IsVisible,12);
                if(id=="Campaign"){
                    var panel=One<ProjectSpark.UI.SparkCampaignPanel>();
                    await Until(()=>panel.IsOpen,12);
                    var card=panel.GetType().GetField("selectedIndex",flags);
                    Check((int)card.GetValue(panel)==m.ActiveLevelIndex,"selected mission changed");
                    Check(Object.FindObjectsByType<ProjectSpark.UI.OmegaCampaignView>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length==1,"campaign duplicate");
                    Log($"Campaign visible ms={(Clock-click)*1000:F3}");
                }
                await Task.Delay(300);
                if(Count<SparkProLivePanel>()>1||Count<ProjectSpark.UI.SparkCampaignPanel>()>1||Count<LevelGamePlayManager>()!=1||Count<SparkProExecutive>()!=1)dupes++;
                Check(ui.Close(id),"close "+id);
                await Task.Delay(250);
                Check(!ui.Find(id)||!ui.Find(id).IsVisible,"stale panel "+id);
                opens++;
                if(opens%25==0){Record(opens);Log("Undo="+reg.UndoHistoryCount);}
            }
            Check(wires>=3&&dupes==0,"stress invariants");
        }finally{
            EditorApplication.update-=Sample;
            Object.Destroy(root);
            await Task.Delay(1500);
            Record(-1);
            Log($"spawns={spawns} previews={previews} wireCycles={wires} navigation={opens} duplicates={dupes} previewReleased={!first}");
            if(frames.Count>0){
                File.WriteAllLines(Root+"frames.csv",frames.Select(v=>v.ToString("R",System.Globalization.CultureInfo.InvariantCulture)));
                frames.Sort();
                Log($"frames={frames.Count} p50={frames[frames.Count/2]} p95={frames[(int)(frames.Count*.95)]} p99={frames[(int)(frames.Count*.99)]} max={frames.Last()} over50={frames.Count(v=>v>50)}");
            }
        }
    }
}
