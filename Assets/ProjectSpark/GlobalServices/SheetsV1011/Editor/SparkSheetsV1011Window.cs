#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
namespace ProjectSpark.GlobalServices.SheetsV1011 {
    public sealed class SparkSheetsV1011Window : EditorWindow {
        [Serializable] sealed class Check { public string name; public bool passed; }
        [Serializable] sealed class Report { public string schema="spark.sheets.tests.v1011",authority="ISOLATED_SYNTHETIC_ONLY",production="BLOCKED",transport="MANUAL_ONLY",generatedUtc,status;public int total,passed; public Check[] checks; }
        [Serializable] sealed class Evidence { public string schema="spark.sheets.queue.v1011",authority="EDITOR_LOCAL_ONLY",production="BLOCKED",transport="MANUAL_ONLY",generatedUtc,batchId,status,csvSha256;public int rows; }
        static string Root=>Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        static string Reports=>Path.Combine(Root,"Reports/SparkGlobalServices");
        static string Output=>Path.Combine(Reports,"SheetsV1011");
        static string Queue=>Path.Combine(Output,"Queue");
        SheetBatch preview; string message="Export a Master Handler snapshot, then preview it here.";bool auto;double next;Vector2 scroll;
        [MenuItem("Project Spark/Global Services/Google Sheets V10.11")]
        static void Open()=>GetWindow<SparkSheetsV1011Window>("Spark Sheets V10.11");
        void OnEnable(){EditorApplication.update+=Tick;}
        void OnDisable(){EditorApplication.update-=Tick;}
        void Tick(){if(auto&&EditorApplication.timeSinceStartup>=next){Refresh();Repaint();}}
        void Refresh(){next=EditorApplication.timeSinceStartup+15;try{preview=SheetsV1011Core.Project(SheetsV1011Core.ReadLatest(Path.Combine(Reports,"MasterHandlerV1010")));message="Validated local preview. No data transmitted.";}catch(Exception e){preview=null;message="Preview denied: "+e.GetType().Name+" — "+e.Message;}}
        void OnGUI(){scroll=EditorGUILayout.BeginScrollView(scroll);
            var heading=new GUIStyle(EditorStyles.boldLabel){fontSize=18};heading.normal.textColor=new Color(.35f,.8f,.9f);GUILayout.Label("SPARK // GOOGLE SHEETS V10.11",heading);
            EditorGUILayout.HelpBox("Local diagnostic export only. No SDK calls, credentials, player records or network delivery. Google Sheets import requires a separate explicit user action.",MessageType.Info);
            auto=EditorGUILayout.ToggleLeft("Auto-refresh latest exported snapshot (15s; preview only)",auto);
            if(GUILayout.Button("Preview latest Master Handler evidence"))Refresh();
            if(preview!=null){EditorGUILayout.LabelField("Validated rows",preview.Rows.ToString());EditorGUILayout.SelectableLabel(preview.Id,EditorStyles.textField,GUILayout.Height(20));EditorGUILayout.LabelField("Transport","MANUAL_ONLY");}
            using(new EditorGUI.DisabledScope(preview==null||EditorApplication.isPlayingOrWillChangePlaymode)){
                if(GUILayout.Button("Queue reviewed CSV (local only)")){var reviewed=preview;try{var newest=SheetsV1011Core.Project(SheetsV1011Core.ReadLatest(Path.Combine(Reports,"MasterHandlerV1010")));if(newest.Id!=reviewed.Id){preview=newest;message="Snapshot changed. Review the new preview before queuing.";}else if(EditorUtility.DisplayDialog("Queue diagnostic export?","Write the reviewed allowlisted CSV locally. Nothing is uploaded.","Queue","Cancel")){string status=SheetsV1011Core.Enqueue(Queue,reviewed);Write("QueueEvidence",JsonUtility.ToJson(new Evidence{generatedUtc=DateTime.UtcNow.ToString("O"),batchId=reviewed.Id,status=status,rows=reviewed.Rows,csvSha256=SheetsV1011Core.Hash(reviewed.Csv)},true));message=status;}}catch(Exception e){message="Queue denied: "+e.GetType().Name+" — "+e.Message;}}
            }
            if(GUILayout.Button("Run isolated Sheets export tests"))Tests();
            if(GUILayout.Button("Open local queue folder")){Directory.CreateDirectory(Queue);EditorUtility.RevealInFinder(Queue);}
            if(GUILayout.Button("Open Sheets reports")){Directory.CreateDirectory(Output);EditorUtility.RevealInFinder(Output);}
            EditorGUILayout.HelpBox(message,MessageType.None);EditorGUILayout.EndScrollView();}
        static void Write(string prefix,string json){Directory.CreateDirectory(Output);File.WriteAllText(Path.Combine(Output,prefix+"_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,8)+".json"),json,new UTF8Encoding(false));}
        void Tests(){var tests=new List<Check>();void Test(string name,Func<bool> run){bool ok=false;try{ok=run();}catch(Exception){}tests.Add(new Check{name=name,passed=ok});}
            bool Denied(Action<SheetSnapshot> change){var s=SheetsV1011Core.Fixture();change(s);try{SheetsV1011Core.Project(s);return false;}catch(InvalidDataException){return true;}}
            var sample=SheetsV1011Core.Fixture();var b=SheetsV1011Core.Project(sample);
            Test("52 allowlisted rows",()=>b.Rows==52&&SheetsV1011Core.ValidBatch(b.Id,b.Csv));
            Test("Stable batch ID",()=>SheetsV1011Core.Project(sample).Id==b.Id);
            Test("UTC Z accepted",()=>{var s=SheetsV1011Core.Fixture();s.generatedUtc="2026-12-10T21:21:53.0053573Z";return SheetsV1011Core.Project(s).Id==b.Id;});
            Test("New timestamp changes ID",()=>{var s=SheetsV1011Core.Fixture();s.generatedUtc="2026-12-10T21:21:54.0053573Z";return SheetsV1011Core.Project(s).Id!=b.Id;});
            Test("Wrong authority denied",()=>Denied(s=>s.authority="LIVE"));
            Test("Production denied",()=>Denied(s=>s.production="READY"));
            Test("Guardian open denied",()=>Denied(s=>s.guardianGatesClosed=false));
            Test("Wrong package denied",()=>Denied(s=>s.package="other"));
            Test("Compilation failure denied",()=>Denied(s=>s.compilationFailed=true));
            Test("Duplicate service denied",()=>Denied(s=>s.services[1].id=s.services[0].id));
            Test("Unknown formula-like service denied",()=>Denied(s=>s.services[0].id="=1+1"));
            Test("Mock disallowed service denied",()=>Denied(s=>s.services[4].observedState="MOCK_ONLY"));
            Test("Duplicate evidence denied",()=>Denied(s=>s.evidence[1].module=s.evidence[0].module));
            Test("False pass count denied",()=>Denied(s=>s.evidence[0].passed=1));
            Test("Nonfinite FPS denied",()=>Denied(s=>s.fps=float.NaN));
            Test("Unavailable FPS empty",()=>{var s=SheetsV1011Core.Fixture();s.frameCount=0;s.fps=0;return SheetsV1011Core.Project(s).Csv.Contains(",metric,fps,UNAVAILABLE,,,\n");});
            Test("Unknown report fields not exported",()=>{var json=JsonUtility.ToJson(sample);json=json.Insert(json.Length-1,",\"secret\":\"NEVER_EXPORT_ME\"");return !SheetsV1011Core.Project(JsonUtility.FromJson<SheetSnapshot>(json)).Csv.Contains("NEVER_EXPORT_ME");});
            Test("Tampered batch denied",()=>!SheetsV1011Core.ValidBatch(b.Id,b.Csv.Replace("MOCK_ONLY","DISABLED")));
            string dir=Path.Combine(Path.GetTempPath(),"SparkSheetsV1011_"+Guid.NewGuid().ToString("N"));
            try{Test("Local queue write",()=>SheetsV1011Core.Enqueue(dir,b)=="QUEUED_LOCAL");Test("Duplicate queue no overwrite",()=>SheetsV1011Core.Enqueue(dir,b)=="ALREADY_QUEUED"&&Directory.GetFiles(dir,"b_*.csv").Length==1);Test("Existing corruption not overwritten",()=>{string path=Path.Combine(dir,b.Id+".csv");File.WriteAllText(path,"corrupt");try{SheetsV1011Core.Enqueue(dir,b);return false;}catch(IOException){return File.ReadAllText(path)=="corrupt";}});}
            finally{try{if(Directory.Exists(dir))Directory.Delete(dir,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
            int passed=0;foreach(var t in tests)if(t.passed)passed++;try{Write("SheetsTests",JsonUtility.ToJson(new Report{generatedUtc=DateTime.UtcNow.ToString("O"),status=passed==tests.Count?"PASS":"FAIL",total=tests.Count,passed=passed,checks=tests.ToArray()},true));message="Sheets tests: "+passed+"/"+tests.Count;}catch(Exception e){message="Test report write failed: "+e.GetType().Name;}
        }
    }
}
#endif
