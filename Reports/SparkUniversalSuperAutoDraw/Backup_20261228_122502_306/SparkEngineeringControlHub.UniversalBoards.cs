using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AAAUI.VFX;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.Circuit;
using ProjectSpark.Gameplay;
using UnityEngine;

namespace ProjectSpark.SparkV5.Pro
{
    public sealed partial class SparkEngineeringControlHub
    {
        private SparkUniversalBoardContract universalBoard, pendingUniversalBoard;
        private int pendingBoardVersion, pendingBoardAction;
        private string pendingBoardLabel;
        private const int BoardWait=-1,BoardDone=-2,BoardCooling=-3;
        private readonly HashSet<(int,int)> boardActual=new(),boardExpected=new();
        private bool NativeBoardActive => universalBoard!=null;
        private void ClearUniversalSuggestion(){pendingUniversalBoard=null;pendingWorkshop=null;pendingBoardLabel=null;}
        private void ReleaseUniversalBoard()
        {
            var b=universalBoard;
            universalBoard=null;activeWorkshop=null;
            if(b!=null&&b.owner&&b.owner.isActiveAndEnabled && b.layout && b.layout.gameObject.activeInHierarchy)
                b.home?.Invoke();
        }

        private bool ReadUniversalBoard(SparkUniversalBoardContract b,LevelGamePlayManager manager,out string reason)
        {
            reason=null;
            if(b==null||!b.Valid||!manager||manager.LayoutLoader.ActiveLayout!=b.layout)
            {reason="Board bindings or active layout are invalid.";return false;}
            if(b.powered()){reason="Isolate the native board bench first.";return false;}
            boardExpected.Clear();boardActual.Clear();
            foreach(var r in b.routes)boardExpected.Add(TerminalPair(r.from,r.to));
            nativeEdges.Clear();manager.CircuitSystem.CopyConnections(nativeEdges);
            foreach(var edge in nativeEdges)
            {
                if(!edge.A||!edge.B) continue;
                if(!edge.A.transform.IsChildOf(b.layout.transform)&&!edge.B.transform.IsChildOf(b.layout.transform))continue;
                var key=TerminalPair(edge.A,edge.B);
                if(edge.Kind==SparkConnectionKind.Wire)
                {
                    if(!boardExpected.Contains(key)||!boardActual.Add(key))
                    {reason="The board contains unrelated or duplicate player copper. AI will not erase it.";return false;}
                }
                else if(boardExpected.Contains(key))
                {reason="An expected copper pair contains a non-wire connection.";return false;}
            }
            return true;
        }

        // Action IDs encode live array positions, not authored per-level wire plans.
        // stage 0: parts and cooling; stage 1: via then copper; later stages: native player commissioning.
        private int NextBoardAction(SparkUniversalBoardContract b,out string label)
        {
            int stage=b.stage();
            if(stage==0)
            {
                for(int i=0;i<b.parts.Length;i++)
                    if(!b.parts[i].contact.IsClosed){label="Fit / secure "+b.parts[i].label;return i;}
                if(b.mount!=null && !b.coolingPresent()){label="Mount native cooling hardware";return BoardCooling;}
                label="Await official assembly gate";return BoardWait;
            }
            if(stage==1)
            {
                for(int i=0;i<b.routes.Length;i++)
                {
                    var r=b.routes[i];
                    if(r.via&&!r.via.IsConducting){label="Plate entry-layer via for "+r.id;return b.parts.Length+i*2;}
                    if(!boardActual.Contains(TerminalPair(r.from,r.to)))
                    {label="Route exact native pads "+r.id;return b.parts.Length+i*2+1;}
                }
                label="Await official isolated continuity gate";return BoardWait;
            }
            label="Native commissioning and diagnosis remain with the player";return BoardDone;
        }

        private string UniversalBoardPreview(LevelGamePlayManager manager,SparkAILevelContext level)
        {
            var b=SparkUniversalBoardContract.Resolve(level.Layout);
            if(b==null)return null;
            if(!ReadUniversalBoard(b,manager,out string reason))return reason;
            NextBoardAction(b,out string next);
            return $"Native PCB: {b.parts.Count(p=>p.contact.IsClosed)}/{b.parts.Length} fitted, "+
                $"{boardActual.Count}/{b.routes.Length} copper pairs. Next: {next}. "+
                "Auto uses original native assembly controls and screen-coordinate Wire Builder. No powered commissioning without a native reviewed procedure.";
        }

        private string SuggestUniversalBoard(LevelGamePlayManager manager,SparkAILevelContext level)
        {
            var b=SparkUniversalBoardContract.Resolve(level.Layout);
            if(b==null)return null;
            ClearPending();
            if(!ReadUniversalBoard(b,manager,out string reason))return Message(reason);
            int action=NextBoardAction(b,out string label);
            if(action==BoardWait||action==BoardDone)return Message(label);
            pendingUniversalBoard=b;pendingBoardAction=action;pendingBoardLabel=label;
            pendingBoardVersion=manager.CircuitSystem.TopologyVersion;
            return Message("SUGGESTION ONLY: "+label+". Approve One to execute through native controls.");
        }

        private string ApproveUniversalBoard(LevelGamePlayManager manager,SparkAILevelContext level)
        {
            var b=pendingUniversalBoard;
            if(b==null)return Message("No current board suggestion.");
            if(!NoCompetingReview(level,out string reason)) {ClearPending();return Message(reason);}
            if(b.layout!=level.Layout||pendingBoardVersion!=manager.CircuitSystem.TopologyVersion||
                !ReadUniversalBoard(b,manager,out reason)||NextBoardAction(b,out _)!=pendingBoardAction)
            {ClearPending();return Message(reason??"Board changed. Request a new suggestion.");}
            return BeginUniversalBoard(b,manager,level,single:true);
        }

        // This path is called ONLY after existing reviewed plan lookup failed and conflicts were checked.
        private string StartNativeBoardFallback(LevelGamePlayManager manager,SparkAILevelContext level)
        {
            if(!NoCompetingReview(level,out string reason))return Message(reason);
            int n=level.Definition.LevelNumber;
            // These dedicated controllers already expose native assembly + commissioning procedures.
            // Null means native controller authority, NOT a newly approved plan.
            if(n>=94&&n<=99)return StartPanelBoard(null,manager,level);
            if(n==100)return StartIsolatedBoard(null,manager,level);
            var b=SparkUniversalBoardContract.Resolve(level.Layout);
            if(b!=null)return BeginUniversalBoard(b,manager,level,single:false);
            if(n>=128&&n<=130)return BeginWorkshop(FindWorkshop(level.Layout),manager,level,false);
            return null;
        }

        private string BeginUniversalBoard(SparkUniversalBoardContract b,LevelGamePlayManager manager,SparkAILevelContext level,bool single)
        {
            if(mode==OperatingMode.Manual)return Message("Manual mode owns the tools.");
            if(!ReadUniversalBoard(b,manager,out string reason))return Message(reason);
            if(SignalWireBuilder.AnyWireDrawing || (performer&&performer.IsPerforming)||
                (existingRecorder&&(existingRecorder.IsExecuting||existingRecorder.IsRecording)))
                return Message("Finish the current native tool operation first.");
            int next=NextBoardAction(b,out string label);
            if(next==BoardDone)return Message(label);
            ClearPending();
            universalBoard=b;activeRoot=level.Layout.transform;activeCircuit=manager.CircuitSystem;activePlan=null;
            cancelRequested=pauseRequested=false;completedSteps=totalSteps=0;currentAction=label;
            WiringOperationRevision++;SetPhase(ExecutionPhase.Running);
            activeRoutine=StartCoroutine(GuardV12Routine(RunUniversalBoard(b,manager,single)));
            return Message(single?"ASSISTED: "+label:"AUTO: native PCB construction; commissioning is a separate native task.");
        }

        private IEnumerator RunUniversalBoard(SparkUniversalBoardContract board,LevelGamePlayManager manager,bool single)
        {
            yield return null;
            int maxActions=board.parts.Length+2*board.routes.Length+2;
            double waitUntil=Time.realtimeSinceStartupAsDouble+12d;
            while(completedSteps<=maxActions)
            {
                if(cancelRequested){FinishCancelled();yield break;}
                if(!ContextMatches(out string reason,false)||!ReadUniversalBoard(board,manager,out reason))
                {FinishFailure(reason);yield break;}
                while(pauseRequested&&!cancelRequested)
                {
                    if(!ContextMatches(out reason,false)||!ReadUniversalBoard(board,manager,out reason))
                    {FinishFailure(reason);yield break;}
                    if(phase!=ExecutionPhase.Paused)SetPhase(ExecutionPhase.Paused);
                    yield return null;
                }
                if(cancelRequested){FinishCancelled();yield break;}
                if(SignalWireBuilder.AnyWireDrawing){FinishFailure("Player wire action owns the native tool.");yield break;}
                int action=NextBoardAction(board,out string label);
                if(action==BoardDone)
                {
                    if(manager.HasCurrentElectricalEvaluation && manager.IsCompleted)
                        FinishSuccess("Official evaluator reports complete.");
                    else if(manager.HasCurrentElectricalEvaluation && manager.SatisfiedTargetCount>=2)
                        FinishNativeHandoff("PCB assembly and isolated continuity verified. Native commissioning remains; no completion claimed.");
                    else if(Time.realtimeSinceStartupAsDouble<waitUntil){yield return null;continue;}
                    else FinishFailure("Board changed stage without a fresh official continuity evaluation.");
                    yield break;
                }
                if(action==BoardWait)
                {
                    if(Time.realtimeSinceStartupAsDouble>=waitUntil)
                    {FinishFailure(label+" timed out. Continue manually; no objective override.");yield break;}
                    yield return null;continue;
                }
                totalSteps++;currentAction=label;SetPhase(ExecutionPhase.Running);
                bool ok;
                if(action==BoardCooling)ok=board.mount()&&board.coolingPresent();
                else if(action<board.parts.Length)ok=board.Seat(action);
                else
                {
                    int offset=action-board.parts.Length,index=offset/2;
                    var route=board.routes[index];
                    board.selectRoute(index);
                    if(offset%2==0)ok=board.plate()&&route.via&&route.via.IsConducting;
                    else
                    {
                        board.focus?.Invoke();
                        // Camera may need a frame to settle. Revalidate native identity and pad picker.
                        double deadline=Time.realtimeSinceStartupAsDouble+3d;
                        SignalWireBuilder wire=null;Vector2 from=default,to=default;bool picked=false;
                        do
                        {
                            yield return null;
                            if(cancelRequested){FinishCancelled();yield break;}
                            if(!ContextMatches(out reason,false)||SignalWireBuilder.AnyWireDrawing)
                            {FinishFailure(reason??"Player wire action interrupted the board.");yield break;}
                            var builders=FindObjectsByType<SignalWireBuilder>(FindObjectsSortMode.None)
                                .Where(w=>w&&w.isActiveAndEnabled&&w.TerminalPickerOverride!=null&&
                                    ReferenceEquals(w.TerminalPickerOverride.Target,board.owner)).ToArray();
                            if(builders.Length!=1||!Camera.main)continue;
                            wire=builders[0];
                            var a=Camera.main.WorldToScreenPoint(route.from.transform.position);
                            var z=Camera.main.WorldToScreenPoint(route.to.transform.position);
                            from=a;to=z;
                            picked=a.z>0&&z.z>0&&Camera.main.pixelRect.Contains(from)&&Camera.main.pixelRect.Contains(to)&&
                                wire.DrawingMode==WireDrawingMode.TerminalToTerminal&&
                                wire.FindStartTerminal(from)==route.from&&wire.FindStartTerminal(to)==route.to;
                        }while(!picked&&Time.realtimeSinceStartupAsDouble<deadline);
                        if(!picked){FinishFailure("Native pad picker could not resolve both exact pads: "+route.id);yield break;}
                        ok=false;
                        bool began=wire.BeginWire(route.from,WirePolarity.Neutral);
                        if(began)
                        {
                            try{wire.UpdateWireFromScreenPosition(to);ok=wire.TryEndWire(to);}
                            finally{if(wire.IsDrawing)wire.CancelWire();}
                        }
                        if(ok)ok=ReadUniversalBoard(board,manager,out reason)&&boardActual.Contains(TerminalPair(route.from,route.to));
                    }
                }
                if(!ok){FinishFailure(label+" was rejected or did not verify via native readback.");yield break;}
                completedSteps++;Note("Native verified: "+label,false);
                if(single){FinishNativeHandoff("Approved native action verified. Ask for the next suggestion.");yield break;}
                waitUntil=Time.realtimeSinceStartupAsDouble+12d;
                yield return null;
            }
            FinishFailure("Native board action limit reached. No repeat loop or objective override.");
        }
    }
}
