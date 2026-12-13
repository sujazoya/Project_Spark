using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using ProjectSpark.Gameplay;
using ProjectSpark.GlobalServices.Identity;
using ProjectSpark.GlobalServices.NativeProgression;
using ProjectSpark.GlobalServices.PlayerUniverse;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.GlobalServices.NativeProgressionV103
{
    public sealed class SparkProgressionV103Window : EditorWindow
    {
        const string NativePath="Assets/My_Assets/_Project_Spark/Scripts/ProjectSpark/Levels/LevelGamePlayManager.cs";
        const string OriginalHash="929547d54bfab1b6dcee72062fae76ac4ad8b7c30230bae468e745eee8d121e4", PatchedHash="2ac0ed01bf30e6a14a480409a4848953d60aa866c5343b8b2cf19e9a6b53181c";
        LevelGamePlayManager manager; SparkNativeCampaignMap map; SparkProgressionV103Observer observer;
        string status="Select the actual gameplay manager and approved V3.1 map."; Vector2 scroll;
        static string Reports=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Reports","SparkGlobalServices","NativeProgressionV103");
        [MenuItem("Project Spark/Global Services/Native Progression V10.3")]
        static void Open()=>GetWindow<SparkProgressionV103Window>("SPARK Progression V10.3");
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("SPARK ABSOLUTE / V10.3",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Local evidence only. No native save migration, SDK submission or production authority. Attach before starting/restarting a level.",MessageType.Info);
            manager=(LevelGamePlayManager)EditorGUILayout.ObjectField("Native manager",manager,typeof(LevelGamePlayManager),true);
            map=(SparkNativeCampaignMap)EditorGUILayout.ObjectField("Approved campaign map",map,typeof(SparkNativeCampaignMap),false);
            if(GUILayout.Button("Use selected gameplay manager")) { if(Selection.activeGameObject) manager=Selection.activeGameObject.GetComponent<LevelGamePlayManager>(); }
            if(GUILayout.Button("Scan + export audit")) Run(Audit);
            if(GUILayout.Button("Run policy + isolated store tests")) Run(Tests);
            using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying)) {
                if(GUILayout.Button("Attach temporary observer (offline identity)")) Run(Attach);
                if(GUILayout.Button("Export local completion evidence")) Run(Evidence);
                if(GUILayout.Button("Remove temporary observer")) Run(()=>{if(observer) Destroy(observer.gameObject); observer=null; status="Temporary observer removed";});
            }
            if(GUILayout.Button("Open reports")) {Directory.CreateDirectory(Reports);EditorUtility.RevealInFinder(Reports);}
            EditorGUILayout.HelpBox(status,MessageType.None);
            if(observer) EditorGUILayout.LabelField("Live observer",observer.Status,EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndScrollView();
        }
        void Run(Action a){try{a();}catch(Exception e){status=e.GetType().Name+": "+e.Message;Debug.LogWarning("[V10.3] "+status);}}
        static string HashFile(string path){if(!File.Exists(path))return "";using(var sha=SHA256.Create())using(var s=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(s)).Replace("-","").ToLowerInvariant();}
        static string Export(string prefix,object data){Directory.CreateDirectory(Reports);string p=Path.Combine(Reports,prefix+"_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,8)+".json");File.WriteAllText(p,JsonUtility.ToJson(data,true));return p;}
        [Serializable] sealed class AuditReport { public string schema="spark.progression.audit.v103", authority="LOCAL_EVIDENCE_ONLY",production="BLOCKED", competitive="BLOCKED", cloud="BLOCKED", unity, sourceSha256, sourceState, mappingFingerprint, decision; public bool managerAssigned,mapAssigned,mapReady,hookFound,progressionAssigned,compilationFailed,buildPerformed,nativeSaveChanged; public int catalogLevels=130,achievementCandidates=139,nativeCompleted; }
        void Audit()
        {
            var h=HashFile(NativePath); var r=new AuditReport{unity=Application.unityVersion,sourceSha256=h,sourceState=h==PatchedHash?"REVIEWED_PATCH":h==OriginalHash?"REVIEWED_ORIGINAL":"UNREVIEWED_SOURCE",managerAssigned=manager!=null,mapAssigned=map!=null,mapReady=SparkProgressionV103Observer.ValidateMap(manager,map),hookFound=typeof(LevelGamePlayManager).GetEvent("SparkV103EvaluatorCompleted")!=null,progressionAssigned=manager&&manager.LevelProgression&&manager.LevelProgression.LevelManager==manager,mappingFingerprint=map?map.approvedFingerprint:"",compilationFailed=EditorUtility.scriptCompilationFailed};
            if(r.mapReady&&r.progressionAssigned)foreach(var entry in map.entries)if(manager.LevelProgression.IsCompleted(entry.nativeIndex))r.nativeCompleted++;
            r.decision=r.compilationFailed?"BLOCKED_COMPILATION":r.sourceState=="REVIEWED_PATCH"&&r.hookFound&&r.mapReady&&r.progressionAssigned?"LOCAL_OBSERVER_READY":"REVIEW_REQUIRED";
            status=r.decision+"\n"+Export("ProgressionAudit",r);
        }
        void Attach()
        {
            if(!EditorApplication.isPlaying || !manager || !SparkProgressionV103Observer.ValidateMap(manager,map))throw new InvalidOperationException("Play Mode and reviewed mapping required");
            if(HashFile(NativePath)!=PatchedHash)throw new InvalidOperationException("Reviewed native hook source required");
            if(observer)throw new InvalidOperationException("Observer already attached");
            SparkIdentityManager.GetOrCreate();
            var go=new GameObject("Spark V10.3 Temporary Observer");observer=go.AddComponent<SparkProgressionV103Observer>();observer.Configure(manager,map);
            if(!observer.Bound){string reason=observer.Status;Destroy(go);observer=null;throw new InvalidOperationException(reason);}
            status="Observer attached. Start or reset a level; complete native objectives normally.";
        }
        [Serializable] sealed class EvidenceReport { public string schema="spark.progression.evidence.v103", authority="LOCAL_GUEST_DIAGNOSTIC_ONLY",production="BLOCKED",competitive="BLOCKED",cloud="BLOCKED", mappingFingerprint=ProgressionV103Rules.MapHash, status; public bool bound, buildPerformed,nativeSaveChangedByObserver; public int nativeCompleted,accepted,rejected,duplicate,nativeCompletionEvents,ledgerCount; public CompletionV103[] records; public string[] achievementIds; }
        void Evidence()
        {
            if(!observer||!observer.Bound)throw new InvalidOperationException("Attach observer first");
            var l=observer.ReadLocalLedger(); if(l==null)throw new InvalidOperationException("Local guest ledger unavailable");
            var report=new EvidenceReport{bound=observer.Bound,status=observer.Status,nativeCompleted=observer.NativeCompletedCount,accepted=observer.accepted,rejected=observer.rejected,duplicate=observer.duplicate,nativeCompletionEvents=observer.nativeCompletionEvents,ledgerCount=l.records.Count,records=l.records.ToArray(),achievementIds=ProgressionV103Rules.Achievements(l)};
            status=Export("ProgressionEvidence",report);
        }
        [Serializable] sealed class Check { public string name; public bool passed; }
        [Serializable] sealed class TestReport { public string schema="spark.progression.tests.v103",authority="ISOLATED_POLICY_AND_STORE_ONLY",production="BLOCKED";public int total,passed;public Check[] checks; }
        static CompletionV103 Sample(int n)=>new CompletionV103{catalogLevel=n,nativeIndex=n-1,stableId=ProgressionV103Rules.ExpectedId(n),attemptId=Guid.NewGuid().ToString("N"),topology=1,solveRevision=2,evaluatorRevision=2,targetCount=1,satisfiedCount=1};
        void Tests()
        {
            var rows=new List<Check>(); Action<string,Func<bool>> check=(n,f)=>{bool ok=false;try{ok=f();}catch(Exception){} rows.Add(new Check{name=n,passed=ok});};
            string g="local-"+Guid.NewGuid().ToString("N"), owner=ProgressionV103Rules.GuestOwner(g,false,false,""), mapHash=ProgressionV103Rules.MapHash;
            check("Valid guest scope",()=>ProgressionV103Rules.HashValid(owner));check("Different guest isolation",()=>owner!=ProgressionV103Rules.GuestOwner("local-"+Guid.NewGuid().ToString("N"),false,false,""));
            check("Malformed guest blocked",()=>ProgressionV103Rules.GuestOwner("bad",false,false,"")=="");check("Cloud ready blocked",()=>ProgressionV103Rules.GuestOwner(g,true,false,"")=="");check("Busy blocked",()=>ProgressionV103Rules.GuestOwner(g,false,true,"")=="");check("Cloud UID blocked",()=>ProgressionV103Rules.GuestOwner(g,false,false,"uid")=="");
            check("Valid evaluator evidence",()=>ProgressionV103Rules.MayRecord(true,true,true,true,true,true,true,false,true));
            for(int i=0;i<9;i++){int k=i;check("Reject missing guard "+k,()=>{var a=new[]{true,true,true,true,true,true,true,false,true};a[k]=!a[k];return !ProgressionV103Rules.MayRecord(a[0],a[1],a[2],a[3],a[4],a[5],a[6],a[7],a[8]);});}
            check("Stale solve revision",()=>{var e=Sample(1);e.evaluatorRevision=1;return !ProgressionV103Rules.EvidenceValid(e);});check("Incomplete targets",()=>{var e=Sample(1);e.satisfiedCount=0;return !ProgressionV103Rules.EvidenceValid(e);});check("Out of range",()=>!ProgressionV103Rules.EvidenceValid(Sample(131)));
            check("Duplicate completion blocked",()=>{var l=new LedgerV103{owner=owner,mapping=mapHash};return ProgressionV103Rules.Add(l,Sample(1),owner,mapHash)&&!ProgressionV103Rules.Add(l,Sample(1),owner,mapHash)&&l.revision==1;});
            check("Wrong owner blocked",()=>!ProgressionV103Rules.Valid(new LedgerV103{owner=owner,mapping=mapHash},UniverseRules.Hash("other"),mapHash));
            check("Wrong map blocked",()=>!ProgressionV103Rules.Valid(new LedgerV103{owner=owner,mapping=mapHash},owner,UniverseRules.Hash("other")));
            check("Revision mismatch",()=>!ProgressionV103Rules.Valid(new LedgerV103{owner=owner,mapping=mapHash,revision=1},owner,mapHash));
            check("130 levels, 138 local candidates only",()=>{var l=new LedgerV103{owner=owner,mapping=mapHash};for(int i=1;i<=130;i++)if(!ProgressionV103Rules.Add(l,Sample(i),owner,mapHash))return false;return ProgressionV103Rules.Achievements(l).Length==138&&!Array.Exists(ProgressionV103Rules.Achievements(l),x=>x=="motherboard_master_120");});
            string tmp=Path.Combine(Path.GetTempPath(),"SparkV103Test_"+Guid.NewGuid().ToString("N"));
            try {
                check("Isolated store round trip",()=>{var s=new ProgressionV103Store(tmp,owner,mapHash);return s.Append(Sample(1))&&s.Load().revision==1&&!s.Append(Sample(1));});
                check("Isolated atomic second append",()=>{var s=new ProgressionV103Store(tmp,owner,mapHash);return s.Append(Sample(2))&&s.Load().revision==2;});
                check("Separate guest store",()=>new ProgressionV103Store(tmp,UniverseRules.Hash("other"),mapHash).Load().records.Count==0);
                check("Compact naming and full scope",()=>ProgressionV103Store.CompactFileName(owner,mapHash).Length==69 && ProgressionV103Store.CompactFileName(owner,mapHash)!=ProgressionV103Store.CompactFileName(UniverseRules.Hash("other"),mapHash));
                check("Long root first append and replacement",()=>{string dir=Path.Combine(tmp,"long");while(dir.Length<140)dir=Path.Combine(dir,"abcdefghij");var store=new ProgressionV103Store(dir,owner,mapHash);return store.Append(Sample(1))&&store.Append(Sample(2))&&store.Load().revision==2&&!store.Append(Sample(2));});
                check("Legacy primary preserved",()=>{string dir=Path.Combine(tmp,"legacy");var store=new ProgressionV103Store(dir,owner,mapHash);if(!store.Append(Sample(1)))return false;string compact=Path.Combine(dir,ProgressionV103Store.CompactFileName(owner,mapHash)),legacy=Path.Combine(dir,owner+"-"+mapHash+".json");File.Move(compact,legacy);return store.Load().revision==1&&store.Append(Sample(2))&&store.Load().revision==2&&File.Exists(legacy)&&!File.Exists(compact);});
                check("Dual primary rejected",()=>{string dir=Path.Combine(tmp,"dual");var store=new ProgressionV103Store(dir,owner,mapHash);store.Append(Sample(1));File.Copy(Path.Combine(dir,ProgressionV103Store.CompactFileName(owner,mapHash)),Path.Combine(dir,owner+"-"+mapHash+".json"));try{store.Load();return false;}catch(InvalidDataException){return true;}});
                check("Missing primary with backup rejected",()=>{string dir=Path.Combine(tmp,"recovery");var store=new ProgressionV103Store(dir,owner,mapHash);store.Append(Sample(1));store.Append(Sample(2));File.Delete(Path.Combine(dir,ProgressionV103Store.CompactFileName(owner,mapHash)));try{store.Append(Sample(3));return false;}catch(InvalidDataException){return true;}});
                check("Legacy backup without primary rejected",()=>{string dir=Path.Combine(tmp,"legacy-backup");Directory.CreateDirectory(dir);File.WriteAllText(Path.Combine(dir,owner+"-"+mapHash+".json.bak.old"),"review");try{new ProgressionV103Store(dir,owner,mapHash).Load();return false;}catch(InvalidDataException){return true;}});
                check("Corruption rejected",()=>{var f=Path.Combine(tmp,ProgressionV103Store.CompactFileName(owner,mapHash));File.WriteAllText(f,"{}");try{new ProgressionV103Store(tmp,owner,mapHash).Load();return false;}catch(InvalidDataException){return true;}});
            } finally {if(Directory.Exists(tmp))Directory.Delete(tmp,true);}
            var r=new TestReport{total=rows.Count,checks=rows.ToArray()};foreach(var c in rows)if(c.passed)r.passed++;status=r.passed+"/"+r.total+"\n"+Export("PolicyTests",r);
        }
    }
}
