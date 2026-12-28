using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ProjectSpark.Gameplay;
using W128=ProjectSpark.Gameplay.AorusWorkshop.SparkL128Workshop;
using W129=ProjectSpark.Gameplay.SiliconWorkshop.SparkL129Workshop;
using W130=ProjectSpark.Gameplay.RecoveryLab.SparkL130Workshop;

namespace ProjectSpark.SparkV5.Pro
{
    public sealed partial class SparkEngineeringControlHub
    {
        private sealed class WorkshopProcedure
        {
            internal readonly List<(string label,Func<bool> run,Func<bool> proof)> steps=new();
            internal Func<bool> isolate;internal Func<string> evidence;
            readonly Workshop w;readonly LevelGamePlayManager m;
            internal WorkshopProcedure(Workshop w,LevelGamePlayManager m,Func<bool> isolate,Func<string> evidence)
            {this.w=w;this.m=m;this.isolate=isolate;this.evidence=evidence;}
            internal void Act(string label,Func<bool> run,Func<bool> proof=null)=>steps.Add((label,run,proof??(()=>true)));
            internal void Wait(string label,Func<bool> proof)=>Act(label,null,proof);
            internal void Gate(int stage)=>Wait("Official workshop objective "+stage,
                ()=>w.stage()==stage&&m.SatisfiedTargetCount==stage&&(stage==6?m.IsCompleted:m.HasCurrentElectricalEvaluation));
            internal void Isolate()=>Act("Isolate all native supplies",isolate,w.isolated);
            internal void Rail(int index,Action<int> select,Func<bool> probe)=>Act("Measure loaded rail "+index,()=>{select(index);return probe();});
            internal void Post(string expected,Func<bool> start,Func<bool> busy,Func<bool> verified)
            {Act("Start native POST: "+expected,start);Wait("Observe native POST: "+expected,()=>!busy()&&verified());}
            internal void Port(int index,Func<bool> action)=>Act("Verify native interface "+index,action);
            internal void RepairTicket(int fault, Func<bool> inject, Action post, Func<int,bool> diagnose,
                Action<int> site, Action<int> spare,Func<bool> inspect,Func<bool> repair, Action requalify,Func<bool> verify,Func<int> repaired)
            {
                Act("Open native fault ticket "+(fault+1),inject);post();
                Act("Measure independent fault signature",()=>diagnose(fault));
                Isolate();
                Act("Select and inspect actual repair site",()=>{site(fault);spare(fault);return inspect==null||inspect();});
                Act("Fit matched native spare",()=>w.isolated()&&repair());
                requalify();Act("Verify fresh repair evidence",verify,()=>repaired()==fault+1);
            }
            internal void Thermal(Func<bool> begin,Func<int> samples,Func<bool> load,Func<bool> loseFan,Func<bool> tripped,
                Func<bool> tripProof,Func<bool> restore,Func<bool> reset,Action coldBoots,Func<bool> fresh,Func<bool> complete)
            {
                Act("Start native loaded protection challenge",begin);
                Wait("Observe ten loaded thermal samples",()=>samples()>=10&&load());
                Act("Challenge actual fan feedback",loseFan);
                Wait("Witness latched native protection",()=>tripped()&&tripProof());
                Isolate();Act("Restore isolated fan",()=>w.isolated()&&restore());Act("Explicit protection reset",reset);
                coldBoots();Wait("Fresh post-repair boot evidence",fresh);
                Act("Start final native thermal qualification",begin);
                Wait("Observe complete thermal qualification",complete);Gate(6);
            }
        }
        private static bool CanCommissionWorkshop(Workshop w)
        {
            if(w==null||!w.owner||!w.owner.isActiveAndEnabled||w.stage()!=1||w.installed()!=31||!w.isolated())return false;
            switch(w.owner)
            {
                case W128 d: return d.Repaired==0&&d.Fault<0&&!d.IsBusy&&!d.Tripped&&d.DriveMask==1;
                case W129 d: return d.Repaired==0&&d.Fault<0&&!d.IsBusy&&!d.Tripped;
                case W130 d: return d.Repaired==0&&d.Fault==0&&d.IntakeCount==10&&!d.IsBusy&&!d.Tripped;
                default:return false;
            }
        }
        private IEnumerator RunWorkshopCommission(Workshop w,LevelGamePlayManager manager)
        {
            if(!CanCommissionWorkshop(w)||!BoardToolsIdle())
            {FinishFailure("Workshop needs a clean isolated assembly and idle native tools.");yield break;}
            var q=BuildWorkshopCommission(w,manager);
            if(q==null){FinishFailure("No native workshop procedure.");yield break;}
            var topology=manager.CircuitSystem.TopologyVersion;
            workshopCommissioning=true;workshopIsolate=q.isolate;
            foreach(var step in q.steps)
            {
                bool Valid()=>!cancelRequested&&!pauseRequested&&mode==OperatingMode.Auto&&ContextMatches(out _,false)
                    &&BoardToolsIdle()&&w.installed()==31&&manager.CircuitSystem.TopologyVersion==topology;
                if(!Valid()){FinishFailure("Workshop control, topology or isolation authority changed.");yield break;}
                currentAction=step.label;totalSteps++;SetPhase(ExecutionPhase.Running);
                if(step.run!=null&&!step.run()){FinishFailure(step.label+" rejected. "+q.evidence());yield break;}
                double until=Time.realtimeSinceStartupAsDouble+90d;
                float nextEval=0;bool ok=false;
                do
                {
                    yield return null;
                    if(!Valid()){FinishFailure("Workshop control or topology changed during "+step.label);yield break;}
                    if(NativeGateVerified(step.proof,ref nextEval)){ok=true;break;}
                }while(Time.realtimeSinceStartupAsDouble<until);
                if(!ok){FinishFailure(step.label+" did not verify. "+q.evidence());yield break;}
                completedSteps++;Note("Native workshop verified: "+step.label,false);
            }
            if(manager.IsCompleted&&manager.SatisfiedTargetCount==manager.ActiveTargetCount&&w.stage()==6)
                FinishSuccess("Native workshop diagnostics, isolated service and protected qualification verified by official evaluator.");
            else FinishFailure("Workshop ended without official completion.");
        }
        private static WorkshopProcedure BuildWorkshopCommission(Workshop w,LevelGamePlayManager m)
        {
            switch(w.owner)
            {
                case W128 d:
                {
                    var q=new WorkshopProcedure(w,m,d.Isolate,()=>d.Detail+" "+d.Message);
                    void Power()
                    {
                        q.Act("Apply isolated standby",()=>w.isolated()&&d.ApplyStandby());
                        q.Rail(0,d.ChooseRail,d.ProbeRail);q.Act("Enable main feeds",d.PowerOn);
                        q.Rail(1,d.ChooseRail,d.ProbeRail);q.Rail(5,d.ChooseRail,d.ProbeRail);
                        q.Act("Enable measured regulators",d.EnableRegulators);
                        foreach(int i in new[]{2,3,4,6})q.Rail(i,d.ChooseRail,d.ProbeRail);
                        q.Wait("Seven independent rail tests",()=>d.RailCount==7);
                    }
                    void Post(W128.PostSignal expected)=>q.Post(expected.ToString(),d.StartPost,()=>d.IsBusy,()=>d.Post==expected&&d.PostPassed==(expected==W128.PostSignal.Ready));
                    void Links(int mask)
                    {
                        q.Port(0,()=>{d.ChoosePort(0);d.ChooseMode((mask&6)!=0?1:0);return d.RunInterface();});
                        for(int i=1;i<W128.PortNames.Length;i++){int port=i;if((mask&(1<<(i-1)))!=0)q.Port(i,()=>{d.ChoosePort(port);return d.RunInterface();});}
                    }
                    void Boot(int mask){Power();Post(W128.PostSignal.Ready);Links(mask);}
                    void Fit(int port)=>q.Act("Install isolated M.2 at native port "+port,()=>{
                        if(!w.isolated())return false;d.ChoosePort(port);return d.LiftDriveArmor()&&d.SwapLaneDrive()&&d.driveArmor[port-1].activeSelf;});
                    Power();q.Gate(2);Post(W128.PostSignal.Ready);q.Gate(3);Links(1);
                    q.Wait("A-only lane matrix",()=>d.DriveMask==1&&d.LaneScenarios==1&&d.GpuWidth==16);
                    q.Isolate();Fit(4);Boot(9);
                    q.Wait("Chipset drive matrix",()=>d.DriveMask==9&&d.LaneScenarios==3&&d.GpuWidth==16);
                    q.Isolate();Fit(2);Fit(3);Boot(15);q.Gate(4);
                    q.Wait("Native four-drive lane matrix",()=>d.DriveMask==15&&d.LaneScenarios==7&&d.GpuWidth==8&&d.PortCount==5);
                    var faults=new[]{W128.PostSignal.CPU,W128.PostSignal.DRAM,W128.PostSignal.BOOT};
                    for(int i=0;i<faults.Length;i++){int f=i;q.RepairTicket(f,d.InjectFault,()=>Post(faults[f]),d.Diagnose,d.SetRepairSite,d.ChooseSpare,
                        d.InspectRepair,d.Repair,()=>Boot(15),d.VerifyRepair,()=>d.Repaired);}
                    q.Gate(5);
                    q.Thermal(d.BeginThermal,()=>d.ThermalSamples,()=>d.Amps(d.boost)>.6f,d.SimulateFanLoss,()=>d.Tripped,
                        ()=>d.ProtectionObserved&&!d.Running&&d.Standby&&d.Amps(d.boost)<.001f&&d.Amps(d.rails[2])<.001f&&d.Volts(d.rails[0])>4.7f&&d.Amps(d.rails[6])<.001f&&d.FanRpm==0,
                        d.RestoreFan,d.ResetGuard,()=>{Boot(15);q.Wait("Independent cold boot 1",()=>d.ColdBoots==1);q.Isolate();Boot(15);q.Wait("Independent cold boot 2",()=>d.ColdBoots==2);},
                        ()=>d.FreshReboot,()=>!d.IsBusy&&d.Stage==6&&d.ThermalSamples==24&&d.Peak<62f&&d.Temperature<d.Peak&&d.FanRpm>=850);
                    return q;
                }
                case W129 d:
                {
                    var q=new WorkshopProcedure(w,m,d.Isolate,()=>d.Detail+" "+d.Message);
                    void Power()
                    {
                        q.Act("Apply isolated standby",()=>w.isolated()&&d.ApplyStandby());
                        q.Rail(0,d.ChooseRail,d.ProbeRail);q.Act("Enable measured main power",d.PowerOn);
                        for(int i=1;i<d.rails.Length;i++)q.Rail(i,d.ChooseRail,d.ProbeRail);
                        q.Wait("Five independent rail tests",()=>d.RailCount==5);
                    }
                    void Post(W129.PostSignal expected)=>q.Post(expected.ToString(),d.StartPost,()=>d.IsBusy,()=>d.Post==expected&&d.PostPassed==(expected==W129.PostSignal.Ready));
                    void Links()
                    {
                        for(int i=0;i<W129.PortNames.Length;i++){int port=i;q.Port(port,()=>{d.ChoosePort(port);d.ChooseMode(W129.CorrectPortModes[port]);return d.RunInterface();});}
                        q.Wait("Eight native interface tests",()=>d.PortCount==8);
                    }
                    void Boot(){Power();Post(W129.PostSignal.Ready);Links();}
                    Power();q.Gate(2);Post(W129.PostSignal.Ready);q.Gate(3);Links();q.Gate(4);
                    var faults=new[]{W129.PostSignal.CPU,W129.PostSignal.DRAM,W129.PostSignal.BOOT};
                    for(int i=0;i<faults.Length;i++){int f=i;q.RepairTicket(f,d.InjectFault,()=>Post(faults[f]),d.Diagnose,d.SetRepairSite,d.ChooseSpare,
                        null,d.Repair,Boot,d.VerifyRepair,()=>d.Repaired);}
                    q.Gate(5);
                    q.Thermal(d.BeginThermal,()=>d.ThermalSamples,()=>d.Amps(d.boost)>.6f,d.SimulateFanLoss,()=>d.Tripped,
                        ()=>d.ProtectionObserved&&!d.Running&&d.Standby&&d.Amps(d.boost)<.001f&&d.Amps(d.rails[2])<.001f&&d.Volts(d.rails[0])>4.7f&&d.FanRpm==0,
                        d.RestoreFan,d.ResetGuard,Boot,()=>d.FreshReboot,
                        ()=>!d.IsBusy&&d.Stage==6&&d.ThermalSamples==24&&d.Peak<62f&&d.Temperature<d.Peak&&d.FanRpm>=850);
                    return q;
                }
                case W130 d:
                {
                    var q=new WorkshopProcedure(w,m,d.Isolate,()=>d.Detail+" "+d.Message);
                    void Request(){q.Act("Apply isolated standby",()=>w.isolated()&&d.ApplyStandby());q.Rail(0,d.ChooseRail,d.ProbeRail);q.Act("Enable main request",d.PowerOn);}
                    void Power(){Request();for(int i=1;i<d.rails.Length;i++)q.Rail(i,d.ChooseRail,d.ProbeRail);q.Wait("Six current boot readings",()=>d.RailCount==6);}
                    void Post(W130.PostSignal expected)=>q.Post(expected.ToString(),d.StartPost,()=>d.IsBusy,()=>d.Post==expected&&d.PostPassed==(expected==W130.PostSignal.Ready));
                    void Devices(){for(int i=0;i<W130.PortNames.Length;i++){int port=i;q.Port(port,()=>{d.ChoosePort(port);return d.ProbeDevice();});}q.Wait("Five independent device tests",()=>d.PortCount==5);}
                    void Analyze(int fault)=>q.Act("Measure case "+(fault+1),()=>{d.ChooseDiagnostic(W130.FaultTargets[fault]);return d.AnalyzeSelected();},()=>d.HasDiagnosis);
                    void Fix(int fault){q.Isolate();q.Act("Inspect exact recovery site",()=>{d.ChooseRepair(fault);return d.InspectRepair();});q.Act("Apply matching isolated recovery",()=>w.isolated()&&d.Repair());}
                    void Verify(int fault)=>q.Act("Verify fresh native case "+(fault+1),d.VerifyRepair,()=>d.Repaired==fault+1);
                    void Boot(){Power();Post(W130.PostSignal.Ready);Devices();}
                    void Thermal(){q.Act("Start native loaded thermal trial",d.BeginThermal);q.Wait("Native complete thermal trial",()=>!d.IsBusy&&d.ThermalPassed);}
                    Request();q.Rail(1,d.ChooseRail,d.ProbeRail);
                    q.Act("Measure isolated downstream EPS fault",()=>{d.ChooseRail(2);return !d.ProbeRail()&&d.Volts(d.rails[2])<.1f&&d.Volts(d.rails[3])<.1f;});
                    Post(W130.PostSignal.CPU);Analyze(0);Fix(0);Power();Verify(0);q.Gate(2);
                    q.Act("Open firmware case",d.OpenCase);Post(W130.PostSignal.Firmware);Analyze(1);Fix(1);Power();Post(W130.PostSignal.Ready);Verify(1);q.Gate(3);
                    q.Isolate();Boot();q.Act("Sign independent devices",d.SignDevices);q.Gate(4);
                    q.Act("Open cooling feedback case",d.OpenCase);Post(W130.PostSignal.Ready);Devices();Analyze(2);
                    q.Act("Start measured missing-tach challenge",d.BeginThermal);
                    q.Wait("Witness latched CPU shutdown",()=>d.Tripped&&d.ProtectionObserved&&d.Standby&&!d.Running&&d.Amps(d.boost)<.001f&&d.Amps(d.rails[3])<.001f&&d.Volts(d.rails[0])>4.7f);
                    Fix(2);q.Act("Acknowledge isolated protection reset",d.ResetProtection);
                    Boot();Thermal();Verify(2);q.Gate(5);
                    q.Isolate();Boot();Thermal();q.Act("Sign independent current-boot audit",d.SignAudit);q.Gate(6);
                    q.Wait("Native final journal and thermal evidence",()=>d.Repaired==3&&d.ThermalSamples==d.ExpectedThermalSamples&&d.Temperature<d.Peak&&d.TachRpm>=900);
                    return q;
                }
                default:return null;
            }
        }
    }
}
