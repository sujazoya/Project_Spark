using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using ProjectSpark.GlobalServices.GuardianV105;
namespace ProjectSpark.GlobalServices.RemoteConfigV109
{
    public sealed class SparkRemoteV109Window : EditorWindow
    {
        [Serializable] sealed class Check {public string name;public bool passed;}
        [Serializable] sealed class Report {public string schema="spark.remote.cert.v109",kind,status,authority="EDITOR_LOCAL_ONLY",production="BLOCKED",remoteDelivery="NOT_IMPLEMENTED",generatedUtc;public int total,passed;public Check[] checks;}
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        static string Cache => Path.Combine(Root,"Library/SparkRemoteV109/active.json");
        static string Inbox => Path.Combine(Root,"Library/SparkRemoteV109/candidate.txt");
        static string Reports => Path.Combine(Root,"Reports/SparkGlobalServices/RemoteConfigV109");
        RemoteV109State current=new RemoteV109State(); RemoteV109Config candidate;
        string cacheStatus="DEFAULTS",message="Local preview only."; bool auto; double nextPoll;
        Vector2 scroll;
        [MenuItem("Project Spark/Global Services/Remote Configuration V10.9")]
        static void Open()=>GetWindow<SparkRemoteV109Window>("Spark Remote V10.9");
        void OnEnable(){Reload();EditorApplication.update+=Tick;}
        void OnDisable(){EditorApplication.update-=Tick;}
        void Tick(){if(!auto||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.timeSinceStartup<nextPoll)return;nextPoll=EditorApplication.timeSinceStartup+current.Active.RefreshSeconds;Stage();Repaint();}
        void Reload(){current=RemoteV109Store.Load(Cache,out cacheStatus);candidate=null;}
        bool Writable => cacheStatus=="PRIMARY_VALID"||cacheStatus=="DEFAULTS";
        void Stage(){candidate=null;try{if(!File.Exists(Inbox)){message="No local candidate file.";return;}if(new FileInfo(Inbox).Length>2048){message="Candidate too large.";return;}string raw=File.ReadAllText(Inbox,Encoding.UTF8);if(!RemoteV109Config.TryParse(raw,out var c,out string reason)){message=reason;return;}if(c.Revision<=current.HighWater){message="Stale candidate rejected.";return;}candidate=c;message="Candidate validated, not activated.";}catch(Exception ex){message="Candidate read failed: "+ex.GetType().Name;}}
        void Commit(bool rollback){try{var fresh=RemoteV109Store.Load(Cache,out string status);if(status!=cacheStatus||RemoteV109Store.Encode(fresh)!=RemoteV109Store.Encode(current)){Reload();message="Cache changed; stage again.";return;}RemoteV109State n;bool ok=rollback?current.TryRollback(out n):current.TryActivate(candidate,out n);if(!ok){message="Operation denied.";return;}RemoteV109Store.Save(Cache,n);Reload();message=rollback?"Local rollback committed; revision watermark retained.":"Local preview activated.";}catch(Exception ex){message="Commit failed: "+ex.GetType().Name;}}
        void OnGUI(){scroll=EditorGUILayout.BeginScrollView(scroll);EditorGUILayout.LabelField("SPARK // REMOTE CONFIGURATION",EditorStyles.boldLabel);EditorGUILayout.HelpBox("EDITOR LOCAL PREVIEW | no SDK calls | no gameplay authority | production blocked",MessageType.Info);
            EditorGUILayout.LabelField("Cache",cacheStatus);EditorGUILayout.LabelField("Active / highest revision",current.Active.Revision+" / "+current.HighWater);EditorGUILayout.LabelField("Previous revision",current.Previous.Revision.ToString());
            EditorGUILayout.LabelField("Preview refresh interval",current.Active.RefreshSeconds+" s");EditorGUILayout.LabelField("Preview FPS reference",current.Active.FrameTarget.ToString());EditorGUILayout.LabelField("Preview diagnostics",current.Active.ShowDiagnostics?"Visible":"Hidden");EditorGUILayout.LabelField("Preview notice",current.Active.NoticeLabel);
            if(current.Active.ShowDiagnostics)EditorGUILayout.HelpBox("Local dashboard diagnostics enabled by preview configuration.",MessageType.None);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode)){
                auto=EditorGUILayout.ToggleLeft("Auto-stage local inbox (never auto-activate)",auto);
                if(GUILayout.Button("Create next synthetic candidate (if inbox absent)")){try{Directory.CreateDirectory(Path.GetDirectoryName(Inbox));if(File.Exists(Inbox))message="Inbox already exists; edit or move it manually.";else if(current.HighWater>=1000000000)message="Revision limit reached.";else{File.WriteAllText(Inbox,Fixture(current.HighWater+1));message="Local fixture created.";}}catch(Exception ex){message=ex.GetType().Name;}}
                if(GUILayout.Button("Open local inbox folder")){Directory.CreateDirectory(Path.GetDirectoryName(Inbox));EditorUtility.RevealInFinder(Path.GetDirectoryName(Inbox));}
                if(GUILayout.Button("Reload last-known-good cache")){Reload();message=cacheStatus;}
                if(GUILayout.Button("Stage local candidate"))Stage();
                if(candidate!=null){EditorGUILayout.HelpBox(candidate.Encode(),MessageType.Info);}
                using(new EditorGUI.DisabledScope(!Writable||candidate==null))if(GUILayout.Button("Activate staged local preview" )&&EditorUtility.DisplayDialog("Local preview only","Activate validated local candidate? No services or gameplay are modified.","Activate","Cancel"))Commit(false);
                using(new EditorGUI.DisabledScope(!Writable||current.Active.Revision==current.Previous.Revision))if(GUILayout.Button("Rollback local preview")&&EditorUtility.DisplayDialog("Rollback","Restore previous local preview; revision watermark stays unchanged.","Rollback","Cancel"))Commit(true);
                if(GUILayout.Button("Run environment audit"))Audit();
                if(GUILayout.Button("Run isolated configuration and recovery tests"))Tests();
                if(GUILayout.Button("Export local configuration evidence"))Evidence();
            }
            if(GUILayout.Button("Open reports")){Directory.CreateDirectory(Reports);EditorUtility.RevealInFinder(Reports);}EditorGUILayout.HelpBox(message,MessageType.None);EditorGUILayout.EndScrollView();}
        static string Fixture(int r)=>"schema=1\nrevision="+r+"\nrefresh_seconds=30\nframe_target=60\nnotice=1\nshow_diagnostics=true\n";
        static bool Parse(string s,out RemoteV109Config c)=>RemoteV109Config.TryParse(s,out c,out _);
        static bool TypeVisible(string n){foreach(var a in AppDomain.CurrentDomain.GetAssemblies())if(a.GetType(n,false)!=null)return true;return false;}
        static void Add(List<Check> l,string n,bool ok)=>l.Add(new Check{name=n,passed=ok});
        void Write(string kind,List<Check> list){int passed=0;foreach(var c in list)if(c.passed)passed++;var r=new Report{kind=kind,status=passed==list.Count?"PASS":"FAIL",generatedUtc=DateTime.UtcNow.ToString("O"),total=list.Count,passed=passed,checks=list.ToArray()};Directory.CreateDirectory(Reports);File.WriteAllText(Path.Combine(Reports,kind+"_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,8)+".json"),JsonUtility.ToJson(r,true));message=kind+": "+passed+"/"+list.Count;}
        void Audit(){var l=new List<Check>();Add(l,"Unity version",Application.unityVersion=="6000.3.19f1");Add(l,"Android target",EditorUserBuildSettings.activeBuildTarget==BuildTarget.Android);Add(l,"Expected package",PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android)==GuardianV105Policy.Package);Add(l,"No compilation failure",!EditorUtility.scriptCompilationFailed);Add(l,"Firebase Core API visible",TypeVisible("Firebase.FirebaseApp"));Add(l,"Firebase Remote Config API visible",TypeVisible("Firebase.RemoteConfig.FirebaseRemoteConfig"));Add(l,"RemoteConfig catalog present and not mock-enabled",CatalogCheck());Add(l,"Guardian gates closed",!GuardianV105Policy.CommerceAllowed&&!GuardianV105Policy.NativeUploadAllowed&&!GuardianV105Policy.RewardAllowed);Add(l,"Live delivery blocked",!RemoteV109State.LiveDeliveryAllowed);Write("RemoteAudit",l);}
        static bool CatalogCheck(){foreach(var d in SparkServiceCatalog.All)if(d.Id==ServiceId.RemoteConfig)return !d.MockAllowed;return false;}
        void Tests(){var l=new List<Check>();string f=Fixture(1);var zero=new RemoteV109State();
            Add(l,"Defaults conservative",zero.HighWater==0&&zero.Active.Notice==0&&!zero.Active.ShowDiagnostics);
            Add(l,"Valid candidate",Parse(f,out var c));Add(l,"Unknown key denied",!Parse(f+"grant_reward=true\n",out _));Add(l,"Duplicate key denied",!Parse(f+"revision=2\n",out _));Add(l,"Missing key denied",!Parse(f.Replace("notice=1\n",""),out _));Add(l,"Wrong schema denied",!Parse(f.Replace("schema=1","schema=2"),out _));Add(l,"Zero revision denied",!Parse(Fixture(0),out _));Add(l,"Oversized revision denied",!Parse(Fixture(1000000001),out _));Add(l,"Refresh bounds",!Parse(f.Replace("seconds=30","seconds=1"),out _));Add(l,"Frame bounds",!Parse(f.Replace("target=60","target=121"),out _));Add(l,"Notice bounds",!Parse(f.Replace("notice=1","notice=3"),out _));Add(l,"Boolean strict",!Parse(f.Replace("true","True"),out _));Add(l,"Oversized input denied",!Parse(new string('x',2049),out _));Add(l,"Canonical numeric syntax",!Parse(f.Replace("revision=1","revision=01"),out _));Add(l,"CRLF accepted",Parse(f.Replace("\n","\r\n"),out _));
            Add(l,"Activation monotonic",zero.TryActivate(c,out var one)&&one.HighWater==1);Add(l,"Replay denied",!one.TryActivate(c,out _));Parse(Fixture(2),out var c2);Add(l,"Next revision",one.TryActivate(c2,out var two)&&two.Previous.Revision==1);Add(l,"Rollback preserves watermark",two.TryRollback(out var rolled)&&rolled.HighWater==2&&rolled.Active.Revision==1);Add(l,"Rollback replay denied",!rolled.TryActivate(c2,out _));Add(l,"Rollback consumed",!rolled.TryRollback(out _));string encoded=RemoteV109Store.Encode(two);Add(l,"Cache roundtrip",RemoteV109Store.TryDecode(encoded,out var decoded)&&decoded.HighWater==2&&decoded.Previous.Revision==1);Add(l,"Wrong cache schema rejected",!RemoteV109Store.TryDecode(encoded.Replace("spark.remote.local.v109","spark.remote.local.bad"),out _));Add(l,"Tampered payload rejected",!RemoteV109Store.TryDecode(encoded.Replace("frame_target=60","frame_target=61"),out _));
            string dir=Path.Combine(Root,"Library/SparkRemoteV109Tests",Guid.NewGuid().ToString("N"));string path=Path.Combine(dir,"test.json");try{RemoteV109Store.Save(path,one);RemoteV109Store.Save(path,two);Add(l,"Actual backup preserved",RemoteV109Store.Read(path+".bak",out var b)&&b.HighWater==1);File.WriteAllText(path,"corrupt");var recover=RemoteV109Store.Load(path,out string status);Add(l,"Corrupt primary backup read-only",status=="BACKUP_READ_ONLY"&&recover.HighWater==1);bool denied=false;try{RemoteV109Store.Save(path,two);}catch(InvalidOperationException){denied=true;}Add(l,"Recovery cannot silently overwrite",denied);}catch(Exception){Add(l,"Isolated file recovery execution",false);}finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}Add(l,"Live and Guardian gates closed",!RemoteV109State.LiveDeliveryAllowed&&!GuardianV105Policy.CommerceAllowed&&!GuardianV105Policy.CompetitiveAllowed);Write("PolicyTests",l);}
        [Serializable] sealed class PreviewEvidence {public string schema="spark.remote.preview.v109",authority="EDITOR_LOCAL_ONLY",production="BLOCKED",remoteDelivery="NOT_IMPLEMENTED",cacheStatus,generatedUtc,active,previous;public int highWater;}
        void Evidence(){Reload();var e=new PreviewEvidence{cacheStatus=cacheStatus,generatedUtc=DateTime.UtcNow.ToString("O"),active=current.Active.Encode(),previous=current.Previous.Encode(),highWater=current.HighWater};Directory.CreateDirectory(Reports);File.WriteAllText(Path.Combine(Reports,"PreviewEvidence_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+".json"),JsonUtility.ToJson(e,true));message="Local preview evidence exported.";}
    }
}
