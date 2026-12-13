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
using AAAUI.VFX;

namespace ProjectSpark.CinematicOmega
{
    [Serializable] public sealed class OmegaWireStep { public string fromId, toId; }
    [Serializable] public sealed class OmegaWireRecipe
    {
        public string levelId, levelRevision, capturedUtc;
        public int initialConnections;
        public OmegaWireStep[] steps;
    }
    public static class OmegaNativeSafety
    {
        public static string ProjectRoot => Path.GetFullPath(Path.GetDirectoryName(Application.dataPath));
        public static string RecipeRoot => Path.Combine(ProjectRoot,"CinematicOmegaRecipes");
        public static string RecipePath(string id) => Path.Combine(RecipeRoot,OmegaIO.Safe(id)+"_"+OmegaIO.Hash(id)+".json");
        public static bool IsIsolated(out string reason)
        {
            if (!Application.isPlaying) {reason="Enter Play Mode first.";return false;}
            if (string.Equals(ProjectRoot,@"D:\Project_Spark_Master_Project\Project_Spark",StringComparison.OrdinalIgnoreCase)) {reason="Original project is prohibited. Use disposable clone.";return false;}
            if (!Application.productName.EndsWith("-OMEGA-SANDBOX",StringComparison.Ordinal)) {reason="Clone must have a distinct Product Name ending -OMEGA-SANDBOX.";return false;}
            if (Environment.GetEnvironmentVariable("SPARK_OMEGA_ISOLATED")!="YES" ||
                !SamePath(Environment.GetEnvironmentVariable("SPARK_OMEGA_PROJECT"),ProjectRoot) ||
                !SamePath(Environment.GetEnvironmentVariable("SPARK_OMEGA_SAVE_ROOT"),Application.persistentDataPath) ||
                Application.companyName!="Project Spark Cinematic QA")
            {reason="Launch the offline clone with its own verified project and save paths using Start-IsolatedProduction.ps1.";return false;}
            reason="Dedicated Cinematic QA project and Unity save scope verified.";return true;
        }
        static bool SamePath(string expected,string actual) => !string.IsNullOrWhiteSpace(expected) &&
            string.Equals(Path.GetFullPath(expected).TrimEnd(Path.DirectorySeparatorChar),
                Path.GetFullPath(actual).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase);
        public static T Unique<T>() where T:MonoBehaviour
        {
            T found=null;
            foreach(var obj in UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))
            { if(!obj.isActiveAndEnabled)continue;if(found)throw new InvalidOperationException("Multiple active "+typeof(T).Name+" instances; cannot safely choose.");found=obj; }
            if(!found)throw new InvalidOperationException("No active "+typeof(T).Name+" found.");return found;
        }
        public static string Revision(LevelGamePlayManager m,SparkLevelDefinition level)
        {
            if(!m||!m.LayoutLoader||!level)return "";
            var prefab=m.LayoutLoader.GetAuthoredPrefab(level);
            string a=AssetDatabase.GetAssetPath(level),b=AssetDatabase.GetAssetPath(prefab);
            if(string.IsNullOrEmpty(a)||string.IsNullOrEmpty(b))return "";
            return OmegaIO.Hash(AssetDatabase.GetAssetDependencyHash(a)+"|"+AssetDatabase.GetAssetDependencyHash(b));
        }
        public static bool IndependentWorkActive()
        {
            foreach(var assessment in UnityEngine.Object.FindObjectsByType<SparkAILearningPathAssessment>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(assessment&&assessment.RequiresIndependentWork)return true;
            return false;
        }
        public static bool Ready(LevelGamePlayManager m) => m&&m.LayoutLoader&&m.LayoutLoader.ActiveLayout&&m.CircuitSystem&&m.ElectricalSolver&&m.LayoutLoader.ActiveBindings;
        public static bool AutoAdvanceOff(LevelGamePlayManager m)
        {
            var field=new SerializedObject(m).FindProperty("autoAdvanceOnCompletion");
            return field!=null&&!field.boolValue;
        }
    }
    public sealed class OmegaSparkNativeBridge : OmegaNativeBridge
    {
        // Only the native wire builder and read-only question controller are integrated.
        // No fabricated NEXUS calls, unlock overrides or forced objective completion.
        readonly Dictionary<string,int> indices=new Dictionary<string,int>(StringComparer.Ordinal);
        readonly Dictionary<string,string> questions=new Dictionary<string,string>(StringComparer.Ordinal);
        LevelGamePlayManager manager; SignalWireBuilder wire; SparkAIQuestionController ai; SparkAIVoiceController voice;
        SparkAIUnifiedAssistant assistant; SparkVisualTeachingManager teaching; SparkWorldAnnotationRenderer world;
        bool visualJob, visualStarted; int initialObjectives; Transform subject; SparkAILearningPathAssessment[] assessments;
        OmegaWireRecipe recipe; SparkLevelLayout layout; SparkLevelDefinition level; SparkTerminal ownedStart;
        string answer, prompt; bool isolated, active, questionJob, completionEvent, ownVoice, ready, questionSent, voiceObserved;
        int step, expectedConnections; float nextAction, began, finishedAt=-1;
        OmegaState state; string result="";
        public bool EnableDirectedAngles=true;
        public bool EnableQuestions=true;
        public override Camera DirectorCamera=>Camera.main;
        public Transform DirectorSubjectOverride;
        public override Transform DirectorTarget=>DirectorSubjectOverride?DirectorSubjectOverride:subject;
        public override bool CanOverrideCamera=>EnableDirectedAngles&&DirectorCamera&&DirectorTarget;
        public override bool IsCaptureReady=>ready;
        OmegaWireRecipe ReadRecipe(string id)
        {
            var path=OmegaNativeSafety.RecipePath(id);if(!File.Exists(path))return null;
            var r=OmegaIO.ReadJson<OmegaWireRecipe>(path);return r!=null&&r.levelId==id?r:null;
        }
        public override OmegaItem[] Discover()
        {
            manager=OmegaNativeSafety.Unique<LevelGamePlayManager>();indices.Clear();questions.Clear();
            var items=new List<OmegaItem>();
            foreach(int i in manager.GetCampaignLevelIndices())
            {
                var l=manager.GetLevel(i);if(!l||string.IsNullOrWhiteSpace(l.LevelId))continue;
                if(indices.ContainsKey(l.LevelId))throw new InvalidOperationException("Duplicate level ID: "+l.LevelId);
                indices.Add(l.LevelId,i);var rev=OmegaNativeSafety.Revision(manager,l);var r=ReadRecipe(l.LevelId);
                bool valid=!string.IsNullOrEmpty(rev)&&r!=null&&r.levelRevision==rev&&r.steps!=null&&r.steps.Length>0;
                var fingerprint=OmegaIO.Hash(rev+"|"+(r==null?"none":JsonUtility.ToJson(r))+"|native-v2");
                items.Add(new OmegaItem{id=l.LevelId,title=l.DisplayName,kind="level",revision=fingerprint,replayable=valid&&EnableDirectedAngles});
            }
            // Questions are a deliberately limited native AI demonstration, not registry discovery.
            if(EnableQuestions&&manager.ActiveLevel&&indices.ContainsKey(manager.ActiveLevel.LevelId))
            {
                string id=manager.ActiveLevel.LevelId;
                string[] prompts={"What is my current objective?","Explain the current circuit.","Explain Ohm's law.","draw this level in 2D","show this objective in 3D"};
                for(int i=0;i<prompts.Length;i++) { string key=id+"_question_"+(i+1);questions.Add(key,prompts[i]);items.Add(new OmegaItem{id=key,title=prompts[i],kind="ai",revision=OmegaIO.Hash(OmegaNativeSafety.Revision(manager,manager.ActiveLevel)+"|"+prompts[i]+"|native-v2"),replayable=false}); }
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
            if(!OmegaNativeSafety.AutoAdvanceOff(manager)||level.AutoAdvanceOnCompletion){reason="Disable automatic level advancement in disposable clone before recording.";return false;}
            string rev=OmegaNativeSafety.Revision(manager,level);
            if(string.IsNullOrEmpty(rev)){reason="Level definition or layout asset not resolved.";return false;}
            if(!questionJob)
            {
                recipe=ReadRecipe(level.LevelId);
                if(recipe==null||recipe.levelRevision!=rev||recipe.steps==null||recipe.steps.Length==0||recipe.steps.Length>1000){reason="No current approved wire recipe; record one from native gameplay.";return false;}
                if(item.revision!=OmegaIO.Hash(rev+"|"+JsonUtility.ToJson(recipe)+"|native-v2")){reason="Recipe or asset revision changed after planning.";return false;}
            }
            else if(item.revision!=OmegaIO.Hash(rev+"|"+prompt+"|native-v2")){reason="Question revision changed.";return false;}
            state=OmegaState.Running;result="";ready=false;completionEvent=false;questionSent=false;voiceObserved=false;ownVoice=false;answer=null;step=0;finishedAt=-1;ownedStart=null;
            active=true;manager.LevelCompleted+=OnCompleted;wire.TerminalWireConnected+=OnWire;
            if(questionJob&&!visualJob)ai.AnswerCreated+=OnAnswer;
            if(!(manager.ActiveLevel==level?manager.RestartLevel():manager.StartLevel(index))) {reason="Native level loader rejected start.";return false;}
            layout=manager.LayoutLoader.ActiveLayout;began=Time.realtimeSinceStartup;nextAction=began+1f;
            if(!OmegaNativeSafety.Ready(manager)||!layout||layout.LevelDefinition!=level){reason="Level layout not active after native start.";return false;}
            expectedConnections=manager.CircuitSystem.ConnectionCount;
            assessments=UnityEngine.Object.FindObjectsByType<SparkAILearningPathAssessment>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            initialObjectives=-1;subject=null;
            // V1 director uses direct renderer bounds. Prefer a real nontrivial layout mesh, not an invented target.
            float best=0f;
            foreach(var r in layout.GetComponentsInChildren<MeshRenderer>(false)) {if(!r.enabled)continue;float size=r.bounds.extents.magnitude;if(size>best&&size<20f){best=size;subject=r.transform;}}
            if(!questionJob&&expectedConnections!=recipe.initialConnections){reason="Initial connection count differs from recorded baseline.";return false;}
            OmegaMoments.Mark("native_level_started",level.LevelId);return true;
        }
        void OnCompleted(SparkLevelDefinition l){if(active&&l==level){completionEvent=true;OmegaMoments.Mark("native_level_completed",l.LevelId);}}
        void OnWire(SparkTerminal a,SparkTerminal b,SignalPath path){if(active)OmegaMoments.Mark("native_wire_connected",a.name+" -> "+b.name);}
        void OnAnswer(string a){if(active&&questionJob&&questionSent){answer=a;OmegaMoments.Mark("native_ai_answer",a);}}
        OmegaState Finish(OmegaState s,string e,out string evidence){state=s;result=e;evidence=e;return s;}
        public override bool IsCaptureSafe(out string reason)
        {
            reason="";
            if(!active||!manager||!wire||!OmegaNativeSafety.Ready(manager)||manager.ActiveLevel!=level||manager.LayoutLoader.ActiveLayout!=layout){reason="Level/layout/adapter changed.";return false;}
            if(SignalWireBuilder.AnyWireDrawing){reason="Another native wire drawing operation is active.";return false;}
            if(assessments!=null)foreach(var a in assessments)if(a&&a.RequiresIndependentWork){reason="Independent assessment activated.";return false;}
            if(manager.IsFailed||manager.SourceShorted||manager.TargetShorted||manager.Overloaded||manager.WrongConnection){reason="Native gameplay reports a fault: "+manager.LastFailureReason;return false;}
            if(manager.CircuitSystem.ConnectionCount!=expectedConnections){reason="Unexpected topology change / external action.";return false;}
            return true;
        }
        public override OmegaState PollNativeJob(out string evidence)
        {
            evidence=result;if(state!=OmegaState.Running)return state;
            if(!IsCaptureSafe(out var why))return Finish(OmegaState.Blocked,why,out evidence);
            float now=Time.realtimeSinceStartup;
            if(!manager.HasCurrentElectricalEvaluation){if(now-began>20f&&!ready)return Finish(OmegaState.Blocked,manager.DescribeElectricalEvaluationReadiness(),out evidence);return OmegaState.Running;}
            ready=true;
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
            if(manager)manager.LevelCompleted-=OnCompleted;if(wire)wire.TerminalWireConnected-=OnWire;if(ai)ai.AnswerCreated-=OnAnswer;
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
