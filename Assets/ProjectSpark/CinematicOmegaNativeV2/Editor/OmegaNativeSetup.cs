#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using ProjectSpark.Gameplay;
using AAAUI.VFX;
namespace ProjectSpark.CinematicOmega
{
    public sealed class OmegaNativeSetup : EditorWindow
    {
        string status="Open the disposable clone's gameplay scene in Play Mode.";
        LevelGamePlayManager manager; SignalWireBuilder wire; SparkLevelLayout layout; SparkLevelDefinition level;
        readonly List<OmegaWireStep> steps=new List<OmegaWireStep>();
        string revision; int initial; bool recording,invalid;
        [MenuItem("Project Spark/Cinematic OMEGA/V2 Native Integration")]
        static void Open(){GetWindow<OmegaNativeSetup>("OMEGA V2 Native");}
        void OnGUI(){
            EditorGUILayout.LabelField("CINEMATIC OMEGA // NATIVE INTELLIGENCE",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(status,MessageType.Info);
            EditorGUILayout.HelpBox("Use an offline disposable project and separate Windows user / save scope. No unlock bypass. Wire-only recipes, three AI questions and two visual teaching demos; other abilities are not connected.",MessageType.Warning);
            if(GUILayout.Button("Audit live level catalog"))Guard(Audit);
            using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying||recording||OmegaRunner.Active)){
                if(GUILayout.Button("Create temporary native adapter"))Guard(Attach);
                if(GUILayout.Button("Record wire recipe from fresh level"))Guard(Begin);
            }
            if(recording){EditorGUILayout.LabelField("Recorded wire commits",steps.Count.ToString());if(GUILayout.Button("Finish & save after native completion"))Guard(SaveRecipe);if(GUILayout.Button("Discard recording")){Unsubscribe();status="Discarded.";}}
            if(GUILayout.Button("Open recipe folder")){Directory.CreateDirectory(OmegaNativeSafety.RecipeRoot);EditorUtility.RevealInFinder(OmegaNativeSafety.RecipeRoot);}
            EditorGUILayout.LabelField("Next: Command Center > Discover live adapter > Audit > Start Full Auto.",EditorStyles.wordWrappedLabel);
        }
        void Guard(Action a){try{a();}catch(Exception e){status=e.Message;Debug.LogWarning("OMEGA V2: "+status);}}
        void RequireIsolation(){if(!OmegaNativeSafety.IsIsolated(out var reason))throw new InvalidOperationException(reason);if(OmegaNativeSafety.IndependentWorkActive())throw new InvalidOperationException("Independent assessment active.");}
        void Attach(){RequireIsolation();var existing=UnityEngine.Object.FindObjectsByType<OmegaNativeBridge>(FindObjectsInactive.Exclude,FindObjectsSortMode.None);if(existing.Length>0)throw new InvalidOperationException("An adapter already exists; use Discover live adapter.");var go=new GameObject("[OMEGA V2 Native - temporary]");go.hideFlags=HideFlags.DontSave;UnityEngine.Object.DontDestroyOnLoad(go);go.AddComponent<OmegaSparkNativeBridge>();status="Temporary adapter created. Open original Command Center and Discover live adapter.";}
        void Audit(){manager=OmegaNativeSafety.Unique<LevelGamePlayManager>();var lines=new List<string>{"Live campaign discovery; not completion certification."};int count=0,valid=0;foreach(int i in manager.GetCampaignLevelIndices()){var l=manager.GetLevel(i);if(!l)continue;count++;string rev=OmegaNativeSafety.Revision(manager,l),p=OmegaNativeSafety.RecipePath(l.LevelId);bool ok=false;if(File.Exists(p)){var r=OmegaIO.ReadJson<OmegaWireRecipe>(p);ok=r!=null&&r.levelId==l.LevelId&&r.levelRevision==rev&&r.steps!=null&&r.steps.Length>0;}if(ok)valid++;lines.Add(l.LevelId+" | "+l.DisplayName+" | "+(manager.CanStartLevel(i)?"accessible":"locked")+" | "+(ok?"recipe present":"recipe missing/stale"));}Directory.CreateDirectory(OmegaNativeSafety.RecipeRoot);File.WriteAllLines(Path.Combine(OmegaNativeSafety.RecipeRoot,"catalog_audit.txt"),lines);status=count+" campaign entries; "+valid+" current wire recipes. See catalog_audit.txt.";}
        void Begin(){RequireIsolation();manager=OmegaNativeSafety.Unique<LevelGamePlayManager>();wire=OmegaNativeSafety.Unique<SignalWireBuilder>();if(!OmegaNativeSafety.Ready(manager)||!OmegaNativeSafety.AutoAdvanceOff(manager)||wire.Circuit!=manager.CircuitSystem||SignalWireBuilder.AnyWireDrawing)throw new InvalidOperationException("Native bindings unavailable, auto advance enabled or active wire drawing.");level=manager.ActiveLevel;if(!level||level.AutoAdvanceOnCompletion||!manager.RestartLevel())throw new InvalidOperationException("Could not restart fresh level; disable auto-advance.");layout=manager.LayoutLoader.ActiveLayout;revision=OmegaNativeSafety.Revision(manager,level);if(!layout||string.IsNullOrEmpty(revision))throw new InvalidOperationException("Layout or asset fingerprint unavailable.");initial=manager.CircuitSystem.ConnectionCount;steps.Clear();invalid=false;recording=true;wire.TerminalWireConnected+=Record;status="Recording native wire events. Complete this level using wiring only; other actions are not recorded.";}
        void Record(SparkTerminal from,SparkTerminal to,SignalPath path){if(!recording)return;if(!manager||manager.ActiveLevel!=level||manager.LayoutLoader.ActiveLayout!=layout||!layout.SceneBindings.TryGetTerminalId(from,out var a)||!layout.SceneBindings.TryGetTerminalId(to,out var b)){invalid=true;status="Unresolved terminal or level changed.";return;}steps.Add(new OmegaWireStep{fromId=a,toId=b});Repaint();}
        void SaveRecipe(){if(OmegaNativeSafety.IndependentWorkActive()||!recording||invalid||!manager||manager.ActiveLevel!=level||manager.LayoutLoader.ActiveLayout!=layout||!manager.IsCompleted||!manager.HasCurrentElectricalEvaluation||SignalWireBuilder.AnyWireDrawing||steps.Count==0||manager.CircuitSystem.ConnectionCount!=initial+steps.Count)throw new InvalidOperationException("Need current official completion, stable layout, only added wires, and no active drawing.");if(revision!=OmegaNativeSafety.Revision(manager,level))throw new InvalidOperationException("Asset changed while recording.");var r=new OmegaWireRecipe{levelId=level.LevelId,levelRevision=revision,capturedUtc=DateTime.UtcNow.ToString("o"),initialConnections=initial,steps=steps.ToArray()};OmegaIO.WriteJson(OmegaNativeSafety.RecipePath(level.LevelId),r);Unsubscribe();status="Saved "+r.steps.Length+" native wire steps. Replay must independently complete before footage is verified.";}
        void Unsubscribe(){if(wire)wire.TerminalWireConnected-=Record;recording=false;}
        void OnDisable(){Unsubscribe();}
        void OnInspectorUpdate(){if(recording&&!EditorApplication.isPlaying)Unsubscribe();if(recording)Repaint();}
    }
}
#endif
