using System;
using System.Collections.Generic;
using System.Linq;
using ProjectSpark.Circuit;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.Shelf;
using UnityEngine;

namespace ProjectSpark.UI.VisualTeaching
{
    // Immutable-after-capture teaching graph. No native registration, placement, solver or wire mutation.
    // A port identity, physical footprint, live terminal and expected net are separate concepts.
    internal sealed class SparkNativeBindingTopology
    {
        private sealed class Node
        {
            internal string name, state;
            internal Transform anchor;
            internal SparkShelfSlot slot;
            internal readonly List<Port> ports=new List<Port>();
        }
        private sealed class Port
        {
            internal int index;
            internal string id, role;
            internal Node owner;
            internal SparkTerminal live, stageReference;
            internal bool conflict, smartClaim, fixedIdentity, bindingConflict;
        }
        private sealed class Edge
        {
            internal Port a,b;
        }
        private sealed class Card
        {
            internal Node owner;
            internal Port[] ports;
        }
        private readonly SparkLevelLayout layout;
        private readonly List<Node> nodes=new List<Node>();
        private readonly Dictionary<string,Port> aliases=new Dictionary<string,Port>(StringComparer.Ordinal);
        private readonly Dictionary<SparkTerminal,Port> livePorts=new Dictionary<SparkTerminal,Port>();
        private readonly HashSet<SparkTerminal> ambiguousLive=new HashSet<SparkTerminal>();
        private readonly Dictionary<SparkShelfSlot,Node> slotNodes=new Dictionary<SparkShelfSlot,Node>();
        private readonly Dictionary<Transform,Node> ownerNodes=new Dictionary<Transform,Node>();
        private readonly List<Edge> expected=new List<Edge>(),actual=new List<Edge>();
        private readonly HashSet<(int,int)> expectedKeys=new HashSet<(int,int)>(),actualKeys=new HashSet<(int,int)>();
        private readonly List<Card[]> referencePages=new List<Card[]>(), livePages=new List<Card[]>();
        private Dictionary<Port,int> expectedNets,actualNets;
        private int nextPortIndex,omitted,conflicts,objectivePairs,coalescedAliases;
        private bool actualReady;
        private static readonly Color Cyan=new Color(.15f,.86f,1f),Amber=new Color(1f,.73f,.24f),
            White=new Color(.87f,.95f,1f),Dim=new Color(.37f,.54f,.64f),Green=new Color(.34f,.95f,.63f);
        private SparkNativeBindingTopology(SparkLevelLayout l){layout=l;}
        private bool Own(Transform t)=>t&&layout&&(t==layout.transform||t.IsChildOf(layout.transform));
        // Mirrors the actual SparkTerminal.SharesElectricalOwnerWith socket-holder
        // exception. A disabled, unconfigured resistor is a holder for independent
        // native sockets, not a resistor or an internal conductive net.
        internal static bool IsIsolatedSocket(SparkTerminal pin)=>pin&&
            pin.Owner is SparkResistor holder&&!holder.ElectricalEnabled&&
            !holder.TerminalA&&!holder.TerminalB&&holder.InteractionsEnabled&&
            holder.OperationalState!=SparkOperationalState.Disabled;
        private bool PortAvailable(SparkTerminal pin)=>pin&&pin.isActiveAndEnabled&&pin.IsOwnerActive&&
            (pin.IsElectricalEnabled||(layout.LevelDefinition.LevelNumber!=1&&IsIsolatedSocket(pin)));

        private static string Clip(string s,int length)=>SparkLevelDrawingAsset.Clip(s,length);
        private Node NewNode(string name,string state,Transform anchor=null,SparkShelfSlot slot=null)
        {
            var n=new Node{name=name,state=state,anchor=anchor,slot=slot};nodes.Add(n);return n;
        }
        private Port AddPort(string id,Node node,SparkTerminal live,string role,bool conflict=false,bool smartClaim=false,bool fixedIdentity=false)
        {
            var p=new Port{index=nextPortIndex++,id=id,owner=node,live=live,role=role,conflict=conflict,bindingConflict=conflict,smartClaim=smartClaim,fixedIdentity=fixedIdentity};
            aliases.Add(id,p);node.ports.Add(p);
            if(live)
            {
                if(ambiguousLive.Contains(live))p.conflict=true;
                else if(livePorts.TryGetValue(live,out var other))
                {
                    other.conflict=true;p.conflict=true;livePorts.Remove(live);ambiguousLive.Add(live);
                }
                else livePorts.Add(live,p);
            }
            if(p.conflict)conflicts++;
            return p;
        }
        // Reconcile a legacy fixed name with exactly one installed smart-slot name
        // for the SAME physical pin. Never resolve by name, proximity, or type alone.
        private static Port CanonicalAlias(Port[] ports)
        {
            if(ports.Length<2||ports.Any(p=>p.bindingConflict))return null;
            var smart=ports.Where(p=>p.smartClaim).Take(2).ToArray();
            if(smart.Length!=1||ports.Any(p=>p!=smart[0]&&(!p.fixedIdentity||p.smartClaim)))return null;
            return smart[0];
        }
        private void ReconcilePhysicalAliases()
        {
            foreach(var group in aliases.Values.Where(p=>p.live).GroupBy(p=>p.live).ToArray())
            {
                var ports=group.ToArray();
                if(ports.Length<2)continue;
                var canonical=CanonicalAlias(ports);
                if(canonical==null)continue;
                // The native resolver supplied this identical Unity object for every
                // alias. A different pin, invalid slot or actual duplicate ID is
                // never reassigned. Change teaching graph identity only.
                canonical.conflict=false;
                livePorts[group.Key]=canonical;ambiguousLive.Remove(group.Key);
                foreach(var p in ports)
                {
                    if(p==canonical)continue;
                    aliases[p.id]=canonical;
                    p.owner.ports.Remove(p);
                    coalescedAliases++;
                    if(p.owner.ports.Count==0&&!p.owner.slot)
                    {
                        nodes.Remove(p.owner);
                        foreach(var key in ownerNodes.Where(x=>x.Value==p.owner).Select(x=>x.Key).ToArray())
                            ownerNodes.Remove(key);
                    }
                }
            }
            conflicts=aliases.Values.Distinct().Count(p=>p.conflict);
        }
        private static string Kind(SparkElectricalComponent c)
        {
            if(c is SparkResistor)return "RESISTOR";
            if(c is SparkLED)return "LED";
            if(c is SparkDiode)return "DIODE";
            if(c is SparkCapacitor)return "CAPACITOR";
            if(c is SparkSwitch)return "SWITCH";
            if(c is SparkBattery||c is SparkPowerSupply)return "SOURCE";
            if(c is SparkMotor)return "MOTOR";
            return c?c.GetType().Name:"DEVICE";
        }
        private static bool CategoryMatches(SparkShelfCategory category,SparkElectricalComponent c)
        {
            switch(category)
            {
                case SparkShelfCategory.Resistor:return c is SparkResistor;
                case SparkShelfCategory.LED:return c is SparkLED;
                case SparkShelfCategory.Diode:return c is SparkDiode && !(c is SparkLED);
                case SparkShelfCategory.Capacitor:return c is SparkCapacitor;
                case SparkShelfCategory.Switch:return c is SparkSwitch;
                case SparkShelfCategory.PowerSource:return c is SparkPowerSupply||c is SparkBattery;
                case SparkShelfCategory.Motor:return c is SparkMotor;
                default:return false;
            }
        }
        private static bool SameAuthoredPose(SparkShelfSlot slot,SparkElectricalComponent c)
        {
            // Strict co-located sibling fixture, never a nearest-object search or a live alias registration.
            return slot&&slot.Anchor&&c&&!c.gameObject.activeInHierarchy&&
                slot.Anchor.parent==c.transform.parent &&
                (slot.Anchor.position-c.transform.position).sqrMagnitude<=.00000001f &&
                Quaternion.Angle(slot.Anchor.rotation,c.transform.rotation)<.01f &&
                CategoryMatches(slot.Category,c);
        }
        internal static SparkNativeBindingTopology Capture(SparkLevelLayout layout,SparkLevelSceneBindings bindings,
            List<SparkShelfSlot> slots,SparkCircuitSystem circuit,SparkNativeDrawCatalog.Record record)
        {
            var g=new SparkNativeBindingTopology(layout);
            var components=layout.GetComponentsInChildren<SparkElectricalComponent>(true);
            var ids=new List<string>();bindings.CopyDeclaredTerminalIds(ids);
            var claims=new Dictionary<string,List<SparkShelfSlot>>(StringComparer.Ordinal);
            var poseClaims=new Dictionary<SparkElectricalComponent,List<SparkShelfSlot>>();
            // Every active-layout workstation remains visible, including disabled/unconfigured footprints.
            foreach(var slot in slots)
            {
                if(!slot||!g.Own(slot.transform)||slot.Kind!=SparkShelfSlotKind.Workstation)continue;
                var installed=slot.InstalledItem;
                string state=installed?"INSTALLED":slot.Occupant?"RESERVED / MOVING":"EMPTY";
                var node=g.NewNode(slot.SlotId,slot.Category+" / "+state,slot.Anchor,slot);
                g.slotNodes.Add(slot,node);
                if(slot.HasValidSmartBindingIds && bindings.IsComponentIdDeclared(slot.RuntimeComponentId) &&
                    bindings.IsTerminalIdDeclared(slot.RuntimeTerminalAId)&&bindings.IsTerminalIdDeclared(slot.RuntimeTerminalBId))
                {
                    Claim(slot.RuntimeTerminalAId,slot);Claim(slot.RuntimeTerminalBId,slot);
                }
                else
                {
                    var legacy=(record?.slotBindings??Array.Empty<SparkNativeDrawCatalog.SlotBinding>())
                        .Where(r=>r!=null&&r.slotId==slot.SlotId).Take(2).ToArray();
                    if(legacy.Length==1 && slots.Count(s=>s&&s.SlotId==slot.SlotId)==1 &&
                        legacy[0].inputId!=legacy[0].outputId &&
                        bindings.IsComponentIdDeclared(legacy[0].componentId) &&
                        bindings.IsTerminalIdDeclared(legacy[0].inputId)&&bindings.IsTerminalIdDeclared(legacy[0].outputId))
                    {
                        Claim(legacy[0].inputId,slot);Claim(legacy[0].outputId,slot);
                        node.state+=" / AUTHORED BRIDGE";
                    }
                    else if(legacy.Length==0 && record!=null && record.slotId==slot.SlotId &&
                        slots.Count(s=>s&&s.SlotId==slot.SlotId)==1 && record.inputId!=record.outputId &&
                        bindings.IsTerminalIdDeclared(record.inputId)&&bindings.IsTerminalIdDeclared(record.outputId))
                    {
                        Claim(record.inputId,slot);Claim(record.outputId,slot);
                        node.state+=" / REVIEWED REPLACEMENT";
                    }
                    var candidates=components.Where(c=>SameAuthoredPose(slot,c)).Take(2).ToArray();
                    if(candidates.Length==1)
                    {
                        if(!poseClaims.TryGetValue(candidates[0],out var owners))
                            poseClaims.Add(candidates[0],owners=new List<SparkShelfSlot>());
                        owners.Add(slot);
                    }
                }
            }
            // Fixture pose may group inactive fixed references visually, never authorize a wire.
            var fixedFootprints=new Dictionary<Transform,Node>();
            foreach(var match in poseClaims)
                if(match.Value.Count==1 &&
                    poseClaims.Count(x=>x.Value.Contains(match.Value[0]))==1)
                    fixedFootprints.Add(match.Key.transform,g.slotNodes[match.Value[0]]);
            foreach(string id in ids)
            {
                var resolution=bindings.ResolveLiveTerminal(layout,id,out var resolved);
                var raw=bindings.TryGetAuthoredTerminalForTeaching(id,out var authored)?authored:null;
                bool conflict=resolution==SparkLevelSceneBindings.TerminalResolution.DUPLICATE_TERMINAL_ID||
                    resolution==SparkLevelSceneBindings.TerminalResolution.STALE_REGISTRATION||
                    resolution==SparkLevelSceneBindings.TerminalResolution.WRONG_ACTIVE_LAYOUT;
                Node node=null;
                if(claims.TryGetValue(id,out var owners))
                {
                    if(owners.Count==1)
                    {
                        node=g.slotNodes[owners[0]];
                        // A declared runtime alias must resolve to the physically installed item's terminal.
                        var item=owners[0].InstalledItem;
                        if(resolved && (!item || !resolved.Owner ||
                            !resolved.transform.IsChildOf(item.transform) ||
                            !(resolved.Owner.transform==item.transform||resolved.Owner.transform.IsChildOf(item.transform))))
                        {conflict=true;resolved=null;}
                    }
                    else conflict=true;
                }
                if(conflict)resolved=null;
                if(resolved && !g.PortAvailable(resolved))resolved=null;
                if(node==null && raw && raw.Owner && g.Own(raw.Owner.transform) && (!resolved || resolved.Owner==raw.Owner))
                {
                    var t=raw.Owner.transform;
                    if(!fixedFootprints.TryGetValue(t,out node))node=g.OwnerNode(raw);
                    else if(!node.state.Contains("AUTHORED FIXTURE"))node.state+=" / INACTIVE AUTHORED FIXTURE";
                }
                if(node==null && resolved && resolved.Owner && g.Own(resolved.transform) && g.Own(resolved.Owner.transform))node=g.OwnerNode(resolved);
                if(node==null)
                {
                    // No ownership evidence for an externally resolved terminal: never draw it as a live port.
                    resolved=null;
                    node=g.NewNode(id,"UNMAPPED / "+resolution);
                }
                string role=resolved?(IsIsolatedSocket(resolved)?"NATIVE SOCKET":"LIVE "+resolved.Polarity):conflict?"CONFLICT":
                    node.slot?"FOOTPRINT / NOT LIVE":resolution.ToString();
                bool smartClaim=resolved&&!conflict&&node.slot&&node.slot.HasValidSmartBindingIds&&
                    claims.TryGetValue(id,out var exact)&&exact.Count==1&&exact[0]==node.slot&&
                    (node.slot.RuntimeTerminalAId==id||node.slot.RuntimeTerminalBId==id)&&
                    resolved.Owner is SparkElectricalComponent part&&CategoryMatches(node.slot.Category,part);
                bool fixedIdentity=resolved&&!conflict&&raw==resolved&&!claims.ContainsKey(id)&&!node.slot;
                g.AddPort(id,node,resolved,role,conflict,smartClaim,fixedIdentity);
                if(layout.LevelDefinition.LevelNumber!=1&&!conflict&&!node.slot&&!resolved&&
                    bindings.TryGetFixedStageReference(layout,id,out var stagePin)&&!stagePin.IsElectricalEnabled)
                {
                    var port=g.aliases[id];
                    port.stageReference=stagePin;port.role="AUTHORED DISABLED / "+port.role;
                }
            }
            g.ReconcilePhysicalAliases();
            foreach(var entry in g.slotNodes)
            {
                var item=entry.Key.InstalledItem;
                if(!item)continue;
                foreach(var pin in item.GetComponentsInChildren<SparkTerminal>(false))
                {
                    if(!pin||!pin.Owner||!pin.IsOwnerActive||!pin.IsElectricalEnabled||
                        !(pin.Owner.transform==item.transform||pin.Owner.transform.IsChildOf(item.transform))||
                        g.livePorts.ContainsKey(pin)||g.ambiguousLive.Contains(pin))continue;
                    string id="LIVE#"+pin.GetInstanceID();
                    if(g.aliases.ContainsKey(id))continue;
                    g.AddPort(id,entry.Value,pin,"INSTALLED / UNALIASED "+pin.Polarity);
                }
            }
            // Ports that do not have declared aliases are visible from the authoritative live owner,
            // but cannot be used to fabricate expected alias edges.
            foreach(var pin in layout.GetComponentsInChildren<SparkTerminal>(false))
            {
                if(!pin||!pin.Owner||!g.Own(pin.Owner.transform)||!g.PortAvailable(pin)||
                    g.livePorts.ContainsKey(pin)||g.ambiguousLive.Contains(pin))continue;
                string id="LIVE#"+pin.GetInstanceID();
                if(g.aliases.ContainsKey(id))continue;
                g.AddPort(id,g.OwnerNode(pin),pin,"UNALIASED LIVE "+pin.Polarity);
            }
            foreach(var slot in g.slotNodes)
                if(slot.Value.ports.Count==0)slot.Value.state+=" / ENDPOINT IDS UNDEFINED";
            // Read objective terminals as constraints/measurement ports, not wires.
            foreach(var source in layout.LevelDefinition.PowerSources??Array.Empty<SparkLevelDefinition.PowerSourceDefinition>())
                if(source!=null){g.Mark(source.PositiveTerminalId,"SOURCE +");g.Mark(source.NegativeTerminalId,"SOURCE -");}
            foreach(var t in layout.LevelDefinition.Targets??Array.Empty<SparkLevelTarget>())
            {
                if(t==null||!t.HasRequiredConnectionPair)continue;
                g.objectivePairs++;
                g.Mark(t.RequiredPositiveTerminalId,"OBJECTIVE +");g.Mark(t.RequiredNegativeTerminalId,"OBJECTIVE -");
            }
            if(circuit && !circuit.IsTopologyDirty)
            {
                g.actualReady=true;
                var connections=new List<SparkCircuitConnection>();circuit.CopyConnections(connections);
                foreach(var edge in connections)
                    if(edge.Kind==SparkConnectionKind.Wire)
                    {
                        if(!g.TryLive(edge.A,out var a)||!g.TryLive(edge.B,out var b)){g.omitted++;continue;}
                        g.AddEdge(a,b,g.actual,g.actualKeys);
                    }
            }
            return g;

            void Claim(string id,SparkShelfSlot slot)
            {
                if(!claims.TryGetValue(id,out var list))claims.Add(id,list=new List<SparkShelfSlot>());
                list.Add(slot);
            }
        }
        private Node OwnerNode(SparkTerminal pin)
        {
            var owner=pin.Owner;
            // Each isolated socket has its own physical node even when the holder
            // transform is shared. Never short many sockets through a fake component.
            var t=layout.LevelDefinition.LevelNumber!=1&&IsIsolatedSocket(pin)?pin.transform:owner.transform;
            if(ownerNodes.TryGetValue(t,out var n))return n;
            if(t==pin.transform&&IsIsolatedSocket(pin))
            {
                n=NewNode(pin.name,"NATIVE ISOLATED SOCKET",t);ownerNodes.Add(t,n);return n;
            }
            var electrical=owner as SparkElectricalComponent;
            string name=string.IsNullOrWhiteSpace(owner.DisplayName)?owner.name:owner.DisplayName;
            string state=Kind(electrical)+(owner.gameObject.activeInHierarchy?" / PRESENT":" / INACTIVE");
            if(electrical is SparkResistor r)state+=" / "+r.ResistanceOhms.ToString("0.###")+" Ω";
            n=NewNode(name,state,t);ownerNodes.Add(t,n);return n;
        }
        private void Mark(string id,string role)
        {
            if(!string.IsNullOrWhiteSpace(id)&&aliases.TryGetValue(id,out var port))port.role=role+" / "+port.role;
        }
        private bool TryLive(SparkTerminal t,out Port port)
        {
            port=null;return t&&livePorts.TryGetValue(t,out port)&&!port.conflict;
        }
        private void AddEdge(Port a,Port b,List<Edge> edges,HashSet<(int,int)> keys)
        {
            if(a==null||b==null||a==b||a.owner==b.owner||a.conflict||b.conflict){omitted++;return;}
            var key=a.index<b.index?(a.index,b.index):(b.index,a.index);
            if(keys.Add(key))edges.Add(new Edge{a=a,b=b});
        }
        internal void AddExpected(SparkTerminal a,SparkTerminal b)
        {
            if(TryLive(a,out var pa)&&TryLive(b,out var pb))AddEdge(pa,pb,expected,expectedKeys);
            else omitted++;
        }
        internal void AddExpected(string a,string b)
        {
            if(a!=null&&b!=null&&aliases.TryGetValue(a,out var pa)&&aliases.TryGetValue(b,out var pb))
                AddEdge(pa,pb,expected,expectedKeys);
            else omitted++;
        }
        internal SparkShelfSlot FindSlot(string alias)=>
            alias!=null&&aliases.TryGetValue(alias,out var p)&&!p.conflict?p.owner.slot:null;
        internal string Describe(SparkShelfSlot slot)
        {
            if(!slot||!slotNodes.TryGetValue(slot,out var n))return "Slot unavailable.";
            return n.state+". "+(n.ports.Count==0?"No declared endpoint mapping.":string.Join(", ",n.ports.Select(p=>p.id)));
        }
        internal int AuditConflicts=>conflicts;
        internal int AuditMergedAliases=>coalescedAliases;
        internal string Summary=>"Binding graph: "+nodes.Count+" devices/footprints, "+aliases.Values.Distinct().Count()+" ports, "+
            expected.Count+" reference links; "+(actualReady?actual.Count+" live wires":"live registry pending")+
            "; "+objectivePairs+" objective pairs (not wires); "+conflicts+" binding conflicts, "+omitted+" omitted links."+
            (coalescedAliases>0?" "+coalescedAliases+" equivalent fixed/slot aliases consolidated.":"")+
            (actualReady&&expectedKeys.Count>0?" Exact pair matches "+expectedKeys.Count(k=>actualKeys.Contains(k))+
                "/"+expectedKeys.Count+"; other live pairs are not classified as faults.":"");
        internal int PageCount(bool live)=>live?livePages.Count:referencePages.Count;
        internal void Seal()
        {
            expectedNets=NetLabels(expected);actualNets=NetLabels(actual);
            Pages(expected,referencePages);Pages(actual,livePages);
        }
        private static Dictionary<Port,int> NetLabels(List<Edge> edges)
        {
            var parent=new Dictionary<Port,Port>();
            Port Root(Port p)
            {
                if(!parent.TryGetValue(p,out var next)){parent.Add(p,p);return p;}
                while(next!=parent[next])next=parent[next];
                return next;
            }
            foreach(var e in edges){var a=Root(e.a);var b=Root(e.b);if(a!=b)parent[b]=a;}
            var labels=new Dictionary<Port,int>();var roots=new Dictionary<Port,int>();
            foreach(var p in parent.Keys.ToArray())
            {
                var root=Root(p);if(!roots.TryGetValue(root,out int id))roots.Add(root,id=roots.Count+1);labels.Add(p,id);
            }
            return labels;
        }
        private void Pages(List<Edge> edges,List<Card[]> pages)
        {
            // Traverse real graph adjacency, so small connected circuits share a page.
            var neighbors=nodes.ToDictionary(n=>n,n=>new List<Node>());
            foreach(var edge in edges)
            {neighbors[edge.a.owner].Add(edge.b.owner);neighbors[edge.b.owner].Add(edge.a.owner);}
            var visited=new HashSet<Node>();var cards=new List<Card>();var queue=new Queue<Node>();
            foreach(var seed in nodes.OrderByDescending(n=>neighbors[n].Count>0).ThenBy(n=>n.name,StringComparer.Ordinal))
            {
                if(!visited.Add(seed))continue;
                queue.Enqueue(seed);
                while(queue.Count>0)
                {
                    var n=queue.Dequeue();
                    if(n.ports.Count==0)cards.Add(new Card{owner=n,ports=Array.Empty<Port>()});
                    else for(int i=0;i<n.ports.Count;i+=4)cards.Add(new Card{owner=n,ports=n.ports.Skip(i).Take(4).ToArray()});
                    foreach(var neighbor in neighbors[n])if(visited.Add(neighbor))queue.Enqueue(neighbor);
                }
            }
            for(int i=0;i<cards.Count;i+=4)pages.Add(cards.Skip(i).Take(4).ToArray());
        }
        // Semantic circuit families compile into one arbitrary-port graph. This is
        // a teaching proposal, never an expected/native solution or solver write.
        private sealed class RoleDevice
        {
            internal string label, kind;
            internal string[] ids;
        }
        private sealed class RoleContract
        {
            internal string family, hint;
            internal readonly List<RoleDevice> devices=new List<RoleDevice>();
            internal readonly List<(string a,string b)> links=new List<(string,string)>();
            internal void Device(string label,string kind,params string[] ports)
                =>devices.Add(new RoleDevice{label=label,kind=kind,ids=ports});
            internal void Net(params string[] ports)
            {for(int i=1;i<ports.Length;i++)links.Add((ports[0],ports[i]));}
        }
        private static bool Has(string text,string value)=>text.IndexOf(value,StringComparison.OrdinalIgnoreCase)>=0;
        private static RoleContract Contract(SparkLevelDefinition definition)
        {
            if(!definition)return null;
            var c=Contract(definition.DisplayName+" "+definition.Description);
            if(c==null)return null;
            if(c.devices.Any(d=>d.kind=="SOURCE"))
            {
                var sources=definition.PowerSources;
                if(sources==null||sources.Length!=1||sources[0]==null)return null;
                var source=sources[0];
                string Map(string id)=>id=="Battery_positive"?source.PositiveTerminalId:
                    id=="Battery_negative"?source.NegativeTerminalId:id;
                foreach(var d in c.devices)d.ids=d.ids.Select(Map).ToArray();
                for(int i=0;i<c.links.Count;i++)c.links[i]=(Map(c.links[i].a),Map(c.links[i].b));
            }
            return ValidateContract(c)?c:null;
        }
        private static RoleContract Contract(string intent)
        {
            var c=new RoleContract();
            void Supply(){c.Device("SUPPLY","SOURCE","Battery_positive","Battery_negative");}
            void Main(){c.Device("MAIN","SWITCH","SwitchInput","SwitchOutput");}
            void Led(){c.Device("LED","LED","LED_Anode","LED_Cathode");}
            void R(string role,string label)=>c.Device(label,"RESISTOR",role+"_Input",role+"_Output");
            void D(string role,string label)=>c.Device(label,"DIODE",role+"_Anode",role+"_Cathode");
            void C(string role,string label)=>c.Device(label,"CAPACITOR",role+"_Positive",role+"_Negative");
            if(Has(intent,"three-diode automatic capacitor backup")&&Has(intent,"no SPDT is used"))
            {
                c.family="Automatic diode-OR storage";c.hint="Charge, isolate, sustain, restore and recharge using native controls.";
                Supply();Main();D("D_MAIN","MAIN D");D("D_CHARGE","CHARGE D");R("R_CHARGE","CHARGE R");
                C("C_STORE","STORAGE");D("D_BACKUP","BACKUP D");R("R_LED","LOAD R");Led();
                c.Net("Battery_positive","SwitchInput");c.Net("SwitchOutput","D_MAIN_Anode","D_CHARGE_Anode");
                c.Net("D_CHARGE_Cathode","R_CHARGE_Input");c.Net("R_CHARGE_Output","C_STORE_Positive","D_BACKUP_Anode");
                c.Net("R_LED_Input","D_MAIN_Cathode","D_BACKUP_Cathode");c.Net("R_LED_Output","LED_Anode");
                c.Net("Battery_negative","C_STORE_Negative","LED_Cathode");
            }
            else if(Has(intent,"three-terminal SPDT")&&Has(intent,"charge/backup")&&Has(intent,"storage capacitor"))
            {
                c.family="SPDT charge / backup";c.hint="A-COM charges storage; isolate MAIN and select COM-B for backup. Selector state is not simulated.";
                Supply();Main();D("D_PROTECT","PROTECT D");R("R_CHARGE","CHARGE R");
                c.Device("SELECTOR","SPDT","SPDT_A","SPDT_B","SPDT_COM");C("C_BACKUP","STORAGE");
                R("R_LED","LOAD R");Led();R("R_BLEED","BLEED R");
                c.Net("Battery_positive","SwitchInput");c.Net("SwitchOutput","D_PROTECT_Anode");
                c.Net("D_PROTECT_Cathode","R_CHARGE_Input");c.Net("R_CHARGE_Output","SPDT_A");
                c.Net("SPDT_COM","C_BACKUP_Positive");c.Net("SPDT_B","R_LED_Input","R_BLEED_Input");
                c.Net("R_LED_Output","LED_Anode");c.Net("Battery_negative","C_BACKUP_Negative","LED_Cathode","R_BLEED_Output");
            }
            else if(Has(intent,"four-wire measurement")&&Has(intent,"lead resistance")&&Has(intent,"connector"))
            {
                c.family="Four-wire Kelvin measurement";c.hint="Force current through the sample; the independent sense pair measures across the sample.";
                Supply();c.Device("LIMITER","RESISTOR","LIMIT_IN","LIMIT_OUT");
                c.Device("FORCE +","RESISTOR","LEAD_PLUS_IN","LEAD_PLUS_OUT");
                c.Device("SAMPLE","RESISTOR","CONNECTOR_PLUS","CONNECTOR_MINUS");
                c.Device("FORCE −","RESISTOR","LEAD_RETURN_IN","LEAD_RETURN_OUT");
                c.Device("SENSE + / −","METER","SENSE_PLUS","SENSE_MINUS");
                c.Net("Battery_positive","LIMIT_IN");c.Net("LIMIT_OUT","LEAD_PLUS_IN");
                c.Net("LEAD_PLUS_OUT","CONNECTOR_PLUS","SENSE_PLUS");
                c.Net("CONNECTOR_MINUS","LEAD_RETURN_IN","SENSE_MINUS");c.Net("LEAD_RETURN_OUT","Battery_negative");
            }
            else if(Has(intent,"successive-approximation ADC"))
            {
                var match=System.Text.RegularExpressions.Regex.Match(intent,@"\b(\d+)-bit\b",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if(!match.Success||!int.TryParse(match.Groups[1].Value,out int bits)||bits<2||bits>3)return null;
                c.family=bits+"-bit R–2R / SAR ADC";c.hint="DAC tap to comparator −, sensor to comparator +. Native bit trial and conversion remain authoritative.";
                for(int bit=bits-1;bit>=0;bit--)
                {
                    c.Device("BIT "+bit,"PORT","BIT"+bit);
                    c.Device("B"+bit+" 2R","RESISTOR","B"+bit+"_R_IN","B"+bit+"_R_OUT");
                    c.Net("BIT"+bit,"B"+bit+"_R_IN");
                    if(bit>0)
                    {
                        string link="LINK"+bit+(bit-1);
                        c.Device("LINK "+bit+(bit-1),"RESISTOR",link+"_IN",link+"_OUT");
                        c.Net("B"+bit+"_R_OUT",link+"_IN");c.Net(link+"_OUT","B"+(bit-1)+"_R_OUT");
                    }
                }
                c.Device("TERMINATION","TERMINATION","TERM_R_IN","TERM_OUT");
                c.Device("REF RETURN","PORT","DAC_RETURN");c.Device("SENSOR","PORT","SENSOR_OUT");
                c.Device("COMPARATOR","COMPARATOR","CMP_PLUS","CMP_MINUS");
                c.Net("B0_R_OUT","TERM_R_IN");c.Net("TERM_OUT","DAC_RETURN");
                c.Net("SENSOR_OUT","CMP_PLUS");c.Net("B"+(bits-1)+"_R_OUT","CMP_MINUS");
            }
            else return null;
            return ValidateContract(c)?c:null;
        }
        private static bool ValidateContract(RoleContract c)
        {
            if(c==null||c.devices.Count<2||c.devices.Count>12||c.links.Count>20)return false;
            var owners=new Dictionary<string,RoleDevice>(StringComparer.Ordinal);
            foreach(var d in c.devices)
            {
                if(d.ids==null||d.ids.Length<1||d.ids.Length>4)return false;
                foreach(var id in d.ids)if(string.IsNullOrWhiteSpace(id)||owners.ContainsKey(id))return false;else owners.Add(id,d);
            }
            var roots=owners.Keys.ToDictionary(x=>x,x=>x,StringComparer.Ordinal);
            string Root(string id){while(roots[id]!=id)id=roots[id];return id;}
            var used=new HashSet<string>(StringComparer.Ordinal);var edges=new HashSet<(string,string)>();
            foreach(var link in c.links)
            {
                if(!owners.TryGetValue(link.a,out var a)||!owners.TryGetValue(link.b,out var b)||a==b)return false;
                var key=string.CompareOrdinal(link.a,link.b)<0?(link.a,link.b):(link.b,link.a);
                if(!edges.Add(key))return false;
                used.Add(link.a);used.Add(link.b);roots[Root(link.b)]=Root(link.a);
            }
            // External nets must never short any two terminals of a logical device.
            return used.Count==owners.Count&&c.devices.All(d=>d.ids.Select(Root).Distinct().Count()==d.ids.Length);
        }
        internal static bool RecognizesRoleMission(SparkLevelDefinition definition)
        {
            if(!definition)return false;
            string intent=definition.DisplayName+" "+definition.Description;
            if(Has(intent,"three-diode automatic capacitor backup")&&Has(intent,"no SPDT is used"))return true;
            if(Has(intent,"three-terminal SPDT")&&Has(intent,"charge/backup")&&Has(intent,"storage capacitor"))return true;
            if(Has(intent,"four-wire measurement")&&Has(intent,"lead resistance")&&Has(intent,"connector"))return true;
            if(!Has(intent,"successive-approximation ADC"))return false;
            var m=System.Text.RegularExpressions.Regex.Match(intent,@"\b(\d+)-bit\b",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return m.Success&&int.TryParse(m.Groups[1].Value,out int bits)&&bits>=2&&bits<=3;
        }
        internal static string AuditRoleContract(SparkLevelDefinition definition,SparkLevelLayout authored)
        {
            var c=Contract(definition);
            if(c==null)return "NOT_ROLE_FAMILY";
            if(!authored||!authored.SceneBindings)return "ROLE_BINDINGS_MISSING";
            var b=authored.SceneBindings;
            var missing=c.devices.SelectMany(d=>d.ids).Where(id=>!b.IsTerminalIdDeclared(id)).ToArray();
            if(missing.Length>0)return "ROLE_ALIASES_MISSING: "+string.Join(" ",missing);
            var slots=authored.GetComponentsInChildren<SparkShelfSlot>(true)
                .Where(x=>x&&x.Kind==SparkShelfSlotKind.Workstation&&x.HasValidSmartBindingIds).ToArray();
            foreach(var d in c.devices)
            {
                if(d.kind=="SPDT")
                {
                    if(authored.GetComponentsInChildren<MonoBehaviour>(true).Count(x=>x&&x.GetType().Name=="SparkSpdtDualSwitchRouter")!=1)
                        return "ROLE_SELECTOR_FIXTURE_MISSING_OR_AMBIGUOUS";
                    continue;
                }
                var claims=slots.Where(slot=>d.ids.Any(id=>slot.RuntimeTerminalAId==id||slot.RuntimeTerminalBId==id)).ToArray();
                if(claims.Length>0)
                {
                    if(claims.Length!=1||d.ids.Length!=2||claims[0].RuntimeTerminalAId!=d.ids[0]||
                        claims[0].RuntimeTerminalBId!=d.ids[1]||!b.IsComponentIdDeclared(claims[0].RuntimeComponentId))
                        return "ROLE_WORKSTATION_CONFLICT: "+d.label;
                }
                else
                {
                    // A fixed role is source-backed only if each original terminal
                    // identity is available; do not invoke private mission APIs.
                    foreach(var id in d.ids)if(!b.TryGetAuthoredTerminalForTeaching(id,out var pin)||!pin||!pin.Owner)
                        return "ROLE_FIXED_REFERENCE_MISSING: "+id;
                }
            }
            return c.family+" | "+c.devices.Count+" devices | "+c.links.Count+" proposed edges | DECLARED_ALIASES_ONLY_RUNTIME_PENDING";
        }
        internal sealed class RoleProposal
        {
            internal string summary;
            internal int pendingPorts, proposedConnections;
            internal SparkEngineeringVisualV6 visual;
        }
        internal RoleProposal CreateRoleProposal()
        {
            var c=Contract(layout.LevelDefinition);
            if(c==null)return null;
            var resolved=new Dictionary<string,Port>(StringComparer.Ordinal);
            var devices=new Dictionary<string,RoleDevice>(StringComparer.Ordinal);
            var pending=new List<string>();
            var router=c.devices.Any(d=>d.kind=="SPDT")?layout.GetComponentsInChildren<MonoBehaviour>(true)
                .Where(x=>x&&x.GetType().Name=="SparkSpdtDualSwitchRouter"&&Own(x.transform)).Take(2).ToArray():Array.Empty<MonoBehaviour>();
            // The role contract describes a proposed schematic independently of live
            // bindings. Only declared aliases qualify; unsafe physical bindings are
            // quarantined locally instead of erasing the entire schematic.
            var rolePins=new HashSet<string>(c.devices.SelectMany(d=>d.ids).Where(id=>aliases.ContainsKey(id)&&aliases[id].live)
                .GroupBy(id=>aliases[id].live).Where(group=>group.Count()>1)
                .SelectMany(group=>group),StringComparer.Ordinal);
            foreach(var d in c.devices)
            {
                var groupPorts=new List<Port>();
                foreach(string id in d.ids)
                {
                    if(!aliases.TryGetValue(id,out var p))return null;
                    groupPorts.Add(p);
                }
                string reason=d.ids.Any(id=>rolePins.Contains(id))?"multiple logical roles on one physical pin":null;
                bool typed=new[]{"SOURCE","SWITCH","RESISTOR","DIODE","CAPACITOR","LED","METER"}.Contains(d.kind);
                if(d.ids.Length==2&&d.kind!="COMPARATOR"&&d.kind!="TERMINATION"&&
                    groupPorts[0].owner!=groupPorts[1].owner)reason="split owner";
                if(d.kind=="SPDT"&&(router.Length!=1||groupPorts.Any(p=>p.live&&
                    !(p.live.transform==router[0].transform||p.live.transform.IsChildOf(router[0].transform)))))
                    reason="selector ownership pending";
                if(typed&&reason==null)
                {
                    var p=groupPorts[0];
                    if(p.owner.slot)
                    {
                        var category=p.owner.slot.Category.ToString().ToUpperInvariant();
                        if(category!=d.kind&&!(d.kind=="SOURCE"&&category=="POWERSOURCE"))reason="slot type mismatch";
                        else if(groupPorts.Any(x=>x.live&&(!(x.live.Owner is SparkElectricalComponent part)||!CategoryMatches(p.owner.slot.Category,part))))
                            reason="installed type mismatch";
                    }
                    else
                    {
                        var part=p.live?p.live.Owner as SparkElectricalComponent:
                            p.owner.anchor?p.owner.anchor.GetComponent<SparkElectricalComponent>():null;
                        string kind=Kind(part);
                        if(kind!=d.kind&&!(d.kind=="METER"&&(kind=="RESISTOR"||kind=="SparkLCDMeter")))reason="component type pending";
                    }
                }
                foreach(var p in groupPorts)
                {
                    bool slotSafe=p.owner.slot&&p.owner.slot.HasValidSmartBindingIds&&
                        slotNodes.Keys.Count(slot=>slot.HasValidSmartBindingIds&&
                            (slot.RuntimeTerminalAId==p.id||slot.RuntimeTerminalBId==p.id))==1&&
                        (p.owner.slot.RuntimeTerminalAId==p.id||p.owner.slot.RuntimeTerminalBId==p.id)&&Own(p.owner.anchor);
                    bool safeLive=reason==null&&!p.conflict&&p.live&&Own(p.live.transform)&&Own(p.live.Owner?p.live.Owner.transform:null);
                    bool safeSlot=reason==null&&slotSafe&&!p.live;
                    // Never use a conflicted terminal or an incompatible device as a physical endpoint.
                    // A declared uniquely owned slot can still show a visual-only footprint.
                    if(!safeLive)
                    {
                        string why=reason??(p.conflict?"binding conflict":"not live");
                        pending.Add(p.id+": "+why);
                    }
                    var view=safeLive?p:new Port{id=p.id,owner=safeSlot?p.owner:new Node{name=d.label,state="PENDING"},role="PENDING"};
                    resolved.Add(p.id,view);devices.Add(p.id,d);
                }
            }
            var v=new SparkEngineeringVisualV6(layout);
            var points=new Dictionary<string,Vector2>(StringComparer.Ordinal);
            var boxes=new List<Rect>();var roots=resolved.Keys.ToDictionary(x=>x,x=>x,StringComparer.Ordinal);
            string Root(string id){while(roots[id]!=id)id=roots[id];return id;}
            foreach(var e in c.links)roots[Root(e.b)]=Root(e.a);
            var nets=resolved.Keys.Select(Root).Distinct().ToArray();
            var palette=new[]{Cyan,Green,new Color(.80f,.68f,1f),Amber,new Color(.45f,.76f,1f),new Color(1f,.57f,.72f)};
            int columns=c.devices.Count<=6?3:4;
            int rows=(c.devices.Count+columns-1)/columns;
            for(int i=0;i<c.devices.Count;i++)
            {
                var d=c.devices[i];int group=v.NewGroup();
                var center=new Vector2(Mathf.Lerp(.13f,.87f,(i%columns)/(float)(columns-1)),
                    rows==1?.58f:Mathf.Lerp(.79f,.27f,(i/columns)/(float)(rows-1)));
                bool virtualPort=d.ids.Any(id=>!resolved[id].live);
                Color color=virtualPort?Amber:White;
                const float h=.063f;
                Vector2 P(float x,float y)=>center+new Vector2(x,y);
                void L(params Vector2[] pts)=>v.Line(color,group,1.9f,false,pts);
                boxes.Add(new Rect(P(-h,-.05f),new Vector2(2*h,.10f)));
                for(int j=0;j<d.ids.Length;j++)
                {
                    var p=d.ids.Length==3?P(j==2?h:-h,j==0?.032f:j==1?-.032f:0):
                        P(d.ids.Length==1?h:j==0?-h:h,0);
                    points.Add(d.ids[j],p);v.Ring(p,.006f,color,group);
                    int n=Array.IndexOf(nets,Root(d.ids[j]));
                    string tag="N"+(n+1);
                    if(d.kind=="SPDT")tag=(j==0?"A ":j==1?"B ":"C ")+tag;
                    else if(d.kind=="COMPARATOR"||d.kind=="METER"||d.kind=="SOURCE"||d.kind=="CAPACITOR")tag=(j==0?"+ ":"− ")+tag;
                    v.Label(p+new Vector2(0,j==1&&d.ids.Length==3?-.037f:.035f),tag,palette[n%palette.Length],group,.10f);
                }
                if(d.ids.Length==2)
                {
                    var a=points[d.ids[0]];var b=points[d.ids[1]];
                    switch(d.kind)
                    {
                        case "RESISTOR":
                            L(a,P(-.039f,.023f),P(-.024f,-.023f),P(-.008f,.023f),P(.008f,-.023f),P(.024f,.023f),P(.039f,-.023f),b);break;
                        case "SOURCE":case "CAPACITOR":
                            L(a,P(-.013f,0));L(P(-.013f,-.034f),P(-.013f,.034f));L(P(.013f,-.023f),P(.013f,.023f));L(P(.013f,0),b);break;
                        case "SWITCH":L(a,P(.042f,.036f));break;
                        case "DIODE":case "LED":
                            L(a,P(-.032f,0));v.Line(color,group,1.8f,true,P(-.032f,-.024f),P(-.032f,.024f),P(.028f,0));
                            L(P(.028f,-.03f),P(.028f,.03f));L(P(.028f,0),b);
                            if(d.kind=="LED"){L(P(0,.035f),P(.032f,.057f),P(.02f,.057f));}break;
                        case "METER":v.Ring(center,.044f,color,group);v.Label(center,"V",color,group,.07f);break;
                        default:v.Box(center,new Vector2(h,.041f),color,group);break;
                    }
                }
                else if(d.kind=="SPDT")
                {
                    L(points[d.ids[0]],P(-.025f,.032f));L(points[d.ids[1]],P(-.025f,-.032f));
                    L(points[d.ids[2]],P(.02f,0),P(-.012f,.018f));
                    // Show an open selector, not a claimed current A/B state.
                }
                else v.Box(center,new Vector2(h,.04f),color,group);
                // Occupied-but-unbound and empty role ports are proposals, not terminals.
                string suffix=virtualPort?" · PENDING":"";
                var slot=resolved[d.ids[0]].owner.slot;
                if(slot&&!slot.InstalledItem&&!slot.Occupant)suffix=" · EMPTY";
                string label=d.label;
                var actual=resolved[d.ids[0]].live;
                if(actual&&actual.Owner is SparkResistor rr&&d.kind=="RESISTOR")
                    label+=" "+rr.ResistanceOhms.ToString("0.###")+" Ω";
                v.Label(P(0,-.081f),Clip(label+suffix,22),color,group,.22f);
                foreach(var id in d.ids)
                {
                    var p=resolved[id];
                    if(p.live&&Own(p.live.transform))v.Terminal(p.live.transform,color,group);
                    else if(p.owner.slot&&Own(p.owner.anchor))v.Highlight(p.owner.anchor,color,group);
                }
                if(d.kind=="SPDT"&&router.Length==1&&virtualPort&&d.ids.Any(id=>resolved[id].live))
                    v.Highlight(router[0].transform,Amber,group);
            }
            var reserved=new HashSet<int>();
            foreach(var e in c.links)
            {
                int n=Array.IndexOf(nets,Root(e.a));var color=palette[n%palette.Length];
                int group=v.NewGroup();
                var route=SparkEngineeringRouteV6.Find(points[e.a],points[e.b],boxes,reserved);
                if(route!=null)v.Line(color,group,1.8f,false,route);
                else {v.Ring(points[e.a],.009f,color,group);v.Ring(points[e.b],.009f,color,group);}
                // Matching net labels are always retained if a collision-free route is unavailable.
                var a=World(resolved[e.a],devices[e.a],out var oa);
                var b=World(resolved[e.b],devices[e.b],out var ob);
                if(a&&b&&(a!=b||oa!=ob))v.Connect(a,b,Amber,group,oa,ob);
                else {if(a)v.Terminal(a,Amber,group,oa);if(b)v.Terminal(b,Amber,group,ob);}
            }
            v.Label(new Vector2(.5f,.055f),"PROPOSED • MATCH NET LABELS • VERIFY NATIVE",Amber,0,.86f);
            return new RoleProposal{visual=v,pendingPorts=resolved.Values.Count(p=>!p.live),proposedConnections=c.links.Count,summary=c.family+" · "+c.devices.Count+" devices · "+c.links.Count+
                " proposed connections · "+resolved.Values.Count(p=>!p.live)+" unbound visual ports. "+c.hint+(pending.Count>0?" Pending: "+string.Join("; ",pending)+".":"")};
            Transform World(Port p,RoleDevice d,out Vector3 offset)
            {
                offset=Vector3.zero;
                if(p.live&&Own(p.live.transform))return p.live.transform;
                if(!p.owner.slot||!Own(p.owner.anchor)||!p.owner.anchor.gameObject.activeInHierarchy)return null;
                var anchor=p.owner.anchor;
                int index=Array.IndexOf(d.ids,p.id);
                if(SparkEngineeringVisualV6.TrySlotBox(anchor,out var box))
                {
                    var size=box.size;var scale=box.transform.lossyScale;
                    if(Mathf.Abs(size.x*scale.x)<=1.3f&&Mathf.Abs(size.z*scale.z)<=1.3f&&Mathf.Abs(size.y*scale.y)<=.35f)
                    {
                        var point=box.transform.TransformPoint(box.center+new Vector3(size.x*(index==0?-.42f:.42f),size.y*.5f,0));
                        if(SparkEngineeringVisualV6.Finite(point)){offset=anchor.InverseTransformPoint(point);return anchor;}
                    }
                }
                var axis=Vector3.ProjectOnPlane(anchor.right,layout.transform.up);
                if(axis.sqrMagnitude<.0001f)axis=layout.transform.right;
                offset=anchor.InverseTransformVector(axis.normalized*(index==0?-.065f:.065f));return anchor;
            }
        }
        internal static string TestRoleContracts()
        {
            var selector=Contract("three-terminal SPDT charge/backup storage capacitor");
            var kelvin=Contract("four-wire measurement lead resistance connector");
            var sar=Contract("3-bit successive-approximation ADC");
            var automatic=Contract("three-diode automatic capacitor backup. No SPDT is used.");
            if(selector?.links.Count!=11||selector.devices.Single(x=>x.kind=="SPDT").ids.Length!=3||
                kelvin?.links.Count!=7||sar?.links.Count!=11||automatic?.links.Count!=11)
                return "FAIL: semantic role topology counts";
            selector.Net("SPDT_A","SPDT_B");
            if(ValidateContract(selector))return "FAIL: selector short accepted";
            return "PASS: role families, multi-terminal ownership, duplicate/short rejection and edge counts.";
        }
        internal static string TestGraph()
        {
            var graph=new SparkNativeBindingTopology(null);
            var supply=graph.NewNode("supply","fixture");
            var slot=graph.NewNode("empty resistor","not installed");
            var led=graph.NewNode("LED","fixture");
            var a=graph.AddPort("P",supply,null,"SOURCE");
            var b=graph.AddPort("R_IN",slot,null,"FOOTPRINT");
            var c=graph.AddPort("R_OUT",slot,null,"FOOTPRINT");
            var d=graph.AddPort("LED_A",led,null,"TARGET");
            graph.AddExpected("P","R_IN");graph.AddExpected("R_IN","P");
            graph.AddExpected("R_OUT","LED_A");
            graph.AddExpected("R_IN","R_OUT"); // never electrically join a component's own ports.
            graph.Seal();
            if(graph.expected.Count!=2||graph.actual.Count!=0||graph.expectedNets[a]!=graph.expectedNets[b]||
                graph.expectedNets[c]!=graph.expectedNets[d]||graph.expectedNets[b]==graph.expectedNets[c]||
                graph.omitted!=1||graph.PageCount(false)!=1)
                return "FAIL: native graph separation / footprint / deduplication";
            var canonical=new Port{smartClaim=true};var legacy=new Port{fixedIdentity=true};
            var other=new Port{smartClaim=true};var unsafeAlias=new Port{fixedIdentity=true,bindingConflict=true};
            if(CanonicalAlias(new[]{canonical,legacy})!=canonical||CanonicalAlias(new[]{legacy,canonical})!=canonical||
                CanonicalAlias(new[]{canonical,other})!=null||CanonicalAlias(new[]{canonical,unsafeAlias})!=null||
                CanonicalAlias(new[]{canonical,new Port()})!=null||CanonicalAlias(new[]{legacy,new Port{fixedIdentity=true}})!=null)
                return "FAIL: fixed/slot physical alias equivalence policy";
            return "PASS: expected versus actual isolation, undirected deduplication, empty footprint separation, page grouping and fixed/slot alias policy.";
        }
        internal SparkEngineeringVisualV6 Render(int page,bool live)
        {
            var v=new SparkEngineeringVisualV6(layout);
            var cards=(live?livePages:referencePages)[page];
            var edges=live?actual:expected;var nets=live?actualNets:expectedNets;
            var points=new Dictionary<Port,Vector2>();var boxes=new List<Rect>();
            for(int i=0;i<cards.Length;i++)
            {
                var card=cards[i];var n=card.owner;int g=v.NewGroup();
                var center=new Vector2(i%2==0?.28f:.72f,i<2?.72f:.28f);
                var half=new Vector2(.155f,.125f);boxes.Add(new Rect(center-half,half*2));
                var color=n.slot&&!n.slot.InstalledItem?Amber:White;
                if(n.slot&&!n.slot.InstalledItem)
                {
                    var corners=new[]{center-half,center+new Vector2(half.x,-half.y),center+half,center+new Vector2(-half.x,half.y)};
                    for(int side=0;side<4;side++)
                        for(int k=0;k<6;k++)
                            v.Line(color,g,1.8f,false,Vector2.Lerp(corners[side],corners[(side+1)%4],k/6f),
                                Vector2.Lerp(corners[side],corners[(side+1)%4],(k+.62f)/6f));
                }
                else v.Box(center,half,color,g,1.8f);
                v.Label(center+new Vector2(0,.083f),Clip(n.name,22),color,g,.29f);
                v.Label(center+new Vector2(0,-.083f),Clip(n.state,35),color,g,.29f);
                if(n.anchor&&Own(n.anchor))v.Highlight(n.anchor,color,g);
                for(int j=0;j<card.ports.Length;j++)
                {
                    var port=card.ports[j];bool left=j%2==0;float y=center.y+(j<2?.026f:-.026f);
                    var p=new Vector2(center.x+(left?-half.x:half.x),y);
                    points.Add(port,p);
                    var pc=port.conflict?Amber:port.live?Cyan:!live&&port.stageReference?Amber:Dim;
                    v.Ring(p,.009f,pc,g);
                    string net=nets.TryGetValue(port,out int id)?(live?" L":" E")+id:"";
                    string role=port.role.StartsWith("SOURCE +",StringComparison.Ordinal)?"+S":port.role.StartsWith("SOURCE -",StringComparison.Ordinal)?"-S":
                        port.role.StartsWith("OBJECTIVE +",StringComparison.Ordinal)?"+T":port.role.StartsWith("OBJECTIVE -",StringComparison.Ordinal)?"-T":"";
                    v.Label(new Vector2(center.x+(left?-.075f:.075f),y),Clip(port.id.StartsWith("LIVE#",StringComparison.Ordinal)&&port.live?port.live.name:port.id,13)+net+role,pc,g,.14f);
                }
            }
            var reserved=new HashSet<int>();
            foreach(var e in edges)
            {
                if(!points.TryGetValue(e.a,out var a)||!points.TryGetValue(e.b,out var b))continue;
                int group=v.NewGroup();var color=live?Green:Amber;
                var path=SparkEngineeringRouteV6.Find(a,b,boxes,reserved);
                // Shared net IDs remain visible when orthogonal routing can't avoid other devices or crossings.
                if(path!=null)
                {
                    if(live)v.Line(color,group,2f,false,path);
                    else for(int p=1;p<path.Length;p++)for(int j=0;j<5;j++)
                        v.Line(color,group,1.6f,false,Vector2.Lerp(path[p-1],path[p],j/5f),Vector2.Lerp(path[p-1],path[p],(j+.6f)/5f));
                }
                // Existing physical guides are strictly layout-owned. External shelf terminals use
                // their proven in-layout slot marker, not a cross-scene electrical cable.
                Guide(e.a,group,color);Guide(e.b,group,color);
                if(!live&&e.a.live&&e.b.live&&Own(e.a.live.transform)&&Own(e.b.live.transform))
                    v.Connect(e.a.live.transform,e.b.live.transform,color,group);
                else if(!live&&!e.a.conflict&&!e.b.conflict)
                {
                    var pa=e.a.live?e.a.live:e.a.stageReference;
                    var pb=e.b.live?e.b.live:e.b.stageReference;
                    if(pa&&pb&&Own(pa.transform)&&Own(pb.transform)&&!pa.SharesElectricalOwnerWith(pb))
                        v.Connect(pa.transform,pb.transform,color,group);
                }
            }
            if(edges.Count==0)v.Label(new Vector2(.5f,.48f),live?"NO REGISTERED WIRES":"NO VERIFIED REFERENCE LINKS",Amber,0,.60f);
            return v;
            void Guide(Port p,int group,Color c)
            {
                if(p.live&&Own(p.live.transform))v.Terminal(p.live.transform,c,group);
                else if(!live&&!p.conflict&&p.stageReference&&Own(p.stageReference.transform))
                    v.Terminal(p.stageReference.transform,c,group);
                else if(p.owner.slot&&p.owner.anchor&&Own(p.owner.anchor))v.Highlight(p.owner.anchor,c,group);
            }
        }
    }
}
