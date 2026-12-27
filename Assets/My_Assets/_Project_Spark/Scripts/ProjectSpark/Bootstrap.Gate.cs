using System;
using UnityEngine;
using UnityEngine.EventSystems;
using ProjectSpark.CircuitGate;

namespace ProjectSpark.Bootstrap
{
    public sealed partial class Bootstrap
    {
        SparkGateCoordinator sceneGate;
        int sceneTicket;
        bool HubReady()=>this && navigation==Navigation.Hub && ownsPause && registered &&
            panels && cover && cover.gameObject.activeInHierarchy && EventSystem.current;
        bool LabReady()=>this && navigation==Navigation.Playing && page==Page.Lab && !ownsPause &&
            levels && Loaded(levels.ActiveLevelIndex) && input && input.isActiveAndEnabled;

        internal static bool RestoreGateError()
        {
            if(!owner||!owner.screen||!owner.cover||!owner.launcher)return false;
            owner.Fail("gate_recovery","The workbench could not be restored. Retry from the hub.",owner.RetryBinding);
            return owner.ErrorReady();
        }
        bool ErrorReady()=>this && navigation==Navigation.Failed && page==Page.Error &&
            cover && cover.gameObject.activeInHierarchy && EventSystem.current && EventSystem.current.isActiveAndEnabled;

        void GateEnter()
        {
            if(Maintenance){EnterNative();return;}
            if(navigation!=Navigation.Welcome && navigation!=Navigation.Failed)return;
            SparkGateRoute.Run("Opening laboratory",(gate,id)=>{
                sceneGate=gate;sceneTicket=id;
                EnterNative();
                if(gate&&navigation!=Navigation.Loading){sceneGate=null;SparkGateRoute.Failed(gate,id,"Entry blocked",()=>this&&page==Page.Error);}
            },()=>this&&(page==Page.Welcome||ErrorReady()));
        }
        internal static void ResetThroughOwner(Action reset)
        {
            var boot=owner;
            if(!boot){reset();return;}
            if(boot.Working||!(boot.LabReady()||boot.HubReady()))return;
            SparkGateRoute.Run("Reopening laboratory",(gate,id)=>{
                if(boot.Working){if(gate)gate.ResolveFailure(id,"Finish the active operation",boot.LabReady()||boot.HubReady());return;}
                boot.sceneGate=gate;boot.sceneTicket=id;
                reset();
            },()=>boot&&(boot.LabReady()||boot.HubReady()));
        }
        void GateHub()
        {
            SparkGateRoute.Run("Returning to hub",(gate,id)=>{
                if(!Working)OpenHubNative();
                if(!gate)return;
                if(HubReady()&&page==Page.Home)gate.Ready(id,"Hub ready");
                else SparkGateRoute.Failed(gate,id,"Hub unavailable",()=>LabReady()||ErrorReady());
            },LabReady);
        }
        void GatePick(int index)
        {
            SparkGateRoute.Run("Opening level",(gate,id)=>{
                bool opened=false;
                switchingLevel=true;
                try
                {
                    if(navigation==Navigation.Hub&&CanPlay(index)&&
                        (Loaded(index)||(!Working&&progress.StartLevel(index)))&&Loaded(index))
                    {
                        ResumeLabNative();
                        if(gate && navigation==Navigation.Playing && Loaded(index) && !LabReady())
                        {
                            StartCoroutine(WaitForInput(gate,id,index));
                            return;
                        }
                        opened=LabReady()&&Loaded(index);
                    }
                    else Error("Level unavailable. Check the campaign and retry.",Campaign);
                }
                finally {switchingLevel=false;}
                if(!gate)return;
                if(opened) ReadyAfterLevelCleanup(gate,id,index);
                else SparkGateRoute.Failed(gate,id,$"Level unavailable: {navigation}/{page}, allowed={CanPlay(index)}, busy={Working}",()=>HubReady()||ErrorReady());
            },HubReady);
        }
        System.Collections.IEnumerator WaitForInput(SparkGateCoordinator gate,int id,int index)
        {
            double deadline=Time.realtimeSinceStartupAsDouble+5;
            gate.Report(id,"Restoring controls");
            while(gate&&gate.ActiveTicket==id&&Time.realtimeSinceStartupAsDouble<deadline)
            {
                if(LabReady()&&Loaded(index)){ReadyAfterLevelCleanup(gate,id,index);yield break;}
                yield return null;
            }
            if(gate&&gate.ActiveTicket==id)SparkGateRoute.Failed(gate,id,"Controls unavailable",HubReady);
        }
        // Direct level routes and hub level selection share the same native safety gate.
        internal static bool CanMaintainLevelMemory() =>
            owner && owner.LabReady() && !owner.Working && owner.academyRequests.Count == 0 &&
            !ProjectSpark.RuntimeOmega.OmegaFrameScheduler.HasPendingPresentationWork;
        internal static bool IsPerformanceGameplayReady() => owner && owner.LabReady();
        internal static string ActivePerformanceLevel() => owner && owner.levels && owner.levels.ActiveLevel
            ? owner.levels.ActiveLevel.LevelId : "";

        void ReadyAfterLevelCleanup(SparkGateCoordinator gate,int id,int index)
        {
            gate.ReadyAfterLayoutCleanup(id,
                () => LabReady() && Loaded(index),
                () => HubReady() || ErrorReady(),
                () => LabReady() && Loaded(index) && CanMaintainLevelMemory() && levels.LayoutLoader.CanReclaimUnusedAssets);
        }

        void ApplyGateSettings()
        {
            var gate=SparkCircuitGate.Instance;
            if(!gate)return;
            gate.SetAudio(PlayerPrefs.GetInt(Pref+"GateSound",0)==1,.65f);
            gate.SetReducedMotion(PlayerPrefs.GetInt(Pref+"GateMotion",0)==1);
        }
    }
}
