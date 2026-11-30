using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace ProjectSpark.SparkV5.Pro
{
    // Isolated editor model. Terminals 0/1 are ground/source; part N has terminals 2N,2N+1.
    [Serializable] internal sealed class SparkArchitectPart
    {
        public int id; public string kind="r"; public double value=1000, rd=1;
        public float x=.5f,y=.5f; public bool vertical;
    }
    [Serializable] internal sealed class SparkArchitectWire { public int a,b; }
    [Serializable] internal sealed class SparkArchitectDraft
    {
        public string mode="ac"; public double source=1, start=10, end=100000;
        public int output=1;
        public List<SparkArchitectPart> parts=new List<SparkArchitectPart>();
        public List<SparkArchitectWire> wires=new List<SparkArchitectWire>();
        public SparkArchitectDraft Copy()=>JsonUtility.FromJson<SparkArchitectDraft>(JsonUtility.ToJson(this));
    }
    internal static class SparkArchitectModel
    {
        internal const int MaxParts=16, MaxWires=80;
        internal static string N(double n)=>n.ToString("R",CultureInfo.InvariantCulture);
        internal static bool Number(string text,out double n)=>double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out n)&&Finite(n);
        internal static bool Finite(double n)=>!double.IsNaN(n)&&!double.IsInfinity(n);
        internal static SparkArchitectPart Find(SparkArchitectDraft d,int id)=>d.parts.Find(p=>p.id==id);
        internal static bool HasTerminal(SparkArchitectDraft d,int t)=>t==0||t==1||(t>=2&&t<=33&&Find(d,t/2)!=null);
        internal static int Root(int[] p,int i){while(p[i]!=i){p[i]=p[p[i]];i=p[i];}return i;}
        internal static void Join(int[] p,int a,int b){a=Root(p,a);b=Root(p,b);if(a!=b)p[Math.Max(a,b)]=Math.Min(a,b);}
        internal static int[] Parents(SparkArchitectDraft d){var p=new int[34];for(int i=0;i<p.Length;i++)p[i]=i;foreach(var w in d.wires)Join(p,w.a,w.b);return p;}
        internal static bool Structure(SparkArchitectDraft d,out string why)
        {
            why="Invalid or unsupported draft.";
            if(d==null||d.parts==null||d.wires==null||d.parts.Count>MaxParts||d.wires.Count>MaxWires||!(d.mode=="ac"||d.mode=="dc"||d.mode=="step")||!Finite(d.source)||!Finite(d.start)||!Finite(d.end)||Math.Abs(d.source)>100||d.start<.01||d.start>1e7||d.end<.001||d.end>1e7)return false;
            var ids=new HashSet<int>();
            foreach(var p in d.parts){if(p==null||p.id<1||p.id>MaxParts||!ids.Add(p.id)||!(p.kind=="r"||p.kind=="c"||p.kind=="l"||p.kind=="d")||!Finite(p.value)||!Finite(p.rd)||!Finite(p.x)||!Finite(p.y)||p.x<.24f||p.x>.86f||p.y<.12f||p.y>.88f)return false;
                double min=p.kind=="r"?.01:p.kind=="d"?0:.0001,max=p.kind=="r"?1e8:p.kind=="d"?10:1e6;
                if(p.value<min||p.value>max||p.rd<.01||p.rd>1e7)return false;}
            var seen=new HashSet<int>();
            foreach(var w in d.wires){if(w==null||w.a==w.b||!HasTerminal(d,w.a)||!HasTerminal(d,w.b)||!seen.Add(Math.Min(w.a,w.b)*34+Math.Max(w.a,w.b)))return false;}
            if(!HasTerminal(d,d.output))return false;why="";return true;
        }
        internal static bool AddWire(SparkArchitectDraft d,int a,int b,out string why){
            why="";if(!HasTerminal(d,a)||!HasTerminal(d,b)||a==b){why="Choose two different terminals.";return false;}
            var p=Parents(d);int ra=Root(p,a),rb=Root(p,b);
            if(ra==rb){why="Already connected (same net).";return false;}
            if((ra==Root(p,0)&&rb==Root(p,1))||(rb==Root(p,0)&&ra==Root(p,1))){why="Direct short across the ideal source is not allowed.";return false;}
            if(d.wires.Count>=MaxWires){why="Wire limit reached.";return false;}
            d.wires.Add(new SparkArchitectWire{a=a,b=b});return true;
        }
        internal static bool Compile(SparkArchitectDraft d,out string command,out string why)
        {
            command="";if(!Structure(d,out why))return false;
            if(d.parts.Count==0){why="Place at least one component.";return false;}
            if(d.mode=="ac"&&(d.source<=0||d.end<=d.start)){why="AC requires positive RMS voltage and increasing frequencies.";return false;}
            if(d.mode=="step"&&d.end>1e6){why="Step duration must be 0.001–1000000 ms.";return false;}
            var parent=Parents(d);int g=Root(parent,0),s=Root(parent,1);if(g==s){why="Ideal source shorted.";return false;}
            var count=new int[34];foreach(var w in d.wires){count[w.a]++;count[w.b]++;}
            var nodes=new Dictionary<int,int>{{g,0},{s,1}};
            int Node(int t){int root=Root(parent,t);if(!nodes.TryGetValue(root,out int n)){n=nodes.Count;nodes.Add(root,n);}return n;}
            var branches=new List<string>();int diodes=0;
            foreach(var part in d.parts){int a=part.id*2,b=a+1;
                if(count[a]==0||count[b]==0){why="Unwired terminal on "+part.kind.ToUpperInvariant()+part.id+".";return false;}
                if(Root(parent,a)==Root(parent,b)){why="Both terminals share one net on part "+part.id+".";return false;}
                if((d.mode=="dc"&&(part.kind=="c"||part.kind=="l"))||(d.mode!="dc"&&part.kind=="d")){why="DC supports R/D; AC and STEP support R/L/C.";return false;}
                if(part.kind=="d"&&++diodes>4){why="Maximum four diodes in the DC model.";return false;}
                branches.Add(part.kind+","+Node(a)+","+Node(b)+","+N(part.value)+(part.kind=="d"?","+N(part.rd):""));
            }
            if(count[0]==0||count[1]==0){why="Connect both source terminals.";return false;}
            if(nodes.Count>8){why="Maximum eight electrical nets, including source and ground.";return false;}
            // Graph connectivity through branches; isolated subcircuits are not valid experiments.
            var connected=new HashSet<int>{0,1};bool changed;
            do{changed=false;foreach(var part in d.parts){int a=Node(part.id*2),b=Node(part.id*2+1);if(connected.Contains(a)||connected.Contains(b)){changed|=connected.Add(a);changed|=connected.Add(b);}}}while(changed);
            if(connected.Count!=nodes.Count){why="Floating subnetwork: connect it to a reference net.";return false;}
            int output=Node(d.output);
            command="trans "+d.mode+" "+N(d.source)+" "+(d.mode=="ac"?N(d.start)+" "+N(d.end)+" ":d.mode=="step"?N(d.end)+" ":"")+output+" "+string.Join(" ",branches);
            if(command.Length>850){command="";why="Network command exceeds solver limit.";return false;}why="";return true;
        }
        internal static Vector2 Slot(int i)=>new Vector2(.27f+(i%4)*.19f,.78f-(i/4)*.19f);
        internal static void Layout(SparkArchitectDraft d){for(int i=0;i<d.parts.Count;i++){var v=Slot(i);d.parts[i].x=v.x;d.parts[i].y=v.y;}}
        internal static string SelfTest()
        {
            int passed=0,total=0;var report=new StringBuilder();
            void Check(string name,Func<bool> test){total++;bool ok=false;try{ok=test();}catch(Exception e){name+=" ("+e.GetType().Name+")";}if(ok)passed++;report.AppendLine((ok?"PASS ":"FAIL ")+name);}
            const string divider="trans dc 5 2 r,1,2,330 r,2,0,470";
            SparkArchitectDraft Divider(){if(!Import(divider,out var d,out var why))throw new InvalidOperationException(why);return d;}
            Check("Divider import and solve",()=>Compile(Divider(),out var c,out _)&&SparkTranscendenceModels.TrySolve(c,out var m,out _)&&Math.Abs(m.A[0]-2.9375)<1e-7&&Math.Abs(m.B[0]-.00625)<1e-8);
            Check("Reject source short",()=>!AddWire(new SparkArchitectDraft(),0,1,out _));
            Check("Reject redundant same-net wire",()=>{var d=Divider();return !AddWire(d,1,2,out _);});
            Check("Unwired terminal rejected",()=>{var d=Divider();d.wires.RemoveAt(0);return !Compile(d,out _,out _);});
            Check("Snapshot isolation",()=>{var d=Divider();var c=d.Copy();c.parts[0].value=100;return d.parts[0].value==330&&c.parts[0].value==100;});
            Check("Reject incompatible DC capacitor",()=>{var d=Divider();d.parts[0].kind="c";return !Compile(d,out _,out _);});
            Check("Diode orientation preserved",()=>Import("trans dc 5 2 r,1,2,330 d,2,0,.7,1",out var d,out _)&&Compile(d,out var c,out _)&&SparkTranscendenceModels.TrySolve(c,out var m,out _)&&Math.Abs(m.B[0]-4.3/331)<1e-8);
            Check("Source output port",()=>{var d=Divider();d.output=1;return Compile(d,out var c,out _)&&SparkTranscendenceModels.TrySolve(c,out var m,out _)&&Math.Abs(m.A[0]-5)<1e-8;});
            return "ARCHITECT self-test "+passed+"/"+total+"\n"+report;
        }
        // Import only the native solver's supported, validated network syntax. Reconstruct physical terminal nets.
        internal static bool Import(string command,out SparkArchitectDraft d,out string why)
        {
            d=null;why="Unsupported circuit command.";
            if(string.IsNullOrWhiteSpace(command)||command.Length>850)return false;
            var t=command.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);if(t.Length<5||t[0]!="trans")return false;
            string mode=t[1];int first=mode=="ac"?6:mode=="step"?5:mode=="dc"?4:-1;
            if(first<0||t.Length<=first||t.Length-first>MaxParts||!Number(t[2],out double v)||!int.TryParse(t[first-1],out int output)||output<0||output>7)return false;
            var draft=new SparkArchitectDraft{mode=mode,source=v};
            if(mode=="ac"&&(!Number(t[3],out draft.start)||!Number(t[4],out draft.end)))return false;
            if(mode=="step"&&!Number(t[3],out draft.end))return false;
            var firstTerminal=new Dictionary<int,int>{{0,0},{1,1}};
            void Connect(int node,int terminal){if(firstTerminal.TryGetValue(node,out int old))draft.wires.Add(new SparkArchitectWire{a=old,b=terminal});else firstTerminal.Add(node,terminal);}
            for(int i=first;i<t.Length;i++){var f=t[i].Split(',');if(f.Length<4||!int.TryParse(f[1],out int a)||!int.TryParse(f[2],out int b)||a<0||a>7||b<0||b>7||a==b||!Number(f[3],out double val))return false;
                double rd=1;if(f[0]=="d"?(f.Length!=5||!Number(f[4],out rd)):f.Length!=4)return false;
                var p=new SparkArchitectPart{id=i-first+1,kind=f[0],value=val,rd=rd};draft.parts.Add(p);Connect(a,p.id*2);Connect(b,p.id*2+1);}
            if(!firstTerminal.TryGetValue(output,out draft.output))return false;
            Layout(draft);if(!Compile(draft,out _,out why))return false;d=draft;return true;
        }
    }
}
