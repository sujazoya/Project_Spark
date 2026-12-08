using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
namespace ProjectSpark.GlobalServices.PlayerUniverse
{
    public sealed class SparkUniverseEditor : EditorWindow
    {
        const string SettingsPath = "Assets/ProjectSpark/GlobalServices/PlayerUniverse/Resources/SparkUniverseSettings.asset";
        static string ReportRoot => Path.GetFullPath(Path.Combine(Application.dataPath,"../Reports/SparkGlobalServices/PlayerUniverse"));
        static string SandboxRoot => Path.GetFullPath(Path.Combine(Application.dataPath,"../Library/SparkGlobalServices/PlayerUniverseV3"));
        static readonly string[] Names = {"LevelGamePlayManager","SparkLevelProgression","SparkLevelSelector","SparkCampaignDefinition","SparkBoardCheckpointStore","SparkAITeachingSessionSaveResume","SparkAIStudentProgressCenter","SparkAIConceptProgression","SparkIdentityManager","SparkGlobalServicesManager"};
        static readonly string[] Boards = {"campaign_verified","circuit_accuracy","verified_time","measurement_precision","motherboard","independent_engineer","weekly_challenge"};
        SparkUniverseSettings settings;
        Vector2 scroll;
        int level=1;
        string status="No operations run";
        UniverseProgress profile;
        readonly string owner="editor-v3-sandbox";
        [MenuItem("Project Spark/Global Services/Player Universe V3")]
        public static void Open() => GetWindow<SparkUniverseEditor>("Spark Universe V3");
        void OnEnable() {settings=AssetDatabase.LoadAssetAtPath<SparkUniverseSettings>(SettingsPath);}
        void Run(Action action) {try {action();}catch(Exception ex){status=ex.GetType().Name+": "+ex.Message; Debug.LogException(ex);}}
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            var title=new GUIStyle(EditorStyles.boldLabel){fontSize=20}; title.normal.textColor=new Color(.35f,.85f,1f);
            EditorGUILayout.LabelField("SPARK // PLAYER UNIVERSE V3",title);
            EditorGUILayout.HelpBox("Development only. Sandbox achievements are not native evidence. No live score submissions, automatic cloud writes, native save migration or player builds.",MessageType.Info);
            if(GUILayout.Button("Create / locate settings")) Run(CreateSettings);
            if(settings!=null) EditorGUILayout.ObjectField("Settings",settings,typeof(SparkUniverseSettings),false);
            EditorGUILayout.LabelField("Firebase Firestore type",Detected("Firebase.Firestore.FirebaseFirestore").ToString());
            EditorGUILayout.LabelField("Play Games runtime type",Detected("GooglePlayGames.PlayGamesPlatform").ToString());
            EditorGUILayout.LabelField("Competitive submissions","BLOCKED — V4 required");
            if(GUILayout.Button("Run read-only native integration audit")) Run(Audit);
            if(GUILayout.Button("Export local achievement and leaderboard mapping CSVs")) Run(Export);
            if(GUILayout.Button("Run V3 self-tests")) Run(Tests);
            if(GUILayout.Button("Open reports folder")) {Directory.CreateDirectory(ReportRoot); EditorUtility.RevealInFinder(ReportRoot);}
            EditorGUILayout.Space(); EditorGUILayout.LabelField("ISOLATED LOCAL PROFILE",EditorStyles.boldLabel);
            if(GUILayout.Button("Load sandbox profile")) Run(()=> {profile=new UniverseStore(SandboxRoot,owner).Load();status="Loaded sandbox only";});
            level=EditorGUILayout.IntSlider("Simulated level",level,1,130);
            if(GUILayout.Button("Record simulated completion")) Run(()=> {
                var store=new UniverseStore(SandboxRoot,owner); var p=store.Load(); int before=p.revision;
                if(UniverseRules.AddCompletion(p,level)){store.Save(p,before);status="Simulated completion stored";}else status="Already completed or invalid";
                profile=p;
            });
            if(profile!=null){
                var catalog=UniverseRules.Catalog(); int count=catalog.Count(x=>x.IsUnlocked(profile));
                EditorGUILayout.LabelField("Completed",profile.completed.Count+" / 130");
                EditorGUILayout.LabelField("Achievements",count+" / "+catalog.Count);
                EditorGUILayout.LabelField("Revision",profile.revision.ToString());
                foreach(var a in catalog.Where(x=>x.IsUnlocked(profile))) EditorGUILayout.LabelField("UNLOCKED (simulation)",a.Name);
            }
            EditorGUILayout.HelpBox(status,MessageType.None);
            EditorGUILayout.EndScrollView();
        }
        void CreateSettings(){
            if(settings==null){Directory.CreateDirectory(Path.Combine(Application.dataPath,"ProjectSpark/GlobalServices/PlayerUniverse/Resources"));AssetDatabase.Refresh();settings=AssetDatabase.LoadAssetAtPath<SparkUniverseSettings>(SettingsPath);if(settings==null){settings=CreateInstance<SparkUniverseSettings>();AssetDatabase.CreateAsset(settings,SettingsPath);AssetDatabase.SaveAssets();}}
            Selection.activeObject=settings; status="Settings located; staging remains opt-in";
        }
        static bool Detected(string type) => AppDomain.CurrentDomain.GetAssemblies().Any(a=>a.GetType(type,false)!=null);
        static string Csv(string s)=>"\""+(s??"").Replace("\"","\"\"")+"\"";
        void Audit(){
            Directory.CreateDirectory(ReportRoot);var lines=new List<string>{"Class,AssetPath,SourceExportRequested"};
            var paths=AssetDatabase.FindAssets("t:MonoScript").Select(AssetDatabase.GUIDToAssetPath).Where(p=>p.StartsWith("Assets/",StringComparison.Ordinal)).ToArray();
            foreach(string name in Names){var matches=paths.Where(p=>Path.GetFileNameWithoutExtension(p)==name).ToArray();if(matches.Length==0)lines.Add(Csv(name)+",,NOT FOUND");else foreach(string p in matches)lines.Add(Csv(name)+","+Csv(p)+",YES");}
            File.WriteAllLines(Path.Combine(ReportRoot,"NativeBindingCandidates.csv"),lines);
            var env=new[]{"Unity="+Application.unityVersion,"Package="+PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android),"Firestore="+Detected("Firebase.Firestore.FirebaseFirestore"),"PlayGames="+Detected("GooglePlayGames.PlayGamesPlatform"),"Identity="+Detected("ProjectSpark.GlobalServices.Identity.SparkIdentityManager"),"NativeBinding=NOT IMPLEMENTED","CompetitiveSubmissions=BLOCKED"};
            File.WriteAllLines(Path.Combine(ReportRoot,"UniverseEnvironment.txt"),env);status="Read-only source-path audit complete";
        }
        void Export(){Directory.CreateDirectory(ReportRoot);var lines=new List<string>{"InternalId,Name,Description,PlayGamesId,PublishStatus"}; foreach(var a in UniverseRules.Catalog())lines.Add(Csv(a.Id)+","+Csv(a.Name)+","+Csv(a.Description)+",,NATIVE_BINDING_PENDING");File.WriteAllLines(Path.Combine(ReportRoot,"AchievementMapping.csv"),lines);File.WriteAllLines(Path.Combine(ReportRoot,"LeaderboardMapping.csv"),new[]{"InternalId,PlayGamesId,Status"}.Concat(Boards.Select(b=>b+",,SERVER_VERIFICATION_REQUIRED")));status="Mapping templates exported; external IDs blank";}
        void Tests(){Directory.CreateDirectory(ReportRoot);var result=new List<string>();int pass=0,fail=0;void Check(string name,Action test){try{test();result.Add("PASS "+name);pass++;}catch(Exception ex){result.Add("FAIL "+name+" "+ex.GetType().Name+": "+ex.Message);fail++;}}
            void Assert(bool yes){if(!yes)throw new Exception("Assertion failed");}
            void Reject(Action a){try{a();}catch(Exception){return;}throw new Exception("Expected rejection");}
            UniverseProgress New()=>new UniverseProgress{owner="test-user"};
            Check("139 unique catalog IDs",()=>{var c=UniverseRules.Catalog();Assert(c.Count==139&&c.Select(x=>x.Id).Distinct().Count()==139);});
            Check("valid completion increments revision",()=>{var p=New();Assert(UniverseRules.AddCompletion(p,1)&&p.revision==1);});
            Check("duplicate rejected",()=>{var p=New();UniverseRules.AddCompletion(p,1);Assert(!UniverseRules.AddCompletion(p,1)&&p.revision==1);});
            Check("level bounds",()=>{var p=New();Assert(!UniverseRules.AddCompletion(p,0)&&!UniverseRules.AddCompletion(p,131));});
            Check("duplicate payload rejected",()=>{var p=New();p.completed.AddRange(new[]{1,1});Assert(!UniverseRules.Valid(p));});
            Check("unknown schema rejected",()=>{var p=New();p.schema=2;Assert(!UniverseRules.Valid(p));});
            Check("checksum roundtrip",()=>{var p=New();UniverseRules.AddCompletion(p,7);Assert(UniverseRules.Decode(UniverseRules.Encode(p),p.owner).completed.Contains(7));});
            Check("wrong account rejected",()=>Reject(()=>UniverseRules.Decode(UniverseRules.Encode(New()),"other")));
            Check("corrupt checksum rejected",()=>{var e=JsonUtility.FromJson<UniverseEnvelope>(UniverseRules.Encode(New()));e.sha256="bad";Reject(()=>UniverseRules.Decode(JsonUtility.ToJson(e),"test-user"));});
            Check("achievement derived from levels",()=>{var p=New();UniverseRules.AddCompletion(p,120);Assert(UniverseRules.Catalog().Single(a=>a.Id=="motherboard_master_120").IsUnlocked(p));});
            Check("revision conflict blocked",()=>Assert(!UniverseRules.CanReplace(1,2)&&UniverseRules.CanReplace(2,2)&&!UniverseRules.CanReplace(-1,-1)));
            Check("competitive gate closed",()=>Assert(!UniverseGate.CompetitiveSubmissionAllowed));
            Check("Editor cloud gate closed",()=>Assert(!UniverseGate.Staging(settings)));
            string temp=Path.Combine(Path.GetTempPath(),"SparkV3Test_"+Guid.NewGuid().ToString("N"));
            try{
                Check("local persistence and stale rejection",()=>{var s=new UniverseStore(temp,"test-user");var p=s.Load();UniverseRules.AddCompletion(p,1);s.Save(p,0);Assert(s.Load().revision==1);Reject(()=>s.Save(p,0));});
                Check("local backup and owner separation",()=>{var s=new UniverseStore(temp,"test-user");var p=s.Load();UniverseRules.AddCompletion(p,2);s.Save(p,1);Assert(s.ReadBackup().revision==1&&new UniverseStore(temp,"other").Load().revision==0);});
            }finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
            result.Add("TOTAL "+pass+" passed, "+fail+" failed");File.WriteAllLines(Path.Combine(ReportRoot,"UniverseTests.txt"),result);status=result.Last();
        }
    }
}
