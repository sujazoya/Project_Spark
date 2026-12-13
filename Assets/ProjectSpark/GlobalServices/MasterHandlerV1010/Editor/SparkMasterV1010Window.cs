#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using ProjectSpark.GlobalServices.RemoteConfigV109;
using ProjectSpark.GlobalServices.RemoteConfigV1091;
using ProjectSpark.GlobalServices.HealthV1081;
namespace ProjectSpark.GlobalServices.MasterHandlerV1010
{
    public sealed class SparkMasterV1010Window : EditorWindow
    {
        const string MenuRoot="Project Spark/Global Services/";
        static string Root=>Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        static string Reports=>Path.Combine(Root,"Reports/SparkGlobalServices");
        static string Output=>Path.Combine(Reports,"MasterHandlerV1010");
        static readonly string[] Menus={"Absolute Master Integrator V10","Final SDK Commander V10.1.9","Native Identity V10.2","Native Progression V10.3","Cloud Vault V10.4","Guardian Security V10.5","Native Commerce V10.6","Advertising and Consent V10.7","Health and Telemetry V10.8.1","Remote Configuration V10.9","Remote Configuration V10.9.1","Control Center"};
        static readonly MasterEvidenceSpec[] Specs={
            new MasterEvidenceSpec("Identity policy","NativeIdentityV102","PolicyTests","spark.identity.tests.v102","","POLICY_ONLY",0,false),
            new MasterEvidenceSpec("Progression policy","NativeProgressionV103","PolicyTests","spark.progression.tests.v103","","ISOLATED_POLICY_AND_STORE_ONLY"),
            new MasterEvidenceSpec("Vault policy","CloudVaultV104","PolicyTests","spark.vault.tests.v104","","ISOLATED_POLICY_AND_STORE_ONLY"),
            new MasterEvidenceSpec("Guardian policy","GuardianV105","PolicyTests","spark.guardian.tests.v105","","ISOLATED_POLICY_ONLY"),
            new MasterEvidenceSpec("Commerce policy","CommerceV106","PolicyTests","spark.commerce.tests.v106","","ISOLATED_SYNTHETIC_ONLY"),
            new MasterEvidenceSpec("Advertising policy","AdvertisingV107","PolicyTests","spark.ads.tests.v107","","ISOLATED_SYNTHETIC_ONLY"),
            new MasterEvidenceSpec("Health environment","HealthV108","HealthAudit","spark.health.cert.v108","HealthAudit","EDITOR_API_PRESENCE_ONLY",12),
            new MasterEvidenceSpec("Health policy","HealthV108","PolicyTests","spark.health.cert.v108","PolicyTests","ISOLATED_SYNTHETIC_ONLY",26),
            new MasterEvidenceSpec("Native health policy","HealthV1081","PolicyTests","spark.health.tests.v1081","","ISOLATED_SYNTHETIC_ONLY",15),
            new MasterEvidenceSpec("Remote environment","RemoteConfigV109","RemoteAudit","spark.remote.cert.v109","RemoteAudit","EDITOR_LOCAL_ONLY",9),
            new MasterEvidenceSpec("Remote policy","RemoteConfigV109","PolicyTests","spark.remote.cert.v109","PolicyTests","EDITOR_LOCAL_ONLY",28),
            new MasterEvidenceSpec("RSA regression","RemoteConfigV1091","PolicyTests","spark.remote.tests.v1091","","ISOLATED_SYNTHETIC_ONLY",20),
            new MasterEvidenceSpec("Revision ledger","RemoteConfigV1093","LedgerTests","spark.remote.ledger.tests.v1093","","ISOLATED_SYNTHETIC_ONLY",12)
        };
        [Serializable] sealed class ServiceRow{public string id,observedState,provider;public bool mockAllowed;public string[] dependencies;}
        [Serializable] sealed class Snapshot
        {
            public string schema="spark.master.local.v1010",authority="EDITOR_READ_ONLY",production="BLOCKED",remoteAdministration="NOT_IMPLEMENTED",generatedUtc,unity,package,cacheStatus,ledgerStatus;
            public bool playing,managerAvailable,managerRunning,guardianGatesClosed,healthAvailable,healthMapValidated,healthManagerBound,healthServiceBound,compilationFailed;
            public int activeRevision,cacheHigh,persistentHigh,frameCount,observerFaults,verifiedCompletions,serviceChanges;
            public float fps;public ServiceRow[] services;public MasterEvidenceRow[] evidence;
        }
        [Serializable] sealed class TestReport{public string schema="spark.master.tests.v1010",authority="ISOLATED_SYNTHETIC_ONLY",production="BLOCKED",generatedUtc,status;public int total,passed;public MasterCheck[] checks;}
        Snapshot current;MasterEvidenceRow[] evidence=Array.Empty<MasterEvidenceRow>();bool auto;double next;Vector2 scroll;string message="Ready. Read-only; no providers initialized.";int tab;
        [MenuItem(MenuRoot+"Absolute Master Handler V10.10")]
        static void Open()=>GetWindow<SparkMasterV1010Window>("Spark Master V10.10");
        void OnEnable(){EditorApplication.update+=Tick;RefreshEvidence();Refresh();}
        void OnDisable(){EditorApplication.update-=Tick;}
        void Tick(){if(auto&&EditorApplication.timeSinceStartup>=next){Refresh();Repaint();}}
        void RefreshEvidence(){var list=new List<MasterEvidenceRow>();foreach(var spec in Specs)list.Add(MasterV1010Rules.ReadLatest(Reports,spec));evidence=list.ToArray();}
        void Refresh()
        {
            next=EditorApplication.timeSinceStartup+2;
            try{
                var s=new Snapshot{generatedUtc=DateTime.UtcNow.ToString("O"),unity=Application.unityVersion,package=PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android),playing=EditorApplication.isPlaying,compilationFailed=EditorUtility.scriptCompilationFailed,guardianGatesClosed=RemoteV1091Signed.GatesClosed,evidence=evidence};
                var manager=EditorApplication.isPlaying?SparkGlobalServicesManager.Instance:null;s.managerAvailable=manager!=null;s.managerRunning=s.managerAvailable&&manager.IsRunning;
                var rows=new List<ServiceRow>();foreach(var d in SparkServiceCatalog.All){var deps=new string[d.Dependencies.Length];for(int i=0;i<deps.Length;i++)deps[i]=d.Dependencies[i].ToString();rows.Add(new ServiceRow{id=d.Id.ToString(),provider=d.Provider,mockAllowed=d.MockAllowed,dependencies=deps,observedState=MasterV1010Rules.StateLabel(s.managerAvailable,s.managerAvailable?manager.State(d.Id):ServiceState.Disabled)});}s.services=rows.ToArray();
                var config=RemoteV109Store.Load(Path.Combine(Root,"Library/SparkRemoteV109/active.json"),out s.cacheStatus);s.activeRevision=config.Active.Revision;s.cacheHigh=config.HighWater;
                RemoteV1093Ledger.Read(Path.Combine(Reports,"RemoteConfigV1093/SignedRevisionLedger.txt"),out s.persistentHigh,out s.ledgerStatus);
                var observer=EditorApplication.isPlaying?SparkHealthV1081Observer.Active:null;s.healthAvailable=observer!=null;
                if(s.healthAvailable){var h=observer.Capture();s.healthMapValidated=h.mapValidated;s.healthManagerBound=h.managerBound;s.healthServiceBound=h.serviceBound;s.frameCount=h.frames.count;s.fps=h.frames.fps;s.observerFaults=h.observerFaults;s.verifiedCompletions=h.verifiedCompletions;s.serviceChanges=h.serviceChanges;}
                current=s;
            }catch(Exception e){current=null;message="Refresh failed: "+e.GetType().Name;}
        }
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            var heading=new GUIStyle(EditorStyles.boldLabel){fontSize=19};heading.normal.textColor=new Color(.35f,.8f,.9f);
            GUILayout.Label("SPARK // ABSOLUTE MASTER HANDLER V10.10",heading);
            EditorGUILayout.HelpBox("Editor operations console. Observations only; no provider starts, remote administration, player changes or build actions. Local reports are not trusted authorization.",MessageType.Info);
            using(new EditorGUILayout.HorizontalScope()){auto=EditorGUILayout.ToggleLeft("Auto-refresh live snapshot (2s)",auto);if(GUILayout.Button("Refresh now")){RefreshEvidence();Refresh();}}
            tab=GUILayout.Toolbar(tab,new[]{"Overview","24 Services","Evidence","Module tools"});
            if(current!=null){var s=current;
                if(!s.guardianGatesClosed)EditorGUILayout.HelpBox("Existing gate audit did not pass. No actions authorized.",MessageType.Error);
                if(tab==0){EditorGUILayout.LabelField("Environment",s.unity+" / "+s.package);EditorGUILayout.LabelField("Editor",s.playing?"PLAY MODE":"EDIT MODE");EditorGUILayout.LabelField("Service manager",s.managerAvailable?(s.managerRunning?"RUNNING (sandbox)":"STOPPED"):"UNAVAILABLE");EditorGUILayout.LabelField("Guardian gates closed",s.guardianGatesClosed.ToString());EditorGUILayout.LabelField("Cache / active / high",s.cacheStatus+" / "+s.activeRevision+" / "+s.cacheHigh);EditorGUILayout.LabelField("Signed ledger / high",s.ledgerStatus+" / "+s.persistentHigh);EditorGUILayout.LabelField("Health observer",s.healthAvailable?"AVAILABLE":"UNAVAILABLE");if(s.healthAvailable){EditorGUILayout.LabelField("Frames / FPS",s.frameCount+" / "+(s.frameCount>0?s.fps.ToString("F2"):"N/A"));EditorGUILayout.LabelField("Verified completions / faults",s.verifiedCompletions+" / "+s.observerFaults);EditorGUILayout.LabelField("Service events",s.serviceChanges.ToString());}EditorGUILayout.LabelField("Production authority","NONE");}
                if(tab==1)foreach(var row in s.services){using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox)){EditorGUILayout.LabelField(row.id,row.observedState);EditorGUILayout.LabelField(row.provider,EditorStyles.miniLabel);EditorGUILayout.LabelField("Dependencies: "+(row.dependencies.Length==0?"None":string.Join(", ",row.dependencies)),EditorStyles.wordWrappedMiniLabel);}}
                if(tab==2){EditorGUILayout.HelpBox("Latest timestamp-named local policy report per contract. Missing, failed or malformed reports are never silently replaced by older passing reports. These are reported results, not independent certification.",MessageType.None);foreach(var row in s.evidence){using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox)){EditorGUILayout.LabelField(row.module,row.status);EditorGUILayout.LabelField(row.passed+" / "+row.total+"   "+(row.file??"No report"),EditorStyles.wordWrappedMiniLabel);}}}
            }
            if(tab==3)foreach(string menu in Menus)if(GUILayout.Button(menu)){bool ok=EditorApplication.ExecuteMenuItem(MenuRoot+menu);message=ok?"Opened "+menu:"Menu unavailable: "+menu;}
            GUILayout.Space(8);
            if(GUILayout.Button("Run isolated Master Handler tests"))Tests();
            if(GUILayout.Button("Export Master Handler evidence")){RefreshEvidence();Refresh();if(current!=null)Write("MasterEvidence",JsonUtility.ToJson(current,true));}
            if(GUILayout.Button("Open Master Handler reports")){Directory.CreateDirectory(Output);EditorUtility.RevealInFinder(Output);}
            EditorGUILayout.HelpBox(message,MessageType.None);EditorGUILayout.EndScrollView();
        }
        void Write(string kind,string json){try{Directory.CreateDirectory(Output);string path=Path.Combine(Output,kind+"_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,8)+".json");File.WriteAllText(path,json,new UTF8Encoding(false));message="Exported "+kind;}catch(Exception e){message="Export failed: "+e.GetType().Name;}}
        void Tests(){var tests=new List<MasterCheck>();void Check(string name,Func<bool> test){bool ok=false;try{ok=test();}catch(Exception){}tests.Add(new MasterCheck{name=name,passed=ok});}
            var spec=new MasterEvidenceSpec("Synthetic","isolated","PolicyTests","test.schema","PolicyTests","TEST",2);
            MasterTestDocument Doc()=>new MasterTestDocument{schema="test.schema",kind="PolicyTests",authority="TEST",production="BLOCKED",status="PASS",total=2,passed=2,checks=new[]{new MasterCheck{name="First",passed=true},new MasterCheck{name="Second",passed=true}}};
            Check("Valid local report",()=>MasterV1010Rules.Evaluate(Doc(),spec)=="REPORTED_LOCAL_PASS");
            Check("Wrong schema denied",()=>{var d=Doc();d.schema="other";return MasterV1010Rules.Evaluate(d,spec)=="INVALID_CONTRACT";});
            Check("Wrong kind denied",()=>{var d=Doc();d.kind="other";return MasterV1010Rules.Evaluate(d,spec)=="INVALID_CONTRACT";});
            Check("Wrong authority denied",()=>{var d=Doc();d.authority="LIVE";return MasterV1010Rules.Evaluate(d,spec)=="INVALID_CONTRACT";});
            Check("Open production denied",()=>{var d=Doc();d.production="READY";return MasterV1010Rules.Evaluate(d,spec)=="INVALID_CONTRACT";});
            Check("Fabricated totals denied",()=>{var d=Doc();d.total=3;return MasterV1010Rules.Evaluate(d,spec)=="INVALID_COUNTS";});
            Check("Missing checks denied",()=>{var d=Doc();d.checks=null;return MasterV1010Rules.Evaluate(d,spec)=="INVALID_COUNTS";});
            Check("Duplicate check denied",()=>{var d=Doc();d.checks[1].name="First";return MasterV1010Rules.Evaluate(d,spec)=="INVALID_CHECKS";});
            Check("False pass count denied",()=>{var d=Doc();d.checks[0].passed=false;return MasterV1010Rules.Evaluate(d,spec)=="INVALID_COUNTS";});
            Check("Reported failure retained",()=>{var d=Doc();d.passed=1;d.checks[0].passed=false;return MasterV1010Rules.Evaluate(d,spec)=="REPORTED_FAIL";});
            Check("Failure status retained",()=>{var d=Doc();d.status="FAIL";return MasterV1010Rules.Evaluate(d,spec)=="REPORTED_FAIL";});
            Check("Absent manager is not disabled",()=>MasterV1010Rules.StateLabel(false,ServiceState.Disabled)=="UNAVAILABLE");
            Check("Mock is not live ready",()=>MasterV1010Rules.StateLabel(true,ServiceState.MockReady)=="MOCK_ONLY");
            Check("Ready does not confer authority",()=>MasterV1010Rules.StateLabel(true,ServiceState.Ready)=="READY_UNVERIFIED");
            Check("Catalog 24 unique service IDs",()=>{var ids=new HashSet<ServiceId>();foreach(var d in SparkServiceCatalog.All)ids.Add(d.Id);return ids.Count==24&&SparkServiceCatalog.All.Count==24;});
            Check("Guardian gates closed",()=>RemoteV1091Signed.GatesClosed);
            string dir=Path.Combine(Path.GetTempPath(),"SparkMasterV1010_"+Guid.NewGuid().ToString("N"));
            try{Directory.CreateDirectory(Path.Combine(dir,"isolated"));string folder=Path.Combine(dir,"isolated");
                Check("Missing report distinct",()=>MasterV1010Rules.ReadLatest(dir,spec).status=="MISSING");
                Check("Local report read and digest",()=>{File.WriteAllText(Path.Combine(folder,"PolicyTests_001.json"),JsonUtility.ToJson(Doc()));var r=MasterV1010Rules.ReadLatest(dir,spec);return r.status=="REPORTED_LOCAL_PASS"&&r.sha256.Length==64;});
                Check("Newest failed report not hidden",()=>{var d=Doc();d.status="FAIL";File.WriteAllText(Path.Combine(folder,"PolicyTests_002.json"),JsonUtility.ToJson(d));return MasterV1010Rules.ReadLatest(dir,spec).status=="REPORTED_FAIL";});
                Check("Oversized newest report denied",()=>{File.WriteAllText(Path.Combine(folder,"PolicyTests_003.json"),new string('x',MasterV1010Rules.MaxReportBytes+1));return MasterV1010Rules.ReadLatest(dir,spec).status=="SIZE_DENIED";});
            }finally{try{if(Directory.Exists(dir))Directory.Delete(dir,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
            int pass=0;foreach(var c in tests)if(c.passed)pass++;Write("MasterTests",JsonUtility.ToJson(new TestReport{generatedUtc=DateTime.UtcNow.ToString("O"),status=pass==tests.Count?"PASS":"FAIL",total=tests.Count,passed=pass,checks=tests.ToArray()},true));message+=" — "+pass+"/"+tests.Count;
        }
    }
}
#endif
