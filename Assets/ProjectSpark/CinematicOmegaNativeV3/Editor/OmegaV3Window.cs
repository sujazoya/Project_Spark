#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using ProjectSpark.Gameplay;
namespace ProjectSpark.CinematicOmega
{
    public sealed class OmegaV3Window:EditorWindow
    {
        string status="Enter Play Mode in the isolated offline clone. Audit first.";
        int first=1,last=1;bool angles,questions;
        [MenuItem("Project Spark/Cinematic OMEGA/V3 Autonomous Intelligence")]
        static void Open()=>GetWindow<OmegaV3Window>("OMEGA V3");
        void OnGUI(){
            EditorGUILayout.LabelField("CINEMATIC OMEGA // AUTONOMOUS INTELLIGENCE",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(status,MessageType.Info);
            EditorGUILayout.HelpBox("Level 1 typed rule is a candidate, not a certified solution. Other levels need current authored or recorded native plans. Never run in original project.",MessageType.Warning);
            using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying||OmegaRunner.Active)){
                first=Mathf.Max(1,EditorGUILayout.IntField("First level number",first));last=Mathf.Max(first,EditorGUILayout.IntField("Last level number",last));
                angles=EditorGUILayout.Toggle("Replay validated recipes at angles",angles);questions=EditorGUILayout.Toggle("Include native teaching demos",questions);
                if(GUILayout.Button("AUDIT ALL CAMPAIGN LEVELS"))Guard(Audit);
                if(GUILayout.Button("Import reviewed plan batch (JSON)"))Guard(Import);
                if(GUILayout.Button("Create V3 adapter for selected range",GUILayout.Height(34)))Guard(Attach);
            }
            if(GUILayout.Button("Open V3 plan library")){Directory.CreateDirectory(OmegaV3PlanLibrary.Root);EditorUtility.RevealInFinder(OmegaV3PlanLibrary.Root);}
            EditorGUILayout.LabelField("Then Command Center > Discover live adapter > Start Full Auto Production. Use native angle for first trial.",EditorStyles.wordWrappedLabel);
        }
        void Guard(Action a){try{a();}catch(Exception e){status=e.Message;Debug.LogWarning("OMEGA V3: "+e.Message);}}
        void RequireIsolation(){if(!OmegaNativeSafety.IsIsolated(out var why))throw new InvalidOperationException(why);if(OmegaNativeSafety.IndependentWorkActive())throw new InvalidOperationException("Independent assessment active.");}
        Dictionary<string,string> Revisions(LevelGamePlayManager m){var d=new Dictionary<string,string>(StringComparer.Ordinal);foreach(int i in m.GetCampaignLevelIndices()){var l=m.GetLevel(i);if(l)d.Add(l.LevelId,OmegaNativeSafety.Revision(m,l));}return d;}
        void Audit(){
            var m=OmegaNativeSafety.Unique<LevelGamePlayManager>();var lines=new List<string>{"Level ID | Name | Access | Asset revision | Candidate readiness (not completion)"};int count=0,plan=0,rule=0;
            foreach(int i in m.GetCampaignLevelIndices()){
                var l=m.GetLevel(i);if(!l)continue;count++;var rev=OmegaNativeSafety.Revision(m,l);string p=OmegaV3PlanLibrary.PathFor(l.LevelId);if(!File.Exists(p))p=OmegaNativeSafety.RecipePath(l.LevelId);string readiness="BLOCKED: no approved current plan";
                if(File.Exists(p)){try{var r=OmegaIO.ReadJson<OmegaWireRecipe>(p);if(r!=null&&r.levelId==l.LevelId&&r.levelRevision==rev&&!string.IsNullOrEmpty(rev)&&r.steps!=null&&r.steps.Length>0&&r.steps.Length<=1000){readiness="CURRENT PLAN: native verification pending";plan++;}}catch(Exception e){readiness="BLOCKED: invalid plan: "+e.Message;}}
                if(readiness.StartsWith("BLOCKED",StringComparison.Ordinal)&&l.LevelNumber==1&&!string.IsNullOrEmpty(rev)){readiness="TYPED RULE CANDIDATE: live validation pending";rule++;}
                lines.Add(l.LevelId+" | "+l.DisplayName+" | "+(m.CanStartLevel(i)?"accessible":"locked")+" | "+rev+" | "+readiness);
            }
            Directory.CreateDirectory(OmegaV3PlanLibrary.Root);File.WriteAllLines(Path.Combine(OmegaV3PlanLibrary.Root,"catalog_v3.txt"),lines);status=$"{count} levels, {plan} current plans, {rule} typed-rule candidates. See catalog_v3.txt.";
        }
        void Import(){
            RequireIsolation();var m=OmegaNativeSafety.Unique<LevelGamePlayManager>();var revs=Revisions(m);
            string p=EditorUtility.OpenFilePanel("Reviewed exact-ID wire plans","","json");if(string.IsNullOrEmpty(p))return;
            var batch=OmegaIO.ReadJson<OmegaV3PlanBatch>(p);if(batch==null||batch.plans==null||batch.plans.Length<1||batch.plans.Length>1000)throw new IOException("Invalid batch.");
            var seen=new HashSet<string>(StringComparer.Ordinal);var written=new List<string>();
            foreach(var entry in batch.plans){if(entry==null||entry.recipe==null||string.IsNullOrEmpty(entry.recipe.levelId)||!revs.TryGetValue(entry.recipe.levelId,out var rev)||!seen.Add(entry.recipe.levelId))throw new IOException("Unknown or duplicate exact level ID.");string error=OmegaV3PlanLibrary.Validate(entry,rev);if(error!=null)throw new IOException(entry.recipe.levelId+": "+error);if(File.Exists(OmegaV3PlanLibrary.PathFor(entry.recipe.levelId)))throw new IOException("Refusing to overwrite existing imported plan: "+entry.recipe.levelId);}
            if(!EditorUtility.DisplayDialog("Reviewed plans","Import "+batch.plans.Length+" explicitly reviewed plans? Native execution and official objectives still must pass.","Import","Cancel"))return;
            try{foreach(var entry in batch.plans){string dest=OmegaV3PlanLibrary.PathFor(entry.recipe.levelId);if(File.Exists(dest))throw new IOException("Plan appeared during import.");OmegaIO.WriteJson(dest,entry.recipe);written.Add(dest);}}
            catch{foreach(var f in written)File.Delete(f);throw;}
            status="Imported "+written.Count+" candidate plans. Native replay certification pending.";
        }
        void Attach(){RequireIsolation();var existing=UnityEngine.Object.FindObjectsByType<OmegaNativeBridge>(FindObjectsInactive.Exclude,FindObjectsSortMode.None);if(existing.Length!=0)throw new InvalidOperationException("An adapter already exists. Restart Play Mode to remove temporary V2/V3 adapters.");var go=new GameObject("[OMEGA V3 Native - temporary]");go.hideFlags=HideFlags.DontSave;UnityEngine.Object.DontDestroyOnLoad(go);var b=go.AddComponent<OmegaSparkV3Bridge>();b.FirstLevel=first;b.LastLevel=last;b.EnableDirectedAngles=angles;b.EnableQuestions=questions;status="V3 adapter ready for selected range. Open Command Center and discover live adapter.";}
    }
}
#endif
