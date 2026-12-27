#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.AdaptiveUI.Editor
{
    public static class SparkNativeWindowGuardInstaller
    {
        const string Token="SPARK_NATIVE_WINDOW_V3_GATE";
        const string Guard="global::ProjectSpark.AdaptiveUI.SparkNativeWindowBridge.IsGestureActive || global::ProjectSpark.AdaptiveUI.SparkAdaptiveAuthority.IsAnyGestureActive";
        static readonly string[] Names={"SignalWireBuilder","SparkGameplayController","SparkGameCameraRig","SparkEngineeringControlPanel"};
        static string Backup=>Path.GetFullPath("Reports/SparkNativeWindowV3/NativeGuardBackup");
        static string Manifest=>Path.Combine(Backup,"manifest.json");
        [Serializable] class Entry{public string path,backup,original,patched;}
        [Serializable] class Transaction{public Entry[] entries;}
        static string Hash(byte[] b){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(b)).Replace("-","").ToLowerInvariant();}
        static string MatchOnce(string text,string pattern,MatchEvaluator evaluator)
        {var re=new Regex(pattern,RegexOptions.Multiline);if(re.Matches(text).Count!=1)throw new InvalidOperationException("Expected exactly one native signature: "+pattern);return re.Replace(text,evaluator,1);}
        public static string PatchText(string name,string text)
        {
            if(text.Contains(Token))throw new InvalidOperationException("Already patched or partial guard: "+name);
            string nl=text.Contains("\r\n")?"\r\n":"\n";
            string Block(string signature,string source)=>MatchOnce(source,@"^([ \t]*"+Regex.Escape(signature)+@"[ \t]*\r?\n[ \t]*\{)",m=>m.Value+nl+"            if ("+Guard+") return true; // "+Token);
            switch(name)
            {
                case "SignalWireBuilder":return Block("private static bool IsPointerOverUI()",text);
                case "SparkGameplayController":return Block("private bool IsSelectionPressOverUI()",Block("private bool IsPointerOverUI()",text));
                case "SparkGameCameraRig":return MatchOnce(text,@"^([ \t]*public bool IsPointerOverViewControls\(Vector2 screenPoint\) =>[ \t]*\r?\n)",m=>m.Value+"            "+Guard+" || global::ProjectSpark.AdaptiveUI.SparkNativeWindowBridge.IsScreenPointOverChrome(screenPoint) || // "+Token+nl);
                case "SparkEngineeringControlPanel":return MatchOnce(text,@"^([ 	]*if \(canvasObject\) Destroy\(canvasObject\);)",m=>"            global::ProjectSpark.AdaptiveUI.SparkNativeWindowBridge.Unregister(workspacePanel); // "+Token+nl+m.Value);
                default:throw new InvalidOperationException("Unreviewed native file: "+name);
            }
        }
        static byte[] PatchBytes(string name,byte[] bytes)
        {
            var utf8=new UTF8Encoding(false,true);bool bom=bytes.Length>=3&&bytes[0]==239&&bytes[1]==187&&bytes[2]==191;
            string txt=utf8.GetString(bytes,bom?3:0,bytes.Length-(bom?3:0));var modified=utf8.GetBytes(PatchText(name,txt));
            return bom?new byte[]{239,187,191}.Concat(modified).ToArray():modified;
        }
        static string FindSource(string name)
        {
            var paths=AssetDatabase.FindAssets(name+" t:MonoScript").Select(AssetDatabase.GUIDToAssetPath)
                .Where(p=>p.StartsWith("Assets/",StringComparison.Ordinal)&&Path.GetFileNameWithoutExtension(p)==name).Distinct().ToArray();
            if(paths.Length!=1)throw new InvalidOperationException(name+": expected one source, got "+paths.Length);return paths[0];
        }

        static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            try
            {
                if(File.Exists(Manifest))throw new InvalidOperationException("Backup manifest already exists. Roll back or archive the previous transaction outside Assets before a new install.");
                var entries=new List<Entry>();var originals=new List<byte[]>();var changed=new List<byte[]>();
                foreach(var name in Names)
                {
                    string path=FindSource(name);var original=File.ReadAllBytes(path);var patch=PatchBytes(name,original);
                    entries.Add(new Entry{path=path,backup=name+".original",original=Hash(original),patched=Hash(patch)});originals.Add(original);changed.Add(patch);
                }
                if(!EditorUtility.DisplayDialog("Reviewed source guard","Add four pointer guards and one reviewed Engineering release hook to:\n"+string.Join("\n",entries.Select(x=>x.path))+"\nBackups and hashes go to Reports. Existing native methods are preserved.","Apply","Cancel"))return;
                Directory.CreateDirectory(Backup);
                for(int i=0;i<entries.Count;i++){if(Hash(File.ReadAllBytes(entries[i].path))!=entries[i].original)throw new IOException("Source changed during review.");File.WriteAllBytes(Path.Combine(Backup,entries[i].backup),originals[i]);}
                File.WriteAllText(Manifest,JsonUtility.ToJson(new Transaction{entries=entries.ToArray()},true));
                try{for(int i=0;i<entries.Count;i++){File.WriteAllBytes(entries[i].path,changed[i]);if(Hash(File.ReadAllBytes(entries[i].path))!=entries[i].patched)throw new IOException("Write verification failed.");}}
                catch{for(int i=0;i<entries.Count;i++)File.WriteAllBytes(entries[i].path,originals[i]);throw;}
                AssetDatabase.Refresh();Debug.Log("[NativeWindow] Guards applied. Compile and run native regression tests.");
            }
            catch(Exception ex){Debug.LogError("[NativeWindow] No blind patch: "+ex.Message);}
        }

        static void Rollback()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            try
            {
                if(!File.Exists(Manifest))throw new IOException("No backup manifest.");
                var t=JsonUtility.FromJson<Transaction>(File.ReadAllText(Manifest));var restore=new List<byte[]>();var current=new List<byte[]>();
                if(t==null||t.entries==null||t.entries.Length!=Names.Length)throw new IOException("Invalid manifest.");
                foreach(var e in t.entries)
                {
                    if(!e.path.StartsWith("Assets/",StringComparison.Ordinal)||!Names.Contains(Path.GetFileNameWithoutExtension(e.path))||Path.GetFileName(e.backup)!=e.backup)throw new IOException("Unsafe manifest path.");
                    var now=File.ReadAllBytes(e.path);var backup=File.ReadAllBytes(Path.Combine(Backup,e.backup));var hash=Hash(now);
                    if(hash!=e.original&&hash!=e.patched)throw new IOException("Native source edited since install; manual merge required: "+e.path);
                    if(Hash(backup)!=e.original)throw new IOException("Backup hash mismatch: "+e.path);
                    current.Add(now);restore.Add(backup);
                }
                if(!EditorUtility.DisplayDialog("Rollback","Restore the four guarded source files exactly? Backups remain in Reports.","Restore","Cancel"))return;
                try{for(int i=0;i<t.entries.Length;i++)File.WriteAllBytes(t.entries[i].path,restore[i]);}
                catch{for(int i=0;i<t.entries.Length;i++)File.WriteAllBytes(t.entries[i].path,current[i]);throw;}
                AssetDatabase.Refresh();Debug.Log("[NativeWindow] Original native source restored. Backup retained.");
            }
            catch(Exception ex){Debug.LogError("[NativeWindow] Rollback stopped: "+ex.Message);}
        }
    }
}
#endif
