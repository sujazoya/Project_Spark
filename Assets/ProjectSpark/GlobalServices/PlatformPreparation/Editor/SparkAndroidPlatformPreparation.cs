using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.PackageManager;
using UnityEngine;

namespace ProjectSpark.GlobalServices.PlatformPreparation
{
    public sealed class SparkAndroidPlatformPreparation : EditorWindow
    {
        const string AndroidNs = "http://schemas.android.com/apk/res/android";
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        static string ReportDir => Path.Combine(Root,"Reports","SparkGlobalServices","PlatformPreparation");
        static string BackupDir => Path.Combine(Root,"SparkLocalBackups","PlatformPreparation");
        static string TransactionPath => Path.Combine(BackupDir,"ActiveIdentityTransaction.json");
        static string CurrentId => PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
        static int CurrentTarget => (int)PlayerSettings.Android.targetSdkVersion;
        static int CurrentMin => (int)PlayerSettings.Android.minSdkVersion;
        [Serializable] sealed class Transaction { public string beforeId, afterId, createdUtc; public int beforeTarget, afterTarget; }
        string proposed = "com.projectspark.game", sdkRoot = "", status = "No audit run in this window.", audience = "Not decided", environment = "Development";
        int proposedTarget = 36;
        bool confirmedIdentity, confirmedTarget;
        Vector2 scroll;
        [MenuItem("Project Spark/Global Services/Android Platform Preparation")]
        public static void Open() => GetWindow<SparkAndroidPlatformPreparation>("Spark Android Platform");
        void OnEnable() { sdkRoot = DiscoverSdk(); }
        static string DiscoverSdk()
        {
            try {
                foreach(var a in AppDomain.CurrentDomain.GetAssemblies()) {
                    var t = a.GetType("UnityEditor.Android.AndroidExternalToolsSettings",false);
                    var p = t?.GetProperty("sdkRootPath",System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static);
                    var s = p?.GetValue(null) as string; if(!string.IsNullOrWhiteSpace(s) && Directory.Exists(s)) return s;
                }
            } catch { /* fallback candidates, never claim resolved */ }
            foreach(var s in new[]{ Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT"), Environment.GetEnvironmentVariable("ANDROID_HOME"), Path.Combine(EditorApplication.applicationContentsPath,"PlaybackEngines","AndroidPlayer","SDK") })
                if(!string.IsNullOrWhiteSpace(s) && Directory.Exists(s)) return s;
            return "";
        }
        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            var heading = new GUIStyle(EditorStyles.boldLabel){fontSize=19}; heading.normal.textColor = EditorGUIUtility.isProSkin ? new Color(.4f,.85f,1f) : new Color(.03f,.35f,.48f);
            GUILayout.Label("SPARK // ANDROID PLATFORM V1.5",heading);
            EditorGUILayout.HelpBox("Editor-only. No SDK installation, external authentication, player build or runtime activation.",MessageType.Info);
            EditorGUILayout.LabelField("Current package",CurrentId);
            EditorGUILayout.LabelField("Current API",$"Minimum {CurrentMin} / Target {PlayerSettings.Android.targetSdkVersion}");
            EditorGUILayout.LabelField("Custom signing",PlayerSettings.Android.useCustomKeystore ? "Configured flag only" : "Not configured");
            EditorGUILayout.Space();
            GUILayout.Label("01 / Identity & target",EditorStyles.boldLabel);
            proposed = EditorGUILayout.TextField("Proposed package",proposed);
            proposedTarget = EditorGUILayout.IntField("Proposed target API",proposedTarget);
            sdkRoot = EditorGUILayout.TextField("SDK candidate folder",sdkRoot);
            if(GUILayout.Button("Choose SDK folder")) { var selected = EditorUtility.OpenFolderPanel("Android SDK",sdkRoot,""); if(!string.IsNullOrEmpty(selected)) sdkRoot=selected; }
            confirmedIdentity = EditorGUILayout.ToggleLeft("I verified the intended package with Play Console (or this is a new unpublished identity).",confirmedIdentity);
            confirmedTarget = EditorGUILayout.ToggleLeft("I verified the SDK folder and approve the explicit target API.",confirmedTarget);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !confirmedIdentity || !confirmedTarget || File.Exists(TransactionPath)))
                if(GUILayout.Button("Apply approved package + target (backup first)")) RunAction(Apply);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(TransactionPath))) {
                if(GUILayout.Button("Rollback active identity transaction")) RunAction(Rollback);
                if(GUILayout.Button("Accept / archive active transaction")) RunAction(Accept);
            }
            EditorGUILayout.Space(); GUILayout.Label("02 / Read-only platform audit",EditorStyles.boldLabel);
            var environments=new[]{"Development","Staging","Production"};
            environment=environments[EditorGUILayout.Popup("Planning environment",Math.Max(0,Array.IndexOf(environments,environment)),environments)];
            audience= new[]{"Not decided","Adults only","General audience (review minors)","Includes children (Families review)"}[EditorGUILayout.Popup("Audience planning",Array.IndexOf(new[]{"Not decided","Adults only","General audience (review minors)","Includes children (Families review)"},audience),new[]{"Not decided","Adults only","General audience (review minors)","Includes children (Families review)"})];
            EditorGUILayout.HelpBox("Planning selections are report notes, not privacy consent or runtime environment switches.",MessageType.None);
            if(GUILayout.Button("Run full read-only Android audit")) RunAction(Audit);
            if(GUILayout.Button("Run V1.5 rule self-tests")) RunAction(Tests);
            if(GUILayout.Button("Open audit report folder")) { Directory.CreateDirectory(ReportDir); EditorUtility.RevealInFinder(ReportDir); }
            GUILayout.Label("03 / Manual external setup",EditorStyles.boldLabel);
            if(GUILayout.Button("Open Google Play Console")) Application.OpenURL("https://play.google.com/console/");
            if(GUILayout.Button("Open Firebase Console")) Application.OpenURL("https://console.firebase.google.com/");
            if(GUILayout.Button("Open AdMob Console")) Application.OpenURL("https://admob.google.com/");
            if(GUILayout.Button("Open Google Cloud Console")) Application.OpenURL("https://console.cloud.google.com/");
            EditorGUILayout.HelpBox(status,MessageType.Info); EditorGUILayout.EndScrollView();
        }
        void RunAction(Action action) { try { action(); } catch(Exception ex) { status="Operation failed: "+ex.GetType().Name+". Inspect local project settings and transaction status; no credentials were logged."; Debug.LogWarning("[Spark Platform] "+status); } }
        static bool PlatformInstalled(string root,int api) => !string.IsNullOrEmpty(root) && File.Exists(Path.Combine(root,"platforms","android-"+api,"android.jar"));
        static void SetIdentity(string id,int target) { PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,id); PlayerSettings.Android.targetSdkVersion=(AndroidSdkVersions)target; AssetDatabase.SaveAssets(); if(!SparkAndroidPreparationRules.SameIdentity(CurrentId,CurrentTarget,id,target)) throw new InvalidOperationException("Readback mismatch"); }
        static Transaction ReadTransaction() { var t=JsonUtility.FromJson<Transaction>(File.ReadAllText(TransactionPath)); if(t==null || !SparkAndroidPreparationRules.ValidPackage(t.beforeId) || !SparkAndroidPreparationRules.ValidPackage(t.afterId) || !Enum.IsDefined(typeof(AndroidSdkVersions),t.beforeTarget) || !Enum.IsDefined(typeof(AndroidSdkVersions),t.afterTarget)) throw new InvalidDataException(); return t; }
        static void Archive(string prefix) => File.Move(TransactionPath,Path.Combine(BackupDir,prefix+"_"+Guid.NewGuid().ToString("N")+".json"));
        void Apply()
        {
            if(!confirmedIdentity || !confirmedTarget || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || File.Exists(TransactionPath)) throw new InvalidOperationException();
            if(!SparkAndroidPreparationRules.ValidPackage(proposed) || SparkAndroidPreparationRules.IsTemplate(proposed) || !SparkAndroidPreparationRules.ValidPackage(CurrentId) || !SparkAndroidPreparationRules.ValidTarget(proposedTarget,CurrentMin) || !Enum.IsDefined(typeof(AndroidSdkVersions),proposedTarget) || !PlatformInstalled(sdkRoot,proposedTarget)) { status="Blocked: invalid identity, target enum or missing SDK platform android.jar."; return; }
            if(SparkAndroidPreparationRules.SameIdentity(CurrentId,CurrentTarget,proposed,proposedTarget)) { status="Already configured; no changes."; return; }
            // Do not silently break an existing Firebase configuration.
            foreach(var asset in AssetDatabase.GetAllAssetPaths()) if(asset.StartsWith("Assets/",StringComparison.Ordinal) && Path.GetFileName(asset).Equals("google-services.json",StringComparison.OrdinalIgnoreCase)) {
                if(SparkAndroidPreparationRules.FirebaseMatch(File.ReadAllText(Path.Combine(Root,asset)),proposed)!="MATCH") { status="Blocked: an imported Firebase configuration does not match proposed identity. Resolve it manually first."; return; }
            }
            if(!EditorUtility.DisplayDialog("Approve Android identity change",$"{CurrentId} → {proposed}\nTarget {CurrentTarget} → {proposedTarget}\nChanging package identity can separate existing installed apps and local data. No credentials will be changed.","Apply","Cancel")) return;
            Directory.CreateDirectory(BackupDir);
            var t=new Transaction{beforeId=CurrentId,beforeTarget=CurrentTarget,afterId=proposed,afterTarget=proposedTarget,createdUtc=DateTime.UtcNow.ToString("o")};
            using(var stream=new FileStream(TransactionPath,FileMode.CreateNew,FileAccess.Write,FileShare.None)) using(var writer=new StreamWriter(stream)) writer.Write(JsonUtility.ToJson(t,true));
            try { SetIdentity(t.afterId,t.afterTarget); } catch { try { SetIdentity(t.beforeId,t.beforeTarget); Archive("FailedRestored"); } catch { /* leave transaction for manual recovery */ } throw; }
            confirmedIdentity=confirmedTarget=false; status="Applied and read back. Active transaction retained for rollback. Run audit.";
        }
        void Rollback()
        {
            var t=ReadTransaction(); if(!SparkAndroidPreparationRules.SameIdentity(CurrentId,CurrentTarget,t.afterId,t.afterTarget)) { status="Rollback blocked: current settings differ from the applied transaction. Inspect local backup; do not overwrite newer changes."; return; }
            if(!EditorUtility.DisplayDialog("Restore previous Android identity","Restore only the previous package and target API?","Restore","Cancel")) return;
            SetIdentity(t.beforeId,t.beforeTarget); Archive("RolledBack"); status="Previous package and target restored and verified.";
        }
        void Accept() { var t=ReadTransaction(); if(!SparkAndroidPreparationRules.SameIdentity(CurrentId,CurrentTarget,t.afterId,t.afterTarget)) { status="Cannot accept: current settings differ."; return; } if(EditorUtility.DisplayDialog("Archive transaction","Accept current identity? The backup remains on disk; one-click rollback will no longer be available.","Archive","Cancel")) { Archive("Accepted");status="Accepted; local backup retained."; } }
        static string Physical(string asset) { if(asset.StartsWith("Assets/",StringComparison.Ordinal)) return Path.Combine(Root,asset); if(asset.StartsWith("Packages/",StringComparison.Ordinal)) { var p=PackageInfo.FindForAssetPath(asset); if(p!=null && asset.StartsWith(p.assetPath+"/",StringComparison.Ordinal)) return Path.Combine(p.resolvedPath,asset.Substring(p.assetPath.Length+1)); } return null; }
        static string Csv(string s) { s=(s??"").Replace("\r"," ").Replace("\n"," "); if(s.Length>0 && "=+-@\t".IndexOf(s[0])>=0) s="'"+s; return "\""+s.Replace("\"","\"\"")+"\""; }
        static void Row(StringBuilder b,params string[] cells) { for(int i=0;i<cells.Length;i++){if(i>0)b.Append(','); b.Append(Csv(cells[i]));}b.AppendLine(); }
        static void Write(string name,string value) { Directory.CreateDirectory(ReportDir); File.WriteAllText(Path.Combine(ReportDir,name),value,new UTF8Encoding(false)); }
        void Audit()
        {
            var checks=new StringBuilder("Check,State,Observation\n"); var inv=new StringBuilder("Kind,AssetOrPackage,Observation\n"); var manifest=new StringBuilder("Asset,Kind,Name,Observation\n");
            Row(checks,"Android identity", SparkAndroidPreparationRules.ValidPackage(CurrentId)&&!SparkAndroidPreparationRules.IsTemplate(CurrentId)?"PASS":"BLOCKER",CurrentId);
            Row(checks,"Target SDK",SparkAndroidPreparationRules.ValidTarget(CurrentTarget,CurrentMin)?"PASS":"REVIEW",PlayerSettings.Android.targetSdkVersion.ToString()+"; final merged target unverified");
            Row(checks,"Candidate SDK platform",PlatformInstalled(sdkRoot,Math.Max(CurrentTarget,36))?"FOUND":"REVIEW","android.jar presence only; actual Unity resolved SDK not certified");
            Row(checks,"Minimum SDK","NOTE",CurrentMin.ToString()+"; provider SDK minimums not checked");
            Row(checks,"SDK build-tools",!string.IsNullOrEmpty(sdkRoot)&&Directory.Exists(Path.Combine(sdkRoot,"build-tools"))?"FOUND":"REVIEW","Directory presence only");
            Row(checks,"SDK platform-tools",!string.IsNullOrEmpty(sdkRoot)&&(File.Exists(Path.Combine(sdkRoot,"platform-tools","adb.exe"))||File.Exists(Path.Combine(sdkRoot,"platform-tools","adb")))?"FOUND":"REVIEW","adb presence only; not executed");
            Row(checks,"Active platform",EditorUserBuildSettings.activeBuildTarget==BuildTarget.Android?"PASS":"REVIEW",EditorUserBuildSettings.activeBuildTarget.ToString());
            Row(checks,"Scripting backend",PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android)==ScriptingImplementation.IL2CPP?"PASS":"REVIEW",PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android).ToString());
            Row(checks,"ARM64",(PlayerSettings.Android.targetArchitectures & AndroidArchitecture.ARM64)!=0?"PASS":"REVIEW",PlayerSettings.Android.targetArchitectures.ToString());
            Row(checks,"Custom keystore flag",PlayerSettings.Android.useCustomKeystore?"REVIEW":"BLOCKER","Certificate, alias and password not verified or exported");
            Row(checks,"Audience",audience=="Not decided"?"BLOCKER":"REVIEW",audience+"; no consent or policy certification");
            Row(checks,"Planning environment","NOTE",environment+"; not a runtime switch");
            Row(checks,"Play Console registration","UNVERIFIED","Confirm package ownership and Play app signing in console");
            int configs=0,matches=0,manifestCount=0,gradleCount=0,errors=0;
            foreach(var p in PackageInfo.GetAllRegisteredPackages()) Row(inv,"UPM",p.name,p.version);
            foreach(var a in AssetDatabase.GetAllAssetPaths()) {
                var name=Path.GetFileName(a); if(string.IsNullOrEmpty(name))continue;
                bool config=name.Equals("google-services.json",StringComparison.OrdinalIgnoreCase), xml=name.Equals("AndroidManifest.xml",StringComparison.OrdinalIgnoreCase), gradle=name.EndsWith(".gradle",StringComparison.OrdinalIgnoreCase)||name.EndsWith(".gradle.kts",StringComparison.OrdinalIgnoreCase)||name.Equals("gradleTemplate.properties",StringComparison.OrdinalIgnoreCase), plugin=name.EndsWith(".aar",StringComparison.OrdinalIgnoreCase)||name.EndsWith(".jar",StringComparison.OrdinalIgnoreCase)||name.EndsWith("Dependencies.xml",StringComparison.OrdinalIgnoreCase);
                if(!config&&!xml&&!gradle&&!plugin)continue;
                try {
                    var path=Physical(a); if(path==null||!File.Exists(path)) { Row(inv,"Unresolved",a,"Not inspected");errors++;continue; }
                    if(config){configs++; var result=SparkAndroidPreparationRules.FirebaseMatch(File.ReadAllText(path),CurrentId); if(result=="MATCH")matches++; Row(inv,"Firebase config",a,result);}
                    if(xml){manifestCount++;using(var reader=File.OpenText(path)){var doc=SparkAndroidPreparationRules.ReadManifest(reader);foreach(XmlNode n in doc.SelectNodes("/manifest/uses-permission|/manifest/uses-permission-sdk-23|/manifest/uses-sdk|/manifest/application/activity|/manifest/application/service|/manifest/application/receiver|/manifest/application/provider")) { var e=(XmlElement)n; var label=e.GetAttribute("name",AndroidNs); if(e.Name=="uses-sdk") label="min="+e.GetAttribute("minSdkVersion",AndroidNs)+" target="+e.GetAttribute("targetSdkVersion",AndroidNs); Row(manifest,a,e.Name,label,"exported="+e.GetAttribute("exported",AndroidNs)); }} }
                    if(gradle){gradleCount++;Row(inv,"Gradle template",a,"Presence only; dependency resolution and merge unverified");}
                    if(plugin)Row(inv,"Android dependency candidate",a,"Presence only; archive contents not inspected");
                }catch(Exception ex){errors++;Row(inv,"Inspection error",a,ex.GetType().Name);}
            }
            Row(checks,"Firebase configuration",configs==0?"NOT_FOUND":configs==matches&&configs==1?"MATCH":"REVIEW",$"Found {configs}; matching {matches}; Firebase not initialized");
            Row(checks,"Manifest source inventory","REVIEW",$"{manifestCount} XML files; merged manifest and AAR manifests not inspected");
            Row(checks,"Gradle source inventory","REVIEW",$"{gradleCount} templates; no Gradle invocation");
            Row(checks,"Inspection errors",errors==0?"PASS":"REVIEW",errors.ToString());
            Row(checks,"Live service verification","NOT_RUN","No SDK initialization or network calls");
            Write("AndroidReadiness.csv",checks.ToString()); Write("AndroidDependencyInventory.csv",inv.ToString()); Write("ManifestSourceInventory.csv",manifest.ToString());
            status="Audit reports written. This is source readiness only, not build or production certification.";
        }
        static void Assert(bool condition,string label,StringBuilder b,ref int pass,ref int fail){if(condition){pass++;b.AppendLine("PASS "+label);}else{fail++;b.AppendLine("FAIL "+label);}}
        void Tests()
        {
            int pass=0,fail=0;var b=new StringBuilder();
            Assert(SparkAndroidPreparationRules.ValidPackage("com.projectspark.game"),"valid package",b,ref pass,ref fail);
            Assert(!SparkAndroidPreparationRules.ValidPackage("com.bad-name"),"reject hyphen",b,ref pass,ref fail);
            Assert(!SparkAndroidPreparationRules.ValidPackage("com..game"),"reject empty segment",b,ref pass,ref fail);
            Assert(!SparkAndroidPreparationRules.ValidPackage("com.7game"),"reject digit prefix",b,ref pass,ref fail);
            Assert(SparkAndroidPreparationRules.IsTemplate("com.UnityTechnologies.com.unity.template.urpblank"),"template identity",b,ref pass,ref fail);
            Assert(SparkAndroidPreparationRules.ValidTarget(36,25),"target policy",b,ref pass,ref fail);
            Assert(!SparkAndroidPreparationRules.ValidTarget(35,25),"reject target below policy",b,ref pass,ref fail);
            Assert(!SparkAndroidPreparationRules.ValidTarget(36,37),"reject target below minimum",b,ref pass,ref fail);
            Assert(!SparkAndroidPreparationRules.SameIdentity("com.a",36,"com.b",36),"detect identity drift",b,ref pass,ref fail);
            Assert(!SparkAndroidPreparationRules.SameIdentity("com.a",36,"com.a",35),"detect target drift",b,ref pass,ref fail);
            const string json="{\"client\":[{\"client_info\":{\"android_client_info\":{\"package_name\":\"com.projectspark.game\"}}}]}";
            Assert(SparkAndroidPreparationRules.FirebaseMatch(json,"com.projectspark.game")=="MATCH","Firebase matching",b,ref pass,ref fail);
            Assert(SparkAndroidPreparationRules.FirebaseMatch(json,"com.other.game")=="MISMATCH","Firebase mismatch",b,ref pass,ref fail);
            Assert(SparkAndroidPreparationRules.FirebaseMatch("{}","com.other.game")=="INVALID_OR_NO_CLIENTS","missing clients",b,ref pass,ref fail);
            bool rejected=false;try{using(var r=new StringReader("<!DOCTYPE manifest [<!ENTITY x SYSTEM 'file:///secret'>]><manifest>&x;</manifest>"))SparkAndroidPreparationRules.ReadManifest(r);}catch(XmlException){rejected=true;}
            Assert(rejected,"reject XML DTD",b,ref pass,ref fail);
            using(var r=new StringReader("<manifest xmlns:android='http://schemas.android.com/apk/res/android'><uses-permission android:name='android.permission.INTERNET'/></manifest>")) Assert(SparkAndroidPreparationRules.ReadManifest(r).SelectNodes("/manifest/uses-permission").Count==1,"read permission",b,ref pass,ref fail);
            b.AppendLine($"Total {pass} passed / {fail} failed. No project mutations tested.");Write("PlatformTests.txt",b.ToString()); status=$"Rule tests: {pass} passed, {fail} failed.";
        }
    }
}
