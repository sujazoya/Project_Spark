using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;
using ProjectSpark.Circuit;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.Shelf;
using UnityEngine;

namespace ProjectSpark.UI.VisualTeaching
{
    // Read-only synthesis. A candidate is deliberately NOT a native catalog record,
    // a registered wire, an electrical simulation, or an objective completion.
    internal sealed class SparkNativeCircuitIntelligence
    {
        private enum Kind { Source, Switch, Resistor, Led, Diode, Capacitor, Meter }
        private sealed class Part
        {
            internal Kind kind;
            internal string key, label, evidence, roleLabel;
            internal Transform anchor;
            internal SparkTerminal a,b;
            internal SparkShelfSlot slot;
            internal bool virtualPins;
            internal float resistance;
            internal int objectiveIndex=int.MaxValue;
            internal bool Empty=>slot&&!slot.InstalledItem;
        }
        private sealed class Link
        {
            internal Part a,b;
            internal bool aPositive,bPositive;
        }
        private sealed class Plan
        {
            internal Part source,meter,measure;
            internal string family,phaseHint;
            internal bool advanced;
            internal Part[] bridge;
            internal readonly List<Part> devices=new List<Part>();
            internal readonly List<Part> prefix=new List<Part>();
            internal readonly List<Part[]> branches=new List<Part[]>();
            internal readonly List<Link> links=new List<Link>();
            internal IEnumerable<Part> Parts=>advanced?devices:new[]{source}.Concat(prefix).Concat(branches.SelectMany(b=>b))
                .Concat(meter==null?Array.Empty<Part>():new[]{meter});
        }
        private readonly SparkLevelLayout layout;
        private readonly Plan plan;
        private readonly int actualMatches;
        private readonly bool actualAvailable;
        private static readonly Color Amber=new Color(1f,.73f,.25f), Cyan=new Color(.24f,.86f,1f),
            White=new Color(.85f,.93f,1f), Green=new Color(.35f,.95f,.64f), Dim=new Color(.43f,.65f,.73f);
        private SparkNativeCircuitIntelligence(SparkLevelLayout l,Plan p,SparkCircuitSystem circuit)
        {
            layout=l;plan=p;
            if(circuit&&!circuit.IsTopologyDirty)
            {
                actualAvailable=true;var records=new List<SparkCircuitConnection>();circuit.CopyConnections(records);
                foreach(var link in p.links)
                {
                    var a=Pin(link.a,link.aPositive);var b=Pin(link.b,link.bPositive);
                    if(a&&b&&records.Any(r=>r.Kind==SparkConnectionKind.Wire&&
                        ((r.A==a&&r.B==b)||(r.A==b&&r.B==a))))actualMatches++;
                }
            }
        }
        private static SparkTerminal Pin(Part p,bool first)=>p.virtualPins?null:first?p.a:p.b;
        private static bool Own(SparkLevelLayout l,Transform t)=>l&&t&&(t==l.transform||t.IsChildOf(l.transform));
        private static bool Live(SparkTerminal t)=>t&&t.IsOwnerActive&&t.IsElectricalEnabled;
        private static string Clip(string s,int n)=>SparkLevelDrawingAsset.Clip(s,n);
        private static string Lower(string s)=>(s??"").ToLowerInvariant();
        private static bool Has(string s,string part)=>s.IndexOf(part,StringComparison.OrdinalIgnoreCase)>=0;
        private static bool RequiresLed(string intent)=>Regex.IsMatch(intent,@"\bLEDs?\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        private static string Id(SparkLevelSceneBindings b,SparkTerminal t)=>t&&b.TryGetTerminalId(t,out var id)?id:"";
        private static Kind? ShelfKind(SparkShelfCategory c)
        {
            switch(c)
            {
                case SparkShelfCategory.Resistor:return Kind.Resistor;
                case SparkShelfCategory.LED:return Kind.Led;
                case SparkShelfCategory.Diode:return Kind.Diode;
                case SparkShelfCategory.Capacitor:return Kind.Capacitor;
                case SparkShelfCategory.Switch:return Kind.Switch;
                case SparkShelfCategory.PowerSource:return Kind.Source;
                default:return null;
            }
        }
        private static Part Typed(SparkElectricalComponent c,SparkLevelSceneBindings bindings)
        {
            if(!c)return null;
            var p=new Part{anchor=c.transform,key=c.name,label=c.name};
            if(c is SparkBattery battery){p.kind=Kind.Source;p.a=battery.PositiveTerminal;p.b=battery.NegativeTerminal;p.label="Supply";}
            else if(c is SparkPowerSupply supply){p.kind=Kind.Source;p.a=supply.PositiveTerminal;p.b=supply.NegativeTerminal;p.label=supply.OutputVoltage.ToString("0.##")+" V supply";}
            else if(c is SparkLED led){p.kind=Kind.Led;p.a=led.AnodeTerminal;p.b=led.CathodeTerminal;p.label="LED";}
            else if(c is SparkDiode diode){p.kind=Kind.Diode;p.a=diode.AnodeTerminal;p.b=diode.CathodeTerminal;p.label="Diode";}
            else if(c is SparkResistor resistor){p.kind=Kind.Resistor;p.a=resistor.TerminalA;p.b=resistor.TerminalB;p.resistance=resistor.ResistanceOhms;p.label=resistor.ResistanceOhms.ToString("0.##")+" Ω";}
            else if(c is SparkCapacitor cap){p.kind=Kind.Capacitor;p.a=cap.PositiveTerminal;p.b=cap.NegativeTerminal;p.label="Capacitor";}
            else if(c is SparkSwitch sw){p.kind=Kind.Switch;p.a=sw.InputTerminal;p.b=sw.OutputTerminal;p.label="Switch";}
            else return null;
            if(!p.a||!p.b||p.a==p.b||p.a.Owner!=c||p.b.Owner!=c)return null;
            p.evidence=Id(bindings,p.a)+" "+Id(bindings,p.b);
            if(p.kind==Kind.Led && !string.IsNullOrWhiteSpace(c.DisplayName))p.label=c.DisplayName;
            p.virtualPins=!Live(p.a)||!Live(p.b);
            return p;
        }
        private static bool ExactPose(Transform a,Transform b)=>a&&b&&a.parent==b.parent&&
            (a.position-b.position).sqrMagnitude<.00000001f&&Quaternion.Angle(a.rotation,b.rotation)<.01f;
        private static List<Part> Discover(SparkLevelLayout l,SparkLevelSceneBindings bindings,List<SparkShelfSlot> slots,SparkNativeDrawCatalog.Record record)
        {
            var parts=new List<Part>();var used=new HashSet<Transform>();
            var active=l.GetComponentsInChildren<SparkElectricalComponent>(false).Where(c=>c&&c.isActiveAndEnabled).ToArray();
            var physicalSlots=slots.Where(s=>s&&s.gameObject.activeInHierarchy&&Own(l,s.transform)&&ShelfKind(s.Category).HasValue).ToArray();
            foreach(var s in physicalSlots)
            {
                var kind=ShelfKind(s.Category).Value;
                var item=s.InstalledItem;
                var matches=item?item.GetComponentsInChildren<SparkElectricalComponent>(false)
                    .Select(c=>Typed(c,bindings)).Where(p=>p!=null&&p.kind==kind).Take(2).ToArray():Array.Empty<Part>();
                // Existing legacy bridge metadata supplies exact native aliases, not a wire recipe.
                var bridges=(record?.slotBindings??Array.Empty<SparkNativeDrawCatalog.SlotBinding>())
                    .Where(b=>b!=null&&b.slotId==s.SlotId).Take(2).ToArray();
                if(item&&matches.Length==0&&bridges.Length==1&&
                    bindings.TryGetComponent(bridges[0].componentId,out var mapped)&&mapped&&
                    bindings.ResolveLiveTerminal(l,bridges[0].inputId,out var input)==SparkLevelSceneBindings.TerminalResolution.Resolved&&
                    bindings.ResolveLiveTerminal(l,bridges[0].outputId,out var output)==SparkLevelSceneBindings.TerminalResolution.Resolved)
                {
                    var typed=Typed(mapped,bindings);
                    if(typed!=null&&typed.kind==kind&&typed.a==input&&typed.b==output&&!typed.virtualPins)
                        matches=new[]{typed};
                }
                // An installed item of ambiguous type is not silently replaced with a fictional device.
                if(matches.Length>1)continue;
                Part part=matches.Length==1?matches[0]:new Part{kind=kind,anchor=s.Anchor,label=kind.ToString(),virtualPins=true};
                part.slot=s;part.key=s.SlotId;part.anchor=s.Anchor;
                part.evidence=(part.evidence??"")+" "+s.RuntimeComponentId+" "+s.RuntimeTerminalAId+" "+s.RuntimeTerminalBId;
                if(bridges.Length==1)part.evidence+=" "+bridges[0].componentId+" "+bridges[0].inputId+" "+bridges[0].outputId;
                if(matches.Length==1)used.Add(matches[0].a.Owner.transform);
                if(!item){part.virtualPins=true;part.label=kind.ToString();}
                if(item&&matches.Length==0)part.label=kind+" (unbound)";
                // A co-located authored fixture is a visual duplicate, not a second circuit device.
                // Do not use its terminal objects as live pins for an empty slot.
                var colocated=active.Where(c=>ExactPose(s.Anchor,c.transform))
                    .Select(c=>Typed(c,bindings)).Where(p=>p!=null&&p.kind==kind).Take(2).ToArray();
                if(colocated.Length==1&&physicalSlots.Count(other=>ExactPose(other.Anchor,colocated[0].anchor))==1)
                {
                    used.Add(colocated[0].anchor);part.evidence+=" "+colocated[0].evidence;
                    if(item&&matches.Length==0)part.label=colocated[0].label+" (unbound)";
                }
                parts.Add(part);
            }
            foreach(var c in active)
            {
                if(used.Contains(c.transform))continue;
                var item=c.GetComponentInParent<SparkShelfItem>();
                if(item&&(item.CurrentSlot||item.PreferredStorageSlot||item.PreferredWorkstationSlot||item.IsMoving))continue; // stock and moving shelf items are not circuit devices
                var part=Typed(c,bindings);
                if(part!=null&&!part.virtualPins)parts.Add(part);
            }
            // The LCD's concrete terminal ownership is present in the supplied native binding export.
            // No guessed methods on SparkLCDMeter: use actual native SparkTerminal owner and alias IDs.
            foreach(var group in l.GetComponentsInChildren<SparkTerminal>(false)
                .Where(t=>Live(t)&&t.Owner&&t.Owner.GetType().Name=="SparkLCDMeter"&&Own(l,t.Owner.transform))
                .GroupBy(t=>t.Owner))
            {
                var pins=group.Distinct().ToArray();
                if(pins.Length!=2)continue;
                var a=pins.FirstOrDefault(t=>t.Polarity==SparkTerminalPolarity.Positive);
                var b=pins.FirstOrDefault(t=>t.Polarity==SparkTerminalPolarity.Negative);
                if(!a||!b)
                {
                    a=pins.FirstOrDefault(t=>Id(bindings,t).EndsWith("_A",StringComparison.OrdinalIgnoreCase));
                    b=pins.FirstOrDefault(t=>Id(bindings,t).EndsWith("_B",StringComparison.OrdinalIgnoreCase));
                }
                if(!a||!b||a==b)continue;
                parts.Add(new Part{kind=Kind.Meter,key=group.Key.name,label="LCD / V",anchor=group.Key.transform,
                    a=a,b=b,evidence=Id(bindings,a)+" "+Id(bindings,b)});
            }
            // Attach native objective semantics to the exact typed pair, without turning objectives into wires.
            int objectiveIndex=0;
            foreach(var target in l.LevelDefinition.Targets??Array.Empty<SparkLevelTarget>())
            {
                int index=objectiveIndex++;
                if(target==null||!target.HasRequiredConnectionPair)continue;
                string aid=target.RequiredPositiveTerminalId,bid=target.RequiredNegativeTerminalId;
                var matches=parts.Where(p=>ContainsId(p.evidence,aid)&&ContainsId(p.evidence,bid)).ToArray();
                var ar=bindings.ResolveLiveTerminal(l,aid,out var a);
                var br=bindings.ResolveLiveTerminal(l,bid,out var b);
                bool exactLive=ar==SparkLevelSceneBindings.TerminalResolution.Resolved&&
                    br==SparkLevelSceneBindings.TerminalResolution.Resolved;
                if(exactLive&&a&&b)
                {
                    var exact=parts.Where(p=>p.a==a&&p.b==b||p.a==b&&p.b==a).ToArray();
                    if(exact.Length==1)matches=exact;
                }
                // Recover only a unique typed objective owner using exact native IDs.
                // A declared slot takes precedence over a retired authored duplicate.
                if(matches.Length==0)
                {
                    bool visualOnly=!exactLive;
                    if(visualOnly)
                    {
                        bool Allowed(SparkLevelSceneBindings.TerminalResolution r)=>
                            r==SparkLevelSceneBindings.TerminalResolution.Resolved||
                            r==SparkLevelSceneBindings.TerminalResolution.TERMINAL_INACTIVE||
                            r==SparkLevelSceneBindings.TerminalResolution.TERMINAL_RETIRED;
                        if(!Allowed(ar)||!Allowed(br)||
                            !bindings.TryGetAuthoredTerminalForTeaching(aid,out a)||
                            !bindings.TryGetAuthoredTerminalForTeaching(bid,out b))continue;
                    }
                    if(a&&b&&a!=b&&a.Owner==b.Owner&&a.Owner is SparkElectricalComponent owner&&
                        Own(l,owner.transform)&&Own(l,a.transform)&&Own(l,b.transform))
                    {
                        var typed=Typed(owner,bindings);
                        if(typed!=null&&((typed.a==a&&typed.b==b)||(typed.a==b&&typed.b==a)))
                        {
                            var existing=parts.Where(p=>p.a==typed.a&&p.b==typed.b).ToArray();
                            if(existing.Length==1)matches=existing;
                            else if(existing.Length==0&&!used.Contains(owner.transform))
                            {
                                typed.virtualPins|=visualOnly;
                                if(typed.virtualPins)typed.label+=" (inactive)";
                                parts.Add(typed);matches=new[]{typed};
                            }
                        }
                    }
                }
                if(matches.Length==1)
                {
                    var p=matches[0];
                    p.objectiveIndex=Math.Min(p.objectiveIndex,index);
                    p.evidence+=" "+aid+" "+bid+" "+target.TargetId+" "+target.DisplayName;
                }
            }
            return parts;
        }
        private static bool ContainsId(string text,string id)=>!string.IsNullOrEmpty(id)&&
            (text??"").Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).Contains(id,StringComparer.Ordinal);
        private static Part[] Order(IEnumerable<Part> parts)=>parts.OrderBy(p=>p.objectiveIndex).ThenBy(p=>p.key,StringComparer.Ordinal)
            .ThenBy(p=>p.evidence,StringComparer.Ordinal).ToArray();
        private static Part Pick(Part[] parts,Func<Part,bool> predicate)
        {
            var found=parts.Where(predicate).Take(2).ToArray();return found.Length==1?found[0]:null;
        }
        private static bool Role(Part p,string role)=>Has(p.key+" "+p.evidence,role);
        private static bool ExactPair(Part p,string a,string b)=>ContainsId(p.evidence,a)&&ContainsId(p.evidence,b);
        private static Part NamedSlot(Part[] parts,string intent)
        {
            // Match an explicitly named physical slot, not a numeric suffix or nearest object.
            return Pick(parts,p=>p.slot&&!string.IsNullOrEmpty(p.key)&&
                Regex.IsMatch(intent,@"(?<![\w])"+Regex.Escape(p.key)+@"(?![\w])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant));
        }
        private static Plan Synthesize(string intent,List<Part> inventory,bool structuralFixture=false)
        {
            // Bounded topology grammar for DC passive teaching. No level numbers, no
            // Factory/AI plans, no inference from object proximity to electrical connectivity.
            // Unknown and specialist circuits deliberately remain on native/authored views.
            intent=Lower(intent);
            if(RequiresLed(intent)&&!inventory.Any(p=>p.kind==Kind.Led))return null;
            bool Covers(Plan candidate)=>candidate!=null&&
                (!RequiresLed(intent)||candidate.Parts.Any(p=>p.kind==Kind.Led))&&
                inventory.Where(p=>p.objectiveIndex!=int.MaxValue).All(p=>candidate.Parts.Contains(p));
            var advanced=SynthesizeAdvanced(intent,inventory,structuralFixture);
            if(advanced!=null)return Covers(advanced)?advanced:null;
            if(Has(intent,"fault")&&!Has(intent,"parallel LED circuit"))return null;
            if(new[]{"backup","rectifier","antiparallel","anti-parallel","opposite direction",
                "or gate","kelvin","analog signal","relay","transistor","motor","smoothing","reservoir","spdt",
                "reverse biased","reverse-biased","bridge","power distribution"}.Any(x=>Has(intent,x)))return null;
            var source=inventory.Where(p=>p.kind==Kind.Source).ToArray();
            var sw=inventory.Where(p=>p.kind==Kind.Switch).ToArray();
            var r=Order(inventory.Where(p=>p.kind==Kind.Resistor));
            var leds=Order(inventory.Where(p=>p.kind==Kind.Led));
            var diodes=Order(inventory.Where(p=>p.kind==Kind.Diode));
            var caps=Order(inventory.Where(p=>p.kind==Kind.Capacitor));
            var meters=inventory.Where(p=>p.kind==Kind.Meter).ToArray();
            // Exactly one supply and at most one series switch; ambiguity stays outside this grammar.
            if(source.Length!=1||sw.Length>1||meters.Length>1||(!structuralFixture&&source[0].virtualPins))return null;
            var result=new Plan{source=source[0]};
            result.prefix.AddRange(sw);
            if(Has(intent,"voltage divider")&&r.Length==2&&leds.Length+diodes.Length+caps.Length==0)
            {
                var upper=Pick(r,p=>Role(p,"upper"))??Pick(r,p=>p.slot);
                var measured=Pick(r,p=>p.objectiveIndex!=int.MaxValue);
                if(upper==null)upper=measured!=null?r.First(p=>p!=measured):r[0];
                var lower=r.First(p=>p!=upper);
                result.family="Voltage divider";result.branches.Add(new[]{upper,lower});
                if(meters.Length==1){result.meter=meters[0];result.measure=lower;}
            }
            else if((Has(intent,"rc charging")||Has(intent,"capacitor charg"))&&r.Length==1&&caps.Length==1&&leds.Length+diodes.Length==0)
            {
                result.family="RC charging";result.branches.Add(new[]{r[0],caps[0]});
                if(meters.Length==1){result.meter=meters[0];result.measure=caps[0];}
            }
            else if(Has(intent,"parallel")&&caps.Length+diodes.Length==0&&leds.Length==2&&
                (r.Length==2||r.Length==3))
            {
                if(r.Length==3)
                {
                    var common=Pick(r,p=>Role(p,"series")||Role(p,"common"));
                    if(common==null)common=NamedSlot(r,intent);
                    if(common==null)return null; // never choose an arbitrary series branch
                    result.prefix.Add(common);r=r.Where(p=>p!=common).ToArray();
                }
                var red=Pick(r,p=>Role(p,"red"));
                var redLed=Pick(leds,p=>Role(p,"red")||Has(p.label,"red"));
                if(Has(intent,"red LED")&&Has(intent,"green LED"))
                {
                    var green=Pick(r,p=>Role(p,"green"));
                    var greenLed=Pick(leds,p=>Role(p,"green")||Has(p.label,"green"));
                    if(red==null||green==null||red==green||redLed==null||greenLed==null||redLed==greenLed)return null;
                }
                // Only interchangeable, unnamed branch candidates may use stable ordering.
                if(red==null)red=r[0];if(redLed==null)redLed=leds[0];
                result.family=result.prefix.Count>sw.Length?"Series–parallel LED":"Parallel LED";
                result.branches.Add(new[]{red,redLed});
                result.branches.Add(new[]{r.First(p=>p!=red),leds.First(p=>p!=redLed)});
            }
            else if(Has(intent,"series")&&Has(intent,"parallel")&&leds.Length+diodes.Length+caps.Length==0&&r.Length==3)
            {
                var common=Pick(r,p=>Role(p,"series")||Role(p,"common")||Role(p,"R1_"));
                if(common==null)return null;
                result.prefix.Add(common);result.family="Series–parallel resistors";
                foreach(var resistor in r.Where(p=>p!=common))result.branches.Add(new[]{resistor});
            }
            else if((Has(intent,"series")||Has(intent,"current limit")||Has(intent,"power challenge")||
                Has(intent,"controlling current")||Has(intent,"forward-biased"))&&
                !Has(intent,"parallel")&&r.Length==1&&leds.Length+diodes.Length>=1&&leds.Length+diodes.Length<=3&&caps.Length==0)
            {
                result.family="Current-limited series";
                result.branches.Add(new[]{r[0]}.Concat(diodes).Concat(leds).ToArray());
            }
            else return null;
            // Generate independent terminal-pair candidates from the topology grammar.
            // Supply + is first; components enter A/anode/+ and leave B/cathode/-.
            // Every LED branch has a series resistor; meter is across a component, never in the return.
            Part head=result.source;bool headFirst=true;
            foreach(var p in result.prefix){Join(head,headFirst,p,true);head=p;headFirst=false;}
            foreach(var branch in result.branches)
            {
                var previous=head;var first=headFirst;
                foreach(var p in branch){Join(previous,first,p,true);previous=p;first=false;}
                Join(previous,false,result.source,false);
            }
            if(result.meter!=null)
            {
                Join(result.measure,true,result.meter,true);
                Join(result.measure,false,result.meter,false);
            }
            if(!Check(result)||!Covers(result))return null;
            return result;
            void Join(Part a,bool ap,Part b,bool bp)=>result.links.Add(new Link{a=a,aPositive=ap,b=b,bPositive=bp});
        }
        // General external-net grammar. Each family constructs nets from typed roles,
        // not level IDs, prefab positions, Factory recipes, or executable wire plans.
        private static Plan SynthesizeAdvanced(string intent,List<Part> inventory,bool structuralFixture)
        {
            bool automaticBackup=Has(intent,"three-diode automatic capacitor backup")&&Has(intent,"no SPDT is used");
            if(!automaticBackup&&new[]{"backup","kelvin","analog signal","spdt","transient/phase","relay","transistor","motor"}.Any(x=>Has(intent,x)))return null;
            var sources=inventory.Where(p=>p.kind==Kind.Source).ToArray();
            var sw=Order(inventory.Where(p=>p.kind==Kind.Switch));
            var r=Order(inventory.Where(p=>p.kind==Kind.Resistor));
            var led=Order(inventory.Where(p=>p.kind==Kind.Led));
            var d=Order(inventory.Where(p=>p.kind==Kind.Diode));
            var c=Order(inventory.Where(p=>p.kind==Kind.Capacitor));
            var meters=Order(inventory.Where(p=>p.kind==Kind.Meter));
            if(sources.Length!=1||(!structuralFixture&&sources[0].virtualPins)||meters.Length>1)return null;
            var source=sources[0];
            var p=new Plan{source=source,advanced=true};
            // Explicit typed A/B ports; one star per electrical net, with no same-device connection.
            var positive=(part:source,first:true);var negative=(part:source,first:false);
            void Add(params Part[] parts){foreach(var part in parts)if(part!=null&&!p.devices.Contains(part))p.devices.Add(part);}
            (Part part,bool first) A(Part part)=>(part,true);
            (Part part,bool first) B(Part part)=>(part,false);
            void Net(params (Part part,bool first)[] ports)
            {
                if(ports.Any(x=>x.part==null))return;
                foreach(var x in ports)Add(x.part);
                for(int i=1;i<ports.Length;i++)
                    p.links.Add(new Link{a=ports[0].part,aPositive=ports[0].first,b=ports[i].part,bPositive=ports[i].first});
            }
            (Part part,bool first) Switched()
            {
                if(sw.Length==0)return positive;
                Net(positive,A(sw[0]));return B(sw[0]);
            }
            bool Passive()=>led.Length+d.Length+c.Length==0;
            Part UniqueRole(Part[] parts,params string[] names)=>Pick(parts,x=>names.Any(n=>Role(x,n)));
            bool SameValue(Part x,float value)=>x!=null&&x.resistance>0&&Mathf.Abs(x.resistance-value)<=Mathf.Max(.01f,value*.005f);
            float ReadValue(string pattern)
            {
                var m=Regex.Match(intent,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
                return m.Success&&float.TryParse(m.Groups["r"].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out var value)?value:0f;
            }
            Add(source);
            if(automaticBackup)
            {
                // Diode-OR storage grammar: main and backup feed the same protected load;
                // only the charging diode feeds the storage resistor. Native observer owns
                // current, voltage, time and completion. No SPDT or simulated phase changes.
                if(sw.Length!=1||r.Length!=2||led.Length!=1||d.Length!=3||c.Length!=1||meters.Length!=0)return null;
                Part Exact(Part[] parts,string a,string b)=>Pick(parts,x=>ExactPair(x,a,b));
                var main=Exact(d,"D_MAIN_Anode","D_MAIN_Cathode");
                var charging=Exact(d,"D_CHARGE_Anode","D_CHARGE_Cathode");
                var backup=Exact(d,"D_BACKUP_Anode","D_BACKUP_Cathode");
                var charge=Exact(r,"R_CHARGE_Input","R_CHARGE_Output");
                var load=Exact(r,"R_LED_Input","R_LED_Output");
                var storage=Exact(c,"C_STORE_Positive","C_STORE_Negative");
                if(new[]{main,charging,backup,charge,load,storage}.Any(x=>x==null)||
                    new[]{main,charging,backup,charge,load,storage}.Distinct().Count()!=6)return null;
                main.roleLabel="D MAIN";charging.roleLabel="D CHARGE";backup.roleLabel="D BACKUP";
                charge.roleLabel="R CHARGE";load.roleLabel="R LED";storage.roleLabel="C STORE";
                p.family="Automatic diode-OR backup";
                p.phaseHint="Native phases: charge, isolate, sustain, restore and recharge.";
                var head=Switched();
                Net(head,A(main),A(charging));Net(B(charging),A(charge));
                Net(B(charge),A(storage),A(backup));Net(A(load),B(main),B(backup));
                Net(B(load),A(led[0]));Net(negative,B(storage),B(led[0]));
            }
            else if((Has(intent,"bridge balance")||Has(intent,"two parallel voltage dividers")||Has(intent,"balance two voltage dividers"))&&
                Passive()&&r.Length==4&&sw.Length<=1&&meters.Length==1)
            {
                Part lt=UniqueRole(r,"ltop","l_top","left_top","left top");
                Part lb=UniqueRole(r,"lbottom","l_bottom","left_bottom","left bottom");
                Part rt=UniqueRole(r,"rtop","r_top","right_top","right top");
                Part rb=UniqueRole(r,"rbottom","r_bottom","right_bottom","right bottom");
                // Legacy unlabelled bridge: solve the equal-divider ratio from the
                // replacement resistance explicitly stated in native lesson text.
                if(new[]{lt,lb,rt,rb}.Any(x=>x==null))
                {
                    var replacement=Pick(r,x=>x.slot);
                    float required=ReadValue(@"replace\b[^.]{0,120}?\bwith\s+(?<r>\d+(?:\.\d+)?)\s*(?:ohm|ω)");
                    if(replacement==null||required<=0)return null;
                    var fixedR=r.Where(x=>x!=replacement&&x.resistance>0).ToArray();
                    if(fixedR.Length!=3)return null;
                    var solutions=new List<Part[]>();
                    var nativeR1=UniqueRole(fixedR,"r1_","r1 conducting");var nativeR4=UniqueRole(fixedR,"r4_");
                    foreach(var top in fixedR)foreach(var bottom in fixedR.Where(x=>x!=top))
                    {
                        var rightBottom=fixedR.First(x=>x!=top&&x!=bottom);
                        if((nativeR1!=null&&top!=nativeR1)||(nativeR4!=null&&rightBottom!=nativeR4))continue;
                        float expected=required/rightBottom.resistance;
                        float ratio=top.resistance/bottom.resistance;
                        if(Mathf.Abs(ratio-expected)<=expected*.005f)solutions.Add(new[]{top,bottom,rightBottom});
                    }
                    if(solutions.Count!=1)return null;
                    lt=solutions[0][0];lb=solutions[0][1];rt=replacement;rb=solutions[0][2];
                }
                if(new[]{lt,lb,rt,rb}.Distinct().Count()!=4)return null;
                p.family="Differential bridge balance";p.bridge=new[]{lt,lb,rt,rb,meters[0]};var head=Switched();
                Net(head,A(lt),A(rt));Net(B(lt),A(lb));Net(B(rt),A(rb));Net(negative,B(lb),B(rb));
                if(meters.Length==1){Net(A(lb),A(meters[0]));Net(A(rb),B(meters[0]));}
            }
            else if(Has(intent,"three-branch parallel")&&Passive()&&r.Length==3&&sw.Length<=1)
            {
                p.family="Three-branch distribution";var head=Switched();
                Net(new[]{head}.Concat(r.Select(A)).ToArray());Net(new[]{negative}.Concat(r.Select(B)).ToArray());
                if(meters.Length==1){Net(A(r[0]),A(meters[0]));Net(B(r[0]),B(meters[0]));}
            }
            else if(Has(intent,"series")&&Has(intent,"parallel")&&Passive()&&r.Length==3&&sw.Length<=1)
            {
                var common=UniqueRole(r,"series","common","r1_");
                float value=ReadValue(@"r1\s*=\s*(?<r>\d+(?:\.\d+)?)");
                if(common==null&&value>0)common=Pick(r,x=>SameValue(x,value));
                if(common==null)return null; // no arbitrary ordering for advanced candidate
                var branches=r.Where(x=>x!=common).ToArray();
                p.family="Series–parallel resistor network";var head=Switched();
                Net(head,A(common));Net(B(common),A(branches[0]),A(branches[1]));Net(negative,B(branches[0]),B(branches[1]));
                if(meters.Length==1){Net(A(branches[0]),A(meters[0]));Net(B(branches[0]),B(meters[0]));}
            }
            else if((Has(intent,"antiparallel")||Has(intent,"anti-parallel"))&&r.Length==1&&led.Length==1&&d.Length==2&&c.Length==0&&sw.Length<=1)
            {
                var forward=UniqueRole(d,"forward");var reverse=UniqueRole(d,"reverse");
                if(forward==null||reverse==null||forward==reverse)return null;
                p.family="Antiparallel diode network";var head=Switched();
                Net(head,A(r[0]));Net(B(r[0]),A(forward),B(reverse));Net(A(led[0]),B(forward),A(reverse));Net(B(led[0]),negative);
            }
            else if(Has(intent,"diode or gate")&&sw.Length==2&&r.Length==1&&led.Length==1&&d.Length==2&&c.Length==0)
            {
                var da=UniqueRole(d,"or_a");var db=UniqueRole(d,"or_b");
                var sa=UniqueRole(sw,"switcha_","switch_a","switch a");var sb=UniqueRole(sw,"switchb_","switch_b","switch b");
                // Existing legacy dual-switch layout uses SwitchInput/Output for A
                // and an explicitly separate SwitchB pair. Exact aliases only.
                if(sa==null&&sb!=null)sa=Pick(sw,x=>x!=sb&&ContainsId(x.evidence,"SwitchInput")&&ContainsId(x.evidence,"SwitchOutput"));
                if(da==null||db==null||da==db||sa==null||sb==null||sa==sb)return null;
                p.family="Dual-input diode OR";Net(positive,A(sa),A(sb));Net(B(sa),A(da));Net(B(sb),A(db));
                Net(A(r[0]),B(da),B(db));Net(B(r[0]),A(led[0]));Net(B(led[0]),negative);
            }
            else if(Has(intent,"bridge rectifier")&&sw.Length<=1&&r.Length==1&&led.Length==1&&d.Length==4&&c.Length==0)
            {
                var d1=UniqueRole(d,"bridge_1_");var d2=UniqueRole(d,"bridge_2_");var d3=UniqueRole(d,"bridge_3_");var d4=UniqueRole(d,"bridge_4_");
                if(new[]{d1,d2,d3,d4}.Any(x=>x==null)||new[]{d1,d2,d3,d4}.Distinct().Count()!=4||
                    !Has(intent,"d1 and")||!Has(intent,"d4"))return null;
                p.family="Four-diode DC bridge";var head=Switched();
                Net(head,A(d1),B(d3));Net(negative,A(d2),B(d4));Net(A(r[0]),B(d1),B(d2));
                Net(B(r[0]),A(led[0]));Net(B(led[0]),A(d3),A(d4));
            }
            else if(Has(intent,"diode-isolated reservoir")&&sw.Length<=1&&r.Length==2&&led.Length==1&&d.Length==1&&c.Length==1)
            {
                var charge=UniqueRole(r,"charge");var load=UniqueRole(r,"r_led","led resistor");
                if(charge==null||load==null||charge==load)return null;
                p.family="Diode-isolated DC reservoir";var head=Switched();
                Net(head,A(d[0]));Net(B(d[0]),A(charge));Net(B(charge),A(c[0]),A(load));
                Net(B(load),A(led[0]));Net(negative,B(c[0]),B(led[0]));
            }
            else if(Has(intent,"forward-biased")&&!Has(intent,"reverse")&&!Has(intent,"parallel")&&
                r.Length==1&&led.Length==1&&d.Length==3&&c.Length==0&&sw.Length<=1)
            {
                // Long diode strings use the generalized diagram, so a three-diode
                // lesson is not rejected by the older four-element branch layout.
                p.family="Forward diode series";var head=Switched();
                foreach(var part in new[]{r[0]}.Concat(d).Concat(led)){Net(head,A(part));head=B(part);}
                Net(head,negative);
            }
            else return null;
            return Check(p)&&CheckAdvancedPaths(p)?p:null;
        }
        private static Dictionary<(Part,bool),int> WireNets(Plan p)
        {
            var ids=p.Parts.SelectMany(x=>new[]{(x,true),(x,false)}).ToArray();
            var index=ids.Select((x,i)=>(x,i)).ToDictionary(x=>x.x,x=>x.i);
            int[] parent=Enumerable.Range(0,ids.Length).ToArray();
            int Root(int n){while(parent[n]!=n)n=parent[n];return n;}
            foreach(var w in p.links)parent[Root(index[(w.a,w.aPositive)])]=Root(index[(w.b,w.bPositive)]);
            return ids.ToDictionary(x=>x,x=>Root(index[x]));
        }
        private static bool CheckAdvancedPaths(Plan p)
        {
            var nets=WireNets(p);var from=nets[(p.source,true)];var to=nets[(p.source,false)];
            var devices=p.Parts.Where(x=>x!=p.source&&x.kind!=Kind.Meter).ToArray();
            // Structural reachability only, NOT electrical evaluation. Capacitors
            // are considered possible charging paths, and a meter is never a return.
            bool Reach(bool removeResistors,bool needDiode)
            {
                var queue=new Queue<(int net,bool diode)>();var seen=new HashSet<(int,bool)>();
                queue.Enqueue((from,false));seen.Add((from,false));
                while(queue.Count>0)
                {
                    var q=queue.Dequeue();if(q.net==to&&(!needDiode||q.diode))return true;
                    foreach(var device in devices)
                    {
                        if(removeResistors&&device.kind==Kind.Resistor)continue;
                        int a=nets[(device,true)],b=nets[(device,false)];bool polar=device.kind==Kind.Diode||device.kind==Kind.Led;
                        int next=q.net==a?b:(!polar&&q.net==b?a:-1);
                        if(next<0)continue;
                        var state=(next,q.diode||polar);if(seen.Add(state))queue.Enqueue(state);
                    }
                }
                return false;
            }
            if(!Reach(false,false))return false;
            if(devices.Any(x=>x.kind==Kind.Led||x.kind==Kind.Diode)&&(!Reach(false,true)||Reach(true,true)))return false;
            return true;
        }
        private static bool Check(Plan p)
        {
            var all=p.Parts.ToArray();
            if(all.Length>(p.advanced?10:8)||all.Distinct().Count()!=all.Length||all.Length<2)return false;
            if(!p.advanced&&(p.branches.Count<1||p.branches.Count>2||p.prefix.Count>2||p.branches.Any(b=>b.Length<1||b.Length>4)))return false;
            if(p.advanced&&all.Any(x=>!p.links.Any(w=>(w.a==x&&w.aPositive)||(w.b==x&&w.bPositive))||
                !p.links.Any(w=>(w.a==x&&!w.aPositive)||(w.b==x&&!w.bPositive))))return false;
            var pins=new HashSet<SparkTerminal>();
            foreach(var part in all)
            {
                if(!part.virtualPins&&(!part.a||!part.b||part.a==part.b||!pins.Add(part.a)||!pins.Add(part.b)))return false;
            }
            foreach(var branch in p.branches)
                if(branch.Any(x=>x.kind==Kind.Led||x.kind==Kind.Diode)&&!branch.Concat(p.prefix).Any(x=>x.kind==Kind.Resistor))return false;
            // Union only external candidate wires: never union internal device terminals.
            var ids=all.Select((part,i)=>(part,i)).ToDictionary(x=>x.part,x=>x.i);
            int[] parent=Enumerable.Range(0,all.Length*2).ToArray();
            int Root(int a){while(parent[a]!=a)a=parent[a];return a;}
            foreach(var w in p.links)
            {
                if(w.a==w.b||!ids.ContainsKey(w.a)||!ids.ContainsKey(w.b))return false;
                int a=ids[w.a]*2+(w.aPositive?0:1),b=ids[w.b]*2+(w.bPositive?0:1);
                parent[Root(a)]=Root(b);
            }
            // Reject shorts across every element, especially the source.
            for(int i=0;i<all.Length;i++)if(Root(i*2)==Root(i*2+1))return false;
            return true;
        }
        // Semantic mission identity is independent of the old drawing asset and of
        // the runtime observer's current stage. This is a read-only teaching model.
        internal static bool IsAutomaticBackupMission(SparkLevelDefinition definition)
        {
            if(!definition)return false;
            string intent=definition.DisplayName+" "+definition.Description;
            return Has(intent,"three-diode automatic capacitor backup")&&Has(intent,"no SPDT is used");
        }

        private static SparkNativeCircuitIntelligence CaptureAutomaticBackup(SparkLevelLayout l,
            SparkCircuitSystem circuit,List<SparkShelfSlot> slots)
        {
            var bindings=l.SceneBindings;
            SparkNativeCircuitIntelligence Fail(string reason)
            {
                Debug.LogWarning("[Native Draw] Automatic backup reference withheld: "+reason,l);
                return null;
            }
            if(!l.GetComponentsInChildren<MonoBehaviour>(true).Any(x=>x&&x.GetType().Name=="SparkLevel29AutomaticBackup"))
                return Fail("native phase observer not found");
            var supplies=l.LevelDefinition.PowerSources;
            if(supplies==null||supplies.Length!=1||supplies[0]==null)return Fail("unique native supply declaration missing");

            // Resolve exact native aliases directly. Reverse alias lookup is not the
            // authority and unrelated shared-layout stock is never a role candidate.
            Part Fixed(Kind kind,string a,string b)
            {
                if(bindings.ResolveLiveTerminal(l,a,out var ta)!=SparkLevelSceneBindings.TerminalResolution.Resolved||
                    bindings.ResolveLiveTerminal(l,b,out var tb)!=SparkLevelSceneBindings.TerminalResolution.Resolved||
                    !Live(ta)||!Live(tb)||ta==tb||ta.Owner!=tb.Owner||
                    !(ta.Owner is SparkElectricalComponent owner)||!Own(l,owner.transform))return null;
                var part=Typed(owner,bindings);
                if(part==null||part.kind!=kind||part.a!=ta||part.b!=tb||part.virtualPins)return null;
                part.evidence=a+" "+b;
                return part;
            }
            var source=Fixed(Kind.Source,supplies[0].PositiveTerminalId,supplies[0].NegativeTerminalId);
            var mainSwitch=Fixed(Kind.Switch,"SwitchInput","SwitchOutput");
            var led=Fixed(Kind.Led,"LED_Anode","LED_Cathode");
            if(source==null||mainSwitch==null||led==null)return Fail("fixed supply, MAIN or load LED aliases not resolved");
            source.label=supplies[0].NominalVoltage.ToString("0.##")+" V nominal";
            mainSwitch.roleLabel="MAIN";

            Part Workstation(Kind kind,string component,string a,string b)
            {
                // Workstation metadata describes the intended role even while the
                // bridge is refreshing. It cannot authorize an electrical connection.
                if(!bindings.IsComponentIdDeclared(component)||!bindings.IsTerminalIdDeclared(a)||!bindings.IsTerminalIdDeclared(b))return null;
                var slot=slots.Where(x=>x&&x.Kind==SparkShelfSlotKind.Workstation&&
                    x.HasValidSmartBindingIds&&x.RuntimeComponentId==component&&
                    x.RuntimeTerminalAId==a&&x.RuntimeTerminalBId==b&&
                    Own(l,x.transform)&&Own(l,x.Anchor)&&x.gameObject.activeInHierarchy&&x.Anchor.gameObject.activeInHierarchy&&
                    ShelfKind(x.Category)==kind).Take(2).ToArray();
                if(slot.Length!=1)return null;
                var station=slot[0];
                var ar=bindings.ResolveLiveTerminal(l,a,out var ta);
                var br=bindings.ResolveLiveTerminal(l,b,out var tb);
                // A pending/stale/ambiguous runtime alias never becomes a live port.
                // The real physical footprint is still available as a labelled proposal.
                Part part=null;
                if(station.InstalledItem&&ar==SparkLevelSceneBindings.TerminalResolution.Resolved&&
                    br==SparkLevelSceneBindings.TerminalResolution.Resolved&&Live(ta)&&Live(tb)&&ta!=tb&&
                    ta.Owner==tb.Owner&&ta.Owner is SparkElectricalComponent owner&&
                    owner.GetComponentInParent<SparkShelfItem>()==station.InstalledItem)
                {
                    var typed=Typed(owner,bindings);
                    if(typed!=null&&typed.kind==kind&&!typed.virtualPins)
                    {
                        if(typed.a==ta&&typed.b==tb)part=typed;
                        else if(kind==Kind.Resistor&&typed.a==tb&&typed.b==ta)
                        {
                            // Resistors are non-polar; retain the declared A/B identity.
                            typed.a=ta;typed.b=tb;part=typed;
                        }
                    }
                }
                // Never use stale terminal coordinates for an unpopulated/pending slot.
                if(part==null)part=new Part{kind=kind,label=kind.ToString(),virtualPins=true};
                part.slot=station;part.anchor=station.Anchor;part.key=station.SlotId;
                part.evidence=component+" "+a+" "+b;
                return part;
            }
            var roles=new[]{
                Workstation(Kind.Diode,"D_MAIN_Component","D_MAIN_Anode","D_MAIN_Cathode"),
                Workstation(Kind.Diode,"D_CHARGE_Component","D_CHARGE_Anode","D_CHARGE_Cathode"),
                Workstation(Kind.Resistor,"R_CHARGE_Component","R_CHARGE_Input","R_CHARGE_Output"),
                Workstation(Kind.Capacitor,"C_STORE_Component","C_STORE_Positive","C_STORE_Negative"),
                Workstation(Kind.Resistor,"R_LED_Component","R_LED_Input","R_LED_Output"),
                Workstation(Kind.Diode,"D_BACKUP_Component","D_BACKUP_Anode","D_BACKUP_Cathode")
            };
            if(roles.Any(x=>x==null)||roles.Select(x=>x.slot).Distinct().Count()!=roles.Length)
                return Fail("one or more declared workstation roles missing or ambiguous");
            var inventory=new[]{source,mainSwitch,led}.Concat(roles).ToList();
            var plan=Synthesize(l.LevelDefinition.DisplayName+" "+l.LevelDefinition.Description,inventory);
            if(plan==null)return Fail("role topology failed structural checks");
            return new SparkNativeCircuitIntelligence(l,plan,circuit);
        }

        internal static SparkNativeCircuitIntelligence Capture(SparkLevelLayout l,SparkCircuitSystem circuit,List<SparkShelfSlot> slots,SparkNativeDrawCatalog.Record record,bool withheldSourceConflict=false)
        {
            if(!l||!l.LevelDefinition||!l.SceneBindings)return null;
            if(IsAutomaticBackupMission(l.LevelDefinition))return CaptureAutomaticBackup(l,circuit,slots);
            var sources=l.LevelDefinition.PowerSources;
            if(sources==null||sources.Length!=1||sources[0]==null)return null;
            var inventory=Discover(l,l.SceneBindings,slots,record);
            var source=inventory.FirstOrDefault(p=>p.kind==Kind.Source);
            if(source==null||
                l.SceneBindings.ResolveLiveTerminal(l,sources[0].PositiveTerminalId,out var positive)!=SparkLevelSceneBindings.TerminalResolution.Resolved||
                l.SceneBindings.ResolveLiveTerminal(l,sources[0].NegativeTerminalId,out var negative)!=SparkLevelSceneBindings.TerminalResolution.Resolved||
                positive!=source.a||negative!=source.b)return null;
            source.label=sources[0].NominalVoltage.ToString("0.##")+" V nominal";
            string intent=l.LevelDefinition.DisplayName+" "+l.LevelDefinition.Description;
            // RC lessons can share a scene with dormant indicator fixtures. A non-targeted
            // indicator explicitly absent from the lesson intent is not a charging branch.
            if((Has(intent,"RC charging")||Has(intent,"capacitor charg"))&&!Has(intent,"LED"))
                inventory.RemoveAll(p=>p.kind==Kind.Led&&!p.slot&&p.objectiveIndex==int.MaxValue);
            // Shared prefab fixtures are often dormant indicators. If a lesson explicitly
            // names one LED and exactly one typed LED owns a native target pair, ignore
            // non-targeted non-slot indicators in this candidate only.
            if((Has(intent,"green LED")||Has(intent,"LED indicator")||Has(intent,"LED load"))&&
                inventory.Count(x=>x.kind==Kind.Led&&x.objectiveIndex!=int.MaxValue)==1)
                inventory.RemoveAll(x=>x.kind==Kind.Led&&!x.slot&&x.objectiveIndex==int.MaxValue);
            // In slot-driven diode lessons, unbound non-slot stock is not a second
            // electrical role; retain every bound fixed device and all real slots.
            if(Has(intent,"diode")&&inventory.Any(x=>x.slot&&x.kind==Kind.Diode))
                inventory.RemoveAll(x=>!x.slot&&(x.kind==Kind.Resistor||x.kind==Kind.Diode)&&string.IsNullOrWhiteSpace(x.evidence));
            // A bridge balance objective names the resistor network, not unrelated dormant LEDs.
            if(Has(intent,"bridge balance")||Has(intent,"balance two voltage dividers"))
                inventory.RemoveAll(x=>x.kind==Kind.Led&&!x.slot&&x.objectiveIndex==int.MaxValue);
            // A three-branch resistive distribution mission specifies native branch objectives.
            // Only exclude non-targeted indicators/meters and unbound stock; keep declared
            // fixed resistors and the actual R2 workstation footprint, never invent a part.
            if(Has(intent,"three-branch parallel")&&Has(intent,"power network"))
            {
                inventory.RemoveAll(x=>!x.slot&&x.objectiveIndex==int.MaxValue&&
                    (x.kind==Kind.Meter||x.kind==Kind.Led||
                     (x.kind==Kind.Resistor&&(!x.a||!x.b||
                      !l.SceneBindings.TryGetTerminalId(x.a,out _)||!l.SceneBindings.TryGetTerminalId(x.b,out _)))));
            }
            // Do not substitute an unrelated indicator for an explicitly authored LED target.
            foreach(var target in l.LevelDefinition.Targets??Array.Empty<SparkLevelTarget>())
            {
                if(target==null||!target.HasRequiredConnectionPair)continue;
                if(l.SceneBindings.TryGetAuthoredTerminalForTeaching(target.RequiredPositiveTerminalId,out var ta)&&
                    l.SceneBindings.TryGetAuthoredTerminalForTeaching(target.RequiredNegativeTerminalId,out var tb)&&
                    ta&&tb&&ta.Owner==tb.Owner&&ta.Owner is SparkLED&&
                    inventory.Count(part=>part.kind==Kind.Led&&ContainsId(part.evidence,target.RequiredPositiveTerminalId)&&
                        ContainsId(part.evidence,target.RequiredNegativeTerminalId))!=1)return null;
            }
            // A contradicted authored direct LED path is never rendered as a valid native
            // solution. Offer a separate protected series teaching candidate only if
            // the native lesson names the resistor and the unique physical resistor
            // and LED are themselves exactly bound. No inferred/virtual replacement.
            if(withheldSourceConflict)
            {
                if(!Has(intent,"use of register")&&!Has(intent,"use of resistor")&&!Has(intent,"current limit"))return null;
                var resistors=inventory.Where(x=>x.kind==Kind.Resistor).ToArray();
                var indicators=inventory.Where(x=>x.kind==Kind.Led).ToArray();
                bool Bound(Part x)=>!x.virtualPins&&x.a&&x.b&&
                    l.SceneBindings.TryGetTerminalId(x.a,out _)&&l.SceneBindings.TryGetTerminalId(x.b,out _);
                if(resistors.Length!=1||indicators.Length!=1||!Bound(resistors[0])||
                    !Bound(indicators[0])||resistors[0].resistance<=0||
                    indicators[0].objectiveIndex==int.MaxValue)return null;
                var protectedPlan=Synthesize("Current limiter LED series",inventory);
                if(protectedPlan==null)return null;
                protectedPlan.phaseHint="Native authored direct LED path withheld. Series-resistor teaching alternative only; native mission acceptance unverified.";
                return new SparkNativeCircuitIntelligence(l,protectedPlan,circuit);
            }
            var plan=Synthesize(intent,inventory);
            return plan==null?null:new SparkNativeCircuitIntelligence(l,plan,circuit);
        }
        // Only offer a complete bridge over native pages when every authoritative
        // reference edge is represented by the same external candidate net.
        internal bool MatchesBridgeReference(IEnumerable<(SparkTerminal a,SparkTerminal b)> reference)
        {
            if(plan.bridge==null)return false;
            var nets=WireNets(plan);
            var pins=new Dictionary<SparkTerminal,int>();
            foreach(var part in plan.Parts)
                foreach(bool first in new[]{true,false})
                {
                    var pin=Pin(part,first);
                    if(pin)pins[pin]=nets[(part,first)];
                }
            var pairs=reference.ToArray();
            return pairs.Length>0&&pairs.All(w=>w.a&&w.b&&pins.TryGetValue(w.a,out var x)&&
                pins.TryGetValue(w.b,out var y)&&x==y);
        }
        internal int AuditPendingDevices=>plan.Parts.Count(p=>p.virtualPins&&(!p.Empty||p.slot.Occupant));
        internal int AuditProposedConnections=>plan.links.Count;
        internal string Summary=>plan.family+" · "+plan.links.Count+" proposed connections · "+
            plan.Parts.Count(p=>p.Empty&&!p.slot.Occupant)+" empty footprints · "+plan.Parts.Count(p=>p.virtualPins&&(!p.Empty||p.slot.Occupant))+" pending/inactive devices. "+
            (actualAvailable?actualMatches+" exact pairs already in live registry. ":"")+
            (string.IsNullOrEmpty(plan.phaseHint)?"":plan.phaseHint+" ")+
            "Candidate only. Native electrical checks and objectives decide success.";
        internal SparkEngineeringVisualV6 Render()
        {
            var v=new SparkEngineeringVisualV6(layout);
            var locations=new Dictionary<Part,(Vector2 a,Vector2 b)>();
            if(plan.advanced)
            {
                if(plan.bridge!=null)RenderBridge();else if(plan.family=="Automatic diode-OR backup")RenderAutomaticBackup();else RenderAdvanced();
                v.Label(new Vector2(.5f,.045f),plan.bridge!=null||plan.family=="Automatic diode-OR backup"?"PROPOSED • VERIFY NATIVE OBJECTIVES":"PROPOSED • MATCH NET LABELS • VERIFY NATIVE",Amber,0,.82f);
                return v;
            }
            float top=.73f, bottom=.15f, left=.10f,right=.94f;
            // Supply is vertical; positive at top. All other symbols run left-to-right.
            var source=plan.source;
            var sa=new Vector2(left,top);var sb=new Vector2(left,bottom);
            Draw(source,new Vector2(left,.44f),true,.065f);
            Stroke(Cyan,sa,locations[source].a);Stroke(Cyan,sb,locations[source].b);
            var prefix=plan.prefix;
            bool split=plan.branches.Count==2;
            var branch0=plan.branches[0];
            if(!split)
            {
                var chain=prefix.Concat(branch0).ToArray();
                float start=.25f,end=.84f;
                for(int i=0;i<chain.Length;i++)
                    Draw(chain[i],new Vector2(chain.Length==1?.54f:Mathf.Lerp(start,end,i/(float)(chain.Length-1)),top),false,
                        Mathf.Min(.055f,.22f/Mathf.Max(2,chain.Length-1)));
                var prev=sa;Part previous=source;bool first=true;
                foreach(var p in chain)
                {
                    Connect(previous,first,p,true,prev,locations[p].a);
                    prev=locations[p].b;previous=p;first=false;
                }
                Connect(previous,false,source,false,prev,new Vector2(right,top),new Vector2(right,bottom),sb);
                if(plan.meter!=null)
                {
                    var target=locations[plan.measure];
                    float cx=(target.a.x+target.b.x)*.5f;
                    Draw(plan.meter,new Vector2(cx,.38f),false,Mathf.Min(.04f,(target.b.x-target.a.x)*.38f));
                    var m=locations[plan.meter];
                    Connect(plan.measure,true,plan.meter,true,target.a,new Vector2(target.a.x,.38f),m.a);
                    Connect(plan.measure,false,plan.meter,false,target.b,new Vector2(target.b.x,.38f),m.b);
                    v.Ring(target.a,.008f,Cyan,0);v.Ring(target.b,.008f,Cyan,0);
                }
            }
            else
            {
                float junction=prefix.Count==0?.22f:prefix.Count==1?.43f:.51f;
                var prev=sa;Part head=source;bool headFirst=true;
                for(int i=0;i<prefix.Count;i++)
                {
                    Draw(prefix[i],new Vector2(.22f+i*.15f,top),false,.045f);
                    Connect(head,headFirst,prefix[i],true,prev,locations[prefix[i]].a);
                    prev=locations[prefix[i]].b;head=prefix[i];headFirst=false;
                }
                for(int row=0;row<2;row++)
                {
                    float y=row==0?top:.37f;
                    var branch=plan.branches[row];Part previous=head;bool first=headFirst;
                    var headPoint=prev;var from=prev;
                    for(int i=0;i<branch.Length;i++)
                    {
                        float x=branch.Length==1?(junction+right)*.5f:Mathf.Lerp(junction+.12f,right-.10f,i/(float)(branch.Length-1));
                        Draw(branch[i],new Vector2(x,y),false,.045f);
                        if(i==0)Connect(previous,first,branch[i],true,headPoint,new Vector2(junction,top),new Vector2(junction,y),locations[branch[i]].a);
                        else Connect(previous,first,branch[i],true,from,locations[branch[i]].a);
                        from=locations[branch[i]].b;previous=branch[i];first=false;
                    }
                    Connect(previous,false,source,false,from,new Vector2(right,y),new Vector2(right,bottom),sb);
                }
                v.Ring(new Vector2(junction,top),.008f,Cyan,0);v.Ring(new Vector2(right,.37f),.008f,Cyan,0);
            }
            v.Label(new Vector2(.5f,.055f),"PROPOSED • VERIFY NATIVE OBJECTIVES",Amber,0,.77f);
            return v;
            void RenderAutomaticBackup()
            {
                // One conventional schematic: MAIN/load on top, charging branch
                // below, storage and directional backup diode joined at the centre.
                // Each Connect is also the exact corresponding world guide group.
                Part RolePart(string role)=>plan.Parts.Single(x=>x.roleLabel==role);
                var supply=plan.source;var sw=plan.Parts.Single(x=>x.kind==Kind.Switch);
                var led=plan.Parts.Single(x=>x.kind==Kind.Led);
                var main=RolePart("D MAIN");var charging=RolePart("D CHARGE");
                var backup=RolePart("D BACKUP");var charge=RolePart("R CHARGE");
                var load=RolePart("R LED");var cap=RolePart("C STORE");
                const float top=.79f, mid=.47f, ground=.12f, storeX=.68f;
                Draw(supply,new Vector2(.085f,.49f),true,.06f);
                Draw(sw,new Vector2(.25f,top),false,.05f);
                Draw(main,new Vector2(.45f,top),false,.05f);
                Draw(load,new Vector2(.82f,top),false,.05f);
                Draw(led,new Vector2(.94f,.45f),true,.05f);
                Draw(charging,new Vector2(.40f,mid),false,.047f);
                Draw(charge,new Vector2(.56f,mid),false,.047f);
                Draw(cap,new Vector2(storeX,.28f),true,.05f);
                Draw(backup,new Vector2(storeX,.635f),true,.05f,true);
                var hi=new Vector2(.085f,top);var lo=new Vector2(.085f,ground);
                var switched=new Vector2(.32f,top);var storage=new Vector2(storeX,mid);
                var output=new Vector2(storeX,top);
                Connect(supply,true,sw,true,locations[supply].a,hi,locations[sw].a);
                Connect(sw,false,main,true,locations[sw].b,locations[main].a);
                Connect(sw,false,charging,true,locations[sw].b,switched,new Vector2(switched.x,mid),locations[charging].a);
                Connect(charging,false,charge,true,locations[charging].b,locations[charge].a);
                Connect(charge,false,cap,true,locations[charge].b,storage,locations[cap].a);
                Connect(charge,false,backup,true,locations[charge].b,storage,locations[backup].a);
                Connect(load,true,main,false,locations[load].a,locations[main].b);
                Connect(load,true,backup,false,locations[load].a,output,locations[backup].b);
                Connect(load,false,led,true,locations[load].b,new Vector2(.94f,top),locations[led].a);
                Connect(supply,false,cap,false,locations[supply].b,lo,new Vector2(storeX,ground),locations[cap].b);
                Connect(supply,false,led,false,locations[supply].b,lo,new Vector2(.94f,ground),locations[led].b);
                v.Ring(switched,.008f,Cyan,0);v.Ring(storage,.008f,Cyan,0);
                v.Ring(output,.008f,Cyan,0);v.Ring(new Vector2(storeX,ground),.008f,Cyan,0);
            }
            void RenderBridge()
            {
                var lt=plan.bridge[0];var lb=plan.bridge[1];var rt=plan.bridge[2];
                var rb=plan.bridge[3];var meter=plan.bridge[4];
                var bridgeSource=plan.source;var sw=plan.Parts.FirstOrDefault(x=>x.kind==Kind.Switch);
                Draw(bridgeSource,new Vector2(.09f,.48f),true,.055f);
                if(sw!=null)Draw(sw,new Vector2(.29f,.85f),false,.05f);
                Draw(lt,new Vector2(.47f,.69f),true,.05f);
                Draw(lb,new Vector2(.47f,.28f),true,.05f);
                Draw(rt,new Vector2(.82f,.69f),true,.05f);
                Draw(rb,new Vector2(.82f,.28f),true,.05f);
                Draw(meter,new Vector2(.645f,.48f),false,.04f);
                var hi=new Vector2(.09f,.85f);var lo=new Vector2(.09f,.13f);
                Stroke(Cyan,locations[bridgeSource].a,hi);Stroke(Cyan,locations[bridgeSource].b,lo);
                Vector2 head=hi;
                if(sw!=null){Connect(bridgeSource,true,sw,true,hi,locations[sw].a);head=locations[sw].b;}
                var power=sw??bridgeSource;bool powerFirst=sw==null;
                Connect(power,powerFirst,lt,true,head,new Vector2(.47f,.85f),locations[lt].a);
                Connect(power,powerFirst,rt,true,head,new Vector2(.82f,.85f),locations[rt].a);
                Connect(lt,false,lb,true,locations[lt].b,locations[lb].a);
                Connect(rt,false,rb,true,locations[rt].b,locations[rb].a);
                Connect(bridgeSource,false,lb,false,lo,new Vector2(.47f,.13f),locations[lb].b);
                Connect(bridgeSource,false,rb,false,lo,new Vector2(.82f,.13f),locations[rb].b);
                Connect(lb,true,meter,true,locations[lb].a,new Vector2(.47f,.48f),locations[meter].a);
                Connect(rb,true,meter,false,locations[rb].a,new Vector2(.82f,.48f),locations[meter].b);
                foreach(float x in new[]{.47f,.82f})v.Ring(new Vector2(x,.48f),.008f,Cyan,0);
            }
            void RenderAdvanced()
            {
                var parts=plan.Parts.ToArray();var boxes=new List<Rect>();
                int columns=parts.Length<=6?3:4;int rows=(parts.Length+columns-1)/columns;
                for(int i=0;i<parts.Length;i++)
                {
                    float x=Mathf.Lerp(.14f,.86f,(i%columns)/(float)(columns-1));
                    float y=rows==1?.62f:Mathf.Lerp(.80f,rows>=3?.24f:.32f,(i/columns)/(float)(rows-1));
                    var center=new Vector2(x,y);float half=.062f;
                    Draw(parts[i],center,false,half);
                    boxes.Add(new Rect(center-new Vector2(half,.052f),new Vector2(half*2,.104f)));
                }
                var nets=WireNets(plan);var labels=nets.Values.Distinct().OrderBy(n=>n).ToArray();
                var shared=nets.GroupBy(x=>x.Value).ToDictionary(g=>g.Key,g=>g.Count());
                var groups=new Dictionary<int,int>();var labelled=new HashSet<(Part,bool)>();var reserved=new HashSet<int>();
                var palette=new[]{Cyan,Green,new Color(.80f,.66f,1f),new Color(.95f,.77f,.38f),new Color(.45f,.74f,1f),new Color(.98f,.56f,.72f)};
                foreach(var edge in plan.links)
                {
                    int net=nets[(edge.a,edge.aPositive)],index=Array.IndexOf(labels,net);
                    Color color=palette[index%palette.Length];
                    if(!groups.TryGetValue(net,out int group)){group=v.NewGroup();groups.Add(net,group);}
                    var a=edge.aPositive?locations[edge.a].a:locations[edge.a].b;
                    var b=edge.bPositive?locations[edge.b].a:locations[edge.b].b;
                    var route=shared[net]==2?SparkEngineeringRouteV6.Find(a,b,boxes,reserved):null;
                    if(route!=null)v.Line(color,group,2.1f,false,route);
                    else
                    {
                        // Collision-safe electrical net names; shared labels are a common
                        // node, not an invented physical crossing. Each candidate pair
                        // still gets its own real 3D guide in the same reveal group.
                        Mark(edge.a,edge.aPositive,a);Mark(edge.b,edge.bPositive,b);
                    }
                    WorldGuide(edge.a,edge.aPositive,edge.b,edge.bPositive,group,false);
                    void Mark(Part part,bool first,Vector2 point)
                    {
                        if(!labelled.Add((part,first)))return;
                        v.Ring(point,.009f,color,group);
                        v.Label(point+new Vector2(0,.035f),"N"+(index+1),color,group,.09f);
                    }
                }
            }
            Transform World(Part p,bool first,out Vector3 offset)
            {
                offset=Vector3.zero;
                var pin=Pin(p,first);
                if(Live(pin)&&Own(layout,pin.transform))return pin.transform;
                if(!p.slot)
                {
                    // Actual authored endpoint coordinates only, if visible. Amber guide, never a live pin.
                    var authored=first?p.a:p.b;
                    return p.virtualPins&&authored&&Own(layout,authored.transform)&&
                        authored.gameObject.activeInHierarchy?authored.transform:null;
                }
                if(!Own(layout,p.slot.Anchor)||!p.slot.Anchor.gameObject.activeInHierarchy)return null;
                if(SparkEngineeringVisualV6.TrySlotBox(p.slot.Anchor,out var box))
                {
                    var size=box.size;var scale=box.transform.lossyScale;
                    if(Mathf.Abs(size.x*scale.x)<=1.3f&&Mathf.Abs(size.z*scale.z)<=1.3f&&
                        Mathf.Abs(size.y*scale.y)<=.35f)
                    {
                        var local=box.center+new Vector3(size.x*(first?-.42f:.42f),size.y*.5f,0);
                        var point=box.transform.TransformPoint(local);
                        if(SparkEngineeringVisualV6.Finite(point))
                        {offset=p.slot.Anchor.InverseTransformPoint(point);return p.slot.Anchor;}
                    }
                }
                // Missing/unusable collider: bounded visual endpoints at the real slot anchor.
                // These are markers only, never substitute electrical terminals.
                var anchor=p.slot.Anchor;
                var axis=Vector3.ProjectOnPlane(anchor.right,layout.transform.up);
                if(axis.sqrMagnitude<.0001f)axis=layout.transform.right;
                axis.Normalize();
                const float half=.065f;
                offset=anchor.InverseTransformVector(axis*(first?-half:half));
                return anchor;
            }
            void Stroke(Color color,params Vector2[] pts)=>v.Line(color,0,2.1f,false,pts);
            void Connect(Part a,bool ap,Part b,bool bp,params Vector2[] pts)
            {
                if(!plan.links.Any(w=>w.a==a&&w.aPositive==ap&&w.b==b&&w.bPositive==bp))return;
                int group=v.NewGroup();v.Line(Cyan,group,2.1f,false,pts);
                WorldGuide(a,ap,b,bp,group,true);
            }
            void WorldGuide(Part a,bool ap,Part b,bool bp,int group,bool markers)
            {
                var wa=World(a,ap,out var oa);var wb=World(b,bp,out var ob);
                // Same animation group in 2D and 3D; slot anchor is a visual marker, not an electrical port.
                if(wa&&wb&&(wa!=wb||oa!=ob))v.Connect(wa,wb,Amber,group,oa,ob);
                if(markers){if(wa)v.Terminal(wa,Amber,group,oa);if(wb)v.Terminal(wb,Amber,group,ob);}
            }
            void Draw(Part p,Vector2 center,bool vertical,float half,bool reverse=false)
            {
                var c=p.Empty||p.virtualPins?Amber:White;int group=v.NewGroup();
                Vector2 P(float x,float y)=>center+(vertical?new Vector2(y,reverse?x:-x):new Vector2(reverse?-x:x,y));
                void L(params Vector2[] pts)=>v.Line(c,group,2f,false,pts);
                var a=P(-half,0);var b=P(half,0);locations[p]=(a,b);
                float k=half/.055f;
                switch(p.kind)
                {
                    case Kind.Source:
                        L(a,P(-.015f,0));L(P(-.015f,-.044f),P(-.015f,.044f));L(P(.015f,-.027f),P(.015f,.027f));L(P(.015f,0),b);
                        v.Label(P(-.068f,-.036f),"+",c,group,.06f);v.Label(P(.068f,-.036f),"−",c,group,.06f);break;
                    case Kind.Switch:
                        v.Ring(a,.006f,c,group);v.Ring(b,.006f,c,group);L(a,P(half*.8f,.040f));break;
                    case Kind.Resistor:
                        L(a,P(-.038f*k,.023f),P(-.022f*k,-.023f),P(-.008f*k,.023f),P(.008f*k,-.023f),P(.022f*k,.023f),P(.038f*k,-.023f),b);break;
                    case Kind.Capacitor:
                        L(a,P(-.012f,0));L(P(-.012f,-.035f),P(-.012f,.035f));L(P(.012f,-.035f),P(.012f,.035f));L(P(.012f,0),b);
                        v.Label(P(-.026f,.044f),"+",c,group,.06f);break;
                    case Kind.Led:case Kind.Diode:
                        L(a,P(-half*.72f,0));v.Line(c,group,2f,true,P(-half*.72f,-.025f),P(-half*.72f,.025f),P(half*.6f,0));
                        L(P(half*.6f,-.032f),P(half*.6f,.032f));L(P(half*.6f,0),b);
                        if(p.kind==Kind.Led){L(P(0,.038f),P(.026f,.061f),P(.015f,.061f));L(P(.02f,.039f),P(.046f,.062f),P(.035f,.062f));}break;
                    case Kind.Meter:
                        v.Ring(center,half*.78f,c,group);v.Label(center,"V",c,group,.10f);break;
                }
                v.Ring(a,.006f,c,group);v.Ring(b,.006f,c,group);
                if(p.Empty||p.virtualPins)
                {
                    var h=new Vector2(half+.012f,.047f);var corners=new[]{center-h,center+new Vector2(h.x,-h.y),center+h,center+new Vector2(-h.x,h.y)};
                    for(int s=0;s<4;s++)for(int j=0;j<4;j++)
                        L(Vector2.Lerp(corners[s],corners[(s+1)%4],j/4f),Vector2.Lerp(corners[s],corners[(s+1)%4],(j+.57f)/4f));
                }
                string label=p.Empty?Clip(p.key,14)+" • EMPTY":Clip(p.label,16);
                if(plan.advanced&&p.slot)label=p.Empty?Clip(p.key,12)+" (empty)":Clip(p.key,10)+" "+Clip(p.label,8);
                if(!p.Empty&&p.virtualPins)label=Clip(p.label,10)+" • UNBOUND";
                if(!string.IsNullOrEmpty(p.roleLabel))label=p.Empty?p.roleLabel+(p.slot.Occupant?" • PENDING":" • EMPTY"):
                    p.roleLabel+(p.virtualPins?" • UNBOUND":p.kind==Kind.Resistor?" "+Clip(p.label,7):"");
                if(vertical)v.Label(center+new Vector2(p.kind==Kind.Source?.085f:-.085f,0),label,c,group,p.kind==Kind.Source?.15f:.11f);
                else v.Label(center+new Vector2(0,-.075f),label,c,group,.17f);
                // An installed slot is a real device, not the whole workstation hierarchy.
                if(!p.virtualPins&&Live(p.a)&&Live(p.b)&&p.a.Owner&&p.a.Owner==p.b.Owner&&
                    Own(layout,p.a.Owner.transform)&&Own(layout,p.a.transform)&&Own(layout,p.b.transform))
                    v.Footprint(p.a.Owner.transform,p.a.transform,p.b.transform,c,group);
                else if(p.slot&&Own(layout,p.slot.Anchor))v.Highlight(p.slot.Anchor,c,group);
                else if(Own(layout,p.anchor))v.Highlight(p.anchor,c,group);
            }
        }
        internal static string SelfTest()
        {
            // Pure grammar + structural checks, no scene mutation. Virtual test ports
            // emulate typed footprint endpoints; exactly one source is required.
            Part T(Kind k,string key)=>new Part{kind=k,key=key,label=key,evidence=key,virtualPins=true};
            // Runtime source requires real pins; structural fixtures explicitly bypass only that capture gate.
            var s=T(Kind.Source,"s");var r=T(Kind.Resistor,"r");var l=T(Kind.Led,"led");
            if(Synthesize("current limiter",new List<Part>{s,r,l})!=null)return "FAIL: virtual supply accepted";
            var sw=T(Kind.Switch,"sw");var r2=T(Kind.Resistor,"r2");var r3=T(Kind.Resistor,"r3");
            var l2=T(Kind.Led,"led2");var cap=T(Kind.Capacitor,"cap");var meter=T(Kind.Meter,"meter");
            Plan Make(string intent,params Part[] parts)=>Synthesize(intent,new List<Part>(parts),true);
            if(Make("current limiter",s,sw,r,l)?.links.Count!=4)return "FAIL: current-limiter synthesis";
            if(Make("voltage divider",s,sw,r,r2,meter)?.links.Count!=6)return "FAIL: divider synthesis";
            if(Make("RC charging",s,sw,r,cap,meter)?.links.Count!=6)return "FAIL: RC synthesis";
            if(Make("parallel LED",s,sw,r,r2,l,l2)?.links.Count!=7)return "FAIL: parallel synthesis";
            if(Make("series-parallel LED",s,sw,r,r2,r3,l,l2)!=null)return "FAIL: ambiguous common resistor";
            var common=T(Kind.Resistor,"R_COMMON_Input"); 
            if(Make("series-parallel LED",s,sw,common,r2,r3,l,l2)?.links.Count!=8)return "FAIL: series-parallel synthesis";
            var red=T(Kind.Resistor,"R_RED_Input");var green=T(Kind.Resistor,"R_GREEN_Input");
            var redLed=T(Kind.Led,"red LED");var greenLed=T(Kind.Led,"green LED");
            if(Make("series-parallel red LED and green LED",s,sw,common,red,green,redLed,greenLed)?.links.Count!=8)return "FAIL: role branch synthesis";
            if(Make("series-parallel red LED and green LED",s,sw,common,r2,r3,redLed,greenLed)!=null)return "FAIL: ambiguous branch roles";
            if(Make("fault detective parallel LED",s,sw,r,r2,l,l2)!=null)return "FAIL: specialist gate";
            if(Make("current limiter",s,sw,l)!=null)return "FAIL: missing resistor";
            var lt=T(Kind.Resistor,"R_LTOP_Input");var lb=T(Kind.Resistor,"R_LBOTTOM_Input");
            var rt=T(Kind.Resistor,"R_RTOP_Input");var rb=T(Kind.Resistor,"R_RBOTTOM_Input");
            if(Make("bridge balance two parallel voltage dividers",s,sw,lt,lb,rt,rb,meter)?.links.Count!=9)return "FAIL: bridge grammar";
            if(Make("three-branch parallel power network",s,sw,r,r2,r3,meter)?.links.Count!=9)return "FAIL: distribution grammar";
            var fwd=T(Kind.Diode,"D_FORWARD_Anode");var rev=T(Kind.Diode,"D_REVERSE_Anode");
            if(Make("two antiparallel diodes",s,sw,r,l,fwd,rev)?.links.Count!=7)return "FAIL: antiparallel grammar";
            var sa=T(Kind.Switch,"SwitchA_Input");var sb=T(Kind.Switch,"SwitchB_Input");
            var da=T(Kind.Diode,"D_OR_A_Anode");var db=T(Kind.Diode,"D_OR_B_Anode");
            if(Make("diode OR gate",s,sa,sb,r,l,da,db)?.links.Count!=8)return "FAIL: diode OR grammar";
            var d1=T(Kind.Diode,"D_BRIDGE_1_Anode");var d2=T(Kind.Diode,"D_BRIDGE_2_Anode");
            var d3=T(Kind.Diode,"D_BRIDGE_3_Anode");var d4=T(Kind.Diode,"D_BRIDGE_4_Anode");
            if(Make("bridge rectifier D1 and D4",s,sw,r,l,d1,d2,d3,d4)?.links.Count!=10)return "FAIL: rectifier grammar";
            var charge=T(Kind.Resistor,"R_CHARGE_Input");var load=T(Kind.Resistor,"R_LED_Input");
            if(Make("diode-isolated reservoir",s,sw,charge,load,l,d1,cap)?.links.Count!=8)return "FAIL: reservoir grammar";
            if(Make("forward-biased diode and green LED",s,sw,r,d1)!=null)return "FAIL: missing required LED accepted";
            if(Make("forward-biased diode and green LED",s,sw,r,d1,l)?.links.Count!=5)return "FAIL: diode plus LED series";
            var required=T(Kind.Meter,"required-meter");required.objectiveIndex=0;
            if(Make("forward-biased diode and green LED",s,sw,r,d1,l,required)!=null)return "FAIL: missing objective device";
            if(Make("three forward-biased diodes in series",s,sw,r,l,d1,d2,d3)?.links.Count!=7)return "FAIL: diode series grammar";
            if(Make("backup diode-isolated reservoir",s,sw,charge,load,l,d1,cap)!=null)return "FAIL: unsupported backup gate";
            var main=T(Kind.Diode,"D_MAIN_Anode D_MAIN_Cathode");
            var charging=T(Kind.Diode,"D_CHARGE_Anode D_CHARGE_Cathode");
            var backup=T(Kind.Diode,"D_BACKUP_Anode D_BACKUP_Cathode");
            var cr=T(Kind.Resistor,"R_CHARGE_Input R_CHARGE_Output");
            var lr=T(Kind.Resistor,"R_LED_Input R_LED_Output");
            var store=T(Kind.Capacitor,"C_STORE_Positive C_STORE_Negative");
            const string auto="three-diode automatic capacitor backup. No SPDT is used.";
            var autoPlan=Make(auto,s,sw,cr,lr,l,main,charging,backup,store);
            if(autoPlan==null||autoPlan.links.Count!=11)return "FAIL: diode-OR storage synthesis";
            var autoNets=WireNets(autoPlan);
            if(autoNets[(main,false)]!=autoNets[(backup,false)]||autoNets[(main,false)]!=autoNets[(lr,true)]||
                autoNets[(store,true)]!=autoNets[(backup,true)]||autoNets[(store,true)]!=autoNets[(cr,false)]||
                autoNets[(store,true)]==autoNets[(main,false)])return "FAIL: diode-OR storage isolation";
            if(Make(auto,s,sw,cr,lr,l,main,charging,d1,store)!=null)return "FAIL: missing exact backup diode role";
            var p=new Plan{source=s,family="test"};
            p.branches.Add(new[]{r,l});
            p.links.Add(new Link{a=s,aPositive=true,b=r,bPositive=true});
            p.links.Add(new Link{a=r,aPositive=false,b=l,bPositive=true});
            p.links.Add(new Link{a=l,aPositive=false,b=s,bPositive=false});
            if(!Check(p))return "FAIL: series topology";
            p.links.Add(new Link{a=s,aPositive=true,b=l,bPositive=false});
            if(Check(p))return "FAIL: short accepted";
            p.links.RemoveAt(p.links.Count-1);p.branches.Clear();p.branches.Add(new[]{l});
            if(Check(p))return "FAIL: unprotected LED accepted";
            return "PASS: original and extended topology families, native source gate, specialist rejection, short rejection and resistor protection.";
        }
    }
}
