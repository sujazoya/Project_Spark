using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.UIManagement;
using System.Collections.Generic;
using Object=UnityEngine.Object;

public sealed class OmegaControlCenter:EditorWindow
{
    const string R=OmegaRegression.Root;
    string status="Select an operation to inspect the current project.";
    Vector2 scroll;
    int choice;
    readonly string[] targets={"Master Monitor","Campaign","Spark Live","Workshop"};
    static readonly string[] files={"SparkUIMonitorDashboard.cs","SparkCampaignPanel.cs","SparkAAALevelCard.cs","SparkProLivePanel.cs","SparkMainMenuPanelBindings.cs","SparkWorkshopWallDisplays.cs","ProjectSparkShopRuntime.cs","ProjectSparkInventoryPanel.cs","SparkWireListUI.cs"};
    [MenuItem("Tools/Project Spark/UI Baker Omega V2")]
    public static void Open(){GetWindow<OmegaControlCenter>("UI Baker Omega V2");}
    void OnGUI(){
        EditorGUI.DrawRect(new Rect(0,0,position.width,position.height),new Color(.025f,.064f,.095f));
        scroll=EditorGUILayout.BeginScrollView(scroll);
        GUI.contentColor=new Color(.23f,.94f,1);
        GUILayout.Label("PROJECT SPARK     /     UI BAKER OMEGA   V2",EditorStyles.boldLabel);
        GUILayout.Label("EDITOR    â€¢    "+EditorUserBuildSettings.activeBuildTarget+"    /    "+(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576)+" MiB");
        GUI.contentColor=Color.white;
        choice=EditorGUILayout.Popup("System",choice,targets);
        var config=AssetDatabase.LoadAssetAtPath<OmegaSettings>(OmegaBaker.Folder+"OmegaSettings.asset");
        if(config){
            var obj=new SerializedObject(config);
            EditorGUILayout.PropertyField(obj.FindProperty("retentionSeconds"));
            EditorGUILayout.PropertyField(obj.FindProperty("overscan"));
            obj.ApplyModifiedProperties();
        }
        using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode)){
            Op("01   Scan UI construction",Scan);
            Op("02   Analyze scene dependencies",Graph);
            Op("03   Export conversion inventory",Plan);
            Op("04   Bake selected interface",()=>{OmegaBaker.Bake(choice);});
            Op("05   Bake supported interfaces",()=>OmegaBaker.Bake());
            Op("06   Rebind and validate prefab references",()=>{OmegaBaker.Bake();OmegaBaker.Verify();});
            Op("07   Save cache policy",()=>Save(true));
            Op("08   Save registry overscan",()=>Save(false));
            Op("09   Verify prefabs",OmegaBaker.Verify);
            Op("10   Run Play Mode regression",()=>OmegaRegression.Run("run"+DateTime.Now.ToString("yyyyMMddHHmmss")));
            Op("11   Compare baseline and latest verification",Compare);
            Op("12   Apply verified configuration",()=>{OmegaBaker.Verify();Save(true);Save(false);});
            Op("13   Restore selected sources and archive dependent Editor tools",()=>Restore(false));
            Op("14   Restore original integration",()=>Restore(true));
            Op("15   Export verification evidence",Export);
        }
        Op("Inspect canvases and duplicates",Inspect);
        EditorGUILayout.HelpBox(status,MessageType.Info);
        if(Application.isPlaying){
            var live=Object.FindFirstObjectByType<OmegaLiveLoader>();
            GUILayout.Label("Live lifecycle   /   "+(live?live.State.ToString():"unregistered"));
        }
        if(GUILayout.Button("Open reports"))EditorUtility.RevealInFinder(Path.GetFullPath(R));
        EditorGUILayout.EndScrollView();
    }
    void Op(string label,Action run){
        if(!GUILayout.Button(label,GUILayout.Height(24)))return;
        try{status=label+" completed";run();}catch(Exception e){status=e.Message;Debug.LogException(e);}
    }
    static void Save(bool cache){
        var config=OmegaBaker.Config();
        if(cache)config.retentionSeconds=Mathf.Clamp(config.retentionSeconds,1,300);
        else config.overscan=Mathf.Clamp(config.overscan,1,6);
        EditorUtility.SetDirty(config);AssetDatabase.SaveAssetIfDirty(config);
    }
    public static void Scan(){
        var matches=new Regex(@"\b(Awake|Start|OnEnable|Initialize|Install|Build\w*|CreateUI|RuntimeInitializeOnLoadMethod|AddComponent|Instantiate|ForceUpdateCanvases|ForceRebuildLayoutImmediate)\b|new GameObject|Resources\.Load");
        var output=new StringBuilder("File\tScope\tLine\tOperation\n");
        foreach(var file in Directory.EnumerateFiles("Assets","*.cs",SearchOption.AllDirectories)){
            var code=File.ReadAllText(file);
            if(!Regex.IsMatch(code,"Canvas|RectTransform|UnityEngine.UI|TMPro|UIElements"))continue;
            int line=0;
            foreach(var row in code.Split('\n')){
                line++;
                foreach(Match m in matches.Matches(row))output.AppendLine($"{file}\t{(file.Replace('\\','/').Contains("/Editor/")?"Editor":"candidate")}\t{line}\t{m.Value}");
            }
        }
        File.WriteAllText(R+"Construction.tsv",output.ToString());
    }
    public static void Graph(){
        using(var w=new StreamWriter(R+"Startup.tsv")){
            foreach(var scene in EditorBuildSettings.scenes.Where(x=>x.enabled))
                foreach(var path in AssetDatabase.GetDependencies(scene.path,true))w.WriteLine(scene.path+"\t"+path);
        }
    }
    public static void Plan(){
        Scan();
        var rows=File.ReadLines(R+"Construction.tsv").Skip(1).Select(x=>x.Split('\t')).GroupBy(x=>x[0]);
        File.WriteAllLines(R+"Inventory.tsv",rows.Select(g=>g.Key+"\t"+(g.First()[1]=="Editor"?"Editor-only":files.Contains(Path.GetFileName(g.Key))?"Integrated":"Review runtime ownership")+"\t"+string.Join(",",g.Select(x=>x[3]).Distinct())));
    }
    void Inspect(){
        var canvases=Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None);
        var duplicates=canvases.GroupBy(c=>c.name).Where(g=>g.Count()>1);
        File.WriteAllLines(R+"CanvasInspection.tsv",canvases.Select(c=>c.name+"\t"+c.isActiveAndEnabled+"\t"+c.GetComponentsInChildren<RectTransform>(true).Length));
        status=canvases.Length+" canvases. Repeated names for review: "+string.Join(", ",duplicates.Select(x=>x.Key));
    }
    public static void Compare(){
        var list=Directory.GetFiles(R,"*.txt").Where(p=>Path.GetFileName(p).StartsWith("verified")||Path.GetFileName(p).StartsWith("run")).OrderByDescending(File.GetLastWriteTimeUtc);
        var path=list.FirstOrDefault()??R+"after.txt";
        File.WriteAllText(R+"Comparison.md","# Editor samples\n\n## Before\n\n"+File.ReadAllText(R+"before.txt")+"\n## "+Path.GetFileName(path)+"\n\n"+File.ReadAllText(path));
    }
    static void Export(){Compare();Plan();Graph();File.WriteAllLines(R+"Evidence.tsv",Directory.GetFiles(R).Select(p=>Path.GetFileName(p)+"\t"+new FileInfo(p).Length));}
    void Restore(bool all){
        if(!EditorUtility.DisplayDialog("Restore UI integration","Archive current source and restore "+(all?"all nine original sources":targets[choice])+" from the pre-change backup?","Restore","Cancel"))return;
        var snapshot=R+"Rollback/"+DateTime.UtcNow.Ticks+"/";
        var paths=files.Where((f,i)=>all||(choice==0?i==0:choice==1?i==1||i==2:choice==2?i==3||i==4:i==5)).Select(f=>Directory.GetFiles(R+"Original",f,SearchOption.AllDirectories).Single()).ToArray();
        foreach(var original in paths){
            string target=original.Substring((R+"Original/").Length);
            Directory.CreateDirectory(Path.GetDirectoryName(snapshot+target));
            File.Copy(target,snapshot+target);
        }
        foreach(var original in paths)File.Copy(original,original.Substring((R+"Original/").Length),true);
        if(all||choice==0||choice==2||choice==1||choice==3){
            var root="Assets/ProjectSpark/UIBakerOmega/V2";
            if(all){Directory.Move(root,snapshot+"V2");File.Move(root+".meta",snapshot+"V2.meta");}
            else {
                Directory.Move(root+"/Editor",snapshot+"Editor");File.Move(root+"/Editor.meta",snapshot+"Editor.meta");
                if(choice==3)foreach(string suffix in new[]{"",".meta"})File.Move(root+"/OmegaWallView.cs"+suffix,snapshot+"OmegaWallView.cs"+suffix);
                if(choice==2)
                foreach(string suffix in new[]{"",".meta"})File.Move(root+"/OmegaLiveLoader.cs"+suffix,snapshot+"OmegaLiveLoader.cs"+suffix);
            }
        }
        AssetDatabase.Refresh();
    }
}
