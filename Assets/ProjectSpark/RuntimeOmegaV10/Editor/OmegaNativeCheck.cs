using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using ProjectSpark.Gameplay;
using AAAUI.VFX;
using Object=UnityEngine.Object;

namespace ProjectSpark.RuntimeOmega.Editor
{
    [InitializeOnLoad]
    internal static class OmegaNativeCheck
    {
        const string Key="Spark.V10.NativeCheck";
        const string Root=OmegaIntegrationChecks.Folder;
        const string Progress="ProjectSpark.LevelProgress";
        static int step,cycles;
        static string before;
        static double since;
        static double Now=>EditorApplication.timeSinceStartup;
        static void Log(string message)=>File.AppendAllText(Root+"native.txt",message+"\n");
        static OmegaNativeCheck(){
            EditorApplication.update+=Tick;
            EditorApplication.delayCall+=()=>{
                if(File.Exists(Root+"native.request")&&Ready()){
                    File.Move(Root+"native.request",Root+"native.started."+DateTime.UtcNow.Ticks);
                    Run();
                }
            };
            EditorApplication.playModeStateChanged+=state=>{
                if(state==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool(Key,false)){
                    EditorSceneManager.playModeStartScene=null;
                    SessionState.EraseBool(Key);
                    step=cycles=0;
                }
            };
        }
        static bool Ready()=>!EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorSceneManager.playModeStartScene && SceneManager.sceneCount==1 &&
            SceneManager.GetActiveScene().name=="OmegaLifecycleTest" && !SceneManager.GetActiveScene().isDirty;
        public static void Run(){
            if(!Ready())return;
            var boot=AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/My_Assets/_Project_Spark/Scenes/Boot/Bootstrap.unity");
            if(!boot)return;
            Log(DateTime.UtcNow.ToString("O")+" Native regression");
            SessionState.SetBool(Key,true);
            EditorSceneManager.playModeStartScene=boot;
            EditorApplication.EnterPlaymode();
        }
        static void End(string status){
            Log(status+" progressionPreferenceUnchanged="+(before==PlayerPrefs.GetString(Progress,"")));
            step=-1;
            EditorApplication.ExitPlaymode();
        }
        static void Next(){step++;since=Now;}
        static void Tick(){
            if(!EditorApplication.isPlaying||!SessionState.GetBool(Key,false)||step<0)return;
            try{
                if(step==0){before=PlayerPrefs.GetString(Progress,"");Next();return;}
                if(Now-since>90){End("Timeout step "+step);return;}
                if(Now-since<1)return;
                if(step==1){
                    var boot=Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).FirstOrDefault(x=>x&&x.GetType().Name=="Bootstrap");
                    if(!boot||boot.GetType().GetField("navigation",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)?.GetValue(boot)?.ToString()!="Welcome")return;
                    boot.SendMessage("Enter");Next();return;
                }
                if(SceneManager.GetActiveScene().name!="MainMenu")return;
                var m=Object.FindFirstObjectByType<LevelGamePlayManager>();
                if(!m||!m.LayoutLoader||!m.LayoutLoader.ActiveLayout)return;
                if(step==2){
                    if(Now-since<6)return;
                    var boot=Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).First(x=>x&&x.GetType().Name=="Bootstrap");
                    boot.SendMessage("ResumeLab");
                    Log($"levels={m.LevelCount} activeIndex={m.ActiveLevelIndex} L21 permitted={m.CanStartLevel(20)}");
                    Next();return;
                }
                if(step==3){
                    if(m.ActiveLevelIndex!=0||m.CircuitSystem.ConnectionCount!=0){End("Skipped wire changes outside empty Level 1");return;}
                    var b=Object.FindFirstObjectByType<SignalWireBuilder>();
                    var registry=Object.FindFirstObjectByType<SparkWireRegistry>();
                    if(!b||!registry){End("Missing wire builder or registry");return;}
                    registry.RefreshNow();
                    if(registry.Count!=0){End("Wire registry already populated");return;}
                    var layout=m.LayoutLoader;
                    if(!layout.ActiveBindings.TryResolveLivePair(layout.ActiveLayout,"Battery_negative","LED_Cathode",out var a,out var z,out var reason))
                        throw new InvalidOperationException(reason);
                    if(!b.TryConnectTerminals(a,z)||!m.CircuitSystem.HasConnectionBetween(a,z))throw new Exception("Native connection rejected");
                    registry.RefreshNow();
                    if(registry.Count!=1||!registry.RemoveWire(registry.Wires[0].WireId)||m.CircuitSystem.HasConnectionBetween(a,z))
                        throw new Exception("Wire removal failed");
                    Log("Level 1 native connect and remove PASS "+(++cycles));
                    if(cycles==3)Next();else since=Now;
                    return;
                }
                if(step==4){
                    if(!m.CanStartLevel(20)){
                        Log("Level 21 restricted. Checking inactive prefab structure only.");
                        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/My_Assets/_Project_Spark/Prefabs/Levels/Chapter_03/Level_21_Layout/Level_21_Layout.prefab");
                        var parent=new GameObject("Inactive QA fixture");
                        parent.SetActive(false);
                        try{
                            var clone=Object.Instantiate(prefab,parent.transform);
                            Log("L21 inactive clone layouts="+clone.GetComponentsInChildren<SparkLevelLayout>(true).Length+
                                " missing="+clone.GetComponentsInChildren<Transform>(true).Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)));
                        }finally{Object.Destroy(parent);}
                        End("Finished with restricted L21");return;
                    }
                    if(!m.StartLevel(20))throw new Exception("Level 21 load rejected");
                    Next();return;
                }
                if(step==5){
                    if(m.ActiveLevelIndex!=20)throw new Exception("Level 21 inactive");
                    Log("Level 21 active state="+m.RuntimeState);
                    if(!m.StartLevel(0))throw new Exception("Return rejected");
                    Next();return;
                }
                End("Returned index="+m.ActiveLevelIndex);
            }catch(Exception e){End("FAILED "+e);}
        }
    }
}