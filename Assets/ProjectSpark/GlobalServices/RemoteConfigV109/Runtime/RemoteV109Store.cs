using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using UnityEngine;
namespace ProjectSpark.GlobalServices.RemoteConfigV109
{
    public static class RemoteV109Store
    {
        [Serializable] sealed class Envelope {public string schema,sha256,payload;}
        [Serializable] sealed class Body {public int highWater;public string active,previous;}
        public const int MaxBytes=16384;
        static string Hash(string s){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-","").ToLowerInvariant();}
        public static string Encode(RemoteV109State s){var body=JsonUtility.ToJson(new Body{highWater=s.HighWater,active=s.Active.Encode(),previous=s.Previous.Encode()});return JsonUtility.ToJson(new Envelope{schema="spark.remote.local.v109",sha256=Hash(body),payload=body});}
        static bool DecodeConfig(string s,out RemoteV109Config c){c=RemoteV109Config.Defaults;if(s==c.Encode())return true;return RemoteV109Config.TryParse(s,out c,out _);}
        public static bool TryDecode(string raw,out RemoteV109State state)
        {
            state=new RemoteV109State(); if(string.IsNullOrEmpty(raw)||Encoding.UTF8.GetByteCount(raw)>MaxBytes)return false;
            try {
                var e=JsonUtility.FromJson<Envelope>(raw);if(e==null||e.schema!="spark.remote.local.v109"||e.payload==null||e.sha256!=Hash(e.payload))return false;
                var b=JsonUtility.FromJson<Body>(e.payload);if(b==null||b.highWater<0||b.highWater>1000000000||!DecodeConfig(b.active,out var a)||!DecodeConfig(b.previous,out var p)||a.Revision>b.highWater||p.Revision>b.highWater||p.Revision>a.Revision)return false;
                state=new RemoteV109State(a,p,b.highWater);return true;
            }catch(ArgumentException){return false;}
        }
        public static bool Read(string path,out RemoteV109State s)
        {
            s=new RemoteV109State();try{if(!File.Exists(path)||new FileInfo(path).Length>MaxBytes)return false;return TryDecode(File.ReadAllText(path,Encoding.UTF8),out s);}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
        }
        public static RemoteV109State Load(string path,out string status)
        {
            if(Read(path,out var s)){status="PRIMARY_VALID";return s;}
            if(Read(path+".bak",out s)){status="BACKUP_READ_ONLY";return s;}
            status=File.Exists(path)||File.Exists(path+".bak")?"INVALID_READ_ONLY":"DEFAULTS";return new RemoteV109State();
        }
        public static void Save(string path,RemoteV109State s)
        {
            if(!Application.isEditor||Application.isPlaying)throw new InvalidOperationException("Edit Mode only.");
            string raw=Encode(s);if(!TryDecode(raw,out _))throw new InvalidDataException("Invalid snapshot.");
            var current=Load(path,out string status);if(status!="PRIMARY_VALID"&&status!="DEFAULTS")throw new InvalidOperationException("Recovery is read-only; preserve cache evidence.");
            if(s.HighWater<current.HighWater)throw new InvalidOperationException("Stale cache revision.");
            Directory.CreateDirectory(Path.GetDirectoryName(path));string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{File.WriteAllText(temp,raw,new UTF8Encoding(false));if(!Read(temp,out _))throw new IOException("Snapshot verification failed.");if(File.Exists(path))File.Replace(temp,path,path+".bak");else File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
}
