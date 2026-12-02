using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using ProjectSpark.Gameplay;
using ProjectSpark.AI;
using ProjectSpark.AI.Tutorial;

namespace ProjectSpark.SparkV5.Pro
{
    public sealed partial class SparkSuperAbilityDirector
    {
        // V30.5.6: command-driven supervision. Never grants physical authority.
        // Existing workflow remains the only owner of staged plans.
        const int SupervisorJournalCapacity = 16;
        readonly Queue<string> supervisorJournal = new Queue<string>(SupervisorJournalCapacity);
        LevelGamePlayManager supervisorManager;
        SparkLevelDefinition supervisorLevel;
        Transform supervisorLayout;
        bool supervisorDispatching;

        static bool IntelligenceSupervisorCommand(string c) => c is "supervisor status" or "supervisor inspect" or "supervisor construct" or "supervisor next" or "supervisor run inspect" or "supervisor run construct" or "supervisor history" or "supervisor self test";
        void IntelligenceSupervisorReset()
        {
            supervisorJournal.Clear(); supervisorManager=null; supervisorLevel=null; supervisorLayout=null;
            // Do not clear the reentrancy guard during an evaluator callback.
        }
        bool SupervisorJournalMatches(LevelGamePlayManager m, Transform layout) => supervisorManager==m && supervisorLevel==m.ActiveLevel && supervisorLayout==layout;
        void SupervisorRecord(LevelGamePlayManager m, SparkLevelDefinition level, Transform layout, string command, string result)
        {
            if(!ObservationContext(out var now,out var root)||now!=m||now.ActiveLevel!=level||root!=layout)return;
            if(!SupervisorJournalMatches(m,layout)){IntelligenceSupervisorReset(); supervisorManager=m;supervisorLevel=level;supervisorLayout=layout;}
            if(supervisorJournal.Count>=SupervisorJournalCapacity)supervisorJournal.Dequeue();
            string first=result.Split('\n')[0];
            if(first.Length>240)first=first.Substring(0,240);
            supervisorJournal.Enqueue("frame "+Time.frameCount+" | "+command+" | "+first);
        }
        // Do not replace reviewed native plans, even if another ability created them.
        bool SupervisorNativeReviewPresent() => warpPlan!=null || absoluteNativeReview!=null || primeNativeReview!=null || generatorNativeReview!=null || forgeReview!=null || nativeStockReview!=null || sentinelPhysicalPlan!=null || (hub && hub.PendingStep!="None");

        // Fixed precedence. Stale evaluation is deliberately NOT permission: the existing
        // workflow must refresh and revalidate evidence at each next-stage boundary.
        static string SupervisorPolicy(int flags)
        {
            if((flags&1)!=0)return "CONTEXT_UNAVAILABLE";
            if((flags&2)!=0)return "PROTECTED_LEVEL";
            if((flags&4)!=0)return "MISSION_NOT_PLAYING";
            if((flags&8)!=0)return "SAFETY_WARNING";
            if((flags&16)!=0)return "REENTRANT_REQUEST";
            if((flags&32)!=0)return "NATIVE_REVIEW_PENDING";
            if((flags&64)!=0)return "OPERATION_BUSY";
            if((flags&128)!=0)return "MODE_RESTRICTED";
            if((flags&256)!=0)return "PLAN_CONFLICT";
            if((flags&512)!=0)return "GOAL_UNAVAILABLE";
            return "READY";
        }
        string SupervisorGate(string goal,bool create,bool run,bool internalDispatch)
        {
            if(!ObservationContext(out var m,out var layout)||!layout.gameObject.activeInHierarchy)return SupervisorPolicy(1);
            var ctx=SparkAILevelContext.Capture(m);
            bool matching=ctx.HasEvaluation&&ctx.Layout&&ctx.Layout.transform==layout;
            var p=intelligenceWorkflow;
            bool conflict=create?p!=null:p==null||IntelligenceWorkflowMismatch(p).Length!=0||Time.unscaledTime>=p.Expires;
            bool goalUnavailable=IntelligenceWorkflowRoute(goal,m.ActiveLevel.LevelNumber,Selected()!=null).Length==0;
            bool warning=executive.SuperAbilityWarning||m.SourceShorted||m.TargetShorted||m.Overloaded;
            bool modeInvalid=!hub||!hub.isActiveAndEnabled||(run&&hub.Mode!=SparkEngineeringControlHub.OperatingMode.Auto);
            int flags=(!matching||m.ActiveLevel.LevelNumber<=0?1:0)|(m.ActiveLevel.LevelNumber==20?2:0)|(!m.IsPlaying||m.IsFailed?4:0)|(warning?8:0)|(supervisorDispatching&&!internalDispatch?16:0)|(SupervisorNativeReviewPresent()?32:0)|(!IntelligenceWorkflowIdle()||IntelligenceWorkflowRefreshInProgress?64:0)|(modeInvalid?128:0)|(conflict?256:0)|(goalUnavailable?512:0);
            return SupervisorPolicy(flags);
        }
        string SupervisorReadback()
        {
            if(!ObservationContext(out var m,out var layout))return "SUPERVISOR | CONTEXT_UNAVAILABLE | No action dispatched.";
            var p=intelligenceWorkflow;
            string goal=p?.Goal??"inspect";
            string gate=SupervisorGate(goal,p==null,false,false);
            return "SUPERVISOR | "+gate+" | Level "+m.ActiveLevel.LevelNumber+" | engineering mode="+(hub?hub.Mode.ToString():"unavailable")+" | OMEGA mode="+OmegaMode+"\n"+
                "Goal: "+(p?.Goal??"none")+" | pending native review="+SupervisorNativeReviewPresent()+"\n"+
                IntelligenceRecoveryExecute("recovery status")+"\n"+IntelligenceContextExecute("context objectives")+"\n"+
                "Manual/Assisted: explicit plan and next. Auto: explicit bounded run available. No mode change or physical approval dispatched.";
        }
        string SupervisorBlocked(string code,string goal)
        {
            return "SUPERVISOR BLOCKED | "+code+" | goal="+goal+"\n"+
                (code=="NATIVE_REVIEW_PENDING"?"Review or cancel the existing native proposal using its own controls.":code=="MODE_RESTRICTED"?"Use the existing engineering controls to choose Auto for a bounded run, or use explicit plan and next in Manual/Assisted.":code=="PLAN_CONFLICT"?"Review the existing workflow or clear its planning metadata explicitly; never replace it implicitly.":"Check supervisor status and official recovery guidance.")+"\nNo new action dispatched by this gate.";
        }
        string IntelligenceSupervisorExecute(string c)
        {
            if(c=="supervisor self test")return SupervisorSelfTest();
            if(c=="supervisor status")return SupervisorReadback();
            if(c=="supervisor history"){
                if(!ObservationContext(out var hm,out var hl)||!SupervisorJournalMatches(hm,hl)||supervisorJournal.Count==0)return "SUPERVISOR HISTORY | No decisions recorded for this layout.";
                return "SUPERVISOR HISTORY | Historical decisions only; not current authority.\n"+string.Join("\n",supervisorJournal.ToArray());
            }
            if(!IntelligenceSupervisorCommand(c))return "SUPERVISOR | Unknown command. No action dispatched.";
            bool run=c=="supervisor run inspect"||c=="supervisor run construct";
            bool create=c!="supervisor next";
            string goal=create?(c.EndsWith("construct",StringComparison.Ordinal)?"construct":"inspect"):(intelligenceWorkflow?.Goal??"inspect");
            if(!ObservationContext(out var m,out var layout))return SupervisorBlocked("CONTEXT_UNAVAILABLE",goal);
            var level=m.ActiveLevel;
            string gate=SupervisorGate(goal,create,run,false);
            if(gate!="READY"){if(!supervisorDispatching)SupervisorRecord(m,level,layout,c,gate);return SupervisorBlocked(gate,goal);}
            var ownerHub=hub;
            int modeAck=hub.ModeAcknowledgement;
            var mode=hub.Mode;
            int topology=m.CircuitSystem.TopologyVersion;
            var target=goal=="inspect"?Selected():null;
            supervisorDispatching=true;
            try {
                var log=new StringBuilder("SUPERVISOR | "+goal.ToUpperInvariant()+" | "+mode+"\n");
                for(int i=0;i<3;i++){
                    // Check original context before every dispatch, including after evaluator callbacks.
                    if(!ObservationContext(out var now,out var root)||now!=m||root!=layout||now.ActiveLevel!=level||now.CircuitSystem.TopologyVersion!=topology||hub!=ownerHub||!hub||hub.ModeAcknowledgement!=modeAck||hub.Mode!=mode||(goal=="inspect"&&(!target||Selected()!=target))){log.AppendLine("SUPERVISOR STOPPED | Context changed. No further dispatch.");break;}
                    gate=SupervisorGate(goal,create,run,true);
                    if(gate!="READY"){SupervisorRecord(m,level,layout,c,gate);log.AppendLine(SupervisorBlocked(gate,goal));break;}
                    string result=create?IntelligenceWorkflowExecute(goal=="inspect"?"workflow inspect":"workflow construct"):IntelligenceWorkflowExecute("workflow next");
                    SupervisorRecord(m,level,layout,c,result);
                    log.AppendLine(result);
                    if(!run||result.StartsWith("WORKFLOW PREVIEW HANDOFF 2/2:",StringComparison.Ordinal))break;
                    // Responses never grant authority. Only a verified transition permits another planning call.
                    if(create){if(!result.StartsWith("WORKFLOW PLAN ONLY:",StringComparison.Ordinal)||intelligenceWorkflow==null)break;create=false;}
                    else if(!result.StartsWith("WORKFLOW STAGE 1/2:",StringComparison.Ordinal)||intelligenceWorkflow==null||intelligenceWorkflow.Diagnosis==null)break;
                }
                return log.Append("Supervisor ended; no physical approval or execution command issued. Native preview may remain pending.").ToString();
            } catch(Exception ex) {
                SupervisorRecord(m,level,layout,c,"Exception: "+ex.GetType().Name);
                Debug.LogException(ex);
                return "SUPERVISOR STOPPED | "+ex.GetType().Name+". Inspect workflow and native status; no automatic retry.";
            } finally {supervisorDispatching=false;}
        }
        static string SupervisorSelfTest()
        {
            string[] order={"CONTEXT_UNAVAILABLE","PROTECTED_LEVEL","MISSION_NOT_PLAYING","SAFETY_WARNING","REENTRANT_REQUEST","NATIVE_REVIEW_PENDING","OPERATION_BUSY","MODE_RESTRICTED","PLAN_CONFLICT","GOAL_UNAVAILABLE"};
            int pass=0,total=1<<order.Length;
            for(int flags=0;flags<total;flags++){
                string expected="READY";
                for(int bit=order.Length-1;bit>=0;bit--)if((flags&(1<<bit))!=0)expected=order[bit];
                if(SupervisorPolicy(flags)==expected)pass++;
            }
            return "SUPERVISOR policy self-test "+pass+"/"+total+". Blocker priority only; not live workflow, mode or flight certification.";
        }
    }
}
