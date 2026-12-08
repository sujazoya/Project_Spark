using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ProjectSpark.GlobalServices.PlayerUniverse;
using ProjectSpark.GlobalServices.NativeProgression;
using ProjectSpark.GlobalServices.Identity;
using ProjectSpark.GlobalServices.CloudVault;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace ProjectSpark.GlobalServices.CommandCenter
{
    public sealed class SparkCommandCenterWindow : EditorWindow
    {
        const string Root="Assets/ProjectSpark/GlobalServices/CommandCenter/Generated";
        const string Prefab=Root+"/SparkPlayerCommandCenter.prefab";
        const string Preview=Root+"/SparkPlayerCommandCenterPreview.unity";
        static string Reports=>Path.GetFullPath(Path.Combine(Application.dataPath,"../Reports/SparkGlobalServices/CommandCenterV331"));
        SparkPlayerCommandCenter panel;
        SparkNativeProgressionBridge bridge;
        SparkIdentityManager identity;
        SparkCloudVault vault;
        SparkNativeCampaignMap map;
        SparkUniverseSettings universe;
        TMP_FontAsset font;
        Vector2 position;
        [MenuItem("Project Spark/Global Services/Player Command Center V3.3.1")]
        static void Open()=>GetWindow<SparkCommandCenterWindow>("Spark Command V3.3.1");
        [MenuItem("Project Spark/Global Services/Player Command Center V3.3")]
        static void OpenLegacy()=>Open();
        void OnGUI(){
            position=EditorGUILayout.BeginScrollView(position);
            EditorGUILayout.LabelField("SPARK // PLAYER COMMAND CENTER",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Read-only UI. Generate a separate preview scene. No changes to MainMenu, build scenes, credentials or player saves.",MessageType.Info);
            font=(TMP_FontAsset)EditorGUILayout.ObjectField("Optional TMP font",font,typeof(TMP_FontAsset),false);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode)){
                if(GUILayout.Button("Generate prefab and isolated preview scene"))Run(()=>Generate(font));
                if(GUILayout.Button("Open preview scene"))Run(()=>{if(!File.Exists(Preview))throw new InvalidOperationException("Generate preview first");if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(Preview,OpenSceneMode.Single);});
            }
            EditorGUILayout.Space();EditorGUILayout.LabelField("Manual scene integration",EditorStyles.boldLabel);
            panel=(SparkPlayerCommandCenter)EditorGUILayout.ObjectField("Command Center instance",panel,typeof(SparkPlayerCommandCenter),true);
            bridge=(SparkNativeProgressionBridge)EditorGUILayout.ObjectField("Native bridge",bridge,typeof(SparkNativeProgressionBridge),true);
            identity=(SparkIdentityManager)EditorGUILayout.ObjectField("Optional identity",identity,typeof(SparkIdentityManager),true);
            vault=(SparkCloudVault)EditorGUILayout.ObjectField("Optional Vault",vault,typeof(SparkCloudVault),true);
            map=(SparkNativeCampaignMap)EditorGUILayout.ObjectField("Approved map",map,typeof(SparkNativeCampaignMap),false);
            universe=(SparkUniverseSettings)EditorGUILayout.ObjectField("Universe settings",universe,typeof(SparkUniverseSettings),false);
            using(new EditorGUI.DisabledScope(!panel||EditorUtility.IsPersistent(panel)||EditorApplication.isPlayingOrWillChangePlaymode)){
                if(GUILayout.Button("Apply explicit scene bindings"))Run(()=>{if(!bridge||!map)throw new InvalidOperationException("Assign native bridge and approved map first");if(bridge.gameObject.scene!=panel.gameObject.scene)throw new InvalidOperationException("Native bridge must be in the same scene for persistent binding");if(identity&&identity.gameObject.scene!=panel.gameObject.scene)throw new InvalidOperationException("Identity reference must be in same scene or omitted");if(vault&&vault.gameObject.scene!=panel.gameObject.scene)throw new InvalidOperationException("Vault must be in same scene or omitted");Undo.RecordObject(panel,"Bind Spark Command Center");panel.Bind(bridge,identity,vault,map,universe);PrefabUtility.RecordPrefabInstancePropertyModifications(panel);EditorUtility.SetDirty(panel);EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);});
            }
            if(GUILayout.Button("Run V3.3.1 policy and visual self-tests"))Run(SelfTests);
            if(GUILayout.Button("Export environment audit"))Run(()=>Write("CommandEnvironment.txt","Unity="+Application.unityVersion+"\nPackage="+PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android)+"\nPrefab="+File.Exists(Prefab)+"\nPreview="+File.Exists(Preview)+"\nNativeAssigned="+(bridge!=null)+"\nApprovedMapAssigned="+(map!=null)+"\nNativeUpload=BLOCKED\nCompetitive=BLOCKED\n"));
            using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying||!panel))if(GUILayout.Button("Export current Play Mode UI evidence"))Run(()=>Write("CommandPlayModeEvidence.txt","InterfaceBuilt="+panel.InterfaceBuilt+"\nNativeReady="+panel.NativeReady+"\nCompletedCount="+panel.CompletedCount+"\nLocalAwardCount="+panel.LocalAwardCount+"\nActiveTab="+panel.ActiveTab+"\nVisibleRows="+panel.VisibleRows+"\nTheme="+panel.VisualTheme+"\nNavigationColumns="+panel.NavigationColumns+"\nNavigationHeight="+panel.NavigationHeight+"\nContentHeight="+panel.ContentHeight+"\nShellHeight="+panel.ShellHeight+"\nCompactNavigation="+(panel.NavigationHeight>0&&panel.ShellHeight>0&&panel.NavigationHeight/panel.ShellHeight<=.30f)+"\nCompetitive=BLOCKED\n"));
            if(GUILayout.Button("Open reports folder")){Directory.CreateDirectory(Reports);EditorUtility.RevealInFinder(Reports);}
            EditorGUILayout.EndScrollView();
        }
        static void Run(Action action){try{action();}catch(Exception ex){Debug.LogException(ex);EditorUtility.DisplayDialog("Spark Command Center",ex.Message,"OK");}}
        static void Generate(TMP_FontAsset font){
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode first");
            if(File.Exists(Prefab)||File.Exists(Preview)||AssetDatabase.LoadMainAssetAtPath(Prefab)||AssetDatabase.LoadMainAssetAtPath(Preview))throw new InvalidOperationException("Generated asset already exists. Existing files will not be overwritten. Use the existing preview or move it manually after backup.");
            if(!font && !TMP_Settings.defaultFontAsset)throw new InvalidOperationException("Assign a TMP font or import TMP Essentials first");
            Directory.CreateDirectory(Root);AssetDatabase.Refresh();
            var original=SceneManager.GetActiveScene();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            try{
                SceneManager.SetActiveScene(scene);
                var go=new GameObject("Spark Player Command Center",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster),typeof(SparkPlayerCommandCenter));
                var c=go.GetComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=20;
                var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;scaler.matchWidthOrHeight=.5f;
                var obj=new SerializedObject(go.GetComponent<SparkPlayerCommandCenter>());obj.FindProperty("font").objectReferenceValue=font;obj.ApplyModifiedPropertiesWithoutUndo();
                var prefab=PrefabUtility.SaveAsPrefabAsset(go,Prefab);if(!prefab)throw new InvalidOperationException("Prefab creation failed");
                DestroyImmediate(go);PrefabUtility.InstantiatePrefab(prefab,scene);
                var events=new GameObject("Preview EventSystem",typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                events.AddComponent<InputSystemUIInputModule>();
#else
                events.AddComponent<StandaloneInputModule>();
#endif
                if(!EditorSceneManager.SaveScene(scene,Preview))throw new InvalidOperationException("Preview scene save failed");
            }catch{if(AssetDatabase.LoadMainAssetAtPath(Preview))AssetDatabase.DeleteAsset(Preview);if(AssetDatabase.LoadMainAssetAtPath(Prefab))AssetDatabase.DeleteAsset(Prefab);throw;}
            finally{if(original.IsValid()&&original.isLoaded)SceneManager.SetActiveScene(original);EditorSceneManager.CloseScene(scene,true);}
            Write("CommandGeneration.txt","Prefab="+Prefab+"\nPreview="+Preview+"\nInterface=Generated at runtime\nBuildSettingsChanged=False\n");
        }
        static void Write(string name,string value){Directory.CreateDirectory(Reports);File.WriteAllText(Path.Combine(Reports,name),value,new UTF8Encoding(false));Debug.Log("[Spark V3.3] Report: "+name);}
        static void SelfTests(){
            var lines=new List<string>();int pass=0,fail=0;
            void Check(string name,bool success){lines.Add((success?"PASS ":"FAIL ")+name);if(success)pass++;else fail++;}
            var catalog=UniverseRules.Catalog();var ids=new HashSet<string>();foreach(var a in catalog)ids.Add(a.Id);
            Check("139 unique awards",catalog.Count==139&&ids.Count==139);
            Check("missing native not zero",SparkCommandRules.Rank(-1)=="UNAVAILABLE");
            Check("invalid rank bounds",SparkCommandRules.Rank(131)=="UNAVAILABLE");
            Check("cadet",SparkCommandRules.Rank(0)=="CADET");
            Check("rank boundaries",SparkCommandRules.Rank(10)=="TECHNICIAN"&&SparkCommandRules.Rank(50)=="ENGINEER"&&SparkCommandRules.Rank(100)=="SPECIALIST"&&SparkCommandRules.Rank(130)=="VETERAN");
            var unlocked=new HashSet<string>{"level_001",SparkCommandRules.MasterId};
            Check("unavailable award not locked",SparkCommandRules.AwardState(false,"level_001",unlocked)=="UNAVAILABLE");
            Check("local unlocked",SparkCommandRules.AwardState(true,"level_001",unlocked)=="LOCAL UNLOCKED");
            Check("local locked",SparkCommandRules.AwardState(true,"level_002",unlocked)=="LOCKED");
            Check("certification requires evidence even if ID injected",SparkCommandRules.AwardState(true,SparkCommandRules.MasterId,unlocked)=="CERTIFICATION EVIDENCE REQUIRED");
            Check("case insensitive search",SparkCommandRules.Matches("LEVEL_001","level_001","",null));
            Check("empty search",SparkCommandRules.Matches(" ",null,null,null));
            Check("unmatched query",!SparkCommandRules.Matches("ZZZ","level_001","Level 1","Complete"));
            Check("page count",SparkCommandRules.Pages(139)==10&&SparkCommandRules.Pages(130)==9);
            Check("empty and bounded pagination",SparkCommandRules.Pages(0)==1&&SparkCommandRules.ClampPage(999,139)==9&&SparkCommandRules.ClampPage(-1,0)==0);
            Check("competitive closed",!UniverseGate.CompetitiveSubmissionAllowed);
            Check("wide layout six columns",SparkCommandVisualRules.Columns(1280)==6);
            Check("narrow layout three columns",SparkCommandVisualRules.Columns(600)==3);
            Check("compact navigation heights",SparkCommandVisualRules.NavigationHeight(6)==72&&SparkCommandVisualRules.NavigationHeight(3)==132);
            Check("six distinct theme accents",new HashSet<Color>{SparkCommandVisualRules.Accent(SparkCommandTheme.White),SparkCommandVisualRules.Accent(SparkCommandTheme.Red),SparkCommandVisualRules.Accent(SparkCommandTheme.Blue),SparkCommandVisualRules.Accent(SparkCommandTheme.Pink),SparkCommandVisualRules.Accent(SparkCommandTheme.Orange),SparkCommandVisualRules.Accent(SparkCommandTheme.Green)}.Count==6);
            lines.Add("TOTAL "+pass+" passed, "+fail+" failed");Write("CommandTests.txt",string.Join("\n",lines));if(fail>0)throw new InvalidOperationException("One or more policy tests failed");
        }
    }
}
