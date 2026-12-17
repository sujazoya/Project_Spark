#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectSpark.BannerRedirectV2.Editor
{
    internal static class SparkBannerCleanup
    {
        const string Root="Assets/ProjectSpark/AAAArchitecture/Generated/";
        const string Thumbs=Root+"Thumbnails/";
        const string Menu="Tools/Project Spark/Banner Redirect V2/";
        const string Tool="Assets/ProjectSpark/BannerRedirectV2/Editor/SparkBannerCleanup.cs";
        static string Project=>Directory.GetParent(Application.dataPath).FullName;
        static string Reports=>Path.Combine(Project,"Reports","BannerRedirectV2");
        static string Full(string p)=>Path.Combine(Project,p);
        static string Key(int n)=>"PS-L"+n.ToString("000");
        static string Thumb(int n)=>Thumbs+Key(n)+".png";
        static string Banner(int n)=>Root+"Resources/SparkAAAVisuals/"+Key(n)+"/Banner.png";
        static string Stamp()=>DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fffffff");
        static readonly Regex GuidPattern=new Regex(@"\b[0-9a-fA-F]{32}\b",RegexOptions.Compiled);
        static bool Ready()
        {
            if(!string.Equals(Path.GetFullPath(Project).TrimEnd('\\','/'),@"D:\Debug_Project\Project_Spark",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Debug project only.");
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||BuildPipeline.isBuildingPlayer)throw new InvalidOperationException("Exit Play Mode and finish compilation/import/build first.");
            for(int i=0;i<SceneManager.sceneCount;i++)if(SceneManager.GetSceneAt(i).isDirty)throw new InvalidOperationException("Save or discard scene changes before audit.");
            return true;
        }
        sealed class Result { public List<string> candidates=new List<string>();public List<string> blockers=new List<string>();public int scanned,banners;public long bytes;public bool completed;public string report; }
        static Result AuditCore()
        {
            Ready();var r=new Result();var guidSet=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var targets=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var dir=Path.Combine(Reports,"Audit_"+Stamp());Directory.CreateDirectory(dir);r.report=Path.Combine(dir,"Verification.txt");
            try
            {
                var folder=Thumbs.TrimEnd('/');
                if(AssetDatabase.IsValidFolder(folder)){targets.Add(folder);var g=AssetDatabase.AssetPathToGUID(folder);if(!string.IsNullOrEmpty(g))guidSet.Add(g);}
                for(int n=1;n<=130;n++)
                {
                    var b=Banner(n);var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(b);
                    if(sprite==null||!File.Exists(Full(b)))r.blockers.Add("Missing Banner Sprite: "+b);else r.banners++;
                    var t=Thumb(n);bool image=File.Exists(Full(t)),meta=File.Exists(Full(t)+".meta");
                    if(image!=meta){r.blockers.Add("Incomplete PNG/meta pair: "+t);continue;}
                    if(!image)continue;
                    var guid=AssetDatabase.AssetPathToGUID(t);if(string.IsNullOrEmpty(guid)||AssetDatabase.LoadMainAssetAtPath(t)==null){r.blockers.Add("Unindexed thumbnail: "+t);continue;}
                    targets.Add(t);guidSet.Add(guid);r.candidates.Add(t);r.bytes+=new FileInfo(Full(t)).Length;
                }
                string[] paths=AssetDatabase.GetAllAssetPaths();
                for(int i=0;i<paths.Length;i++)
                {
                    if(i%50==0&&EditorUtility.DisplayCancelableProgressBar("SPARK Banner V2 — dependency audit",paths[i],(float)i/Math.Max(1,paths.Length)))throw new OperationCanceledException("Audit cancelled");
                    string p=paths[i];if(!p.StartsWith("Assets/",StringComparison.Ordinal)&&!p.StartsWith("Packages/",StringComparison.Ordinal))continue;
                    if(AssetDatabase.IsValidFolder(p)||targets.Contains(p))continue;
                    try
                    {
                        foreach(string d in AssetDatabase.GetDependencies(p,false))if(targets.Contains(d))r.blockers.Add("Unity dependency: "+p+" -> "+d);
                        // Dynamic source and textual GUID references supplement Unity's dependency graph.
                        string ext=Path.GetExtension(p).ToLowerInvariant();
                        if(p!=Tool&&new[]{".cs",".json",".xml",".yaml",".yml",".asmdef",".txt",".uxml",".uss"}.Contains(ext)&&File.Exists(Full(p)))
                        {
                            string text=File.ReadAllText(Full(p));
                            if(text.IndexOf("/Thumbnails",StringComparison.OrdinalIgnoreCase)>=0||text.IndexOf("\\Thumbnails",StringComparison.OrdinalIgnoreCase)>=0)r.blockers.Add("Text path needs review: "+p);
                            foreach(Match m in GuidPattern.Matches(text))if(guidSet.Contains(m.Value)){r.blockers.Add("Text GUID reference: "+p+" -> "+m.Value);break;}
                        }
                        r.scanned++;
                    }catch(Exception e){r.blockers.Add("Scan error: "+p+" : "+e.Message);}
                }
                r.completed=true;
            }catch(Exception e){r.blockers.Add(e.Message);}
            finally
            {
                EditorUtility.ClearProgressBar();
                File.WriteAllLines(r.report,new[]{"SPARK Banner Redirect V2",$"Completed={r.completed}; BannerSprites={r.banners}/130; Candidates={r.candidates.Count}; Scanned={r.scanned}; Blockers={r.blockers.Count}; PNGBytes={r.bytes}","No artwork changed by audit. Dynamic/constructed references not provably exhaustive.","BLOCKERS:"}.Concat(r.blockers).Concat(new[]{"CANDIDATES:"}).Concat(r.candidates));
                Debug.Log("[Banner V2] "+r.report+" | blockers="+r.blockers.Count);
            }
            return r;
        }
        [MenuItem(Menu+"01 Audit references (Read Only)")]
        static void Audit(){try{var r=AuditCore();EditorUtility.RevealInFinder(r.report);}catch(Exception e){Debug.LogException(e);}}
        [MenuItem(Menu+"02 Verify and quarantine thumbnails")]
        static void Quarantine()
        {
            try
            {
                var r=AuditCore();if(!r.completed||r.banners!=130||r.blockers.Count!=0){EditorUtility.RevealInFinder(r.report);throw new InvalidOperationException("Blocked. Review Verification.txt; no artwork moved.");}
                if(r.candidates.Count==0){Debug.Log("[Banner V2] No legacy thumbnails found.");return;}
                if(!EditorUtility.DisplayDialog("Quarantine legacy artwork?",$"Move {r.candidates.Count} PNGs and their .meta files outside Assets. Existing Banners and other artwork are unchanged. These renders may differ; proceed only if shared banner appearance is approved. Backups can be restored. Dynamic references are not exhaustively provable.","Quarantine","Cancel"))return;
                Ready();string dest=Path.Combine(Reports,"Quarantine_"+Stamp());Directory.CreateDirectory(dest);
                string[] files=r.candidates.SelectMany(p=>new[]{p,p+".meta"}).ToArray();
                File.WriteAllLines(Path.Combine(dest,"Manifest.txt"),files);
                var moved=new List<string>();AssetDatabase.StartAssetEditing();
                try{foreach(string p in files){string d=Path.Combine(dest,Path.GetFileName(p));File.Move(Full(p),d);moved.Add(p);}}
                catch{for(int i=moved.Count-1;i>=0;i--){string p=moved[i];File.Move(Path.Combine(dest,Path.GetFileName(p)),Full(p));}throw;}
                finally{AssetDatabase.StopAssetEditing();AssetDatabase.Refresh();}
                File.WriteAllText(Path.Combine(dest,"Result.txt"),$"Quarantined {r.candidates.Count} PNG/meta pairs. No permanent deletion. Original bytes and GUIDs retained. Audit: {r.report}");
                Debug.Log("[Banner V2] Quarantined: "+dest);EditorUtility.RevealInFinder(dest);
            }catch(Exception e){Debug.LogException(e);}
        }
        [MenuItem(Menu+"03 Restore quarantined thumbnails")]
        static void Restore()
        {
            try
            {
                Ready();var dir=EditorUtility.OpenFolderPanel("Select Quarantine_ folder",Reports,"");if(string.IsNullOrEmpty(dir))return;
                dir=Path.GetFullPath(dir);if(!dir.StartsWith(Path.GetFullPath(Reports)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(dir).StartsWith("Quarantine_",StringComparison.Ordinal))throw new InvalidOperationException("Select a V2 quarantine folder under Reports.");
                var valid=new HashSet<string>();for(int i=1;i<=130;i++){valid.Add(Thumb(i));valid.Add(Thumb(i)+".meta");}
                var files=File.ReadAllLines(Path.Combine(dir,"Manifest.txt"));if(files.Length==0||files.Distinct().Count()!=files.Length||files.Any(p=>!valid.Contains(p)))throw new InvalidOperationException("Invalid manifest");
                foreach(string p in files)if(File.Exists(Full(p))||!File.Exists(Path.Combine(dir,Path.GetFileName(p))))throw new InvalidOperationException("Missing backup or destination conflict: "+p);
                if(!EditorUtility.DisplayDialog("Restore legacy artwork?","Restore original PNGs and GUIDs. Generator remains banner-only.","Restore","Cancel"))return;
                Directory.CreateDirectory(Full(Thumbs));var restored=new List<string>();AssetDatabase.StartAssetEditing();
                try{foreach(string p in files){File.Copy(Path.Combine(dir,Path.GetFileName(p)),Full(p),false);restored.Add(p);}}
                catch{foreach(string p in restored)File.Delete(Full(p));throw;}
                finally{AssetDatabase.StopAssetEditing();AssetDatabase.Refresh();}
                Debug.Log("[Banner V2] Restored "+files.Length/2+" images. Quarantine backup retained.");
            }catch(Exception e){Debug.LogException(e);}
        }
    }
}
#endif
