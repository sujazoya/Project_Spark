using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Xml;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace ProjectSpark.GlobalServices.SDKCertification
{
    // Read-only Editor evidence. Never constructs an SDK object or requests a build/resolve.
    public sealed class SparkSdkCertificationWindow : EditorWindow
    {
        const string Modern = "com.unity.external-dependency-manager";
        const string Legacy = "Assets/ExternalDependencyManager/Editor/";
        static readonly string[][] Catalog = {
            new[]{"Firebase Core","com.google.firebase.app","Firebase.FirebaseApp","14.2.0","FirebaseApp"},
            new[]{"Firebase Auth","com.google.firebase.auth","Firebase.Auth.FirebaseAuth","14.2.0","FirebaseAuth"},
            new[]{"Firestore","com.google.firebase.firestore","Firebase.Firestore.FirebaseFirestore","14.2.0","FirebaseFirestore"},
            new[]{"App Check","com.google.firebase.app-check","Firebase.AppCheck.FirebaseAppCheck","14.2.0","FirebaseAppCheck"},
            new[]{"Analytics","com.google.firebase.analytics","Firebase.Analytics.FirebaseAnalytics","14.2.0","FirebaseAnalytics"},
            new[]{"Crashlytics","com.google.firebase.crashlytics","Firebase.Crashlytics.Crashlytics","14.2.0","FirebaseCrashlytics"},
            new[]{"Remote Config","com.google.firebase.remote-config","Firebase.RemoteConfig.FirebaseRemoteConfig","14.2.0","FirebaseRemoteConfig"},
            new[]{"Play Games","com.google.play.games","GooglePlayGames.PlayGamesPlatform","2.3.0",""},
            new[]{"Play Integrity V2","com.google.play.integrity","Google.Play.Integrity.StandardIntegrityManagerV2","2.0.0",""},
            new[]{"Unity IAP 5","com.unity.purchasing","UnityEngine.Purchasing.StoreController","5.6.2",""},
            new[]{"Mobile Ads","com.google.ads.mobile","GoogleMobileAds.Api.MobileAds","11.5.0","GoogleMobileAds"},
            new[]{"UMP","com.google.ads.mobile","GoogleMobileAds.Ump.Api.ConsentInformation","11.5.0","GoogleMobileAds"}
        };
        static readonly string[] Protected = {"SPARK_IDENTITY_FIREBASE_PGS","SPARK_GUARDIAN_SDK","SPARK_COMMERCE_IAP5","SPARK_ADMOB_TEST","SPARK_LIVE_REMOTE_CONFIG"};
        static readonly string[] EdmFiles = {"Google.VersionHandler.dll","1.2.190/Google.VersionHandlerImpl.dll","1.2.190/Google.JarResolver.dll","1.2.190/Google.IOSResolver.dll","1.2.190/Google.PackageManagerResolver.dll"};
        [Serializable] public class Sdk { public string name, package, expectedType, expectedVersion, observedVersion, versionEvidence, assembly, state; public bool typeFound; }
        [Serializable] public class Plugin { public string path, basename, guid, kind, importer, editorCpu, androidCpu; public bool flagsKnown, editor, android, any; public long bytes; }
        [Serializable] public class Coordinate { public string source, groupArtifact, version; }
        [Serializable] public class Fingerprint { public string path, sha256; public bool present; }
        [Serializable] public class PackageVersion { public string name, version; }
        [Serializable] public class Report {
            public string schema="spark.sdk.certification.v1019", generatedUtc, unity, androidIdentifier, target, scriptingBackend, architectures, editorState;
            public string authority="LOCAL_EVIDENCE_ONLY", production="BLOCKED", device="NOT_VERIFIED", androidResolution="NOT_INDEPENDENTLY_VERIFIED", gradleGraph="NOT_EVALUATED";
            public bool buildPerformed, sdkInitialized, definesChanged, compilationFailed, modernEdmRegistered, modernEdmManifest, modernEdmLock, legacyEdmUpm, legacyEdmFilesPresent;
            public int detected, total=12, minApi, targetApi, assetPaths;
            public string localDecision;
            public List<Sdk> sdks=new List<Sdk>(); public List<Plugin> plugins=new List<Plugin>();
            public List<Coordinate> coordinates=new List<Coordinate>(); public List<Fingerprint> fingerprints=new List<Fingerprint>();
            public List<PackageVersion> packages=new List<PackageVersion>();
            public List<string> blockers=new List<string>(), review=new List<string>(), notes=new List<string>(), defines=new List<string>(), edmFiles=new List<string>();
        }
        [Serializable] class PackageJson { public string name, version; }
        static string Root { get { return Path.GetFullPath(Path.Combine(Application.dataPath,"..")); } }
        static string Folder { get { return Path.Combine(Root,"Reports/SparkGlobalServices/SdkCertificationV1019"); } }
        static bool Busy { get { return EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode; } }
        Report report; Vector2 scroll; int tab; string status="Run a fresh certification scan.";
        [MenuItem("Project Spark/Global Services/Final SDK Commander V10.1.9")]
        static void Open() { var w=GetWindow<SparkSdkCertificationWindow>(); w.titleContent=new GUIContent("SDK Certification 10.1.9"); w.minSize=new Vector2(710,470); w.Show(); }
        static string Hash(string path) { using(var sha=SHA256.Create()) using(var f=File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant(); }
        static bool HasKey(string path,string key) { if(!File.Exists(path)) return false; return Regex.IsMatch(File.ReadAllText(path),"\""+Regex.Escape(key)+"\"\\s*:"); }
        static string Physical(string path,Dictionary<string,PackageInfo> pkgs) {
            if(path.StartsWith("Assets/",StringComparison.Ordinal)) return Path.Combine(Root,path);
            if(path.StartsWith("Packages/",StringComparison.Ordinal)) {
                int slash=path.IndexOf('/',9); if(slash<0) return null;
                PackageInfo p; if(pkgs.TryGetValue(path.Substring(9,slash-9),out p)) return Path.Combine(p.resolvedPath,path.Substring(slash+1));
            } return null;
        }
        static void FingerprintFile(Report r,string relative) { string f=Path.Combine(Root,relative); bool exists=File.Exists(f); r.fingerprints.Add(new Fingerprint{path=relative,present=exists,sha256=exists?Hash(f):""}); }
        static void ReadCoordinate(Report r,string path,string physical) {
            if(physical==null||!File.Exists(physical)) { r.review.Add("Dependency XML not readable: "+path);return; }
            try { var settings=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=2000000};
                using(var reader=XmlReader.Create(physical,settings)) while(reader.Read()) if(reader.NodeType==XmlNodeType.Element&&reader.LocalName=="androidPackage") {
                    string spec=reader.GetAttribute("spec")??""; var parts=spec.Split(':');
                    if(parts.Length<3||string.IsNullOrWhiteSpace(parts[0])||string.IsNullOrWhiteSpace(parts[1])||string.IsNullOrWhiteSpace(parts[2])) { r.review.Add("Unparsed Android dependency in "+path);continue; }
                    r.coordinates.Add(new Coordinate{source=path,groupArtifact=parts[0]+":"+parts[1],version=string.Join(":",parts,2,parts.Length-2)});
                }
            } catch(Exception ex) { r.review.Add("Dependency XML review: "+path+" / "+ex.GetType().Name); }
        }
        static bool IsSdkDll(string path) { string n=Path.GetFileName(path); return n.StartsWith("Firebase",StringComparison.OrdinalIgnoreCase)||n.StartsWith("Google",StringComparison.OrdinalIgnoreCase)||n.StartsWith("Unity.Purchasing",StringComparison.OrdinalIgnoreCase); }
        static string Kind(string path) { string ext=Path.GetExtension(path).ToLowerInvariant(); return ext==".dll"?"DLL":ext==".aar"?"AAR":ext==".jar"?"JAR":ext==".srcaar"?"SOURCE_AAR":ext==".androidlib"?"ANDROIDLIB":ext==".so"?"SO":""; }
        static void ReadPlugin(Report r,string path,string kind,string physical) {
            var item=new Plugin{path=path,basename=Path.GetFileName(path),kind=kind,guid=AssetDatabase.AssetPathToGUID(path),bytes=physical!=null&&File.Exists(physical)?new FileInfo(physical).Length:0,importer="NOT_PLUGIN_IMPORTER"};
            try { var pi=AssetImporter.GetAtPath(path) as PluginImporter;
                if(pi!=null) { item.importer="PluginImporter";item.any=pi.GetCompatibleWithAnyPlatform(); item.editor=item.any?!pi.GetExcludeEditorFromAnyPlatform():pi.GetCompatibleWithEditor(); item.android=item.any?!pi.GetExcludeFromAnyPlatform(BuildTarget.Android):pi.GetCompatibleWithPlatform(BuildTarget.Android); item.flagsKnown=true;try { item.editorCpu=pi.GetEditorData("CPU");item.androidCpu=pi.GetPlatformData(BuildTarget.Android,"CPU"); } catch { item.editorCpu="UNKNOWN";item.androidCpu="UNKNOWN"; } }
            } catch(Exception ex) { item.flagsKnown=false;r.review.Add("Importer read failed: "+path+" / "+ex.GetType().Name); }
            r.plugins.Add(item);
        }
        static void ReviewGroups(Report r) {
            var groups=new Dictionary<string,List<Plugin>>(StringComparer.OrdinalIgnoreCase);
            foreach(var p in r.plugins) { if(p.kind!="DLL"&&p.kind!="AAR"&&p.kind!="JAR"&&p.kind!="SO") continue; List<Plugin> list; if(!groups.TryGetValue(p.basename,out list)){list=new List<Plugin>();groups.Add(p.basename,list);} list.Add(p); }
            foreach(var pair in groups) { if(pair.Value.Count<2)continue; int ed=0,an=0,unknown=0; var paths=new List<string>(); foreach(var p in pair.Value){if(!p.flagsKnown)unknown++;if(p.flagsKnown&&p.editor)ed++;if(p.flagsKnown&&p.android)an++;paths.Add(p.path);} string line=pair.Key+" | Editor="+ed+" Android="+an+" unknown="+unknown+" | "+string.Join(" ; ",paths);
                if(ed>1||an>1||unknown>0) r.review.Add("Potential same-basename overlap (CPU/ABI or classes not evaluated): "+line); else r.notes.Add("Separate platform flags: "+line);
            }
            var versions=new Dictionary<string,HashSet<string>>(StringComparer.Ordinal); foreach(var c in r.coordinates){HashSet<string> set;if(!versions.TryGetValue(c.groupArtifact,out set)){set=new HashSet<string>();versions.Add(c.groupArtifact,set);}set.Add(c.version);}
            foreach(var v in versions) if(v.Value.Count>1)r.review.Add("Multiple declared versions (not a resolved Gradle conflict): "+v.Key+" / "+string.Join(", ",v.Value));
        }
        static Report Scan() {
            var r=new Report{generatedUtc=DateTime.UtcNow.ToString("o"),unity=Application.unityVersion,androidIdentifier=PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android),target=EditorUserBuildSettings.activeBuildTarget.ToString(),scriptingBackend=PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android).ToString(),architectures=PlayerSettings.Android.targetArchitectures.ToString(),minApi=(int)PlayerSettings.Android.minSdkVersion,targetApi=(int)PlayerSettings.Android.targetSdkVersion,compilationFailed=EditorUtility.scriptCompilationFailed,editorState="IDLE_AT_SCAN"};
            if(r.androidIdentifier!="com.sarabix.spark")r.blockers.Add("Unexpected Android application identifier.");if(r.target!="Android")r.blockers.Add("Android is not the active build target.");if(r.scriptingBackend!="IL2CPP")r.blockers.Add("Expected IL2CPP.");if(r.minApi!=25||r.targetApi!=36)r.blockers.Add("Expected explicit Android API 25 / 36.");if(r.compilationFailed)r.blockers.Add("Unity reports script compilation failure.");
            var pkgs=new Dictionary<string,PackageInfo>(StringComparer.Ordinal);foreach(var p in PackageInfo.GetAllRegisteredPackages()){pkgs[p.name]=p;r.packages.Add(new PackageVersion{name=p.name,version=p.version});}
            var paths=AssetDatabase.GetAllAssetPaths();r.assetPaths=paths.Length;var localVersions=new Dictionary<string,HashSet<string>>(StringComparer.Ordinal);
            var manifests=new Dictionary<string,HashSet<string>>(StringComparer.Ordinal);var firebaseNative=new HashSet<string>();
            foreach(var path in paths){if(!path.StartsWith("Assets/",StringComparison.Ordinal)&&!path.StartsWith("Packages/",StringComparison.Ordinal))continue;string name=Path.GetFileName(path);
                if(path.StartsWith("Assets/",StringComparison.Ordinal)&&name=="package.json"&&(path.Contains("/com.google.play.")||path.Contains("/com.google.ads.mobile/"))) { try{var p=JsonUtility.FromJson<PackageJson>(File.ReadAllText(Path.Combine(Root,path)));if(p!=null&&!string.IsNullOrEmpty(p.name)&&!string.IsNullOrEmpty(p.version)){HashSet<string> set;if(!localVersions.TryGetValue(p.name,out set)){set=new HashSet<string>();localVersions.Add(p.name,set);}set.Add(p.version);}}catch(Exception ex){r.review.Add("Local package version unreadable: "+path+" / "+ex.GetType().Name);} }
                if(path.StartsWith("Assets/",StringComparison.Ordinal)){var m=Regex.Match(name,@"^(Firebase[A-Za-z]+|GoogleMobileAds)_version-([0-9.]+)_manifest\.txt$");if(m.Success){HashSet<string> set;if(!manifests.TryGetValue(m.Groups[1].Value,out set)){set=new HashSet<string>();manifests.Add(m.Groups[1].Value,set);}set.Add(m.Groups[2].Value);} var native=Regex.Match(name,@"^FirebaseCppApp-([0-9]+)_([0-9]+)_([0-9]+)\.(dll|so|bundle)$");if(native.Success)firebaseNative.Add(native.Groups[1].Value+"."+native.Groups[2].Value+"."+native.Groups[3].Value);}
                string kind=Kind(path);if(kind!=""&&(kind!="DLL"||IsSdkDll(path))) ReadPlugin(r,path,kind,Physical(path,pkgs));
                if(name.EndsWith("Dependencies.xml",StringComparison.OrdinalIgnoreCase))ReadCoordinate(r,path,Physical(path,pkgs));
            }
            // Read the loaded Unity domain; retain reflection failures instead of swallowing them.
            Assembly[] loaded=AppDomain.CurrentDomain.GetAssemblies();
            foreach(var row in Catalog){var s=new Sdk{name=row[0],package=row[1],expectedType=row[2],expectedVersion=row[3],observedVersion="UNKNOWN",versionEvidence="No release marker",assembly="",state="TYPE_NOT_FOUND"};
                int matches=0;foreach(var a in loaded){try{var t=a.GetType(row[2],false,false);if(t!=null){matches++;s.assembly=t.Assembly.FullName;}}catch(Exception ex){r.review.Add("Type lookup "+row[0]+" / "+a.GetName().Name+" / "+ex.GetType().Name);}}
                s.typeFound=matches==1;s.state=matches==1?"EDITOR_TYPE_FOUND":matches>1?"AMBIGUOUS_TYPE":"TYPE_NOT_FOUND";if(s.typeFound)r.detected++;else r.blockers.Add(row[0]+": "+s.state);
                var evidence=new HashSet<string>();PackageInfo p;HashSet<string> values;
                if(pkgs.TryGetValue(row[1],out p)){evidence.Add(p.version);s.versionEvidence="UPM";}
                if(localVersions.TryGetValue(row[1],out values)){evidence.UnionWith(values);s.versionEvidence+=" / Assets package.json";}
                if(row[4]!=""&&manifests.TryGetValue(row[4],out values)){evidence.UnionWith(values);s.versionEvidence+=" / release manifest";}
                if(row[0]=="Firebase Core"&&firebaseNative.Count>0){evidence.UnionWith(firebaseNative);s.versionEvidence+=" / native filename";}
                if(evidence.Count==0&&s.typeFound&&(row[0]=="Mobile Ads"||row[0]=="UMP")){foreach(var a in loaded)if(a.FullName==s.assembly&&a.GetName().Version!=null)evidence.Add(a.GetName().Version.ToString(3));s.versionEvidence="Assembly version (fallback)";}
                if(evidence.Count>0)s.observedVersion=string.Join(" | ",evidence);if(evidence.Count!=1||!evidence.Contains(row[3]))r.review.Add(row[0]+": expected "+row[3]+", release evidence "+s.observedVersion);r.sdks.Add(s);
            }
            r.modernEdmRegistered=pkgs.ContainsKey(Modern);r.legacyEdmUpm=pkgs.ContainsKey("com.google.external-dependency-manager");
            r.modernEdmManifest=HasKey(Path.Combine(Root,"Packages/manifest.json"),Modern);r.modernEdmLock=HasKey(Path.Combine(Root,"Packages/packages-lock.json"),Modern);
            if(r.modernEdmRegistered||r.modernEdmManifest||r.modernEdmLock||r.legacyEdmUpm)r.blockers.Add("Unexpected UPM EDM marker; expected Assets-only legacy EDM.");
            r.legacyEdmFilesPresent=true;foreach(var f in EdmFiles){string path=Legacy+f;bool exists=File.Exists(Path.Combine(Root,path))&&File.Exists(Path.Combine(Root,path+".meta"));r.edmFiles.Add((exists?"PRESENT: ":"MISSING: ")+path);if(!exists)r.legacyEdmFilesPresent=false;}
            if(!r.legacyEdmFilesPresent)r.blockers.Add("Legacy EDM DLL or metadata missing.");
            foreach(var p in r.plugins)if(p.path.StartsWith(Legacy,StringComparison.Ordinal)&&p.kind=="DLL"&&Regex.IsMatch(p.path,@"/1\.2\.\d+/")){if(!p.path.StartsWith(Legacy+"1.2.190/",StringComparison.Ordinal))r.review.Add("Other EDM DLL version: "+p.path);}
            foreach(var name in new[]{"Google.VersionHandler","Google.VersionHandlerImpl","Google.JarResolver"}){bool found=false;foreach(var a in loaded)if(a.GetName().Name==name)found=true;r.notes.Add("EDM loaded assembly "+name+": "+found);if(name=="Google.VersionHandler"&&!found)r.review.Add("Legacy VersionHandler assembly not loaded at scan.");}
            bool hasFirebaseUpm=false;foreach(var p in pkgs.Values)if(p.name.StartsWith("com.google.firebase.",StringComparison.Ordinal))hasFirebaseUpm=true;if(hasFirebaseUpm&&Directory.Exists(Path.Combine(Root,"Assets/Firebase")))r.blockers.Add("Firebase Assets and UPM markers coexist.");
            var defines=PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android).Split(';');foreach(var d in Protected){bool enabled=Array.IndexOf(defines,d)>=0;r.defines.Add(d+": "+(enabled?"ENABLED":"DISABLED"));if(enabled)r.blockers.Add("Protected define enabled: "+d);}
            foreach(var f in new[]{"Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/ProjectSettings.asset","Assets/Plugins/Android/mainTemplate.gradle","Assets/Plugins/Android/baseProjectTemplate.gradle","Assets/Plugins/Android/settingsTemplate.gradle","Assets/Plugins/Android/launcherTemplate.gradle","Assets/Plugins/Android/gradleTemplate.properties","ProjectSettings/AndroidResolverDependencies.xml"}) FingerprintFile(r,f);
            foreach(var f in new[]{"Reports/SparkGlobalServices/SdkCommanderV101/PendingIap.json","Reports/SparkGlobalServices/SdkAutoV1013/PendingImport.json"})if(File.Exists(Path.Combine(Root,f)))r.review.Add("Pending operation record: "+f);
            r.notes.Add("Prior Firestore post-import blockers require manual reconciliation; no automatic waiver.");r.notes.Add("No Gradle graph, device, token, ad, purchase or cloud validation performed. Manual EDM Resolve evidence required.");
            ReviewGroups(r);r.localDecision=r.blockers.Count>0?"BLOCKED_LOCAL_CHECKS":r.review.Count>0?"REVIEW_REQUIRED":"EDITOR_EVIDENCE_ONLY";return r;
        }
        void Inspect(){if(Busy)return;report=null;try{report=Scan();status="Fresh scan complete. No services initialized.";}catch(Exception ex){status="Scan stopped: "+ex.GetType().Name+" / "+ex.Message;Debug.LogException(ex);}Repaint();}
        void Export(){if(Busy||report==null)return;try{report=Scan();Directory.CreateDirectory(Folder);string file=Path.Combine(Folder,"FinalSdkAudit_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,8)+".json");using(var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(stream))w.Write(JsonUtility.ToJson(report,true));status="Exported: "+file;Debug.Log("[SDK Certification] "+file);}catch(Exception ex){status="Export failed: "+ex.Message;}}
        static void Line(string value){EditorGUILayout.LabelField(value,EditorStyles.wordWrappedMiniLabel);}
        void OnGUI(){GUILayout.Label("SPARK ABSOLUTE // FINAL SDK CERTIFICATION",new GUIStyle(EditorStyles.boldLabel){fontSize=19});Line("SARABIX INTERACTIVE / V10.1.9 / EDITOR EVIDENCE ONLY");EditorGUILayout.HelpBox("Read-only inspection. No Resolve, SDK initialization, define changes, installs, player builds or production activation.",MessageType.Info);
            using(new EditorGUILayout.HorizontalScope()){using(new EditorGUI.DisabledScope(Busy)){if(GUILayout.Button("Run full scan",GUILayout.Height(32)))Inspect();using(new EditorGUI.DisabledScope(report==null)){if(GUILayout.Button("Rescan + export",GUILayout.Height(32)))Export();}}if(GUILayout.Button("Open reports",GUILayout.Height(32))){Directory.CreateDirectory(Folder);EditorUtility.RevealInFinder(Folder);}}
            Line(status);if(report==null)return;GUILayout.Label(report.detected+" / "+report.total+" SDK types | "+report.localDecision,EditorStyles.boldLabel);var rect=GUILayoutUtility.GetRect(1,18,GUILayout.ExpandWidth(true));EditorGUI.ProgressBar(rect,report.detected/12f,"Editor type availability");Line("BLOCKERS: "+report.blockers.Count+"   REVIEW: "+report.review.Count+"   PRODUCTION: BLOCKED");
            tab=GUILayout.Toolbar(tab,new[]{"SDKs","EDM / Gates","Plugins","Maven declarations","Review"});scroll=EditorGUILayout.BeginScrollView(scroll);
            if(tab==0)foreach(var s in report.sdks){using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox)){GUILayout.Label(s.name+" / "+s.state,EditorStyles.boldLabel);Line("Expected "+s.expectedVersion+" | observed "+s.observedVersion+" | "+s.versionEvidence);Line(s.expectedType+" | "+s.assembly);}}
            if(tab==1){Line("Unity "+report.unity+" | "+report.target+" | "+report.androidIdentifier+" | "+report.scriptingBackend+" | API "+report.minApi+" / "+report.targetApi+" | "+report.architectures);Line("Modern EDM registered / manifest / lock: "+report.modernEdmRegistered+" / "+report.modernEdmManifest+" / "+report.modernEdmLock);foreach(var e in report.edmFiles)Line(e);foreach(var d in report.defines)Line(d);foreach(var f in report.fingerprints)Line(f.path+" | "+(f.present?f.sha256:"ABSENT"));}
            if(tab==2)foreach(var p in report.plugins){using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox)){Line(p.path);Line(p.kind+" | "+p.importer+" | "+(p.flagsKnown?"Editor="+p.editor+" Android="+p.android+" CPU="+p.androidCpu:"FLAGS UNKNOWN")+" | bytes="+p.bytes);}}
            if(tab==3){Line("Declared versions only. No transitive Gradle graph evaluated.");foreach(var c in report.coordinates){Line(c.groupArtifact+":"+c.version);Line(c.source);}}
            if(tab==4){foreach(var b in report.blockers)EditorGUILayout.HelpBox(b,MessageType.Error);foreach(var b in report.review)EditorGUILayout.HelpBox(b,MessageType.Warning);foreach(var n in report.notes)Line(n);}
            EditorGUILayout.EndScrollView();
        }
    }
}
