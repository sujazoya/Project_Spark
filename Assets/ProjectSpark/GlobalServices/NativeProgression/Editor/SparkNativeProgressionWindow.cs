using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ProjectSpark.Gameplay;
using ProjectSpark.GlobalServices.PlayerUniverse;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.GlobalServices.NativeProgression
{
    public sealed class SparkNativeProgressionWindow : EditorWindow
    {
        const string Folder="Assets/ProjectSpark/GlobalServices/NativeProgression/Configuration";
        static string Reports => Path.GetFullPath(Path.Combine(Application.dataPath,"../Reports/SparkGlobalServices/NativeProgressionV31"));
        LevelGamePlayManager manager;
        SparkNativeCampaignMap map;
        Vector2 scroll;
        string status="Select the native gameplay manager in the loaded scene.";
        [MenuItem("Project Spark/Global Services/Native Progression V3.1")]
        static void Open() => GetWindow<SparkNativeProgressionWindow>("Spark Native V3.1");
        void Run(Action action) { try { action(); } catch(Exception ex) { status=ex.Message; Debug.LogException(ex); } }
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("SPARK // NATIVE PROGRESSION V3.1",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Local device view only. No native writes, cloud migration, achievements submission or competitive scoring. Review all 130 proposed numbers against actual campaign metadata before approving.",MessageType.Info);
            manager=(LevelGamePlayManager)EditorGUILayout.ObjectField("Native manager",manager,typeof(LevelGamePlayManager),true);
            if (GUILayout.Button("Use selected GameObject's manager") && Selection.activeGameObject) manager=Selection.activeGameObject.GetComponent<LevelGamePlayManager>();
            map=(SparkNativeCampaignMap)EditorGUILayout.ObjectField("Campaign map",map,typeof(SparkNativeCampaignMap),false);
            if (GUILayout.Button("Export campaign ID / native slot audit")) Run(Audit);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Create unapproved mapping candidate")) Run(CreateMap);
                if (GUILayout.Button("Inspect candidate mapping asset") && map) Selection.activeObject=map;
                if (GUILayout.Button("Validate reviewed mapping (read-only)")) Run(()=> { Validate(); status="Mapping valid; review numbering manually before approval."; });
                if (GUILayout.Button("Approve manually reviewed mapping")) Run(Approve);
                if (GUILayout.Button("Attach local bridge to manager (Undo supported)")) Run(Attach);
            }
            if (GUILayout.Button("Run mapping and projection self-tests")) Run(Tests);
            if (GUILayout.Button("Open reports")) { Directory.CreateDirectory(Reports); EditorUtility.RevealInFinder(Reports); }
            if (manager && manager.TryGetComponent<SparkNativeProgressionBridge>(out var bridge))
            {
                EditorGUILayout.Space(); EditorGUILayout.LabelField("Bridge status",bridge.Status);
                EditorGUILayout.LabelField("Local completed",bridge.CompletedCount.ToString());
                EditorGUILayout.LabelField("Local achievements",bridge.AchievementCount.ToString());
                if (EditorApplication.isPlaying && GUILayout.Button("Refresh local view")) bridge.RefreshLocalView();
                if (EditorApplication.isPlaying && GUILayout.Button("Export local Play Mode evidence")) Run(()=> {
                    bridge.RefreshLocalView(); Directory.CreateDirectory(Reports);
                    File.WriteAllLines(Path.Combine(Reports,"NativePlayModeEvidence.txt"),new[]{"Ready="+bridge.Ready,"Status="+bridge.Status,"CompletedCount="+bridge.CompletedCount,"LocalAchievementCount="+bridge.AchievementCount,"CompletedCatalogNumbers="+string.Join(",",bridge.CopyCompleted()),"LocalAchievementIds="+string.Join(",",bridge.CopyAchievementIds()),"Evidence=DEVICE_LOCAL_NOT_SERVER_VERIFIED"}); status="Local Play Mode evidence exported";
                });
                foreach (string id in bridge.CopyAchievementIds()) EditorGUILayout.LabelField(id);
            }
            EditorGUILayout.HelpBox(status,MessageType.None); EditorGUILayout.EndScrollView();
        }
        static string Csv(string s) => "\""+(s??"").Replace("\"","\"\"")+"\"";
        NativeLevelBinding[] Capture(out string campaign) => NativeProjectionRules.Capture(manager,out campaign);
        void Audit()
        {
            var rows=Capture(out string campaign); Directory.CreateDirectory(Reports);
            var lines=new List<string>{"CampaignId,ProposedCatalogNumber,NativeIndex,StableLevelId,DisplayName"};
            foreach(var r in rows) lines.Add(Csv(campaign)+","+r.catalogLevel+","+r.nativeIndex+","+Csv(r.stableId)+","+Csv(r.displayName));
            File.WriteAllLines(Path.Combine(Reports,"NativeCampaignMapping.csv"),lines);
            bool valid=NativeProjectionRules.Validate(campaign,rows,campaign,rows,out string reason);
            File.WriteAllLines(Path.Combine(Reports,"NativeMappingAudit.txt"),new[]{"Campaign="+campaign,"Entries="+rows.Length,"StructureValid="+valid,"Reason="+reason,"Numbering=PROVISIONAL_REQUIRES_MANUAL_REVIEW","CloudMigration=BLOCKED","CompetitiveSubmissions=BLOCKED"});
            status="Audit exported: "+rows.Length+" entries. "+reason;
        }
        void CreateMap()
        {
            var rows=Capture(out string campaign);
            if(!NativeProjectionRules.Validate(campaign,rows,campaign,rows,out string reason)) throw new InvalidOperationException(reason);
            Directory.CreateDirectory(Path.Combine(Application.dataPath,Folder.Substring("Assets/".Length))); AssetDatabase.Refresh();
            string path=AssetDatabase.GenerateUniqueAssetPath(Folder+"/SparkNativeCampaignMap.asset");
            map=CreateInstance<SparkNativeCampaignMap>(); map.campaignId=campaign; map.entries=rows;
            AssetDatabase.CreateAsset(map,path); AssetDatabase.SaveAssets(); Selection.activeObject=map;
            status="Candidate created. Inspect stable IDs and correct catalogLevel values. No automatic approval.";
        }
        void Validate()
        {
            if(!map) throw new InvalidOperationException("Select a mapping asset");
            var actual=Capture(out string campaign);
            if(!NativeProjectionRules.Validate(map.campaignId,map.entries,campaign,actual,out string reason)) throw new InvalidOperationException(reason);
        }
        void Approve()
        {
            Validate();
            if(!EditorUtility.DisplayDialog("Approve local mapping","Confirm you reviewed all 130 native stable IDs, native slots and catalog numbers. This is not server evidence or a certification.","Approve reviewed mapping","Cancel")) return;
            Undo.RecordObject(map,"Approve native mapping"); map.approvedFingerprint=NativeProjectionRules.Fingerprint(map.campaignId,map.entries); EditorUtility.SetDirty(map); AssetDatabase.SaveAssets(); status="Local map approved";
        }
        void Attach()
        {
            Validate();
            if(!manager.gameObject.scene.IsValid() || EditorUtility.IsPersistent(manager) || !manager.LevelProgression || manager.LevelProgression.LevelManager!=manager) throw new InvalidOperationException("Select loaded scene manager with matching progression reference");
            if(map.approvedFingerprint!=NativeProjectionRules.Fingerprint(map.campaignId,map.entries)) throw new InvalidOperationException("Mapping approval required");
            if(!EditorUtility.DisplayDialog("Attach bridge","Add or configure only the read-only bridge on the selected manager. Scene becomes dirty; review and save manually.","Attach","Cancel")) return;
            var bridge=manager.GetComponent<SparkNativeProgressionBridge>();
            if(!bridge) bridge=Undo.AddComponent<SparkNativeProgressionBridge>(manager.gameObject);
            Undo.RecordObject(bridge,"Configure native bridge"); var so=new SerializedObject(bridge);
            so.FindProperty("manager").objectReferenceValue=manager; so.FindProperty("progression").objectReferenceValue=manager.LevelProgression; so.FindProperty("mapping").objectReferenceValue=map; so.ApplyModifiedProperties();
            PrefabUtility.RecordPrefabInstancePropertyModifications(bridge);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(manager.gameObject.scene); status="Bridge attached. Review scene and save manually.";
        }
        static NativeLevelBinding[] Fixture() => Enumerable.Range(1,130).Select(n=>new NativeLevelBinding{catalogLevel=n,nativeIndex=130-n,stableId="test-"+n}).ToArray();
        void Tests()
        {
            var lines=new List<string>(); int pass=0,fail=0;
            void Assert(bool ok) { if(!ok) throw new Exception("Assertion failed"); }
            bool Valid(NativeLevelBinding[] p,NativeLevelBinding[] a,string c="test") => NativeProjectionRules.Validate(c,p,"test",a,out _);
            void Check(string name,Action test) { try{test();pass++;lines.Add("PASS "+name);}catch(Exception ex){fail++;lines.Add("FAIL "+name+": "+ex.Message);} }
            Check("nonsequential native slots",()=>Assert(Valid(Fixture(),Fixture())));
            Check("campaign mismatch",()=>Assert(!Valid(Fixture(),Fixture(),"other")));
            Check("missing entry",()=>Assert(!Valid(Fixture().Take(129).ToArray(),Fixture())));
            Check("duplicate catalog number",()=>{var p=Fixture();p[1].catalogLevel=1;Assert(!Valid(p,Fixture()));});
            Check("duplicate native ID",()=>{var a=Fixture();a[1].stableId=a[0].stableId;Assert(!Valid(Fixture(),a));});
            Check("duplicate native slot",()=>{var a=Fixture();a[1].nativeIndex=a[0].nativeIndex;Assert(!Valid(Fixture(),a));});
            Check("changed slot rejected",()=>{var a=Fixture();a[0].nativeIndex=999;Assert(!Valid(Fixture(),a));});
            Check("changed ID rejected",()=>{var a=Fixture();a[0].stableId="other";Assert(!Valid(Fixture(),a));});
            Check("approval invalidated by numbering edit",()=>{var a=Fixture();string h=NativeProjectionRules.Fingerprint("test",a);a[0].catalogLevel=2;Assert(h!=NativeProjectionRules.Fingerprint("test",a));});
            Check("local duplicate and invalid input filtered",()=>Assert(NativeProjectionRules.LocalAchievements(new[]{1,1,0,131}).Length==2));
            Check("certification not inferred from level 120",()=>Assert(!NativeProjectionRules.LocalAchievements(new[]{120}).Contains("motherboard_master_120")));
            Check("full campaign 138 local definitions",()=>Assert(NativeProjectionRules.LocalAchievements(Enumerable.Range(1,130)).Length==138));
            Check("empty projection after reset",()=>Assert(NativeProjectionRules.LocalAchievements(Array.Empty<int>()).Length==0));
            Check("competitive gate remains closed",()=>Assert(!UniverseGate.CompetitiveSubmissionAllowed));
            Directory.CreateDirectory(Reports); lines.Add("TOTAL "+pass+" passed, "+fail+" failed"); File.WriteAllLines(Path.Combine(Reports,"NativeProjectionTests.txt"),lines); status=lines.Last();
        }
    }
}
