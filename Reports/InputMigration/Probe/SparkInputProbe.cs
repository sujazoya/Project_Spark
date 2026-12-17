using UnityEditor;
using UnityEngine;
using System.IO;
using System.Collections.Generic;
using UnityEngine.EventSystems;
[InitializeOnLoad]
static class SparkInputProbe {
 const string request="Temp/input-request";
 static string mode;
 static double start; static bool entered;
 static int errors, legacy, frame;
 static HashSet<string> seen=new();
 static SparkInputProbe(){EditorApplication.update+=Tick;}
 static void Log(string msg,string stack,LogType type){
 if(type==LogType.Exception||type==LogType.Error||type==LogType.Assert){
 errors++; if(msg.Contains("trying to read Input"))legacy++;
 if(seen.Add(stack)) Write(msg+"\n"+stack);}
 if(msg.Contains("SPARK_TEST_LOOP"))Write(msg);
 }
 static void Write(string s)=>File.AppendAllText("Logs/input-"+mode+".txt",s+"\n");
 static void Tick(){
 if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
 if(mode==null&&File.Exists(request)){
 mode=File.ReadAllText(request).Trim();File.Delete(request);
 Write("Edit "+System.DateTime.Now+" compileFailed="+EditorUtility.scriptCompilationFailed);
 if(mode=="edit"){mode=null;return;}
 SessionState.SetString("sparkProbe",mode);EditorApplication.EnterPlaymode();return;}
 if(!EditorApplication.isPlaying)return;
 if(start==0){
 mode=SessionState.GetString("sparkProbe","");if(mode=="")return;
 start=EditorApplication.timeSinceStartup;frame=Time.frameCount;Application.logMessageReceived+=Log;}
 if(!entered && EditorApplication.timeSinceStartup-start>5){
 foreach(var button in Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
 if(button.name=="Enter laboratory" && button.isActiveAndEnabled){
 entered=true;Write("Enter laboratory via button");button.onClick.Invoke();break;}
 }
 if(EditorApplication.timeSinceStartup-start<(mode=="capture"?45:120))return;
 foreach(var e in Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None))Write(e.name+" "+e.currentInputModule);
 foreach(var b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))if(b.isActiveAndEnabled&&b.GetType().Name.StartsWith("Spark")&&(b.GetType().Name.Contains("AI")||b.GetType().Name.Contains("Tutorial")))Write(b.name+" "+b.GetType());
 Write("frames="+(Time.frameCount-frame)+" errors="+errors+" legacy="+legacy);
 Application.logMessageReceived-=Log;SessionState.EraseString("sparkProbe");EditorApplication.ExitPlaymode();start=0;mode=null;
 }
}
