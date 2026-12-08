using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using ProjectSpark.Gameplay;
using ProjectSpark.GlobalServices.NativeProgression;
using ProjectSpark.GlobalServices.Identity;
using ProjectSpark.GlobalServices.PlayerUniverse;
#if UNITY_ANDROID && SPARK_VAULT_FIRESTORE
using Firebase;
using Firebase.Auth;
using Firebase.Firestore;
using System.Collections.Generic;
#endif
namespace ProjectSpark.GlobalServices.CloudVault
{
    // Optional component. No automatic capture, network calls, or native writes.
    public sealed class SparkCloudVault:MonoBehaviour
    {
        [SerializeField] LevelGamePlayManager manager;
        [SerializeField] SparkNativeCampaignMap map;
        [SerializeField] SparkVaultSettings settings;
        [SerializeField] SparkUniverseSettings universe;
        [SerializeField] TMPro.TMP_Text optionalStatus;
        [SerializeField,Range(0,130)] int syntheticSample=1;
        public string Status{get;private set;}="Idle / cloud disabled by default";
        public bool Busy{get;private set;}
        public long PreviewRevision{get;private set;}=-1;
        public int PreviewSample{get;private set;}=-1;
        string previewUid,previewProject;
        public static string ArchiveRoot=>Path.Combine(Application.persistentDataPath,"SparkCloudVaultV32",Application.isEditor?"Editor":"Player","NativeUnclaimed");
        static string QueueRoot=>Path.Combine(Application.persistentDataPath,"SparkCloudVaultV32","Player","SyntheticQueue");
        void Report(string value){Status=value;if(this&&optionalStatus)optionalStatus.text=value;}
        void Invalidate(){PreviewRevision=-1;PreviewSample=-1;previewUid=null;previewProject=null;}
        public void CaptureLocal(){if(Busy)return;try{var snap=VaultRules.Capture(manager,map);VaultRules.Archive(snap,map,ArchiveRoot);Report("Device-only backup saved: "+snap.completed.Length+" levels. Not account verified.");}catch(Exception ex){Report("Capture blocked: "+ex.GetType().Name+" / "+ex.Message);}}
#if UNITY_ANDROID && SPARK_VAULT_FIRESTORE
        string Require()
        {
            if(!this||!isActiveAndEnabled||!settings||!universe||!settings.allowSyntheticStaging||!universe.allowStagingCloudSandbox||!UniverseGate.Staging(universe)||!UniverseGate.ServiceLive(ServiceId.CloudSave)||!UniverseGate.ServiceLive(ServiceId.Identity)||string.IsNullOrWhiteSpace(settings.expectedStagingProject)||settings.expectedStagingProject!=universe.expectedFirebaseProject)throw new InvalidOperationException("Staging disabled");
            var id=SparkIdentityManager.Instance;var user=FirebaseAuth.DefaultInstance.CurrentUser;
            if(id==null||id.Busy||!id.CloudReady||user==null||!UniverseRules.ValidOwner(user.UserId)||id.CloudUid!=user.UserId||FirebaseApp.DefaultInstance.Options.ProjectId!=settings.expectedStagingProject)throw new InvalidOperationException("Matching authenticated staging account required");return user.UserId;
        }
        static DocumentReference Doc(string uid)=>FirebaseFirestore.DefaultInstance.Collection("spark_v32_synthetic_vault").Document(uid);
        static (long revision,int sample,string operation) Read(DocumentSnapshot s,string uid)
        {if(!s.Exists)return (0,0,"");long r=s.GetValue<long>("revision"),n=s.GetValue<long>("sample");string op=s.GetValue<string>("operation");if(r<=0||n<0||n>130||!VaultRules.Hex(op,32)||s.GetValue<string>("owner")!=uid||s.GetValue<long>("schema")!=1||s.GetValue<string>("scope")!="synthetic-test-only")throw new InvalidDataException("Invalid remote document");return (r,(int)n,op);}
#endif
        async Task Run(Func<Task> work){if(Busy||!Application.isPlaying||!isActiveAndEnabled)return;Busy=true;try{await work();}catch(Exception){Invalidate();Report("Blocked or network outcome uncertain. Read server again before retry; pending queue retained.");}finally{Busy=false;}}
        public async void ReadServerPreview(){await Run(async()=>{
#if UNITY_ANDROID && SPARK_VAULT_FIRESTORE
            Invalidate();string uid=Require(),project=settings.expectedStagingProject;var remote=Read(await Doc(uid).GetSnapshotAsync(Source.Server),uid);if(Require()!=uid||settings.expectedStagingProject!=project)throw new InvalidOperationException();previewUid=uid;previewProject=project;PreviewRevision=remote.revision;PreviewSample=remote.sample;Report("Synthetic server preview: revision "+remote.revision+", sample "+remote.sample+". No native data.");
#else
            await Task.CompletedTask;Report("Firestore adapter not compiled; no network access.");
#endif
        });}
        // Explicit operator action after reviewing server preview. Only a number from the synthetic slider is queued.
        public void QueueSyntheticTest(){if(Busy||!Application.isPlaying||!isActiveAndEnabled)return;try{
#if UNITY_ANDROID && SPARK_VAULT_FIRESTORE
            string uid=Require(),project=settings.expectedStagingProject;if(previewUid!=uid||previewProject!=project||PreviewRevision<0)throw new InvalidOperationException();var p=new VaultPending{owner=uid,project=project,operation=Guid.NewGuid().ToString("N"),expected=PreviewRevision,sample=syntheticSample};VaultQueue.Enqueue(QueueRoot,p);Invalidate();Report("Synthetic test queued. Explicit submit required.");
#else
            Report("Firestore adapter not compiled.");
#endif
        }catch(Exception){Report("Queue blocked; existing pending item retained. Read server preview first.");}}
        public async void SubmitQueuedTest(){await Run(async()=>{
#if UNITY_ANDROID && SPARK_VAULT_FIRESTORE
            string uid=Require(),project=settings.expectedStagingProject;var p=VaultQueue.Read(QueueRoot,uid,project);if(p==null){Report("No pending test for this account.");return;}var doc=Doc(uid);
            long result=await FirebaseFirestore.DefaultInstance.RunTransactionAsync<long>(async tx=>{
                var remote=Read(await tx.GetSnapshotAsync(doc),uid);
                if(VaultQueue.AlreadyApplied(p,remote.revision,remote.operation,remote.sample))return remote.revision;
                if(!VaultQueue.CanWrite(p,remote.revision))throw new InvalidOperationException("Revision conflict");
                long next=remote.revision+1;tx.Set(doc,new Dictionary<string,object>{{"owner",uid},{"schema",1L},{"scope","synthetic-test-only"},{"revision",next},{"sample",(long)p.sample},{"operation",p.operation}});return next;
            });
            if(Require()!=uid||settings.expectedStagingProject!=project)throw new InvalidOperationException();VaultQueue.Clear(QueueRoot,p);Invalidate();Report("Synthetic test acknowledged at revision "+result+". No native changes.");
#else
            await Task.CompletedTask;Report("Firestore adapter not compiled.");
#endif
        });}
        // Wire only to a clearly labelled confirmation button in a staging test UI.
        public void DiscardQueuedTest(){if(Busy||!Application.isPlaying||!isActiveAndEnabled)return;try{
#if UNITY_ANDROID && SPARK_VAULT_FIRESTORE
            string uid=Require();var p=VaultQueue.Read(QueueRoot,uid,settings.expectedStagingProject);if(p!=null)VaultQueue.Clear(QueueRoot,p);Invalidate();Report("Local synthetic queue discarded. Remote document not changed.");
#else
            Report("Firestore adapter not compiled.");
#endif
        }catch(Exception){Report("Discard blocked; queue retained.");}}
    }
}
