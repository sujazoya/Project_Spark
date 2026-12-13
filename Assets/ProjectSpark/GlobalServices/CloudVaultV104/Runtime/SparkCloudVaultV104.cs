using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using TMPro;
using ProjectSpark.GlobalServices.Identity;
using ProjectSpark.GlobalServices.PlayerUniverse;
using ProjectSpark.GlobalServices.NativeProgressionV103;
#if UNITY_ANDROID && SPARK_V104_FIRESTORE && !UNITY_EDITOR && DEVELOPMENT_BUILD
using Firebase;
using Firebase.Auth;
using Firebase.Firestore;
#endif
namespace ProjectSpark.GlobalServices.CloudVaultV104
{
    // No automatic network, authentication, save restore, progress migration or rewards.
    [DisallowMultipleComponent] public sealed class SparkCloudVaultV104:MonoBehaviour
    {
        [SerializeField] bool approvedStaging;
        [SerializeField] string expectedStagingProject="";
        [SerializeField] SparkUniverseSettings universe;
        [SerializeField,Range(0,130)] int syntheticSampleCount=1;
        [SerializeField] TMP_Text optionalStatus;
        SparkIdentityManager identity;
        bool running,alive;
        int epoch;
        VaultSnapshot104 reviewed;
        int reviewedLocalRevision=-1;
        string reviewedOwner,reviewedProject;
        public string Status{get;private set;}="Idle / cloud locked";
        public bool Busy=>running;
        public int GuestCount{get;private set;}
        public int ReviewedRevision=>reviewed==null?-1:reviewed.revision;
        public int ReviewedCount=>reviewed==null?0:reviewed.levels.Length;
        public static string GuestRoot=>Path.Combine(Application.persistentDataPath,"SparkVault104",Application.isEditor?"E":"P","GuestDrafts");
        static string AccountRoot=>Path.Combine(Application.persistentDataPath,"SparkVault104","P","Accounts");
        public static bool AdapterCompiled {
            get {
#if UNITY_ANDROID && SPARK_V104_FIRESTORE && !UNITY_EDITOR && DEVELOPMENT_BUILD
                return true;
#else
                return false;
#endif
            }
        }
        void Report(string text){Status=text;if(this&&optionalStatus)optionalStatus.text="SPARK // CLOUD VAULT\n"+text+"\nLOCAL / STAGING ONLY — NO REWARDS";}
        void Invalidate(){reviewed=null;reviewedOwner=null;reviewedProject=null;reviewedLocalRevision=-1;}
        void Changed(){epoch++;Invalidate();}
        void OnEnable(){alive=true;Invalidate();}
        void OnDisable(){alive=false;epoch++;Invalidate();if(identity)identity.Changed-=Changed;identity=null;}
        void BindExisting(){var current=SparkIdentityManager.Instance;if(current==identity)return;if(identity)identity.Changed-=Changed;identity=current;if(identity)identity.Changed+=Changed;Changed();}
        public void CaptureGuestDraft(){if(running||!Application.isPlaying||!isActiveAndEnabled)return;GuestCount=0;try{BindExisting();if(!identity)throw new InvalidOperationException("Start existing offline identity first");string owner=ProgressionV103Rules.GuestOwner(identity.LocalGuestId,identity.CloudReady,identity.Busy,identity.CloudUid);if(string.IsNullOrEmpty(owner))throw new InvalidOperationException("Offline guest required");var store=new ProgressionV103Store(Path.Combine(Application.persistentDataPath,"SparkNativeProgressionV103",Application.isEditor?"Editor":"Player"),owner,ProgressionV103Rules.MapHash);var draft=GuestArchive104.FromLedger(store.Load(),owner);GuestArchive104.Archive(GuestRoot,draft);GuestCount=draft.levels.Length;Report("Guest draft archived: "+GuestCount+" levels / unclaimed / not uploaded");}catch(Exception ex){Report("Guest capture blocked: "+ex.GetType().Name);}}
        async Task Run(Func<Task> work){if(running||!Application.isPlaying||!alive||!isActiveAndEnabled)return;running=true;try{BindExisting();await work();}catch(Exception ex){Invalidate();if(alive)Report("Blocked / reconcile before retry: "+ex.GetType().Name+". Pending queue retained unless already acknowledged locally.");}finally{running=false;}}
#if UNITY_ANDROID && SPARK_V104_FIRESTORE && !UNITY_EDITOR && DEVELOPMENT_BUILD
        sealed class Session { public string uid,project;public int epoch;public VaultStore104 store;public DocumentReference doc; }
        Session Require()
        {
            var core = Resources.Load<SparkGlobalServicesSettings>("SparkGlobalServicesSettings");
            if (!alive || !isActiveAndEnabled || !identity || SparkIdentityManager.Instance != identity ||
                !universe || !core || !universe.allowStagingCloudSandbox ||
                !VaultPolicy104.Project(expectedStagingProject) || expectedStagingProject != universe.expectedFirebaseProject)
                throw new InvalidOperationException("Staging gate closed");

            string package = Application.identifier;
            bool stagingIdentity = UniverseGate.Staging(universe) ||
                package == ProjectSpark.AbsoluteV13.SparkV13RemoteClient.StagingPackage &&
                universe.expectedPackage == package && expectedStagingProject.EndsWith("-staging", StringComparison.Ordinal);
            bool allowed = VaultPolicy104.Gate(
                !Application.isEditor && Application.platform == RuntimePlatform.Android && Debug.isDebugBuild,
                AdapterCompiled, approvedStaging, core.environment == SparkEnvironment.Staging,
                core.ModeFor(ServiceId.Identity) == ServiceMode.Live, core.ModeFor(ServiceId.CloudSave) == ServiceMode.Live,
                stagingIdentity, true, identity.CloudReady && VaultPolicy104.Owner(identity.CloudUid),
                identity.IsAnonymous, identity.Busy);
            if (!allowed) throw new InvalidOperationException("Staging gate closed");

            var app = FirebaseApp.DefaultInstance;
            var user = FirebaseAuth.DefaultInstance.CurrentUser;
            if (app.Options.ProjectId != expectedStagingProject || user == null || user.IsAnonymous ||
                user.UserId != identity.CloudUid)
                throw new InvalidOperationException("Account or project mismatch");

            return new Session
            {
                uid = user.UserId, project = expectedStagingProject, epoch = epoch,
                store = new VaultStore104(AccountRoot, expectedStagingProject, user.UserId),
                doc = FirebaseFirestore.DefaultInstance.Collection(VaultPolicy104.Collection).Document(user.UserId)
            };
        }
        void Recheck(Session s){var now=Require();if(now.epoch!=s.epoch||now.uid!=s.uid||now.project!=s.project)throw new InvalidOperationException("Session changed");}
        static VaultSnapshot104 Read(DocumentSnapshot s,string uid){if(!s.Exists)return new VaultSnapshot104();long rev=s.GetValue<long>("revision");if(rev<1||rev>VaultPolicy104.MaxRevision||s.GetValue<long>("schema")!=1||s.GetValue<string>("owner")!=uid||s.GetValue<string>("scope")!=VaultPolicy104.Scope||s.GetValue<string>("mapping")!=ProgressionV103Rules.MapHash)throw new InvalidDataException("Remote schema");var raw=s.GetValue<List<long>>("levels");if(raw==null||raw.Count>130)throw new InvalidDataException("Remote levels");var levels=new int[raw.Count];for(int i=0;i<raw.Count;i++){if(raw[i]<1||raw[i]>130)throw new InvalidDataException("Remote level");levels[i]=(int)raw[i];}Array.Sort(levels);var value=new VaultSnapshot104{revision=(int)rev,operation=s.GetValue<string>("operation"),levels=levels};if(!VaultPolicy104.Snapshot(value))throw new InvalidDataException("Remote snapshot");return value;}
        static Dictionary<string,object> Encode(VaultSnapshot104 v,string uid){var levels=new List<long>();foreach(int n in v.levels)levels.Add(n);return new Dictionary<string,object>{{"schema",1L},{"owner",uid},{"scope",VaultPolicy104.Scope},{"mapping",ProgressionV103Rules.MapHash},{"revision",(long)v.revision},{"operation",v.operation},{"levels",levels}};}
        void Review(Session s,VaultState104 state){reviewed=state.server;reviewedOwner=s.uid;reviewedProject=s.project;reviewedLocalRevision=state.localRevision;}
        bool Reviewed(Session s,VaultState104 state)=>reviewed!=null&&reviewedOwner==s.uid&&reviewedProject==s.project&&reviewedLocalRevision==state.localRevision&&VaultPolicy104.Equal(reviewed,state.server);
        static void CheckForward(VaultSnapshot104 old,VaultSnapshot104 remote){if(old==null)return;if(remote.revision<old.revision||!VaultPolicy104.Contains(remote.levels,old.levels)||remote.revision==old.revision&&!VaultPolicy104.Equal(old,remote))throw new InvalidDataException("Remote rollback or inconsistent state");}
#endif
        public void ReadServer(){_ = Run(async()=>{
#if UNITY_ANDROID && SPARK_V104_FIRESTORE && !UNITY_EDITOR && DEVELOPMENT_BUILD
            Invalidate();var s=Require();var local=s.store.Load();var snap=await s.doc.GetSnapshotAsync(Source.Server);Recheck(s);if(snap.Metadata.IsFromCache||snap.Metadata.HasPendingWrites)throw new InvalidOperationException("Server evidence required");var remote=Read(snap,s.uid);CheckForward(local.server,remote);var saved=s.store.Update(local.localRevision,x=>{x.server=remote;if(x.pending!=null&&VaultPolicy104.Decision(x.pending,remote)=="ALREADY_APPLIED")x.pending=null;});Review(s,saved);Report("Server revision "+remote.revision+" / "+remote.levels.Length+" synthetic levels / "+(saved.pending==null?"no pending item":VaultPolicy104.Decision(saved.pending,remote)));
#else
            await Task.CompletedTask;Report("Cloud locked: adapter not compiled for staging Android development player");
#endif
        });}
        // Explicit button: queues synthetic selection ONLY; guest drafts never enter this route.
        public void QueueSynthetic(){_ = Run(async()=>{
#if UNITY_ANDROID && SPARK_V104_FIRESTORE && !UNITY_EDITOR && DEVELOPMENT_BUILD
            var s=Require();var local=s.store.Load();if(!Reviewed(s,local)||local.pending!=null)throw new InvalidOperationException("Fresh review and empty queue required");int count=syntheticSampleCount;if(count<0||count>130)throw new InvalidOperationException();var selected=new int[count];for(int i=0;i<count;i++)selected[i]=i+1;var pending=VaultPolicy104.Queue(local.server,selected,Guid.NewGuid().ToString("N"));s.store.Update(local.localRevision,x=>x.pending=pending);Invalidate();Report("Synthetic operation queued locally. Submit explicitly.");
#else
            Report("Cloud locked: no queue written");
#endif
            await Task.CompletedTask;});}
        public void SubmitQueued(){_ = Run(async()=>{
#if UNITY_ANDROID && SPARK_V104_FIRESTORE && !UNITY_EDITOR && DEVELOPMENT_BUILD
            Invalidate();var s=Require();var local=s.store.Load();var pending=local.pending;if(pending==null)throw new InvalidOperationException("No queue");var db=FirebaseFirestore.DefaultInstance;var desired=pending.desired;var result=await db.RunTransactionAsync<VaultSnapshot104>(async tx=>{var current=Read(await tx.GetSnapshotAsync(s.doc),s.uid);string decision=VaultPolicy104.Decision(pending,current);if(decision=="ALREADY_APPLIED")return current;if(decision!="WRITE")throw new InvalidOperationException("Revision conflict");tx.Set(s.doc,Encode(desired,s.uid));return desired;});Recheck(s);if(!VaultPolicy104.Equal(result,desired))throw new InvalidDataException("Unexpected acknowledgement");s.store.Update(local.localRevision,x=>{if(x.pending==null||!VaultPolicy104.Equal(x.pending.desired,desired))throw new InvalidOperationException("Queue changed");x.server=result;x.pending=null;});Report("Synthetic transaction acknowledged at revision "+result.revision+". No native changes.");
#else
            await Task.CompletedTask;Report("Cloud locked: no transaction");
#endif
        });}
        // Explicit conflict-resolution button after reviewing the current server revision.
        public void RebaseReviewed(){_ = Run(async()=>{
#if UNITY_ANDROID && SPARK_V104_FIRESTORE && !UNITY_EDITOR && DEVELOPMENT_BUILD
            var s=Require();var local=s.store.Load();if(!Reviewed(s,local)||local.pending==null)throw new InvalidOperationException("Fresh review required");var next=VaultPolicy104.Rebase(local.pending,local.server,Guid.NewGuid().ToString("N"));s.store.Update(local.localRevision,x=>x.pending=next);Invalidate();Report("Synthetic conflict rebased by union. Explicit submit required; previous journal backed up.");
#else
            Report("Cloud locked: no conflict changes");
#endif
            await Task.CompletedTask;});}
        public void InspectBackup(){_ = Run(async()=>{
#if UNITY_ANDROID && SPARK_V104_FIRESTORE && !UNITY_EDITOR && DEVELOPMENT_BUILD
            var s=Require();var prior=s.store.BackupPreview();Report("Previous local journal: revision "+prior.localRevision+" / pending "+(prior.pending!=null)+". Preview only; no restore.");
#else
            Report("Cloud locked: account backup not opened");
#endif
            await Task.CompletedTask;});}
    }
}
