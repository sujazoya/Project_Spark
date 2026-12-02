using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectSpark.Gameplay;
using ProjectSpark.Circuit;
using ProjectSpark.Electrical;
using ProjectSpark.Measurement;
using ProjectSpark.Scan;
using ProjectSpark.AI;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.UI.VisualTeaching;
using AAAUI.VFX;
namespace ProjectSpark.UniversalVFX.Native.Editor
{
    public sealed class SparkVFXNativeStudio:EditorWindow
    {
        const string Root="Assets/ProjectSpark/UniversalVFX";
        const string Db=Root+"/Generated/Resources/SparkVFXDatabase.asset";
        const string Advanced=Root+"/Generated/Advanced/Materials/";
        static readonly string[] NativeGraphs={"SG_SignalGlow.shadergraph","SG_SignalGlow_pulse.shadergraph","PS_StarProjector_Decal.shadergraph","SG_HairDryerHeater.shadergraph","VFX_ResistorFlame.vfx","VFX_ResistorSmoke.vfx","SignalPulse.vfx","VFX_HairDryerAirflow.vfx","New VFX.vfx","VFX_HairDryerAirflow 1.vfx"};
        // Exact inventory contains six VFX Graph files; legacy effects are not auto-activated.
        Vector2 scroll;string report="";bool wireOverlay,disableLegacy=true;string[] graphPaths=Array.Empty<string>();
        [MenuItem("Tools/Project Spark/Universal VFX/Native Integration V3")]
        static void Open()=>GetWindow<SparkVFXNativeStudio>("Spark Native VFX V3");
        void OnGUI(){scroll=EditorGUILayout.BeginScrollView(scroll);EditorGUILayout.LabelField("PROJECT SPARK / NATIVE VFX V3",EditorStyles.boldLabel);EditorGUILayout.HelpBox("Source-matched typed adapters. Configure the actual gameplay scene, not a level prefab or showcase. Existing URP and native wire visuals are preserved. Save only after reviewing bindings.",MessageType.Info);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode)){
                if(GUILayout.Button("1. Generate V1/V2 visual assets")){try{ProjectSpark.UniversalVFX.Editor.SparkVFXStudio.Generate();ProjectSpark.UniversalVFX.Editor.SparkVFXAdvancedStudio.Generate();report="Asset generation completed; inspect Console for import errors.";}catch(Exception ex){report=ex.ToString();}}
                wireOverlay=EditorGUILayout.ToggleLeft("Enable EXTRA wire current overlay (optional)",wireOverlay);disableLegacy=EditorGUILayout.ToggleLeft("Disable old V1 reflection adapter on VFX service to prevent duplicate pulses",disableLegacy);
                if(GUILayout.Button("2. Configure typed native integration")){try{report=Configure(wireOverlay,disableLegacy);}catch(Exception ex){report=ex.ToString();}}
                if(GUILayout.Button("3. Audit loaded gameplay scene"))report=Audit();
                if(GUILayout.Button("4. Discover existing editable native graphs")){RefreshGraphs();report=GraphReport();}
                if(GUILayout.Button("Export report")){string p=EditorUtility.SaveFilePanel("Export report","","Spark_VFX_V3_Audit","txt");if(!string.IsNullOrEmpty(p))File.WriteAllText(p,report);}
            }
            EditorGUILayout.Space();foreach(var path in graphPaths){EditorGUILayout.BeginHorizontal();EditorGUILayout.LabelField(Path.GetFileName(path));if(GUILayout.Button("Open",GUILayout.Width(65))){var obj=AssetDatabase.LoadMainAssetAtPath(path);if(obj)AssetDatabase.OpenAsset(obj);}if(GUILayout.Button("Ping",GUILayout.Width(60))){var obj=AssetDatabase.LoadMainAssetAtPath(path);if(obj)EditorGUIUtility.PingObject(obj);}EditorGUILayout.EndHorizontal();}
            if(!string.IsNullOrEmpty(report))EditorGUILayout.TextArea(report,GUILayout.MinHeight(160));EditorGUILayout.EndScrollView();}
        static List<T> FindScene<T>(Scene scene) where T:Component {var list=new List<T>();foreach(var r in scene.GetRootGameObjects())list.AddRange(r.GetComponentsInChildren<T>(true));return list;}
        static T Choose<T>(Scene scene,T existing,StringBuilder b) where T:Component {if(existing){b.AppendLine(typeof(T).Name+": existing assignment retained");return existing;}var options=FindScene<T>(scene);if(options.Count==1){b.AppendLine(typeof(T).Name+": "+options[0].name);return options[0];}b.AppendLine(typeof(T).Name+": "+(options.Count==0?"MISSING (optional if unused)":"AMBIGUOUS: assign manually ("+options.Count+")"));return null;}
        static T Ensure<T>(GameObject g) where T:Component{var c=g.GetComponent<T>();return c?c:Undo.AddComponent<T>(g);}
        static string Configure(bool enableWire,bool disableLegacy){var scene=SceneManager.GetActiveScene();if(!scene.IsValid()||!scene.isLoaded||PrefabStageUtility.GetCurrentPrefabStage()!=null)throw new InvalidOperationException("Open a loaded gameplay scene outside Prefab Mode.");var db=AssetDatabase.LoadAssetAtPath<SparkVFXDatabase>(Db);if(!db)throw new InvalidOperationException("Generate assets first.");var services=FindScene<SparkVFXService>(scene);if(services.Count>1)throw new InvalidOperationException("Multiple VFX services: resolve explicitly before configuring.");var b=new StringBuilder("V3 native configuration\n");int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Configure Spark VFX V3");try{SparkVFXService svc;if(services.Count==0){var g=new GameObject("Spark Universal VFX");Undo.RegisterCreatedObjectUndo(g,"Create VFX service");svc=Undo.AddComponent<SparkVFXService>(g);}else svc=services[0];Undo.RecordObject(svc,"Configure service");if(!svc.database)svc.database=db;if(!svc.smokeFlipbook)svc.smokeFlipbook=AssetDatabase.LoadAssetAtPath<Material>(Advanced+"SmokeFlipbook.mat");if(!svc.fireFlipbook)svc.fireFlipbook=AssetDatabase.LoadAssetAtPath<Material>(Advanced+"FireFlipbook.mat");
            var native=Ensure<SparkVFXNativeIntegration>(svc.gameObject);Undo.RecordObject(native,"Native integration");native.service=svc;native.levels=Choose(scene,native.levels,b);native.circuit=native.circuit?native.circuit:native.levels?native.levels.CircuitSystem:null;native.solver=native.solver?native.solver:native.levels?native.levels.ElectricalSolver:null;native.layouts=native.layouts?native.layouts:native.levels?native.levels.LayoutLoader:null;native.circuit=Choose(scene,native.circuit,b);native.solver=Choose(scene,native.solver,b);native.layouts=Choose(scene,native.layouts,b);native.selection=Choose(scene,native.selection,b);native.scanner=Choose(scene,native.scanner,b);native.measurement=Choose(scene,native.measurement,b);native.teaching=Choose(scene,native.teaching,b);native.assistant=Choose(scene,native.assistant,b);native.character=Choose(scene,native.character,b);native.wireBuilder=Choose(scene,native.wireBuilder,b);native.voiceBars=Choose(scene,native.voiceBars,b);
            // Anchors are intentionally not guessed. No UI-origin or manager-origin effects.
            var wires=Ensure<SparkVFXNativeWireRegistry>(svc.gameObject);Undo.RecordObject(wires,"Native wires");wires.service=svc;wires.solver=native.solver;wires.registry=Choose(scene,wires.registry,b);wires.enableOverlay=enableWire;
            var monitor=Ensure<SparkVFXNativeComponentMonitor>(svc.gameObject);Undo.RecordObject(monitor,"Native component monitor");monitor.service=svc;monitor.solver=native.solver;monitor.selection=native.selection;
            var old=svc.GetComponent<SparkVFXNativeBridge>();if(old&&disableLegacy){Undo.RecordObject(old,"Disable old VFX bridge");old.enabled=false;}
            EditorUtility.SetDirty(svc);EditorUtility.SetDirty(native);EditorUtility.SetDirty(wires);EditorUtility.SetDirty(monitor);EditorSceneManager.MarkSceneDirty(scene);b.AppendLine("Assign explicit mission/measurement/teaching/AI anchors and enable desired channels. Existing gameplay assets unchanged. Save scene manually.");return b.ToString();}finally{Undo.CollapseUndoOperations(undo);}}
        static string Audit(){var scene=SceneManager.GetActiveScene();var b=new StringBuilder("Unity "+Application.unityVersion+" / "+scene.name+"\n");foreach(var svc in FindScene<SparkVFXService>(scene)){b.AppendLine("Service: "+svc.name+" database="+(bool)svc.database+" quality="+(svc.quality?svc.quality.name:"auto"));var n=svc.GetComponent<SparkVFXNativeIntegration>();if(!n){b.AppendLine("MISSING native integration");continue;}b.AppendLine("Circuit="+(bool)n.circuit+" Solver="+(bool)n.solver+" Selection="+(bool)n.selection+" Levels="+(bool)n.levels+" Layouts="+(bool)n.layouts);b.AppendLine("Scanner="+(bool)n.scanner+" Measurement="+(bool)n.measurement+" Teaching="+(bool)n.teaching+" Assistant="+(bool)n.assistant+" Character="+(bool)n.character);b.AppendLine("MissionAnchor="+(bool)n.missionAnchor+" MeasurementAnchor="+(bool)n.measurementAnchor+" TeachingAnchor="+(bool)n.teachingAnchor+" AIAnchor="+(bool)n.aiAnchor);var w=svc.GetComponent<SparkVFXNativeWireRegistry>();b.AppendLine("Optional wire overlay="+(w&&w.enableOverlay)+" registry="+(w&&w.registry));if(Application.isPlaying)b.AppendLine("Observed events="+n.ReceivedEvents+" bound sources="+n.BoundSourceCount);}
            b.AppendLine("This is a binding inventory, not a compilation or gameplay certification.");return b.ToString();}
        void RefreshGraphs(){var list=new List<string>();foreach(var path in AssetDatabase.GetAllAssetPaths())if(Array.IndexOf(NativeGraphs,Path.GetFileName(path))>=0&&path.StartsWith("Assets/",StringComparison.Ordinal)&&!path.StartsWith(Root+"/",StringComparison.Ordinal))list.Add(path);list.Sort(StringComparer.Ordinal);graphPaths=list.ToArray();}
        string GraphReport(){var b=new StringBuilder("Existing editable graphs (no duplication or edits):\n");foreach(var name in NativeGraphs){int count=0;foreach(var path in graphPaths)if(Path.GetFileName(path)==name){count++;b.AppendLine(path+" | "+(AssetDatabase.LoadMainAssetAtPath(path)?"loads main asset":"IMPORT UNRESOLVED"));}if(count==0)b.AppendLine("MISSING: "+name);}b.AppendLine("Main asset load does not prove shader/VFX rendering correctness. Open and test each graph in its native scene.");return b.ToString();}
    }
}
