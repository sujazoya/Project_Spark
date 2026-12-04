using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.VFX;
using ProjectSpark.Gameplay;

namespace ProjectSpark.SparkV5.Pro
{
    // GENERATOR: bounded holographic reconstruction. No gameplay objects, colliders,
    // inventory, wiring, solver topology, or native robot transforms are modified.
    public sealed partial class SparkSuperAbilityDirector
    {
        const int GeneratorLimit=16;
        const float GeneratorSession=120f;
        sealed class GeneratorPiece
        {
            public Mesh Mesh;
            public Vector3 Position,Scale;
            public Quaternion Rotation;
            public string Label;
        }
        sealed class GeneratorBranch
        {
            public string Kind,Value;
            public int A,B;
        }
        sealed class GeneratorPlan
        {
            public string Name,Command;
            public GeneratorPiece[] Pieces;
            public GeneratorBranch[] Branches;
            public Transform Source;
            public LevelGamePlayManager Manager;
            public Transform Layout;
            public int Count=>Pieces!=null?Pieces.Length:Branches!=null?Branches.Length:0;
        }
        sealed class GeneratorVisual
        {
            public Transform Node;
            public Vector3 Home,Offset;
        }
        GeneratorPlan generatorPlan;
        readonly List<GeneratorVisual> generatorParts=new List<GeneratorVisual>(GeneratorLimit);
        int generatorGoal;
        float generatorPhase;
        bool generatorPaused;
        string generatorLast="No GENERATOR operation.";
        bool GeneratorActive=>effect!=null&&activeMode=="generator projection";
        public string GeneratorRibbon=>GeneratorActive?$"GENERATOR / {Mathf.FloorToInt(generatorPhase+.001f)}/{generatorParts.Count}":"GENERATOR / IDLE";
        static bool GeneratorCommand(string c)=>c!=null&&(c=="generator"||c.StartsWith("generator ",StringComparison.Ordinal));
        static bool GeneratorKnown(string c)=>c is "generator" or "generator plan" or "generator capture" or "generator import" or "generator matrix" or "generator demo" or "generator manifest" or "generator auto" or "generator next" or "generator back" or "generator assemble" or "generator disassemble" or "generator pause" or "generator resume" or "generator status" or "generator report" or "generator cancel" or "generator clear" or "generator self test";
        static bool GeneratorControl(string c)=>c is "generator next" or "generator back" or "generator assemble" or "generator disassemble" or "generator pause" or "generator resume";
        bool GeneratorReady=>FusionIdle&&!ForgeWatching&&!WarpActive&&!FieldBusy&&!OverlordActive&&!FusionBusy&&GenesisCanRead;
        bool GeneratorScope(GeneratorPlan p)=>p!=null&&(p.Pieces==null||(p.Source&&p.Source.gameObject.activeInHierarchy&&ObservationContext(out var m,out var layout)&&m==p.Manager&&layout==p.Layout));
        // Native blueprint approval is distinct from holographic reconstruction.
        // Execution delegates to the already reviewed FORGE/native workstation hub.
        const float GeneratorNativeReviewSeconds=30f;
        ForgeReview generatorNativeReview, generatorNativeRun;
        float generatorNativeReviewedAt;
        int generatorNativeOperation;
        string generatorNativeLast="No native GENERATOR operation in this context.";
        static bool GeneratorNativeCommand(string c)=>c!=null&&c.StartsWith("generator native ",StringComparison.Ordinal);
        static bool GeneratorNativeKnown(string c)=>c is "generator native plan" or "generator native approve" or "generator native status" or "generator native cancel";
        bool GeneratorNativeOwns=>generatorNativeRun!=null&&ReferenceEquals(generatorNativeRun,forgeRun)&&ForgeOwns&&forgeOperation==generatorNativeOperation;
        bool GeneratorNativeSupported(ForgeReview r)=>r!=null&&r.Plan&&r.Plan.WorkstationProcedure&&(r.Plan.LevelNumber==21||r.Plan.LevelNumber==25)&&r.Mode==SparkEngineeringControlHub.OperatingMode.Auto;
        string GeneratorNativeBlocker(string c)
        {
            if(!GeneratorNativeKnown(c))return "Unknown native GENERATOR command.";
            if(!executive||!isActiveAndEnabled)return "Native GENERATOR unavailable.";
            if(c=="generator native cancel")return "";
            if(executive.ExamMode)return "Native GENERATOR restricted during independent assessment.";
            if(c=="generator native status")return "";
            if(Time.timeScale<=0f||SentinelPhysicalActive||SentinelRunning||sentinelOverlay||NativeFieldActive||GeneratorActive||ForgeWatching)return "Finish or cancel the current owned operation first.";
            return ForgePreflight();
        }
        string GeneratorNativeStatus()
        {
            if(generatorNativeRun==null)return generatorNativeLast;
            if(!GeneratorNativeOwns||!ForgeContext(generatorNativeRun))return "Native GENERATOR operation is historical or ownership changed; no current completion claimed.";
            return (hub.IsExecuting?generatorNativeLast:"Native GENERATOR result")+" | "+ForgeVerification();
        }
        string GeneratorNativeExecute(string c)
        {
            string block=GeneratorNativeBlocker(c);if(block.Length!=0)return block;
            if(c=="generator native status")return GeneratorNativeStatus();
            if(c=="generator native cancel"){
                generatorNativeReview=null;
                if(GeneratorNativeOwns&&hub.IsExecuting){ForgeCancelOwned("GENERATOR cancellation requested.");generatorNativeLast="Native GENERATOR cancellation requested; physical rest not yet certified.";return generatorNativeLast;}
                return generatorNativeRun==null?"Native GENERATOR preview cancelled; no operation dispatched.":GeneratorNativeStatus();
            }
            if(c=="generator native plan"){
                generatorNativeReview=null;
                if(!ForgeCapture(out var r,out var why))return why;
                if(!GeneratorNativeSupported(r))return "Native GENERATOR requires the approved Level 21 or 25 workstation blueprint and FORGE Auto mode.";
                generatorNativeReview=r;generatorNativeReviewedAt=Time.unscaledTime;
                return "PREVIEW ONLY: native GENERATOR authored workstation blueprint. "+ForgeRequirements(r)+" Review revision "+r.Revision+". Approve within 30 s. "+hub.ExplainConstruction();
            }
            var reviewed=generatorNativeReview;generatorNativeReview=null;
            if(reviewed==null||Time.unscaledTime-generatorNativeReviewedAt>GeneratorNativeReviewSeconds)return "Preview the reviewed native GENERATOR blueprint first (missing or expired review).";
            if(!GeneratorNativeSupported(reviewed))return "Native GENERATOR blueprint not supported.";
            if(!ForgeStillReviewed(reviewed,out var stale))return stale;
            forgeReview=reviewed;
            string response=ForgeLaunch(true);
            if(!ReferenceEquals(forgeRun,reviewed)||!ForgeOwns||!hub.IsExecuting)return "Native GENERATOR dispatch not verified: "+response;
            generatorNativeRun=reviewed;generatorNativeOperation=forgeOperation;
            generatorNativeLast="Native GENERATOR reviewed blueprint dispatched; completion pending.";
            return generatorNativeLast+" "+response;
        }
        string GeneratorBlocker(string c)
        {
            if(GeneratorNativeCommand(c))return GeneratorNativeBlocker(c);
            if(!GeneratorKnown(c))return "Unknown GENERATOR command. Use generator plan.";
            if(c=="generator cancel")return "";
            if(!executive||!isActiveAndEnabled||executive.ExamMode)return "GENERATOR unavailable in this context.";
            if(c is "generator" or "generator plan" or "generator status" or "generator report" or "generator self test")return "";
            if(GeneratorActive)return GeneratorControl(c)||c=="generator auto"?"":"Finish or cancel the current GENERATOR projection.";
            if(GeneratorControl(c))return "Manifest a blueprint or mesh reconstruction first.";
            if(!GeneratorReady)return "Finish existing abilities and native operations; resolve warnings first.";
            if(c=="generator capture"&&(!ObservationContext(out _,out _)||!Selected()))return "Select an active layout component.";
            if(c=="generator import"&&transLast==null)return "Solve a TRANSCENDENCE model first.";
            if(c=="generator matrix"&&matrixWorlds[matrixSelected]==null)return "Select a MATRIX world first.";
            if((c=="generator manifest"||c=="generator auto")&&!GeneratorScope(generatorPlan))return "Capture a component or import an experimental blueprint first.";
            return "";
        }
        static bool GeneratorParseBranches(string command,out GeneratorBranch[] branches)
        {
            branches=null;if(string.IsNullOrWhiteSpace(command))return false;
            var tokens=command.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);int start=MatrixBranchStart(tokens);
            if(start<0||tokens.Length<=start||tokens.Length-start>GeneratorLimit||tokens[0]!="trans")return false;
            var list=new List<GeneratorBranch>();
            for(int i=start;i<tokens.Length;i++){
                var b=tokens[i].Split(',');if(b.Length<4||b.Length>5||!int.TryParse(b[1],NumberStyles.None,CultureInfo.InvariantCulture,out int a)||!int.TryParse(b[2],NumberStyles.None,CultureInfo.InvariantCulture,out int z)||a<0||a>7||z<0||z>7||a==z)return false;
                if(b[0]!="r"&&b[0]!="l"&&b[0]!="c"&&b[0]!="d")return false;
                if((b[0]=="d"&&b.Length!=5)||(b[0]!="d"&&b.Length!=4))return false;
                for(int j=3;j<b.Length;j++)if(!MatrixParse(b[j],out _))return false;
                list.Add(new GeneratorBranch{Kind=b[0],A=a,B=z,Value=b[0]=="d"?b[3]+" V / "+b[4]+" ohm":b[3]+(b[0]=="r"?" ohm":b[0]=="c"?" uF":" mH")});
            }
            branches=list.ToArray();return true;
        }
        bool GeneratorImport(string command,string name,out string why)
        {
            if(!SparkTranscendenceModels.TrySolve(command,out var solved,out why))return false;
            if(!GeneratorParseBranches(solved.Command,out var branches)){why="Unsupported blueprint format; no partial reconstruction created.";return false;}
            generatorPlan=new GeneratorPlan{Name=name,Command=solved.Command,Branches=branches};why="";return true;
        }
        bool GeneratorCapture(out string why)
        {
            why="No eligible selected static mesh component.";
            if(!ObservationContext(out var m,out var layout))return false;var source=Selected();
            if(!source||!(source==layout||source.IsChildOf(layout))||source==layout)return false;
            var renderers=new List<MeshRenderer>();Bounds bounds=default;long vertices=0;
            foreach(var r in source.GetComponentsInChildren<Renderer>(false)){
                if(!r||!r.enabled||r is LineRenderer||r is ParticleSystemRenderer)continue;
                if(!(r is MeshRenderer)&&r.TryGetComponent<VisualEffect>(out _))continue;
                if(!(r is MeshRenderer mr)){why="Unsupported non-static renderer: "+r.name;return false;}
                var mf=mr.GetComponent<MeshFilter>();if(!mf||!mf.sharedMesh){why="Missing mesh: "+r.name;return false;}
                vertices+=mf.sharedMesh.vertexCount;
                if(renderers.Count>=GeneratorLimit||vertices>(Application.isMobilePlatform?100000:250000)){why="Mesh reconstruction budget exceeded; select a smaller component.";return false;}
                if(!FieldFinite(r.bounds.center)||!FieldFinite(r.bounds.size))return false;
                if(renderers.Count==0)bounds=r.bounds;else bounds.Encapsulate(r.bounds);renderers.Add(mr);
            }
            if(renderers.Count==0)return false;
            float size=Mathf.Max(bounds.size.x,Mathf.Max(bounds.size.y,bounds.size.z));if(size<.00001f)return false;
            float factor=.7f/size;var pieces=new List<GeneratorPiece>();
            foreach(var r in renderers){var mf=r.GetComponent<MeshFilter>();var s=r.transform.lossyScale*factor;var p=(r.transform.position-bounds.center)*factor;
                if(!FieldFinite(s)||!FieldFinite(p)||!mf||!mf.sharedMesh){why="Invalid captured mesh transform.";return false;}
                pieces.Add(new GeneratorPiece{Mesh=mf.sharedMesh,Position=p,Scale=s,Rotation=r.transform.rotation,Label=r.name});}
            generatorPlan=new GeneratorPlan{Name=source.name,Source=source,Manager=m,Layout=layout,Pieces=pieces.ToArray()};why="";return true;
        }
        static float GeneratorBlend(float phase,int i)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(phase-i));
        static Vector3 GeneratorOffset(int i,int count)
        {
            float a=2*Mathf.PI*i/Mathf.Max(1,count);return new Vector3(Mathf.Cos(a)*.34f,Mathf.Sin(a)*.34f,-.20f-.025f*(i%3));
        }
        Transform GeneratorChild(Transform root,string name,Vector3 position)
        {
            var go=new GameObject(name);go.layer=2;go.transform.SetParent(root,false);go.transform.localPosition=position;return go.transform;
        }
        void GeneratorBuild(GeneratorPlan p,Transform root)
        {
            generatorParts.Clear();
            GenesisWorldText(root,new Vector3(0,1.04f,0),"GENERATOR / "+(p.Name.Length>60?p.Name.Substring(0,60):p.Name),.23f);
            GenesisWorldText(root,new Vector3(0,-1.04f,0),p.Pieces!=null?"Static mesh reconstruction / visual only":"Experimental branch blueprint / not a physical placement plan",.18f);
            GenesisWorldLine(root,.005f,new Vector3(-1.25f,-.94f,0),new Vector3(1.25f,-.94f,0),new Vector3(1.25f,.94f,0),new Vector3(-1.25f,.94f,0),new Vector3(-1.25f,-.94f,0));
            for(int i=0;i<p.Count;i++){
                Vector3 home;Transform node;
                if(p.Pieces!=null){var part=p.Pieces[i];if(!part.Mesh)throw new InvalidOperationException("Captured mesh no longer available.");home=part.Position;node=GeneratorChild(root,"Mesh part "+(i+1),home);var mesh=GeneratorChild(node,"Reconstruction",Vector3.zero);mesh.localRotation=Quaternion.Inverse(root.rotation)*part.Rotation;mesh.localScale=part.Scale;
                    node.localPosition=home=Quaternion.Inverse(root.rotation)*home;
                    mesh.gameObject.AddComponent<MeshFilter>().sharedMesh=part.Mesh;var renderer=mesh.gameObject.AddComponent<MeshRenderer>();var mats=new Material[part.Mesh.subMeshCount];for(int j=0;j<mats.Length;j++)mats[j]=Sensor();renderer.sharedMaterials=mats;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;}
                else{var b=p.Branches[i];int rows=(p.Count+1)/2;home=new Vector3(i/rows==0?-.62f:.62f,.78f-(i%rows)*1.56f/Mathf.Max(1,rows-1),0);node=GeneratorChild(root,"Branch "+(i+1),home);
                    GenesisWorldLine(node,.008f,new Vector3(-.48f,0,0),new Vector3(-.20f,0,0));GenesisWorldLine(node,.008f,new Vector3(.20f,0,0),new Vector3(.48f,0,0));
                    if(b.Kind=="c"){GenesisWorldLine(node,.012f,new Vector3(-.06f,-.065f,0),new Vector3(-.06f,.065f,0));GenesisWorldLine(node,.012f,new Vector3(.06f,-.065f,0),new Vector3(.06f,.065f,0));GenesisWorldLine(node,.008f,new Vector3(-.20f,0,0),new Vector3(-.06f,0,0));GenesisWorldLine(node,.008f,new Vector3(.06f,0,0),new Vector3(.20f,0,0));}
                    else if(b.Kind=="r"){GenesisWorldLine(node,.010f,new Vector3(-.20f,0,0),new Vector3(-.15f,.045f,0),new Vector3(-.10f,-.045f,0),new Vector3(-.05f,.045f,0),new Vector3(0,-.045f,0),new Vector3(.05f,.045f,0),new Vector3(.10f,-.045f,0),new Vector3(.15f,.045f,0),new Vector3(.20f,0,0));}
                    else{GenesisWorldLine(node,.009f,new Vector3(-.20f,-.055f,0),new Vector3(.20f,-.055f,0),new Vector3(.20f,.055f,0),new Vector3(-.20f,.055f,0),new Vector3(-.20f,-.055f,0));GenesisWorldText(node,new Vector3(0,0,-.008f),b.Kind.ToUpperInvariant(),.16f);}
                    GenesisWorldText(node,new Vector3(-.50f,.06f,0),"N"+b.A,.13f);GenesisWorldText(node,new Vector3(.50f,.06f,0),"N"+b.B,.13f);GenesisWorldText(node,new Vector3(0,-.10f,0),(i+1)+": "+b.Kind.ToUpperInvariant()+" "+b.Value,.13f);}
                generatorParts.Add(new GeneratorVisual{Node=node,Home=home,Offset=GeneratorOffset(i,p.Count)});
            }
        }
        void GeneratorPose()
        {
            for(int i=0;i<generatorParts.Count;i++){var v=generatorParts[i];if(v.Node)v.Node.localPosition=v.Home+v.Offset*(1-GeneratorBlend(generatorPhase,i));}
        }
        bool GeneratorSafe(GeneratorPlan p,LevelGamePlayManager m,Transform l,bool hadLayout)=>GenesisPresentationSafe(m,l,hadLayout)&&MotionBodySafe&&!(flight&&flight.IsFlying)&&!ForgeWatching&&!WarpActive&&!FieldBusy&&!FusionBusy&&!OverlordActive&&GeneratorScope(p);
        IEnumerator GeneratorRoutine(GeneratorPlan p)
        {
            yield return null;var manager=executive.ActiveLevelManager;var loader=manager?manager.LayoutLoader:null;Transform layout=loader&&loader.ActiveLayout?loader.ActiveLayout.transform:null;bool hadLayout=layout;
            string outcome="GENERATOR stopped: context, safety or session timeout.";
            try{
                if(!GeneratorSafe(p,manager,layout,hadLayout))yield break;
                visual=new GameObject("GENERATOR isolated reconstruction");visual.layer=2;var root=visual.transform;Vector3 anchor=transform.position+Vector3.up*1.25f;root.position=anchor;
                var cam=Camera.main;if(cam){Vector3 dir=anchor-cam.transform.position;dir.y=0;if(dir.sqrMagnitude>.001f)root.rotation=Quaternion.LookRotation(dir);}
                GeneratorBuild(p,root);GeneratorPose();float deadline=Time.unscaledTime+GeneratorSession;
                while(Time.unscaledTime<deadline&&GeneratorSafe(p,manager,layout,hadLayout)){
                    if(!generatorPaused)generatorPhase=Mathf.MoveTowards(generatorPhase,generatorGoal,Time.unscaledDeltaTime*2.0f);
                    GeneratorPose();progress=generatorPhase/p.Count;stage=generatorPaused?"GENERATOR PAUSED":Mathf.Abs(generatorPhase-generatorGoal)>.001f?"GENERATOR MOVING":generatorGoal==p.Count?"GENERATOR ASSEMBLED":generatorGoal==0?"GENERATOR EXPLODED":"GENERATOR STEP READY";
                    if(generatorGoal==p.Count&&Mathf.Abs(generatorPhase-p.Count)<.001f)generatorLast="All "+p.Count+" visual pieces reached their assembled poses; no native construction occurred.";
                    yield return null;
                }
            }finally{ClearVisual();generatorParts.Clear();effect=null;activeMode="";activeTarget=null;stage="STOPPED";progress=0;generatorLast=outcome+" Previous: "+generatorLast;}
        }
        void GeneratorStop(string why)
        {
            generatorNativeReview=null;
            if(!GeneratorActive)return;var running=effect;StopCoroutine(running);effect=null;ClearVisual();generatorParts.Clear();activeMode="";activeTarget=null;progress=0;stage="CANCELLED";generatorLast=why;generatorPaused=false;
        }
        void GeneratorReset(){GeneratorStop("GENERATOR context reset.");generatorPlan=null;generatorLast="No GENERATOR operation.";generatorNativeReview=null;generatorNativeRun=null;generatorNativeLast="No native GENERATOR operation in this context.";}
        string GeneratorReport()=>generatorPlan==null?generatorLast:$"{generatorPlan.Name}: {generatorPlan.Count} {(generatorPlan.Pieces!=null?"captured static meshes":"validated experimental branches")}. "+(GeneratorActive?$"Phase {generatorPhase:F2}/{generatorPlan.Count}, goal {generatorGoal}, {stage}. ":"")+generatorLast+(generatorPlan.Command==null?"":"\nModel: "+generatorPlan.Command);
        string GeneratorExecute(string c)
        {
            if(GeneratorNativeCommand(c))return GeneratorNativeExecute(c);
            string block=GeneratorBlocker(c);if(block.Length>0)return block;
            if(c is "generator" or "generator plan")return "Capture selected mesh, import TRANS, import MATRIX or demo; manifest starts exploded, auto assembles, next/back step, assemble/disassemble, pause/resume, status/report, cancel/clear. All these commands are holographic only. For an approved native workstation blueprint use generator native plan, approve, status or cancel.";
            if(c is "generator status" or "generator report")return GeneratorReport();
            if(c=="generator self test")return GeneratorSelfTest();
            if(c=="generator cancel"){if(!GeneratorActive)return "No GENERATOR-owned projection.";GeneratorStop("GENERATOR projection cancelled.");return generatorLast;}
            if(c=="generator clear"){generatorPlan=null;generatorLast="GENERATOR memory cleared.";return generatorLast;}
            if(c=="generator capture"){if(!GeneratorCapture(out var why))return why;generatorLast="Static mesh snapshot captured.";return GeneratorReport();}
            if(c is "generator import" or "generator matrix" or "generator demo"){
                string cmd=c=="generator import"?transLast.Command:c=="generator matrix"?matrixWorlds[matrixSelected].Model.Command:"trans dc 5 2 r,1,2,1000 r,2,0,1000";
                if(!GeneratorImport(cmd,c=="generator demo"?"Divider demonstration":c=="generator matrix"?"MATRIX world "+(matrixSelected+1):"TRANSCENDENCE blueprint",out var why))return why;generatorLast="Validated isolated blueprint captured.";return GeneratorReport();}
            if(!GeneratorActive){if(!LineMaterial())return "No compatible hologram material.";StopPending();ClearVisual();generatorPaused=false;generatorGoal=c=="generator auto"?generatorPlan.Count:0;generatorPhase=0;activeMode="generator projection";stage="GENERATOR PREPARE";generatorLast="Projection requested.";effect=StartCoroutine(GeneratorRoutine(generatorPlan));return generatorLast;}
            if(c=="generator pause")generatorPaused=true;
            else if(c=="generator resume")generatorPaused=false;
            else{generatorPaused=false;int n=generatorPlan.Count;if(c=="generator next")generatorGoal=Math.Min(n,generatorGoal+1);else if(c=="generator back")generatorGoal=Math.Max(0,generatorGoal-1);else if(c=="generator disassemble")generatorGoal=0;else generatorGoal=n;generatorLast="Visual goal updated to "+generatorGoal+"/"+n+".";}
            return GeneratorReport();
        }
        static string GeneratorSelfTest()
        {
            int pass=0,total=0;void T(bool b){total++;if(b)pass++;}
            const string dc="trans dc 5 2 r,1,2,1000 r,2,0,1000";
            T(GeneratorParseBranches(dc,out var b)&&b.Length==2&&b[0].A==1&&b[1].B==0);
            T(GeneratorParseBranches("trans ac 1 10 1000 2 r,1,2,100 c,2,0,1",out _));
            T(GeneratorParseBranches("trans dc 5 2 r,1,2,100 d,2,0,.7,1",out _));
            T(!GeneratorParseBranches("trans dc 5 2 r,1,9,100",out _));T(!GeneratorParseBranches("trans dc 5 2 r,1,1,100",out _));T(!GeneratorParseBranches("trans dc 5 2 x,1,2,100",out _));T(!GeneratorParseBranches("trans dc 5 2 r,1,2,NaN",out _));T(!GeneratorParseBranches("trans dc 5 2 d,1,2,.7",out _));
            T(Mathf.Approximately(GeneratorBlend(0,0),0));T(Mathf.Approximately(GeneratorBlend(1,0),1));T(Mathf.Approximately(GeneratorBlend(1.5f,1),.5f));T(Mathf.Approximately(GeneratorBlend(1,2),0));
            return $"GENERATOR self-test {pass}/{total} {(pass==total?"PASS":"FAIL")} (format and interpolation only).";
        }
        internal static bool GeneratorAsk(SparkProExecutive source,string q,out string response)
        {
            response=null;if(!source||string.IsNullOrEmpty(q))return false;
            if(q.StartsWith("spark ",StringComparison.Ordinal))q=q.Substring(6);
            if(q=="ability generator"||q.StartsWith("ability generator ",StringComparison.Ordinal)){response=Ensure(source).GeneratorExecute(q.Substring(8));return true;}
            var d=source.GetComponent<SparkSuperAbilityDirector>();if(!d||!d.GeneratorActive)return false;
            if(q is "stop" or "emergency stop" or "return to idle"){d.GeneratorStop("GENERATOR interrupted by native stop request.");return false;}
            if(q=="ability cancel"){d.GeneratorStop("GENERATOR cancelled.");response=d.generatorLast;return true;}
            if(q=="ability status"){response=d.GeneratorReport();return true;}
            if(q is "stop speaking" or "mute microphone")return false;
            response="GENERATOR projection active; cancel before starting another operation.";return true;
        }
    }
}
