using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using ProjectSpark.Electrical;
using ProjectSpark.Gameplay;
using ProjectSpark.Circuit;

namespace ProjectSpark.SparkV5.Pro
{
    // Isolated design search; never authorizes a generated circuit for native construction.
    internal static class SparkCreatorDesign
    {
        internal static readonly double[] R={100,150,220,330,470,680,1000,1500,2200,3300,4700,6800,10000,15000,22000,33000,47000,68000,100000};
        internal static readonly double[] C={.001,.0022,.0047,.01,.022,.047,.1,.22,.47,1,2.2,4.7,10,22,47,100};
        internal sealed class Candidate
        {
            public string Kind, Command, Parts, Unit;
            public double R1,R2,Actual,Target,Error,Current,Power,Source;
        }
        internal sealed class Design
        {
            public string Request,Kind;
            public readonly List<Candidate> Options=new List<Candidate>(3);
            public int Feasible;
        }
        static string F(double x)=>x.ToString("G6",CultureInfo.InvariantCulture);
        static string E(double x)=>x.ToString("R",CultureInfo.InvariantCulture);
        static bool Num(string x,double min,double max,out double v)=>double.TryParse(x,NumberStyles.Float,CultureInfo.InvariantCulture,out v)&&!double.IsNaN(v)&&!double.IsInfinity(v)&&v>=min&&v<=max;
        internal static string Help=>"CREATOR design commands (decimal dot): divider [Vin Vout load_ohm max_source_mA max_resistor_mW]; led [Vin Vf Rd_ohm target_mA max_mA max_resistor_mW]; lowpass/highpass [cutoff_Hz]. With no numbers, use example requirements. Search lists top 3 feasible models; pick 1/2/3, verify, transfer to TRANS, then ARCHITECT / Use last TRANS. Auto searches, selects and verifies best candidate, without physical actions. Fixed nominal error goal 5%; constraints are ideal, not hardware ratings.";
        static void Add(Design d,Candidate c)
        {
            d.Feasible++;c.Error=Math.Abs(c.Actual-c.Target)/c.Target;
            // Deterministic score, then lower source current, then component values.
            int idx=0;while(idx<d.Options.Count&&Compare(d.Options[idx],c)<=0)idx++;
            if(idx>=3)return;d.Options.Insert(idx,c);if(d.Options.Count>3)d.Options.RemoveAt(3);
        }
        static int Compare(Candidate a,Candidate b){int x=a.Error.CompareTo(b.Error);if(x!=0)return x;x=a.Current.CompareTo(b.Current);if(x!=0)return x;x=a.R1.CompareTo(b.R1);return x!=0?x:a.R2.CompareTo(b.R2);}
        internal static bool Search(string request,out Design design,out string error)
        {
            design=null;error=Help;if(string.IsNullOrWhiteSpace(request)||request.Length>220)return false;
            var t=request.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);if(t.Length==0)return false;
            string k=t[0];if(t.Length==1){request=k=="divider"?"divider 5 3.3 10000 20 125":k=="led"?"led 5 2 1 10 20 125":k=="lowpass"||k=="highpass"?k+" 1000":"";if(request.Length==0)return false;t=request.Split(' ');}
            var d=new Design{Request=string.Join(" ",t),Kind=k};
            if(k=="divider")
            {
                if(t.Length!=6||!Num(t[1],.1,24,out double vin)||!Num(t[2],.01,24,out double want)||want>=vin||!Num(t[3],100,1e8,out double load)||!Num(t[4],.01,1000,out double maxI)||!Num(t[5],.001,5000,out double maxP))return false;
                foreach(double a in R)foreach(double b in R){double lower=b*load/(b+load),i=vin/(a+lower),v=i*lower,p=Math.Max(i*i*a,v*v/b);if(i*1000>maxI||p*1000>maxP)continue;
                    Add(d,new Candidate{Kind=k,R1=a,R2=b,Source=vin,Target=want,Actual=v,Unit="V",Current=i,Power=p,Parts="R1 "+F(a)+" ohm; R2 "+F(b)+" ohm; specified load "+F(load)+" ohm",Command=$"trans dc {E(vin)} 2 r,1,2,{E(a)} r,2,0,{E(b)} r,2,0,{E(load)}"});}
            }
            else if(k=="led")
            {
                if(t.Length!=7||!Num(t[1],.1,24,out double vin)||!Num(t[2],.1,10,out double vf)||vf>=vin||!Num(t[3],.01,10000,out double rd)||!Num(t[4],.01,500,out double want)||!Num(t[5],.01,500,out double maxI)||want>maxI||!Num(t[6],.001,5000,out double maxP))return false;
                foreach(double a in R){double i=(vin-vf)/(a+rd),p=i*i*a;if(i*1000>maxI||p*1000>maxP)continue;
                    Add(d,new Candidate{Kind=k,R1=a,Source=vin,Actual=i*1000,Target=want,Unit="mA",Current=i,Power=p,Parts="R1 "+F(a)+" ohm; LED idealized Vf "+F(vf)+" V, Rd "+F(rd)+" ohm",Command=$"trans dc {E(vin)} 2 r,1,2,{E(a)} d,2,0,{E(vf)},{E(rd)}"});}
            }
            else if(k=="lowpass"||k=="highpass")
            {
                if(t.Length!=2||!Num(t[1],1,100000,out double want))return false;
                foreach(double r in R)foreach(double c in C){double fc=1/(2*Math.PI*r*c*1e-6);if(fc<.1||fc>1e6)continue;
                    string branches=k=="lowpass"?$"r,1,2,{E(r)} c,2,0,{E(c)}":$"c,1,2,{E(c)} r,2,0,{E(r)}";
                    Add(d,new Candidate{Kind=k,R1=r,Source=1,Actual=fc,Target=want,Unit="Hz",Current=1/r,Power=1/r,Parts="R1 "+F(r)+" ohm; C1 "+F(c)+" uF; 1 V RMS ideal source",Command=$"trans ac 1 {E(fc/10)} {E(fc*10)} 2 {branches}"});}
            }
            else return false;
            if(d.Options.Count==0){error="No candidate satisfies the specified nominal current/power limits within the preferred component library.";return false;}
            design=d;error="";return true;
        }
        internal static string Describe(Candidate c)=>$"{c.Kind.ToUpperInvariant()} | {c.Parts} | target {F(c.Target)} {c.Unit}, predicted {F(c.Actual)} {c.Unit}, error {F(100*c.Error)}% | "+(c.Error<=.05?"WITHIN 5% nominal goal":"OUTSIDE 5% nominal goal")+" | source current "+F(c.Current*1000)+" mA; max design resistor dissipation "+F(c.Power*1000)+" mW"+(c.Unit=="Hz"?" (AC upper bounds)":"")+". Ideal components only.";
        static bool Near(double a,double b)=>Math.Abs(a-b)<=1e-7+1e-6*Math.Max(Math.Abs(a),Math.Abs(b));
        internal static bool Verify(Candidate c,out SparkTranscendenceModels.Model model,out string reason)
        {
            model=null;reason="Select a design first.";if(c==null)return false;
            if(!SparkTranscendenceModels.TrySolve(c.Command,out var m,out reason))return false;
            bool ok=c.Kind=="divider"?Near(m.A[0],c.Actual)&&Near(m.B[0],c.Current):c.Kind=="led"?Near(m.B[0]*1000,c.Actual):m.A.Length==49&&Near(Math.Pow(10,m.X[24]),c.Actual)&&Near(m.A[24],-10*Math.Log10(2))&&Near(m.B[24],c.Kind=="lowpass"?-45:45);
            if(!ok){reason="Independent formula vs TRANSCENDENCE mismatch; design not accepted.";return false;}
            model=m;reason="";return true;
        }
        internal static string SelfTest(){int n=0,total=0;void Check(bool pass){total++;if(pass)n++;}
            foreach(var k in new[]{"divider","led","lowpass","highpass"}){bool ok=Search(k,out var d,out _);Check(ok);Check(ok&&d.Options.Count==3&&d.Options[0].Error<=d.Options[1].Error&&d.Options[1].Error<=d.Options[2].Error);Check(ok&&Verify(d.Options[0],out _,out _));}
            Check(!Search("divider 5 6 10000 20 125",out _,out _));Check(!Search("led 5 2 1 10 5 125",out _,out _));Check(!Search("lowpass NaN",out _,out _));Check(!Search("divider 5 3 100 .01 .001",out _,out _));
            return "CREATOR self-test: "+n+"/"+total+(n==total?" PASS":" FAIL")+" (actual isolated model calls; not physical execution).";}
    }
    public sealed partial class SparkSuperAbilityDirector
    {
        SparkCreatorDesign.Design creatorDesign;
        int creatorChoice=-1;
        const string CreatorKey="ProjectSpark.TitanV17.Design";
        static bool CreatorCommand(string c)=>c!=null&&(c=="creator"||c.StartsWith("creator ",StringComparison.Ordinal));
        void CreatorReset(){creatorDesign=null;creatorChoice=-1;}
        SparkCreatorDesign.Candidate CreatorChoice=>creatorDesign!=null&&creatorChoice>=0&&creatorChoice<creatorDesign.Options.Count?creatorDesign.Options[creatorChoice]:null;
        static bool CreatorDesignCommand(string c)=>c=="divider"||c=="led"||c=="lowpass"||c=="highpass"||c.StartsWith("divider ",StringComparison.Ordinal)||c.StartsWith("led ",StringComparison.Ordinal)||c.StartsWith("lowpass ",StringComparison.Ordinal)||c.StartsWith("highpass ",StringComparison.Ordinal);
        string CreatorBlocker(string c)
        {
            if(!GenesisCanRead||!MotionBodySafe)return "CREATOR unavailable: safety, exam or native operation lock.";
            if(effect!=null||queueRunner!=null||jobs.Count>0||ownsArm||(arms&&arms.IsActive)||(flight&&(flight.IsMoving||flight.IsFlying)))return "Finish active motion or investigation first.";
            if(c=="creator"||c=="creator help"||c=="creator self test"||c=="creator auto"||c=="creator clear")return "";
            if(c.StartsWith("creator auto ",StringComparison.Ordinal)&&CreatorDesignCommand(c.Substring(13)))return "";
            if(c.StartsWith("creator ",StringComparison.Ordinal)&&CreatorDesignCommand(c.Substring(8)))return "";
            if(c=="creator load"||c=="creator forget")return PlayerPrefs.HasKey(CreatorKey)?"":"No saved design.";
            if(c=="creator compare")return creatorDesign!=null?"":"Generate candidate designs first.";
            if(c.StartsWith("creator pick ",StringComparison.Ordinal))return creatorDesign!=null&&int.TryParse(c.Substring(13),out int rank)&&rank>=1&&rank<=creatorDesign.Options.Count?"":"Generate designs and choose an available candidate rank.";
            if(c=="creator verify"||c=="creator transfer"||c=="creator inventory"||c=="creator save"||c=="creator report")return CreatorChoice!=null?"":"Choose a candidate first (creator pick 1).";
            return "Unknown CREATOR command. Use creator help.";
        }
        string CreatorList(){var b=new StringBuilder("CREATOR / "+creatorDesign.Request+" | "+creatorDesign.Feasible+" feasible candidates; top "+creatorDesign.Options.Count+"\n");for(int i=0;i<creatorDesign.Options.Count;i++)b.Append(i+1).Append(i==creatorChoice?" [SELECTED] ":". ").AppendLine(SparkCreatorDesign.Describe(creatorDesign.Options[i]));return b.Append("Nominal theoretical results, not measured inventory or real hardware certification.").ToString();}
        string CreatorInventory(SparkCreatorDesign.Candidate c)
        {
            if(!ObservationContext(out var m,out var layout))return "Active level inventory unavailable.";
            var resistors=layout.GetComponentsInChildren<SparkResistor>(false);int a=0,b=0;foreach(var r in resistors){if(!r||!r.ElectricalEnabled)continue;if(Math.Abs(r.ResistanceOhms-c.R1)<=1e-6*Math.Max(1,c.R1))a++;if(c.Kind=="divider"&&Math.Abs(r.ResistanceOhms-c.R2)<=1e-6*Math.Max(1,c.R2))b++;}
            return "Read-only active layout resistor rating matches: R1 "+a+(c.Kind=="divider"?"; R2 "+b+(c.R1==c.R2?" (same pool; requires two distinct parts)":""):"")+". "+c.Parts+". Presence is not availability, pickup authorization, load/device match or reviewed construction approval. Use ARCHITECT for the isolated design; native construction remains separate.";
        }
        string CreatorExecute(string c)
        {
            var block=CreatorBlocker(c);if(block.Length>0)return block;
            if(c=="creator"||c=="creator help")return SparkCreatorDesign.Help;
            if(c=="creator self test")return SparkCreatorDesign.SelfTest();
            if(c=="creator clear"){CreatorReset();return "Session design cleared; saved design retained.";}
            if(c=="creator compare")return CreatorList();
            if(c.StartsWith("creator pick ",StringComparison.Ordinal)){if(!int.TryParse(c.Substring(13),out int index)||index<1||index>creatorDesign.Options.Count)return "Choose a valid candidate rank.";creatorChoice=index-1;return SparkCreatorDesign.Describe(CreatorChoice);}
            if(c=="creator verify"||c=="creator transfer"||c=="creator report"||c=="creator inventory"){
                var choice=CreatorChoice;if(c=="creator report")return SparkCreatorDesign.Describe(choice)+"\nNetwork: "+choice.Command;
                if(c=="creator inventory")return CreatorInventory(choice);
                if(!SparkCreatorDesign.Verify(choice,out var model,out var why))return why;
                if(c=="creator transfer"){StopPending();transLast=model;Trace("CREATOR transferred verified isolated model to TRANSCENDENCE");return "Transferred to TRANS; ARCHITECT / Use last TRANS imports the schematic.\n"+SparkCreatorDesign.Describe(choice)+"\n"+model.Summary;}
                return "FORMULA / TRANSCENDENCE agreement PASS.\n"+SparkCreatorDesign.Describe(choice)+"\n"+model.Summary;
            }
            if(c=="creator save"||c=="creator load"||c=="creator forget"){
                try{if(c=="creator forget"){PlayerPrefs.DeleteKey(CreatorKey);PlayerPrefs.Save();return "Saved CREATOR design forgotten.";}
                    if(c=="creator save"){PlayerPrefs.SetString(CreatorKey,(creatorChoice+1).ToString(CultureInfo.InvariantCulture)+"\n"+creatorDesign.Request);PlayerPrefs.Save();return "Saved one CREATOR request and rank (replaces previous CREATOR slot).";}
                    var raw=PlayerPrefs.GetString(CreatorKey,"");if(raw.Length>250)return "Saved design invalid.";var lines=raw.Split('\n');if(lines.Length!=2||!int.TryParse(lines[0],out int rank)||!SparkCreatorDesign.Search(lines[1],out var restored,out _)||rank<1||rank>restored.Options.Count)return "Saved design invalid.";
                    if(!SparkCreatorDesign.Verify(restored.Options[rank-1],out _,out var why))return why;creatorDesign=restored;creatorChoice=rank-1;return "Restored and recalculated.\n"+CreatorList();
                }catch(Exception ex){return "CREATOR storage unavailable: "+ex.GetType().Name;}}
            bool auto=c=="creator auto"||c.StartsWith("creator auto ",StringComparison.Ordinal);string request=c=="creator auto"?(creatorDesign?.Request??"divider"):c.Substring(auto?13:8);
            if(!SparkCreatorDesign.Search(request,out var d,out var error))return error;
            if(auto&&!SparkCreatorDesign.Verify(d.Options[0],out _,out error))return error;
            StopPending();creatorDesign=d;creatorChoice=auto?0:-1;Trace("CREATOR candidate search completed (isolated)");return (auto?"AUTO / top candidate verified against TRANSCENDENCE; no native actions.\n":"MANUAL / choose a candidate rank and verify.\n")+CreatorList();
        }
    }
}
