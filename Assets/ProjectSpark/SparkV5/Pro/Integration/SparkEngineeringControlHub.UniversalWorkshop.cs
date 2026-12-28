using System;
using System.Collections;
using System.Linq;
using AAAUI.VFX;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.Gameplay;
using UnityEngine;

namespace ProjectSpark.SparkV5.Pro
{
    public sealed partial class SparkEngineeringControlHub
    {
        private sealed class Workshop
        {
            internal MonoBehaviour owner;
            internal SparkLevelLayout layout;
            internal Func<int> stage,installed;
            internal Func<bool> isolated,guardClosed,open,seat,secure,latch;
            internal Func<int,bool> tighten,prepare;
            internal Action<int> site,part;
            internal Action rotate;
            internal Func<bool> intake;
            internal string[] labels;
            // Extracted from all three native controllers' PartForSite and mountOrder arrays.
            private static readonly int[] Stock={0,1,2,2,3}, Clamp={0,3,1,2};
            internal bool Execute(int action)
            {
                if(!isolated()||stage()!=0)return false;
                if(action==5)return open()&&!guardClosed();
                if(action==6)return intake!=null&&installed()==31&&intake()&&stage()>0;
                if((installed()&(1<<action))!=0)return false;
                site(action);part(Stock[action]);
                if(prepare!=null&&!prepare(action))return false;
                bool aligned=seat();
                for(int i=0;i<3&&!aligned;i++){rotate();aligned=seat();}
                if(!aligned)return false;
                if(action==1)foreach(int corner in Clamp)if(!tighten(corner))return false;
                if((action==2||action==3)&&!latch())return false;
                return secure()&&(installed()&(1<<action))!=0;
            }
            internal int Next(out string label)
            {
                if(stage()!=0){label="Use native rail, POST, interface and diagnostic controls";return -1;}
                if(guardClosed()){label="Open socket guard";return 5;}
                int mask=installed();
                for(int i=0;i<5;i++)if((mask&(1<<i))==0){label="Seat and secure "+labels[i];return i;}
                if(intake!=null){label="Inspect ten native landmarks and submit intake";return 6;}
                label="Await native assembly gate";return -1;
            }
        }
        private Workshop activeWorkshop,pendingWorkshop;
        private bool workshopCommissioning;
        private Func<bool> workshopIsolate;
        private int pendingWorkshopAction,pendingWorkshopMask;
        private static Workshop FindWorkshop(SparkLevelLayout layout)
        {
            if(!layout||!layout.LevelDefinition)return null;
            switch(layout.LevelDefinition.LevelNumber)
            {
                case 128:
                {
                    var found=layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.AorusWorkshop.SparkL128Workshop>(true);
                    if(found.Length!=1)return null;
                    var b=found[0];
                    if(!b||b.layout!=layout||b.service==null||b.service.Length!=5||!b.retention||!b.socketLever||
                        b.driveArmor==null||b.driveArmor.Length==0||!b.driveArmor[0]||
                        b.service.Any(p=>p==null||!p.model)||b.supplies==null||b.supplies.Any(p=>!p))return null;
                    return new Workshop{owner=b,layout=layout,stage=()=>b.Stage,installed=()=>b.Installed,
                        isolated=()=>!b.Standby&&b.supplies.All(p=>!p.IsOutputActive),
                        guardClosed=()=>(b.Installed&1)==0&&(b.retention.activeSelf||b.socketLever.activeSelf),
                        open=b.OpenGuard,site=b.ChooseSite,part=b.ChoosePart,
                        prepare=action=>action!=4||!b.driveArmor[0].activeSelf||
                            (b.LiftDriveArmor()&&!b.driveArmor[0].activeSelf),
                        rotate=b.RotatePart,seat=b.Seat,tighten=b.Tighten,latch=b.LatchDimm,secure=b.Secure,
                        labels=b.service.Select(p=>p.name).ToArray()};
                }
                case 129:
                {
                    var found=layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.SiliconWorkshop.SparkL129Workshop>(true);
                    if(found.Length!=1)return null;
                    var b=found[0];
                    if(!b||b.layout!=layout||b.service==null||b.service.Length!=5||!b.cover||
                        b.service.Any(p=>p==null||!p.model)||b.supplies==null||b.supplies.Any(p=>!p))return null;
                    return new Workshop{owner=b,layout=layout,stage=()=>b.Stage,installed=()=>b.Installed,
                        isolated=()=>!b.Standby&&b.supplies.All(p=>!p.IsOutputActive),
                        guardClosed=()=>b.cover.activeSelf,open=b.OpenGuard,site=b.ChooseSite,part=b.ChoosePart,
                        rotate=b.RotatePart,seat=b.Seat,tighten=b.Tighten,latch=b.LatchDimm,secure=b.Secure,
                        labels=b.service.Select(p=>p.name).ToArray()};
                }
                case 130:
                {
                    var found=layout.GetComponentsInChildren<global::ProjectSpark.Gameplay.RecoveryLab.SparkL130Workshop>(true);
                    if(found.Length!=1)return null;
                    var b=found[0];
                    if(!b||b.layout!=layout||b.service==null||b.service.Length!=5||!b.cover||b.diagnostics==null||b.diagnostics.Length!=10||
                        b.diagnostics.Any(p=>p==null||!p.selectable)||
                        b.service.Any(p=>p==null||!p.model)||b.supplies==null||b.supplies.Any(p=>!p))return null;
                    return new Workshop{owner=b,layout=layout,stage=()=>b.Stage,installed=()=>b.Installed,
                        isolated=()=>!b.Standby&&b.supplies.All(p=>!p.IsOutputActive),
                        guardClosed=()=>b.cover.activeSelf,open=b.OpenGuard,site=b.ChooseSite,part=b.ChoosePart,
                        rotate=b.RotatePart,seat=b.Seat,tighten=b.Tighten,latch=b.LatchDimm,secure=b.Secure,
                        labels=b.service.Select(p=>p.name).ToArray(),
                        intake=()=>
                        {
                            if(b.Stage!=0||b.Standby||b.Installed!=31)return false;
                            b.UseInventory(true);
                            for(int i=0;i<b.diagnostics.Length;i++)
                            {b.ChooseDiagnostic(i);if(!b.InspectLandmark())return false;}
                            return b.IntakeCount==10&&b.RecordIntake();
                        }};
                }
                default:return null;
            }
        }
        private string WorkshopPreview(SparkAILevelContext level)
        {
            var w=FindWorkshop(level.Layout);if(w==null)return null;
            w.Next(out string label);
            return "Native workshop assembly: "+label+". Auto mode uses native powered diagnostic procedures only from a clean isolated assembly.";
        }
        private string SuggestWorkshop(SparkAILevelContext level)
        {
            var w=FindWorkshop(level.Layout);if(w==null)return null;
            ClearPending();
            if(!w.owner.isActiveAndEnabled||!w.isolated())return Message("Isolate the virtual workshop bench.");
            int action=w.Next(out string label);
            if(action<0)return Message(label);
            pendingWorkshop=w;pendingWorkshopAction=action;pendingWorkshopMask=w.installed();pendingBoardLabel=label;
            return Message("SUGGESTION ONLY: "+label+". Approve One to use the original workshop controls.");
        }
        private string ApproveWorkshop(LevelGamePlayManager manager,SparkAILevelContext level)
        {
            var w=pendingWorkshop;
            if(!NoCompetingReview(level,out string reason)){ClearPending();return Message(reason);}
            if(w==null||!w.owner||w.layout!=level.Layout||w.installed()!=pendingWorkshopMask||w.Next(out _)!=pendingWorkshopAction)
            {ClearPending();return Message("Workshop changed. Request a new suggestion.");}
            return BeginWorkshop(w,manager,level,true);
        }
        private string BeginWorkshop(Workshop w,LevelGamePlayManager manager,SparkAILevelContext level,bool single)
        {
            if(w==null||!w.owner||!w.owner.isActiveAndEnabled||!w.isolated()||SignalWireBuilder.AnyWireDrawing||mode==OperatingMode.Manual||
                (performer&&performer.IsPerforming)||(existingRecorder&&(existingRecorder.IsRecording||existingRecorder.IsExecuting)))
                return Message("Native isolated workshop is unavailable. Manual play remains available.");
            if(w.Next(out string label)<0&&(single||mode!=OperatingMode.Auto||!CanCommissionWorkshop(w)))return Message(label);
            ClearPending();activeWorkshop=w;activeRoot=level.Layout.transform;activeCircuit=manager.CircuitSystem;activePlan=null;
            cancelRequested=pauseRequested=false;completedSteps=totalSteps=0;currentAction=label;
            WiringOperationRevision++;SetPhase(ExecutionPhase.Running);
            activeRoutine=StartCoroutine(GuardV12Routine(RunWorkshop(w,manager,single)));
            return Message("Native workshop sequence started. Auto commissioning requires official native readback.");
        }
        private IEnumerator RunWorkshop(Workshop w,LevelGamePlayManager manager,bool single)
        {
            yield return null;
            for(int i=0;i<7;i++)
            {
                while(pauseRequested&&!cancelRequested)
                {
                    if(!ContextMatches(out string issue,false)){FinishFailure(issue);yield break;}
                    if(phase!=ExecutionPhase.Paused)SetPhase(ExecutionPhase.Paused);
                    yield return null;
                }
                if(cancelRequested){FinishCancelled();yield break;}
                if(!ContextMatches(out string reason,false)||SignalWireBuilder.AnyWireDrawing)
                {FinishFailure(reason??"Player tool became active.");yield break;}
                int step=w.Next(out string label);
                if(step<0)break;
                totalSteps++;currentAction=label;SetPhase(ExecutionPhase.Running);
                if(!w.Execute(step)){FinishFailure(label+" did not verify through native workshop controls.");yield break;}
                completedSteps++;Note("Native verified: "+label,false);
                if(single){FinishNativeHandoff("Approved native workshop action verified.");yield break;}
                yield return null;
            }
            double until=Time.realtimeSinceStartupAsDouble+8d;
            while(Time.realtimeSinceStartupAsDouble<until)
            {
                if(cancelRequested){FinishCancelled();yield break;}
                if(!ContextMatches(out string reason,false)){FinishFailure(reason);yield break;}
                if(w.installed()==31&&manager.HasCurrentElectricalEvaluation&&manager.SatisfiedTargetCount>=1)
                {
                    if(mode==OperatingMode.Auto&&!single&&CanCommissionWorkshop(w))
                        yield return RunWorkshopCommission(w,manager);
                    else FinishNativeHandoff("Native workshop assembly verified. Continue through the original controls.");
                    yield break;
                }
                yield return null;
            }
            FinishFailure("Workshop assembly did not produce fresh official objective readback.");
        }
    }
}
