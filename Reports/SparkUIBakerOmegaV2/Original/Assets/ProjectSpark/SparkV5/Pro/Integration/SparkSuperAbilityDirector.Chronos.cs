using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectSpark.SparkV5.Pro
{
    public sealed partial class SparkSuperAbilityDirector
    {
        const int ChronosCapacity=240;
        const float ChronosInterval=.1f;
        struct ChronosBody
        {
            public Rigidbody Body;
            public Vector3 Position, Velocity, Angular, Goal;
            public Quaternion Rotation;
            public float Yaw;
            public bool Held;
        }
        sealed class ChronosFrame
        {
            public float Time;
            public ChronosBody[] Bodies;
        }
        readonly List<ChronosFrame> chronosFrames=new List<ChronosFrame>(ChronosCapacity);
        float chronosClock,chronosSampleAge,chronosPlaybackAge;
        int chronosCursor=-1,chronosDirection;
        bool chronosFrozen,chronosRecording,chronosTrail;
        LineRenderer chronosLine;
        string chronosLast="No temporal workspace.";
        // V30.4.5: reversible IDEAL DC model history, entirely separate from native circuit and GENESIS session.
        // All edits are explicit, synchronous, bounded and verified with the existing numerical solver.
        sealed class ChronosLabFrame
        {
            public readonly string Command;
            public readonly double Output, Current, Power;
            public ChronosLabFrame(GenesisNetwork model, GenesisNetwork.Result result)
            { Command=model.Command; Output=result.Output; Current=result.SourceCurrent; Power=result.Power; }
        }
        sealed class ChronosLabTimeline
        {
            public const int Capacity=32;
            readonly List<ChronosLabFrame> frames=new List<ChronosLabFrame>(Capacity);
            public int Count=>frames.Count;
            public int Cursor { get; private set; }=-1;
            public ChronosLabFrame Current=>Cursor>=0?frames[Cursor]:null;
            public ChronosLabFrame Baseline=>Count>0?frames[0]:null;
            public void Clear(){frames.Clear();Cursor=-1;}
            static bool Near(double a,double b)=>GenesisNetwork.Finite(a)&&GenesisNetwork.Finite(b)&&Math.Abs(a-b)<=1e-10+Math.Abs(a)*1e-9;
            static bool TryFrame(string command,out ChronosLabFrame frame)
            {
                frame=null;
                if(!GenesisParseModel(command,out var model,out _)||!model.Solve(out var result)||
                    !GenesisNetwork.Finite(result.Output)||!GenesisNetwork.Finite(result.SourceCurrent)||!GenesisNetwork.Finite(result.Power))return false;
                frame=new ChronosLabFrame(model,result);return true;
            }
            public bool Append(string command,out string why)
            {
                why="Invalid or unsolved model; history unchanged.";
                if(!TryFrame(command,out var frame))return false;
                if(Cursor+1>=Capacity){why="Timeline full; restore an earlier snapshot or explicitly clear. Baseline retained.";return false;}
                int discarded=Count-Cursor-1;
                if(discarded>0)frames.RemoveRange(Cursor+1,discarded);
                frames.Add(frame);Cursor=Count-1;why="Snapshot solved and recorded; discarded "+discarded+" future frames.";return true;
            }
            public bool Move(int index,out string why)
            {
                why="No snapshot at that position; cursor unchanged.";
                if(index<0||index>=Count)return false;
                var previous=frames[index];
                why="Historical re-solve mismatch; cursor unchanged.";
                if(!TryFrame(previous.Command,out var solved)||!Near(previous.Output,solved.Output)||!Near(previous.Current,solved.Current)||!Near(previous.Power,solved.Power))return false;
                Cursor=index;why="Snapshot restored and independently re-solved.";return true;
            }
            public bool Edit(string action,out string why)
            {
                why="No electrical timeline; start or capture first.";
                if(Current==null||!GenesisParseModel(Current.Command,out var model,out _))return false;
                var p=model.Parameters;
                switch(action){case "half":p[0]*=.5;break;case "double":p[0]*=2;break;case "off":p[0]=0;break;case "resistor double":p[1]*=2;break;default:why="Unknown model edit.";return false;}
                // Validate edited parameters before constructing a frame. Rejected edits retain redo history.
                if(Math.Abs(p[0])>1000||!GenesisNetwork.Finite(p[0])){why="Source outside validated range.";return false;}
                for(int i=1;i<p.Length;i++)if(!GenesisNetwork.Finite(p[i])||p[i]<.01||p[i]>1e9){why="Resistance outside validated range.";return false;}
                return Append(GenesisNetwork.Create(model.Kind,p).Command,out why);
            }
        }
        readonly ChronosLabTimeline chronosLab=new ChronosLabTimeline();
        static bool ChronosLabKnown(string c)=>c is "chronos lab demo" or "chronos lab capture" or "chronos lab half" or "chronos lab double" or "chronos lab off" or "chronos lab resistor double" or "chronos lab undo" or "chronos lab redo" or "chronos lab baseline" or "chronos lab compare" or "chronos lab status" or "chronos lab clear" or "chronos lab self test";
        string ChronosLabBlocker(string c)
        {
            if(!ChronosLabKnown(c))return "Unknown CHRONOS electrical timeline command.";
            if(!executive||!isActiveAndEnabled||!executive.isActiveAndEnabled||executive.ExamMode)return "CHRONOS electrical timeline unavailable.";
            if(!FusionIdle||NativeFieldActive||FieldBusy||FusionBusy||OverlordActive||AbsoluteBusy||absoluteJobs.Count>0||PrimeBusy||GeneratorActive||WarpActive||ForgeWatching||SentinelRunning||pending!=null)return "Finish current work and resolve safety or ownership locks first.";
            if(c=="chronos lab demo"||c=="chronos lab capture"){
                if(chronosLab.Count>0)return "Timeline already exists. Clear explicitly before starting a new baseline.";
                if(c=="chronos lab capture"&&genesisLast==null)return "Solve a GENESIS ideal DC model first.";
                return "";
            }
            if(c=="chronos lab status"||c=="chronos lab self test"||c=="chronos lab clear")return "";
            return chronosLab.Count==0?"Start or capture an isolated electrical timeline first.":"";
        }
        string ChronosLabEvidence()
        {
            var x=chronosLab.Current;
            if(x==null)return "CHRONOS LAB | EMPTY | isolated ideal DC only.";
            return FormattableString.Invariant($"CHRONOS LAB | frame {chronosLab.Cursor+1}/{chronosLab.Count} | {x.Command} | Vout {x.Output:G8} V | I {x.Current:G8} A | P {x.Power:G8} W | isolated ideal DC; not live telemetry.");
        }
        string ChronosLabExecute(string c)
        {
            string b=ChronosLabBlocker(c);if(b.Length>0)return b;
            if(c=="chronos lab self test")return ChronosLabSelfTest();
            if(c=="chronos lab status")return ChronosLabEvidence();
            if(c=="chronos lab clear"){chronosLab.Clear();return "CHRONOS LAB | CLEARED | native state unchanged by timeline.";}
            if(c=="chronos lab compare"){
                var a=chronosLab.Baseline;var z=chronosLab.Current;
                return FormattableString.Invariant($"CHRONOS LAB | delta from baseline: Vout {z.Output-a.Output:G8} V | I {z.Current-a.Current:G8} A | P {z.Power-a.Power:G8} W | isolated model only.");
            }
            string why;bool ok;
            if(c=="chronos lab demo"||c=="chronos lab capture")ok=chronosLab.Append(c=="chronos lab demo"?"genesis divider 5 1000 1000":genesisLast.Command,out why);
            else if(c=="chronos lab undo"||c=="chronos lab redo"||c=="chronos lab baseline")ok=chronosLab.Move(c=="chronos lab baseline"?0:chronosLab.Cursor+(c=="chronos lab undo"?-1:1),out why);
            else ok=chronosLab.Edit(c.Substring("chronos lab ".Length),out why);
            return (ok?"VERIFIED: ":"BLOCKED: ")+why+" | "+ChronosLabEvidence();
        }
        static string ChronosLabSelfTest()
        {
            var t=new ChronosLabTimeline();int passed=0,total=0;
            void Check(bool ok){total++;if(ok)passed++;}
            Check(t.Append("genesis divider 5 1000 1000",out _)&&Math.Abs(t.Current.Output-2.5)<1e-10);
            Check(t.Edit("double",out _)&&Math.Abs(t.Current.Output-5)<1e-10&&Math.Abs(t.Current.Current-.005)<1e-10);
            Check(t.Edit("off",out _)&&t.Current.Output==0&&t.Current.Power==0);
            Check(t.Move(1,out _)&&Math.Abs(t.Current.Output-5)<1e-10);
            Check(t.Move(2,out _)&&t.Current.Power==0);
            Check(t.Move(0,out _)&&Math.Abs(t.Current.Output-2.5)<1e-10);
            Check(!t.Append("genesis divider 2001 1000 1000",out _)&&t.Count==3&&t.Cursor==0);
            Check(t.Edit("resistor double",out _)&&t.Count==2&&Math.Abs(t.Current.Output-5.0/3)<1e-10);
            Check(!t.Move(2,out _)&&t.Cursor==1);
            Check(!t.Edit("unknown",out _)&&t.Count==2);
            while(t.Count<ChronosLabTimeline.Capacity&&t.Append("genesis divider 5 1000 1000",out _)){}
            Check(t.Count==ChronosLabTimeline.Capacity&&!t.Edit("off",out _)&&t.Baseline.Command=="genesis divider 5 1000 1000");
            t.Clear();Check(t.Count==0&&t.Cursor==-1&&t.Current==null);
            return "CHRONOS LAB self-test "+passed+"/"+total+". Isolated numerical history only; not native time restoration.";
        }
        static bool ChronosCommand(string c)=>c!=null&&(c=="chronos"||c.StartsWith("chronos ",StringComparison.Ordinal));
        static bool ChronosKnown(string c)
        {
            if(ChronosLabKnown(c))return true;
            switch(c){case "chronos":case "chronos plan":case "chronos freeze":case "chronos resume":case "chronos capture":case "chronos record":case "chronos stop record":case "chronos rewind":case "chronos forward":case "chronos first":case "chronos last":case "chronos replay":case "chronos reverse":case "chronos pause":case "chronos compare":case "chronos trail":case "chronos status":case "chronos clear":case "chronos self test":return true;default:return false;}
        }
        static int ChronosIndex(int index,int count)=>count<=0?-1:Mathf.Clamp(index,0,count-1);
        static float ChronosDelay(float from,float to)=>Mathf.Max(FieldStep,Mathf.Abs(to-from));
        static int ChronosFuture(int cursor,int count)=>Mathf.Max(0,count-cursor-1);
        void ChronosReset(string why)
        {
            chronosFrames.Clear();chronosCursor=-1;chronosDirection=0;chronosClock=chronosSampleAge=chronosPlaybackAge=0;
            chronosFrozen=chronosRecording=chronosTrail=false;chronosLast=why;
            if(chronosLine){chronosLine.enabled=false;chronosLine.positionCount=0;}
        }
        void ChronosRosterChanged(){ChronosReset("Body roster changed; old timeline invalidated.");}
        void ChronosRefreshTrail()
        {
            if(!chronosTrail||chronosFrames.Count<2){if(chronosLine)chronosLine.enabled=false;return;}
            if(!chronosLine){chronosLine=FieldLine(FieldObject("CHRONOS / recorded trajectory",Vector3.zero),2,.002f);chronosLine.startColor=new Color(.15f,.85f,1f,1f);chronosLine.endColor=new Color(.65f,.35f,1f,1f);}
            chronosLine.positionCount=chronosFrames.Count;
            for(int i=0;i<chronosFrames.Count;i++)chronosLine.SetPosition(i,chronosFrames[i].Bodies[fieldIndex].Position);
            chronosLine.enabled=true;
        }
        void ChronosTruncate()
        {
            int n=ChronosFuture(chronosCursor,chronosFrames.Count);
            if(n>0)chronosFrames.RemoveRange(chronosCursor+1,n);
        }
        void ChronosCapture()
        {
            if(chronosFrames.Count>0&&chronosCursor!=chronosFrames.Count-1)ChronosTruncate();
            var frame=new ChronosFrame{Time=chronosClock,Bodies=new ChronosBody[fieldParts.Count]};
            for(int i=0;i<fieldParts.Count;i++){
                var p=fieldParts[i];var b=p.Body;
                frame.Bodies[i]=new ChronosBody{Body=b,Position=b.position,Rotation=b.rotation,Velocity=b.linearVelocity,Angular=b.angularVelocity,Goal=p.Goal,Yaw=p.Yaw,Held=p.Held};
            }
            if(chronosFrames.Count==ChronosCapacity)chronosFrames.RemoveAt(0);
            chronosFrames.Add(frame);chronosCursor=chronosFrames.Count-1;ChronosRefreshTrail();
        }
        void ChronosAfterStep(float dt)
        {
            chronosClock+=dt;
            if(!chronosRecording)return;
            chronosSampleAge+=dt;
            if(chronosSampleAge+1e-6f<ChronosInterval)return;
            chronosSampleAge=Mathf.Max(0,chronosSampleAge-ChronosInterval);ChronosCapture();
        }
        void ChronosFreeze()
        {
            // Do not restore an automatic formation's internal progress from a pose snapshot.
            // Freeze deliberately cancels that sequence, preserving current local force targets.
            if(fieldAuto){fieldAuto=false;fieldLast="Formation interrupted by CHRONOS; resume is manual physics only.";}
            chronosRecording=false;chronosFrozen=true;chronosDirection=0;chronosPlaybackAge=0;
            activeMode="field open";stage="CHRONOS / FROZEN";progress=0;
        }
        bool ChronosRestore(int index)
        {
            if(!chronosFrozen||!FieldContext()||index<0||index>=chronosFrames.Count)return false;
            var f=chronosFrames[index];if(f.Bodies.Length!=fieldParts.Count)return false;
            // Preflight all body identities before writing any state. All bodies are local proxies.
            for(int i=0;i<f.Bodies.Length;i++){
                var s=f.Bodies[i];if(!s.Body||s.Body!=fieldParts[i].Body||s.Body.gameObject.scene!=fieldScene||!FieldFinite(s.Position)||!FieldFinite(s.Velocity)||!FieldFinite(s.Angular))return false;
            }
            for(int i=0;i<f.Bodies.Length;i++){
                var s=f.Bodies[i];var p=fieldParts[i];p.Body.position=s.Position;p.Body.rotation=s.Rotation;p.Body.linearVelocity=s.Velocity;p.Body.angularVelocity=s.Angular;
                p.Goal=s.Goal;p.Yaw=s.Yaw;p.Held=s.Held;if(p.Beam)p.Beam.enabled=false;
            }
            chronosCursor=index;chronosClock=f.Time;progress=chronosFrames.Count<=1?1f:(float)index/(chronosFrames.Count-1);return true;
        }
        bool ChronosTemporalTick(float dt)
        {
            if(!chronosFrozen)return false;
            if(chronosDirection!=0){
                chronosPlaybackAge+=Mathf.Min(dt,.25f);int budget=8;
                while(budget-->0){
                    int next=chronosCursor+chronosDirection;
                    if(next<0||next>=chronosFrames.Count){chronosDirection=0;stage="CHRONOS / REPLAY COMPLETE";chronosLast="Recorded playback reached the endpoint; local physics remains frozen.";break;}
                    float delay=ChronosDelay(chronosFrames[chronosCursor].Time,chronosFrames[next].Time);
                    if(chronosPlaybackAge<delay)break;
                    chronosPlaybackAge-=delay;
                    if(!ChronosRestore(next)){chronosDirection=0;stage="CHRONOS / REPLAY BLOCKED";chronosLast="Snapshot restore rejected; physics remains frozen. Close workspace if context changed.";break;}
                }
            }
            return true;
        }
        string ChronosBlocker(string c)
        {
            if(ChronosLabKnown(c))return ChronosLabBlocker(c);
            if(!ChronosKnown(c))return "Unknown CHRONOS command.";
            if(!executive||!isActiveAndEnabled||executive.ExamMode)return "CHRONOS unavailable or restricted.";
            if(c=="chronos"||c=="chronos plan"||c=="chronos status"||c=="chronos self test")return "";
            if(!FieldBusy||!FieldContext())return "Open a valid TELEKINETIC field first.";
            if(c=="chronos pause")return chronosDirection!=0?"":"No replay running.";
            if(c=="chronos resume")return chronosFrozen?"":"Local physics is already running.";
            if(c=="chronos stop record")return chronosRecording?"":"No recording running.";
            if(chronosDirection!=0)return "Pause replay before editing the timeline.";
            if(c=="chronos record")return chronosFrozen?"Resume local physics before recording.":chronosRecording?"Already recording.":"";
            if(c=="chronos capture")return chronosFrozen&&chronosCursor>=0&&chronosCursor<chronosFrames.Count-1?"Resume to branch from the selected frame before capturing.":"";
            if(c=="chronos rewind"||c=="chronos forward"||c=="chronos first"||c=="chronos last")return chronosFrames.Count>0?"":"Capture or record a frame first.";
            if(c=="chronos replay"||c=="chronos reverse"||c=="chronos compare"||c=="chronos trail")return chronosFrames.Count>=2?"":"Need at least two recorded frames.";
            if(c=="chronos clear"&&chronosFrozen)return "Resume local physics before clearing the timeline.";
            return "";
        }
        string ChronosFieldBlocker(string c)
        {
            if(!chronosFrozen)return "";
            switch(c){case "field":case "field plan":case "field status":case "field self test":case "field next":case "field close":return "";default:return "CHRONOS frozen; resume or close before changing the field.";}
        }
        string ChronosExecute(string c)
        {
            if(ChronosLabKnown(c))return ChronosLabExecute(c);
            string b=ChronosBlocker(c);if(b.Length>0)return b;
            if(c=="chronos"||c=="chronos plan")return "CHRONOS / ISOLATED TIME CONTROL: open a TELEKINETIC field, capture frames manually or record at 10 Hz, freeze, rewind/forward, first/last, replay/reverse, compare and display a trajectory. Resume branches the timeline and discards later frames. Native circuit, global clock and checkpoints are unchanged. Recording is bounded to 240 frames and the existing field session deadline. For reversible isolated DC experiments use chronos lab demo or chronos lab capture, then half, double, off, resistor double, undo, redo, baseline, compare, status, clear with the chronos lab prefix.";
            if(c=="chronos self test")return ChronosSelfTest();
            if(c=="chronos status")return chronosLast+" | "+(chronosFrozen?(chronosDirection!=0?"REPLAY":"FROZEN"):chronosRecording?"RECORDING":"LIVE/IDLE")+" | frames "+chronosFrames.Count+"/240 | cursor "+(chronosCursor+1)+" | local time "+chronosClock.ToString("F2")+" s";
            if(c=="chronos freeze"){
                if(!chronosFrozen){ChronosCapture();ChronosFreeze();}return chronosLast="Local physics frozen. Global time unchanged; formation if active was interrupted.";
            }
            if(c=="chronos resume"){
                int removed=ChronosFuture(chronosCursor,chronosFrames.Count);ChronosTruncate();chronosFrozen=false;chronosDirection=0;chronosRecording=false;stage="FIELD MANUAL";progress=0;ChronosRefreshTrail();return chronosLast="Local physics resumed in manual mode; discarded "+removed+" future frames.";
            }
            if(c=="chronos capture"){ChronosCapture();return chronosLast="Captured local pose/velocity frame "+(chronosCursor+1)+"/"+chronosFrames.Count+".";}
            if(c=="chronos record"){ChronosCapture();chronosRecording=true;chronosSampleAge=0;return chronosLast="Automatic 10 Hz timeline recording enabled.";}
            if(c=="chronos stop record"){chronosRecording=false;ChronosCapture();return chronosLast="Recording stopped; "+chronosFrames.Count+" retained frames.";}
            if(c=="chronos pause"){chronosDirection=0;stage="CHRONOS / FROZEN";return chronosLast="Replay paused at frame "+(chronosCursor+1)+".";}
            if(c=="chronos clear"){ChronosReset("Timeline cleared; isolated bodies unchanged.");return chronosLast;}
            if(c=="chronos compare"){
                var a=chronosFrames[0];var z=chronosFrames[chronosFrames.Count-1];int i=fieldIndex;var x=a.Bodies[i];var y=z.Bodies[i];
                return "Historical proxy comparison / "+fieldParts[i].Source.name+" | time span "+(z.Time-a.Time).ToString("F3")+" s | displacement "+Vector3.Distance(x.Position,y.Position).ToString("F3")+" m | angular change "+Quaternion.Angle(x.Rotation,y.Rotation).ToString("F2")+" deg | speed delta "+(y.Velocity.magnitude-x.Velocity.magnitude).ToString("F3")+" m/s. Not live electrical evidence.";
            }
            if(c=="chronos trail"){chronosTrail=!chronosTrail;ChronosRefreshTrail();return chronosLast=chronosTrail?"Recorded trajectory displayed for selected proxy.":"Trajectory hidden.";}
            ChronosFreeze();
            int target=c=="chronos first"||c=="chronos replay"?0:c=="chronos last"||c=="chronos reverse"?chronosFrames.Count-1:ChronosIndex(chronosCursor+(c=="chronos rewind"?-1:1),chronosFrames.Count);
            if(!ChronosRestore(target))return chronosLast="Snapshot restore rejected; local physics frozen.";
            if(c=="chronos replay"||c=="chronos reverse"){chronosDirection=c=="chronos replay"?1:-1;stage=chronosDirection>0?"CHRONOS / FORWARD REPLAY":"CHRONOS / REVERSE REPLAY";return chronosLast="Recorded pose playback started; physics remains frozen.";}
            return chronosLast="Restored isolated frame "+(chronosCursor+1)+"/"+chronosFrames.Count+"; resume explicitly to simulate from here.";
        }
        static string ChronosSelfTest()
        {
            int n=0;void Check(bool ok){if(ok)n++;}
            Check(ChronosIndex(-1,0)==-1);Check(ChronosIndex(-10,5)==0);Check(ChronosIndex(9,5)==4);Check(ChronosIndex(2,5)==2);
            Check(ChronosFuture(2,5)==2);Check(ChronosFuture(4,5)==0);Check(ChronosFuture(-1,0)==0);
            Check(Mathf.Abs(ChronosDelay(2,1)-1)<.0001f);Check(ChronosDelay(0,0)==FieldStep);Check(ChronosKnown("chronos reverse")&&!ChronosKnown("chronos global rewind"));
            return "CHRONOS index/timing self-test "+n+"/10. Does not verify Unity rigid-body restore, scene isolation or rendering.";
        }
    }
}
