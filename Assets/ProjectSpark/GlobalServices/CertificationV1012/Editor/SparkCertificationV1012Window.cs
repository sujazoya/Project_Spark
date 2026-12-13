#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using ProjectSpark.GlobalServices.MasterHandlerV1010;
using ProjectSpark.GlobalServices.SheetsV1011;
using ProjectSpark.GlobalServices.RemoteConfigV1091;
namespace ProjectSpark.GlobalServices.CertificationV1012 {
    public sealed class SparkCertificationV1012Window : EditorWindow {
        sealed class Source { public readonly string Path,Hash; public Source(string p,string h){Path=p;Hash=h;} }
        static readonly Source[] Sources={
            new Source(@"Assets\ProjectSpark\GlobalServices\HealthV108\Editor\SparkHealthV108Window.cs","a10e58026e5194d496fd6e0de64d0e365ab053a44ddfa415c6b99110e8491b01"),
            new Source(@"Assets\ProjectSpark\GlobalServices\HealthV108\Runtime\HealthV108Core.cs","953b19fc74f60b66a884908f796becdebd7f318b022eaa2803cc1222c7bf7c5a"),
            new Source(@"Assets\ProjectSpark\GlobalServices\HealthV108\Runtime\SparkHealthV108Monitor.cs","ed5b5c4080c875492b12ca81dec24c73a7c38446f71758f190c8ad41fe712180"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Levels\LevelGamePlayManager.cs","2ac0ed01bf30e6a14a480409a4848953d60aa866c5343b8b2cf19e9a6b53181c"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Gameplay\SparkLevelEvaluator.cs","6a571d82c61209a7d72c0d55cbebd6a2cb98e58f643160029381076c87ef8f01"),
            new Source(@"Assets\My_Assets\_Project_Spark\Scripts\ProjectSpark\Levels\SparkLevelProgression.cs","2cd01033f35a6cadd307feda061d6f9ed66da59889a3eb58e612f284009b915d"),
            new Source(@"Assets\ProjectSpark\GlobalServices\NativeProgression\Runtime\SparkNativeCampaignMap.cs","9c01de828669bca83bf406e6aa2e854445306428febb262d61a78e4a92aa5454"),
            new Source(@"Assets\ProjectSpark\GlobalServices\NativeProgressionV103\Runtime\SparkProgressionV103Observer.cs","2f68524d9778032f1ba2e1c0044baeac8d1d04b4997ac054098eedfb8e5465d6"),
            new Source(@"Assets\ProjectSpark\GlobalServices\NativeProgressionV103\Runtime\SparkProgressionV103Ledger.cs","f6f21b448913b7e14566db4b53576efcc9da8c317a1702f3d8a4929ac64314d8"),
            new Source(@"Assets\ProjectSpark\SparkV5\Pro\Integration\Nexus\SparkNexusPanel.cs","7f440d87acb8f84f07988be3d07a9aa05bd53a0e48e4c3c2f49431bbff84fac2"),
            new Source(@"Assets\ProjectSpark\SparkV5\Pro\Integration\Nexus\SparkNexusWorkflow.cs","75aa2cf8301ef35d5e1461659b43c7206555ead5ec2774321d82812798b79e10"),
            new Source(@"Assets\ProjectSpark\GlobalServices\Runtime\SparkGlobalServicesManager.cs","86fec8bb8e03eac7fd4653252e5536c3439d314e68e383a01bc55559d60a4e34"),
            new Source(@"Assets\ProjectSpark\GlobalServices\Runtime\SparkServiceCatalog.cs","c00877fabe0200c0a1e1f144d3aface9e4d24fcbfb68af25dafdfdebf4e06ad9"),
            new Source(@"Assets\ProjectSpark\GlobalServices\AdvertisingV107\Runtime\AdvertisingV107Core.cs","d80585652558727c5c87e82908b2b3df2afd8f5ed92a54370fc663f487693c8f"),
            new Source(@"Assets\ProjectSpark\GlobalServices\AdvertisingV107\Runtime\SparkAdsV107Probe.cs","9bf0ff6591e24546b822e9fd6996ee8887117dd9406c5987310576fdf7e4ecf4"),
            new Source(@"Assets\ProjectSpark\GlobalServices\AdvertisingV107\Editor\SparkAdvertisingV107Window.cs","43779672e16cced92bbde13683e0c37e28b7e290e73b6e30662df916f7a604d6"),
            new Source(@"Assets\ProjectSpark\GlobalServices\HealthV1081\Editor\SparkHealthV1081Window.cs","6603abe17a7d190e3bd7e50e9b1ff9cf9bbf0724e00bec0e4201ade8a0c34966"),
            new Source(@"Assets\ProjectSpark\GlobalServices\HealthV1081\Runtime\HealthV1081Core.cs","43b22a06ecc86c98d39f2f7c8fe14c40367d08b8daefec49e23a6ec5eaf1b4b1"),
            new Source(@"Assets\ProjectSpark\GlobalServices\HealthV1081\Runtime\SparkHealthV1081Observer.cs","48909458eb01a3035410fbf729426bdfe7ef1b9908aaf53a3d47bf94c0e00ea4"),
            new Source(@"Assets\ProjectSpark\GlobalServices\GuardianV105\Runtime\GuardianV105Policy.cs","553450c7a91b1b4c6e4613399190a7e102cfe52d40b55248f0ab8174f184e2f6"),
            new Source(@"Assets\ProjectSpark\GlobalServices\Runtime\SparkGlobalServicesSettings.cs","32e4ef93d849a8eae261a26a8103f4cfeb99283c10deeef08e1c343faf002e10"),
            new Source(@"Assets\ProjectSpark\GlobalServices\RemoteConfigV109\Editor\SparkRemoteV109Window.cs","f50b2a62c3eec5bee6ec98abed0bf04a9ef08f6fdd6f5d225709c8df4b7971ae"),
            new Source(@"Assets\ProjectSpark\GlobalServices\RemoteConfigV109\Runtime\RemoteV109Core.cs","f87a6102624adee5210907b7bbd444b38a8eb706e4b83a3a82d7dffce967cb57"),
            new Source(@"Assets\ProjectSpark\GlobalServices\RemoteConfigV109\Runtime\RemoteV109Store.cs","1cb00c56b9e0e83aa9445568c3a7d92ade4672dc56afea559e6567498eed7c3f"),
            new Source(@"Assets\ProjectSpark\GlobalServices\RemoteConfigV1091\Editor\RemoteV1091Signed.cs","e5ecad140461a05826537c11dc801ab3f4267d10ffd983d3caba534f98e526a0"),
            new Source(@"Assets\ProjectSpark\GlobalServices\RemoteConfigV1091\Editor\SparkRemoteV1091Window.cs","f30e4b2731ec9e656c032cace16639f967bec008c1c33656a0d09cf2dd472ab1"),
            new Source(@"Assets\ProjectSpark\GlobalServices\MasterHandlerV1010\Editor\MasterV1010Rules.cs","d8fa6704d87514b48051d083e92dcafb2fd09266410c3acef2c03e502c6f085c"),
            new Source(@"Assets\ProjectSpark\GlobalServices\MasterHandlerV1010\Editor\SparkMasterV1010Window.cs","b7be59143bad76aa174c914e9a8292f9ce02d17f212d14963fc76642399fdad3"),
            new Source(@"Assets\ProjectSpark\GlobalServices\SheetsV1011\Editor\SheetsV1011Core.cs","cb94a83921322a494e485a5d30e4ebb6205ea8b64f8503d91453143dafe8ae34"),
            new Source(@"Assets\ProjectSpark\GlobalServices\SheetsV1011\Editor\SparkSheetsV1011Window.cs","76b88a4f4c164967b8b7b47a38c038714f047dd6079441ad97bda2b74d19f0d4"),
        };
        static readonly MasterEvidenceSpec[] Specs={
new MasterEvidenceSpec("Identity policy","NativeIdentityV102","PolicyTests","spark.identity.tests.v102","","POLICY_ONLY",24,false),
            new MasterEvidenceSpec("Progression policy","NativeProgressionV103","PolicyTests","spark.progression.tests.v103","","ISOLATED_POLICY_AND_STORE_ONLY",34),
            new MasterEvidenceSpec("Vault policy","CloudVaultV104","PolicyTests","spark.vault.tests.v104","","ISOLATED_POLICY_AND_STORE_ONLY",45),
            new MasterEvidenceSpec("Guardian policy","GuardianV105","PolicyTests","spark.guardian.tests.v105","","ISOLATED_POLICY_ONLY",32),
            new MasterEvidenceSpec("Commerce policy","CommerceV106","PolicyTests","spark.commerce.tests.v106","","ISOLATED_SYNTHETIC_ONLY",33),
            new MasterEvidenceSpec("Advertising policy","AdvertisingV107","PolicyTests","spark.ads.tests.v107","","ISOLATED_SYNTHETIC_ONLY",43),
            new MasterEvidenceSpec("Health environment","HealthV108","HealthAudit","spark.health.cert.v108","HealthAudit","EDITOR_API_PRESENCE_ONLY",12),
            new MasterEvidenceSpec("Health policy","HealthV108","PolicyTests","spark.health.cert.v108","PolicyTests","ISOLATED_SYNTHETIC_ONLY",26),
            new MasterEvidenceSpec("Native health policy","HealthV1081","PolicyTests","spark.health.tests.v1081","","ISOLATED_SYNTHETIC_ONLY",15),
            new MasterEvidenceSpec("Remote environment","RemoteConfigV109","RemoteAudit","spark.remote.cert.v109","RemoteAudit","EDITOR_LOCAL_ONLY",9),
            new MasterEvidenceSpec("Remote policy","RemoteConfigV109","PolicyTests","spark.remote.cert.v109","PolicyTests","EDITOR_LOCAL_ONLY",28),
            new MasterEvidenceSpec("RSA regression","RemoteConfigV1091","PolicyTests","spark.remote.tests.v1091","","ISOLATED_SYNTHETIC_ONLY",20),
            new MasterEvidenceSpec("Revision ledger","RemoteConfigV1093","LedgerTests","spark.remote.ledger.tests.v1093","","ISOLATED_SYNTHETIC_ONLY",12),
            new MasterEvidenceSpec("Master Handler policy","MasterHandlerV1010","MasterTests","spark.master.tests.v1010","","ISOLATED_SYNTHETIC_ONLY",20),
            new MasterEvidenceSpec("Sheets export policy","SheetsV1011","SheetsTests","spark.sheets.tests.v1011","","ISOLATED_SYNTHETIC_ONLY",21)
        };
        [Serializable] sealed class Check { public string name,status,detail; }
        [Serializable] sealed class QueueRecord {public string schema,authority,production,transport,generatedUtc,batchId,status,csvSha256;public int rows;}
        [Serializable] sealed class Report {
            public string schema="spark.final.local.v1012",authority="EDITOR_READ_ONLY_LOCAL_EVIDENCE",production="BLOCKED",release="NOT_CERTIFIED",generatedUtc,status;
            public int sourceTotal,sourceMatched,policyCategories,policyPassedCategories,reportedChecks,reportedPassed,localChecks,localPassed;
            public Check[] checks;public MasterEvidenceRow[] policies; public string[] releaseBlockers;
            public string gameplayFile,serviceFile,queueBatch,queueSha256,queueSnapshotFile,queueCreatedFile,queueDuplicateFile;
        }
        [Serializable] sealed class TestCheck { public string name;public bool passed; }
        [Serializable] sealed class TestReport {public string schema="spark.final.tests.v1012",authority="ISOLATED_SYNTHETIC_ONLY",production="BLOCKED",generatedUtc,status;public int total,passed;public TestCheck[] checks;}
        static readonly string[] Blockers={"Live identity, cloud save, Play Games, integrity and commerce providers not end-to-end certified","Consent-controlled live ads, analytics and crash delivery not certified","Firebase Remote Config fetching and trusted signing key provisioning not certified","Live signed activation and hostile-storage rollback resistance not certified","Authenticated remote administration not implemented","Actual authorized Google Sheets import and automated synchronization not certified","Native health reset/failure coverage, completion rejection diagnostics and CPU/thermal monitoring remain open","Previous Unity Console error requires inspection; full runtime log review not performed","Android player build, device tests, performance and release certification not performed"};
        static string Root=>Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        static string Reports=>Path.Combine(Root,"Reports/SparkGlobalServices");
        static string Output=>Path.Combine(Reports,"CertificationV1012");
        static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
        const int Limit=262144,MaxFiles=1000;
        Report current;Vector2 scroll;string message="Ready. Audit in Edit Mode; never activates providers or builds.";
        [MenuItem("Project Spark/Global Services/Final Certification V10.12")]
        static void Open()=>GetWindow<SparkCertificationV1012Window>("Spark Final V10.12");
        static string Digest(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
        static bool Hex(string s,int size){if(s==null||s.Length!=size)return false;foreach(char c in s)if(!((c>='0'&&c<='9')||(c>='a'&&c<='f')))return false;return true;}
        static bool BatchId(string s)=>s!=null&&s.Length==66&&s.StartsWith("b_",StringComparison.Ordinal)&&Hex(s.Substring(2),64);
        static void NoReparse(string p){if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("Reparse point denied");}
        static byte[] Read(string p,int max=Limit){NoReparse(p);using(var f=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.Read)){if(f.Length<1||f.Length>max)throw new IOException("File size denied");var b=new byte[(int)f.Length];int pos=0;while(pos<b.Length){int n=f.Read(b,pos,b.Length-pos);if(n==0)throw new IOException("Short read");pos+=n;}return b;}}
        static T ReadJson<T>(string p)=>JsonUtility.FromJson<T>(Utf8.GetString(Read(p)).TrimStart('\uFEFF'));
        static List<string> Scan(string dir,string pattern){var paths=new List<string>();if(!Directory.Exists(dir))return paths;NoReparse(dir);foreach(var p in Directory.EnumerateFiles(dir,pattern,SearchOption.TopDirectoryOnly)){if(paths.Count>=MaxFiles)throw new IOException("Report scan limit");paths.Add(p);}paths.Sort((a,b)=>string.CompareOrdinal(Path.GetFileName(b),Path.GetFileName(a)));return paths;}
        static bool Time(string s,out DateTimeOffset t)=>DateTimeOffset.TryParseExact(s,new[]{"yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'","yyyy-MM-dd'T'HH:mm:ss.fffffffzzz"},CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out t)&&t.Offset==TimeSpan.Zero&&t.Year>=2020&&t.Year<=2100;
        static bool QueueValid(QueueRecord q)=>q!=null&&q.schema=="spark.sheets.queue.v1011"&&q.authority=="EDITOR_LOCAL_ONLY"&&q.production=="BLOCKED"&&q.transport=="MANUAL_ONLY"&&q.rows==52&&BatchId(q.batchId)&&Hex(q.csvSha256,64)&&Time(q.generatedUtc,out _)&&(q.status=="QUEUED_LOCAL"||q.status=="ALREADY_QUEUED");
        static bool Pair(QueueRecord a,QueueRecord b)=>QueueValid(a)&&QueueValid(b)&&a.status=="QUEUED_LOCAL"&&b.status=="ALREADY_QUEUED"&&a.batchId==b.batchId&&a.csvSha256==b.csvSha256&&Time(a.generatedUtc,out var at)&&Time(b.generatedUtc,out var bt)&&at<bt;
        static bool CsvMatches(QueueRecord q,byte[] csv,SheetBatch expected)=>QueueValid(q)&&expected!=null&&expected.Rows==52&&q.batchId==expected.Id&&q.csvSha256==Digest(csv)&&Utf8.GetString(csv)==expected.Csv&&SheetsV1011Core.ValidBatch(q.batchId,expected.Csv);
        static bool Gameplay(SheetSnapshot s)=>s.playing&&s.healthAvailable&&s.healthMapValidated&&s.healthManagerBound&&s.frameCount>0&&s.fps>0&&s.verifiedCompletions>0&&s.observerFaults==0;
        static bool Services(SheetSnapshot s){if(!s.playing||!s.managerAvailable||!s.managerRunning||!s.healthAvailable||!s.healthServiceBound||s.observerFaults!=0)return false;int mocks=0;foreach(var row in s.services){if(row.observedState=="MOCK_ONLY")mocks++;else if(row.observedState!="DISABLED")return false;}return mocks==7;}
        static string SourcePath(string relative)=>Path.Combine(Root,relative.Replace('\\',Path.DirectorySeparatorChar));
        static void Write(string prefix,string json){Directory.CreateDirectory(Output);string p=Path.Combine(Output,prefix+"_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,8)+".json");using(var f=new FileStream(p,FileMode.CreateNew,FileAccess.Write,FileShare.None)){var b=Utf8.GetBytes(json);f.Write(b,0,b.Length);}}
        Report Audit(){var r=new Report{generatedUtc=DateTime.UtcNow.ToString("O"),releaseBlockers=Blockers,sourceTotal=Sources.Length,policyCategories=Specs.Length};var checks=new List<Check>();
            void Add(string n,bool ok,string detail){checks.Add(new Check{name=n,status=ok?"PASS":"OPEN",detail=detail});}
            void CheckSafe(string n,Func<bool> f,string detail){try{Add(n,f(),detail);}catch(Exception e){Add(n,false,e.GetType().Name);}}
            CheckSafe("Expected Editor and Android package",()=>Application.unityVersion=="6000.3.19f1"&&EditorUserBuildSettings.activeBuildTarget==BuildTarget.Android&&PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android)=="com.sarabix.spark","6000.3.19f1 / Android / com.sarabix.spark");
            CheckSafe("No current compilation failure",()=>!EditorUtility.scriptCompilationFailed,"Does not certify Console or player runtime");
            CheckSafe("Guardian gates closed",()=>RemoteV1091Signed.GatesClosed,"Production remains blocked");
            foreach(var s in Sources){try{if(Digest(Read(SourcePath(s.Path),4194304))==s.Hash)r.sourceMatched++;else Add("Source mismatch",false,s.Path);}catch(Exception){Add("Source unavailable",false,s.Path);}}
            Add("Protected source fingerprints",r.sourceMatched==r.sourceTotal,r.sourceMatched+" / "+r.sourceTotal+" reviewed sources; not full project coverage");
            var policies=new List<MasterEvidenceRow>();foreach(var spec in Specs){var row=MasterV1010Rules.ReadLatest(Reports,spec);policies.Add(row);if(row.status=="REPORTED_LOCAL_PASS"){r.policyPassedCategories++;r.reportedChecks+=row.total;r.reportedPassed+=row.passed;}}
            r.policies=policies.ToArray();Add("Latest policy evidence",r.policyPassedCategories==Specs.Length,r.policyPassedCategories+" / "+Specs.Length+" categories; reported historical results, not fresh execution");
            QueueRecord q=null;List<string> queueFiles=null;
            try{queueFiles=Scan(Path.Combine(Reports,"SheetsV1011"),"QueueEvidence_*.json");if(queueFiles.Count>0){q=ReadJson<QueueRecord>(queueFiles[0]);if(QueueValid(q)){r.queueBatch=q.batchId;r.queueSha256=q.csvSha256;r.queueDuplicateFile=Path.GetFileName(queueFiles[0]);}}}catch(Exception){q=null;}
            Add("Latest queue report is valid",QueueValid(q)&&q.status=="ALREADY_QUEUED",r.queueDuplicateFile??"Missing or invalid latest duplicate report");
            bool paired=false;if(QueueValid(q)&&queueFiles!=null){try{for(int i=1;i<queueFiles.Count;i++){var a=ReadJson<QueueRecord>(queueFiles[i]);if(Pair(a,q)){paired=true;r.queueCreatedFile=Path.GetFileName(queueFiles[i]);break;}}}catch(Exception){paired=false;}}
            Add("Queue creation and duplicate pair",paired,r.queueCreatedFile??"No matching earlier creation report");
            byte[] csv=null;if(QueueValid(q)){try{csv=Read(Path.Combine(Reports,"SheetsV1011/Queue",q.batchId+".csv"));}catch(Exception){}}
            Add("Queued CSV SHA-256",csv!=null&&q.csvSha256==Digest(csv),r.queueSha256??"Unavailable");
            bool latestValid=false,game=false,services=false,match=false;
            try{var paths=Scan(Path.Combine(Reports,"MasterHandlerV1010"),"MasterEvidence_*.json");for(int i=0;i<paths.Count;i++){try{var s=ReadJson<SheetSnapshot>(paths[i]);var b=SheetsV1011Core.Project(s);if(i==0)latestValid=true;if(!game&&Gameplay(s)){game=true;r.gameplayFile=Path.GetFileName(paths[i]);}if(!services&&Services(s)){services=true;r.serviceFile=Path.GetFileName(paths[i]);}if(!match&&csv!=null&&CsvMatches(q,csv,b)){match=true;r.queueSnapshotFile=Path.GetFileName(paths[i]);}if(game&&services&&match)break;}catch(Exception){/* historical candidates may be invalid; latest status stays false */}}}catch(Exception){}
            Add("Latest Master snapshot contract",latestValid,"Validated using existing Sheets projection; not a live read");
            Add("Historical native gameplay observation",game,r.gameplayFile??"No qualifying observed completion and frames");
            Add("Historical safe sandbox observation",services,r.serviceFile??"No qualifying seven-mock / seventeen-disabled snapshot");
            Add("CSV exactly matches original snapshot projection",match,r.queueSnapshotFile??"No matching source snapshot");
            r.checks=checks.ToArray();r.localChecks=checks.Count;foreach(var c in checks)if(c.status=="PASS")r.localPassed++;
            r.status=r.localPassed==r.localChecks?"LOCAL_EVIDENCE_PASS_WITH_RELEASE_BLOCKERS":"LOCAL_EVIDENCE_OPEN";return r;
        }
        void Tests(){var list=new List<TestCheck>();void T(string n,Func<bool> f){bool ok=false;try{ok=f();}catch(Exception){}list.Add(new TestCheck{name=n,passed=ok});}
            var fixture=SheetsV1011Core.Fixture();var b=SheetsV1011Core.Project(fixture);var bytes=Utf8.GetBytes(b.Csv);
            QueueRecord Q(string status,string when)=>new QueueRecord{schema="spark.sheets.queue.v1011",authority="EDITOR_LOCAL_ONLY",production="BLOCKED",transport="MANUAL_ONLY",generatedUtc=when,batchId=b.Id,csvSha256=Digest(bytes),status=status,rows=52};
            string t1="2026-12-10T21:22:00.0000000Z",t2="2026-12-10T21:23:00.0000000Z";
            T("Valid queue record",()=>QueueValid(Q("QUEUED_LOCAL",t1)));
            T("Traversal batch denied",()=>{var q=Q("QUEUED_LOCAL",t1);q.batchId="../bad";return !QueueValid(q);});
            T("Production queue denied",()=>{var q=Q("QUEUED_LOCAL",t1);q.production="READY";return !QueueValid(q);});
            T("Valid duplicate pair",()=>Pair(Q("QUEUED_LOCAL",t1),Q("ALREADY_QUEUED",t2)));
            T("Reverse chronology denied",()=>!Pair(Q("QUEUED_LOCAL",t2),Q("ALREADY_QUEUED",t1)));
            T("Different digest pair denied",()=>{var q=Q("ALREADY_QUEUED",t2);q.csvSha256=new string('0',64);return !Pair(Q("QUEUED_LOCAL",t1),q);});
            T("Exact CSV projection accepted",()=>CsvMatches(Q("QUEUED_LOCAL",t1),bytes,b));
            T("Tampered CSV denied",()=>{var bad=(byte[])bytes.Clone();bad[bad.Length-2]^=1;return !CsvMatches(Q("QUEUED_LOCAL",t1),bad,b);});
            T("Different snapshot denied",()=>{var s=SheetsV1011Core.Fixture();s.activeRevision=1;return !CsvMatches(Q("QUEUED_LOCAL",t1),bytes,SheetsV1011Core.Project(s));});
            T("No fake gameplay completion",()=>!Gameplay(fixture));
            T("Safe sandbox fixture",()=>Services(fixture));
            T("Unverified ready service denied",()=>{var s=SheetsV1011Core.Fixture();s.services[0].observedState="READY_UNVERIFIED";return !Services(s);});
            int pass=0;foreach(var t in list)if(t.passed)pass++;Write("FinalTests",JsonUtility.ToJson(new TestReport{generatedUtc=DateTime.UtcNow.ToString("O"),status=pass==list.Count?"PASS":"FAIL",total=list.Count,passed=pass,checks=list.ToArray()},true));message="Isolated tests: "+pass+" / "+list.Count;
        }
        void OnGUI(){scroll=EditorGUILayout.BeginScrollView(scroll);var h=new GUIStyle(EditorStyles.boldLabel){fontSize=18};h.normal.textColor=new Color(.35f,.8f,.9f);GUILayout.Label("SPARK // FINAL LOCAL CERTIFICATION V10.12",h);
            EditorGUILayout.HelpBox("Evidence audit only. No builds, SDK initialization, provider changes, player data access or release authorization.",MessageType.Info);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)){
                if(GUILayout.Button("Run isolated final certification tests")){try{Tests();}catch(Exception e){message="Tests/export failed: "+e.GetType().Name;}}
                if(GUILayout.Button("Run complete local evidence audit")){try{current=Audit();message=current.status;}catch(Exception e){current=null;message="Audit failed: "+e.GetType().Name;}}
                using(new EditorGUI.DisabledScope(current==null)){if(GUILayout.Button("Re-audit and export final evidence")){try{current=Audit();Write("FinalEvidence",JsonUtility.ToJson(current,true));message="Exported "+current.status;}catch(Exception e){message="Export failed: "+e.GetType().Name;}}}
            }
            if(current!=null){EditorGUILayout.LabelField("Local checks",current.localPassed+" / "+current.localChecks);EditorGUILayout.LabelField("Protected sources",current.sourceMatched+" / "+current.sourceTotal);EditorGUILayout.LabelField("Historical policies",current.policyPassedCategories+" / "+current.policyCategories);EditorGUILayout.LabelField("Reported passing checks",current.reportedPassed.ToString());foreach(var c in current.checks){EditorGUILayout.LabelField(c.name,c.status);EditorGUILayout.LabelField(c.detail,EditorStyles.wordWrappedMiniLabel);}foreach(var p in current.policies)EditorGUILayout.LabelField(p.module,p.status+" "+p.passed+" / "+p.total);}
            EditorGUILayout.HelpBox("RELEASE NOT CERTIFIED",MessageType.Warning);foreach(var blocker in Blockers)EditorGUILayout.LabelField(blocker,EditorStyles.wordWrappedLabel);
            if(GUILayout.Button("Open final certification reports")){Directory.CreateDirectory(Output);EditorUtility.RevealInFinder(Output);}EditorGUILayout.HelpBox(message,MessageType.None);EditorGUILayout.EndScrollView();}
    }
}
#endif
