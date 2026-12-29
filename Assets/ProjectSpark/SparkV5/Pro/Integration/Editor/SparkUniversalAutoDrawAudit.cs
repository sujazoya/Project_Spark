#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ProjectSpark.Gameplay;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.SparkV5.Pro.Editor;
using ProjectSpark.UI.VisualTeaching;
using ProjectSpark.AutoDrawFactory;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ProjectSpark.SuperAutoDraw.Editor
{
    // These audits read source/prefab data only. They never approve a plan or change gameplay.
    internal static class SparkUniversalAutoDrawAudit
    {
        private const string Menu="Tools/Project Spark/Super AI Auto Draw/";
        private const string CatalogPath="Assets/Resources/SparkNativeDrawCatalog.asset";
        private const string ReportFolder="Reports/SparkUniversalSuperAutoDraw";
        private static bool running;
        private static string Csv(string s)=>"\""+(s??"").Replace("\"","\"\"")+"\"";
        private static (string,string) Key(string a,string b)=>string.CompareOrdinal(a,b)<0?(a,b):(b,a);

        internal static bool Current(SparkNativeDrawCatalog.Record r,out string reason)
        {
            reason=null;
            if(r==null||!r.definition||!r.source||r.source.LevelDefinition!=r.definition||
                r.pairs==null||r.pairs.Length==0||string.IsNullOrWhiteSpace(r.evidence)||
                string.IsNullOrWhiteSpace(r.revision))
            {reason="No complete native wire contract";return false;}
            if(!SparkUniversalConstructionEditor.TryReadMissionWires(r.definition,r.source,out var steps,out string evidence,out reason)||
                steps==null||evidence!=r.evidence)
            {reason="Current native source no longer reproduces this catalog contract: "+reason;return false;}
            if(SparkNativeWiringPlan.AuthoredRevision(r.definition,r.source,evidence)!=r.revision)
            {reason="Native catalog revision stale";return false;}
            if(r.pairs.Any(x=>x==null||string.IsNullOrWhiteSpace(x.fromId)||string.IsNullOrWhiteSpace(x.toId))||
                steps.Any(x=>x==null))
            {reason="Invalid endpoint";return false;}
            var actual=r.pairs.Select(x=>Key(x.fromId,x.toId)).ToArray();
            var authored=steps.Select(x=>Key(x.fromId,x.toId)).Distinct().ToArray();
            if(!actual.SequenceEqual(authored)){reason="Native pair identities or ordering changed";return false;}
            return true;
        }

        [MenuItem(Menu+"Audit All 130 (read only)")]
        private static void Audit()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode.");
            var catalog=AssetDatabase.LoadAssetAtPath<SparkNativeDrawCatalog>(CatalogPath);
            var legacy=Resources.LoadAll<SparkNativeWiringPlan>("SparkNativeWirePlans");
            var factory=Resources.LoadAll<SparkAutoDrawPlan>("SparkAutoDrawFactory");
            var lines=new List<string>{"Level,LevelId,ReviewedAssetRecords,NativePairCount,Route,SourceStatus,AIPlayMode,PhysicalMouse,AndroidTouch,Detail"};
            SparkUniversalConstructionEditor.WithCampaign(manager=>
            {
                var definitions=manager.GetCampaignLevelIndices().Select(manager.GetLevel).Where(d=>d).Distinct().ToArray();
                for(int n=1;n<=130;n++)
                {
                    var candidates=definitions.Where(d=>d.LevelNumber==n).ToArray();
                    string route="MANUAL_HANDOFF",status="MISSING_OR_AMBIGUOUS",detail="",id="";
                    int reviews=0,pairs=0;
                    if(candidates.Length==1)
                    {
                        var d=candidates[0];id=d.LevelId;
                        var source=manager.LayoutLoader.GetAuthoredPrefab(d);
                        if(source&&source.LevelDefinition==d&&source.SceneBindings)
                        {
                            var direct=legacy.Where(p=>p&&p.LevelNumber==n&&p.LayoutName==source.name&&p.HasRecordedApproval).ToArray();
                            var factories=factory.Where(p=>p&&p.LevelNumber==n&&p.LayoutName==source.name&&p.HasRecordedReview).ToArray();
                            reviews=direct.Length+factories.Length;
                            if(reviews>0)
                            {
                                route="EXISTING_REVIEWED_PROCEDURE";
                                status="REVIEW_RUNTIME_VALIDATION_REQUIRED";
                                if(direct.Length>1||factories.Length>1)status="REVIEW_AMBIGUITY_CHECK";
                            }
                            else if(n>=94&&n<=100){route="NATIVE_BOARD_PROCEDURE";status="CONTROLLER_RUNTIME_CHECK_REQUIRED";}
                            else if(n>=101&&n<=127){route="NATIVE_PCB_CONSTRUCTION";status="CONTROLLER_RUNTIME_CHECK_REQUIRED";detail="Commissioning needs reviewed procedure or player.";}
                            else if(n>=128&&n<=130){route="NATIVE_WORKSHOP_ASSEMBLY";status="CONTROLLER_RUNTIME_CHECK_REQUIRED";detail="Powered service diagnosis remains player-owned.";}
                            else if(n==2){status="DIRECT_LED_CURRENT_LIMIT_UNVERIFIED";}
                            else
                            {
                                var records=catalog&&catalog.records!=null?catalog.records.Where(r=>r!=null&&r.definition==d&&r.source==source).ToArray():
                                    Array.Empty<SparkNativeDrawCatalog.Record>();
                                if(records.Length==1)
                                {
                                    pairs=records[0].pairs?.Length??0;
                                    if(Current(records[0],out detail)){route="SOURCE_DECLARED_ISOLATED_WIRING";status="SOURCE_MATCH_RUNTIME_PENDING";}
                                    else status="NO_CURRENT_WIRE_CONTRACT";
                                }
                                else status="NO_UNIQUE_RECORD";
                            }
                        }
                    }
                    lines.Add($"{n},{Csv(id)},{reviews},{pairs},{route},{status},NOT_RUN,NOT_RUN,NOT_RUN,{Csv(detail)}");
                }
            });
            Directory.CreateDirectory(ReportFolder);
            string path=Path.Combine(ReportFolder,"AIReadiness_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".csv");
            File.WriteAllLines(path,lines);
            Debug.Log("[Super Auto Draw] Read-only readiness: 130 rows; no AI gameplay acceptance inferred. "+path);
        }

        private sealed class NativeCompletionWitness : IDisposable
        {
            private readonly LevelGamePlayManager manager;
            private readonly SparkLevelDefinition definition;
            private readonly SparkLevelLayout layout;
            private bool witnessed;
            public NativeCompletionWitness(LevelGamePlayManager manager)
            {
                this.manager=manager;definition=manager.ActiveLevel;layout=manager.LayoutLoader.ActiveLayout;
                manager.SparkV103EvaluatorCompleted+=OnCompleted;
            }
            private bool SameRun => manager&&manager.ActiveLevel==definition&&manager.LayoutLoader&&
                manager.LayoutLoader.ActiveLayout==layout;
            private void OnCompleted(SparkLevelDefinition completed)
            {
                if(SameRun&&completed==definition&&manager.IsCompleted&&manager.ActiveTargetCount>0&&
                    manager.SatisfiedTargetCount==manager.ActiveTargetCount)witnessed=true;
            }
            public bool Verified => witnessed&&SameRun&&manager.IsCompleted&&
                manager.ActiveTargetCount>0&&manager.SatisfiedTargetCount==manager.ActiveTargetCount;
            public void Dispose(){if(manager)manager.SparkV103EvaluatorCompleted-=OnCompleted;}
        }

        // Tests the actual active game, not a synthetic solution. The user explicitly authorizes mutations.
        // No access/progression bypass. Run in a disposable project/profile if preserving game progress.
        [MenuItem(Menu+"Run Active Level Acceptance (Play Mode)")]
        private static async void RunActive()
        {
            if(running||!EditorApplication.isPlaying){Debug.LogWarning("Enter Play Mode with the chosen level.");return;}
            if(!EditorUtility.DisplayDialog("Native AI acceptance",
                "This runs Auto AI on the ACTIVE level and may create native wires, fit components, save checkpoints or complete objectives. Back up your player data first. Use a disposable test profile for production QA.","Run","Cancel"))return;
            var manager=Object.FindFirstObjectByType<LevelGamePlayManager>();
            var hubs=Object.FindObjectsByType<SparkEngineeringControlHub>(FindObjectsSortMode.None).Where(h=>h&&h.isActiveAndEnabled).ToArray();
            if(!manager||!manager.ActiveLevel||hubs.Length!=1||hubs[0].IsExecuting)
            {Debug.LogWarning("Need one idle native hub and active level.");return;}
            var hub=hubs[0];var level=manager.ActiveLevel;var layout=manager.LayoutLoader.ActiveLayout;
            var oldMode=hub.Mode;
            bool started=false;string result="FAIL_OR_INCOMPLETE",detail="";
            running=true;
            try
            {
                hub.SelectMode(SparkEngineeringControlHub.OperatingMode.Auto);
                // Factory catalog uses async prefetch; wait without retrying a mutation.
                double until=EditorApplication.timeSinceStartup+12;
                while(EditorApplication.isPlaying && manager && manager.ActiveLevel==level &&
                    !SparkFactoryPlanIndex.TryGet(level.LevelNumber,manager.LayoutLoader.ActiveSourcePrefab.name,out _,out _)&&
                    EditorApplication.timeSinceStartup<until)await Task.Delay(200);
                if(!EditorApplication.isPlaying||!manager||manager.ActiveLevel!=level||manager.LayoutLoader.ActiveLayout!=layout)
                    throw new InvalidOperationException("Active level changed before execution.");
                using var witness=new NativeCompletionWitness(manager);
                detail=hub.DrawCurrentLevel();
                started=hub.IsExecuting;
                if(started)
                {
                    until=EditorApplication.timeSinceStartup+1800;
                    while(EditorApplication.isPlaying&&manager&&manager.ActiveLevel==level&&hub&&hub.IsExecuting&&
                        EditorApplication.timeSinceStartup<until)await Task.Delay(200);
                    if(hub&&hub.IsExecuting){hub.CancelAutomation();detail="Timeout; cancelled unfinished action.";}
                    else if(manager&&manager.ActiveLevel==level&&witness.Verified&&
                        hub&&hub.Phase==SparkEngineeringControlHub.ExecutionPhase.Completed)
                        result="PASS_AI_OFFICIAL_COMPLETE";
                    else if(manager&&manager.ActiveLevel==level&&manager.HasCurrentElectricalEvaluation&&
                        manager.ActiveTargetCount>0&&manager.SatisfiedTargetCount==manager.ActiveTargetCount&&
                        hub&&hub.Phase==SparkEngineeringControlHub.ExecutionPhase.Completed)
                        result="ALL_NATIVE_TARGETS_MET_COMPLETION_UNVERIFIED";
                    else if(hub&&hub.Phase==SparkEngineeringControlHub.ExecutionPhase.Idle&&hub.CompletedSteps>0)
                        result="PARTIAL_NATIVE_ACTIONS_VERIFIED";
                    detail=hub?hub.LastMessage:detail;
                    if(result=="PASS_AI_OFFICIAL_COMPLETE")detail+=" Native evaluator completion event captured.";
                }
                else result="NO_AUTO_EXECUTION";
            }
            catch(Exception e){detail=e.ToString();result="FAIL_OR_INCOMPLETE";}
            finally
            {
                if(hub&&EditorApplication.isPlaying)
                {
                    if(hub.IsExecuting)hub.CancelAutomation();
                    hub.SelectMode(oldMode);
                }
                running=false;
                Directory.CreateDirectory(ReportFolder);
                string path=Path.Combine(ReportFolder,$"AI_Level{level.LevelNumber:000}_{DateTime.Now:yyyyMMdd_HHmmss_fff}.csv");
                File.WriteAllLines(path,new[]{"Level,AIStatus,Started,PhysicalMouse,AndroidTouch,Detail",
                    $"{level.LevelNumber},{result},{started},NOT_RUN,NOT_RUN,{Csv(detail)}"});
                Debug.Log("[Super Auto Draw] "+result+" — "+path);
            }
        }
        [MenuItem(Menu+"Run Unlocked Campaign Acceptance (disposable profile)")]
        private static void RunCampaign()=>RunCampaignLevels(Enumerable.Range(1,130).ToArray(),"AICampaign");
        [MenuItem(Menu+"Run Circuit Smoke Acceptance (disposable profile)")]
        private static void RunCircuitSmoke()=>RunCampaignLevels(new[]{1,20,30,67,88,93},"AICircuitSmoke");
        [MenuItem(Menu+"Run Static DC Commissioning Acceptance (disposable profile)")]
        private static void RunStaticDcClosure()=>RunCampaignLevels(new[]{1,11,12,13,14,15,18,19},"AIStaticDcClosure");
        [MenuItem(Menu+"Run Stock and Board Closure Acceptance (disposable profile)")]
        private static void RunStockBoardClosure()=>RunCampaignLevels(new[]{1,12,13,14,15,18,19,94,95,96,97,98,99,100},"AIStockBoardClosure");
        [MenuItem(Menu+"Run Advanced Native PCB Acceptance (disposable profile)")]
        private static void RunAdvancedBoardClosure()=>RunCampaignLevels(Enumerable.Range(101,27).ToArray(),"AIAdvancedBoardClosure");
        [MenuItem(Menu+"Run Advanced Commissioning Acceptance (disposable profile)")]
        private static void RunAdvancedCommissionClosure()=>RunCampaignLevels(Enumerable.Range(101,27).ToArray(),"AIAdvancedCommissionClosure");
        [MenuItem(Menu+"Run Final Board and Workshop Acceptance (disposable profile)")]
        private static void RunBoardWorkshopClosure()=>RunCampaignLevels(new[]{122,128,129,130},"AIBoardWorkshopClosure");
        [MenuItem(Menu+"Run Circuit Native Commissioning Acceptance (disposable profile)")]
        private static void RunCircuitNativeClosure()=>RunCampaignLevels(new[]{30,31,32,33,34,35,36,37,38,40,41,42},"AICircuitNativeCommissionClosure");
        [MenuItem(Menu+"Run Industrial Commissioning Acceptance (disposable profile)")]
        private static void RunIndustrialClosure()=>RunCampaignLevels(new[]{48,49,50,51,59,60},"AIIndustrialCommissionClosure");
        [MenuItem(Menu+"Run Native Fault Recovery Acceptance (disposable profile)")]
        private static void RunFaultRecovery()=>RunCampaignLevels(new[]{52,53,58},"AINativeFaultRecoveryClosure");
        [MenuItem(Menu+"Run Extended Native Fault Recovery Acceptance (disposable profile)")]
        private static void RunExtendedFaultRecovery()=>RunCampaignLevels(new[]{54,55,56,57,61,62,63,64,65,66},"AIExtendedFaultRecoveryClosure");
        [MenuItem(Menu+"Run Recovery Regression Acceptance (disposable profile)")]
        private static void RunRecoveryRegression()=>RunCampaignLevels(new[]{48,54,56},"AIRecoveryRegressionClosure");
        [MenuItem(Menu+"Run Native Process Commissioning Acceptance (disposable profile)")]
        private static void RunProcessClosure()=>RunCampaignLevels(new[]{67,68,69,70},"AINativeProcessCommissionClosure");
        [MenuItem(Menu+"Run Wafer Process Acceptance (disposable profile)")]
        private static void RunWaferProcessClosure()=>RunCampaignLevels(new[]{71,72,73},"AIWaferProcessClosure");
        [MenuItem(Menu+"Run Manufacturing Process Acceptance (disposable profile)")]
        private static void RunManufacturingClosure()=>RunCampaignLevels(new[]{74,75,76,77},"AIManufacturingProcessClosure");
        [MenuItem(Menu+"Run Integrated Systems Acceptance (disposable profile)")]
        private static void RunIntegratedSystemsClosure()=>RunCampaignLevels(new[]{78,79,80,81},"AIIntegratedSystemsClosure");
        [MenuItem(Menu+"Run EMC Chamber Acceptance (disposable profile)")]
        private static void RunEmcChamberClosure()=>RunCampaignLevels(new[]{82},"AIEmcChamberClosure");
        [MenuItem(Menu+"Run Dynamic Signal Systems Acceptance (disposable profile)")]
        private static void RunDynamicSignalsClosure()=>RunCampaignLevels(new[]{82,83,84,85,86,87,88},"AIDynamicSignalSystemsClosure");
        [MenuItem(Menu+"Run Final Process Systems Acceptance (disposable profile)")]
        private static void RunFinalProcessSystemsClosure()=>RunCampaignLevels(new[]{89,90,91,92,93},"AIFinalProcessSystemsClosure");
        [MenuItem(Menu+"Run Motion Feedback Acceptance (disposable profile)")]
        private static void RunMotionFeedbackClosure()=>RunCampaignLevels(new[]{45,47},"AIMotionFeedbackClosure");
        [MenuItem(Menu+"Run Level 47 Sensor Recovery Acceptance (disposable profile)")]
        private static void RunSensorRecoveryClosure()=>RunCampaignLevels(new[]{47},"AISensorRecoveryClosure");
        [MenuItem(Menu+"Run Crossed Encoder Acceptance (disposable profile)")]
        private static void RunCrossedEncoderClosure()=>RunCampaignLevels(new[]{46},"AICrossedEncoderClosure");
        [MenuItem(Menu+"Run Position and Decoder Acceptance (disposable profile)")]
        private static void RunPositionDecoderClosure()=>RunCampaignLevels(new[]{43,44},"AIPositionDecoderClosure");
        [MenuItem(Menu+"Run RC and Diode Acceptance (disposable profile)")]
        private static void RunEarlyCircuitClosure()=>RunCampaignLevels(new[]{21,22,23,24,25,26,27},"AIRcDiodeClosure");

        [MenuItem(Menu+"Run Remaining Native Circuit Acceptance (disposable profile)")]
        private static void RunRemainingNativeCircuitClosure()=>RunCampaignLevels(new[]{20,39,82,83,84,85,86,87,88},"AIRemainingNativeCircuitClosure");

        [MenuItem(Menu+"Run Wheatstone Bridge Acceptance (disposable profile)")]
        private static void RunBridge20Closure()=>RunCampaignLevels(new[]{20},"AIWheatstoneBridgeClosure");

        [MenuItem(Menu+"Run Isolation Gap Acceptance (disposable profile)")]
        private static void RunIsolationGapClosure()=>RunCampaignLevels(new[]{39},"AIIsolationGapClosure");

        [MenuItem(Menu+"Run SAR ADC Acceptance (disposable profile)")]
        private static void RunSARADCClosure()=>RunCampaignLevels(new[]{42},"AISarAdcClosure");
        private static async void RunCampaignLevels(int[] levels,string reportPrefix)
        {
            if(running||!EditorApplication.isPlaying){Debug.LogWarning("Enter Play Mode first.");return;}
            if(!EditorUtility.DisplayDialog("Campaign acceptance",
                "Use a disposable PROJECT COPY and Windows test profile. This invokes actual native gameplay and writes player progress/checkpoints. Locked levels will NOT be bypassed. Each level may take several minutes. Stop Play Mode to stop the queue.","Run actual campaign","Cancel"))return;
            var manager=Object.FindFirstObjectByType<LevelGamePlayManager>();
            if(!manager||!manager.LayoutLoader){Debug.LogWarning("Native campaign manager unavailable.");return;}
            string[] rows=Enumerable.Range(1,130).Select(n=>$"{n},NOT_RUN,0,NOT_RUN,NOT_RUN,").ToArray();
            string path=Path.Combine(ReportFolder,reportPrefix+"_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".csv");
            Directory.CreateDirectory(ReportFolder);
            void Save()
            {
                // Readers may open a live report. Never truncate the authoritative
                // CSV or stop native gameplay because a reader holds it open.
                string temp=path+".tmp";
                try
                {
                    File.WriteAllLines(temp,new[]{"Level,AIStatus,VerifiedActions,PhysicalMouse,AndroidTouch,Detail"}.Concat(rows));
                    if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
                }
                catch(IOException e){Debug.LogWarning("[Super Auto Draw] Report checkpoint deferred: "+e.Message);}
            }
            Save();running=true;
            int activeRow=0;int liveCount=0;string liveDetail="";double nextCheckpoint=0;
            void Checkpoint(string state,int count,string detail)
            {
                if(activeRow<=0)return;
                rows[activeRow-1]=$"{activeRow},{state},{count},NOT_RUN,NOT_RUN,{Csv(detail)}";
                Save();
            }
            SparkEngineeringControlHub hub=null;var oldMode=SparkEngineeringControlHub.OperatingMode.Manual;
            try
            {
                foreach(int n in levels)
                {
                    if(!EditorApplication.isPlaying||!manager)break;
                    activeRow=n;liveCount=0;liveDetail="Starting native level";
                    Checkpoint("RUNNING",0,liveDetail);
                    Debug.Log($"[Super Auto Draw] Level {n}: RUNNING. Report: {path}");
                    var indexes=manager.GetCampaignLevelIndices().Where(i=>manager.GetLevel(i)&&manager.GetLevel(i).LevelNumber==n).ToArray();
                    string status="FAIL_OR_INCOMPLETE",detail="";int count=0;
                    if(indexes.Length!=1){status="MISSING_OR_AMBIGUOUS_LEVEL";}
                    else if(!manager.CanStartLevel(indexes[0])){status="LOCKED_NORMAL_ACCESS";detail="No progression bypass.";}
                    else if(!manager.StartLevel(indexes[0])){status="START_REJECTED";}
                    else
                    {
                        await Task.Delay(500);
                        double until=EditorApplication.timeSinceStartup+30;
                        while(EditorApplication.isPlaying&&manager&&EditorApplication.timeSinceStartup<until&&
                            (!manager.ActiveLevel||manager.ActiveLevel.LevelNumber!=n||!manager.LayoutLoader.ActiveLayout||
                             !manager.HasCurrentElectricalEvaluation))await Task.Delay(200);
                        if(!EditorApplication.isPlaying||!manager)break;
                        var hubs=Object.FindObjectsByType<SparkEngineeringControlHub>(FindObjectsSortMode.None).Where(h=>h&&h.isActiveAndEnabled).ToArray();
                        if(!manager.ActiveLevel||manager.ActiveLevel.LevelNumber!=n||!manager.HasCurrentElectricalEvaluation)
                            status="LAYOUT_OR_EVALUATOR_NOT_READY";
                        else if(hubs.Length!=1||hubs[0].IsExecuting)status="HUB_UNAVAILABLE_OR_BUSY";
                        else if(manager.IsCompleted)status="ALREADY_COMPLETE_NOT_AI_TEST";
                        else
                        {
                            hub=hubs[0];oldMode=hub.Mode;
                            hub.SelectMode(SparkEngineeringControlHub.OperatingMode.Auto);
                            var source=manager.LayoutLoader.ActiveSourcePrefab;
                            until=EditorApplication.timeSinceStartup+15;
                            while(EditorApplication.isPlaying&&manager&&source&&
                                !SparkFactoryPlanIndex.TryGet(n,source.name,out _,out _)&&EditorApplication.timeSinceStartup<until)
                                await Task.Delay(200);
                            if(!EditorApplication.isPlaying||!manager||!hub)break;
                            if(!manager.ActiveLevel||manager.ActiveLevel.LevelNumber!=n)
                                status="LEVEL_CHANGED";
                            else
                            {
                                using var witness=new NativeCompletionWitness(manager);
                                detail=hub.DrawCurrentLevel();
                                if(!hub.IsExecuting)status="NO_AUTO_EXECUTION";
                                else
                                {
                                    until=EditorApplication.timeSinceStartup+1800;
                                    nextCheckpoint=0;
                                    while(EditorApplication.isPlaying&&manager&&manager.ActiveLevel&&manager.ActiveLevel.LevelNumber==n&&
                                        hub&&hub.IsExecuting&&EditorApplication.timeSinceStartup<until)
                                    {
                                        if(EditorApplication.timeSinceStartup>=nextCheckpoint)
                                        {
                                            liveCount=hub.CompletedSteps;
                                            liveDetail=$"{hub.CurrentAction} | {liveCount}/{hub.TotalSteps} actions | {manager.SatisfiedTargetCount}/{manager.ActiveTargetCount} objectives"+hub.NativeCommissionEvidence;
                                            Checkpoint("RUNNING",liveCount,liveDetail);
                                            nextCheckpoint=EditorApplication.timeSinceStartup+3;
                                        }
                                        await Task.Delay(200);
                                    }
                                    if(!EditorApplication.isPlaying||!manager||!hub)break;
                                    count=hub.CompletedSteps;
                                    if(!manager.ActiveLevel||manager.ActiveLevel.LevelNumber!=n)status="LEVEL_CHANGED_UNVERIFIED";
                                    else if(hub.IsExecuting){hub.CancelAutomation();status="TIMEOUT_CANCELLED";}
                                    else if(hub.Phase==SparkEngineeringControlHub.ExecutionPhase.Completed&&witness.Verified)
                                        status="PASS_AI_OFFICIAL_COMPLETE";
                                    else if(hub.Phase==SparkEngineeringControlHub.ExecutionPhase.Completed&&manager.HasCurrentElectricalEvaluation&&
                                        manager.ActiveTargetCount>0&&manager.SatisfiedTargetCount==manager.ActiveTargetCount)
                                        status="ALL_NATIVE_TARGETS_MET_COMPLETION_UNVERIFIED";
                                    else if(hub.Phase==SparkEngineeringControlHub.ExecutionPhase.Idle&&count>0)status="PARTIAL_NATIVE_ACTIONS_VERIFIED";
                                    detail=hub.LastMessage;
                                    if(status=="PASS_AI_OFFICIAL_COMPLETE")detail+=" Native evaluator completion event captured.";
                                }
                            }
                            if(hub.IsExecuting)hub.CancelAutomation();
                            hub.SelectMode(oldMode);hub=null;
                        }
                    }
                    Checkpoint(status,count,detail);activeRow=0;
                    Debug.Log($"[Super Auto Draw] Level {n}: {status}");
                }
            }
            catch(Exception e){liveDetail+=" | "+e.GetType().Name+": "+e.Message;Debug.LogException(e);}
            finally
            {
                if(hub&&EditorApplication.isPlaying){if(hub.IsExecuting)hub.CancelAutomation();hub.SelectMode(oldMode);}
                if(activeRow>0)
                {
                    try{Checkpoint("INTERRUPTED_OR_INCOMPLETE",liveCount,liveDetail);}
                    catch(IOException e){Debug.LogWarning("Could not persist interrupted report: "+e.Message);}
                }
                running=false;Save();Debug.Log("[Super Auto Draw] Campaign queue ended: "+path);
            }
        }
    }

    // Runtime cannot recompute Editor asset/source hashes on a phone. Protect the build boundary.
    public sealed class SparkUniversalAutoDrawBuildGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder=>10;
        public void OnPreprocessBuild(BuildReport report)
        {
            var catalog=AssetDatabase.LoadAssetAtPath<SparkNativeDrawCatalog>("Assets/Resources/SparkNativeDrawCatalog.asset");
            if(!catalog||catalog.records==null)return; // absence leaves native fallback unavailable
            foreach(var r in catalog.records)
            {
                if(r==null||r.pairs==null||r.pairs.Length==0)continue;
                if(!SparkUniversalAutoDrawAudit.Current(r,out string reason))
                    throw new BuildFailedException("Super AI source contract: "+reason+". Rebuild Native Draw Catalog, then retry build.");
            }
        }
    }
}
#endif
