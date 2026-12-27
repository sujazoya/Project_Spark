using System;
using System.Collections.Generic;
using System.Linq;
using ProjectSpark.Circuit;
using ProjectSpark.AutoDrawFactory;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.Shelf;
using ProjectSpark.SparkV5.Pro;
using UnityEngine;

namespace ProjectSpark.UI.VisualTeaching
{
    // Preserve the V5 adapter contract; V6 replaces its presentation engine only.
    internal sealed class SparkNativeTeachingV5
    {
        private sealed class Landmark { internal string name; internal Transform target; internal string category; }
        private sealed class Trace { internal string name; internal SparkTerminal a,b; internal LineRenderer front,back; internal SparkTerminal viaA,viaB; }
        private sealed class Node
        {
            internal Transform target;
            internal string name,kind,setting;
            internal bool inventoryOnly;
            internal SparkSwitch liveSwitch;
            internal readonly List<SparkTerminal> pins=new List<SparkTerminal>();
        }
        private sealed class CircuitPage
        {
            internal readonly List<Node> nodes=new List<Node>();
            internal readonly List<Trace> edges=new List<Trace>();
        }
        private readonly List<Landmark> sites=new List<Landmark>();
        private readonly List<Trace> traces=new List<Trace>();
        private readonly HashSet<(int,int)> uniquePairsV12=new HashSet<(int,int)>();
        private Dictionary<SparkTerminal,int> cachedNetsV12;
        private Dictionary<SparkTerminal,int> NetsV12()=>cachedNetsV12??(cachedNetsV12=NetIds(traces));
        private readonly List<Trace> measurements=new List<Trace>();
        private readonly List<Node> nodes=new List<Node>();
        private readonly Dictionary<SparkTerminal,Node> byPin=new Dictionary<SparkTerminal,Node>();
        private readonly HashSet<SparkTerminal> ambiguousPins=new HashSet<SparkTerminal>();
        private readonly List<CircuitPage> pages=new List<CircuitPage>();
        private readonly SparkLevelLayout layout;
        private bool nativeBoard,liveSnapshot,liveBoardLedger;
        private SparkNativeDrawCatalog.Record nativeRecord;
        private readonly List<SparkShelfSlot> nativeSlots = new List<SparkShelfSlot>();
        private readonly List<SparkNativeDrawCatalog.Pair> unresolvedNativePairs = new List<SparkNativeDrawCatalog.Pair>();
        private readonly Dictionary<SparkNativeDrawCatalog.Pair,(SparkTerminal a,SparkTerminal b)> stagedNativePairs =
            new Dictionary<SparkNativeDrawCatalog.Pair,(SparkTerminal a,SparkTerminal b)>();
        private readonly Dictionary<SparkTerminal,int> fixedStageStates=new Dictionary<SparkTerminal,int>();
        private readonly List<SparkNativeDrawCatalog.Pair[]> unresolvedPairPages = new List<SparkNativeDrawCatalog.Pair[]>();
        private SparkNativeBindingTopology bindingGraph;
        private SparkNativeCircuitIntelligence intelligentCandidate;
        private SparkNativeBindingTopology.RoleProposal roleProposal;
        internal bool HasIntelligentCandidate=>intelligentCandidate!=null||roleProposal!=null;
        private int CandidatePages=>HasIntelligentCandidate?1:0;
        private int GraphPages => bindingGraph?.PageCount(liveSnapshot)??0;
        private int GraphStart => pages.Count+netPages.Count+MeasurementPages;
        private int SlotPages => nativeSlots.Count;
        private int PendingPages => unresolvedPairPages.Count;
        private readonly List<Trace[]> netPages=new List<Trace[]>();
        private string referenceEvidence="Exact source layout unavailable.";
        private Transform nativeSubstrate;
        private const int SitePage=5,RoutePage=4,NodePage=6,EdgePage=8;
        private static readonly Color Cyan=new Color(.20f,.86f,1f), Amber=new Color(1f,.75f,.30f),
            Faint=new Color(.19f,.37f,.42f,.55f), White=new Color(.84f,.95f,1f);
        private static readonly Color[] Palette={new Color(.20f,.86f,1f),new Color(.77f,.62f,1f),new Color(.40f,.93f,.62f),new Color(1f,.72f,.33f)};
        private SparkNativeTeachingV5(SparkLevelLayout l){layout=l;}
        private bool Own(Transform t)=>t&&layout&&(t==layout.transform||t.IsChildOf(layout.transform));
        private static string Clip(string s,int n)=>SparkLevelDrawingAsset.Clip(s,n);
        private int BoardSitePages=>(sites.Count+SitePage-1)/SitePage;
        private int BoardRouteBatches=>(traces.Count+RoutePage-1)/RoutePage;
        private int BoardRoutePages=>BoardRouteBatches*3; // combined, first, second authored path
        private int MeasurementPages=>(measurements.Count+3)/4;
        internal int Count=>nativeBoard?(sites.Count+traces.Count>0?1+BoardRoutePages+BoardSitePages:0):CandidatePages+pages.Count+netPages.Count+MeasurementPages+GraphPages+SlotPages+PendingPages;

        internal bool HasDrawableReference => nativeBoard ? Count > 0 : pages.Any(page => page.edges.Count > 0) || PendingPages > 0;
        internal int DefaultNativePage => nativeBoard || HasIntelligentCandidate ? 0 :
            layout.LevelDefinition.LevelNumber!=1 && stagedNativePairs.Count>0 ? GraphStart+GraphPages :
            layout.LevelDefinition.LevelNumber!=1 && GraphPages>0 && (PendingPages>0 || !pages.Any(p=>p.edges.Count>0)) ? GraphStart :
            pages.Any(p=>p.edges.Count>0) ? pages.FindIndex(p=>p.edges.Count>0) : GraphPages>0 ? GraphStart : 0;
        internal bool HasBindingTopology => !nativeBoard && GraphPages>0 && layout.LevelDefinition.LevelNumber!=1;
        internal string ReferenceDiagnostic => referenceEvidence;
        internal int AuditConflicts=>bindingGraph?.AuditConflicts??-1;
        internal int AuditMergedAliases=>bindingGraph?.AuditMergedAliases??0;
        internal int AuditPendingPorts=>roleProposal?.pendingPorts??-1;
        internal int AuditPendingDevices=>intelligentCandidate?.AuditPendingDevices??-1;
        internal int AuditProposedConnections=>roleProposal?.proposedConnections??intelligentCandidate?.AuditProposedConnections??0;
        internal int AuditPendingNativePairs=>unresolvedNativePairs.Count;
        internal int AuditNativePairs=>traces.Count;
        internal int AuditStagedNativePairs=>stagedNativePairs.Count;
        internal int AuditSocketPairs=>traces.Count(t=>SparkNativeBindingTopology.IsIsolatedSocket(t.a)||SparkNativeBindingTopology.IsIsolatedSocket(t.b));
#if UNITY_EDITOR
        // QA discovery only: native authored references plus exact proposal guide
        // endpoints. No arbitrary pair, empty-slot transform, or inactive endpoint.
        internal void CopyManualAuditPairs(List<(SparkTerminal a,SparkTerminal b,string evidence)> output)
        {
            var seen=new HashSet<(int,int)>();
            void Add(SparkTerminal a,SparkTerminal b,string evidence)
            {
                if(!IsActiveOwnedPin(a)||!IsActiveOwnedPin(b)||a==b||a.SharesElectricalOwnerWith(b))return;
                int x=a.GetInstanceID(),y=b.GetInstanceID();
                if(seen.Add(x<y?(x,y):(y,x)))output.Add((a,b,evidence));
            }
            foreach(var trace in traces)Add(trace.a,trace.b,nativeBoard?"NATIVE_BOARD_REFERENCE":"NATIVE_REFERENCE");
            if(HasIntelligentCandidate)
            {
                var visual=Build(0)?.schematic?.engineering;
                if(visual!=null)
                    foreach(var g in visual.guides)
                        if(g.a&&g.b&&!g.footprint&&!g.terminal&&!g.path)
                            Add(g.a.GetComponent<SparkTerminal>(),g.b.GetComponent<SparkTerminal>(),"PROPOSED_REFERENCE");
            }
        }
#endif

        internal string AuditKind=>nativeBoard?"BOARD_ADAPTER":roleProposal!=null?"SEMANTIC_PROPOSAL":
            intelligentCandidate!=null?"PASSIVE_PROPOSAL":HasDrawableReference?"NATIVE_REFERENCE":"INVENTORY_ONLY";


        internal void BoardSurface(Transform surface) { if(Own(surface))nativeSubstrate=surface; }

        internal void Site(string name,Transform target,SparkSchematicKind kind=SparkSchematicKind.Generic)
        {
            if(!Own(target)||sites.Any(x=>x.target==target))return;
            sites.Add(new Landmark{name=string.IsNullOrWhiteSpace(name)?target.name:name,target=target,category=LandmarkCategory(name,target.name)});
        }
        // Name-derived hints only: never infer electrical identity or copper layer.
        private static string LandmarkCategory(string label,string objectName)
        {
            string raw=(label??"")+" "+(objectName??"");
            var tokens=new HashSet<string>(System.Text.RegularExpressions.Regex.Split(raw.ToLowerInvariant(),@"[^a-z0-9]+"));
            var kinds=new List<string>();
            if(tokens.Contains("cpu")||tokens.Contains("processor"))kinds.Add("CPU");
            if(tokens.Contains("ram")||tokens.Contains("dimm")||tokens.Contains("ddr4")||tokens.Contains("ddr5"))kinds.Add("Memory");
            if(tokens.Contains("pcie")||tokens.Contains("pci"))kinds.Add("Expansion");
            if(tokens.Contains("chipset")||tokens.Contains("pch"))kinds.Add("Chipset");
            if(tokens.Contains("atx")||tokens.Contains("eps")||tokens.Contains("power"))kinds.Add("Power");
            if(tokens.Contains("via"))kinds.Add("Via");
            if(tokens.Contains("pad"))kinds.Add("Pad");
            if(kinds.Count==1)return kinds[0]+" (name hint)";
            return kinds.Count>1?"Ambiguous name":"Unclassified";
        }
        internal void Route(string name,SparkTerminal a,SparkTerminal b,LineRenderer front=null,LineRenderer back=null,SparkTerminal viaA=null,SparkTerminal viaB=null)
        {
            if(!a||!b||a==b||!Own(a.transform)||!Own(b.transform))return;
            if(!nativeBoard)
            {
                if(!IsActiveOwnedPin(a)||!IsActiveOwnedPin(b))return;
                int ia=a.GetInstanceID(),ib=b.GetInstanceID();
                if(!uniquePairsV12.Add(ia<ib?(ia,ib):(ib,ia)))return;
            }
            cachedNetsV12=null;
            traces.Add(new Trace{name=name,a=a,b=b,front=front&&Own(front.transform)?front:null,
                back=back&&Own(back.transform)?back:null,viaA=viaA&&Own(viaA.transform)?viaA:null,viaB=viaB&&Own(viaB.transform)?viaB:null});
        }

        internal static SparkNativeTeachingV5 Capture(SparkLevelLayout l,SparkLevelLayout source,SparkCircuitSystem circuit=null)
        {
            if(!l||!l.LevelDefinition)return null;
            var map=new SparkNativeTeachingV5(l);
            if(l.LevelDefinition.LevelNumber>=94)
            {
                map.nativeBoard=true;
                if(!SparkNativeTeachingV5Adapters.Read(l,map))return null;
                return map.Count>0?map:null;
            }
            var bindings=l.SceneBindings;
            if(!bindings)return null;
            // Native mission-table/netlist capture is independent of Factory/AI execution.
            map.nativeRecord=SparkNativeDrawCatalog.Find(l.LevelDefinition,source);
            bool hasNativePairs=map.nativeRecord?.pairs?.Length>0;
            bool semanticRoleMission=SparkNativeBindingTopology.RecognizesRoleMission(l.LevelDefinition);
            if(hasNativePairs)
            {
                foreach(var pair in map.nativeRecord.pairs??Array.Empty<SparkNativeDrawCatalog.Pair>())
                {
                    if(pair==null)continue;
                    SparkTerminal fa=null,fb=null;
                    bool fixedPair=l.LevelDefinition.LevelNumber!=1 &&
                        bindings.TryGetFixedStageReference(l,pair.fromId,out fa) &&
                        bindings.TryGetFixedStageReference(l,pair.toId,out fb) &&
                        fa!=fb&&!fa.SharesElectricalOwnerWith(fb);
                    if(fixedPair)
                    {
                        map.fixedStageStates[fa]=map.FixedStageState(fa);
                        map.fixedStageStates[fb]=map.FixedStageState(fb);
                    }
                    if(bindings.ResolveLiveTerminal(l,pair.fromId,out var a)==SparkLevelSceneBindings.TerminalResolution.Resolved &&
                        bindings.ResolveLiveTerminal(l,pair.toId,out var b)==SparkLevelSceneBindings.TerminalResolution.Resolved &&
                        map.IsActiveOwnedPin(a)&&map.IsActiveOwnedPin(b)&&a!=b)
                        map.Route("Native mission",a,b);
                    else if(fixedPair&&(!fa.IsElectricalEnabled||!fb.IsElectricalEnabled))
                        map.stagedNativePairs.Add(pair,(fa,fb));
                    else map.unresolvedNativePairs.Add(pair);
                }
                map.referenceEvidence="Native authored mission: "+map.traces.Count+" active pairs; "+map.unresolvedNativePairs.Count+" unresolved pairs; "+map.stagedNativePairs.Count+" exact electrically disabled stage pairs; "+map.AuditSocketPairs+" isolated-socket pairs. Reference only.";
            }
            if(l.LevelDefinition.LevelNumber==1 && hasNativePairs &&
                (map.unresolvedNativePairs.Count>0 || map.traces.Count==0))
            {
                // Do not displace the known-good Level 1 reference with incomplete native evidence.
                map.nativeRecord=null;hasNativePairs=false;map.traces.Clear();map.uniquePairsV12.Clear();
                map.cachedNetsV12=null;map.unresolvedNativePairs.Clear();
            }
            // Keep Factory compatibility solely for the previously working Level 1.
            // Every other level uses native/approved native evidence, never Factory as its topology authority.
            if(!hasNativePairs)map.referenceEvidence="No verified native expected-wire source. Binding inventory and objectives remain available.";
            if(!hasNativePairs && source && l.LevelDefinition.LevelNumber==1)
            {
                var plan=Resources.Load<SparkAutoDrawPlan>("SparkAutoDrawFactory/Level_"+l.LevelDefinition.LevelNumber.ToString("D3")+"_AutoDraw");
                map.referenceEvidence=!plan?"Factory record missing.":!plan.MatchesTeachingSource(l.LevelDefinition,source)?
                    "Factory source identity mismatch.":"No eligible explicit pairs in Factory record.";
                if(plan&&plan.MatchesTeachingSource(l.LevelDefinition,source)&&plan.Steps!=null)
                {
                    int candidates=0,blocked=0,unbound=0;
                    foreach(var step in plan.Steps)
                    {
                        if(step==null||step.action!=SparkAutoDrawActionKind.NativeWire)continue;
                        candidates++;
                        if(!string.IsNullOrEmpty(step.blockedReason)){blocked++;continue;}
                        if(bindings.ResolveLiveTerminal(l,step.fromId,out var a)!=SparkLevelSceneBindings.TerminalResolution.Resolved||
                            bindings.ResolveLiveTerminal(l,step.toId,out var b)!=SparkLevelSceneBindings.TerminalResolution.Resolved
                            ||!map.IsActiveOwnedPin(a)||!map.IsActiveOwnedPin(b)||a==b){unbound++;continue;}
                        map.Route(step.id,a,b);
                    }
                    map.referenceEvidence="Factory reference: "+map.traces.Count+"/"+candidates+" distinct eligible pairs; "+blocked+" blocked, "+unbound+" unbound.";
                }
            }
            // Reject misleading direct-source LED references on resistor/current lessons.
            // This is a presentation-only check, not electrical simulation or an execution gate.
            map.WithholdBasicBypass(bindings);
            // Missing Factory record: use exactly one reviewed native wiring source if present.
            if(!semanticRoleMission && !hasNativePairs && map.traces.Count==0&&source)
            {
                var approved=Resources.LoadAll<SparkNativeWiringPlan>("SparkNativeWirePlans")
                    .Where(p=>p&&p.LevelNumber==l.LevelDefinition.LevelNumber&&p.MatchesReviewedLayout(l.LevelDefinition,source,out _)).ToArray();
                if(approved.Length==1&&approved[0].Wires!=null)
                {
                    foreach(var step in approved[0].Wires)
                        if(step!=null&&bindings.ResolveLiveTerminal(l,step.fromId,out var a)==SparkLevelSceneBindings.TerminalResolution.Resolved&&
                            bindings.ResolveLiveTerminal(l,step.toId,out var b)==SparkLevelSceneBindings.TerminalResolution.Resolved)
                            map.Route("Reviewed reference",a,b);
                    if(map.traces.Count>0)
                    {
                        map.referenceEvidence="Reviewed native reference: "+map.traces.Count+" distinct pairs.";
                        map.WithholdBasicBypass(bindings);
                    }
                }
                if(map.traces.Count==0)map.referenceEvidence+=" Reviewed fallback: "+approved.Length+" exact matches.";
            }
            // Native objectives are probes/relationships, NEVER an inferred wire.
            foreach(var t in l.LevelDefinition.Targets??Array.Empty<SparkLevelTarget>())
            {
                if(t==null)continue;
                if(t.HasRequiredConnectionPair&&bindings.TryGetTerminal(t.RequiredPositiveTerminalId,out var a)
                    &&bindings.TryGetTerminal(t.RequiredNegativeTerminalId,out var b)&&a&&b&&a!=b&&map.Own(a.transform)&&map.Own(b.transform))
                    map.measurements.Add(new Trace{name="Objective pair",a=a,b=b});
            }
            if(map.traces.Count==0 && l.LevelDefinition.LevelNumber>=2 && l.LevelDefinition.LevelNumber<=4)
                map.referenceEvidence+=" No verified wiring reference; use native objectives.";
            map.CaptureNodes();
            map.CaptureSlots();
            bool withheldSourceConflict=map.referenceEvidence.StartsWith("REFERENCE WITHHELD:",StringComparison.Ordinal);
            if(withheldSourceConflict)
            {
                map.unresolvedNativePairs.Clear();map.stagedNativePairs.Clear();map.fixedStageStates.Clear();
            }
            // Keep native references. Only unresolved circuits or a compatible differential
            // bridge need a candidate capture; never scan unrelated reference-only lessons.
            bool bridgeIntent=(l.LevelDefinition.DisplayName+" "+l.LevelDefinition.Description)
                .IndexOf("bridge balance",StringComparison.OrdinalIgnoreCase)>=0;
            if(l.LevelDefinition.LevelNumber!=1&&map.unresolvedNativePairs.Count==0&&
                (((!hasNativePairs||withheldSourceConflict)&&map.traces.Count==0)||bridgeIntent))
            {
                try
                {
                    var candidate=SparkNativeCircuitIntelligence.Capture(l,circuit,map.nativeSlots,map.nativeRecord,withheldSourceConflict);
                    if(candidate!=null&&(((!hasNativePairs||withheldSourceConflict)&&map.traces.Count==0)||
                        candidate.MatchesBridgeReference(map.traces.Select(t=>(t.a,t.b)))))
                        map.intelligentCandidate=candidate;
                }
                catch(Exception error){Debug.LogWarning("[Native Draw] Candidate unavailable: "+error.Message);}
            }
            map.CaptureBoundTopology(bindings,circuit);
            var referencePairs=map.stagedNativePairs.Keys.Concat(map.unresolvedNativePairs).ToArray();
            for(int i=0;i<referencePairs.Length;i+=4)
                map.unresolvedPairPages.Add(referencePairs.Skip(i).Take(4).ToArray());
            map.BuildCircuitPages();
            if(hasNativePairs && circuit && !circuit.IsTopologyDirty)
            {
                var actual=new List<SparkCircuitConnection>();
                circuit.CopyConnections(actual);
                var actualPairs=new HashSet<(int,int)>();
                foreach(var c in actual)
                {
                    if(c.Kind!=SparkConnectionKind.Wire || !map.IsActiveOwnedPin(c.A) || !map.IsActiveOwnedPin(c.B))continue;
                    int a=c.A.GetInstanceID(),b=c.B.GetInstanceID();
                    actualPairs.Add(a<b?(a,b):(b,a));
                }
                int matched=map.uniquePairsV12.Count(p=>actualPairs.Contains(p));
                map.referenceEvidence+=" Comparison: "+matched+"/"+map.uniquePairsV12.Count+
                    " resolved reference pairs present; "+(actualPairs.Count-matched)+
                    " other live pairs (not classified as faults).";
            }
            return map.Count>0?map:null;
        }

        // Capture the actual player wire registry, not the Factory plan, not solver closure.
        // Read-only and restricted to active terminals owned by the loaded layout.
        internal static SparkNativeTeachingV5 CaptureLive(SparkLevelLayout l,SparkCircuitSystem circuit,SparkLevelLayout source=null)
        {
            if(!l||!l.LevelDefinition||!circuit||circuit.IsTopologyDirty)return null;
            var map=new SparkNativeTeachingV5(l){liveSnapshot=true,liveBoardLedger=l.LevelDefinition.LevelNumber>=94,
                nativeRecord=SparkNativeDrawCatalog.Find(l.LevelDefinition,source)};
            var copies=new List<SparkCircuitConnection>();
            circuit.CopyConnections(copies);
            int omitted=0;
            foreach(var c in copies.OrderBy(c=>c.Id))
            {
                if(c.Kind!=SparkConnectionKind.Wire)continue;
                if(!map.IsActiveOwnedPin(c.A)||!map.IsActiveOwnedPin(c.B)||c.A==c.B){omitted++;continue;}
                map.Route("Live wire "+c.Id,c.A,c.B);
            }
            map.referenceEvidence="LIVE wire registry: "+map.traces.Count+" distinct owned pairs; "+omitted+" unavailable/outside-layout pairs omitted. Not a solution.";
            if(map.liveBoardLedger)
            {
                // Board authored route geometry is not evidence of actual player wiring.
                for(int i=0;i<map.traces.Count;i+=4)map.netPages.Add(map.traces.Skip(i).Take(4).ToArray());
                if(map.netPages.Count==0)map.netPages.Add(Array.Empty<Trace>());
                return map;
            }
            map.CaptureNodes();
            map.CaptureSlots();
            if(l.SceneBindings)map.CaptureBoundTopology(l.SceneBindings,circuit);
            map.BuildCircuitPages();
            return map.Count>0?map:null;
        }
        private int capturedSlotStamp;
        private int SlotStamp()
        {
            unchecked
            {
                int stamp=17;
                foreach(var slot in nativeSlots)
                {
                    if(!slot){stamp=stamp*31;continue;}
                    var occupant=slot.Occupant;var installed=slot.InstalledItem;
                    stamp=stamp*31+(occupant?occupant.GetInstanceID():0);
                    stamp=stamp*31+(installed?installed.GetInstanceID():0);
                }
                return stamp;
            }
        }
        internal bool SlotStateChanged=>capturedSlotStamp!=SlotStamp()||
            fixedStageStates.Any(p=>FixedStageState(p.Key)!=p.Value);
        private int FixedStageState(SparkTerminal pin)=>!pin||!pin.Owner?0:
            (pin.isActiveAndEnabled&&pin.IsOwnerActive&&Own(pin.transform)&&Own(pin.Owner.transform)?
                (IsActiveOwnedPin(pin)?2:1):0);
        private void CaptureSlots()
        {
            foreach(var slot in layout.GetComponentsInChildren<SparkShelfSlot>(true))
                if(slot && Own(slot.transform) && slot.Kind==SparkShelfSlotKind.Workstation)
                    nativeSlots.Add(slot);
            capturedSlotStamp=SlotStamp();
        }
        private void CaptureBoundTopology(SparkLevelSceneBindings bindings,SparkCircuitSystem circuit)
        {
            try
            {
                bindingGraph=SparkNativeBindingTopology.Capture(layout,bindings,nativeSlots,circuit,nativeRecord);
                if(!liveSnapshot)
                {
                    foreach(var trace in traces)bindingGraph.AddExpected(trace.a,trace.b);
                    foreach(var pair in stagedNativePairs.Keys)bindingGraph.AddExpected(pair.fromId,pair.toId);
                    foreach(var pair in unresolvedNativePairs)bindingGraph.AddExpected(pair.fromId,pair.toId);
                }
                bindingGraph.Seal();
                if(!liveSnapshot&&intelligentCandidate==null&&traces.Count==0&&unresolvedNativePairs.Count==0&&stagedNativePairs.Count==0)
                {
                    try{roleProposal=bindingGraph.CreateRoleProposal();}
                    catch(Exception error){Debug.LogWarning("[Native Draw] Role proposal unavailable: "+error.Message,layout);}
                }
                referenceEvidence+=" "+bindingGraph.Summary;
            }
            catch(Exception error)
            {
                bindingGraph=null;
                referenceEvidence+=" Binding graph unavailable; legacy visual view remains available.";
                Debug.LogWarning("[Native Draw] Optional binding graph capture: "+error.Message);
            }
        }
        private SparkShelfSlot SlotForAlias(string alias)
        {
            return bindingGraph?.FindSlot(alias);
        }
        private string SlotState(SparkShelfSlot slot)
        {
            if(!slot)return "UNAVAILABLE";
            if(!slot.Occupant)return "EMPTY";
            if(!slot.InstalledItem)return "OCCUPANT UNRESOLVED";
            if(nativeRecord!=null && SlotForAlias(nativeRecord.inputId)==slot)
            {
                if(!slot.InstalledItem.TryGetComponent<SparkResistor>(out var resistor))return "TYPE MISMATCH";
                if(nativeRecord.resistanceOhms>0 && !Mathf.Approximately(resistor.ResistanceOhms,nativeRecord.resistanceOhms))
                    return "VALUE MISMATCH";
                return "INSTALLED "+Setting(resistor.ResistanceOhms,"Ω");
            }
            return slot.InstalledItem.Category==slot.Category || slot.Category==SparkShelfCategory.Any
                ? "INSTALLED · CHECK NATIVE VALIDATION" : "CATEGORY DIFFERS · CHECK NATIVE VALIDATION";
        }
        private SparkVisualTeachingPlan SlotPage(SparkShelfSlot slot)
        {
            if(!slot)return null;
            var v=new SparkEngineeringVisualV6(layout);
            int g=v.NewGroup();var p=new Vector2(.5f,.52f);
            var state=SlotState(slot);bool empty=!slot.Occupant;
            if(empty)
            {
                // Dashed outline is a visual slot, never a simulated component or conductor.
                for(int i=0;i<8;i++)
                {
                    float x=.23f+i*.0675f;
                    v.Line(Amber,g,2f,false,new Vector2(x,.39f),new Vector2(x+.042f,.39f));
                    v.Line(Amber,g,2f,false,new Vector2(x,.65f),new Vector2(x+.042f,.65f));
                }
                for(int i=0;i<4;i++)
                {
                    float y=.39f+i*.065f;
                    v.Line(Amber,g,2f,false,new Vector2(.23f,y),new Vector2(.23f,y+.04f));
                    v.Line(Amber,g,2f,false,new Vector2(.77f,y),new Vector2(.77f,y+.04f));
                }
            }
            else v.Box(p,new Vector2(.27f,.13f),Cyan,g,2f);
            v.Label(p+new Vector2(0,.045f),Clip(slot.SlotId,28),White,g,.50f);
            v.Label(p-new Vector2(0,.045f),Clip(state,30),Amber,g,.50f);
            if(slot.Anchor && Own(slot.Anchor.transform))v.Highlight(slot.Anchor.transform,Amber,g);
            else v.Highlight(slot.transform,Amber,g);
            bool mapped=nativeRecord!=null && SlotForAlias(nativeRecord.inputId)==slot;
            string info=state+". "+(mapped?"Expected resistor "+Setting(nativeRecord.resistanceOhms,"Ω")+
                "; endpoints "+nativeRecord.inputId+" / "+nativeRecord.outputId+".":bindingGraph?.Describe(slot)??"No authoritative endpoint/type mapping on this slot.");
            return Wrap(v,"NATIVE WORKSTATION SLOT",info,"Visual footprint only. No connection or objective is created.");
        }
        private void PendingEnd(SparkEngineeringVisualV6 v,string alias,Vector2 p,int group)
        {
            var bindings=layout.SceneBindings;
            if(bindings && bindings.ResolveLiveTerminal(layout,alias,out var pin)==SparkLevelSceneBindings.TerminalResolution.Resolved && IsActiveOwnedPin(pin))
            {
                v.Ring(p,.012f,Cyan,group);v.Terminal(pin.transform,Cyan,group);return;
            }
            var slot=SlotForAlias(alias);
            v.Box(p,new Vector2(.017f,.017f),Amber,group,2f);
            if(slot && slot.Anchor && Own(slot.Anchor.transform))v.Highlight(slot.Anchor.transform,Amber,group);
        }
        private SparkVisualTeachingPlan PendingNativePage(SparkNativeDrawCatalog.Pair[] pairs,int index)
        {
            var v=new SparkEngineeringVisualV6(layout);
            var names=new List<string>();
            for(int i=0;i<pairs.Length;i++)
            {
                var edge=pairs[i];int g=v.NewGroup();float y=.79f-.19f*i;
                var a=new Vector2(.16f,y);var b=new Vector2(.84f,y);
                for(int j=0;j<10;j++)v.Line(Amber,g,1.5f,false,
                    Vector2.Lerp(a,b,j/10f),Vector2.Lerp(a,b,(j+.55f)/10f));
                bool stage=stagedNativePairs.TryGetValue(edge,out var fixedPins);
                if(stage)
                {
                    // Exact physically present endpoints only. Never a live connection or a
                    // synthetic position. Amber reference survives electrical stage gating.
                    v.Ring(a,.012f,Amber,g);v.Ring(b,.012f,Amber,g);
                    v.Terminal(fixedPins.a.transform,Amber,g);v.Terminal(fixedPins.b.transform,Amber,g);
                    v.Connect(fixedPins.a.transform,fixedPins.b.transform,Amber,g);
                }
                else {PendingEnd(v,edge.fromId,a,g);PendingEnd(v,edge.toId,b,g);}
                v.Label(a+new Vector2(.08f,.065f),Clip(edge.fromId,24),White,g,.38f);
                v.Label(b+new Vector2(-.08f,.065f),Clip(edge.toId,24),White,g,.38f);
                var sa=SlotForAlias(edge.fromId);var sb=SlotForAlias(edge.toId);
                string note=stage?"AUTHORED / ELECTRICALLY DISABLED":sa?sa.SlotId+" "+SlotState(sa):sb?sb.SlotId+" "+SlotState(sb):"Native terminal unavailable";
                v.Label(new Vector2(.5f,y-.045f),Clip(note,40),Amber,g,.63f);
                names.Add(edge.fromId+" → "+edge.toId+" ("+note+")");
            }
            return Wrap(v,"NATIVE STAGE / REFERENCE PAIRS "+(index+1),
                "Exact authored stage endpoints where available; unresolved aliases remain pending. "+string.Join("; ",names),
                "Amber reference only; disabled components are not enabled, wired or electrically verified.");
        }
        private bool IsActiveOwnedPin(SparkTerminal p)=>p&&Own(p.transform)&&p.isActiveAndEnabled&&p.IsOwnerActive&&
            p.Owner&&Own(p.Owner.transform)&&(p.IsElectricalEnabled||
                (layout.LevelDefinition.LevelNumber!=1&&SparkNativeBindingTopology.IsIsolatedSocket(p)));

        internal static bool DirectAcrossSupply(int positive,int negative,int anode,int cathode)
            =>positive>=0 && negative>=0 && anode>=0 && cathode>=0 &&
                positive!=negative && ((positive==anode && negative==cathode) ||
                    (positive==cathode && negative==anode));

        private void WithholdBasicBypass(SparkLevelSceneBindings bindings)
        {
            int level=layout.LevelDefinition.LevelNumber;
            if(level<2 || level>4 || traces.Count==0)return;
            var ids=NetsV12();
            int Net(SparkTerminal pin)=>pin && ids.TryGetValue(pin,out int id)?id:-1;
            foreach(var source in layout.LevelDefinition.PowerSources??Array.Empty<SparkLevelDefinition.PowerSourceDefinition>())
            {
                if(source==null || !bindings.TryGetTerminal(source.PositiveTerminalId,out var a) ||
                    !bindings.TryGetTerminal(source.NegativeTerminalId,out var b) || !Own(a?a.transform:null) || !Own(b?b.transform:null))continue;
                foreach(var led in layout.GetComponentsInChildren<SparkLED>(false))
                {
                    if(!led || !Own(led.transform))continue;
                    if(!DirectAcrossSupply(Net(a),Net(b),Net(led.AnodeTerminal),Net(led.CathodeTerminal)))continue;
                    traces.Clear();uniquePairsV12.Clear();cachedNetsV12=null;
                    referenceEvidence="REFERENCE WITHHELD: authored pairs connect the LED directly across the supply. Resistor/current lesson conflicts with this topology. Source review required.";
                    return;
                }
            }
        }

        private void GuidePairV12(SparkEngineeringVisualV6 v,SparkTerminal a,SparkTerminal b,Color color,int group)
        {
            if(!IsActiveOwnedPin(a)||!IsActiveOwnedPin(b))return;
            if(liveSnapshot)
            {
                if(!IsActiveOwnedPin(a)||!IsActiveOwnedPin(b))return;
                v.Terminal(a.transform,color,group);v.Terminal(b.transform,color,group);
            }
            else v.Connect(a.transform,b.transform,color,group);
        }

        private static void HighlightNode(SparkEngineeringVisualV6 v,Node n,Color c,int g)
        {
            if(n.inventoryOnly)return;
            if(n.kind=="SOCKET"&&n.pins.Count==1)
            {v.Terminal(n.pins[0].transform,c,g);return;}
            if(n.pins.Count==2 && (v.PrecisionBench||n.kind!="BLOCK"))
                v.Footprint(n.target,n.pins[0].transform,n.pins[1].transform,c,g);
            else if(v.PrecisionBench&&n.pins.Count>0)
            {
                foreach(var pin in n.pins.Take(4))if(pin&&pin.gameObject.activeInHierarchy)v.Terminal(pin.transform,c,g);
            }
            else v.Highlight(n.target,c,g);
        }

        internal static string TestPrecisionV9()
        {
            if(!DirectAcrossSupply(0,1,0,1) || !DirectAcrossSupply(0,1,1,0))return "FAIL direct/reversed LED";
            if(DirectAcrossSupply(0,1,2,1) || DirectAcrossSupply(0,1,-1,1)||DirectAcrossSupply(0,0,0,0))return "FAIL series/missing/shorted nets";
            return "PASS direct/reversed LED retained as conflict; series and missing nets not mislabeled";
        }

        private void CaptureNodes()
        {
            // Typed native terminal APIs prove orientation; unknown multi-pin devices become labelled blocks.
            foreach(var component in layout.GetComponentsInChildren<SparkElectricalComponent>(false))
            {
                if(!component||!component.isActiveAndEnabled||!Own(component.transform))continue;
                if(layout.LevelDefinition.LevelNumber!=1&&component is SparkResistor holder&&
                    !holder.ElectricalEnabled&&!holder.TerminalA&&!holder.TerminalB)continue;
                var n=new Node{target=component.transform,name=component.name,kind="BLOCK"};
                if(component is SparkBattery battery){n.kind="DC";AddPin(n,battery.PositiveTerminal);AddPin(n,battery.NegativeTerminal);}
                else if(component is SparkPowerSupply supply){n.kind="DC";n.setting=Setting(supply.OutputVoltage,"V");AddPin(n,supply.PositiveTerminal);AddPin(n,supply.NegativeTerminal);}
                else if(component is SparkLED led){n.kind="LED";AddPin(n,led.AnodeTerminal);AddPin(n,led.CathodeTerminal);}
                else if(component is SparkDiode diode){n.kind="DIODE";AddPin(n,diode.AnodeTerminal);AddPin(n,diode.CathodeTerminal);}
                else if(component is SparkResistor resistor){n.kind="R";n.setting=Setting(resistor.ResistanceOhms,"Ω");AddPin(n,resistor.TerminalA);AddPin(n,resistor.TerminalB);}
                else if(component is SparkCapacitor capacitor){n.kind="C";AddPin(n,capacitor.PositiveTerminal);AddPin(n,capacitor.NegativeTerminal);}
                else if(component is SparkMotor motor){n.kind="M";AddPin(n,motor.PositiveTerminal);AddPin(n,motor.NegativeTerminal);}
                else if(component is SparkSwitch sw){n.kind="SW";if(liveSnapshot)n.liveSwitch=sw;AddPin(n,sw.InputTerminal);AddPin(n,sw.OutputTerminal);}
                else if(component is SparkRelay relay){n.kind="RELAY";AddPin(n,relay.CoilPositiveTerminal);AddPin(n,relay.CoilNegativeTerminal);AddPin(n,relay.CommonTerminal);AddPin(n,relay.NormallyOpenTerminal);AddPin(n,relay.NormallyClosedTerminal);}
                else if(component is SparkTransistor trans){n.kind="TRANSISTOR";AddPin(n,trans.BaseTerminal);AddPin(n,trans.CollectorTerminal);AddPin(n,trans.EmitterTerminal);}
                // A typed component symbol must never claim a terminal owned by another component.
                n.pins.RemoveAll(pin=>!pin || pin.Owner!=component);
                int expected=n.kind=="RELAY"?5:n.kind=="TRANSISTOR"?3:n.kind=="BLOCK"?0:2;
                if(expected>0 && n.pins.Count!=expected)
                {
                    n.kind="BLOCK";n.setting="INCOMPLETE TERMINALS";n.liveSwitch=null;
                }
                if(n.pins.Count==0 && expected>0)
                {n.inventoryOnly=true;n.setting="NO ELIGIBLE TERMINALS";nodes.Add(n);}
                else if(n.pins.Count>0)
                {
                    nodes.Add(n);
                    foreach(var pin in n.pins)
                    {
                        if(ambiguousPins.Contains(pin))continue;
                        if(byPin.TryGetValue(pin,out var existing)&&existing!=n){byPin.Remove(pin);ambiguousPins.Add(pin);}
                        else if(!byPin.ContainsKey(pin))byPin.Add(pin,n);
                    }
                }
            }
            // Group only by actual owner reference, never object-name guesses.
            var owners=new Dictionary<Transform,Node>();
            foreach(var node in nodes)if(node.target&&!owners.ContainsKey(node.target))owners.Add(node.target,node);
            foreach(var pin in layout.GetComponentsInChildren<SparkTerminal>(false).Concat(traces.SelectMany(t=>new[]{t.a,t.b})).Distinct())
            {
                if(!IsActiveOwnedPin(pin)||byPin.ContainsKey(pin)||ambiguousPins.Contains(pin))continue;
                if(layout.LevelDefinition.LevelNumber!=1&&SparkNativeBindingTopology.IsIsolatedSocket(pin))
                {
                    var socket=new Node{target=pin.transform,name=TerminalLabel(pin),kind="SOCKET"};
                    AddPin(socket,pin);nodes.Add(socket);byPin[pin]=socket;continue;
                }
                var owner=pin.Owner&&Own(pin.Owner.transform)?pin.Owner.transform:pin.transform;
                if(!owners.TryGetValue(owner,out var n))
                {
                    n=new Node{target=owner,name=pin.Owner&&owner==pin.Owner.transform&&!string.IsNullOrWhiteSpace(pin.Owner.DisplayName)?pin.Owner.DisplayName:owner.name,kind="BLOCK"};
                    owners.Add(owner,n);nodes.Add(n);
                }
                if(n.inventoryOnly){n.inventoryOnly=false;n.setting="OWNER PORTS ONLY";}
                if(n.kind!="BLOCK"){n.kind="BLOCK";n.liveSwitch=null;n.setting="ADDITIONAL NATIVE PORTS";}
                AddPin(n,pin);byPin[pin]=n;
            }
        }
        // Read only cached node references; no scene scan for switch refresh.
        internal int LiveSwitchStamp
        {
            get {unchecked{int value=17;foreach(var n in nodes)if(n.liveSwitch)value=value*31+(n.liveSwitch.IsClosed?1:0);return value;}}
        }
        private static string Setting(float value,string unit)
        {
            if(float.IsNaN(value)||float.IsInfinity(value)||value<=0f)return null;
            string prefix="";
            if(unit=="Ω"&&value>=1000000f){value/=1000000f;prefix="M";}
            else if(unit=="Ω"&&value>=1000f){value/=1000f;prefix="k";}
            return value.ToString(value<.001f?"G3":"0.###",System.Globalization.CultureInfo.InvariantCulture)+" "+prefix+unit;
        }
        // Only explicit two-terminal chains/cycles qualify. No inference from objective names.
        internal static bool TrySeriesOrder(int count,int[] from,int[] to,int preferred,out int[] order,out bool cycle)
        {
            order=null;cycle=false;
            if(count<2||count>4||from==null||to==null||from.Length!=to.Length||
                (from.Length!=count-1&&from.Length!=count))return false;
            var adj=new List<int>[count];for(int i=0;i<count;i++)adj[i]=new List<int>(2);
            for(int i=0;i<from.Length;i++)
            {
                int a=from[i],b=to[i];
                if(a<0||b<0||a>=count||b>=count||a==b||adj[a].Contains(b))return false;
                adj[a].Add(b);adj[b].Add(a);
            }
            bool closed=from.Length==count;int ends=0,start=-1;
            for(int i=0;i<count;i++)
            {
                if(adj[i].Count==1){ends++;if(start<0)start=i;}
                else if(adj[i].Count!=2)return false;
            }
            if(closed?ends!=0:ends!=2)return false;
            if(preferred>=0&&preferred<count&&(closed||adj[preferred].Count==1))start=preferred;
            if(start<0)start=0;
            var result=new int[count];var seen=new bool[count];int prev=-1,cur=start;
            for(int i=0;i<count;i++)
            {
                if(cur<0||seen[cur])return false;
                result[i]=cur;seen[cur]=true;
                int next=-1;foreach(int candidate in adj[cur])if(candidate!=prev&&!seen[candidate]){next=candidate;break;}
                prev=cur;cur=next;
            }
            if(closed&&!adj[result[count-1]].Contains(start))return false;
            order=result;cycle=closed;return true;
        }
        private bool TrySeries(CircuitPage page,out Node[] ordered,out bool closed)
        {
            ordered=null;closed=false;
            if(page.nodes.Count<2||page.nodes.Count>4)return false;
            var seen=new HashSet<SparkTerminal>();
            var a=new int[page.edges.Count];var b=new int[a.Length];
            for(int i=0;i<a.Length;i++)
            {
                var edge=page.edges[i];
                if(!seen.Add(edge.a)||!seen.Add(edge.b))return false; // no branched/shared pins
                a[i]=page.nodes.IndexOf(byPin[edge.a]);b[i]=page.nodes.IndexOf(byPin[edge.b]);
            }
            if(page.nodes.Any(n=>n.pins.Count!=2||!new[]{"DC","LED","DIODE","R","C","M","SW"}.Contains(n.kind)))return false;
            if(!TrySeriesOrder(page.nodes.Count,a,b,page.nodes.FindIndex(n=>n.kind=="DC"),out var order,out closed))return false;
            ordered=order.Select(i=>page.nodes[i]).ToArray();return true;
        }
        private Trace Between(CircuitPage p,Node a,Node b)
            =>p.edges.FirstOrDefault(e=>(byPin[e.a]==a&&byPin[e.b]==b)||(byPin[e.b]==a&&byPin[e.a]==b));
        private SparkTerminal PinOn(Trace edge,Node node)=>byPin[edge.a]==node?edge.a:edge.b;
        internal static string TestSeriesV8()
        {
            if(!TrySeriesOrder(4,new[]{2,0,1,3},new[]{3,1,2,0},0,out var loop,out bool closed)||!closed||loop[0]!=0||loop.Distinct().Count()!=4)return "FAIL complete cycle";
            if(!TrySeriesOrder(3,new[]{1,2},new[]{0,1},0,out var chain,out closed)||closed||chain[2]!=2)return "FAIL chain";
            if(TrySeriesOrder(4,new[]{0,0,0},new[]{1,2,3},0,out _,out _))return "FAIL branch accepted";
            if(TrySeriesOrder(4,new[]{0,1,2},new[]{1,0,3},0,out _,out _))return "FAIL duplicate/disconnected accepted";
            if(TrySeriesOrder(3,new[]{0,1},new[]{1,3},0,out _,out _))return "FAIL invalid endpoint accepted";
            return "PASS explicit cycle, chain, branch rejection, duplicate rejection and endpoint validation";
        }
        private void AddPin(Node n,SparkTerminal pin)
        {if(pin&&Own(pin.transform)&&(n.inventoryOnly||IsActiveOwnedPin(pin))&&!n.pins.Contains(pin))n.pins.Add(pin);}
        private void BuildCircuitPages()
        {
            // Each explicit route occurs once. Prefer a single connected page for small circuits.
            var pending=traces.Where(t=>byPin.ContainsKey(t.a)&&byPin.ContainsKey(t.b)&&byPin[t.a]!=byPin[t.b]).ToList();
            var used=new HashSet<Node>();
            // A complete bounded reference fits on one bench page. The old six-node
            // cap split seven-device bridge circuits and hid half the world connections.
            if(layout.LevelDefinition.LevelNumber>1&&layout.LevelDefinition.LevelNumber<94&&pending.Count>0&&pending.Count<=12)
            {
                var connected=pending.SelectMany(t=>new[]{byPin[t.a],byPin[t.b]}).Distinct().ToArray();
                if(connected.Length<=8)
                {
                    var overview=new CircuitPage();
                    overview.nodes.AddRange(connected);overview.edges.AddRange(pending);
                    pages.Add(overview);foreach(var node in connected)used.Add(node);
                    pending.Clear();
                }
            }
            // Dense layouts use a single ordered pass; small circuits retain connected-page layout.
            if(pending.Count>256)
            {
                var page=new CircuitPage();
                foreach(var edge in pending)
                {
                    var a=byPin[edge.a];var b=byPin[edge.b];
                    int added=(page.nodes.Contains(a)?0:1)+(page.nodes.Contains(b)?0:1);
                    if(page.edges.Count>=EdgePage||page.nodes.Count+added>NodePage)
                    {pages.Add(page);page=new CircuitPage();}
                    page.edges.Add(edge);
                    if(!page.nodes.Contains(a)){page.nodes.Add(a);used.Add(a);}
                    if(!page.nodes.Contains(b)){page.nodes.Add(b);used.Add(b);}
                }
                if(page.edges.Count>0)pages.Add(page);
                pending.Clear();
            }
            while(pending.Count>0)
            {
                var page=new CircuitPage();
                while(page.edges.Count<EdgePage)
                {
                    int pick=-1,best=-1;
                    for(int i=0;i<pending.Count;i++)
                    {
                        var e=pending[i];var a=byPin[e.a];var b=byPin[e.b];
                        int shared=(page.nodes.Contains(a)?1:0)+(page.nodes.Contains(b)?1:0);
                        if(page.nodes.Count+2-shared>NodePage)continue;
                        if(shared>best){pick=i;best=shared;if(shared==2)break;}
                    }
                    if(pick<0)break;
                    var t=pending[pick];pending.RemoveAt(pick);page.edges.Add(t);
                    foreach(var n in new[]{byPin[t.a],byPin[t.b]})if(!page.nodes.Contains(n)){page.nodes.Add(n);used.Add(n);}
                }
                if(page.edges.Count==0)break;
                pages.Add(page);
            }
            var remaining=nodes.Where(n=>!used.Contains(n)&&(n.kind!="SOCKET"||bindingGraph==null)).ToArray();
            for(int i=0;i<remaining.Length;i+=NodePage)
            {
                var p=new CircuitPage();p.nodes.AddRange(remaining.Skip(i).Take(NodePage));pages.Add(p);
            }
            // Additional explicit edge ledgers make dense/shared nets inspectable.
            // Every displayed pair corresponds to one source or live registry edge.
            var net=NetsV12();
            foreach(var g in traces.GroupBy(t=>net[t.a]).OrderBy(g=>g.Key))
            {
                var links=g.ToArray();
                if(links.Length<2 && links.All(t=>byPin.ContainsKey(t.a)&&byPin.ContainsKey(t.b)&&byPin[t.a]!=byPin[t.b]&&
                    byPin[t.a].pins.Count<=8&&byPin[t.b].pins.Count<=8))continue;
                for(int i=0;i<links.Length;i+=4)netPages.Add(links.Skip(i).Take(4).ToArray());
            }
        }

        private SparkVisualTeachingPlan Wrap(SparkEngineeringVisualV6 visual,string caption,string info,string status)
        {
            if(visual.strokes.Count==0)return null;
            return new SparkVisualTeachingPlan{title=Clip("LEVEL "+layout.LevelDefinition.LevelNumber+" | "+layout.LevelDefinition.DisplayName,100),
                explanation=Clip(liveSnapshot?"LIVE PLAYER WIRING — "+info:info,480),instruction=Clip(liveSnapshot?"LIVE PLAYER WIRING — "+info:info,480),
                status=liveSnapshot?"LIVE registry snapshot · not electrical proof or completion.":status,
                schematic=new SparkSchematicData{caption=caption,engineering=visual},annotations=Array.Empty<SparkVisualCommand>()};
        }
        internal SparkVisualTeachingPlan Build(int page)
        {
            if(!layout||page<0||page>=Count)return null;
            if(nativeBoard)return Board(page);
            if(HasIntelligentCandidate)
            {
                if(page==0)return Wrap(intelligentCandidate!=null?intelligentCandidate.Render():roleProposal.visual,"INTELLIGENT CIRCUIT • PROPOSED",
                    intelligentCandidate!=null?intelligentCandidate.Summary+
                        (referenceEvidence.StartsWith("REFERENCE WITHHELD:",StringComparison.Ordinal)?
                         "\n"+referenceEvidence:""):roleProposal.summary,
                    "Candidate topology only · manual wiring and native electrical validation remain authoritative.");
                page--;
            }
            // Prefer proper native symbols for registered wires; the graph remains a drill-down.
            bool graphFirst=liveSnapshot && layout.LevelDefinition.LevelNumber!=1 && GraphPages>0 && !pages.Any(p=>p.edges.Count>0);
            if(graphFirst)
            {
                if(page<GraphPages)return Wrap(bindingGraph.Render(page,true),"LIVE NATIVE BINDING GRAPH / "+(page+1),
                    bindingGraph.Summary,"Actual wire registry only; footprints are not conductors.");
                page-=GraphPages;
            }
            if(page<pages.Count)return Circuit(pages[page],page);
            int detail=page-pages.Count;
            if(detail<netPages.Count)return liveBoardLedger?LiveBoardPageV12(netPages[detail],detail):NetDetail(netPages[detail],detail);
            detail-=netPages.Count;
            if(detail<MeasurementPages)return Measurement(detail);
            detail-=MeasurementPages;
            if(!graphFirst && detail<GraphPages)
            {
                var graph= bindingGraph.Render(detail,liveSnapshot);
                return Wrap(graph,"NATIVE BINDING GRAPH / "+(detail+1),
                    bindingGraph.Summary,
                    liveSnapshot?"Live wire registry only.":"Reference topology and slot footprints. Dashed links are not active wiring.");
            }
            if(!graphFirst)detail-=GraphPages;
            if(detail<PendingPages)return PendingNativePage(unresolvedPairPages[detail],detail);
            return SlotPage(nativeSlots[detail-PendingPages]);
        }
        private SparkVisualTeachingPlan Circuit(CircuitPage p,int pageIndex)
        {
            if(TrySeries(p,out var ordered,out bool closed))return Series(p,pageIndex,ordered,closed);
            var parallel=Parallel(p);
            if(parallel!=null)return parallel;
            var visual=new SparkEngineeringVisualV6(layout);
            var pinPos=new Dictionary<SparkTerminal,Vector2>();
            var boxes=new List<Rect>();
            var count=p.nodes.Count;
            int columns=count<=2?count:count<=6?3:4;int rows=(count+columns-1)/columns;
            var labels=new List<string>();
            // Source first, then discovery order (actual edges, not fabricated topology).
            var arranged=p.nodes.OrderBy(n=>n.kind=="DC"?0:1).ToArray();
            for(int i=0;i<arranged.Length;i++)
            {
                var node=arranged[i];
                float x=columns==1?.5f:columns==4?.13f+.74f*(i%columns)/(columns-1):.19f+.62f*(i%columns)/(columns-1);
                float y=rows==1?.53f:.72f-.43f*(i/columns);
                var pos=new Vector2(x,y);var c=White;int g=visual.NewGroup();
                var half=new Vector2(.095f,.093f);
                boxes.Add(new Rect(pos-half,half*2));
                Symbol(visual,node,pos,g,pinPos,p.edges);
                if(!node.inventoryOnly)foreach(var pin in node.pins)visual.Sample(pin);
                visual.Label(pos+new Vector2(0,-.128f),Clip(node.name,20),Cyan,g,columns==4?.22f:.26f);
                HighlightNode(visual,node,c,g);
                labels.Add(Clip(node.name,32)+(node.inventoryOnly?" [not active]":""));
            }
            // Net ID derives only from actual explicit terminal-pair graph.
            var net=NetsV12();
            var reserved=new HashSet<int>();int unresolved=0;
            // Shared nets use explicit labels in congested diagrams. Do not draw an
            // ambiguous crossing or imply a particular physical cable route.
            var netSizes=net.GroupBy(k=>k.Value).ToDictionary(g=>g.Key,g=>g.Count());
            var branchGroups=new Dictionary<int,int>();
            var labelled=new HashSet<SparkTerminal>();
            foreach(var edge in p.edges)
            {
                if(!pinPos.TryGetValue(edge.a,out var a)||!pinPos.TryGetValue(edge.b,out var b)){unresolved++;continue;}
                int id=net[edge.a];var color=Palette[id%Palette.Length];
                bool branch=netSizes[id]>2;
                int group;
                if(branch)
                {
                    if(!branchGroups.TryGetValue(id,out group)){group=visual.NewGroup();branchGroups.Add(id,group);}
                }
                else group=visual.NewGroup();
                var path=branch?null:SparkEngineeringRouteV6.Find(a,b,boxes,reserved);
                if(path!=null)
                {
                    visual.Line(color,group,2f,false,path);
                    GuidePairV12(visual,edge.a,edge.b,color,group);
                }
                else
                {
                    // Collision-safe fallback: matching net labels, not a misleading wire through another device.
                    unresolved++;
                    if(labelled.Add(edge.a)){visual.Label(a+new Vector2(0,.025f),"N"+(id+1),color,group,.075f);if(IsActiveOwnedPin(edge.a))visual.Terminal(edge.a.transform,color,group);}
                    if(labelled.Add(edge.b)){visual.Label(b+new Vector2(0,.025f),"N"+(id+1),color,group,.075f);if(IsActiveOwnedPin(edge.b))visual.Terminal(edge.b.transform,color,group);}
                }
                if(path==null&&!liveSnapshot)GuidePairV12(visual,edge.a,edge.b,color,group);
                visual.Ring(a,.008f,color,group);visual.Ring(b,.008f,color,group);
            }
            int excluded=traces.Count(t=>!byPin.ContainsKey(t.a)||!byPin.ContainsKey(t.b)||byPin[t.a]==byPin[t.b]);
            string info=p.edges.Count>0?(liveSnapshot?"EXPLICIT PLAYER CONNECTIONS • ":"EXPLICIT AUTHORED CONNECTIONS • ")+p.edges.Count+" pairs. "+(unresolved>0?unresolved+" links use matching net labels or unavailable ports. ":"")+"\n"+string.Join(" · ",labels):
                "COMPONENT INVENTORY • No wire pairs on this page.\n"+referenceEvidence+"\n"+Clip(layout.LevelDefinition.Description,110)+"\n"+string.Join(" · ",labels);
            if(p.edges.Count>0)info+="\n"+referenceEvidence;
            if(excluded>0)info+="\n"+excluded+" ambiguous/same-device pairs omitted globally.";
            return Wrap(visual,(p.edges.Count==0?"COMPONENT INVENTORY / ":liveSnapshot?"LIVE SCHEMATIC / ":"ENGINEERING SCHEMATIC / ")+(pageIndex+1),info,
                "Native source reference · not live wiring, electrical proof or execution approval.");
        }
        private SparkVisualTeachingPlan Series(CircuitPage p,int pageIndex,Node[] ordered,bool closed)
        {
            var v=new SparkEngineeringVisualV6(layout);var positions=new Dictionary<SparkTerminal,Vector2>();
            var notes=new List<string>();var net=NetsV12();
            int n=ordered.Length;
            for(int i=0;i<n;i++)
            {
                var node=ordered[i];float x=.15f+.70f*i/(n-1);var pos=new Vector2(x,.66f);
                // The left pin is the incoming authored pair, the right pin is outgoing.
                // Mirror the symbol, never the pin identities or polarity text.
                var incoming=i>0?Between(p,ordered[i-1],node):closed?Between(p,ordered[n-1],node):null;
                var outgoing=i<n-1?Between(p,node,ordered[i+1]):null;
                bool mirror=incoming!=null?PinOn(incoming,node)!=node.pins[0]:
                    outgoing!=null&&PinOn(outgoing,node)==node.pins[0];
                int g=v.NewGroup();Symbol(v,node,pos,g,positions,p.edges,mirror);
                v.Label(pos+new Vector2(0,-.135f),Clip(node.name,20),Cyan,g,.23f);
                HighlightNode(v,node,White,g);foreach(var pin in node.pins)v.Sample(pin);
                notes.Add(Clip(node.name,25)+(string.IsNullOrEmpty(node.setting)?"":" ["+node.setting+"]"));
            }
            for(int i=0;i<n-1+(closed?1:0);i++)
            {
                var aNode=ordered[i];var bNode=ordered[(i+1)%n];var t=Between(p,aNode,bNode);
                var pa=PinOn(t,aNode);var pb=PinOn(t,bNode);var a=positions[pa];var b=positions[pb];
                int g=v.NewGroup();var color=Palette[net[pa]%Palette.Length];
                if(i==n-1)v.Line(color,g,2.4f,false,a,new Vector2(.975f,a.y),new Vector2(.975f,.24f),
                    new Vector2(.025f,.24f),new Vector2(.025f,b.y),b);
                else v.Line(color,g,2.4f,false,a,b);
                v.Ring(a,.007f,color,g);v.Ring(b,.007f,color,g);
                GuidePairV12(v,pa,pb,color,g);
            }
            v.Label(new Vector2(.5f,.10f),closed?(liveSnapshot?"LIVE LOOP":"AUTHORED LOOP"):(liveSnapshot?"LIVE PATH":"AUTHORED PATH"),Faint,0,.56f);
            return Wrap(v,(liveSnapshot?"LIVE SCHEMATIC / ":"ENGINEERING SCHEMATIC / ")+(pageIndex+1),
                (closed?"Explicit connection loop":"Explicit connection path")+" · "+p.edges.Count+(liveSnapshot?" registry pairs.":" authored pairs.")+"\n"+string.Join(" · ",notes)+"\n"+referenceEvidence,
                "Reference topology · configured values at capture, not live measurements or a verified solution.");
        }
        // Only a complete 2-net graph of 3–4 represented two-pin devices gets
        // a parallel bus. Any missing, ambiguous, shorted, or additional net falls back.
        internal static bool IsParallelNets(int[] left,int[] right)
        {
            if(left==null||right==null||left.Length!=right.Length||left.Length<3||left.Length>4)return false;
            int a=left[0],b=right[0];
            if(a<0||b<0||a==b)return false;
            for(int i=0;i<left.Length;i++)
                if(!((left[i]==a&&right[i]==b)||(left[i]==b&&right[i]==a)))return false;
            return true;
        }
        internal static string TestTopologyV10()
        {
            if(!IsParallelNets(new[]{0,1,0},new[]{1,0,1})||!IsParallelNets(new[]{2,2,3,2},new[]{3,3,2,3}))return "FAIL parallel orientation";
            if(IsParallelNets(new[]{0,0,2},new[]{1,1,1})||IsParallelNets(new[]{0,0,0},new[]{1,1,-1})||IsParallelNets(new[]{0,0,0},new[]{0,1,1}))return "FAIL incomplete/short/third net";
            return "PASS exact two-net parallel recognition and rejection";
        }
        private SparkVisualTeachingPlan Parallel(CircuitPage p)
        {
            if(p.edges.Count!=traces.Count||p.nodes.Count<3||p.nodes.Count>4||
                p.nodes.Any(n=>n.inventoryOnly||n.pins.Count!=2||!new[]{"DC","LED","DIODE","R","C","M","SW"}.Contains(n.kind)))return null;
            var ids=NetsV12();
            if(ids.Count!=p.nodes.Count*2)return null;
            var ordered=p.nodes.OrderBy(n=>n.kind=="DC"?0:1).ToArray();
            var a=ordered.Select(n=>ids.TryGetValue(n.pins[0],out int id)?id:-1).ToArray();
            var b=ordered.Select(n=>ids.TryGetValue(n.pins[1],out int id)?id:-1).ToArray();
            if(!IsParallelNets(a,b))return null;
            var v=new SparkEngineeringVisualV6(layout);
            var pos=new Dictionary<SparkTerminal,Vector2>();var groups=new Dictionary<int,int>();
            int left=a[0],right=b[0];int gl=v.NewGroup(),gr=v.NewGroup();groups[left]=gl;groups[right]=gr;
            var cl=Palette[left%Palette.Length];var cr=Palette[right%Palette.Length];
            float upper=.79f,lower=.22f;
            v.Line(cl,gl,2.4f,false,new Vector2(.14f,upper),new Vector2(.14f,lower));
            v.Line(cr,gr,2.4f,false,new Vector2(.86f,upper),new Vector2(.86f,lower));
            v.Label(new Vector2(.14f,.94f),"N"+(left+1),cl,gl,.12f);
            v.Label(new Vector2(.86f,.94f),"N"+(right+1),cr,gr,.12f);
            for(int i=0;i<ordered.Length;i++)
            {
                var n=ordered[i];float y=Mathf.Lerp(upper,lower,i/(float)(ordered.Length-1));
                int group=v.NewGroup();Symbol(v,n,new Vector2(.5f,y),group,pos,p.edges,a[i]!=left);
                v.Label(new Vector2(.5f,y-.075f),Clip(n.name,20),Cyan,group,.25f);
                v.Line(cl,gl,2.2f,false,new Vector2(.14f,y),new Vector2(.395f,y));
                v.Line(cr,gr,2.2f,false,new Vector2(.605f,y),new Vector2(.86f,y));
                v.Ring(new Vector2(.14f,y),.009f,cl,gl);v.Ring(new Vector2(.86f,y),.009f,cr,gr);
                HighlightNode(v,n,White,group);foreach(var pin in n.pins)v.Sample(pin);
            }
            // Bus strokes represent net equivalence only. World guides are original explicit pairs.
            foreach(var edge in p.edges)
            {
                int net=ids[edge.a];GuidePairV12(v,edge.a,edge.b,Palette[net%Palette.Length],groups[net]);
            }
            return Wrap(v,liveSnapshot?"LIVE PARALLEL NETS":"PARALLEL NET TOPOLOGY",
                "Two distinct explicit nets across "+ordered.Length+" devices. Rails represent net equivalence, not extra physical wires.\n"+referenceEvidence,
                "Reference only · no electrical or execution approval.");
        }
        private string TerminalLabel(SparkTerminal pin)
        {
            var bindings=layout.SceneBindings;
            if(bindings&&bindings.TryGetTerminalId(pin,out string id))return id;
            return pin?pin.name:"Unavailable";
        }
        private SparkVisualTeachingPlan LiveBoardPageV12(Trace[] edges,int index)
        {
            var v=new SparkEngineeringVisualV6(layout);
            var notes=new List<string>();
            if(edges.Length==0 || !edges.Any(e=>IsActiveOwnedPin(e.a)&&IsActiveOwnedPin(e.b)))
            {
                v.Box(new Vector2(.5f,.5f),new Vector2(.38f,.12f),Faint,0,1.5f);
                v.Label(new Vector2(.5f,.5f),"NO OWNED WIRES",White,0,.64f);
                notes.Add("No eligible live registry wire pairs. Board-specific contacts may use other native systems.");
            }
            for(int i=0;i<edges.Length;i++)
            {
                var edge=edges[i];
                if(!IsActiveOwnedPin(edge.a)||!IsActiveOwnedPin(edge.b)){notes.Add("Pair unavailable; refresh from native registry.");continue;}
                int g=v.NewGroup();var color=Palette[i%Palette.Length];float y=.8f-i*.21f;
                var a=new Vector2(.15f,y);var b=new Vector2(.85f,y);
                v.Line(color,g,2f,false,a,b);v.Ring(a,.012f,color,g);v.Ring(b,.012f,color,g);
                v.Label(new Vector2(.25f,y+.055f),Clip(TerminalLabel(edge.a),18),color,g,.30f);
                v.Label(new Vector2(.75f,y+.055f),Clip(TerminalLabel(edge.b),18),color,g,.30f);
                v.Label(new Vector2(.5f,y-.055f),"WIRE "+(index*4+i+1),White,g,.24f);
                GuidePairV12(v,edge.a,edge.b,color,g);v.Sample(edge.a);notes.Add(Clip(TerminalLabel(edge.a),20)+" ↔ "+Clip(TerminalLabel(edge.b),20));
            }
            return Wrap(v,"LIVE BOARD WIRE REGISTRY / "+(index+1),
                string.Join("\n",notes)+"\n"+referenceEvidence,
                "Actual registry pairs only; not physical copper geometry or board completion.");
        }

        private SparkVisualTeachingPlan NetDetail(Trace[] edges,int index)
        {
            var v=new SparkEngineeringVisualV6(layout);var ids=NetsV12();var notes=new List<string>();
            for(int i=0;i<edges.Length;i++)
            {
                var e=edges[i];if(!e.a||!e.b)continue;
                int id=ids[e.a],g=v.NewGroup();var c=Palette[id%Palette.Length];float y=.80f-i*.21f;
                var a=new Vector2(.15f,y);var b=new Vector2(.85f,y);
                v.Line(c,g,2.2f,false,a,b);v.Ring(a,.012f,c,g);v.Ring(b,.012f,c,g);
                v.Label(new Vector2(.25f,y+.055f),Clip(TerminalLabel(e.a),18),c,g,.30f);
                v.Label(new Vector2(.75f,y+.055f),Clip(TerminalLabel(e.b),18),c,g,.30f);
                v.Label(new Vector2(.50f,y-.055f),"N"+(id+1)+" · PAIR "+(i+1),White,g,.22f);
                GuidePairV12(v,e.a,e.b,c,g);
                v.Sample(e.a);notes.Add(Clip(TerminalLabel(e.a),20)+" ↔ "+Clip(TerminalLabel(e.b),20));
            }
            return Wrap(v,(liveSnapshot?"LIVE NET PAIRS / ":"EXPLICIT NET PAIRS / ")+(index+1),
                "Exact pairs · shared N labels indicate equivalence, not additional wires.\n"+string.Join(" · ",notes)+"\n"+referenceEvidence,
                "Tap a pair for its exact physical reference.");
        }

        private static Dictionary<SparkTerminal,int> NetIds(List<Trace> edges)
            => BuildNetIdsV12(edges.Select(t=>(t.a,t.b)));

        internal static Dictionary<T,int> BuildNetIdsV12<T>(IEnumerable<(T,T)> pairs)
        {
            var index=new Dictionary<T,int>();var keys=new List<T>();
            var parent=new List<int>();var rank=new List<int>();
            int Add(T key)
            {
                if(index.TryGetValue(key,out int value))return value;
                int i=keys.Count;keys.Add(key);index.Add(key,i);parent.Add(i);rank.Add(0);return i;
            }
            int Root(int i)
            {
                while(parent[i]!=i){parent[i]=parent[parent[i]];i=parent[i];}
                return i;
            }
            foreach(var pair in pairs)
            {
                int x=Root(Add(pair.Item1)),y=Root(Add(pair.Item2));
                if(x==y)continue;
                if(rank[x]<rank[y]){int swap=x;x=y;y=swap;}
                parent[y]=x;if(rank[x]==rank[y])rank[x]++;
            }
            var roots=new Dictionary<int,int>();var result=new Dictionary<T,int>();
            for(int i=0;i<keys.Count;i++)
            {
                int r=Root(i);
                if(!roots.TryGetValue(r,out int id)){id=roots.Count;roots.Add(r,id);}
                result.Add(keys[i],id);
            }
            return result;
        }
        internal static string TestNetIdsV12()
        {
            var map=BuildNetIdsV12(new[]{(0,1),(2,3),(4,5),(3,1),(5,4)});
            if(map.Count!=6||map[0]!=map[3]||map[4]!=map[5]||map[0]==map[4])return "FAIL V12 disjoint/merged nets";
            if(BuildNetIdsV12(Array.Empty<(int,int)>()).Count!=0)return "FAIL V12 empty nets";
            return "PASS V12 explicit net equivalence";
        }
        private static void Symbol(SparkEngineeringVisualV6 v,Node n,Vector2 p,int g,Dictionary<SparkTerminal,Vector2> pins,List<Trace> edges,bool mirror=false)
        {
            var c=White;
            Vector2 P(float x,float y)=>p+new Vector2(mirror?-x:x,y);
            void L(params Vector2[] pts)=>v.Line(c,g,2f,false,pts);
            bool two=!n.inventoryOnly&&n.pins.Count==2&&new[]{"DC","LED","DIODE","R","C","M","SW"}.Contains(n.kind);
            if(two)
            {
                pins[n.pins[0]]=P(-.105f,0);pins[n.pins[1]]=P(.105f,0);
                L(P(-.105f,0),P(-.045f,0));L(P(.045f,0),P(.105f,0));
                switch(n.kind)
                {
                    case "DC": L(P(-.045f,0),P(-.018f,0));L(P(-.018f,-.05f),P(-.018f,.05f));L(P(.018f,-.028f),P(.018f,.028f));L(P(.018f,0),P(.045f,0));v.Label(P(-.06f,.063f),"+",c,g,.05f);v.Label(P(.06f,.063f),"−",c,g,.05f);break;
                    case "R": L(P(-.045f,0),P(-.033f,.027f),P(-.022f,-.027f),P(-.011f,.027f),P(0,-.027f),P(.011f,.027f),P(.022f,-.027f),P(.033f,.027f),P(.045f,0));break;
                    case "C": L(P(-.045f,0),P(-.012f,0));L(P(-.012f,-.04f),P(-.012f,.04f));L(P(.012f,-.04f),P(.012f,.04f));L(P(.012f,0),P(.045f,0));v.Label(P(-.058f,.052f),"+",c,g,.05f);v.Label(P(.058f,.052f),"−",c,g,.05f);break;
                    case "LED": case "DIODE":
                        v.Line(c,g,2f,true,P(-.045f,-.037f),P(-.045f,.037f),P(.035f,0));
                        L(P(.035f,-.04f),P(.035f,.04f));L(P(.035f,0),P(.045f,0));
                        if(n.kind=="LED"){L(P(.005f,.045f),P(.035f,.075f),P(.024f,.075f));L(P(.03f,.045f),P(.06f,.075f),P(.049f,.075f));}
                        break;
                    case "SW": L(P(-.045f,0),n.liveSwitch&&n.liveSwitch.IsClosed?P(.045f,0):P(.035f,.047f));v.Ring(P(-.045f,0),.006f,c,g);v.Ring(P(.045f,0),.006f,c,g);break;
                    case "M": v.Ring(p,.045f,c,g);v.Label(p,"M",c,g,.08f);break;
                }
                v.Label(P(0,.087f),n.liveSwitch?(n.liveSwitch.IsClosed?"SW CLOSED":"SW OPEN"):string.IsNullOrEmpty(n.setting)?n.kind:n.kind+" "+n.setting,c,g,.22f);
                return;
            }
            if(n.kind=="SOCKET"&&n.pins.Count==1)
            {
                pins[n.pins[0]]=P(.105f,0);v.Ring(p,.022f,c,g);
                L(P(.022f,0),P(.105f,0));return;
            }
            v.Box(p,new Vector2(.077f,.083f),c,g,2f);v.Label(p,n.kind,c,g,.15f);
            if(!string.IsNullOrEmpty(n.setting))v.Label(p+new Vector2(0,.105f),n.setting,Amber,g,.26f);
            // Prioritize routed pins; remaining pins are never electrically conflated.
            var chosen=n.pins.OrderByDescending(pin=>edges.Any(e=>e.a==pin||e.b==pin)).Take(8).ToArray();
            int left=(chosen.Length+1)/2,right=chosen.Length-left;
            for(int i=0;i<chosen.Length;i++)
            {
                bool l=i<left;int k=l?i:i-left;int total=l?left:right;
                float y=total<=1?0:.065f-.13f*k/(total-1);
                var pin=P(l?-.105f:.105f,y);pins[chosen[i]]=pin;
                L(P(l?-.077f:.077f,y),pin);v.Ring(pin,.005f,c,g);
                v.Label(P(l?-.045f:.045f,y),Clip(chosen[i].name,8),c,g,.072f);
            }
        }
        private SparkVisualTeachingPlan Measurement(int index)
        {
            var v=new SparkEngineeringVisualV6(layout);
            var group=measurements.Skip(index*4).Take(4).ToArray();var notes=new List<string>();
            for(int i=0;i<group.Length;i++)
            {
                var t=group[i];v.Sample(t.a);float y=.78f-i*.19f;int g=v.NewGroup();var col=Palette[i];
                v.Ring(new Vector2(.12f,y),.025f,col,g);v.Ring(new Vector2(.88f,y),.025f,col,g);
                v.Label(new Vector2(.27f,y),Clip(t.a.name,20),col,g,.28f);
                v.Label(new Vector2(.73f,y),Clip(t.b.name,20),col,g,.28f);
                v.Label(new Vector2(.5f,y),"PAIR",Amber,g,.10f);
                v.Terminal(t.a.transform,col,g);v.Terminal(t.b.transform,col,g);
                notes.Add(Clip(t.a.name,25)+" / "+Clip(t.b.name,25));
            }
            return Wrap(v,"OBJECTIVE TERMINAL RELATIONSHIPS","These are objective pairs, not wire instructions.\n"+string.Join("\n",notes),
                "Use native measurement/verification controls. No wire path inferred.");
        }

        private List<Vector3> Geometry(LineRenderer line)
        {
            var result=new List<Vector3>();
            if(!line||!Own(line.transform)||line.positionCount<2||line.positionCount>4096)return result;
            int n=Mathf.Min(48,line.positionCount);
            for(int i=0;i<n;i++)
            {
                var p=line.GetPosition(i*(line.positionCount-1)/(n-1));
                var q=line.useWorldSpace?p:line.transform.TransformPoint(p);
                if(!SparkEngineeringVisualV6.Finite(q)){result.Clear();return result;}result.Add(q);
            }
            if(result.All(p=>(p-result[0]).sqrMagnitude<.000000001f))result.Clear();
            return result;
        }
        private SparkBoardProjectionV7 Projection()
        {
            // Explicit native substrate first, never a tray, table or room renderer.
            var samples=new List<Vector3>();
            Transform surface=nativeSubstrate;
            string exact=null;
            switch(layout.LevelDefinition.LevelNumber)
            {
                case 94:exact="L94_FR4BoardSubstrate";break;
                case 95:exact="L95_FR4PrecisionBoardCore";break;
                case 96:exact="L96_SMX4_PCB_140x95mm_Empty";break;
                case 97:exact="00_L97_VGR5_Empty_PCB_160x110mm";break;
            }
            if(exact!=null)
            {
                var matched=layout.GetComponentsInChildren<Transform>(true).Where(t=>t.name==exact).Take(2).ToArray();
                if(matched.Length==1)surface=matched[0];
            }
            if(Own(surface))
            {
                foreach(var renderer in surface.GetComponentsInChildren<Renderer>(true).Take(64))
                    if(renderer&&!(renderer is LineRenderer))SparkBoardProjectionV7.AddBounds(samples,renderer.bounds);
                var frame=SparkBoardProjectionV7.Fit(samples,true);
                if(frame!=null)return frame;
            }
            // PCB fallback uses native pad endpoints only; loose parts and trace outliers cannot flatten it.
            samples.Clear();
            foreach(var t in traces.Take(1200))
            {
                if(t.a&&Own(t.a.transform))samples.Add(t.a.transform.position);
                if(t.b&&Own(t.b.transform))samples.Add(t.b.transform.position);
            }
            if(samples.Count<3)
                foreach(var site in sites.Take(420))if(Own(site.target))samples.Add(site.target.position);
            return SparkBoardProjectionV7.Fit(samples,false);
        }
        private static bool Visible(Vector2 p)=>SparkBoardProjectionV7.Visible(p);
        private SparkVisualTeachingPlan Board(int page)
        {
            var v=new SparkEngineeringVisualV6(layout);
            var frame=Projection();
            bool motherboard=layout.LevelDefinition.LevelNumber>=128;
            if(frame==null)return null; // preserve existing objective fallback; never fabricate board extents
            Func<Vector3,Vector2> project=frame.Project;
            v.physicalAspect=frame.Aspect;
            var outline=frame.Outline;
            v.Box(outline.center,outline.size*.5f,new Color(.27f,.65f,.67f,.85f),0,2f);
            // Quiet engineering grid, not physical traces.
            for(int i=1;i<8;i++)
            {
                float q=.10f+i*.10f;
                var grid=new Color(.12f,.27f,.32f,.38f);
                v.Line(grid,0,1f,false,new Vector2(q,.10f),new Vector2(q,.90f));
                v.Line(grid,0,1f,false,new Vector2(.10f,q),new Vector2(.90f,q));
            }
            // Sample only real pads and landmarks. Off-board mobile inventory is omitted, never clamped.
            int padStride=Mathf.Max(1,(traces.Count+71)/72);
            for(int i=0;i<traces.Count;i+=padStride)
            {
                var t=traces[i];
                foreach(var pin in new[]{t.a,t.b})if(pin&&Own(pin.transform))
                {var p=project(pin.transform.position);if(Visible(p))v.Box(p,new Vector2(.005f,.005f),Faint,0,1.1f);}
            }
            foreach(var site in sites.Take(100))
            {
                if(!Own(site.target))continue;
                var p=project(site.target.position);
                if(Visible(p))v.Box(p,new Vector2(.006f,.006f),Faint,0,1.1f);
            }
            // A bounded overview of actual authored paths, not a claim of installed copper.
            int contextStride=Mathf.Max(1,(traces.Count+23)/24);
            for(int i=0;i<traces.Count && (page==0 || page>BoardRoutePages || (page-1)%3==0);i+=contextStride)
            {
                var t=traces[i];
                foreach(var line in new[]{t.front,t.back})
                {
                    var path=Geometry(line);
                    if(path.Count<2)continue;
                    int n=Mathf.Min(12,path.Count);var points=new Vector2[n];
                    for(int j=0;j<n;j++)points[j]=project(path[j*(path.Count-1)/(n-1)]);
                    if(points.All(Visible))v.Line(new Color(.19f,.40f,.43f,.52f),0,1f,false,points);
                }
            }
            var notes=new List<string>();
            if(page==0 || page>BoardRoutePages)
            {
                int start=page==0?0:(page-BoardRoutePages-1)*SitePage;
                var group=sites.Skip(start).Take(SitePage).ToArray();
                for(int i=0;i<group.Length;i++)
                {
                    var site=group[i];if(!Own(site.target)){notes.Add((start+i+1)+". "+Clip(site.name,26)+" · LANDMARK UNAVAILABLE");continue;}
                    var p=project(site.target.position);if(!Visible(p)){notes.Add((start+i+1)+". "+Clip(site.name,26)+" · off map");continue;}
                    int g=v.NewGroup();var color=Palette[i%Palette.Length];
                    // On the motherboard, render actual compact renderer footprint when available;
                    // large assemblies/tray objects stay point landmarks.
                    Vector2 half=new Vector2(.018f,.018f);
                    var rr=site.target.GetComponent<Renderer>();
                    if(!rr)
                    {
                        var candidates=site.target.GetComponentsInChildren<Renderer>(false)
                            .Where(r=>r&&r.enabled&&!(r is LineRenderer)).Take(17).ToArray();
                        if(candidates.Length==1)rr=candidates[0]; // no guessing among several meshes
                    }
                    if(rr&&rr.enabled&&Own(rr.transform)&&!(rr is LineRenderer))
                    {
                        var points=new List<Vector3>();SparkBoardProjectionV7.AddBounds(points,rr.bounds);
                        var pp=points.Select(project).ToArray();
                        if(pp.Length>0&&pp.All(Visible))
                        {
                            var lo=pp.Aggregate(Vector2.Min);var hi=pp.Aggregate(Vector2.Max);
                            var size=hi-lo;
                            if(size.x<.38f&&size.y<.38f&&size.x>.015f&&size.y>.015f){p=(lo+hi)*.5f;half=size*.5f;}
                        }
                    }
                    v.Box(p,half,color,g,2.3f);
                    var call=new Vector2(i%2==0?.15f:.85f,.84f-(i/2)*.28f);
                    // Keep leader geometry within the projected map; avoid duplicate zero-length segments.
                    var elbow=new Vector2(call.x,p.y);
                    if((elbow-p).sqrMagnitude>.000001f)v.Line(color,g,1f,false,p,elbow);
                    if((call-elbow).sqrMagnitude>.000001f)v.Line(color,g,1f,false,elbow,call);
                    v.Label(call,(start+i+1).ToString(),color,g,.07f);
                    v.Highlight(site.target,color,g);notes.Add((start+i+1)+". "+Clip(site.name,30)+" · "+site.category);
                }
                if(group.Length==0&&traces.Count>0)DrawTrace(v,traces[0],project,Cyan,v.NewGroup(),notes,1);
                string caption=motherboard?"MOTHERBOARD • SERVICE MAP":"PCB • FOOTPRINT MAP";
                return Wrap(v,caption,(page==0?"OVERVIEW • "+sites.Count+" sites / "+traces.Count+" routes\n":"SELECTED LANDMARKS\n")+string.Join("\n",notes),
                    frame.substrate?"Native substrate extent • numbered references":"Native anchor extent • not mechanical board outline");
            }
            int batchIndex=(page-1)/3, mode=(page-1)%3;
            var batch=traces.Skip(batchIndex*RoutePage).Take(RoutePage).ToArray();
            for(int i=0;i<batch.Length;i++)DrawTrace(v,batch[i],project,Palette[i%Palette.Length],v.NewGroup(),notes,batchIndex*RoutePage+i+1,mode);
            string layerName=mode==0?"COMBINED":mode==1?"FIRST PATH":"SECOND PATH";
            return Wrap(v,"PCB • "+layerName,string.Join("\n",notes),
                "Authored paths only • rings: native pads / vias • use page controls to change view");
        }
        private void DrawTrace(SparkEngineeringVisualV6 v,Trace t,Func<Vector3,Vector2> project,Color color,int g,List<string> notes,int index,int mode=0)
        {
            if(!t.a||!t.b||!Own(t.a.transform)||!Own(t.b.transform))
            {notes.Add(index+". "+Clip(t.name,24)+" · ENDPOINT UNAVAILABLE");return;}
            v.Sample(t.a);v.Sample(t.b);var a=project(t.a.transform.position);var b=project(t.b.transform.position);
            bool has=false;int layer=0;bool first=false,second=false;
            foreach(var line in new[]{t.front,t.back})
            {
                int slot=layer++;
                if(mode!=0 && slot!=mode-1)continue;
                if(!line||!Own(line.transform))continue;
                var path=Geometry(line);if(path.Count<2)continue;
                var points=path.Select(project).ToArray();
                if(!points.All(Visible))continue;
                has=true;if(slot==0)first=true;else second=true;
                if(slot==0)v.Line(color,g,2.4f,false,points);
                else
                    for(int j=1;j<points.Length;j++)
                    {
                        var from=points[j-1];var to=points[j];
                        int dashes=Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(from,to)/.022f),1,2);
                        for(int k=0;k<dashes;k++)
                            v.Line(color,g,2f,false,Vector2.Lerp(from,to,k/(float)dashes),Vector2.Lerp(from,to,(k+.55f)/dashes));
                    }
                v.Trace(line,color,g);
            }
            if(Visible(a)){v.Ring(a,.012f,color,g);v.Terminal(t.a.transform,color,g);}
            if(Visible(b)){v.Ring(b,.012f,color,g);v.Terminal(t.b.transform,color,g);}
            if(t.viaA&&Own(t.viaA.transform)&&Visible(project(t.viaA.transform.position))){v.Ring(project(t.viaA.transform.position),.014f,Amber,g);v.Terminal(t.viaA.transform,Amber,g);}
            if(t.viaB&&Own(t.viaB.transform)&&Visible(project(t.viaB.transform.position))){v.Ring(project(t.viaB.transform.position),.014f,Amber,g);v.Terminal(t.viaB.transform,Amber,g);}
            notes.Add(index+". "+Clip(t.name,24)+" · "+Clip(t.a.name,12)+" → "+Clip(t.b.name,12)+(has?(mode==0?" · P1 "+(first?"YES":"—")+" / P2 "+(second?"YES":"—"):""):" · NO PATH IN VIEW")+" · "+(t.viaA&&Own(t.viaA.transform)?1:0)+"/"+(t.viaB&&Own(t.viaB.transform)?1:0)+" via slots");
        }
    }
}
