using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ProjectSpark.Gameplay;
using UnityEngine;

namespace ProjectSpark.SparkV5.Pro
{
    public sealed partial class SparkEngineeringControlHub
    {
        // One sequencer: native commands are the only authority. Board-specific adapters
        // describe measurement and service operations, never wires or objective writes.
        private sealed class AdvancedProcedure
        {
            internal Func<bool> toggle;
            internal Func<string> evidence;
            internal Func<bool> powered;
            internal Func<int> replayProgress;
            internal SparkSwitch allowedFaultVia;
            internal readonly List<(string label,Func<bool> perform,Func<bool> verified,bool jumper)> steps=new();
            private readonly SparkUniversalBoardContract b;
            private readonly LevelGamePlayManager manager;
            internal AdvancedProcedure(SparkUniversalBoardContract board,LevelGamePlayManager m,Func<bool> power,Func<string> readback)
            {b=board;manager=m;toggle=power;evidence=readback;powered=board.powered;}
            internal void Act(string label,Func<bool> action,Func<bool> verify=null,bool jumper=false)
                => steps.Add((label,action,verify??(()=>true),jumper));
            internal void Wait(string label,Func<bool> verify,bool jumper=false) => Act(label,null,verify,jumper);
            internal void Fault(string label,Func<bool> action,SparkSwitch via=null)
                => Act(label,()=>{allowedFaultVia=via;return action();});
            internal void VerifyRestoredVia()=>Act("Verify reworked native barrel",()=>
            {
                if(allowedFaultVia!=null&&!allowedFaultVia.IsConducting)return false;
                allowedFaultVia=null;return true;
            });
            internal void Gate(int stage) => Wait("Official objective "+stage,
                ()=>b.stage()==stage&&manager.SatisfiedTargetCount==stage&&
                (stage==6?manager.IsCompleted:manager.HasCurrentElectricalEvaluation));
            internal void Power(bool on) => Act(on?"Enable native bench":"Isolate native bench",
                ()=>powered()!=on&&toggle(),()=>powered()==on);
            internal void Trial(string label,Func<bool> run,Func<bool> done)=>Act(label,run,done);
            internal void Spare(int fault, int site, Action<int> selectSite,Action selectSpare,
                Func<bool> repair,Func<bool> inspect=null)
            {
                if(inspect!=null)Act("Inspect native via entry layer",()=>inspect()||inspect());
                Act("Select diagnosed footprint and matching spare",()=>
                {
                    if(powered()||site<0||site>=b.parts.Length)return false;
                    selectSite(site);
                    for(int i=0;i<=fault;i++)selectSpare();
                    return repair();
                });
            }
            internal void Witness(string id,Func<bool> ready,Func<bool> open,Func<bool> inhibited,
                Func<bool> restore,Func<bool> restored,Action requalify,Func<bool> fresh,
                Func<bool> reset,Action finalEvidence=null)
            {
                Wait("Independent protected readiness",ready);
                Act("Open "+id+" in native circuit",open,inhibited,true);
                Act("Restore "+id+" in native circuit",restore,restored,true);
                requalify();Wait("Fresh post-interruption native evidence",fresh);
                Act("Explicit native safety reset",reset);finalEvidence?.Invoke();Gate(6);
            }
            internal void Protected(string id,Func<bool> ready,Func<bool> start,Func<bool> live,
                Func<bool> open,Func<bool> inhibited,Func<bool> restore,Func<bool> restored,
                Action requalify,Func<bool> fresh,Func<bool> reset,Func<bool> end,
                Action extraWitness=null)
            {
                Wait("Fresh native protected readiness",ready);
                extraWitness?.Invoke();
                Act("Start native protected trial",start);
                Wait("Observe actual protected output",live);
                Act("Open "+id+" through native controller",open,inhibited,true);
                Act("Restore "+id+" through native controller",restore,restored,true);
                requalify();
                Wait("Fresh post-interruption qualification",fresh);
                Act("Explicit native safety reset",reset);
                Act("Start newly authorized protected trial",start);
                Wait("Verify complete protected trial",end);
                Gate(6);
            }
        }

        private static bool CanCommissionAdvanced(SparkUniversalBoardContract b)
        {
            if(b==null||!b.owner||b.stage()!=2||b.powered())return false;
            switch(b.owner)
            {
                case global::ProjectSpark.Gameplay.SparkLevel106Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.SparkLevel110Process d: return !d.Testing;
                case global::ProjectSpark.Gameplay.DeterministicGrid.SparkLevel118Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.MotionCitadel.SparkLevel119Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.AxisForge.SparkLevel120Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.PerceptionNexus.SparkLevel121Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.AutonomySentinel.SparkLevel122Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.FlightSovereign.SparkLevel123Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.OrbitalBastion.SparkLevel124Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.SignalHorizon.SparkLevel125Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.EclipseCore.SparkLevel126Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.ThermalAegis.SparkLevel127Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.HiddenLayers.SparkLevel101Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.SignalPhantom.SparkLevel102Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.PowerCore.SparkLevel103Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.MemoryMatrix.SparkLevel104Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.ExpansionNexus.SparkLevel105Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.SparkLevel107Process d: return d.Repairs==0;
                case global::ProjectSpark.Gameplay.ThermalEndurance.SparkLevel109Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.SignalCrucible.SparkLevel111Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.EmcGauntlet.SparkLevel112Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.RedundancyCitadel.SparkLevel113Process d: return d.Repairs==0;
                case global::ProjectSpark.Gameplay.ThermalDominion.SparkLevel114Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.SecureEnclave.SparkLevel115Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.DataPhoenix.SparkLevel116Process d: return d.Repaired==0;
                case global::ProjectSpark.Gameplay.PacketCitadel.SparkLevel117Process d: return d.Repaired==0;
                default:return false;
            }
        }

        private IEnumerator RunAdvancedCommissioning(SparkUniversalBoardContract b,LevelGamePlayManager manager)
        {
            if(!CanCommissionAdvanced(b)||!BoardToolsIdle()||!ReadUniversalBoard(b,manager,out string reason)||
                boardActual.Count!=b.routes.Length||!b.parts.All(x=>x.contact.IsClosed)||
                b.routes.Any(x=>x.via&&!x.via.IsConducting))
            {FinishFailure("Advanced board initial isolated continuity is not verified.");yield break;}
            var procedure=BuildAdvancedProcedure(b,manager);
            if(procedure==null||procedure.steps.Count==0)
            {FinishFailure("No reviewed native commissioning procedure.");yield break;}
            var r=b.routes[b.routes.Length-1]; // all bindings concatenate their serialized native jumper last
            var jumper=TerminalPair(r.from,r.to);
            universalBoardCommissioning=true;
            advancedTogglePower=procedure.toggle;
            foreach(var step in procedure.steps)
            {
                if(!CheckBoardCommission(b,manager,jumper,step.jumper,out reason,procedure.allowedFaultVia))
                {FinishFailure(reason);yield break;}
                if(pauseRequested){FinishFailure("Diagnostic pause requested; isolating the native bench.");yield break;}
                currentAction=step.label;totalSteps++;SetPhase(ExecutionPhase.Running);
                if(step.perform!=null&&!step.perform())
                {FinishFailure(step.label+" rejected by native controller. "+procedure.evidence());yield break;}
                bool trackReplay=procedure.replayProgress!=null&&step.label=="Native deterministic service replay";
                double deadline=Time.realtimeSinceStartupAsDouble+(trackReplay?180d:90d);
                double progressDeadline=Time.realtimeSinceStartupAsDouble+45d;
                int samples=trackReplay?procedure.replayProgress():0;
                float nextEvaluation=0;bool observed=false;
                do
                {
                    // Allow one native frame to solve and publish measurement readback.
                    if(trackReplay)yield return new WaitForSecondsRealtime(.05f);else yield return null;
                    if(!CheckBoardCommission(b,manager,jumper,step.jumper,out reason,procedure.allowedFaultVia))
                    {FinishFailure(reason);yield break;}
                    if(pauseRequested){FinishFailure("Diagnostic pause requested; isolating the native bench.");yield break;}
                    if(trackReplay)
                    {
                        int count=procedure.replayProgress();
                        if(count>samples){samples=count;progressDeadline=Time.realtimeSinceStartupAsDouble+45d;}
                        if(step.verified()&&count==64){observed=true;break;}
                        if(step.verified()||Time.realtimeSinceStartupAsDouble>=progressDeadline)break;
                    }
                    else if(NativeGateVerified(step.verified,ref nextEvaluation)){observed=true;break;}
                }while(Time.realtimeSinceStartupAsDouble<deadline);
                if(!observed){FinishFailure(step.label+" did not verify. "+(trackReplay?$"Native samples {samples}/64. ":"")+procedure.evidence());yield break;}
                completedSteps++;Note("Native commissioning verified: "+step.label,false);
            }
            if(manager.IsCompleted&&manager.SatisfiedTargetCount==manager.ActiveTargetCount&&b.stage()==6)
                FinishSuccess("Native PCB diagnostic and protection procedure verified by official evaluator.");
            else FinishFailure("Native PCB sequence ended without official completion.");
        }

        private AdvancedProcedure BuildAdvancedProcedure(SparkUniversalBoardContract b,LevelGamePlayManager m)
        {
            switch(b.owner)
            {
                case global::ProjectSpark.Gameplay.SparkLevel106Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.PostCode);
                    void Boot()=>q.Trial("Fresh full POST",d.StartPost,()=>!d.Busy&&d.BootPassed);
                    q.Power(true);Boot();q.Gate(4);
                    for(int i=0;i<3;i++)
                    {
                        int fault=i;
                        q.Trial("Reproduce native POST fault "+(i+1),d.BeginFaultTrial,()=>!d.Busy&&d.FaultWitnessed&&!d.BootPassed);
                        q.Power(false);q.Act("Locate measured fault",d.LocateFault);q.Act("Isolated native rework",d.Repair);
                        q.Power(true);Boot();q.Wait("Fresh POST repair proof",()=>d.Repaired==fault+1);
                    }
                    q.Gate(5);q.Wait("Fresh W141 protected output",()=>d.Fresh&&!d.Inhibited&&d.Voltage(d.protectedFeed)>11f);
                    q.Act("Open W141",d.OpenW141,()=>!d.JumperPresent&&d.Inhibited&&d.Voltage(d.protectedFeed)<.25f&&d.Voltage(d.standby)>11f,true);
                    q.Act("Restore W141",d.RestoreW141,()=>d.JumperPresent&&d.Inhibited,true);
                    Boot();q.Wait("Fresh W141 pulses",()=>d.Fresh&&d.Inhibited);q.Act("Explicit U15 reset",d.ResetSafety);
                    q.Gate(6);return q;
                }
                case global::ProjectSpark.Gameplay.SparkLevel110Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.Power,()=>"VRM "+d.Model.Voltage.ToString("F3")+" V");
                    void Commission()
                    {
                        q.Wait("Discharged VRM",()=>d.Model.Voltage<.08);
                        q.Power(true);q.Wait("Four-phase stable startup",()=>d.Model.PowerGood);
                        q.Act("Calibrate independent phase probes",d.Calibrate);
                    }
                    void Capture(bool good)=>q.Trial("Native load step capture",d.Capture,()=>!d.Testing&&d.HasQualifiedRun==good);
                    Commission();Capture(true);q.Gate(3);q.Wait("Verified transient trace",()=>d.CapturedTransient);
                    for(int i=0;i<3;i++)
                    {
                        int fault=i;
                        q.Act("Stage native VRM fault "+(i+1),d.InjectNextFault);Capture(false);
                        if(i==0){q.Power(false);q.Wait("Discharged ESR test",()=>d.Model.Voltage<.08);}
                        q.Act("Instrument diagnosis",d.Diagnose);
                        if(i!=0){q.Power(false);q.Wait("Discharged repair bench",()=>d.Model.Voltage<.08);}
                        q.Act("Repair diagnosed native footprint",()=>{d.SelectFootprint(d.faultParts[fault]);return d.Repair();});
                        Commission();Capture(true);
                    }
                    q.Gate(4);q.Act("Native UVP/OVP/OCP/thermal protection test",d.TestProtection);Capture(true);q.Gate(5);
                    q.Wait("Protected workload armed",()=>!d.Inhibited&&d.workloadInterlock.IsConducting);
                    q.Act("Open W173",d.BreakJumper,()=>d.Inhibited&&!d.workloadInterlock.IsConducting,true);
                    q.Wait("Independent diagnostic rail retained",()=>d.Model.PowerGood&&!d.HealthPresent,true);
                    q.Act("Restore W173",()=>{d.SelectRoute(d.routes.Length);return d.ConnectRoute();},()=>d.Inhibited,true);
                    Capture(true);q.Act("Explicit independent reset",d.ResetSafety,()=>d.workloadInterlock.IsConducting);
                    Capture(true);q.Gate(6);return q;
                }
                case global::ProjectSpark.Gameplay.DeterministicGrid.SparkLevel118Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    void Clocks(bool good)=>q.Trial("Measure independent clock paths",d.MeasureClocks,()=>!d.Measuring&&d.ClockReady==good);
                    void Paths(){q.Act("Train six native PHY returns",d.TrainPorts,()=>d.TrainedPorts==6&&d.PathAReady&&d.PathBReady);Clocks(true);}
                    void Replay(){q.Act("Load and verify native schedule",d.LoadSchedule,()=>d.GateReady);q.Trial("Timed congestion trial",d.RunSchedule,()=>!d.Running);}
                    q.Power(true);q.Wait("Native rails ready",()=>d.RailsReady);Paths();q.Gate(3);Replay();q.Gate(4);
                    int[] sites={d.clockPart,d.pathPart,d.sramPart};
                    for(int i=0;i<3;i++)
                    {
                        int fault=i;
                        q.Act("Stage measured grid fault "+(i+1),d.BeginFaultTrial);
                        if(i==0)Clocks(false);
                        else if(i==1){Paths();Replay();}
                        else {Paths();q.Act("Reject defective schedule memory",()=>!d.LoadSchedule()&&d.Failure==global::ProjectSpark.Gameplay.DeterministicGrid.SparkLevel118Process.GridFailure.GateMemory&&!d.GateReady);}
                        q.Act("Probe native fault evidence",d.ProbeFault);
                        q.Power(false);q.Spare(i,sites[i],d.SelectFootprint,d.SelectSpare,d.Repair,i==1?(Func<bool>)d.InspectPathVia:null);
                        q.Power(true);Paths();Replay();q.Wait("Fresh grid repair proof",()=>d.Repaired==fault+1&&d.Qualifies);
                    }
                    q.Gate(5);
                    q.Protected("W321",()=>d.Fresh&&!d.Inhibited,d.StartProtected,()=>d.ProtectedBusy&&d.ProtectedDelivered>=8,
                        d.OpenW321,()=>!d.JumperPresent&&!d.ProtectedBusy&&d.Inhibited&&d.UndeliveredAtTrip>0,
                        d.RestoreW321,()=>d.JumperPresent&&d.Inhibited,()=>{Paths();Replay();},()=>d.Fresh&&d.Qualifies,
                        d.ResetSafety,()=>d.Stage==6&&d.Repaired==3);
                    return q;
                }
                case global::ProjectSpark.Gameplay.MotionCitadel.SparkLevel119Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    void Prove()
                    {
                        q.Act("Independent STO channel A",()=>d.ProveSto(0));
                        q.Act("Independent STO channel B",()=>d.ProveSto(1),()=>d.BothStoTested);
                        q.Act("Measured encoder alignment",d.AlignEncoder,()=>d.Alignment);
                    }
                    void Commission()
                    {
                        q.Power(true);q.Wait("Chassis rails ready",()=>d.ChassisReady);
                        q.Act("Start native DC-link precharge",d.BeginPrecharge);
                        q.Wait("Settled precharge voltage",()=>d.Bus>=11.2f);
                        q.Wait("Native precharge and contactor",()=>d.LinkReady||(d.Bus>=11.2f&&d.CloseContactor()&&d.LinkReady));Prove();
                    }
                    void Run()=>q.Trial("Native bounded service profile",d.RunProfile,()=>!d.Running);
                    Commission();q.Gate(3);Run();q.Gate(4);
                    int[] sites={d.gatePart,d.encoderPart,d.brakePart};
                    for(int i=0;i<3;i++)
                    {
                        int fault=i;
                        q.Act("Stage independent motion fault "+(i+1),d.BeginFaultTrial);Run();
                        q.Act("Probe measured motion fault",d.ProbeFault);
                        q.Power(false);q.Wait("Discharged DC link and stopped motion",()=>d.Bus<.55f&&Mathf.Abs(d.RotorRpm)<17f);
                        q.Spare(i,sites[i],d.SelectFootprint,d.SelectSpare,d.Repair,i==1?(Func<bool>)d.InspectEncoderVia:null);
                        Commission();Run();q.Wait("New service qualification",()=>d.Repaired==fault+1&&d.Qualifies);
                    }
                    q.Gate(5);
                    q.Protected("W337",()=>d.Fresh&&!d.Inhibited,d.StartProtectedMotion,()=>d.Pwm&&d.RotorRpm>180f,
                        d.OpenW337,()=>d.Tripped&&!d.JumperPresent&&!d.Pwm&&d.Inhibited&&d.Torque==0f,d.RestoreW337,()=>d.JumperPresent&&d.Inhibited,
                        ()=>{q.Wait("Motion settled after interruption",()=>Mathf.Abs(d.RotorRpm)<17f);Prove();Run();},
                        ()=>d.Fresh&&d.Qualifies,d.ResetSafety,()=>d.Stage==6&&d.Repaired==3);
                    return q;
                }
                case global::ProjectSpark.Gameplay.AxisForge.SparkLevel120Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    void Prove()
                    {
                        q.Act("Independent STO channel A",()=>d.ProveSto(0));
                        q.Act("Independent STO channel B",()=>d.ProveSto(1),()=>d.BothStoTested);
                        q.Trial("Measured six-axis home",d.HomeAxes,()=>!d.Running&&d.Homed);
                    }
                    void Commission()
                    {
                        q.Power(true);q.Wait("Chassis rails ready",()=>d.ChassisReady);
                        q.Act("Start native DC-link precharge",d.BeginPrecharge);
                        q.Wait("Settled precharge voltage",()=>d.Bus>=11.2f);
                        q.Wait("Native precharge and contactor",()=>d.LinkReady||(d.Bus>=11.2f&&d.CloseContactor()&&d.LinkReady));Prove();
                    }
                    void Run()=>q.Trial("Native bounded service profile",d.RunTrajectory,()=>!d.Running);
                    Commission();q.Gate(3);q.Act("Verify forbidden workspace boundary",d.TestEnvelope,()=>d.WorkspaceProof);Run();q.Gate(4);
                    int[] sites={d.gatePart,d.encoderPart,d.thermalPart};
                    for(int i=0;i<3;i++)
                    {
                        int fault=i;
                        q.Act("Stage independent motion fault "+(i+1),d.BeginFaultTrial);Run();
                        q.Act("Probe measured motion fault",d.ProbeFault);
                        q.Power(false);q.Wait("Discharged DC link and stopped motion",()=>d.Bus<.55f&&d.Speed<1.9f);
                        q.Spare(i,sites[i],d.SelectFootprint,d.SelectSpare,d.Repair,i==1?(Func<bool>)d.InspectEncoderVia:null);
                        Commission();q.Act("Verify forbidden workspace boundary",d.TestEnvelope,()=>d.WorkspaceProof);Run();q.Wait("New service qualification",()=>d.Repaired==fault+1&&d.Qualifies);
                    }
                    q.Gate(5);
                    q.Protected("W353",()=>d.Fresh&&!d.Inhibited,d.StartProtectedMotion,()=>d.TorqueOn&&d.Speed>18f,
                        d.OpenW353,()=>d.Tripped&&!d.JumperPresent&&!d.TorqueOn&&d.Inhibited,d.RestoreW353,()=>d.JumperPresent&&d.Inhibited,
                        ()=>{q.Wait("Motion settled after interruption",()=>d.Speed<4.8f);Prove();q.Act("Verify forbidden workspace boundary",d.TestEnvelope,()=>d.WorkspaceProof);Run();},
                        ()=>d.Fresh&&d.Qualifies,d.ResetSafety,()=>d.Stage==6&&d.Repaired==3);
                    return q;
                }
                case global::ProjectSpark.Gameplay.PerceptionNexus.SparkLevel121Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    PopulateReplayProcedure(q,new[]{d.cameraPart,d.clockPart,d.filterPart},d.SelectFootprint,d.SelectSpare,d.Repair,
                        d.MeasureClock,()=>d.ClockReady,d.Calibrate,()=>d.Calibrated,d.CheckFrameRejection,d.RunFusion,()=>!d.Running,
                        ()=>d.RailsReady,()=>d.Qualifies,()=>d.Repaired,d.BeginFaultTrial,d.ProbeFault,
                        0,d.InspectCameraVia,1,()=>!d.MeasureClock()&&d.MeasuredSkew>350f,
                        "W369",()=>d.Fresh&&(!d.Inhibited),d.StartProtected,()=>d.ProtectedBusy&&d.ProtectedDelivered>=6,
                        d.OpenW369,()=>!d.JumperPresent&&!d.ProtectedBusy&&d.Inhibited&&d.UndeliveredAtTrip>0&&(true),
                        d.RestoreW369,()=>d.JumperPresent&&d.Inhibited,
                        ()=>d.Fresh&&d.Qualifies,d.ResetSafety,()=>d.Stage==6&&d.Repaired==3&&(d.ProtectedDelivered==64),null);
                    return q;
                }
                case global::ProjectSpark.Gameplay.AutonomySentinel.SparkLevel122Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>$"Stage {d.Stage}, repair {d.Repaired}, epoch {d.Epoch}, running {d.Running}, samples {d.Sent}/64, failure {d.Failure}. {d.Evidence}") {replayProgress=()=>d.Sent};
                    PopulateReplayProcedure(q,new[]{d.pllPart,d.gnssPart,d.imuPart},d.SelectFootprint,d.SelectSpare,d.Repair,
                        d.MeasureClock,()=>d.ClockReady,d.Calibrate,()=>d.Calibrated,d.CheckGuardRejection,d.RunNavigation,()=>!d.Running,
                        ()=>d.RailsReady,()=>d.Qualifies,()=>d.Repaired,d.BeginFaultTrial,d.ProbeFault,
                        1,d.InspectGnssVia,0,()=>!d.MeasureClock()&&d.MeasuredPhase>120f,
                        "W385",()=>d.Fresh&&(!d.Inhibited),d.StartProtected,()=>d.ProtectedBusy&&d.ProtectedDelivered>=6&&!d.Inhibited,
                        d.OpenW385,()=>!d.JumperPresent&&!d.ProtectedBusy&&d.Inhibited&&d.UndeliveredAtTrip>0&&(true),
                        d.RestoreW385,()=>d.JumperPresent&&d.Inhibited,
                        ()=>d.Fresh&&d.Qualifies,d.ResetSafety,()=>d.Stage==6&&d.Repaired==3&&(d.ProtectedDelivered==64),null);
                    return q;
                }
                case global::ProjectSpark.Gameplay.FlightSovereign.SparkLevel123Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    PopulateReplayProcedure(q,new[]{d.motorPart,d.imuPart,d.baroPart},d.SelectFootprint,d.SelectSpare,d.Repair,
                        d.MeasureClock,()=>d.ClockReady,d.Calibrate,()=>d.Calibrated,d.CheckGuardRejection,d.RunStand,()=>!d.Running,
                        ()=>d.RailsReady,()=>d.Qualifies,()=>d.Repaired,d.BeginFaultTrial,d.ProbeFault,
                        1,d.InspectImuVia,-1,null,
                        "W401",()=>d.Fresh&&(d.EnabledGates==0),d.StartProtected,()=>d.ProtectedBusy&&d.ProtectedDelivered>=6&&d.EnabledGates==8,
                        d.OpenW401,()=>!d.JumperPresent&&!d.ProtectedBusy&&d.Inhibited&&d.UndeliveredAtTrip>0&&(d.EnabledGates==0),
                        d.RestoreW401,()=>d.JumperPresent&&d.Inhibited,
                        ()=>d.Fresh&&d.Qualifies,d.ResetSafety,()=>d.Stage==6&&d.Repaired==3&&(d.ProtectedDelivered==64&&d.EnabledGates==0),()=>{q.Act("Native held-high watchdog challenge",d.TestWatchdog);
                        q.Wait("Observe stale high rejection",()=>d.WatchdogObserved&&d.WatchdogActive&&!d.Fresh&&d.EnabledGates==0);
                        q.Wait("Wait for fresh native transitions",()=>!d.WatchdogActive&&d.Fresh);});
                    return q;
                }
                case global::ProjectSpark.Gameplay.OrbitalBastion.SparkLevel124Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    PopulateReplayProcedure(q,new[]{d.wheelPart,d.trackerPart,d.tachPart},d.SelectFootprint,d.SelectSpare,d.Repair,
                        d.MeasureClock,()=>d.ClockReady,d.Calibrate,()=>d.Calibrated,d.CheckGuardRejection,d.RunOrbit,()=>!d.Running,
                        ()=>d.RailsReady,()=>d.Qualifies,()=>d.Repaired,d.BeginFaultTrial,d.ProbeFault,
                        1,d.InspectTrackerVia,-1,null,
                        "W417",()=>d.Fresh&&(d.EnabledGates==0),d.StartProtected,()=>d.ProtectedBusy&&d.EnabledGates==4&&d.Voltage(d.unloadPin)>4.7f,
                        d.OpenW417,()=>!d.JumperPresent&&!d.ProtectedBusy&&d.Inhibited&&d.UndeliveredAtTrip>0&&(d.EnabledGates==0&&d.Voltage(d.unloadPin)<.5f),
                        d.RestoreW417,()=>d.JumperPresent&&d.Inhibited,
                        ()=>d.Fresh&&d.Qualifies,d.ResetSafety,()=>d.Stage==6&&d.Repaired==3&&(d.ProtectedDelivered==64&&d.EnabledGates==0&&d.ProtectedUnloads==16&&d.ProtectedSafeHolds==6),()=>{q.Act("Native held-high watchdog challenge",d.TestWatchdog);
                        q.Wait("Observe stale high rejection",()=>d.WatchdogObserved&&d.WatchdogActive&&!d.Fresh&&d.EnabledGates==0);
                        q.Wait("Wait for fresh native transitions",()=>!d.WatchdogActive&&d.Fresh);});
                    return q;
                }
                case global::ProjectSpark.Gameplay.SignalHorizon.SparkLevel125Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    PopulateReplayProcedure(q,new[]{d.clockPart,d.filterPart,d.transmitterPart},d.SelectFootprint,d.SelectSpare,d.Repair,
                        d.MeasureClock,()=>d.ClockReady,d.Calibrate,()=>d.Calibrated,d.CheckGuardRejection,d.RunLink,()=>!d.Running,
                        ()=>d.RailsReady,()=>d.Qualifies,()=>d.Repaired,d.BeginFaultTrial,d.ProbeFault,
                        -1,null,0,()=>!d.MeasureClock()&&d.MeasuredSkew>260f,
                        "W433",()=>d.Fresh&&(d.ActiveTxGate==-1),d.StartProtected,()=>d.ProtectedBusy&&d.ActiveTxGate==1&&d.Voltage(d.gatePins[1])>4.7f,
                        d.OpenW433,()=>!d.JumperPresent&&!d.ProtectedBusy&&d.Inhibited&&d.UndeliveredAtTrip>0&&(d.ActiveTxGate==-1),
                        d.RestoreW433,()=>d.JumperPresent&&d.Inhibited,
                        ()=>d.Fresh&&d.Qualifies,d.ResetSafety,()=>d.Stage==6&&d.Repaired==3&&(d.ProtectedDelivered==64&&d.ActiveTxGate==-1&&d.ProtectedBackupFrames==17),()=>{q.Act("Native held-high watchdog challenge",d.TestWatchdog);
                        q.Wait("Observe stale high rejection",()=>d.WatchdogObserved&&d.WatchdogActive&&!d.Fresh&&d.ActiveTxGate==-1);
                        q.Wait("Wait for fresh native transitions",()=>!d.WatchdogActive&&d.Fresh);});
                    return q;
                }
                case global::ProjectSpark.Gameplay.EclipseCore.SparkLevel126Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    PopulateReplayProcedure(q,new[]{d.solarPart,d.sensePart,d.filterPart},d.SelectFootprint,d.SelectSpare,d.Repair,
                        d.MeasureBench,()=>d.Measured,d.Calibrate,()=>d.Calibrated,d.CheckGuardRejection,d.RunEnergy,()=>!d.Running,
                        ()=>d.RailsReady,()=>d.Qualifies,()=>d.Repaired,d.BeginFaultTrial,d.ProbeFault,
                        -1,null,-1,null,
                        "W449",()=>d.Fresh&&(d.Inhibited),d.StartProtected,()=>d.ProtectedBusy&&d.ProtectedSunriseSamples>0&&!d.Inhibited&&d.ProtectedAuxWatts>40f&&d.SolarWatts>170f,
                        d.OpenW449,()=>!d.JumperPresent&&!d.ProtectedBusy&&d.Inhibited&&d.UndeliveredAtTrip>0&&(d.ProtectedAuxWatts<.5f&&d.EssentialWatts>55f),
                        d.RestoreW449,()=>d.JumperPresent&&d.Inhibited,
                        ()=>d.Fresh&&d.Qualifies,d.ResetSafety,()=>d.Stage==6&&d.Repaired==3&&(d.ProtectedDelivered==64&&d.Inhibited&&d.ProtectedSunriseSamples==22),()=>{q.Act("Native held-high watchdog challenge",d.TestWatchdog);
                        q.Wait("Observe stale high rejection",()=>d.WatchdogObserved&&d.WatchdogActive&&!d.Fresh&&d.Inhibited);
                        q.Wait("Wait for fresh native transitions",()=>!d.WatchdogActive&&d.Fresh);});
                    return q;
                }
                case global::ProjectSpark.Gameplay.ThermalAegis.SparkLevel127Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    PopulateReplayProcedure(q,new[]{d.pumpPart,d.sensePart,d.outletPart},d.SelectFootprint,d.SelectSpare,d.Repair,
                        d.MeasureBench,()=>d.Measured,d.Calibrate,()=>d.Calibrated,d.CheckGuardRejection,d.RunThermal,()=>!d.Running,
                        ()=>d.RailsReady,()=>d.Qualifies,()=>d.Repaired,d.BeginFaultTrial,d.ProbeFault,
                        -1,null,-1,null,
                        "W465",()=>d.Fresh&&(d.Inhibited),d.StartProtected,()=>d.ProtectedBusy&&d.ProtectedBackupGates>0&&!d.Inhibited&&d.RadiatorCurrent>.021f&&d.PumpCurrent(1)>.035f,
                        d.OpenW465,()=>!d.JumperPresent&&!d.ProtectedBusy&&d.Inhibited&&d.UndeliveredAtTrip>0&&(d.RadiatorCurrent<.001f),
                        d.RestoreW465,()=>d.JumperPresent&&d.Inhibited,
                        ()=>d.Fresh&&d.Qualifies,d.ResetSafety,()=>d.Stage==6&&d.Repaired==3&&(d.ProtectedDelivered==64&&d.Inhibited&&d.ProtectedBackupGates==16&&d.ProtectedHeatSamples>=3),()=>{q.Act("Native held-high watchdog challenge",d.TestWatchdog);
                        q.Wait("Observe stale high rejection",()=>d.WatchdogObserved&&d.WatchdogActive&&!d.Fresh&&d.Inhibited);
                        q.Wait("Wait for fresh native transitions",()=>!d.WatchdogActive&&d.Fresh);});
                    return q;
                }
                case global::ProjectSpark.Gameplay.HiddenLayers.SparkLevel101Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    void PowerUp(){q.Power(true);q.Wait("Native regulated rails and reset",()=>d.ControllerReady&&d.Voltage(d.vdd)>3.05f&&d.Voltage(d.laneRail)>1.66f&&d.Voltage(d.resetSense)>2.65f);}
                    void Boot(){q.Trial("Boot approved flash and test memory",d.BootAndTestMemory,()=>d.MemoryVerified&&d.Running);}
                    void Train(){q.Act("Calibrate and train lanes",()=>d.Calibrate()&&d.Train(),()=>d.Trained);}
                    void Capture()=>q.Trial("Fresh signal integrity comparison",d.RunDiagnostics,()=>!d.Measuring);
                    PowerUp();q.Trial("Program approved native study image",d.Program,()=>d.HasImage&&!d.Programming);Boot();q.Gate(3);Train();Capture();q.Gate(4);
                    for(int i=0;i<3;i++)
                    {
                        int fault=i;
                        q.Fault("Stage native signal fault "+(i+1),d.BeginFaultTrial,i==0?d.routes[d.memoryRoute].barrel:null);
                        Capture();
                        q.Wait("Measured signal fault",()=>d.FaultWitnessed&&!d.Qualifies);
                        q.Power(false);q.Act("Locate diagnosed isolated site",d.LocateFault);q.Act("Native repair",d.Repair);q.VerifyRestoredVia();
                        PowerUp();Boot();Train();Capture();q.Wait("Fresh repair qualification",()=>d.Repaired==fault+1&&d.Qualifies);
                    }
                    q.Gate(5);
                    q.Witness("W101",()=>d.Fresh&&!d.Inhibited&&d.Voltage(d.protectedFeed)>3f,
                        d.OpenW101,()=>!d.JumperPresent&&d.Inhibited&&d.Voltage(d.protectedFeed)<.25f,
                        d.RestoreW101,()=>d.JumperPresent&&d.Inhibited,
                        ()=>{q.Wait("Fresh feedback cadence",()=>d.Fresh);Capture();},()=>d.Fresh&&d.Qualifies&&d.Inhibited,
                        d.ResetSafety,()=>{Train();Capture();});
                    return q;
                }
                case global::ProjectSpark.Gameplay.SignalPhantom.SparkLevel102Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    void PowerUp(){q.Power(true);q.Wait("Native regulated rails and reset",()=>d.Running&&d.Voltage(d.vdd)>3.05f&&d.Voltage(d.laneRail)>1.66f&&d.Voltage(d.resetSense)>2.65f);}
                    void Boot(){}
                    void Train(){q.Act("Calibrate and train lanes",()=>d.Calibrate()&&d.Train(),()=>d.Trained);}
                    void Capture()=>q.Trial("Fresh signal integrity comparison",d.RunDiagnostics,()=>!d.Measuring);
                    PowerUp();Train();q.Gate(3);Capture();q.Gate(4);
                    for(int i=0;i<3;i++)
                    {
                        int fault=i;
                        q.Fault("Stage native signal fault "+(i+1),d.BeginFaultTrial,null);
                        Capture();if(i==1){q.Wait("Native coupling fault witnessed",()=>d.FaultWitnessed);q.Act("Locate measured coupling",d.LocateFault);q.Act("Isolate measured aggressor",()=>{d.ToggleAggressor();return true;});Capture();q.Wait("Independent coupling isolation",()=>d.CouplingIsolated);}
                        q.Wait("Measured signal fault",()=>d.FaultWitnessed&&!d.Qualifies);
                        q.Power(false);q.Act("Locate diagnosed isolated site",d.LocateFault);q.Act("Native repair",d.Repair);q.VerifyRestoredVia();
                        PowerUp();Boot();Train();Capture();q.Wait("Fresh repair qualification",()=>d.Repaired==fault+1&&d.Qualifies);
                    }
                    q.Gate(5);
                    q.Witness("W109",()=>d.Fresh&&!d.Inhibited&&d.Voltage(d.protectedFeed)>3f,
                        d.OpenW109,()=>!d.JumperPresent&&d.Inhibited&&d.Voltage(d.protectedFeed)<.25f,
                        d.RestoreW109,()=>d.JumperPresent&&d.Inhibited,
                        ()=>{q.Wait("Fresh feedback cadence",()=>d.Fresh);Capture();},()=>d.Fresh&&d.Qualifies&&d.Inhibited,
                        d.ResetSafety,()=>{Train();Capture();});
                    return q;
                }
                case global::ProjectSpark.Gameplay.PowerCore.SparkLevel103Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    void PowerUp(){q.Power(true);q.Wait("Stable auxiliary and phase rails",()=>d.ReadyForCalibration);q.Act("Calibrate current and voltage probes",d.Calibrate);}
                    void Capture()=>q.Trial("Capture native load profiles",d.RunProfiles,()=>!d.Testing);
                    PowerUp();Capture();q.Gate(3);Capture();q.Gate(4);
                    for(int i=0;i<3;i++)
                    {
                        int fault=i;
                        q.Fault("Stage native VRM defect "+(i+1),d.BeginFaultTrial,i==1?d.routes[d.phase3Route].barrel:null);
                        Capture();q.Wait("Measured VRM fault",()=>d.FaultWitnessed&&!d.Qualifies);
                        q.Power(false);q.Wait("Discharged and cooled VRM",()=>d.Model.Voltage<.075&&d.Model.Temperature<=54.8);
                        q.Act("Locate diagnosed native fault",d.LocateFault);q.Act("Isolated repair",d.Repair);q.VerifyRestoredVia();
                        PowerUp();Capture();q.Wait("Fresh VRM proof",()=>d.Repaired==fault+1&&d.Qualifies);
                    }
                    q.Gate(5);
                    q.Witness("W117",()=>d.Fresh&&!d.Inhibited&&d.Voltage(d.protectedFeed)>3f,
                        d.OpenW117,()=>!d.JumperPresent&&d.Inhibited&&d.Voltage(d.protectedFeed)<.25f,
                        d.RestoreW117,()=>d.JumperPresent&&d.Inhibited,
                        ()=>{q.Wait("New good signal cadence",()=>d.Fresh);Capture();},()=>d.Fresh&&d.Qualifies&&d.Inhibited,
                        d.ResetSafety,()=>{q.Wait("Native permit restored",()=>!d.Inhibited&&d.Voltage(d.protectedFeed)>3f);Capture();});
                    return q;
                }
                case global::ProjectSpark.Gameplay.MemoryMatrix.SparkLevel104Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    void PowerUp(){q.Power(true);q.Wait("Sequenced DDR supplies and VREF",()=>d.SupplyReady);q.Trial("Native DDR initialization",d.InitializeMemory,()=>d.Initialized);}
                    void Train()=>q.Trial("Four-lane timing training",d.Train,()=>d.Trained&&!d.Training);
                    void Data()=>q.Trial("Native memory data comparison",d.RunData,()=>!d.Testing);
                    PowerUp();q.Gate(3);Train();Data();q.Gate(4);
                    for(int i=0;i<3;i++)
                    {
                        int fault=i;
                        q.Fault("Stage native memory fault "+(i+1),d.BeginFaultTrial,i==0?d.routes[d.strobeRoute].barrel:null);
                        if(i<2)q.Trial("Measured failing lane training",d.Train,()=>d.FaultWitnessed&&!d.Training&&!d.Trained);
                        else {Train();Data();}
                        q.Wait("Measured DDR fault witness",()=>d.FaultWitnessed&&!d.Qualifies);
                        q.Power(false);q.Act("Locate measured DDR site",d.LocateFault);q.Act("Isolated DDR rework",d.Repair);
                        q.Wait("Native reflow and cooldown",()=>!d.Reflowing);q.VerifyRestoredVia();
                        PowerUp();Train();Data();q.Wait("Fresh memory repair proof",()=>d.Repaired==fault+1&&d.Qualifies);
                    }
                    q.Gate(5);
                    q.Witness("W125",()=>d.Fresh&&!d.Inhibited&&d.Voltage(d.protectedFeed)>3f,
                        d.OpenW125,()=>!d.JumperPresent&&d.Inhibited&&d.Voltage(d.protectedFeed)<.25f,
                        d.RestoreW125,()=>d.JumperPresent&&d.Inhibited,()=>{Train();Data();},()=>d.Fresh&&d.Qualifies&&d.Inhibited,
                        d.ResetSafety,()=>{Train();Data();});
                    return q;
                }
                case global::ProjectSpark.Gameplay.ExpansionNexus.SparkLevel105Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    void PowerUp(){q.Power(true);q.Wait("Qualified endpoint power, reference and reset",()=>d.CardPowered&&d.ClockReady&&d.ResetReleased);}
                    void Train()=>q.Trial("Healthy x4 link training",d.Train,()=>d.FullLink&&!d.Training);
                    void Traffic(){q.Act("Read native configuration",d.ReadConfiguration);q.Act("Assign native resources",d.AssignResources,()=>d.Enumerated);q.Trial("Bounded native traffic",d.RunTraffic,()=>!d.Testing);}
                    q.Act("Align original expansion card",d.AlignCard);q.Power(true);q.Wait("Ground-first presence",()=>d.Voltage(d.presence)>3f&&!d.CardPowered);
                    q.Power(false);q.Act("Seat original expansion card",d.SeatCard);PowerUp();Train();q.Gate(3);Traffic();q.Gate(4);
                    for(int i=0;i<3;i++)
                    {
                        int fault=i;
                        q.Act("Stage native expansion fault "+(i+1),d.BeginFaultTrial);
                        q.Trial("Measure faulted link training",d.Train,()=>!d.Training);
                        if(i==2)Traffic();
                        q.Act("Localize native fault",d.LocateFault,()=>d.FaultWitnessed);q.Power(false);
                        if(i==2){q.Act("Remove original card",d.RemoveCard);q.Act("Realign original card",d.AlignCard);q.Act("Reseat original card",d.SeatCard);}
                        else q.Act("Select diagnosed component",()=>{d.SelectFootprint(fault==0?d.couplingPart:d.clockPart);return true;});
                        q.Act("Native isolated repair",d.Repair);PowerUp();Train();Traffic();q.Wait("Fresh expansion repair proof",()=>d.Repaired==fault+1&&d.Qualifies);
                    }
                    q.Gate(5);
                    q.Witness("W133",()=>d.Fresh&&!d.Inhibited&&d.Voltage(d.protectedFeed)>3f,
                        d.OpenW133,()=>!d.JumperPresent&&d.Inhibited&&d.Voltage(d.protectedFeed)<.25f,
                        d.RestoreW133,()=>d.JumperPresent&&d.Inhibited,()=>{Train();Traffic();},()=>d.Fresh&&d.Qualifies&&d.Inhibited,d.ResetSafety);
                    return q;
                }
                case global::ProjectSpark.Gameplay.SparkLevel107Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.ServiceReading);
                    float Voltage(SparkTerminal pin)
                    {
                        var solve=m.ElectricalSolver.LatestSolveResult;
                        return solve!=null&&solve.TryGetVoltage(pin,d.ground,out float value)?value:float.NaN;
                    }
                    void Rewrite()
                    {
                        q.Act("Authenticate protected recovery",d.AuthenticateRecovery);q.Act("Authorize primary-only programming",d.ToggleWriteProtect);
                        q.Trial("Rewrite native primary firmware",d.RewritePrimary,()=>!d.Busy&&d.PrimaryValid&&d.RecoveryValid);
                        q.Act("Restore primary write protection",d.ToggleWriteProtect);
                    }
                    void Boot()=>q.Trial("Fresh native POST",d.StartBoot,()=>d.BootReady);
                    q.Power(true);q.Act("Read corrupt primary witness",()=>d.MeasurePrimary()&&!d.PrimaryValid);Rewrite();Boot();q.Gate(3);
                    q.Act("Authorize primary update",d.ToggleWriteProtect);q.Act("Begin native power cutover trial",d.BeginCutoverTrial);
                    q.Wait("Native interruption window",()=>d.PagesWritten>=2&&d.Busy);q.Power(false);
                    q.Wait("Observed interrupted image and intact recovery",()=>d.InterruptionObserved&&!d.PrimaryValid&&d.RecoveryValid);
                    q.Power(true);Rewrite();Boot();q.Gate(4);
                    q.Act("Stage first SPI contact fault",d.SeedFault);q.Act("Measure SPI fault",()=>d.MeasurePrimary()&&Voltage(d.primaryBus)<.25f);
                    q.Power(false);q.Act("Find diagnosed SPI site",()=>{d.FindRepair();return d.RepairContact();});q.Power(true);
                    q.Act("Restored SPI evidence",()=>d.MeasurePrimary()&&Voltage(d.primaryBus)>3f);Boot();q.Wait("First fault verified",()=>d.Repairs==1);
                    q.Act("Stage firmware integrity fault",d.SeedFault);q.Act("Measure corrupt primary",()=>d.MeasurePrimary()&&Voltage(d.primaryBus)>3f&&!d.PrimaryValid);
                    Rewrite();Boot();q.Wait("Second fault verified",()=>d.Repairs==2);
                    q.Act("Stage recovery request fault",d.SeedFault);q.Act("Measure failed request",()=>!d.MeasureRequest()&&Voltage(d.requestSense)<.25f);
                    q.Power(false);q.Act("Find and repair request contact",()=>{d.FindRepair();return d.RepairContact();});q.Power(true);
                    q.Act("Measure restored request and primary",()=>d.MeasureRequest()&&d.MeasurePrimary());Boot();q.Gate(5);
                    q.Witness("W149",()=>d.Fresh&&!d.Inhibited&&Voltage(d.protectedFeed)>11f,
                        d.OpenJumper,()=>!d.JumperPresent&&d.Inhibited&&Voltage(d.protectedFeed)<.30f,
                        ()=>{d.SelectRoute(d.routes.Length);return d.ConnectPads();},()=>d.JumperPresent&&d.Inhibited,
                        ()=>{q.Act("Read current primary",d.MeasurePrimary);Boot();q.Act("Authenticate recovery bank",d.AuthenticateRecovery);},
                        ()=>d.Fresh&&d.Inhibited,d.ResetSafety);
                    return q;
                }
                case global::ProjectSpark.Gameplay.ThermalEndurance.SparkLevel109Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    void PowerUp(){q.Power(true);q.Wait("Auxiliary and CPU/DDR rails",()=>d.RailsReady);}
                    void Calibrate(){q.Wait("Native sensor cooldown",()=>d.CpuTemperature<57.5f);q.Trial("Calibrate cooling sensors",d.CalibrateCooling,()=>d.Calibrated);}
                    void Endurance()=>q.Trial("Native endurance comparison",d.RunEndurance,()=>!d.Testing);
                    void Qualify(){Calibrate();Endurance();}
                    PowerUp();Calibrate();q.Gate(3);Endurance();q.Gate(4);
                    for(int i=0;i<3;i++)
                    {
                        int fault=i;q.Act("Stage native thermal fault "+(i+1),d.BeginFaultTrial);Qualify();
                        q.Act("Localize measured thermal fault",d.LocateFault,()=>d.FaultWitnessed);q.Power(false);
                        if(i==1)
                        {
                            q.Act("Inspect native heatsink interface",()=>{d.InspectCooling(true);return true;});
                            q.Act("Remove heatsink",()=>d.ToggleCooling(true),()=>!d.CoolingMounted);
                            q.Act("Repair diagnosed interface",d.Repair);q.Act("Remount heatsink",()=>d.ToggleCooling(true),()=>d.CoolingMounted);
                        }
                        else
                        {
                            q.Act("Select and repair native component",()=>{d.SelectFootprint(fault==0?d.mosfetPart:d.memoryPart);return d.Repair();});
                            q.Wait("Native BGA rework cooldown",()=>!d.Reworking);
                        }
                        PowerUp();Qualify();q.Wait("Fresh thermal repair proof",()=>d.Repaired==fault+1&&d.Qualifies);
                    }
                    q.Gate(5);
                    q.Witness("W165",()=>d.Fresh&&!d.Inhibited&&d.Voltage(d.protectedFeed)>3f,
                        d.OpenW165,()=>!d.JumperPresent&&d.Inhibited&&d.Voltage(d.protectedFeed)<.25f,
                        d.RestoreW165,()=>d.JumperPresent&&d.Inhibited,Qualify,()=>d.Fresh&&d.Qualifies&&d.Inhibited,d.ResetSafety,Qualify);
                    return q;
                }
                case global::ProjectSpark.Gameplay.SignalCrucible.SparkLevel111Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    void PowerUp(){q.Power(true);q.Wait("Native retimer rails",()=>d.RailsReady);}
                    void Clock(bool healthy)=>q.Wait("Measure both native clock states",()=>d.VerifyClock()&&d.ClockObserved&&d.ClockLocked==healthy);
                    void Commission(bool healthy)=>q.Trial("Native lane commissioning",d.Commission,()=>!d.Commissioning&&d.Commissioned==healthy);
                    void Pattern(){q.Act("Measure TDR",d.ProbeTdr);q.Act("Measure eye",d.ProbeEye);q.Act("Calibrate equalizer",d.CalibrateEqualizer);q.Trial("Native hot-load pattern",d.RunPattern,()=>!d.Testing);}
                    void Qualify(){Commission(true);Pattern();}
                    PowerUp();Clock(true);Commission(true);q.Gate(3);Pattern();q.Gate(4);
                    for(int i=0;i<3;i++)
                    {
                        int fault=i;
                        q.Fault("Stage native retimer fault "+(i+1),d.BeginFaultTrial,i==0?d.routes[d.returnRoute].barrel:null);
                        Clock(i!=1);
                        if(i==0){Commission(false);Pattern();}
                        if(i==2){q.Wait("Ambient retimer",()=>d.Temperature<45f);Qualify();}
                        q.Act("Localize measured signal fault",d.LocateFault,()=>d.FaultWitnessed);q.Power(false);
                        if(i==0)q.Act("Select original return via entry layer",()=>{d.SetLayer(d.routes[d.returnRoute].layer);return true;});
                        else q.Act("Select diagnosed component",()=>{d.SelectFootprint(fault==1?d.clockPart:d.retimerPart);return true;});
                        q.Act("Native isolated rework",d.Repair);q.Wait("Native thermal rework complete",()=>!d.Reworking);q.VerifyRestoredVia();
                        PowerUp();Clock(true);Qualify();q.Wait("Fresh native retimer repair proof",()=>d.Repaired==fault+1&&d.Qualifies);
                    }
                    q.Gate(5);
                    q.Witness("W185",()=>d.Fresh&&!d.Inhibited&&d.Voltage(d.protectedFeed)>3f,
                        d.OpenW185,()=>!d.JumperPresent&&d.Inhibited&&d.Voltage(d.protectedFeed)<.25f,
                        d.RestoreW185,()=>d.JumperPresent&&d.Inhibited,Qualify,()=>d.Fresh&&d.Qualifies&&d.Inhibited,d.ResetSafety,Qualify);
                    return q;
                }
                case global::ProjectSpark.Gameplay.EmcGauntlet.SparkLevel112Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    void PowerUp(){q.Power(true);q.Wait("Native EMC rails",()=>d.RailsReady);}
                    void Baseline(){q.Act("Calibrate fixture",d.CalibrateFixture,()=>d.Calibrated);q.Act("Native baseline",d.CaptureBaseline,()=>d.BaselineReady);}
                    void Suppression()=>q.Trial("Native spectrum and packet comparison",d.RunSuppression,()=>!d.Testing);
                    void Qualify(){Baseline();Suppression();}
                    PowerUp();Baseline();q.Gate(3);Suppression();q.Gate(4);
                    for(int i=0;i<3;i++)
                    {
                        int fault=i;q.Fault("Stage native EMC fault "+(i+1),d.BeginFaultTrial,i==2?d.routes[d.returnRoute].barrel:null);Qualify();
                        q.Act("Locate measured EMC fault",d.LocateFault,()=>d.FaultWitnessed);q.Power(false);
                        if(i==0)
                        {
                            q.Act("Inspect original shield",()=>{d.InspectShield(0);return true;});q.Act("Remove native shield",()=>d.ToggleShield(0),()=>!d.shields[0].activeSelf);
                            q.Act("Rework diagnosed shield seam",d.Repair);q.Act("Remount native shield",()=>d.ToggleShield(0),()=>d.ShieldsMounted);
                        }
                        else
                        {
                            if(i==1)q.Act("Select diagnosed choke",()=>{d.SelectFootprint(d.chokePart);return true;});
                            else q.Act("Select original via entry layer",()=>{d.SetLayer(d.routes[d.returnRoute].layer);return true;});
                            q.Act("Native isolated repair",d.Repair);
                        }
                        q.VerifyRestoredVia();PowerUp();Qualify();q.Wait("Fresh EMC repair proof",()=>d.Repaired==fault+1&&d.Qualifies);
                    }
                    q.Gate(5);
                    q.Witness("W209",()=>d.Fresh&&!d.Inhibited&&d.Voltage(d.protectedFeed)>3f,
                        d.OpenW209,()=>!d.JumperPresent&&d.Inhibited&&d.Voltage(d.protectedFeed)<.25f,
                        d.RestoreW209,()=>d.JumperPresent&&d.Inhibited,Qualify,()=>d.Fresh&&d.Qualifies&&d.Inhibited,d.ResetSafety,Qualify);
                    return q;
                }
                case global::ProjectSpark.Gameplay.RedundancyCitadel.SparkLevel113Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>"Redundancy repairs "+d.Repairs);
                    void Qualify()
                    {
                        q.Act("Commission redundant rails",d.CommissionRails);q.Trial("Native reserve transfer",d.StartTransfer,()=>!d.Transferring&&d.TransferMilliseconds>=79f&&d.MinimumTransferVoltage>10.5f);
                        q.Act("Native single-bit correction",()=>d.InjectEcc(1)&&d.ResolveEcc(false));
                        q.Act("Native double-bit quarantine",()=>d.InjectEcc(2)&&d.ResolveEcc(true));q.Act("Independent timing audit",d.AuditTiming);
                    }
                    q.Power(true);q.Act("Commission native redundant rails",d.CommissionRails);q.Gate(3);Qualify();q.Act("Accept current qualification",d.AcceptQualification);q.Gate(4);
                    for(int i=0;i<3;i++)
                    {
                        int fault=i;q.Fault("Stage native redundancy fault "+(i+1),d.BeginFaultTrial,i==1?d.routes[d.eccRoute].barrel:null);
                        q.Act("Locate measured native fault",d.LocateFault);q.Power(false);q.Act("Select diagnosed service site",d.SelectFaultSite);
                        if(i==1)q.Act("Native ECC via entry layer",()=>{d.SetLayer(d.routes[d.eccRoute].layer);return true;});
                        q.Act("Isolated native redundancy repair",d.Repair);q.VerifyRestoredVia();q.Power(true);Qualify();
                        q.Act("Accept fresh repaired qualification",d.AcceptQualification,()=>d.Repairs==fault+1);
                    }
                    q.Gate(5);q.Act("Arm native supervisor",d.ArmSafety);
                    q.Act("Open W233",d.OpenW233,()=>!d.JumperPresent&&d.Inhibited&&d.Latched,true);
                    q.Act("Observe independent inhibit",d.ObserveInhibit,null,true);q.Act("Restore W233",d.RestoreW233,()=>d.JumperPresent&&d.Inhibited&&d.Latched,true);
                    Qualify();q.Act("Explicit native reset",d.ResetSafety,()=>!d.Latched&&!d.Inhibited);q.Act("Accept final qualification",d.AcceptQualification);q.Gate(6);
                    return q;
                }
                case global::ProjectSpark.Gameplay.ThermalDominion.SparkLevel114Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    void Calibrate(){q.Wait("Native thermal system rails",()=>d.RailsReady);q.Trial("Calibrate eight sensor feeds and airflow",d.CalibrateCooling,()=>d.Calibrated);}
                    void Heat()=>q.Trial("Native thermal profile",d.RunEndurance,()=>!d.Testing);
                    void Qualify(){Calibrate();Heat();}
                    q.Power(true);Calibrate();q.Gate(3);Heat();q.Gate(4);
                    for(int i=0;i<3;i++)
                    {
                        int fault=i;q.Act("Stage native cooling fault "+(i+1),d.BeginFaultTrial);Qualify();q.Act("Locate measured thermal fault",d.LocateFault);q.Power(false);
                        if(i<2)
                        {
                            q.Act("Remove diagnosed cooling assembly",d.ToggleService,()=>!d.CoolingMounted);
                            q.Act("Repair isolated assembly",d.Repair);q.Act("Remount cooling assembly",d.ToggleService,()=>d.CoolingMounted);
                        }
                        else
                        {
                            q.Act("Inspect original thermal via entry layer",d.InspectThermalVia);
                            q.Act("Restore via sleeve",()=>{d.SetLayer(d.routes[d.thermalViaIndex].layer);return d.Repair();});
                        }
                        q.Power(true);Qualify();q.Wait("Fresh repaired thermal profile",()=>d.Repaired==fault+1&&d.Qualifies);
                    }
                    q.Gate(5);
                    q.Witness("W257",()=>d.Fresh&&!d.Inhibited,d.OpenW257,()=>!d.JumperPresent&&d.Inhibited,
                        d.RestoreW257,()=>d.JumperPresent&&d.Inhibited,Qualify,()=>d.Fresh&&d.Qualifies&&d.Inhibited,d.ResetSafety,Qualify);
                    return q;
                }
                case global::ProjectSpark.Gameplay.SecureEnclave.SparkLevel115Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    void Attest(){q.Trial("Authenticate approved native firmware",d.BeginBoot,()=>!d.Booting&&d.BootAuthenticated);q.Act("Issue fresh challenge",d.IssueChallenge);q.Act("Verify native attestation",d.VerifyAttestation,()=>d.Trusted);}
                    q.Power(true);q.Wait("Native secure rails",()=>d.RailsReady);q.Act("Probe independent commissioning",d.ProbeCommissioning);q.Gate(3);
                    q.Act("Select approved pinned-root firmware",()=>d.SelectImage(0));Attest();q.Gate(4);
                    for(int i=0;i<3;i++)
                    {
                        int fault=i;q.Act("Stage native security fault "+(i+1),d.BeginFaultTrial);
                        if(i<2)q.Trial("Measure faulted boot",d.BeginBoot,()=>!d.Booting&&!d.BootAuthenticated);
                        else q.Wait("Independent tamper latch",()=>d.TamperLatched);
                        q.Act("Locate measured native fault",d.LocateFault);q.Power(false);
                        if(i==0)q.Act("Select and repair secure feed",()=>{d.SelectFootprint(d.railPart);return d.Repair();});
                        else if(i==1)
                        {
                            q.Act("Inspect original flash span",d.InspectFlashSpan);
                            q.Act("Repair original flash via",()=>{d.SetLayer(d.routes[d.flashViaIndex].layer);return d.Repair();});
                        }
                        else
                        {
                            q.Act("Lift diagnosed shield",d.ToggleService,()=>!d.ShieldsMounted);
                            q.Act("Repair shield contact",d.Repair);q.Act("Remount shield",d.ToggleService,()=>d.ShieldsMounted);
                        }
                        q.Power(true);if(i==2)q.Act("Native tamper reset",d.ResetTamper);
                        Attest();q.Wait("Fresh authenticated repair proof",()=>d.Repaired==fault+1&&d.Trusted);
                    }
                    q.Gate(5);q.Witness("W273",()=>d.Fresh&&!d.Inhibited,d.OpenW273,()=>!d.JumperPresent&&d.Inhibited,
                        d.RestoreW273,()=>d.JumperPresent&&d.Inhibited,Attest,()=>d.Fresh&&d.Trusted&&d.Inhibited,d.ResetSafety);
                    return q;
                }
                case global::ProjectSpark.Gameplay.DataPhoenix.SparkLevel116Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    void BringUp(int channels){q.Act("Initialize native NAND witnesses",d.InitializeNand,()=>d.ReadyChannels==channels);q.Act("Probe reserve",d.ProbeReserve);q.Act("Open bounded native queue",d.OpenQueue);}
                    void Run()=>q.Trial("Fresh native storage, ECC and power-loss test",d.RunStorage,()=>!d.Testing);
                    q.Power(true);q.Wait("Native storage rails",()=>d.RailsReady);BringUp(8);q.Gate(3);Run();q.Gate(4);
                    for(int i=0;i<3;i++)
                    {
                        int fault=i;q.Act("Stage native storage fault "+(i+1),d.BeginFaultTrial);BringUp(i==0?7:8);Run();q.Act("Locate native measured fault",d.LocateFault);
                        q.Power(false);q.Wait("Isolate real NAND rail",()=>d.Voltage(d.nandRail)<.15f);
                        if(i==0)
                        {
                            q.Act("Inspect original channel via",d.InspectChannelVia);
                            q.Act("Repair original channel span",()=>{d.SetLayer(d.routes[d.channelViaIndex].layer);return d.Repair();});
                        }
                        else if(i==1){q.Act("Select rated spare",d.SelectSpare);q.Act("Native reserve repair",d.Repair);}
                        else q.Act("Native metadata remap",()=>{d.SelectFootprint(d.metadataPart);return d.Repair();});
                        q.Power(true);BringUp(8);Run();q.Wait("Fresh storage repair proof",()=>d.Repaired==fault+1&&d.Qualifies);
                    }
                    q.Gate(5);q.Wait("Native protected write permit",()=>d.Fresh&&!d.Inhibited);q.Act("Start durable write and open W289",()=>d.ProtectedWrite()&&d.ProtectedBusy&&d.OpenW289(),()=>!d.JumperPresent&&d.Inhibited&&!d.ProtectedBusy&&d.AckSafeAtInterruption,true);
                    q.Act("Restore W289",d.RestoreW289,()=>d.JumperPresent&&d.Inhibited,true);BringUp(8);Run();
                    q.Wait("Fresh W289 feedback",()=>d.Fresh&&d.Qualifies&&d.Inhibited);q.Act("Explicit U30 reset",d.ResetSafety);q.Gate(6);
                    return q;
                }
                case global::ProjectSpark.Gameplay.PacketCitadel.SparkLevel117Process d:
                {
                    var q=new AdvancedProcedure(b,m,d.TogglePower,()=>d.Evidence);
                    void Train(int links)=>q.Act("Train native network ports",d.TrainLinks,()=>d.TrainedLinks==links);
                    void Clock(bool locked)=>q.Trial("Measure independent PTP",d.SyncPtp,()=>!d.Syncing&&d.ClockLocked==locked);
                    void Run()=>q.Trial("Native priority CRC and latency traffic",d.RunTraffic,()=>!d.Testing);
                    void Qualify(){Train(4);Clock(true);Run();}
                    q.Power(true);q.Wait("Native network rails",()=>d.RailsReady);Train(4);q.Act("Probe optics",d.ProbeOptics);q.Gate(3);Clock(true);Run();q.Gate(4);
                    for(int i=0;i<3;i++)
                    {
                        int fault=i;q.Act("Stage native optical fault "+(i+1),d.BeginFaultTrial);Train(i==0?3:4);Clock(i!=1);Run();q.Act("Locate measured network fault",d.LocateFault);
                        q.Power(false);q.Wait("Isolated module rail",()=>d.Voltage(d.moduleRail)<.15f);
                        if(i<2)
                        {
                            q.Act("Select diagnosed native component",()=>{d.SelectFootprint(fault==0?d.biasPart:d.clockPart);return true;});
                            q.Act("Select matching native spare",d.SelectSpare);q.Act("Isolated network repair",d.Repair);
                        }
                        else
                        {
                            q.Act("Inspect original lane via",d.InspectLaneVia);q.Act("Repair original lane span",()=>{d.SetLayer(d.routes[d.laneViaIndex].layer);return d.Repair();});
                        }
                        q.Power(true);Qualify();q.Wait("Fresh network repair proof",()=>d.Repaired==fault+1&&d.Qualifies);
                    }
                    q.Gate(5);q.Wait("Native protected packet permit",()=>d.Fresh&&!d.Inhibited);q.Act("Start native protected burst",d.StartProtectedBurst);
                    q.Wait("Protected packets in flight",()=>d.ProtectedBusy&&d.ProtectedDelivered>0&&d.ProtectedDelivered<512);
                    q.Act("Open W305",d.OpenW305,()=>!d.JumperPresent&&d.Inhibited&&!d.ProtectedBusy&&d.InterruptedFrames>0,true);
                    q.Act("Restore W305",d.RestoreW305,()=>d.JumperPresent&&d.Inhibited,true);Qualify();
                    q.Wait("Fresh native W305 feedback",()=>d.Fresh&&d.Qualifies&&d.Inhibited);q.Act("Explicit U36 reset",d.ResetSafety);q.Gate(6);
                    return q;
                }
                default:return null;
            }
        }

        // Shared perception/navigation/stand/orbit/link/energy/thermal replay family.
        private static void PopulateReplayProcedure(AdvancedProcedure q,int[] sites,
            Action<int> selectSite,Action selectSpare,Func<bool> repair,
            Func<bool> measure,Func<bool> measured,Func<bool> calibrate,Func<bool> calibrated,
            Func<bool> rejectInvalid,Func<bool> replay,Func<bool> done,
            Func<bool> rails,Func<bool> qualifies,Func<int> repaired,Func<bool> stageFault,Func<bool> probe,
            int viaFault,Func<bool> inspect,int measureFault,Func<bool> measureBad,
            string jumper,Func<bool> ready,Func<bool> startProtected,Func<bool> live,
            Func<bool> open,Func<bool> inhibited,Func<bool> restore,Func<bool> restored,
            Func<bool> fresh,Func<bool> reset,Func<bool> completed,Action watchdog)
        {
            void Commission()
            {
                q.Wait("Independent bench rails",rails);
                q.Act("Independent native measurement",measure,measured);
                q.Act("Native calibration",calibrate,calibrated);
            }
            void Replay()=>q.Trial("Native deterministic service replay",replay,done);
            void Requalify(){Commission();q.Act("Verify native rejection challenge",rejectInvalid);Replay();}
            q.Power(true);Commission();q.Gate(3);
            q.Act("Verify native rejection challenge",rejectInvalid);Replay();q.Gate(4);
            for(int i=0;i<3;i++)
            {
                int fault=i;
                q.Act("Stage native fault "+(i+1),stageFault);
                if(i==measureFault)q.Act("Capture out-of-tolerance fault measurement",measureBad);
                Replay();q.Act("Identify fault through native measured evidence",probe);
                q.Power(false);
                q.Spare(i,sites[i],selectSite,selectSpare,repair,i==viaFault?inspect:null);
                q.Power(true);Requalify();
                q.Wait("Fresh repaired system qualification",()=>repaired()==fault+1&&qualifies());
            }
            q.Gate(5);
            q.Protected(jumper,ready,startProtected,live,open,inhibited,restore,restored,
                Requalify,fresh,reset,completed,watchdog);
        }
    }
}
