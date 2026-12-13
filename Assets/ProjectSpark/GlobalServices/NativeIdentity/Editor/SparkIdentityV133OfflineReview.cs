// Additive Editor-only source review; never grants staging or production authority.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using Newtonsoft.Json.Linq;
using ProjectSpark.GlobalServices.Identity;

namespace ProjectSpark.GlobalServices.NativeIdentity.EditorTools
{
    public sealed class SparkIdentityV133OfflineReview : EditorWindow
    {
        static readonly Dictionary<string,string> OriginalReviewPins = new Dictionary<string,string>(StringComparer.Ordinal) {
            {"Assets/ProjectSpark/GlobalServices/AbsoluteV13/Runtime/SparkV13RemoteClient.cs","aad4b8eb6628d9679b8c9d14c80b2bb2e2bc667b40b18a5452fd641bc4e87cf9"},
            {"Assets/ProjectSpark/GlobalServices/GuardianV105/Editor/SparkGuardianV105Window.cs","8a8daa43bb6b57de937a0062b115dd5f9360e01aeca661891d403071c5d1480f"},
            {"Assets/ProjectSpark/GlobalServices/GuardianV105/Runtime/SparkGuardianV105.cs","99fde2936305e0babfca10220d8047b98d9cf247d9e0b570d80a33b954e3d368"},
            {"Assets/ProjectSpark/GlobalServices/Identity/Runtime/SparkFirebasePlayGamesProvider.cs","a9ab0a93085151f34c2ef94e59640b1c9e08a5a69cd173afc6c1aadfed214896"},
            {"Assets/ProjectSpark/GlobalServices/Identity/Runtime/SparkIdentityManager.PlayGames.cs","b130e64cbe3bdc53b20828b856e26c08402627cf22cb73d6b2ab28ac0fa5195f"},
            {"Assets/ProjectSpark/GlobalServices/Identity/Runtime/SparkIdentityManager.cs","62b3865a8bdc1a3fcb7129dfce1d1d71ffa8db7458e29de07eaebcebd251098c"},
            {"Assets/ProjectSpark/GlobalServices/Identity/Runtime/SparkIdentitySettings.cs","a6a35a3e23d12699c8b2e0620a021059ffa4d4242facf5c71f86e80ec28751de"},
            {"Assets/ProjectSpark/GlobalServices/Identity/Runtime/SparkPlayGamesPending.cs","c862dfc6694c3650d95f23261c09beadcaf39146c95cbc98a790faf72142ad8a"},
            {"Assets/ProjectSpark/GlobalServices/Identity/Runtime/SparkPlayGamesResourceMap.cs","5a9b5c4b801b6a5465ff93de2953b36d3acd1a622319df58c3d2578efd35a477"},
            {"Assets/ProjectSpark/GlobalServices/NativeIdentity/Editor/SparkNativeIdentityWindow.cs","cfbdd27255e51e06771f5955edaa6c1f0850942ad0829de2f2881a335d525b54"},
            {"Assets/ProjectSpark/GlobalServices/NativeIdentity/Runtime/SparkNativeIdentityPanel.cs","6b42dfb65030e7041a7f89732beda25e21abd209c105de991b68d80ba4c1d645"},
            {"Assets/ProjectSpark/GlobalServices/NativeIdentity/Runtime/SparkNativeIdentityPolicy.cs","1c5ca7faba70a08019d5f647ce5644e327fcf73f1bcf026e549315407a0ba28a"},
            {"Assets/ProjectSpark/GlobalServices/Runtime/SparkGlobalServicesSettings.cs","32e4ef93d849a8eae261a26a8103f4cfeb99283c10deeef08e1c343faf002e10"},
        };
        // V13.3 reviewed export remains above. These overrides record the scoped staging gate repair
        // and cover the legacy gate and Guardian policy reached by the repaired callers.
        static readonly Dictionary<string,string> CurrentReviewPins = new Dictionary<string,string>(OriginalReviewPins, StringComparer.Ordinal) {
            ["Assets/ProjectSpark/GlobalServices/AbsoluteV13/Runtime/SparkV13RemoteClient.cs"]="48eb216ff971bd60899ffc9ed28b5d48522733c6ebf8e201a9969902288843dd",
            ["Assets/ProjectSpark/GlobalServices/GuardianV105/Runtime/SparkGuardianV105.cs"]="6f74304db073c322401d05d9da05a997504a75ebd60895b8c096444a31d7d074",
            ["Assets/ProjectSpark/GlobalServices/GuardianV105/Runtime/GuardianV105Policy.cs"]="cda2b596fbbabb15c8c83f542ecdc1e5449578fb38c86dc0f5bf0ebf8b7013b6",
            ["Assets/ProjectSpark/GlobalServices/Identity/Runtime/SparkFirebasePlayGamesProvider.cs"]="5448e24b50f5a3cda15f567e50b6a7c8937fc7908352e865ba9e895f2abe3b9f",
            ["Assets/ProjectSpark/GlobalServices/Identity/Runtime/SparkIdentityManager.cs"]="3a78075f946b9d95f279da00e1449e4335a244077796df06c0387cf1be5793a6",
            ["Assets/ProjectSpark/GlobalServices/Identity/Runtime/SparkIdentitySettings.cs"]="b6c34237aadde492d566c5b98fe0854a8a0f3b3bd733e1d31f42b928974e45c3",
            ["Assets/ProjectSpark/GlobalServices/Identity/Editor/SparkIdentityEditor.cs"]="613dc0751d38b08689e3872fe69d80bbe88bb6ce75f7dab0e4ce2c0976dc7c8f",
            ["Assets/ProjectSpark/GlobalServices/NativeIdentity/Editor/SparkNativeIdentityWindow.cs"]="5075a3ae469ea2816223d301354e130cfe07ed2bf66d5b602e612a697c20957d",
            ["Assets/ProjectSpark/GlobalServices/NativeIdentity/Runtime/SparkNativeIdentityPolicy.cs"]="560884a0301accb04a20b70eb0a57c85e87a183ee402b9b1ee4649764f1bb36a",
        };
        static readonly Dictionary<string,string> Official = new Dictionary<string,string>(StringComparer.Ordinal) {
            {"achievements/level_001","CgkIw_2b_fANEAIQRA"},
            {"achievements/level_002","CgkIw_2b_fANEAIQZg"},
            {"achievements/level_003","CgkIw_2b_fANEAIQWw"},
            {"achievements/level_004","CgkIw_2b_fANEAIQZw"},
            {"achievements/level_005","CgkIw_2b_fANEAIQOQ"},
            {"achievements/level_006","CgkIw_2b_fANEAIQRQ"},
            {"achievements/level_007","CgkIw_2b_fANEAIQEg"},
            {"achievements/level_008","CgkIw_2b_fANEAIQhgE"},
            {"achievements/level_009","CgkIw_2b_fANEAIQXQ"},
            {"achievements/level_010","CgkIw_2b_fANEAIQZA"},
            {"achievements/level_011","CgkIw_2b_fANEAIQIw"},
            {"achievements/level_012","CgkIw_2b_fANEAIQfw"},
            {"achievements/level_013","CgkIw_2b_fANEAIQJg"},
            {"achievements/level_014","CgkIw_2b_fANEAIQVQ"},
            {"achievements/level_015","CgkIw_2b_fANEAIQEw"},
            {"achievements/level_016","CgkIw_2b_fANEAIQVg"},
            {"achievements/level_017","CgkIw_2b_fANEAIQPA"},
            {"achievements/level_018","CgkIw_2b_fANEAIQXw"},
            {"achievements/level_019","CgkIw_2b_fANEAIQfA"},
            {"achievements/level_020","CgkIw_2b_fANEAIQgAE"},
            {"achievements/level_021","CgkIw_2b_fANEAIQZQ"},
            {"achievements/level_022","CgkIw_2b_fANEAIQGQ"},
            {"achievements/level_023","CgkIw_2b_fANEAIQUQ"},
            {"achievements/level_024","CgkIw_2b_fANEAIQPQ"},
            {"achievements/level_025","CgkIw_2b_fANEAIQBA"},
            {"achievements/level_026","CgkIw_2b_fANEAIQHA"},
            {"achievements/level_027","CgkIw_2b_fANEAIQBg"},
            {"achievements/level_028","CgkIw_2b_fANEAIQbA"},
            {"achievements/level_029","CgkIw_2b_fANEAIQNA"},
            {"achievements/level_030","CgkIw_2b_fANEAIQFw"},
            {"achievements/level_031","CgkIw_2b_fANEAIQdQ"},
            {"achievements/level_032","CgkIw_2b_fANEAIQEQ"},
            {"achievements/level_033","CgkIw_2b_fANEAIQfg"},
            {"achievements/level_034","CgkIw_2b_fANEAIQJw"},
            {"achievements/level_035","CgkIw_2b_fANEAIQVw"},
            {"achievements/level_036","CgkIw_2b_fANEAIQMw"},
            {"achievements/level_037","CgkIw_2b_fANEAIQbw"},
            {"achievements/level_038","CgkIw_2b_fANEAIQcA"},
            {"achievements/level_039","CgkIw_2b_fANEAIQNg"},
            {"achievements/level_040","CgkIw_2b_fANEAIQGg"},
            {"achievements/level_041","CgkIw_2b_fANEAIQPg"},
            {"achievements/level_042","CgkIw_2b_fANEAIQew"},
            {"achievements/level_043","CgkIw_2b_fANEAIQLw"},
            {"achievements/level_044","CgkIw_2b_fANEAIQeQ"},
            {"achievements/level_045","CgkIw_2b_fANEAIQdg"},
            {"achievements/level_046","CgkIw_2b_fANEAIQKQ"},
            {"achievements/level_047","CgkIw_2b_fANEAIQOg"},
            {"achievements/level_048","CgkIw_2b_fANEAIQDQ"},
            {"achievements/level_049","CgkIw_2b_fANEAIQXg"},
            {"achievements/level_050","CgkIw_2b_fANEAIQTw"},
            {"achievements/level_051","CgkIw_2b_fANEAIQQg"},
            {"achievements/level_052","CgkIw_2b_fANEAIQEA"},
            {"achievements/level_053","CgkIw_2b_fANEAIQhwE"},
            {"achievements/level_054","CgkIw_2b_fANEAIQgQE"},
            {"achievements/level_055","CgkIw_2b_fANEAIQLQ"},
            {"achievements/level_056","CgkIw_2b_fANEAIQIg"},
            {"achievements/level_057","CgkIw_2b_fANEAIQFg"},
            {"achievements/level_058","CgkIw_2b_fANEAIQKg"},
            {"achievements/level_059","CgkIw_2b_fANEAIQFA"},
            {"achievements/level_060","CgkIw_2b_fANEAIQTA"},
            {"achievements/level_061","CgkIw_2b_fANEAIQMA"},
            {"achievements/level_062","CgkIw_2b_fANEAIQSQ"},
            {"achievements/level_063","CgkIw_2b_fANEAIQHQ"},
            {"achievements/level_064","CgkIw_2b_fANEAIQAw"},
            {"achievements/level_065","CgkIw_2b_fANEAIQigE"},
            {"achievements/level_066","CgkIw_2b_fANEAIQMQ"},
            {"achievements/level_067","CgkIw_2b_fANEAIQYw"},
            {"achievements/level_068","CgkIw_2b_fANEAIQYQ"},
            {"achievements/level_069","CgkIw_2b_fANEAIQSA"},
            {"achievements/level_070","CgkIw_2b_fANEAIQUw"},
            {"achievements/level_071","CgkIw_2b_fANEAIQag"},
            {"achievements/level_072","CgkIw_2b_fANEAIQaw"},
            {"achievements/level_073","CgkIw_2b_fANEAIQMg"},
            {"achievements/level_074","CgkIw_2b_fANEAIQCA"},
            {"achievements/level_075","CgkIw_2b_fANEAIQbg"},
            {"achievements/level_076","CgkIw_2b_fANEAIQUg"},
            {"achievements/level_077","CgkIw_2b_fANEAIQVA"},
            {"achievements/level_078","CgkIw_2b_fANEAIQcw"},
            {"achievements/level_079","CgkIw_2b_fANEAIQNQ"},
            {"achievements/level_080","CgkIw_2b_fANEAIQIQ"},
            {"achievements/level_081","CgkIw_2b_fANEAIQggE"},
            {"achievements/level_082","CgkIw_2b_fANEAIQWA"},
            {"achievements/level_083","CgkIw_2b_fANEAIQeg"},
            {"achievements/level_084","CgkIw_2b_fANEAIQgwE"},
            {"achievements/level_085","CgkIw_2b_fANEAIQCQ"},
            {"achievements/level_086","CgkIw_2b_fANEAIQJA"},
            {"achievements/level_087","CgkIw_2b_fANEAIQKw"},
            {"achievements/level_088","CgkIw_2b_fANEAIQLA"},
            {"achievements/level_089","CgkIw_2b_fANEAIQHw"},
            {"achievements/level_090","CgkIw_2b_fANEAIQDg"},
            {"achievements/level_091","CgkIw_2b_fANEAIQTQ"},
            {"achievements/level_092","CgkIw_2b_fANEAIQBQ"},
            {"achievements/level_093","CgkIw_2b_fANEAIQiAE"},
            {"achievements/level_094","CgkIw_2b_fANEAIQWQ"},
            {"achievements/level_095","CgkIw_2b_fANEAIQQw"},
            {"achievements/level_096","CgkIw_2b_fANEAIQKA"},
            {"achievements/level_097","CgkIw_2b_fANEAIQTg"},
            {"achievements/level_098","CgkIw_2b_fANEAIQLg"},
            {"achievements/level_099","CgkIw_2b_fANEAIQaA"},
            {"achievements/level_100","CgkIw_2b_fANEAIQPw"},
            {"achievements/level_101","CgkIw_2b_fANEAIQBw"},
            {"achievements/level_102","CgkIw_2b_fANEAIQCg"},
            {"achievements/level_103","CgkIw_2b_fANEAIQGA"},
            {"achievements/level_104","CgkIw_2b_fANEAIQaQ"},
            {"achievements/level_105","CgkIw_2b_fANEAIQWg"},
            {"achievements/level_106","CgkIw_2b_fANEAIQQA"},
            {"achievements/level_107","CgkIw_2b_fANEAIQNw"},
            {"achievements/level_108","CgkIw_2b_fANEAIQcQ"},
            {"achievements/level_109","CgkIw_2b_fANEAIQOA"},
            {"achievements/level_110","CgkIw_2b_fANEAIQYA"},
            {"achievements/level_111","CgkIw_2b_fANEAIQhAE"},
            {"achievements/level_112","CgkIw_2b_fANEAIQIA"},
            {"achievements/level_113","CgkIw_2b_fANEAIQUA"},
            {"achievements/level_114","CgkIw_2b_fANEAIQhQE"},
            {"achievements/level_115","CgkIw_2b_fANEAIQQQ"},
            {"achievements/level_116","CgkIw_2b_fANEAIQfQ"},
            {"achievements/level_117","CgkIw_2b_fANEAIQGw"},
            {"achievements/level_118","CgkIw_2b_fANEAIQSg"},
            {"achievements/level_119","CgkIw_2b_fANEAIQXA"},
            {"achievements/level_120","CgkIw_2b_fANEAIQDw"},
            {"achievements/level_121","CgkIw_2b_fANEAIQAQ"},
            {"achievements/level_122","CgkIw_2b_fANEAIQiQE"},
            {"achievements/level_123","CgkIw_2b_fANEAIQCw"},
            {"achievements/level_124","CgkIw_2b_fANEAIQSw"},
            {"achievements/level_125","CgkIw_2b_fANEAIQcg"},
            {"achievements/level_126","CgkIw_2b_fANEAIQFQ"},
            {"achievements/level_127","CgkIw_2b_fANEAIQHg"},
            {"achievements/level_128","CgkIw_2b_fANEAIQAg"},
            {"achievements/level_129","CgkIw_2b_fANEAIQdw"},
            {"achievements/level_130","CgkIw_2b_fANEAIQdA"},
            {"achievements/milestone_001","CgkIw_2b_fANEAIQRw"},
            {"achievements/milestone_005","CgkIw_2b_fANEAIQRg"},
            {"achievements/milestone_010","CgkIw_2b_fANEAIQDA"},
            {"achievements/milestone_025","CgkIw_2b_fANEAIQJQ"},
            {"achievements/milestone_050","CgkIw_2b_fANEAIQYg"},
            {"achievements/milestone_075","CgkIw_2b_fANEAIQeA"},
            {"achievements/milestone_100","CgkIw_2b_fANEAIQOw"},
            {"achievements/milestone_130","CgkIw_2b_fANEAIQbQ"},
            {"leaderboards/campaign_verified","CgkIw_2b_fANEAIQiwE"},
            {"leaderboards/circuit_accuracy","CgkIw_2b_fANEAIQjAE"},
            {"leaderboards/independent_engineer","CgkIw_2b_fANEAIQkAE"},
            {"leaderboards/measurement_precision","CgkIw_2b_fANEAIQjgE"},
            {"leaderboards/motherboard","CgkIw_2b_fANEAIQjwE"},
            {"leaderboards/verified_time","CgkIw_2b_fANEAIQjQE"},
            {"leaderboards/weekly_challenge","CgkIw_2b_fANEAIQkQE"},
        };
        [Serializable] sealed class Check { public string name; public bool passed; public string detail; }
        [Serializable] sealed class Report {
            public string schema="spark.identity.v133.offline-review", authority="EDITOR_OFFLINE_ONLY", production="BLOCKED", liveAuth="NOT_VERIFIED", generatedUtc, unity, package, expectedPackage, expectedProject, environment, identityMode, playGamesMode, decision;
            public bool identityApproved, cloudDefinesPresent, smokeAttempted, smokePassed;
            public int sourceFiles, sourceMatches, officialIdsMatched, firebaseConfigCount;
            public List<Check> checks=new List<Check>();
        }
        static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
        static string Reports => Path.Combine(ProjectRoot,"Reports","SparkGlobalServices","NativeIdentityV133OfflineReview");
        string status="Run the offline source review first.";
        bool busy; Vector2 scroll; Report last;
        [MenuItem("Project Spark/Global Services/Native Identity V13.3 Offline Review")]
        internal static void Open() => GetWindow<SparkIdentityV133OfflineReview>("Identity V13.3 Review");
        static void Add(Report r,string name,bool pass,string detail="") => r.checks.Add(new Check{name=name,passed=pass,detail=detail});
        static string Hash(string path) { using(var stream=File.OpenRead(path)) using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant(); }
        static string ReadHash(string path)
        {
            try { return Hash(Path.Combine(ProjectRoot,path)); }
            catch(IOException) { return "File missing or unreadable"; }
            catch(UnauthorizedAccessException) { return "Access denied"; }
        }
        internal static bool MatchesReviewedSources() => CurrentReviewPins.All(pin=>ReadHash(pin.Key)==pin.Value);
        static Report Audit() {
            var r=new Report{generatedUtc=DateTime.UtcNow.ToString("o"),unity=Application.unityVersion,package=PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android),sourceFiles=CurrentReviewPins.Count};
            foreach(var pin in CurrentReviewPins) {
                string actual=ReadHash(pin.Key);
                bool pass=actual==pin.Value; if(pass)r.sourceMatches++;
                Add(r,"Source: "+pin.Key,pass,"Expected "+pin.Value+" / found "+actual);
            }
            var config=Resources.Load<SparkIdentitySettings>("SparkIdentitySettings");
            var core=Resources.Load<SparkGlobalServicesSettings>("SparkGlobalServicesSettings");
            r.expectedPackage=config?config.expectedPackage:"";r.expectedProject=config?config.expectedFirebaseProject:"";r.identityApproved=config&&config.enableStagingAndroid;
            r.environment=core?core.environment.ToString():"MISSING";r.identityMode=core?core.ModeFor(ServiceId.Identity).ToString():"MISSING";r.playGamesMode=core?core.ModeFor(ServiceId.PlayGames).ToString():"MISSING";
            var defines=PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android).Split(';').Select(x=>x.Trim()).ToArray();
            r.cloudDefinesPresent=defines.Any(x=>x=="SPARK_IDENTITY_FIREBASE"||x=="SPARK_IDENTITY_FIREBASE_PGS"||x=="SPARK_V105_ATTEST"||x=="SPARK_V13_PLAY_GAMES_SUBMISSIONS"||x=="SPARK_V13_PLAY_GAMES_AUTHORITY"||x=="SPARK_V13_ACCOUNT_DELETION");
            Add(r,"Offline review has no live-service adapter flags",!r.cloudDefinesPresent,"The Play Games SDK-only define does not compile the Firebase identity adapter.");
            Add(r,"Staging approval remains off",!r.identityApproved);
            Add(r,"Android active",EditorUserBuildSettings.activeBuildTarget==BuildTarget.Android);
            Add(r,"Compilation clean",!EditorUtility.scriptCompilationFailed);
            Add(r,"Identity and global settings present",config&&core);
            bool match=false;
            foreach(var path in AssetDatabase.GetAllAssetPaths()) {
                if(!path.StartsWith("Assets/",StringComparison.Ordinal)||!path.EndsWith("/google-services.json",StringComparison.OrdinalIgnoreCase))continue;
                r.firebaseConfigCount++;
                try {
                    var doc=JObject.Parse(File.ReadAllText(Path.Combine(ProjectRoot,path)));
                    string project=(string)doc["project_info"]?["project_id"];
                    var clients=doc["client"] as JArray;
                    var app=clients?.FirstOrDefault(c=>(string)c["client_info"]?["android_client_info"]?["package_name"]==r.package);
                    bool has=app!=null && (r.package!=SparkIdentityRules.StagingPackage ||
                        (string)app["client_info"]?["mobilesdk_app_id"]==SparkIdentityRules.StagingAppId);
                    Add(r,"Firebase config: "+path,has&&project==r.expectedProject,"project="+project+"; active package present="+has);
                    match|=has&&project==r.expectedProject&&r.expectedPackage==r.package;
                } catch(Exception e){Add(r,"Firebase config parse",false,e.GetType().Name);}
            }
            Add(r,"Exactly one matching Firebase config",r.firebaseConfigCount==1&&match);
            var resource=Resources.Load<TextAsset>("SparkPlayGamesResources");
            try {
                if(!resource)throw new InvalidDataException();
                var doc=JObject.Parse(resource.text,new JsonLoadSettings{DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error});
                foreach(var pair in Official){var keys=pair.Key.Split('/'); if((string)doc[keys[0]]?[keys[1]]==pair.Value)r.officialIdsMatched++;}
                Add(r,"Exact official ID mapping",r.officialIdsMatched==Official.Count&&(doc["achievements"] as JObject)?.Count==138&&(doc["leaderboards"] as JObject)?.Count==7&&(string)doc["appId"]=="477003972291"&&(string)doc["productionPackage"]=="com.sarabix.spark",r.officialIdsMatched+"/145");
            } catch(Exception e){Add(r,"Exact official ID mapping",false,e.GetType().Name);}
            Add(r,"Runtime gate rejects Editor",!SparkIdentityRules.CanUseCloud(true,false,true,"com.sarabix.spark.staging","com.sarabix.spark.staging","project-spark-v13-staging"));
            Add(r,"Runtime gate rejects production",!SparkIdentityRules.CanUseCloud(true,true,true,"com.sarabix.spark","com.sarabix.spark","project-spark-e2eec"));
            Add(r,"Runtime gate rejects arbitrary non-production package/project",!SparkIdentityRules.CanUseCloud(true,true,true,"com.example.unapproved","com.example.unapproved","unapproved-project"));
            Add(r,"Runtime gate rejects wrong staging Firebase project",!SparkIdentityRules.CanUseCloud(true,true,true,SparkIdentityRules.StagingPackage,SparkIdentityRules.StagingPackage,"other-staging"));
            Add(r,"Runtime gate accepts only the approved staging target",SparkIdentityRules.CanUseCloud(true,true,true,SparkIdentityRules.StagingPackage,SparkIdentityRules.StagingPackage,SparkIdentityRules.StagingProject));
            r.decision=r.checks.All(c=>c.passed)?"OFFLINE_REVIEW_ONLY":"REVIEW_REQUIRED";
            return r;
        }
        void Export(Report r){Directory.CreateDirectory(Reports);string path=Path.Combine(Reports,"IdentityV133_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,8)+".json");File.WriteAllText(path,JsonUtility.ToJson(r,true));last=r;status=path;Debug.Log("Spark Identity V13.3 local report: "+path);Repaint();}
        async void Smoke(){
            if(busy||!EditorApplication.isPlaying||!Application.isEditor)return;
            busy=true;try {
                var r=Audit();
                if(r.decision!="OFFLINE_REVIEW_ONLY" || r.identityMode=="Live" || r.playGamesMode=="Live")
                { Add(r,"Offline smoke preconditions",false);Export(r);return; }
                if(!EditorUtility.DisplayDialog("Offline manager smoke test","Run only the Editor cloud-rejection check? This may create an Editor-local guest ID if none exists. No live service approval is granted.","Run offline check","Cancel"))return;
                r.smokeAttempted=true;
                var m=SparkIdentityManager.GetOrCreate();
                if(!m||m.Busy||m.CloudReady){Add(r,"Offline smoke idle manager",false);Export(r);return;}
                string before=m.LocalGuestId;
                bool same=m==SparkIdentityManager.GetOrCreate();bool valid=SparkIdentityRules.ValidGuest(before);
                bool rejected=!await m.InitializeCloudAsync();
                bool stable=EditorApplication.isPlaying&&m&&before==m.LocalGuestId;
                bool offline=m&&!m.CloudReady;
                Add(r,"Same manager",same);Add(r,"Valid Editor guest",valid);Add(r,"Cloud initialization rejected",rejected);Add(r,"Guest unchanged",stable);Add(r,"Manager remains offline",offline);
                r.smokePassed=same&&valid&&rejected&&stable&&offline;
                Export(r);
            }catch(Exception e){status="Offline smoke interrupted: "+e.GetType().Name;Debug.LogWarning(status);}finally{busy=false;Repaint();}
        }
        void OnGUI(){
            EditorGUILayout.LabelField("SPARK // V13.3 OFFLINE SOURCE REVIEW",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Checks the historical and current source fingerprints against the reviewed files. Results apply to the local Editor only.",MessageType.Info);
            using(new EditorGUI.DisabledScope(busy||EditorApplication.isCompiling||EditorApplication.isUpdating)){
                if(GUILayout.Button("Scan pinned source + exact resource IDs + export"))Export(Audit());
                using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying))if(GUILayout.Button("Run reviewed-snapshot OFFLINE smoke + export"))Smoke();
            }
            if(GUILayout.Button("Open reports")){Directory.CreateDirectory(Reports);EditorUtility.RevealInFinder(Reports);}
            EditorGUILayout.LabelField(status,EditorStyles.wordWrappedLabel);
            if(last==null)return;scroll=EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Decision",last.decision);EditorGUILayout.LabelField("Source matches",last.sourceMatches+"/"+last.sourceFiles);EditorGUILayout.LabelField("Exact IDs",last.officialIdsMatched+"/145");
            foreach(var c in last.checks){EditorGUILayout.LabelField((c.passed?"PASS / ":"REVIEW / ")+c.name,EditorStyles.wordWrappedLabel);if(!string.IsNullOrEmpty(c.detail))EditorGUILayout.LabelField(c.detail,EditorStyles.wordWrappedLabel);}
            EditorGUILayout.EndScrollView();
        }
    }
}
