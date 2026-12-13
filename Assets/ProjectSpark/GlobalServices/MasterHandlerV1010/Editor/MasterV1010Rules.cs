#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using UnityEngine;
namespace ProjectSpark.GlobalServices.MasterHandlerV1010
{
    [Serializable] public sealed class MasterCheck { public string name; public bool passed; }
    [Serializable] public sealed class MasterTestDocument { public string schema,kind,status,authority,production,generatedUtc; public int total,passed; public MasterCheck[] checks; }
    [Serializable] public sealed class MasterEvidenceRow { public string module, file, sha256, status; public int total,passed; }
    public sealed class MasterEvidenceSpec
    {
        public readonly string Module,Folder,Prefix,Schema,Kind,Authority; public readonly int Expected; public readonly bool ProductionRequired;
        public MasterEvidenceSpec(string module,string folder,string prefix,string schema,string kind,string authority,int expected=0,bool productionRequired=true){Module=module;Folder=folder;Prefix=prefix;Schema=schema;Kind=kind;Authority=authority;Expected=expected;ProductionRequired=productionRequired;}
    }
    public static class MasterV1010Rules
    {
        public const int MaxReportBytes=262144;
        // Reports are diagnostic inputs, not authenticated or sufficient to grant authority.
        public static string Evaluate(MasterTestDocument d,MasterEvidenceSpec spec)
        {
            if(d==null||d.schema!=spec.Schema||(!string.IsNullOrEmpty(spec.Kind)&&d.kind!=spec.Kind)||d.authority!=spec.Authority||(spec.ProductionRequired&&d.production!="BLOCKED")||(!spec.ProductionRequired&&!string.IsNullOrEmpty(d.production)&&d.production!="BLOCKED"))return "INVALID_CONTRACT";
            if(d.total<1||d.total>512||d.checks==null||d.checks.Length!=d.total||(spec.Expected>0&&d.total!=spec.Expected))return "INVALID_COUNTS";
            var names=new HashSet<string>(StringComparer.Ordinal);int actual=0;
            foreach(var c in d.checks){if(c==null||string.IsNullOrWhiteSpace(c.name)||c.name.Length>300||!names.Add(c.name))return "INVALID_CHECKS";if(c.passed)actual++;}
            if(actual!=d.passed)return "INVALID_COUNTS";
            if(actual!=d.total)return "REPORTED_FAIL";
            if(!string.IsNullOrEmpty(d.status)&&d.status!="PASS"&&d.status!="ISOLATED_PASS"&&d.status!="LOCAL_CHECKS_PASS")return "REPORTED_FAIL";
            return "REPORTED_LOCAL_PASS";
        }
        public static string StateLabel(bool managerAvailable,ServiceState state)
        {
            if(!managerAvailable)return "UNAVAILABLE";
            switch(state){case ServiceState.Disabled:return "DISABLED";case ServiceState.Waiting:return "WAITING";case ServiceState.Starting:return "STARTING";case ServiceState.MockReady:return "MOCK_ONLY";case ServiceState.Ready:return "READY_UNVERIFIED";case ServiceState.Blocked:return "BLOCKED";case ServiceState.Failed:return "FAILED";case ServiceState.Stopped:return "STOPPED";default:return "UNKNOWN";}
        }
        public static MasterEvidenceRow ReadLatest(string root,MasterEvidenceSpec spec)
        {
            var r=new MasterEvidenceRow{module=spec.Module,status="MISSING"};
            try{
                string folder=Path.Combine(root,spec.Folder);if(!Directory.Exists(folder))return r;
                if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0){r.status="READ_DENIED";return r;}
                // Lexical order is intentional: filenames are UTC timestamp-prefixed by existing exporters.
                string latest=null;int count=0;
                foreach(string path in Directory.EnumerateFiles(folder,spec.Prefix+"_*.json",SearchOption.TopDirectoryOnly)){
                    if(++count>10000){r.status="SCAN_LIMIT";return r;}
                    if(latest==null||string.CompareOrdinal(Path.GetFileName(path),Path.GetFileName(latest))>0)latest=path;
                }
                if(latest==null)return r;r.file=Path.GetFileName(latest);
                if((File.GetAttributes(latest)&FileAttributes.ReparsePoint)!=0){r.status="READ_DENIED";return r;}
                byte[] bytes;
                using(var fs=new FileStream(latest,FileMode.Open,FileAccess.Read,FileShare.Read)){
                    if(fs.Length<2||fs.Length>MaxReportBytes){r.status="SIZE_DENIED";return r;}
                    bytes=new byte[(int)fs.Length];int offset=0;while(offset<bytes.Length){int n=fs.Read(bytes,offset,bytes.Length-offset);if(n==0)throw new IOException();offset+=n;}
                }
                using(var sha=SHA256.Create())r.sha256=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
                string raw=new UTF8Encoding(false,true).GetString(bytes).TrimStart('\uFEFF');var d=JsonUtility.FromJson<MasterTestDocument>(raw);
                if(d!=null){r.total=d.total;r.passed=d.passed;}r.status=Evaluate(d,spec);
            }catch(Exception){r.status="READ_OR_PARSE_FAILED";}
            return r;
        }
    }
}
#endif
