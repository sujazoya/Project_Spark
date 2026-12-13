#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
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
        SparkMultimeterProbe[] probes;
        SparkPowerSupply[] supplies;
        bool[] powered;
        bool speaking, stableMeasurement;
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
        public bool EnableQuestions=true;
        public override Camera DirectorCamera=>Camera.main;
        public Transform DirectorSubjectOverride;
        public override Transform DirectorTarget=>DirectorSubjectOverride?DirectorSubjectOverride:subject;
        public override Transform SubjectFor(OmegaAngle mode)
        {
            if(DirectorSubjectOverride)return DirectorSubjectOverride;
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
        OmegaWireRecipe ReadRecipe(string id)
        {
            var path=ApprovedPath(id);if(!File.Exists(path))path=OmegaNativeSafety.RecipePath(id);if(!File.Exists(path))return null;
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
            manager=OmegaNativeSafety.Unique<LevelGamePlayManager>();indices.Clear();questions.Clear();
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
                string[] prompts={"What is my current objective?","Explain the current circuit.","Explain Ohm's law.","draw this level in 2D","show this objective in 3D"};
                for(int i=0;i<prompts.Length;i++) { string key=id+"_question_"+(i+1);questions.Add(key,prompts[i]);items.Add(new OmegaItem{id=key,title=prompts[i],kind="ai",levelNumber=teachingLevel.LevelNumber,revision=OmegaIO.Hash(OmegaNativeSafety.Revision(manager,teachingLevel)+"|"+prompts[i]+"|native-v3"),replayable=EnableDirectedAngles && i<3}); }
            }
            return items.ToArray();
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
            if(!manager||!wire||wire.Circuit!=manager.CircuitSystem||SignalWireBuilder.AnyWireDrawing) {reason="Native wire system not idle or binding changed.";return false;}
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
                    else {ai=OmegaNativeSafety.Unique<SparkAIQuestionController>();voice=OmegaNativeSafety.Unique<SparkAIVoiceController>();if(!ai.IsInitialized||!ai.AllowQuestions||voice.IsSpeaking){reason="Question or voice controller unavailable/busy.";return false;}}
                }catch(Exception e){reason=e.Message;return false;}
            }
            else {if(!indices.TryGetValue(item.id,out index)){reason="Level not discovered.";return false;}}
            level=manager.GetLevel(index);if(!level||!manager.CanStartLevel(index)){reason="Level locked or unavailable; progression was not bypassed.";return false;}
            if(level.LevelNumber==20){reason="Level 20 is protected from automated production.";return false;}
            if(!OmegaNativeSafety.AutoAdvanceOff(manager)||level.AutoAdvanceOnCompletion){reason="Disable automatic level advancement in disposable clone before recording.";return false;}
            string rev=OmegaNativeSafety.Revision(manager,level);
            if(string.IsNullOrEmpty(rev)){reason="Level definition or layout asset not resolved.";return false;}
            if(!questionJob)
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
            if(questionJob&&!visualJob)ai.AnswerCreated+=OnAnswer;
            if(!(manager.ActiveLevel==level?manager.RestartLevel():manager.StartLevel(index))) {reason="Native level loader rejected start.";return false;}
            layout=manager.LayoutLoader.ActiveLayout;began=Time.realtimeSinceStartup;nextAction=began+1f;
            if(!OmegaNativeSafety.Ready(manager)||!layout||layout.LevelDefinition!=level){reason="Level layout not active after native start.";return false;}
            expectedConnections=manager.CircuitSystem.ConnectionCount;
            shotFocus=null;shotDetails=null;
            actor=Array.Find(UnityEngine.Object.FindObjectsByType<SparkFinalRig>(FindObjectsSortMode.None),r=>r.isActiveAndEnabled);
            meter=Array.Find(UnityEngine.Object.FindObjectsByType<SparkMultimeter>(FindObjectsSortMode.None),r=>r.isActiveAndEnabled);
            probes=UnityEngine.Object.FindObjectsByType<SparkMultimeterProbe>(FindObjectsSortMode.None);
            supplies=layout.GetComponentsInChildren<SparkPowerSupply>(false);
            powered=Array.ConvertAll(supplies,supply=>supply.IsOutputActive);
            speaking=false;stableMeasurement=false;wireFocus=null;
            if(meter)meter.ReadingChanged+=OnReading;
            assessments=UnityEngine.Object.FindObjectsByType<SparkAILearningPathAssessment>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            initialObjectives=-1;subject=null;
            // V1 director uses direct renderer bounds. Prefer a real nontrivial layout mesh, not an invented target.
            float best=0f;
            foreach(var r in layout.GetComponentsInChildren<MeshRenderer>(false)) {if(!r.enabled)continue;float size=r.bounds.extents.magnitude;if(size>best&&size<20f){best=size;subject=r.transform;}}
            if(!questionJob&&!engineeringJob&&expectedConnections!=recipe.initialConnections){reason="Initial connection count differs from recorded baseline.";return false;}
            OmegaMoments.Mark("native_level_started",level.LevelId);return true;
        }
        void OnCompleted(SparkLevelDefinition l)
        {
            if(!active||l!=level)return;
            completionEvent=true;
            if(actor)Focus(OmegaAngle.Hero,actor.visualRoot?actor.visualRoot:actor.transform);
            OmegaMoments.Mark("native_level_completed",l.LevelId);
        }
        void OnWire(SparkTerminal a,SparkTerminal b,SignalPath path)
        {
            if(!active||!a||!b)return;
            Transform left=actor?actor.left?.hand:null, right=actor?actor.right?.hand:null;
            Transform hand=left&&right?(Vector3.SqrMagnitude(left.position-b.transform.position)<
                Vector3.SqrMagnitude(right.position-b.transform.position)?left:right):left?left:right;
            Focus(OmegaAngle.Macro,b.transform,a.transform,hand);
            OmegaMoments.Mark("native_wire_connected",a.name+" -> "+b.name);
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
            if(!active||!meter)return;
            if(!reading.Valid||!reading.Stable){stableMeasurement=false;return;}
            if(stableMeasurement)return;
            stableMeasurement=true;
            var points=new List<Transform>();
            foreach(var probe in probes)
                if(probe&&probe.ConnectedTerminal)
                {
                    points.Add(probe.transform);
                    points.Add(probe.ConnectedTerminal.transform);
                }
            Focus(OmegaAngle.Macro,meter.transform,points.ToArray());
            OmegaMoments.Mark("native_meter_stable",reading.Text);
        }
        void TrackVisibleActions()
        {
            bool nowSpeaking=actor&&actor.face&&actor.face.RenderedPlayback;
            if(nowSpeaking&&!speaking&&actor.face.display)
            {
                Focus(OmegaAngle.Macro,actor.face.display.transform);
                OmegaMoments.Mark("native_speech_active",actor.face.RenderedActivity.ToString());
            }
            speaking=nowSpeaking;
            for(int i=0;i<supplies.Length;i++)
            {
                var supply=supplies[i];
                if(!supply)continue;
                bool on=supply.IsOutputActive;
                if(on&&!powered[i])
                {
                    Focus(OmegaAngle.Hero,layout.transform);
                    OmegaMoments.Mark("native_power_activated",supply.name);
                }
                powered[i]=on;
            }
            var terminal=wire.IsDrawing?wire.StartTerminal:null;
            if(terminal&&terminal.transform!=wireFocus)
            {
                wireFocus=terminal.transform;
                Transform left=actor?actor.left?.hand:null, right=actor?actor.right?.hand:null;
                Transform hand=left&&right?(Vector3.SqrMagnitude(left.position-wireFocus.position)<
                    Vector3.SqrMagnitude(right.position-wireFocus.position)?left:right):left?left:right;
                Focus(OmegaAngle.Macro,wireFocus,hand);
                OmegaMoments.Mark("native_wire_drawing",terminal.name);
            }
            else if(!terminal)wireFocus=null;
        }
        OmegaState Finish(OmegaState s,string e,out string evidence){state=s;result=e;evidence=e;return s;}
        public override bool IsCaptureSafe(out string reason)
        {
            reason="";
            if(!active||!manager||!wire||!OmegaNativeSafety.Ready(manager)||manager.ActiveLevel!=level||manager.LayoutLoader.ActiveLayout!=layout){reason="Level/layout/adapter changed.";return false;}
            if(!engineeringStarted&&SignalWireBuilder.AnyWireDrawing){reason="Another native wire drawing operation is active.";return false;}
            if(assessments!=null)foreach(var a in assessments)if(a&&a.RequiresIndependentWork){reason="Independent assessment activated.";return false;}
            if(manager.IsFailed||manager.SourceShorted||manager.TargetShorted||manager.Overloaded||manager.WrongConnection){reason="Native gameplay reports a fault: "+manager.LastFailureReason;return false;}
            if(!engineeringStarted&&manager.CircuitSystem.ConnectionCount!=expectedConnections){reason="Unexpected topology change / external action.";return false;}
            return true;
        }
        public override OmegaState PollNativeJob(out string evidence)
        {
            evidence=result;if(state!=OmegaState.Running)return state;
            if(!IsCaptureSafe(out var why))return Finish(OmegaState.Blocked,why,out evidence);
            TrackVisibleActions();
            float now=Time.realtimeSinceStartup;
            if(!manager.HasCurrentElectricalEvaluation){if(now-began>20f&&!ready)return Finish(OmegaState.Blocked,manager.DescribeElectricalEvaluationReadiness(),out evidence);return OmegaState.Running;}
            ready=true;
            if (manager.SatisfiedTargetCount!=observedObjectives)
            {
                observedObjectives=manager.SatisfiedTargetCount;
                OmegaMoments.Mark("native_objectives",observedObjectives+"/"+manager.ActiveTargetCount);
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
                if(!questionSent){questionSent=true;ai.AskQuestion(prompt);ownVoice=!string.IsNullOrWhiteSpace(answer)&&voice.CurrentText==answer.Trim();nextAction=now+1f;return OmegaState.Running;}
                if(string.IsNullOrWhiteSpace(answer)||answer.StartsWith("I could not produce a reliable answer",StringComparison.OrdinalIgnoreCase))return Finish(OmegaState.Blocked,"No reliable native answer event.",out evidence);
                if(ownVoice&&voice.CurrentText==answer.Trim()&&voice.IsSpeaking){voiceObserved=true;if(now-began>45f)return Finish(OmegaState.Blocked,"Native voice did not report idle; audio not verified.",out evidence);return OmegaState.Running;}
                if(finishedAt<0)finishedAt=now;
                if(now-finishedAt<3f)return OmegaState.Running;
                return Finish(OmegaState.Passed,"Native AnswerCreated: "+answer+"; voice controller speaking observed="+voiceObserved+"; no audio verification",out evidence);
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
        public override bool CancelAndConfirmIdle(out string reason)
        {
            reason="";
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
            if(meter)meter.ReadingChanged-=OnReading;
            meter=null;
            if(wire&&wire.IsDrawing&&ownedStart&&wire.StartTerminal==ownedStart)wire.CancelWire();
            if(ownVoice&&voice&&answer!=null&&voice.CurrentText==answer.Trim()&&voice.IsSpeaking)voice.StopVoice();
            if(visualStarted&&teaching){teaching.ClearLevelPresentation();visualStarted=false;}
            active=false;ready=false;ownedStart=null;ownVoice=false;
            if(SignalWireBuilder.AnyWireDrawing||(voice&&voice.IsSpeaking)){reason="Native wire or voice operation remains active; do not advance.";return false;}return true;
        }
        public override void EndIsolatedSession(){isolated=false;}
        void OnDestroy(){CancelAndConfirmIdle(out _);}
    }
}
#endif
