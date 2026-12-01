using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ProjectSpark.Gameplay;

namespace ProjectSpark.SparkV5.Pro
{
    // Bounded orchestration of existing abilities; never issues native repair or arbitrary movement.
    public sealed partial class SparkSuperAbilityDirector
    {
        Coroutine fusionRoutine;
        string fusionName="", fusionLast="No protocol executed.", fusionStep="";
        readonly Queue<string> fusionLog=new Queue<string>(12);
        bool FusionBusy=>fusionRoutine!=null;
        static bool FusionCommand(string c)=>c!=null&&(c=="fusion"||c.StartsWith("fusion ",StringComparison.Ordinal));
        static string FusionRoute(string goal)
        {
            switch(goal){case "survey":return "phantom";case "diagnose":return "apollo";case "reach":return "atlas";case "design":return "prometheus";case "recover":return "phoenix";case "safety":return "aegis";default:return "";}
        }
        static bool FusionKnown(string p)=>p=="phantom"||p=="apollo"||p=="atlas"||p=="prometheus"||p=="phoenix"||p=="aegis";
        static string FusionDescription(string p)
        {
            switch(p){case "phantom":return "Parallel visual survey, verified recall, then circuit diagnostic capture.";case "apollo":return "Selected component diagnosis (or bounded layout diagnosis), ranked investigation report.";case "atlas":return "Automatic original-hand pose and verified rest, then selected component diagnosis. No grip or transport.";case "prometheus":return "Search preferred component designs, verify top candidate with TRANS, transfer isolated model.";case "phoenix":return "Compare fresh diagnostic capture to previous snapshot, with revision evidence. No physical repair.";case "aegis":return "Read native warning and ownership status. No safety override.";default:return "Unknown protocol.";}
        }
        static bool FusionResolve(string raw,out string protocol,out string request)
        {
            protocol="";request="";if(string.IsNullOrWhiteSpace(raw)||raw.Length>240)return false;
            var t=raw.Trim().Split(new[]{' '},2,StringSplitOptions.RemoveEmptyEntries);
            if(t.Length==0)return false;
            if(t[0]=="auto"){
                if(t.Length!=2)return false;var g=t[1].Split(new[]{' '},2,StringSplitOptions.RemoveEmptyEntries);
                if(g.Length==0)return false;protocol=FusionRoute(g[0]);request=g.Length==2?g[1]:"";
            }else{protocol=t[0];request=t.Length==2?t[1]:"";}
            return FusionKnown(protocol)&&(protocol=="prometheus"||request.Length==0);
        }
        bool FusionIdle=>Allowed&&isActiveAndEnabled&&MotionBodySafe&&!MotionBusy&&effect==null&&queueRunner==null&&jobs.Count==0&&!ownsArm&&(!arms||!arms.IsActive)&&(!flight||(!flight.IsMoving&&!flight.IsFlying));
        string FusionBlocker(string c)
        {
            if(c=="fusion cancel")return FusionBusy?"":"No running fusion protocol.";
            if(!executive||!isActiveAndEnabled||executive.ExamMode)return "Fusion restricted or inactive.";
            if(c=="fusion status"||c=="fusion history"||c=="fusion help"||c=="fusion"||c=="fusion plan"||c=="fusion self test"||c=="fusion aegis")return "";
            if(FusionBusy)return "Fusion owns the sequence; cancel or wait.";
            if(c.StartsWith("fusion plan ",StringComparison.Ordinal))return FusionResolve(c.Substring(12),out _,out _)?"":"Unknown protocol or goal.";
            if(!FusionResolve(c.Substring(7),out var p,out _))return "Use fusion help for supported goals.";
            if(p=="aegis")return "";
            if(!FusionIdle)return "Finish current operation and resolve safety/body locks first.";
            if(p=="prometheus")return "";
            if(!ObservationContext(out var m,out var layout))return "Load an active circuit layout.";
            if(p=="atlas"&&!Selected())return "Select an active level component.";
            if(p=="atlas")return ""; // Native MotionBlocker is rechecked after stopping pending auto inspection.
            if(p=="phoenix"&&!PhoenixSame(phoenixLast,m,layout))return "Capture a PHOENIX baseline in this layout first.";
            return "";
        }
        void FusionRemember(string text){fusionLast=text;if(fusionLog.Count>=12)fusionLog.Dequeue();fusionLog.Enqueue(text);Trace(text);}
        void FusionFinish(bool ok,string text){fusionRoutine=null;fusionName="";fusionStep="";activeMode="";activeTarget=null;stage=ok?"FUSION COMPLETE":"FUSION STOPPED";progress=ok?1:0;FusionRemember((ok?"COMPLETED: ":"NOT COMPLETED: ")+text);status=fusionLast;}
        void FusionCancelState(){if(!FusionBusy)return;StopCoroutine(fusionRoutine);fusionRoutine=null;fusionName="";fusionStep="";FusionRemember("CANCELLED: child cleanup delegated to OMEGA; physical rest/recall not certified.");}
        void FusionReset(){fusionLog.Clear();fusionLast="No protocol executed in this context.";}
        string FusionExecute(string c)
        {
            var block=FusionBlocker(c);if(block.Length>0)return block;
            if(c=="fusion cancel"){CancelOwned();return fusionLast;}
            if(c=="fusion status")
            {
                if(FusionBusy)return fusionName+" | "+fusionStep+" | child: "+stage+" | "+Mathf.RoundToInt(progress*100)+"% child progress";
                if(MotionBusy && motionRecovery && fusionLast.StartsWith("CANCELLED:", StringComparison.Ordinal))
                    return fusionLast+"\nRECOVERING: Original-hand rest remains unverified. "+arms.LastError;
                return fusionLast;
            }
            if(c=="fusion history")return fusionLog.Count==0?"No protocol history.":string.Join("\n",fusionLog.ToArray());
            if(c=="fusion"||c=="fusion help"||c=="fusion plan")return "Manual: fusion phantom / apollo / atlas / prometheus [design requirements] / phoenix / aegis. Auto: fusion auto survey|diagnose|reach|design|recover|safety. Preview: fusion plan <protocol or auto goal>. Explicit request only. No physical repair, construction or power switching.";
            if(c=="fusion self test")return FusionSelfTest();
            if(c.StartsWith("fusion plan ",StringComparison.Ordinal)){FusionResolve(c.Substring(12),out var planned,out var input);return "PREVIEW ONLY / "+planned.ToUpperInvariant()+": "+FusionDescription(planned)+(input.Length>0?" Requirements: "+input:"");}
            FusionResolve(c.Substring(7),out var p,out var request);
            if(p=="aegis")return "AEGIS | Native warning: "+(executive.SuperAbilityWarning?"ACTIVE":"not reported")+" | Native operation: "+(NativeBusy?"busy":"not reported busy")+" | Motion recovery: "+(MotionBusy?"active":"not reported")+" | Body lock: "+(!MotionBodySafe?"active":"not reported")+". Read-only, no safety override.";
            StopPending();
            if(p=="prometheus"){
                if(request.Length==0)request="divider";
                if(!SparkCreatorDesign.Search(request,out var d,out var why)){FusionRemember("NOT COMPLETED: "+why);return fusionLast;}
                if(!SparkCreatorDesign.Verify(d.Options[0],out var model,out why)||!FusionIdle){FusionRemember("NOT COMPLETED: "+why+" / safety recheck required.");return fusionLast;}
                creatorDesign=d;creatorChoice=0;transLast=model;
                FusionFinish(true,"PROMETHEUS: verified isolated candidate transferred to TRANS / ARCHITECT. "+SparkCreatorDesign.Describe(d.Options[0])+"\n"+model.Summary);return fusionLast;
            }
            if(!ObservationContext(out var m,out var layout))return "Active context unavailable.";
            if(p=="apollo"||p=="phoenix")return FusionDiagnose(p,m,layout,p=="apollo"?Selected():phoenixLast.Target);
            fusionName=p.ToUpperInvariant();fusionStep="PREFLIGHT";fusionLast="Started "+fusionName+"; completion not yet verified.";stage="FUSION PREFLIGHT";progress=0;
            fusionRoutine=StartCoroutine(FusionRun(p,m,layout,m.CircuitSystem.TopologyVersion,Selected()));return fusionLast;
        }
        string FusionDiagnose(string p,LevelGamePlayManager m,Transform layout,Transform target,string childEvidence="")
        {
            var old=phoenixLast;
            if(p=="phoenix"&&(!PhoenixSame(old,m,layout)||(!ReferenceEquals(target,null)&&(!target||!target.IsChildOf(layout)||!target.gameObject.activeInHierarchy)))){FusionFinish(false,"Original diagnostic scope unavailable.");return fusionLast;}
            var r=PhoenixCapture(m,layout,target,p=="phoenix"&&old.GraphOnly);
            if(!Allowed||!MotionBodySafe||!ObservationContext(out var current,out var root)||current!=m||root!=layout||!PhoenixFresh(r,m,layout)){FusionFinish(false,"Diagnostic context changed; no snapshot committed.");return fusionLast;}
            PhoenixStore(r);
            string comparison=p=="phoenix"?"Before: "+PhoenixSummary(old)+"\nAfter: "+PhoenixSummary(r)+"\n"+(old.Solve==r.Solve||r.Solve<0?"No independent current solve demonstrated. ":"Solve revision changed; not proof of repair. "):"";
            bool evidence=r.Numerical>0||r.CurrentEvaluation||r.ReviewAvailable;
            FusionFinish(evidence,(childEvidence.Length>0?childEvidence+"\n":"")+p.ToUpperInvariant()+": "+(evidence?"Diagnostic evidence captured. ":"No comparable numerical, evaluator or reviewed wiring evidence. ")+comparison+"\n"+PhoenixReport(r,true));return fusionLast;
        }
        bool FusionContext(LevelGamePlayManager m,Transform layout,int topology,Transform target,bool selected)
        {return Allowed&&MotionBodySafe&&ObservationContext(out var cm,out var cl)&&cm==m&&cl==layout&&m.CircuitSystem.TopologyVersion==topology&&(!selected||(target&&Selected()==target));}
        IEnumerator FusionRun(string p,LevelGamePlayManager m,Transform layout,int topology,Transform target)
        {
            yield return null;
            bool atlas=p=="atlas";
            if(!FusionContext(m,layout,topology,target,atlas)||!FusionIdle){FusionFinish(false,"Preflight context changed.");yield break;}
            string child=atlas?"motion auto":"overlord auto";
            string blocked=atlas?MotionBlocker(child):OverlordBlocker(child);
            if(blocked.Length>0){FusionFinish(false,blocked);yield break;}
            fusionStep=atlas?"ORIGINAL HAND":"FLEET SURVEY";
            string launch=atlas?MotionExecute(child, inspectWithClearance: true):OverlordExecute(child);
            if(!(atlas?motionRoutine!=null:OverlordActive)){FusionFinish(false,launch);yield break;}
            float deadline=Time.realtimeSinceStartup+(atlas?130f:40f);
            while(atlas?MotionBusy:OverlordActive){
                if(!FusionContext(m,layout,topology,target,atlas)||Time.realtimeSinceStartup>=deadline){FusionFailChild("Context changed or child timed out.");yield break;}
                yield return null;
            }
            bool childOk=stage=="COMPLETED"&&(atlas?arms&&arms.AreOriginalArmsResting&&motionLast.StartsWith("VERIFIED POSE: ",StringComparison.Ordinal):overlordRoster.Count>0&&overlordEvidence.Count==overlordRoster.Count);
            if(!childOk||!FusionContext(m,layout,topology,target,atlas)){FusionFinish(false,"Child completion not verified. "+(atlas?motionLast:overlordLast));yield break;}
            string childReport=atlas?motionLast:overlordLast;
            fusionStep="DIAGNOSTIC CAPTURE";
            FusionDiagnose(p,m,layout,atlas?target:null,childReport);
        }
        void FusionFailChild(string reason){fusionRoutine=null;CancelOwned();FusionFinish(false,reason+" Cleanup requested; return/rest not certified.");}
        static string FusionSelfTest(){int n=0,total=0;void Check(bool ok){total++;if(ok)n++;}
            foreach(var g in new[]{"survey","diagnose","reach","design","recover","safety"})Check(FusionResolve("auto "+g,out var p,out _)&&FusionKnown(p));
            Check(!FusionResolve("auto delete wires",out _,out _));Check(!FusionResolve("atlas extra",out _,out _));Check(!FusionResolve("auto",out _,out _));Check(FusionResolve("auto design lowpass 1000",out var design,out var req)&&design=="prometheus"&&req=="lowpass 1000");
            return "Fusion routing self-test: "+n+"/"+total+(n==total?" PASS":" FAIL")+". Does not exercise native movement or solver.";}
        internal static bool FusionGuardAsk(SparkProExecutive source,string q,out string response)
        {
            response=null;var d=source?source.GetComponent<SparkSuperAbilityDirector>():null;
            if(!d||!d.FusionBusy)return false;
            if(q.StartsWith("spark ",StringComparison.Ordinal))q=q.Substring(6);
            if(q=="ability fusion cancel"||q=="ability cancel"){d.CancelOwned();response=d.fusionLast;return true;}
            if(q=="ability fusion status"||q=="ability fusion history"){response=d.FusionExecute(q.Substring(8));return true;}
            return false;
        }
        internal static void FusionObserveNativeStop(SparkProExecutive source,string q)
        {if(q is "stop" or "spark stop" or "emergency stop" or "spark emergency stop" or "return to idle" or "spark return to idle"){var d=source?source.GetComponent<SparkSuperAbilityDirector>():null;if(d&&d.FusionBusy)d.CancelOwned();}}
    }
}
