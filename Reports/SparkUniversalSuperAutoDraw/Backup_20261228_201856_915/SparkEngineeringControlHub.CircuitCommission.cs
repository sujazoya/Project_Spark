using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.Circuit;
using ProjectSpark.Electrical;
using ProjectSpark.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectSpark.SparkV5.Pro
{
    // One executor, native level-specific control vocabulary. No synthetic objectives,
    // hidden stage writes, solver alterations, or additional runtime manager.
    public sealed partial class SparkEngineeringControlHub
    {
        private sealed class CircuitProcedure
        {
            internal readonly MonoBehaviour owner;
            internal readonly SparkPowerSupply supply;
            internal readonly int targets;
            internal readonly LevelGamePlayManager manager;
            internal readonly List<(string label, Action action, Func<bool> ready, Func<bool> proof)> steps=new();
            internal Action release;
            internal CircuitProcedure(MonoBehaviour owner,SparkPowerSupply supply,int targets,LevelGamePlayManager manager)
            {this.owner=owner;this.supply=supply;this.targets=targets;this.manager=manager;}
            internal bool GateProof(int count)=>manager.SatisfiedTargetCount>=count&&
                (count==targets?manager.IsCompleted&&manager.SatisfiedTargetCount==targets:manager.HasCurrentElectricalEvaluation);
            internal void Wait(string label,Func<bool> proof)=>steps.Add((label,null,()=>true,proof));
            internal void Gate(int count)=>Wait("Native objective "+count,()=>GateProof(count));
            internal void Act(string label,Action action,Func<bool> ready,Func<bool> proof=null)
                =>steps.Add((label,action,ready,proof??(()=>true)));
            internal void Button(string label,Button button,Action action,Func<bool> proof=null)
                =>Act(label,action,()=>button&&button.interactable,proof);
            internal void ButtonGate(string label,Button button,Action action,int count)
                =>Button(label,button,action,()=>GateProof(count));
        }
        private Action circuitCommissionRelease;
        private bool circuitCommissioning;
        private static bool CircuitCommissionMission(int n)=>n is 30 or 31 or 32 or 33 or 34 or 35 or 36 or 37 or 38 or 40 or 41;
        private static T NativeMission<T>(SparkLevelLayout root) where T:MonoBehaviour
        {
            var all=root.GetComponentsInChildren<T>(true);
            return all.Length==1&&all[0].isActiveAndEnabled?all[0]:null;
        }
        private bool TryBindCircuitCommission(SparkNativeWiringPlan plan,out CircuitProcedure q,out string reason)
        {
            q=null;reason="Native commissioning requires exact isolated mission, wiring and source identity.";
            if(mode!=OperatingMode.Auto||!NativeDraft(plan)||!CircuitCommissionMission(plan.LevelNumber)||
                !GetContext(out var m,out var level,out _)||!ContextMatches(out _)||!BoardToolsIdle()||
                level.Definition.SourceCount!=1||m.IsCompleted||m.IsFailed)return false;
            var binding=level.Layout.SceneBindings;
            var declared=level.Definition.PowerSources[0];
            if(!binding.TryGetComponent(declared.SourceName,out var cmp)||cmp is not SparkPowerSupply source||
                !source.isActiveAndEnabled||!source.ElectricalEnabled||source.IsOutputActive||
                !Mathf.Approximately(declared.NominalVoltage,plan.LevelNumber==40?12f:5f)||
                !Mathf.Approximately(source.OutputVoltage,declared.NominalVoltage)||
                level.Layout.GetComponentsInChildren<SparkPowerSupply>(true).Count(x=>x&&x.isActiveAndEnabled)!=1||
                binding.ResolveLiveTerminal(level.Layout,declared.PositiveTerminalId,out var plus)!=SparkLevelSceneBindings.TerminalResolution.Resolved||
                binding.ResolveLiveTerminal(level.Layout,declared.NegativeTerminalId,out var minus)!=SparkLevelSceneBindings.TerminalResolution.Resolved||
                plus!=source.PositiveTerminal||minus!=source.NegativeTerminal)return false;
            // ContextMatches verifies admission and rejects unrelated wires. Additionally
            // require every contract pair to exist, not merely to be connectable.
            foreach(var w in plan.Wires)
                if(!ValidPair(level,w,out var a,out var b,out _)||
                    (!nativeHarnessPairs.Contains(TerminalPair(a,b))&&!ExactNativeWire(a,b)))return false;
            q=BuildCircuitProcedure(plan.LevelNumber,level.Layout,source,m);
            if(q==null||q.targets!=m.ActiveTargetCount||q.targets!=level.Definition.TargetCount)
            {q=null;reason="Native controller or authored objective count does not match the reviewed procedure.";return false;}
            reason=null;return true;
        }
        private IEnumerator RunCircuitCommission(SparkNativeWiringPlan plan,CircuitProcedure q,int initialGate=0)
        {
            var m=q.manager;var supply=q.supply;var topology=activeCircuit.TopologyVersion;
            bool Valid(bool powered)=>!cancelRequested&&!pauseRequested&&mode==OperatingMode.Auto&&q.owner&&q.owner.isActiveAndEnabled&&
                m&&supply&&supply.IsOutputActive==powered&&activeCircuit&&activeCircuit.TopologyVersion==topology&&
                BoardToolsIdle()&&ContextMatches(out _,!powered)&&!m.IsFailed&&!supply.IsOverloaded&&
                !m.SourceShorted&&!m.TargetShorted&&!m.Overloaded;
            currentAction="Verify isolated native mission";totalSteps++;
            float next=0;double until=Time.realtimeSinceStartupAsDouble+10d;
            while(!NativeGateVerified(()=>m.HasCurrentElectricalEvaluation,ref next))
            {
                if(!Valid(false)||Time.realtimeSinceStartupAsDouble>=until){FinishFailure("Isolated native evaluation not ready.");yield break;}
                yield return null;
            }
            // Kelvin's native gate is retained while isolated, but its evaluator
            // requires 4.8–5.2 V and therefore cannot count the gate with output OFF.
            bool cleanStart=initialGate==0?m.SatisfiedTargetCount==0:
                initialGate==1&&q.owner is SparkLevel37KelvinTest kelvin&&
                kelvin.layout.SceneBindings.TryGetComponent(SparkLevel37KelvinTest.Gates[0],out var forceGate)&&forceGate==supply&&
                (!kelvin.layout.SceneBindings.TryGetComponent(SparkLevel37KelvinTest.Gates[1],out var senseGate)||!senseGate);
            if(!Valid(false)||!cleanStart||!TryBindCircuitCommission(plan,out var checkedQ,out _)||
                checkedQ.owner!=q.owner||checkedQ.supply!=supply)
            {FinishFailure("Native mission is not in its clean starting state.");yield break;}
            completedSteps++;
            nativeCommissionSupply=supply;
            circuitCommissionRelease=q.release;
            circuitCommissioning=true;
            SetPhase(ExecutionPhase.Running);
            var power=SetNativeCommissionOutput(supply,true);
            if(!power.Succeeded||!supply.IsOutputActive){FinishFailure("Native mission supply refused power: "+power.Message);yield break;}
            foreach(var step in q.steps)
            {
                currentAction=step.label;totalSteps++;
                until=Time.realtimeSinceStartupAsDouble+90d;
                while(true)
                {
                    if(!Valid(true)){FinishFailure("Native mission interrupted or safety gate rejected "+step.label);yield break;}
                    if(step.ready()&&m.ElectricalSolver&&!m.ElectricalSolver.IsDirty&&!m.ElectricalSolver.IsSolving)break;
                    if(Time.realtimeSinceStartupAsDouble>=until){FinishFailure("Native control not ready: "+step.label);yield break;}
                    yield return null;
                }
                step.action?.Invoke();
                next=0;until=Time.realtimeSinceStartupAsDouble+90d;
                while(true)
                {
                    yield return null;
                    if(!Valid(true)){FinishFailure("Native mission interrupted or unsafe during "+step.label);yield break;}
                    if(NativeGateVerified(step.proof,ref next))break;
                    if(Time.realtimeSinceStartupAsDouble>=until){FinishFailure("No native evidence for "+step.label);yield break;}
                }
                completedSteps++;Note("Native circuit verified: "+step.label,false);
            }
            if(m.IsCompleted&&m.SatisfiedTargetCount==m.ActiveTargetCount)
                FinishSuccess("Native mission commissioning and all official electrical objectives verified.");
            else FinishFailure("Native control sequence ended without official completion.");
        }
        private IEnumerator RunSourceKelvin(SparkNativeWiringPlan plan)
        {
            if(!GetContext(out var m,out var level,out _)||!ContextMatches(out _)||
                plan.Wires.Count!=7||!BoardToolsIdle()||m.IsCompleted||m.IsFailed)
            {FinishFailure("Kelvin source contract not ready.");yield break;}
            var d=NativeMission<SparkLevel37KelvinTest>(level.Layout);
            if(!d||d.layout!=level.Layout||!d.source||!d.limiter||!d.leadPositive||!d.connector||
                !d.leadReturn||!d.senseMeter||level.Definition.SourceCount!=1||m.ActiveTargetCount!=6||
                m.SatisfiedTargetCount!=0||!d.source.isActiveAndEnabled||!d.source.ElectricalEnabled||
                d.source.IsOutputActive||!Mathf.Approximately(d.source.OutputVoltage,5f)||
                level.Layout.GetComponentsInChildren<SparkPowerSupply>(true).Count(x=>x&&x.isActiveAndEnabled)!=1)
            {FinishFailure("Kelvin fixture is not in its clean isolated starting state.");yield break;}
            var source=level.Definition.PowerSources[0];
            if(!level.Layout.SceneBindings.TryGetComponent(source.SourceName,out var bound)||bound!=d.source||
                !Mathf.Approximately(source.NominalVoltage,5f))
            {FinishFailure("Kelvin source binding not verified.");yield break;}
            var pairs=new (SparkTerminal,SparkTerminal)[]{
                (d.source.PositiveTerminal,d.limiter.TerminalA),
                (d.limiter.TerminalB,d.leadPositive.TerminalA),
                (d.leadPositive.TerminalB,d.connector.TerminalA),
                (d.connector.TerminalB,d.leadReturn.TerminalA),
                (d.leadReturn.TerminalB,d.source.NegativeTerminal),
                (d.senseMeter.TerminalA,d.connector.TerminalA),
                (d.senseMeter.TerminalB,d.connector.TerminalB)};
            for(int i=0;i<7;i++)
                if(!ValidPair(level,plan.Wires[i],out var a,out var b,out _)||
                    TerminalPair(a,b)!=TerminalPair(pairs[i].Item1,pairs[i].Item2))
                {FinishFailure("Kelvin staged FORCE/SENSE identities changed.");yield break;}
            for(int i=0;i<5;i++)
            {
                yield return ExecuteReviewedWire(plan,i);
                if(!IsExecuting)yield break;
            }
            float evaluationTick=0;
            double evaluationDeadline=Time.realtimeSinceStartupAsDouble+10d;
            while(!NativeGateVerified(()=>m.HasCurrentElectricalEvaluation,ref evaluationTick))
            {
                if(cancelRequested||pauseRequested||!ContextMatches(out _)||!BoardToolsIdle()||
                    Time.realtimeSinceStartupAsDouble>=evaluationDeadline)
                {FinishFailure("Fresh isolated Kelvin FORCE evaluation not ready.");yield break;}
                yield return null;
            }
            if(cancelRequested||pauseRequested||!ContextMatches(out _)||!BoardToolsIdle()||
                !m.HasCurrentElectricalEvaluation||m.SourceShorted||m.TargetShorted||m.Overloaded)
            {FinishFailure("Kelvin FORCE circuit not safe to energize.");yield break;}
            for(int i=0;i<5;i++)
                if(!nativeHarnessPairs.Contains(TerminalPair(pairs[i].Item1,pairs[i].Item2))&&
                    !ExactNativeWire(pairs[i].Item1,pairs[i].Item2))
                {FinishFailure("Missing FORCE connection.");yield break;}
            nativeCommissionSupply=d.source;circuitCommissioning=true;
            var topology=activeCircuit.TopologyVersion;
            var powered=SetNativeCommissionOutput(d.source,true);
            if(!powered.Succeeded||!d.source.IsOutputActive){FinishFailure("Kelvin FORCE power rejected.");yield break;}
            bool Valid()=>!cancelRequested&&!pauseRequested&&mode==OperatingMode.Auto&&d&&d.isActiveAndEnabled&&
                d.source&&d.source.IsOutputActive&&activeCircuit&&activeCircuit.TopologyVersion==topology&&
                BoardToolsIdle()&&ContextMatches(out _,false)&&!m.IsFailed&&!d.source.IsOverloaded&&
                !m.SourceShorted&&!m.TargetShorted&&!m.Overloaded;
            currentAction="Measure native FORCE loop before SENSE wiring";totalSteps++;
            var until=Time.realtimeSinceStartupAsDouble+30d;
            while(Valid()&&(!d.readLoop||!d.readLoop.interactable)&&Time.realtimeSinceStartupAsDouble<until)yield return null;
            if(!Valid()||!d.readLoop||!d.readLoop.interactable){FinishFailure("FORCE loop read not available.");yield break;}
            d.ReadLoop();
            float next=0;until=Time.realtimeSinceStartupAsDouble+30d;
            while(Valid()&&!NativeGateVerified(()=>m.HasCurrentElectricalEvaluation&&m.SatisfiedTargetCount==1,ref next)&&Time.realtimeSinceStartupAsDouble<until)yield return null;
            if(!Valid()||!m.HasCurrentElectricalEvaluation||m.SatisfiedTargetCount!=1)
            {FinishFailure("Native FORCE objective not verified.");yield break;}
            completedSteps++;
            var isolated=SetNativeCommissionOutput(d.source,false);
            if(!isolated.Succeeded||d.source.IsOutputActive||!ContextMatches(out _))
            {FinishFailure("Kelvin isolation before SENSE failed.");yield break;}
            circuitCommissioning=false;
            for(int i=5;i<7;i++)
            {
                yield return ExecuteReviewedWire(plan,i);
                if(!IsExecuting)yield break;
            }
            if(!TryBindCircuitCommission(plan,out var q,out string reason))
            {FinishFailure("Kelvin SENSE commissioning unavailable: "+reason);yield break;}
            yield return RunCircuitCommission(plan,q,1);
        }
        private void ReleaseCircuitCommission()
        {
            var release=circuitCommissionRelease;
            circuitCommissionRelease=null;circuitCommissioning=false;
            release?.Invoke();
        }

        private static CircuitProcedure BuildCircuitProcedure(int n,SparkLevelLayout root,SparkPowerSupply supply,LevelGamePlayManager m)
        {
            CircuitProcedure Q(MonoBehaviour d,int count)=>new CircuitProcedure(d,supply,count,m);
            switch(n)
            {
                case 30:
                {
                    var d=NativeMission<SparkLevel30Lift>(root);if(!d)return null;
                    var q=Q(d,SparkLevel30Lift.Gates.Length);
                    q.Act("Test lower travel interlock",d.SelectDown,()=>d.Stage==0&&d.Status=="Select DOWN at the bottom to test the lower limit.",()=>q.GateProof(1));
                    q.Act("Raise to upper stop and witness lamp",d.SelectUp,()=>d.Stage==1,()=>q.GateProof(3));
                    q.Act("Descend to lower stop",d.SelectDown,()=>d.Stage==3,()=>q.GateProof(5));
                    return q;
                }
                case 31:
                {
                    var d=NativeMission<SparkLevel31SealIn>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.main||!d.start||!d.stop||!d.relay||!d.motor)return null;
                    var q=Q(d,SparkLevel31SealIn.Gates.Length);
                    q.release=()=>{if(d){d.SetStartPressed(false);d.SetStopPressed(false);}};
                    q.Act("Enable MAIN with controls released",d.ToggleMain,()=>d.Stage==0&&d.main.IsOpen&&d.Status=="Turn MAIN on. The conveyor should remain stopped.",()=>q.GateProof(1));
                    void Start(int s,int nextGate)
                    {
                        q.Act("Press START",()=>d.SetStartPressed(true),()=>d.Stage==s&&d.main.IsClosed&&d.start.IsOpen&&d.stop.IsClosed,
                            ()=>d.start.IsClosed&&d.relay.IsEnergized&&d.motor.IsRunning);
                        q.Act("Release START and witness seal-in",()=>d.SetStartPressed(false),()=>d.start.IsClosed,
                            ()=>d.start.IsOpen&&d.relay.IsEnergized&&d.motor.IsRunning);
                        if(nextGate>0)q.Gate(nextGate);
                    }
                    Start(1,2);
                    q.Act("Press STOP",()=>d.SetStopPressed(true),()=>d.Stage==2&&d.stop.IsClosed,()=>d.stop.IsOpen&&!d.relay.IsEnergized&&!d.motor.IsRunning);
                    q.Act("Release STOP",()=>d.SetStopPressed(false),()=>d.stop.IsOpen,()=>q.GateProof(3));
                    Start(3,0);
                    q.Act("Interrupt MAIN after seal-in",d.ToggleMain,()=>d.Stage==3&&d.main.IsClosed&&d.Status!=null&&d.Status.StartsWith("Turn MAIN off.",StringComparison.Ordinal),()=>q.GateProof(4));
                    q.Act("Restore MAIN without automatic restart",d.ToggleMain,()=>d.Stage==4&&d.main.IsOpen,()=>q.GateProof(5));
                    Start(5,6);
                    return q;
                }
                case 32:
                {
                    var d=NativeMission<SparkLevel32OpticalSorter>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.main||!d.statusText)return null;
                    var q=Q(d,SparkLevel32OpticalSorter.Gates.Length);
                    q.Act("Enable sorter MAIN",d.ToggleMain,()=>d.main.IsOpen&&d.statusText.text=="Wiring verified. Turn MAIN on.",()=>q.GateProof(1));
                    q.Button("Calibrate dark reference",d.darkReference,d.UseDarkReference,()=>d.statusText.text.Contains("DARK OK"));
                    q.ButtonGate("Calibrate bright reference",d.brightReference,d.UseBrightReference,2);
                    foreach(int gate in new[]{3,4,5,6})q.ButtonGate("Run native sorting trial "+(gate-2),d.runTrial,d.RunTrial,gate);
                    return q;
                }
                case 33:
                {
                    var d=NativeMission<SparkLevel33JamGuard>(root);if(!d||d.layout!=root||d.source!=supply)return null;
                    var q=Q(d,SparkLevel33JamGuard.Gates.Length);
                    q.ButtonGate("Start clear conveyor",d.startButton,d.StartTest,1);
                    q.ButtonGate("Brief obstruction",d.briefButton,d.BriefBlock,2);
                    q.ButtonGate("Sustained jam trip",d.jamButton,d.ToggleJam,3);
                    q.ButtonGate("Prove reset denied while blocked",d.resetButton,d.ResetTrip,4);
                    q.ButtonGate("Clear jam without automatic restart",d.jamButton,d.ToggleJam,5);
                    q.ButtonGate("Deliberate reset and restart",d.resetButton,d.ResetTrip,6);
                    return q;
                }
                case 34:
                {
                    var d=NativeMission<SparkLevel34PriorityPower>(root);if(!d||d.layout!=root||d.source!=supply)return null;
                    var q=Q(d,SparkLevel34PriorityPower.Gates.Length);
                    q.Gate(1);q.ButtonGate("Connect auxiliary load",d.auxButton,d.ConnectAux,2);
                    q.ButtonGate("Apply demand; observe sag and autonomous shedding",d.demandButton,d.ToggleDemand,4);
                    q.ButtonGate("Remove demand; observe recovery without reconnect",d.demandButton,d.ToggleDemand,5);
                    q.ButtonGate("Restore auxiliary load explicitly",d.restoreButton,d.RestoreAux,6);
                    return q;
                }
                case 35:
                {
                    var d=NativeMission<SparkLevel35BridgeBalance>(root);if(!d||d.layout!=root||d.source!=supply)return null;
                    var q=Q(d,SparkLevel35BridgeBalance.Gates.Length);
                    q.Gate(1);q.ButtonGate("Capture measured bridge baseline",d.capture,d.CaptureBaseline,2);
                    void Case(string label,Button choice,Action diagnose,int gate)
                    {
                        q.Button("Load "+label,d.loadCase,d.LoadCase,()=>choice&&choice.interactable);
                        q.ButtonGate("Diagnose "+label,choice,diagnose,gate);
                    }
                    Case("left midpoint fault",d.chooseLeft,d.DiagnoseLeft,3);
                    Case("right midpoint fault",d.chooseRight,d.DiagnoseRight,4);
                    Case("false balance",d.chooseBoth,d.DiagnoseBoth,5);
                    q.Button("Fit left nominal resistor",d.fitLeft,d.FitLeftNominal,()=>d.fitLeft&&!d.fitLeft.interactable);
                    q.Button("Fit right nominal resistor",d.fitRight,d.FitRightNominal,()=>d.fitRight&&!d.fitRight.interactable);
                    q.ButtonGate("Verify measured bridge repair",d.verify,d.VerifyRepair,6);
                    return q;
                }
                case 36:
                {
                    var d=NativeMission<SparkLevel36ThermalInterlock>(root);if(!d||d.layout!=root||d.source!=supply)return null;
                    var q=Q(d,SparkLevel36ThermalInterlock.Gates.Length);
                    q.Gate(1);q.ButtonGate("Heat sensor",d.hotButton,d.SelectHot,2);
                    q.ButtonGate("Prove warm hysteresis",d.warmButton,d.SelectWarm,3);
                    q.Button("Cool back below threshold",d.coolButton,d.SelectCool,()=>d.warmButton&&d.warmButton.interactable);
                    q.ButtonGate("Prove warm state after cooling",d.warmButton,d.SelectWarm,4);
                    q.Button("Return to cool before fault test",d.coolButton,d.SelectCool,()=>d.openButton&&d.openButton.interactable);
                    q.ButtonGate("Inject native open-sensor fault",d.openButton,d.OpenSensor,5);
                    q.Button("Restore open sensor",d.restoreButton,d.RestoreSensor,()=>d.resetButton&&d.resetButton.interactable);
                    q.Button("Reset open fault explicitly",d.resetButton,d.ResetFault,()=>d.shortButton&&d.shortButton.interactable);
                    q.Button("Inject native short-sensor fault",d.shortButton,d.ShortSensor,()=>d.restoreButton&&d.restoreButton.interactable);
                    q.Button("Restore shorted sensor",d.restoreButton,d.RestoreSensor,()=>d.resetButton&&d.resetButton.interactable);
                    q.ButtonGate("Reset and prove cold outputs",d.resetButton,d.ResetFault,6);
                    return q;
                }
                case 37:
                {
                    var d=NativeMission<SparkLevel37KelvinTest>(root);if(!d||d.layout!=root||d.source!=supply)return null;
                    var q=Q(d,SparkLevel37KelvinTest.Gates.Length);
                    q.Gate(1);
                    q.ButtonGate("Capture Kelvin baseline",d.readKelvin,d.ReadKelvin,2);
                    q.Button("Load lead fault",d.loadCase,d.LoadCase,()=>d.diagnoseLead&&d.diagnoseLead.interactable);
                    q.ButtonGate("Diagnose lead fault",d.diagnoseLead,d.DiagnoseLead,3);
                    q.Button("Load connector fault",d.loadCase,d.LoadCase,()=>d.diagnoseConnector&&d.diagnoseConnector.interactable);
                    q.ButtonGate("Diagnose connector fault",d.diagnoseConnector,d.DiagnoseConnector,4);
                    q.ButtonGate("Fit native connector",d.fitConnector,d.FitConnector,5);
                    q.ButtonGate("Restore native lead",d.replaceLead,d.ReplaceLead,6);
                    return q;
                }
                case 38:
                {
                    var d=NativeMission<SparkLevel38OnePress>(root);if(!d||d.layout!=root||d.source!=supply)return null;
                    var q=Q(d,SparkLevel38OnePress.Gates.Length);
                    q.Gate(1);q.ButtonGate("Observe raw contact bounce",d.rawTestButton,d.RunRawTest,2);
                    q.Button("Select filtered input",d.filteredModeButton,d.SelectFiltered,()=>d.glitchButton&&d.glitchButton.interactable);
                    q.ButtonGate("Reject brief glitch",d.glitchButton,d.RunGlitch,3);
                    q.ButtonGate("Count one press",d.pressButton,d.RunPress,4);
                    q.ButtonGate("Release without extra count",d.releaseButton,d.RunRelease,5);
                    q.ButtonGate("Run complete count cycle",d.cycleButton,d.RunCycle,6);
                    return q;
                }
                case 40:
                {
                    var d=NativeMission<SparkLevel40TheLongRun>(root);if(!d||d.layout!=root||d.source!=supply)return null;
                    var q=Q(d,SparkLevel40TheLongRun.Gates.Length);
                    q.Gate(1);q.ButtonGate("Measure midscale",d.midscaleButton,d.SelectMidscale,2);
                    q.ButtonGate("Fit long cable",d.cableButton,d.ToggleCable,3);
                    q.ButtonGate("Prove fullscale headroom limitation",d.fullscaleButton,d.SelectFullscale,4);
                    q.ButtonGate("Restore short cable",d.cableButton,d.ToggleCable,5);
                    q.Button("Open line and observe zero current",d.lineButton,d.ToggleLine,()=>d.IsLineOpen&&d.lineButton.interactable);
                    q.ButtonGate("Restore line and observe 20 mA",d.lineButton,d.ToggleLine,6);
                    return q;
                }
                case 41:
                {
                    var d=NativeMission<SparkLevel41AnalogOutput>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.meterText||d.bitButtons==null||d.bitButtons.Length!=3)return null;
                    var q=Q(d,SparkLevel41AnalogOutput.Gates.Length);
                    q.Gate(1);
                    int previous=0;
                    string Bits(int code)=>Convert.ToString(code,2).PadLeft(3,'0');
                    bool Read(string field,int code)=>d.meterText&&d.meterText.text.Contains(field+" "+Bits(code));
                    void Code(int code,Func<bool> proof)
                    {
                        Action[] toggle={d.ToggleBit0,d.ToggleBit1,d.ToggleBit2};
                        for(int bit=0;bit<3;bit++)
                            if(((previous^code)&(1<<bit))!=0)
                            {
                                int before=previous;int after=previous^(1<<bit);int index=bit;
                                q.Act("Select DAC code "+Bits(after),toggle[index],()=>d.bitButtons[index]&&d.bitButtons[index].interactable&&Read("SELECTED",before),()=>Read("SELECTED",after));
                                previous=after;
                            }
                        q.Act("Apply DAC code "+Bits(code),d.ApplyCode,()=>d.applyButton&&d.applyButton.interactable&&Read("SELECTED",code),()=>Read("APPLIED",code)&&proof());
                    }
                    Code(1,()=>q.GateProof(2));
                    Code(2,()=>d.applyButton&&d.applyButton.interactable);
                    Code(4,()=>q.GateProof(3));
                    Code(5,()=>q.GateProof(4));
                    Code(7,()=>d.linkButton&&d.linkButton.interactable);
                    q.Button("Open native termination link",d.linkButton,d.ToggleTermination,()=>d.diagnoseOpenButton&&d.diagnoseOpenButton.interactable);
                    q.ButtonGate("Diagnose measured open termination",d.diagnoseOpenButton,d.DiagnoseOpen,5);
                    q.Button("Restore native termination",d.linkButton,d.ToggleTermination,()=>d.sweepButton&&d.sweepButton.interactable);
                    q.ButtonGate("Sweep eight DAC steps",d.sweepButton,d.RunSweep,6);
                    return q;
                }
                default:return null;
            }
        }
    }
}
