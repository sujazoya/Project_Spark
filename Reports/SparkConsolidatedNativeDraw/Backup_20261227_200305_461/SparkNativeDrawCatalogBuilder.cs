#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AAAUI.VFX;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.Shelf;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.SparkV5.Pro.Editor;
using ProjectSpark.UI.VisualTeaching;
using UnityEditor;
using NUnit.Framework;
using UnityEngine;

namespace ProjectSpark.NativeDraw.Editor
{
    internal static class SparkNativeDrawCatalogBuilder
    {
        private const string PathName = "Assets/Resources/SparkNativeDrawCatalog.asset";
        [MenuItem("Tools/Project Spark/Visual Teaching/Build Native Draw Catalog")]
        internal static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before reading native mission assets.");
            var records = new List<SparkNativeDrawCatalog.Record>();
            var report = new List<string>{"Level,ExpectedNativePairs,NativeSlot,Status"};
            var seen = new HashSet<int>();
            SparkUniversalConstructionEditor.WithCampaign(manager =>
            {
                foreach (var group in manager.GetCampaignLevelIndices().Select(manager.GetLevel)
                    .Where(d => d).Distinct().GroupBy(d => d.LevelNumber).OrderBy(g => g.Key))
                {
                    int level = group.Key;
                    if(level<1 || level>130)continue;
                    seen.Add(level);
                    try
                    {
                        var d = group.First();
                        var l = manager.LayoutLoader ? manager.LayoutLoader.GetAuthoredPrefab(d) : null;
                        if (group.Count() != 1 || !l || l.LevelDefinition != d || !l.SceneBindings)
                        { report.Add(level+",0,,AMBIGUOUS_OR_MISSING_LAYOUT"); continue; }
                        // Specialist board controllers already supply their own native map.
                        if (level >= 94) { report.Add(level+",0,,BOARD_ADAPTER_RUNTIME_PENDING"); continue; }
                        var r = new SparkNativeDrawCatalog.Record{definition=d,source=l,slotBindings=ReadBridgeSlots(l)};
                        // A slot binding record remains useful even when mission-wire discovery fails.
                        // An empty pair list never claims a verified circuit.
                        records.Add(r);
                        if (!SparkUniversalConstructionEditor.TryReadMissionWires(d,l,out var wires,out string evidence,out string issue)
                            || wires == null || string.IsNullOrWhiteSpace(evidence))
                        { report.Add(level+",0,,"+Csv("UNRESOLVED "+issue)); continue; }
                        var pairs = new List<SparkNativeDrawCatalog.Pair>();
                        var keys = new HashSet<(string,string)>();
                        bool invalid = false;
                        foreach (var w in wires)
                        {
                            if (w == null || string.IsNullOrWhiteSpace(w.fromId) || string.IsNullOrWhiteSpace(w.toId)
                                || w.fromId == w.toId || !l.SceneBindings.IsTerminalIdDeclared(w.fromId)
                                || !l.SceneBindings.IsTerminalIdDeclared(w.toId)) { invalid=true; break; }
                            var key = PairKey(w.fromId,w.toId);
                            if (keys.Add(key)) pairs.Add(new SparkNativeDrawCatalog.Pair{fromId=w.fromId,toId=w.toId});
                        }
                        if (invalid || pairs.Count == 0) { report.Add(level+",0,,INVALID_OR_EMPTY_NATIVE_PAIRS"); continue; }
                        r.evidence=evidence;
                        r.revision=SparkNativeWiringPlan.AuthoredRevision(d,l,evidence);
                        if(string.IsNullOrWhiteSpace(r.revision))
                        { report.Add(level+",0,,NATIVE_REVISION_UNAVAILABLE"); continue; }
                        r.pairs=pairs.ToArray();
                        if (SparkUniversalConstructionEditor.TryReadReplacementAction(d,l,out var stock,out _) &&
                            stock != null && !string.IsNullOrWhiteSpace(stock.slotId) &&
                            !string.IsNullOrWhiteSpace(stock.inputId) && !string.IsNullOrWhiteSpace(stock.outputId) &&
                            stock.inputId != stock.outputId && l.SceneBindings.IsTerminalIdDeclared(stock.inputId) &&
                            l.SceneBindings.IsTerminalIdDeclared(stock.outputId))
                        { r.slotId=stock.slotId; r.inputId=stock.inputId; r.outputId=stock.outputId; r.resistanceOhms=stock.resistanceOhms; }
                        report.Add(level+","+pairs.Count+","+Csv(r.slotId)+",NATIVE_SOURCE_READ_RUNTIME_PENDING");
                    }
                    catch(Exception e) { report.Add(level+",0,,"+Csv("UNRESOLVED "+e.Message)); }
                }
            });
            for (int i=1;i<=130;i++) if(!seen.Contains(i)) report.Add(i+",0,,NOT_REGISTERED");
            // Do not overwrite an unrelated asset at the reserved path.
            var existing = AssetDatabase.LoadMainAssetAtPath(PathName);
            if (existing && !(existing is SparkNativeDrawCatalog))
                throw new InvalidOperationException("Catalog path belongs to another asset.");
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets","Resources");
            var catalog = existing as SparkNativeDrawCatalog;
            if (!catalog)
            {
                catalog=ScriptableObject.CreateInstance<SparkNativeDrawCatalog>();
                catalog.records=records.ToArray();
                AssetDatabase.CreateAsset(catalog,PathName);
            }
            else { catalog.records=records.ToArray(); EditorUtility.SetDirty(catalog); }
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Reports/SparkUniversalNativeDraw");
            File.WriteAllLines("Reports/SparkUniversalNativeDraw/NativeSourceAudit.csv",report);
            Debug.Log("[Native Draw] "+records.Count(r=>r.pairs!=null&&r.pairs.Length>0)+
                " native mission records; "+records.Sum(r=>r.slotBindings?.Length??0)+
                " explicit legacy bridge footprints. Unresolved rows remain unverified. See NativeSourceAudit.csv.");
        }
        [MenuItem("Tools/Project Spark/Visual Teaching/Audit Native Draw Readiness (130 levels)")]
        internal static void AuditReadiness()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            { Debug.LogWarning("Stop Play Mode and wait for compilation before the native draw audit."); return; }
            var catalog=AssetDatabase.LoadAssetAtPath<SparkNativeDrawCatalog>(PathName);
            var catalogRecords=catalog&&catalog.records!=null?catalog.records:Array.Empty<SparkNativeDrawCatalog.Record>();
            var allDrawings=AssetDatabase.FindAssets("t:SparkLevelDrawingAsset")
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<SparkLevelDrawingAsset>)
                .Where(x=>x).Distinct().ToArray();
            var output=new List<string>{"Level,LevelId,Definition,Layout,NativePairs,NativeReferenceStatus,SlotRecords,DrawingAssets,RegisteredDrawings,RegistryStatus,RuntimeAcceptance"};
            var roleOutput=new List<string>{"Level,LevelId,SemanticRoleContract,DrawPolicy,RuntimeAcceptance"};
            SparkUniversalConstructionEditor.WithCampaign(manager=>
            {
                var definitions=manager.GetCampaignLevelIndices().Select(manager.GetLevel).Where(x=>x)
                    .Distinct().GroupBy(x=>x.LevelNumber).ToDictionary(x=>x.Key,x=>x.ToArray());
                // Read the same serialized drawing list used by the live LEVEL DRAW controller.
                var controllers=manager.gameObject.scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<SparkDrawCurrentLevel>(true))
                    .Where(x=>x).Distinct().ToArray();
                var registered=new List<SparkLevelDrawingAsset>();
                bool registryReadable=false;
                if(controllers.Length==1)
                {
                    var property=new SerializedObject(controllers[0]).FindProperty("drawings");
                    if(property!=null&&property.isArray)
                    {
                        registryReadable=true;
                        for(int i=0;i<property.arraySize;i++)
                        {
                            var asset=property.GetArrayElementAtIndex(i).objectReferenceValue as SparkLevelDrawingAsset;
                            if(asset)registered.Add(asset); // keep duplicates: the runtime rejects them
                        }
                    }
                }
                for(int level=1;level<=130;level++)
                {
                    string id="",defPath="",layoutPath="",nativeStatus="NOT_REGISTERED",registryStatus="DEFINITION_UNAVAILABLE";
                    int pairs=0,slots=0,assets=0,registeredCount=0;
                    string roleStatus="UNAVAILABLE";
                    try
                    {
                        if(definitions.TryGetValue(level,out var candidates))
                        {
                            if(candidates.Length!=1)nativeStatus="AMBIGUOUS_DEFINITION";
                            else
                            {
                                var definition=candidates[0];id=definition.LevelId;defPath=AssetDatabase.GetAssetPath(definition);
                                string key=SparkDrawCurrentLevel.TeachingRegistryKey(id);
                                bool Match(SparkLevelDrawingAsset a)=>a&&string.Equals(SparkDrawCurrentLevel.TeachingRegistryKey(a.levelId),key,StringComparison.OrdinalIgnoreCase);
                                assets=allDrawings.Count(Match);
                                var matches=registered.Where(Match).ToArray();registeredCount=matches.Length;
                                registryStatus=!registryReadable?"REGISTRY_UNAVAILABLE_OR_AMBIGUOUS":
                                    matches.Length==0?"NOT_REGISTERED":matches.Length>1?"AMBIGUOUS_REGISTRATION":
                                    matches[0].PageCount==0?"EMPTY_DRAWING":"REGISTERED_PAGES_PRESENT_RUNTIME_PENDING";
                                var layout=manager.LayoutLoader?manager.LayoutLoader.GetAuthoredPrefab(definition):null;
                                if(!layout||layout.LevelDefinition!=definition||!layout.SceneBindings)
                                    nativeStatus="LAYOUT_OR_BINDING_MISSING";
                                else
                                {
                                    layoutPath=AssetDatabase.GetAssetPath(layout);
                                    roleStatus=SparkDrawCurrentLevel.AuditSemanticRoleTopology(definition,layout);
                                    if(level>=94)nativeStatus="BOARD_ADAPTER_RUNTIME_PENDING";
                                    else
                                    {
                                        var records=catalogRecords.Where(r=>r!=null&&r.definition==definition&&r.source==layout).ToArray();
                                        if(records.Length!=1)nativeStatus=records.Length==0?"CATALOG_RECORD_MISSING":"AMBIGUOUS_CATALOG_RECORD";
                                        else
                                        {
                                            var record=records[0];pairs=record.pairs?.Length??0;slots=record.slotBindings?.Length??0;
                                            var keys=new HashSet<(string,string)>();
                                            if(pairs==0)nativeStatus="NO_NATIVE_PAIRS_CANDIDATE_OR_AUTHORED_RUNTIME_PENDING";
                                            else if(record.pairs.Any(p=>p==null||string.IsNullOrWhiteSpace(p.fromId)||
                                                string.IsNullOrWhiteSpace(p.toId)||p.fromId==p.toId||
                                                !layout.SceneBindings.IsTerminalIdDeclared(p.fromId)||!layout.SceneBindings.IsTerminalIdDeclared(p.toId)||
                                                !keys.Add(PairKey(p.fromId,p.toId))))nativeStatus="INVALID_OR_DUPLICATE_PAIR";
                                            else
                                            {
                                                string revision=SparkNativeWiringPlan.AuthoredRevision(definition,layout,record.evidence);
                                                nativeStatus=string.IsNullOrEmpty(revision)||string.IsNullOrEmpty(record.revision)?"REVISION_UNAVAILABLE":
                                                    string.Equals(revision,record.revision,StringComparison.Ordinal)?"REVISION_MATCH_RUNTIME_PENDING":"STALE_CATALOG_REBUILD_REQUIRED";
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                    catch(Exception failure){nativeStatus="AUDIT_ERROR "+failure.Message;}
                    output.Add(level+","+Csv(id)+","+Csv(defPath)+","+Csv(layoutPath)+","+pairs+","+Csv(nativeStatus)+","+
                        slots+","+assets+","+registeredCount+","+Csv(registryStatus)+",NOT RUN");
                    string policy=level==1?"PRESERVE_LEVEL1":level>=94?"NATIVE_BOARD_ADAPTER":
                        pairs>0?"NATIVE_REFERENCE":roleStatus.Contains("DECLARED_ALIASES_ONLY")?"SEMANTIC_ROLE_PROPOSAL":
                        "BOUNDED_PASSIVE_CANDIDATE_OR_NATIVE_BINDING_INVENTORY";
                    roleOutput.Add(level+","+Csv(id)+","+Csv(roleStatus)+","+Csv(policy)+",NOT RUN");
                }
            });
            const string folder="Reports/SparkUniversalNativeDraw";
            Directory.CreateDirectory(folder);
            string report=Path.Combine(folder,"NativeCatalogReadiness.csv");
            File.WriteAllLines(report,output);
            File.WriteAllLines(Path.Combine(folder,"SemanticRoleReadiness.csv"),roleOutput);
            // Pure graph checks share one command with the campaign audit.
            try
            {
                var results=SparkDrawCurrentLevel.RunUniversalDrawStructuralChecks();
                File.WriteAllLines(Path.Combine(folder,"DrawStructuralChecks.txt"),results);
                foreach(var result in results)
                    if(result.StartsWith("FAIL",StringComparison.Ordinal))Debug.LogError("[Native Draw] "+result);
                    else Debug.Log("[Native Draw] "+result);
            }
            catch(Exception error){File.WriteAllText(Path.Combine(folder,"DrawStructuralChecks.txt"),"ERROR: "+error.Message);}
            Debug.Log("[Native Draw] Audited "+(output.Count-1)+" campaign rows. Review "+report+
                ". Source/registry readiness only; runtime, manual wiring and electrical acceptance are NOT RUN.");
        }

        private static bool runtimeAuditRunning;
        [MenuItem("Tools/Project Spark/Visual Teaching/Run Campaign Draw Runtime Audit (130 levels)")]
        private static void RunRuntimeAudit()=>RunRuntimeAudit(null);

        [MenuItem("Tools/Project Spark/Visual Teaching/Retry Failed Campaign Draw Rows")]
        private static void RetryRuntimeAudit()
        {
            if(runtimeAuditRunning||!EditorApplication.isPlaying||EditorApplication.isCompiling)
            {Debug.LogWarning("[Native Draw] Start gameplay in Play Mode before retrying.");return;}
            const string folder="Reports/SparkUniversalNativeDraw";
            string selected=EditorUtility.OpenFilePanel("Select previous campaign runtime audit",folder,"csv");
            if(string.IsNullOrEmpty(selected))return;
            try
            {
                var lines=File.ReadAllLines(selected);
                if(lines.Length!=131||!lines[0].StartsWith("Level,LevelId,DrawStatus,",StringComparison.Ordinal))
                    throw new InvalidDataException("Expected a 130-row runtime campaign audit CSV.");
                var seen=new HashSet<int>();
                var retry=new HashSet<int>();
                foreach(var line in lines.Skip(1))
                {
                    // The first three fields are enough; respect escaped quotes in level IDs.
                    var match=System.Text.RegularExpressions.Regex.Match(line,
                        @"^(?<n>[0-9]+),(?:""(?:[^""]|"""")*""|[^,]*),(?<status>""[^""]*""|[^,]*),");
                    if(!match.Success||!int.TryParse(match.Groups["n"].Value,out int n)||n<1||n>130||!seen.Add(n))
                        throw new InvalidDataException("Invalid or duplicate campaign row.");
                    string status=match.Groups["status"].Value.Trim('"');
                    if(status=="FAIL"||status=="TIMEOUT")retry.Add(n);
                }
                if(retry.Count==0)
                {Debug.Log("[Native Draw] No failed or timed-out rows in the selected report.");return;}
                RunRuntimeAudit(retry);
            }
            catch(Exception e){Debug.LogWarning("[Native Draw] Retry report rejected: "+e.Message);}
        }

        private static async void RunRuntimeAudit(HashSet<int> requested)
        {
            if(runtimeAuditRunning||!EditorApplication.isPlaying||EditorApplication.isCompiling)
            {Debug.LogWarning("[Native Draw] Start gameplay in Play Mode before running the campaign audit.");return;}
            if(!EditorUtility.DisplayDialog("Project Spark - QA runtime audit",
                "Run only in a disposable QA project/session. The native campaign will load "+
                (requested==null?"all 130 levels":requested.Count+" failed/timed-out levels")+". "+
                "Progression and reward bridges are temporarily disabled; other game services may still observe level changes. "+
                "Do not interact during the audit. Manual wiring, electrical completion and device certification are not performed.",
                "Run audit","Cancel"))return;
            var managers=UnityEngine.Object.FindObjectsByType<LevelGamePlayManager>(FindObjectsSortMode.None);
            if(managers.Length!=1||!managers[0].LayoutLoader)
            {Debug.LogWarning("[Native Draw] Exactly one native gameplay manager and loader required.");return;}
            var manager=managers[0];
            if(UnityEngine.Object.FindObjectsByType<SparkEngineeringControlHub>(FindObjectsSortMode.None).Any(x=>x.IsExecuting))
            {Debug.LogWarning("[Native Draw] Cancel active automation first.");return;}
            var options=new SerializedObject(manager);
            var access=options.FindProperty("enforceProgressionAccess");
            var advance=options.FindProperty("autoAdvanceOnCompletion");
            if(access==null||advance==null)
            {Debug.LogWarning("[Native Draw] Native progression settings unavailable; audit not started.");return;}
            var progression=manager.LevelProgression;
            string key=null;
            if(progression)
            {
                using var serial=new SerializedObject(progression);
                key=serial.FindProperty("saveKey")?.stringValue;
            }
            if(!progression||string.IsNullOrWhiteSpace(key))
            {Debug.LogWarning("[Native Draw] Campaign checkpoint identity unavailable; audit not started.");return;}
            string Checkpoint()=>PlayerPrefs.HasKey(key)?PlayerPrefs.GetString(key):null;
            string checkpoint=Checkpoint();
            bool oldAccess=access.boolValue,oldAdvance=advance.boolValue,oldProgression=progression.enabled;
            var rewards=UnityEngine.Object.FindObjectsByType<SparkLevelRewardBridge>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            var rewardState=rewards.Select(x=>x.enabled).ToArray();
            string folder="Reports/SparkUniversalNativeDraw";
            Directory.CreateDirectory(folder);
            string file=Path.Combine(folder,(requested==null?"RuntimeCampaignAudit_":"RuntimeCampaignRetry_")+
                DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+".csv");
            var results=new Dictionary<int,SparkDrawCurrentLevel.RuntimeDrawAudit>();
            bool cancelled=false;
            runtimeAuditRunning=true;
            try
            {
                access.boolValue=false;advance.boolValue=false;options.ApplyModifiedPropertiesWithoutUndo();
                progression.enabled=false;
                foreach(var reward in rewards)if(reward)reward.enabled=false;
                var byNumber=manager.GetCampaignLevelIndices().Distinct().Where(i=>manager.GetLevel(i))
                    .GroupBy(i=>manager.GetLevel(i).LevelNumber).ToDictionary(g=>g.Key,g=>g.ToArray());
                WriteReport();
                for(int n=1;n<=130;n++)
                {
                    if(requested!=null&&!requested.Contains(n))continue;
                    if(!EditorApplication.isPlaying||!manager||Checkpoint()!=checkpoint){cancelled=true;break;}
                    if(EditorUtility.DisplayCancelableProgressBar("Native draw campaign audit","Level "+n+" of 130",(n-1)/130f))
                    {cancelled=true;break;}
                    var result=new SparkDrawCurrentLevel.RuntimeDrawAudit{level=n,outcome="FAIL",detail=""};
                    try
                    {
                        if(!byNumber.TryGetValue(n,out var indices)||indices.Length!=1)
                            throw new InvalidOperationException("Missing or ambiguous campaign level");
                        var definition=manager.GetLevel(indices[0]);result.levelId=definition.LevelId;
                        var prefab=manager.LayoutLoader.GetAuthoredPrefab(definition);
                        if(!prefab||prefab.LevelDefinition!=definition||!prefab.SceneBindings)
                            throw new InvalidOperationException("Missing exact authored layout");
                        if(!manager.StartLevel(indices[0]))throw new InvalidOperationException("Native StartLevel rejected");
                        double deadline=EditorApplication.timeSinceStartup+20;
                        bool Ready()=>manager&&manager.ActiveLevel==definition&&manager.LayoutLoader&&
                            manager.LayoutLoader.ActiveLayout&&manager.LayoutLoader.ActiveSourcePrefab==prefab&&
                            manager.CircuitSystem&&!manager.CircuitSystem.IsTopologyDirty&&manager.HasCurrentElectricalEvaluation;
                        // Settle before observing readiness. A continuously evaluated mission may
                        // become dirty again during a delay after a valid evaluation. Do not reject
                        // that transient state; reacquire readiness within the original deadline.
                        await Task.Delay(100);
                        while(!Ready()&&EditorApplication.isPlaying&&EditorApplication.timeSinceStartup<deadline)
                        {
                            if(Checkpoint()!=checkpoint){cancelled=true;break;}
                            if(EditorUtility.DisplayCancelableProgressBar("Native draw campaign audit","Waiting for Level "+n+" native evaluation",(n-1)/130f))
                            {cancelled=true;break;}
                            await Task.Delay(25);
                        }
                        if(cancelled||!EditorApplication.isPlaying){cancelled=true;break;}
                        if(!Ready()){result.outcome="TIMEOUT";result.detail="Native layout/solver readiness exceeded 20 seconds";}
                        else
                        {
                            // No asynchronous gap between a valid native evaluation and capture.
                            if(Checkpoint()!=checkpoint){cancelled=true;break;}
                            var controllers=manager.gameObject.scene.GetRootGameObjects()
                                .SelectMany(x=>x.GetComponentsInChildren<SparkDrawCurrentLevel>(true)).Where(x=>x).Distinct().ToArray();
                            if(controllers.Length!=1)throw new InvalidOperationException("Missing or ambiguous LEVEL DRAW controller");
                            result=controllers[0].AuditCurrentRuntime();
                            if(result.level!=n){result.level=n;result.outcome="FAIL";result.detail="Draw context did not match requested level";}
                        }
                    }
                    catch(Exception e){result.outcome="FAIL";result.detail=e.GetType().Name+": "+e.Message;}
                    if(Checkpoint()!=checkpoint)
                    {result.outcome="FAIL";result.detail+=" | Persistent campaign checkpoint changed; audit stopped";cancelled=true;}
                    results[n]=result;WriteReport();
                    if(cancelled)break;
                    await Task.Delay(50);
                }
            }
            catch(Exception error){cancelled=true;Debug.LogError("[Native Draw] Runtime audit stopped: "+error.Message);}
            finally
            {
                try
                {
                    if(manager&&EditorApplication.isPlaying)
                    {
                        options.Update();
                        options.FindProperty("enforceProgressionAccess").boolValue=oldAccess;
                        options.FindProperty("autoAdvanceOnCompletion").boolValue=oldAdvance;
                        options.ApplyModifiedPropertiesWithoutUndo();
                        if(progression)progression.enabled=oldProgression;
                        for(int i=0;i<rewards.Length;i++)if(rewards[i])rewards[i].enabled=rewardState[i];
                    }
                }
                finally
                {
                    EditorUtility.ClearProgressBar();runtimeAuditRunning=false;
                    WriteReport();
                    Debug.Log("[Native Draw] Runtime audit "+(cancelled?"stopped":"finished")+
                        ": "+results.Count+"/"+(requested==null?130:requested.Count)+" attempted; "+results.Values.Count(x=>x.outcome=="PASS_DRAW_STRUCTURE")+
                        " structural PASS, "+results.Values.Count(x=>x.outcome=="PARTIAL")+" PARTIAL, "+
                        results.Values.Count(x=>x.outcome=="FAIL"||x.outcome=="TIMEOUT")+" FAIL/TIMEOUT. "+file+
                        ". Manual wiring, electrical completion and devices NOT RUN.");
                }
            }
            void WriteReport()
            {
                var lines=new List<string>{"Level,LevelId,DrawStatus,DrawKind,Presented,PresentationSource,NativePages,ValidPages,InvalidPages,WorldPages,Strokes,Guides,Routes,LivePages,LiveValidPages,LiveInvalidPages,BindingConflicts,MergedAliases,PendingPorts,PendingDevices,ProposedConnections,NativePairs,PendingNativePairs,EmptySlots,ExistingWires,NativeElectricalReady,NativeObjectivesSatisfied,NativeObjectivesTotal,UnchangedSnapshot,ManualWiring,ElectricalCompletion,PCDevice,AndroidDevice,Detail,AuthoredDisabledStagePairs,NativeIsolatedSocketPairs"};
                for(int i=1;i<=130;i++)
                {
                    if(!results.TryGetValue(i,out var r))
                    {
                        var pending=new string[36];pending[0]=i.ToString();pending[2]="NOT RUN";
                        for(int j=29;j<=32;j++)pending[j]="NOT RUN";
                        lines.Add(string.Join(",",pending));continue;
                    }
                    lines.Add(string.Join(",",new object[]{i,Csv(r.levelId),Csv(r.outcome),Csv(r.kind),r.presented,Csv(r.presentation),
                        r.nativePages,r.validPages,r.invalidPages,r.worldPages,r.strokeCount,r.guideCount,r.routeCount,
                        r.livePages,r.liveValidPages,r.liveInvalidPages,r.conflicts,r.mergedAliases,r.pendingPorts,r.pendingDevices,
                        r.proposedConnections,r.nativePairs,r.pendingNativePairs,r.emptySlots,r.wireCount,r.electricalReady,
                        r.satisfiedObjectives,r.totalObjectives,r.unchanged,"NOT RUN","NOT RUN","NOT RUN","NOT RUN",Csv(r.detail),r.stagedNativePairs,r.nativeSocketPairs}));
                }
                File.WriteAllLines(file,lines);
            }
        }

        private static SparkNativeDrawCatalog.SlotBinding[] ReadBridgeSlots(SparkLevelLayout layout)
        {
            // Source export proves this serialized contract. Do not create or modify the bridge.
            if(!layout.TryGetComponent<SparkLevelWorkstationBindingBridge>(out var bridge))
                return Array.Empty<SparkNativeDrawCatalog.SlotBinding>();
            var serialized=new SerializedObject(bridge);
            var entries=serialized.FindProperty("workstations");
            if(entries==null||!entries.isArray)return Array.Empty<SparkNativeDrawCatalog.SlotBinding>();
            var slots=layout.GetComponentsInChildren<SparkShelfSlot>(true);
            var result=new List<SparkNativeDrawCatalog.SlotBinding>();
            for(int i=0;i<entries.arraySize;i++)
            {
                var entry=entries.GetArrayElementAtIndex(i);
                string Read(string name)=>entry.FindPropertyRelative(name)?.stringValue;
                string slot=Read("slotId"),component=Read("componentBindingId"),a=Read("inputTerminalBindingId"),b=Read("outputTerminalBindingId");
                if(string.IsNullOrWhiteSpace(slot)||a==b||!layout.SceneBindings.IsComponentIdDeclared(component)||
                    !layout.SceneBindings.IsTerminalIdDeclared(a)||!layout.SceneBindings.IsTerminalIdDeclared(b)||
                    slots.Count(s=>s&&s.Kind==SparkShelfSlotKind.Workstation&&s.SlotId==slot)!=1)continue;
                result.Add(new SparkNativeDrawCatalog.SlotBinding{slotId=slot,componentId=component,inputId=a,outputId=b});
            }
            return result.Where(r=>result.Count(x=>x.slotId==r.slotId)==1).ToArray();
        }
        internal static (string,string) PairKey(string a,string b) =>
            string.CompareOrdinal(a,b)<0 ? (a,b):(b,a);

        [MenuItem("Tools/Project Spark/Visual Teaching/Remove Generated Native Draw Catalog")]
        private static void RemoveGenerated()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) return;
            var asset=AssetDatabase.LoadMainAssetAtPath(PathName);
            if(asset is SparkNativeDrawCatalog &&
                EditorUtility.DisplayDialog("Remove generated catalog","Remove only the generated native reference catalog? It can be rebuilt.","Remove","Cancel"))
                AssetDatabase.DeleteAsset(PathName);
        }
        private static string Csv(string s) => "\""+(s??"").Replace("\"","\"\"").Replace("\r"," ").Replace("\n"," ")+"\"";
    }

    public sealed class SparkNativeDrawCatalogEditModeTests
    {
        [Test]
        public void PairIdentityIsUndirectedButExact()
        {
            var a=SparkNativeDrawCatalogBuilder.PairKey("R_Input","Supply_Pos");
            var b=SparkNativeDrawCatalogBuilder.PairKey("Supply_Pos","R_Input");
            Assert.That(a,Is.EqualTo(b));
            Assert.That(a,Is.Not.EqualTo(SparkNativeDrawCatalogBuilder.PairKey("R_Output","Supply_Pos")));
            Assert.That(a,Is.Not.EqualTo(SparkNativeDrawCatalogBuilder.PairKey("r_input","Supply_Pos")));
        }
        [Test]
        public void ExistingNativeGraphAlgorithmsRemainAvailable()
        {
            Assert.That(SparkSchematicRenderer.TestSeriesLayoutV8(),Does.StartWith("PASS"));
            Assert.That(SparkSchematicRenderer.TestPrecisionV9(),Does.StartWith("PASS"));
            Assert.That(SparkSchematicRenderer.TestTopologyV10(),Does.StartWith("PASS"));
            Assert.That(SparkSchematicRenderer.TestNetEquivalenceFinal(),Does.StartWith("PASS"));
        }
    }
}
#endif
