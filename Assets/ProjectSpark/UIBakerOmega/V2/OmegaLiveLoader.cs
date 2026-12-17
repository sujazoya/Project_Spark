using ProjectSpark.RuntimeOmega;
using UnityEngine;
using ProjectSpark.UIManagement;
using System.Collections;
using System;

namespace ProjectSpark.SparkV5.Pro
{
    [DisallowMultipleComponent]
    public sealed class OmegaLiveLoader : MonoBehaviour
    {
        public enum Stage { Unloaded, Loading, Instantiated, Binding, Ready, Visible, Hidden, Suspended, Unloading, Failed }
        public Stage State {get;private set;}
        SparkUIManager manager;
        SparkProExecutive executive;
        SparkProLivePanel panel;
        ResourceRequest pending;
        Coroutine retention;
        bool wanted, shutdown;
        NexusCommand review;
        string parameter;
        bool queued;
        public bool Requested => wanted;
        public void Configure(SparkProExecutive owner,SparkUIManager ui)
        {
            executive=owner; manager=ui;
            ui.RegisterNative(SparkProLivePanel.PanelId,"Spark Live",SparkUILayer.Modal,"workshop",true,Show,()=>this && wanted);
            owner.PlayerReview=Review;
            Application.lowMemory+=Pressure;
        }
        bool Review(NexusCommand command,string argument)
        {
            if(panel)return panel.OpenPlayerReview(command,argument);
            if(queued)return false;
            review=command;parameter=argument;queued=true;
            if(wanted||manager.Open(SparkProLivePanel.PanelId))return true;
            queued=false;parameter=null;return false;
        }
        void Show(bool visible)
        {
            if(shutdown)return;
            wanted=visible;
            if(retention!=null){StopCoroutine(retention);retention=null;}
            if(!visible){
                queued=false;parameter=null;
                if(panel){panel.SetVisible(false);State=Stage.Hidden;retention=StartCoroutine(Expire());}
                return;
            }
            if(panel){panel.SetVisible(true);State=Stage.Visible;}
            else if(pending==null)StartCoroutine(Load());
        }
        IEnumerator Load()
        {
            State=Stage.Loading;
            var start=Time.realtimeSinceStartupAsDouble;
            pending=OmegaFrameScheduler.RequestView("SparkProLivePanel");
            yield return pending;
            var prefab=pending.asset as GameObject;
            yield return OmegaFrameScheduler.BindView(this,"omega.live",()=>wanted && !shutdown && manager && executive,
                ()=>BindPanel(prefab,start));
            pending=null;
            if(!panel && State==Stage.Loading)State=Stage.Unloaded;
        }
        void BindPanel(GameObject prefab,double start)
        {
            try{
                if(!prefab||!prefab.TryGetComponent<SparkProLivePanel>(out var view)||view.PrefabVersion!=SparkProLivePanel.CurrentPrefabVersion)
                    throw new InvalidOperationException("Missing or incompatible SparkProLivePanel prefab");
                using(new Unity.Profiling.ProfilerMarker("Omega.Live.Instantiate").Auto())
                    panel=Instantiate(view);
                State=Stage.Instantiated;
                panel.gameObject.SetActive(false);
            }catch(Exception e){Fail(e);}
            if(!panel)return;
            if(!panel||!wanted||!manager||!executive){Release();return;}
            try{
                State=Stage.Binding;
                using(new Unity.Profiling.ProfilerMarker("Omega.Live.Bind").Auto())panel.Bind(executive,manager);
                State=Stage.Ready;
                panel.SetVisible(true);State=Stage.Visible;
                if(queued){queued=false;if(!panel.OpenPlayerReview(review,parameter))Debug.LogWarning("Omega review could not be presented");parameter=null;}
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Debug.Log($"[SparkUIOmega] Live ready {(Time.realtimeSinceStartupAsDouble-start)*1000:F1} ms");
#endif
            }catch(Exception e){Fail(e);}
        }
        void Fail(Exception e){
            Debug.LogException(e,this);wanted=false;queued=false;parameter=null;Release();
            if(manager)manager.Close(SparkProLivePanel.PanelId);
            State=Stage.Failed;
        }
        IEnumerator Expire(){
            yield return new WaitForSecondsRealtime(OmegaSettings.Current.retentionSeconds);
            retention=null;Pressure();
        }
        public void Pressure(){
            if(!wanted&&panel&&!panel.NexusDetached&&(!panel.Nexus||panel.Nexus.Workflow==null||!panel.Nexus.Workflow.Busy))Release();
        }
        void Release(){
            State=Stage.Unloading;
            if(panel){var old=panel;panel=null;old.gameObject.SetActive(false);Destroy(old.gameObject);}
            State=Stage.Unloaded;
        }
        void OnApplicationPause(bool paused){
            if(panel&&wanted)State=paused?Stage.Suspended:Stage.Visible;
        }
        void OnDestroy(){
            shutdown=true;Application.lowMemory-=Pressure;
            if(executive&&executive.PlayerReview==Review)executive.PlayerReview=null;
            if(manager&&manager.Find(SparkProLivePanel.PanelId))manager.Unregister(SparkProLivePanel.PanelId);
            Release();
        }
    }
}
