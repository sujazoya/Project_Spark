using System.Collections.Generic;
using UnityEngine;
using ProjectSpark.Gameplay;
using ProjectSpark.Circuit;
using ProjectSpark.Electrical;
using ProjectSpark.Measurement;
using ProjectSpark.Scan;
using ProjectSpark.AI;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.UI.VisualTeaching;
using AAAUI.VFX;
namespace ProjectSpark.UniversalVFX.Native
{
    // Intentionally outside the core asmdef: native Spark scripts are in Assembly-CSharp.
    [DisallowMultipleComponent]
    public sealed class SparkVFXNativeIntegration : MonoBehaviour
    {
        public SparkVFXService service;
        public SparkCircuitSystem circuit;
        public SparkElectricalSolver solver;
        public SparkSelectionController selection;
        public SparkScanSystem scanner;
        public SparkMeasurementSystem measurement;
        public LevelGamePlayManager levels;
        public SparkLevelLayoutLoader layouts;
        public SparkVisualTeachingManager teaching;
        public SparkAIUnifiedAssistant assistant;
        public SparkCharacterAnimationController character;
        public SignalWireBuilder wireBuilder;
        public SparkVFXVoiceBars voiceBars;
        public bool automaticMode; public SparkVFXAutoHUD autoHUD; public Material inspectionMaterial;
        SparkVFXMeshInspection scanOverlay; float scanUntil;
        [Tooltip("Explicit world anchor for level feedback; no effect without an anchor.")]
        public Transform missionAnchor, measurementAnchor, teachingAnchor, aiAnchor;
        public bool selectionFeedback=true, connectionFeedback=true, scanFeedback=true;
        public bool measurementFeedback=false, missionFeedback=true, teachingFeedback=false, aiFeedback=false, burnFeedback=false;
        public bool terminalHoverFeedback=false, solverFailureFeedback=false;
        readonly List<SparkVFXHandle> owned=new List<SparkVFXHandle>(64);
        readonly List<SparkResistorBurn> burns=new List<SparkResistorBurn>();
        readonly List<SparkMultimeter> meters=new List<SparkMultimeter>();
        SparkVFXHandle speech, hover;
        SparkLevelLayout boundLayout;
        bool subscribed, talking;
        float nextVoice, nextMeasurement;
        SparkCircuitSystem c; SparkElectricalSolver e; SparkSelectionController s; SparkScanSystem sc;
        SparkMeasurementSystem m; LevelGamePlayManager l; SparkLevelLayoutLoader ll;
        SparkVisualTeachingManager t; SparkAIUnifiedAssistant a; SignalWireBuilder w;
        public int ReceivedEvents {get;private set;}
        public int BoundSourceCount {get;private set;}
        public void Rebind(){Unbind();if(isActiveAndEnabled)Bind();}
        void OnEnable()=>Bind();
        void OnDisable()=>Unbind();
        void Bind(){if(subscribed)return;subscribed=true; c=circuit;e=solver;s=selection;sc=scanner;m=measurement;l=levels;ll=layouts;t=teaching;a=assistant;w=wireBuilder;
            BoundSourceCount=0;
            if(c){c.ConnectionCreated+=Connected;c.ConnectionRemoved+=Disconnected;c.ConnectionRejected+=Rejected;BoundSourceCount++;}
            if(e){e.SolveFailed+=SolveFailed;BoundSourceCount++;}
            if(s){s.SelectionChanged+=Selected;BoundSourceCount++;}
            if(sc){sc.ScanCompleted+=Scanned;BoundSourceCount++;}
            if(m){m.ReadingProduced+=Measured;BoundSourceCount++;}
            if(l){l.LevelStarted+=Started;l.LevelCompleted+=Completed;l.LevelFailed+=Failed;l.LevelReset+=ResetLevel;BoundSourceCount++;}
            if(ll){ll.LayoutLoaded+=LayoutLoaded;ll.LayoutUnloaded+=LayoutUnloaded;BoundSourceCount++;if(ll.ActiveLayout)LayoutLoaded(ll.ActiveLayout);}
            if(t){t.StepChanged+=Step;BoundSourceCount++;}
            if(a){a.AnswerReady+=Answer;BoundSourceCount++;}
            if(w){w.HoverTerminalChanged+=Hover;BoundSourceCount++;}
        }
        void Unbind(){if(c){c.ConnectionCreated-=Connected;c.ConnectionRemoved-=Disconnected;c.ConnectionRejected-=Rejected;}
            if(e)e.SolveFailed-=SolveFailed;if(s)s.SelectionChanged-=Selected;if(sc)sc.ScanCompleted-=Scanned;if(m)m.ReadingProduced-=Measured;
            if(l){l.LevelStarted-=Started;l.LevelCompleted-=Completed;l.LevelFailed-=Failed;l.LevelReset-=ResetLevel;}
            if(ll){ll.LayoutLoaded-=LayoutLoaded;ll.LayoutUnloaded-=LayoutUnloaded;}if(t)t.StepChanged-=Step;if(a)a.AnswerReady-=Answer;if(w)w.HoverTerminalChanged-=Hover;
            UnbindLayout();ClearOwned();if(voiceBars)voiceBars.SetAmplitude(0);if(autoHUD)autoHUD.SetVoice(0,false);subscribed=false;BoundSourceCount=0;
        }
        void ClearOwned(){ClearScan();foreach(var h in owned)h.Stop();owned.Clear();speech.Stop();hover.Stop();talking=false;}
        SparkVFXHandle Emit(string id,Transform anchor,bool attach=false,float intensity=1){if(!isActiveAndEnabled||!service||!anchor||!anchor.gameObject.activeInHierarchy)return default;
            for(int i=owned.Count-1;i>=0;i--)if(!owned[i].IsAlive)owned.RemoveAt(i);
            var h=service.Play(id,anchor.position,attach?anchor:null,intensity);if(h.IsAlive)owned.Add(h);return h;
        }
        void Connected(SparkCircuitConnection v){ReceivedEvents++;if(connectionFeedback&&v.IsValid){if(v.A)Emit(automaticMode?"natural.contact":"wire.connect",v.A.transform,true);if(v.B)Emit(automaticMode?"natural.contact":"wire.connect",v.B.transform,true);}}
        void Disconnected(SparkCircuitConnection v){ReceivedEvents++;if(connectionFeedback){if(v.A)Emit(automaticMode?"natural.release":"wire.disconnect",v.A.transform,true);if(v.B)Emit(automaticMode?"natural.release":"wire.disconnect",v.B.transform,true);}}
        void Rejected(SparkTerminal x,SparkTerminal y,string reason){ReceivedEvents++;if(connectionFeedback){var target=y?y:x;if(target)Emit(automaticMode?"natural.invalid":"wire.invalid",target.transform,true);}}
        void Selected(SparkSelectable previous,SparkSelectable current){ReceivedEvents++;if(!selectionFeedback)return;if(automaticMode){if(current)Emit("natural.selection",current.ObjectTransform,true);return;}if(previous)Emit("interaction.deselect",previous.transform);if(current)Emit("interaction.select",current.transform);}
        void ClearScan(){if(scanOverlay){scanOverlay.Hide();Destroy(scanOverlay.gameObject);}scanOverlay=null;}
        void ScanMesh(SparkElectronicObject target,bool fault){ClearScan();if(!inspectionMaterial)return;var list=new List<Renderer>();int budget=Application.isMobilePlatform?8:24;foreach(var r in target.GetComponentsInChildren<MeshRenderer>(false)){if(!r||!r.enabled||!r.GetComponent<MeshFilter>()||r.name=="Spark inspection overlay")continue;var mesh=r.GetComponent<MeshFilter>().sharedMesh;if(!mesh||mesh.vertexCount>120000||mesh.subMeshCount>12)continue;list.Add(r);if(list.Count>=budget)break;}if(list.Count==0)return;var root=new GameObject("Spark automatic scan sweep");root.transform.SetParent(transform,false);scanOverlay=root.AddComponent<SparkVFXMeshInspection>();scanOverlay.sources=list.ToArray();scanOverlay.material=inspectionMaterial;scanOverlay.tint=fault?new Color(1,.31f,.12f):new Color(.30f,.77f,.92f);scanOverlay.opacity=.37f;scanOverlay.strength=1.3f;scanOverlay.Scan(.9f);scanUntil=Time.time+1.05f;}
        void Scanned(SparkElectronicObject target,SparkScanReport report){ReceivedEvents++;if(!scanFeedback||!target||report==null)return;bool fault=false;foreach(var f in report.Findings)if(f.Severity==SparkScanSeverity.Critical){fault=true;break;}if(automaticMode)ScanMesh(target,fault);Emit(automaticMode?(fault?"natural.fault":"natural.scan"):(fault?"interaction.incorrect":"interaction.scan"),target.transform,true);}
        void Measured(SparkMeasurementReading reading){ReceivedEvents++;if(!measurementFeedback||!reading.Valid||!Finite(reading.Value))return;if(automaticMode){if(Time.unscaledTime<nextMeasurement)return;nextMeasurement=Time.unscaledTime+1.2f;if(autoHUD)autoHUD.Notify(reading.Type+"  "+reading.Value.ToString("G4")+" "+reading.Unit,new Color(.43f,.82f,.9f),1.1f);}else MeasurementPulse(measurementAnchor);}
        void MeasurementPulse(Transform anchor){if(Time.unscaledTime<nextMeasurement)return;nextMeasurement=Time.unscaledTime+.4f;Emit("interaction.measure",anchor);}
        void SolveFailed(){ReceivedEvents++;if(solverFailureFeedback){if(automaticMode){if(autoHUD)autoHUD.Notify("Electrical result unavailable",new Color(1,.59f,.2f));}else Emit("electrical.solve_failed",missionAnchor);}}
        void Started(SparkLevelDefinition value){ReceivedEvents++;if(missionFeedback){if(automaticMode){if(autoHUD)autoHUD.Notify("Level ready",new Color(.35f,.8f,.95f));}else Emit("interaction.level_transition",missionAnchor);}}
        void Completed(SparkLevelDefinition value){ReceivedEvents++;if(missionFeedback){if(automaticMode){if(autoHUD)autoHUD.Notify("Mission complete",new Color(.35f,.9f,.55f),2.5f);}else Emit("interaction.mission_success",missionAnchor);}}
        void Failed(SparkLevelDefinition value,string reason){ReceivedEvents++;if(missionFeedback){if(automaticMode){if(autoHUD)autoHUD.Notify("Mission unsuccessful",new Color(1,.35f,.23f),2.5f);}else Emit("interaction.mission_failure",missionAnchor);}}
        void ResetLevel(SparkLevelDefinition value){ReceivedEvents++;ClearOwned();}
        void Step(int index,int count){ReceivedEvents++;if(teachingFeedback&&index>0&&index<=count){if(automaticMode){if(autoHUD)autoHUD.Notify("Teaching step "+index+" / "+count,new Color(.55f,.65f,1));}else Emit("interaction.tutorial",teachingAnchor);}}
        void Answer(string question,string answer){ReceivedEvents++;if(aiFeedback&&!string.IsNullOrWhiteSpace(answer)){if(automaticMode){if(autoHUD)autoHUD.Notify("Spark response ready",new Color(.62f,.5f,.95f));}else Emit("interaction.tutorial",aiAnchor);}}
        void Hover(SparkTerminal terminal){ReceivedEvents++;hover.Stop();if(terminalHoverFeedback&&terminal)hover=Emit("wire.hover",terminal.transform,true);}
        void LayoutLoaded(SparkLevelLayout layout){UnbindLayout();ClearOwned();boundLayout=layout;if(!layout||automaticMode)return;
            foreach(var b in layout.GetComponentsInChildren<SparkResistorBurn>(true)){if(!b)continue;burns.Add(b);b.Failed+=BurnFailed;}
            foreach(var meter in layout.GetComponentsInChildren<SparkMultimeter>(true)){if(!meter)continue;meters.Add(meter);meter.ReadingChanged+=MeterReading;}
        }
        void LayoutUnloaded(){UnbindLayout();ClearOwned();}
        void UnbindLayout(){foreach(var b in burns)if(b)b.Failed-=BurnFailed;burns.Clear();foreach(var mtr in meters)if(mtr)mtr.ReadingChanged-=MeterReading;meters.Clear();boundLayout=null;}
        void BurnFailed(SparkResistorBurn b){ReceivedEvents++;if(burnFeedback&&b&&b.IsFailed)Emit("electrical.component_breakdown",b.transform);}
        void MeterReading(SparkMultimeterReading value){ReceivedEvents++;if(measurementFeedback&&value.Valid&&value.Stable&&!value.OverRange&&Finite(value.Value))MeasurementPulse(measurementAnchor);}
        static bool Finite(float x)=>!float.IsNaN(x)&&!float.IsInfinity(x);
        void LateUpdate(){if(scanOverlay&&Time.time>=scanUntil)ClearScan();if(Time.unscaledTime<nextVoice)return;nextVoice=Time.unscaledTime+.05f;bool speaking=character&&character.isActiveAndEnabled&&character.IsTalking();float amplitude=speaking?character.GetVoiceAmplitude():0;
            if(automaticMode){if(autoHUD)autoHUD.SetVoice(amplitude,aiFeedback&&speaking);return;}if(voiceBars)voiceBars.SetAmplitude(Finite(amplitude)?amplitude:0);if(!aiFeedback||!speaking){speech.Stop();talking=false;return;}if(!talking||!speech.IsAlive)speech=Emit("ai.speaking",aiAnchor,true);if(speech.IsAlive)speech.SetIntensity(Mathf.Lerp(.2f,1.5f,Finite(amplitude)?Mathf.Clamp01(amplitude):0));talking=true;
        }
    }
}
