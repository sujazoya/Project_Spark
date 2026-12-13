using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectSpark.Gameplay;
using ProjectSpark.Circuit;
using ProjectSpark.Electrical;
using ProjectSpark.Measurement;
using ProjectSpark.Scan;
using ProjectSpark.AI;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.UI.VisualTeaching;
using AAAUI.VFX;
namespace ProjectSpark.UniversalVFX.Native {
    /// <summary>Runtime-only host. Never edits a level, prefab, renderer or native authority.</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(300)]
    public sealed class SparkVFXAutonomous : MonoBehaviour {
        static SparkVFXAutonomous instance;
        SparkVFXAutoSettings settings;
        SparkVFXService service; SparkVFXNativeIntegration events; SparkVFXNativeWireRegistry wires;
        SparkVFXAutoDevices devices; SparkVFXAutoHUD hud;
        LevelGamePlayManager manager; SparkLevelLayoutLoader loader; SparkLevelLayout currentLayout;
        float next; bool dirty=true, ownsBindings; string lastStatus;
        IEnumerator discovery;
        int reportedBoundSources = -1;
        public string Status {get;private set;}="Awaiting gameplay";
        public int BoundSources=>events?events.BoundSourceCount:0;
        public int TrackedDevices=>devices?devices.TrackedCount:0;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatic(){instance=null;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Boot(){
            if(instance)return;var config=Resources.Load<SparkVFXAutoSettings>("SparkVFXAutoSettings");
            if(!config||!config.enabledByDefault)return;
            if(!config.database){Debug.LogError("[Spark VFX V4] Database missing. Run Repair Automatic Assets in the V4 Studio.");return;}
            var root=new GameObject("Spark Universal VFX V4 [Runtime]");root.SetActive(false);DontDestroyOnLoad(root);
            var host=root.AddComponent<SparkVFXAutonomous>();instance=host;host.settings=config;
            host.service=root.AddComponent<SparkVFXService>();host.service.database=config.database;host.service.smokeFlipbook=config.smokeFlipbook;host.service.fireFlipbook=config.fireFlipbook;host.service.sparkStreak=config.sparkStreak;host.service.prewarm=0;
            host.hud=root.AddComponent<SparkVFXAutoHUD>();host.hud.enabled=false;
            host.events=root.AddComponent<SparkVFXNativeIntegration>();host.events.enabled=false;host.events.service=host.service;host.events.automaticMode=true;host.events.autoHUD=host.hud;host.events.inspectionMaterial=config.inspectionMaterial;
            host.wires=root.AddComponent<SparkVFXNativeWireRegistry>();host.wires.enabled=false;host.wires.service=host.service;host.wires.skipNativeGlow=true;host.wires.width=.018f;
            host.devices=root.AddComponent<SparkVFXAutoDevices>();host.devices.service=host.service;host.devices.settings=config;host.devices.enabled=false;
            root.SetActive(true);
        }
        void OnEnable(){SceneManager.sceneLoaded+=SceneLoaded;SceneManager.sceneUnloaded+=SceneUnloaded;SceneManager.activeSceneChanged+=ActiveChanged;dirty=true;}
        void OnDisable(){SceneManager.sceneLoaded-=SceneLoaded;SceneManager.sceneUnloaded-=SceneUnloaded;SceneManager.activeSceneChanged-=ActiveChanged;discovery=null;Release();}
        void OnDestroy(){if(instance==this)instance=null;}
        void SceneLoaded(Scene scene,LoadSceneMode mode){dirty=true;}
        void SceneUnloaded(Scene scene){dirty=true;if(!manager||!manager.gameObject.scene.isLoaded)Release();}
        void ActiveChanged(Scene oldScene,Scene newScene){dirty=true;}
        void Loaded(SparkLevelLayout layout){currentLayout=layout;devices.Clear();dirty=true;}
        void Unloaded(){currentLayout=null;devices.Clear();service.StopAll();dirty=true;}
        void SetLoader(SparkLevelLayoutLoader value){if(loader==value)return;if(loader){loader.LayoutLoaded-=Loaded;loader.LayoutUnloaded-=Unloaded;}loader=value;currentLayout=loader?loader.ActiveLayout:null;if(loader){loader.LayoutLoaded+=Loaded;loader.LayoutUnloaded+=Unloaded;}}
        void Release(){if(events)events.enabled=false;if(wires)wires.enabled=false;if(devices){devices.enabled=false;devices.Clear();}if(hud)hud.enabled=false;if(service)service.StopAll();SetLoader(null);manager=null;currentLayout=null;ownsBindings=false;reportedBoundSources=-1;}
        static bool Valid<T>(T x) where T:Behaviour=>x&&x.isActiveAndEnabled&&x.gameObject.scene.IsValid()&&x.gameObject.scene.isLoaded;
        static T Unique<T>(Scene preferred) where T:Behaviour {
            T local=null,global=null;int lc=0,gc=0;
            foreach(var item in FindObjectsByType<T>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)){
                if(!Valid(item))continue;global=item;gc++;if(item.gameObject.scene==preferred){local=item;lc++;}}
            return lc==1?local:lc>1?null:gc==1?global:null;
        }
        void LateUpdate()
        {
            if (dirty || discovery == null && Time.unscaledTime >= next)
            {
                // Bind immediately when a scene or layout changes. Refresh late
                // optional owners across frames while leaving current listeners active.
                discovery = Discover(!dirty && ownsBindings);
                dirty = false;
                next = Time.unscaledTime + Mathf.Clamp(settings.discoveryInterval, .5f, 5f);
            }
            if (discovery != null && !discovery.MoveNext()) discovery = null;
        }
        void Report(string status){Status=status;if(lastStatus==status)return;lastStatus=status;Debug.Log("[Spark VFX V4] "+status,this);}
        IEnumerator Discover(bool spreadAcrossFrames){
            if(!settings.enabledByDefault){Release();Report("Disabled by settings");yield break;}
            var candidate=Unique<LevelGamePlayManager>(SceneManager.GetActiveScene());
            if(!candidate){Release();Report("No unique active gameplay manager; dormant");yield break;}
            if (spreadAcrossFrames) yield return null;
            // Fresh-install mode does not compete with an existing configured V1–V3 service.
            foreach(var existing in FindObjectsByType<SparkVFXNativeIntegration>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))if(existing!=events&&Valid(existing)){Release();Report("Existing enabled native VFX integration owns gameplay; automatic host dormant");yield break;}
            if (spreadAcrossFrames) yield return null;
            foreach(var existing in FindObjectsByType<SparkVFXNativeBridge>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))if(Valid(existing)){Release();Report("Existing VFX bridge owns gameplay; automatic host dormant");yield break;}
            if (spreadAcrossFrames) yield return null;
            if (!Valid(candidate)) { dirty = true; yield break; }
            if(manager!=candidate){Release();manager=candidate;}
            var scene=manager.gameObject.scene;var circuit=Valid(manager.CircuitSystem)?manager.CircuitSystem:null;var solver=Valid(manager.ElectricalSolver)?manager.ElectricalSolver:null;
            var layoutLoader=Valid(manager.LayoutLoader)?manager.LayoutLoader:null;SetLoader(layoutLoader);
            var selection=Unique<SparkSelectionController>(scene);
            if (spreadAcrossFrames) yield return null;
            var scanner=Unique<SparkScanSystem>(scene);
            if (spreadAcrossFrames) yield return null;
            var measure=Unique<SparkMeasurementSystem>(scene);
            if (spreadAcrossFrames) yield return null;
            var teaching=Unique<SparkVisualTeachingManager>(scene);
            if (spreadAcrossFrames) yield return null;
            var assistant=Unique<SparkAIUnifiedAssistant>(scene);
            if (spreadAcrossFrames) yield return null;
            var character=Unique<SparkCharacterAnimationController>(scene);
            if (spreadAcrossFrames) yield return null;
            var builder=Unique<SignalWireBuilder>(scene);
            if (spreadAcrossFrames) yield return null;
            var registry=Unique<SparkWireRegistry>(scene);
            if (!Valid(candidate) || candidate.CircuitSystem != circuit && Valid(candidate.CircuitSystem) ||
                candidate.ElectricalSolver != solver && Valid(candidate.ElectricalSolver))
            { dirty = true; yield break; }
            bool change=!ownsBindings||events.levels!=manager||events.circuit!=circuit||events.solver!=solver||events.layouts!=layoutLoader||events.selection!=selection||events.scanner!=scanner||events.measurement!=measure||events.teaching!=teaching||events.assistant!=assistant||events.character!=character||events.wireBuilder!=builder;
            if(change){events.enabled=false;events.levels=manager;events.circuit=circuit;events.solver=solver;events.layouts=layoutLoader;events.selection=selection;events.scanner=scanner;events.measurement=measure;events.teaching=teaching;events.assistant=assistant;events.character=character;events.wireBuilder=builder;events.aiFeedback=settings.voiceFeedback;events.teachingFeedback=settings.screenFeedback;events.missionFeedback=settings.screenFeedback;events.measurementFeedback=settings.screenFeedback;events.burnFeedback=false;events.solverFailureFeedback=settings.screenFeedback;events.enabled=true;}
            if(wires.registry!=registry||wires.solver!=solver||wires.enabled!=(bool)(registry&&solver&&settings.fallbackWireFlow)){wires.enabled=false;wires.registry=registry;wires.solver=solver;wires.enableOverlay=settings.fallbackWireFlow;wires.enabled=registry&&solver&&settings.fallbackWireFlow;}
            if(!settings.fallbackWireFlow&&wires.enabled)wires.enabled=false;
            service.observer=selection&&selection.SelectionCamera&&selection.SelectionCamera.isActiveAndEnabled?selection.SelectionCamera:Camera.main;
            hud.enabled=settings.screenFeedback||settings.voiceFeedback;hud.showStatus=settings.screenFeedback;hud.showVoice=settings.voiceFeedback;hud.BindCharacter(character);
            devices.enabled=true;devices.Reconcile(solver,currentLayout,scene);ownsBindings=true;
            int boundSources = events.BoundSourceCount;
            if (reportedBoundSources != boundSources)
            {
                reportedBoundSources = boundSources;
                Report("Automatic gameplay binding active; sources="+boundSources+"; unresolved or ambiguous optional channels remain quiet.");
            }
        }
    }
}
