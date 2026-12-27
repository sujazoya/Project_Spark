using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AAAUI.VFX;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.AutoDrawFactory;
using ProjectSpark.Circuit;
using ProjectSpark.Gameplay;
using ProjectSpark.UI.VisualTeaching;
using UnityEngine;

namespace ProjectSpark.SparkV5.Pro
{
    // Not an additional manager. The existing hub retains the only AI action lease.
    public sealed partial class SparkEngineeringControlHub
    {
        private SparkNativeWiringPlan nativeDraft;
        private SparkNativeDrawCatalog.Record nativeRecord;
        private SparkLevelLayout nativeLayout;
        private bool NativeDraft(SparkNativeWiringPlan p) => p && p == nativeDraft;
        private readonly List<SparkCircuitConnection> nativeEdges = new();
        private static (int,int) TerminalPair(SparkTerminal a, SparkTerminal b)
        {
            int x=a.GetInstanceID(), y=b.GetInstanceID();
            return x<y?(x,y):(y,x);
        }

        // Existing asset review remains authoritative, including revoked/stale or ambiguous reviews.
        // An absent/rebuilding Factory index never silently authorizes another path.
        private bool NoCompetingReview(SparkAILevelContext level, out string reason)
        {
            reason=null;
            string key=LayoutKey(level.Layout.name);
            if(loadedPlans==null) Reload();
            if(loadedPlans!=null && loadedPlans.Any(p=>p && p.LevelNumber==level.Definition.LevelNumber
                && p.LayoutName==key && p.HasRecordedApproval))
            { reason="Existing native plan review is stale or ambiguous. Resolve it before AI construction."; return false; }
            if(!SparkFactoryPlanIndex.TryGet(level.Definition.LevelNumber,key,out var factory,out reason)) return false;
            if(factory!=null && factory.Any(p=>p && p.HasRecordedReview))
            {reason="Existing Factory review is stale or ambiguous. Resolve it before AI construction.";return false;}
            return true;
        }

        private SparkNativeWiringPlan FindActionPlan(SparkAILevelContext level,out string reason,bool requireRevision=false)
        {
            var reviewed=FindApprovedPlan(level,out reason,requireRevision);
            if(reviewed)return reviewed;
            if(!NoCompetingReview(level,out string reviewReason)){reason=reviewReason;return null;}
            string key=LayoutKey(level.Layout.name);
            // The old direct LED objective has no verified current-limited construction route.
            if(level.Definition.LevelNumber==2){reason="No current-limited native Auto Draw contract for this mission. Manual controls remain available.";return null;}
            // Board/workshop phases must use their own controller, never a simple wire recipe.
            if(level.Definition.LevelNumber>=94){reason="This mission requires a native board or workshop procedure.";return null;}
            var prefab=executive.ActiveLevelManager.LayoutLoader.ActiveSourcePrefab;
            var record=SparkNativeDrawCatalog.Find(level.Definition,prefab);
            if(record==null || record.pairs==null || record.pairs.Length==0 ||
                string.IsNullOrWhiteSpace(record.evidence)||string.IsNullOrWhiteSpace(record.revision))
            {reason="No unique source-declared wire contract. Proposed teaching diagrams are not executable. Use native controls.";return null;}
#if UNITY_EDITOR
            if(SparkNativeWiringPlan.AuthoredRevision(level.Definition,prefab,record.evidence)!=record.revision)
            {reason="Native source contract is stale. Rebuild the Native Draw Catalog.";return null;}
#endif
            if(nativeLayout!=level.Layout || nativeRecord!=record || !NativeDraft(nativeDraft))
            {
                if(IsExecuting){reason="Another native operation owns the contract.";return null;}
                if(nativeDraft)Destroy(nativeDraft);
                nativeDraft=ScriptableObject.CreateInstance<SparkNativeWiringPlan>();
                nativeDraft.hideFlags=HideFlags.HideAndDontSave;
                nativeDraft.name="Native source contract (not an approved asset)";
                nativeRecord=record;nativeLayout=level.Layout;
                nativeDraft.LoadDraft(new SparkNativeWiringPlan.RecordedDraft{
                    levelNumber=level.Definition.LevelNumber,layoutName=key,
                    wires=record.pairs.Select(p=>p==null?null:new SparkNativeWiringPlan.WireStep{fromId=p.fromId,toId=p.toId}).ToArray()});
            }
            if(!ValidateNativeDraft(level,nativeDraft,out reason))return null;
            return nativeDraft;
        }

        private bool ValidateNativeDraft(SparkAILevelContext level,SparkNativeWiringPlan plan,out string reason)
        {
            reason=null;
            if(!NativeDraft(plan)||nativeLayout!=level.Layout||nativeRecord==null || nativeRecord.definition!=level.Definition
                || nativeRecord.source!=executive.ActiveLevelManager.LayoutLoader.ActiveSourcePrefab
                || plan.IsApproved || nativeRecord.pairs==null || nativeRecord.pairs.Length!=plan.Wires.Count
                || !plan.ValidateStructure(out reason))
            {reason=reason??"Native contract identity or structure changed.";return false;}
            if(HasActivePower(level.Layout)){reason="Isolate the virtual supply before native AI wiring.";return false;}
            var expected=new HashSet<(int,int)>();
            for(int i=0;i<plan.Wires.Count;i++)
            {
                var p=nativeRecord.pairs[i];var w=plan.Wires[i];
                if(p==null||p.fromId!=w.fromId||p.toId!=w.toId)
                {reason="Native contract changed.";return false;}
                if(!ValidPair(level,w,out var a,out var b,out reason))return false;
                if(!expected.Add(TerminalPair(a,b))){reason="Two aliases identify the same physical pair.";return false;}
            }
            var circuit=executive.ActiveLevelManager.CircuitSystem;
            nativeEdges.Clear();circuit.CopyConnections(nativeEdges);
            var actual=new HashSet<(int,int)>();
            foreach(var edge in nativeEdges)
            {
                if(!edge.A||!edge.B)continue;
                if(!edge.A.transform.IsChildOf(level.Layout.transform) && !edge.B.transform.IsChildOf(level.Layout.transform))continue;
                var pair=TerminalPair(edge.A,edge.B);
                if(edge.Kind==SparkConnectionKind.Wire)
                {
                    if(!expected.Contains(pair)||!actual.Add(pair))
                    {reason="Existing unrelated or duplicate wire. AI will not delete or overwrite player wiring.";return false;}
                }
                else if(expected.Contains(pair))
                {reason="Expected wire pair is occupied by a different connection kind.";return false;}
            }
            // Actual terminal admission is still checked by the player's native wire tool.
            var remaining=new Dictionary<SparkTerminal,int>();
            foreach(var w in plan.Wires)
            {
                if(!ValidPair(level,w,out var a,out var b,out reason))return false;
                if(actual.Contains(TerminalPair(a,b)))continue;
                if(!a.CanConnectTo(b,SparkConnectionKind.Wire,SparkConnectionDirection.Bidirectional,out reason))return false;
                remaining[a]=remaining.TryGetValue(a,out int ca)?ca+1:1;
                remaining[b]=remaining.TryGetValue(b,out int cb)?cb+1:1;
            }
            foreach(var entry in remaining)
                if(entry.Key.ConnectionCount+entry.Value>entry.Key.MaxConnections)
                {reason="Native terminal capacity insufficient for all remaining wires: "+entry.Key.name;return false;}
            return true;
        }

        private string ExplainNativePlan(SparkNativeWiringPlan plan)
            => NativeDraft(plan) ? "Native source contract: "+nativeRecord.evidence+
               ". Exact authored pairs only. No automatic energizing, missing-slot installation or objective award." : "";

        private void ReleaseNativeDraft()
        {
            if(nativeDraft)Destroy(nativeDraft);
            nativeDraft=null;nativeRecord=null;nativeLayout=null;
        }

        // Distinguish completed construction from campaign success. This never writes progression.
        private void FinishNativeHandoff(string result)
        {
            ReleaseRegistration(isolate:false);
            activeRoutine=null;activeCircuit=null;activeRoot=null;activePlan=null;
            pauseRequested=false;currentAction="Player action required";
            SetPhase(ExecutionPhase.Idle);
            Note(result,false);
        }
    }
}
