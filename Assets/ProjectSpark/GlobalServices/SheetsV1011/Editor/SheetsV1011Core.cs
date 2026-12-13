#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;
namespace ProjectSpark.GlobalServices.SheetsV1011
{
    [Serializable] public sealed class SheetService { public string id, observedState; public bool mockAllowed; }
    [Serializable] public sealed class SheetEvidence { public string module,status; public int total,passed; }
    [Serializable] public sealed class SheetSnapshot {
        public string schema,authority,production,remoteAdministration,generatedUtc,package,cacheStatus,ledgerStatus;
        public bool playing,managerAvailable,managerRunning,guardianGatesClosed,healthAvailable,healthMapValidated,healthManagerBound,healthServiceBound,compilationFailed;
        public int activeRevision,cacheHigh,persistentHigh,frameCount,observerFaults,verifiedCompletions,serviceChanges;
        public float fps; public SheetService[] services; public SheetEvidence[] evidence;
    }
    public sealed class SheetBatch { public string Id,Csv; public int Rows; }
    public static class SheetsV1011Core {
        public const int MaxBytes=262144, MaxQueue=128;
        public const string Header="batch_id,snapshot_utc,category,item,status,total,passed,value\n";
        public static readonly string[] ServiceIds={"LocalProfile","LocalSave","Identity","PlayGames","Backend","Integrity","Achievements","Leaderboards","CloudSave","Billing","Subscriptions","Entitlements","Consent","Advertising","Analytics","CrashReports","Performance","RemoteConfig","Notifications","Content","Updates","Reviews","Support","Administration"};
        public static readonly string[] Modules={"Identity policy","Progression policy","Vault policy","Guardian policy","Commerce policy","Advertising policy","Health environment","Health policy","Native health policy","Remote environment","Remote policy","RSA regression","Revision ledger"};
        static readonly string[] States={"UNAVAILABLE","DISABLED","WAITING","STARTING","MOCK_ONLY","READY_UNVERIFIED","BLOCKED","FAILED","STOPPED","UNKNOWN"};
        static readonly string[] EvidenceStates={"REPORTED_LOCAL_PASS","REPORTED_FAIL","MISSING","INVALID_CONTRACT","INVALID_COUNTS","INVALID_CHECKS","READ_DENIED","SCAN_LIMIT","SIZE_DENIED","READ_OR_PARSE_FAILED"};
        static readonly string[] MockIds={"LocalProfile","LocalSave","Identity","PlayGames","Achievements","CloudSave","Performance"};
        static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
        static bool Has(string[] values,string s)=>Array.IndexOf(values,s)>=0;
        static bool Bound(int n,int max)=>n>=0&&n<=max;
        static string N(int n)=>n.ToString(CultureInfo.InvariantCulture);
        static string B(bool b)=>b?"TRUE":"FALSE";
        public static string Hash(string text){using(var sha=SHA256.Create()){return BitConverter.ToString(sha.ComputeHash(Utf8.GetBytes(text))).Replace("-","").ToLowerInvariant();}}
        // No paths, identities, provider descriptions, filenames, report digests or free-text input enter the output.
        public static SheetBatch Project(SheetSnapshot s){
            if(s==null||s.schema!="spark.master.local.v1010"||s.authority!="EDITOR_READ_ONLY"||s.production!="BLOCKED"||s.remoteAdministration!="NOT_IMPLEMENTED"||s.package!="com.sarabix.spark"||!s.guardianGatesClosed||s.compilationFailed)throw new InvalidDataException("Snapshot contract or local safety gate denied");
            if(!DateTimeOffset.TryParseExact(s.generatedUtc,new[]{"yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'","yyyy-MM-dd'T'HH:mm:ss.fffffffzzz"},CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var stamp)||stamp.Offset!=TimeSpan.Zero||stamp.Year<2020||stamp.Year>2100)throw new InvalidDataException("Invalid UTC timestamp");
            if(s.services==null||s.services.Length!=24||s.evidence==null||s.evidence.Length!=13||s.managerRunning&&!s.managerAvailable||!s.playing&&(s.managerAvailable||s.healthAvailable)||s.healthServiceBound&&(!s.healthAvailable||!s.managerAvailable)||s.healthManagerBound&&!s.healthAvailable)throw new InvalidDataException("Invalid snapshot shape");
            if(!Bound(s.activeRevision,1000000000)||!Bound(s.cacheHigh,1000000000)||s.activeRevision>s.cacheHigh||!Bound(s.persistentHigh,1000000000)||!Bound(s.frameCount,2048)||!Bound(s.observerFaults,1000000000)||!Bound(s.verifiedCompletions,1000000000)||!Bound(s.serviceChanges,1000000000)||float.IsNaN(s.fps)||float.IsInfinity(s.fps)||s.fps<0||s.fps>10000||s.frameCount==0&&s.fps!=0||s.frameCount>0&&(!s.healthAvailable||s.fps<=0))throw new InvalidDataException("Invalid metrics");
            var service=new Dictionary<string,SheetService>(StringComparer.Ordinal);var evidence=new Dictionary<string,SheetEvidence>(StringComparer.Ordinal);
            foreach(var x in s.services){if(x==null||!Has(ServiceIds,x.id)||service.ContainsKey(x.id)||!Has(States,x.observedState)||x.mockAllowed!=Has(MockIds,x.id)||(!s.managerAvailable&&x.observedState!="UNAVAILABLE")||(s.managerAvailable&&x.observedState=="UNAVAILABLE")||(x.observedState=="MOCK_ONLY"&&!x.mockAllowed))throw new InvalidDataException("Invalid service row");service.Add(x.id,x);}
            foreach(var x in s.evidence){if(x==null||!Has(Modules,x.module)||evidence.ContainsKey(x.module)||!Has(EvidenceStates,x.status))throw new InvalidDataException("Invalid evidence row");if((x.status=="REPORTED_LOCAL_PASS"||x.status=="REPORTED_FAIL")&&(!Bound(x.total,512)||x.total==0||!Bound(x.passed,x.total)||(x.status=="REPORTED_LOCAL_PASS"&&x.passed!=x.total)))throw new InvalidDataException("Invalid evidence totals");evidence.Add(x.module,x);}
            string utc=stamp.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'",CultureInfo.InvariantCulture);
            var rows=new List<string>();
            void Row(string category,string item,string status,string total="",string passed="",string value=""){rows.Add(string.Join(",",new[]{utc,category,item,status,total,passed,value}));}
            Row("snapshot","environment","EDITOR_LOCAL_ONLY","","",s.playing?"PLAY_MODE":"EDIT_MODE");
            Row("snapshot","production","BLOCKED");Row("snapshot","manager_available",B(s.managerAvailable));Row("snapshot","manager_running",B(s.managerRunning));Row("snapshot","health_available",B(s.healthAvailable));Row("snapshot","health_service_bound",B(s.healthServiceBound));Row("snapshot","guardian_closed","TRUE");
            Row("metric","active_revision","OBSERVED","","",N(s.activeRevision));Row("metric","cache_watermark","OBSERVED","","",N(s.cacheHigh));Row("metric","signed_watermark","OBSERVED","","",N(s.persistentHigh));
            Row("metric","foreground_frames",s.healthAvailable?"OBSERVED":"UNAVAILABLE","","",s.healthAvailable?N(s.frameCount):"");
            Row("metric","fps",s.frameCount>0?"OBSERVED":"UNAVAILABLE","","",s.frameCount>0?s.fps.ToString("F3",CultureInfo.InvariantCulture):"");
            Row("metric","observer_faults",s.healthAvailable?"OBSERVED":"UNAVAILABLE","","",s.healthAvailable?N(s.observerFaults):"");
            Row("metric","verified_completions",s.healthAvailable?"OBSERVED":"UNAVAILABLE","","",s.healthAvailable?N(s.verifiedCompletions):"");
            Row("metric","service_changes",s.healthAvailable?"OBSERVED":"UNAVAILABLE","","",s.healthAvailable?N(s.serviceChanges):"");
            foreach(var id in ServiceIds)Row("service",id,service[id].observedState);
            foreach(var id in Modules){var x=evidence[id];bool counts=x.status=="REPORTED_LOCAL_PASS"||x.status=="REPORTED_FAIL";Row("evidence",id,x.status,counts?N(x.total):"",counts?N(x.passed):"");}
            string body=string.Join("\n",rows)+"\n", batch="b_"+Hash(body);var csv=new StringBuilder(Header);foreach(string row in rows)csv.Append(batch).Append(',').Append(row).Append('\n');
            return new SheetBatch{Id=batch,Csv=csv.ToString(),Rows=rows.Count};
        }
        public static SheetSnapshot ReadLatest(string folder){
            if(!Directory.Exists(folder))throw new DirectoryNotFoundException("Master evidence missing");
            RejectReparse(folder);string latest=null;int count=0;
            foreach(var path in Directory.EnumerateFiles(folder,"MasterEvidence_*.json",SearchOption.TopDirectoryOnly)){if(++count>10000)throw new IOException("Report scan limit");if(latest==null||string.CompareOrdinal(Path.GetFileName(path),Path.GetFileName(latest))>0)latest=path;}
            if(latest==null)throw new FileNotFoundException("Export Master Handler evidence first");RejectReparse(latest);return JsonUtility.FromJson<SheetSnapshot>(ReadBounded(latest));
        }
        static void RejectReparse(string path){if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Reparse point denied");}
        static string ReadBounded(string path){using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){if(fs.Length<1||fs.Length>MaxBytes)throw new IOException("File size denied");using(var r=new StreamReader(fs,Utf8,true))return r.ReadToEnd();}}
        // Content-addressed local queue. Same projected snapshot creates one file, never overwritten.
        public static string Enqueue(string dir,SheetBatch b){
            if(b==null||!ValidBatch(b.Id,b.Csv))throw new InvalidDataException("Invalid batch integrity");Directory.CreateDirectory(dir);RejectReparse(dir);
            string dest=Path.Combine(dir,b.Id+".csv");
            string lockPath=Path.Combine(dir,"queue.lock");if(File.Exists(lockPath))RejectReparse(lockPath);
            using(var gate=new FileStream(lockPath,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
                if(File.Exists(dest)){RejectReparse(dest);if(ReadBounded(dest)!=b.Csv)throw new IOException("Existing batch differs; no overwrite");return "ALREADY_QUEUED";}
                int count=0;foreach(var p in Directory.EnumerateFiles(dir,"b_*.csv"))if(++count>=MaxQueue)throw new IOException("Queue full; archive reviewed batches manually");
                string temp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");try{using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){byte[] data=Utf8.GetBytes(b.Csv);f.Write(data,0,data.Length);f.Flush(true);}File.Move(temp,dest);}finally{if(File.Exists(temp))File.Delete(temp);}
                return "QUEUED_LOCAL";
            }
        }
        public static bool ValidBatch(string id,string csv){
            if(id==null||id.Length!=66||!id.StartsWith("b_",StringComparison.Ordinal)||csv==null||csv.Length>MaxBytes||!csv.StartsWith(Header,StringComparison.Ordinal)||!csv.EndsWith("\n",StringComparison.Ordinal))return false;
            string[] lines=csv.Substring(Header.Length).Split('\n');if(lines.Length!=53||lines[52]!="")return false;var body=new StringBuilder();
            for(int i=0;i<52;i++){if(!lines[i].StartsWith(id+",",StringComparison.Ordinal))return false;body.Append(lines[i].Substring(id.Length+1)).Append('\n');}return id=="b_"+Hash(body.ToString());
        }
        public static SheetSnapshot Fixture(){
            var s=new SheetSnapshot{schema="spark.master.local.v1010",authority="EDITOR_READ_ONLY",production="BLOCKED",remoteAdministration="NOT_IMPLEMENTED",package="com.sarabix.spark",generatedUtc="2026-12-10T21:21:53.0053573+00:00",guardianGatesClosed=true,playing=true,managerAvailable=true,managerRunning=true,healthAvailable=true,healthServiceBound=true,healthManagerBound=true,activeRevision=2,cacheHigh=3,frameCount=2048,fps=61.78f};
            s.services=Array.ConvertAll(ServiceIds,id=>new SheetService{id=id,mockAllowed=Has(MockIds,id),observedState=Has(MockIds,id)?"MOCK_ONLY":"DISABLED"});s.evidence=Array.ConvertAll(Modules,id=>new SheetEvidence{module=id,status="REPORTED_LOCAL_PASS",total=20,passed=20});return s;
        }
    }
}
#endif
