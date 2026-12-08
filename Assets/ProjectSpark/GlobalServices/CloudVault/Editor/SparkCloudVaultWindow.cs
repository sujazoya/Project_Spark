using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using ProjectSpark.Gameplay;
using ProjectSpark.GlobalServices.NativeProgression;
using ProjectSpark.GlobalServices.PlayerUniverse;
namespace ProjectSpark.GlobalServices.CloudVault
{
    public sealed class SparkCloudVaultWindow:EditorWindow
    {
        const string Root="Assets/ProjectSpark/GlobalServices/CloudVault/Configuration";
        static string Reports=>Path.GetFullPath(Path.Combine(Application.dataPath,"../Reports/SparkGlobalServices/CloudVaultV32"));
        LevelGamePlayManager manager; SparkNativeCampaignMap map; SparkCloudVault vault; string status="Ready for local-only investigation"; Vector2 scroll;
        [MenuItem("Project Spark/Global Services/Cloud Vault V3.2")]
        static void Open()=>GetWindow<SparkCloudVaultWindow>("Spark Cloud Vault");
        void Run(Action a){try{a();}catch(Exception e){status=e.Message;Debug.LogException(e);}}
        static bool TypePresent(string type){foreach(var a in AppDomain.CurrentDomain.GetAssemblies())if(a.GetType(type,false)!=null)return true;return false;}
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);EditorGUILayout.LabelField("SPARK // CLOUD VAULT V3.2",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Device-local snapshots are unclaimed and never uploaded. Cloud tests accept synthetic numbers only. No native restore, checkpoint migration, ranking or certification.",MessageType.Info);
            EditorGUILayout.LabelField("Firestore type detected",TypePresent("Firebase.Firestore.FirebaseFirestore").ToString());
            manager=(LevelGamePlayManager)EditorGUILayout.ObjectField("Native manager",manager,typeof(LevelGamePlayManager),true);
            map=(SparkNativeCampaignMap)EditorGUILayout.ObjectField("Approved campaign map",map,typeof(SparkNativeCampaignMap),false);
            vault=(SparkCloudVault)EditorGUILayout.ObjectField("Optional runtime component",vault,typeof(SparkCloudVault),true);
            if(GUILayout.Button("Create disabled staging settings"))Run(Create);
            if(GUILayout.Button("Export read-only environment audit"))Run(Audit);
            if(GUILayout.Button("Run Vault self-tests"))Run(Tests);
            using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
            if(GUILayout.Button("Capture device-only native progression snapshot"))Run(()=>{var snap=VaultRules.Capture(manager,map);var path=VaultRules.Archive(snap,map,SparkCloudVault.ArchiveRoot);var verified=VaultRules.Preview(path,map);Directory.CreateDirectory(Reports);File.WriteAllLines(Path.Combine(Reports,"VaultLocalEvidence.txt"),new[]{"Capture=PASS","Preview=PASS","CompletedCount="+verified.completed.Length,"Scope="+verified.scope,"NativeUpload=BLOCKED","NativeRestore=BLOCKED"});status="Captured "+snap.completed.Length+" levels locally; no upload.";});
            if(GUILayout.Button("Preview local archive (read-only)"))Run(()=>{var path=EditorUtility.OpenFilePanel("Select native vault snapshot",SparkCloudVault.ArchiveRoot,"json");if(string.IsNullOrEmpty(path))return;var s=VaultRules.Preview(path,map);status="Validated snapshot: "+s.capturedUtc+" / "+s.completed.Length+" levels. No restoration.";});
            if(GUILayout.Button("Open local archive folder")){Directory.CreateDirectory(SparkCloudVault.ArchiveRoot);EditorUtility.RevealInFinder(SparkCloudVault.ArchiveRoot);}
            if(GUILayout.Button("Open reports")){Directory.CreateDirectory(Reports);EditorUtility.RevealInFinder(Reports);}
            if(vault)EditorGUILayout.HelpBox(vault.Status,MessageType.None);
            EditorGUILayout.HelpBox(status,MessageType.None);EditorGUILayout.EndScrollView();
        }
        void Create(){Directory.CreateDirectory(Path.Combine(Application.dataPath,Root.Substring(7)));AssetDatabase.Refresh();string path=Root+"/SparkVaultSettings.asset";var existing=AssetDatabase.LoadAssetAtPath<SparkVaultSettings>(path);if(!existing){existing=CreateInstance<SparkVaultSettings>();AssetDatabase.CreateAsset(existing,path);AssetDatabase.SaveAssets();}Selection.activeObject=existing;status="Settings located; existing flags unchanged.";}
        void Audit(){Directory.CreateDirectory(Reports);bool valid=false;string reason="Manager/map not assigned";if(manager&&map){try{var a=NativeProjectionRules.Capture(manager,out string campaign);valid=NativeProjectionRules.Validate(map.campaignId,map.entries,campaign,a,out reason)&&!string.IsNullOrEmpty(map.approvedFingerprint)&&map.approvedFingerprint==NativeProjectionRules.Fingerprint(map.campaignId,map.entries);if(!valid)reason="Mapping invalid or unapproved: "+reason;}catch(Exception){reason="Capture failed";}}
            File.WriteAllLines(Path.Combine(Reports,"VaultEnvironment.txt"),new[]{"Unity="+Application.unityVersion,"Package="+PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android),"FirestoreType="+TypePresent("Firebase.Firestore.FirebaseFirestore"),"FirestoreDefine="+PlayerSettings.GetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.Android).Contains("SPARK_VAULT_FIRESTORE"),"ApprovedMapValid="+valid,"MappingStatus="+reason,"NativeUpload=BLOCKED","NativeRestore=BLOCKED","Competitive=BLOCKED","CloudMode=SYNTHETIC_STAGING_ONLY"});status="Environment audit exported.";}
        void Tests()
        {
            string root=Path.Combine(Path.GetTempPath(),"SparkVaultTests_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);var report=new List<string>();int pass=0,fail=0;
            void T(string name,Action test){try{test();report.Add("PASS "+name);pass++;}catch(Exception e){report.Add("FAIL "+name+" / "+e.GetType().Name+" / "+e.Message);fail++;}}
            void A(bool b){if(!b)throw new Exception("Assertion failed");}
            void Reject(Action a){bool rejected=false;try{a();}catch{rejected=true;}A(rejected);}
            var m=CreateInstance<SparkNativeCampaignMap>();m.campaignId="ProjectSparkAcademy";m.entries=new NativeLevelBinding[130];for(int i=0;i<130;i++)m.entries[i]=new NativeLevelBinding{catalogLevel=i+1,nativeIndex=i,stableId="test_"+(i+1),displayName="Test"};m.approvedFingerprint=NativeProjectionRules.Fingerprint(m.campaignId,m.entries);
            VaultSnapshot Snap()=>new VaultSnapshot{mapping=m.approvedFingerprint,capturedUtc=DateTimeOffset.UtcNow.ToString("O"),completed=new[]{"test_1","test_120"}};
            VaultPending Pending()=>new VaultPending{owner="test-user",project="test-project",operation=Guid.NewGuid().ToString("N"),expected=3,sample=12};
            try{
                T("valid stable-ID snapshot",()=>A(VaultRules.Valid(Snap(),m)));
                T("unknown stable ID rejected",()=>{var s=Snap();s.completed=new[]{"unknown"};A(!VaultRules.Valid(s,m));});
                T("duplicate stable ID rejected",()=>{var s=Snap();s.completed=new[]{"test_1","test_1"};A(!VaultRules.Valid(s,m));});
                T("changed mapping rejected",()=>{var s=Snap();m.entries[0].nativeIndex=999;try{A(!VaultRules.Valid(s,m));}finally{m.entries[0].nativeIndex=0;}});
                T("account scope rejected",()=>{var s=Snap();s.scope="account";A(!VaultRules.Valid(s,m));});
                T("schema rejection",()=>{var s=Snap();s.schema=99;A(!VaultRules.Valid(s,m));});
                T("checksum roundtrip",()=>A(VaultRules.Unpack(VaultRules.Pack("hello"))=="hello"));
                T("checksum corruption rejected",()=>Reject(()=>VaultRules.Unpack(VaultRules.Pack("hello").Replace("hello","other"))));
                T("oversize rejected",()=>Reject(()=>VaultRules.Pack(new string('x',VaultRules.Limit+1))));
                T("archive and preview",()=>{var p=VaultRules.Archive(Snap(),m,root);A(VaultRules.Preview(p,m).completed.Length==2);});
                T("queue persistence",()=>{var p=Pending();VaultQueue.Enqueue(root,p);A(VaultQueue.Read(root,p.owner,p.project).operation==p.operation);VaultQueue.Clear(root,p);});
                T("queue owner and project isolation",()=>{var p=Pending();VaultQueue.Enqueue(root,p);A(VaultQueue.Read(root,"other",p.project)==null&&VaultQueue.Read(root,p.owner,"other-project")==null);VaultQueue.Clear(root,p);});
                T("pending cannot be overwritten",()=>{var p=Pending();VaultQueue.Enqueue(root,p);Reject(()=>VaultQueue.Enqueue(root,Pending()));VaultQueue.Clear(root,p);});
                T("stale revision conflict",()=>{var p=Pending();A(VaultQueue.CanWrite(p,3)&&!VaultQueue.CanWrite(p,4));});
                T("idempotent acknowledged retry",()=>{var p=Pending();A(VaultQueue.AlreadyApplied(p,4,p.operation,12)&&!VaultQueue.AlreadyApplied(p,5,p.operation,12)&&!VaultQueue.AlreadyApplied(p,4,p.operation,13));});
                T("foreign queue clear rejected",()=>{var p=Pending();VaultQueue.Enqueue(root,p);Reject(()=>VaultQueue.Clear(root,Pending()));VaultQueue.Clear(root,p);});
                T("invalid sample rejected",()=>{var p=Pending();p.sample=131;A(!VaultQueue.Valid(p,p.owner,p.project));});
                T("competitive gate remains closed",()=>A(!UniverseGate.CompetitiveSubmissionAllowed));
            }finally{DestroyImmediate(m);Directory.Delete(root,true);}
            report.Add("TOTAL "+pass+" passed, "+fail+" failed");Directory.CreateDirectory(Reports);File.WriteAllLines(Path.Combine(Reports,"VaultTests.txt"),report);status=report[report.Count-1];if(fail>0)Debug.LogError(status);else Debug.Log(status);
        }
    }
}
