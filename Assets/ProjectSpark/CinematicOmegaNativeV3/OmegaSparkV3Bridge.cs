#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ProjectSpark.Circuit;
using UnityEngine;
using UnityEditor;
using ProjectSpark.Gameplay;
using ProjectSpark.AI;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.UI.VisualTeaching;
using ProjectSpark.AutoDrawFactory;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.FinalCharacter;
using ProjectSpark.Measurement;
using AAAUI.VFX;
using TMPro;

namespace ProjectSpark.CinematicOmega
{
    public sealed class OmegaSparkV3Bridge : OmegaNativeBridge
    {
        // Approved construction runs through Engineering Control. Imported replays and teaching retain their native paths.
        readonly Dictionary<string,int> indices=new Dictionary<string,int>(StringComparer.Ordinal);
        readonly Dictionary<string,string> questions=new Dictionary<string,string>(StringComparer.Ordinal);
        SparkEngineeringControlHub engineering;
        SparkFinalRig actor;
        SparkMultimeter meter;
        TMP_Text meterValue, meterUnit;
        SparkMultimeterProbe[] probes;
        SparkPowerSupply[] supplies;
        SparkSwitch[] switches;
        bool[] powered;
        bool[] switchPowered;
        bool speaking, stableMeasurement, observing;
        int heldProbes, touchingProbes;
        float meterShotUntil;
        Transform wireFocus;
        Transform shotFocus;
        Transform[] shotDetails;
        OmegaAngle shotAngle;
        SparkNativeWireDirector nativeDirector;
        SparkNativeWireCinematic nativeArm;
        bool engineeringJob, engineeringStarted, modeLease, cancelling;
        int announcedSteps, observedObjectives;
        LevelGamePlayManager manager; SignalWireBuilder wire; SparkAIQuestionController ai; SparkAIVoiceController voice;
        SparkAIUnifiedAssistant assistant; SparkVisualTeachingManager teaching; SparkWorldAnnotationRenderer world;
        bool visualJob, visualStarted; int initialObjectives; Transform subject; SparkAILearningPathAssessment[] assessments;
        OmegaWireRecipe recipe; SparkLevelLayout layout; SparkLevelDefinition level; SparkTerminal ownedStart;
        string answer, prompt; bool isolated, active, questionJob, completionEvent, ownVoice, ready, questionSent, voiceObserved;
        int step, expectedConnections; float nextAction, began, finishedAt=-1;
        OmegaState state; string result="";
        public bool EnableDirectedAngles=false;
        public int FirstLevel=1, LastLevel=1;
        static string ApprovedPath(string id) => OmegaV3PlanLibrary.PathFor(id);
        public bool EnableQuestions=true, IncludeShowcases;
        bool showcase, measurement, recoveryRequired;
        SparkFinalProbeHandling handling;
        Task probeAction;
        string verifiedReading;
        readonly Dictionary<string,int> demonstrations = new(StringComparer.Ordinal);
        public override void RecordingStarted() { nextAction = Time.realtimeSinceStartup + 1f; recording=true; }
        bool recording,awaitingBaseline;
        int baselineFrame;
        SparkTelescopicArms measuredArms;
        SparkProExecutive narrator;
        SparkTerminal positiveContact,negativeContact;
        SparkMultimeterProbe redProbe,blackProbe;
        readonly List<SparkCircuitConnection> originalLinks=new(), liveLinks=new();

        bool MeasurementTopologyIntact()
        {
            manager.CircuitSystem.CopyConnections(liveLinks);
            int preserved=0;
            bool redAdded=false,blackAdded=false;
            foreach(var link in liveLinks)
            {
                if(originalLinks.Contains(link)){preserved++;continue;}
                if(!handling || link.Kind!=SparkConnectionKind.Probe)return false;
                if(!redAdded && redProbe && redProbe.IsHeldForMeasurement && redProbe.ConnectedTerminal==positiveContact &&
                    link.Connects(redProbe.ProbeTerminal,positiveContact))redAdded=true;
                else if(!blackAdded && blackProbe && blackProbe.IsHeldForMeasurement && blackProbe.ConnectedTerminal==negativeContact &&
                    link.Connects(blackProbe.ProbeTerminal,negativeContact))blackAdded=true;
                else return false;
            }
            return preserved==originalLinks.Count;
        }
        public override Camera DirectorCamera=>Camera.main;
        public Transform DirectorSubjectOverride;
        public override Transform DirectorTarget=>DirectorSubjectOverride?DirectorSubjectOverride:subject;
        public override Transform SubjectFor(OmegaAngle mode)
        {
            if(DirectorSubjectOverride)return DirectorSubjectOverride;
            if (actor && mode==OmegaAngle.Macro && actor.face && actor.face.display) return actor.face.display.transform;
            if(actor && mode is OmegaAngle.Hero or OmegaAngle.Left45 or OmegaAngle.Right45 or OmegaAngle.Orbit)
                return actor.visualRoot?actor.visualRoot:actor.transform;
            return layout?layout.transform:DirectorTarget;
        }
        public override bool TryGetFocus(out OmegaAngle mode,out Transform focus,out Transform[] details)
        {
            mode=shotAngle;focus=shotFocus;details=shotDetails;
            shotFocus=null;shotDetails=null;
            return focus;
        }
        void Focus(OmegaAngle mode,Transform target,params Transform[] details)
        { shotAngle=mode;shotFocus=target;shotDetails=details; }
        public override bool CanOverrideCamera=>EnableDirectedAngles&&DirectorCamera&&DirectorTarget;
        public override bool IsCaptureReady=>ready;

        public override bool BeginLiveObservation()
        {
            if (active || observing || !OmegaNativeSafety.IsIsolated(out _)) return false;
            manager=Array.Find(UnityEngine.Object.FindObjectsByType<LevelGamePlayManager>(FindObjectsSortMode.None),
                candidate=>candidate.isActiveAndEnabled);
            if (!OmegaNativeSafety.Ready(manager)) return false;
            layout=manager.LayoutLoader.ActiveLayout;
            level=manager.ActiveLevel;
            wire=Array.Find(UnityEngine.Object.FindObjectsByType<SignalWireBuilder>(FindObjectsSortMode.None),
                candidate=>candidate.isActiveAndEnabled && candidate.Circuit==manager.CircuitSystem);
            if(!wire || !layout) return false;
            observing=true;
            BindVisibleActions();
            manager.LevelCompleted+=OnCompleted;
            wire.TerminalWireConnected+=OnWire;
            wire.HoverTerminalChanged+=OnWireApproach;
            return true;
        }

        public override void ObserveLiveGameplay()
        {
            if(observing && manager && wire && layout && manager.ActiveLevel==level &&
                manager.LayoutLoader.ActiveLayout==layout) TrackVisibleActions();
        }

        public override void EndLiveObservation()
        {
            if (!observing) return;
            observing=false;
            if(manager)manager.LevelCompleted-=OnCompleted;
            if(wire)
            {
                wire.TerminalWireConnected-=OnWire;
                wire.HoverTerminalChanged-=OnWireApproach;
            }
            if(meter)meter.ReadingChanged-=OnReading;
            meter=null;
        }
        OmegaWireRecipe ReadRecipe(string id)
        {
            var path=ApprovedPath(id);if(!File.Exists(path))return null;
            try{var r=OmegaIO.ReadJson<OmegaWireRecipe>(path);return r!=null&&r.levelId==id?r:null;}catch(Exception e){Debug.LogWarning("OMEGA V3 invalid plan: "+id+": "+e.Message);return null;}
        }
        bool FindReviewed(SparkLevelDefinition definition, SparkNativeWiringPlan[] plans,
            SparkAutoDrawPlan[] factory, out SparkNativeWiringPlan execution, out string reason)
        {
            execution = null;
            reason = "No current reviewed Engineering Control plan.";
            var source = manager.LayoutLoader.GetAuthoredPrefab(definition);
            if (!source) { reason = "Authored layout is unavailable."; return false; }
            foreach (var plan in plans)
            {
                if (!plan || !plan.IsApproved || plan.LevelNumber != definition.LevelNumber || plan.LayoutName != source.name) continue;
                if (execution) { execution = null; reason = "Multiple approved wiring plans match."; return false; }
                if (!plan.MatchesReviewedLayout(definition, source, out reason) || !plan.ValidateStoredAuthoredRevision(out reason))
                    return false;
                execution = plan;
            }
            if (execution) return true;
            foreach (var plan in factory)
            {
                if (!plan || !plan.HasRecordedReview || plan.LevelNumber != definition.LevelNumber || plan.LayoutName != source.name) continue;
                if (execution) { execution = null; reason = "Multiple Factory reviews match."; return false; }
                if (!plan.TryGetExecution(definition, source, out execution, out reason)) return false;
            }
            return execution;
        }
        static string ReviewedFingerprint(string revision, SparkNativeWiringPlan plan) =>
            OmegaIO.Hash(revision + "|" + AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(plan)) + "|engineering");
        public override OmegaItem[] Discover()
        {
            manager=OmegaNativeSafety.Unique<LevelGamePlayManager>();indices.Clear();questions.Clear();demonstrations.Clear();
            var items=new List<OmegaItem>();
            var nativePlans=Resources.LoadAll<SparkNativeWiringPlan>("SparkNativeWirePlans");
            var factory=Resources.LoadAll<SparkAutoDrawPlan>("SparkAutoDrawFactory");
            foreach(int i in manager.GetCampaignLevelIndices())
            {
                var l=manager.GetLevel(i);if(!l||string.IsNullOrWhiteSpace(l.LevelId))continue;
                if(indices.ContainsKey(l.LevelId))throw new InvalidOperationException("Duplicate level ID: "+l.LevelId);
                if(l.LevelNumber<FirstLevel||l.LevelNumber>LastLevel)continue;
                indices.Add(l.LevelId,i);var rev=OmegaNativeSafety.Revision(manager,l);var r=ReadRecipe(l.LevelId);
                bool reviewed=FindReviewed(l,nativePlans,factory,out var execution,out string reviewReason);
                bool valid=!string.IsNullOrEmpty(rev)&&r!=null&&r.levelRevision==rev&&r.steps!=null&&r.steps.Length>0&&r.steps.Length<=1000;
                var fingerprint=reviewed?ReviewedFingerprint(rev,execution):OmegaIO.Hash(rev+"|"+(r==null?"none":JsonUtility.ToJson(r))+"|native-v3");
                string blocked=l.LevelNumber==20?"Level 20 is protected from automated production.":
                    !reviewed&&!valid?reviewReason:null;
                items.Add(new OmegaItem{id=l.LevelId,title=l.DisplayName,kind="level",levelNumber=l.LevelNumber,
                    revision=fingerprint,blockedReason=blocked,replayable=blocked==null&&EnableDirectedAngles});
            }
            if (IncludeShowcases)
            {
                foreach (var pair in indices)
                {
                    var definition=manager.GetLevel(pair.Value);
                    if (definition.LevelNumber==20) continue;
                    string why=!manager.CanStartLevel(pair.Value)?"Unavailable in isolated progression.":null;
                    void Add(string kind,string title)
                    {
                        string id=pair.Key+"_"+kind;
                        demonstrations.Add(id,pair.Value);
                        items.Add(new OmegaItem{id=id,title=title,kind=kind,levelNumber=definition.LevelNumber,
                            revision=OmegaIO.Hash(OmegaNativeSafety.Revision(manager,definition)+"|"+kind+"|native-v3"),
                            blockedReason=why,replayable=EnableDirectedAngles});
                    }
                    Add("showcase","Live character and workshop");
                    if (definition.LevelNumber==21) Add("measurement","Physical battery measurement");
                }
            }
            // Only native teaching routes with an observable result are eligible for automatic recording.
            var teachingLevel=manager.ActiveLevel;
            if (!teachingLevel || !indices.ContainsKey(teachingLevel.LevelId) || teachingLevel.LevelNumber==20)
            {
                teachingLevel=null;
                foreach (int i in indices.Values)
                    if (manager.CanStartLevel(i) && manager.GetLevel(i).LevelNumber!=20) { teachingLevel=manager.GetLevel(i);break; }
            }
            if(EnableQuestions&&teachingLevel)
            {
                string id=teachingLevel.LevelId;
                string[] prompts={"What is electric current?","Explain the current circuit.","Explain Ohm's law.","draw this level in 2D","show this objective in 3D"};
                for(int i=0;i<prompts.Length;i++) { string key=id+"_question_"+(i+1);questions.Add(key,prompts[i]);items.Add(new OmegaItem{id=key,title=prompts[i],kind="ai",levelNumber=teachingLevel.LevelNumber,revision=OmegaIO.Hash(OmegaNativeSafety.Revision(manager,teachingLevel)+"|"+prompts[i]+"|native-v3"),replayable=EnableDirectedAngles && i<3}); }
            }
            return items.ToArray();
        }
        public bool RecoveryIdle()
        {
            return OmegaNativeSafety.IsIsolated(out _) && !SignalWireBuilder.AnyWireDrawing &&
                OmegaNativeSafety.Unique<SparkTelescopicArms>().AreOriginalArmsResting &&
                !OmegaNativeSafety.Unique<SparkEngineeringControlHub>().IsExecuting &&
                !UnityEngine.Object.FindObjectsByType<SparkMultimeterProbe>(FindObjectsSortMode.None)
                    .Any(x=>x.ConnectedTerminal||x.IsHeldForMeasurement);
        }
        public override bool BeginIsolatedSession(out string reason)
        {
            if(!OmegaNativeSafety.IsIsolated(out reason))return false;
            if(OmegaNativeSafety.IndependentWorkActive()){reason="Independent assessment active; no automation allowed.";return false;}
            try {manager=OmegaNativeSafety.Unique<LevelGamePlayManager>();wire=OmegaNativeSafety.Unique<SignalWireBuilder>();}
            catch(Exception e){reason=e.Message;return false;}
            if(!OmegaNativeSafety.Ready(manager)||wire.Circuit!=manager.CircuitSystem||SignalWireBuilder.AnyWireDrawing||!OmegaNativeSafety.AutoAdvanceOff(manager)) {reason="Manager/wire binding unavailable, wire active, or automatic level advancement enabled.";return false;}
            isolated=true;return true;
        }
        public override bool StartNativeJob(OmegaItem item,bool replay,out string reason)
        {
            reason="";if(!isolated||active){reason="No isolated scope or previous job still active.";return false;}if(!OmegaNativeSafety.IsIsolated(out reason))return false;
            foreach(var director in UnityEngine.Object.FindObjectsByType<SparkSuperAbilityDirector>(FindObjectsSortMode.None))
                if(director.isActiveAndEnabled && (director.TitanCanCancel||director.OmegaVisualActive))
                {reason="An OMEGA ability owns the workspace: "+director.TitanStage;return false;}
            if(!manager||!wire||wire.Circuit!=manager.CircuitSystem||SignalWireBuilder.AnyWireDrawing) {reason="Native wire system not idle or binding changed.";return false;}
            recording=false;showcase=item.kind=="showcase";measurement=item.kind=="measurement";
            questionJob=item.kind=="ai";visualJob=false;visualStarted=false;int index;
            engineeringJob=false;engineeringStarted=false;cancelling=false;announcedSteps=0;observedObjectives=-1;
            if(OmegaNativeSafety.IndependentWorkActive()){reason="Independent assessment active.";return false;}
            if(questionJob)
            {
                if(!questions.TryGetValue(item.id,out prompt)){reason="Question not discovered.";return false;}
                string id=item.id.Substring(0,item.id.LastIndexOf("_question_",StringComparison.Ordinal));
                if(!indices.TryGetValue(id,out index)){reason="Question level not available.";return false;}
                visualJob=prompt.StartsWith("draw ",StringComparison.Ordinal)||prompt.StartsWith("show ",StringComparison.Ordinal);
                try{
                    if(visualJob){assistant=OmegaNativeSafety.Unique<SparkAIUnifiedAssistant>();teaching=OmegaNativeSafety.Unique<SparkVisualTeachingManager>();if(prompt.Contains("3D"))world=OmegaNativeSafety.Unique<SparkWorldAnnotationRenderer>();if(teaching.PanelOpen){reason="Existing teaching session is open; close it first.";return false;}}
                    else {ai=OmegaNativeSafety.Unique<SparkAIQuestionController>();voice=OmegaNativeSafety.Unique<SparkAIVoiceController>();narrator=OmegaNativeSafety.Unique<SparkProExecutive>();if(!ai.AllowQuestions){reason="Native questions disabled.";return false;}}
                }catch(Exception e){reason=e.Message;return false;}
            }
            else if(showcase||measurement)
            {
                if(!demonstrations.TryGetValue(item.id,out index)){reason="Demonstration not discovered.";return false;}
            }
            else {if(!indices.TryGetValue(item.id,out index)){reason="Level not discovered.";return false;}}
            level=manager.GetLevel(index);if(!level||!manager.CanStartLevel(index)){reason="Level locked or unavailable; progression was not bypassed.";return false;}
            if(level.LevelNumber==20){reason="Level 20 is protected from automated production.";return false;}
            if(!OmegaNativeSafety.AutoAdvanceOff(manager)||level.AutoAdvanceOnCompletion){reason="Disable automatic level advancement in disposable clone before recording.";return false;}
            string rev=OmegaNativeSafety.Revision(manager,level);
            if(string.IsNullOrEmpty(rev)){reason="Level definition or layout asset not resolved.";return false;}
            if (showcase||measurement)
            {
                if(item.id!=level.LevelId+"_"+item.kind || item.revision!=OmegaIO.Hash(rev+"|"+item.kind+"|native-v3") ||
                    (measurement && level.LevelNumber!=21)) { reason="Demonstration revision changed.";return false; }
            }
            else if(!questionJob)
            {
                var nativePlans=Resources.LoadAll<SparkNativeWiringPlan>("SparkNativeWirePlans");
                var factory=Resources.LoadAll<SparkAutoDrawPlan>("SparkAutoDrawFactory");
                engineeringJob=FindReviewed(level,nativePlans,factory,out var execution,out _);
                if (engineeringJob)
                {
                    if (item.revision!=ReviewedFingerprint(rev,execution)) { reason="Approved plan changed after discovery.";return false; }
                    try
                    {
                        engineering=OmegaNativeSafety.Unique<SparkEngineeringControlHub>();
                        nativeDirector=engineering.GetComponent<SparkNativeWireDirector>();
                        nativeArm=engineering.GetComponent<SparkNativeWireCinematic>();
                    }
                    catch (Exception e) { reason=e.Message;return false; }
                    if (engineering.IsExecuting || (nativeDirector && nativeDirector.IsBusy) ||
                        (nativeArm && nativeArm.IsPerforming)) { reason="Engineering Control or the original hand is busy.";return false; }
                }
                recipe=engineeringJob?null:ReadRecipe(level.LevelId);
                bool valid=recipe!=null&&recipe.levelRevision==rev&&recipe.steps!=null&&recipe.steps.Length>0&&recipe.steps.Length<=1000;
                if(!engineeringJob&&!valid){reason="No current approved Engineering Control plan or reviewed native replay.";return false;}
                if(!engineeringJob&&item.revision!=OmegaIO.Hash(rev+"|"+JsonUtility.ToJson(recipe)+"|native-v3")){reason="Recipe or asset revision changed after planning.";return false;}
            }
            else if(item.revision!=OmegaIO.Hash(rev+"|"+prompt+"|native-v3")){reason="Question revision changed.";return false;}
            state=OmegaState.Running;result="";ready=false;completionEvent=false;questionSent=false;voiceObserved=false;ownVoice=false;answer=null;step=0;finishedAt=-1;ownedStart=null;
            active=true;manager.LevelCompleted+=OnCompleted;wire.TerminalWireConnected+=OnWire;
            wire.HoverTerminalChanged+=OnWireApproach;
            if(questionJob&&!visualJob)ai.AnswerCreated+=OnAnswer;
            bool mustLoad=manager.ActiveLevel!=level||(!questionJob&&!showcase&&!measurement);
            if(mustLoad && !(manager.ActiveLevel==level?manager.RestartLevel():manager.StartLevel(index))) {reason="Native level loader rejected start.";return false;}
            layout=manager.LayoutLoader.ActiveLayout;began=Time.realtimeSinceStartup;nextAction=began+1f;
            if(!OmegaNativeSafety.Ready(manager)||!layout||layout.LevelDefinition!=level){reason="Level layout not active after native start.";return false;}
            // A new level installs authored wires during its first native evaluation.
            // No physical operation or recording is permitted until that load settles.
            awaitingBaseline=mustLoad && (measurement||showcase||questionJob);
            baselineFrame=Time.frameCount;
            expectedConnections=manager.CircuitSystem.ConnectionCount;
            BindVisibleActions();
            assessments=UnityEngine.Object.FindObjectsByType<SparkAILearningPathAssessment>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            initialObjectives=-1;subject=null;
            // Prefer a real layout mesh when no specific action subject is available.
            float best=0f;
            foreach(var r in layout.GetComponentsInChildren<MeshRenderer>(false)) {if(!r.enabled)continue;float size=r.bounds.extents.magnitude;if(size>best&&size<20f){best=size;subject=r.transform;}}
            if((showcase||measurement)&&(!actor||!actor.face||!actor.face.display)){reason="Original Spark character is not ready.";return false;}
            if(!subject)subject=layout.transform;
            if(!questionJob&&!engineeringJob&&!measurement&&!showcase&&expectedConnections!=recipe.initialConnections){reason="Initial connection count differs from recorded baseline.";return false;}
            OmegaMoments.Mark("native_level_started",level.LevelId);return true;
        }

        void BindVisibleActions()
        {
            shotFocus=null;shotDetails=null;
            actor=Array.Find(UnityEngine.Object.FindObjectsByType<SparkFinalRig>(FindObjectsSortMode.None),r=>r.isActiveAndEnabled);
            meter=Array.Find(UnityEngine.Object.FindObjectsByType<SparkMultimeter>(FindObjectsSortMode.None),r=>r.isActiveAndEnabled);
            meterValue=null;
            meterUnit=null;
            var display=meter?meter.GetComponentInChildren<SparkMultimeterDisplay>():null;
            if(display)
            {
                var displayState=new SerializedObject(display);
                meterValue=displayState.FindProperty("valueText")?.objectReferenceValue as TMP_Text;
                meterUnit=displayState.FindProperty("unitText")?.objectReferenceValue as TMP_Text;
            }
            probes=Array.FindAll(UnityEngine.Object.FindObjectsByType<SparkMultimeterProbe>(FindObjectsSortMode.None),
                probe=>probe.isActiveAndEnabled && probe.Meter==meter);
            supplies=layout.GetComponentsInChildren<SparkPowerSupply>(false);
            powered=Array.ConvertAll(supplies,supply=>supply.IsOutputActive);
            switches=layout.GetComponentsInChildren<SparkSwitch>(false);
            switchPowered=Array.ConvertAll(switches,SwitchEnergized);
            speaking=false;stableMeasurement=false;wireFocus=null;
            heldProbes=0;touchingProbes=0;meterShotUntil=0;
            if(meter)meter.ReadingChanged+=OnReading;
        }
        static bool SwitchEnergized(SparkSwitch item) => item && item.IsClosed && item.OutputHasPower;
        void OnCompleted(SparkLevelDefinition l)
        {
            if((!active&&!observing)||l!=level)return;
            completionEvent=true;
            if(actor)Focus(OmegaAngle.Hero,actor.visualRoot?actor.visualRoot:actor.transform);
            OmegaMoments.Mark("native_level_completed",l.LevelId);
        }
        void OnWire(SparkTerminal a,SparkTerminal b,SignalPath path)
        {
            if((!active&&!observing)||!a||!b)return;
            Focus(OmegaAngle.Hand,b.transform,ClosestHand(b.transform.position));
            OmegaMoments.Mark("native_wire_connected",a.name+" -> "+b.name);
        }
        void OnWireApproach(SparkTerminal terminal)
        {
            if((!active&&!observing)||!terminal||!wire||!wire.IsDrawing||wire.StartTerminal==terminal)return;
            Vector3 point=terminal.transform.position;
            var hand=ClosestHand(point);
            if(!hand || (hand.position-point).sqrMagnitude>.36f)return;
            Focus(OmegaAngle.Hand,terminal.transform,hand);
            OmegaMoments.Mark("native_wire_approach",terminal.name);
        }
        Transform ClosestHand(Vector3 point)
        {
            Transform left=actor?actor.left?.hand:null, right=actor?actor.right?.hand:null;
            return left&&right?(Vector3.SqrMagnitude(left.position-point)<Vector3.SqrMagnitude(right.position-point)?left:right)
                :left?left:right;
        }
        void OnAnswer(string reply)
        {
            if(!active||!questionJob||!questionSent)return;
            answer=reply;
            if(actor&&actor.face&&actor.face.display)Focus(OmegaAngle.Macro,actor.face.display.transform);
            OmegaMoments.Mark("native_ai_answer",reply);
        }
        void OnReading(SparkMultimeterReading reading)
        {
            if((!active&&!observing)||!meter)return;
            if(!reading.Valid||!reading.Stable){stableMeasurement=false;return;}
            if(stableMeasurement)return;
            stableMeasurement=true;
            meterShotUntil=Time.realtimeSinceStartup+.9f;
            if(meterValue && meterValue.canvas && meterValue.canvas.renderMode==RenderMode.WorldSpace)
                Focus(OmegaAngle.Instrument,meterValue.rectTransform,meterUnit?meterUnit.rectTransform:null);
            else
                Focus(OmegaAngle.Instrument,meter.transform);
            OmegaMoments.Mark("native_meter_stable",reading.Text);
        }
        void TrackVisibleActions()
        {
            bool nowSpeaking=actor&&actor.face&&actor.face.RenderedPlayback;
            if(!nowSpeaking)speaking=false;
            if(nowSpeaking&&!speaking&&actor.face.display)
            {
                speaking=true;
                if(heldProbes==0&&Time.realtimeSinceStartup>=meterShotUntil)
                    Focus(OmegaAngle.Macro,actor.face.display.transform);
                OmegaMoments.Mark("native_speech_active",actor.face.RenderedActivity.ToString());
            }
            for(int i=0;i<supplies.Length;i++)
            {
                var supply=supplies[i];
                if(!supply)continue;
                bool on=supply.IsOutputActive;
                if(on&&!powered[i])
                {
                    Focus(OmegaAngle.Hand,supply.transform);
                    OmegaMoments.Mark("native_power_activated",supply.name);
                }
                powered[i]=on;
            }
            for(int i=0;i<switches.Length;i++)
            {
                var item=switches[i];
                bool on=SwitchEnergized(item);
                if(on&&!switchPowered[i])
                {
                    Focus(OmegaAngle.Hand,item.transform);
                    OmegaMoments.Mark("native_power_activated",$"{item.name} output {item.OutputVoltage:F3} V");
                }
                switchPowered[i]=on;
            }
            TrackProbes();
            var terminal=wire.IsDrawing?wire.StartTerminal:null;
            if(terminal&&terminal.transform!=wireFocus)
            {
                wireFocus=terminal.transform;
                Transform hand=ClosestHand(wireFocus.position);
                Focus(OmegaAngle.Hand,hand?hand:wireFocus,wireFocus);
                OmegaMoments.Mark("native_wire_drawing",terminal.name);
            }
            else if(!terminal)wireFocus=null;
        }
        void TrackProbes()
        {
            int held=0, contacts=0;
            SparkMultimeterProbe first=null, second=null, contact=null;
            foreach(var probe in probes)
            {
                if(!probe)continue;
                if(probe.IsHeldForMeasurement)
                {
                    held++;
                    if(!first)first=probe;else second=probe;
                }
                if(probe.ConnectedTerminal){contacts++;contact=probe;}
            }
            if(Time.realtimeSinceStartup<meterShotUntil)
            {
                touchingProbes=Math.Max(touchingProbes,contacts);
                return;
            }
            if(contacts>touchingProbes && contact)
            {
                Focus(OmegaAngle.Hand,contact.ConnectedTerminal.transform,contact.transform,
                    first?first.transform:null,second?second.transform:null);
                OmegaMoments.Mark("native_probe_contact",contact.ConnectedTerminal.name);
            }
            else if(held>0&&heldProbes==0&&first)
            {
                Focus(OmegaAngle.Hand,first.transform,second?second.transform:null);
                OmegaMoments.Mark("native_probe_pickup",first.name);
            }
            else if(touchingProbes>0&&contacts<touchingProbes&&first)
            {
                Focus(OmegaAngle.Hand,first.transform,second?second.transform:null);
                OmegaMoments.Mark(contacts==0?"native_probe_withdrawal":"native_probe_lift",first.name);
            }
            else if(held==0&&heldProbes>0&&actor)
            {
                Focus(OmegaAngle.Hero,actor.visualRoot?actor.visualRoot:actor.transform);
                OmegaMoments.Mark("native_probe_stowed", "Original probe custody released");
            }
            heldProbes=held;
            touchingProbes=contacts;
        }
        OmegaState Finish(OmegaState s,string e,out string evidence){state=s;result=e;evidence=e;return s;}
        public override bool IsCaptureSafe(out string reason)
        {
            reason="";
            if(!active||!manager||!wire||!OmegaNativeSafety.Ready(manager)||manager.ActiveLevel!=level||manager.LayoutLoader.ActiveLayout!=layout){reason="Level/layout/adapter changed.";return false;}
            if(!engineeringStarted&&SignalWireBuilder.AnyWireDrawing){reason="Another native wire drawing operation is active.";return false;}
            if(assessments!=null)foreach(var a in assessments)if(a&&a.RequiresIndependentWork){reason="Independent assessment activated.";return false;}
            if(manager.IsFailed||manager.SourceShorted||manager.TargetShorted||manager.Overloaded||manager.WrongConnection){reason="Native gameplay reports a fault: "+manager.LastFailureReason;return false;}
            if(awaitingBaseline && !recording && !ready && manager.CircuitSystem.ConnectionCount!=expectedConnections)
            {
                expectedConnections=manager.CircuitSystem.ConnectionCount;
                baselineFrame=Time.frameCount;
            }
            if(!engineeringStarted && (measurement && probeAction!=null
                ? !MeasurementTopologyIntact()
                : manager.CircuitSystem.ConnectionCount!=expectedConnections)){reason="Unexpected topology change / external action.";return false;}
            return true;
        }
        public override OmegaState PollNativeJob(out string evidence)
        {
            evidence=result;if(state!=OmegaState.Running)return state;
            if(!IsCaptureSafe(out var why))return Finish(OmegaState.Blocked,why,out evidence);
            if(questionJob&&questionSent&&ownVoice&&narrator)voiceObserved|=narrator.PlaybackActive;
            TrackVisibleActions();
            float now=Time.realtimeSinceStartup;
            if(!manager.HasCurrentElectricalEvaluation){if(now-began>20f&&!ready)return Finish(OmegaState.Blocked,manager.DescribeElectricalEvaluationReadiness(),out evidence);return OmegaState.Running;}
            if(awaitingBaseline)
            {
                if(now-began>20)return Finish(OmegaState.Blocked,"Loaded circuit did not settle.",out evidence);
                if(Time.frameCount-baselineFrame<4||now-began<.5f)return OmegaState.Running;
                awaitingBaseline=false;
                OmegaMoments.Mark("native_layout_ready","Native connections: "+expectedConnections);
            }
            if(!ready && questionJob && !visualJob && (!ai.IsInitialized || narrator.PlaybackActive || narrator.IsProcessing))
            {
                if(now-began>20)return Finish(OmegaState.Blocked,!ai.IsInitialized?"Question controller not initialized.":"Native speech or request processing still active.",out evidence);
                return OmegaState.Running;
            }
            ready=true;
            if (manager.SatisfiedTargetCount!=observedObjectives)
            {
                observedObjectives=manager.SatisfiedTargetCount;
                OmegaMoments.Mark("native_objectives",observedObjectives+"/"+manager.ActiveTargetCount);
            }
            if (!recording) return OmegaState.Running;
            if (showcase || measurement)
            {
                if (now<nextAction) return OmegaState.Running;
                if(initialObjectives<0) initialObjectives=manager.SatisfiedTargetCount;
                if (measurement)
                {
                    if(probeAction==null) { verifiedReading=null; probeAction=Measure(); }
                    if(!probeAction.IsCompleted)return OmegaState.Running;
                    if(probeAction.Status!=TaskStatus.RanToCompletion || string.IsNullOrEmpty(verifiedReading))
                        return Finish(OmegaState.Blocked,probeAction.Exception?.GetBaseException().Message??"No verified stable reading.",out evidence);
                    if(finishedAt<0)finishedAt=now;
                    if(now-finishedAt<2 || actor.face.RenderedPlayback)return OmegaState.Running;
                }
                else if(now-nextAction<5.5f) return OmegaState.Running;
                if(initialObjectives!=manager.SatisfiedTargetCount)
                    return Finish(OmegaState.Blocked,"Objective change during demonstration.",out evidence);
                return Finish(OmegaState.Passed,(measurement?verifiedReading:"Live character and evaluated layout")+
                    " | Level "+level.LevelNumber+" | objectives unchanged "+initialObjectives+"/"+manager.ActiveTargetCount,out evidence);
            }
            if(engineeringJob)
            {
                if (now<nextAction) return OmegaState.Running;
                if (!engineeringStarted)
                {
                    if (!engineering.GetNexusConstructionPlan(out string whyPlan)) return Finish(OmegaState.Blocked,whyPlan,out evidence);
                    if (!engineering.TryBeginCommandMode(SparkEngineeringControlHub.OperatingMode.Auto,out string whyMode))
                        return Finish(OmegaState.Blocked,whyMode,out evidence);
                    modeLease=true;
                    string message=engineering.DrawCurrentLevel();
                    if (!engineering.IsExecuting) return Finish(OmegaState.Blocked,message,out evidence);
                    engineeringStarted=true;
                    OmegaMoments.Mark("native_engineering_started",message);
                    return OmegaState.Running;
                }
                if (announcedSteps!=engineering.CompletedSteps)
                {
                    announcedSteps=engineering.CompletedSteps;
                    OmegaMoments.Mark("native_engineering_step",engineering.ConstructionStatus());
                }
                if (engineering.IsExecuting || (nativeArm && nativeArm.IsPerforming)) return OmegaState.Running;
                if (engineering.Phase!=SparkEngineeringControlHub.ExecutionPhase.Completed || !completionEvent ||
                    !manager.IsCompleted || manager.ActiveTargetCount<=0 || manager.SatisfiedTargetCount!=manager.ActiveTargetCount)
                    return Finish(OmegaState.Blocked,engineering.ConstructionStatus()+" Official completion not confirmed.",out evidence);
                if(finishedAt<0){finishedAt=now;return OmegaState.Running;}
                if(now-finishedAt<1.5f)return OmegaState.Running;
                return Finish(OmegaState.Passed,engineering.ConstructionStatus()+" Official objectives "+manager.SatisfiedTargetCount+"/"+manager.ActiveTargetCount,out evidence);
            }
            if(now<nextAction)return OmegaState.Running;
            if(questionJob)
            {
                if(visualJob)
                {
                    if(!assistant||!teaching)return Finish(OmegaState.Blocked,"Native teaching controllers disappeared.",out evidence);
                    if(!visualStarted){initialObjectives=manager.SatisfiedTargetCount;visualStarted=true;answer=assistant.AskVerifiedLocalPro(prompt,out bool shown);if(!shown)return Finish(OmegaState.Blocked,"Native teaching did not open: "+answer,out evidence);OmegaMoments.Mark("native_teaching_opened",answer);nextAction=now+1f;return OmegaState.Running;}
                    bool is3D=prompt.Contains("3D");
                    bool visible=is3D?teaching.View==SparkTeachingView.WorldOnly&&world&&world.WorldGeometryCount>0:teaching.View==SparkTeachingView.WhiteboardOnly&&teaching.PanelOpen;
                    if(!visible)return Finish(OmegaState.Blocked,"Expected native teaching view not visible.",out evidence);
                    if(manager.SatisfiedTargetCount!=initialObjectives)return Finish(OmegaState.Blocked,"Objective count changed during read-only teaching.",out evidence);
                    if(finishedAt<0)finishedAt=now;if(now-finishedAt<4f)return OmegaState.Running;
                    return Finish(OmegaState.Passed,"Native visual teaching: "+answer+"; mode="+teaching.View+"; unchanged official objectives",out evidence);
                }
                if(!ai||!voice)return Finish(OmegaState.Blocked,"AI controller disappeared.",out evidence);
                if(!questionSent && (narrator.PlaybackActive||narrator.IsProcessing))
                {
                    if(now-began>20)return Finish(OmegaState.Blocked,"Another native interaction has priority.",out evidence);
                    return OmegaState.Running;
                }
                if(!questionSent){questionSent=true;ai.AskQuestion(prompt);ownVoice=!string.IsNullOrWhiteSpace(answer)&&voice.CurrentText==answer.Trim();nextAction=now+1f;return OmegaState.Running;}
                if(string.IsNullOrWhiteSpace(answer)||answer.StartsWith("I could not produce a reliable answer",StringComparison.OrdinalIgnoreCase)
                    ||answer.StartsWith("I cannot",StringComparison.OrdinalIgnoreCase)
                    ||prompt=="What is electric current?" && answer.IndexOf("current",StringComparison.OrdinalIgnoreCase)<0)return Finish(OmegaState.Blocked,"No reliable native answer event.",out evidence);
                // IsSpeaking is a request latch, cleared by StopVoice. Actual playback
                // belongs to the executive and can finish without clearing that latch.
                if(ownVoice && voice.CurrentText!=answer.Trim())
                    return Finish(OmegaState.Blocked,"Another voice request took ownership.",out evidence);
                if(ownVoice && narrator)
                {
                    voiceObserved|=narrator.PlaybackActive;
                    if(narrator.PlaybackActive||narrator.IsProcessing||(!voiceObserved&&now-began<5f))
                    {
                        if(now-began>45f)return Finish(OmegaState.Blocked,"Native speech did not finish.",out evidence);
                        return OmegaState.Running;
                    }
                    if(voice.IsSpeaking)voice.StopVoice();
                    ownVoice=false;
                }
                if(finishedAt<0)finishedAt=now;
                if(now-finishedAt<3f)return OmegaState.Running;
                return Finish(OmegaState.Passed,"Native AnswerCreated: "+answer+"; executive playback observed="+voiceObserved+"; inspect exported audio",out evidence);
            }
            if(step<recipe.steps.Length)
            {
                if(manager.IsCompleted)return Finish(OmegaState.Blocked,"Level completed before all recipe steps executed; recipe needs review.",out evidence);
                var w=recipe.steps[step];if(w==null)return Finish(OmegaState.Blocked,"Null wire step",out evidence);
                if(!layout.SceneBindings.TryResolveLivePair(layout,w.fromId,w.toId,out var from,out var to,out var error))return Finish(OmegaState.Blocked,error,out evidence);
                if(manager.CircuitSystem.HasConnectionBetween(from,to))return Finish(OmegaState.Blocked,"Recipe wire already exists: "+w.fromId+" -> "+w.toId,out evidence);
                ownedStart=from;bool ok=wire.TryConnectTerminals(from,to);
                if(!ok||!manager.CircuitSystem.HasConnectionBetween(from,to)||manager.CircuitSystem.ConnectionCount!=expectedConnections+1)return Finish(OmegaState.Blocked,"Native wire commit rejected or topology inconsistent at step "+(step+1),out evidence);
                expectedConnections++;ownedStart=null;step++;nextAction=now+0.8f;
                OmegaMoments.Mark("verified_wire_step",step+" / "+recipe.steps.Length+": "+w.fromId+" -> "+w.toId);return OmegaState.Running;
            }
            if(!completionEvent||!manager.IsCompleted)return OmegaState.Running;
            if(finishedAt<0)finishedAt=now;if(now-finishedAt<1.5f)return OmegaState.Running;
            return Finish(OmegaState.Passed,"Native LevelCompleted; "+step+" verified wire commits; official objectives "+manager.SatisfiedTargetCount+"/"+manager.ActiveTargetCount+"; current solve revision "+manager.LastEvaluatedSolveRevision,out evidence);
        }
        async Task Measure()
        {
            var executive=OmegaNativeSafety.Unique<SparkProExecutive>();
            narrator=executive;
            var arms=executive.GetComponent<SparkTelescopicArms>();
            var hub=executive.GetComponent<SparkEngineeringControlHub>();
            if (!meter || !arms || !arms.AreOriginalArmsResting || executive.ExamMode ||
                executive.GetComponent<SparkFinalProbeHandling>() || (hub && hub.IsExecuting) ||
                !manager.LayoutLoader.ActiveBindings.TryGetTerminal("Battery_positive",out var positive) ||
                !manager.LayoutLoader.ActiveBindings.TryGetTerminal("Battery_negative",out var negative) || !positive || !negative)
                throw new InvalidOperationException("Need idle original arms, meter and both authored battery terminals.");
            var red=probes.Single(x=>x.ProbeColor==SparkMultimeterProbeColor.Red);
            var black=probes.Single(x=>x.ProbeColor==SparkMultimeterProbeColor.Black);
            if(red.ConnectedTerminal||black.ConnectedTerminal||red.IsHeldForMeasurement||black.IsHeldForMeasurement)
                throw new InvalidOperationException("A probe is already in use.");
            ulong[] Connections()
            {
                var entries=new List<SparkCircuitConnection>();
                manager.CircuitSystem.CopyConnections(entries);
                return entries.Select(c=>c.Id).OrderBy(id=>id).ToArray();
            }
            manager.CircuitSystem.CopyConnections(originalLinks);
            redProbe=red;blackProbe=black;positiveContact=positive;negativeContact=negative;
            var ids=Connections();
            var previousMode=meter.Mode;
            bool previousPower=meter.IsPowered;
            bool Valid(SparkMultimeterReading r)=>r.Valid&&r.Stable&&!r.Negative&&r.Value>=4.8f&&r.Value<=5.2f;
            measuredArms=arms;
            handling=executive.gameObject.AddComponent<SparkFinalProbeHandling>();
            try
            {
                meter.SetPower(true);
                meter.SetMode(SparkMultimeterMode.VoltageDC);
                await handling.Measure(black,red,negative,positive,Valid,
                    phase=>OmegaMoments.Mark("native_probe_phase",phase),
                    ()=>OmegaMoments.Mark("native_probe_custody","Both original hands acquired the probes."),
                    reading=>{
                        if(Valid(reading)&&red.ConnectedTerminal==positive&&black.ConnectedTerminal==negative)
                            verifiedReading=reading.Text+" on authored battery terminals";
                    });
                if(red.ConnectedTerminal||black.ConnectedTerminal||!arms.AreOriginalArmsResting||!ids.SequenceEqual(Connections()))
                    throw new InvalidOperationException("Probe return, arm recovery or original wiring not confirmed.");
                if(verifiedReading!=null)verifiedReading+=" | probes open, original arms resting, connections unchanged";
            }
            finally
            {
                if(meter){meter.SetMode(previousMode);meter.SetPower(previousPower);}
                if(handling)Destroy(handling);
                handling=null;
            }
        }
        public override bool CancelAndConfirmIdle(out string reason)
        {
            reason="";
            if(probeAction!=null)
            {
                if(!probeAction.IsCompleted)
                {
                    if(handling)handling.RequestCancel();
                    reason="Waiting for original probe return.";return false;
                }
                var fault=probeAction.Exception;
                probeAction=null;
                if(probes.Any(x=>!x||x.ConnectedTerminal||x.IsHeldForMeasurement) || (measuredArms && !measuredArms.AreOriginalArmsResting))
                { reason=fault?.GetBaseException().Message??"Probe recovery incomplete."; recoveryRequired=true; }
            }
            measuredArms=null;
            if(recoveryRequired){reason="Inspect the original arms and probes before continuing.";return false;}
            if (engineeringJob && modeLease && engineering)
            {
                if (!cancelling && engineering.IsExecuting) engineering.CancelAutomation();
                cancelling=true;
                if (engineering.IsExecuting || (nativeDirector && nativeDirector.IsBusy) || (nativeArm && nativeArm.IsPerforming))
                { reason="Original hand has not finished native recovery."; return false; }
                engineering.ReleaseCommandMode();
                modeLease=false;
            }
            if(manager)manager.LevelCompleted-=OnCompleted;if(wire)wire.TerminalWireConnected-=OnWire;if(ai)ai.AnswerCreated-=OnAnswer;
            if(wire)wire.HoverTerminalChanged-=OnWireApproach;
            if(meter)meter.ReadingChanged-=OnReading;
            meter=null;
            if(wire&&wire.IsDrawing&&ownedStart&&wire.StartTerminal==ownedStart)wire.CancelWire();
            if(ownVoice&&voice&&answer!=null&&voice.CurrentText==answer.Trim()&&voice.IsSpeaking)voice.StopVoice();
            if(visualStarted&&teaching){teaching.ClearLevelPresentation();visualStarted=false;}
            active=false;ready=false;ownedStart=null;ownVoice=false;
            if(SignalWireBuilder.AnyWireDrawing || (narrator && (narrator.PlaybackActive || narrator.PresentationAudioPending)))
            {reason="Native wire or voice operation remains active; do not advance.";return false;}
            narrator=null;voice=null;ai=null;
            return true;
        }
        public override void EndIsolatedSession(){isolated=false;}
        void OnDestroy(){EndLiveObservation();if(active||isolated)CancelAndConfirmIdle(out _);}
    }
}
#endif
