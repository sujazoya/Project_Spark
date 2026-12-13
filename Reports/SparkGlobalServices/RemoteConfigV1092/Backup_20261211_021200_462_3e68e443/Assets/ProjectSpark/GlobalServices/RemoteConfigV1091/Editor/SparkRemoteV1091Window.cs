using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using ProjectSpark.GlobalServices.RemoteConfigV109;
using ProjectSpark.GlobalServices.HealthV1081;
namespace ProjectSpark.GlobalServices.RemoteConfigV1091
{
    public sealed class SparkRemoteV1091Window:EditorWindow
    {
        static string Root=>Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        static string Cache=>Path.Combine(Root,"Library/SparkRemoteV109/active.json");
        static string Reports=>Path.Combine(Root,"Reports/SparkGlobalServices/RemoteConfigV1091");
        static long Now=>DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string project="",production="",modulus="",pin="",file="",message="Ready; local read-only consumer.",cacheStatus="UNKNOWN";
        RemoteV1091Signed.Candidate staged,active; int sessionHigh,cacheHigh; bool auto,diagnostics; double next; Vector2 scroll;
        RemoteV109Config config=RemoteV109Config.Defaults; Evidence1081 health; string origin="DEFAULTS";
        [MenuItem("Project Spark/Global Services/Remote Configuration V10.9.1")]
        static void Open()=>GetWindow<SparkRemoteV1091Window>("Spark Remote V10.9.1");
        void OnEnable(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=PlayState;Refresh();}
        void OnDisable(){EditorApplication.update-=Tick;EditorApplication.playModeStateChanged-=PlayState;ClearTrust();}
        void PlayState(PlayModeStateChange state){ClearTrust();Refresh();Repaint();}
        void ClearTrust(){staged=null;active=null;health=null;config=RemoteV109Config.Defaults;origin="DEFAULTS";diagnostics=false;}
        void Tick(){if(active!=null&&!active.Current(Now)){active=null;Refresh();Repaint();}if(auto&&EditorApplication.timeSinceStartup>=next){Refresh();Repaint();}}
        RemoteV109State Load(){var state=RemoteV109Store.Load(Cache,out cacheStatus);cacheHigh=state.HighWater;return state;}
        bool WritableCache=>cacheStatus=="PRIMARY_VALID"||cacheStatus=="DEFAULTS";
        void Refresh(){health=null;try{
            var state=Load();if(!WritableCache||!RemoteV1091Signed.GatesClosed||active!=null&&(!active.Current(Now)||active.Config.Revision<=cacheHigh))active=null;
            config=!WritableCache||!RemoteV1091Signed.GatesClosed?RemoteV109Config.Defaults:active!=null?active.Config:state.Active;
            origin=!WritableCache||!RemoteV1091Signed.GatesClosed?"SAFE_DEFAULTS":active!=null?"SIGNED_DEVELOPMENT_SESSION":state.Active.Revision>0?"LOCAL_PREVIEW_UNAUTHENTICATED":"DEFAULTS";
            diagnostics=config.ShowDiagnostics;var observer=SparkHealthV1081Observer.Active;if(diagnostics&&EditorApplication.isPlaying&&observer)health=observer.Capture();
            next=EditorApplication.timeSinceStartup+config.RefreshSeconds;
        }catch(Exception ex){ClearTrust();cacheStatus="READ_FAILED";message="Refresh denied: "+ex.GetType().Name;next=EditorApplication.timeSinceStartup+60;}}
        void Stage(){staged=null;try{Load();if(!WritableCache){message="Cache recovery is read-only";return;}if(string.IsNullOrEmpty(file)||!File.Exists(file)||new FileInfo(file).Length>RemoteV1091Signed.MaxBytes){message="Missing or oversized envelope";return;}
            RemoteV1091Signed.Verify(File.ReadAllText(file,new UTF8Encoding(false,true)),modulus,pin,project,production,Now,Math.Max(cacheHigh,sessionHigh),out staged,out message);
        }catch(Exception e){message="Stage denied: "+e.GetType().Name;}}
        void Activate(){var approved=staged;Stage();if(staged==null)return;if(approved==null||approved.Config.Encode()!=staged.Config.Encode()||approved.Issued!=staged.Issued||approved.Expires!=staged.Expires){staged=null;message="Candidate changed; stage and approve again.";return;}active=staged;sessionHigh=active.Config.Revision;staged=null;Refresh();message=active!=null?"Signed session preview active; no persistent or gameplay authority":"Activation not retained";}
        void OnGUI(){scroll=EditorGUILayout.BeginScrollView(scroll);GUILayout.Label("SPARK // VERIFIED CONFIG CONSUMER",EditorStyles.boldLabel);EditorGUILayout.HelpBox("Editor only. No Firebase calls, no game settings changes. Signed previews are session-only; local V10.9.0 cache is not authenticated.",MessageType.Info);
            auto=EditorGUILayout.ToggleLeft("Auto-refresh dashboard (read-only)",auto);if(GUILayout.Button("Refresh native health preview"))Refresh();
            EditorGUILayout.LabelField("Origin / cache",origin+" / "+cacheStatus);EditorGUILayout.LabelField("Active / cache watermark / session watermark",config.Revision+" / "+cacheHigh+" / "+sessionHigh);EditorGUILayout.LabelField("Refresh seconds / FPS reference",config.RefreshSeconds+" / "+config.FrameTarget);EditorGUILayout.LabelField("Notice",config.NoticeLabel);EditorGUILayout.LabelField("Diagnostics",diagnostics?"Visible":"Hidden");
            if(diagnostics){if(health==null||health.frames.count==0)EditorGUILayout.HelpBox("No foreground health samples at last refresh. Start V10.8.1 observer in Play Mode and focus Game view.",MessageType.None);else{EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(),Mathf.Clamp01(health.frames.fps/config.FrameTarget),health.frames.fps.ToString("F1")+" FPS / "+config.FrameTarget+" reference");EditorGUILayout.LabelField("Frames / P95 ms",health.frames.count+" / "+health.frames.p95Ms.ToString("F2"));EditorGUILayout.LabelField("Verified completions / observer faults",health.verifiedCompletions+" / "+health.observerFaults);}}
            GUILayout.Space(8);GUILayout.Label("OFFLINE SIGNED DEVELOPMENT STAGING",EditorStyles.boldLabel);EditorGUI.BeginChangeCheck();project=EditorGUILayout.TextField("Staging project ID",project);production=EditorGUILayout.TextField("Production project ID",production);modulus=EditorGUILayout.TextField("Public RSA modulus (base64)",modulus);pin=EditorGUILayout.TextField("Trusted SHA-256 modulus pin",pin);if(EditorGUI.EndChangeCheck()){ClearTrust();Refresh();}
            if(GUILayout.Button("Choose signed envelope")){file=EditorUtility.OpenFilePanel("Signed development envelope","","txt");staged=null;}
            if(GUILayout.Button("Verify and stage signed candidate"))Stage();if(staged!=null)EditorGUILayout.HelpBox("Verified revision "+staged.Config.Revision+"; expires UTC epoch "+staged.Expires,MessageType.Info);
            using(new EditorGUI.DisabledScope(staged==null)){if(GUILayout.Button("Activate signed session preview")&&EditorUtility.DisplayDialog("Read-only preview","Apply to this dashboard only? No changes to existing config or gameplay.","Activate","Cancel"))Activate();}
            if(GUILayout.Button("Discard signed preview")){ClearTrust();Refresh();}if(GUILayout.Button("Run isolated signature and consumer tests"))Tests();if(GUILayout.Button("Export consumer evidence")){Refresh();Write("ConsumerEvidence",JsonUtility.ToJson(new Evidence{generatedUtc=DateTime.UtcNow.ToString("O"),origin=origin,cacheStatus=cacheStatus,revision=config.Revision,cacheHigh=cacheHigh,sessionHigh=sessionHigh,refreshSeconds=config.RefreshSeconds,frameReference=config.FrameTarget,notice=config.Notice,diagnostics=diagnostics,observerAvailable=health!=null,frameCount=health==null?0:health.frames.count,fps=health==null?0:health.frames.fps},true));}if(GUILayout.Button("Open reports")){Directory.CreateDirectory(Reports);EditorUtility.RevealInFinder(Reports);}EditorGUILayout.HelpBox(message,MessageType.None);EditorGUILayout.EndScrollView();}
        [Serializable] sealed class Evidence{public string schema="spark.remote.consumer.v1091",authority="EDITOR_READ_ONLY",production="BLOCKED",remoteDelivery="NOT_IMPLEMENTED",generatedUtc,origin,cacheStatus;public int revision,cacheHigh,sessionHigh,refreshSeconds,frameReference,notice,frameCount;public bool diagnostics,observerAvailable;public float fps;}
        [Serializable] sealed class Check{public string name;public bool passed;}
        [Serializable] sealed class Report{public string schema="spark.remote.tests.v1091",authority="ISOLATED_SYNTHETIC_ONLY",production="BLOCKED",generatedUtc,status;public int total,passed;public Check[] checks;}
        void Write(string kind,string json){try{Directory.CreateDirectory(Reports);File.WriteAllText(Path.Combine(Reports,kind+"_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,8)+".json"),json);message="Exported "+kind;}catch(Exception e){message="Export failed: "+e.GetType().Name;}}
        void Tests(){var checks=new List<Check>();void Add(string n,Func<bool> f){bool ok=false;try{ok=f();}catch{}checks.Add(new Check{name=n,passed=ok});}
            const string p="spark-stage-test",prod="spark-production-test";const long now=1800000000;const string raw="schema=1\nrevision=4\nrefresh_seconds=45\nframe_target=60\nnotice=1\nshow_diagnostics=true\n";
            try{using(var rsa=RSA.Create()){rsa.KeySize=2048;var m=rsa.ExportParameters(false).Modulus;string mod=Convert.ToBase64String(m),trusted=RemoteV1091Signed.Fingerprint(m);string Sign(string text,long issue,long expiry){string b=Convert.ToBase64String(Encoding.UTF8.GetBytes(text));string msg=RemoteV1091Signed.Message(p,issue,expiry,b);return msg+"signature="+Convert.ToBase64String(rsa.SignData(Encoding.ASCII.GetBytes(msg),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))+"\n";}string valid=Sign(raw,now-10,now+100);bool V(string s,string key,string hash,string stage,string live,long t,int high)=>RemoteV1091Signed.Verify(s,key,hash,stage,live,t,high,out _,out _);
                Add("Valid signed candidate",()=>V(valid,mod,trusted,p,prod,now,3));Add("Wrong pin denied",()=>!V(valid,mod,new string('0',64),p,prod,now,3));Add("Wrong project denied",()=>!V(valid,mod,trusted,"spark-other-test",prod,now,3));Add("Production alias denied",()=>!V(valid,mod,trusted,p,p,now,3));Add("Package substitution denied",()=>!V(valid.Replace("com.sarabix.spark","com.fake.spark"),mod,trusted,p,prod,now,3));Add("Payload tamper denied",()=>!V(valid.Replace(Convert.ToBase64String(Encoding.UTF8.GetBytes(raw)),Convert.ToBase64String(Encoding.UTF8.GetBytes(raw.Replace("target=60","target=30")))),mod,trusted,p,prod,now,3));Add("Signature tamper denied",()=>{int i=valid.IndexOf("signature=",StringComparison.Ordinal)+10;return !V(valid.Substring(0,i)+(valid[i]=='A'?'B':'A')+valid.Substring(i+1),mod,trusted,p,prod,now,3);});Add("Expired denied",()=>!V(valid,mod,trusted,p,prod,now+100,3));Add("Future issued denied",()=>!V(Sign(raw,now+1,now+100),mod,trusted,p,prod,now,3));Add("Excess lifetime denied",()=>!V(Sign(raw,now,now+86401),mod,trusted,p,prod,now,3));Add("Replay denied",()=>!V(valid,mod,trusted,p,prod,now,4));Add("Signed unknown key denied",()=>!V(Sign(raw+"grant_reward=true\n",now-1,now+100),mod,trusted,p,prod,now,3));Add("Extra envelope line denied",()=>!V(valid+"extra=1\n",mod,trusted,p,prod,now,3));Add("Consumer values decoded",()=>RemoteV1091Signed.Verify(valid,mod,trusted,p,prod,now,3,out var c,out _)&&c.Config.ShowDiagnostics&&c.Config.RefreshSeconds==45&&c.Config.FrameTarget==60&&c.Config.Notice==1);Add("Expiry boundary",()=>RemoteV1091Signed.Verify(valid,mod,trusted,p,prod,now,3,out var c,out _)&&c.Current(now+99)&&!c.Current(now+100));
            }}catch(Exception){checks.Add(new Check{name="RSA test setup",passed=false});}Add("Production gates closed",()=>RemoteV1091Signed.GatesClosed);int passed=0;foreach(var c in checks)if(c.passed)passed++;Write("PolicyTests",JsonUtility.ToJson(new Report{generatedUtc=DateTime.UtcNow.ToString("O"),total=checks.Count,passed=passed,status=checks.Count==16&&passed==16?"PASS":"FAIL",checks=checks.ToArray()},true));}
    }
}
