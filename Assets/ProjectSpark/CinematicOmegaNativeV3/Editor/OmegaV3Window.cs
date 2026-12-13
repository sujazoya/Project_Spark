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
            EditorGUILayout.HelpBox("Automatic capture requires a current approved Engineering Control plan or a reviewed native replay. Unavailable levels remain visible as blocked.",MessageType.Info);
            using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying||OmegaRunner.Active)){
                first=Mathf.Max(1,EditorGUILayout.IntField("First level number",first));last=Mathf.Max(first,EditorGUILayout.IntField("Last level number",last));
                angles=EditorGUILayout.Toggle("Replay validated recipes at angles",angles);questions=EditorGUILayout.Toggle("Include native teaching demos",questions);
                if(GUILayout.Button("AUDIT ALL CAMPAIGN LEVELS"))Guard(Audit);
                if(GUILayout.Button("Import reviewed plan batch (JSON)"))Guard(Import);
                if(GUILayout.Button("Open Command Center for selected range",GUILayout.Height(34)))Guard(Attach);
            }
            if(GUILayout.Button("Open V3 plan library")){Directory.CreateDirectory(OmegaV3PlanLibrary.Root);EditorUtility.RevealInFinder(OmegaV3PlanLibrary.Root);}
            EditorGUILayout.LabelField("Discover the adapter in Command Center, then start Full Auto Production. Begin at 720p with the native angle.",EditorStyles.wordWrappedLabel);
        }
        void Guard(Action a){try{a();}catch(Exception e){status=e.Message;Debug.LogWarning("OMEGA V3: "+e.Message);}}
        void RequireIsolation(){if(!OmegaNativeSafety.IsIsolated(out var why))throw new InvalidOperationException(why);if(OmegaNativeSafety.IndependentWorkActive())throw new InvalidOperationException("Independent assessment active.");}
        Dictionary<string,string> Revisions(LevelGamePlayManager m){var d=new Dictionary<string,string>(StringComparer.Ordinal);foreach(int i in m.GetCampaignLevelIndices()){var l=m.GetLevel(i);if(l)d.Add(l.LevelId,OmegaNativeSafety.Revision(m,l));}return d;}
        void Audit(){
            var root=new GameObject("[OMEGA catalogue scan]"){hideFlags=HideFlags.HideAndDontSave};
            root.SetActive(false);
            try
            {
                var scan = root.AddComponent<OmegaSparkV3Bridge>();
                scan.FirstLevel=1;scan.LastLevel=130;scan.EnableQuestions=false;
                var items=scan.Discover();
                var lines=new List<string>{"Level ID | Name | Capture revision | Discovery result"};
                int blocked=0;
                foreach(var item in items)
                {
                    if(!string.IsNullOrEmpty(item.blockedReason))blocked++;
                    lines.Add($"{item.id} | {item.title} | {item.revision} | {item.blockedReason ?? "Candidate; live verification required"}");
                }
                Directory.CreateDirectory(OmegaV3PlanLibrary.Root);
                string path=Path.Combine(OmegaV3PlanLibrary.Root,"catalog_"+OmegaIO.NewId()+".txt");
                File.WriteAllLines(path,lines);
                status=$"{items.Length} levels, {blocked} blocked. {path}";
            }
            finally { DestroyImmediate(root); }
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
        void Attach()
        {
            RequireIsolation();
            var existing=UnityEngine.Object.FindObjectsByType<OmegaNativeBridge>(FindObjectsInactive.Exclude,FindObjectsSortMode.None);
            OmegaSparkV3Bridge bridge;
            if (existing.Length==1 && existing[0] is OmegaSparkV3Bridge current) bridge=current;
            else
            {
                if(existing.Length!=0)throw new InvalidOperationException("A different native adapter is already active.");
                var go=new GameObject("[OMEGA V3 Native - temporary]"){hideFlags=HideFlags.DontSave};
                UnityEngine.Object.DontDestroyOnLoad(go);
                bridge=go.AddComponent<OmegaSparkV3Bridge>();
            }
            bridge.FirstLevel=first;bridge.LastLevel=last;bridge.EnableDirectedAngles=angles;bridge.EnableQuestions=questions;
            status="Selected range is ready for discovery.";
            Editor.OmegaWindow.Open();
        }
    }
}
#endif
