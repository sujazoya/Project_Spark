using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.Shelf;
using Object=UnityEngine.Object;

namespace ProjectSpark.RuntimeOmega.Editor
{
    [InitializeOnLoad]
    public static class OmegaIntegrationChecks
    {
        public const string Folder="Reports/SparkRuntimeOmegaV10/";
        const string Key="ProjectSpark.Omega.Isolated";
        static int step,frame,iteration;
        static double deadline;
        static string report;
        static GameObject fixture;
        static SparkWireListUI view;
        static RectTransform content;
        static List<SparkWireRecord> records;
        static int reused;
        static long ticks,bytes;
        static double Now=>EditorApplication.timeSinceStartup;
        static OmegaIntegrationChecks(){
            EditorApplication.update+=Update;
            EditorApplication.delayCall+=Requested;
        }
        static void Requested(){
            var path=Folder+"isolated.request";
            if(!File.Exists(path)||EditorApplication.isPlayingOrWillChangePlaymode)return;
            var label=File.ReadAllText(path).Trim();
            File.Move(path,path+"."+DateTime.UtcNow.Ticks);
            Run(label=="before"?"before":"after");
        }
        static void Save(string line)=>File.AppendAllText(report,line+"\n");
        static void Mark(string msg,string trace,LogType type){
            if(report!=null&&(msg.StartsWith("[SparkRuntimeOmega")||type==LogType.Exception||type==LogType.Error))
                Save(type+" "+msg);
        }
        static void Menu(int version,string action){
            if(!EditorApplication.ExecuteMenuItem("Tools/Project Spark/Runtime Omega V"+version+"/"+action))
                throw new InvalidOperationException("Test menu missing V"+version);
        }
        public static void Run(string name){
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.name!="OmegaLifecycleTest"||scene.isDirty||SceneManager.sceneCount!=1)
                throw new InvalidOperationException("Open the clean OmegaLifecycleTest scene alone.");
            Directory.CreateDirectory(Folder);
            report=Folder+name+".txt";
            Save("Edit "+DateTime.UtcNow.ToString("O")+" Unity "+Application.unityVersion);
            Application.logMessageReceived+=Mark;
            try{
                Menu(4,"01 Run electrical workspace self-test");
                Menu(8,"01 Run adaptive policy self-test");
            }finally{Application.logMessageReceived-=Mark;}
            SessionState.SetString(Key,report);
            EditorApplication.EnterPlaymode();
        }
        static void Next(int delay=2){step++;frame=Time.frameCount+delay;}
        static void Finish(string status){
            Save(status+" "+OmegaFrameScheduler.Snapshot());
            if(status=="Completed isolated" && report==Folder+"after.txt") OmegaCenter.FollowWithUI();
            Application.logMessageReceived-=Mark;
            SessionState.EraseString(Key);report=null;step=0;iteration=0;
            if(fixture)Object.Destroy(fixture);
            EditorApplication.ExitPlaymode();
        }
        static void Update(){
            if(!EditorApplication.isPlaying||EditorApplication.isPaused)return;
            if(step==0){
                report=SessionState.GetString(Key,"");
                if(string.IsNullOrEmpty(report))return;
                if(SceneManager.GetActiveScene().name!="OmegaLifecycleTest")return;
                deadline=Now+180;
                Application.logMessageReceived+=Mark;
                Save("Play "+Screen.width+"x"+Screen.height);
                Next(8);return;
            }
            if(Now>deadline){Finish("Timeout step "+step);return;}
            if(Time.frameCount<frame)return;
            try{
                switch(step){
                    case 1:Menu(3,"01 Run scheduler self-test (Play Mode)");Next(24);break;
                    case 2:Menu(5,"01 Run AI visual lifecycle self-test (Play Mode)");Next(6);break;
                    case 3:Menu(6,"01 Run isolated lifecycle self-test");Next(30);break;
                    case 4:
                        if(SceneManager.sceneCount!=1||SceneManager.GetActiveScene().name!="OmegaLifecycleTest")return;
                        Menu(9,"01 Run isolated visual pool self-test (Play Mode)");Next(6);break;
                    case 5:
                        fixture=new GameObject("Omega isolated UI");
                        view=fixture.AddComponent<SparkWireListUI>();
                        content=(RectTransform)typeof(SparkWireListUI).GetField("listContent",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(view);
                        records=(List<SparkWireRecord>)fixture.GetComponent<SparkWireRegistry>().Wires;
                        Next();break;
                    case 6:
                        var ctor=typeof(SparkWireRecord).GetConstructors(BindingFlags.NonPublic|BindingFlags.Instance)[0];
                        for(int i=0;i<8;i++)records.Add((SparkWireRecord)ctor.Invoke(new object[]{"test"+i,null,false,null}));
                        view.Show();Next();break;
                    case 7:
                        if(iteration==0){ticks=bytes=reused=0;}
                        var old=content.GetChild(0);
                        long alloc=GC.GetAllocatedBytesForCurrentThread(),start=System.Diagnostics.Stopwatch.GetTimestamp();
                        view.Refresh();
                        ticks+=System.Diagnostics.Stopwatch.GetTimestamp()-start;
                        bytes+=GC.GetAllocatedBytesForCurrentThread()-alloc;
                        if(content.GetChild(0)==old)reused++;
                        if(++iteration==100){
                            Save($"wirePresentation synthetic records={records.Count} samples=100 reused={reused} totalMs={ticks*1000.0/System.Diagnostics.Stopwatch.Frequency:F3} managedBytes={bytes}");
                            records.Clear();view.Refresh();Object.Destroy(fixture);Next(4);
                        }else frame=Time.frameCount+1;
                        break;
                    case 8:
                        fixture=new GameObject("Drag cancellation probe");
                        var drag=fixture.AddComponent<SparkShelfDragHandler>();
                        var item=GameObject.CreatePrimitive(PrimitiveType.Cube);
                        item.transform.SetParent(fixture.transform);
                        var shelf=item.AddComponent<SparkShelfItem>();
                        var flags=BindingFlags.NonPublic|BindingFlags.Instance;
                        var t=drag.GetType();
                        GameObject first=null;
                        for(int i=0;i<32;i++){
                            t.GetField("pressedItem",flags).SetValue(drag,shelf);
                            t.GetMethod("CreatePreview",flags).Invoke(drag,null);
                            var current=(GameObject)t.GetField("preview",flags).GetValue(drag);
                            if(!current||i>0&&current!=first)throw new Exception("Preview reuse");
                            first=current;drag.CancelDrag();drag.CancelDrag();
                            if(first.activeSelf)throw new Exception("Cancel failed");
                        }
                        Save("V2 synthetic drag preview reuse and repeated cancel PASS 32");
                        Object.Destroy(fixture);Next(4);break;
                    case 9:OmegaPerformanceProbe.Launch(true,8);Next(10);break;
                    case 10:if(!OmegaPerformanceProbe.Current)Finish("Completed isolated");break;
                }
            }catch(Exception e){Finish("FAILED step="+step+" "+e);}
        }
    }
}
