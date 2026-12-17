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
        string SupervisorCommandBlocker(string command, bool canScopeEngineeringAuto = false)
        {
            string context=IntelligenceContextBlocker();
            if(context.Length!=0||command is "supervisor status" or "supervisor history" or "supervisor self test")return context;
            bool create=command!="supervisor next";
            bool run=command is "supervisor run inspect" or "supervisor run construct";
            string goal=create?(command.EndsWith("construct",StringComparison.Ordinal)?"construct":"inspect"):(intelligenceWorkflow?.Goal??"inspect");
            string gate=SupervisorGate(goal,create,run,false,canScopeEngineeringAuto);
            return gate=="READY"?"":SupervisorBlocked(gate,goal);
        }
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
        bool SupervisorNativeReviewPresent() => warpPlan!=null || absoluteNativeReview!=null || primeNativeReview!=null || generatorNativeReview!=null || forgeReview!=null || nativeStockReview!=null || sentinelPhysicalPlan!=null || (hub && hub.PendingStep!="None") || (device && device.HasPendingProposal);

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
        string SupervisorGate(string goal,bool create,bool run,bool internalDispatch,bool canScopeEngineeringAuto = false)
        {
            if(!ObservationContext(out var m,out var layout)||!layout.gameObject.activeInHierarchy)return SupervisorPolicy(1);
            var ctx=SparkAILevelContext.Capture(m);
            bool matching=ctx.HasEvaluation&&ctx.Layout&&ctx.Layout.transform==layout;
            var p=intelligenceWorkflow;
            string mismatch=!create&&p!=null?IntelligenceWorkflowMismatch(p):"";
            bool expired=!create&&p!=null&&Time.unscaledTime>=p.Expires;
            bool conflict=create?p!=null:p==null||mismatch.Length!=0||expired;
            bool selected=Selected()!=null;
            bool goalUnavailable=IntelligenceWorkflowRoute(goal,m.ActiveLevel.LevelNumber,selected).Length==0;
            bool warning=executive.SuperAbilityWarning||m.SourceShorted||m.TargetShorted||m.Overloaded;
            bool modeInvalid=!hub||!hub.isActiveAndEnabled||(run&&!canScopeEngineeringAuto&&hub.Mode!=SparkEngineeringControlHub.OperatingMode.Auto);
            int flags=(!matching||m.ActiveLevel.LevelNumber<=0?1:0)|(m.ActiveLevel.LevelNumber==20?2:0)|(!m.IsPlaying||m.IsFailed?4:0)|(warning?8:0)|(supervisorDispatching&&!internalDispatch?16:0)|(SupervisorNativeReviewPresent()?32:0)|(!IntelligenceWorkflowIdle()||IntelligenceWorkflowRefreshInProgress?64:0)|(modeInvalid?128:0)|(conflict?256:0)|(goalUnavailable?512:0);
            string code=SupervisorPolicy(flags);
            if(code=="PLAN_CONFLICT"&&!create)
                return SupervisorPlanGate(p==null,expired,mismatch);
            if(code=="GOAL_UNAVAILABLE"&&goal=="inspect"&&!selected)return "INVALID_TARGET";
            return code;
        }
        static string SupervisorPlanGate(bool missing,bool expired,string mismatch)
        {
            if(missing)return "NO_STAGED_WORKFLOW";
            if(expired)return "WORKFLOW_EXPIRED";
            return mismatch switch {
                "Level or layout changed"=>"LAYOUT_CHANGED",
                "Electrical topology changed"=>"TOPOLOGY_CHANGED",
                "Operating mode changed"=>"MODE_CHANGED",
                "Native operation revision changed"=>"NATIVE_OPERATION_CHANGED",
                "Selection cleared" or "Selection changed to a different object" or
                    "Reviewed target inactive, destroyed or outside layout" or "Reviewed target moved" or
                    "Reviewed target rotated"=>"INVALID_TARGET",
                _=>"PLAN_CONFLICT"
            };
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
                SupervisorGoalAdvice(m,gate)+"\n"+
                "Manual/Assisted: explicit plan and next. Auto: explicit bounded run available. No mode change or physical approval dispatched.";
        }
        string SupervisorGoalAdvice(LevelGamePlayManager m,string gate)
        {
            const string prefix="Mission recommendation: ";
            if(m.ActiveLevel.LevelNumber==20)return prefix+"Use the existing Level 20 controls.";
            if(gate is "SAFETY_WARNING" or "OPERATION_BUSY" or "NATIVE_REVIEW_PENDING")
                return prefix+"Resolve "+gate+" before seeking another action.";
            if(!m.HasCurrentElectricalEvaluation)return prefix+"Inspect evidence readiness. Objective results require a current official evaluation.";
            var context=SparkAILevelContext.Capture(m);
            SparkLevelTarget objective=null;
            foreach(var candidate in m.ActiveLevel.Targets)
                if(candidate!=null&&context.Status(candidate)==false){objective=candidate;break;}
            if(objective==null)return prefix+(m.IsCompleted?"The official evaluator confirms completion.":"No explicitly pending objective is available in the current evidence.");
            string step=SparkAILevelContext.TargetName(objective);
            string description=string.IsNullOrWhiteSpace(objective.Description)?"": " Authored condition: "+objective.Description;
            string next=gate=="READY"?" A selected component is eligible for a supervised inspection preview. ":" Use the authored condition to choose an inspection or measurement. ";
            return prefix+"First reported pending objective is "+step+"."+description+next+"The authored display order supplies the recommendation. No operation dispatched.";
        }
        string SupervisorBlocked(string code,string goal)
        {
            string guidance=code switch {
                "NATIVE_REVIEW_PENDING"=>"Review or cancel the existing native proposal using its own controls.",
                "MODE_RESTRICTED"=>"Choose Auto for a bounded run, or use explicit plan and next in Manual or Assisted.",
                "NO_STAGED_WORKFLOW"=>"Create an inspection or construction plan before requesting its next stage.",
                "WORKFLOW_EXPIRED"=>"Clear the expired planning metadata and create a new plan.",
                "INVALID_TARGET"=>"Select an eligible component in the active layout before creating a new inspection plan.",
                "LAYOUT_CHANGED" or "TOPOLOGY_CHANGED" or "MODE_CHANGED" or "NATIVE_OPERATION_CHANGED"=>"Clear the invalidated planning metadata and create a plan for the current context.",
                "OPERATION_BUSY"=>"Wait for the current owner to release the robot and tools, or cancel through its controls.",
                "SAFETY_WARNING"=>"Resolve the current electrical or motion warning through the official controls.",
                "PLAN_CONFLICT"=>"Review or explicitly clear the existing workflow planning metadata.",
                _=>"Check supervisor status and official recovery guidance."
            };
            return "SUPERVISOR BLOCKED | "+code+" | goal="+goal+"\n"+guidance+"\nNo new action dispatched by this gate.";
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
                    var before=intelligenceWorkflow;
                    bool hadDiagnosis=before?.Diagnosis!=null;
                    string result=create?IntelligenceWorkflowExecute(goal=="inspect"?"workflow inspect":"workflow construct"):IntelligenceWorkflowExecute("workflow next");
                    SupervisorRecord(m,level,layout,c,result);
                    log.AppendLine(result);
                    if(!run)break;
                    if(create){if(before!=null||intelligenceWorkflow==null)break;create=false;}
                    else if(hadDiagnosis||!ReferenceEquals(before,intelligenceWorkflow)||intelligenceWorkflow?.Diagnosis==null)break;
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
