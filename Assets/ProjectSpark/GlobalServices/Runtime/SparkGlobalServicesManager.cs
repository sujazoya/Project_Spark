using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace ProjectSpark.GlobalServices
{
    public sealed class SparkGlobalServicesManager : MonoBehaviour
    {
        public static SparkGlobalServicesManager Instance { get; private set; }
        private readonly Dictionary<ServiceId,ServiceState> states=new Dictionary<ServiceId,ServiceState>();
        private readonly Dictionary<ServiceId,string> reasons=new Dictionary<ServiceId,string>();
        public SparkLocalSandbox Sandbox {get;private set;}
        public bool IsRunning {get;private set;}
        public event Action<ServiceId,ServiceState> StateChanged;
        public ServiceState State(ServiceId id)=>states.TryGetValue(id,out var s)?s:ServiceState.Disabled;
        public string Reason(ServiceId id)=>reasons.TryGetValue(id,out var r)?r:"Not configured";
        private void Set(ServiceId id,ServiceState state,string reason) { states[id]=state;reasons[id]=reason; if(StateChanged!=null) foreach(Action<ServiceId,ServiceState> listener in StateChanged.GetInvocationList()) try{listener(id,state);}catch(Exception ex){Debug.LogWarning("Spark GS listener failed: "+ex.GetType().Name);} }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetStatics(){Instance=null;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Bootstrap()
        {
            if(!Application.isEditor || Instance!=null) return;
            var settings=Resources.Load<SparkGlobalServicesSettings>("SparkGlobalServicesSettings");
            if(settings==null||!settings.autoStartInEditor||settings.environment!=SparkEnvironment.Development) return;
            Create().StartDevelopment(settings);
        }
        public static SparkGlobalServicesManager Create()
        {
            if(!Application.isEditor || !Application.isPlaying) throw new InvalidOperationException("V1 service sandbox is Editor Play Mode only.");
            if(Instance!=null) return Instance;
            var go=new GameObject("Spark Global Services [Development]"); return go.AddComponent<SparkGlobalServicesManager>();
        }
        private void Awake(){if(Instance!=null&&Instance!=this){Destroy(gameObject);return;}Instance=this;DontDestroyOnLoad(gameObject);}
        public void StartDevelopment(SparkGlobalServicesSettings settings)
        {
            if(!Application.isEditor||!Application.isPlaying||settings==null||settings.environment!=SparkEnvironment.Development) throw new InvalidOperationException("Development Editor only.");
            if(IsRunning) return; IsRunning=true;
            foreach(var def in SparkServiceCatalog.All)
            {
                var mode=settings.ModeFor(def.Id);
                if(mode==ServiceMode.Disabled){Set(def.Id,ServiceState.Disabled,"Disabled by settings");continue;}
                if(mode!=ServiceMode.Mock){Set(def.Id,ServiceState.Blocked,"Live providers intentionally unavailable in V1");continue;}
                if(!def.MockAllowed){Set(def.Id,ServiceState.Blocked,"No mock for security-sensitive or external operations");continue;}
                if(!SparkServiceCatalog.DependenciesReady(def,mode,State)){Set(def.Id,ServiceState.Blocked,"Dependency not ready");continue;}
                Set(def.Id,ServiceState.Starting,"Starting isolated simulation");
                try {
                    if(def.Id==ServiceId.LocalProfile) Sandbox=new SparkLocalSandbox(Path.Combine(Application.dataPath,"../Library/SparkGlobalServices/Mock"));
                    Set(def.Id,ServiceState.MockReady,def.Id==ServiceId.LocalProfile||def.Id==ServiceId.LocalSave?"Local sandbox":"Lifecycle mock only; no external SDK calls");
                } catch(Exception ex){Set(def.Id,ServiceState.Failed,ex.GetType().Name);}
            }
        }
        public void StopAll()
        {
            for(int i=SparkServiceCatalog.All.Count-1;i>=0;i--){var id=SparkServiceCatalog.All[i].Id;if(State(id)!=ServiceState.Disabled)Set(id,ServiceState.Stopped,"Stopped");}
            Sandbox=null;IsRunning=false;
        }
        private void OnDestroy(){if(Instance==this){StopAll();Instance=null;}}
    }
}
