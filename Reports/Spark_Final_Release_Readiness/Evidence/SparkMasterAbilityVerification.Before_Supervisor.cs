#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ProjectSpark.Gameplay;
using ProjectSpark.UI.VisualTeaching;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Mode = ProjectSpark.SparkV5.Pro.SparkEngineeringControlHub.OperatingMode;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static class SparkMasterAbilityVerification
    {
        internal const string Folder = "Reports/Spark_Master_Completion";
        internal const string Report = Folder + "/Evidence/Supervisor_PlayMode.txt";
        internal const string FunctionalReport = Folder + "/Evidence/Functional_PlayMode.txt";
        internal const string WarpReport = Folder + "/Evidence/Warp_Native_PlayMode.txt";
        private const string Menu = "Project Spark/Super AI/Master Ability Verification/";

        [MenuItem(Menu + "Audit installed registry and campaign")]
        private static void AuditMenu() => SparkGrandOmegaAbsoluteVerification.Enqueue("master-ability-audit");

        [MenuItem(Menu + "Run guarded supervisor and measurements")]
        private static void PlayMenu() => SparkGrandOmegaAbsoluteVerification.Enqueue("master-ability-play");

        [MenuItem(Menu + "Run functional command and ownership checks")]
        private static void FunctionalMenu() => SparkGrandOmegaAbsoluteVerification.Enqueue("master-functional-play");

        internal static void Audit()
        {
            SparkGrandOmegaAbsoluteVerification.Audit(Folder);
            SparkMasterTeacherSelfTests.Run();
            SparkMasterTeacherAutoTests.Run();
            SparkReleaseEditorEvidence.Capture();
        }

        internal static async Task Verify(Action<string> log, bool functional = false, bool nativeWarp = false, string smartTrace = null)
        {
            var executive = Object.FindObjectsByType<SparkProExecutive>(FindObjectsSortMode.None).Single();
            var manager = Object.FindFirstObjectByType<LevelGamePlayManager>();
            var hub = executive.GetComponent<SparkEngineeringControlHub>();
            var flight = executive.GetComponent<SparkV5FlightController>();
            var arms = executive.GetComponent<SparkTelescopicArms>();
            var bridge = Object.FindFirstObjectByType<SparkSolverLiveMeasurementBridge>();
            if (!manager || !hub || !flight || !arms || !await Wait(() => executive.ActiveLevelManager == manager && executive.ActiveSelectionController, 15))
                throw new InvalidOperationException("No verified original executive and campaign bindings.");
            executive.SetSpeakAnswers(false);
            string key = null;
            if (manager.LevelProgression)
            {
                using var progress = new SerializedObject(manager.LevelProgression);
                key = progress.FindProperty("saveKey").stringValue;
                manager.LevelProgression.enabled = false;
            }
            foreach (var rewards in Object.FindObjectsByType<SparkLevelRewardBridge>(FindObjectsSortMode.None)) rewards.enabled = false;
            string Checkpoint() => !string.IsNullOrEmpty(key) && PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;
            string checkpoint = Checkpoint();
            using var settings = new SerializedObject(manager);
            settings.FindProperty("enforceProgressionAccess").boolValue = false;
            settings.FindProperty("autoAdvanceOnCompletion").boolValue = false;
            settings.ApplyModifiedPropertiesWithoutUndo();
            int failures = 0;
            void Check(bool ok, string label) { if (!ok) failures++; log((ok ? "PASS " : "FAIL ") + label); }
            string AskLive(string command)
            {
                float start = Time.realtimeSinceStartup;
                string reply = null;
                void Observe(string value) => reply = value;
                executive.AnswerReady += Observe;
                try { executive.Ask(command); }
                finally { executive.AnswerReady -= Observe; }
                log($"LIVE | {command} | L{manager.ActiveLevel?.LevelNumber} | topology={manager.CircuitSystem?.TopologyVersion} | solve={manager.ElectricalSolver?.CompletedSolveRevision} | evaluated={manager.LastEvaluatedSolveRevision} | {(Time.realtimeSinceStartup-start)*1000:F1}ms | {(reply??"[no synchronous reply]").Replace('\n','/')}");
                return reply ?? "";
            }
            string Ask(string command) => AskLive("spark ability " + command);
            bool Has(string command, string value) => Ask(command).Contains(value, StringComparison.Ordinal);
            async Task Open(int number)
            {
                int slot = manager.GetCampaignLevelIndices().Single(i => manager.GetLevel(i).LevelNumber == number);
                if (!manager.StartLevel(slot) || !await Wait(() => manager.ActiveLevel && manager.ActiveLevel.LevelNumber == number && manager.LayoutLoader.ActiveLayout, 12))
                    throw new InvalidOperationException("Could not open Level " + number);
            }

            // The baseline only opens Level 20, reads the protected supervisor gate,
            // and checks its original rig and context. It issues no motion/wiring.
            if (!functional && !nativeWarp && smartTrace == null)
            {
                await Open(20);
                Check(await Wait(() => arms.BindRig(), 4) && arms.AreOriginalArmsResting, "Level 20 original arms bound and resting");
                Check(Has("supervisor status", "PROTECTED_LEVEL"), "Level 20 protected supervisor gate");
                Check(!hub.IsExecuting && !flight.IsFlying && Checkpoint() == checkpoint, "Level 20 read-only compatibility held checkpoint, native and flight state");
            }
            await Open(21);
            var layout = manager.LayoutLoader.ActiveLayout;
            var selection = executive.ActiveSelectionController;
            var target = layout.GetComponentsInChildren<SparkResistor>().FirstOrDefault(r => Mathf.Approximately(r.ResistanceOhms, 1000f));
            if (!target || !selection.SelectLayoutTarget(layout, target)) throw new InvalidOperationException("Level 21 1 kΩ original resistor selection unavailable.");
            if (!await Wait(() => manager.HasCurrentElectricalEvaluation, 6)) manager.EvaluateNow();
            if (smartTrace != null)
            {
                await SparkSmartMasterVerification.Run(executive, manager, hub, AskLive,
                    () => Checkpoint() == checkpoint, smartTrace, log);
                Check(Checkpoint() == checkpoint, "Player progression checkpoint unchanged");
                return;
            }
            if (nativeWarp)
            {
                await VerifyWarp(manager, layout, hub, flight, arms, selection, target, AskLive, Check);
                Check(Checkpoint() == checkpoint, "Player progression checkpoint unchanged");
                if (failures > 0) throw new InvalidOperationException($"{failures} WARP native checks failed.");
                return;
            }
            if (functional)
            {
                VerifyFunctional(executive, manager, layout, hub, AskLive, Check, log);
                SparkSelectionCameraRayVerification.Verify(selection, log);
                Check(Checkpoint() == checkpoint, "Player progression checkpoint unchanged");
                if (failures > 0) throw new InvalidOperationException($"{failures} functional checks failed. See individual assertions above.");
                return;
            }
            hub.SelectMode(Mode.Manual);
            int topology = manager.CircuitSystem.TopologyVersion;
            int operation = hub.WiringOperationRevision;
            int selectionChanges = 0;
            void Track(SparkSelectable oldTarget, SparkSelectable newTarget) => selectionChanges++;
            selection.SelectionChanged += Track;
            try
            {
                Check(Has("workflow self test", "41/41"), "Installed workflow policy");
                Check(Has("recovery self test", "16384/16384"), "Installed recovery policy");
                Check(Has("supervisor self test", "1024/1024"), "Installed supervisor policy");
                var director=executive.GetComponent<SparkSuperAbilityDirector>();
                var catalog=new SparkNexusCatalog();
                catalog.Register("Installed", SparkNexusCatalog.Native());
                var cards=catalog.Commands.Where(c=>c.Capability==NexusCapability.Ability).ToArray();
                const string prefix="spark ability ";
                Check(cards.Length==SparkSuperAbilityDirector.Commands.Length&&cards.Select(c=>c.Phrase.Substring(prefix.Length)).ToHashSet(StringComparer.Ordinal).SetEquals(SparkSuperAbilityDirector.Commands),
                    $"Live OMEGA and NEXUS registered the same {cards.Length} commands");
                Check(Has("prime native status", "PRIME")&&Has("generator native status", "GENERATOR"), "Registered native cards have existing runtime routes");
                Check(Has("supervisor status", "First reported pending objective"), "Mission recommendation reads a pending target from the official evaluator");
                Check(director.OmegaBlocker("supervisor run inspect").Contains("MODE_RESTRICTED",StringComparison.Ordinal), "NEXUS availability reports the actual supervisor mode blocker");
                Check(Has("supervisor next", "NO_STAGED_WORKFLOW"), "No-plan request has a specific blocker");
                Check(Has("supervisor run inspect", "MODE_RESTRICTED"), "Manual mode refuses Auto run");
                Check(Has("supervisor inspect", "WORKFLOW PLAN ONLY"), "Manual mode stages original target");
                Check(Has("supervisor inspect", "PLAN_CONFLICT"), "Repeated command cannot replace the staged plan");

                var solver = manager.ElectricalSolver;
                var revisionProperty = typeof(LevelGamePlayManager).GetProperty(nameof(LevelGamePlayManager.LastEvaluatedSolveRevision));
                if (!solver.IsDirty && !solver.IsSolving && solver.CompletedSolveRevision > 0)
                {
                    revisionProperty.SetValue(manager, solver.CompletedSolveRevision - 1);
                    Check(!manager.HasCurrentElectricalEvaluation, "Stale evaluator revision deliberately injected in the isolated fixture");
                    Check(Has("supervisor next", "WORKFLOW STAGE 1/2") && manager.HasCurrentElectricalEvaluation,
                        "Manual stage advanced only after re-evaluation of the clean native solve");
                }
                else Check(false, "Clean native solve unavailable for the deliberate stale-revision test");
                Check(Has("supervisor next", "WORKFLOW PREVIEW HANDOFF 2/2"), "Manual planning completed with a WARP review only");
                Check(selectionChanges == 0, "Typed Live commands retained the same selection");
                Check(Has("supervisor inspect", "NATIVE_REVIEW_PENDING"), "Pending native review protected against replacement");
                Ask("warp clear");

                hub.SelectMode(Mode.Assisted);
                Check(Has("supervisor inspect", "WORKFLOW PLAN ONLY"), "Assisted mode stages inspection");
                selection.ClearSelection();
                Check(Has("supervisor next", "INVALID_TARGET") && !selection.SelectedObject,
                    "Explicit selection loss invalidates the workflow without restoring a target");
                Ask("workflow clear");
                Check(selection.SelectLayoutTarget(layout, target), "Fresh explicit selection restores eligibility");
                Check(Has("supervisor inspect", "WORKFLOW PLAN ONLY"), "Assisted plan prepared before changing modes");
                hub.SelectMode(Mode.Auto);
                Check(Has("supervisor next", "MODE_CHANGED"), "Existing plan rejected after mode acknowledgement changed");
                Ask("workflow clear");
                Check(Has("supervisor run inspect", "WORKFLOW PREVIEW HANDOFF 2/2"), "Auto inspection advanced both stages without next and stopped at review");
                Check(Has("supervisor history", "Historical decisions only"), "Decision history is available");
                Check(!hub.IsExecuting && !flight.IsFlying && hub.WiringOperationRevision == operation &&
                    manager.CircuitSystem.TopologyVersion == topology, "Supervisor did not launch flight, wiring, or change circuit topology");
                Ask("warp clear");
                Check(Has("supervisor construct", "WORKFLOW PLAN ONLY"), "Construction plan stages without approval");
                Ask("workflow clear");
                string construction = Ask("supervisor run construct");
                Check(!hub.IsExecuting && hub.WiringOperationRevision == operation &&
                    (construction.Contains("WORKFLOW PREVIEW HANDOFF", StringComparison.Ordinal) || construction.Contains("BLOCKED", StringComparison.Ordinal)),
                    "Construction Auto run handed off a preview or reported a blocker without native dispatch");
                Ask("workflow clear");

                if (bridge)
                {
                    int warnings = 0, startFrames = bridge.PublishedFrames;
                    void CountWarning(string message, string stack, LogType kind)
                    {
                        if (kind == LogType.Warning && message.StartsWith("[Spark Live Bridge]", StringComparison.Ordinal)) warnings++;
                    }
                    Application.logMessageReceived += CountWarning;
                    try { for (int i = 0; i < 8; i++) { solver.MarkDirty(); solver.SolveNow(); } }
                    finally { Application.logMessageReceived -= CountWarning; }
                    Check(warnings <= 1 && bridge.PublishedFrames > startFrames,
                        $"Eight native solves produced {warnings} measurement warnings and {bridge.PublishedFrames-startFrames} verified frames. Issue={bridge.LastIssue}");
                }
                else Check(false, "Measurement bridge absent from MainMenu");
            }
            finally { selection.SelectionChanged -= Track; }
            await Open(25);
            Check(Has("supervisor history", "No decisions recorded") && Has("supervisor next", "NO_STAGED_WORKFLOW"), "Layout transition drops old planning authority and history context");
            Check(Checkpoint() == checkpoint, "Player progression checkpoint unchanged");
            if (failures > 0) throw new InvalidOperationException($"{failures} master fixture checks failed. See individual assertions above.");
        }

        private static void VerifyFunctional(SparkProExecutive executive, LevelGamePlayManager manager,
            SparkLevelLayout layout, SparkEngineeringControlHub hub, Func<string, string> ask, Action<bool, string> check, Action<string> log)
        {
            int topology = manager.CircuitSystem.TopologyVersion;
            int operation = hub.WiringOperationRevision;
            var devices = executive.GetComponent<SparkEngineeringDeviceOperator>();
            var supply = layout.GetComponentInChildren<SparkPowerSupply>();
            if (!devices || !supply) throw new InvalidOperationException("Level 21 device operator or native supply unavailable.");
            var port = supply.GetComponent<SparkEngineeringDevicePort>();
            bool testPort = !port;
            if (testPort)
            {
                port = supply.gameObject.AddComponent<SparkEngineeringDevicePort>();
                port.EditorInitializePower(supply);
            }
            bool output = supply.IsOutputActive;
            int deviceRevision = devices.OperationRevision;
            try
            {
                hub.SelectMode(Mode.Assisted);
                string proposal = ask("spark propose device " + port.DeviceId + " off");
                if (!proposal.StartsWith("REVIEW ONLY:", StringComparison.Ordinal))
                    throw new InvalidOperationException("Could not stage an isolated native device proposal: " + proposal);
                string pending = devices.Proposal;
                var director = executive.GetComponent<SparkSuperAbilityDirector>();
                check(director.OmegaBlocker("supervisor inspect").Contains("NATIVE_REVIEW_PENDING", StringComparison.Ordinal),
                    "NEXUS and the supervisor share the pending device review blocker");
                check(ask("hey Spark, plan a supervised inspection").Contains("NATIVE_REVIEW_PENDING", StringComparison.Ordinal),
                    "Natural inspection request leaves the device review in control");
                check(ask("spark ability workflow inspect").Contains("NATIVE_REVIEW_PENDING", StringComparison.Ordinal),
                    "Direct workflow inspection respects the same native review owner");
                check(devices.Proposal == pending && devices.OperationRevision == deviceRevision && supply.IsOutputActive == output,
                    "Blocked supervision preserved the proposal and physical supply state");
                ask("spark cancel device action");
                ask("spark ability workflow clear");
                check(devices.Proposal == "None" && ask("hey Spark, plan a supervised inspection").Contains("WORKFLOW PLAN ONLY", StringComparison.Ordinal),
                    "Owner cancellation releases the blocker and permits an Assisted inspection plan");
                ask("spark ability workflow clear");
                log("Device port context: " + (testPort ? "Temporary fixture binding to the authored supply" : "Authored device port") + ".");

                using var context = new SparkNexusContext(executive);
                context.Tick();
                var workflow = new SparkNexusWorkflow(executive, context);
                var catalog = new SparkNexusCatalog();
                catalog.Register("Installed", SparkNexusCatalog.Native());
                var routes = SparkSuperAbilityDirector.Commands.ToHashSet(StringComparer.Ordinal);
                var rows = new List<string> { "ID,Capability,Canonical phrase,Alias count,Route registration,Live availability" };
                var commands = catalog.Commands.OrderBy(command => command.Id, StringComparer.Ordinal).ToArray();
                var continueDrawing = commands.Single(entry => entry.Id == "wire.continue");
                if (hub.GetNexusConstructionPlan(out string noPlan) == null)
                {
                    var priorMode = hub.Mode;
                    workflow.Start(continueDrawing, "");
                    bool refusalRetained = !string.IsNullOrWhiteSpace(noPlan) &&
                        workflow.Detail.StartsWith(noPlan, StringComparison.Ordinal) &&
                        (workflow.Detail.Length == noPlan.Length || workflow.Detail[noPlan.Length] == '\n');
                    check(workflow.Stage == NexusStage.Failed && refusalRetained && !hub.IsExecuting &&
                        hub.Mode == priorMode && hub.WiringOperationRevision == operation,
                        "NEXUS continue reports the reviewed-plan refusal with no dispatch or mode change.");
                }
                long scanStart = System.Diagnostics.Stopwatch.GetTimestamp();
                long scanBytes = GC.GetAllocatedBytesForCurrentThread();
                long heapBefore = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                string Cell(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
                const string prefix = "spark ability ";
                string DirectorRoute(NexusCommand entry) => entry.Phrase.StartsWith(prefix, StringComparison.Ordinal)
                    ? entry.Format("").Substring(prefix.Length).TrimEnd() : "";
                foreach (var entry in commands)
                {
                    bool valid = entry.Capability != NexusCapability.Ability || routes.Contains(DirectorRoute(entry));
                    string blocker = workflow.Blocker(entry, context.Snapshot);
                    rows.Add(string.Join(",", Cell(entry.Id), Cell(entry.Capability.ToString()), Cell(entry.Phrase),
                        entry.Aliases.Count.ToString(), Cell(valid ? "Registered" : "Missing director route"), Cell(blocker)));
                }
                long heapDelta = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - heapBefore;
                long allocated = GC.GetAllocatedBytesForCurrentThread() - scanBytes;
                double elapsed = (System.Diagnostics.Stopwatch.GetTimestamp() - scanStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                File.WriteAllLines(Folder + "/Evidence/Functional_Command_Availability.csv", rows);
                string allocationReadback = allocated > 0 ? $"{allocated} thread bytes" : "thread allocation counter unavailable";
                log($"AVAILABILITY | {commands.Length} cards | {elapsed:F2} ms | {allocationReadback}; managed heap delta {heapDelta} bytes. Includes CSV row formatting and excludes disk write.");
                check(rows.Count == 517 && catalog.Commands.Where(entry => entry.Capability == NexusCapability.Ability)
                    .Select(DirectorRoute).ToHashSet(StringComparer.Ordinal).SetEquals(routes),
                    "516 individual cards checked against current live availability, including 412 director registrations");

                // These installed self-tests run bounded policy or numerical checks. None requests actuation.
                var safeSelfTests = new[] { "phoenix", "generator", "absolute", "warp", "matrix", "chronos", "chronos lab",
                    "prime", "genesis", "infinity", "trans", "forge", "field", "spectrum", "creator", "fusion", "sentinel", "intent", "selection" };
                foreach (string family in safeSelfTests)
                {
                    string phrase = "spark ability " + family + " self test";
                    string result = ask(phrase);
                    var score = Regex.Match(result, @"\bself-test:?\s*(\d+)/(\d+)", RegexOptions.IgnoreCase);
                    bool passed = score.Success && score.Groups[1].Value == score.Groups[2].Value && score.Groups[2].Value != "0";
                    check(commands.Any(entry => entry.Phrase == phrase) && passed, "Live " + family + " scoped self-test");
                }
                log($"LIVE EXECUTION | {safeSelfTests.Length} individually submitted scoped self-tests.");
                check(topology == manager.CircuitSystem.TopologyVersion && operation == hub.WiringOperationRevision &&
                    deviceRevision == devices.OperationRevision && !hub.IsExecuting && !devices.IsBusy,
                    "Capability scan did not dispatch a native device or wiring operation");
            }
            finally
            {
                if (devices.Proposal != "None") devices.Cancel();
                if (testPort) Object.Destroy(port);
            }
        }

        private static async Task<bool> Wait(Func<bool> ready, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!ready() && Time.realtimeSinceStartup < end) await Task.Delay(50);
            return ready();
        }

        private static async Task VerifyWarp(LevelGamePlayManager manager, SparkLevelLayout layout, SparkEngineeringControlHub hub,
            SparkV5FlightController flight, SparkTelescopicArms arms, SparkSelectionController selection, SparkResistor target,
            Func<string, string> ask, Action<bool, string> check)
        {
            if (!await Wait(() => arms.BindRig() && arms.AreOriginalArmsResting && flight.WarpIdle, 10))
                throw new InvalidOperationException("WARP needs bound resting original arms and idle native flight.");
            var director = flight.GetComponent<SparkSuperAbilityDirector>();
            if (!director) throw new InvalidOperationException("The native flight owner has no WARP director.");
            int topology = manager.CircuitSystem.TopologyVersion;
            int wiring = hub.WiringOperationRevision;
            int ticket = flight.WarpTicket;
            bool Preview() => ask("hey Spark, fly to the selected component").StartsWith("PREVIEW ONLY", StringComparison.Ordinal);
            try
            {
                if (!Preview()) throw new InvalidOperationException("Current Level 21 selection has no safe WARP preview.");
                check(flight.WarpTicket == ticket && !flight.WarpOwns && !flight.IsFlying, "Natural WARP request prepared a preview without launching native flight");
                selection.ClearSelection();
                ask("spark ability warp execute");
                check(flight.WarpTicket == ticket && !flight.WarpOwns, "WARP refused execution after native selection was cleared");
                if (!selection.SelectLayoutTarget(layout, target) || !Preview())
                    throw new InvalidOperationException("A fresh current WARP preview could not be staged.");

                Vector3 start = flight.transform.position;
                ask("spark ability warp execute");
                int approvedTicket = flight.WarpTicket;
                if (approvedTicket != ticket + 1 || !flight.WarpOwns)
                    throw new InvalidOperationException("Explicit WARP execution did not acquire native flight ownership.");
                bool arrived = await Wait(() => !flight.WarpOwns && director.WarpRibbon == "WARP / IDLE", 38) &&
                    flight.WarpCompleted(approvedTicket);
                check(arrived && flight.IsFlying && arms.AreOriginalArmsResting && Vector3.Distance(start, flight.transform.position) > .05f &&
                    ask("spark ability warp status").Contains("native waypoint arrival verified", StringComparison.Ordinal),
                    "WARP verified real native movement and arrival with resting original hands");
                if (!arrived) throw new InvalidOperationException("WARP did not reach the reviewed waypoint: " + flight.WarpAudit);

                ask("spark ability warp height 1");
                if (!Preview()) throw new InvalidOperationException("Second safe route unavailable for the ownership cancellation check.");
                ask("spark ability warp execute");
                int cancelledTicket = flight.WarpTicket;
                if (cancelledTicket != approvedTicket + 1 || !flight.WarpOwns)
                    throw new InvalidOperationException("Second WARP execution did not acquire its own ticket.");
                ask("spark ability warp cancel");
                check(!flight.WarpOwns && !flight.WarpCompleted(cancelledTicket) && flight.IsFlying && !flight.IsMoving,
                    "Cancelling an active WARP ticket retained native hover and no arrival was asserted");
                ask("spark ability warp land");
                check(await Wait(() => !flight.IsFlying && !flight.IsMoving, 25) && arms.AreOriginalArmsResting,
                    "The native flight owner verified landing and original-hand rest");
                check(manager.CircuitSystem.TopologyVersion == topology && hub.WiringOperationRevision == wiring,
                    "WARP left authoritative circuit topology and construction ownership unchanged");
            }
            finally
            {
                if (flight.WarpOwns) ask("spark ability warp cancel");
                if (flight.IsFlying && !flight.IsMoving) ask("spark ability warp land");
            }
        }
    }
}
#endif
