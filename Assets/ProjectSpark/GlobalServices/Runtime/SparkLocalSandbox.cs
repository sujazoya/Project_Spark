using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
namespace ProjectSpark.GlobalServices
{
    // Isolated editor-only simulation. Never reads native saves or grants real entitlements.
    public sealed class SparkLocalSandbox
    {
        [Serializable] private sealed class Data { public int schema=1; public string playerId; public int level; public List<string> achievements=new List<string>(); }
        private Data data; private readonly string path;
        public string PlayerId => data.playerId;
        public int Level => data.level;
        public SparkLocalSandbox(string root)
        {
            Directory.CreateDirectory(root); path=Path.Combine(root,"mock-profile.json");
            data=File.Exists(path)?JsonUtility.FromJson<Data>(File.ReadAllText(path)):new Data{playerId="mock-"+Guid.NewGuid().ToString("N"),level=1};
            if(data==null || data.schema!=1 || string.IsNullOrEmpty(data.playerId) || !data.playerId.StartsWith("mock-",StringComparison.Ordinal) || data.level<1 || data.achievements==null) throw new InvalidDataException("Invalid mock save; inspect manually.");
            if(!File.Exists(path)) Persist();
        }
        private void Persist()
        {
            string temp=path+".tmp"; File.WriteAllText(temp,JsonUtility.ToJson(data,true));
            if(File.Exists(path)) File.Replace(temp,path,path+".bak"); else File.Move(temp,path);
        }
        public void SetLevel(int level) { if(level<1||level>100000) throw new ArgumentOutOfRangeException(nameof(level)); int old=data.level; data.level=level; try{Persist();}catch{data.level=old;throw;} }
        public bool Unlock(string id) { if(string.IsNullOrWhiteSpace(id)||id.Length>100) throw new ArgumentException("Invalid mock achievement"); if(data.achievements.Contains(id)) return false; data.achievements.Add(id); try{Persist();}catch{data.achievements.Remove(id);throw;} return true; }
    }
}
