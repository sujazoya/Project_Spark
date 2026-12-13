using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace ProjectSpark.GlobalServices.SDKAutoIntegration
{
    [InitializeOnLoad]
    public static class SparkSdkImportGuard
    {
        internal static string Root { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); } }
        internal static string Folder { get { return Path.Combine(Root, "Reports", "SparkGlobalServices", "SdkAutoV1013"); } }
        internal static string Pending { get { return Path.Combine(Folder, "PendingImport.json"); } }
        internal static string Errors { get { return Path.Combine(Folder, "PendingCompilationErrors.txt"); } }
        static SparkSdkImportGuard()
        {
            CompilationPipeline.assemblyCompilationFinished += OnCompilation;
        }
        static void OnCompilation(string assembly, CompilerMessage[] messages)
        {
            if (!File.Exists(Pending)) return;
            try {
                foreach (CompilerMessage m in messages)
                    if (m.type == CompilerMessageType.Error)
                        File.AppendAllText(Errors, DateTime.UtcNow.ToString("o") + " " + assembly + " " + m.message + Environment.NewLine);
            } catch (Exception ex) { Debug.LogError("Spark import journal: " + ex.Message); }
        }
    }

    public sealed class SparkSdkAutoIntegrationWindow : EditorWindow
    {
        const string Version = "14.2.0";
        static readonly string[] Modules = new string[] { "Firestore", "AppCheck", "Analytics", "Crashlytics", "RemoteConfig" };
        static readonly string[] Types = new string[] { "Firebase.Firestore.FirebaseFirestore", "Firebase.AppCheck.FirebaseAppCheck", "Firebase.Analytics.FirebaseAnalytics", "Firebase.Crashlytics.Crashlytics", "Firebase.RemoteConfig.FirebaseRemoteConfig" };
        [Serializable] sealed class Row { public string path, guid, asset, metadata, assetSha256, metaSha256; }
        [Serializable] sealed class Report { public string module,version,project,archive,archiveSha256,decision; public int conflicts,records; public Row[] rows; }
        [Serializable] sealed class Journal { public string module,archive,archiveSha256,startedUtc,reportPath; }
        [Serializable] sealed class PluginRow { public string path; public bool editor,android,ios,any; }
        [Serializable] sealed class Evidence { public string generatedUtc,unity,androidIdentifier,versionEvidence,authority="LOCAL_ONLY",production="BLOCKED",device="NOT_VERIFIED"; public bool buildPerformed; public List<string> modules=new List<string>(); public List<PluginRow> plugins=new List<PluginRow>(); }
        static string Root { get { return SparkSdkImportGuard.Root; } }
        static string Folder { get { return SparkSdkImportGuard.Folder; } }
        static string Pending { get { return SparkSdkImportGuard.Pending; } }
        static string Errors { get { return SparkSdkImportGuard.Errors; } }
        string status="Run inspection, then prepare official archives outside Unity.", selectedReport="";
        Report report; Evidence evidence; Vector2 scroll; int tab; bool backup, review;
        static bool Busy { get { return EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode; } }
        [MenuItem("Project Spark/Global Services/SDK Auto Integration V10.1.3")]
        static void Open() { var w=GetWindow<SparkSdkAutoIntegrationWindow>(); w.titleContent=new GUIContent("SDK Auto 10.1.3"); w.minSize=new Vector2(650,470); }
        static string Stamp() { return DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,8); }
        static void WriteNew(string p,string text) { Directory.CreateDirectory(Path.GetDirectoryName(p)); using(var f=new FileStream(p,FileMode.CreateNew,FileAccess.Write,FileShare.None)) using(var w=new StreamWriter(f)) w.Write(text); }
        static bool FindType(string name) { foreach(var a in AppDomain.CurrentDomain.GetAssemblies()) if(a.GetType(name,false)!=null) return true; return false; }
        static string Hash(string p) { using(var f=File.OpenRead(p)) using(var h=SHA256.Create()) return BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant(); }
        static void Need(bool ok,string message) { if(!ok) throw new InvalidOperationException(message); }
        static bool VersionReady()
        {
            var manifest=new HashSet<string>(); var native=new HashSet<string>();
            foreach(string p in AssetDatabase.GetAllAssetPaths()) {
                if(!p.StartsWith("Assets/Firebase/",StringComparison.Ordinal)) continue;
                string n=Path.GetFileName(p);
                var m=Regex.Match(n,@"^Firebase.+_version-(\d+\.\d+\.\d+)_manifest\.txt$",RegexOptions.IgnoreCase);
                if(m.Success) manifest.Add(m.Groups[1].Value);
                m=Regex.Match(n,@"^FirebaseCppApp-(\d+)_(\d+)_(\d+)\.(dll|so|bundle)$",RegexOptions.IgnoreCase);
                if(m.Success) native.Add(m.Groups[1].Value+"."+m.Groups[2].Value+"."+m.Groups[3].Value);
            }
            foreach(var p in PackageInfo.GetAllRegisteredPackages()) if(p.name.StartsWith("com.google.firebase.",StringComparison.Ordinal)) return false;
            return manifest.Count==1 && native.Count==1 && manifest.Contains(Version) && native.Contains(Version);
        }
        static Evidence Scan()
        {
            var e=new Evidence { generatedUtc=DateTime.UtcNow.ToString("o"),unity=Application.unityVersion,androidIdentifier=PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android),versionEvidence=VersionReady()?"MATCHED_14_2_0":"STOP_VERSION_REVIEW" };
            for(int i=0;i<Modules.Length;i++) e.modules.Add(Modules[i]+": "+(FindType(Types[i])?"EDITOR TYPE FOUND":"NOT DETECTED"));
            foreach(string p in AssetDatabase.GetAllAssetPaths()) {
                if(!p.StartsWith("Assets/Firebase/",StringComparison.Ordinal) || !p.EndsWith(".dll",StringComparison.OrdinalIgnoreCase)) continue;
                var importer=AssetImporter.GetAtPath(p) as PluginImporter; if(importer==null) continue;
                e.plugins.Add(new PluginRow { path=p,editor=importer.GetCompatibleWithEditor(),android=importer.GetCompatibleWithPlatform(BuildTarget.Android),ios=importer.GetCompatibleWithPlatform(BuildTarget.iOS),any=importer.GetCompatibleWithAnyPlatform() });
            }
            return e;
        }
        static string SafePath(string rel)
        {
            Need(!string.IsNullOrEmpty(rel)&&rel.StartsWith("Assets/",StringComparison.Ordinal)&&!rel.Contains("\\")&&!rel.Contains(":"),"Unsafe asset path");
            string current=Root;
            foreach(string segment in rel.Split('/')) {
                Need(segment.Length>0&&segment!="."&&segment!=".."&&!segment.EndsWith(".")&&!segment.EndsWith(" ")&&segment.IndexOfAny(Path.GetInvalidFileNameChars())<0,"Unsafe path segment");
                current=Path.Combine(current,segment);
                if(File.Exists(current)||Directory.Exists(current)) Need((File.GetAttributes(current)&FileAttributes.ReparsePoint)==0,"Reparse point: "+current);
            }
            return current;
        }
        static void VerifyState(string p,string state,string hash)
        {
            if(state=="NEW") Need(!File.Exists(p)&&!Directory.Exists(p),"New path now exists: "+p);
            else if(state=="EXISTING_DIRECTORY") Need(Directory.Exists(p),"Directory changed: "+p);
            else if(state=="IDENTICAL") Need(File.Exists(p)&&Hash(p)==hash,"Existing bytes changed: "+p);
            else throw new InvalidOperationException("Conflicting or unknown path state: "+p);
        }
        static void Validate(Report r)
        {
            Need(r!=null&&r.version==Version&&Array.IndexOf(Modules,r.module)>=0&&r.conflicts==0&&r.records>0&&r.rows!=null&&r.rows.Length==r.records,"Preflight must be conflict-free and match supported release");
            Need(string.Equals(Path.GetFullPath(r.project).TrimEnd('\\','/'),Root.TrimEnd('\\','/'),StringComparison.OrdinalIgnoreCase),"Report belongs to another project");
            string expected=Path.Combine(Folder,"Cache","Firebase"+r.module+"_"+Version+".unitypackage");
            Need(string.Equals(Path.GetFullPath(r.archive),expected,StringComparison.OrdinalIgnoreCase)&&File.Exists(expected)&&Hash(expected)==r.archiveSha256,"Archive missing or changed; re-run preflight");
            Need(VersionReady(),"Firebase version or install method changed");
            int i=Array.IndexOf(Modules,r.module); Need(!FindType(Types[i]),"Module type already exists; do not reinstall");
            Need(PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android)=="com.sarabix.spark","Unexpected Android package");
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase); bool marker=false;
            foreach(Row row in r.rows) {
                Need(row!=null&&seen.Add(row.path)&&Regex.IsMatch(row.guid??"",@"^[a-f0-9]{32}$"),"Invalid preflight row");
                string p=SafePath(row.path); string meta=SafePath(row.path+".meta");
                VerifyState(p,row.asset,row.assetSha256); VerifyState(meta,row.metadata,row.metaSha256);
                string existing=AssetDatabase.GUIDToAssetPath(row.guid);
                Need(string.IsNullOrEmpty(existing)||string.Equals(existing,row.path,StringComparison.OrdinalIgnoreCase),"GUID already belongs to "+existing);
                if(Path.GetFileName(row.path).Equals("Firebase"+r.module+"_version-14.2.0_manifest.txt",StringComparison.OrdinalIgnoreCase)) marker=true;
            }
            Need(marker,"Module version marker missing");
        }
        void PickReport()
        {
            Directory.CreateDirectory(Folder); string p=EditorUtility.OpenFilePanel("Choose module preflight JSON",Folder,"json"); if(string.IsNullOrEmpty(p))return;
            report=null;selectedReport="";backup=false;
            Need(new FileInfo(p).Length<=16*1024*1024,"Report too large"); var candidate=JsonUtility.FromJson<Report>(File.ReadAllText(p));
            report=candidate; selectedReport=p;
            status=candidate==null?"Invalid report":candidate.module+" / "+candidate.records+" records / "+candidate.conflicts+" conflicts";
        }
        void Import()
        {
            Need(!Busy&&!File.Exists(Pending)&&!File.Exists(Path.Combine(Root,"Reports","SparkGlobalServices","SdkCommanderV101","PendingIap.json")),"Another operation is pending; review it first");
            Need(backup,"Confirm complete project backup"); Validate(report);
            if(!EditorUtility.DisplayDialog("Approve single SDK import","Import official Firebase "+report.module+" 14.2.0? Unity will show its import selection dialog. Inspect the selection. No automatic next import.","Continue","Cancel"))return;
            Validate(report); Need(!Busy&&!File.Exists(Pending),"Unity became busy");
            Need(!File.Exists(Errors),"Unreviewed compilation error journal");
            WriteNew(Pending,JsonUtility.ToJson(new Journal { module=report.module,archive=report.archive,archiveSha256=report.archiveSha256,reportPath=selectedReport,startedUtc=DateTime.UtcNow.ToString("o") },true));
            backup=false;review=false;status="Import started. Review Unity Console and pending journal before continuing.";
            AssetDatabase.ImportPackage(report.archive,true);
        }
        void Review()
        {
            Need(!Busy&&File.Exists(Pending)&&review,"Review Console and confirm import finished first");
            var j=JsonUtility.FromJson<Journal>(File.ReadAllText(Pending)); int i=Array.IndexOf(Modules,j.module);
            bool ok=i>=0&&FindType(Types[i])&&VersionReady()&&!File.Exists(Errors);
            string result=ok?"EDITOR_TYPE_CONFIRMED_OPERATOR_REVIEW":"FAILED_OR_UNCONFIRMED";
            if(!EditorUtility.DisplayDialog("Archive import review",result+". This does not establish runtime readiness. If failed, reconcile or restore the full backup before further imports.","Archive review","Keep pending"))return;
            string stamp=Stamp(); WriteNew(Path.Combine(Folder,"Review_"+stamp+".txt"),result+Environment.NewLine+File.ReadAllText(Pending));
            if(File.Exists(Errors))File.Move(Errors,Path.Combine(Folder,"CompilationErrors_"+stamp+".txt"));
            File.Move(Pending,Path.Combine(Folder,"Reviewed_"+stamp+".json")); status=result;review=false;report=null;
        }
        void Try(Action a) { try { a(); } catch(Exception ex) { status=ex.Message; } }
        void OnInspectorUpdate() { Repaint(); }
        void OnGUI()
        {
            GUILayout.Label("SPARK ABSOLUTE // SDK AUTO INTEGRATION",new GUIStyle(EditorStyles.boldLabel){fontSize=20});
            EditorGUILayout.LabelField("V10.1.3 / FIREBASE 14.2.0 / LOCAL INTEGRATION",EditorStyles.miniLabel);
            EditorGUILayout.HelpBox("One module per approval. No automatic overwrite, build, service initialization or define activation.",MessageType.Info);
            using(new EditorGUILayout.HorizontalScope()) {
                using(new EditorGUI.DisabledScope(Busy)) { if(GUILayout.Button("Inspect SDKs",GUILayout.Height(29)))Try(()=>{evidence=Scan();status=evidence.versionEvidence;}); }
                using(new EditorGUI.DisabledScope(evidence==null)) { if(GUILayout.Button("Export evidence",GUILayout.Height(29)))Try(()=>{WriteNew(Path.Combine(Folder,"AutoSdkAudit_"+Stamp()+".json"),JsonUtility.ToJson(evidence,true));status="Evidence saved";}); }
                if(GUILayout.Button("Open reports",GUILayout.Height(29)))Try(()=>{Directory.CreateDirectory(Folder);EditorUtility.RevealInFinder(Folder);});
            }
            EditorGUILayout.HelpBox(status,MessageType.None);
            tab=GUILayout.Toolbar(tab,new string[]{"Queue","Platform evidence","Recovery"});scroll=EditorGUILayout.BeginScrollView(scroll);
            if(tab==0) {
                foreach(string m in Modules) { using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) { EditorGUILayout.LabelField(m+" / "+Version,EditorStyles.boldLabel);EditorGUILayout.LabelField(FindType(Types[Array.IndexOf(Modules,m)])?"EDITOR TYPE FOUND":"PENDING"); } }
                EditorGUILayout.HelpBox("Run Download-Firebase.cmd or Inspect-Cache.cmd from the extracted kit. Choose one freshly generated preflight report. Any conflict stops this importer; inspect vendor selection manually instead.",MessageType.Warning);
                if(GUILayout.Button("Choose preflight JSON"))Try(PickReport);
                if(report!=null) { EditorGUILayout.LabelField(report.module+" / "+report.records+" records / "+report.conflicts+" conflicts"); foreach(Row r in report.rows??Array.Empty<Row>()) if(r.asset=="CONFLICT"||r.metadata=="CONFLICT") EditorGUILayout.LabelField(r.path,EditorStyles.wordWrappedMiniLabel); }
                backup=EditorGUILayout.ToggleLeft("Full project backup made and vendor archive reviewed",backup);
                using(new EditorGUI.DisabledScope(Busy||!backup||report==null||report.conflicts!=0||File.Exists(Pending))) if(GUILayout.Button("Validate again and open Unity import"))Try(Import);
            } else if(tab==1) {
                if(evidence==null)EditorGUILayout.HelpBox("Run Inspect SDKs first.",MessageType.None);
                else { EditorGUILayout.LabelField(evidence.versionEvidence);foreach(string m in evidence.modules)EditorGUILayout.LabelField(m);foreach(PluginRow p in evidence.plugins){using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox)){EditorGUILayout.LabelField(p.path,EditorStyles.wordWrappedMiniLabel);EditorGUILayout.LabelField("Editor: "+p.editor+" / Android: "+p.android+" / iOS: "+p.ios+" / Any: "+p.any);}} }
            } else {
                EditorGUILayout.HelpBox("Pending review survives domain reload. Compilation errors observed while pending are recorded. Always inspect Console; an absent error log is not proof of compilation success. Restore full backup manually if necessary.",MessageType.Warning);
                EditorGUILayout.LabelField(File.Exists(Pending)?"Import pending review":"No pending import"); if(File.Exists(Pending))EditorGUILayout.LabelField(File.ReadAllText(Pending),EditorStyles.wordWrappedMiniLabel);
                review=EditorGUILayout.ToggleLeft("Import finished; I inspected the Unity Console",review);
                using(new EditorGUI.DisabledScope(Busy||!File.Exists(Pending)||!review))if(GUILayout.Button("Inspect and archive pending review"))Try(Review);
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
