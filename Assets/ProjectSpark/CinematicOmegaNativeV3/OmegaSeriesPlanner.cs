#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using ProjectSpark.Gameplay;
namespace ProjectSpark.CinematicOmega
{
    // Conservative, explicitly bounded candidate rule. Never treats a voltage objective pair as a wire.
    public static class OmegaSeriesPlanner
    {
        static bool Block(string message,out OmegaWireRecipe recipe,out string reason){recipe=null;reason=message;return false;}
        static bool FinitePositive(float x)=>x>0&&!float.IsNaN(x)&&!float.IsInfinity(x);
        public static bool TryPlan(LevelGamePlayManager manager,SparkLevelLayout layout,string revision,out OmegaWireRecipe recipe,out string reason)
        {
            recipe=null;reason="";
            if(!manager||!layout||manager.ActiveLevel!=layout.LevelDefinition||!manager.HasCurrentElectricalEvaluation||manager.IsCompleted||manager.CircuitSystem.ConnectionCount!=0)
                return Block("Typed rule requires a fresh, evaluated, empty native circuit.",out recipe,out reason);
            var level=layout.LevelDefinition;var bindings=layout.SceneBindings;
            if(!bindings||level.LevelNumber!=1||level.SourceCount!=1||level.TargetCount!=1||level.RequireHealthyInstalledResistors||(level.RequiredHealthyResistorIds!=null&&level.RequiredHealthyResistorIds.Length!=0))
                return Block("Only single-source, single-target Level 1 without replacement objectives is supported.",out recipe,out reason);
            var target=level.Targets[0];var src=level.PowerSources[0];
            if(target==null||src==null||!src.IsConfigured||target.Inverted||!(target.Type==SparkLevelTarget.TargetType.LEDOn||target.Type==SparkLevelTarget.TargetType.ComponentPowered||target.Type==SparkLevelTarget.TargetType.ComponentConducting))
                return Block("Unsupported target/source semantics.",out recipe,out reason);
            if(bindings.ResolveLiveTerminal(layout,src.PositiveTerminalId,out var p)!=SparkLevelSceneBindings.TerminalResolution.Resolved||bindings.ResolveLiveTerminal(layout,src.NegativeTerminalId,out var n)!=SparkLevelSceneBindings.TerminalResolution.Resolved||p==n)
                return Block("Source terminals unavailable.",out recipe,out reason);
            var leds=layout.GetComponentsInChildren<SparkLED>(false);var resistors=layout.GetComponentsInChildren<SparkResistor>(false);
            if(leds.Length!=1||resistors.Length!=1)return Block("Requires exactly one live LED and resistor in the layout; shelf/placement operations not guessed.",out recipe,out reason);
            var led=leds[0];var r=resistors[0];
            if(!led.isActiveAndEnabled||!r.isActiveAndEnabled||!led.ElectricalEnabled||!r.ElectricalEnabled||r.IsBurned||!led.AnodeTerminal||!led.CathodeTerminal||!r.TerminalA||!r.TerminalB)
                return Block("LED or resistor unavailable, disabled or damaged.",out recipe,out reason);
            if(!bindings.TryGetComponent(target.TargetComponentId,out var component)||component!=led)
                return Block("Official target is not uniquely bound to the LED component.",out recipe,out reason);
            float voltage=0,limit=float.PositiveInfinity;int sourceCount=0;
            foreach(var b in layout.GetComponentsInChildren<SparkBattery>(false)){
                if(!b.isActiveAndEnabled||!b.IsOutputActive)continue;sourceCount++;
                if(b.PositiveTerminal==p&&b.NegativeTerminal==n)voltage=b.NominalVoltage;
            }
            foreach(var supply in layout.GetComponentsInChildren<SparkPowerSupply>(false)){
                if(!supply.isActiveAndEnabled||!supply.IsOutputActive)continue;sourceCount++;
                if(supply.PositiveTerminal==p&&supply.NegativeTerminal==n){voltage=supply.OutputVoltage;limit=supply.CurrentLimit;}
            }
            if(sourceCount!=1||!FinitePositive(voltage)||!FinitePositive(r.ResistanceOhms)||!FinitePositive(led.MaximumForwardCurrent)||!FinitePositive(r.MaximumPowerWatts)||voltage<=led.ForwardVoltage)
                return Block("No unique supported active source or valid component ratings.",out recipe,out reason);
            // Conservative bound ignores LED drop and positive series resistance. Native solver still owns actual values.
            float maxI=voltage/r.ResistanceOhms;
            if(!FinitePositive(maxI)||maxI>0.9f*led.MaximumForwardCurrent||maxI>0.9f*limit||voltage*maxI>0.9f*r.MaximumPowerWatts)
                return Block("Conservative current/power screening rejected this circuit.",out recipe,out reason);
            SparkTerminal[] from={led.CathodeTerminal,r.TerminalB,p};SparkTerminal[] to={n,led.AnodeTerminal,r.TerminalA};
            var used=new HashSet<SparkTerminal>();var steps=new List<OmegaWireStep>();
            for(int i=0;i<from.Length;i++){
                var a=from[i];var b=to[i];
                if(!a||!b||!used.Add(a)||!used.Add(b)||!a.IsElectricalEnabled||!b.IsElectricalEnabled||!bindings.TryGetTerminalId(a,out string aid)||!bindings.TryGetTerminalId(b,out string bid)||!bindings.TryResolveLivePair(layout,aid,bid,out var aa,out var bb,out _)||aa!=a||bb!=b||!a.CanConnectTo(b,SparkConnectionKind.Wire,SparkConnectionDirection.Bidirectional,out _))
                    return Block("Stable terminal/capacity validation failed for proposed wire "+(i+1),out recipe,out reason);
                steps.Add(new OmegaWireStep{fromId=aid,toId=bid});
            }
            recipe=new OmegaWireRecipe{levelId=level.LevelId,levelRevision=revision,capturedUtc=DateTime.UtcNow.ToString("o"),initialConnections=0,steps=steps.ToArray()};
            return true;
        }
    }
}
#endif
