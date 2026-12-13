using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using ProjectSpark.GlobalServices.Identity;
using ProjectSpark.GlobalServices.PlayerUniverse;
using ProjectSpark.GlobalServices.NativeProgressionV103;
using ProjectSpark.GlobalServices.CloudVaultV104;
namespace ProjectSpark.GlobalServices.GuardianV105 {
    public sealed class SparkGuardianV105Window:EditorWindow {
        [Serializable] sealed class Check { public string name; public bool passed; }
        [Serializable] sealed class Report {
            public string schema,generatedUtc,unity,package,status,authority="LOCAL_EVIDENCE_ONLY",production="BLOCKED",competitive="BLOCKED",commerce="BLOCKED",nativeUpload="BLOCKED",liveAttestation="NOT_VERIFIED";
            public int total,passed; public bool adapterDefine,legacyDefine,editorAdapter,buildPerformed,sdkInitialized,nativeSaveChanged,compilationFailed;
            public List<Check> checks=new List<Check>();
        }
        string status="Ready / no SDK initialization"; Vector2 scroll;
        GuardianLocalResult105 local;
        static string Reports=>Path.Combine(Path.GetDirectoryName(Application.dataPath),"Reports","SparkGlobalServices","GuardianV105");
        [MenuItem("Project Spark/Global Services/Guardian Security V10.5")]
        static void Open()=>GetWindow<SparkGuardianV105Window>("SPARK Guardian 10.5");
        static Type Find(string name){foreach(var a in AppDomain.CurrentDomain.GetAssemblies()){var t=a.GetType(name,false);if(t!=null)return t;}return null;}
        static bool Method(string type,string name){var t=Find(type);if(t==null)return false;foreach(var m in t.GetMethods(BindingFlags.Public|BindingFlags.Instance|BindingFlags.Static))if(m.Name==name)return true;return false;}
        static bool HasDefine(string name)=>Array.Exists(PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android).Split(';'),x=>x.Trim()==name);
        static Report New(string schema)=>new Report{schema=schema,generatedUtc=DateTime.UtcNow.ToString("o"),unity=Application.unityVersion,package=PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android),adapterDefine=HasDefine("SPARK_V105_ATTEST"),legacyDefine=HasDefine("SPARK_GUARDIAN_SDK"),editorAdapter=SparkGuardianV105.AdapterCompiled,compilationFailed=EditorUtility.scriptCompilationFailed};
        static void Add(Report r,string name,bool pass){r.checks.Add(new Check{name=name,passed=pass});r.total++;if(pass)r.passed++;}
        void Export(string prefix,object value){Directory.CreateDirectory(Reports);string path=Path.Combine(Reports,prefix+"_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,8)+".json");File.WriteAllText(path,JsonUtility.ToJson(value,true));status=path;Debug.Log("[Guardian V10.5] Evidence exported: "+Path.GetFileName(path));}
        void Audit(){var r=New("spark.guardian.audit.v105");
            Add(r,"Android target",EditorUserBuildSettings.activeBuildTarget==BuildTarget.Android);
            Add(r,"Expected staging package",r.package==GuardianV105Policy.StagingPackage);
            Add(r,"Firebase Auth",Find("Firebase.Auth.FirebaseAuth")!=null);
            Add(r,"Firebase App Check",Find("Firebase.AppCheck.FirebaseAppCheck")!=null);
            Add(r,"Play Integrity provider factory",Find("Firebase.AppCheck.PlayIntegrityProviderFactory")!=null);
            Add(r,"App Check setup API",Method("Firebase.AppCheck.FirebaseAppCheck","SetAppCheckProviderFactory"));
            Add(r,"App Check token API",Method("Firebase.AppCheck.FirebaseAppCheck","GetAppCheckTokenAsync"));
            Add(r,"Integrity V2",Find("Google.Play.Integrity.StandardIntegrityManagerV2")!=null);
            Add(r,"Integrity prepare API",Method("Google.Play.Integrity.StandardIntegrityManagerV2","PrepareIntegrityToken"));
            Add(r,"Integrity request type",Find("Google.Play.Integrity.StandardIntegrityTokenRequest")!=null);
            Add(r,"Reviewed campaign map",ProgressionV103Rules.HashValid(ProgressionV103Rules.MapHash));
            Add(r,"V10.4 archive API",Method(typeof(GuestArchive104).FullName,"Valid"));
            Add(r,"Both Guardian adapter defines disabled",!r.adapterDefine&&!r.legacyDefine);
            Add(r,"Editor adapter disabled",!r.editorAdapter);
            Add(r,"No compilation failure flag",!r.compilationFailed);
            r.status=r.total==r.passed?"EDITOR_GUARDIAN_EVIDENCE_ONLY":"REVIEW_REQUIRED";Export("GuardianAudit",r);
        }
        static CompletionV103 Entry(int n=2)=>new CompletionV103{catalogLevel=n,nativeIndex=n-1,stableId=ProgressionV103Rules.ExpectedId(n),attemptId=Guid.NewGuid().ToString("N"),topology=4,solveRevision=7,evaluatorRevision=7,targetCount=1,satisfiedCount=1};
        static LedgerV103 Ledger(string owner)=>new LedgerV103{owner=owner,mapping=ProgressionV103Rules.MapHash};
        void Tests(){var r=New("spark.guardian.tests.v105");r.authority="ISOLATED_POLICY_ONLY";
            const string project="project-spark-v13-staging", uri="https://guardian.example.com";
            bool Gate(bool enabled=true,bool android=true,bool staging=true,string package=GuardianV105Policy.StagingPackage,string p=project,string production="project-spark-e2eec",string uid="user",string endpoint=uri,long number=1)=>GuardianV105Policy.Gate(enabled,android,staging,package,p,production,uid,endpoint,number);
            Add(r,"Staging policy",Gate());Add(r,"Approval required",!Gate(enabled:false));Add(r,"Android development required",!Gate(android:false));Add(r,"Production blocked",!Gate(staging:false));Add(r,"Package mismatch",!Gate(package:"wrong"));Add(r,"Missing staging project",!Gate(p:""));Add(r,"Production project separation",!Gate(production:project));Add(r,"Production project declaration",!Gate(production:""));Add(r,"Account required",!Gate(uid:""));Add(r,"HTTPS required",!Gate(endpoint:"http://guardian.example.com"));Add(r,"Loopback rejected",!Gate(endpoint:"https://localhost"));Add(r,"Userinfo rejected",!Gate(endpoint:"https://u@guardian.example.com"));Add(r,"Path rejected",!Gate(endpoint:uri+"/v105"));Add(r,"Cloud project number required",!Gate(number:0));
            string digest=new string('A',43);Add(r,"Valid challenge",GuardianV105Policy.ValidChallenge(digest,digest,2000,1000));Add(r,"Expired challenge",!GuardianV105Policy.ValidChallenge(digest,digest,1000,1000));Add(r,"Malformed challenge",!GuardianV105Policy.ValidChallenge("bad",digest,2000,1000));Add(r,"Excessive challenge lifetime",!GuardianV105Policy.ValidChallenge(digest,digest,999999,1000));
            Add(r,"Production app rejected in staging",!Gate(package:"com.sarabix.spark"));
            Add(r,"Unregistered Firebase project rejected",!Gate(p:"spark-other-staging"));
            Add(r,"Sensitive actions always denied",!GuardianV105Policy.CompetitiveAllowed&&!GuardianV105Policy.CommerceAllowed&&!GuardianV105Policy.NativeUploadAllowed&&!GuardianV105Policy.CloudRestoreAllowed&&!GuardianV105Policy.RewardAllowed);Add(r,"Offline learning allowed",GuardianV105Policy.OfflineLearningAllowed);
            string owner=UniverseRules.Hash("synthetic-owner"),other=UniverseRules.Hash("other-owner");var ledger=Ledger(owner);var row=Entry();
            Add(r,"Valid evidence append",ProgressionV103Rules.Add(ledger,row,owner,ledger.mapping));Add(r,"Replay rejected",!ProgressionV103Rules.Add(ledger,row,owner,ledger.mapping));Add(r,"Repeated level rejected",!ProgressionV103Rules.Add(ledger,Entry(),owner,ledger.mapping));Add(r,"Wrong owner rejected",!ProgressionV103Rules.Valid(ledger,other,ledger.mapping));
            var stale=Entry(3);stale.evaluatorRevision--;Add(r,"Stale electrical evaluation rejected",!ProgressionV103Rules.EvidenceValid(stale));var incomplete=Entry(3);incomplete.satisfiedCount=0;Add(r,"Incomplete objective rejected",!ProgressionV103Rules.EvidenceValid(incomplete));var wrong=Entry(3);wrong.stableId="LEVEL_02";Add(r,"Wrong level mapping rejected",!ProgressionV103Rules.EvidenceValid(wrong));
            var draft=GuestArchive104.FromLedger(ledger,owner);Add(r,"Ledger and archive match",GuardianV105Local.ArchiveMatches(draft,ledger,owner));Add(r,"Foreign archive rejected",!GuardianV105Local.ArchiveMatches(draft,ledger,other));Add(r,"Archive tamper rejected",!GuardianV105Local.ArchiveMatches(new GuestDraft104{ownerHash=owner,mapping=ledger.mapping,levels=new[]{2},ledgerPayload=draft.ledgerPayload+"x",ledgerHash=draft.ledgerHash},ledger,owner));
            ProgressionV103Rules.Add(ledger,Entry(3),owner,ledger.mapping);Add(r,"Outdated archive rejected",!GuardianV105Local.ArchiveMatches(draft,ledger,owner));Add(r,"Updated archive valid",GuardianV105Local.ArchiveMatches(GuestArchive104.FromLedger(ledger,owner),ledger,owner));
            r.status=r.passed==r.total?"ISOLATED_PASS":"FAILED";Export("PolicyTests",r);
        }
        void GateTest(){var r=New("spark.guardian.gate.v105");r.authority="EDITOR_GATE_ONLY";Add(r,"Adapter unavailable in Editor",!SparkGuardianV105.AdapterCompiled);Add(r,"Competitive blocked",!GuardianV105Policy.CompetitiveAllowed);Add(r,"Commerce blocked",!GuardianV105Policy.CommerceAllowed);Add(r,"Native upload blocked",!GuardianV105Policy.NativeUploadAllowed);Add(r,"Cloud restore blocked",!GuardianV105Policy.CloudRestoreAllowed);Add(r,"Rewards blocked",!GuardianV105Policy.RewardAllowed);Add(r,"Offline learning allowed",GuardianV105Policy.OfflineLearningAllowed);r.status=r.passed==r.total?"EDITOR_GATE_PASS":"FAILED";Export("GateEvidence",r);}
        void OnGUI(){scroll=EditorGUILayout.BeginScrollView(scroll);var title=new GUIStyle(EditorStyles.boldLabel){fontSize=17};title.normal.textColor=new Color(.4f,.87f,1f);GUILayout.Label("SPARK ABSOLUTE // GUARDIAN",title);EditorGUILayout.HelpBox("Read-only local checks. No SDK startup, network, gameplay credit, migration, player builds or production grants.",MessageType.Info);
            GUILayout.Label("CERTIFICATION",EditorStyles.boldLabel);if(GUILayout.Button("Scan SDK + security environment"))Audit();if(GUILayout.Button("Run policy + evidence tests"))Tests();if(GUILayout.Button("Verify Editor security gates + export"))GateTest();
            GUILayout.Space(8);GUILayout.Label("NATIVE PROGRESSION / VAULT",EditorStyles.boldLabel);EditorGUILayout.LabelField("Identity present",SparkIdentityManager.Instance?"YES":"NO");using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying)){if(GUILayout.Button("Initialize existing offline identity (explicit)")){SparkIdentityManager.GetOrCreate();status="Existing offline identity retrieved; no cloud initialization.";}if(GUILayout.Button("Inspect local ledger + Vault archive")){local=GuardianV105Local.Inspect();Export("LocalEvidence",local);}}
            if(local!=null){EditorGUILayout.LabelField("Local result",local.status);EditorGUILayout.LabelField("Native ledger records",local.records.ToString());EditorGUILayout.LabelField("Archive match",local.archiveMatches.ToString());}
            GUILayout.Space(8);EditorGUILayout.LabelField("Production / Commerce / Competitive","BLOCKED");EditorGUILayout.LabelField("Android attestation","NOT VERIFIED");EditorGUILayout.HelpBox(status,MessageType.None);if(GUILayout.Button("Open reports")){Directory.CreateDirectory(Reports);EditorUtility.RevealInFinder(Reports);}EditorGUILayout.EndScrollView();}
    }
}
