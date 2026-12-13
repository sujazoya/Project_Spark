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
        static string Ledger=>Path.Combine(Root,"Reports/SparkGlobalServices/RemoteConfigV1093/SignedRevisionLedger.txt");
        static string LedgerReports=>Path.GetDirectoryName(Ledger);
        static long Now=>DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string project="",production="",modulus="",pin="",file="",message="Ready; local read-only consumer.",cacheStatus="UNKNOWN";
        RemoteV1091Signed.Candidate staged,active; int sessionHigh,cacheHigh,persistentHigh; string ledgerStatus="UNKNOWN", stagedHash=""; bool auto,diagnostics; double next; Vector2 scroll;
        RemoteV109Config config=RemoteV109Config.Defaults; Evidence1081 health; string origin="DEFAULTS";
        [MenuItem("Project Spark/Global Services/Remote Configuration V10.9.1")]
        static void Open()=>GetWindow<SparkRemoteV1091Window>("Spark Remote V10.9.1");
        void OnEnable(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=PlayState;Refresh();}
        void OnDisable(){EditorApplication.update-=Tick;EditorApplication.playModeStateChanged-=PlayState;ClearTrust();}
        void PlayState(PlayModeStateChange state){ClearTrust();Refresh();Repaint();}
        void ClearTrust(){stagedHash="";staged=null;active=null;health=null;config=RemoteV109Config.Defaults;origin="DEFAULTS";diagnostics=false;}
        void Tick(){if(active!=null&&!active.Current(Now)){active=null;Refresh();Repaint();}if(auto&&EditorApplication.timeSinceStartup>=next){Refresh();Repaint();}}
        RemoteV109State Load(){var state=RemoteV109Store.Load(Cache,out cacheStatus);cacheHigh=state.HighWater;return state;}
        bool WritableCache=>cacheStatus=="PRIMARY_VALID"||cacheStatus=="DEFAULTS";
        void Refresh(){health=null;try{
            var state=Load();bool ledgerOk=RemoteV1093Ledger.Read(Ledger,out persistentHigh,out ledgerStatus);if(!ledgerOk||!WritableCache||!RemoteV1091Signed.GatesClosed||active!=null&&(!active.Current(Now)||(active.Config.Revision<=cacheHigh||active.Config.Revision!=persistentHigh)))active=null;
            config=!WritableCache||!RemoteV1091Signed.GatesClosed?RemoteV109Config.Defaults:active!=null?active.Config:state.Active;
            origin=!WritableCache||!RemoteV1091Signed.GatesClosed?"SAFE_DEFAULTS":active!=null?"SIGNED_DEVELOPMENT_SESSION":state.Active.Revision>0?"LOCAL_PREVIEW_UNAUTHENTICATED":"DEFAULTS";
            diagnostics=config.ShowDiagnostics;var observer=SparkHealthV1081Observer.Active;if(diagnostics&&EditorApplication.isPlaying&&observer)health=observer.Capture();
            next=EditorApplication.timeSinceStartup+config.RefreshSeconds;
        }catch(Exception ex){ClearTrust();cacheStatus="READ_FAILED";message="Refresh denied: "+ex.GetType().Name;next=EditorApplication.timeSinceStartup+60;}}
        void Stage(){staged=null;stagedHash="";try{
            Load();if(!WritableCache){message="Cache recovery is read-only";return;}
            if(!RemoteV1093Ledger.Read(Ledger,out persistentHigh,out ledgerStatus)){message="Signed ledger read-only: "+ledgerStatus;return;}
            if(string.IsNullOrEmpty(file)||!File.Exists(file)||new FileInfo(file).Length>RemoteV1091Signed.MaxBytes){message="Missing or oversized envelope";return;}
            string raw=File.ReadAllText(file,new UTF8Encoding(false,true));
            if(RemoteV1091Signed.Verify(raw,modulus,pin,project,production,Now,Math.Max(persistentHigh,Math.Max(cacheHigh,sessionHigh)),out staged,out message))stagedHash=RemoteV1093Ledger.Digest(raw);
        }catch(Exception e){message="Stage denied: "+e.GetType().Name;}}
        void Activate(){var approved=staged;string approvedHash=stagedHash;Stage();if(staged==null)return;
            if(approved==null||approvedHash!=stagedHash||approved.Config.Encode()!=staged.Config.Encode()||approved.Issued!=staged.Issued||approved.Expires!=staged.Expires){staged=null;stagedHash="";message="Candidate changed; stage and approve again.";return;}
            if(!staged.Current(Now)||!RemoteV1091Signed.GatesClosed){staged=null;message="Expired or blocked before commit";return;}
            if(!RemoteV1093Ledger.Commit(Ledger,staged.Config.Revision,stagedHash,out ledgerStatus)){staged=null;stagedHash="";message="Activation denied: "+ledgerStatus;return;}
            active=staged;sessionHigh=active.Config.Revision;staged=null;stagedHash="";Refresh();message=active!=null?"Signed session preview active; revision committed locally":"Revision consumed; preview not retained";
        }
        void OnGUI(){scroll=EditorGUILayout.BeginScrollView(scroll);GUILayout.Label("SPARK // VERIFIED CONFIG CONSUMER V10.9.3",EditorStyles.boldLabel);EditorGUILayout.HelpBox("Editor only. No Firebase calls, no game settings changes. Signed previews are session-only; accepted signed revision watermark persists locally; local V10.9.0 cache is not authenticated.",MessageType.Info);
            auto=EditorGUILayout.ToggleLeft("Auto-refresh dashboard (read-only)",auto);if(GUILayout.Button("Refresh native health preview"))Refresh();
            EditorGUILayout.LabelField("Origin / cache",origin+" / "+cacheStatus);EditorGUILayout.LabelField("Active / cache watermark / session watermark",config.Revision+" / "+cacheHigh+" / "+sessionHigh);EditorGUILayout.LabelField("Persistent signed watermark / ledger",persistentHigh+" / "+ledgerStatus);EditorGUILayout.LabelField("Refresh seconds / FPS reference",config.RefreshSeconds+" / "+config.FrameTarget);EditorGUILayout.LabelField("Notice",config.NoticeLabel);EditorGUILayout.LabelField("Diagnostics",diagnostics?"Visible":"Hidden");
            if(diagnostics){if(health==null||health.frames.count==0)EditorGUILayout.HelpBox("No foreground health samples at last refresh. Start V10.8.1 observer in Play Mode and focus Game view.",MessageType.None);else{EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(),Mathf.Clamp01(health.frames.fps/config.FrameTarget),health.frames.fps.ToString("F1")+" FPS / "+config.FrameTarget+" reference");EditorGUILayout.LabelField("Frames / P95 ms",health.frames.count+" / "+health.frames.p95Ms.ToString("F2"));EditorGUILayout.LabelField("Verified completions / observer faults",health.verifiedCompletions+" / "+health.observerFaults);}}
            GUILayout.Space(8);GUILayout.Label("OFFLINE SIGNED DEVELOPMENT STAGING",EditorStyles.boldLabel);EditorGUI.BeginChangeCheck();project=EditorGUILayout.TextField("Staging project ID",project);production=EditorGUILayout.TextField("Production project ID",production);modulus=EditorGUILayout.TextField("Public RSA modulus (base64)",modulus);pin=EditorGUILayout.TextField("Trusted SHA-256 modulus pin",pin);if(EditorGUI.EndChangeCheck()){ClearTrust();Refresh();}
            if(GUILayout.Button("Choose signed envelope")){file=EditorUtility.OpenFilePanel("Signed development envelope","","txt");staged=null;}
            if(GUILayout.Button("Verify and stage signed candidate"))Stage();if(staged!=null)EditorGUILayout.HelpBox("Verified revision "+staged.Config.Revision+"; expires UTC epoch "+staged.Expires,MessageType.Info);
            using(new EditorGUI.DisabledScope(staged==null)){if(GUILayout.Button("Activate signed session preview")&&EditorUtility.DisplayDialog("Read-only preview","Apply to this dashboard only? No changes to existing config or gameplay.","Activate","Cancel"))Activate();}
            if(GUILayout.Button("Discard signed preview")){ClearTrust();Refresh();}if(GUILayout.Button("Run isolated signature and consumer tests"))Tests();if(GUILayout.Button("Run isolated persistent revision tests"))LedgerTests();if(GUILayout.Button("Export consumer evidence")){Refresh();Write("ConsumerEvidence",JsonUtility.ToJson(new Evidence{generatedUtc=DateTime.UtcNow.ToString("O"),origin=origin,cacheStatus=cacheStatus,revision=config.Revision,cacheHigh=cacheHigh,sessionHigh=sessionHigh,persistentHigh=persistentHigh,ledgerStatus=ledgerStatus,refreshSeconds=config.RefreshSeconds,frameReference=config.FrameTarget,notice=config.Notice,diagnostics=diagnostics,observerAvailable=health!=null,frameCount=health==null?0:health.frames.count,fps=health==null?0:health.frames.fps},true));}if(GUILayout.Button("Open reports")){Directory.CreateDirectory(Reports);EditorUtility.RevealInFinder(Reports);}EditorGUILayout.HelpBox(message,MessageType.None);EditorGUILayout.EndScrollView();}
        [Serializable] sealed class Evidence{public string schema="spark.remote.consumer.v1091",authority="EDITOR_READ_ONLY",production="BLOCKED",remoteDelivery="NOT_IMPLEMENTED",generatedUtc,origin,cacheStatus,ledgerStatus;public int revision,cacheHigh,sessionHigh,persistentHigh,refreshSeconds,frameReference,notice,frameCount;public bool diagnostics,observerAvailable;public float fps;}
        [Serializable] sealed class Check{public string name,detail;public bool passed;}
        [Serializable] sealed class Report{public string schema="spark.remote.tests.v1091",authority="ISOLATED_SYNTHETIC_ONLY",production="BLOCKED",generatedUtc,status,repairVersion="10.9.2",provider,validReason;public int keyBits;public int total,passed;public Check[] checks;}
        void Write(string kind,string json){try{Directory.CreateDirectory(Reports);File.WriteAllText(Path.Combine(Reports,kind+"_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,8)+".json"),json);message="Exported "+kind;}catch(Exception e){message="Export failed: "+e.GetType().Name;}}
        [Serializable] sealed class LedgerReport{public string schema="spark.remote.ledger.tests.v1093",authority="ISOLATED_SYNTHETIC_ONLY",production="BLOCKED",generatedUtc,status;public int total,passed;public Check[] checks;}
        void LedgerTests(){var checks=new List<Check>();string dir=Path.Combine(Path.GetTempPath(),"SparkV1093_"+Guid.NewGuid().ToString("N"));string p=Path.Combine(dir,"ledger.txt");string hash=RemoteV1093Ledger.Digest("synthetic signed envelope");
            void Add(string name,Func<bool> test){bool ok=false;string detail="";try{ok=test();}catch(Exception e){detail=e.GetType().Name;}checks.Add(new Check{name=name,passed=ok,detail=detail});}
            try{
                Add("Fresh ledger",()=>RemoteV1093Ledger.Read(p,out int h,out string st)&&h==0&&st=="UNINITIALIZED");
                Add("Commit revision 4",()=>RemoteV1093Ledger.Commit(p,4,hash,out _));
                Add("Reopen watermark",()=>RemoteV1093Ledger.Read(p,out int h,out _)&&h==4);
                Add("Same revision denied",()=>!RemoteV1093Ledger.Commit(p,4,hash,out _));
                Add("Older revision denied",()=>!RemoteV1093Ledger.Commit(p,3,hash,out _));
                Add("Next revision accepted",()=>RemoteV1093Ledger.Commit(p,5,hash,out _));
                Add("Reopened next watermark",()=>RemoteV1093Ledger.Read(p,out int h,out _)&&h==5);
                Add("Invalid digest denied",()=>!RemoteV1093Ledger.Commit(p,6,"bad",out _));
                Add("Exclusive access denies write",()=>{using(var lockFile=new FileStream(p,FileMode.Open,FileAccess.ReadWrite,FileShare.None))return !RemoteV1093Ledger.Commit(p,6,hash,out _);});
                Add("Corruption fails closed",()=>{File.AppendAllText(p,"partial");return !RemoteV1093Ledger.Read(p,out _,out _);});
                Add("Corrupt journal cannot be overwritten",()=>{string before=File.ReadAllText(p);return !RemoteV1093Ledger.Commit(p,6,hash,out _)&&File.ReadAllText(p)==before;});
                Add("Production gates remain closed",()=>RemoteV1091Signed.GatesClosed);
            }finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
            int passed=0;foreach(var c in checks)if(c.passed)passed++;
            try{Directory.CreateDirectory(LedgerReports);File.WriteAllText(Path.Combine(LedgerReports,"LedgerTests_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,8)+".json"),JsonUtility.ToJson(new LedgerReport{generatedUtc=DateTime.UtcNow.ToString("O"),total=checks.Count,passed=passed,status=passed==12&&checks.Count==12?"PASS":"FAIL",checks=checks.ToArray()},true));message="Ledger tests: "+passed+"/"+checks.Count;}catch(Exception e){message="Ledger report failed: "+e.GetType().Name;}
        }
        void Tests(){var checks=new List<Check>();string provider="NOT_CREATED",validReason="NOT_RUN";int keyBits=0;void Add(string n,Func<bool> f){bool ok=false;string detail="";try{ok=f();}catch(Exception e){detail=e.GetType().Name;}checks.Add(new Check{name=n,passed=ok,detail=detail});}
            const string p="spark-stage-test",prod="spark-production-test";const long now=1800000000;const string raw="schema=1\nrevision=4\nrefresh_seconds=45\nframe_target=60\nnotice=1\nshow_diagnostics=true\n";
            try{using(var rsa=new RSACryptoServiceProvider(2048)){rsa.PersistKeyInCsp=false;provider=rsa.GetType().FullName;var publicKey=rsa.ExportParameters(false);var m=publicKey.Modulus;keyBits=m.Length*8;string mod=Convert.ToBase64String(m),trusted=RemoteV1091Signed.Fingerprint(m);string Sign(string text,long issue,long expiry){string b=Convert.ToBase64String(Encoding.UTF8.GetBytes(text));string msg=RemoteV1091Signed.Message(p,issue,expiry,b);return msg+"signature="+Convert.ToBase64String(rsa.SignData(Encoding.ASCII.GetBytes(msg),"2.16.840.1.101.3.4.2.1"))+"\n";}string valid=Sign(raw,now-10,now+100);bool V(string s,string key,string hash,string stage,string live,long t,int high)=>RemoteV1091Signed.Verify(s,key,hash,stage,live,t,high,out _,out _);
                Add("Valid signed candidate",()=>RemoteV1091Signed.Verify(valid,mod,trusted,p,prod,now,3,out _,out validReason));
                Add("Explicit 2048-bit test key",()=>keyBits==2048&&publicKey.Exponent.Length==3&&publicKey.Exponent[0]==1&&publicKey.Exponent[1]==0&&publicKey.Exponent[2]==1);
                Add("Issued boundary",()=>V(valid,mod,trusted,p,prod,now-10,3)&&!V(valid,mod,trusted,p,prod,now-11,3));Add("Wrong pin denied",()=>!V(valid,mod,new string('0',64),p,prod,now,3));Add("Wrong project denied",()=>!V(valid,mod,trusted,"spark-other-test",prod,now,3));Add("Production alias denied",()=>!V(valid,mod,trusted,p,p,now,3));Add("Package substitution denied",()=>!V(valid.Replace("com.sarabix.spark","com.fake.spark"),mod,trusted,p,prod,now,3));Add("Payload tamper denied",()=>!V(valid.Replace(Convert.ToBase64String(Encoding.UTF8.GetBytes(raw)),Convert.ToBase64String(Encoding.UTF8.GetBytes(raw.Replace("target=60","target=30")))),mod,trusted,p,prod,now,3));Add("Signature tamper denied",()=>{int i=valid.IndexOf("signature=",StringComparison.Ordinal)+10;return !V(valid.Substring(0,i)+(valid[i]=='A'?'B':'A')+valid.Substring(i+1),mod,trusted,p,prod,now,3);});Add("Expired denied",()=>!V(valid,mod,trusted,p,prod,now+100,3));Add("Future issued denied",()=>!V(Sign(raw,now+1,now+100),mod,trusted,p,prod,now,3));Add("Excess lifetime denied",()=>!V(Sign(raw,now,now+86401),mod,trusted,p,prod,now,3));Add("Replay denied",()=>!V(valid,mod,trusted,p,prod,now,4));Add("Signed unknown key denied",()=>!V(Sign(raw+"grant_reward=true\n",now-1,now+100),mod,trusted,p,prod,now,3));Add("Extra envelope line denied",()=>!V(valid+"extra=1\n",mod,trusted,p,prod,now,3));Add("Consumer values decoded",()=>RemoteV1091Signed.Verify(valid,mod,trusted,p,prod,now,3,out var c,out _)&&c.Config.ShowDiagnostics&&c.Config.RefreshSeconds==45&&c.Config.FrameTarget==60&&c.Config.Notice==1);Add("Expiry boundary",()=>RemoteV1091Signed.Verify(valid,mod,trusted,p,prod,now,3,out var c,out _)&&c.Current(now+99)&&!c.Current(now+100));
            }}catch(Exception e){checks.Add(new Check{name="RSA test setup",passed=false,detail=e.GetType().Name});}
            const string vectorMod="ozAiNui3tiE7B5LV9lRFEJCLOPiOOjqk38+1mZ6oOttlClpKw8afl1y+iF2w7XV9v6dJVnYiTaP/WwRydjQiqCofMzHyCbvqv0CYuN8IVBxMlFGCgnd+XLyIRasja2o1I9sxtQiNWyVXwgRf9E8LRMzzxkPNmNnRt6OIZo+vPS39JUMQXuqPPZlq4ef8dgzl/r7SeG/Sr8saEGrnoPyziVm2dezysteL/TQeNB8ziUfVNWcw/ncawjY4VVfiCKnh2Ir8NN1LUPIGPbrHtO+XG4oiFiOlFK/zYZxsQZnbu9dqDcTwyCZiNgiTNfwpPZ1H+Od4a7PiTPeAr+CQQMV4hQ==", vectorPin="3e6d5464796a14bfa9e42f0534b86448acd1a7d17cc44d7d273d03c04b0d1fd0", vectorEnvelope="spark.remote.signed.v1091\npackage=com.sarabix.spark\nenvironment=development\nproject=spark-stage-test\nissued=1799999990\nexpires=1800000100\npayload=c2NoZW1hPTEKcmV2aXNpb249NApyZWZyZXNoX3NlY29uZHM9NDUKZnJhbWVfdGFyZ2V0PTYwCm5vdGljZT0xCnNob3dfZGlhZ25vc3RpY3M9dHJ1ZQo=\nsignature=HcYfv/aEn2L8WGvcK9CdXc1IuBOeT9ADcZ3ezdH/jBAIMJXPet7TPC32xpwSUxKi2NKAe0gW4ISv5DCWxL/hyxYtEXUYOiTpgrlafSgzXH8XoKtxgP6aZIPKgfiwhTdzRP/q7heinVBtNBx7hV0JTFFxr43KTnnPjOMXbUOIUSdAa0d9qqpszZmpvVP43c9dTpqJD/wMkP86l08dXaarRyAFMDCdKoahSKIEuwbD27Tsu18L0WGleJ2IVvQOhffm4FLfN6KEWxxADDyDmH0GmDiffQIpzxTrIIG2+0wdHHvbA104b1wx7XKXPjyg4iYEBQQXJPu5UNaZx63HRc7QZg==\n";
            Add("Independent signed vector",()=>RemoteV1091Signed.Verify(vectorEnvelope,vectorMod,vectorPin,p,prod,now,3,out var c,out _)&&c.Config.Revision==4);
            Add("Independent vector replay denied",()=>!RemoteV1091Signed.Verify(vectorEnvelope,vectorMod,vectorPin,p,prod,now,4,out _,out _));
Add("Production gates closed",()=>RemoteV1091Signed.GatesClosed);int passed=0;foreach(var c in checks)if(c.passed)passed++;Write("PolicyTests",JsonUtility.ToJson(new Report{generatedUtc=DateTime.UtcNow.ToString("O"),total=checks.Count,passed=passed,status=checks.Count==20&&passed==20?"PASS":"FAIL",provider=provider,keyBits=keyBits,validReason=validReason,checks=checks.ToArray()},true));}
    }
}
