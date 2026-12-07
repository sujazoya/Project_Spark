using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.Shelf;
using ProjectSpark.Electrical;
using ProjectSpark.Circuit;
using ProjectSpark.Measurement;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.AI;

namespace ProjectSpark.SparkV5.Pro
{
    // MATRIX: immutable command-based experimental branches; never writes native components.
    public sealed partial class SparkSuperAbilityDirector
    {
        sealed class MatrixWorld
        {
            public SparkTranscendenceModels.Model Model;
            public string Origin;
        }
        readonly MatrixWorld[] matrixWorlds=new MatrixWorld[3];
        int matrixSelected;
        bool MatrixActive=>effect!=null&&activeMode=="matrix holo";
        static bool MatrixCommand(string c)=>c!=null&&(c=="matrix"||c.StartsWith("matrix ",StringComparison.Ordinal));
        static bool MatrixKnown(string c)=>c is "matrix" or "matrix plan" or "matrix capture" or "matrix import" or "matrix demo" or "matrix fork" or "matrix pick 1" or "matrix pick 2" or "matrix pick 3" or "matrix source" or "matrix resistor" or "matrix solve" or "matrix auto" or "matrix compare" or "matrix compare 3" or "matrix report" or "matrix transfer" or "matrix holo" or "matrix cancel" or "matrix clear" or "matrix self test" || c.StartsWith("matrix source ",StringComparison.Ordinal)||c.StartsWith("matrix resistor ",StringComparison.Ordinal);
        static string MatrixNumber(double x)=>x.ToString("R",CultureInfo.InvariantCulture);
        static bool MatrixFinite(double x)=>!double.IsNaN(x)&&!double.IsInfinity(x);
        static bool MatrixParse(string s,out double x)=>double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out x)&&MatrixFinite(x);
        void MatrixReset(){Array.Clear(matrixWorlds,0,matrixWorlds.Length);matrixSelected=0;}
        string MatrixBlocker(string c)
        {
            if(!MatrixKnown(c))return "Unknown MATRIX command.";
            if(!executive||!isActiveAndEnabled||executive.ExamMode)return "MATRIX unavailable during examination or inactive AI.";
            if(c=="matrix cancel")return "";
            if(MatrixActive)return "MATRIX projection active; cancel or wait.";
            if(!GenesisCanRead||!MotionBodySafe||ownsArm||(arms&&arms.IsActive)||(flight&&(flight.IsFlying||flight.IsMoving))||effect!=null||queueRunner!=null||jobs.Count>0)return "Safety, native ownership or another ability is active.";
            if(c=="matrix import"&&transLast==null)return "Solve a TRANSCENDENCE experiment first.";
            if(c=="matrix capture"&&(!ObservationContext(out var m,out _)||PhoenixRevision(m)<0))return "Load an active level and wait for current native electrical evidence.";
            if(c is "matrix fork" or "matrix solve" or "matrix auto" or "matrix report" or "matrix transfer" || c.StartsWith("matrix source",StringComparison.Ordinal)||c.StartsWith("matrix resistor",StringComparison.Ordinal))if(matrixWorlds[matrixSelected]==null)return "Choose or create a MATRIX world first.";
            if((c=="matrix compare"||c=="matrix holo")&&MatrixCount()<2)return "Create at least two worlds first.";
            if(c=="matrix compare 3"&&MatrixCount()!=3)return "Create three experimental worlds first. Use MATRIX Auto to generate three variants of a selected resistor model.";
            return "";
        }
        int MatrixCount(){int n=0;foreach(var w in matrixWorlds)if(w!=null)n++;return n;}
        static bool MatrixMake(string command,string origin,out MatrixWorld world,out string why)
        {
            world=null;if(!SparkTranscendenceModels.TrySolve(command,out var m,out why))return false;
            world=new MatrixWorld{Model=m,Origin=origin.Length>240?origin.Substring(0,240):origin};return true;
        }
        static int MatrixBranchStart(string[] p)=>p.Length<2?-1:p[1]=="ac"?6:p[1]=="step"?5:p[1]=="dc"?4:-1;
        static bool MatrixSource(string command,double v,out string result)
        {
            result="";var p=command.Split(' ');int start=MatrixBranchStart(p);if(start<0||p.Length<=start||!MatrixFinite(v)||Math.Abs(v)>100||(p[1]=="ac"&&v<=0))return false;
            p[2]=MatrixNumber(v);result=string.Join(" ",p);return true;
        }
        static bool MatrixResistance(string command,int branch,double v,out string result)
        {
            result="";var p=command.Split(' ');int start=MatrixBranchStart(p);if(start<0||branch<1||branch>p.Length-start||!MatrixFinite(v)||v<.01||v>1e8)return false;
            var b=p[start+branch-1].Split(',');if(b.Length!=4||b[0]!="r")return false;b[3]=MatrixNumber(v);p[start+branch-1]=string.Join(",",b);result=string.Join(" ",p);return true;
        }
        static bool MatrixFirstResistor(string command,out int index,out double ohms)
        {
            index=0;ohms=0;var p=command.Split(' ');int start=MatrixBranchStart(p);if(start<0)return false;
            for(int i=start;i<p.Length;i++){var b=p[i].Split(',');if(b.Length==4&&b[0]=="r"&&MatrixParse(b[3],out ohms)){index=i-start+1;return true;}}return false;
        }
        static bool MatrixComparable(SparkTranscendenceModels.Model a,SparkTranscendenceModels.Model b)
        {
            if(a.Kind!=b.Kind||a.Output!=b.Output||a.X.Length!=b.X.Length)return false;
            for(int i=0;i<a.X.Length;i++)if(Math.Abs(a.X[i]-b.X[i])>1e-9*Math.Max(1,Math.Abs(a.X[i])))return false;return true;
        }
        // No enabled solver device is silently dropped. Native topology supplies the
        // model inputs, while TRANSCENDENCE owns the isolated experimental solve.
        bool MatrixCapture(out MatrixWorld world,out string why)
        {
            world=null;why="Current native graph unavailable.";
            if(!ObservationContext(out var m,out var root))return false;
            int rev=PhoenixRevision(m);if(rev<0)return false;
            int topology=m.CircuitSystem.TopologyVersion;var solver=m.ElectricalSolver;
            var graph=solver.LatestSolveResult.Context.Graph;if(graph==null)return false;
            SparkPowerSupply supply=null;
            var devices=new List<SparkElectricalComponent>();
            var included=new HashSet<SparkElectricalComponent>();
            var layoutNodes = new HashSet<int>();
            var external = new List<SparkElectricalComponent>();
            foreach (var pin in root.GetComponentsInChildren<SparkTerminal>(true))
                if (pin && graph.TryGetNode(pin, out int node)) layoutNodes.Add(node);
            foreach(var e in solver.ElectricalComponents)
            {
                if(!e||!e.isActiveAndEnabled||!e.ElectricalEnabled)continue;
                bool local = e.transform.IsChildOf(root);
                if (!local && e.TryGetComponent<SparkShelfItem>(out var stock) && stock.IsAtWorkbench &&
                    stock.CurrentSlot.transform.IsChildOf(root)) local = true;
                if (!local) { external.Add(e); continue; }
                if(!included.Add(e))continue;
                if (graph.TryGetComponentTerminals(e, out var bound))
                    foreach (var pin in bound)
                        if (pin && graph.TryGetNode(pin, out int node)) layoutNodes.Add(node);
                if(e is SparkPowerSupply s&&supply==null)supply=s;
                else if (e is SparkResistor or SparkDiode or SparkLED or SparkCapacitor) devices.Add(e);
                else {why="Unsupported or additional native device: "+e.name+" ("+e.GetType().Name+").";return false;}
            }
            foreach (var e in external)
            {
                if (!graph.TryGetComponentTerminals(e, out var bound)) continue;
                foreach (var pin in bound)
                    if (pin && graph.TryGetNode(pin, out int node) && layoutNodes.Contains(node))
                    { why = "An external solver device shares a native layout node: " + e.name + ". Capture would be incomplete."; return false; }
            }
            foreach(var e in root.GetComponentsInChildren<SparkElectricalComponent>(false))if(e&&e.isActiveAndEnabled&&e.ElectricalEnabled&&!included.Contains(e)){why="Enabled layout component missing from solver: "+e.name;return false;}
            if(!supply||!supply.IsOutputActive||devices.Count<1||devices.Count>16){why="Need one active supply and 1–16 supported enabled branches.";return false;}
            if(!graph.TryGetNode(supply.PositiveTerminal,out int pos)||!graph.TryGetNode(supply.NegativeTerminal,out int neg)||pos==neg){why="Invalid source terminal mapping.";return false;}
            double v=supply.OutputVoltage,limit=supply.CurrentLimit;
            if(!MatrixFinite(v)||Math.Abs(v)>100||!MatrixFinite(limit)||limit<=0){why="Unsupported source setting.";return false;}
            var map=new Dictionary<int,int>{{neg,0},{pos,1}};var branches=new List<string>();
            var edges = new List<(int a, int b)>();
            bool reactive = false, nonlinear = false;
            int output=1;var target=Selected();
            foreach(var device in devices)
            {
                if (!graph.TryGetComponentTerminals(device, out var pins) || pins.Length != 2 || !pins[0] || !pins[1])
                { why = "Missing registered two-terminal pair: " + device.name; return false; }
                SparkTerminal first = pins[0], second = pins[1];
                double value, resistance = 0;
                char type;
                switch (device)
                {
                    case SparkResistor resistor:
                        type = 'r'; value = resistor.ResistanceOhms;
                        break;
                    case SparkDiode diode:
                        if (diode.IsReverseFault) { why = "Native diode is outside its supported reverse voltage: " + device.name; return false; }
                        type = 'd'; value = diode.ForwardVoltage; resistance = diode.OnResistance;
                        first = diode.AnodeTerminal; second = diode.CathodeTerminal;
                        break;
                    case SparkLED led:
                        if (led.IsOverCurrent || led.IsReverseVoltageExceeded)
                        { why = "Native LED is outside its ratings: " + device.name; return false; }
                        type = 'd'; value = led.ForwardVoltage; resistance = led.OnResistance;
                        first = led.AnodeTerminal; second = led.CathodeTerminal;
                        break;
                    case SparkCapacitor capacitor:
                        if (capacitor.IsOverVoltage) { why = "Native capacitor exceeds its rating: " + device.name; return false; }
                        type = 'c'; value = capacitor.CapacitanceFarads * 1e6;
                        first = capacitor.PositiveTerminal; second = capacitor.NegativeTerminal;
                        break;
                    default:
                        why = "Unsupported native branch: " + device.name;
                        return false;
                }
                if (!first || !second || !((first == pins[0] && second == pins[1]) || (first == pins[1] && second == pins[0])) ||
                    !graph.TryGetNode(first,out int a) || !graph.TryGetNode(second,out int b) || a == b)
                { why = "Missing, mismatched or shorted terminal pair: " + device.name; return false; }
                if(!map.ContainsKey(a))map.Add(a,map.Count);if(!map.ContainsKey(b))map.Add(b,map.Count);
                if(map.Count>8){why="Native network exceeds eight-node model limit.";return false;}
                reactive |= type == 'c';
                nonlinear |= type == 'd';
                if (!MatrixFinite(value) || !MatrixFinite(resistance)) { why = "Invalid native model parameter: " + device.name; return false; }
                branches.Add(type+","+map[a]+","+map[b]+","+MatrixNumber(value)+(type=='d'?","+MatrixNumber(resistance):""));
                edges.Add((map[a], map[b]));
                if(target&&(target==device.transform||target.IsChildOf(device.transform)))output=map[a]>1?map[a]:map[b]>1?map[b]:1;
            }
            if (reactive && nonlinear) { why = "The experimental solver does not combine native RC transients with diode branches."; return false; }
            // Verify every modeled node belongs to the source-connected graph (including ground).
            var reached=new HashSet<int>{0,1};bool changed=true;
            while(changed){changed=false;foreach(var (a,b) in edges){if(reached.Contains(a)&&reached.Add(b))changed=true;if(reached.Contains(b)&&reached.Add(a))changed=true;}}
            if(reached.Count!=map.Count){why="Floating branch subnetwork; capture rejected.";return false;}
            string command=(reactive?"trans step ":"trans dc ")+MatrixNumber(v)+(reactive?" 20 ":" ")+output+" "+string.Join(" ",branches);
            string kind = reactive ? "illustrative 20 ms zero-charge RC step; live charge excluded" : "ideal source and piecewise-linear DC model";
            if(!MatrixMake(command,$"Historical Level {m.ActiveLevel.LevelNumber}, topology {topology}, solve {rev}; {kind}; {external.Count} external devices share no layout nodes",out var candidate,out why))return false;
            foreach (double current in candidate.Model.B)
                if (Math.Abs(current) > limit) { why="The isolated model exceeds native source current limit."; return false; }
            // Cross-check supply current magnitude; reject nonmatching operating points, not just graph shapes.
            var state=supply.ElectricalState;double observed=Math.Abs(state.Current),predicted=Math.Abs(candidate.Model.B[0]);
            if(!reactive&&(!MatrixFinite(observed)||Math.Abs(observed-predicted)>Math.Max(.0001,.05*Math.Max(observed,predicted)))){why="Native source current does not match ideal model within 5% / 0.1 mA floor.";return false;}
            if(PhoenixRevision(m)!=rev||m.CircuitSystem.TopologyVersion!=topology){why="Native evidence changed during capture.";return false;}
            world=candidate;return true;
        }
        string MatrixSummary()
        {
            var b=new StringBuilder("MATRIX | independent hypothetical worlds (not live measurements)");
            for(int i=0;i<3;i++){var w=matrixWorlds[i];b.Append("\nW").Append(i+1).Append(i==matrixSelected?" [selected] ":" ");if(w==null){b.Append("empty");continue;}var m=w.Model;int k=m.A.Length-1;b.Append(m.First).Append(": ").Append(m.A[k].ToString("G6",CultureInfo.InvariantCulture)).Append(" | ").Append(m.Second).Append(": ").Append(m.B[k].ToString("G6",CultureInfo.InvariantCulture)).Append(" | ").Append(w.Origin);}
            return b.ToString();
        }
        bool MatrixAligned(out SparkTranscendenceModels.Model baseline)
        {
            baseline=null;foreach(var w in matrixWorlds)if(w!=null){if(baseline==null)baseline=w.Model;else if(!MatrixComparable(baseline,w.Model))return false;}return baseline!=null;
        }
        string MatrixAuto()
        {
            var w=matrixWorlds[matrixSelected];if(!MatrixFirstResistor(w.Model.Command,out int index,out double r))return "Need a resistor branch in the chosen world.";
            var next=new MatrixWorld[3];double[] factors={.5,1,2};
            for(int i=0;i<3;i++){
                if(!MatrixResistance(w.Model.Command,index,r*factors[i],out string command))return "Automatic resistance range exceeds solver limits; worlds unchanged.";
                if(!MatrixMake(command,w.Origin+" | auto R"+index+" x"+MatrixNumber(factors[i]),out next[i],out string why))return "Automatic comparison rejected: "+why+"; worlds unchanged.";
            }
            Array.Copy(next,matrixWorlds,3);matrixSelected=1;return MatrixSummary();
        }
        string MatrixExecute(string c)
        {
            string blocker=MatrixBlocker(c);if(blocker.Length>0)return blocker;
            if(c=="matrix cancel"){if(MatrixActive)CancelOwned();return "MATRIX presentation stopped; experimental worlds retained.";}
            if(c=="matrix self test")return MatrixSelfTest();
            if(c=="matrix"||c=="matrix plan")return "MATRIX: capture one active supply with supported resistors, diodes, LEDs or a separate RC topology. Capacitor capture starts an illustrative zero-charge experiment. Use import, demo, fork, pick 1/2/3, source, resistor, solve, auto, compare, report, transfer, holo, cancel, clear or self test. Models are isolated from live circuitry.";
            if(c=="matrix clear"){MatrixReset();return "MATRIX session worlds cleared.";}
            if(c.StartsWith("matrix pick ",StringComparison.Ordinal)){matrixSelected=c[c.Length-1]-'1';return MatrixSummary();}
            if(c=="matrix capture"||c=="matrix demo"||c=="matrix import"){
                MatrixWorld w;string why;bool ok=c=="matrix capture"?MatrixCapture(out w,out why):MatrixMake(c=="matrix demo"?"trans ac 1 10 100000 2 r,1,2,1000 c,2,0,1":transLast.Command,c=="matrix demo"?"RC demonstration":"Imported TRANS experiment",out w,out why);
                if(!ok)return why;matrixWorlds[matrixSelected]=w;return MatrixSummary();}
            if(c is "matrix compare" or "matrix compare 3"){if(!MatrixAligned(out _))return "Incompatible output node, model kind or sample axis. "+MatrixSummary();return MatrixSummary()+"\nAligned output/sample axis; values shown at final sample only.";}
            if(c=="matrix holo"){
                if(!MatrixAligned(out _))return "World axes differ; cannot render comparable plot.";
                if(!LineMaterial())return "Compatible projection material unavailable.";
                StopPending();ClearVisual();activeMode=c;activeTarget=null;stage="MATRIX PREPARE";progress=0;effect=StartCoroutine(MatrixProjection());return "MATRIX parallel-world projection started.";}
            var current=matrixWorlds[matrixSelected];
            if(c=="matrix report")return MatrixSummary()+"\n"+current.Model.Command+"\n"+current.Model.Detail;
            if(c=="matrix fork"){
                int slot=Array.FindIndex(matrixWorlds,w=>w==null);if(slot<0)return "All world slots occupied; clear or edit an existing world.";
                if(!MatrixMake(current.Model.Command,current.Origin+" | fork",out var w,out string why))return why;matrixWorlds[slot]=w;matrixSelected=slot;return MatrixSummary();}
            if(c=="matrix auto")return MatrixAuto();
            if(c=="matrix transfer"){
                if(!SparkTranscendenceModels.TrySolve(current.Model.Command,out var copy,out string why))return why;transLast=copy;return "Selected world copied into TRANSCENDENCE; open LAB or ARCHITECT Use last TRANS. Live circuit unchanged.";}
            string cmd=current.Model.Command;var tokens=c.Split(' ',StringSplitOptions.RemoveEmptyEntries);
            if(c.StartsWith("matrix source",StringComparison.Ordinal)){if(tokens.Length!=3||!MatrixParse(tokens[2],out double v)||!MatrixSource(cmd,v,out cmd))return "Use matrix source V (finite -100 to 100; AC >0).";}
            else if(c.StartsWith("matrix resistor",StringComparison.Ordinal)){if(tokens.Length!=4||!int.TryParse(tokens[2],out int b)||!MatrixParse(tokens[3],out double r)||!MatrixResistance(cmd,b,r,out cmd))return "Use matrix resistor branch ohms (1-based resistor branch, 0.01–1e8 ohms).";}
            else if(c!="matrix solve")return "Unsupported MATRIX operation.";
            if(!MatrixMake(cmd,current.Origin,out var edited,out string error))return error;matrixWorlds[matrixSelected]=edited;return MatrixSummary();
        }
        IEnumerator MatrixProjection()
        {
            yield return null;var manager=executive.ActiveLevelManager;var loader=manager?manager.LayoutLoader:null;Transform layout=loader&&loader.ActiveLayout?loader.ActiveLayout.transform:null;bool hadLayout=layout;
            bool complete=false;
            try{
                if(!GenesisPresentationSafe(manager,layout,hadLayout)||!MotionBodySafe||(flight&&flight.IsFlying))yield break;
                visual=new GameObject("MATRIX isolated comparison");visual.layer=2;var root=visual.transform;Vector3 anchor=transform.position+Vector3.up*1.25f;root.position=anchor;
                var cam=Camera.main;if(cam){Vector3 dir=anchor-cam.transform.position;dir.y=0;if(dir.sqrMagnitude>.001f)root.rotation=Quaternion.LookRotation(dir);}
                double min=double.PositiveInfinity,max=double.NegativeInfinity;foreach(var w in matrixWorlds)if(w!=null)foreach(double x in w.Model.A){min=Math.Min(min,x);max=Math.Max(max,x);}double span=Math.Max(1e-9,max-min);
                for(int k=0;k<3;k++){
                    var w=matrixWorlds[k];if(w==null)continue;var m=w.Model;float x=(k-1)*1.1f;
                    GenesisWorldLine(root,.008f,new Vector3(x-.48f,-.35f,0),new Vector3(x+.48f,-.35f,0),new Vector3(x+.48f,.35f,0),new Vector3(x-.48f,.35f,0),new Vector3(x-.48f,-.35f,0));
                    var points=new Vector3[Math.Max(2,m.A.Length)];for(int i=0;i<points.Length;i++){int j=Math.Min(i,m.A.Length-1);points[i]=new Vector3(x-.43f+.86f*i/(points.Length-1),-.28f+.56f*(float)((m.A[j]-min)/span),0);}
                    GenesisWorldLine(root,.012f,points);GenesisWorldText(root,new Vector3(x,.46f,0),"WORLD "+(k+1),.25f);
                    GenesisWorldText(root,new Vector3(x,-.46f,0),m.A[m.A.Length-1].ToString("G4",CultureInfo.InvariantCulture),.18f);
                }
                GenesisWorldText(root,new Vector3(0,.68f,0),"MATRIX | "+(MatrixAligned(out var model)?model.First:"output"),.24f);
                GenesisWorldText(root,new Vector3(0,-.68f,0),"Shared vertical scale | isolated models",.18f);
                float t=0;stage="MATRIX COMPARE";while(t<10&&GenesisPresentationSafe(manager,layout,hadLayout)&&MotionBodySafe&&!(flight&&flight.IsFlying)){progress=t/10;t+=Time.unscaledDeltaTime;yield return null;}complete=t>=10&&GenesisPresentationSafe(manager,layout,hadLayout)&&MotionBodySafe&&!(flight&&flight.IsFlying);
            }finally{ClearVisual();effect=null;activeMode="";activeTarget=null;stage=complete?"COMPLETED":"STOPPED";progress=complete?1:0;status=complete?"MATRIX projection finished.":"MATRIX projection stopped.";}
        }
        internal static bool MatrixGuardAsk(SparkProExecutive source,string q,out string response)
        {
            response=null;var d=source?source.GetComponent<SparkSuperAbilityDirector>():null;if(!d||!d.MatrixActive)return false;
            if(q.StartsWith("spark ",StringComparison.Ordinal))q=q.Substring(6);
            if(q=="stop"||q=="emergency stop"||q=="return to idle"){d.CancelOwned();return false;}
            if(q=="ability cancel"||q=="ability matrix cancel"){response=d.MatrixExecute("matrix cancel");return true;}
            if(q=="ability status"){response="MATRIX projection active.";return true;}
            if(q=="stop speaking"||q=="mute microphone")return false;
            response="MATRIX projection active; finish or cancel first.";return true;
        }
        static string MatrixSelfTest()
        {
            int n=0,t=0;void C(bool x){t++;if(x)n++;}
            const string dc="trans dc 5 2 r,1,2,100 r,2,0,100";
            C(MatrixMake(dc,"test",out var a,out _)&&Math.Abs(a.Model.A[0]-2.5)<1e-8);
            C(MatrixResistance(dc,1,200,out string b)&&MatrixMake(b,"test",out var w,out _)&&Math.Abs(w.Model.A[0]-5.0/3)<1e-8);
            C(MatrixSource(dc,10,out string s)&&MatrixMake(s,"test",out var z,out _)&&Math.Abs(z.Model.A[0]-5)<1e-8);
            C(!MatrixResistance(dc,0,100,out _));C(!MatrixResistance(dc,3,100,out _));C(!MatrixResistance(dc,1,0,out _));C(!MatrixResistance(dc,1,double.NaN,out _));C(!MatrixSource(dc,double.PositiveInfinity,out _));C(!MatrixSource("trans ac 1 10 100 2 r,1,2,100 r,2,0,100",0,out _));C(!MatrixResistance("trans dc 5 2 r,1,2,100 d,2,0,.7,1",2,100,out _));
            C(MatrixFirstResistor(dc,out int i,out double r)&&i==1&&r==100);C(MatrixKnown("matrix auto")&&!MatrixKnown("matrix arbitrary"));
            return $"MATRIX self-test {n}/{t} {(n==t?"PASS":"FAIL")}. Isolated model checks only.";
        }
    }
}
