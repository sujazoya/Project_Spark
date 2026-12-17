using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using ProjectSpark.Gameplay;
using ProjectSpark.Circuit;
using ProjectSpark.Electrical;
using ProjectSpark.Measurement;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.AI;

namespace ProjectSpark.SparkV5.Pro
{
    // Read-only native evidence + isolated mesh projections. No source material, physics, wiring or power writes.
    public sealed partial class SparkSuperAbilityDirector
    {
        const int SpectrumDesktopLimit=24, SpectrumMobileLimit=12, SpectrumGraphLimit=128;
        static readonly string[] SpectrumModes={"voltage","current","power","thermal"};
        sealed class SpectrumSample
        {
            public SparkElectricalComponent Component;
            public SparkTerminal A,B;
            public int NodeA=-1,NodeB=-1;
            public bool Numbers,Pair,Resistor,Thermal;
            public Vector3 Position; public Quaternion Rotation;
            public float V,I,P,Temperature,TerminalVoltage;
            public Bounds Bounds;
        }
        sealed class SpectrumSnapshot
        {
            public LevelGamePlayManager Manager;
            public Transform Layout,Selection;
            public SparkLevelDefinition Level;
            public int Topology,Solve,Total;
            public bool All,Truncated;
            public readonly List<SpectrumSample> Samples=new List<SpectrumSample>();
            public string Text;
        }
        SpectrumSnapshot spectrumLast;
        float spectrumAmbient=25f,spectrumTheta=100f;
        bool SpectrumActive=>effect!=null && activeMode.StartsWith("spectrum ",StringComparison.Ordinal);
        static bool SpectrumCommand(string c)=>c!=null&&(c=="spectrum"||c.StartsWith("spectrum ",StringComparison.Ordinal));
        static bool SpectrumKnown(string c)=>c is "spectrum" or "spectrum plan" or "spectrum xray" or "spectrum layers" or "spectrum voltage" or "spectrum current" or "spectrum power" or "spectrum thermal" or "spectrum dna" or "spectrum auto" or "spectrum survey" or "spectrum capture" or "spectrum report" or "spectrum compare" or "spectrum status" or "spectrum clear" or "spectrum cancel" or "spectrum self test" || c=="spectrum thermal setup" || c.StartsWith("spectrum thermal setup ",StringComparison.Ordinal);
        static bool SpectrumVisual(string c)=>c is "spectrum xray" or "spectrum layers" or "spectrum voltage" or "spectrum current" or "spectrum power" or "spectrum thermal" or "spectrum auto" or "spectrum survey";
        bool SpectrumSame(SpectrumSnapshot r,LevelGamePlayManager m,Transform layout)=>r!=null&&r.Manager==m&&r.Layout==layout&&r.Level==m.ActiveLevel;
        bool SpectrumScopeValid(SpectrumSnapshot r,bool checkSamples)
        {
            if(!Allowed||!isActiveAndEnabled||!MotionBodySafe||MotionBusy||FusionBusy||OverlordActive||FieldBusy||ownsArm||(arms&&arms.IsActive)||(flight&&(flight.IsFlying||flight.IsMoving)))return false;
            if(!ObservationContext(out var m,out var root)||!SpectrumSame(r,m,root)||r.Topology!=m.CircuitSystem.TopologyVersion)return false;
            if(!r.All&&(!r.Selection||Selected()!=r.Selection))return false;
            if(checkSamples)foreach(var x in r.Samples)if(!x.Component||!x.Component.gameObject.activeInHierarchy||!x.Component.transform.IsChildOf(root)||(x.Component.transform.position-x.Position).sqrMagnitude>0.000001f||Quaternion.Angle(x.Component.transform.rotation,x.Rotation)>1f)return false;
            return true;
        }
        bool SpectrumValid(SpectrumSnapshot r,bool requireSolve)=>SpectrumScopeValid(r,requireSolve)&&
            (!requireSolve||r.Solve>=0&&PhoenixRevision(r.Manager)==r.Solve);
        string SpectrumBlocker(string c)
        {
            if(!SpectrumKnown(c))return "Unknown SPECTRUM command.";
            if(!executive||!isActiveAndEnabled||executive.ExamMode)return "SPECTRUM unavailable during examination or inactive AI.";
            if(c=="spectrum cancel"||c=="spectrum status"||c=="spectrum self test")return "";
            if(SpectrumActive)return "Spectrum scan running; finish or cancel first.";
            if(!Allowed||!MotionBodySafe||MotionBusy||FusionBusy||OverlordActive||FieldBusy||ownsArm||(arms&&arms.IsActive)||(flight&&(flight.IsFlying||flight.IsMoving))||effect!=null||queueRunner!=null||jobs.Count>0)return "Safety, native ownership or another ability is active.";
            if(c=="spectrum clear"||c=="spectrum thermal setup"||c.StartsWith("spectrum thermal setup ",StringComparison.Ordinal))return "";
            if(!ObservationContext(out var m,out var root))return "Load an active campaign level.";
            if(c=="spectrum report"||c=="spectrum compare")return SpectrumSame(spectrumLast,m,root)?"":"Capture SPECTRUM evidence in this layout first.";
            if(c=="spectrum"||c=="spectrum plan"||c=="spectrum dna"||c=="spectrum survey"||c=="spectrum capture")return "";
            if(!Selected())return "Select an active-level component.";
            if(c=="spectrum xray"||c=="spectrum layers")return "";
            if(PhoenixRevision(m)<0)return "Wait for a current native electrical solve.";
            return "";
        }
        static bool SpectrumBounds(Transform t,out Bounds b)
        {
            b=new Bounds(t.position,Vector3.zero);bool any=false;
            foreach(var r in t.GetComponentsInChildren<MeshRenderer>(false))
            {
                if(!r||!r.enabled)continue;var f=r.GetComponent<MeshFilter>();if(!f||!f.sharedMesh)continue;
                if(!any){b=r.bounds;any=true;}else b.Encapsulate(r.bounds);
            }
            return any;
        }
        static bool SpectrumTemperature(float p,float ambient,float theta,out float value)
        {
            value=0;if(!OmniFinite(p)||!OmniFinite(ambient)||!OmniFinite(theta)||p<0||theta<=0)return false;
            value=ambient+p*theta;return OmniFinite(value);
        }
     SpectrumSnapshot SpectrumCapture(
    LevelGamePlayManager m,
    Transform root,
    Transform target,
    bool all,
    int cap)
{
    var s = new SpectrumSnapshot
    {
        Manager = m,
        Layout = root,
        Level = m.ActiveLevel,
        Selection = target,
        All = all,
        Topology = m.CircuitSystem.TopologyVersion,
        Solve = PhoenixRevision(m)
    };

    var solver = m.ElectricalSolver;

    var graph = s.Solve >= 0
        ? solver.LatestSolveResult.Context.Graph
        : null;

    var source = new List<SparkElectricalComponent>();

    if (all)
    {
        foreach (var e in root.GetComponentsInChildren
                 <SparkElectricalComponent>(false))
        {
            if (e && !e.GetComponentInParent<SparkMultimeter>())
                source.Add(e);
        }
    }
    else if (target)
    {
        var e = target.GetComponentInParent
            <SparkElectricalComponent>();

        if (e &&
            e.transform.IsChildOf(root) &&
            !target.GetComponentInParent<SparkMultimeter>())
        {
            source.Add(e);
        }
    }

    s.Total = source.Count;
    s.Truncated = source.Count > cap;

    if (all && cap != SpectrumGraphLimit)
    {
        source.Sort((a, b) =>
        {
            float da = (a.transform.position -
                        transform.position).sqrMagnitude;

            float db = (b.transform.position -
                        transform.position).sqrMagnitude;

            int n = da.CompareTo(db);

            return n != 0
                ? n
                : a.GetInstanceID().CompareTo(b.GetInstanceID());
        });
    }

    for (int j = 0; j < Math.Min(cap, source.Count); j++)
    {
        var e = source[j];

        var x = new SpectrumSample
        {
            Component = e,
            Resistor = e is SparkResistor,
            Position = e.transform.position,
            Rotation = e.transform.rotation
        };

        if (!SpectrumBounds(e.transform, out x.Bounds))
        {
            x.Bounds = new Bounds(
                e.transform.position,
                Vector3.one * .02f);
        }

        // V22.0.1: LINQ-independent membership validation.
        if (graph != null &&
            e.ElectricalEnabled &&
            SpectrumContainsComponent(
                solver.ElectricalComponents, e))
        {
            var v = e.ElectricalState;

            if (v.Conduction != SparkConductionState.Unknown &&
                OmniFinite(v.Voltage) &&
                OmniFinite(v.Current) &&
                OmniFinite(v.Power))
            {
                x.Numbers = true;
                x.V = v.Voltage;
                x.I = v.Current;
                x.P = v.Power;

                if (x.Resistor)
                {
                    x.Thermal = SpectrumTemperature(
                        Mathf.Abs(x.P),
                        spectrumAmbient,
                        spectrumTheta,
                        out x.Temperature);
                }
            }

            if (graph.TryGetComponentTerminals(e, out var pins) &&
                pins != null &&
                pins.Length == 2 &&
                pins[0] &&
                pins[1] &&
                graph.TryGetNode(pins[0], out int a) &&
                graph.TryGetNode(pins[1], out int b))
            {
                x.A = pins[0];
                x.B = pins[1];
                x.NodeA = a;
                x.NodeB = b;
                x.Pair = true;
                if (x.Resistor && solver.LatestSolveResult.TryGetVoltage(x.A, x.B, out float terminalVoltage) && OmniFinite(terminalVoltage))
                    x.TerminalVoltage = terminalVoltage;
            }
        }

        s.Samples.Add(x);
    }

    s.Text = SpectrumReport(s);

    return s;
}

private static bool SpectrumContainsComponent(
    IEnumerable<SparkElectricalComponent> components,
    SparkElectricalComponent target)
{
    if (components == null || target == null)
        return false;

    foreach (var component in components)
    {
        if (component == target)
            return true;
    }

    return false;
}
        string SpectrumReport(SpectrumSnapshot s)
        {
            var b=new StringBuilder($"SPECTRUM historical capture | Level {s.Level.LevelNumber} | topology {s.Topology} | solve {s.Solve} | {s.Samples.Count}/{s.Total} models"+(s.Truncated?" (bounded scope)":""));
            b.Append(FormattableString.Invariant($"\nThermal assumption: resistor steady-state T=ambient+|P|*Rtheta; ambient={spectrumAmbient:G4} C, Rtheta={spectrumTheta:G4} K/W. Not measured or rated temperature."));
            foreach(var x in s.Samples)
            {
                b.Append("\n").Append(x.Component.name).Append(": ");
                if(!x.Numbers)b.Append("native readings unavailable");else b.Append(FormattableString.Invariant($"signed native V={x.V:G5} V, I={x.I:G5} A, P={x.P:G5} W"));
                if(x.Thermal)b.Append(FormattableString.Invariant($" | hypothetical T={x.Temperature:G5} C"));
                if(x.Pair)b.Append(" | nodes ").Append(x.NodeA).Append(" / ").Append(x.NodeB);
            }
            return b.ToString();
        }
        static bool SpectrumParallel(int a,int b,int c,int d)=>a!=b&&c!=d&&((a==c&&b==d)||(a==d&&b==c));
        string SpectrumDNA(SpectrumSnapshot s)
        {
            var b=new StringBuilder("CIRCUIT DNA | native two-terminal graph | structural candidates only. Models "+s.Samples.Count+"/"+s.Total+"; revision "+s.Solve+".");
            if(s.Solve<0)return b.Append("\nCurrent graph unavailable.").ToString();
            int parallel=0,series=0;var degree=new Dictionary<int,int>();bool complete=!s.Truncated;
            foreach(var x in s.Samples)
            {
                if(!x.Pair){complete=false;continue;}if(x.NodeA==x.NodeB){complete=false;continue;}
                foreach(int n in new[]{x.NodeA,x.NodeB})degree[n]=degree.TryGetValue(n,out int k)?k+1:1;
            }
            for(int i=0;i<s.Samples.Count;i++)for(int j=i+1;j<s.Samples.Count;j++)
            {
                var x=s.Samples[i];var y=s.Samples[j];if(!x.Pair||!y.Pair||!x.Resistor||!y.Resistor||x.NodeA==x.NodeB||y.NodeA==y.NodeB)continue;
                if(SpectrumParallel(x.NodeA,x.NodeB,y.NodeA,y.NodeB)){if(parallel++<12)b.Append("\nParallel resistor pair: ").Append(x.Component.name).Append(" / ").Append(y.Component.name);continue;}
                int n=x.NodeA==y.NodeA||x.NodeA==y.NodeB?x.NodeA:x.NodeB==y.NodeA||x.NodeB==y.NodeB?x.NodeB:-1;
                if(complete&&n>=0&&degree[n]==2){if(series++<12)b.Append("\nSeries candidate at degree-two node ").Append(n).Append(": ").Append(x.Component.name).Append(" / ").Append(y.Component.name);}
            }
            return b.Append("\nParallel pairs: ").Append(parallel).Append("; degree-two series candidates: ").Append(series).Append(complete?".":" (series suppressed: graph scope incomplete).").Append(" Degree counts cover sampled two-terminal models only; omitted devices may alter interpretation. No functional topology, circuit health or wire current certification.").ToString();
        }
        static Color SpectrumColor(float value,float scale)
        {float t=Mathf.Clamp01(Mathf.Abs(value)/Mathf.Max(scale,1e-9f));return Color.Lerp(new Color(.1f,.65f,1f),new Color(1f,.24f,.08f),t);}
        static float SpectrumValue(SpectrumSample x,string mode)=>mode=="voltage"?Mathf.Abs(x.V):mode=="current"?Mathf.Abs(x.I):mode=="power"?Mathf.Abs(x.P):Mathf.Max(0,x.Temperature);
        void SpectrumTint(LineRenderer l,Color c)
        {
            l.startColor=l.endColor=c;var mp=new MaterialPropertyBlock();mp.SetColor("_BaseColor",c);mp.SetColor("_Color",c);l.SetPropertyBlock(mp);
        }
        void SpectrumBox(Bounds b,Color c)
        {
            var v=b.extents+Vector3.one*.006f;var p=b.center;Vector3[] pts=new Vector3[8];for(int i=0;i<8;i++)pts[i]=p+new Vector3((i&1)==0?-v.x:v.x,(i&2)==0?-v.y:v.y,(i&4)==0?-v.z:v.z);
            var line=Line(16,Mathf.Clamp(v.magnitude*.018f,.001f,.012f));int[] indices={0,1,3,2,0,4,5,1,5,7,3,7,6,2,6,4};for(int i=0;i<indices.Length;i++)line.SetPosition(i,pts[indices[i]]);SpectrumTint(line,c);
        }
        void SpectrumMeter(SpectrumSample x,string mode,float scale)
        {
            if(!x.Component||!x.Numbers||(mode=="thermal"&&!x.Thermal))return;
            float value=SpectrumValue(x,mode);var color=SpectrumColor(value,scale);SpectrumBox(x.Bounds,color);
            if(mode=="current"&&x.Pair&&x.Resistor&&x.A&&x.B&&Mathf.Abs(x.I)>1e-8f)
            {
                // Use the same immutable snapshot for magnitude and native terminal polarity.
                float dv=x.TerminalVoltage;
                if(Mathf.Abs(dv)>1e-8f)
                {
                    Vector3 a=(dv>0?x.A:x.B).transform.position,b=(dv>0?x.B:x.A).transform.position;
                    Vector3 dir=b-a;if(dir.sqrMagnitude>1e-10f){Vector3 up=Vector3.up*Mathf.Clamp(dir.magnitude*.1f,.004f,.035f);a+=up;b+=up;var line=Line(2,.003f);line.SetPosition(0,a);line.SetPosition(1,b);SpectrumTint(line,color);Vector3 side=Vector3.Cross(dir.normalized,Vector3.up);if(side.sqrMagnitude<.01f)side=Vector3.right;side.Normalize();var arrow=Line(3,.003f);float h=Mathf.Min(.025f,dir.magnitude*.25f);arrow.SetPosition(0,b-dir.normalized*h+side*h*.5f);arrow.SetPosition(1,b);arrow.SetPosition(2,b-dir.normalized*h-side*h*.5f);SpectrumTint(arrow,color);}
                }
            }
        }
        IEnumerator SpectrumRun(string command,SpectrumSnapshot s,List<MeshFilter> meshes)
        {
            yield return null;
            bool geometry=meshes!=null,done=false;
            try
            {
                // Capture validates freshness synchronously. Later solves do not replace the displayed sample.
                if(!SpectrumScopeValid(s,!geometry))yield break;
                visual=new GameObject("SPECTRUM / read-only projection");visual.layer=2; // world-space root, not a gameplay component
                if(geometry)
                {
                    var proxies=new List<Transform>();var origins=new List<Vector3>();var shifts=new List<Vector3>();
                    foreach(var mf in meshes)
                    {
                        if(!mf||!mf.sharedMesh)continue;
                        var go=new GameObject("Authored mesh layer",typeof(MeshFilter),typeof(MeshRenderer));go.layer=2;go.transform.SetParent(visual.transform,false);go.transform.position=mf.transform.position;go.transform.rotation=mf.transform.rotation;go.transform.localScale=mf.transform.lossyScale;go.GetComponent<MeshFilter>().sharedMesh=mf.sharedMesh;
                        var r=go.GetComponent<MeshRenderer>();var materials=new Material[Mathf.Max(1,mf.sharedMesh.subMeshCount)];for(int i=0;i<materials.Length;i++)materials[i]=Sensor();r.sharedMaterials=materials;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
                        proxies.Add(go.transform);origins.Add(go.transform.position);Vector3 d=go.transform.position-s.Selection.position;if(d.sqrMagnitude<1e-8f)d=Quaternion.Euler(0,proxies.Count*137.5f,0)*Vector3.right;shifts.Add(d.normalized*.18f);
                    }
                    Vector3 originalPosition=s.Selection.position;Quaternion originalRotation=s.Selection.rotation;
                    float duration=6f,elapsed=0;while(elapsed<duration&&SpectrumValid(s,false)&&proxies.Count>0&&(s.Selection.position-originalPosition).sqrMagnitude<0.000001f&&Quaternion.Angle(s.Selection.rotation,originalRotation)<1f)
                    {float t=Mathf.Clamp01(elapsed/duration);for(int i=0;i<proxies.Count;i++)proxies[i].position=origins[i]+Vector3.up*.15f+(command=="spectrum layers"?shifts[i]*Mathf.Sin(t*Mathf.PI):Vector3.zero);stage="SPECTRUM / AUTHORED MESHES";progress=t;elapsed+=Time.unscaledDeltaTime;yield return null;}
                    done=elapsed>=duration&&SpectrumValid(s,false);if(done)status=$"SPECTRUM projected {proxies.Count} existing static mesh layers. No hidden geometry inferred.";
                }
                else
                {
                    string[] modes=command=="spectrum auto"||command=="spectrum survey"?SpectrumModes:new[]{command.Substring(9)};
                    for(int k=0;k<modes.Length;k++)
                    {
                        if(!SpectrumScopeValid(s,true))yield break;
                        ClearVisual();visual=new GameObject("SPECTRUM / "+modes[k]);visual.layer=2;
                        string mode=modes[k];float scale=0;int valid=0;
                        foreach(var x in s.Samples)if(x.Numbers&&(mode!="thermal"||x.Thermal)){scale=Mathf.Max(scale,SpectrumValue(x,mode));valid++;}
                        foreach(var x in s.Samples)SpectrumMeter(x,mode,scale);
                        stage="SPECTRUM / "+mode.ToUpperInvariant()+" "+valid+" models | sampled solve "+s.Solve;
                        float elapsed=0;while(elapsed<3f&&SpectrumScopeValid(s,true)){progress=(k+Mathf.Clamp01(elapsed/3f))/modes.Length;elapsed+=Time.unscaledDeltaTime;yield return null;}
                        if(!SpectrumScopeValid(s,true))yield break;
                    }
                    done=true;status="SPECTRUM displayed historical native solve "+s.Solve+"; relative magnitude colors. Thermal overlay uses hypothetical resistor model. Use spectrum report.";
                }
            }
            finally
            {
                ClearVisual();effect=null;activeMode="";activeTarget=null;stage=done?"COMPLETED":"STOPPED";progress=done?1:0;if(!done)status="Spectrum interrupted or evidence changed; projections removed.";Trace(status);
            }
        }
        string SpectrumExecute(string c)
        {
            string block=SpectrumBlocker(c);if(block.Length>0)return block;
            if(c=="spectrum self test")return SpectrumSelfTest();
            if(c=="spectrum status")return SpectrumActive?stage+" | "+progress.ToString("P0"):"SPECTRUM idle. Use report for stored evidence.";
            if(c=="spectrum cancel"){if(SpectrumActive)CancelOwned();return "Spectrum stopped; no gameplay state changed.";}
            if(c=="spectrum clear"){spectrumLast=null;return "Spectrum capture cleared.";}
            if(c=="spectrum thermal setup")return FormattableString.Invariant($"Hypothetical resistor model ambient={spectrumAmbient:G4} C, Rtheta={spectrumTheta:G4} K/W. Use spectrum thermal setup 25 100.");
            if(c.StartsWith("spectrum thermal setup ",StringComparison.Ordinal))
            {var p=c.Substring(23).Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);if(p.Length!=2||!float.TryParse(p[0],NumberStyles.Float,CultureInfo.InvariantCulture,out float a)||!float.TryParse(p[1],NumberStyles.Float,CultureInfo.InvariantCulture,out float t)||!OmniFinite(a)||!OmniFinite(t)||a< -50||a>150||t<1||t>1000)return "Enter ambient -50..150 C and Rtheta 1..1000 K/W.";spectrumAmbient=a;spectrumTheta=t;spectrumLast=null;return "Hypothetical resistor thermal assumptions updated; previous capture cleared.";}
            if(!ObservationContext(out var m,out var root))return "Context unavailable.";
            if(c=="spectrum"||c=="spectrum plan")return "Select component for voltage/current/power/thermal or authored mesh layers. Survey scans nearby native models; DNA compares native terminal nodes. Colors are relative; thermal is hypothetical.";
            if(c=="spectrum report")return "Stored evidence (not a new measurement):\n"+spectrumLast.Text;
            if(c=="spectrum compare")
            {
                var old=spectrumLast;var next=SpectrumCapture(m,root,old.Selection,old.All,old.Samples.Count);var b=new StringBuilder("Historical comparison | previous solve "+old.Solve+" / current "+next.Solve+" | topology "+old.Topology+" / "+next.Topology);
                if(!SpectrumValid(next,true)||old.Solve<0||next.Solve<0||old.Topology!=next.Topology||old.Solve==next.Solve)return b.Append(". No comparable independent solve at the same topology.").ToString();
                foreach(var x in old.Samples)foreach(var y in next.Samples)if(x.Component&&x.Component==y.Component&&x.Numbers&&y.Numbers)b.Append(FormattableString.Invariant($"\n{x.Component.name}: delta V={(double)y.V-x.V:G5} V; delta I={(double)y.I-x.I:G5} A; delta P={(double)y.P-x.P:G5} W"));
                return b.Append("\nDescriptive differences only; no causal inference.").ToString();
            }
            bool geometry=c=="spectrum xray"||c=="spectrum layers",all=c=="spectrum survey"||c=="spectrum capture"||c=="spectrum dna";var target=Selected();
            var s=SpectrumCapture(m,root,target,all,c=="spectrum dna"?SpectrumGraphLimit:Application.isMobilePlatform?SpectrumMobileLimit:SpectrumDesktopLimit);
            if(c=="spectrum dna"){if(!SpectrumValid(s,true))return "Fresh native graph required.";return SpectrumDNA(s);}
            if(c=="spectrum capture"){if(!SpectrumValid(s,true))return "Fresh native solve required.";spectrumLast=s;return s.Text;}
            if(!SpectrumVisual(c))return "Unsupported spectrum operation.";
            if(!LineMaterial())return "No compatible projection material.";
            List<MeshFilter> meshes=null;
            if(geometry){meshes=new List<MeshFilter>();foreach(var f in target.GetComponentsInChildren<MeshFilter>(false)){if(!f||!f.sharedMesh)continue;var r=f.GetComponent<MeshRenderer>();if(!r||!r.enabled)continue;meshes.Add(f);if(meshes.Count>=(Application.isMobilePlatform?6:12))break;}if(meshes.Count==0)return "No authored static mesh layers available.";}
            else {if(!SpectrumValid(s,true))return "Fresh native evidence required.";bool any=false;foreach(var x in s.Samples)if(x.Numbers&&(c!="spectrum thermal"||x.Thermal)){any=true;break;}if(!any)return "No supported current numerical component evidence.";spectrumLast=s;}
            StopPending();ClearVisual();activeMode=c;activeTarget=target;stage="SPECTRUM PREPARE";progress=0;effect=StartCoroutine(SpectrumRun(c,s,meshes));return "SPECTRUM scan started; no native component changes.";
        }
        internal static bool SpectrumGuardAsk(SparkProExecutive source,string q,out string response)
        {
            response=null;var d=source?source.GetComponent<SparkSuperAbilityDirector>():null;if(!d||!d.SpectrumActive)return false;
            if(q.StartsWith("spark ",StringComparison.Ordinal))q=q.Substring(6);
            if(q=="stop"||q=="emergency stop"||q=="return to idle"){d.CancelOwned();return false;}
            if(q=="ability cancel"){d.CancelOwned();response="Spectrum cancelled.";return true;}
            if(q=="ability status"){response=d.SpectrumExecute("spectrum status");return true;}
            if(q.StartsWith("ability spectrum",StringComparison.Ordinal)){response=d.SpectrumExecute(q.Substring(8));return true;}
            if(q=="stop speaking"||q=="mute microphone")return false;
            response="SPECTRUM scan active; finish or cancel before another Spark command.";return true;
        }
        static string SpectrumSelfTest()
        {
            int n=0,t=0;void C(bool v){t++;if(v)n++;}
            C(SpectrumTemperature(.1f,25,100,out float a)&&Mathf.Abs(a-35)<.001f);C(SpectrumTemperature(0,25,100,out float b)&&b==25);C(!SpectrumTemperature(-1,25,100,out _));C(!SpectrumTemperature(float.NaN,25,100,out _));C(!SpectrumTemperature(1,25,0,out _));C(SpectrumParallel(1,2,2,1));C(SpectrumParallel(1,2,1,2));C(!SpectrumParallel(1,2,2,3));C(!SpectrumParallel(1,1,1,1));C(SpectrumKnown("spectrum auto")&&!SpectrumKnown("spectrum arbitrary"));
            return $"SPECTRUM model self-test {n}/{t} {(n==t?"PASS":"FAIL")}. Does not test native graph or rendering.";
        }
    }
}
