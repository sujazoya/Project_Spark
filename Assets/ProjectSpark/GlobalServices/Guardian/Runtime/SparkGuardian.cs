using System;
using System.Collections;
using UnityEngine;
using ProjectSpark.GlobalServices.Identity;
#if UNITY_ANDROID && !UNITY_EDITOR && SPARK_GUARDIAN_SDK
using System.Text;
using System.Threading.Tasks;
using UnityEngine.Networking;
using Firebase;
using Firebase.Auth;
using Firebase.AppCheck;
using Google.Play.Integrity;
#endif
namespace ProjectSpark.GlobalServices.Guardian
{
    public sealed class SparkGuardian : MonoBehaviour
    {
        [SerializeField] private SparkGuardianSettings settings;
        public string Status { get; private set; } = "OFFLINE / DIAGNOSTIC NOT RUN";
        public bool Busy { get; private set; }
        public bool CompetitiveAllowed => SparkGuardianPolicy.CompetitiveAllowed;
        private float nextAttempt;
        private void OnDisable() { StopAllCoroutines(); Busy=false; Status="OFFLINE / DISABLED"; }
        public void RunDiagnostic()
        {
            if (Busy || !isActiveAndEnabled || Time.realtimeSinceStartup < nextAttempt) return;
            var identity=SparkIdentityManager.Instance;
            var core=Resources.Load<SparkGlobalServicesSettings>("SparkGlobalServicesSettings");
            var idSettings=Resources.Load<SparkIdentitySettings>("SparkIdentitySettings");
            if (settings==null || identity==null || !identity.CloudReady || identity.Busy || core==null || idSettings==null || !idSettings.enableStagingAndroid || idSettings.expectedFirebaseProject!=settings.expectedFirebaseProject || !SparkGuardianPolicy.CanDiagnose(settings.enableStagingDiagnostic,!Application.isEditor && Application.platform==RuntimePlatform.Android,core.environment==SparkEnvironment.Staging,Application.identifier,settings.expectedFirebaseProject,identity.CloudUid,settings.backendOrigin,settings.cloudProjectNumber)) { Status="BLOCKED / STAGING OR ACCOUNT NOT READY"; return; }
#if UNITY_ANDROID && !UNITY_EDITOR && SPARK_GUARDIAN_SDK
            nextAttempt=Time.realtimeSinceStartup+30f; Busy=true; Status="CHECKING";
            StartCoroutine(Guarded(Check(identity.CloudUid,settings.backendOrigin,settings.expectedFirebaseProject,settings.cloudProjectNumber)));
#else
            Status="BLOCKED / SDK ADAPTER NOT COMPILED";
#endif
        }
#if UNITY_ANDROID && !UNITY_EDITOR && SPARK_GUARDIAN_SDK
        [Serializable] private sealed class Challenge { public string id,requestHash; public long expiresAt; }
        [Serializable] private sealed class Attest { public string id,token; }
        [Serializable] private sealed class Verdict { public string status,reason; }
        private bool SameUser(string uid) => SparkIdentityManager.Instance!=null && SparkIdentityManager.Instance.CloudUid==uid && FirebaseAuth.DefaultInstance.CurrentUser?.UserId==uid;
        // Explicit iterator driver catches SDK exceptions without logging secrets.
        private IEnumerator Guarded(IEnumerator routine)
        {
            try {
                while(true) {
                    bool more; object current=null;
                    try { more=routine.MoveNext(); if(more) current=routine.Current; }
                    catch { Status="UNAVAILABLE / SDK ERROR"; break; }
                    if(!more) break;
                    yield return current;
                }
            } finally { (routine as IDisposable)?.Dispose(); Busy=false; }
        }
        private IEnumerator Check(string uid,string origin,string project,long cloudNumber)
        {
            if(FirebaseApp.DefaultInstance.Options.ProjectId!=project || !SameUser(uid)) { Status="BLOCKED / ACCOUNT OR PROJECT CHANGED"; yield break; }
            var manager=new StandardIntegrityManagerV2();
            var prepare=manager.PrepareIntegrityToken(new PrepareIntegrityTokenRequest(cloudNumber));
            float until=Time.realtimeSinceStartup+60f;
            while(!prepare.IsDone && Time.realtimeSinceStartup<until) yield return null;
            if(!prepare.IsDone || (prepare.Error!=null && prepare.Error.ErrorCode!=StandardIntegrityErrorCode.NoError)) { Status="UNAVAILABLE / INTEGRITY PREPARE"; yield break; }
            var provider=prepare.GetResult();
            var user=FirebaseAuth.DefaultInstance.CurrentUser;
            if(!SameUser(uid)||user==null) { Status="BLOCKED / ACCOUNT CHANGED"; yield break; }
            var auth=user.TokenAsync(false);
            var appcheck=FirebaseAppCheck.DefaultInstance.GetAppCheckTokenAsync(false);
            until=Time.realtimeSinceStartup+45f;
            while((!auth.IsCompleted||!appcheck.IsCompleted)&&Time.realtimeSinceStartup<until) yield return null;
            if(auth.Status!=TaskStatus.RanToCompletion||appcheck.Status!=TaskStatus.RanToCompletion||!SameUser(uid)) { Status="UNAVAILABLE / AUTH OR APP CHECK"; yield break; }
            Challenge challenge;
            using(var request=Post(origin,"/v1/challenge","{}",auth.Result,appcheck.Result.Token)) {
                var op=request.SendWebRequest(); while(!op.isDone) yield return null;
                if(request.result!=UnityWebRequest.Result.Success) { Status="UNAVAILABLE / CHALLENGE HTTP "+request.responseCode; yield break; }
                challenge=JsonUtility.FromJson<Challenge>(request.downloadHandler.text);
            }
            if(challenge==null||!SparkGuardianPolicy.ValidChallenge(challenge.id,challenge.requestHash,challenge.expiresAt,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())||!SameUser(uid)) { Status="BLOCKED / CHALLENGE INVALID"; yield break; }
            var tokenOp=provider.Request(new StandardIntegrityTokenRequest(challenge.requestHash));
            until=Time.realtimeSinceStartup+60f;
            while(!tokenOp.IsDone&&Time.realtimeSinceStartup<until) yield return null;
            if(!tokenOp.IsDone||(tokenOp.Error!=null&&tokenOp.Error.ErrorCode!=StandardIntegrityErrorCode.NoError)||!SameUser(uid)) { Status="UNAVAILABLE / INTEGRITY REQUEST"; yield break; }
            var token=tokenOp.GetResult().Token;
            using(var request=Post(origin,"/v1/attest",JsonUtility.ToJson(new Attest{id=challenge.id,token=token}),auth.Result,appcheck.Result.Token)) {
                var op=request.SendWebRequest(); while(!op.isDone) yield return null;
                if(!SameUser(uid)) { Status="BLOCKED / ACCOUNT CHANGED"; yield break; }
                if(request.result!=UnityWebRequest.Result.Success) { Status="NOT ATTESTED / HTTP "+request.responseCode; yield break; }
                var verdict=JsonUtility.FromJson<Verdict>(request.downloadHandler.text);
                Status=verdict!=null&&verdict.status=="ATTESTED_DIAGNOSTIC_ONLY" ? "ATTESTED / DIAGNOSTIC ONLY" : "NOT ATTESTED";
            }
        }
        private UnityWebRequest Post(string origin,string path,string json,string auth,string check)
        {
            var request=new UnityWebRequest(origin.TrimEnd('/')+path,"POST");
            request.uploadHandler=new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            request.downloadHandler=new DownloadHandlerBuffer();
            request.timeout=25; request.redirectLimit=0;
            request.SetRequestHeader("Content-Type","application/json");
            request.SetRequestHeader("Authorization","Bearer "+auth);
            request.SetRequestHeader("X-Firebase-AppCheck",check);
            return request;
        }
#endif
    }
}
