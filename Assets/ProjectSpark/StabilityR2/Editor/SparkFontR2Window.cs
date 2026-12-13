#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace ProjectSpark.StabilityR2.Editor
{
    public sealed class SparkFontR2Window : EditorWindow
    {
        const string MonoPath="Assets/My_Assets/_Project_Spark/Fonts/IBM/MONO/IBMPlexMono-Bold SDF.asset";
        const string SansPath="Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        const string Generated="Assets/ProjectSpark/StabilityR2/Generated";
        static readonly uint[][] Required={new uint[]{0x21BB,0x2301,0x25A3,0x25C6,0x25CE,0x25D6,0x2692,0x26A1,0x2715,0x2726,0x2727},new uint[]{0x276E}};
        static readonly string[] Paths={MonoPath,SansPath};
        readonly Font[] sources=new Font[3];
        Vector2 scroll;
        string status="Run the read-only coverage audit first.";
        string coverage="";
        [Serializable] sealed class Entry { public string path,before,after,meta,backup; }
        [Serializable] sealed class Receipt { public string schema="spark.font.r2.receipt",state; public Entry[] targets; public string[] generated; }
        [MenuItem("Project Spark/Stability/Font and Unicode R2")]
        static void Open(){GetWindow<SparkFontR2Window>("Spark Font R2");}
        static string Root=>Directory.GetParent(Application.dataPath).FullName;
        static string Reports=>Path.Combine(Root,"Reports","SparkStabilityR2");
        static string Hash(string p){using(var sha=SHA256.Create())using(var stream=File.OpenRead(p))return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();}
        static string Full(string p)=>Path.Combine(Root,p);
        static string Stamp()=>DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,8);
        static TMP_FontAsset Target(int i){var a=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Paths[i]);if(!a)throw new InvalidOperationException("Target not found: "+Paths[i]);return a;}
        // Explicit baked tables only; no dynamic population and no global fallback mutation.
        static bool Own(TMP_FontAsset f,uint c){return f&&f.characterLookupTable.TryGetValue(c,out var ch)&&ch!=null&&ch.glyphIndex!=0;}
        static bool Covered(TMP_FontAsset f,uint c,HashSet<TMP_FontAsset> visited){if(!f||!visited.Add(f))return false;if(Own(f,c))return true;var list=f.fallbackFontAssetTable;if(list!=null)foreach(var child in list)if(Covered(child,c,visited))return true;return false;}
        static List<uint> Missing(TMP_FontAsset f,uint[] chars){var result=new List<uint>();foreach(uint c in chars)if(!Covered(f,c,new HashSet<TMP_FontAsset>()))result.Add(c);return result;}
        static string Codes(IEnumerable<uint> chars){var b=new StringBuilder();foreach(uint c in chars){if(b.Length>0)b.Append(' ');b.Append("U+").Append(c.ToString("X4"));}return b.ToString();}
        void OnGUI(){
            EditorGUILayout.LabelField("SPARK // FONT & UNICODE R2",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Edit Mode only. No global TMP settings, text, primary font or material replacement. Only selected font sources are used. Audit does not populate atlases.",MessageType.Info);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)){
                if(GUILayout.Button("Audit existing font coverage"))Guard(Audit);
                EditorGUILayout.LabelField("Select imported font sources (licensed for your game)");
                for(int i=0;i<sources.Length;i++)sources[i]=(Font)EditorGUILayout.ObjectField("Source "+(i+1),sources[i],typeof(Font),false);
                if(GUILayout.Button("Bake missing glyphs and apply reviewed fallbacks"))Guard(Apply);
                if(GUILayout.Button("Rollback from repair receipt"))Guard(Rollback);
                if(GUILayout.Button("Open R2 reports")){Directory.CreateDirectory(Reports);EditorUtility.RevealInFinder(Reports);}
            }
            EditorGUILayout.HelpBox(status,MessageType.None);
            scroll=EditorGUILayout.BeginScrollView(scroll);EditorGUILayout.TextArea(coverage,GUILayout.ExpandHeight(true));EditorGUILayout.EndScrollView();
        }
        void Guard(Action a){try{if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new InvalidOperationException("Use Edit Mode after compilation.");a();}catch(Exception e){status="FAILED: "+e.Message;Debug.LogError("[Spark Font R2] "+e);}}
        void Audit(){
            var b=new StringBuilder();b.AppendLine("Baked target/fallback coverage (excludes global settings and dynamic population):");
            for(int i=0;i<Paths.Length;i++){var a=Target(i);var missing=Missing(a,Required[i]);b.AppendLine(Paths[i]+" | "+(Required[i].Length-missing.Count)+"/"+Required[i].Length+" | missing: "+Codes(missing));}
            b.AppendLine("\nImported source-font candidates (Font.HasCharacter preflight; actual bake required):");
            var all=new List<uint>();foreach(var group in Required)all.AddRange(group);
            var ids=AssetDatabase.FindAssets("t:Font",new[]{"Assets"});Array.Sort(ids,StringComparer.Ordinal);
            foreach(var id in ids){var p=AssetDatabase.GUIDToAssetPath(id);var f=AssetDatabase.LoadAssetAtPath<Font>(p);if(!f)continue;var has=new List<uint>();foreach(uint c in all)if(f.HasCharacter((char)c))has.Add(c);if(has.Count>0)b.AppendLine(has.Count+"/12 | "+p+" | "+Codes(has));}
            coverage=b.ToString();Directory.CreateDirectory(Reports);File.WriteAllText(Path.Combine(Reports,"FontCoverage_"+Stamp()+".txt"),coverage,new UTF8Encoding(false));status="Audit exported. Choose source fonts covering the missing symbols.";
        }
        static void EnsureFolder(){if(!AssetDatabase.IsValidFolder(Generated))AssetDatabase.CreateFolder("Assets/ProjectSpark/StabilityR2","Generated");if(!AssetDatabase.IsValidFolder(Generated))throw new IOException("Cannot create generated asset folder");}
        static void DestroyTransient(TMP_FontAsset f){if(!f||AssetDatabase.Contains(f))return;var material=f.material;var textures=f.atlasTextures;if(material&&!AssetDatabase.Contains(material))DestroyImmediate(material);if(textures!=null)foreach(var t in textures)if(t&&!AssetDatabase.Contains(t))DestroyImmediate(t);DestroyImmediate(f);}
        void Apply(){
            var targets=new[]{Target(0),Target(1)};foreach(var a in targets)if(EditorUtility.IsDirty(a))throw new InvalidOperationException("Save or revert existing font edits first: "+a.name);
            var missing=new[]{Missing(targets[0],Required[0]),Missing(targets[1],Required[1])};
            if(missing[0].Count+missing[1].Count==0){status="ALREADY_COVERED: no assets changed.";Audit();return;}
            var selected=new List<Font>();foreach(var f in sources)if(f&&!selected.Contains(f)){var p=AssetDatabase.GetAssetPath(f);if(!p.StartsWith("Assets/",StringComparison.Ordinal)||(!p.EndsWith(".ttf",StringComparison.OrdinalIgnoreCase)&&!p.EndsWith(".otf",StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Select imported TTF/OTF font assets only.");selected.Add(f);}
            if(selected.Count==0)throw new InvalidOperationException("Choose at least one source font.");
            var plans=new[]{new List<TMP_FontAsset>(),new List<TMP_FontAsset>()};
            var savedPaths=new List<string>();
            try{
                for(int i=0;i<2;i++)foreach(var f in selected){
                    if(missing[i].Count==0)break;var requested=new List<uint>();foreach(uint c in missing[i])if(f.HasCharacter((char)c))requested.Add(c);if(requested.Count==0)continue;
                    var a=TMP_FontAsset.CreateFontAsset(f,64,6,GlyphRenderMode.SDFAA,512,512,AtlasPopulationMode.Dynamic,false);if(!a)throw new InvalidOperationException("TMP atlas creation failed: "+f.name);
                    plans[i].Add(a);a.TryAddCharacters(requested.ToArray());
                    foreach(uint c in requested)if(Own(a,c))missing[i].Remove(c);
                    bool any=false;foreach(uint c in requested)if(Own(a,c)){any=true;break;}
                    if(!any){plans[i].Remove(a);DestroyTransient(a);continue;}
                    a.atlasPopulationMode=AtlasPopulationMode.Static;
                }
                if(missing[0].Count+missing[1].Count>0)throw new InvalidOperationException("Incomplete bake. No target changes. Mono: "+Codes(missing[0])+" Sans: "+Codes(missing[1]));
                if(!EditorUtility.DisplayDialog("Apply R2 font repair?","All requested glyphs are covered in the proposed baked fallbacks. Back up and append only to the two existing target assets. Original fonts and materials remain. Confirm that you have rights to the selected source fonts.","Apply","Cancel")){status="Cancelled. No target changes.";return;}
                string stamp=Stamp(), dir=Path.Combine(Reports,stamp);Directory.CreateDirectory(dir);
                var entries=new List<Entry>();
                for(int i=0;i<2;i++)if(plans[i].Count>0){string p=Full(Paths[i]);var e=new Entry{path=Paths[i],before=Hash(p),meta=Hash(p+".meta"),backup="target_"+i+".asset"};File.Copy(p,Path.Combine(dir,e.backup));File.Copy(p+".meta",Path.Combine(dir,e.backup+".meta"));if(Hash(Path.Combine(dir,e.backup))!=e.before||Hash(Path.Combine(dir,e.backup+".meta"))!=e.meta)throw new IOException("Backup verification failed");entries.Add(e);}
                var receipt=new Receipt{state="PREPARED",targets=entries.ToArray(),generated=new string[0]};string receiptPath=Path.Combine(dir,"RepairReceipt.json");WriteReceipt(receiptPath,receipt);
                try{
                    EnsureFolder();
                    for(int i=0;i<2;i++)for(int j=0;j<plans[i].Count;j++){
                        var a=plans[i][j];string p=Generated+"/Symbols_"+stamp+"_"+i+"_"+j+".asset";
                        if(File.Exists(Full(p))||AssetDatabase.LoadMainAssetAtPath(p))throw new IOException("Generated asset already exists");
                        a.name="Spark Symbols "+i+"-"+j;a.material.name=a.name+" Material";a.material.hideFlags=HideFlags.None;
                        var textures=a.atlasTextures;AssetDatabase.CreateAsset(a,p);savedPaths.Add(p);foreach(var t in textures)if(t&&!AssetDatabase.Contains(t)){t.name=a.name+" Atlas";t.hideFlags=HideFlags.None;AssetDatabase.AddObjectToAsset(t,a);}if(!AssetDatabase.Contains(a.material))AssetDatabase.AddObjectToAsset(a.material,a);
                        EditorUtility.SetDirty(a);AssetDatabase.SaveAssetIfDirty(a);AssetDatabase.ImportAsset(p,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);var loaded=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(p);if(!loaded||!loaded.material||!AssetDatabase.Contains(loaded.material)||!loaded.atlasTexture||!AssetDatabase.Contains(loaded.atlasTexture))throw new IOException("Generated atlas/material persistence failed");plans[i][j]=loaded;
                    }
                    receipt.generated=savedPaths.ToArray();WriteReceipt(receiptPath,receipt);
                    for(int i=0;i<2;i++)if(plans[i].Count>0){var a=targets[i];var e=entries.Find(x=>x.path==Paths[i]);if(Hash(Full(e.path))!=e.before||Hash(Full(e.path)+".meta")!=e.meta)throw new IOException("Target changed during repair");var list=a.fallbackFontAssetTable==null?new List<TMP_FontAsset>():new List<TMP_FontAsset>(a.fallbackFontAssetTable);foreach(var item in plans[i])if(!list.Contains(item))list.Add(item);a.fallbackFontAssetTable=list;EditorUtility.SetDirty(a);AssetDatabase.SaveAssetIfDirty(a);e.after=Hash(Full(e.path));WriteReceipt(receiptPath,receipt);}
                    for(int i=0;i<2;i++){AssetDatabase.ImportAsset(Paths[i],ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);if(Missing(Target(i),Required[i]).Count!=0)throw new IOException("Persisted glyph coverage failed");}
                    foreach(var e in entries)if(Hash(Full(e.path)+".meta")!=e.meta)throw new IOException("Target metadata changed");
                    receipt.state="APPLIED";WriteReceipt(receiptPath,receipt);status="APPLIED: baked coverage 12/12. Restart Unity, verify actual UI. Receipt: "+dir;
                }catch{foreach(var e in entries){var p=Full(e.path);File.Copy(Path.Combine(dir,e.backup),p,true);if(Hash(p)!=e.before)throw new IOException("Restore failed: "+p);AssetDatabase.ImportAsset(e.path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);}receipt.generated=savedPaths.ToArray();receipt.state="RESTORED_AFTER_FAILURE";WriteReceipt(receiptPath,receipt);throw;}
            }finally{foreach(var plan in plans)foreach(var f in plan)DestroyTransient(f);}
        }
        static void WriteReceipt(string path,Receipt r){File.WriteAllText(path,JsonUtility.ToJson(r,true),new UTF8Encoding(false));}
        void Rollback(){
            Directory.CreateDirectory(Reports);string p=EditorUtility.OpenFilePanel("Select R2 RepairReceipt.json",Reports,"json");if(string.IsNullOrEmpty(p))return;
            string prefix=Path.GetFullPath(Reports).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;if(!Path.GetFullPath(p).StartsWith(prefix,StringComparison.OrdinalIgnoreCase)||Path.GetFileName(p)!="RepairReceipt.json")throw new IOException("Select a receipt inside the R2 reports directory.");
            var r=JsonUtility.FromJson<Receipt>(File.ReadAllText(p));if(r==null||r.schema!="spark.font.r2.receipt"||r.state!="APPLIED"||r.targets==null||r.targets.Length<1||r.targets.Length>2)throw new IOException("Invalid applied receipt");string dir=Path.GetDirectoryName(p);var seen=new HashSet<string>();
            foreach(var e in r.targets){int i=Array.IndexOf(Paths,e.path);if(i<0||!seen.Add(e.path)||e.backup!="target_"+i+".asset"||EditorUtility.IsDirty(Target(i)))throw new IOException("Unrecognized or dirty target");if(Hash(Full(e.path))!=e.after||Hash(Full(e.path)+".meta")!=e.meta||Hash(Path.Combine(dir,e.backup))!=e.before)throw new IOException("Fingerprint mismatch; rollback refused");}
            if(!EditorUtility.DisplayDialog("Rollback R2?","Restore only the backed-up target font assets. Generated fallback assets are retained to avoid deleting other references.","Restore","Cancel"))return;
            string restoreDir=Path.Combine(dir,"Rollback_"+Stamp());Directory.CreateDirectory(restoreDir);foreach(var e in r.targets){File.Copy(Full(e.path),Path.Combine(restoreDir,e.backup));if(Hash(Path.Combine(restoreDir,e.backup))!=e.after)throw new IOException("Rollback safety backup failed");}
            try{foreach(var e in r.targets){File.Copy(Path.Combine(dir,e.backup),Full(e.path),true);if(Hash(Full(e.path))!=e.before)throw new IOException("Rollback verification failed");AssetDatabase.ImportAsset(e.path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);}}catch{foreach(var e in r.targets){File.Copy(Path.Combine(restoreDir,e.backup),Full(e.path),true);AssetDatabase.ImportAsset(e.path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);}throw;}
            r.state="ROLLED_BACK";WriteReceipt(p,r);status="ROLLED_BACK. Original target bytes restored; generated assets retained.";
        }
    }
}
#endif
