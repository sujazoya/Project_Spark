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
            internal Func<string> readback;
            internal readonly Dictionary<int,Func<bool>> unexpectedStops=new();
            internal string Evidence() => readback==null?"" : " | Native readback: "+readback();
            // Count at most one native simulation-sized sample per rendered frame.
            internal static Func<bool> StableFor(Func<bool> ready,float seconds,float cap)
            {
                float elapsed=0;int frame=-1;
                return ()=>{
                    if(!ready()){elapsed=0;frame=Time.frameCount;return false;}
                    if(frame!=Time.frameCount){frame=Time.frameCount;elapsed+=Mathf.Min(Time.deltaTime,cap);}
                    return elapsed>=seconds;
                };
            }
            internal SparkTerminal faultA,faultB;
            internal ulong faultId;
            internal readonly Dictionary<int,bool> feedbackEdits=new();
            internal readonly HashSet<int> openSensorRestoreSteps=new();
            internal readonly Dictionary<int,bool> swapEdits=new();
            internal NativePairSwap swap;
            internal NativeIsolationJumper jumper;
            internal readonly Dictionary<int,bool> jumperEdits=new();
            internal Func<bool> swapStopped;
            internal int decoderPowerOnStep=-1;
            internal readonly Dictionary<int,double> operationTimeouts=new();
            internal SparkPowerSupply[] auxiliary=Array.Empty<SparkPowerSupply>();
            internal CommissionSignal[] signals=Array.Empty<CommissionSignal>();
            internal Action stopMotion;
            internal readonly HashSet<int> guardedRetries=new();
            // Only native commands whose source explicitly makes repeated
            // rejected attempts harmless; never retry wire or power. Fault commands
            // may retry refusal only when the native controller itself rejects a repeat.
            internal void GuardedRetry(string label,Action action,Func<bool> ready,Func<bool> proof)
            {guardedRetries.Add(steps.Count);Act(label,action,ready,proof);}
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
        // A reviewed, reversible alternate topology. Only the two AI-owned
        // wires are removed; the four terminals are never substituted by name.
        private sealed class NativePairSwap
        {
            internal readonly (SparkTerminal a,SparkTerminal b)[] normal,alternate;
            internal readonly ulong[] ids=new ulong[2];
            internal bool crossed;
            internal NativePairSwap(SparkTerminal a,SparkTerminal b,SparkTerminal c,SparkTerminal d)
            {normal=new[]{(a,b),(c,d)};alternate=new[]{(a,d),(c,b)};}
            internal (SparkTerminal a,SparkTerminal b)[] Current=>crossed?alternate:normal;
            internal bool Map(ref SparkTerminal a,ref SparkTerminal b)
            {
                if(!crossed)return false;
                for(int i=0;i<2;i++)
                    if(TerminalPair(a,b)==TerminalPair(normal[i].a,normal[i].b))
                    {a=alternate[i].a;b=alternate[i].b;return true;}
                return false;
            }
        }
        private sealed class NativeIsolationJumper
        {
            internal readonly SparkTerminal a,b;
            internal ulong id;
            internal bool admitted;
            internal NativeIsolationJumper(SparkTerminal a,SparkTerminal b){this.a=a;this.b=b;}
        }
        private NativeIsolationJumper activeIsolationJumper;
        private NativePairSwap activePairSwap;
        private Func<string> circuitCommissionReadback;
        public string NativeCommissionEvidence => circuitCommissionReadback?.Invoke()??"";
        private Action circuitCommissionRelease;
        private Action circuitCommissionIsolation;
        private bool circuitCommissioning;
        private readonly Dictionary<(int,int),ulong> commissioningCreatedWires=new();
        private static bool SwapCommissionMission(int n)=>n is 42 or 43 or 44 or 46;
        private static bool FaultCommissionMission(int n)=>n is 42 or 43 or 44 or 45 or 46 or 47 or 52 or 53 or 54 or 55 or 56 or 57 or 58 or 61 or 62 or 63 or 64 or 65 or 66 or 67 or 68 or 69 or 70 or 71 or 72 or 73 or 74 or 75 or 76 or 77 or 78 or 79 or 80 or 81 or 82 or 83 or 84 or 85 or 86 or 87 or 88 or 89 or 90 or 91 or 92 or 93;
        private static bool CircuitCommissionMission(int n)=>n is 30 or 31 or 32 or 33 or 34 or 35 or 36 or 37 or 38 or 39 or 40 or 41 or 42 or 43 or 44 or 45 or 46 or 47 or 49 or 50 or 51 or 52 or 53 or 54 or 55 or 56 or 57 or 58 or 59 or 60 or 61 or 62 or 63 or 64 or 65 or 66 or 67 or 68 or 69 or 70 or 71 or 72 or 73 or 74 or 75 or 76 or 77 or 78 or 79 or 80 or 81 or 82 or 83 or 84 or 85 or 86 or 87 or 88 or 89 or 90 or 91 or 92 or 93;
        private static T NativeMission<T>(SparkLevelLayout root) where T:MonoBehaviour
        {
            var all=root.GetComponentsInChildren<T>(true);
            return all.Length==1&&all[0].isActiveAndEnabled?all[0]:null;
        }
        // Industrial benches contain serialized zero-volt signal sources in
        // addition to the actual 5 V control rail. Never energize these here.
        // Native sensor transmitters are NOT player supplies. Bind exact serialized
        // identities and terminals, then supervise their native controller's output.
        private sealed class CommissionSignal
        {
            internal readonly SparkPowerSupply device;
            internal readonly SparkTerminal positive,negative;
            internal readonly float initial,maximum,currentLimit;
            internal CommissionSignal(SparkPowerSupply device,SparkTerminal positive,SparkTerminal negative,float initial,float maximum,float currentLimit=.01f)
            {this.device=device;this.positive=positive;this.negative=negative;this.initial=initial;this.maximum=maximum;this.currentLimit=currentLimit;}
            internal bool Valid(SparkLevelLayout root,bool powered)=>device&&positive&&negative&&
                device.isActiveAndEnabled&&device.ElectricalEnabled&&device.transform.IsChildOf(root.transform)&&
                device.PositiveTerminal==positive&&device.NegativeTerminal==negative&&
                Mathf.Approximately(device.CurrentLimit,currentLimit)&&device.State!=SparkPowerSupplyState.Fault&&
                device.OutputVoltage>=0&&device.OutputVoltage<=maximum&&!device.IsOverloaded&&
                (powered||!device.IsOutputActive&&Mathf.Approximately(device.OutputVoltage,initial));
        }
        private static CommissionSignal[] ControlledSignals(SparkLevelLayout root,SparkPowerSupply main,int level)
        {
            CommissionSignal Sig(SparkPowerSupply device,SparkTerminal[] pins,int index,SparkTerminal ground,float initial,float maximum)
                =>pins!=null&&index<pins.Length&&ground==main.NegativeTerminal?
                    new CommissionSignal(device,pins[index],ground,initial,maximum):null;
            // Earlier motion benches serialize active low-current signal sources.
            // After construction isolation restore only the exact original output states;
            // waveform and sensor values remain exclusively native controller owned.
            CommissionSignal Motion(SparkPowerSupply device,SparkTerminal[] pins,int pos,int neg,float initial=0,float max=5)
                =>pins!=null&&pos<pins.Length&&neg<pins.Length?
                    new CommissionSignal(device,pins[pos],pins[neg],initial,max,.025f):null;
            switch(level)
            {
                case 39:
                {
                    var d=NativeMission<SparkLevel39IsolationGap>(root);
                    return d&&d.layout==root&&d.transmitterSupply==main&&d.receiverSupply&&d.receiverSupply!=main&&
                        d.receiverSupply.NegativeTerminal!=main.NegativeTerminal?
                        new[]{new CommissionSignal(d.receiverSupply,d.receiverSupply.PositiveTerminal,d.receiverSupply.NegativeTerminal,5f,5f,.05f)}:null;
                }
                case 42:
                {
                    var d=NativeMission<SparkLevel42SarAdc>(root);
                    return d&&d.source==main&&d.layout==root&&d.sensor&&d.sensor.NegativeTerminal==main.NegativeTerminal?
                        new[]{new CommissionSignal(d.sensor,d.sensor.PositiveTerminal,main.NegativeTerminal,3.2f,5f,.005f)}:null;
                }
                case 43:
                {
                    var d=NativeMission<SparkLevel43PositionControl>(root);
                    return d&&d.source==main&&d.layout==root&&d.wirePins?.Length==12&&d.wirePins[1]==main.NegativeTerminal?
                        new[]{new CommissionSignal(d.command,d.wirePins[4],d.wirePins[1],2.5f,5f),
                              new CommissionSignal(d.feedback,d.wirePins[6],d.wirePins[1],2.5f,5f)}:null;
                }
                case 44:
                {
                    var d=NativeMission<SparkLevel44Encoder>(root);
                    // Native Restart publishes Gray[13%4] = 2 (A high, B/Z low).
                    return d&&d.source==main&&d.layout==root&&d.pins?.Length==10&&d.pins[1]==main.NegativeTerminal&&d.signals?.Length==3?
                        new[]{Motion(d.signals[0],d.pins,6,1,5),Motion(d.signals[1],d.pins,8,1),Motion(d.signals[2],d.pins,4,1)}:null;
                }
                case 45:
                {
                    var d=NativeMission<SparkLevel45Governor>(root);
                    return d&&d.source==main&&d.layout==root&&d.pins?.Length==16&&d.pins[1]==main.NegativeTerminal?
                        new[]{Motion(d.encoderA,d.pins,6,1),Motion(d.encoderB,d.pins,8,1),Motion(d.pwm,d.pins,10,1)}:null;
                }
                case 46:
                {
                    var d=NativeMission<SparkLevel46Sync>(root);
                    return d&&d.source==main&&d.layout==root&&d.master!=null&&d.follower!=null&&d.pins?.Length==24&&d.pins[2]==main.NegativeTerminal?
                        new[]{Motion(d.master.pwm,d.pins,4,2),Motion(d.master.a,d.pins,16,2),Motion(d.master.b,d.pins,18,2),
                              Motion(d.follower.pwm,d.pins,6,2),Motion(d.follower.a,d.pins,20,2),Motion(d.follower.b,d.pins,22,2)}:null;
                }
                case 47:
                {
                    var d=NativeMission<SparkLevel47Tension>(root);
                    return d&&d.source==main&&d.layout==root&&d.feed!=null&&d.takeup!=null&&d.pins?.Length==28&&d.pins[2]==main.NegativeTerminal?
                        new[]{Motion(d.feed.pwm,d.pins,4,2),Motion(d.feed.a,d.pins,16,2),Motion(d.feed.b,d.pins,18,2),
                              Motion(d.takeup.pwm,d.pins,6,2),Motion(d.takeup.a,d.pins,20,2),Motion(d.takeup.b,d.pins,22,2),
                              Motion(d.sensor,d.pins,26,25,2.5f,4.5f)}:null;
                }
                case 83: {var d=NativeMission<SparkLevel83Process>(root);return d&&d.source==main&&d.layout==root?new[]{Sig(d.transducer,d.pins,199,d.ground,0,4.26f)}:null;}
                case 84: {var d=NativeMission<SparkLevel84Process>(root);return d&&d.source==main&&d.layout==root?new[]{Sig(d.transducer,d.pins,183,d.ground,0,3.16f)}:null;}
                case 85: {var d=NativeMission<SparkLevel85Process>(root);return d&&d.source==main&&d.layout==root?new[]{Sig(d.transducer,d.pins,244,d.ground,0,3.47f)}:null;}
                case 86: {var d=NativeMission<SparkLevel86Process>(root);return d&&d.source==main&&d.layout==root?new[]{Sig(d.transducer,d.pins,256,d.ground,0,3.26f)}:null;}
                case 87: {var d=NativeMission<SparkLevel87Process>(root);return d&&d.source==main&&d.layout==root?new[]{Sig(d.transducer,d.pins,272,d.ground,0,5.3f),Sig(d.secondary,d.pins,268,d.ground,0,5.3f)}:null;}
                case 88: {var d=NativeMission<SparkLevel88Process>(root);return d&&d.source==main&&d.layout==root?new[]{Sig(d.primary,d.pins,288,d.ground,1,4.31f),Sig(d.secondary,d.pins,252,d.ground,1,4.31f)}:null;}
                case 89: {var d=NativeMission<SparkLevel89Process>(root);return d&&d.source==main&&d.layout==root?new[]{Sig(d.primary,d.pins,296,d.ground,1,4.21f),Sig(d.secondary,d.pins,262,d.ground,1,4.21f)}:null;}
                case 90: {var d=NativeMission<SparkLevel90Process>(root);return d&&d.source==main&&d.layout==root?new[]{Sig(d.primary,d.pins,312,d.ground,1,4.01f),Sig(d.secondary,d.pins,276,d.ground,1,4.01f)}:null;}
                case 91: {var d=NativeMission<SparkLevel91Process>(root);return d&&d.source==main&&d.layout==root?new[]{Sig(d.primary,d.pins,324,d.ground,1,3.91f),Sig(d.secondary,d.pins,126,d.ground,1,3.91f)}:null;}
                case 92: {var d=NativeMission<SparkLevel92Process>(root);return d&&d.source==main&&d.layout==root?new[]{Sig(d.primary,d.pins,340,d.ground,1,4.01f),Sig(d.secondary,d.pins,316,d.ground,1,4.01f)}:null;}
                case 93: {var d=NativeMission<SparkLevel93Process>(root);return d&&d.source==main&&d.layout==root?new[]{Sig(d.primary,d.pins,356,d.ground,1,4.01f),Sig(d.secondary,d.pins,342,d.ground,1,4.01f)}:null;}
                default:return Array.Empty<CommissionSignal>();
            }
        }
        private static bool CircuitSupplyIdentity(SparkLevelLayout root,SparkPowerSupply main,int level,out CommissionSignal[] signals)
        {
            signals=ControlledSignals(root,main,level);
            if(signals==null)return false;
            var supplies=root.GetComponentsInChildren<SparkPowerSupply>(true).Where(x=>x&&x.isActiveAndEnabled).ToArray();
            if(signals.Length>0)
                return supplies.Length==signals.Length+1&&supplies.Contains(main)&&
                    signals.All(x=>x!=null&&x.device!=main&&x.Valid(root,false)&&supplies.Contains(x.device))&&
                    signals.Select(x=>x.device).Distinct().Count()==signals.Length;
            int expected=level switch {49=>6,50=>11,51=>6,52=>7,53=>8,54=>8,55=>12,56=>12,_=>1};
            return supplies.Length==expected&&supplies.Contains(main)&&supplies.All(x=>x==main||
                (!x.IsOutputActive&&Mathf.Approximately(x.OutputVoltage,0f)));
        }
        private bool TryBindCircuitCommission(SparkNativeWiringPlan plan,out CircuitProcedure q,out string reason)
        {
            q=null;reason="Native commissioning requires exact isolated mission, wiring and source identity.";
            if(mode!=OperatingMode.Auto||!NativeDraft(plan)||!CircuitCommissionMission(plan.LevelNumber)||
                !GetContext(out var m,out var level,out _)||!ContextMatches(out _)||!BoardToolsIdle()||
                level.Definition.SourceCount!=(plan.LevelNumber==39?2:1)||m.IsCompleted||m.IsFailed)return false;
            var binding=level.Layout.SceneBindings;
            var declared=level.Definition.PowerSources[0];
            if(!binding.TryGetComponent(declared.SourceName,out var cmp)||cmp is not SparkPowerSupply source||
                !source.isActiveAndEnabled||!source.ElectricalEnabled||source.IsOutputActive||
                !Mathf.Approximately(declared.NominalVoltage,plan.LevelNumber==40?12f:5f)||
                !Mathf.Approximately(source.OutputVoltage,declared.NominalVoltage)||
                !CircuitSupplyIdentity(level.Layout,source,plan.LevelNumber,out var signals)||
                binding.ResolveLiveTerminal(level.Layout,declared.PositiveTerminalId,out var plus)!=SparkLevelSceneBindings.TerminalResolution.Resolved||
                binding.ResolveLiveTerminal(level.Layout,declared.NegativeTerminalId,out var minus)!=SparkLevelSceneBindings.TerminalResolution.Resolved||
                plus!=source.PositiveTerminal||minus!=source.NegativeTerminal)return false;
            if(plan.LevelNumber==39)
            {
                var rx=level.Definition.PowerSources[1];
                if(signals.Length!=1||!binding.TryGetComponent(rx.SourceName,out var rxComponent)||rxComponent!=signals[0].device||
                    !Mathf.Approximately(rx.NominalVoltage,5f)||
                    binding.ResolveLiveTerminal(level.Layout,rx.PositiveTerminalId,out var rxPlus)!=SparkLevelSceneBindings.TerminalResolution.Resolved||
                    binding.ResolveLiveTerminal(level.Layout,rx.NegativeTerminalId,out var rxMinus)!=SparkLevelSceneBindings.TerminalResolution.Resolved||
                    rxPlus!=signals[0].positive||rxMinus!=signals[0].negative)return false;
            }
            // ContextMatches verifies admission and rejects unrelated wires. Additionally
            // require every contract pair to exist, not merely to be connectable.
            foreach(var w in plan.Wires)
                if(!ValidPair(level,w,out var a,out var b,out _)||
                    (!nativeHarnessPairs.Contains(TerminalPair(a,b))&&!ExactNativeWire(a,b)))return false;
            q=BuildCircuitProcedure(plan.LevelNumber,level.Layout,source,m);
            if(q==null||q.targets!=m.ActiveTargetCount||q.targets!=level.Definition.TargetCount)
            {q=null;reason="Native controller or authored objective count does not match the reviewed procedure.";return false;}
            q.signals=signals;
            if(plan.LevelNumber==39 && (q.jumper==null||!q.jumper.a||!q.jumper.b||
                q.jumper.a==q.jumper.b||activeCircuit.HasConnectionBetween(q.jumper.a,q.jumper.b)||
                nativeHarnessPairs.Contains(TerminalPair(q.jumper.a,q.jumper.b))))
            {q=null;reason="Independent returns must start separate.";return false;}
            if(q.swap!=null)
            {
                if(!SwapCommissionMission(plan.LevelNumber)||q.swapStopped==null||q.swap.normal.SelectMany(x=>new[]{x.a,x.b}).Distinct().Count()!=4)
                {q=null;reason="Native alternate wiring identity changed.";return false;}
                for(int i=0;i<2;i++)
                {
                    var pair=q.swap.normal[i];
                    if(!pair.a||!pair.b||nativeHarnessPairs.Contains(TerminalPair(pair.a,pair.b))||
                        !commissioningCreatedWires.TryGetValue(TerminalPair(pair.a,pair.b),out q.swap.ids[i])||
                        !activeCircuit.TryGetConnection(q.swap.ids[i],out var edge)||edge.Kind!=SparkConnectionKind.Wire||
                        !edge.Connects(pair.a,pair.b)||!ExactNativeWire(pair.a,pair.b))
                    {q=null;reason="Crossed-pair test requires both original AI-created native cables.";return false;}
                }
            }
            else if(FaultCommissionMission(plan.LevelNumber))
            {
                // Only a cable created by this very execution may be withdrawn.
                // Existing player or prefab links are never removed.
                if(!q.faultA||!q.faultB||nativeHarnessPairs.Contains(TerminalPair(q.faultA,q.faultB))||
                    !commissioningCreatedWires.TryGetValue(TerminalPair(q.faultA,q.faultB),out q.faultId)||
                    !activeCircuit.TryGetConnection(q.faultId,out var edge)||edge.Kind!=SparkConnectionKind.Wire||
                    !edge.Connects(q.faultA,q.faultB))
                {q=null;reason="Feedback test requires an AI-created exact cable; existing player wires preserved.";return false;}
            }
            if(plan.LevelNumber is 49 or 50 or 51 or 52 or 53 or 54 or 55 or 56)
                q.auxiliary=level.Layout.GetComponentsInChildren<SparkPowerSupply>(true)
                    .Where(x=>x&&x.isActiveAndEnabled&&x!=source).ToArray();
            reason=null;return true;
        }
        private IEnumerator RunCircuitCommission(SparkNativeWiringPlan plan,CircuitProcedure q,int initialGate=0)
        {
            var m=q.manager;var supply=q.supply;var topology=activeCircuit.TopologyVersion;
            var root=activeRoot.GetComponent<SparkLevelLayout>();
            bool Valid(bool powered)=>!cancelRequested&&!pauseRequested&&mode==OperatingMode.Auto&&q.owner&&q.owner.isActiveAndEnabled&&
                m&&supply&&supply.IsOutputActive==powered&&activeCircuit&&activeCircuit.TopologyVersion==topology&&
                BoardToolsIdle()&&ContextMatches(out _,!powered)&&
                q.auxiliary.All(x=>x&&x.isActiveAndEnabled&&!x.IsOutputActive&&Mathf.Approximately(x.OutputVoltage,0f))&&
                (q.signals.Length==0||root&&Mathf.Approximately(supply.OutputVoltage,5f)&&
                    Mathf.Approximately(supply.CurrentLimit,plan.LevelNumber is 39 or 42 ? .05f : plan.LevelNumber is 43 or 44 or 45 or 46 or 47 ? .5f : plan.LevelNumber>=88 ? .7f : .71f)&&q.signals.All(x=>x.Valid(root,powered)))&&!m.IsFailed&&!supply.IsOverloaded&&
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
            circuitCommissionReadback=()=>q.owner?q.Evidence():"Native controller unavailable.";
            circuitCommissionRelease=q.release;
            if(q.signals.Length>0)circuitCommissionIsolation=()=>{
                // The existing cleanup isolates the main rail first. Then
                // isolate every captured native transmitter even if one fails.
                bool failed=false;
                try { q.stopMotion?.Invoke(); } catch(Exception error){Debug.LogException(error);failed=true;}
                foreach(var signal in q.signals)
                {
                    var device=signal.device;
                    if(!device||!device.IsOutputActive)continue;
                    try
                    {
                        var result=SetNativeCommissionOutput(device,false);
                        failed|=!result.Succeeded||device.IsOutputActive;
                    }
                    catch(Exception error){Debug.LogException(error);failed=true;}
                }
                if(failed)throw new InvalidOperationException("Native transmitter isolation was not confirmed.");
            };
            circuitCommissioning=true;
            activePairSwap=q.swap;
            activeIsolationJumper=q.jumper;
            SetPhase(ExecutionPhase.Running);
            var power=SetNativeCommissionOutput(supply,true);
            if(!power.Succeeded||!supply.IsOutputActive){FinishFailure("Native mission supply refused power: "+power.Message);yield break;}
            if(plan.LevelNumber is 39 or 42 or 43 or 44 or 45 or 46 or 47)
            {
                foreach(var signal in q.signals)
                {
                    if(!signal.Valid(root,false)||!ContextMatches(out _,false))
                    {FinishFailure("Motion signal initial state changed before restoration.");yield break;}
                    var enabled=SetNativeCommissionOutput(signal.device,true);
                    if(!enabled.Succeeded||!signal.device.IsOutputActive||!signal.Valid(root,true))
                    {FinishFailure("Native motion signal output restoration refused.");yield break;}
                }
                if(!Valid(true)){FinishFailure("Native motion source restoration failed safety check.");yield break;}
            }
            for(int stepIndex=0;stepIndex<q.steps.Count;stepIndex++)
            {
                var step=q.steps[stepIndex];
                double budget=q.operationTimeouts.TryGetValue(stepIndex,out double longer)?longer:90d;
                currentAction=step.label;totalSteps++;
                until=Time.realtimeSinceStartupAsDouble+budget;
                while(true)
                {
                    if(!Valid(true)){FinishFailure("Native mission interrupted or safety gate rejected "+step.label);yield break;}
                    // L47 intentionally opens W15. Its controller gates ReadSupply on
                    // valid wiring, so it cannot solve the disconnected sensor to readiness.
                    // Only the exact owned restore step, after native safe stop, may
                    // proceed while dirty; never while the solver is running.
                    bool openSensorRestore=q.owner is SparkLevel47Tension&&
                        q.openSensorRestoreSteps.Contains(stepIndex)&&
                        q.feedbackEdits.TryGetValue(stepIndex,out bool restoreSensor)&&restoreSensor;
                    bool decoderRestore=q.owner is SparkLevel44Encoder decoder&&stepIndex==q.decoderPowerOnStep&&
                        decoder&&decoder.decoderPower&&decoder.decoderPower.IsOpen&&
                        decoder.motorBridge!=null&&decoder.motorBridge.All(x=>x&&!x.IsClosed);
                    if(step.ready()&&m.ElectricalSolver&&!m.ElectricalSolver.IsSolving&&
                        (!m.ElectricalSolver.IsDirty||openSensorRestore||decoderRestore||
                            (q.owner is SparkLevel46Sync&&q.swapEdits.TryGetValue(stepIndex,out bool restoreCrossed)&&restoreCrossed)))break;
                    if(Time.realtimeSinceStartupAsDouble>=until){FinishFailure("Native control not ready: "+step.label+
                        " | ready="+step.ready()+" | solver dirty="+(m.ElectricalSolver&&m.ElectricalSolver.IsDirty)+
                        " | solver busy="+(m.ElectricalSolver&&m.ElectricalSolver.IsSolving)+q.Evidence());yield break;}
                    yield return null;
                }
                if(q.jumperEdits.TryGetValue(stepIndex,out bool removeJumper))
                {
                    if(!EditNativeIsolationJumper(q,removeJumper,topology,out string jumperReason))
                    {FinishFailure("Native return jumper refused: "+jumperReason);yield break;}
                    if(activeCircuit.TopologyVersion!=topology+1)
                    {FinishFailure("Unexpected topology revision during isolation test.");yield break;}
                    topology=activeCircuit.TopologyVersion;
                    if(!Valid(true)){FinishFailure("Isolation jumper failed native post-check.");yield break;}
                }
                else if(q.swapEdits.TryGetValue(stepIndex,out bool restoreSwap))
                {
                    if(!EditNativePairSwap(q,restoreSwap,topology,out string swapReason))
                    {FinishFailure("Native owned pair swap refused: "+swapReason);yield break;}
                    if(activeCircuit.TopologyVersion!=topology+4)
                    {FinishFailure("Unexpected topology revision during native pair swap.");yield break;}
                    topology=activeCircuit.TopologyVersion;
                    if(!Valid(true)){FinishFailure("Pair swap failed native post-check.");yield break;}
                }
                else if(q.feedbackEdits.TryGetValue(stepIndex,out bool restore))
                {
                    // The only permitted topology changes during a powered native
                    // diagnostic are withdrawal and restoration of the exact signal cable.
                    if(!EditCommissionFeedback(q,restore,out string faultReason))
                    {FinishFailure("Native feedback operation rejected: "+faultReason);yield break;}
                    if(activeCircuit.TopologyVersion!=topology+1)
                    {FinishFailure("Unexpected topology revision during feedback operation.");yield break;}
                    topology=activeCircuit.TopologyVersion;
                    if(!Valid(true)){FinishFailure("Feedback change failed native post-check.");yield break;}
                }
                else step.action?.Invoke();
                next=0;until=Time.realtimeSinceStartupAsDouble+budget;
                double retryAt=Time.realtimeSinceStartupAsDouble+.8d;
                while(true)
                {
                    yield return null;
                    if(!Valid(true)){FinishFailure("Native mission interrupted or unsafe during "+step.label+q.Evidence());yield break;}
                    if(NativeGateVerified(step.proof,ref next))break;
                    if(q.guardedRetries.Contains(stepIndex)&&Time.realtimeSinceStartupAsDouble>=retryAt&&
                        step.ready()&&m.ElectricalSolver&&!m.ElectricalSolver.IsDirty&&!m.ElectricalSolver.IsSolving)
                    {step.action.Invoke();retryAt=Time.realtimeSinceStartupAsDouble+.8d;}
                    if(q.unexpectedStops.TryGetValue(stepIndex,out var stopped)&&stopped())
                    {FinishFailure("Unexpected native protective stop during "+step.label+q.Evidence());yield break;}
                    if(Time.realtimeSinceStartupAsDouble>=until){FinishFailure("No native evidence for "+step.label+q.Evidence());yield break;}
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
        private IEnumerator RunSourceRegistration(SparkNativeWiringPlan plan)
        {
            if(!GetContext(out var m,out var level,out _)||!ContextMatches(out _)||!BoardToolsIdle()||
                m.IsCompleted||m.IsFailed)
            {FinishFailure("Native registration context is unavailable.");yield break;}
            var d=NativeMission<SparkLevel48Registration>(level.Layout);
            if(!d||d.layout!=level.Layout||!d.source||!d.CanBeginConstruction||
                d.ConstructionWireCount!=plan.Wires.Count||level.Definition.SourceCount!=1||
                m.ActiveTargetCount!=SparkLevel48Registration.Gates.Length)
            {FinishFailure("Native registration fixture or initial state does not match.");yield break;}
            var declared=level.Definition.PowerSources[0];
            var binding=level.Layout.SceneBindings;
            var supplies=level.Layout.GetComponentsInChildren<SparkPowerSupply>(true);
            if(!binding.TryGetComponent(declared.SourceName,out var source)||source!=d.source||
                !Mathf.Approximately(declared.NominalVoltage,5f)||!Mathf.Approximately(d.source.OutputVoltage,5f)||
                supplies.Length!=6||supplies.Any(x=>!x||x!=d.source&&!Mathf.Approximately(x.OutputVoltage,0f)))
            {FinishFailure("Registration control and signal source identities differ.");yield break;}
            for(int i=0;i<plan.Wires.Count;i++)
                if(!ValidPair(level,plan.Wires[i],out var a,out var b,out _)||
                    (!d.MatchesConstructionWire(i,a,b)&&!d.MatchesConstructionWire(i,b,a)))
                {FinishFailure("Registration wire identity differs from native controller.");yield break;}
            circuitCommissionIsolation=()=>{
                if(!d) return;
                d.IsolateInterruptedConstruction();
                if(supplies.Any(x=>x&&x.IsOutputActive))
                    throw new InvalidOperationException("Registration native bench isolation failed.");
            };
            if(!d.TryObserveConstructionControl(SparkLevel48Registration.ConstructionControl.Isolate,out var available,out var confirmed,out var reason)||
                (!confirmed&&(!available||!d.TryApplyConstructionControl(SparkLevel48Registration.ConstructionControl.Isolate,out reason)))||
                !ContextMatches(out _))
            {FinishFailure("Registration native isolation refused: "+reason);yield break;}
            for(int i=0;i<plan.Wires.Count;i++)
            {
                yield return ExecuteReviewedWire(plan,i);
                if(!IsExecuting)yield break;
            }
            if(!ContextMatches(out _)||!BoardToolsIdle()){FinishFailure("Registration wiring context changed.");yield break;}
            var topology=activeCircuit.TopologyVersion;
            circuitCommissioning=true;
            var controls=SparkLevel48Registration.ConstructionProcedure.Skip(1).ToArray();
            if(controls.Length!=12){FinishFailure("Native registration procedure count changed.");yield break;}
            int GateFor(SparkLevel48Registration.ConstructionControl control)=>control switch
            {
                SparkLevel48Registration.ConstructionControl.Energize=>1,
                SparkLevel48Registration.ConstructionControl.Calibrate=>2,
                SparkLevel48Registration.ConstructionControl.Start30=>3,
                SparkLevel48Registration.ConstructionControl.Select60=>4,
                SparkLevel48Registration.ConstructionControl.TestGlare=>5,
                SparkLevel48Registration.ConstructionControl.ResumeWeb or SparkLevel48Registration.ConstructionControl.StopVerifiedWeb=>6,
                _=>0
            };
            for(int i=0;i<controls.Length;i++)
            {
                var control=controls[i];int gate=GateFor(control);currentAction="Native registration: "+control;totalSteps++;
                bool applied=false,verified=false,confirmedEvaluationRequested=false;float next=0;
                double until=Time.realtimeSinceStartupAsDouble+90;
                while(Time.realtimeSinceStartupAsDouble<until)
                {
                    if(cancelRequested||pauseRequested||mode!=OperatingMode.Auto||!d||!d.isActiveAndEnabled||
                        !activeCircuit||activeCircuit.TopologyVersion!=topology||!BoardToolsIdle()||
                        !ContextMatches(out _,false)||m.IsFailed||d.source.IsOverloaded)
                    {FinishFailure("Registration ownership or safety changed: "+control);yield break;}
                    if(!d.TryObserveConstructionControl(control,out available,out confirmed,out reason))
                    {FinishFailure("Registration "+control+": "+reason);yield break;}
                    if(confirmed&&control==SparkLevel48Registration.ConstructionControl.StopVerifiedWeb)
                    {
                        // Native evaluator can stop queueing after victory; re-evaluate the real stopped machine.
                        m.EvaluateNow();
                        if(!ContextMatches(out _,false)){FinishFailure("Registration changed after stop.");yield break;}
                    }
                    // Native controller has observed its physical result. Refresh the
                    // official readback once (not objective flags or solver state).
                    if(confirmed&&gate>0&&!confirmedEvaluationRequested&&!m.IsCompleted)
                    {
                        confirmedEvaluationRequested=true;m.EvaluateNow();
                    }
                    if(confirmed&&(gate==0||NativeGateVerified(()=>m.SatisfiedTargetCount>=gate&&
                        (gate==6?m.IsCompleted:m.HasCurrentElectricalEvaluation),ref next)))
                    {verified=true;break;}
                    if(!applied&&available&&(control!=SparkLevel48Registration.ConstructionControl.Energize||
                        m.HasCurrentElectricalEvaluation&&!m.SourceShorted&&!m.TargetShorted&&!m.Overloaded))
                    {
                        if(!d.TryApplyConstructionControl(control,out reason))
                        {FinishFailure("Registration native control rejected: "+reason);yield break;}
                        applied=true;
                    }
                    if(control==SparkLevel48Registration.ConstructionControl.Energize&&!applied)
                        NativeGateVerified(()=>m.HasCurrentElectricalEvaluation,ref next);
                    yield return null;
                }
                if(!verified){FinishFailure("Registration native readback timeout: "+control+" | dispatched="+applied+" | "+NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText));yield break;}
                completedSteps++;Note("Native registration verified: "+control,false);
            }
            if(m.IsCompleted&&m.SatisfiedTargetCount==m.ActiveTargetCount)
                FinishSuccess("Native registration sequence, safe stop and all official objectives verified.");
            else FinishFailure("Registration ended without official completion.");
        }
        private void ReleaseCircuitCommission(bool isolate)
        {
            var release=circuitCommissionRelease;var isolation=circuitCommissionIsolation;
            circuitCommissionReadback=null;
            circuitCommissionRelease=null;circuitCommissionIsolation=null;circuitCommissioning=false;
            activePairSwap=null;
            activeIsolationJumper=null;
            try { if(isolate)isolation?.Invoke(); }
            finally { release?.Invoke(); }
        }

        // Level 39 alone admits the authored temporary virtual return jumper.
        // Never remove an existing player's wire, or any original construction pair.
        private bool EditNativeIsolationJumper(CircuitProcedure q,bool remove,int revision,out string reason)
        {
            reason="Native isolation stage or jumper ownership unavailable.";
            var j=q.jumper;
            if(!circuitCommissioning||!activePlan||activePlan.LevelNumber!=39||j==null||
                activeIsolationJumper!=j||j.admitted!=remove||q.owner is not SparkLevel39IsolationGap d||
                !d||!d.transmitterSupply||!d.receiverSupply||d.transmitterSupply!=q.supply||
                j.a!=d.transmitterSupply.NegativeTerminal||j.b!=d.receiverSupply.NegativeTerminal||
                !d.transmitterSupply.IsOutputActive||!d.receiverSupply.IsOutputActive||
                !d.sendContact||!d.sendContact.IsClosed||!d.monitorReadout||d.monitorReadout.text!="LOW"||
                !d.isolationReadout||d.isolationReadout.text!=(remove?"BRIDGED":"ISOLATED")||
                !d.statusText||!d.statusText.text.StartsWith(remove?"Bridge detected while RX still works":"Add a temporary wire",StringComparison.Ordinal)||
                !q.GateProof(remove?5:4)||!ContextMatches(out _,false)||!BoardToolsIdle()||
                activeCircuit.TopologyVersion!=revision||!q.manager.ElectricalSolver||q.manager.ElectricalSolver.IsSolving)return false;
            var port=GetComponent<SparkAINativeSignalWirePort>();
            if(!port||port.IsWiring||port.HasBoardRoute||port.OwnsWithdrawal||
                !port.TryFindPlayerBuilder(out var tool,out reason)||!tool||tool.IsDrawing||tool.Circuit!=activeCircuit)return false;
            if(remove)
            {
                if(!activeCircuit.TryGetConnection(j.id,out var own)||own.Kind!=SparkConnectionKind.Wire||
                    !own.Connects(j.a,j.b)||!ExactNativeWire(j.a,j.b)||
                    !tool.RemoveConnectedWire(j.id)||activeCircuit.HasConnection(j.id)||
                    activeCircuit.HasConnectionBetween(j.a,j.b)||activeCircuit.TopologyVersion!=revision+1)
                {reason="Temporary owned cable withdrawal not verified.";return false;}
                j.admitted=false;
                return true;
            }
            if(activeCircuit.HasConnectionBetween(j.a,j.b)||nativeHarnessPairs.Contains(TerminalPair(j.a,j.b)))
            {reason="Return pair already occupied; player wiring preserved.";return false;}
            j.admitted=true;
            if(!CommitNativeExactAutoWire(j.a,j.b,out reason,true)||
                !activeCircuit.TryGetConnection(port.LastAIConnectionId,out var edge)||
                edge.Kind!=SparkConnectionKind.Wire||!edge.Connects(j.a,j.b)||
                activeCircuit.TopologyVersion!=revision+1)
            {reason=reason??"Temporary cable commit not verified.";return false;}
            j.id=edge.Id;
            return ExactNativeWire(j.a,j.b);
        }

        private bool EditNativePairSwap(CircuitProcedure q,bool restore,int revision,out string reason)
        {
            reason="Native alternate encoder route or ownership unavailable.";
            var swap=q.swap;
            if(!circuitCommissioning||!activePlan||!SwapCommissionMission(activePlan.LevelNumber)||swap==null||
                activePairSwap!=swap||swap.crossed!=restore||!q.owner||q.swapStopped==null||!q.swapStopped()||
                !q.supply||!q.supply.IsOutputActive||
                !ContextMatches(out _,false)||!BoardToolsIdle()||activeCircuit.TopologyVersion!=revision||
                !q.manager.ElectricalSolver||q.manager.ElectricalSolver.IsSolving)return false;
            var port=GetComponent<SparkAINativeSignalWirePort>();
            if(!port||port.IsWiring||port.HasBoardRoute||port.OwnsWithdrawal||
                !port.TryFindPlayerBuilder(out var tool,out reason)||!tool||tool.IsDrawing||tool.Circuit!=activeCircuit)return false;
            var original=swap.Current;
            // Check BOTH exact owned IDs before any mutation.
            for(int i=0;i<2;i++)
                if(!activeCircuit.TryGetConnection(swap.ids[i],out var edge)||edge.Kind!=SparkConnectionKind.Wire||
                    !edge.Connects(original[i].a,original[i].b)||!ExactNativeWire(original[i].a,original[i].b))
                {reason="An exact AI-owned encoder cable is missing.";return false;}
            // Break before make. No frame yield between the native edits.
            for(int i=0;i<2;i++)
                if(!tool.RemoveConnectedWire(swap.ids[i])||activeCircuit.HasConnection(swap.ids[i])||
                    activeCircuit.HasConnectionBetween(original[i].a,original[i].b)||activeCircuit.TopologyVersion!=revision+i+1)
                {reason="Encoder cable withdrawal not verified; bench will isolate.";return false;}
            swap.crossed=!restore;
            var desired=swap.Current;
            for(int i=0;i<2;i++)
            {
                var pair=desired[i];
                if(activeCircuit.HasConnectionBetween(pair.a,pair.b)||
                    !CommitNativeExactAutoWire(pair.a,pair.b,out reason,true)||
                    !activeCircuit.TryGetConnection(port.LastAIConnectionId,out var edge)||
                    edge.Kind!=SparkConnectionKind.Wire||!edge.Connects(pair.a,pair.b)||
                    activeCircuit.TopologyVersion!=revision+i+3)
                {reason=reason??"Encoder cable commit not verified; bench will isolate.";return false;}
                swap.ids[i]=edge.Id;
            }
            return desired.All(x=>ExactNativeWire(x.a,x.b));
        }

        private bool EditCommissionFeedback(CircuitProcedure q,bool restore,out string reason)
        {
            reason="The exact native diagnostic cable or player tool is unavailable.";
            if(!circuitCommissioning||!activePlan||!FaultCommissionMission(activePlan.LevelNumber)||
                !q.owner||!q.supply||!q.supply.IsOutputActive||!ContextMatches(out _,false)||
                !BoardToolsIdle()||!q.faultA||!q.faultB)return false;
            var port=GetComponent<SparkAINativeSignalWirePort>();
            if(!port||port.IsWiring||port.HasBoardRoute||port.OwnsWithdrawal||
                !port.TryFindPlayerBuilder(out var tool,out reason)||!tool||tool.IsDrawing||
                tool.Circuit!=activeCircuit)return false;
            if(restore)
            {
                if(activeCircuit.HasConnectionBetween(q.faultA,q.faultB))return false;
                return CommitNativeExactAutoWire(q.faultA,q.faultB,out reason,true);
            }
            if(!activeCircuit.TryGetConnection(q.faultId,out var edge)||edge.Kind!=SparkConnectionKind.Wire||
                !edge.Connects(q.faultA,q.faultB)||!ExactNativeWire(q.faultA,q.faultB))return false;
            if(!tool.RemoveConnectedWire(q.faultId)||activeCircuit.HasConnection(q.faultId)||
                activeCircuit.HasConnectionBetween(q.faultA,q.faultB))
            {reason="Native cable withdrawal not verified.";return false;}
            return true;
        }

        private static void FeedbackRecovery(CircuitProcedure q,SparkTerminal[] pins,(int a,int b) pair,
            Func<bool> armed,Func<bool> stopped,bool restoreOpenSensor=false)
        {
            q.faultA=pins[pair.a];q.faultB=pins[pair.b];
            q.feedbackEdits[q.steps.Count]=false;
            q.Act("Withdraw only the AI-owned authored feedback cable",null,armed,stopped);
            q.feedbackEdits[q.steps.Count]=true;
            Func<bool> restoreProof=null;
            if(restoreOpenSensor)
            {
                q.openSensorRestoreSteps.Add(q.steps.Count);
                restoreProof=()=>q.manager.ElectricalSolver&&!q.manager.ElectricalSolver.IsDirty&&
                    !q.manager.ElectricalSolver.IsSolving&&q.GateProof(5);
            }
            q.Act("Restore the exact feedback cable after native protective stop",null,stopped,restoreProof);
        }

        private static string NativeCommissionReadback(LevelGamePlayManager m, params Text[] fields)
        {
            string display=string.Join(" | ",fields.Where(x=>x).Select(x=>x.text??""));
            if(!m)return display+" | native manager unavailable";
            return display+" | official "+m.SatisfiedTargetCount+"/"+m.ActiveTargetCount+
                " | current="+m.HasCurrentElectricalEvaluation+" | completed="+m.IsCompleted;
        }

        private static bool ReviewedButton(MonoBehaviour owner,Button button,string name)=>button&&
            button.onClick.GetPersistentEventCount()==1&&button.onClick.GetPersistentTarget(0)==owner&&
            button.onClick.GetPersistentMethodName(0)==name;
        private static bool ReviewedButtons(MonoBehaviour owner,Button[] buttons,string methods)
        {
            var names=methods.Split(' ');
            return buttons!=null&&buttons.Length==names.Length&&
                names.Select((name,i)=>ReviewedButton(owner,buttons[i],name)).All(x=>x);
        }

        // Shared final-campaign procedure. All commands are native method groups
        // and all evidence is native UI, solver readback or official evaluation.
        private static CircuitProcedure BuildPairedSignalMission(SparkLevelLayout root,SparkPowerSupply supply,LevelGamePlayManager m,
            MonoBehaviour owner,SparkTerminal[] pins,string[] endpoints,SparkTerminal ground,SparkPowerSupply backupSource,
            Text status,Text measurements,Text instructions,int pairs,int feedback,int backup,
            Action calibrate,Action commission,Action run,Action repair,Action arm,Action reset,
            (string name,Action action)[] disturbances,
            string calibrationAccepted,string commissionAccepted,string runPrefix,string faultPrefix,string holdText,
            string recoveryAccepted,bool igniteAfterReset=false)
        {
            if(!owner||!status||!measurements||!instructions||!ground||!backupSource||pins?.Length!=pairs*2||
                endpoints?.Length!=pairs*2||pins.Any(x=>!x)||disturbances.Length!=3||
                feedback<0||feedback>=pairs||backup<0||backup>=pairs)return null;
            var actions=new[]{calibrate,commission,run,repair,arm,reset}.Concat(disturbances.Select(x=>x.action)).ToArray();
            var controls=new Dictionary<Action,Button>();
            var buttons=root.GetComponentsInChildren<Button>(true);
            foreach(var action in actions)
            {
                var matches=buttons.Where(b=>ReviewedButton(owner,b,action.Method.Name)).ToArray();
                if(matches.Length!=1)return null;
                controls.Add(action,matches[0]);
            }
            var q=new CircuitProcedure(owner,supply,6,m);
            q.readback=()=>NativeCommissionReadback(m,status,measurements,instructions);
            string cable=$"W{feedback+1:000}";
            bool Message(string prefix)=>instructions.text.StartsWith(prefix,StringComparison.Ordinal);
            bool ReadBackup()=>backupSource.IsOutputActive&&m.ElectricalSolver&&m.ElectricalSolver.LatestSolveResult!=null&&
                m.ElectricalSolver.LatestSolveResult.TryGetVoltage(pins[backup*2+1],ground,out float volts)&&volts is >.6f and <4.4f;
            bool FeedbackLive()=>status.text.Contains($"{pairs}/{pairs} WIRES")&&status.text.Contains(cable+" LIVE")&&ReadBackup();
            bool Armed()=>FeedbackLive()&&Message(endpoints[feedback*2]+" → "+endpoints[feedback*2+1]);
            bool Tripped()=>status.text.Contains($"{pairs-1}/{pairs} WIRES")&&status.text.Contains(cable+" INVALID")&&
                status.text.Contains(holdText)&&ReadBackup();
            bool Ready(Action action)=>controls[action]&&controls[action].interactable;
            bool RunStopped()=>Message("Storm qualification failed.")||Message("Departure aborted.")||
                Message("Departure missed")||Message("Correction aborted.")||Message("Correction missed")||
                Message("Sampling aborted.")||Message("Analysis aborted.")||Message("Archive reserve reached.");
            void Command(string label,Action action,Func<bool> proof,bool feedbackRequired=true)
                =>q.GuardedRetry(label,action,()=>Ready(action)&&(!feedbackRequired||FeedbackLive()),proof);
            void Run(int gate)
            {
                // Native Run rejects while running or ineligible; do not reissue
                // after the current run is observed or if its native result fails.
                q.unexpectedStops[q.steps.Count]=RunStopped;
                Command("Start native qualification run",run,()=>Message(runPrefix)||q.GateProof(gate));
                q.unexpectedStops[q.steps.Count]=RunStopped;
                q.Wait("Verify official qualification "+gate,()=>q.GateProof(gate));
            }
            void Fault((string name,Action action) entry)
            {
                // All five native Inject methods reject active, already repaired,
                // running, recovering or wrong-stage tests. Retry only refusal;
                // the distinctive live fault readback terminates dispatch.
                Command("Inject "+entry.name,entry.action,()=>instructions.text.Contains(faultPrefix));
                Command("Verify measured fault and repair",repair,()=>Message("Repair applied."),false);
            }
            q.Gate(1);
            Command("Calibrate original signal equipment",calibrate,()=>q.GateProof(2)||
                (!string.IsNullOrEmpty(calibrationAccepted)&&Message(calibrationAccepted)));
            q.Gate(2);
            Command("Commission original engineering process",commission,()=>Message(commissionAccepted)||q.GateProof(3));
            q.Gate(3);Run(4);
            foreach(var fault in disturbances)Fault(fault);
            Run(5);
            Command("Arm exact "+cable+" feedback trial",arm,Armed);
            FeedbackRecovery(q,pins,(feedback*2,feedback*2+1),Armed,Tripped);
            Command("Calibrate fresh primary and independent feedback",calibrate,()=>Message(recoveryAccepted));
            Command("Reset native safety latch",reset,()=>Message("Safety reset accepted.")&&!status.text.Contains(holdText));
            if(igniteAfterReset)Command("Reignite and restore stable plasma",commission,()=>Message(commissionAccepted));
            Run(6);
            for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=240d;
            return q;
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
                case 39:
                {
                    var d=NativeMission<SparkLevel39IsolationGap>(root);
                    if(!d||d.layout!=root||d.transmitterSupply!=supply||!d.receiverSupply||
                        !d.sendContact||!d.transmitterLed||!d.statusText||!d.meterText||!d.monitorReadout||!d.isolationReadout||
                        !ReviewedButtons(d,new[]{d.sendButton,d.receiverPowerButton},"ToggleSend ToggleReceiverPower"))return null;
                    var q=Q(d,SparkLevel39IsolationGap.Gates.Length);
                    bool Word(string prefix)=>d.statusText&&d.statusText.text.StartsWith(prefix,StringComparison.Ordinal);
                    q.readback=()=>d.statusText.text+" | "+d.meterText.text;
                    q.jumper=new NativeIsolationJumper(supply.NegativeTerminal,d.receiverSupply.NegativeTerminal);
                    q.Gate(1);
                    q.ButtonGate("Send across isolated optical gap",d.sendButton,d.ToggleSend,2);
                    q.ButtonGate("Release and observe receiver HIGH",d.sendButton,d.ToggleSend,3);
                    q.Button("Send for independent receiver power test",d.sendButton,d.ToggleSend,
                        ()=>d.receiverPowerButton.interactable&&Word("Turn RX POWER off"));
                    q.Button("Disable only RX supply and preserve TX transfer",d.receiverPowerButton,d.ToggleReceiverPower,
                        ()=>!d.receiverSupply.IsOutputActive&&supply.IsOutputActive&&d.transmitterLed.IsOn&&
                            d.monitorReadout.text=="OFF"&&Word("TX is still sending")&&d.receiverPowerButton.interactable);
                    q.ButtonGate("Restore independent RX supply",d.receiverPowerButton,d.ToggleReceiverPower,4);
                    q.jumperEdits[q.steps.Count]=false;
                    q.Act("Add native temporary return jumper",null,()=>Word("Add a temporary wire")&&q.GateProof(4),
                        ()=>Word("Bridge detected while RX still works")&&q.GateProof(5));
                    q.jumperEdits[q.steps.Count]=true;
                    q.Act("Withdraw only the temporary owned return jumper",null,()=>Word("Bridge detected while RX still works")&&q.GateProof(5),
                        ()=>Word("Isolation restored. Turn SEND off")&&d.isolationReadout.text=="ISOLATED"&&d.sendButton.interactable&&q.GateProof(5));
                    q.Button("Verify restored isolated HIGH",d.sendButton,d.ToggleSend,
                        ()=>d.monitorReadout.text=="HIGH"&&Word("Isolation restored and RX HIGH")&&d.sendButton.interactable);
                    q.ButtonGate("Verify restored isolated LOW",d.sendButton,d.ToggleSend,6);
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
                case 42:
                {
                    var d=NativeMission<SparkLevel42SarAdc>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.sensor||!d.comparatorPlus||!d.comparatorMinus||
                        d.bitResistors?.Length!=3||d.bitResistors.Any(x=>!x)||!d.statusText||!d.meterText||
                        !d.sweepText||!d.trialReadout||!d.comparisonReadout||
                        !ReviewedButtons(d,new[]{d.testButton,d.keepButton,d.clearButton,d.submitButton,d.nextButton,d.sweepButton},
                            "TestBit Keep Clear Submit NextSignal RunSweep"))return null;
                    var q=Q(d,SparkLevel42SarAdc.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.sweepText);
                    bool Comparison()=>d.comparisonReadout.text=="ABOVE"||d.comparisonReadout.text=="BELOW";
                    bool TrialReady()=>d.keepButton.interactable&&d.clearButton.interactable&&Comparison();
                    bool Word(string prefix)=>d.statusText.text.StartsWith(prefix,StringComparison.Ordinal);
                    bool IdleFaultInput()=>!d.keepButton.interactable&&!d.clearButton.interactable&&!d.nextButton.interactable&&
                        !d.sweepButton.interactable&&d.trialReadout.text=="100";
                    void ResolveBit(string label,int gate=0)
                    {
                        q.Button("Test "+label,d.testButton,d.TestBit,TrialReady);
                        // The comparator reading is native solved evidence, not a
                        // precomputed answer or a simulation state write.
                        q.Act("Read comparator and decide "+label,()=>{if(d.comparisonReadout.text=="ABOVE")d.Keep();
                            else if(d.comparisonReadout.text=="BELOW")d.Clear();},
                            TrialReady,()=>!d.keepButton.interactable&&!d.clearButton.interactable&&
                                (d.testButton.interactable||d.submitButton.interactable)&&(gate==0||q.GateProof(gate)));
                    }
                    q.Gate(1);
                    ResolveBit("Sensor A B2",2);
                    ResolveBit("Sensor A B1");
                    ResolveBit("Sensor A B0");
                    q.ButtonGate("Submit actual Sensor A conversion",d.submitButton,d.Submit,3);
                    q.Button("Load native Sensor B",d.nextButton,d.NextSignal,()=>d.testButton.interactable&&
                        d.sweepText.text.StartsWith("SENSOR B",StringComparison.Ordinal));
                    ResolveBit("Sensor B B2");
                    ResolveBit("Sensor B B1");
                    ResolveBit("Sensor B B0");
                    q.ButtonGate("Submit actual Sensor B conversion",d.submitButton,d.Submit,4);
                    q.Button("Load 3.2 V native comparator fault test",d.nextButton,d.NextSignal,
                        ()=>IdleFaultInput()&&Word("Undo the two input wires"));
                    q.swap=new NativePairSwap(d.sensor.PositiveTerminal,d.comparatorPlus,d.bitResistors[2].TerminalB,d.comparatorMinus);
                    q.swapStopped=IdleFaultInput;
                    q.swapEdits[q.steps.Count]=false;
                    q.Act("Cross only the owned comparator sense leads",null,()=>IdleFaultInput()&&q.GateProof(4),
                        ()=>d.testButton.interactable&&q.GateProof(4));
                    q.Button("Verify reversed comparator result at native trial 100",d.testButton,d.TestBit,
                        ()=>IdleFaultInput()&&Word("The result is reversed")&&d.comparisonReadout.text=="BELOW");
                    q.swapEdits[q.steps.Count]=true;
                    q.Act("Restore both exact comparator input leads",null,()=>IdleFaultInput()&&Word("The result is reversed"),
                        ()=>d.testButton.interactable&&Word("Test 100")&&q.GateProof(4));
                    q.Button("Verify restored comparator ABOVE at trial 100",d.testButton,d.TestBit,
                        ()=>Word("Test 110")&&d.comparisonReadout.text=="ABOVE");
                    q.ButtonGate("Verify restored comparator BELOW at trial 110",d.testButton,d.TestBit,5);
                    q.ButtonGate("Run native full eight-band ADC sweep",d.sweepButton,d.RunSweep,6);
                    return q;
                }
                case 43:
                {
                    var d=NativeMission<SparkLevel43PositionControl>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.meterText||!d.motor||
                        d.wirePins?.Length!=12||d.bridge?.Length!=4||d.bridge.Any(x=>!x)||
                        !ReviewedButtons(d,new[]{d.jogRight,d.stationA,d.stationB,d.faultTest,d.nudgeLeft,d.nudgeRight},
                            "JogRight GoA GoB TestFault NudgeLeft NudgeRight"))return null;
                    var q=Q(d,SparkLevel43PositionControl.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText);
                    bool Stopped()=>d.bridge.All(x=>x&&!x.IsClosed)&&!d.motor.IsRunning;
                    bool Fault()=>d.statusText.text.StartsWith("SAFE STOP.",StringComparison.Ordinal)&&Stopped();
                    q.Gate(1);
                    q.ButtonGate("Jog right and observe actual position feedback",d.jogRight,d.JogRight,2);
                    q.ButtonGate("Settle at native Station A",d.stationA,d.GoA,3);
                    q.ButtonGate("Settle at native Station B",d.stationB,d.GoB,4);
                    q.swap=new NativePairSwap(d.wirePins[8],d.wirePins[9],d.wirePins[10],d.wirePins[11]);
                    q.swapStopped=Stopped;
                    q.swapEdits[q.steps.Count]=false;
                    q.Act("Cross only owned motor output leads",null,()=>Stopped()&&q.GateProof(4),
                        ()=>d.faultTest.interactable&&q.GateProof(4));
                    q.Button("Observe native reversed motor direction and safe stop",d.faultTest,d.TestFault,Fault);
                    q.swapEdits[q.steps.Count]=true;
                    q.Act("Restore both original motor output leads",null,Fault,
                        ()=>d.stationB.interactable&&q.GateProof(4));
                    q.ButtonGate("Verify repaired drive at Station B",d.stationB,d.GoB,5);
                    q.Button("Nudge left and verify autonomous recovery",d.nudgeLeft,d.NudgeLeft,()=>d.nudgeRight.interactable);
                    q.ButtonGate("Nudge right and verify native recovery",d.nudgeRight,d.NudgeRight,6);
                    return q;
                }
                case 44:
                {
                    var d=NativeMission<SparkLevel44Encoder>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.meterText||!d.motor||!d.decoderPower||
                        d.pins?.Length!=10||d.motorBridge?.Length!=4||d.motorBridge.Any(x=>!x)||!d.stateReadout||!d.countReadout||
                        !ReviewedButtons(d,new[]{d.homeButton,d.cwButton,d.ccwButton,d.aButton,d.bButton,d.faultButton,d.powerButton},
                            "Home JogCW JogCCW GoA GoB TestDirection TogglePower"))return null;
                    var q=Q(d,SparkLevel44Encoder.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText);
                    bool Stopped()=>d.motorBridge.All(x=>x&&!x.IsClosed)&&!d.motor.IsRunning;
                    bool Fault()=>d.stateReadout.text=="DIRECTION FAULT"&&Stopped();
                    bool PowerOff()=>d.decoderPower.IsOpen&&d.stateReadout.text=="POWER OFF"&&Stopped();
                    q.Gate(1);
                    q.ButtonGate("Home to native Z index",d.homeButton,d.Home,2);
                    q.Button("Observe clockwise encoder count",d.cwButton,d.JogCW,()=>d.ccwButton.interactable);
                    q.ButtonGate("Observe counterclockwise encoder count",d.ccwButton,d.JogCCW,3);
                    q.Button("Index to station A",d.aButton,d.GoA,()=>d.bButton.interactable);
                    q.ButtonGate("Index to station B",d.bButton,d.GoB,4);
                    q.swap=new NativePairSwap(d.pins[6],d.pins[7],d.pins[8],d.pins[9]);
                    q.swapStopped=Stopped;
                    q.swapEdits[q.steps.Count]=false;
                    q.Act("Cross only owned A/B encoder inputs",null,()=>Stopped()&&q.GateProof(4),
                        ()=>d.faultButton.interactable&&q.GateProof(4));
                    q.Button("Observe native reverse count and direction fault",d.faultButton,d.TestDirection,Fault);
                    q.swapEdits[q.steps.Count]=true;
                    q.Act("Restore both original decoder inputs",null,Fault,()=>d.homeButton.interactable&&q.GateProof(4));
                    q.ButtonGate("Re-home the repaired encoder",d.homeButton,d.Home,5);
                    q.Button("Move away from home to station B",d.bButton,d.GoB,
                        ()=>Stopped()&&d.powerButton.interactable&&d.countReadout.text=="+52");
                    q.Button("Power off the native decoder",d.powerButton,d.TogglePower,PowerOff);
                    q.decoderPowerOnStep=q.steps.Count;
                    q.Act("Restore native decoder power only after verified power loss",d.TogglePower,
                        ()=>PowerOff()&&d.powerButton.interactable,
                        ()=>d.decoderPower.IsClosed&&d.stateReadout.text=="UNREFERENCED"&&
                            d.homeButton.interactable&&q.GateProof(5));
                    q.Button("Re-home after actual reference loss",d.homeButton,d.Home,()=>d.bButton.interactable&&d.countReadout.text=="0");
                    q.ButtonGate("Verify repeatable station B after power recovery",d.bButton,d.GoB,6);
                    return q;
                }
                case 45:
                {
                    var d=NativeMission<SparkLevel45Governor>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.detailText||d.pins?.Length!=16||
                        !ReviewedButtons(d,new[]{d.openButton,d.closedButton,d.startButton,d.rpm30Button,d.rpm60Button,d.loadButton,d.resetButton},
                            "SelectOpen SelectClosed StartStop Select30 Select60 CycleBrake ResetFault"))return null;
                    var q=Q(d,SparkLevel45Governor.Gates.Length);
                    string Label(Button b)=>b&&b.GetComponentInChildren<Text>()?b.GetComponentInChildren<Text>().text:"";
                    bool Running()=>Label(d.startButton)=="STOP";
                    bool Fault()=>d.detailText.text.StartsWith("FAULT",StringComparison.Ordinal);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText);
                    q.stopMotion=()=>{if(Running())d.StartStop();};
                    q.Gate(1);
                    q.Button("Select native open-loop mode",d.openButton,d.SelectOpen,()=>d.detailText.text.Contains("OPEN READY"));
                    q.ButtonGate("Start motor and verify encoder count",d.startButton,d.StartStop,2);
                    q.ButtonGate("Close speed loop at 30 RPM",d.closedButton,d.SelectClosed,3);
                    q.ButtonGate("Set 60 RPM and verify native dwell",d.rpm60Button,d.Select60,4);
                    q.ButtonGate("Apply native test brake",d.loadButton,d.ApplyTestLoad,5);
                    FeedbackRecovery(q,d.pins,(8,9),()=>Running()&&q.GateProof(5),()=>Fault()&&d.statusText.text.Contains("ENCODER B LOST")&&!d.driveEnable.IsClosed);
                    q.Button("Release test brake",d.loadButton,d.ApplyTestLoad,()=>d.detailText.text.Contains("RELEASED"));
                    q.Button("Reset actual encoder fault",d.resetButton,d.ResetFault,()=>!Fault()&&Label(d.startButton)=="START");
                    q.ButtonGate("Restart closed loop and verify 60 RPM recovery",d.startButton,d.StartStop,6);
                    return q;
                }
                case 46:
                {
                    var d=NativeMission<SparkLevel46Sync>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.detailText||d.pins?.Length!=24||
                        d.master==null||d.follower==null||!d.master.enable||!d.follower.enable||
                        !ReviewedButtons(d,new[]{d.jogButton,d.syncButton,d.rpm30Button,d.rpm60Button,d.loadButton,d.testButton,d.resetButton},
                            "Jog Synchronize Select30 Select60 CycleBrake TestDirection ResetFault"))return null;
                    var q=Q(d,SparkLevel46Sync.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText);
                    bool Stopped()=>!d.master.enable.IsClosed&&!d.follower.enable.IsClosed&&d.master.rpm<=3f&&d.follower.rpm<=3f;
                    bool Fault()=>d.detailText.text.StartsWith("SAFE STOP",StringComparison.Ordinal)&&
                        d.statusText.text.Contains("FOLLOWER ENCODER REVERSED");
                    bool Stable()=>d.detailText.text.StartsWith("SYNCHRONIZED",StringComparison.Ordinal);
                    q.stopMotion=()=>{if(d.detailText.text.StartsWith("SYNCHRON",StringComparison.Ordinal)||
                        d.detailText.text.StartsWith("LOAD RECOVERY",StringComparison.Ordinal))d.Synchronize();};
                    q.Gate(1);
                    q.ButtonGate("Jog both native motors forward",d.jogButton,d.Jog,2);
                    q.Act("Start native synchronized 30 RPM",d.Synchronize,()=>d.syncButton.interactable&&Stopped()&&
                        d.detailText.text.StartsWith("READY",StringComparison.Ordinal),()=>q.GateProof(3));
                    q.ButtonGate("Set native synchronized 60 RPM",d.rpm60Button,d.Select60,4);
                    q.Act("Apply native test load",d.TestLoad,()=>Stable()&&d.loadButton.interactable,()=>q.GateProof(5));
                    q.Button("Stop synchronization before encoder diagnostic",d.syncButton,d.Synchronize,()=>Stopped()&&
                        d.detailText.text.StartsWith("READY",StringComparison.Ordinal));
                    q.Button("Release test brake for direction diagnostic",d.loadButton,d.TestLoad,()=>d.detailText.text.Contains("RELEASED"));
                    q.swap=new NativePairSwap(d.pins[20],d.pins[21],d.pins[22],d.pins[23]);
                    q.swapStopped=Stopped;
                    q.swapEdits[q.steps.Count]=false;
                    q.Act("Cross only the two owned follower encoder leads",null,()=>Stopped()&&q.GateProof(5),
                        ()=>d.testButton.interactable&&q.GateProof(5));
                    q.Button("Run native reverse-direction witness",d.testButton,d.TestDirection,()=>Fault()&&Stopped());
                    q.swapEdits[q.steps.Count]=true;
                    q.Act("Restore both exact native follower encoder leads",null,()=>Fault()&&Stopped(),
                        ()=>d.resetButton.interactable&&q.GateProof(5));
                    q.Button("Reset actual reverse-encoder safety latch",d.resetButton,d.ResetFault,
                        ()=>d.syncButton.interactable&&d.detailText.text.StartsWith("READY",StringComparison.Ordinal));
                    q.ButtonGate("Restart synchronization and prove 60 RPM recovery",d.syncButton,d.Synchronize,6);
                    return q;
                }
                case 47:
                {
                    var d=NativeMission<SparkLevel47Tension>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.detailText||d.pins?.Length!=28||
                        d.feed==null||d.takeup==null||!d.feed.enable||!d.takeup.enable||
                        !ReviewedButtons(d,new[]{d.calibrateButton,d.autoButton,d.startButton,d.stopButton,d.testButton,d.releaseButton,d.resetButton},
                            "Calibrate SelectAuto StartWinding StopWinding TestLoad ReleaseBrake ResetFault"))return null;
                    var q=Q(d,SparkLevel47Tension.Gates.Length);
                    bool Fault()=>d.detailText.text.StartsWith("SAFE STOP",StringComparison.Ordinal);
                    bool Stable()=>d.detailText.text.StartsWith("WINDING / STABLE",StringComparison.Ordinal);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText);
                    q.stopMotion=d.StopWinding;
                    q.Gate(1);
                    q.ButtonGate("Calibrate native centered tension sensor",d.calibrateButton,d.Calibrate,2);
                    q.Button("Select native automatic winding",d.autoButton,d.SelectAuto,()=>d.detailText.text.Contains("READY / AUTO"));
                    q.ButtonGate("Start winding and stabilize tension",d.startButton,d.StartWinding,3);
                    q.Gate(4);
                    q.Act("Apply load only on stable native winding",d.TestLoad,()=>Stable()&&d.testButton.interactable,()=>q.GateProof(5));
                    FeedbackRecovery(q,d.pins,(26,27),()=>d.stopButton.interactable&&q.GateProof(5),
                        ()=>Fault()&&d.statusText.text.Contains("SENSOR SIGNAL LOST")&&!d.feed.enable.IsClosed&&!d.takeup.enable.IsClosed,restoreOpenSensor:true);
                    q.Button("Release native load",d.releaseButton,d.ReleaseBrake,()=>!d.releaseButton.interactable);
                    q.Button("Reset actual sensor-loss latch",d.resetButton,d.ResetFault,()=>!Fault()&&d.startButton.interactable);
                    q.ButtonGate("Restart winding and prove native recovery",d.startButton,d.StartWinding,6);
                    return q;
                }
                case 49:
                {
                    var d=NativeMission<SparkLevel49Shear>(root);if(!d||d.layout!=root||d.source!=supply||!d.statusText)return null;
                    var q=Q(d,SparkLevel49Shear.Gates.Length);
                    string Label(Button b)=>b&&b.GetComponentInChildren<Text>()?b.GetComponentInChildren<Text>().text:"";
                    q.Gate(1);
                    q.Button("Home carriage",d.homeButton,d.HomeCarriage,()=>d.calibrateButton&&d.calibrateButton.interactable);
                    q.ButtonGate("Calibrate registration pitch",d.calibrateButton,d.Calibrate,2);
                    q.Act("Start native AUTO at 30 RPM",d.StartWeb,()=>d.startButton&&d.startButton.interactable&&Label(d.manualButton)=="MODE: AUTO",()=>q.GateProof(3));
                    q.ButtonGate("Change to 60 RPM",d.fastButton,d.Speed60,4);
                    q.ButtonGate("Apply speed disturbance",d.loadButton,d.TestLoad,5);
                    q.Act("Open guard during running cycle",d.ToggleGuard,()=>d.stopButton&&d.stopButton.interactable&&Label(d.guardButton)=="OPEN GUARD",
                        ()=>d.statusText.text.StartsWith("SAFE STOP",StringComparison.Ordinal)&&Label(d.guardButton)=="CLOSE GUARD");
                    q.Act("Restore guard",d.ToggleGuard,()=>Label(d.guardButton)=="CLOSE GUARD",()=>d.resetButton&&d.resetButton.interactable);
                    q.Button("Reset native guard latch",d.resetButton,d.ResetFault,()=>d.homeButton&&d.homeButton.interactable);
                    q.Button("Re-home carriage",d.homeButton,d.HomeCarriage,()=>d.startButton&&d.startButton.interactable);
                    q.ButtonGate("Verify recovered cut",d.startButton,d.StartWeb,6);
                    return q;
                }
                case 50:
                {
                    var d=NativeMission<SparkLevel50Factory>(root);if(!d||d.layout!=root||d.source!=supply||!d.statusText)return null;
                    var q=Q(d,SparkLevel50Factory.Gates.Length);
                    q.Gate(1);
                    q.Button("Home factory line",d.homeButton,d.Home,()=>d.calibrateButton&&d.calibrateButton.interactable);
                    q.ButtonGate("Calibrate mark pitch",d.calibrateButton,d.Calibrate,2);
                    q.ButtonGate("Process three nominal products",d.startButton,d.StartLine,3);
                    q.Button("Select 60 RPM",d.fastButton,d.Speed60,()=>d.mixedButton&&d.mixedButton.interactable);
                    q.ButtonGate("Process mixed batch",d.mixedButton,d.Mixed,4);
                    q.Button("Apply native speed test",d.loadButton,d.TestSpeed,()=>d.loadButton&&!d.loadButton.interactable);
                    q.ButtonGate("Challenge false mark rejection",d.glareButton,d.TestGlare,5);
                    q.Act("Trigger emergency stop",d.ToggleSafety,()=>d.stopButton&&d.stopButton.interactable,
                        ()=>d.statusText.text.StartsWith("SAFE STOP",StringComparison.Ordinal));
                    q.Act("Restore emergency input",d.ToggleSafety,()=>d.statusText.text.StartsWith("SAFE STOP",StringComparison.Ordinal),
                        ()=>d.resetButton&&d.resetButton.interactable);
                    q.Button("Reset native latch",d.resetButton,d.ResetFault,()=>d.homeButton&&d.homeButton.interactable);
                    q.Button("Re-home factory",d.homeButton,d.Home,()=>d.calibrateButton&&d.calibrateButton.interactable);
                    q.Button("Recalibrate pitch",d.calibrateButton,d.Calibrate,()=>d.startButton&&d.startButton.interactable);
                    q.ButtonGate("Deliver four recovered good products",d.startButton,d.StartLine,6);
                    return q;
                }
                case 51:
                {
                    var d=NativeMission<SparkLevel51Maintenance>(root);if(!d||d.layout!=root||d.source!=supply||!d.detailText)return null;
                    var q=Q(d,SparkLevel51Maintenance.Gates.Length);
                    string Label(Button b)=>b&&b.GetComponentInChildren<Text>()?b.GetComponentInChildren<Text>().text:"";
                    q.Gate(1);
                    q.Button("Start healthy rotor",d.startButton,d.StartMachine,()=>d.baselineButton&&d.baselineButton.interactable);
                    q.ButtonGate("Record stable healthy baseline",d.baselineButton,d.Baseline,2);
                    q.Button("Stop for imbalance test",d.stopButton,d.StopMachine,()=>d.imbalanceButton&&d.imbalanceButton.interactable);
                    q.Button("Fit native eccentric test weight",d.imbalanceButton,d.Imbalance,()=>d.startButton&&d.startButton.interactable);
                    q.Button("Collect imbalance signature",d.startButton,d.StartMachine,()=>d.analyzeButton&&d.analyzeButton.interactable&&d.detailText.text.Contains("ROTOR IMBALANCE"));
                    q.Wait("Confirm selected diagnosis",()=>Label(d.answerButton)=="ROTOR IMBALANCE");
                    q.ButtonGate("Confirm measured imbalance diagnosis",d.analyzeButton,d.Analyze,3);
                    q.Button("Stop for bearing test",d.stopButton,d.StopMachine,()=>d.bearingButton&&d.bearingButton.interactable);
                    q.Button("Fit worn test bearing",d.bearingButton,d.Bearing,()=>d.startButton&&d.startButton.interactable);
                    q.Button("Select measured bearing diagnosis",d.answerButton,d.SelectDiagnosis,()=>Label(d.answerButton)=="BEARING WEAR");
                    q.Button("Collect worn bearing signature",d.startButton,d.StartMachine,()=>d.analyzeButton&&d.analyzeButton.interactable&&d.detailText.text.Contains("BEARING WEAR"));
                    q.ButtonGate("Confirm bearing diagnosis",d.analyzeButton,d.Analyze,4);
                    q.Button("Stop for progressive wear test",d.stopButton,d.StopMachine,()=>d.wearButton&&d.wearButton.interactable);
                    q.Button("Load progressive wear",d.wearButton,d.Progressive,()=>d.startButton&&d.startButton.interactable);
                    q.Button("Run until predictive warning",d.startButton,d.StartMachine,()=>d.preventButton&&d.preventButton.interactable);
                    q.ButtonGate("Preventive protective stop",d.preventButton,d.Prevent,5);
                    q.Act("Open stationary service guard",d.Guard,()=>d.guardButton&&d.guardButton.interactable&&Label(d.guardButton)=="OPEN GUARD",
                        ()=>d.weightButton&&d.weightButton.interactable);
                    q.Button("Remove eccentric mass",d.weightButton,d.Balance,()=>d.weightButton&&!d.weightButton.interactable);
                    q.Act("Remove worn bearing",d.Service,()=>d.cartridgeButton&&d.cartridgeButton.interactable&&Label(d.cartridgeButton)=="REMOVE BEARING",
                        ()=>Label(d.cartridgeButton)=="INSTALL BEARING");
                    q.Act("Install healthy bearing",d.Service,()=>d.cartridgeButton&&d.cartridgeButton.interactable&&Label(d.cartridgeButton)=="INSTALL BEARING",
                        ()=>!d.cartridgeButton.interactable);
                    q.Act("Close guard after service",d.Guard,()=>d.guardButton&&d.guardButton.interactable&&Label(d.guardButton)=="CLOSE GUARD",
                        ()=>d.resetButton&&d.resetButton.interactable);
                    q.Button("Reset service latch",d.resetButton,d.ResetFault,()=>d.startButton&&d.startButton.interactable);
                    q.Button("Start repaired rotor",d.startButton,d.StartMachine,()=>d.verifyButton&&d.verifyButton.interactable);
                    q.ButtonGate("Certify repaired healthy baseline",d.verifyButton,d.Verify,6);
                    return q;
                }
                case 52:
                {
                    var d=NativeMission<SparkLevel52Balance>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||d.pins?.Length!=32)return null;
                    var q=Q(d,SparkLevel52Balance.Gates.Length);
                    bool Stopped()=>d.guardButton&&d.guardButton.interactable&&
                        d.statusText.text.StartsWith("SAFE STOP · ENCODER Z LOST");
                    q.Gate(1);
                    q.Button("Start rotor",d.startButton,d.StartMachine,()=>d.baselineButton&&d.baselineButton.interactable);
                    q.ButtonGate("Measure native imbalance baseline",d.baselineButton,d.Baseline,2);
                    q.Button("Apply known trial correction",d.trialButton,d.Trial,()=>d.calculateButton&&d.calculateButton.interactable);
                    q.ButtonGate("Calculate influence",d.calculateButton,d.Calculate,3);
                    q.Button("Select automatic balance",d.modeButton,d.ToggleMode,()=>d.balanceButton&&d.balanceButton.interactable);
                    q.Button("Apply computed correction",d.balanceButton,d.AutoBalance,()=>d.verifyButton&&d.verifyButton.interactable);
                    q.ButtonGate("Verify low vibration",d.verifyButton,d.Verify,4);
                    q.Button("Select 60 RPM",d.fastButton,d.Speed60,()=>d.verifyButton&&d.verifyButton.interactable);
                    q.ButtonGate("Verify high-speed balance",d.verifyButton,d.Verify,5);
                    q.Button("Arm native phase fault",d.phaseButton,d.PhaseTest,()=>d.statusText.text.Contains("remove W19"));
                    FeedbackRecovery(q,d.pins,SparkLevel52Balance.Wires[18],()=>d.statusText.text.Contains("remove W19"),Stopped);
                    q.Button("Reset verified stopped rotor",d.resetButton,d.ResetFault,()=>d.startButton&&d.startButton.interactable);
                    q.Button("Restart repaired rotor",d.startButton,d.StartMachine,()=>d.verifyButton&&d.verifyButton.interactable);
                    q.ButtonGate("Recertify restored encoder feedback",d.verifyButton,d.Verify,6);
                    return q;
                }
                case 53:
                {
                    var d=NativeMission<SparkLevel53Couple>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||d.pins?.Length!=40)return null;
                    var q=Q(d,SparkLevel53Couple.Gates.Length);
                    bool Stopped()=>d.guardButton&&d.guardButton.interactable&&
                        d.statusText.text.StartsWith("SAFE STOP · RIGHT SENSOR FEEDBACK LOST");
                    q.Gate(1);
                    q.Button("Start two-plane rotor",d.startButton,d.StartMachine,()=>d.baselineButton&&d.baselineButton.interactable);
                    q.ButtonGate("Measure two-bearing imbalance",d.baselineButton,d.Baseline,2);
                    q.ButtonGate("Measure trial plane A",d.trialAButton,d.TrialA,3);
                    q.Button("Measure trial plane B",d.trialBButton,d.TrialB,()=>d.solveButton&&d.solveButton.interactable);
                    q.ButtonGate("Solve native influence matrix",d.solveButton,d.Solve,4);
                    q.Button("Select automatic correction",d.modeButton,d.ToggleMode,()=>d.applyButton&&d.applyButton.interactable);
                    q.Button("Apply native two-plane corrections",d.applyButton,d.Apply,()=>d.verifyButton&&d.verifyButton.interactable);
                    q.ButtonGate("Verify both bearings",d.verifyButton,d.Verify,5);
                    q.Button("Select 60 RPM",d.fastButton,d.Speed60,()=>d.verifyButton&&d.verifyButton.interactable);
                    q.Button("Verify at high speed",d.verifyButton,d.Verify,()=>d.phaseButton&&d.phaseButton.interactable);
                    q.Button("Arm native right sensor fault",d.phaseButton,d.PhaseTest,()=>d.statusText.text.Contains("Undo W15 now"));
                    FeedbackRecovery(q,d.pins,SparkLevel53Couple.Wires[14],()=>d.statusText.text.Contains("Undo W15 now"),Stopped);
                    q.Button("Reset verified stopped rotor",d.resetButton,d.ResetFault,()=>d.startButton&&d.startButton.interactable);
                    q.Button("Restart repaired rotor",d.startButton,d.StartMachine,()=>d.verifyButton&&d.verifyButton.interactable);
                    q.ButtonGate("Recertify two-plane balance",d.verifyButton,d.Verify,6);
                    return q;
                }
                case 54:
                {
                    var d=NativeMission<SparkLevel54Critical>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.drive||!d.damperDrive||d.pins?.Length!=36)return null;
                    var q=Q(d,SparkLevel54Critical.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.calibrationText);
                    bool Trip()=>d.statusText.text.StartsWith("SAFE STOP · Y DISPLACEMENT SIGNAL LOST")&&
                        !d.drive.IsClosed&&!d.damperDrive.IsClosed&&d.guardButton&&d.guardButton.interactable;
                    q.Gate(1);
                    q.Button("Zero displacement probes at rest",d.calibrateButton,d.Calibrate,()=>d.startButton&&d.startButton.interactable);
                    q.Button("Start rotor reference",d.startButton,d.StartMachine,()=>d.baselineButton&&d.baselineButton.interactable);
                    q.ButtonGate("Record measured low-speed reference",d.baselineButton,d.Baseline,2);
                    q.operationTimeouts[q.steps.Count]=150d;
                    q.ButtonGate("Measure full native resonance sweep",d.sweepButton,d.Sweep,3);
                    q.Button("Select automatic damping",d.autoButton,d.Auto,()=>d.sweepButton&&d.sweepButton.interactable);
                    q.operationTimeouts[q.steps.Count]=150d;
                    q.Button("Measure damped comparison sweep",d.sweepButton,d.Sweep,()=>d.verifyButton&&d.verifyButton.interactable);
                    q.ButtonGate("Verify resonance attenuation",d.verifyButton,d.Verify,4);
                    q.Button("Cross critical speed",d.crossButton,d.Cross,()=>d.coastButton&&d.coastButton.interactable);
                    q.ButtonGate("Verify guarded coast-down",d.coastButton,d.Coast,5);
                    q.Button("Arm guarded displacement fault",d.phaseButton,d.PhaseTest,()=>d.startButton&&d.startButton.interactable);
                    q.Button("Establish guarded 45 RPM test",d.startButton,d.StartMachine,()=>d.statusText.text.StartsWith("Undo W15 now"));
                    FeedbackRecovery(q,d.pins,SparkLevel54Critical.Wires[14],()=>d.statusText.text.StartsWith("Undo W15 now"),Trip);
                    q.Button("Reset stopped rotor",d.resetButton,d.ResetFault,()=>d.calibrateButton&&d.calibrateButton.interactable);
                    q.Button("Rezero restored probes",d.calibrateButton,d.Calibrate,()=>d.startButton&&d.startButton.interactable);
                    q.Button("Reestablish phase reference",d.startButton,d.StartMachine,()=>d.crossButton&&d.crossButton.interactable);
                    q.unexpectedStops[q.steps.Count]=()=>d.statusText.text.StartsWith("SAFE STOP");
                    q.Wait("Stabilize restored rotor and engaged damping",CircuitProcedure.StableFor(
                        ()=>d.crossButton&&d.crossButton.interactable&&d.drive.IsClosed&&d.damperDrive.IsClosed,3f,.15f));
                    q.unexpectedStops[q.steps.Count]=()=>d.statusText.text.StartsWith("SAFE STOP");
                    q.ButtonGate("Certify final damped crossing",d.crossButton,d.Cross,6);
                    return q;
                }
                case 55:
                {
                    var d=NativeMission<SparkLevel55Float>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.detailText||!d.drive||!d.leftDrive||!d.rightDrive||d.pins?.Length!=48)return null;
                    var q=Q(d,SparkLevel55Float.Gates.Length);
                    bool Trip()=>d.statusText.text.StartsWith("SAFE STOP · RIGHT X FEEDBACK LOST · W13")&&
                        !d.drive.IsClosed&&!d.leftDrive.IsClosed&&!d.rightDrive.IsClosed&&
                        d.detailText.text.Contains("TOUCHDOWN")&&d.guardButton&&d.guardButton.interactable;
                    q.Gate(1);
                    q.Button("Calibrate touchdown sensors",d.calibrateButton,d.Calibrate,()=>d.enableButton&&d.enableButton.interactable);
                    q.Button("Enable magnetic bearing controls",d.enableButton,d.EnableMagnets,()=>d.liftButton&&d.liftButton.interactable);
                    q.ButtonGate("Lift and center shaft",d.liftButton,d.Lift,2);
                    q.ButtonGate("Verify contact-free speed reference",d.startButton,d.StartMotor,3);
                    q.Button("Measure left radial disturbance",d.leftButton,d.LeftTest,()=>d.rightButton&&d.rightButton.interactable&&
                        d.statusText.text.StartsWith("Test LEFT and RIGHT"));
                    q.Button("Measure right radial disturbance",d.rightButton,d.RightTest,()=>d.recoveryButton&&d.recoveryButton.interactable);
                    q.ButtonGate("Verify both measured recoveries",d.recoveryButton,d.VerifyRecovery,4);
                    q.ButtonGate("Verify contact-free high speed and return",d.highButton,d.HighTest,5);
                    q.Button("Arm right position feedback fault",d.phaseButton,d.FaultTest,()=>d.statusText.text.StartsWith("Undo W13 now"));
                    FeedbackRecovery(q,d.pins,SparkLevel55Float.Wires[12],()=>d.statusText.text.StartsWith("Undo W13 now"),Trip);
                    q.Button("Reset verified touchdown",d.resetButton,d.ResetFault,()=>d.calibrateButton&&d.calibrateButton.interactable);
                    q.Button("Calibrate restored sensors",d.calibrateButton,d.Calibrate,()=>d.enableButton&&d.enableButton.interactable);
                    q.Button("Enable restored bearing controls",d.enableButton,d.EnableMagnets,()=>d.reliftButton&&d.reliftButton.interactable);
                    q.Button("Relift shaft",d.reliftButton,d.Relift,()=>d.startButton&&d.startButton.interactable);
                    q.Button("Record fresh speed reference",d.startButton,d.StartMotor,()=>d.finalButton&&d.finalButton.interactable);
                    q.ButtonGate("Certify recovered magnetic bearings",d.finalButton,d.FinalCertification,6);
                    return q;
                }
                case 56:
                {
                    var d=NativeMission<SparkLevel56Harvest>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.meterText||!d.drive||!d.protection||!d.brakeDrive||d.pins?.Length!=48)return null;
                    var q=Q(d,SparkLevel56Harvest.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.calibrationText);
                    bool Trip()=>d.statusText.text.StartsWith("SAFE STOP · CAPACITOR VOLTAGE FEEDBACK LOST · W16")&&
                        !d.drive.IsClosed&&!d.protection.IsClosed&&d.meterText.text.StartsWith($"{0f:F1} RPM");
                    q.Gate(1);
                    q.Button("Calibrate energy sensors",d.calibrateButton,d.Calibrate,()=>d.startButton&&d.startButton.interactable);
                    q.ButtonGate("Build measured kinetic reference",d.startButton,d.StartMotor,2);
                    q.ButtonGate("Measure first energy recovery",d.recoveryButton,d.BeginRecovery,3);
                    q.Button("Discharge bank for comparable test",d.optimizeButton,d.Optimize,()=>d.startButton&&d.startButton.interactable);
                    q.Button("Select native low recovery current",d.lowButton,d.Low);
                    q.Button("Establish comparable supply baseline",d.startButton,d.StartMotor,()=>d.recoveryButton&&d.recoveryButton.interactable);
                    q.Button("Measure optimized energy recovery",d.recoveryButton,d.BeginRecovery,()=>d.verifyButton&&d.verifyButton.interactable);
                    q.ButtonGate("Verify conservation and efficiency",d.verifyButton,d.Verify,4);
                    q.ButtonGate("Verify stored energy reuse",d.reuseTestButton,d.ReuseTest,5);
                    q.Button("Arm capacitor sensing fault",d.phaseButton,d.FaultTest,()=>d.statusText.text.StartsWith("Undo W16 now"));
                    FeedbackRecovery(q,d.pins,SparkLevel56Harvest.Wires[15],()=>d.statusText.text.StartsWith("Undo W16 now"),Trip);
                    q.Button("Reset stopped energy fixture",d.resetButton,d.ResetFault,()=>d.calibrateButton&&d.calibrateButton.interactable);
                    q.Button("Recalibrate energy sensing",d.calibrateButton,d.Calibrate,()=>d.startButton&&d.startButton.interactable);
                    q.unexpectedStops[q.steps.Count]=()=>d.statusText.text.StartsWith("SAFE STOP");
                    q.Wait("Verify recovered flywheel at rest with all drive contacts open",CircuitProcedure.StableFor(
                        ()=>d.startButton&&d.startButton.interactable&&!d.drive.IsClosed&&!d.protection.IsClosed&&!d.brakeDrive.IsClosed,1f,.10f));
                    q.unexpectedStops[q.steps.Count]=()=>d.statusText.text.StartsWith("SAFE STOP");
                    q.Button("Rebuild kinetic reference",d.startButton,d.StartMotor,()=>d.finalButton&&d.finalButton.interactable);
                    q.unexpectedStops[q.steps.Count]=()=>d.statusText.text.StartsWith("SAFE STOP");
                    q.ButtonGate("Certify recovered energy path",d.finalButton,d.FinalCertification,6);
                    return q;
                }
                case 57:
                {
                    var d=NativeMission<SparkLevel57Grid>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.poleA||!d.poleB||!d.poleC||!d.isolation||d.pins?.Length!=54)return null;
                    var q=Q(d,SparkLevel57Grid.Gates.Length);
                    bool Tied()=>d.poleA.IsClosed&&d.poleB.IsClosed&&d.poleC.IsClosed;
                    bool Window()=>d.statusText.text=="Synchronization window held. Select CLOSE CONTACTOR.";
                    bool Trip()=>d.statusText.text.StartsWith("PROTECTION · GRID VOLTAGE FEEDBACK LOST · W24")&&
                        !d.poleA.IsClosed&&!d.poleB.IsClosed&&!d.poleC.IsClosed&&!d.isolation.IsClosed;
                    q.Gate(1);
                    q.Button("Calibrate grid sensing",d.calibrateButton,d.Calibrate,()=>d.startButton&&d.startButton.interactable);
                    q.ButtonGate("Establish grid A reference",d.startButton,d.StartGrid,2);
                    q.Button("Enable inverter B",d.enableButton,d.EnableB,()=>d.syncButton&&d.syncButton.interactable);
                    q.Button("Synchronize both sources",d.syncButton,d.AutoSync,Window);
                    q.Act("Close within measured phase window",d.Close,Window,()=>q.GateProof(3)&&Tied());
                    q.Button("Select automatic load sharing",d.autoButton,d.AutoShare);
                    q.ButtonGate("Verify load step",d.stepButton,d.LoadStep,4);
                    q.Button("Form intentional island",d.islandButton,d.Island,()=>d.restoreButton&&d.restoreButton.interactable);
                    q.Button("Restore upstream reference with tie open",d.restoreButton,d.Restore,()=>d.syncButton&&d.syncButton.interactable);
                    q.ButtonGate("Resynchronize restored reference",d.syncButton,d.AutoSync,5);
                    q.Act("Reclose synchronized sources",d.Close,Window,Tied);
                    q.Button("Arm native grid feedback loss",d.faultButton,d.FaultTest,()=>d.statusText.text.StartsWith("Undo W24 now"));
                    FeedbackRecovery(q,d.pins,SparkLevel57Grid.Wires[23],()=>d.statusText.text.StartsWith("Undo W24 now"),Trip);
                    q.Button("Reset isolated grid fault",d.resetButton,d.ResetFault,()=>d.calibrateButton&&d.calibrateButton.interactable);
                    q.Button("Recalibrate after feedback restoration",d.calibrateButton,d.Calibrate,()=>d.startButton&&d.startButton.interactable);
                    q.Button("Reestablish source A",d.startButton,d.StartGrid,()=>d.enableButton&&d.enableButton.interactable);
                    q.Button("Reenable source B",d.enableButton,d.EnableB,()=>d.syncButton&&d.syncButton.interactable);
                    q.Button("Acquire recovery synchronization window",d.syncButton,d.AutoSync,Window);
                    q.Act("Reclose recovered tie",d.Close,Window,Tied);
                    q.Button("Confirm automatic sharing",d.autoButton,d.AutoShare);
                    q.ButtonGate("Certify recovered grid",d.finalButton,d.Final,6);
                    return q;
                }
                case 58:
                {
                    var d=NativeMission<SparkLevel58Protection>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.detailText||d.pins?.Length!=60)return null;
                    var q=Q(d,SparkLevel58Protection.Gates.Length);
                    string Label(Button b)=>b&&b.GetComponentInChildren<Text>()?b.GetComponentInChildren<Text>().text:"";
                    bool Tripped()=>d.statusText.text.StartsWith("CTB SIGNAL LOST · W16")&&d.detailText.text.Contains("Q2 Tripped");
                    q.Gate(1);
                    q.Button("Calibrate CT channels",d.calibrateButton,d.Calibrate);
                    q.Button("Select coordinated pickup",d.pickupButton,d.Pickup,()=>Label(d.pickupButton)==$"PICKUP {.34f:F2} A");
                    q.Button("Select standard inverse",d.curveButton,d.Curve,()=>Label(d.curveButton)=="STANDARD INVERSE");
                    q.Button("Select feeder delay",d.tmsButton,d.Tms,()=>Label(d.tmsButton)==$"TMS {.075f:F3}");
                    q.Button("Select selective high-set",d.highButton,d.High,()=>Label(d.highButton)==$"HIGH-SET {1.55f:F2} A");
                    q.Button("Verify relay discrimination",d.verifyButton,d.Verify,()=>d.armButton&&d.armButton.interactable);
                    q.Button("Arm verified protection",d.armButton,d.Arm,()=>d.closeButton&&d.closeButton.interactable);
                    q.ButtonGate("Close healthy breaker network",d.closeButton,d.Close,2);
                    q.ButtonGate("Apply native overload test",d.overloadButton,d.Overload,3);
                    q.Button("Clear verified overload",d.clearButton,d.Clear,()=>d.resetButton&&d.resetButton.interactable);
                    q.Button("Reset overload latch",d.resetButton,d.Reset,()=>d.closeButton&&d.closeButton.interactable);
                    q.Button("Restore breaker network",d.closeButton,d.Close,()=>d.shortButton&&d.shortButton.interactable);
                    q.ButtonGate("Apply native selective fault",d.shortButton,d.Short,4);
                    q.Button("Clear verified fault",d.clearButton,d.Clear,()=>d.resetButton&&d.resetButton.interactable);
                    q.Button("Reset fault latch",d.resetButton,d.Reset,()=>d.closeButton&&d.closeButton.interactable);
                    q.Button("Restore healthy feeders",d.closeButton,d.Close,()=>d.backupButton&&d.backupButton.interactable);
                    q.ButtonGate("Verify breaker failure backup",d.backupButton,d.Backup,5);
                    q.Button("Clear backup test",d.clearButton,d.Clear,()=>d.repairButton&&d.repairButton.interactable);
                    q.Button("Repair isolated breaker",d.repairButton,d.Repair,()=>d.resetButton&&d.resetButton.interactable);
                    q.Button("Reset repaired breaker",d.resetButton,d.Reset,()=>d.closeButton&&d.closeButton.interactable);
                    q.Button("Restore healthy relays",d.closeButton,d.Close,()=>d.sensorButton&&d.sensorButton.interactable);
                    q.Button("Arm native CTB signal-loss test",d.sensorButton,d.Sensor,()=>d.statusText.text.Contains("Disconnect W16"));
                    FeedbackRecovery(q,d.pins,SparkLevel58Protection.Wires[15],()=>d.statusText.text.Contains("Disconnect W16"),Tripped);
                    q.Button("Reset sensor latch",d.resetButton,d.Reset,()=>d.calibrateButton&&d.calibrateButton.interactable);
                    q.Button("Recalibrate CTs",d.calibrateButton,d.Calibrate);
                    q.Button("Verify relay settings after repair",d.verifyButton,d.Verify,()=>d.armButton&&d.armButton.interactable);
                    q.Button("Rearm protection",d.armButton,d.Arm,()=>d.closeButton&&d.closeButton.interactable);
                    q.Button("Close recovered network",d.closeButton,d.Close,()=>d.shortButton&&d.shortButton.interactable);
                    q.Button("Repeat selective short test",d.shortButton,d.Short,()=>d.clearButton&&d.clearButton.interactable);
                    q.Button("Clear repeated fault",d.clearButton,d.Clear,()=>d.resetButton&&d.resetButton.interactable);
                    q.Button("Reset after repeat",d.resetButton,d.Reset,()=>d.closeButton&&d.closeButton.interactable);
                    q.Button("Reclose after successful repeat",d.closeButton,d.Close,()=>d.finalButton&&d.finalButton.interactable);
                    q.ButtonGate("Certify native protection recovery",d.finalButton,d.Final,6);
                    return q;
                }
                case 59:
                {
                    var d=NativeMission<SparkLevel59BlackStart>(root);if(!d||d.layout!=root||d.source!=supply||!d.statusText)return null;
                    var q=Q(d,SparkLevel59BlackStart.Gates.Length);
                    q.Gate(1);
                    q.Button("Enable BMS",d.bmsButton,d.Bms,()=>d.isolationButton&&d.isolationButton.interactable);
                    q.Button("Verify isolated utility",d.isolationButton,d.Isolation,()=>d.prechargeButton&&d.prechargeButton.interactable);
                    q.Button("Precharge native DC link",d.prechargeButton,d.Precharge,()=>d.inverterButton&&d.inverterButton.interactable);
                    q.ButtonGate("Form independent bus",d.inverterButton,d.Inverter,2);
                    q.Button("Restore lighting",d.lightButton,d.Light,()=>d.controlButton&&d.controlButton.interactable);
                    q.Button("Restore controls",d.controlButton,d.Control,()=>d.coolingButton&&d.coolingButton.interactable);
                    q.ButtonGate("Restore essential cooling",d.coolingButton,d.Cooling,3);
                    void Generator(bool first)
                    {
                        q.Button("Start backup generator",d.startButton,d.StartGenerator,()=>d.syncButton&&d.syncButton.interactable);
                        q.Button("Acquire synchronism",d.syncButton,d.Sync,()=>d.statusText.text=="SYNC WINDOW HELD · close QGEN.");
                        q.Act("Close generator in native sync window",d.Close,()=>d.closeButton&&d.closeButton.interactable&&d.statusText.text=="SYNC WINDOW HELD · close QGEN.",
                            ()=>d.motorButton&&d.motorButton.interactable);
                        if(first)q.Gate(4);
                        q.Button("Restore motor feeder",d.motorButton,d.Motor,()=>d.auxButton&&d.auxButton.interactable);
                        q.Button("Restore auxiliary feeder",d.auxButton,d.Aux,()=>first?q.GateProof(5):d.finalButton&&d.finalButton.interactable);
                    }
                    Generator(true);
                    q.Button("Challenge generator failure",d.failureButton,d.Failure,()=>d.repairButton&&d.repairButton.interactable);
                    q.Button("Repair stopped backup generator",d.repairButton,d.Repair,()=>d.resetButton&&d.resetButton.interactable);
                    q.Button("Reset generator latch",d.resetButton,d.Reset,()=>d.startButton&&d.startButton.interactable);
                    Generator(false);
                    q.ButtonGate("Certify full restoration",d.finalButton,d.Final,6);
                    return q;
                }
                case 60:
                {
                    var d=NativeMission<SparkLevel60Resilience>(root);if(!d||d.layout!=root||d.source!=supply)return null;
                    var q=Q(d,SparkLevel60Resilience.Gates.Length);
                    q.Gate(1);
                    q.Button("Calibrate source channels",d.calibrateButton,d.Calibrate,()=>d.calibrateButton&&!d.calibrateButton.interactable);
                    q.Button("Set battery reserve",d.reserveButton,d.Reserve);
                    q.Button("Set generator start threshold",d.thresholdButton,d.Threshold);
                    q.Button("Set native shedding priority",d.policyButton,d.Policy,()=>d.autoButton&&d.autoButton.interactable);
                    q.ButtonGate("Enable predictive dispatch",d.autoButton,d.Auto,2);
                    q.ButtonGate("Apply cloud cover",d.cloudButton,d.Cloud,3);
                    q.ButtonGate("Apply utility outage",d.outageButton,d.Outage,4);
                    q.Button("Apply motor surge after generator synchronization",d.surgeButton,d.Surge,()=>d.failureButton&&d.failureButton.interactable);
                    q.ButtonGate("Apply generator loss and verify essential continuity",d.failureButton,d.Failure,5);
                    q.Button("Repair stopped generator",d.repairButton,d.Repair,()=>d.resetButton&&d.resetButton.interactable);
                    q.Button("Reset and re-synchronize backup",d.resetButton,d.Reset,()=>d.gridButton&&d.gridButton.interactable);
                    q.Button("Restore utility in sync window",d.gridButton,d.Grid,()=>d.motorButton&&d.motorButton.interactable);
                    q.Button("Restore motor load",d.motorButton,d.Motor,()=>d.auxButton&&d.auxButton.interactable);
                    q.Button("Restore auxiliary load",d.auxButton,d.Aux,()=>d.finalButton&&d.finalButton.interactable);
                    q.ButtonGate("Certify uninterrupted essential service",d.finalButton,d.Final,6);
                    return q;
                }
                case 61:
                {
                    var d=NativeMission<SparkLevel61PowerQuality>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.gainButton||!d.capButton||d.contacts?.Length!=12||d.pins?.Length!=78)return null;
                    var q=Q(d,SparkLevel61PowerQuality.Gates.Length);
                    string Label(Button b)=>b.GetComponentInChildren<Text>().text;
                    bool Trip()=>d.statusText.text.StartsWith("FILTER CT SIGNAL LOST · W50")&&
                        d.contacts.Skip(3).Take(3).All(c=>c&&!c.IsClosed);
                    q.Gate(1);
                    q.Button("Enable original main path",d.mainButton,d.Main);
                    q.Button("Calibrate voltage and current",d.calibrateButton,d.Calibrate);
                    q.Button("Enable nonlinear load",d.loadButton,d.Load);
                    q.Button("Acquire native PLL",d.pllButton,d.Pll,()=>d.baselineButton&&d.baselineButton.interactable);
                    q.ButtonGate("Record harmonic baseline",d.baselineButton,d.Baseline,2);
                    q.Button("Enable active filter",d.filterButton,d.Filter,()=>d.gainButton.interactable);
                    q.Button("Increase filter gain",d.gainButton,d.GainSelect,()=>Label(d.gainButton)==$"GAIN {.82f:P0}");
                    q.Button("Select high cancellation gain",d.gainButton,d.GainSelect,()=>Label(d.gainButton)==$"GAIN {.97f:P0}");
                    q.Gate(3);
                    q.Button("Enable first capacitor stage",d.capButton,d.Cap,()=>Label(d.capButton)=="CAP STAGES 1");
                    q.ButtonGate("Enable second capacitor stage for corrected PF",d.capButton,d.Cap,4);
                    q.ButtonGate("Apply industrial load increase",d.stepButton,d.LoadStep,5);
                    q.Button("Arm native CT feedback test",d.faultButton,d.Fault,()=>d.statusText.text.StartsWith("Disconnect W50"));
                    FeedbackRecovery(q,d.pins,SparkLevel61PowerQuality.Wires[49],()=>d.statusText.text.StartsWith("Disconnect W50"),Trip);
                    q.Button("Reset isolated filter",d.resetButton,d.Reset,()=>d.calibrateButton&&d.calibrateButton.interactable);
                    q.Button("Recalibrate recovered CT",d.calibrateButton,d.Calibrate,()=>d.pllButton&&d.pllButton.interactable);
                    q.Button("Reacquire PLL",d.pllButton,d.Pll,()=>d.filterButton&&d.filterButton.interactable);
                    q.Button("Reenable native filter",d.filterButton,d.Filter,()=>d.finalButton&&d.finalButton.interactable);
                    q.ButtonGate("Certify recovered power quality",d.finalButton,d.Final,6);
                    return q;
                }
                case 62:
                {
                    var d=NativeMission<SparkLevel62VoltageRestoration>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.calibrationText||(d.contacts==null||d.contacts.Length<9)||d.pins?.Length!=84)return null;
                    var q=Q(d,SparkLevel62VoltageRestoration.Gates.Length);
                    bool Trip()=>d.statusText.text.StartsWith("INJECTION FEEDBACK LOST · W54")&&d.calibrationText.text.Contains("BYPASS")&&
                        d.contacts.Skip(3).Take(3).All(c=>c&&!c.IsClosed);
                    q.Gate(1);
                    q.Button("Supply bypass bus",d.mainButton,d.Main);
                    q.Button("Calibrate voltage sensors",d.calibrateButton,d.Calibrate);
                    q.Button("Check storage reserve",d.storeButton,d.Store);
                    q.Button("Precharge DC link",d.prechargeButton,d.Precharge);
                    q.Button("Acquire phase reference",d.pllButton,d.Pll,()=>d.enableButton&&d.enableButton.interactable);
                    q.ButtonGate("Enable DVR and verify steady output",d.enableButton,d.Enable,2);
                    q.ButtonGate("Verify deep sag recovery",d.sagButton,d.Sag,3);
                    q.Button("Verify swell ride-through",d.swellButton,d.Swell,()=>d.unbalanceButton&&d.unbalanceButton.interactable);
                    q.ButtonGate("Verify balanced output",d.unbalanceButton,d.UnbalanceTest,4);
                    q.ButtonGate("Verify heavy motor transient",d.motorButton,d.Motor,5);
                    q.Button("Arm injection feedback test",d.faultButton,d.Fault,()=>d.statusText.text.StartsWith("Disconnect W54"));
                    FeedbackRecovery(q,d.pins,SparkLevel62VoltageRestoration.Wires[53],()=>d.statusText.text.StartsWith("Disconnect W54"),Trip);
                    q.Button("Reset DVR in bypass",d.resetButton,d.Reset,()=>d.calibrateButton&&d.calibrateButton.interactable);
                    q.Button("Recalibrate injection sensing",d.calibrateButton,d.Calibrate,()=>d.pllButton&&d.pllButton.interactable);
                    q.Button("Reacquire PLL",d.pllButton,d.Pll,()=>d.enableButton&&d.enableButton.interactable);
                    q.Button("Enable recovered DVR",d.enableButton,d.Enable,()=>d.sagButton&&d.sagButton.interactable);
                    q.Button("Repeat deep sag",d.sagButton,d.Sag,()=>d.finalButton&&d.finalButton.interactable);
                    q.ButtonGate("Certify recovered DVR",d.finalButton,d.Final,6);
                    return q;
                }
                case 63:
                {
                    var d=NativeMission<SparkLevel63Frequency>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||(d.contacts==null||d.contacts.Length<9)||d.pins?.Length!=90)return null;
                    var q=Q(d,SparkLevel63Frequency.Gates.Length);
                    bool Trip()=>d.statusText.text.StartsWith("ENCODER FEEDBACK LOST · W58")&&
                        d.contacts.Skip(6).Take(3).All(c=>c&&!c.IsClosed);
                    q.Gate(1);
                    q.Button("Enable native grid",d.mainButton,d.Main);
                    q.Button("Calibrate rotor and grid sensing",d.calibrateButton,d.Calibrate);
                    q.Button("Charge rotor reserve",d.chargeButton,d.Charge);
                    q.Button("Enable virtual inertia",d.inertiaButton,d.Inertia);
                    q.Button("Enable droop",d.droopButton,d.Droop);
                    q.ButtonGate("Enable damping and verify reserve",d.dampingButton,d.Damping,2);
                    q.ButtonGate("Verify generator outage response",d.tripButton,d.Trip,3);
                    q.ButtonGate("Verify motor load step",d.motorButton,d.Motor,4);
                    q.ButtonGate("Verify renewable loss response",d.solarButton,d.Solar,5);
                    q.Button("Arm encoder feedback fault",d.faultButton,d.Fault,()=>d.statusText.text.StartsWith("Disconnect W58"));
                    FeedbackRecovery(q,d.pins,SparkLevel63Frequency.Wires[57],()=>d.statusText.text.StartsWith("Disconnect W58"),Trip);
                    q.Button("Reset isolated reserve",d.resetButton,d.Reset,()=>d.calibrateButton&&d.calibrateButton.interactable);
                    q.Button("Recalibrate rotor",d.calibrateButton,d.Calibrate,()=>d.chargeButton&&d.chargeButton.interactable);
                    q.Button("Recharge reserve",d.chargeButton,d.Charge,()=>d.tripButton&&d.tripButton.interactable);
                    q.Button("Repeat native generator outage",d.tripButton,d.Trip,()=>d.finalButton&&d.finalButton.interactable);
                    q.ButtonGate("Certify frequency recovery",d.finalButton,d.Final,6);
                    return q;
                }
                case 64:
                {
                    var d=NativeMission<SparkLevel64Synchronism>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.calibrationText||(d.contacts==null||d.contacts.Length<21)||d.pins?.Length!=96)return null;
                    var q=Q(d,SparkLevel64Synchronism.Gates.Length);
                    bool Window()=>d.statusText.text=="SYNC WINDOW HELD · close sources.";
                    bool Trip()=>d.statusText.text.StartsWith("PMU B ANGLE SIGNAL LOST · W62")&&
                        d.calibrationText.text.Contains("FA OPEN")&&d.calibrationText.text.Contains("FB OPEN")&&
                        d.contacts.Skip(3).Take(3).All(c=>c&&!c.IsClosed);
                    q.Gate(1);
                    q.Button("Calibrate PMU",d.calibrateButton,d.Calibrate);
                    q.Button("Start both generators",d.startButton,d.StartMachines,()=>d.syncButton&&d.syncButton.interactable);
                    q.Button("Acquire synchronism",d.syncButton,d.Sync,Window);
                    q.Act("Close both sources in measured window",d.Close,Window,()=>q.GateProof(2));
                    q.Wait("Check original fastest relay setting",()=>d.timingButton&&d.timingButton.GetComponentInChildren<Text>().text=="RELAY 140 ms");
                    q.ButtonGate("Verify primary feeder fault clearance",d.faultButton,d.Fault,3);
                    q.Button("Enable power system stabilizer",d.pssButton,d.Pss,()=>d.stepButton&&d.stepButton.interactable);
                    q.ButtonGate("Verify oscillation damping",d.stepButton,d.Step,4);
                    q.Button("Restore feeder A",d.restoreButton,d.Restore,()=>d.backupButton&&d.backupButton.interactable);
                    q.ButtonGate("Verify breaker failure backup",d.backupButton,d.Backup,5);
                    q.Button("Service failed breaker",d.serviceButton,d.Service,()=>d.restoreButton&&d.restoreButton.interactable);
                    q.Button("Restore serviced feeder",d.restoreButton,d.Restore,()=>d.sensorButton&&d.sensorButton.interactable);
                    q.Button("Arm PMU feedback test",d.sensorButton,d.Sensor,()=>d.statusText.text.StartsWith("Disconnect W62"));
                    FeedbackRecovery(q,d.pins,SparkLevel64Synchronism.Wires[61],()=>d.statusText.text.StartsWith("Disconnect W62"),Trip);
                    q.Button("Reset PMU lockout",d.resetButton,d.Reset,()=>d.calibrateButton&&d.calibrateButton.interactable);
                    q.Button("Recalibrate PMU",d.calibrateButton,d.Calibrate,()=>d.syncButton&&d.syncButton.interactable);
                    q.Button("Resynchronize retained reference",d.syncButton,d.Sync,Window);
                    q.Act("Reclose recovered sources",d.Close,Window,()=>d.faultButton&&d.faultButton.interactable);
                    q.Button("Repeat primary feeder fault",d.faultButton,d.Fault,()=>d.finalButton&&d.finalButton.interactable);
                    q.ButtonGate("Certify recovered synchronism",d.finalButton,d.Final,6);
                    return q;
                }
                case 65:
                {
                    var d=NativeMission<SparkLevel65Factory>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.calibrationText||d.pins?.Length!=104)return null;
                    var q=Q(d,SparkLevel65Factory.Gates.Length);
                    bool Trip()=>d.statusText.text.StartsWith("CONVEYOR ENCODER LOST · W66")&&
                        d.calibrationText.text.Contains("SAFETY HOLD")&&d.calibrationText.text.Contains("GRIP OPEN");
                    q.Gate(1);
                    q.Button("Commission native PLC",d.commissionButton,d.Commission,()=>d.calibrateButton&&d.calibrateButton.interactable);
                    q.Button("Calibrate encoder and optical sensor",d.calibrateButton,d.Calibrate,()=>d.visionButton&&d.visionButton.interactable);
                    q.Button("Calibrate vision",d.visionButton,d.Vision,()=>d.trialButton&&d.trialButton.interactable);
                    q.ButtonGate("Verify trial product",d.trialButton,d.Trial,2);
                    q.Button("Home six robot axes",d.homeButton,d.Home,()=>d.servicesButton&&d.servicesButton.interactable);
                    q.Button("Enable factory services",d.servicesButton,d.Services,()=>d.sortButton&&d.sortButton.interactable);
                    q.ButtonGate("Verify A B C sorting",d.sortButton,d.Sort,3);
                    q.ButtonGate("Verify defect rejection",d.rejectButton,d.Reject,4);
                    q.Button("Select fast belt",d.speedButton,d.Speed,()=>d.speedButton.GetComponentInChildren<Text>().text=="BELT FAST");
                    q.Button("Select fast robot cycle",d.cycleButton,d.Cycle,()=>d.cycleButton.GetComponentInChildren<Text>().text=="ROBOT FAST");
                    q.ButtonGate("Verify mixed production throughput",d.mixedButton,d.Mixed,5);
                    q.Button("Arm encoder-loss test",d.faultButton,d.Fault,()=>d.statusText.text.StartsWith("Disconnect W66"));
                    FeedbackRecovery(q,d.pins,SparkLevel65Factory.Wires[65],()=>d.statusText.text.StartsWith("Disconnect W66"),Trip);
                    q.Button("Recalibrate conveyor encoder",d.calibrateButton,d.Calibrate,()=>d.resetButton&&d.resetButton.interactable);
                    q.Button("Reset factory fault",d.resetButton,d.Reset,()=>d.homeButton&&d.homeButton.interactable);
                    q.Button("Rehome recovered robot",d.homeButton,d.Home,()=>d.servicesButton&&d.servicesButton.interactable);
                    q.Button("Restore factory services",d.servicesButton,d.Services,()=>d.finalButton&&d.finalButton.interactable);
                    q.operationTimeouts[q.steps.Count]=180d;
                    q.ButtonGate("Verify final twenty-product manufacturing run",d.finalButton,d.Final,6);
                    return q;
                }
                case 66:
                {
                    var d=NativeMission<SparkLevel66Maintenance>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.meterText||!d.calibrationText||d.contacts?.Length!=2||d.pins?.Length!=110)return null;
                    var q=Q(d,SparkLevel66Maintenance.Gates.Length);
                    bool Trip()=>d.statusText.text.StartsWith("PRIMARY VIBRATION LOST · W70")&&!d.contacts[1].IsClosed&&
                        d.calibrationText.text.Contains("DRIVE ISOLATED")&&d.meterText.text.StartsWith("SHAFT 0 RPM");
                    q.Gate(1);
                    q.Button("Calibrate vibration sensing",d.calibrateButton,d.Calibrate,()=>d.runButton&&d.runButton.interactable);
                    q.Button("Run healthy shaft",d.runButton,d.Run,()=>d.baselineButton&&d.baselineButton.interactable);
                    q.ButtonGate("Record healthy spectral baseline",d.baselineButton,d.Baseline,2);
                    q.Button("Apply native bearing wear test",d.wearButton,d.Wear,()=>d.diagnoseButton&&d.diagnoseButton.interactable);
                    q.ButtonGate("Diagnose measured outer race",d.diagnoseButton,d.Diagnose,3);
                    q.Button("Stop and wait for shaft",d.stopButton,d.Stop,()=>d.isolateButton&&d.isolateButton.interactable);
                    q.Button("Isolate original drive",d.isolateButton,d.Isolate,()=>d.lockButton&&d.lockButton.interactable);
                    q.Button("Apply lockout",d.lockButton,d.Lock,()=>d.guardButton&&d.guardButton.interactable);
                    q.Button("Open isolated guard",d.guardButton,d.Guard,()=>d.extractButton&&d.extractButton.interactable);
                    q.Button("Extract bearing",d.extractButton,d.Extract,()=>d.installButton&&d.installButton.interactable);
                    q.Button("Fit replacement",d.installButton,d.Install,()=>d.alignButton&&d.alignButton.interactable);
                    q.Button("Align shaft",d.alignButton,d.Align,()=>d.torqueButton&&d.torqueButton.interactable);
                    q.Button("Verify torque",d.torqueButton,d.Torque,()=>d.statusText.text=="Close the guard.");
                    q.Button("Close guard after service",d.guardButton,d.Guard,()=>d.lockButton&&d.lockButton.interactable);
                    q.ButtonGate("Release native service lockout",d.lockButton,d.Lock,4);
                    q.Button("Restore drive",d.isolateButton,d.Isolate,()=>d.runButton&&d.runButton.interactable);
                    q.Button("Run low-speed qualification",d.runButton,d.Run,()=>d.speedButton&&d.speedButton.interactable);
                    q.Button("Select nominal speed",d.speedButton,d.Speed,()=>d.loadButton&&d.loadButton.interactable);
                    q.ButtonGate("Verify loaded bearing repair",d.loadButton,d.Load,5);
                    q.Button("Arm vibration feedback test",d.faultButton,d.Fault,()=>d.statusText.text.StartsWith("Disconnect W70"));
                    FeedbackRecovery(q,d.pins,SparkLevel66Maintenance.Wires[69],()=>d.statusText.text.StartsWith("Disconnect W70"),Trip);
                    q.Button("Recalibrate isolated drive",d.calibrateButton,d.Calibrate,()=>d.resetButton&&d.resetButton.interactable);
                    q.Button("Reset vibration fault",d.resetButton,d.Reset,()=>d.isolateButton&&d.isolateButton.interactable);
                    q.Button("Restore drive after recovery",d.isolateButton,d.Isolate,()=>d.runButton&&d.runButton.interactable);
                    q.Button("Start recovered shaft",d.runButton,d.Run,()=>d.loadButton&&d.loadButton.interactable);
                    q.Button("Reapply native load",d.loadButton,d.Load,()=>d.finalButton&&d.finalButton.interactable);
                    q.ButtonGate("Certify repaired loaded shaft",d.finalButton,d.Final,6);
                    return q;
                }
                case 67:
                {
                    var d=NativeMission<SparkLevel67Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||d.pins?.Length!=116||d.contacts?.Length!=1||!d.contacts[0])return null;
                    var q=Q(d,SparkLevel67Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.calibrationText);
                    bool Armed()=>d.statusText.text.StartsWith("Disconnect W74");
                    bool Tripped()=>d.statusText.text.StartsWith("FLOW B SIGNAL LOST · reconnect W74")&&!d.contacts[0].IsClosed;
                    q.Act("Enable 5 V process control",d.Power,()=>d.powerButton&&d.powerButton.interactable&&d.statusText.text.StartsWith("Enable 5 V CONTROL"),()=>q.GateProof(1));
                    q.Button("Calibrate process transmitters",d.calibrateButton,d.Calibrate,()=>!d.calibrateButton.interactable);
                    q.Button("Prime pump A",d.primeAButton,d.PrimeA,()=>!d.primeAButton.interactable);
                    q.Button("Prime pump B",d.primeBButton,d.PrimeB,()=>!d.primeBButton.interactable);
                    q.Button("Start pump A",d.startAButton,d.StartA,()=>!d.startAButton.interactable);
                    q.Button("Start pump B",d.startBButton,d.StartB,()=>!d.startBButton.interactable);
                    q.Button("Enable mixer",d.mixerButton,d.Mixer);
                    q.ButtonGate("Prime transfer pump and verify commissioning",d.primePButton,d.PrimeP,2);
                    q.Button("Tune level gain",d.tuneLevelButton,d.TuneLevel,()=>d.calibrationText.text.Contains("PID L TUNED"));
                    q.Button("Tune flow gain",d.tuneFlowButton,d.TuneFlow,()=>d.calibrationText.text.Contains("F TUNED"));
                    q.Button("Start transfer pump",d.startPButton,d.StartP,()=>!d.startPButton.interactable);
                    q.Button("Enable cascade",d.cascadeButton,d.Cascade);
                    q.ButtonGate("Open product outlet and verify cascade",d.outletButton,d.Outlet,3);
                    q.Button("Enable ratio control",d.ratioButton,d.Ratio,()=>d.produceButton.interactable);
                    q.ButtonGate("Verify native 70/30 production",d.produceButton,d.Produce,4);
                    q.Button("Run demand disturbance",d.surgeButton,d.Surge,()=>d.pressureButton.interactable);
                    q.Button("Run suction pressure disturbance",d.pressureButton,d.Pressure,()=>d.failBButton.interactable);
                    q.Button("Observe pump B protection",d.failBButton,d.FailB,()=>d.statusText.text.StartsWith("PROTECTION LATCHED · PumpB")&&!d.contacts[0].IsClosed);
                    q.Button("Reset native pump B fault",d.resetButton,d.Reset,()=>d.startAButton.interactable);
                    void RestartPumps()
                    {
                        q.Button("Restart pump A",d.startAButton,d.StartA,()=>!d.startAButton.interactable);
                        q.Button("Restart pump B",d.startBButton,d.StartB,()=>!d.startBButton.interactable);
                        q.Button("Restart transfer pump",d.startPButton,d.StartP,()=>!d.startPButton.interactable);
                    }
                    RestartPumps();
                    q.Gate(5);
                    q.Button("Arm flow B fault",d.armFeedbackButton,d.ArmFeedback,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel67Process.Wires[73],Armed,Tripped);
                    q.Button("Recalibrate restored flow B",d.recoverButton,d.Recover,()=>!d.recoverButton.interactable);
                    q.Button("Reset validated feedback fault",d.resetButton,d.Reset,()=>d.startAButton.interactable);
                    RestartPumps();
                    q.Button("Repeat demand disturbance with fresh feedback",d.surgeButton,d.Surge,()=>d.certifyButton.interactable);
                    q.ButtonGate("Certify process recovery",d.certifyButton,d.Certify,6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=180d;
                    return q;
                }
                case 68:
                {
                    var d=NativeMission<SparkLevel68Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||d.pins?.Length!=122||d.contacts?.Length!=1||!d.contacts[0])return null;
                    var q=Q(d,SparkLevel68Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.calibrationText);
                    bool Armed()=>d.statusText.text.StartsWith("Disconnect W78");
                    bool Tripped()=>d.statusText.text.StartsWith("OUTLET RTD INVALID · reconnect W78")&&!d.contacts[0].IsClosed;
                    q.Act("Enable 5 V thermal control",d.Power,()=>d.powerButton&&d.powerButton.interactable&&d.statusText.text.StartsWith("Enable 5 V CONTROL"),()=>q.GateProof(1));
                    q.Button("Calibrate temperature",d.calTempButton,d.CalTemp,()=>!d.calTempButton.interactable);
                    q.Button("Calibrate flow",d.calFlowButton,d.CalFlow,()=>!d.calFlowButton.interactable);
                    q.Button("Calibrate differential pressure",d.calPressureButton,d.CalPressure,()=>!d.calPressureButton.interactable);
                    void Circulate()
                    {
                        q.Button("Start hot circulation",d.startHotButton,d.StartHot,()=>!d.startHotButton.interactable);
                        q.Button("Start cold circulation",d.startColdButton,d.StartCold,()=>!d.startColdButton.interactable);
                        q.Button("Start product circulation",d.startProductButton,d.StartProduct,()=>!d.startProductButton.interactable);
                    }
                    Circulate();
                    q.ButtonGate("Enable heater after circulation and verify commissioning",d.heaterButton,d.Heater,2);
                    q.Button("Tune outer loop",d.tuneOuterButton,d.TuneOuter,()=>d.calibrationText.text.Contains("PID TUNED/"));
                    q.Button("Tune inner loop",d.tuneInnerButton,d.TuneInner,()=>d.calibrationText.text.Contains("PID TUNED/TUNED"));
                    q.ButtonGate("Enable stable cascade at native target",d.cascadeButton,d.Cascade,3);
                    q.Button("Enable heat regeneration",d.regenerateButton,d.Regenerate);
                    q.Button("Close bypass",d.bypassButton,d.Bypass);
                    q.ButtonGate("Verify on-spec heat recovery",d.transferButton,d.Transfer,4);
                    q.Button("Apply cold inlet test",d.coldTestButton,d.ColdTest,()=>d.surgeButton.interactable);
                    q.Button("Apply flow surge",d.surgeButton,d.Surge,()=>d.foulButton.interactable);
                    q.Button("Apply exchanger fouling",d.foulButton,d.Foul,()=>d.diagnoseButton.interactable);
                    q.ButtonGate("Verify measured fouling evidence",d.diagnoseButton,d.Diagnose,5);
                    q.Button("Arm outlet RTD fault",d.armFeedbackButton,d.ArmFeedback,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel68Process.Wires[77],Armed,Tripped);
                    q.Button("Recalibrate restored RTD",d.recoverButton,d.Recover,()=>!d.recoverButton.interactable);
                    q.Button("Reset native RTD protection",d.resetButton,d.Reset,()=>d.startHotButton.interactable);
                    Circulate();
                    q.Button("Restore heating",d.heaterButton,d.Heater,()=>d.cascadeButton.interactable);
                    q.Button("Restore cascade",d.cascadeButton,d.Cascade,()=>d.coldTestButton.interactable);
                    q.Button("Repeat cold inlet with fresh feedback",d.coldTestButton,d.ColdTest,()=>d.certifyButton.interactable);
                    q.ButtonGate("Certify thermal recovery",d.certifyButton,d.Certify,6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=180d;
                    return q;
                }
                case 69:
                {
                    var d=NativeMission<SparkLevel69Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||d.pins?.Length!=128||d.contacts?.Length!=1||!d.contacts[0])return null;
                    var q=Q(d,SparkLevel69Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.calibrationText);
                    bool Armed()=>d.statusText.text.StartsWith("Disconnect W82");
                    bool Tripped()=>d.statusText.text.StartsWith("EVAP A TEMP INVALID · reconnect W82")&&!d.contacts[0].IsClosed;
                    q.Act("Enable 5 V refrigeration control",d.Power,()=>d.powerButton&&d.powerButton.interactable&&d.statusText.text.StartsWith("Enable 5 V CONTROL"),()=>q.GateProof(1));
                    q.Button("Verify safety loop",d.safetyCheckButton,d.SafetyCheck,()=>!d.safetyCheckButton.interactable);
                    q.Button("Calibrate pressures",d.calPressureButton,d.CalPressure,()=>!d.calPressureButton.interactable);
                    q.Button("Calibrate temperatures",d.calTempButton,d.CalTemp,()=>!d.calTempButton.interactable);
                    q.Button("Calibrate mass flow",d.calMassButton,d.CalMass,()=>!d.calMassButton.interactable);
                    q.Button("Enable condenser fans",d.condenserButton,d.Condenser);
                    q.Button("Enable evaporator fans",d.evaporatorButton,d.Evaporator);
                    q.Button("Enable EEV A",d.enableAButton,d.EnableA);
                    q.Button("Enable EEV B",d.enableBButton,d.EnableB,()=>d.startButton.interactable);
                    q.ButtonGate("Start compressor and observe native refrigeration",d.startButton,d.StartCompressor,2);
                    q.Button("Calibrate superheat A",d.calAButton,d.CalA,()=>!d.calAButton.interactable);
                    q.Button("Calibrate superheat B",d.calBButton,d.CalB,()=>d.autoZonesButton.interactable);
                    q.Button("Tune superheat loop",d.tuneShButton,d.TuneSh,()=>d.calibrationText.text.Contains("PID TUNED/"));
                    q.Button("Tune zone loop",d.tuneZonesButton,d.TuneZones,()=>d.calibrationText.text.Contains("PID TUNED/TUNED"));
                    q.ButtonGate("Enable dual-zone automatic control",d.autoZonesButton,d.AutoZones,3);
                    q.Button("Apply frost test",d.frostTestButton,d.FrostTest,()=>d.defrostButton.interactable);
                    q.ButtonGate("Verify measured defrost and restored cooling",d.defrostButton,d.Defrost,4);
                    q.Button("Measure door disturbance",d.doorTestButton,d.DoorTest,()=>d.fanFaultButton.interactable);
                    q.Button("Observe condenser fan protection",d.fanFaultButton,d.FanFault,()=>d.statusText.text.StartsWith("COMPRESSOR PROTECTION LATCHED · HighPressure")&&!d.contacts[0].IsClosed);
                    q.Button("Reset verified compressor trip",d.resetButton,d.Reset,()=>d.startButton.interactable);
                    q.Button("Recommission compressor",d.startButton,d.StartCompressor,()=>d.optimizeButton.interactable);
                    q.ButtonGate("Verify native efficiency optimization",d.optimizeButton,d.Optimize,5);
                    q.Button("Arm evaporator feedback test",d.armFeedbackButton,d.ArmFeedback,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel69Process.Wires[81],Armed,Tripped);
                    q.Button("Recalibrate restored temperature feedback",d.recoverButton,d.Recover,()=>!d.recoverButton.interactable);
                    q.Button("Reset native feedback trip",d.resetButton,d.Reset,()=>d.startButton.interactable);
                    q.Button("Recommission restored compressor",d.startButton,d.StartCompressor,()=>d.doorTestButton.interactable);
                    q.Button("Repeat door load",d.doorTestButton,d.DoorTest,()=>d.certifyButton.interactable);
                    q.ButtonGate("Certify refrigeration recovery",d.certifyButton,d.Certify,6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=240d;
                    return q;
                }
                case 70:
                {
                    var d=NativeMission<SparkLevel70Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||d.pins?.Length!=134||d.contacts?.Length!=1||!d.contacts[0])return null;
                    var q=Q(d,SparkLevel70Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.calibrationText);
                    bool Armed()=>d.statusText.text.StartsWith("Disconnect W86");
                    bool Tripped()=>d.statusText.text.StartsWith("PRESSURE FEEDBACK INVALID · reconnect W86")&&!d.contacts[0].IsClosed;
                    q.Act("Enable 5 V cleanroom control",d.Power,()=>d.powerButton&&d.powerButton.interactable&&d.statusText.text.StartsWith("Enable 5 V CONTROL"),()=>q.GateProof(1));
                    q.Button("Calibrate pressure",d.calPressureButton,d.CalPressure,()=>!d.calPressureButton.interactable);
                    q.Button("Calibrate airflow",d.calAirButton,d.CalAir,()=>!d.calAirButton.interactable);
                    q.Button("Calibrate particles",d.calParticlesButton,d.CalParticles,()=>!d.calParticlesButton.interactable);
                    q.Button("Calibrate temperature",d.calTempButton,d.CalTemp,()=>!d.calTempButton.interactable);
                    q.Button("Calibrate humidity",d.calHumidityButton,d.CalHumidity,()=>!d.calHumidityButton.interactable);
                    q.Button("Start supply fan",d.supplyButton,d.Supply,()=>!d.supplyButton.interactable);
                    q.Button("Start return fan",d.returnFanButton,d.ReturnFan,()=>!d.returnFanButton.interactable);
                    q.Button("Start exhaust",d.exhaustButton,d.Exhaust,()=>!d.exhaustButton.interactable);
                    q.Button("Enable FFU A",d.ffuAButton,d.FfuA,()=>!d.ffuAButton.interactable);
                    q.ButtonGate("Enable FFU B and verify native airflow",d.ffuBButton,d.FfuB,2);
                    q.Button("Tune pressure loop",d.tunePressureButton,d.TunePressure,()=>d.calibrationText.text.Contains("PID TUNED/"));
                    q.Button("Tune airflow loop",d.tuneAirButton,d.TuneAir,()=>d.calibrationText.text.Contains("PID TUNED/TUNED"));
                    q.ButtonGate("Enable stable automatic environment",d.environmentButton,d.Environment,3);
                    q.Button("Inspect first wafer",d.waferButton,d.Wafer,()=>d.statusText.text.StartsWith("Start wafer test 2/2."));
                    q.ButtonGate("Inspect second wafer",d.waferButton,d.Wafer,4);
                    q.Button("Verify airlock disturbance",d.doorButton,d.Door,()=>d.loadingButton.interactable);
                    q.Button("Load HEPA filter",d.loadingButton,d.Loading,()=>d.diagnoseButton.interactable);
                    q.Button("Verify pressure drop",d.diagnoseButton,d.Diagnose,()=>d.leakButton.interactable);
                    q.Button("Observe native filter breach",d.leakButton,d.Leak,()=>d.serviceButton.interactable&&!d.contacts[0].IsClosed);
                    q.Button("Request filter service",d.serviceButton,d.Service,()=>d.isolateButton.interactable);
                    q.Button("Isolate filter branch",d.isolateButton,d.Isolate,()=>d.replaceButton.interactable);
                    q.Button("Replace isolated filter",d.replaceButton,d.Replace,()=>d.verifyButton.interactable);
                    q.Button("Verify replacement seal",d.verifyButton,d.Verify,()=>d.resetButton.interactable);
                    q.ButtonGate("Reset native contamination latch",d.resetButton,d.Reset,5);
                    q.Button("Arm pressure feedback test",d.armButton,d.Arm,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel70Process.Wires[85],Armed,Tripped);
                    q.Button("Recalibrate restored pressure channel",d.recalButton,d.Recal,()=>!d.recalButton.interactable);
                    q.Button("Reset feedback latch",d.resetButton,d.Reset,()=>d.environmentButton.interactable);
                    q.Button("Restore automatic environment",d.environmentButton,d.Environment,()=>d.doorButton.interactable);
                    q.Button("Repeat airlock test",d.doorButton,d.Door,()=>d.statusText.text.StartsWith("Run a fresh wafer test."));
                    q.Button("Inspect fresh wafer",d.waferButton,d.Wafer,()=>d.certifyButton.interactable);
                    q.ButtonGate("Certify cleanroom recovery",d.certifyButton,d.Certify,6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=180d;
                    return q;
                }
                case 71:
                {
                    var d=NativeMission<SparkLevel71Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.calibrationText||d.pins?.Length!=140||d.contacts?.Length!=1||!d.contacts[0])return null;
                    var q=Q(d,SparkLevel71Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.calibrationText);
                    bool Armed()=>d.statusText.text.StartsWith("Disconnect W90");
                    bool Tripped()=>d.statusText.text.StartsWith("OPTICAL FEEDBACK INVALID · reconnect W90")&&!d.contacts[0].IsClosed;
                    void Load()
                    {
                        q.Button("Transfer fresh wafer",d.loadButton,d.Load,()=>d.clampButton.interactable);
                        q.Button("Clamp fresh wafer",d.clampButton,d.Clamp,()=>!d.clampButton.interactable);
                    }
                    void Ignite()
                    {
                        q.Button("Enable calibrated gas flow",d.gasButton,d.Gas,()=>d.rfButton.interactable);
                        q.Button("Enable matched RF",d.rfButton,d.Rf,()=>d.igniteButton.interactable);
                        q.Button("Ignite plasma",d.igniteButton,d.Ignite,()=>!d.igniteButton.interactable);
                    }
                    void Etch(int gate)
                    {
                        q.Button("Etch under optical supervision",d.etchButton,d.Etch,()=>d.statusText.text.StartsWith("ETCH ACTIVE"));
                        q.ButtonGate("Measure accepted wafer at endpoint",d.metrologyButton,d.Metrology,gate);
                    }
                    q.Act("Enable 5 V reactor control",d.Power,()=>d.powerButton&&d.powerButton.interactable&&d.statusText.text.StartsWith("Enable 5 V CONTROL"),()=>q.GateProof(1));
                    q.Button("Calibrate pressure",d.calPressureButton,d.CalPressure,()=>!d.calPressureButton.interactable);
                    q.Button("Calibrate gas",d.calGasButton,d.CalGas,()=>!d.calGasButton.interactable);
                    q.Button("Calibrate RF",d.calRfButton,d.CalRf,()=>!d.calRfButton.interactable);
                    q.Button("Calibrate optical endpoint",d.calOpticalButton,d.CalOptical,()=>!d.calOpticalButton.interactable);
                    q.Button("Open isolation",d.isolationButton,d.Isolation);
                    q.Button("Start backing pump",d.backingButton,d.Backing,()=>!d.backingButton.interactable);
                    q.Button("Start turbo pump",d.turboButton,d.Turbo,()=>!d.turboButton.interactable);
                    Load();q.Gate(2);
                    q.Button("Enable pressure PID",d.pressurePidButton,d.PressurePid);
                    q.Button("Enable chiller",d.chillerButton,d.Chiller);
                    q.Button("Enable automatic RF matching",d.matchButton,d.Match,()=>d.calibrationText.text.Contains("MATCH AUTO"));
                    Ignite();q.Gate(3);
                    q.Button("Enable optical endpoint",d.endpointButton,d.Endpoint,()=>d.etchButton.interactable);
                    Etch(4);
                    // Native metrology closes gas; a new film is loaded before the disturbance batch.
                    Load();Ignite();
                    q.Button("Inject native vacuum disturbance",d.leakButton,d.Leak,()=>d.driftButton.interactable);
                    q.Button("Inject native RF drift",d.driftButton,d.Drift,()=>d.coolingButton.interactable);
                    q.Button("Verify cooling protection",d.coolingButton,d.Cooling,()=>d.statusText.text.StartsWith("PROTECTION LATCH · Temperature")&&!d.contacts[0].IsClosed);
                    q.Button("Reset cooled reactor",d.resetButton,d.Reset,()=>!d.resetButton.interactable);
                    Ignite();Etch(5);
                    Load();Ignite();
                    q.Button("Start supervised feedback-test etch",d.etchButton,d.Etch,()=>d.armButton.interactable);
                    q.Button("Arm optical feedback test",d.armButton,d.Arm,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel71Process.Wires[89],Armed,Tripped);
                    q.Button("Recalibrate restored spectrometer",d.recalButton,d.Recal,()=>!d.recalButton.interactable);
                    q.Button("Reset optical protective latch",d.resetButton,d.Reset,()=>!d.resetButton.interactable);
                    Load();Ignite();
                    q.Button("Etch fresh wafer after recovery",d.etchButton,d.Etch,()=>d.statusText.text.StartsWith("ETCH ACTIVE"));
                    q.Button("Accept recovered wafer",d.metrologyButton,d.Metrology,()=>d.certifyButton.interactable);
                    q.ButtonGate("Certify recovered reactor",d.certifyButton,d.Certify,6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=240d;
                    return q;
                }
                case 72:
                {
                    var d=NativeMission<SparkLevel72Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.calibrationText||d.pins?.Length!=146||d.contacts?.Length!=1||!d.contacts[0])return null;
                    var q=Q(d,SparkLevel72Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.calibrationText);
                    bool Armed()=>d.statusText.text.StartsWith("Disconnect W94");
                    bool Tripped()=>d.statusText.text.StartsWith("PURGE FEEDBACK INVALID · reconnect W94")&&!d.contacts[0].IsClosed;
                    void Load()
                    {
                        q.Button("Transfer fresh ALD wafer",d.loadButton,d.Load,()=>d.clampButton.interactable);
                        q.Button("Clamp wafer",d.clampButton,d.Clamp,()=>!d.clampButton.interactable);
                        q.Button("Heat wafer",d.heatButton,d.Heat);
                        q.Button("Enable carrier gas",d.conditionButton,d.Condition,()=>d.doseAButton.interactable);
                    }
                    void DoseAndPurge()
                    {
                        q.Button("Dose A",d.doseAButton,d.DoseA,()=>d.purgeAButton.interactable);
                        q.Button("Purge A",d.purgeAButton,d.PurgeA,()=>d.statusText.text.StartsWith("PURGE A"));
                    }
                    void Batch(int gate)
                    {
                        q.operationTimeouts[q.steps.Count]=600d;
                        q.unexpectedStops[q.steps.Count]=()=>d.statusText.text.StartsWith("SAFETY HOLD");
                        q.Button("Native automatic ALD to 120 cycles",d.autoButton,d.Auto,()=>d.metrologyButton.interactable);
                        if(gate<6)q.ButtonGate("Film metrology",d.metrologyButton,d.Metrology,gate);
                        else q.Button("Fresh film metrology",d.metrologyButton,d.Metrology,()=>d.certifyButton.interactable);
                    }
                    void Repair(string fault)
                    {
                        q.Wait("Verify native "+fault+" safety hold",()=>d.statusText.text.StartsWith("SAFETY HOLD · "+fault)&&!d.contacts[0].IsClosed);
                        q.Button("Repair "+fault,d.repairButton,d.Repair,()=>!d.repairButton.interactable);
                        q.Button("Reset "+fault,d.resetButton,d.Reset,()=>!d.resetButton.interactable);
                    }
                    void Fresh()
                    {
                        q.Button("Stop deposition and pump down",d.stopButton,d.Stop,()=>!d.stopButton.interactable);
                        Load();
                    }
                    q.Act("Enable 5 V deposition control",d.Power,()=>d.powerButton&&d.powerButton.interactable&&d.statusText.text.StartsWith("Enable 5 V CONTROL"),()=>q.GateProof(1));
                    q.Button("Calibrate pressure",d.calPressureButton,d.CalPressure,()=>!d.calPressureButton.interactable);
                    q.Button("Calibrate flow",d.calFlowButton,d.CalFlow,()=>!d.calFlowButton.interactable);
                    q.Button("Calibrate purge",d.calPurgeButton,d.CalPurge,()=>!d.calPurgeButton.interactable);
                    q.Button("Calibrate heat",d.calHeatButton,d.CalHeat,()=>!d.calHeatButton.interactable);
                    q.Button("Open isolation",d.isolationButton,d.Isolation);
                    q.Button("Start backing",d.backingButton,d.Backing,()=>!d.backingButton.interactable);
                    q.Button("Start turbo",d.turboButton,d.Turbo,()=>!d.turboButton.interactable);
                    q.Button("Enable pressure PID",d.pressurePidButton,d.PressurePid);
                    Load();q.Gate(2);
                    for(int cycle=0;cycle<3;cycle++)
                    {
                        DoseAndPurge();
                        q.Button("Dose B after verified A purge",d.doseBButton,d.DoseB,()=>d.purgeBButton.interactable);
                        q.Button("Purge B and finish manual cycle",d.purgeBButton,d.PurgeB,()=>d.doseAButton.interactable);
                    }
                    q.Gate(3);Batch(4);Fresh();
                    q.Button("Apply purge restriction",d.restrictionButton,d.Restriction,()=>!d.restrictionButton.interactable);
                    DoseAndPurge();Repair("Purge");
                    q.Button("Apply heater drift",d.driftButton,d.Drift,()=>!d.driftButton.interactable);
                    Repair("Heat");
                    q.Button("Apply stuck A valve",d.stuckButton,d.Stuck,()=>!d.stuckButton.interactable);
                    DoseAndPurge();Repair("Valve");
                    Fresh();Batch(5);Fresh();
                    DoseAndPurge();
                    q.Button("Arm W94 during purge A",d.armButton,d.Arm,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel72Process.Wires[93],Armed,Tripped);
                    q.Button("Recalibrate restored purge feedback",d.recalButton,d.Recal,()=>!d.recalButton.interactable);
                    q.Button("Verify fresh purge samples",d.verifyButton,d.Verify,()=>!d.verifyButton.interactable);
                    q.Button("Reset feedback latch",d.resetButton,d.Reset,()=>!d.resetButton.interactable);
                    Fresh();Batch(6);
                    q.ButtonGate("Certify recovered deposition",d.certifyButton,d.Certify,6);
                    for(int i=0;i<q.steps.Count;i++)if(!q.operationTimeouts.ContainsKey(i))q.operationTimeouts[i]=180d;
                    return q;
                }
                case 73:
                {
                    var d=NativeMission<SparkLevel73Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.calibrationText||d.pins?.Length!=152||d.contacts?.Length!=1||!d.contacts[0])return null;
                    var q=Q(d,SparkLevel73Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.calibrationText);
                    bool Armed()=>d.statusText.text.StartsWith("Disconnect W98");
                    bool Tripped()=>d.statusText.text.StartsWith("DOWNFORCE FEEDBACK INVALID · reconnect W98")&&!d.contacts[0].IsClosed;
                    void Load()
                    {
                        q.Button("Transfer fresh CMP wafer",d.loadButton,d.Load,()=>d.clampButton.interactable);
                        q.Button("Clamp wafer",d.clampButton,d.Clamp,()=>!d.clampButton.interactable);
                    }
                    void Drive()
                    {
                        q.Button("Start platen",d.platenButton,d.Platen,()=>!d.platenButton.interactable);
                        q.Button("Start carrier",d.carrierButton,d.Carrier,()=>!d.carrierButton.interactable);
                    }
                    void Engage()=>q.Button("Engage native zone pressure control",d.engageButton,d.Engage,()=>!d.engageButton.interactable);
                    void FinishWafer(int gate)
                    {
                        q.Button("Unload after native endpoint and retract",d.unloadButton,d.Unload,()=>d.rinseButton.interactable);
                        q.Button("Rinse wafer",d.rinseButton,d.Rinse,()=>d.brushButton.interactable);
                        q.Button("Brush clean",d.brushButton,d.Brush,()=>d.dryButton.interactable);
                        q.Button("Spin dry",d.dryButton,d.Dry,()=>d.metrologyButton.interactable);
                        if(gate<6)q.ButtonGate("CMP wafer metrology",d.metrologyButton,d.Metrology,gate);
                        else q.Button("Fresh CMP wafer metrology",d.metrologyButton,d.Metrology,()=>d.certifyButton.interactable);
                    }
                    void Fault(string label,Button control,Action action,string fault,bool glaze=false)
                    {
                        q.Button(label,control,action,()=>d.statusText.text.StartsWith("CMP SAFETY HOLD · "+fault)&&!d.contacts[0].IsClosed);
                        if(glaze)q.Button("Condition glazed pad",d.conditionButton,d.Condition,()=>d.resetButton.interactable);
                        else q.Button("Correct disturbance",d.restoreButton,d.Restore,()=>!d.restoreButton.interactable);
                        q.Button("Reset native safety",d.resetButton,d.Reset,()=>!d.resetButton.interactable);
                        q.Button("Discard disturbed test wafer",d.unloadButton,d.Unload,()=>d.loadButton.interactable);
                        Load();Drive();Engage();
                    }
                    q.Act("Enable 5 V CMP control",d.Power,()=>d.powerButton&&d.powerButton.interactable&&d.statusText.text.StartsWith("Enable 5 V CONTROL"),()=>q.GateProof(1));
                    q.Button("Calibrate speed",d.calSpeedButton,d.CalSpeed,()=>!d.calSpeedButton.interactable);
                    q.Button("Calibrate downforce",d.calForceButton,d.CalForce,()=>!d.calForceButton.interactable);
                    q.Button("Calibrate slurry",d.calSlurryButton,d.CalSlurry,()=>!d.calSlurryButton.interactable);
                    q.Button("Calibrate torque",d.calTorqueButton,d.CalTorque,()=>!d.calTorqueButton.interactable);
                    q.Button("Calibrate endpoint",d.calEndpointButton,d.CalEndpoint,()=>!d.calEndpointButton.interactable);
                    q.Button("Inspect pad grooves",d.inspectButton,d.Inspect,()=>d.conditionButton.interactable);
                    q.Button("Condition pad",d.conditionButton,d.Condition,()=>d.calibrationText.text.Contains("Pad conditioned."));
                    Drive();
                    q.Button("Enable slurry feed",d.slurryButton,d.Slurry);
                    q.Button("Enable cooling",d.coolButton,d.Cool);
                    Load();q.Gate(2);
                    q.Button("Enable multi-zone PID",d.pidButton,d.Pid,()=>!d.pidButton.interactable);
                    Engage();q.Gate(3);
                    // Unload control alone is also enabled before polishing; wait for endpoint.
                    q.Wait("Native optical and eddy endpoint",()=>d.statusText.text.StartsWith("ENDPOINT CONFIRMED"));
                    FinishWafer(4);
                    Load();Drive();Engage();
                    Fault("Apply pad glaze",d.glazeButton,d.Glaze,"Glaze",true);
                    Fault("Apply slurry restriction",d.restrictButton,d.Restrict,"Slurry");
                    Fault("Apply edge drift",d.driftButton,d.Drift,"Edge");
                    q.Wait("Native endpoint after disturbance recovery",()=>d.statusText.text.StartsWith("ENDPOINT CONFIRMED"));
                    FinishWafer(5);
                    Load();Drive();Engage();
                    q.Button("Arm downforce feedback test",d.armButton,d.Arm,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel73Process.Wires[97],Armed,Tripped);
                    q.Button("Recalibrate restored force channel",d.recalButton,d.Recal,()=>!d.recalButton.interactable);
                    q.Button("Verify unloaded zero force",d.verifyButton,d.Verify,()=>!d.verifyButton.interactable);
                    q.Button("Reset feedback safety hold",d.resetButton,d.Reset,()=>!d.resetButton.interactable);
                    q.Button("Discard interrupted wafer",d.unloadButton,d.Unload,()=>d.loadButton.interactable);
                    Load();Drive();Engage();
                    q.Wait("Fresh native endpoint",()=>d.statusText.text.StartsWith("ENDPOINT CONFIRMED"));
                    FinishWafer(6);
                    q.ButtonGate("Certify recovered CMP station",d.certifyButton,d.Certify,6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=180d;
                    return q;
                }
                case 74:
                {
                    var d=NativeMission<SparkLevel74Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.calibrationText||d.pins?.Length!=158||d.contacts?.Length!=1||!d.contacts[0])return null;
                    var q=Q(d,SparkLevel74Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.calibrationText);
                    bool Armed()=>d.statusText.text.StartsWith("Disconnect W102");
                    bool Tripped()=>d.statusText.text.StartsWith("POSITION FEEDBACK INVALID · reconnect W102")&&!d.contacts[0].IsClosed;
                    void Load()=>q.Button("Load fresh lithography wafer",d.loadButton,d.Load,()=>d.coatButton.interactable);
                    void Prep()
                    {
                        q.Button("Coat uniform resist",d.coatButton,d.Coat,()=>d.softBakeButton.interactable);
                        q.Button("Soft bake",d.softBakeButton,d.SoftBake,()=>d.transferButton.interactable);
                        q.Button("Transfer prepared wafer",d.transferButton,d.Transfer,()=>d.clampButton.interactable);
                        q.Button("Clamp wafer",d.clampButton,d.Clamp,()=>!d.clampButton.interactable);
                    }
                    void Align()
                    {
                        q.Button("Align wafer",d.alignButton,d.Align,()=>d.focusButton.interactable);
                        q.Button("Acquire focus map",d.focusButton,d.Focus,()=>!d.focusButton.interactable);
                    }
                    void DryScan()=>q.Button("Verify shutter-closed synchronized scan",d.dryScanButton,d.DryScan,()=>d.calibrationText.text.Contains("Dry scan verified")||d.printButton.interactable);
                    void Restore()
                    {
                        q.Button("Restore native scanner disturbance",d.restoreButton,d.Restore,()=>!d.restoreButton.interactable);
                        q.Button("Reset native scanner latch",d.resetButton,d.Reset,()=>!d.resetButton.interactable);
                    }
                    void Print()=>q.Button("Expose 16 synchronized fields",d.printButton,d.Print,()=>d.statusText.text.StartsWith("EXPOSURE"));
                    void Finish(int gate)
                    {
                        q.Button("Post-exposure bake",d.postBakeButton,d.PostBake,()=>d.developButton.interactable);
                        q.Button("Develop resist",d.developButton,d.Develop,()=>d.rinseButton.interactable);
                        q.Button("Rinse",d.rinseButton,d.Rinse,()=>d.dryButton.interactable);
                        q.Button("Dry",d.dryButton,d.Dry,()=>d.metrologyButton.interactable);
                        if(gate<6)q.ButtonGate("CD and overlay metrology",d.metrologyButton,d.Metrology,gate);
                        else q.Button("Fresh wafer metrology",d.metrologyButton,d.Metrology,()=>d.certifyButton.interactable);
                    }
                    q.Act("Enable 5 V scanner control",d.Power,()=>d.powerButton&&d.powerButton.interactable&&d.statusText.text.StartsWith("Enable 5 V CONTROL"),()=>q.GateProof(1));
                    q.Button("Calibrate wafer preparation",d.calPrepButton,d.CalPrep,()=>!d.calPrepButton.interactable);
                    Load();Prep();q.Gate(2);
                    q.Button("Seat reticle",d.reticleButton,d.Reticle,()=>!d.reticleButton.interactable);
                    q.Button("Home stages",d.homeButton,d.Home,()=>d.calPositionButton.interactable);
                    q.Button("Calibrate interferometer",d.calPositionButton,d.CalPosition,()=>d.alignButton.interactable);
                    Align();
                    q.Button("Enable isolation",d.isolateButton,d.Isolate,()=>!d.isolateButton.interactable);
                    q.Button("Enable synchronization",d.syncButton,d.Sync,()=>d.dryScanButton.interactable);
                    q.ButtonGate("Verify dry motion",d.dryScanButton,d.DryScan,3);
                    q.Button("Enable virtual light",d.lampButton,d.Lamp,()=>d.calDoseButton.interactable);
                    q.Button("Calibrate exposure dose",d.calDoseButton,d.CalDose,()=>d.printButton.interactable);
                    Print();Finish(4);
                    Load();
                    q.Button("Apply nozzle restriction",d.nozzleButton,d.Nozzle,()=>!d.nozzleButton.interactable);
                    q.Button("Observe coating protection",d.coatButton,d.Coat,()=>d.statusText.text.StartsWith("SCANNER SAFETY HOLD · Nozzle")&&!d.contacts[0].IsClosed);
                    Restore();Prep();Align();
                    q.Button("Apply isolation disturbance",d.shakeButton,d.Shake,()=>!d.shakeButton.interactable);
                    q.Button("Observe vibration protection during dry scan",d.dryScanButton,d.DryScan,()=>d.statusText.text.StartsWith("SCANNER SAFETY HOLD · Vibration")&&!d.contacts[0].IsClosed);
                    Restore();
                    q.Button("Apply lens thermal drift",d.lensButton,d.Lens,()=>d.statusText.text.StartsWith("SCANNER SAFETY HOLD · Lens")&&!d.contacts[0].IsClosed);
                    Restore();
                    q.Button("Reacquire focus map",d.focusButton,d.Focus,()=>!d.focusButton.interactable);
                    DryScan();Print();Finish(5);
                    Load();Prep();Align();DryScan();Print();
                    q.Button("Arm live position feedback test",d.armButton,d.Arm,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel74Process.Wires[101],Armed,Tripped);
                    q.Button("Recalibrate restored laser",d.recalButton,d.Recal,()=>!d.recalButton.interactable);
                    q.Button("Re-reference stage",d.referenceButton,d.Reference,()=>d.resetButton.interactable);
                    q.Button("Reset position latch",d.resetButton,d.Reset,()=>!d.resetButton.interactable);
                    Load();Prep();Align();DryScan();Print();Finish(6);
                    q.ButtonGate("Certify scanner recovery",d.certifyButton,d.Certify,6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=240d;
                    return q;
                }
                case 75:
                {
                    var d=NativeMission<SparkLevel75Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.calibrationText||d.pins?.Length!=164||d.contacts?.Length!=1||!d.contacts[0])return null;
                    var q=Q(d,SparkLevel75Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.calibrationText);
                    bool Armed()=>d.statusText.text.StartsWith("Disconnect W067");
                    bool Tripped()=>d.statusText.text.StartsWith("FARADAY FEEDBACK INVALID · reconnect W067")&&!d.contacts[0].IsClosed;
                    void Load()
                    {
                        q.Button("Transfer fresh patterned wafer",d.loadButton,d.Load,()=>d.registerButton.interactable);
                        q.Button("Register mask and angle",d.registerButton,d.Register,()=>d.clampButton.interactable);
                        q.Button("Clamp wafer",d.clampButton,d.Clamp,()=>!d.clampButton.interactable);
                    }
                    void Profile()=>q.Button("Requalify native beam profile",d.profileButton,d.Profile);
                    void Implant()=>q.Button("Implant 16 native raster regions",d.implantButton,d.Implant,()=>d.statusText.text.StartsWith("IMPLANTING"));
                    void Finish(int gate)
                    {
                        q.Wait("Verify 16-region raster completion",()=>d.statusText.text.StartsWith("Wait for blanking, then UNLOAD."));
                        q.Button("Unload verified wafer",d.unloadButton,d.Unload,()=>d.activateButton.interactable);
                        q.Button("Thermal activation",d.activateButton,d.Activate,()=>d.depthButton.interactable);
                        q.Button("Verify depth",d.depthButton,d.Depth,()=>!d.depthButton.interactable);
                        if(gate<6)q.ButtonGate("Verify sheet resistance",d.sheetButton,d.Sheet,gate);
                        else q.Button("Verify fresh sheet resistance",d.sheetButton,d.Sheet,()=>d.certifyButton.interactable);
                    }
                    void Fault(string label,Button button,Action action,string fault)
                    {
                        q.Button(label,button,action,()=>d.statusText.text.StartsWith("BEAMLINE SAFETY HOLD · "+fault)&&!d.contacts[0].IsClosed);
                        q.Button("Restore protected beamline",d.restoreButton,d.Restore,()=>!d.restoreButton.interactable);
                        q.Button("Reset native "+fault+" safety",d.resetButton,d.Reset,()=>!d.resetButton.interactable);
                    }
                    q.Act("Enable 5 V implantation control",d.Power,()=>d.powerButton&&d.powerButton.interactable&&d.statusText.text.StartsWith("Enable 5 V CONTROL"),()=>q.GateProof(1));
                    q.Button("Calibrate vacuum",d.calVacButton,d.CalVac,()=>!d.calVacButton.interactable);
                    q.Button("Start backing pump",d.backButton,d.Back,()=>!d.backButton.interactable);
                    q.Button("Start turbo",d.turboButton,d.Turbo,()=>!d.turboButton.interactable);
                    q.Button("Enable cooling",d.coolingButton,d.Cooling,()=>!d.coolingButton.interactable);
                    q.Button("Enable neutralization",d.neutralButton,d.Neutral,()=>!d.neutralButton.interactable);
                    Load();q.Gate(2);
                    q.Button("Enable beam source",d.sourceOnButton,d.SourceOn,()=>d.calAnalyzerButton.interactable);
                    q.Button("Calibrate analyzer",d.calAnalyzerButton,d.CalAnalyzer,()=>d.tuneButton.interactable);
                    q.Button("Tune species",d.tuneButton,d.Tune,()=>d.energyButton.interactable);
                    q.Button("Enable energy control",d.energyButton,d.Energy,()=>d.focusButton.interactable);
                    q.Button("Focus beam",d.focusButton,d.Focus,()=>d.profileButton.interactable);
                    q.Button("Qualify beam profile",d.profileButton,d.Profile,()=>d.calCupButton.interactable);
                    q.ButtonGate("Calibrate Faraday cup",d.calCupButton,d.CalCup,3);
                    Implant();Finish(4);
                    Fault("Apply analyzer drift",d.analyzerDriftButton,d.AnalyzerDrift,"Analyzer");Profile();
                    Fault("Apply focus error",d.focusFaultButton,d.FocusFault,"Focus");Profile();
                    Load();Implant();
                    Fault("Interrupt native charge neutralization",d.neutralFaultButton,d.NeutralFault,"Charge");
                    q.Button("Discard interrupted wafer",d.unloadButton,d.Unload,()=>d.loadButton.interactable);
                    Profile();Load();Implant();Finish(5);
                    Load();Implant();
                    q.Button("Arm Faraday feedback interruption",d.armButton,d.Arm,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel75Process.Wires[66],Armed,Tripped);
                    q.Button("Recalibrate restored cup",d.recalButton,d.Recal,()=>d.verifyButton.interactable);
                    q.Button("Verify fresh protected flow",d.verifyButton,d.Verify,()=>d.resetButton.interactable);
                    q.Button("Reset native feedback latch",d.resetButton,d.Reset,()=>!d.resetButton.interactable);
                    q.Button("Discard interrupted wafer",d.unloadButton,d.Unload,()=>d.loadButton.interactable);
                    Profile();Load();Implant();Finish(6);
                    q.ButtonGate("Certify beamline recovery",d.certifyButton,d.Certify,6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=240d;
                    return q;
                }
                case 76:
                {
                    var d=NativeMission<SparkLevel76Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.calibrationText||d.pins?.Length!=170||d.contacts?.Length!=1||!d.contacts[0])return null;
                    var q=Q(d,SparkLevel76Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.calibrationText);
                    bool Armed()=>d.statusText.text.StartsWith("Disconnect W076");
                    bool Tripped()=>d.statusText.text.StartsWith("REFERENCE POTENTIAL INVALID · reconnect W076")&&!d.contacts[0].IsClosed;
                    void Load()
                    {
                        q.Button("Transfer fresh conductive-seed wafer",d.loadButton,d.Load,()=>d.seedButton.interactable);
                        q.Button("Verify seed and barrier",d.seedButton,d.Seed,()=>!d.seedButton.interactable);
                        q.Button("Prewet trenches",d.prewetButton,d.Prewet,()=>d.clampButton.interactable);
                        q.Button("Clamp wafer",d.clampButton,d.Clamp,()=>!d.clampButton.interactable);
                    }
                    void Zones()=>q.Button("Qualify anode distribution",d.zonesButton,d.Zones,()=>!d.zonesButton.interactable);
                    void Plate()=>q.Button("Start reference-controlled plating",d.plateButton,d.Plate,()=>d.stopButton.interactable);
                    void Finish(int gate)
                    {
                        q.Wait("Verify native fill and charge endpoint",()=>d.statusText.text.StartsWith("Wait for current rundown, then UNLOAD."));
                        q.Button("Unload plated wafer",d.unloadButton,d.Unload,()=>d.rinseButton.interactable);
                        q.Button("Rinse",d.rinseButton,d.Rinse,()=>d.dryButton.interactable);
                        q.Button("Dry",d.dryButton,d.Dry,()=>d.inspectButton.interactable);
                        q.Button("Verify fill and void metrology",d.inspectButton,d.Inspect,()=>d.electricalButton.interactable);
                        if(gate<6)q.ButtonGate("Verify isolated test structure",d.electricalButton,d.Electrical,gate);
                        else q.Button("Verify fresh electrical test",d.electricalButton,d.Electrical,()=>d.certifyButton.interactable);
                    }
                    void Fault(string label,Button button,Action action,string fault)
                    {
                        q.Button(label,button,action,()=>d.statusText.text.StartsWith("PLATING SAFETY HOLD · "+fault)&&!d.contacts[0].IsClosed);
                        q.Button("Restore bath or contact",d.restoreButton,d.Restore,()=>!d.restoreButton.interactable);
                        q.Button("Reset native "+fault+" protection",d.resetButton,d.Reset,()=>!d.resetButton.interactable);
                        q.Button("Discard test wafer",d.unloadButton,d.Unload,()=>d.loadButton.interactable);
                        Load();Zones();Plate();
                    }
                    q.Act("Enable 5 V plating control",d.Power,()=>d.powerButton&&d.powerButton.interactable&&d.statusText.text.StartsWith("Enable 5 V CONTROL"),()=>q.GateProof(1));
                    q.Button("Calibrate flow",d.calFlowButton,d.CalFlow,()=>!d.calFlowButton.interactable);
                    q.Button("Start circulation",d.pumpButton,d.Pump,()=>!d.pumpButton.interactable);
                    q.Button("Enable filtration",d.filterButton,d.Filter,()=>!d.filterButton.interactable);
                    q.Button("Enable degassing",d.degasButton,d.Degas,()=>!d.degasButton.interactable);
                    q.Button("Enable temperature control",d.heatButton,d.Heat,()=>!d.heatButton.interactable);
                    q.Button("Enable virtual additive dosing",d.doseButton,d.Dose,()=>!d.doseButton.interactable);
                    Load();q.Gate(2);
                    q.Button("Calibrate current",d.calCurrentButton,d.CalCurrent,()=>d.waveformButton.interactable);
                    q.Button("Calibrate reference electrode",d.calRefButton,d.CalRef);
                    q.Button("Set waveform",d.waveformButton,d.Waveform,()=>d.zonesButton.interactable);
                    Zones();Plate();q.Gate(3);Finish(4);
                    Load();Plate();
                    Fault("Apply contact defect",d.contactFaultButton,d.ContactFault,"Contact");
                    Fault("Apply flow restriction",d.flowFaultButton,d.FlowFault,"Flow");
                    Fault("Apply additive deviation",d.additiveFaultButton,d.AdditiveFault,"Additive");
                    Finish(5);
                    Load();Plate();
                    q.Button("Arm reference potential feedback test",d.armButton,d.Arm,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel76Process.Wires[75],Armed,Tripped);
                    q.Button("Recalibrate reference electrode",d.recalButton,d.Recal,()=>d.verifyButton.interactable);
                    q.Button("Verify fresh idle potential",d.verifyButton,d.Verify,()=>!d.verifyButton.interactable);
                    q.Button("Reset reference protection",d.resetButton,d.Reset,()=>!d.resetButton.interactable);
                    q.Button("Discard interrupted wafer",d.unloadButton,d.Unload,()=>d.loadButton.interactable);
                    Load();Zones();Plate();Finish(6);
                    q.ButtonGate("Certify recovered plating",d.certifyButton,d.Certify,6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=240d;
                    return q;
                }
                case 77:
                {
                    var d=NativeMission<SparkLevel77Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.calibrationText||d.pins?.Length!=176||d.contacts?.Length!=1||!d.contacts[0])return null;
                    var q=Q(d,SparkLevel77Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.calibrationText);
                    bool Armed()=>d.statusText.text.StartsWith("Slow-motion test · select Undo Last Wire to disconnect W055.");
                    bool Tripped()=>d.statusText.text.StartsWith("BARRIER OPTICAL FEEDBACK INVALID · reconnect W055")&&!d.contacts[0].IsClosed;
                    void Load()
                    {
                        q.Button("Transfer fresh damascene wafer",d.loadButton,d.Load,()=>d.inspectButton.interactable);
                        q.Button("Inspect incoming film",d.inspectButton,d.Inspect,()=>!d.inspectButton.interactable);
                    }
                    void Stations()
                    {
                        q.Button("Bulk copper removal",d.bulkButton,d.Bulk,()=>d.stopButton.interactable);
                        q.Button("Transfer to soft landing",d.transferBButton,d.TransferB,()=>d.softButton.interactable);
                        q.Button("Soft landing polish",d.softButton,d.Soft,()=>d.stopButton.interactable);
                        q.Button("Transfer to barrier clearing",d.transferCButton,d.TransferC,()=>d.barrierButton.interactable);
                        q.Button("Barrier clearing polish",d.barrierButton,d.Barrier,()=>d.stopButton.interactable);
                    }
                    void Unload()
                    {
                        q.Wait("Verify native barrier endpoint",()=>d.calibrationText.text.Contains("Station C endpoint verified."));
                        q.Button("Unload after carrier retracts",d.unloadButton,d.Unload,()=>d.brushButton.interactable);
                    }
                    void Finish(int gate)
                    {
                        q.Button("Brush clean under protection",d.brushButton,d.Brush,()=>d.megaButton.interactable);
                        q.Button("Megasonic cleaning",d.megaButton,d.Mega,()=>d.rinseButton.interactable);
                        q.Button("Rinse",d.rinseButton,d.Rinse,()=>d.dryButton.interactable);
                        q.Button("Spin dry",d.dryButton,d.Dry,()=>d.geometryButton.interactable);
                        q.Button("Verify surface geometry",d.geometryButton,d.Geometry,()=>d.electricalButton.interactable);
                        if(gate<6)q.ButtonGate("Verify via and dielectric isolation",d.electricalButton,d.Electrical,gate);
                        else q.Button("Verify fresh wafer isolation",d.electricalButton,d.Electrical,()=>d.certifyButton.interactable);
                    }
                    void Recalibrate()
                    {
                        q.Button("Recalibrate dual optical channels",d.recalButton,d.Recal,()=>d.verifyButton.interactable);
                        q.Button("Verify fresh spectral evidence",d.verifyButton,d.Verify,()=>!d.verifyButton.interactable);
                    }
                    void Reset()=>q.Button("Reset native CMP safety",d.resetButton,d.Reset,()=>!d.resetButton.interactable);
                    void Discard()=>q.Button("Discard interrupted wafer",d.unloadButton,d.Unload,()=>d.loadButton.interactable);
                    q.Act("Enable 5 V triple-station control",d.Power,()=>d.powerButton&&d.powerButton.interactable&&d.statusText.text.StartsWith("Enable 5 V CONTROL"),()=>q.GateProof(1));
                    q.Button("Enable station fluids",d.flowButton,d.Flow,()=>!d.flowButton.interactable);
                    q.Button("Enable drives",d.drivesButton,d.Drives,()=>!d.drivesButton.interactable);
                    q.Button("Inspect and condition pads",d.padsButton,d.Pads,()=>!d.padsButton.interactable);
                    q.Button("Calibrate copper sensing",d.calCuButton,d.CalCu,()=>!d.calCuButton.interactable);
                    q.Button("Calibrate barrier sensing",d.calBarrierButton,d.CalBarrier);
                    q.Button("Enable wafer protection",d.protectButton,d.Protect,()=>!d.protectButton.interactable);
                    Load();q.Gate(2);Stations();q.Gate(3);Unload();Finish(4);
                    Load();Stations();
                    q.Button("Apply viewport fouling",d.foulButton,d.Foul,()=>d.statusText.text.StartsWith("RESTORE the fouled viewport.")&&!d.contacts[0].IsClosed);
                    q.Button("Restore viewport",d.restoreButton,d.Restore,()=>!d.restoreButton.interactable);
                    Recalibrate();Reset();Discard();Load();Stations();
                    q.Button("Apply selectivity disturbance",d.driftButton,d.Drift,()=>d.statusText.text.StartsWith("CMP SAFETY HOLD · Selectivity")&&!d.contacts[0].IsClosed);
                    q.Button("Restore virtual fluid",d.restoreButton,d.Restore,()=>!d.restoreButton.interactable);
                    Reset();Discard();Load();Stations();Unload();
                    q.Button("Apply native corrosion disturbance",d.corrodeButton,d.Corrode,()=>d.statusText.text.StartsWith("CMP SAFETY HOLD · Corrosion")&&!d.contacts[0].IsClosed);
                    q.Button("Restore wafer protection",d.restoreButton,d.Restore,()=>!d.restoreButton.interactable);
                    Reset();Load();Stations();Unload();Finish(5);
                    Load();Stations();
                    q.Button("Arm barrier optical feedback test",d.armButton,d.Arm,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel77Process.Wires[54],Armed,Tripped);
                    Recalibrate();Reset();Discard();Load();Stations();Unload();Finish(6);
                    q.ButtonGate("Certify recovered copper finishing",d.certifyButton,d.Certify,6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=240d;
                    return q;
                }
                case 78:
                {
                    var d=NativeMission<SparkLevel78Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.calibrationText||d.pins?.Length!=182||d.contacts?.Length!=1||!d.contacts[0])return null;
                    var q=Q(d,SparkLevel78Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.calibrationText);
                    bool Armed()=>d.statusText.text.StartsWith("Slow-motion stress test · select OPEN W083");
                    bool Tripped()=>d.statusText.text.StartsWith("LEAKAGE FEEDBACK INVALID · reconnect W083")&&!d.contacts[0].IsClosed;
                    void Load()
                    {
                        q.Button("Transfer fresh dielectric wafer",d.loadButton,d.Load,()=>d.inspectButton.interactable);
                        q.Button("Inspect copper surface",d.inspectButton,d.Inspect,()=>d.prepButton.interactable);
                        q.Button("Prepare copper surface",d.prepButton,d.Prep,()=>d.calibrationText.text.Contains("Incoming copper surface ready for capping."));
                    }
                    void Cap()=>q.Button("Deposit cap",d.capButton,d.Cap,()=>d.stopButton.interactable);
                    void CapInspect()=>q.Button("Validate cap continuity",d.capInspectButton,d.CapInspect,()=>!d.capInspectButton.interactable&&!d.statusText.text.StartsWith("PROTECTION LATCHED"));
                    void Film()=>q.Button("Deposit low-k film",d.lowKButton,d.LowK,()=>d.stopButton.interactable);
                    void Cure()=>q.Button("Run UV cure",d.cureButton,d.Cure,()=>d.stopButton.interactable);
                    void Screen()
                    {
                        q.Button("Verify film metrology",d.metroButton,d.Metro,()=>d.stressButton.interactable);
                        q.Button("Screen protected coupon",d.stressButton,d.Stress,()=>d.stopButton.interactable);
                    }
                    void FullBatch(){Load();Cap();CapInspect();Film();Cure();Screen();}
                    void Fault(string label,Button button,Action action,string fault)
                    {
                        q.Button(label,button,action,()=>d.statusText.text.StartsWith("PROTECTION LATCHED · "+fault)&&!d.contacts[0].IsClosed);
                        q.Button("Restore process conditions",d.restoreButton,d.Restore,()=>!d.restoreButton.interactable);
                        q.Button("Reset native protection",d.resetButton,d.Reset,()=>!d.resetButton.interactable);
                        q.Button("Discard interrupted wafer",d.discardButton,d.Discard,()=>d.loadButton.interactable);
                    }
                    q.Act("Enable 5 V dielectric control",d.Power,()=>d.powerButton&&d.powerButton.interactable&&d.statusText.text.StartsWith("Enable 5 V CONTROL"),()=>q.GateProof(1));
                    q.Button("Start vacuum",d.pumpButton,d.Pump,()=>d.loadButton.interactable);
                    q.Button("Calibrate gas",d.calGasButton,d.CalGas,()=>d.calibrationText.text.Contains("Virtual MFC references calibrated."));
                    q.Button("Calibrate RF",d.calRfButton,d.CalRf,()=>d.calibrationText.text.Contains("RF matching reference locked."));
                    q.Button("Calibrate electrometer",d.calMeterButton,d.CalMeter,()=>d.calibrationText.text.Contains("Electrometer zero established."));
                    // Preparation is the last commissioning requirement; use the gate
                    // rather than a transient event that an objective award can replace.
                    q.Button("Transfer initial wafer",d.loadButton,d.Load,()=>d.inspectButton.interactable);
                    q.Button("Inspect initial wafer",d.inspectButton,d.Inspect,()=>d.prepButton.interactable);
                    q.ButtonGate("Prepare initial wafer",d.prepButton,d.Prep,2);
                    Cap();q.ButtonGate("Qualify cap continuity",d.capInspectButton,d.CapInspect,3);
                    Film();Cure();Screen();q.Gate(4);
                    Load();Cap();Fault("Apply cap flow imbalance",d.gasFaultButton,d.GasFault,"Gas");
                    Load();Cap();CapInspect();Film();Fault("Apply RF charge disturbance",d.chargeFaultButton,d.ChargeFault,"Charge");
                    Load();Cap();CapInspect();Film();Cure();Fault("Apply UV shutter disturbance",d.uvFaultButton,d.UvFault,"UV");
                    FullBatch();q.Gate(5);
                    FullBatch();
                    q.Button("Arm coupon feedback test",d.armButton,d.Arm,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel78Process.Wires[82],Armed,Tripped);
                    q.Button("Recalibrate electrometer at zero field",d.calMeterButton,d.CalMeter,()=>d.verifyButton.interactable);
                    q.Button("Verify fresh leakage samples",d.verifyButton,d.Verify,()=>d.resetButton.interactable);
                    q.Button("Reset leakage protection",d.resetButton,d.Reset,()=>!d.resetButton.interactable);
                    q.Button("Discard interrupted coupon",d.discardButton,d.Discard,()=>d.loadButton.interactable);
                    FullBatch();q.ButtonGate("Certify fresh wafer and coupon",d.certifyButton,d.Certify,6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=180d;
                    return q;
                }
                case 79:
                {
                    var d=NativeMission<SparkLevel79Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.calibrationText||d.pins?.Length!=188||d.contacts?.Length!=1||!d.contacts[0])return null;
                    var q=Q(d,SparkLevel79Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.calibrationText);
                    bool Armed()=>d.statusText.text.StartsWith("Slow-motion approach · select OPEN W037");
                    bool Tripped()=>d.statusText.text.StartsWith("LASER FEEDBACK INVALID · reconnect W037")&&!d.contacts[0].IsClosed;
                    void Base()
                    {
                        q.Button("Transfer fresh base wafer",d.waferButton,d.Wafer,()=>d.inspectButton.interactable);
                        q.Button("Inspect incoming surfaces",d.inspectButton,d.Inspect,()=>d.prepButton.interactable);
                        q.Button("Activate clean surfaces",d.prepButton,d.Prep,()=>d.loadButton.interactable);
                    }
                    void Load()=>q.Button("Transfer known-good chiplet",d.loadButton,d.Load,()=>d.alignButton.interactable);
                    void Align()=>q.Button("Align six axes",d.alignButton,d.Align,()=>d.stopButton.interactable);
                    void Approach()=>q.Button("Approach measured contact gap",d.approachButton,d.Approach,()=>d.stopButton.interactable);
                    void Grow()=>q.Button("Grow controlled bond front",d.growButton,d.Grow,()=>d.stopButton.interactable);
                    void Chip(int i)
                    {
                        Load();Align();Approach();Grow();
                        q.Button("Inspect acoustic and IR interface "+i,d.scanButton,d.Scan,()=>d.detailText.text.Contains("SCANNED "+i+"/4"));
                    }
                    void FullBatch(int gate)
                    {
                        for(int i=1;i<=4;i++)Chip(i);
                        q.Button("Consolidate four interfaces",d.annealButton,d.Anneal,()=>d.testButton.interactable);
                        if(gate<6)q.ButtonGate("Verify electrical network",d.testButton,d.Test,gate);
                        else q.Button("Verify fresh electrical network",d.testButton,d.Test,()=>d.certifyButton.interactable);
                    }
                    void Fault(string label,Button button,Action action,string fault)
                    {
                        q.Button(label,button,action,()=>d.statusText.text.StartsWith("PROTECTION LATCHED · "+fault)&&!d.contacts[0].IsClosed);
                        q.Button("Correct disturbance",d.restoreButton,d.Restore,()=>!d.restoreButton.interactable);
                        q.Button("Reset native protection",d.resetButton,d.Reset,()=>!d.resetButton.interactable);
                        q.Button("Quarantine interrupted assembly",d.discardButton,d.Discard,()=>d.waferButton.interactable);
                    }
                    q.Act("Enable 5 V bonding control",d.Power,()=>d.powerButton&&d.powerButton.interactable&&d.statusText.text.StartsWith("Enable 5 V CONTROL"),()=>q.GateProof(1));
                    q.Button("Home motion",d.homeButton,d.Home,()=>d.cameraButton.interactable);
                    q.Button("Calibrate registration cameras",d.cameraButton,d.Camera,()=>d.calibrationText.text.Contains("Two-camera registration and fiducial agreement verified."));
                    q.Button("Calibrate laser",d.laserButton,d.Laser,()=>d.waferButton.interactable);
                    Base();q.Gate(2);FullBatch(4);
                    Base();Load();Align();Fault("Apply vision drift",d.driftButton,d.Drift,"Vision");
                    q.Button("Recalibrate cameras",d.cameraButton,d.Camera,()=>d.calibrationText.text.Contains("Two-camera registration and fiducial agreement verified."));
                    Base();Load();Align();Approach();Fault("Apply chuck anomaly",d.chuckButton,d.Chuck,"Chuck");
                    Base();Load();Align();Approach();Grow();Fault("Apply particle disturbance",d.particleButton,d.Particle,"Particle");
                    Base();FullBatch(5);
                    Base();Load();Align();Approach();
                    q.Button("Arm laser feedback test",d.armButton,d.Arm,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel79Process.Wires[36],Armed,Tripped);
                    q.Button("Rehome fine axes",d.homeButton,d.Home,()=>d.laserButton.interactable);
                    q.Button("Recalibrate feedback at home",d.laserButton,d.Laser,()=>d.verifyButton.interactable);
                    q.Button("Verify fresh laser feedback",d.verifyButton,d.Verify,()=>d.resetButton.interactable);
                    q.Button("Reset native motion protection",d.resetButton,d.Reset,()=>!d.resetButton.interactable);
                    q.Button("Quarantine interrupted assembly",d.discardButton,d.Discard,()=>d.waferButton.interactable);
                    Base();FullBatch(6);
                    q.ButtonGate("Certify bonding recovery",d.certifyButton,d.Certify,6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=240d;
                    return q;
                }
                case 80:
                {
                    var d=NativeMission<SparkLevel80Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.calibrationText||d.pins?.Length!=194||d.contacts?.Length!=1||!d.contacts[0])return null;
                    var q=Q(d,SparkLevel80Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.calibrationText);
                    bool Armed()=>d.statusText.text.StartsWith("Live fault test · select OPEN W078");
                    bool Tripped()=>d.statusText.text.StartsWith("RX POWER FEEDBACK INVALID · reconnect W078")&&!d.contacts[0].IsClosed;
                    void Link()
                    {
                        q.Button("Enable protected optical source",d.sourceButton,d.Source,()=>d.tuneAButton.interactable);
                        q.Button("Tune ring A",d.tuneAButton,d.TuneA,()=>!d.tuneAButton.interactable);
                        q.Button("Tune ring B",d.tuneBButton,d.TuneB,()=>!d.tuneBButton.interactable);
                        q.Button("Tune ring C",d.tuneCButton,d.TuneC,()=>!d.tuneCButton.interactable);
                        q.Button("Tune ring D",d.tuneDButton,d.TuneD,()=>d.compButton.interactable);
                        q.Button("Enable adjacent heater compensation",d.compButton,d.Comp,()=>d.spectrumButton.interactable);
                        q.Button("Verify four carrier positions",d.spectrumButton,d.Spectrum,()=>d.budgetButton.interactable);
                        q.Button("Verify optical budget",d.budgetButton,d.Budget,()=>d.receiverButton.interactable);
                        q.Button("Enable receiver clocks",d.receiverButton,d.Receiver,()=>d.sendButton.interactable);
                        q.Button("Send four chiplet streams",d.sendButton,d.Send,()=>d.fecButton.interactable);
                        q.Button("Enable FEC and wait for fresh samples",d.fecButton,d.Fec,()=>d.testButton.interactable);
                    }
                    void Fault(string label,Button button,Action action,string fault)
                    {
                        q.Button(label,button,action,()=>d.statusText.text.StartsWith("PROTECTION LATCHED · "+fault)&&!d.contacts[0].IsClosed);
                        q.Button("Restore optical disturbance",d.restoreButton,d.Restore,()=>!d.restoreButton.interactable);
                        q.Button("Reset native optical safety",d.resetButton,d.Reset,()=>!d.resetButton.interactable);
                    }
                    q.Act("Enable 5 V photonics controls",d.Power,()=>d.powerButton&&d.powerButton.interactable&&d.statusText.text.StartsWith("Enable 5 V CONTROL"),()=>q.GateProof(1));
                    q.Button("Prove both shutters",d.safetyButton,d.Safety,()=>d.packageButton.interactable);
                    q.Button("Accept chiplet package",d.packageButton,d.Package,()=>d.dockButton.interactable);
                    q.Button("Calibrate optical source",d.calSourceButton,d.CalSource,()=>d.calibrationText.text.Contains("Source temperature, launch and spectral references calibrated."));
                    q.Button("Dock fiber",d.dockButton,d.Dock,()=>!d.dockButton.interactable);
                    q.ButtonGate("Calibrate receiver monitor",d.calRxButton,d.CalRx,2);
                    Link();q.Gate(3);q.ButtonGate("Verify first four-stream run",d.testButton,d.Test,4);
                    Fault("Apply wavelength drift",d.driftButton,d.Drift,"Drift");Link();
                    Fault("Apply heater coupling disturbance",d.thermalButton,d.Thermal,"Thermal");Link();
                    Fault("Apply virtual fiber microbend",d.bendButton,d.Bend,"Bend");Link();
                    q.ButtonGate("Verify second four-stream run",d.testButton,d.Test,5);
                    q.Button("Arm RX feedback test",d.armButton,d.Arm,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel80Process.Wires[77],Armed,Tripped);
                    q.Button("Calibrate restored RX monitor",d.calRxButton,d.CalRx,()=>d.verifyButton.interactable);
                    q.Button("Verify both shutters and fresh RX evidence",d.verifyButton,d.Verify,()=>d.resetButton.interactable);
                    q.Button("Reset protected optical source",d.resetButton,d.Reset,()=>!d.resetButton.interactable);
                    Link();q.Button("Verify fresh four-stream run",d.testButton,d.Test,()=>d.certifyButton.interactable);
                    q.ButtonGate("Certify optical recovery",d.certifyButton,d.Certify,6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=180d;
                    return q;
                }
                case 81:
                {
                    var d=NativeMission<SparkLevel81Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.calibrationText||d.pins?.Length!=200||d.contacts?.Length!=1||!d.contacts[0])return null;
                    var q=Q(d,SparkLevel81Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.calibrationText);
                    bool Armed()=>d.statusText.text.StartsWith("Live W094 test · select OPEN W094");
                    bool Tripped()=>d.statusText.text.StartsWith("SAFE HOLD · EccLink · select DIAGNOSE.")&&!d.contacts[0].IsClosed;
                    void Recover()
                    {
                        q.Button("Diagnose native safe hold",d.diagnoseButton,d.Diagnose,()=>!d.diagnoseButton.interactable);
                        q.Button("Restore and recheck subsystems",d.restoreButton,d.Restore,()=>d.revalidateButton.interactable);
                        q.Button("Verify fresh recovery evidence",d.revalidateButton,d.Revalidate,()=>d.resetButton.interactable);
                        q.Button("Reset safe hold",d.resetButton,d.Reset,()=>!d.resetButton.interactable);
                    }
                    void Fault(string label,Button button,Action action,string fault)
                    {
                        q.Button(label,button,action,()=>d.statusText.text.StartsWith("SAFE HOLD · "+fault+" · select DIAGNOSE.")&&!d.contacts[0].IsClosed);
                        Recover();
                    }
                    q.Act("Enable 5 V mission reliability controls",d.Power,()=>d.powerButton&&d.powerButton.interactable&&d.statusText.text.StartsWith("Enable 5 V CONTROL"),()=>q.GateProof(1));
                    q.Button("Initialize protected memory",d.initButton,d.Init,()=>d.singleButton.interactable);
                    q.Button("Inject single-bit error",d.singleButton,d.Single,()=>d.scrubButton.interactable);
                    q.ButtonGate("Scrub and verify correction",d.scrubButton,d.Scrub,2);
                    q.Button("Verify independent lane vote",d.tmrButton,d.Tmr,()=>d.laneButton.interactable);
                    q.Button("Mask one faulty lane",d.laneButton,d.Lane,()=>d.calibrationText.text.Contains("One faulty lane was detected and masked"));
                    q.Button("Verify watchdog challenges",d.watchButton,d.Watch,()=>!d.watchButton.interactable);
                    q.ButtonGate("Verify optical telemetry",d.opticalButton,d.Optical,3);
                    q.ButtonGate("Complete first protected mission",d.missionButton,d.Mission,4);
                    Fault("Inject double-bit error",d.doubleButton,d.Double,"Memory");
                    Fault("Test common-mode failure",d.commonButton,d.Common,"CommonMode");
                    Fault("Test corrupt and replayed packets",d.packetsButton,d.Packets,"Packet");
                    q.ButtonGate("Complete recovered mission",d.missionButton,d.Mission,5);
                    q.Button("Start feedback-test mission",d.missionButton,d.Mission,()=>d.armButton.interactable);
                    q.Button("Arm heartbeat interruption",d.armButton,d.Arm,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel81Process.Wires[93],Armed,Tripped);
                    Recover();
                    q.Button("Complete fresh mission",d.missionButton,d.Mission,()=>d.certifyButton.interactable);
                    q.ButtonGate("Certify mission reliability",d.certifyButton,d.Certify,6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=180d;
                    return q;
                }
                case 82:
                {
                    var d=NativeMission<SparkLevel82Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||!d.statusText||!d.calibrationText||
                        d.pins?.Length!=206||d.contacts?.Length!=1||!d.contacts[0]||!d.doorSwitch||!d.emergency)return null;
                    var q=Q(d,SparkLevel82Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.calibrationText);
                    // Native L82.Log formats "{elapsed:0.0}s · {message}".
                    // Match the current event, not its timestamp or meter suffix.
                    bool Event(string expected)
                    {
                        string text=d.calibrationText.text??"";
                        const string separator="s · ";
                        int i=text.IndexOf(separator,StringComparison.Ordinal);
                        return (i>=0?text.Substring(i+separator.Length):text)
                            .StartsWith(expected,StringComparison.Ordinal);
                    }
                    bool SafeHold(string fault)=>d.statusText.text.StartsWith("SAFE HOLD · "+fault+" · select DIAGNOSE.",StringComparison.Ordinal)&&!d.contacts[0].IsClosed;
                    bool Armed()=>d.statusText.text.StartsWith("Live W119 test · select OPEN W119",StringComparison.Ordinal);
                    bool Tripped()=>SafeHold("Field");
                    void Conduct(bool baseline=false)
                    {
                        q.Button("Acquire conducted spectrum",d.conductButton,d.Conduct,()=>Event("Conducted emission margin passed.")||
                            baseline&&Event("Conducted scan above the scenario limit."));
                    }
                    void Radiate(bool baseline=false,bool firstQualification=false)
                    {
                        // The official stage 3 award may replace the event in the
                        // same native tick. Accept that authoritative evidence only
                        // for the initial qualification, never a subsequent scan.
                        q.Button("Measure all 72 native antenna poses",d.radiateButton,d.Radiate,()=>
                            firstQualification&&q.GateProof(3)||Event("72 settled antenna poses passed the guarded limit.")||
                            baseline&&Event("72 poses measured. Worst-case radiation is above limit."));
                    }
                    void Near()
                    {
                        q.Button("Map 16 settled E/H probe locations",d.nearButton,d.Near,()=>Event("16 settled XYZ near-field positions mapped"));
                        q.Button("Diagnose measured emissions",d.diagnoseButton,d.Diagnose,()=>Event("Located converter/harness")||Event("Near-field scan identified"));
                    }
                    void ArmRf()
                    {
                        q.Button("Arm RF after native interlock checks",d.armRfButton,d.ArmRf,()=>d.immunityButton.interactable);
                    }
                    void VerifyReset()
                    {
                        q.Button("Verify fresh field and isolation evidence",d.verifyButton,d.Verify,()=>d.resetButton.interactable);
                        q.Button("Explicit native RF safety reset",d.resetButton,d.Reset,()=>!d.resetButton.interactable&&Event("Explicit RF safety reset"));
                    }
                    q.Act("Enable native chamber 5 V controls",d.Power,()=>d.powerButton&&d.powerButton.interactable&&d.statusText.text.StartsWith("Enable 5 V CONTROL"),()=>q.GateProof(1));
                    q.Button("Close chamber and prove actual interlock",d.doorButton,d.Door,()=>d.doorSwitch.IsClosed&&d.calMotionButton.interactable);
                    q.Button("Calibrate table, mast and XYZ probe",d.calMotionButton,d.CalMotion,()=>d.calEmiButton.interactable);
                    q.Button("Calibrate spectrum receiver and clamps",d.calEmiButton,d.CalEmi,()=>Event("Spectrum reference, receiver and conducted clamps calibrated."));
                    q.ButtonGate("Calibrate trusted field probe",d.calFieldButton,d.CalField,2);
                    Conduct(true);Radiate(true);Near();
                    q.Button("Repair harness and ferrite",d.harnessButton,d.Harness,()=>Event("Rerouting shielded harness"));
                    q.Button("Compress shield gasket",d.gasketButton,d.Gasket,()=>Event("Compressing shield gasket"));
                    q.Button("Install LC feedthrough filter",d.filterButton,d.Filter,()=>Event("Fitting LC and feedthrough network"));
                    q.Button("Fit protected sensor filter",d.sensorButton,d.Sensor,()=>Event("Fitting sensor filter"));
                    Conduct();Radiate(firstQualification:true);q.Gate(3);ArmRf();
                    q.ButtonGate("Qualify four immunity bands",d.immunityButton,d.Immunity,4);
                    q.Button("Inject common-mode harness disturbance",d.harnessFaultButton,d.HarnessFault,()=>Event("Cable moved into a high common-mode route."));
                    Near();q.Button("Recover diagnosed harness",d.harnessButton,d.Harness,()=>d.seamFaultButton.interactable);
                    q.Button("Inject shield seam gap",d.seamFaultButton,d.SeamFault,()=>Event("Shield seam opened"));
                    Near();q.Button("Recover diagnosed seam",d.gasketButton,d.Gasket,()=>Event("Gasket compression verified."));
                    Conduct();Radiate();ArmRf();
                    q.Button("Start protected exposure for desense trial",d.immunityButton,d.Immunity,()=>d.sensorFaultButton.interactable);
                    q.Button("Inject native RF sensor disturbance",d.sensorFaultButton,d.SensorFault,()=>SafeHold("Sensor"));
                    q.Button("Diagnose sensor protective hold",d.diagnoseButton,d.Diagnose,()=>d.sensorButton.interactable);
                    q.Button("Restore protected sensor path",d.sensorButton,d.Sensor,()=>Event("Fitting sensor filter"));
                    VerifyReset();Conduct();Radiate();ArmRf();
                    q.ButtonGate("Requalify immunity after disturbances",d.immunityButton,d.Immunity,5);
                    ArmRf();
                    q.Button("Start fresh live feedback test",d.immunityButton,d.Immunity,()=>d.armButton.interactable);
                    q.Button("Arm exact W119 field interruption",d.armButton,d.Arm,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel82Process.Wires[118],Armed,Tripped);
                    q.Button("Diagnose field-feedback safety hold",d.diagnoseButton,d.Diagnose,()=>d.calFieldButton.interactable);
                    q.Button("Recalibrate restored field probe",d.calFieldButton,d.CalField,()=>d.verifyButton.interactable);
                    VerifyReset();Conduct();Radiate();ArmRf();
                    q.Button("Qualify fresh four-band evidence",d.immunityButton,d.Immunity,()=>d.certifyButton.interactable);
                    q.ButtonGate("Certify native EMC chamber",d.certifyButton,d.Certify,6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=300d;
                    return q;
                }
                case 83:
                {
                    var d=NativeMission<SparkLevel83Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||d.pins?.Length!=269||d.Stage!=0||
                        !ReviewedButtons(d,d.buttons,"Power TestSafety DeployPort DeployStarboard Home Track PortSweep StarboardSweep Mppt Precharge CloseMain Calibrate Packs Balance Plan StartOrbit Jam Imbalance Burst Diagnose Repair ArmFeedback CheckSafe ResetSafety Emergency"))return null;
                    var q=Q(d,SparkLevel83Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.eventText);
                    var b=d.buttons;
                    bool Event(string s)=>d.eventText&&d.eventText.text.Contains(s);
                    void B(string label,int i,Action action,Func<bool> proof=null)=>q.Button(label,b[i],action,proof);
                    void G(string label,int i,Action action,int gate)=>q.ButtonGate(label,b[i],action,gate);
                    bool Armed()=>d.statusText&&d.statusText.text.Contains("W104 armed");
                    bool Tripped()=>d.FeedbackLatched&&d.FeedbackObserved&&!d.Trusted&&!d.Plant.Running;
                    B("Enable native control network",0,d.Power,()=>b[1].interactable);
                    B("Prove independent undervoltage interlock",1,d.TestSafety,()=>b[11].interactable);
                    G("Calibrate zero and 28 V transducer references",11,d.Calibrate,1);
                    B("Deploy port solar wing",2,d.DeployPort,()=>!b[2].interactable);
                    B("Deploy starboard solar wing",3,d.DeployStarboard,()=>b[4].interactable);
                    B("Home the two gimbals",4,d.Home,()=>b[5].interactable);
                    B("Acquire and track sun",5,d.Track,()=>b[6].interactable);
                    B("Measure port array sweep",6,d.PortSweep,()=>d.Plant.Port.SweepDone);
                    B("Measure starboard array sweep",7,d.StarboardSweep,()=>d.Plant.Starboard.SweepDone);
                    B("Enable native MPPT",8,d.Mppt,()=>b[9].interactable);
                    B("Precharge the bus",9,d.Precharge,()=>b[10].interactable);
                    G("Close native main contactor",10,d.CloseMain,2);
                    B("Commission both battery packs",12,d.Packs,()=>b[13].interactable);
                    G("Balance cells and verify charge/discharge",13,d.Balance,3);
                    B("Schedule mission within measured reserve",14,d.Plan,()=>b[15].interactable);
                    G("Qualify full sunlight/eclipsed orbit",15,d.StartOrbit,4);
                    B("Apply port gimbal disturbance",16,d.Jam,()=>b[19].interactable);
                    B("Diagnose port pointing error",19,d.Diagnose,()=>b[20].interactable);
                    B("Service port actuator",20,d.Repair,()=>b[5].interactable);
                    B("Reacquire solar tracking",5,d.Track,()=>b[17].interactable);
                    B("Inject battery group imbalance",17,d.Imbalance,()=>b[19].interactable);
                    B("Diagnose cell imbalance",19,d.Diagnose,()=>b[20].interactable);
                    B("Restore cell balance",20,d.Repair,()=>Event("Pack B charge reduced"));
                    q.Wait("Wait for healthy packs and orbit reserve",()=>b[15].interactable&&b[18].interactable);
                    B("Schedule eclipse optical surge",18,d.Burst,()=>d.Plant.Running);
                    B("Diagnose measured surge",19,d.Diagnose,()=>b[20].interactable);
                    B("Cap optical burst",20,d.Repair,()=>!d.Plant.Running&&b[15].interactable);
                    G("Qualify orbit after all repairs",15,d.StartOrbit,5);
                    B("Start live feedback test orbit",15,d.StartOrbit,()=>b[21].interactable);
                    B("Arm W104 under native load",21,d.ArmFeedback,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel83Wiring.Wires[SparkLevel83Wiring.Feedback],Armed,Tripped);
                    B("Recalibrate restored bus feedback",11,d.Calibrate,()=>d.Trusted&&b[22].interactable);
                    q.GuardedRetry("Verify independent protection and both healthy packs",d.CheckSafe,
                        ()=>b[22].interactable&&(d.Plant.Bus is >21 and <30.5f)&&d.Plant.A.Healthy&&d.Plant.B.Healthy,
                        ()=>d.SafeChecked&&b[23].interactable);
                    B("Reset native safety",23,d.ResetSafety,()=>!d.FeedbackLatched);
                    G("Qualify fresh full orbit",15,d.StartOrbit,6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=240d;
                    return q;
                }
                case 84:
                {
                    var d=NativeMission<SparkLevel84Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||d.pins?.Length!=275||d.Stage!=0||
                        !ReviewedButtons(d,d.buttons,"Power Safety CalGyro Detumble FindStars Slew Dump Align Run GyroFault WheelFault FlexFault Diagnose Repair Arm CheckSafe ResetSafety Stop ArenaView SocketView CableView"))return null;
                    var q=Q(d,SparkLevel84Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.eventText);
                    var b=d.buttons;
                    bool Event(string s)=>d.eventText&&d.eventText.text.Contains(s);
                    void B(string label,int i,Action action,Func<bool> proof=null)=>q.Button(label,b[i],action,proof);
                    void G(string label,int i,Action action,int gate)=>q.ButtonGate(label,b[i],action,gate);
                    bool Armed()=>d.statusText&&d.statusText.text.Contains("W097 ARMED");
                    bool Tripped()=>d.FeedbackLatched&&d.FeedbackObserved&&d.LinkAtDisconnect&&!d.Trusted&&!d.Plant.Running;
                    void Fault(string label,int i,Action action)
                    {
                        B(label,i,action,()=>b[12].interactable);
                        B("Diagnose live disturbance",12,d.Diagnose,()=>b[13].interactable);
                        B("Service and verify physical recovery",13,d.Repair,()=>Event("Measured disturbance recovered"));
                    }
                    B("Enable native control network",0,d.Power,()=>b[1].interactable);
                    G("Verify motion interlock and complete network",1,d.Safety,1);
                    B("Calibrate gyro",2,d.CalGyro,()=>b[3].interactable);
                    B("Detumble under bounded torque",3,d.Detumble,()=>b[4].interactable);
                    G("Acquire primary star catalogue",4,d.FindStars,2);
                    G("Slew and hold fine attitude",5,d.Slew,3);
                    B("Unload wheel momentum",6,d.Dump,()=>b[7].interactable);
                    B("Align optical boresight",7,d.Align,()=>b[8].interactable);
                    G("Qualify two moving optical ground windows",8,d.Run,4);
                    Fault("Inject gyro bias",9,d.GyroFault);
                    Fault("Inject wheel drive bias",10,d.WheelFault);
                    Fault("Inject solar wing flexibility",11,d.FlexFault);
                    G("Qualify two fresh passes after repairs",8,d.Run,5);
                    B("Start live optical link test",8,d.Run,()=>b[14].interactable);
                    B("Arm W097 in live link window",14,d.Arm,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel84Wiring.Wires[SparkLevel84Wiring.Feedback],Armed,Tripped);
                    B("Reacquire fresh primary stars",4,d.FindStars,()=>b[15].interactable);
                    B("Check calibrated gyro and coarse safe attitude",15,d.CheckSafe,()=>b[16].interactable);
                    B("Reset motion safety",16,d.ResetSafety,()=>!d.FeedbackLatched);
                    G("Qualify final two-pass mission",8,d.Run,6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=240d;
                    return q;
                }
                case 85:
                {
                    var d=NativeMission<SparkLevel85Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||d.pins?.Length!=292||d.Stage!=0||
                        !ReviewedButtons(d,d.buttons,"Power Safety CalNav CalPulse Approach Capture Latch Seal Retreat LidarFault ValveFault LatchFault Diagnose Repair Arm CheckSafe ResetSafety Stop ArenaView SocketView CableView DockView"))return null;
                    var q=Q(d,SparkLevel85Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.eventText);
                    var b=d.buttons;
                    bool Event(string s)=>d.eventText&&d.eventText.text.Contains(s);
                    void B(string label,int i,Action action,Func<bool> proof=null)=>q.Button(label,b[i],action,proof);
                    void G(string label,int i,Action action,int gate)=>q.ButtonGate(label,b[i],action,gate);
                    bool Armed()=>d.statusText&&d.statusText.text.Contains("W123 ARMED");
                    bool Tripped()=>d.FeedbackLatched&&d.FeedbackObserved&&!d.Trusted;
                    void Approach(bool first=false)
                    {
                        B("Advance to 100 m and settle",4,d.Approach,()=>Event("advancing to 100 m")&&b[4].interactable);
                        B("Advance to 30 m and settle",4,d.Approach,()=>Event("advancing to 30 m")&&b[4].interactable);
                        B("Advance to 5 m and settle",4,d.Approach,()=>b[5].interactable&&(first?q.GateProof(3):true));
                        B("Perform compliant soft capture",5,d.Capture,()=>b[6].interactable);
                    }
                    void Retreat()=>B("Undock and return to staging",8,d.Retreat,()=>b[4].interactable||b[10].interactable);
                    void Recover()
                    {
                        B("Diagnose live equipment response",12,d.Diagnose,()=>b[13].interactable);
                        B("Service and verify measured recovery",13,d.Repair,()=>Event("Measured fault cleared"));
                    }
                    void Seal(int gate)
                    {
                        B("Close and verify all six latches",6,d.Latch,()=>b[7].interactable);
                        G("Verify pressure seal and electrical mate",7,d.Seal,gate);
                    }
                    B("Enable native navigation controls",0,d.Power,()=>b[1].interactable);
                    G("Verify independent propulsion permit",1,d.Safety,1);
                    B("Calibrate relative-navigation channels",2,d.CalNav,()=>b[3].interactable);
                    G("Verify finite calibration pulse",3,d.CalPulse,2);
                    Approach(true);Seal(4);
                    B("Inject primary LiDAR dropout",9,d.LidarFault,()=>b[12].interactable);Recover();Retreat();
                    B("Expose stuck lateral valve at staging",10,d.ValveFault,()=>b[12].interactable);Recover();
                    Approach();
                    B("Obstruct one latch",11,d.LatchFault,()=>Event("One latch is obstructed"));
                    B("Command latches to expose unequal travel",6,d.Latch,()=>b[12].interactable);
                    Recover();Retreat();Approach();Seal(5);Retreat();
                    B("Start moving approach for W123 test",4,d.Approach,()=>b[14].interactable);
                    B("Arm W123 during closing motion",14,d.Arm,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel85Wiring.Wires[SparkLevel85Wiring.Feedback],Armed,Tripped);
                    B("Verify independent radar and fresh range-rate",15,d.CheckSafe,()=>b[16].interactable);
                    B("Reset safety hold",16,d.ResetSafety,()=>!d.FeedbackLatched);
                    Retreat();Approach();Seal(6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=240d;
                    return q;
                }
                case 86:
                {
                    var d=NativeMission<SparkLevel86Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||d.pins?.Length!=304||d.Stage!=0||
                        !ReviewedButtons(d,d.buttons,"Power Safety Home Calibrate Trial Isolate Approach Unbolt Grip Extract Fetch Install Fasten Flow EncoderFault FlexFault JawFault Diagnose Repair Arm CheckSafe ResetSafety Stop ArenaView ServiceView CableView"))return null;
                    var q=Q(d,SparkLevel86Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.eventText);
                    var b=d.buttons;
                    bool Event(string s)=>d.eventText&&d.eventText.text.Contains(s);
                    void B(string label,int i,Action action,Func<bool> proof=null)=>q.Button(label,b[i],action,proof);
                    void G(string label,int i,Action action,int gate)=>q.ButtonGate(label,b[i],action,gate);
                    bool Armed()=>d.statusText&&d.statusText.text.Contains("W129 ARMED");
                    bool Tripped()=>d.FeedbackLatched&&d.FeedbackObserved&&!d.Trusted;
                    void StartExchange(bool feedback=false,bool first=false)
                    {
                        B("Isolate and vent coolant",5,d.Isolate,()=>b[6].interactable);
                        B("Approach isolated panel",6,d.Approach,()=>b[7].interactable);
                        B("Release captive fasteners",7,d.Unbolt,()=>b[8].interactable);
                        B("Grip panel and verify load balance",8,d.Grip,()=>b[9].interactable);
                        B("Extract and transport panel",9,d.Extract,()=>feedback?b[19].interactable:
                            b[10].interactable&&(!first||q.GateProof(3)));
                    }
                    void FinishExchange(int gate)
                    {
                        B("Fetch replacement from support",10,d.Fetch,()=>b[11].interactable);
                        B("Seat replacement in truss",11,d.Install,()=>b[12].interactable);
                        B("Torque all fasteners",12,d.Fasten,()=>b[13].interactable);
                        if(gate>0)G("Restore flow and qualify cooling",13,d.Flow,gate);
                        else B("Complete interrupted cooling exchange",13,d.Flow,()=>b[5].interactable);
                    }
                    void Fault(string label,int i,Action action)
                    {
                        B(label,i,action,()=>b[17].interactable);
                        B("Diagnose native physical fault",17,d.Diagnose,()=>b[18].interactable);
                        B("Service and verify measured recovery",18,d.Repair,()=>Event("Repair measured and verified"));
                    }
                    B("Enable robot control rail",0,d.Power,()=>b[1].interactable);
                    G("Prove contact and emergency interlocks",1,d.Safety,1);
                    B("Home traverse and seven axes",2,d.Home,()=>b[3].interactable);
                    B("Calibrate encoder, stereo and wrench",3,d.Calibrate,()=>b[4].interactable);
                    G("Verify unloaded dry path",4,d.Trial,2);
                    StartExchange(first:true);FinishExchange(4);
                    Fault("Inject encoder drift",14,d.EncoderFault);
                    Fault("Inject flexible load excitation",15,d.FlexFault);
                    Fault("Inject asymmetric jaw pressure",16,d.JawFault);
                    StartExchange();FinishExchange(5);
                    StartExchange(feedback:true);
                    B("Arm W129 while loaded panel moves",19,d.Arm,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel86Wiring.Wires[SparkLevel86Wiring.Feedback],Armed,Tripped);
                    B("Compare fresh wrench samples while stationary",20,d.CheckSafe,()=>b[21].interactable);
                    B("Reset native interlock and resume transport",21,d.ResetSafety,()=>!d.FeedbackLatched);
                    FinishExchange(0);StartExchange();FinishExchange(6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=240d;
                    return q;
                }
                case 87:
                {
                    var d=NativeMission<SparkLevel87Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||d.pins?.Length!=316||d.Stage!=0||
                        !ReviewedButtons(d,d.buttons,"Power Safety Calibrate Levitate Precharge LowSpeed Scan Balance Spin Loads Rundown DriftFault HeatFault ImbalanceFault Diagnose Repair Arm CheckSafe ResetSafety Stop ArenaView RotorView CableView SocketView ShowcaseView"))return null;
                    var q=Q(d,SparkLevel87Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.statusText,d.meterText,d.detailText,d.eventText);
                    var b=d.buttons;
                    bool Event(string s)=>d.eventText&&d.eventText.text.Contains(s);
                    void B(string label,int i,Action action,Func<bool> proof=null)=>q.Button(label,b[i],action,proof);
                    void G(string label,int i,Action action,int gate)=>q.ButtonGate(label,b[i],action,gate);
                    bool Armed()=>d.statusText&&d.statusText.text.Contains("W137 ARMED");
                    bool Tripped()=>d.FeedbackLatched&&d.FeedbackObserved&&!d.Trusted;
                    void Lift(bool first=false,bool feedback=false)
                    {
                        B("Levitate on eight bearing coils",3,d.Levitate,()=>b[4].interactable&&(!first||q.GateProof(2)));
                        B("Precharge both rim inverters",4,d.Precharge,()=>b[5].interactable);
                        B("Run supervised low-speed trial",5,d.LowSpeed,()=>feedback?b[16].interactable:b[6].interactable);
                    }
                    void Load(int gate,bool first=false)
                    {
                        B("Acquire low-speed vibration spectrum",6,d.Scan,()=>b[7].interactable);
                        B("Move trim weights and verify balance",7,d.Balance,()=>b[8].interactable);
                        B("Accelerate to measured gravity target",8,d.Spin,()=>b[9].interactable&&(!first||q.GateProof(3)));
                        if(gate>0)G("Qualify essential habitat and rotary loads",9,d.Loads,gate);
                        else B("Apply native mission loads",9,d.Loads,()=>Event("Rotary power, telemetry"));
                    }
                    void Fault(string label,int i,Action action)
                    {
                        B(label,i,action,()=>b[14].interactable);
                        B("Measure fault and command supported stop",14,d.Diagnose,()=>b[15].interactable);
                        B("Repair and verify measured recovery",15,d.Repair,()=>Event("Measured repair complete"));
                    }
                    B("Enable protected control supply",0,d.Power,()=>b[1].interactable);
                    B("Test independent isolation and emergency relay",1,d.Safety,()=>b[2].interactable);
                    G("Calibrate primary, diagnostic and axial gap",2,d.Calibrate,1);
                    Lift(first:true);Load(4,first:true);
                    Fault("Inject primary radial sensor bias",11,d.DriftFault);Lift();Load(0);
                    Fault("Inject amplifier cooling loss",12,d.HeatFault);Lift();Load(0);
                    Fault("Inject synchronous cargo imbalance",13,d.ImbalanceFault);Lift();Load(5);
                    B("Rundown to touchdown support",10,d.Rundown,()=>b[3].interactable);
                    Lift(feedback:true);
                    B("Arm W137 at supervised low speed",16,d.Arm,Armed);
                    FeedbackRecovery(q,d.pins,SparkLevel87Wiring.Wires[SparkLevel87Wiring.Feedback],Armed,Tripped);
                    B("Compare fresh independent gap samples on support",17,d.CheckSafe,()=>b[18].interactable);
                    B("Reset gravity-engine safety",18,d.ResetSafety,()=>!d.FeedbackLatched&&!d.OverspeedLatched);
                    Lift();Load(6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=300d;
                    return q;
                }
                case 88:
                {
                    var d=NativeMission<SparkLevel88Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||d.pins?.Length!=328||d.endpoints?.Length!=328||
                        !d.status||!d.instructions||!d.measurements)return null;
                    var controls=new Dictionary<string,Button>();
                    foreach(string name in "Power Calibrate Run Breakthrough Freeze Leak Repair Arm ResetSafety".Split(' '))
                    {
                        var matches=root.GetComponentsInChildren<Button>(true).Where(x=>ReviewedButton(d,x,name)).ToArray();
                        if(matches.Length!=1)return null;controls.Add(name,matches[0]);
                    }
                    var q=Q(d,SparkLevel88Process.Gates.Length);
                    q.readback=()=>NativeCommissionReadback(m,d.status,d.measurements,d.instructions);
                    bool Ready(string name)=>controls[name]&&controls[name].interactable;
                    bool Message(string text)=>d.instructions.text.StartsWith(text,StringComparison.Ordinal);
                    bool FeedbackLive()=>d.status.text.Contains("W145 LIVE")&&d.status.text.Contains("BACKUP LIVE");
                    bool Armed()=>d.instructions.text.StartsWith(d.endpoints[288]+" → "+d.endpoints[289],StringComparison.Ordinal)&&
                        d.status.text.Contains("164/164 WIRES")&&FeedbackLive();
                    bool Tripped()=>d.status.text.Contains("163/164 WIRES")&&d.status.text.Contains("W145 INVALID")&&d.status.text.Contains("BACKUP LIVE");
                    void Calibrate(Func<bool> proof)=>q.GuardedRetry("Validate healthy atmosphere and both pressure signals",d.Calibrate,
                        ()=>Ready("Calibrate")&&FeedbackLive(),proof);
                    void Fault(string method,Action action)
                    {
                        q.Act("Apply native "+method+" disturbance",action,()=>Ready(method)&&d.CanRun,()=>Message("Disturbance active."));
                        q.GuardedRetry("Repair after measured disturbance",d.Repair,()=>Ready("Repair"),()=>Message("Repair made."));
                        q.Wait("Verify atmosphere recovered and native run enabled",()=>d.CanRun);
                    }
                    void Run(int gate)=>q.Act("Qualify full variable-demand endurance",d.Run,()=>Ready("Run")&&d.CanRun,()=>q.GateProof(gate));
                    // Unlike L83-87, Power toggles the supply itself. The shared
                    // native output dispatch already enabled it, so do not toggle twice.
                    q.Gate(1);Calibrate(()=>q.GateProof(2));q.Gate(3);Run(4);
                    Fault("Breakthrough",d.Breakthrough);Fault("Freeze",d.Freeze);Fault("Leak",d.Leak);Run(5);
                    q.Act("Arm exact primary pressure feedback trial",d.Arm,()=>Ready("Arm")&&FeedbackLive()&&d.CanRun,Armed);
                    FeedbackRecovery(q,d.pins,(288,289),Armed,Tripped);
                    Calibrate(()=>Message("Fresh pressure sample validated."));
                    q.GuardedRetry("Reset native pressure safety",d.ResetSafety,()=>Ready("ResetSafety")&&FeedbackLive(),()=>Message("Pressure control restored."));
                    Run(6);
                    for(int i=0;i<q.steps.Count;i++)q.operationTimeouts[i]=240d;
                    return q;
                }
                case 89:
                {
                    var d=NativeMission<SparkLevel89Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||SparkLevel89Process.Gates.Length!=6)return null;
                    return BuildPairedSignalMission(root,supply,m,d,d.pins,d.endpoints,d.ground,d.secondary,
                        d.status,d.measurements,d.instructions,170,148,131,
                        d.Calibrate,d.Seal,d.Run,d.Repair,d.Arm,d.ResetSafety,
                        new[]{("detector saturation",(Action)d.Saturate),("shield jam",(Action)d.Jam),("storm surge",(Action)d.Surge)},
                        "","Closing the shelter","STORM ","Disturbance active.","PROTECTIVE HOLD","Fresh W149 and independent readings validated.");
                }
                case 90:
                {
                    var d=NativeMission<SparkLevel90Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||SparkLevel90Process.Gates.Length!=6)return null;
                    return BuildPairedSignalMission(root,supply,m,d,d.pins,d.endpoints,d.ground,d.secondary,
                        d.status,d.measurements,d.instructions,176,156,138,
                        d.Calibrate,d.Ignite,d.Run,d.Repair,d.Arm,d.ResetSafety,
                        new[]{("restricted flow",(Action)d.RestrictFlow),("coil overheat",(Action)d.Overheat),("vector deviation",(Action)d.OffsetVector)},
                        "Calibration accepted.","Ignition requested.","DEPARTURE ","A FLOW ","DISCHARGE INHIBITED","Fresh W157 and independent readings validated.",true);
                }
                case 91:
                {
                    var d=NativeMission<SparkLevel91Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||SparkLevel91Process.Gates.Length!=6)return null;
                    return BuildPairedSignalMission(root,supply,m,d,d.pins,d.endpoints,d.ground,d.secondary,
                        d.status,d.measurements,d.instructions,182,162,63,
                        d.Calibrate,d.Acquire,d.Run,d.Repair,d.Arm,d.ResetSafety,
                        new[]{("background increase",(Action)d.RaiseBackground),("clock drift",(Action)d.DriftClock),("ephemeris corruption",(Action)d.CorruptEphemeris)},
                        "Timing calibration recorded.","Acquiring individual photon events","CORRECTION ","BACKGROUND ","BURN INHIBITED","Fresh W163 time reference calibrated.");
                }
                case 92:
                {
                    var d=NativeMission<SparkLevel92Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||SparkLevel92Process.Gates.Length!=6)return null;
                    return BuildPairedSignalMission(root,supply,m,d,d.pins,d.endpoints,d.ground,d.secondary,
                        d.status,d.measurements,d.instructions,188,170,158,
                        d.Calibrate,d.Deploy,d.Run,d.Repair,d.Arm,d.ResetSafety,
                        new[]{("anchor slip",(Action)d.SlipAnchor),("bit stall",(Action)d.StallBit),("seal failure",(Action)d.FailSeal)},
                        "Survey calibrated.","Lander deploying.","CORE RUN ","FOOT A GRIP ","DRILL INHIBITED","Fresh anchor load validated");
                }
                case 93:
                {
                    var d=NativeMission<SparkLevel93Process>(root);
                    if(!d||d.layout!=root||d.source!=supply||SparkLevel93Process.Gates.Length!=6)return null;
                    return BuildPairedSignalMission(root,supply,m,d,d.pins,d.endpoints,d.ground,d.secondary,
                        d.status,d.measurements,d.instructions,194,178,171,
                        d.Calibrate,d.Map,d.Run,d.Repair,d.Arm,d.ResetSafety,
                        new[]{("purge failure",(Action)d.FailPurge),("encoder slip",(Action)d.SlipEncoder),("detector gain drift",(Action)d.DriftGain)},
                        "Transferring the core","Acquiring CT projections","ANALYSIS ","CONTAMINATION ","HEAT INHIBITED","Fresh chamber pressure validated");
                }
                default:return null;
            }
        }
    }
}
