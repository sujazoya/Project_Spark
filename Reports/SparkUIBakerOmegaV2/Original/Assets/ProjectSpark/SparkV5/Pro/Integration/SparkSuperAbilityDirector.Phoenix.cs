using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using ProjectSpark.Gameplay;
using ProjectSpark.Circuit;
using ProjectSpark.Electrical;
using ProjectSpark.Measurement;
using ProjectSpark.AI.Tutorial;

namespace ProjectSpark.SparkV5.Pro
{
    // Read-only diagnostic layer. No wiring, power, selection or transform writes.
    public sealed partial class SparkSuperAbilityDirector
    {
        const int PhoenixLimit = 64, PhoenixHistoryLimit = 6, PhoenixWireLimit = 256;
        sealed class PhoenixFinding
        {
            public int Priority;
            public string Target, Evidence, Next;
        }
        sealed class PhoenixRecord
        {
            public LevelGamePlayManager Manager;
            public Transform Layout;
            public SparkLevelDefinition Level;
            public Transform Target;
            public int Topology, Solve, Checked, Numerical, Missing, Invalid, Connected;
            public bool GraphOnly, ReviewAvailable, Truncated, CurrentEvaluation, SourceShort, TargetShort, Overload;
            public string PlanNote, Objectives;
            public readonly List<PhoenixFinding> Findings = new List<PhoenixFinding>();
        }
        readonly List<PhoenixRecord> phoenixHistory = new List<PhoenixRecord>(PhoenixHistoryLimit);
        PhoenixRecord phoenixLast;
        static bool PhoenixCommand(string c) => c != null && c.StartsWith("phoenix ", StringComparison.Ordinal);
        static bool PhoenixKnown(string c) => c is "phoenix selected" or "phoenix auto" or "phoenix graph" or "phoenix report" or "phoenix plan" or "phoenix verify" or "phoenix history" or "phoenix clear" or "phoenix repair preview" or "phoenix self test" or "phoenix guardian";
        void PhoenixReset() { phoenixHistory.Clear(); phoenixLast=null; }
        bool PhoenixSame(PhoenixRecord r, LevelGamePlayManager m, Transform layout) => r!=null && r.Manager==m && r.Layout==layout && r.Level==m.ActiveLevel;
        bool PhoenixFresh(PhoenixRecord r, LevelGamePlayManager m, Transform layout) => PhoenixSame(r,m,layout) && r.Topology==m.CircuitSystem.TopologyVersion && r.Solve==PhoenixRevision(m);
        static int PhoenixRevision(LevelGamePlayManager m)
        {
            var s=m.ElectricalSolver;
            return s && !s.IsDirty && !s.IsSolving && s.LatestSolveResult!=null ? s.CompletedSolveRevision : -1;
        }
        string PhoenixBlocker(string c)
        {
            if(!PhoenixKnown(c))return "Unknown PHOENIX command.";
            if(!executive || !isActiveAndEnabled || executive.ExamMode)return "PHOENIX unavailable during examination or inactive AI.";
            if(c=="phoenix guardian" || c=="phoenix self test")return "";
            if(!Allowed || !MotionBodySafe || MotionBusy || OverlordActive || effect!=null || queueRunner!=null || jobs.Count>0 || ownsArm || (arms && arms.IsActive) || (flight && (flight.IsFlying || flight.IsMoving)))return "Safety or native operation lock. Finish current operation; resolve warnings with native controls.";
            if(!ObservationContext(out var m,out var layout))return "Load an active campaign level.";
            if(c=="phoenix selected" && !Selected())return "Select an active level component.";
            if(c=="phoenix report" || c=="phoenix history" || c=="phoenix plan" || c=="phoenix verify" || c=="phoenix repair preview")
            {
                if(!PhoenixSame(phoenixLast,m,layout))return "Run PHOENIX diagnosis in this layout first.";
                if((c=="phoenix plan" || c=="phoenix repair preview") && !PhoenixFresh(phoenixLast,m,layout))return "Evidence revision changed; run diagnosis again.";
                if(c=="phoenix repair preview" && (!hub || !phoenixLast.ReviewAvailable || phoenixLast.Invalid>0 || phoenixLast.Truncated || phoenixLast.Missing==0))return "Requires a complete valid reviewed wire comparison with missing connections.";
            }
            return "";
        }
        static bool PhoenixFinite(double v)=>!double.IsNaN(v)&&!double.IsInfinity(v);
        // 0 = consistent, 1 = discrepancy, -1 = unavailable/invalid. Magnitudes avoid sign-convention assumptions.
        static int PhoenixResistor(double r,double v,double i)
        {
            if(!PhoenixFinite(r)||!PhoenixFinite(v)||!PhoenixFinite(i)||r<=0)return -1;
            double expected=Math.Abs(v)/r, actual=Math.Abs(i);
            if(!PhoenixFinite(expected))return -1;
            return Math.Abs(expected-actual)<=Math.Max(1e-6,.02*Math.Max(expected,actual))?0:1;
        }
        static void PhoenixAdd(PhoenixRecord r,int rank,string target,string evidence,string next)
        { r.Findings.Add(new PhoenixFinding{Priority=rank,Target=target,Evidence=evidence,Next=next}); }
        void PhoenixReadComponent(PhoenixRecord r,SparkElectricalComponent e)
        {
            r.Checked++;
            if(!e.ElectricalEnabled){PhoenixAdd(r,0,e.name,"Electrical model disabled.","Inspect component configuration; not a proven fault.");return;}
            var s=r.Manager.ElectricalSolver;
            if(r.Solve<0 || !s || !s.ElectricalComponents.Contains(e))
            {PhoenixAdd(r,0,e.name,"Current native readings unavailable.","Wait for the native solver; do not infer a fault.");return;}
            var state=e.ElectricalState;
            if(state.Conduction==SparkConductionState.Unknown || !OmniFinite(state.Voltage) || !OmniFinite(state.Current) || !OmniFinite(state.Power))
            {PhoenixAdd(r,0,e.name,"Native state unknown or nonfinite.","Inspect solver and bindings.");return;}
            r.Numerical++;
            if(e is SparkLED led)
            {
                if(led.IsOverCurrent)PhoenixAdd(r,3,e.name,"Native LED overcurrent flag.","Use native power controls; inspect current limiting and approved rating.");
                if(led.IsReverseVoltageExceeded)PhoenixAdd(r,3,e.name,"Native LED reverse limit exceeded.","Inspect polarity using authored terminal bindings.");
            }
            if(e is SparkResistor resistor)
            {
                int result=PhoenixResistor(resistor.ResistanceOhms,state.Voltage,state.Current);
                if(result!=0)PhoenixAdd(r,result==1?2:1,e.name,FormattableString.Invariant($"Resistor model {(result==1?"discrepancy":"invalid rating")} | R={resistor.ResistanceOhms:G6} ohm, V={state.Voltage:G6} V, I={state.Current:G6} A."),"Check model, rating and connectivity; no root cause proven.");
            }
            if(e is SparkSwitch sw && !sw.IsClosed)PhoenixAdd(r,0,e.name,"Switch open (native state).","May be intentional; compare with current objective.");
            if(e is SparkPowerSupply supply && !supply.IsOutputActive)PhoenixAdd(r,0,e.name,"Virtual supply output off.","May be intentional; follow current objective and native power controls.");
        }
        void PhoenixReadGraph(PhoenixRecord r)
        {
            // The native hub performs the existing revision review. No generated or unapproved plan is authorized here.
            if(!hub){r.PlanNote="Native review hub unavailable.";return;}
            var plan=hub.GetNexusConstructionPlan(out string reason);
            var layout=r.Manager.LayoutLoader.ActiveLayout;
            if(!plan || !plan.IsApproved || !plan.HasRevisionReview || !layout || !layout.SceneBindings)
            {r.PlanNote="No usable revision-reviewed plan/bindings: "+(reason??"unavailable");return;}
            if(!plan.Validate(out reason)){r.PlanNote="Reviewed plan invalid: "+reason;return;}
            r.ReviewAvailable=true; r.PlanNote="Reviewed direct connection comparison only; no inference about extra wires or electrical equivalence.";
            if(plan.Wires.Count>PhoenixWireLimit)r.Truncated=true;
            for(int i=0;i<Math.Min(PhoenixWireLimit,plan.Wires.Count);i++)
            {
                var step=plan.Wires[i];
                if(step==null){r.Invalid++;PhoenixAdd(r,2,"Reviewed step "+(i+1),"Missing step data.","Repair authored plan before construction.");continue;}
                string label=step.fromId+" -> "+step.toId;
                if(!layout.SceneBindings.TryResolveLivePair(layout,step.fromId,step.toId,out var a,out var b,out string error))
                {r.Invalid++;PhoenixAdd(r,2,label,"Invalid reviewed terminal pair: "+error,"Resolve exact native bindings; do not guess.");continue;}
                if(r.Manager.CircuitSystem.HasConnectionBetween(a,b))r.Connected++;
                else {r.Missing++;PhoenixAdd(r,1,label,"Reviewed direct connection absent.","Compare mission progress; use native reviewed construction preview if appropriate.");}
            }
        }
        PhoenixRecord PhoenixCapture(LevelGamePlayManager m,Transform layout,Transform target,bool graphOnly)
        {
            var r=new PhoenixRecord{Manager=m,Layout=layout,Level=m.ActiveLevel,Target=target,GraphOnly=graphOnly,Topology=m.CircuitSystem.TopologyVersion,Solve=PhoenixRevision(m)};
            r.CurrentEvaluation=m.HasCurrentElectricalEvaluation;
            r.Objectives=r.CurrentEvaluation?m.SatisfiedTargetCount+"/"+m.ActiveTargetCount:"Awaiting current official evaluation";
            if(r.CurrentEvaluation)
            {
                r.SourceShort=m.SourceShorted;r.TargetShort=m.TargetShorted;r.Overload=m.Overloaded;
                if(r.SourceShort)PhoenixAdd(r,3,"Native evaluator","Source short flag.","Use native safety controls; inspect reviewed supply connections.");
                if(r.TargetShort)PhoenixAdd(r,3,"Native evaluator","Target short flag.","Inspect intended load path using native diagnostics.");
                if(r.Overload)PhoenixAdd(r,3,"Native evaluator","Overload flag.","Use native safety controls; inspect component and supply ratings.");
            }
            if(!graphOnly)
            {
                if(target)
                {
                    var e=target.GetComponentInParent<SparkElectricalComponent>();
                    if(e && e.transform.IsChildOf(layout) && !target.GetComponentInParent<SparkMultimeter>())PhoenixReadComponent(r,e);
                    else PhoenixAdd(r,0,target.name,"No comparable electrical component model.","Use native target inspection or multimeter workflow.");
                }
                else
                {
                    // Snapshot active layout inventory once, bounded evaluation; no Update polling.
                    var components=layout.GetComponentsInChildren<SparkElectricalComponent>(false);
                    r.Truncated=components.Length>PhoenixLimit;
                    foreach(var e in components){if(!e)continue;if(r.Checked>=PhoenixLimit)break;PhoenixReadComponent(r,e);}
                }
            }
            if(!target)PhoenixReadGraph(r);
            else r.PlanNote="Selected-component diagnosis; graph not inspected.";
            r.Findings.Sort((a,b)=>{int c=b.Priority.CompareTo(a.Priority);return c!=0?c:string.CompareOrdinal(a.Target,b.Target);});
            return r;
        }
        static string PhoenixSummary(PhoenixRecord r) => "Level "+r.Level.LevelNumber+" | topology "+r.Topology+" | solve "+(r.Solve<0?"unavailable":r.Solve.ToString())+" | objectives "+r.Objectives+" | models "+r.Checked+", numerical "+r.Numerical+" | reviewed links "+(r.ReviewAvailable?r.Connected+" connected / "+r.Missing+" missing / "+r.Invalid+" invalid":"unavailable")+(r.Truncated?" | BOUNDED / partial coverage":"");
        static string PhoenixReport(PhoenixRecord r,bool planOnly)
        {
            var text=new StringBuilder("PHOENIX "+(planOnly?"recommended investigation":"diagnostic snapshot")+"\n"+PhoenixSummary(r)+"\n"+r.PlanNote);
            int limit=Math.Min(r.Findings.Count,planOnly?8:24);
            for(int i=0;i<limit;i++){var f=r.Findings[i];text.Append("\n").Append(i+1).Append(". [").Append(f.Priority==3?"NATIVE WARNING":f.Priority==2?"DISCREPANCY":f.Priority==1?"CHECK":"INFO").Append("] ").Append(f.Target).Append(": ").Append(f.Evidence).Append(" Next: ").Append(f.Next);}
            if(r.Findings.Count>limit)text.Append("\n").Append(r.Findings.Count-limit).Append(" additional findings omitted from this view.");
            if(r.Findings.Count==0)text.Append("\nNo findings in checked scope; this is not a healthy-circuit certification.");
            return text.Append("\nRead-only evidence; missing connections may be normal unfinished work. No root cause, repair or mission completion is certified.").ToString();
        }
        void PhoenixStore(PhoenixRecord r)
        {
            if(!PhoenixSame(phoenixLast,r.Manager,r.Layout))PhoenixReset();
            phoenixLast=r;if(phoenixHistory.Count>=PhoenixHistoryLimit)phoenixHistory.RemoveAt(0);phoenixHistory.Add(r);
        }
        string PhoenixExecute(string c)
        {
            string block=PhoenixBlocker(c);if(block.Length>0)return block;
            if(c=="phoenix guardian")return "PHOENIX guardian | native warning "+(executive.SuperAbilityWarning?"ACTIVE":"not reported")+" | native operation "+(NativeBusy?"busy":"not reported busy")+" | No automatic power or wiring changes.";
            if(c=="phoenix self test")return PhoenixSelfTest();
            if(!ObservationContext(out var m,out var layout))return "Context unavailable.";
            if(c=="phoenix clear"){PhoenixReset();return "PHOENIX session diagnostics cleared.";}
            if(c=="phoenix report")return (PhoenixFresh(phoenixLast,m,layout)?"Revision matches captured snapshot; not a new measurement.\n":"HISTORICAL / revision changed.\n")+PhoenixReport(phoenixLast,false);
            if(c=="phoenix plan")return PhoenixReport(phoenixLast,true);
            if(c=="phoenix history") {var t=new StringBuilder("Historical PHOENIX snapshots (latest last)");foreach(var r in phoenixHistory)t.Append("\n").Append(PhoenixSummary(r));return t.ToString();}
            if(c=="phoenix repair preview")
            {
                StopPending();
                return "Reviewed native construction preview (may include other approved operations; no repair executed).\n"+hub.ExplainConstruction()+"\nFor physical execution, review the native plan and use its existing Assisted/Auto controls. PHOENIX never starts construction automatically.";
            }
            StopPending();
            PhoenixRecord old=phoenixLast;
            Transform target=c=="phoenix selected"?Selected():c=="phoenix verify"?old.Target:null;
            if(c=="phoenix verify" && !ReferenceEquals(old.Target,null) && (!target || !target.IsChildOf(layout) || !target.gameObject.activeInHierarchy))return "Original target unavailable; select a new target.";
            var next=PhoenixCapture(m,layout,target,c=="phoenix graph" || (c=="phoenix verify" && old.GraphOnly));
            if(!Allowed || !ObservationContext(out var current,out var root) || current!=m || root!=layout || !PhoenixFresh(next,m,layout))return "Context changed during capture; no diagnostic committed.";
            PhoenixStore(next);Trace("PHOENIX captured "+next.Checked+" component models; "+next.Findings.Count+" findings.");
            if(c=="phoenix verify")return "Before: "+PhoenixSummary(old)+"\nAfter: "+PhoenixSummary(next)+"\n"+(old.Solve==next.Solve?"Same solve revision (or both unavailable); no independent solve verified.\n":"Solve revision changed; differences are descriptive, not proof of repair.\n")+PhoenixReport(next,false);
            return PhoenixReport(next,c=="phoenix auto");
        }
        static string PhoenixSelfTest()
        {
            int n=0,total=0;void Check(bool pass){total++;if(pass)n++;}
            Check(PhoenixResistor(330,3.3,.01)==0);Check(PhoenixResistor(330,-3.3,.01)==0);
            Check(PhoenixResistor(330,3.3,.02)==1);Check(PhoenixResistor(1000,0,0)==0);
            Check(PhoenixResistor(0,1,1)==-1);Check(PhoenixResistor(-1,1,1)==-1);
            Check(PhoenixResistor(double.NaN,1,1)==-1);Check(PhoenixResistor(100,double.PositiveInfinity,1)==-1);
            Check(PhoenixResistor(100,1,double.NaN)==-1);Check(PhoenixResistor(100,1,.0101)==0);
            return "PHOENIX resistor classifier self-test: "+n+"/"+total+(n==total?" PASS":" FAIL")+". Does not test native bindings or runtime.";
        }
    }
}
