using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using ProjectSpark.Gameplay;
using ProjectSpark.GlobalServices.NativeProgression;
namespace ProjectSpark.GlobalServices.Sentinel
{
    public sealed class SparkSentinelWindow:EditorWindow
    {
        LevelGamePlayManager manager; SparkNativeCampaignMap map; SparkSentinelObserver observer; Vector2 scroll;
        static string Reports=>Path.Combine(Path.GetDirectoryName(Application.dataPath),"Reports/SparkGlobalServices/SentinelV41");
        [MenuItem("Project Spark/Global Services/Guardian Sentinel V4.1")]
        static void Open()=>GetWindow<SparkSentinelWindow>("Spark Sentinel V4.1");
        static void Write(string name,string data){Directory.CreateDirectory(Reports);File.WriteAllText(Path.Combine(Reports,name),data);Debug.Log("[Sentinel] Exported "+name);}
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            var heading=new GUIStyle(EditorStyles.boldLabel){fontSize=17};heading.normal.textColor=new Color(.4f,.88f,1f);
            GUILayout.Label("SPARK // GUARDIAN SENTINEL",heading);
            EditorGUILayout.HelpBox("Read-only local diagnostics. Not proof of honest gameplay. Competitive, native upload and commerce remain blocked. No raw voice, account tokens or player save export.",MessageType.Info);
            manager=(LevelGamePlayManager)EditorGUILayout.ObjectField("Native manager",manager,typeof(LevelGamePlayManager),true);
            map=(SparkNativeCampaignMap)EditorGUILayout.ObjectField("Approved map",map,typeof(SparkNativeCampaignMap),false);
            observer=(SparkSentinelObserver)EditorGUILayout.ObjectField("Observer",observer,typeof(SparkSentinelObserver),true);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode||!manager||!map)) if(GUILayout.Button("Attach / bind observer (Undo supported)")) Attach();
            EditorGUILayout.LabelField("Status",observer?observer.Status:"Not assigned");
            EditorGUILayout.LabelField("Session records",observer?observer.Count.ToString():"Unavailable");
            EditorGUILayout.LabelField("Competitive", "BLOCKED");
            if(GUILayout.Button("Run 20 local policy tests")) RunTests();
            if(GUILayout.Button("Export environment audit")) Audit();
            using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying||!observer))if(GUILayout.Button("Export current Play Mode evidence"))Write("SentinelPlayModeEvidence.json",observer.ExportJson());
            if(GUILayout.Button("Export evaluator / solver source inventory")) Inventory();
            if(GUILayout.Button("Open reports folder")){Directory.CreateDirectory(Reports);EditorUtility.RevealInFinder(Reports);}
            EditorGUILayout.EndScrollView();
        }
        void Attach()
        {
            try{
                if(EditorUtility.IsPersistent(manager)||!manager.gameObject.scene.IsValid()||!manager.gameObject.scene.isLoaded)throw new InvalidOperationException("Assign manager from a loaded scene instance.");
                var actual=NativeProjectionRules.Capture(manager,out string campaign);
                if(string.IsNullOrEmpty(map.approvedFingerprint)||map.approvedFingerprint!=NativeProjectionRules.Fingerprint(map.campaignId,map.entries)||!NativeProjectionRules.Validate(map.campaignId,map.entries,campaign,actual,out _))throw new InvalidOperationException("Approve a matching V3.1 map first.");
                if(!EditorUtility.DisplayDialog("Attach read-only observer?","Changes only this scene component. Save a scene backup first. Native gameplay and saves are not modified.","Attach","Cancel"))return;
                observer=manager.GetComponent<SparkSentinelObserver>();if(!observer)observer=Undo.AddComponent<SparkSentinelObserver>(manager.gameObject);
                Undo.RecordObject(observer,"Bind Sentinel");var so=new SerializedObject(observer);so.FindProperty("manager").objectReferenceValue=manager;so.FindProperty("mapping").objectReferenceValue=map;so.ApplyModifiedProperties();EditorUtility.SetDirty(observer);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
            }catch(Exception ex){Debug.LogError("[Sentinel] "+ex.Message);}
        }
        void Audit()
        {
            bool valid=false; if(manager&&map)try{var actual=NativeProjectionRules.Capture(manager,out string campaign);valid=!string.IsNullOrEmpty(map.approvedFingerprint)&&map.approvedFingerprint==NativeProjectionRules.Fingerprint(map.campaignId,map.entries)&&NativeProjectionRules.Validate(map.campaignId,map.entries,campaign,actual,out _);}catch(Exception){}
            Write("SentinelEnvironment.txt",$"Unity={Application.unityVersion}\nPackage={PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android)}\nManagerAssigned={(bool)manager}\nMapValid={valid}\nObserverAssigned={(bool)observer}\nCompetitive=BLOCKED\nNativeUpload=BLOCKED\nIndependentVerification=NOT_IMPLEMENTED\n");
        }
        static void Inventory()
        {
            var lines=new List<string>{"RequestedType,AssetPath"};var seen=new HashSet<string>();
            foreach(string term in new[]{"SparkLevelEvaluator","SparkLevelEvaluation","SparkLevelValidationResult","SparkLevelDefinition","SparkLevelTarget","SparkElectricalSolver","SparkElectricalSolveResult","SparkCircuitSystem","SparkCircuitGraph","SparkMultimeter","SparkAICommand"})
                foreach(string guid in AssetDatabase.FindAssets(term+" t:MonoScript",new[]{"Assets"})){
                    string path=AssetDatabase.GUIDToAssetPath(guid);if(seen.Add(term+"|"+path))lines.Add(term+",\""+path.Replace("\"","\"\"")+"\"");}
            Write("SentinelNativeInventory.csv",string.Join("\n",lines));
        }
        static SparkSentinelEvidence Sample()=>new SparkSentinelEvidence{sessionId=Guid.NewGuid().ToString("N"),levelId="LEVEL_01",campaignId="ProjectSparkAcademy",mappingFingerprint="test-only",nativeSlot=0,catalogLevel=1,outcome="COMPLETED",startObserved=true,mappingValid=true,activeMatches=true,nativeCompleted=true,currentEvaluation=true,solverReady=true,topology=1,solveRevision=2,evaluatorRevision=2,nodeCount=3,targetCount=1,satisfiedCount=1,diagnosticTargetCount=1,targetEvidence=true,elapsedSeconds=10};
        static void RunTests()
        {
            int pass=0,fail=0;var lines=new List<string>();void Check(string name,bool ok){lines.Add((ok?"PASS ":"FAIL ")+name);if(ok)pass++;else fail++;}
            bool Changed(Action<SparkSentinelEvidence> edit,string expected){var x=Sample();edit(x);return SparkSentinelPolicy.Classify(x)==expected;}
            Check("correlation never verified",SparkSentinelPolicy.Classify(Sample())=="LOCAL_CORRELATION_ONLY");
            Check("missing start",Changed(x=>x.startObserved=false,"SESSION_START_UNOBSERVED"));
            Check("mapping invalid",Changed(x=>x.mappingValid=false,"IDENTITY_OR_MAPPING_UNCONFIRMED"));
            Check("wrong active level",Changed(x=>x.activeMatches=false,"IDENTITY_OR_MAPPING_UNCONFIRMED"));
            Check("not completed",Changed(x=>x.nativeCompleted=false,"IDENTITY_OR_MAPPING_UNCONFIRMED"));
            Check("stale evaluation",Changed(x=>x.currentEvaluation=false,"ELECTRICAL_EVIDENCE_UNAVAILABLE"));
            Check("solver busy or unavailable",Changed(x=>x.solverReady=false,"ELECTRICAL_EVIDENCE_UNAVAILABLE"));
            Check("revision mismatch",Changed(x=>x.evaluatorRevision=3,"ELECTRICAL_EVIDENCE_UNAVAILABLE"));
            Check("missing topology",Changed(x=>x.topology=-1,"ELECTRICAL_EVIDENCE_UNAVAILABLE"));
            Check("missing node evidence",Changed(x=>x.nodeCount=0,"ELECTRICAL_EVIDENCE_UNAVAILABLE"));
            Check("fault",Changed(x=>x.electricalFault=true,"ELECTRICAL_FAULT_REPORTED"));
            Check("unsatisfied targets",Changed(x=>x.satisfiedCount=0,"TARGET_EVIDENCE_INCOMPLETE"));
            Check("zero target unsupported",Changed(x=>x.targetCount=0,"TARGET_EVIDENCE_INCOMPLETE"));
            Check("diagnostic targets incomplete",Changed(x=>x.diagnosticTargetCount=0,"TARGET_EVIDENCE_INCOMPLETE"));
            Check("NaN measurement",Changed(x=>x.voltage=float.NaN,"INVALID_RECORD"));
            Check("negative duration",Changed(x=>x.elapsedSeconds=-1,"INVALID_RECORD"));
            Check("failure not completion",Changed(x=>x.outcome="FAILED","NON_COMPLETION"));
            var rows=new List<SparkSentinelEvidence>();var s=Sample();Check("duplicate session rejected",SparkSentinelPolicy.AddBounded(rows,s)&&!SparkSentinelPolicy.AddBounded(rows,s));
            for(int i=0;i<80;i++)SparkSentinelPolicy.AddBounded(rows,Sample());Check("bounded records",rows.Count==64&&!rows.Contains(s));
            Check("sensitive gates closed / offline preserved",!SparkSentinelPolicy.CompetitiveAllowed&&!SparkSentinelPolicy.NativeUploadAllowed&&SparkSentinelPolicy.OfflineLearningAllowed);
            lines.Add($"TOTAL {pass} passed, {fail} failed");Write("SentinelTests.txt",string.Join("\n",lines));
        }
    }
}
