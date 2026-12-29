using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AAAUI.VFX;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.AutoDrawFactory;
using ProjectSpark.Circuit;
using ProjectSpark.Electrical;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.Shelf;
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

        // A prefab-authored conductive cable registers contact edges through its own
        // two internal terminals. Reconcile only exact unchanged source identities.
        private readonly HashSet<(int,int)> nativeHarnessPairs = new();
        private static bool SameAuthoredPose(Transform live, Transform source, Transform root, Transform sourceRoot)
            => live && source && Vector3.Distance(root.InverseTransformPoint(live.position),
                sourceRoot.InverseTransformPoint(source.position)) <= .002f &&
                Quaternion.Angle(Quaternion.Inverse(root.rotation)*live.rotation,
                    Quaternion.Inverse(sourceRoot.rotation)*source.rotation) <= .5f;

        private static T AuthoredCounterpart<T>(T live, Transform root, Transform sourceRoot) where T:Component
        {
            if(!live || !root || !sourceRoot || !live.transform.IsChildOf(root))return null;
            var path=new Stack<Transform>();
            for(var node=live.transform;node!=root;node=node.parent)path.Push(node);
            var target=sourceRoot;
            while(path.Count>0)
            {
                var node=path.Pop(); int index=node.GetSiblingIndex();
                if(index>=target.childCount)return null;
                target=target.GetChild(index);
                if(target.name!=node.name)return null;
            }
            var components=target.GetComponents<T>();
            return components.Length==1 && SameAuthoredPose(live.transform,target,root,sourceRoot)?components[0]:null;
        }

        private static bool PairReachable(HashSet<(int,int)> links,int from,int to)
        {
            var visited=new HashSet<int>{from};var queue=new Queue<int>();queue.Enqueue(from);
            while(queue.Count>0)
            {
                int n=queue.Dequeue();if(n==to)return true;
                foreach(var edge in links)
                {
                    int next=edge.Item1==n?edge.Item2:edge.Item2==n?edge.Item1:n;
                    if(visited.Add(next))queue.Enqueue(next);
                }
            }
            return false;
        }

        private bool CollectAuthoredHarness(SparkAILevelContext level,HashSet<(int,int)> expected,
            HashSet<(int,int)> contacts,out string reason,SparkLevelLayout authoredSource=null)
        {
            reason=null;nativeHarnessPairs.Clear();
            var root=level.Layout.transform;var sourceRoot=(authoredSource?authoredSource:nativeRecord.source).transform;
            foreach(var wire in level.Layout.GetComponentsInChildren<SparkSingleWire>(false))
            {
                if(!wire || (!wire.HasTerminalAConnection&&!wire.HasTerminalBConnection))continue;
                var source=AuthoredCounterpart(wire,root,sourceRoot);
                if(!source||!wire.IsConducting||!Mathf.Approximately(wire.WireResistance,source.WireResistance)||
                    wire.WireResistance>.01f||!wire.TerminalA||!wire.TerminalB||wire.TerminalA==wire.TerminalB||
                    AuthoredCounterpart(wire.TerminalA,root,sourceRoot)!=source.TerminalA||
                    AuthoredCounterpart(wire.TerminalB,root,sourceRoot)!=source.TerminalB)
                    continue; // unrecognized contacts are rejected by the ordinary edge audit below
                var local=new HashSet<(int,int)>();
                bool Contact(bool connected,SparkTerminal inner,SparkTerminal outer,SparkWireContact contact,
                    SparkWireContact connectedSource,SparkWireContact authored)
                {
                    if(!connected)return true;
                    if(!inner||!outer||!outer.isActiveAndEnabled||inner==outer||outer.transform.IsChildOf(wire.transform)||!contact||!authored||
                        contact!=connectedSource||contact.Wire!=wire||AuthoredCounterpart(contact,root,sourceRoot)!=authored||
                        !AuthoredCounterpart(outer,root,sourceRoot))return false;
                    var pair=TerminalPair(inner,outer);
                    return nativeEdges.Count(e=>e.A&&e.B&&e.Kind==SparkConnectionKind.Wire&&
                        TerminalPair(e.A,e.B)==pair)==1&&local.Add(pair);
                }
                if(!Contact(wire.HasTerminalAConnection,wire.TerminalA,wire.ConnectedTerminalA,wire.ContactA,
                    wire.ConnectedSourceA,source.ContactA)||
                    !Contact(wire.HasTerminalBConnection,wire.TerminalB,wire.ConnectedTerminalB,wire.ContactB,
                    wire.ConnectedSourceB,source.ContactB))continue;
                foreach(var pair in local)
                    if(!contacts.Add(pair)){reason="Duplicate native harness contact.";return false;}
                if(wire.IsFullyConnected)
                {
                    var pair=TerminalPair(wire.ConnectedTerminalA,wire.ConnectedTerminalB);
                    if(pair.Item1==pair.Item2||!nativeHarnessPairs.Add(pair))
                    {reason="Shorted or duplicate native harness.";return false;}
                }
            }
            // Do not let an authored harness (or chain of them) merge distinct planned nets.
            if(nativeHarnessPairs.Count==0)return true;
            var all=new HashSet<(int,int)>(expected);all.UnionWith(nativeHarnessPairs);
            var nodes=expected.SelectMany(e=>new[]{e.Item1,e.Item2}).Distinct().ToArray();
            for(int i=0;i<nodes.Length;i++)for(int j=i+1;j<nodes.Length;j++)
                if(PairReachable(all,nodes[i],nodes[j])&&!PairReachable(expected,nodes[i],nodes[j]))
                {reason="Authored harness joins different native contract nets.";return false;}
            return true;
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
            bool pending=mode==OperatingMode.Auto&&HasSourceSlot;
            if(pending&&!TryNativeStock(level,out _,out _,out _,out reason))return null;
            if(!ValidateNativeDraft(level,nativeDraft,out reason,requireIsolation:mode!=OperatingMode.Auto,allowPendingSlot:pending))return null;
            return nativeDraft;
        }

        private bool ValidateNativeDraft(SparkAILevelContext level,SparkNativeWiringPlan plan,out string reason,bool requireIsolation=true,bool allowPendingSlot=false)
        {
            reason=null;
            if(!NativeDraft(plan)||nativeLayout!=level.Layout||nativeRecord==null || nativeRecord.definition!=level.Definition
                || nativeRecord.source!=executive.ActiveLevelManager.LayoutLoader.ActiveSourcePrefab
                || plan.IsApproved || nativeRecord.pairs==null || nativeRecord.pairs.Length!=plan.Wires.Count
                || !plan.ValidateStructure(out reason))
            {reason=reason??"Native contract identity or structure changed.";return false;}
            if(requireIsolation&&HasActivePower(level.Layout)){reason="Isolate the virtual supply before native AI wiring.";return false;}
            var expected=new HashSet<(int,int)>();
            for(int i=0;i<plan.Wires.Count;i++)
            {
                var p=nativeRecord.pairs[i];var w=plan.Wires[i];
                if(p==null||p.fromId!=w.fromId||p.toId!=w.toId)
                {reason="Native contract changed.";return false;}
                if(!ValidPair(level,w,out var a,out var b,out reason))
                {
                    if(allowPendingSlot&&SourcePairPending(level,w)){reason=null;continue;}
                    return false;
                }
                if(circuitCommissioning&&activePairSwap!=null&&plan==activePlan&&SwapCommissionMission(plan.LevelNumber))
                    activePairSwap.Map(ref a,ref b);
                if(!expected.Add(TerminalPair(a,b))){reason="Two aliases identify the same physical pair.";return false;}
            }
            var jumper=circuitCommissioning&&plan==activePlan&&plan.LevelNumber==39&&
                activeIsolationJumper!=null&&activeIsolationJumper.admitted?activeIsolationJumper:null;
            if(jumper!=null&&(!jumper.a||!jumper.b||!expected.Add(TerminalPair(jumper.a,jumper.b))))
            {reason="Temporary isolation return pair overlaps the native contract.";return false;}
            // Native shelf items need not be reparented to the board. Admit only
            // the two currently installed, bridge-resolved resistor terminals.
            var installedEndpoints=InstalledSourceEndpoints(level);
            bool InCircuit(SparkTerminal t)=>t&&(t.transform.IsChildOf(level.Layout.transform)||installedEndpoints.Contains(t));
            var circuit=executive.ActiveLevelManager.CircuitSystem;
            nativeEdges.Clear();circuit.CopyConnections(nativeEdges);
            var actual=new HashSet<(int,int)>();
            var contacts=new HashSet<(int,int)>();
            if(!CollectAuthoredHarness(level,expected,contacts,out reason))return false;
            foreach(var edge in nativeEdges)
            {
                if(!edge.A||!edge.B)continue;
                if(!InCircuit(edge.A)&&!InCircuit(edge.B))continue;
                var pair=TerminalPair(edge.A,edge.B);
                if(edge.Kind==SparkConnectionKind.Wire)
                {
                    if(contacts.Contains(pair))continue;
                    if(!expected.Contains(pair)||nativeHarnessPairs.Contains(pair)||!actual.Add(pair))
                    {reason="Existing unrelated or duplicate wire: "+edge.A.name+" / "+edge.B.name+". AI preserves player wiring.";return false;}
                }
                else if(expected.Contains(pair))
                {reason="Expected wire pair is occupied by a different connection kind.";return false;}
            }
            // Actual terminal admission is still checked by the player's native wire tool.
            var remaining=new Dictionary<SparkTerminal,int>();
            foreach(var w in plan.Wires)
            {
                if(!ValidPair(level,w,out var a,out var b,out reason))
                {
                    if(allowPendingSlot&&SourcePairPending(level,w)){reason=null;continue;}
                    return false;
                }
                if(circuitCommissioning&&activePairSwap!=null&&plan==activePlan&&SwapCommissionMission(plan.LevelNumber))
                    activePairSwap.Map(ref a,ref b);
                if(actual.Contains(TerminalPair(a,b))||nativeHarnessPairs.Contains(TerminalPair(a,b)))continue;
                if(!a.CanConnectTo(b,SparkConnectionKind.Wire,SparkConnectionDirection.Bidirectional,out reason))return false;
                remaining[a]=remaining.TryGetValue(a,out int ca)?ca+1:1;
                remaining[b]=remaining.TryGetValue(b,out int cb)?cb+1:1;
            }
            if(jumper!=null)
            {
                var ja=jumper.a;var jb=jumper.b;var pair=TerminalPair(ja,jb);
                if(nativeHarnessPairs.Contains(pair)){reason="Temporary jumper cannot be a built-in connection.";return false;}
                if(!actual.Contains(pair))
                {
                    if(!ja.CanConnectTo(jb,SparkConnectionKind.Wire,SparkConnectionDirection.Bidirectional,out reason))return false;
                    remaining[ja]=remaining.TryGetValue(ja,out int jca)?jca+1:1;
                    remaining[jb]=remaining.TryGetValue(jb,out int jcb)?jcb+1:1;
                }
            }
            foreach(var entry in remaining)
                if(entry.Key.ConnectionCount+entry.Value>entry.Key.MaxConnections)
                {reason="Native terminal capacity insufficient for all remaining wires: "+entry.Key.name;return false;}
            return true;
        }

        // Reviewed four-slot static network: reuse existing native shelf, wire and
        // power leases. No new approvals or mutations of the review asset.
        private sealed class Bridge20
        {
            internal SparkLevelLayout layout,prefab;
            internal SparkPowerSupply supply;
            internal SparkSwitch control;
            internal SparkLCDMeter meter;
            internal SparkShelfSlot[] slots;
            internal SparkObjectShelf shelf;
            internal SparkManualShelfPlacement placement;
        }
        private static readonly string[] Bridge20Aliases={"R_LTOP","R_LBOTTOM","R_RTOP","R_RBOTTOM"};
        private static readonly string[] Bridge20Slots={"Register_Slot_L_TOP","Register_Slot_L_BOTTOM","Register_Slot_R_TOP","Register_Slot_R_BOTTOM"};
        private static readonly float[] Bridge20Ohms={330,470,330,470};
        private static readonly (string a,string b)[] Bridge20Pairs={
            ("SwitchOutput","R_LTOP_Input"),("R_LTOP_Output","Battery_negative__1_"),
            ("R_LBOTTOM_Input","Battery_negative__1_"),("Battery_negative__1_","LCD_Terminal_B"),
            ("R_LTOP_Input","R_RTOP_Input"),("R_RTOP_Output","Battery_negative__2_"),
            ("Battery_negative__2_","R_RBOTTOM_Input"),("Battery_negative","R_LBOTTOM_Output"),
            ("R_LBOTTOM_Output","R_RBOTTOM_Output"),("Battery_negative__2_","LCD_Terminal_A")};
        private static bool Bridge20Stock(SparkShelfItem stock,float ohms) =>
            stock&&stock.TryGetComponent<SparkResistor>(out var r)&&Mathf.Approximately(r.ResistanceOhms,ohms)&&
            !r.IsBurned&&25f/ohms<=r.MaximumPowerWatts;
        private bool TryBindBridge20(SparkNativeWiringPlan plan,SparkAILevelContext level,out Bridge20 q,out string reason)
        {
            q=null;reason="Level 20 requires its exact previously approved bridge layout, wiring and electrical targets.";
            var def=level.Definition;var layout=level.Layout;var prefab=executive.ActiveLevelManager.LayoutLoader.ActiveSourcePrefab;
            if(!plan||plan.LevelNumber!=20||!plan.IsApproved||!plan.HasRevisionReview||
                plan.SchematicReference!="level-20-complete-wiring"||plan.Wires.Count!=Bridge20Pairs.Length||
                !plan.Wires.Zip(Bridge20Pairs,(w,p)=>w!=null&&w.fromId==p.a&&w.toId==p.b).All(x=>x)||
                !prefab||def.LevelNumber!=20||def.SourceCount!=1||def.TargetCount!=5||
                !def.RequireClosedReturn||!def.RejectShortCircuit||!def.RejectTargetShort||
                def.CompletionModeValue!=SparkLevelDefinition.CompletionMode.AllTargets||
                !def.Description.Contains("RIGHT TOP workstation initially has an incorrect 220 ohm resistor")||
                !def.Targets.Select(x=>x.TargetId).SequenceEqual(new[]{"level20_bridge_balance","level20_midpoint_voltage",
                    "level20_left_current","level20_right_current","level20_source_current"})||
                !plan.MatchesReviewedLayout(def,prefab,out reason))return false;
            var declared=def.PowerSources[0];var binding=layout.SceneBindings;
            if(declared.SourceName!="PowerSupply_01"||declared.PositiveTerminalId!="Battery_positive"||
                declared.NegativeTerminalId!="Battery_negative"||!Mathf.Approximately(declared.NominalVoltage,5f)||
                !binding.TryGetComponent(declared.SourceName,out var sc)||sc is not SparkPowerSupply supply||
                !binding.TryGetComponent("Power_Switch",out var sw)||sw is not SparkSwitch control||
                !binding.TryGetComponent("LCD_Displey",out var mm)||mm is not SparkLCDMeter meter||
                !Mathf.Approximately(supply.OutputVoltage,5f)||!Mathf.Approximately(supply.CurrentLimit,1f)||
                !supply.isActiveAndEnabled||!supply.ElectricalEnabled||!control.isActiveAndEnabled||!control.ElectricalEnabled||
                !meter.isActiveAndEnabled||!meter.ElectricalEnabled||meter.IsInlineCurrentMode||meter.MeterResistanceOhms<1000f||
                layout.GetComponentsInChildren<SparkPowerSupply>(false).Count(x=>x&&x.isActiveAndEnabled)!=1)
            {reason="Native bridge source/switch/voltage meter identity or rating differs.";return false;}
            var slots=new SparkShelfSlot[4];
            for(int i=0;i<slots.Length;i++)
            {
                string slotId=Bridge20Slots[i],alias=Bridge20Aliases[i];
                var found=layout.GetComponentsInChildren<SparkShelfSlot>(true).Where(x=>x&&x.isActiveAndEnabled&&
                    x.Kind==SparkShelfSlotKind.Workstation&&x.SlotId==slotId).ToArray();
                if(found.Length!=1||!found[0].EnableSmartBinding||!found[0].HasValidSmartBindingIds||
                    found[0].RuntimeComponentId!=alias+"_Component"||found[0].RuntimeTerminalAId!=alias+"_Input"||
                    found[0].RuntimeTerminalBId!=alias+"_Output")
                {reason="Four native resistor workstations must publish their exact aliases.";return false;}
                slots[i]=found[0];
            }
            var shelves=FindObjectsByType<SparkObjectShelf>(FindObjectsSortMode.None).Where(x=>x&&x.isActiveAndEnabled).ToArray();
            var tools=FindObjectsByType<SparkManualShelfPlacement>(FindObjectsSortMode.None).Where(x=>x&&x.isActiveAndEnabled).ToArray();
            if(shelves.Length!=1||tools.Length!=1||tools[0].HasSelection)
            {reason="Native shelf or selection tool unavailable.";return false;}
            q=new Bridge20{layout=layout,prefab=prefab,supply=supply,control=control,meter=meter,slots=slots,shelf=shelves[0],placement=tools[0]};
            return true;
        }
        // Exact alias and ownership proof; empty slots remain empty until the native
        // shelf settles and publishes both aliases. No synthetic endpoint objects.
        private bool ReadBridge20(Bridge20 q,SparkAILevelContext level,bool requireStock,bool requireWires,
            out List<(SparkTerminal a,SparkTerminal b)> missing,out string reason)
        {
            missing=new();reason="Bridge bindings, stock or wiring changed.";
            if(q==null||q.layout!=level.Layout||!q.supply||!q.control||!q.meter||
                !q.supply.isActiveAndEnabled||!q.supply.ElectricalEnabled||!q.control.isActiveAndEnabled||!q.control.ElectricalEnabled||
                !q.meter.isActiveAndEnabled||!q.meter.ElectricalEnabled||q.meter.IsInlineCurrentMode||
                q.meter.MeterResistanceOhms<1000f||!Mathf.Approximately(q.supply.OutputVoltage,5f)||
                !Mathf.Approximately(q.supply.CurrentLimit,1f)||q.supply.IsOverloaded)return false;
            var binding=level.Layout.SceneBindings;
            var aliases=new Dictionary<string,SparkTerminal>(StringComparer.Ordinal);
            bool Fixed(string id,SparkTerminal terminal)
            {
                if(!terminal||!terminal.isActiveAndEnabled||binding.ResolveLiveTerminal(level.Layout,id,out var t)!=
                    SparkLevelSceneBindings.TerminalResolution.Resolved||t!=terminal||
                    !AuthoredCounterpart(t,level.Layout.transform,q.prefab.transform))return false;
                aliases[id]=t;return true;
            }
            if(!Fixed("Battery_positive",q.supply.PositiveTerminal)||!Fixed("Battery_negative",q.supply.NegativeTerminal)||
                !Fixed("SwitchInput",q.control.InputTerminal)||!Fixed("SwitchOutput",q.control.OutputTerminal)||
                !Fixed("LCD_Terminal_A",q.meter.TerminalA)||!Fixed("LCD_Terminal_B",q.meter.TerminalB))return false;
            foreach(string id in new[]{"Battery_negative__1_","Battery_negative__2_"})
                if(binding.ResolveLiveTerminal(level.Layout,id,out var t)!=SparkLevelSceneBindings.TerminalResolution.Resolved||
                    !Fixed(id,t))return false;
            for(int i=0;i<4;i++)
            {
                var slot=q.slots[i];var alias=Bridge20Aliases[i];var item=slot?slot.InstalledItem:null;
                if(!slot||!slot.isActiveAndEnabled||!slot.transform.IsChildOf(level.Layout.transform))return false;
                if(!item)
                {
                    if(requireStock||slot.Occupant||
                        binding.ResolveLiveTerminal(level.Layout,alias+"_Input",out _)!=SparkLevelSceneBindings.TerminalResolution.RUNTIME_SLOT_UNPOPULATED||
                        binding.ResolveLiveTerminal(level.Layout,alias+"_Output",out _)!=SparkLevelSceneBindings.TerminalResolution.RUNTIME_SLOT_UNPOPULATED)return false;
                    continue;
                }
                if(item.IsMoving||item.CurrentSlot!=slot||!item.TryGetComponent<SparkResistor>(out var r)||
                    !r.isActiveAndEnabled||!r.ElectricalEnabled||r.IsBurned||r.IsOverPower||
                    requireStock&&!Bridge20Stock(item,Bridge20Ohms[i])||
                    !binding.TryGetComponent(alias+"_Component",out var bound)||bound!=r||
                    binding.ResolveLiveTerminal(level.Layout,alias+"_Input",out var a)!=SparkLevelSceneBindings.TerminalResolution.Resolved||
                    binding.ResolveLiveTerminal(level.Layout,alias+"_Output",out var b)!=SparkLevelSceneBindings.TerminalResolution.Resolved||
                    !a||!b||a==b||a.Owner!=r||b.Owner!=r||!r.TerminalA||!r.TerminalB||
                    TerminalPair(a,b)!=TerminalPair(r.TerminalA,r.TerminalB))return false;
                aliases[alias+"_Input"]=a;aliases[alias+"_Output"]=b;
            }
            if(aliases.Values.Distinct().Count()!=aliases.Count)return false;
            var pairs=Bridge20Pairs.Concat(new[]{(a:"Battery_positive",b:"SwitchInput")});
            var expected=new HashSet<(int,int)>();var resolved=new List<(SparkTerminal a,SparkTerminal b)>();
            foreach(var p in pairs)
                if(aliases.TryGetValue(p.a,out var a)&&aliases.TryGetValue(p.b,out var b))
                {if(!expected.Add(TerminalPair(a,b)))return false;resolved.Add((a,b));}
                else if(requireStock)return false;
            var circuit=executive.ActiveLevelManager.CircuitSystem;
            nativeEdges.Clear();circuit.CopyConnections(nativeEdges);
            var contacts=new HashSet<(int,int)>();
            if(!CollectAuthoredHarness(level,expected,contacts,out reason,q.prefab))return false;
            if(!nativeHarnessPairs.IsSubsetOf(expected))
            {reason="Unreviewed conductive native harness; bridge power blocked.";return false;}
            var actual=new HashSet<(int,int)>();var endpoints=new HashSet<SparkTerminal>(aliases.Values);
            bool InCircuit(SparkTerminal t)=>t&&(t.transform.IsChildOf(level.Layout.transform)||endpoints.Contains(t));
            foreach(var edge in nativeEdges)
            {
                if(!edge.A||!edge.B||(!InCircuit(edge.A)&&!InCircuit(edge.B)))continue;
                var pair=TerminalPair(edge.A,edge.B);
                if(edge.Kind==SparkConnectionKind.Wire&&contacts.Contains(pair))continue;
                if(edge.Kind!=SparkConnectionKind.Wire||!expected.Contains(pair)||nativeHarnessPairs.Contains(pair)||!actual.Add(pair))
                {reason="Unrelated or duplicate bridge wiring; player cables preserved.";return false;}
            }
            foreach(var pair in resolved)
                if(!actual.Contains(TerminalPair(pair.a,pair.b))&&!nativeHarnessPairs.Contains(TerminalPair(pair.a,pair.b)))
                {
                    if(requireWires){reason="Bridge contract is incomplete.";return false;}
                    if(!pair.a.CanConnectTo(pair.b,SparkConnectionKind.Wire,SparkConnectionDirection.Bidirectional,out reason))return false;
                    missing.Add(pair);
                }
            if(missing.SelectMany(x=>new[]{x.a,x.b}).GroupBy(x=>x).Any(g=>g.Key.ConnectionCount+g.Count()>g.Key.MaxConnections))
            {reason="Bridge terminal capacity insufficient.";return false;}
            reason=null;return true;
        }
        private string StartBridge20(SparkNativeWiringPlan plan,LevelGamePlayManager manager,SparkAILevelContext level)
        {
            if(manager.IsCompleted||manager.IsFailed||!BoardToolsIdle())return Message("Restart the native bridge or release active tools.");
            if(!TryBindBridge20(plan,level,out var q,out var reason)||
                !ReadBridge20(q,level,false,false,out _,out reason))return Message(reason??"Bridge admission refused.");
            activePlan=plan;activeRoot=level.Layout.transform;activeCircuit=manager.CircuitSystem;
            cancelRequested=pauseRequested=false;completedSteps=0;totalSteps=17;
            currentAction="Native four-slot bridge commissioning";WiringOperationRevision++;
            SetPhase(ExecutionPhase.Running);
            activeRoutine=StartCoroutine(GuardV12Routine(RunBridge20(plan,q,manager)));
            return Message("AUTO started: reviewed four-resistor bridge, native stock and power commissioning.");
        }
        private IEnumerator RunBridge20(SparkNativeWiringPlan plan,Bridge20 q,LevelGamePlayManager manager)
        {
            yield return null;
            string reason=null;
            bool Valid(bool powered)=>mode==OperatingMode.Auto&&!cancelRequested&&!pauseRequested&&
                q.layout&&q.supply&&q.control&&q.meter&&q.shelf&&q.placement&&
                q.supply.isActiveAndEnabled&&q.supply.ElectricalEnabled&&q.supply.IsOutputActive==powered&&
                ContextMatches(out _,!powered)&&!BodyHoldsEngineering(out _)&&BoardToolsIdle()&&!q.placement.HasSelection;
            nativeCommissionSupply=q.supply;
            if(cancelRequested||pauseRequested||!ContextMatches(out reason,false)||
                !SetNativeCommissionOutput(q.supply,false).Succeeded||q.supply.IsOutputActive||!Valid(false))
            {FinishFailure(reason??"Could not isolate bridge supply.");yield break;}
            if(q.control.IsClosed)
            {
                var off=q.control.Toggle(new SparkInteractionContext(this,q.control,SparkInteractionType.Toggle,
                    SparkToolType.Select,q.control.transform.position,Vector3.up,default,q.control.gameObject));
                if(!off.Succeeded||q.control.IsClosed){FinishFailure("Native switch refuses isolation.");yield break;}
            }
            completedSteps++;
            for(int i=0;i<4;i++)
            {
                if(!Valid(false)||q.control.IsClosed||!GetContext(out _,out var level,out reason)||
                    !ReadBridge20(q,level,false,false,out _,out reason))
                {FinishFailure(reason??"Bridge stock admission changed.");yield break;}
                var slot=q.slots[i];float ohms=Bridge20Ohms[i];var item=slot.InstalledItem;
                currentAction="Verify "+slot.SlotId+" / "+ohms+" ohm";
                if(!Bridge20Stock(item,ohms))
                {
                    // Never disconnect a player's cable to make a replacement fit.
                    var stock=q.shelf.RegisteredItems.Where(x=>x&&x.IsInStorage&&x.CurrentSlot&&
                        x.CurrentSlot==x.PreferredStorageSlot&&x.CurrentSlot.InstalledItem==x&&x.CanBeSelected&&
                        Bridge20Stock(x,ohms)&&q.placement.AllowsPlacement(x,slot)&&q.shelf.CanMoveItemSafely(x))
                        .OrderBy(x=>x.ItemId,StringComparer.Ordinal).ToArray();
                    if(stock.Length==0||stock.Length>1&&stock[0].ItemId==stock[1].ItemId)
                    {FinishFailure("Eligible native stock missing or ambiguous.");yield break;}
                    if(item)
                    {
                        if(!q.shelf.CanMoveItemSafely(item)||!q.placement.TryReturnItem(item))
                        {FinishFailure("Wrong installed resistor is wired or cannot return safely. Native wiring preserved.");yield break;}
                        double returned=Time.realtimeSinceStartupAsDouble+15d;
                        while(Valid(false)&&(item.IsMoving||slot.Occupant)&&Time.realtimeSinceStartupAsDouble<returned)yield return null;
                        if(!Valid(false)||item.IsMoving||slot.Occupant||!item.IsInStorage)
                        {FinishFailure("Native stock return did not settle.");yield break;}
                    }
                    item=stock[0];
                    if(!Valid(false)||!slot.CanAccept(item)||!q.shelf.CanMoveItemSafely(item))
                    {FinishFailure("Native stock placement admission changed.");yield break;}
                    bool accepted=false;
                    try{accepted=q.placement.SelectItem(item)&&q.placement.SelectedItem==item&&q.placement.TryPlaceAt(slot);}
                    finally{if(q.placement&&q.placement.SelectedItem==item)q.placement.CancelSelection();}
                    if(!accepted){FinishFailure("Native shelf rejected bridge placement.");yield break;}
                    double installed=Time.realtimeSinceStartupAsDouble+15d;
                    while(Valid(false)&&Time.realtimeSinceStartupAsDouble<installed)
                    {
                        if(!item.IsMoving&&slot.InstalledItem==item&&ReadBridge20(q,level,false,false,out _,out reason))break;
                        yield return null;
                    }
                    if(!Valid(false)||item.IsMoving||slot.InstalledItem!=item||
                        !ReadBridge20(q,level,false,false,out _,out reason))
                    {FinishFailure(reason??"Native stock binding did not settle.");yield break;}
                }
                completedSteps++;Note("Native bridge resistor verified: "+slot.SlotId,false);
            }
            if(!GetContext(out _,out var finalLevel,out reason)){FinishFailure(reason);yield break;}
            // Include the source-declared switched feed if it is not already native.
            for(int i=0;i<11;i++)
            {
                if(!Valid(false)||q.control.IsClosed||!ReadBridge20(q,finalLevel,true,false,out var pending,out reason))
                {FinishFailure(reason??"Bridge wiring admission changed.");yield break;}
                if(pending.Count==0)break;
                var pair=pending[0];currentAction="Commit reviewed bridge wire";
                int rev=activeCircuit.TopologyVersion;
                if(!CommitNativeExactAutoWire(pair.a,pair.b,out reason)||activeCircuit.TopologyVersion!=rev+1)
                {FinishFailure(reason??"Native bridge wire revision mismatch.");yield break;}
                yield return null;
            }
            if(!Valid(false)||!ReadBridge20(q,finalLevel,true,true,out _,out reason))
            {FinishFailure(reason??"Four-resistor bridge incomplete.");yield break;}
            completedSteps+=11;Note("All eleven bridge pairs verified (including source feed).",false);
            if(q.control.IsClosed){FinishFailure("Bridge switch changed while isolated.");yield break;}
            var closed=q.control.Toggle(new SparkInteractionContext(this,q.control,SparkInteractionType.Toggle,
                SparkToolType.Select,q.control.transform.position,Vector3.up,default,q.control.gameObject));
            if(!closed.Succeeded||!q.control.IsClosed){FinishFailure("Native bridge switch refuses closure.");yield break;}
            int topology=activeCircuit.TopologyVersion;
            double until=Time.realtimeSinceStartupAsDouble+8d;
            while(Valid(false)&&!manager.HasCurrentElectricalEvaluation&&Time.realtimeSinceStartupAsDouble<until)
            {manager.EvaluateNow();yield return null;}
            if(!Valid(false)||!manager.HasCurrentElectricalEvaluation||manager.SourceShorted||manager.TargetShorted||manager.Overloaded||
                activeCircuit.TopologyVersion!=topology||!ReadBridge20(q,finalLevel,true,true,out _,out reason))
            {FinishFailure(reason??"Isolated electrical bridge safety gate failed.");yield break;}
            int priorSolve=manager.LastEvaluatedSolveRevision;
            if(!SetNativeCommissionOutput(q.supply,true).Succeeded||!q.supply.IsOutputActive)
            {FinishFailure("Native bridge power refused.");yield break;}
            currentAction="Verify official five bridge objectives";until=Time.realtimeSinceStartupAsDouble+12d;float next=0;
            while(Time.realtimeSinceStartupAsDouble<until)
            {
                if(!Valid(true)||!q.control.IsClosed||activeCircuit.TopologyVersion!=topology||
                    !ReadBridge20(q,finalLevel,true,true,out _,out reason)||manager.IsFailed||
                    manager.SourceShorted||manager.TargetShorted||manager.Overloaded)
                {FinishFailure(reason??"Native powered bridge safety gate rejected.");yield break;}
                if(NativeGateVerified(()=>manager.HasCurrentElectricalEvaluation&&manager.LastEvaluatedSolveRevision!=priorSolve&&
                    manager.IsCompleted&&manager.SatisfiedTargetCount==5&&!manager.SourceShorted&&!manager.TargetShorted&&!manager.Overloaded,ref next))
                {completedSteps++;FinishSuccess("Native four-resistor bridge and all five official electrical objectives verified.");yield break;}
                yield return null;
            }
            FinishFailure("Bridge official objectives did not verify; output isolated.");
        }

        // Native RC/diode curriculum: one exact recipe executor, no generated approvals,
        // no inferred screen topology, no synthetic objectives.
        private sealed class EarlyPart
        {
            internal readonly string slot,component,a,b;
            internal readonly char kind;
            internal readonly float value;
            internal EarlyPart(string slot,string component,string a,string b,char kind,float value)
            {this.slot=slot;this.component=component;this.a=a;this.b=b;this.kind=kind;this.value=value;}
            internal SparkElectricalComponent Match(SparkShelfItem item)
            {
                if(!item)return null;
                if(kind=='R'&&item.TryGetComponent<SparkResistor>(out var r)&&
                    Mathf.Approximately(r.ResistanceOhms,value)&&!r.IsBurned&&!r.IsOverPower&&25f/value<=r.MaximumPowerWatts)return r;
                if(kind=='D'&&item.TryGetComponent<SparkDiode>(out var d)&&
                    d.DisplayName.Contains("1N4007",StringComparison.OrdinalIgnoreCase)&&
                    Mathf.Approximately(d.ForwardVoltage,value)&&!d.IsReverseFault)return d;
                if(kind=='C'&&item.TryGetComponent<SparkCapacitor>(out var c)&&
                    Mathf.Approximately(c.CapacitanceFarads,value)&&c.VoltageRating>=16f&&!c.IsOverVoltage)return c;
                return null;
            }
            internal bool Pins(SparkElectricalComponent c,SparkTerminal x,SparkTerminal y)=>
                c&&x&&y&&x!=y&&x.Owner==c&&y.Owner==c&&(c switch{
                    // A/B are solver endpoints, not the workstation's logical input/output order.
                    // Original resistor prefabs serialize A=Register_Output, B=Register_Input.
                    // Preserve the native alias order for wiring; only membership is unordered.
                    SparkResistor r=>r.TerminalA&&r.TerminalB&&r.TerminalA!=r.TerminalB&&
                        ((r.TerminalA==x&&r.TerminalB==y)||(r.TerminalA==y&&r.TerminalB==x)),
                    SparkDiode d=>d.AnodeTerminal==x&&d.CathodeTerminal==y,
                    SparkCapacitor cap=>cap.PositiveTerminal==x&&cap.NegativeTerminal==y,
                    _=>false});
        }
        private sealed class EarlyRecipe
        {
            internal readonly int n;
            internal readonly string description;
            internal readonly string[] targets;
            internal readonly EarlyPart[] parts;
            internal readonly (string a,string b)[] pairs;
            internal EarlyRecipe(int n,string description,string[] targets,EarlyPart[] parts,(string,string)[] pairs)
            {this.n=n;this.description=description;this.targets=targets;this.parts=parts;this.pairs=pairs;}
        }
        private static EarlyRecipe EarlyCircuitRecipe(int n)
        {
            switch(n)
            {
                case 21:return new EarlyRecipe(21,"Build a 5 V RC charging circuit with a 1 kOhm resistor and 1000 uF capacitor. Charge the capacitor near 5 V and verify that the charging resistor voltage drop settles near zero.",new[]{"level21_supply","level21_capacitor_voltage","level21_resistor_settled"},new[]{new EarlyPart("Register_Slot_L_TOP","R_CHARGE_Component","R_CHARGE_Input","R_CHARGE_Output",'R',1000f),new EarlyPart("Capacitor_Slot_01","C_STORE_Component","C_STORE_Input","C_STORE_Output",'C',0.001f)},new[]{("Battery_positive","SwitchInput"),("SwitchOutput","R_CHARGE_Input"),("R_CHARGE_Output","C_STORE_Input"),("C_STORE_Output","Battery_negative"),("LCD_Terminal_A","C_STORE_Input"),("LCD_Terminal_B","C_STORE_Output")});
                case 22:return new EarlyRecipe(22,"Build a 5 V forward-biased diode and green LED indicator circuit. Identify anode and cathode, place the 1N4007 correctly, and confirm safe LED current.",new[]{"level22_supply","level22_diode_forward","level22_led_on","level22_safe_current"},new[]{new EarlyPart("Slot_01","R_LIMIT_Component","R_LIMIT_Input","R_LIMIT_Output",'R',330f),new EarlyPart("Slot_02","D_PROTECT_Component","D_PROTECT_Anode","D_PROTECT_Cathode",'D',0.7f)},new[]{("Battery_positive","SwitchInput"),("SwitchOutput","R_LIMIT_Input"),("R_LIMIT_Output","D_PROTECT_Anode"),("D_PROTECT_Cathode","LED_Anode"),("LED_Cathode","Battery_negative")});
                case 23:return new EarlyRecipe(23,"Build a 5 V circuit using a 150 ohm current-limiting resistor, three forward-biased 1N4007 diodes in series, and a green LED. Verify diode polarity, safe current, and illumination.",new[]{"level23_supply","level23_diode1","level23_diode2","level23_diode3","level23_led_on","level23_safe_current"},new[]{new EarlyPart("Slot_01","R_LIMIT_Component","R_LIMIT_Input","R_LIMIT_Output",'R',150f),new EarlyPart("Slot_02","D_SERIES_1_Component","D_SERIES_1_Anode","D_SERIES_1_Cathode",'D',0.7f),new EarlyPart("Slot_03","D_SERIES_2_Component","D_SERIES_2_Anode","D_SERIES_2_Cathode",'D',0.7f),new EarlyPart("Slot_04","D_SERIES_3_Component","D_SERIES_3_Anode","D_SERIES_3_Cathode",'D',0.7f)},new[]{("Battery_positive","SwitchInput"),("SwitchOutput","R_LIMIT_Input"),("R_LIMIT_Output","D_SERIES_1_Anode"),("D_SERIES_1_Cathode","D_SERIES_2_Anode"),("D_SERIES_2_Cathode","D_SERIES_3_Anode"),("D_SERIES_3_Cathode","LED_Anode"),("LED_Cathode","Battery_negative")});
                case 24:return new EarlyRecipe(24,"Build a 5 V circuit using a 330 ohm resistor and two antiparallel 1N4007 diodes. The forward diode must conduct, the reverse diode must block, and the green LED must illuminate at safe current.",new[]{"level24_supply","level24_d1_forward","level24_d2_blocked","level24_led_on","level24_safe_current","level24_resistor_voltage"},new[]{new EarlyPart("Slot_01","R_LIMIT_Component","R_LIMIT_Input","R_LIMIT_Output",'R',330f),new EarlyPart("Slot_02","D_FORWARD_Component","D_FORWARD_Anode","D_FORWARD_Cathode",'D',0.7f),new EarlyPart("Slot_03","D_REVERSE_Component","D_REVERSE_Anode","D_REVERSE_Cathode",'D',0.7f)},new[]{("Battery_positive","SwitchInput"),("SwitchOutput","R_LIMIT_Input"),("R_LIMIT_Output","D_FORWARD_Anode"),("D_FORWARD_Anode","D_REVERSE_Cathode"),("D_FORWARD_Cathode","D_REVERSE_Anode"),("D_FORWARD_Cathode","LED_Anode"),("LED_Cathode","Battery_negative")});
                case 25:return new EarlyRecipe(25,"Build a 5 V diode OR gate using two independently controlled switches, two forward-biased 1N4007 diodes, a common 330 ohm resistor, and a green LED. With switch A ON and switch B OFF, verify the forward path and safe current. Test the other switch states using the truth table.",new[]{"level25_supply","level25_diode_a","level25_led_on","level25_safe_current","level25_resistor_voltage"},new[]{new EarlyPart("Slot_01","R_LIMIT_Component","R_LIMIT_Input","R_LIMIT_Output",'R',330f),new EarlyPart("Slot_02","D_OR_A_Component","D_OR_A_Anode","D_OR_A_Cathode",'D',0.7f),new EarlyPart("Slot_03","D_OR_B_Component","D_OR_B_Anode","D_OR_B_Cathode",'D',0.7f)},new[]{("Battery_positive","SwitchInput"),("Battery_positive","SwitchB_Input"),("SwitchOutput","D_OR_A_Anode"),("SwitchB_Output","D_OR_B_Anode"),("D_OR_A_Cathode","R_LIMIT_Input"),("D_OR_B_Cathode","R_LIMIT_Input"),("R_LIMIT_Output","LED_Anode"),("LED_Cathode","Battery_negative")});
                case 26:return new EarlyRecipe(26,"Build a 5 V DC four-diode bridge rectifier. Forward diodes D1 and D4 deliver current through a 220 ohm resistor and green LED while D2 and D3 block. Verify bridge polarity, safe series current and the illuminated LED.",new[]{"level26_supply","level26_diode1_forward","level26_diode4_forward","level26_led_on","level26_safe_current","level26_resistor_voltage"},new[]{new EarlyPart("Slot_01","R_LIMIT_Component","R_LIMIT_Input","R_LIMIT_Output",'R',220f),new EarlyPart("Slot_02","D_BRIDGE_1_Component","D_BRIDGE_1_Anode","D_BRIDGE_1_Cathode",'D',0.7f),new EarlyPart("Slot_04","D_BRIDGE_2_Component","D_BRIDGE_2_Anode","D_BRIDGE_2_Cathode",'D',0.7f),new EarlyPart("Slot_03","D_BRIDGE_3_Component","D_BRIDGE_3_Anode","D_BRIDGE_3_Cathode",'D',0.7f),new EarlyPart("Slot_05","D_BRIDGE_4_Component","D_BRIDGE_4_Anode","D_BRIDGE_4_Cathode",'D',0.7f)},new[]{("Battery_positive","SwitchInput"),("SwitchOutput","D_BRIDGE_1_Anode"),("D_BRIDGE_1_Anode","D_BRIDGE_3_Cathode"),("Battery_negative","D_BRIDGE_4_Cathode"),("D_BRIDGE_4_Cathode","D_BRIDGE_2_Anode"),("D_BRIDGE_1_Cathode","D_BRIDGE_2_Cathode"),("D_BRIDGE_4_Anode","D_BRIDGE_3_Anode"),("D_BRIDGE_1_Cathode","R_LIMIT_Input"),("R_LIMIT_Output","LED_Anode"),("LED_Cathode","D_BRIDGE_4_Anode")});
                case 27:return new EarlyRecipe(27,"Build a 5 V DC diode-isolated reservoir circuit. A 220 ohm charging resistor feeds a 1000 uF capacitor and a 330 ohm LED load branch. Observe capacitor charging and confirm the stable output. This level demonstrates DC energy storage, not AC ripple suppression.",new[]{"level27_supply","level27_diode_forward","level27_cap_charge","level27_led_on","level27_safe_current","level27_charge_resistor"},new[]{new EarlyPart("Slot_01","D_ISOLATE_Component","D_ISOLATE_Anode","D_ISOLATE_Cathode",'D',0.7f),new EarlyPart("Slot_02","R_CHARGE_Component","R_CHARGE_Input","R_CHARGE_Output",'R',220f),new EarlyPart("Slot_03","C_RESERVOIR_Component","C_RESERVOIR_Positive","C_RESERVOIR_Negative",'C',0.001f),new EarlyPart("Slot_04","R_LED_Component","R_LED_Input","R_LED_Output",'R',330f)},new[]{("Battery_positive","SwitchInput"),("SwitchOutput","D_ISOLATE_Anode"),("D_ISOLATE_Cathode","R_CHARGE_Input"),("R_CHARGE_Output","C_RESERVOIR_Positive"),("C_RESERVOIR_Negative","Battery_negative"),("C_RESERVOIR_Positive","R_LED_Input"),("R_LED_Output","LED_Anode"),("LED_Cathode","Battery_negative")});
                default:return null;
            }
        }
        private static bool EarlyTargetsMatch(SparkLevelDefinition d)
        {
            var t=d.Targets;
            bool T(int i,int kind,string component,string a,string b,float minV,float maxV,float minI,float maxI,
                bool useV,bool useI,bool conduction)
            {
                if(i>=t.Length||t[i]==null)return false;
                var x=t[i];
                return (int)x.Type==kind&&x.TargetComponentId==component&&x.RequiredPositiveTerminalId==a&&
                    x.RequiredNegativeTerminalId==b&&Mathf.Approximately(x.MinimumVoltage,minV)&&
                    Mathf.Approximately(x.MaximumVoltage,maxV)&&Mathf.Approximately(x.MinimumCurrent,minI)&&
                    Mathf.Approximately(x.MaximumCurrent,maxI)&&Mathf.Approximately(x.MinimumPower,0f)&&
                    Mathf.Approximately(x.MaximumPower,0f)&&!x.UseMaximumPower&&x.UseMaximumVoltage==useV&&
                    x.UseMaximumCurrent==useI&&x.RequireConduction==conduction&&x.RequireElectricalEnabled&&!x.Inverted;
            }
            switch(d.LevelNumber)
            {
                case 21:return T(0,5,"PowerSupply_01","Battery_positive","Battery_negative",4.8f,5.2f,0f,0f,true,false,false)&&
                    T(1,5,"C_STORE_Component","C_STORE_Input","C_STORE_Output",4.75f,5.1f,0f,0f,true,false,false)&&
                    T(2,5,"R_CHARGE_Component","R_CHARGE_Input","R_CHARGE_Output",0f,0.25f,0f,0f,true,false,false);
                case 22:return T(0,5,"PowerSupply_01","Battery_positive","Battery_negative",4.8f,5.2f,0f,0f,true,false,false)&&
                    T(1,5,"D_PROTECT_Component","D_PROTECT_Anode","D_PROTECT_Cathode",0.45f,1f,0f,0f,true,false,false)&&
                    T(2,3,"led","LED_Anode","LED_Cathode",0f,0f,0f,0f,false,false,false)&&
                    T(3,6,"R_LIMIT_Component","R_LIMIT_Input","R_LIMIT_Output",0f,0f,0.005f,0.008f,false,true,false);
                case 23:return T(0,5,"PowerSupply_01","Battery_positive","Battery_negative",4.8f,5.2f,0f,0f,true,false,false)&&
                    T(1,5,"D_SERIES_1_Component","D_SERIES_1_Anode","D_SERIES_1_Cathode",0.45f,1f,0f,0f,true,false,false)&&
                    T(2,5,"D_SERIES_2_Component","D_SERIES_2_Anode","D_SERIES_2_Cathode",0.45f,1f,0f,0f,true,false,false)&&
                    T(3,5,"D_SERIES_3_Component","D_SERIES_3_Anode","D_SERIES_3_Cathode",0.45f,1f,0f,0f,true,false,false)&&
                    T(4,3,"led","LED_Anode","LED_Cathode",0f,0f,0f,0f,false,false,false)&&
                    T(5,6,"R_LIMIT_Component","R_LIMIT_Input","R_LIMIT_Output",0f,0f,0.0045f,0.0065f,false,true,false);
                case 24:return T(0,5,"PowerSupply_01","Battery_positive","Battery_negative",4.8f,5.2f,0f,0f,true,false,false)&&
                    T(1,5,"D_FORWARD_Component","D_FORWARD_Anode","D_FORWARD_Cathode",0.45f,1f,0f,0f,true,false,false)&&
                    T(2,6,"D_REVERSE_Component","D_REVERSE_Anode","D_REVERSE_Cathode",0f,0f,0f,0.00005f,false,true,false)&&
                    T(3,3,"led","LED_Anode","LED_Cathode",0f,0f,0f,0f,false,false,false)&&
                    T(4,6,"R_LIMIT_Component","R_LIMIT_Input","R_LIMIT_Output",0f,0f,0.005f,0.008f,false,true,false)&&
                    T(5,5,"R_LIMIT_Component","R_LIMIT_Input","R_LIMIT_Output",2f,2.6f,0f,0f,true,false,false);
                case 25:return T(0,5,"PowerSupply_01","Battery_positive","Battery_negative",4.8f,5.2f,0f,0f,true,false,false)&&
                    T(1,5,"D_OR_A_Component","D_OR_A_Anode","D_OR_A_Cathode",0.45f,1f,0f,0f,true,false,false)&&
                    T(2,3,"led","LED_Anode","LED_Cathode",0f,0f,0f,0f,false,false,false)&&
                    T(3,6,"R_LIMIT_Component","R_LIMIT_Input","R_LIMIT_Output",0f,0f,0.005f,0.008f,false,true,false)&&
                    T(4,5,"R_LIMIT_Component","R_LIMIT_Input","R_LIMIT_Output",2f,2.6f,0f,0f,true,false,false);
                case 26:return T(0,5,"PowerSupply_01","Battery_positive","Battery_negative",4.8f,5.2f,0f,0f,true,false,false)&&
                    T(1,5,"D_BRIDGE_1_Component","D_BRIDGE_1_Anode","D_BRIDGE_1_Cathode",0.45f,1f,0f,0f,true,false,false)&&
                    T(2,5,"D_BRIDGE_4_Component","D_BRIDGE_4_Anode","D_BRIDGE_4_Cathode",0.45f,1f,0f,0f,true,false,false)&&
                    T(3,3,"led","LED_Anode","LED_Cathode",0f,0f,0f,0f,false,false,false)&&
                    T(4,6,"R_LIMIT_Component","R_LIMIT_Input","R_LIMIT_Output",0f,0f,0.006f,0.009f,false,true,false)&&
                    T(5,5,"R_LIMIT_Component","R_LIMIT_Input","R_LIMIT_Output",1.3f,1.9f,0f,0f,true,false,false);
                case 27:return T(0,5,"PowerSupply_01","Battery_positive","Battery_negative",4.8f,5.2f,0f,0f,true,false,false)&&
                    T(1,5,"D_ISOLATE_Component","D_ISOLATE_Anode","D_ISOLATE_Cathode",0.45f,1f,0f,0f,true,false,false)&&
                    T(2,5,"C_RESERVOIR_Component","C_RESERVOIR_Positive","C_RESERVOIR_Negative",3.1f,3.7f,0f,0f,true,false,false)&&
                    T(3,3,"led","LED_Anode","LED_Cathode",0f,0f,0f,0f,false,false,false)&&
                    T(4,6,"R_LED_Component","R_LED_Input","R_LED_Output",0f,0f,0.003f,0.006f,false,true,false)&&
                    T(5,5,"R_CHARGE_Component","R_CHARGE_Input","R_CHARGE_Output",0.7f,1.2f,0f,0f,true,false,false);
                default:return false;
            }
        }
        private sealed class EarlyCircuit
        {
            internal EarlyRecipe recipe;
            internal SparkLevelDefinition definition;
            internal SparkLevelLayout layout,prefab;
            internal SparkPowerSupply supply;
            internal SparkSwitch main,branch;
            internal SparkLED led;
            internal SparkLCDMeter meter;
            internal SparkShelfSlot[] slots;
            internal SparkObjectShelf shelf;
            internal SparkManualShelfPlacement placement;
        }
        private bool TryBindEarlyCircuit(SparkAILevelContext level,EarlyRecipe recipe,out EarlyCircuit q,out string reason)
        {
            q=null;reason="Early-circuit definition, source or native workstation changed.";
            var d=level.Definition;var l=level.Layout;var prefab=executive.ActiveLevelManager.LayoutLoader.ActiveSourcePrefab;
            if(recipe==null||!d||!l||!prefab||prefab.LevelDefinition!=d||d.LevelNumber!=recipe.n||
                System.Text.RegularExpressions.Regex.Replace(d.Description??"",@"\s+"," ").Trim()!=recipe.description||
                d.SourceCount!=1||d.TargetCount!=recipe.targets.Length||d.RequireClosedReturn!=(recipe.n!=21)||!d.RejectShortCircuit||
                !d.RejectTargetShort||d.CompletionModeValue!=SparkLevelDefinition.CompletionMode.AllTargets||
                !d.Targets.Select(t=>t.TargetId).SequenceEqual(recipe.targets)||!EarlyTargetsMatch(d))return false;
            var source=d.PowerSources[0];var b=l.SceneBindings;
            if(source.SourceName!="PowerSupply_01"||source.PositiveTerminalId!="Battery_positive"||
                source.NegativeTerminalId!="Battery_negative"||!Mathf.Approximately(source.NominalVoltage,5f)||
                !b.TryGetComponent("PowerSupply_01",out var sc)||sc is not SparkPowerSupply supply||
                !b.TryGetComponent("Power_Switch",out var sw)||sw is not SparkSwitch main||
                !Mathf.Approximately(supply.OutputVoltage,5f)||!Mathf.Approximately(supply.CurrentLimit,1f)||
                l.GetComponentsInChildren<SparkPowerSupply>(false).Count(x=>x&&x.isActiveAndEnabled)!=1)return false;
            SparkLED led=null;SparkLCDMeter meter=null;SparkSwitch branch=null;
            if(recipe.n==21)
            {
                if(!b.TryGetComponent("LCD_Displey",out var mm)||mm is not SparkLCDMeter m||
                    m.IsInlineCurrentMode||m.MeterResistanceOhms<1000f)return false;
                meter=m;
            }
            else
            {
                if(!b.TryGetComponent("led",out var ll)||ll is not SparkLED light||
                    !Mathf.Approximately(light.ForwardVoltage,2f)||light.ReverseVoltageLimit<5f)return false;
                // Bound nominal current conservatively using the native 5 V, LED and
                // declared forward drops, then monitor the real native fault flags.
                int diodeCount=recipe.n==23?3:recipe.n==26?2:1;
                float resistance=recipe.n==23?150f:recipe.n==26?220f:330f;
                if((5f-1.9f-diodeCount*.65f)/resistance>light.MaximumForwardCurrent)return false;
                led=light;
            }
            if(recipe.n==25)
            {
                if(!b.TryGetComponent("Power_Switch_B",out var sb)||sb is not SparkSwitch other||other==main)return false;
                branch=other;
            }
            var slots=new SparkShelfSlot[recipe.parts.Length];
            for(int i=0;i<slots.Length;i++)
            {
                var part=recipe.parts[i];
                var match=l.GetComponentsInChildren<SparkShelfSlot>(true).Where(x=>x&&x.isActiveAndEnabled&&
                    x.Kind==SparkShelfSlotKind.Workstation&&x.SlotId==part.slot).ToArray();
                if(match.Length!=1||!match[0].EnableSmartBinding||!match[0].HasValidSmartBindingIds||
                    match[0].RuntimeComponentId!=part.component||match[0].RuntimeTerminalAId!=part.a||
                    match[0].RuntimeTerminalBId!=part.b)return false;
                slots[i]=match[0];
            }
            var shelves=FindObjectsByType<SparkObjectShelf>(FindObjectsSortMode.None).Where(x=>x&&x.isActiveAndEnabled).ToArray();
            var tools=FindObjectsByType<SparkManualShelfPlacement>(FindObjectsSortMode.None).Where(x=>x&&x.isActiveAndEnabled).ToArray();
            if(shelves.Length!=1||tools.Length!=1||tools[0].HasSelection)
            {reason="Native shelf unavailable or busy.";return false;}
            q=new EarlyCircuit{recipe=recipe,definition=d,layout=l,prefab=prefab,supply=supply,main=main,branch=branch,
                led=led,meter=meter,slots=slots,shelf=shelves[0],placement=tools[0]};reason=null;return true;
        }
        private bool ReadEarlyCircuit(EarlyCircuit q,SparkAILevelContext level,bool requireStock,bool requireWires,
            out List<(SparkTerminal a,SparkTerminal b)> missing,out string reason)
        {
            missing=new();reason="Early circuit identity, stock, or exact wiring changed.";
            bool Healthy(SparkElectricalComponent c)=>c&&c.isActiveAndEnabled&&c.ElectricalEnabled;
            if(q==null||q.layout!=level.Layout||q.definition!=level.Definition||!Healthy(q.supply)||!Healthy(q.main)||
                q.supply.IsOverloaded||!Mathf.Approximately(q.supply.OutputVoltage,5f)||
                !Mathf.Approximately(q.supply.CurrentLimit,1f))return false;
            var b=level.Layout.SceneBindings;var pins=new Dictionary<string,SparkTerminal>(StringComparer.Ordinal);
            bool Fixed(string id,SparkTerminal pin)
            {
                if(!pin||!pin.isActiveAndEnabled||b.ResolveLiveTerminal(level.Layout,id,out var t)!=
                    SparkLevelSceneBindings.TerminalResolution.Resolved||t!=pin||
                    !AuthoredCounterpart(t,level.Layout.transform,q.prefab.transform))return false;
                pins.Add(id,t);return true;
            }
            if(!Fixed("Battery_positive",q.supply.PositiveTerminal)||!Fixed("Battery_negative",q.supply.NegativeTerminal)||
                !Fixed("SwitchInput",q.main.InputTerminal)||!Fixed("SwitchOutput",q.main.OutputTerminal))return false;
            if(q.recipe.n==21)
            {
                if(!Healthy(q.meter)||q.meter.IsInlineCurrentMode||q.meter.MeterResistanceOhms<1000f||
                    !Fixed("LCD_Terminal_A",q.meter.TerminalA)||!Fixed("LCD_Terminal_B",q.meter.TerminalB))return false;
            }
            else if(!Healthy(q.led)||q.led.IsOverCurrent||q.led.IsReverseVoltageExceeded||
                !Fixed("LED_Anode",q.led.AnodeTerminal)||!Fixed("LED_Cathode",q.led.CathodeTerminal))return false;
            if(q.recipe.n==25&&(!Healthy(q.branch)||!Fixed("SwitchB_Input",q.branch.InputTerminal)||
                !Fixed("SwitchB_Output",q.branch.OutputTerminal)))return false;
            for(int i=0;i<q.slots.Length;i++)
            {
                var slot=q.slots[i];var spec=q.recipe.parts[i];var item=slot?slot.InstalledItem:null;
                if(!slot||!slot.isActiveAndEnabled||!slot.transform.IsChildOf(level.Layout.transform))return false;
                if(!item)
                {
                    if(requireStock||slot.Occupant||
                        b.ResolveLiveTerminal(level.Layout,spec.a,out _)!=SparkLevelSceneBindings.TerminalResolution.RUNTIME_SLOT_UNPOPULATED||
                        b.ResolveLiveTerminal(level.Layout,spec.b,out _)!=SparkLevelSceneBindings.TerminalResolution.RUNTIME_SLOT_UNPOPULATED)return false;
                    continue;
                }
                // The native inventory must already contain the exact prescribed component;
                // wrong occupants are deliberately not touched in these lessons.
                var part=spec.Match(item);
                if(!Healthy(part)||item.IsMoving||item.CurrentSlot!=slot)
                {reason="Native stock mismatch in "+spec.slot+" (installed "+item.ItemId+
                    "; expected "+spec.kind+" "+spec.value+"); retain player stock and wires.";return false;}
                if(!b.TryGetComponent(spec.component,out var bound)||bound!=part)
                {reason="Native component alias mismatch in "+spec.slot+": "+spec.component;return false;}
                var aState=b.ResolveLiveTerminal(level.Layout,spec.a,out var a);
                var zState=b.ResolveLiveTerminal(level.Layout,spec.b,out var z);
                if(aState!=SparkLevelSceneBindings.TerminalResolution.Resolved||
                    zState!=SparkLevelSceneBindings.TerminalResolution.Resolved)
                {reason="Native terminal alias unresolved in "+spec.slot+": "+spec.a+"="+aState+
                    ", "+spec.b+"="+zState;return false;}
                if(!spec.Pins(part,a,z))
                {reason="Native terminal ownership/polarity mismatch in "+spec.slot+": "+a.name+" / "+z.name;return false;}
                pins.Add(spec.a,a);pins.Add(spec.b,z);
            }
            if(pins.Values.Distinct().Count()!=pins.Count)return false;
            var expected=new HashSet<(int,int)>();var resolved=new List<(SparkTerminal a,SparkTerminal b)>();
            foreach(var pair in q.recipe.pairs)
                if(pins.TryGetValue(pair.a,out var a)&&pins.TryGetValue(pair.b,out var z))
                {if(!expected.Add(TerminalPair(a,z)))return false;resolved.Add((a,z));}
                else if(requireStock)return false;
            var circuit=executive.ActiveLevelManager.CircuitSystem;
            nativeEdges.Clear();circuit.CopyConnections(nativeEdges);var contacts=new HashSet<(int,int)>();
            if(!CollectAuthoredHarness(level,expected,contacts,out reason,q.prefab)||!nativeHarnessPairs.IsSubsetOf(expected))
            {reason=reason??"Unreviewed conductive harness.";return false;}
            var actual=new HashSet<(int,int)>();var endpoints=new HashSet<SparkTerminal>(pins.Values);
            bool InCircuit(SparkTerminal t)=>t&&(t.transform.IsChildOf(q.layout.transform)||endpoints.Contains(t));
            foreach(var edge in nativeEdges)
            {
                if(!edge.A||!edge.B||(!InCircuit(edge.A)&&!InCircuit(edge.B)))continue;
                var pair=TerminalPair(edge.A,edge.B);
                if(edge.Kind==SparkConnectionKind.Wire&&contacts.Contains(pair))continue;
                if(edge.Kind!=SparkConnectionKind.Wire||!expected.Contains(pair)||nativeHarnessPairs.Contains(pair)||!actual.Add(pair))
                {reason="Unexpected existing connection; preserve player wiring.";return false;}
            }
            foreach(var pair in resolved)
                if(!actual.Contains(TerminalPair(pair.a,pair.b))&&!nativeHarnessPairs.Contains(TerminalPair(pair.a,pair.b)))
                {
                    if(requireWires){reason="Native circuit incomplete.";return false;}
                    if(!pair.a.CanConnectTo(pair.b,SparkConnectionKind.Wire,SparkConnectionDirection.Bidirectional,out reason))return false;
                    missing.Add(pair);
                }
            if(missing.SelectMany(x=>new[]{x.a,x.b}).GroupBy(x=>x).Any(g=>g.Key.ConnectionCount+g.Count()>g.Key.MaxConnections))
            {reason="Native wire capacity insufficient.";return false;}
            if(requireStock)
            {
                // Verify every objective's native electrical owner and exact endpoints.
                foreach(var t in level.Definition.Targets)
                    if(t.Inverted||!t.RequireElectricalEnabled||!b.TryGetComponent(t.TargetComponentId,out var owner)||!Healthy(owner)||
                        !pins.TryGetValue(t.RequiredPositiveTerminalId,out var a)||!pins.TryGetValue(t.RequiredNegativeTerminalId,out var z)||
                        a.Owner!=owner||z.Owner!=owner)
                    {reason="Native objective owner and endpoint mismatch.";return false;}
            }
            reason=null;return true;
        }
        private string StartEarlyCircuit(LevelGamePlayManager manager,SparkAILevelContext level,EarlyRecipe recipe)
        {
            if(manager.IsCompleted||manager.IsFailed||!BoardToolsIdle())return Message("Restart native mission or release active tools.");
            if(!NoCompetingReview(level,out var reason)||!TryBindEarlyCircuit(level,recipe,out var q,out reason)||
                !ReadEarlyCircuit(q,level,false,false,out _,out reason))return Message(reason??"Native early contract admission refused.");
            ClearPending();activePlan=null;activeRoot=level.Layout.transform;activeCircuit=manager.CircuitSystem;
            cancelRequested=pauseRequested=false;completedSteps=0;totalSteps=recipe.parts.Length+recipe.pairs.Length+2;
            currentAction="Native RC/diode construction";WiringOperationRevision++;
            SetPhase(ExecutionPhase.Running);activeRoutine=StartCoroutine(GuardV12Routine(RunEarlyCircuit(q,manager)));
            return Message("AUTO started: source-reviewed native RC/diode contract, Level "+recipe.n+".");
        }
        private IEnumerator RunEarlyCircuit(EarlyCircuit q,LevelGamePlayManager manager)
        {
            yield return null;
            string reason=null;
            bool Valid(bool powered)=>mode==OperatingMode.Auto&&!cancelRequested&&!pauseRequested&&q.layout&&q.supply&&q.main&&
                q.shelf&&q.placement&&q.supply.IsOutputActive==powered&&manager.ActiveLevel==q.definition&&
                manager.LayoutLoader.ActiveSourcePrefab==q.prefab&&ContextMatches(out _,!powered)&&
                !BodyHoldsEngineering(out _)&&BoardToolsIdle()&&!q.placement.HasSelection;
            bool IsolateSwitch(SparkSwitch s)
            {
                if(!s||!s.IsClosed)return true;
                var result=s.Toggle(new SparkInteractionContext(this,s,SparkInteractionType.Toggle,SparkToolType.Select,
                    s.transform.position,Vector3.up,default,s.gameObject));
                return result.Succeeded&&!s.IsClosed;
            }
            nativeCommissionSupply=q.supply;
            if(cancelRequested||pauseRequested||!ContextMatches(out reason,false)||
                !SetNativeCommissionOutput(q.supply,false).Succeeded||q.supply.IsOutputActive||!Valid(false)||
                !IsolateSwitch(q.main)||!IsolateSwitch(q.branch))
            {FinishFailure(reason??"Native supply/switch isolation refused.");yield break;}
            completedSteps++;
            for(int i=0;i<q.slots.Length;i++)
            {
                if(!Valid(false)||q.main.IsClosed||(q.branch&&q.branch.IsClosed)||
                    !GetContext(out _,out var level,out reason)||!ReadEarlyCircuit(q,level,false,false,out _,out reason))
                {FinishFailure(reason??"Native stock admission changed.");yield break;}
                var slot=q.slots[i];var spec=q.recipe.parts[i];var item=slot.InstalledItem;
                currentAction="Install "+spec.component;
                if(!item)
                {
                    var stock=q.shelf.RegisteredItems.Where(x=>x&&x.IsInStorage&&x.CurrentSlot&&
                        x.CurrentSlot==x.PreferredStorageSlot&&x.CurrentSlot.InstalledItem==x&&x.CanBeSelected&&
                        spec.Match(x)&&q.placement.AllowsPlacement(x,slot)&&slot.CanAccept(x)&&q.shelf.CanMoveItemSafely(x))
                        .OrderBy(x=>x.CurrentSlot.SlotId,StringComparer.Ordinal).ThenBy(x=>x.ItemId,StringComparer.Ordinal).ToArray();
                    if(stock.Length==0||stock.Select(x=>x.CurrentSlot.SlotId).Distinct().Count()!=stock.Length)
                    {FinishFailure("Native eligible stock absent or ambiguous: "+spec.slot);yield break;}
                    item=stock[0];bool accepted=false;
                    try{accepted=q.placement.SelectItem(item)&&q.placement.SelectedItem==item&&q.placement.TryPlaceAt(slot);}
                    finally{if(q.placement&&q.placement.SelectedItem==item)q.placement.CancelSelection();}
                    if(!accepted){FinishFailure("Native shelf rejected "+spec.slot);yield break;}
                    double untilStock=Time.realtimeSinceStartupAsDouble+15d;
                    while(Valid(false)&&Time.realtimeSinceStartupAsDouble<untilStock)
                    {
                        if(!item.IsMoving&&slot.InstalledItem==item&&ReadEarlyCircuit(q,level,false,false,out _,out reason))break;
                        yield return null;
                    }
                    if(!Valid(false)||item.IsMoving||slot.InstalledItem!=item||!ReadEarlyCircuit(q,level,false,false,out _,out reason))
                    {FinishFailure(reason??"Native stock binding did not settle.");yield break;}
                }
                completedSteps++;Note("Native stock and ordered terminal identities verified: "+spec.slot,false);
            }
            if(!GetContext(out _,out var finalLevel,out reason)){FinishFailure(reason);yield break;}
            for(int i=0;i<q.recipe.pairs.Length;i++)
            {
                if(!Valid(false)||q.main.IsClosed||(q.branch&&q.branch.IsClosed)||
                    !ReadEarlyCircuit(q,finalLevel,true,false,out var pending,out reason))
                {FinishFailure(reason??"Native circuit wiring admission changed.");yield break;}
                if(pending.Count==0)break;
                var pair=pending[0];currentAction="Commit exact native circuit wire";int rev=activeCircuit.TopologyVersion;
                if(!CommitNativeExactAutoWire(pair.a,pair.b,out reason)||activeCircuit.TopologyVersion!=rev+1)
                {FinishFailure(reason??"Native wire revision mismatch.");yield break;}
                yield return null;
            }
            if(!Valid(false)||q.main.IsClosed||(q.branch&&q.branch.IsClosed)||
                !ReadEarlyCircuit(q,finalLevel,true,true,out _,out reason))
            {FinishFailure(reason??"Native circuit incomplete.");yield break;}
            completedSteps+=q.recipe.pairs.Length;
            var closed=q.main.Toggle(new SparkInteractionContext(this,q.main,SparkInteractionType.Toggle,SparkToolType.Select,
                q.main.transform.position,Vector3.up,default,q.main.gameObject));
            if(!closed.Succeeded||!q.main.IsClosed){FinishFailure("Native main switch refused closure.");yield break;}
            int topology=activeCircuit.TopologyVersion;
            double until=Time.realtimeSinceStartupAsDouble+8d;
            while(Valid(false)&&!manager.HasCurrentElectricalEvaluation&&Time.realtimeSinceStartupAsDouble<until)
            {manager.EvaluateNow();yield return null;}
            if(!Valid(false)||!manager.HasCurrentElectricalEvaluation||manager.SourceShorted||manager.TargetShorted||manager.Overloaded||
                activeCircuit.TopologyVersion!=topology||!ReadEarlyCircuit(q,finalLevel,true,true,out _,out reason))
            {FinishFailure(reason??"Native isolated safety gate rejected.");yield break;}
            int prior=manager.LastEvaluatedSolveRevision;
            if(!SetNativeCommissionOutput(q.supply,true).Succeeded||!q.supply.IsOutputActive)
            {FinishFailure("Native output refused.");yield break;}
            // RC charging is owned by the existing level-local transient driver.
            currentAction="Wait for fresh native electrical objectives";until=Time.realtimeSinceStartupAsDouble+45d;float next=0;
            while(Time.realtimeSinceStartupAsDouble<until)
            {
                if(!Valid(true)||!q.main.IsClosed||(q.branch&&q.branch.IsClosed)||activeCircuit.TopologyVersion!=topology||
                    !ReadEarlyCircuit(q,finalLevel,true,true,out _,out reason)||manager.IsFailed||
                    manager.SourceShorted||manager.TargetShorted||manager.Overloaded)
                {FinishFailure(reason??"Native powered circuit safety gate rejected.");yield break;}
                if(NativeGateVerified(()=>manager.HasCurrentElectricalEvaluation&&manager.LastEvaluatedSolveRevision!=prior&&
                    manager.IsCompleted&&manager.SatisfiedTargetCount==q.recipe.targets.Length,ref next))
                {completedSteps++;FinishSuccess("Native RC/diode circuit and all official objectives verified.");yield break;}
                yield return null;
            }
            FinishFailure("Native electrical objectives did not verify; supply isolated, confirmed cables retained.");
        }

        // Slot placement is derived from the catalog's original replacement declaration, not a
        // teaching picture or a name search. Only an exact source record can authorize stock.
        private bool nativeSlotPlacementPending;
        private bool HasSourceSlot => nativeRecord!=null&&!string.IsNullOrWhiteSpace(nativeRecord.slotId)&&
            !string.IsNullOrWhiteSpace(nativeRecord.inputId)&&!string.IsNullOrWhiteSpace(nativeRecord.outputId)&&
            nativeRecord.inputId!=nativeRecord.outputId&&nativeRecord.resistanceOhms>0f;

        private bool SourcePairPending(SparkAILevelContext level,SparkNativeWiringPlan.WireStep wire)
        {
            if(!HasSourceSlot||wire==null)return false;
            var bindings=level.Layout.SceneBindings;
            var a=bindings.ResolveLiveTerminal(level.Layout,wire.fromId,out _);
            var b=bindings.ResolveLiveTerminal(level.Layout,wire.toId,out _);
            bool Pending(string id,SparkLevelSceneBindings.TerminalResolution status)=>
                (id==nativeRecord.inputId||id==nativeRecord.outputId)&&
                status==SparkLevelSceneBindings.TerminalResolution.RUNTIME_SLOT_UNPOPULATED;
            bool pa=Pending(wire.fromId,a),pb=Pending(wire.toId,b);
            return (pa||pb)&&(pa||a==SparkLevelSceneBindings.TerminalResolution.Resolved)&&
                (pb||b==SparkLevelSceneBindings.TerminalResolution.Resolved);
        }

        private bool SourceStockMatches(SparkShelfItem item)=>item&&item.TryGetComponent<SparkResistor>(out var resistor)&&
            Mathf.Approximately(resistor.ResistanceOhms,nativeRecord.resistanceOhms);
        private bool SourceStockBound(SparkAILevelContext level,SparkShelfSlot slot,SparkShelfItem stock)
        {
            if(!slot||!stock||!slot.isActiveAndEnabled||!slot.transform.IsChildOf(level.Layout.transform)||
                slot.InstalledItem!=stock||stock.CurrentSlot!=slot||stock.IsMoving||
                !SourceStockMatches(stock)||!stock.TryGetComponent<SparkResistor>(out var resistor))return false;
            var bindings=level.Layout.SceneBindings;
            return bindings.ResolveLiveTerminal(level.Layout,nativeRecord.inputId,out var a)==SparkLevelSceneBindings.TerminalResolution.Resolved&&
                bindings.ResolveLiveTerminal(level.Layout,nativeRecord.outputId,out var b)==SparkLevelSceneBindings.TerminalResolution.Resolved&&
                a&&b&&a!=b&&a.Owner==resistor&&b.Owner==resistor&&
                a.transform.IsChildOf(stock.transform)&&b.transform.IsChildOf(stock.transform)&&
                resistor.TerminalA&&resistor.TerminalB&&
                TerminalPair(a,b)==TerminalPair(resistor.TerminalA,resistor.TerminalB);
        }

        private HashSet<SparkTerminal> InstalledSourceEndpoints(SparkAILevelContext level)
        {
            var endpoints=new HashSet<SparkTerminal>();
            if(!HasSourceSlot||nativeRecord.definition!=level.Definition||nativeLayout!=level.Layout)return endpoints;
            var slots=level.Layout.GetComponentsInChildren<SparkShelfSlot>(true).Where(x=>x&&x.isActiveAndEnabled&&
                x.Kind==SparkShelfSlotKind.Workstation&&x.SlotId==nativeRecord.slotId).Take(2).ToArray();
            if(slots.Length!=1||!SourceStockBound(level,slots[0],slots[0].InstalledItem))return endpoints;
            var binding=level.Layout.SceneBindings;
            if(binding.ResolveLiveTerminal(level.Layout,nativeRecord.inputId,out var a)==SparkLevelSceneBindings.TerminalResolution.Resolved&&
                binding.ResolveLiveTerminal(level.Layout,nativeRecord.outputId,out var b)==SparkLevelSceneBindings.TerminalResolution.Resolved&&a&&b&&a!=b)
            {endpoints.Add(a);endpoints.Add(b);}
            return endpoints;
        }

        private bool TryNativeStock(SparkAILevelContext level,out SparkShelfSlot slot,out SparkShelfItem stock,
            out SparkManualShelfPlacement placement,out string reason)
        {
            slot=null;stock=null;placement=null;
            reason="Authored slot, inventory or native placement authority is missing.";
            if(!HasSourceSlot||nativeRecord.definition!=level.Definition||nativeLayout!=level.Layout)return false;
            var slots=level.Layout.GetComponentsInChildren<SparkShelfSlot>(true).Where(x=>x&&x.isActiveAndEnabled&&
                x.Kind==SparkShelfSlotKind.Workstation&&x.SlotId==nativeRecord.slotId).ToArray();
            if(slots.Length!=1)return false;
            slot=slots[0];
            bool smart=slot.EnableSmartBinding&&slot.HasValidSmartBindingIds&&slot.RuntimeTerminalAId==nativeRecord.inputId&&
                slot.RuntimeTerminalBId==nativeRecord.outputId;
            bool bridge=nativeRecord.slotBindings!=null&&nativeRecord.slotBindings.Count(x=>x!=null&&
                x.slotId==nativeRecord.slotId&&x.inputId==nativeRecord.inputId&&x.outputId==nativeRecord.outputId)==1;
            if(!smart&&!bridge)return false;
            if(slot.Occupant)
            {
                stock=slot.InstalledItem;
                if(!SourceStockBound(level,slot,stock)){reason="Authored slot is occupied or lacks exact installed resistor bindings.";return false;}
                reason=null;return true;
            }
            // Both aliases must really be empty, not mapped to retired or unrelated objects.
            var bindings=level.Layout.SceneBindings;
            if(bindings.ResolveLiveTerminal(level.Layout,nativeRecord.inputId,out _)!=SparkLevelSceneBindings.TerminalResolution.RUNTIME_SLOT_UNPOPULATED||
                bindings.ResolveLiveTerminal(level.Layout,nativeRecord.outputId,out _)!=SparkLevelSceneBindings.TerminalResolution.RUNTIME_SLOT_UNPOPULATED)return false;
            var shelves=FindObjectsByType<SparkObjectShelf>(FindObjectsSortMode.None).Where(x=>x&&x.isActiveAndEnabled).ToArray();
            var placements=FindObjectsByType<SparkManualShelfPlacement>(FindObjectsSortMode.None).Where(x=>x&&x.isActiveAndEnabled).ToArray();
            if(shelves.Length!=1||placements.Length!=1||placements[0].HasSelection)return false;
            placement=placements[0];
            // Equivalent allowed resistors may exist; select deterministically by stable item identity.
            var shelf=shelves[0];var target=slot;var tool=placement;
            var items=shelf.RegisteredItems.Where(x=>x&&x.IsInStorage&&x.CurrentSlot&&x.CurrentSlot==x.PreferredStorageSlot&&
                x.CurrentSlot.InstalledItem==x&&x.CanBeSelected&&SourceStockMatches(x)&&
                tool.AllowsPlacement(x,target)&&target.CanAccept(x)&&shelf.CanMoveItemSafely(x))
                .OrderBy(x=>x.ItemId,StringComparer.Ordinal).ToArray();
            if(items.Length==0){reason="Required "+nativeRecord.resistanceOhms+" ohm native shelf stock is unavailable.";return false;}
            if(items.Length>1&&items[0].ItemId==items[1].ItemId){reason="Native stock IDs are ambiguous.";return false;}
            stock=items[0];reason=null;return true;
        }

        private IEnumerator PrepareNativeSourceSlot()
        {
            if(!GetContext(out _,out var level,out string reason)||!ContextMatches(out reason)||
                !TryNativeStock(level,out var slot,out var stock,out var placement,out reason))
            {FinishFailure(reason??"Source slot preflight failed.");yield break;}
            while(pauseRequested&&!cancelRequested)
            {
                if(!ContextMatches(out reason)){FinishFailure(reason);yield break;}
                if(phase!=ExecutionPhase.Paused)SetPhase(ExecutionPhase.Paused);
                yield return null;
            }
            if(cancelRequested){FinishCancelled();yield break;}
            if(!TryNativeStock(level,out slot,out stock,out placement,out reason))
            {FinishFailure(reason);yield break;}
            SetPhase(ExecutionPhase.Running);
            currentAction="Install authored "+nativeRecord.resistanceOhms+" ohm native stock";
            if(slot.InstalledItem!=stock)
            {
                if(cancelRequested||SignalWireBuilder.AnyWireDrawing||(deviceOperator&&deviceOperator.IsBusy)||
                    (adaptiveBody&&adaptiveBody.ArmsInMotion)||!placement||placement.HasSelection)
                {FinishFailure("Native shelf ownership changed.");yield break;}
                bool accepted=false;
                try
                {
                    accepted=placement.SelectItem(stock)&&placement.SelectedItem==stock&&placement.TryPlaceAt(slot);
                }
                finally
                {
                    if(placement&&placement.SelectedItem==stock)placement.CancelSelection();
                }
                if(!accepted){FinishFailure("Native shelf rejected the authored stock placement.");yield break;}
                // Native shelf owns its accepted animated move. No electrical wire is created until it settles.
                double until=Time.realtimeSinceStartupAsDouble+15d;
                while(stock&&stock.IsMoving&&Time.realtimeSinceStartupAsDouble<until)
                {
                    if(cancelRequested){FinishCancelled();yield break;}
                    if(!ContextMatches(out reason)){FinishFailure(reason);yield break;}
                    yield return null;
                }
            }
            if(cancelRequested){FinishCancelled();yield break;}
            double bindingUntil=Time.realtimeSinceStartupAsDouble+3d;
            while(!SourceStockBound(level,slot,stock)&&Time.realtimeSinceStartupAsDouble<bindingUntil)
            {
                if(cancelRequested){FinishCancelled();yield break;}
                if(!ContextMatches(out reason)){FinishFailure(reason);yield break;}
                yield return null;
            }
            nativeSlotPlacementPending=false;
            if(!SourceStockBound(level,slot,stock)||!ContextMatches(out reason))
            {FinishFailure(reason??"The installed resistor did not publish both exact live terminals.");yield break;}
            completedSteps++;Note("Native shelf installation and resistor terminal ownership verified.",false);
        }

        // The catalog's authored resistor/LED networks are the authority; no teaching
        // illustration, guessed wire or generic objective shortcut can authorize power.
        // The review covers static switched DC missions, not dynamic controller challenges.
        private static bool StaticDcMission(int n) => n>=11&&n<=15||n==18||n==19;
        private sealed class StaticDcProof
        {
            public SparkPowerSupply Supply;
            public SparkSwitch Switch;
            public readonly List<SparkResistor> Resistors=new();
            public readonly List<SparkLED> Leds=new();
        }

        private bool TryStaticDcProof(SparkNativeWiringPlan plan,bool powered,out StaticDcProof proof,out string reason)
        {
            proof=null;reason="No reviewed static DC commissioning contract.";
            if(!NativeDraft(plan)||!StaticDcMission(plan.LevelNumber)||mode!=OperatingMode.Auto||
                !GetContext(out var manager,out var level,out _)||
                !ContextMatches(out reason,!powered)||level.Definition.SourceCount!=1||
                !level.Definition.RequireClosedReturn||!level.Definition.RejectShortCircuit||
                !level.Definition.RejectTargetShort||
                level.Definition.CompletionModeValue!=SparkLevelDefinition.CompletionMode.AllTargets||
                nativeRecord==null||!nativeRecord.source)return false;

            var binding=level.Layout.SceneBindings;var authored=level.Definition.PowerSources[0];
            if(!binding.TryGetComponent(authored.SourceName,out var source)||source is not SparkPowerSupply supply||
                !supply.isActiveAndEnabled||!supply.ElectricalEnabled||supply.IsOutputActive!=powered||
                !Mathf.Approximately(authored.NominalVoltage,5f)||!Mathf.Approximately(supply.OutputVoltage,5f)||
                level.Layout.GetComponentsInChildren<SparkPowerSupply>(false).Count(x=>x&&x.isActiveAndEnabled)!=1||
                !binding.TryGetComponent("Power_Switch",out var switchComponent)||switchComponent is not SparkSwitch control||
                !control.isActiveAndEnabled||!control.ElectricalEnabled||
                (powered&&!control.IsClosed))
            {reason="Authored 5 V supply or native switch binding is not ready.";return false;}
            bool Resolve(string id,out SparkTerminal t)=>binding.ResolveLiveTerminal(level.Layout,id,out t)==
                SparkLevelSceneBindings.TerminalResolution.Resolved&&t&&t.isActiveAndEnabled;
            if(!Resolve(authored.PositiveTerminalId,out var plus)||plus!=supply.PositiveTerminal||
                !Resolve(authored.NegativeTerminalId,out var minus)||minus!=supply.NegativeTerminal||
                !Resolve("SwitchInput",out var si)||si!=control.InputTerminal||
                !Resolve("SwitchOutput",out var so)||so!=control.OutputTerminal)
            {reason="Live supply/switch endpoints disagree with the authored bindings.";return false;}
            SparkResistor installed=null;
            if(HasSourceSlot)
            {
                if(!TryNativeStock(level,out var slot,out var stock,out _,out reason)||
                    !SourceStockBound(level,slot,stock)||!stock.TryGetComponent<SparkResistor>(out installed))
                {reason=reason??"The exact authored replacement resistor is not installed.";return false;}
            }

            var installedEndpoints=InstalledSourceEndpoints(level);
            if(HasSourceSlot&&installedEndpoints.Count!=2)
            {reason="Installed stock terminal identities could not be resolved.";return false;}
            bool InCircuit(SparkTerminal t)=>t&&(t.transform.IsChildOf(activeRoot)||installedEndpoints.Contains(t));
            var zero=new HashSet<(int,int)>();var nodes=new HashSet<SparkTerminal>();
            var used=new HashSet<(int,int)>();
            foreach(var w in plan.Wires)
            {
                if(!ValidPair(level,w,out var a,out var b,out reason))return false;
                var pair=TerminalPair(a,b);
                if(!nativeHarnessPairs.Contains(pair)&&nativeEdges.Count(e=>e.A&&e.B&&
                    e.Kind==SparkConnectionKind.Wire&&TerminalPair(e.A,e.B)==pair)!=1)
                {reason="A source-declared connection is missing.";return false;}
                used.Add(pair);
            }
            // ValidateNativeDraft populated the authoritative connection snapshot and
            // reconciled unchanged authored physical cables, including meter leads.
            foreach(var edge in nativeEdges)
            {
                if(!edge.A||!edge.B||(!InCircuit(edge.A)&&!InCircuit(edge.B)))continue;
                if(edge.Kind!=SparkConnectionKind.Wire||!InCircuit(edge.A)||!InCircuit(edge.B))
                {
                    reason="Static DC unreviewed "+edge.Kind+" edge: "+edge.A.name+
                        " ("+(edge.A.Owner?edge.A.Owner.name:"no owner")+") / "+edge.B.name+
                        " ("+(edge.B.Owner?edge.B.Owner.name:"no owner")+").";
                    return false;
                }
                zero.Add(TerminalPair(edge.A,edge.B));nodes.Add(edge.A);nodes.Add(edge.B);
            }
            zero.UnionWith(nativeHarnessPairs);
            zero.Add(TerminalPair(si,so)); // evaluate topology with the verified switch CLOSED
            if(!used.Contains(TerminalPair(plus,si))||
                PairReachable(zero,plus.GetInstanceID(),minus.GetInstanceID()))
            {reason="Missing authored supply feed or zero-resistance rail short.";return false;}
            var result=new StaticDcProof{Supply=supply,Switch=control};
            var resistive=new List<(SparkTerminal a,SparkTerminal b,float ohms)>();
            var owners=nodes.Select(t=>t.Owner).Where(o=>o).Distinct().ToArray();
            bool Present(SparkTerminal t)=>t&&t.isActiveAndEnabled&&nodes.Contains(t);
            foreach(var owner in owners)
            {
                if(owner==supply||owner==control)continue;
                if(owner is SparkSingleWire cable)
                {
                    if(!cable.IsConducting){reason="Inactive physical cable contact.";return false;}
                    continue; // exact contact identities and logical pairs already verified
                }
                if(owner is SparkResistor resistor)
                {
                    var prefabResistor=AuthoredCounterpart(resistor,activeRoot,nativeRecord.source.transform);
                    if(resistor!=installed&&(!prefabResistor||
                        !Mathf.Approximately(resistor.ResistanceOhms,prefabResistor.ResistanceOhms)))
                    {reason="A fixed resistor differs from its authored value or identity.";return false;}
                    if(!resistor.isActiveAndEnabled||!resistor.ElectricalEnabled||resistor.IsBurned||
                        !Present(resistor.TerminalA)||!Present(resistor.TerminalB)||
                        resistor.ResistanceOhms<100f||
                        25f/resistor.ResistanceOhms>resistor.MaximumPowerWatts)
                    {reason="Resistor identity, health, rating or both terminals are unverified.";return false;}
                    result.Resistors.Add(resistor);
                    resistive.Add((resistor.TerminalA,resistor.TerminalB,resistor.ResistanceOhms));
                    continue;
                }
                if(owner is SparkLED led)
                {
                    if(!led.isActiveAndEnabled||!led.ElectricalEnabled||!Present(led.AnodeTerminal)||
                        !Present(led.CathodeTerminal)||led.ReverseVoltageLimit<5f)
                    {reason="LED polarity/rating or terminal identity is unverified.";return false;}
                    result.Leds.Add(led);continue;
                }
                if(owner is SparkLCDMeter meter)
                {
                    if(!meter.isActiveAndEnabled||!meter.ElectricalEnabled||meter.IsInlineCurrentMode||
                        meter.MeterResistanceOhms<1000f||!Present(meter.TerminalA)||!Present(meter.TerminalB))
                    {reason="Meter must be a verified high-impedance voltage instrument.";return false;}
                    resistive.Add((meter.TerminalA,meter.TerminalB,meter.MeterResistanceOhms));continue;
                }
                reason="Unsupported electrical owner in static DC circuit: "+owner.name;return false;
            }
            // Bare terminals are permitted only when they correspond to unchanged
            // authored junctions, not unknown runtime objects.
            if(nodes.Any(t=>!t.Owner&&!AuthoredCounterpart(t,activeRoot,nativeRecord.source.transform)))
            {reason="An unowned terminal lacks authored junction identity.";return false;}
            if(result.Resistors.Count==0||resistive.Sum(r=>5f/r.ohms)>supply.CurrentLimit)
            {reason="Conservative total source current bound exceeds its native limit.";return false;}
            // At 5 V, every resistor branch is bounded by V/R regardless of
            // nonlinear LED forward voltage. A parallel LED anode must be fed
            // exclusively through verified resistive branches; cathode must return.
            foreach(var led in result.Leds)
            {
                int a=led.AnodeTerminal.GetInstanceID(), b=led.CathodeTerminal.GetInstanceID();
                bool InAnode(SparkTerminal t)=>PairReachable(zero,a,t.GetInstanceID());
                if(!PairReachable(zero,b,minus.GetInstanceID())||
                    PairReachable(zero,a,plus.GetInstanceID())||PairReachable(zero,a,b)||
                    result.Leds.Any(other=>other!=led&&InAnode(other.AnodeTerminal)))
                {reason="LED is not an independently current-limited parallel load.";return false;}
                float bound=resistive.Where(r=>InAnode(r.a)!=InAnode(r.b)).Sum(r=>5f/r.ohms);
                if(bound<=0||bound>led.MaximumForwardCurrent)
                {reason="Conservative LED current bound exceeds its native rating.";return false;}
            }
            var all=new HashSet<(int,int)>(zero);
            foreach(var r in resistive)all.Add(TerminalPair(r.a,r.b));
            foreach(var led in result.Leds)all.Add(TerminalPair(led.AnodeTerminal,led.CathodeTerminal));
            if(!PairReachable(all,plus.GetInstanceID(),minus.GetInstanceID()))
            {reason="No verified passive return path.";return false;}
            // No controller dummy gate or target inversion is eligible. Every
            // objective reads a real authored electrical device and its terminals.
            foreach(var target in level.Definition.Targets)
            {
                if(target==null||target.Inverted||
                    (target.Type!=SparkLevelTarget.TargetType.ComponentConducting&&
                     target.Type!=SparkLevelTarget.TargetType.LEDOn&&
                     target.Type!=SparkLevelTarget.TargetType.VoltageRange&&
                     target.Type!=SparkLevelTarget.TargetType.CurrentRange&&
                     target.Type!=SparkLevelTarget.TargetType.PowerRange)||
                    !binding.TryGetComponent(target.TargetComponentId,out var device)||
                    !device||!device.isActiveAndEnabled||!device.ElectricalEnabled||
                    !Resolve(target.RequiredPositiveTerminalId,out var tp)||
                    !Resolve(target.RequiredNegativeTerminalId,out var tn))
                {reason="A target is not a live static electrical objective.";return false;}
                if(device==supply)
                {if(tp!=plus||tn!=minus){reason="Supply objective terminal mismatch.";return false;}}
                else if(device is SparkResistor r&&result.Resistors.Contains(r))
                {if(TerminalPair(tp,tn)!=TerminalPair(r.TerminalA,r.TerminalB)){reason="Resistor objective terminal mismatch.";return false;}}
                else if(device is SparkLED led&&result.Leds.Contains(led))
                {if(tp!=led.AnodeTerminal||tn!=led.CathodeTerminal){reason="LED objective polarity mismatch.";return false;}}
                else {reason="Objective device is not part of the verified static network.";return false;}
            }
            proof=result;reason=null;return true;
        }

        private IEnumerator CommissionStaticDc(SparkNativeWiringPlan plan,StaticDcProof initial)
        {
            currentAction="Verify isolated authored DC network";totalSteps++;
            var manager=executive.ActiveLevelManager;double until=Time.realtimeSinceStartupAsDouble+8d;
            while(pauseRequested||!manager.HasCurrentElectricalEvaluation)
            {
                if(cancelRequested){FinishCancelled();yield break;}
                if(!TryStaticDcProof(plan,false,out _,out string why)){FinishFailure(why);yield break;}
                if(pauseRequested){SetPhase(ExecutionPhase.Paused);until=Time.realtimeSinceStartupAsDouble+8d;}
                else manager.EvaluateNow();
                if(Time.realtimeSinceStartupAsDouble>=until){FinishFailure("Fresh isolated evaluation unavailable.");yield break;}
                yield return null;
            }
            if(cancelRequested){FinishCancelled();yield break;}
            if(!TryStaticDcProof(plan,false,out var ready,out string reason)||ready.Supply!=initial.Supply||
                ready.Switch!=initial.Switch||manager.SourceShorted||manager.TargetShorted||manager.Overloaded)
            {FinishFailure(reason??"Native isolated safety gate refused power.");yield break;}
            SetPhase(ExecutionPhase.Running);
            nativeCommissionSupply=ready.Supply;
            if(!ready.Switch.IsClosed)
            {
                var action=ready.Switch.Toggle(new SparkInteractionContext(this,ready.Switch,SparkInteractionType.Toggle,
                    SparkToolType.Select,ready.Switch.transform.position,Vector3.up,default,ready.Switch.gameObject));
                if(!action.Succeeded||!ready.Switch.IsClosed){FinishFailure("Native switch refused closure: "+action.Message);yield break;}
            }
            if(!TryStaticDcProof(plan,false,out _,out reason))
            {FinishFailure(reason??"Native topology changed after switch closure.");yield break;}
            int topology=activeCircuit.TopologyVersion,priorSolve=manager.LastEvaluatedSolveRevision;
            var dispatch=SetNativeCommissionOutput(ready.Supply,true);
            if(!dispatch.Succeeded||!ready.Supply.IsOutputActive)
            {FinishFailure("Native DC supply refused output: "+dispatch.Message);yield break;}
            currentAction="Confirm native powered electrical objectives";
            until=Time.realtimeSinceStartupAsDouble+12d;float next=0;
            while(Time.realtimeSinceStartupAsDouble<until)
            {
                if(cancelRequested){FinishCancelled();yield break;}
                if(pauseRequested){FinishFailure("Powered DC trial paused; output isolated. Resume using the native Auto or Manual controls.");yield break;}
                if(!TryStaticDcProof(plan,true,out var live,out reason)||live.Supply!=ready.Supply||
                    live.Switch!=ready.Switch||topology!=activeCircuit.TopologyVersion)
                {FinishFailure(reason??"Powered circuit identity or topology changed.");yield break;}
                if(manager.IsFailed||manager.SourceShorted||manager.TargetShorted||manager.Overloaded||
                    ready.Supply.IsOverloaded||live.Resistors.Any(r=>r.IsBurned||r.IsOverPower)||
                    live.Leds.Any(l=>l.IsOverCurrent||l.IsReverseVoltageExceeded))
                {FinishFailure("Native powered electrical safety gate rejected commissioning.");yield break;}
                if(NativeGateVerified(()=>manager.HasCurrentElectricalEvaluation&&
                    manager.LastEvaluatedSolveRevision!=priorSolve&&manager.IsCompleted&&
                    !manager.SourceShorted&&!manager.TargetShorted&&!manager.Overloaded&&!ready.Supply.IsOverloaded&&
                    !live.Resistors.Any(r=>r.IsBurned||r.IsOverPower)&&
                    !live.Leds.Any(l=>l.IsOverCurrent||l.IsReverseVoltageExceeded)&&
                    manager.SatisfiedTargetCount==manager.ActiveTargetCount,ref next))
                {
                    completedSteps++;FinishSuccess("Authored switched DC network and all official objectives verified.");yield break;
                }
                yield return null;
            }
            FinishFailure("Native powered DC objectives did not verify; output isolated, native wiring retained.");
        }

        // Only the explicitly authored Level 1 current-limited starter topology is approved
        // for this automatic power trial. Other missions keep their existing native procedures.
        private SparkPowerSupply nativeCommissionSupply;
        private bool TryBindStarterCommission(SparkNativeWiringPlan plan,out SparkPowerSupply supply)
        {
            supply=null;
            if(mode!=OperatingMode.Auto||!plan||plan.LevelNumber!=1||plan.Wires.Count!=3||
                !GetContext(out var manager,out var level,out _)||!ContextMatches(out _)||
                level.Definition.SourceCount!=1||level.Definition.TargetCount!=1||
                !level.Definition.Description.StartsWith("Connect supply positive to the fixed 150 ohm resistor input,",StringComparison.Ordinal)||
                !level.Definition.Description.Contains("Turn the supply on after wiring",StringComparison.Ordinal))return false;
            var record=SparkNativeDrawCatalog.Find(level.Definition,manager.LayoutLoader.ActiveSourcePrefab);
            if(record==null||record.pairs==null||record.pairs.Length!=3||string.IsNullOrWhiteSpace(record.revision))return false;
#if UNITY_EDITOR
            if(SparkNativeWiringPlan.AuthoredRevision(level.Definition,record.source,record.evidence)!=record.revision)return false;
#endif
            var source=level.Definition.PowerSources[0];var bindings=level.Layout.SceneBindings;
            if(!bindings.TryGetComponent(source.SourceName,out var component)||component is not SparkPowerSupply p||
                !p.isActiveAndEnabled||p.IsOutputActive||!Mathf.Approximately(p.OutputVoltage,5f)||
                bindings.ResolveLiveTerminal(level.Layout,source.PositiveTerminalId,out var plus)!=SparkLevelSceneBindings.TerminalResolution.Resolved||
                bindings.ResolveLiveTerminal(level.Layout,source.NegativeTerminalId,out var minus)!=SparkLevelSceneBindings.TerminalResolution.Resolved||
                plus!=p.PositiveTerminal||minus!=p.NegativeTerminal||
                bindings.ResolveLiveTerminal(level.Layout,"Register_Input",out var ri)!=SparkLevelSceneBindings.TerminalResolution.Resolved||
                bindings.ResolveLiveTerminal(level.Layout,"Register_Output",out var ro)!=SparkLevelSceneBindings.TerminalResolution.Resolved||
                !ri||!ro||ri==ro||ri.Owner is not SparkResistor resistor||ro.Owner!=resistor||
                !Mathf.Approximately(resistor.ResistanceOhms,150f))return false;
            var target=level.Definition.Targets[0];
            if(target.Type!=SparkLevelTarget.TargetType.LEDOn||
                bindings.ResolveLiveTerminal(level.Layout,target.RequiredPositiveTerminalId,out var anode)!=SparkLevelSceneBindings.TerminalResolution.Resolved||
                bindings.ResolveLiveTerminal(level.Layout,target.RequiredNegativeTerminalId,out var cathode)!=SparkLevelSceneBindings.TerminalResolution.Resolved)return false;
            var expected=new HashSet<(int,int)>{TerminalPair(plus,ri),TerminalPair(ro,anode),TerminalPair(minus,cathode)};
            if(expected.Count!=3||
                level.Layout.GetComponentsInChildren<SparkPowerSupply>(true).Any(x=>x&&x!=p))return false;
            var catalogPairs=new HashSet<(int,int)>();
            foreach(var r in record.pairs)
            {
                if(r==null||!bindings.TryResolveLivePair(level.Layout,r.fromId,r.toId,out var a,out var b,out _)||
                    !expected.Contains(TerminalPair(a,b))||!catalogPairs.Add(TerminalPair(a,b)))return false;
            }
            var planned=new HashSet<(int,int)>();
            foreach(var w in plan.Wires)
                if(!ValidPair(level,w,out var a,out var b,out _)||!expected.Contains(TerminalPair(a,b))||!planned.Add(TerminalPair(a,b)))return false;
            nativeEdges.Clear();activeCircuit.CopyConnections(nativeEdges);
            var actual=new HashSet<(int,int)>();
            foreach(var edge in nativeEdges)
            {
                if(!edge.A||!edge.B||edge.Kind!=SparkConnectionKind.Wire||
                    (!edge.A.transform.IsChildOf(activeRoot)&&!edge.B.transform.IsChildOf(activeRoot)))continue;
                var pair=TerminalPair(edge.A,edge.B);
                if(!expected.Contains(pair)||!actual.Add(pair))return false;
            }
            if(!actual.SetEquals(expected))return false;
            supply=p;return true;
        }

        private SparkResult SetNativeCommissionOutput(SparkPowerSupply supply,bool value)=>
            supply.SetOutput(value,new SparkInteractionContext(this,supply,SparkInteractionType.Toggle,
                SparkToolType.Select,supply.transform.position,Vector3.up,default,supply.gameObject));

        private IEnumerator CommissionStarter(SparkNativeWiringPlan plan,SparkPowerSupply supply)
        {
            currentAction="Verify isolated starter circuit";totalSteps++;
            var manager=executive.ActiveLevelManager;
            double until=Time.realtimeSinceStartupAsDouble+8d;
            while(pauseRequested||!manager.HasCurrentElectricalEvaluation)
            {
                if(cancelRequested){FinishCancelled();yield break;}
                if(!TryBindStarterCommission(plan,out var checkedSupply)||checkedSupply!=supply)
                {FinishFailure("Starter circuit identity changed before power.");yield break;}
                if(pauseRequested){SetPhase(ExecutionPhase.Paused);until=Time.realtimeSinceStartupAsDouble+8d;}
                if(Time.realtimeSinceStartupAsDouble>=until){FinishFailure("Fresh isolated evaluation unavailable.");yield break;}
                yield return null;
            }
            if(cancelRequested){FinishCancelled();yield break;}
            if(!TryBindStarterCommission(plan,out var verified)||verified!=supply||manager.SourceShorted||manager.TargetShorted||manager.Overloaded)
            {FinishFailure("Starter topology or existing electrical safety state refused commissioning.");yield break;}
            SetPhase(ExecutionPhase.Running);
            int topology=activeCircuit.TopologyVersion,priorSolve=manager.LastEvaluatedSolveRevision;
            nativeCommissionSupply=supply; // capture before dispatch, so every cancellation/exception isolates it
            var result=SetNativeCommissionOutput(supply,true);
            if(!result.Succeeded||!supply.IsOutputActive){FinishFailure("Native starter power refused: "+result.Message);yield break;}
            currentAction="Verify powered starter objective";
            until=Time.realtimeSinceStartupAsDouble+12d;
            while(Time.realtimeSinceStartupAsDouble<until)
            {
                if(cancelRequested){FinishCancelled();yield break;}
                if(!ContextMatches(out string reason,false)||!supply||!supply.IsOutputActive||activeCircuit.TopologyVersion!=topology)
                {FinishFailure(reason??"Powered starter context changed.");yield break;}
                if(manager.HasCurrentElectricalEvaluation&&manager.LastEvaluatedSolveRevision!=priorSolve)
                {
                    if(manager.SourceShorted||manager.TargetShorted||manager.Overloaded)
                    {FinishFailure("Official electrical safety gate rejected starter power.");yield break;}
                    if(manager.IsCompleted&&manager.SatisfiedTargetCount==manager.ActiveTargetCount)
                    {completedSteps++;FinishSuccess("Native starter power and official objective verified.");yield break;}
                }
                yield return null;
            }
            FinishFailure("Starter power did not produce a fresh official completion.");
        }

        private void ReleaseNativeSourceActions(bool isolate)
        {
            nativeSlotPlacementPending=false;
            var supply=nativeCommissionSupply;
            if(isolate&&supply&&supply.IsOutputActive)
            {
                var result=SetNativeCommissionOutput(supply,false);
                if(!result.Succeeded||supply.IsOutputActive)
                    throw new InvalidOperationException("Native starter output isolation failed: "+result.Message);
            }
            nativeCommissionSupply=null;
        }

        // AUTO only: isolate through the existing interactive device API. Never energize an unreviewed circuit.
        private bool IsolateSourceDraft(out string reason)
        {
            reason=null;
            if(mode!=OperatingMode.Auto||!NativeDraft(activePlan)||!ContextMatches(out reason,false)||
                SignalWireBuilder.AnyWireDrawing||(performer&&performer.IsPerforming)||(director&&director.IsBusy)||
                (deviceOperator&&deviceOperator.IsBusy)||(adaptiveBody&&adaptiveBody.ArmsInMotion))
            {reason=reason??"Native action ownership is unavailable for isolation.";return false;}
            var layout=executive.ActiveLevelManager.LayoutLoader.ActiveLayout;
            foreach(var supply in layout.GetComponentsInChildren<SparkPowerSupply>(true))
            {
                if(!supply||!supply.IsOutputActive)continue;
                if(!supply.isActiveAndEnabled||!supply.transform.IsChildOf(activeRoot))
                {reason="Active supply is not a controllable native layout device.";return false;}
                var result=supply.SetOutput(false,new SparkInteractionContext(this,supply,SparkInteractionType.Toggle,
                    SparkToolType.Select,supply.transform.position,Vector3.up,default,supply.gameObject));
                if(!result.Succeeded||supply.IsOutputActive)
                {reason="Native output isolation refused: "+result.Message;return false;}
                Note("Native output OFF verified: "+supply.name,false);
            }
            return ContextMatches(out reason);
        }

        // Normal Auto circuits can use the original tool's explicit terminal-to-terminal automation API.
        // This deliberately does not claim a robot hand gesture, mouse test, or PCB pad-layer inspection.
        [SerializeField] private bool preferNativeExactAutoWire=true;
        private bool UseNativeExactAutoWire(SparkNativeWiringPlan plan) =>
            preferNativeExactAutoWire&&mode==OperatingMode.Auto&&plan&&plan.LevelNumber<94&&
            !plan.KelvinProcedure&&!plan.WorkstationProcedure&&plan.Replacement==null&&
            plan.NativeBoardProcedure==SparkNativeWiringPlan.BoardProcedure.None&&
            plan.RegistrationControls.Count==0&&!constructionSupply;

        private bool ExactNativeWire(SparkTerminal a,SparkTerminal b)
        {
            if(!activeCircuit||!a||!b)return false;
            nativeEdges.Clear();activeCircuit.CopyConnections(nativeEdges);
            var pair=TerminalPair(a,b);
            return nativeEdges.Count(e=>e.A&&e.B&&e.Kind==SparkConnectionKind.Wire&&TerminalPair(e.A,e.B)==pair)==1;
        }
        private bool CommitNativeExactAutoWire(SparkTerminal a,SparkTerminal b,out string reason,bool reviewedFeedbackRestore=false)
        {
            reason=null;
            if(!ContextMatches(out reason,!reviewedFeedbackRestore)||BodyHoldsEngineering(out reason)||
                (!reviewedFeedbackRestore&&HasActivePower(executive.ActiveLevelManager.LayoutLoader.ActiveLayout))||SignalWireBuilder.AnyWireDrawing||
                (director&&director.IsBusy)||(performer&&performer.IsPerforming)||
                (deviceOperator&&deviceOperator.IsBusy)||(adaptiveBody&&adaptiveBody.ArmsInMotion))
            {reason=reason??"Native wire action ownership is unavailable.";return false;}
            if(!a.CanConnectTo(b,SparkConnectionKind.Wire,SparkConnectionDirection.Bidirectional,out reason))return false;
            // Reuse the installed native player-tool lease, including inspector binding,
            // lazy circuit resolution and restoration of the player's original input settings.
            var port=GetComponent<SparkAINativeSignalWirePort>();
            if(!port||!port.isActiveAndEnabled||port.IsWiring||port.HasBoardRoute||port.OwnsWithdrawal)
            {reason="The native player wire port is unavailable or already reserved.";return false;}
            if(!port.TryFindPlayerBuilder(out var tool,out reason))return false;
            if(!tool||tool.IsDrawing||(tool.Circuit&&tool.Circuit!=activeCircuit))
            {reason="The native player wire tool is busy or belongs to a different circuit.";return false;}
            try
            {
                if(!port.Begin(a,b,out reason))return false;
                if(!port.AttachSource(a,out reason))return false;
                if(!port.AttachDestination(b,out reason))return false;
                if(!ExactNativeWire(a,b))
                {reason="Native wire port succeeded but exact circuit readback did not match.";return false;}
                return true;
            }
            finally
            {
                // The port was idle at entry. Abort only our unfinished session.
                if(port&&port.IsWiring)port.Abort();
            }
        }

        private string ExplainNativePlan(SparkNativeWiringPlan plan)
            => NativeDraft(plan) ? "Native source contract: "+nativeRecord.evidence+
               ". Exact authored pairs; Auto isolates native power before construction and may place explicitly authored stock. Native objectives remain authoritative." : "";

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
