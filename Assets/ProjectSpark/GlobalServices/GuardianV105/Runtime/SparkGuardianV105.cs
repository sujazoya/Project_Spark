using System;
using System.Collections;
using UnityEngine;
using ProjectSpark.GlobalServices.Identity;
#if UNITY_ANDROID && !UNITY_EDITOR && SPARK_V105_ATTEST && DEVELOPMENT_BUILD
using System.Text;
using System.Threading.Tasks;
using UnityEngine.Networking;
using Firebase;
using Firebase.Auth;
using Firebase.AppCheck;
using Google.Play.Integrity;
#endif
namespace ProjectSpark.GlobalServices.GuardianV105
{
    public sealed class SparkGuardianV105 : MonoBehaviour
    {
        [SerializeField] bool approvedStaging;
        [SerializeField] string expectedStagingProject="", productionProject="", backendOrigin="";
        [SerializeField] long cloudProjectNumber;
        private SparkIdentityManager observedIdentity;
        private int epoch, requestEpoch;
        private static bool factoryPrepared;
        public static bool AdapterCompiled {
            get {
#if UNITY_ANDROID && !UNITY_EDITOR && SPARK_V105_ATTEST && DEVELOPMENT_BUILD
                return true;
#else
                return false;
#endif
            }
        }
        void Changed() { epoch++; }
        void OnEnable() { observedIdentity=SparkIdentityManager.Instance; if(observedIdentity) observedIdentity.Changed+=Changed; }
#if UNITY_ANDROID && !UNITY_EDITOR && SPARK_V105_ATTEST && DEVELOPMENT_BUILD
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        internal static void PrepareStagingProvider()
        {
            if (factoryPrepared) return;
            var core=Resources.Load<SparkGlobalServicesSettings>("SparkGlobalServicesSettings");
            var config=Resources.Load<SparkIdentitySettings>("SparkIdentitySettings");
            if (!core || !config || core.ModeFor(ServiceId.Integrity) != ServiceMode.Live ||
                !SparkIdentityRules.CanUseCloud(config.enableStagingAndroid, Debug.isDebugBuild && Application.platform == RuntimePlatform.Android,
                    core.environment == SparkEnvironment.Staging && core.ModeFor(ServiceId.Identity) == ServiceMode.Live,
                    config.expectedPackage, Application.identifier, config.expectedFirebaseProject)) return;
            try
            {
                FirebaseAppCheck.SetAppCheckProviderFactory(PlayIntegrityProviderFactory.Instance);
                factoryPrepared = true;
            }
            catch (Exception)
            {
                Debug.LogWarning("[Spark] Staging Play Integrity provider initialization failed.");
            }
        }

        internal static bool StagingProviderPrepared => factoryPrepared;
#endif
        public void PrepareAppCheckBeforeIdentity() {
#if UNITY_ANDROID && !UNITY_EDITOR && SPARK_V105_ATTEST && DEVELOPMENT_BUILD
            Status = factoryPrepared ? "FACTORY SET / device attestation pending" : "BLOCKED / EARLY STAGING PROVIDER UNAVAILABLE";
#else
            Status="BLOCKED / ADAPTER NOT COMPILED";
#endif
        }
        public string Status { get; private set; } = "OFFLINE / DIAGNOSTIC NOT RUN";
        public bool Busy { get; private set; }
        public bool CompetitiveAllowed => GuardianV105Policy.CompetitiveAllowed;
        private float nextAttempt;
        private void OnDisable() { epoch++; if(observedIdentity) observedIdentity.Changed-=Changed; observedIdentity=null; StopAllCoroutines(); Busy=false; Status="OFFLINE / DISABLED"; }
        public void RunDiagnostic()
        {
            if (Busy || !isActiveAndEnabled || Time.realtimeSinceStartup < nextAttempt) return;
            var identity=SparkIdentityManager.Instance;
            var core=Resources.Load<SparkGlobalServicesSettings>("SparkGlobalServicesSettings");
            var idSettings=Resources.Load<SparkIdentitySettings>("SparkIdentitySettings");
            if(!Application.isPlaying || !AdapterCompiled || !factoryPrepared || !identity || !identity.CloudReady || identity.Busy || identity.IsAnonymous || !core || !idSettings || !idSettings.enableStagingAndroid || idSettings.expectedFirebaseProject!=expectedStagingProject || core.ModeFor(ServiceId.Identity)!=ServiceMode.Live || !GuardianV105Policy.Gate(approvedStaging,!Application.isEditor && Application.platform==RuntimePlatform.Android && Debug.isDebugBuild,core.environment==SparkEnvironment.Staging,Application.identifier,expectedStagingProject,productionProject,identity.CloudUid,backendOrigin,cloudProjectNumber)) { Status="BLOCKED / STAGING OR ACCOUNT NOT READY"; return; }
            if(observedIdentity!=identity){if(observedIdentity)observedIdentity.Changed-=Changed;observedIdentity=identity;identity.Changed+=Changed;epoch++;}
            requestEpoch=epoch;
#if UNITY_ANDROID && !UNITY_EDITOR && SPARK_V105_ATTEST && DEVELOPMENT_BUILD
            nextAttempt=Time.realtimeSinceStartup+30f; Busy=true; Status="CHECKING";
            StartCoroutine(Guarded(Check(identity.CloudUid,backendOrigin,expectedStagingProject,cloudProjectNumber)));
#else
            Status="BLOCKED / SDK ADAPTER NOT COMPILED";
#endif
        }
#if UNITY_ANDROID && !UNITY_EDITOR && SPARK_V105_ATTEST && DEVELOPMENT_BUILD
        [Serializable] private sealed class Challenge { public string id,requestHash; public long expiresAt; }
        [Serializable] private sealed class Attest { public string id,token; }
        [Serializable] private sealed class Verdict { public string status,reason; }
        private bool SameUser(string uid) => isActiveAndEnabled && epoch==requestEpoch && observedIdentity && SparkIdentityManager.Instance==observedIdentity && !observedIdentity.Busy && !observedIdentity.IsAnonymous && observedIdentity.CloudUid==uid && FirebaseApp.DefaultInstance.Options.ProjectId==expectedStagingProject && FirebaseAuth.DefaultInstance.CurrentUser?.UserId==uid;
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
            using(var request=Post(origin,"/v105/challenge","{}",auth.Result,appcheck.Result.Token)) {
                var op=request.SendWebRequest(); while(!op.isDone) yield return null;
                if(request.result!=UnityWebRequest.Result.Success) { Status="UNAVAILABLE / CHALLENGE HTTP "+request.responseCode; yield break; }
                challenge=JsonUtility.FromJson<Challenge>(request.downloadHandler.text);
            }
            if(challenge==null||!GuardianV105Policy.ValidChallenge(challenge.id,challenge.requestHash,challenge.expiresAt,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())||!SameUser(uid)) { Status="BLOCKED / CHALLENGE INVALID"; yield break; }
            var tokenOp=provider.Request(new StandardIntegrityTokenRequest(challenge.requestHash));
            until=Time.realtimeSinceStartup+60f;
            while(!tokenOp.IsDone&&Time.realtimeSinceStartup<until) yield return null;
            if(!tokenOp.IsDone||(tokenOp.Error!=null&&tokenOp.Error.ErrorCode!=StandardIntegrityErrorCode.NoError)||!SameUser(uid)) { Status="UNAVAILABLE / INTEGRITY REQUEST"; yield break; }
            var token=tokenOp.GetResult().Token;
            if(!SameUser(uid)||string.IsNullOrEmpty(token)||token.Length>24000) { Status="BLOCKED / TOKEN OR SESSION"; yield break; }
            using(var request=Post(origin,"/v105/attest",JsonUtility.ToJson(new Attest{id=challenge.id,token=token}),auth.Result,appcheck.Result.Token)) {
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
