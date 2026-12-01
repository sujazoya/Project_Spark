using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.ManualCompletion.Editor
{
    // Read-only tools: no scene loads, save writes, native commands or player builds.
    public sealed class SparkV30ManualVerification : EditorWindow
    {
        const string Prefix = "ProjectSpark.SparkV5.Pro.";
        const string Menu = "Project Spark/Grand OMEGA Manual/";
        const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "../Reports/Grand_Omega_V30_Manual"));
        string output = "Choose an operation. No gameplay changes are made.";
        Vector2 scroll;
        [MenuItem(Menu + "01 - Verification window")]
        static void Open() => GetWindow<SparkV30ManualVerification>("V30 Manual");
        [MenuItem(Menu + "02 - Audit installed registry")]
        static void AuditMenu() => Debug.Log(Registry());
        [MenuItem(Menu + "03 - Run direct self-tests")]
        static void TestMenu() => Debug.Log(SelfTests());
        [MenuItem(Menu + "04 - Capture current level evidence")]
        static void ContextMenu() => Debug.Log(Context());
        [MenuItem(Menu + "05 - Scan shared StreamingAssets")]
        static void PlatformMenu() => Debug.Log(Platform());
        void OnGUI()
        {
            EditorGUILayout.LabelField("GRAND OMEGA / MANUAL V30", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Read-only evidence tools. Direct tests are not NEXUS-routed tests. Live capture requires Play Mode. No player builds.", MessageType.Info);
            if (GUILayout.Button("Audit compiled NEXUS + OMEGA registry")) Run(Registry);
            if (GUILayout.Button("Run direct installed C# self-tests")) Run(SelfTests);
            if (GUILayout.Button("Capture current level evidence")) Run(Context);
            if (GUILayout.Button("Scan shared StreamingAssets")) Run(Platform);
            if (GUILayout.Button("Open report folder")) { Directory.CreateDirectory(Root); EditorUtility.RevealInFinder(Root); }
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.TextArea(output, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }
        void Run(Func<string> operation) { try { output = operation(); } catch (Exception e) { output = e.ToString(); Debug.LogException(e); } }
        static Type Find(string name) { foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { var t = a.GetType(name, false); if (t != null) return t; } return null; }
        static object Member(object o, string name)
        {
            if (o == null || (o is UnityEngine.Object u && !u)) return null;
            var t = o.GetType(); var p = t.GetProperty(name, Flags);
            if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(o);
            return t.GetField(name, Flags)?.GetValue(o);
        }
        static string Value(object o) { if (o == null || (o is UnityEngine.Object u && !u)) return "UNAVAILABLE"; return o is UnityEngine.Object x ? x.name : o.ToString(); }
        static string Csv(object v) => "\"" + (v == null ? "" : v.ToString()).Replace("\"", "\"\"") + "\"";
        static string Save(string name, string text) { Directory.CreateDirectory(Root); var path = Path.Combine(Root, name); File.WriteAllText(path, text, new UTF8Encoding(true)); return text + "\nReport: " + path; }
        static string Registry()
        {
            var d = Find(Prefix + "SparkSuperAbilityDirector"); var c = Find(Prefix + "SparkNexusCatalog");
            if (d == null || c == null) return "BLOCKED: compiled director/catalogue not found.";
            var commands = d.GetField("Commands", Flags)?.GetValue(null) as string[];
            var native = c.GetMethod("Native", Flags, null, Type.EmptyTypes, null);
            if (commands == null || native == null) return "BLOCKED: installed registry API changed.";
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase); int duplicateCommands=0;
            foreach (var cmd in commands) if (!set.Add(cmd)) duplicateCommands++;
            var cards = native.Invoke(null, null); var enumerable = cards as IEnumerable;
            if (enumerable == null) return "BLOCKED: NEXUS Native() did not return a collection.";
            var ids = new HashSet<string>(StringComparer.Ordinal); var phrases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var mapped = new HashSet<string>(StringComparer.OrdinalIgnoreCase); int rows=0, duplicates=0, phraseDuplicates=0;
            var csv = new StringBuilder("ID,Category,Title,Phrase,Capability,Parameter,Mode,Approval,ExactOmegaEntry,Certification\n");
            foreach (var card in enumerable)
            {
                rows++; string id=Value(Member(card,"Id")), phrase=Value(Member(card,"Phrase"));
                if (!ids.Add(id)) duplicates++;
                if (!phrases.Add(phrase)) phraseDuplicates++;
                var aliases = Member(card,"Aliases") as IEnumerable;
                if (aliases != null) foreach (var alias in aliases) if (!phrases.Add(Value(alias))) phraseDuplicates++;
                string cmd = phrase.StartsWith("spark ability ",StringComparison.OrdinalIgnoreCase) ? phrase.Substring(14) : "";
                bool exact = set.Contains(cmd); if (exact) mapped.Add(cmd);
                csv.AppendLine(string.Join(",",Csv(id),Csv(Member(card,"Category")),Csv(Member(card,"Title")),Csv(phrase),Csv(Member(card,"Capability")),Csv(Member(card,"Parameter")),Csv(Member(card,"Mode")),Csv(Member(card,"Approval")),Csv(exact),Csv("REGISTERED_ONLY")));
            }
            Save("NEXUS_REGISTRY.csv",csv.ToString());
            var omega = new StringBuilder("Command,ExactNativeCardPhrase,Certification\n");
            foreach (var cmd in commands) omega.AppendLine(Csv(cmd)+","+Csv(mapped.Contains(cmd))+","+Csv("REGISTERED_ONLY"));
            Save("OMEGA_REGISTRY.csv",omega.ToString());
            return Save("REGISTRY_SUMMARY.txt",$"NEXUS Native() rows: {rows} (baseline 456)\nOMEGA Commands rows: {commands.Length} (baseline 352)\nDuplicate IDs: {duplicates}\nDuplicate phrases/aliases: {phraseDuplicates}\nDuplicate OMEGA entries: {duplicateCommands}\nExact card/OMEGA matches: {mapped.Count}\nMissing exact matches may be aliases or parameterized commands; not automatically failures. Other catalogue providers not included. No handlers executed.");
        }
        // Explicit allowlist of existing side-effect-free numeric/routing test methods.
        static readonly string[,] TestCases = {
            {"SparkSuperAbilityDirector+GenesisNetwork","SelfTest"}, {"SparkInfinityModels","SelfTest"}, {"SparkTranscendenceModels","SelfTest"}, {"SparkArchitectModel","SelfTest"},
            {"SparkSuperAbilityDirector","PhoenixSelfTest"},{"SparkCreatorDesign","SelfTest"},{"SparkSuperAbilityDirector","FusionSelfTest"},
            {"SparkSuperAbilityDirector","FieldSelfTest"},{"SparkSuperAbilityDirector","ChronosSelfTest"},{"SparkSuperAbilityDirector","SpectrumSelfTest"},{"SparkSuperAbilityDirector","MatrixSelfTest"},{"SparkSuperAbilityDirector","SentinelSelfTest"},
            {"SparkSuperAbilityDirector","ForgeSelfTest"},{"SparkSuperAbilityDirector","WarpSelfTest"},{"SparkSuperAbilityDirector","GeneratorSelfTest"},{"SparkSuperAbilityDirector","PrimeSelfTest"},{"SparkSuperAbilityDirector","AbsoluteSelfTest"}
        };
        static MonoBehaviour Active(string fullName)
        {
            if (!EditorApplication.isPlaying) return null;
            MonoBehaviour match = null;
            foreach (var b in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (b && b.isActiveAndEnabled && b.GetType().FullName == fullName) { if (match) return null; match=b; }
            return match;
        }
        static string SelfTests()
        {
            int passed=0,total=0,skipped=0,failed=0;
            var sb=new StringBuilder("DIRECT C# SELF-TESTS (not routed; not physical certification)\n");
            var live=Active(Prefix+"SparkSuperAbilityDirector");
            for(int i=0;i<TestCases.GetLength(0);i++)
            {
                string type=TestCases[i,0], method=TestCases[i,1], label=type+"."+method;
                try
                {
                    var m=Find(Prefix+type)?.GetMethod(method,Flags,null,Type.EmptyTypes,null);
                    if(m==null || m.ReturnType!=typeof(string) || (!m.IsStatic && !live)) { skipped++; sb.AppendLine("SKIPPED: "+label+" (method unavailable or requires one active director in Play Mode)"); continue; }
                    // Instance methods must belong to the explicit allowlist and the active original director.
                    if(!m.IsStatic && (method!="ForgeSelfTest" && method!="WarpSelfTest")) { skipped++; sb.AppendLine("SKIPPED unreviewed instance test: "+label);continue; }
                    string result=(string)m.Invoke(m.IsStatic?null:live,null);
                    var match=Regex.Match(result??"",@"\b(\d+)\s*/\s*(\d+)\b");
                    if(!match.Success || !int.TryParse(match.Groups[1].Value,out int p) || !int.TryParse(match.Groups[2].Value,out int t) || t<=0 || p>t) { failed++; sb.AppendLine("UNPARSED: "+label+" | "+result);continue; }
                    passed+=p;total+=t; if(p!=t || Regex.IsMatch(result??"",@"\bFAIL\b",RegexOptions.IgnoreCase)) failed++;
                    sb.AppendLine((p==t&&!Regex.IsMatch(result??"",@"\bFAIL\b",RegexOptions.IgnoreCase)?"PASS ":"FAIL ")+label+" | "+result);
                } catch(Exception e) { failed++; sb.AppendLine("ERROR: "+label+" | "+e.GetBaseException().Message); }
            }
            sb.AppendLine($"TOTAL: {passed}/{total}; skipped suites: {skipped}; failed/unparsed suites: {failed}; package target: 179. Current run is complete only if 179/179 and no skipped/failed suites.");
            return Save("DIRECT_SELF_TESTS_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmssfff")+".txt",sb.ToString());
        }
        static string Context()
        {
            var e=Active(Prefix+"SparkProExecutive"); var d=Active(Prefix+"SparkSuperAbilityDirector");
            if(!e) return "BLOCKED: enter Play Mode in your normal scene; exactly one active Spark executive required.";
            var m=Member(e,"ActiveLevelManager"); var l=Member(m,"LayoutLoader"); var root=Member(l,"ActiveLayout"); var circuit=Member(m,"CircuitSystem"); var solver=Member(m,"ElectricalSolver"); var result=Member(solver,"LatestSolveResult");
            var sb=new StringBuilder("READ-ONLY LIVE CONTEXT\n");
            sb.AppendLine("UTC: "+DateTime.UtcNow.ToString("o")); sb.AppendLine("Scene: "+e.gameObject.scene.path);
            sb.AppendLine("ActiveLevel: "+Value(Member(m,"ActiveLevel"))); sb.AppendLine("ActiveLayout: "+Value(root));
            sb.AppendLine("TopologyVersion: "+Value(Member(circuit,"TopologyVersion"))); sb.AppendLine("LatestSolveResult: "+Value(result));
            sb.AppendLine("ExamMode: "+Value(Member(e,"ExamMode"))); sb.AppendLine("SuperAbilityWarning: "+Value(Member(e,"SuperAbilityWarning")));
            foreach(var name in new[]{"OmegaMode","TitanStage","TitanTarget","TitanProgress","PrimeRibbon","AbsoluteRibbon","ForgeRibbon","WarpRibbon","SentinelRibbon","GeneratorRibbon"}) sb.AppendLine(name+": "+Value(Member(d,name)));
            sb.AppendLine("Evaluator readiness, selection correctness and native completion are NOT inferred from these values.");
            return Save("LIVE_CONTEXT_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmssfff")+".txt",sb.ToString());
        }
        static string Platform()
        {
            var path=Application.streamingAssetsPath; var sb=new StringBuilder("Shared StreamingAssets scan; advisory only. No files moved or deleted.\n"); int count=0;
            if(Directory.Exists(path)) foreach(var f in Directory.EnumerateFiles(path,"*",SearchOption.AllDirectories))
            { string ext=Path.GetExtension(f); bool flagged=ext.Equals(".exe",StringComparison.OrdinalIgnoreCase)||ext.Equals(".dll",StringComparison.OrdinalIgnoreCase)||ext.Equals(".bat",StringComparison.OrdinalIgnoreCase)||ext.Equals(".cmd",StringComparison.OrdinalIgnoreCase)||ext.Equals(".ps1",StringComparison.OrdinalIgnoreCase); if(flagged){ count++; sb.AppendLine(f.Substring(path.Length).TrimStart('/','\\')+" | "+new FileInfo(f).Length+" bytes"); } }
            sb.AppendLine("Candidates for platform review: "+count+". DLLs may be managed or platform-neutral; zero candidates does not certify Android.");
            return Save("STREAMING_ASSETS_AUDIT.txt",sb.ToString());
        }
    }
}
